using System.Runtime.Versioning;
using Business.Cleanup;
using Business.Cleanup.Cleaners;
using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using DataAccess;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Tests.Shared;
using Tests.Shared.Fakes;
using static Tests.Shared.TestToken;

namespace Business.Tests.Cleanup.Cleaners
{
    /// <summary>The deleted executions' steps, screenshots and rows, and nothing of the others.</summary>
    public sealed class ExecutionCleanerTests : IDisposable
    {
        private const int CHUNK = 5_000;

        private readonly WrittenRows _written = new WrittenRows();
        private readonly TestDatabase _database;
        private readonly TestHistory _history;
        private readonly TestLog _log = new TestLog("Business");
        private readonly FakeIpcBroadcastService _broadcast = new FakeIpcBroadcastService();
        private readonly CleanupProgress _progress;
        private readonly ExecutionCleaner _cleaner;
        private readonly int _flowId;

        public ExecutionCleanerTests()
        {
            _database = new TestDatabase(null, _written);
            _history = new TestHistory(_database);
            _progress = new CleanupProgress(_broadcast, new HurryingClock());
            _cleaner = new ExecutionCleaner(_database, _history.Paths, new LoggerFactory([_log]).CreateLogger<ExecutionCleaner>());
            _flowId = _database.SaveFlow(new Flow { Name = "Shop" });
        }

        public void Dispose()
        {
            _history.Dispose();
            _database.Dispose();
        }

        private List<(CleanupStageEnum Stage, long Done, long Total)> Told()
        {
            return _broadcast.Sent.Select(x => (CleanupProgressDto)x.Payload!).Select(x => (x.Stage, x.Done, x.Total)).ToList();
        }

        private void Rename(int executionId, string? folderName)
        {
            using AppDbContext db = _database.CreateDbContext();
            db.Executions.Where(x => x.Id == executionId).ExecuteUpdate(x => x.SetProperty(execution => execution.ScreenshotFolderName, folderName));
        }

        // The last one ended before its first step.
        [Fact]
        public async Task The_deleted_executions_go_with_their_steps_and_their_screenshots()
        {
            _history.Save(_flowId, "Shop - 1", isDeleted: false);
            List<string> before = _database.EveryRow();
            _history.Save(_flowId, "Shop - 2", isDeleted: true, steps: 3);
            _history.Save(_flowId, "Shop - 3", isDeleted: true, steps: 2);
            _history.Save(_flowId, "Shop - 4", isDeleted: true, steps: 0);

            await _cleaner.CleanAsync(_progress, Ct);

            _database.EveryRow().ShouldBe(before);
            _history.Folders().ShouldBe(["Shop - 1"]);
            Told().ShouldBe([(CleanupStageEnum.EXECUTIONS, 0, 5), (CleanupStageEnum.EXECUTIONS, 3, 5), (CleanupStageEnum.EXECUTIONS, 5, 5), (CleanupStageEnum.EXECUTIONS, 5, 5)]);
            _log.Entries.ShouldBeEmpty();
        }

        // An execution that saves its own steps meanwhile waits for one write, not for all of them.
        [Theory]
        [InlineData(CHUNK, CHUNK, 0)]
        [InlineData(CHUNK + 2_000, CHUNK, 2_000)]
        public async Task No_write_takes_more_than_a_chunk_of_steps(int steps, int first, int second)
        {
            _history.Save(_flowId, "Shop - 1", isDeleted: true, steps);

            await _cleaner.CleanAsync(_progress, Ct);

            _written.Writes.ShouldBe([$"DELETE ExecutionSteps {first}", $"DELETE ExecutionSteps {second}", "DELETE Executions 1"]);
            Told().ShouldBe([(CleanupStageEnum.EXECUTIONS, 0, steps), (CleanupStageEnum.EXECUTIONS, first, steps), (CleanupStageEnum.EXECUTIONS, steps, steps)]);
        }

        // Its row goes last, so the rest is found the next time.
        [Fact]
        public async Task An_execution_it_was_stopped_in_is_finished_by_the_next_cleanup()
        {
            List<string> before = _database.EveryRow();
            _history.Save(_flowId, "Shop - 1", isDeleted: true, steps: CHUNK + 2_000);
            using CancellationTokenSource closing = new CancellationTokenSource();
            _broadcast.HoldAt(x => x is CleanupProgressDto { Done: CHUNK });

            Task cleaning = _cleaner.CleanAsync(_progress, closing.Token);
            await _broadcast.SentAsync(x => x is CleanupProgressDto { Done: CHUNK });
            await closing.CancelAsync();
            _broadcast.Release();
            await Should.ThrowAsync<OperationCanceledException>(cleaning);

            using (AppDbContext db = _database.CreateDbContext())
                (db.Executions.Count(), db.ExecutionSteps.Count()).ShouldBe((1, 2_000));

            _history.Folders().ShouldBe(["Shop - 1"]);

            await _cleaner.CleanAsync(_progress, Ct);

            _database.EveryRow().ShouldBe(before);
            _history.Folders().ShouldBeEmpty();
        }

        [Fact]
        public async Task An_execution_deleted_meanwhile_waits_for_the_next_cleanup()
        {
            int first = _history.Save(_flowId, "Shop - 1", isDeleted: true);
            int second = _history.Save(_flowId, "Shop - 2", isDeleted: false);
            _broadcast.HoldAt(x => true);

            Task cleaning = _cleaner.CleanAsync(_progress, Ct);
            await _broadcast.SentAsync(x => true);
            using AppDbContext db = _database.CreateDbContext();
            db.Executions.ExecuteUpdate(x => x.SetProperty(execution => execution.IsDeleted, true));
            _broadcast.Release();
            await cleaning;

            db.Executions.Select(x => x.Id).ToList().ShouldBe([second]);
            db.ExecutionSteps.Count(x => x.ExecutionId == second).ShouldBe(3);
            _history.Folders().ShouldBe(["Shop - 2"]);
            first.ShouldNotBe(second);
        }

        // The name comes from the database: one that reaches outside, or is the history itself, is left
        // alone. Windows drops a path's trailing dots and spaces, so "...", " " and ".. " are the history
        // itself too. An execution that kept no screenshots has no name.
        [Theory]
        [InlineData("..")]
        [InlineData(".")]
        [InlineData("...")]
        [InlineData(" ")]
        [InlineData(".. ")]
        [InlineData(@"..\Database")]
        [InlineData("../Database")]
        [InlineData("")]
        [InlineData(null)]
        public async Task A_folder_that_is_not_one_of_the_historys_own_is_neither_deleted_nor_counted(string? folderName)
        {
            List<string> before = _database.EveryRow();
            int executionId = _history.Save(_flowId, "Shop - 1", isDeleted: true);
            Rename(executionId, folderName);
            string database = _history.Paths.GetDatabaseFilePath();
            File.WriteAllText(database, "The flows.");

            _cleaner.FolderBytes(folderName).ShouldBe(0);
            await _cleaner.CleanAsync(_progress, Ct);

            _database.EveryRow().ShouldBe(before);
            _history.Folders().ShouldBe(["Shop - 1"]);
            File.Exists(database).ShouldBeTrue();
        }

        [Fact]
        public async Task An_execution_whose_screenshots_are_gone_already_goes_too()
        {
            List<string> before = _database.EveryRow();
            _history.Save(_flowId, "Shop - 1", isDeleted: true);
            Directory.Delete(_history.FolderOf("Shop - 1"), recursive: true);

            _cleaner.FolderBytes("Shop - 1").ShouldBe(0);
            await _cleaner.CleanAsync(_progress, Ct);

            _database.EveryRow().ShouldBe(before);
            _log.Entries.ShouldBeEmpty();
        }

        // Its files stay on the disk: with the row gone nothing would ask for them again.
        [Fact]
        public async Task A_folder_that_cannot_be_deleted_is_written_down_and_the_cleanup_goes_on()
        {
            Assert.SkipWhen(!OperatingSystem.IsWindows() && Environment.IsPrivilegedProcess, "Root may delete anything.");

            List<string> before = _database.EveryRow();
            _history.Save(_flowId, "Shop - 1", isDeleted: true);
            _history.Save(_flowId, "Shop - 2", isDeleted: true);
            string folder = _history.FolderOf("Shop - 1");
            SetReadOnly(folder, true);

            try
            {
                await _cleaner.CleanAsync(_progress, Ct);
            }
            finally
            {
                SetReadOnly(folder, false);
            }

            _database.EveryRow().ShouldBe(before);
            _history.Folders().ShouldBe(["Shop - 1"]);
            _log.Entries.ShouldHaveSingleItem().ShouldStartWith($"Warning: Could not delete the screenshots folder {folder}.");
        }

        // What Windows looks at is the file, and what Linux looks at is the folder it is in.
        private static void SetReadOnly(string folder, bool isReadOnly)
        {
            UnixFileMode mode = UnixFileMode.UserRead | UnixFileMode.UserExecute;
            FileAttributes attributes = FileAttributes.ReadOnly;
            if (!isReadOnly)
            {
                mode |= UnixFileMode.UserWrite;
                attributes = FileAttributes.Normal;
            }

            if (OperatingSystem.IsWindows())
                File.SetAttributes(Directory.GetFiles(folder).Single(), attributes);
            else
                File.SetUnixFileMode(folder, mode);
        }

        [Fact]
        public void A_folders_bytes_are_those_of_every_file_in_it()
        {
            _history.Save(_flowId, "Shop - 1", isDeleted: true);
            string inner = Path.Combine(_history.FolderOf("Shop - 1"), "Pay");
            Directory.CreateDirectory(inner);
            File.WriteAllBytes(Path.Combine(inner, "1 Click.jpg"), new byte[1_000]);

            _cleaner.FolderBytes("Shop - 1").ShouldBe(1_003);
        }

        [Fact]
        [UnsupportedOSPlatform("windows")]
        public void A_folder_that_cannot_be_read_counts_as_nothing()
        {
            Assert.SkipWhen(OperatingSystem.IsWindows() || Environment.IsPrivilegedProcess, "Only where a folder can be kept from the tests, as on Linux.");

            _history.Save(_flowId, "Shop - 1", isDeleted: true);
            string folder = _history.FolderOf("Shop - 1");
            File.SetUnixFileMode(folder, UnixFileMode.None);

            try
            {
                _cleaner.FolderBytes("Shop - 1").ShouldBe(0);
            }
            finally
            {
                SetReadOnly(folder, false);
            }
        }
    }
}
