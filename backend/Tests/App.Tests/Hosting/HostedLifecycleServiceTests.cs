using System.IO.Pipes;
using Business.Engine;
using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using DataAccess;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;

namespace App.Tests.Hosting
{
    /// <summary>
    /// How the backend starts and stops. Before anything else starts, what it does to its database: a
    /// file, since the write ahead log lives in one. It stops when Electron closes its stdin, and in
    /// every stop with the execution still going stopped first: a real pipe, since a read on one
    /// cannot be cancelled, and that is what a stop must not wait for.
    /// </summary>
    public sealed class HostedLifecycleServiceTests : IDisposable
    {
        private const long INCREMENTAL = 2;
        private static readonly TimeSpan LONG_ENOUGH = TimeSpan.FromSeconds(5);

        private readonly string _file = Path.Combine(Path.GetTempPath(), "sflw-lifecycle-" + Guid.NewGuid().ToString("N")[..8] + ".db");
        private readonly DbContextOptions<AppDbContext> _options;
        private readonly AnonymousPipeServerStream _electron = new AnonymousPipeServerStream(PipeDirection.Out);
        private readonly AnonymousPipeClientStream _stdin;
        private readonly FakeLifetime _lifetime = new FakeLifetime();
        private readonly FakeExecutionEngine _engine = new FakeExecutionEngine();
        private readonly HostedLifecycleService _lifecycle;

        private static CancellationToken Ct
        {
            get { return TestContext.Current.CancellationToken; }
        }

        public HostedLifecycleServiceTests()
        {
            _options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite($"Data Source={_file}").Options;
            _stdin = new AnonymousPipeClientStream(PipeDirection.In, _electron.ClientSafePipeHandle);
            _lifecycle = new HostedLifecycleService(new FileContextFactory(_options), TimeProvider.System, NullLogger<HostedLifecycleService>.Instance, _lifetime, _engine, _stdin);
        }

        public void Dispose()
        {
            _electron.Dispose();
            _lifecycle.Dispose();
            _stdin.Dispose();

            SqliteConnection.ClearAllPools();
            foreach (string path in new[] { _file, _file + "-wal", _file + "-shm" })
                File.Delete(path);
        }

        [Fact]
        public async Task A_new_database_is_migrated_and_set_up()
        {
            await _lifecycle.StartingAsync(Ct);

            using (AppDbContext db = new AppDbContext(_options))
                db.Database.GetPendingMigrations().ShouldBeEmpty();

            Pragma("journal_mode").ShouldBe("wal");
            Pragma("auto_vacuum").ShouldBe(INCREMENTAL);
        }

        // As on the launch after the app went away with it going.
        [Fact]
        public async Task An_execution_left_running_is_abandoned()
        {
            await _lifecycle.StartingAsync(Ct);
            int id = SavedRunningExecution();

            await _lifecycle.StartingAsync(Ct);

            using AppDbContext db = new AppDbContext(_options);
            db.Executions.Single(x => x.Id == id).Status.ShouldBe(ExecutionStatusEnum.ABANDONED);
        }

        [Fact]
        public async Task Closing_stdin_stops_the_app()
        {
            await StartReadingAsync();
            _lifetime.IsStopAsked.ShouldBeFalse();

            _electron.Dispose();
            await _lifecycle.ExecuteTask!.WaitAsync(LONG_ENOUGH, Ct);

            _lifetime.IsStopAsked.ShouldBeTrue();
        }

        [Fact]
        public async Task A_stop_asked_for_elsewhere_does_not_wait_for_stdin()
        {
            await StartReadingAsync();

            await _lifecycle.StopAsync(Ct).WaitAsync(LONG_ENOUGH, Ct);

            _lifetime.IsStopAsked.ShouldBeFalse();
        }

        [Fact]
        public async Task Stopping_stops_the_execution_still_going_and_waits_for_its_history()
        {
            _engine.IsExecuting = true;

            Task stopping = _lifecycle.StoppingAsync(Ct);

            _engine.StopAsked.IsCompleted.ShouldBeTrue();
            stopping.IsCompleted.ShouldBeFalse();

            _engine.Finish();
            await stopping.WaitAsync(LONG_ENOUGH, Ct);
        }

        [Fact]
        public async Task Stopping_with_no_execution_going_stops_nothing()
        {
            await _lifecycle.StoppingAsync(Ct).WaitAsync(LONG_ENOUGH, Ct);

            _engine.StopAsked.IsCompleted.ShouldBeFalse();
        }

        // The pipes are registered after it, so they would stop first if the order were all there was.
        [Fact]
        public async Task In_the_host_nothing_stops_before_the_execution_has_written_its_history()
        {
            FakePipes pipes = new FakePipes();
            _engine.IsExecuting = true;

            HostApplicationBuilder builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
            builder.Services.AddSingleton<IDbContextFactory<AppDbContext>>(new FileContextFactory(_options));
            builder.Services.AddSingleton(TimeProvider.System);
            builder.Services.AddSingleton<IExecutionEngine>(_engine);
            builder.Services.AddHostedService(x => ActivatorUtilities.CreateInstance<HostedLifecycleService>(x, _stdin));
            builder.Services.AddHostedService(_ => pipes);
            using IHost host = builder.Build();
            await host.StartAsync(Ct);

            _electron.Dispose();
            Task shutdown = host.WaitForShutdownAsync(Ct);
            await _engine.StopAsked.WaitAsync(LONG_ENOUGH, Ct);

            pipes.IsStopped.ShouldBeFalse();

            _engine.Finish();
            await shutdown.WaitAsync(LONG_ENOUGH, Ct);

            pipes.IsStopped.ShouldBeTrue();
        }

        // A byte taken from the pipe is the lifecycle service reading it.
        private async Task StartReadingAsync()
        {
            await _lifecycle.StartAsync(Ct);

            _electron.WriteByte(1);
            await Task.Run(_electron.WaitForPipeDrain, Ct).WaitAsync(LONG_ENOUGH, Ct);
        }

        private int SavedRunningExecution()
        {
            using AppDbContext db = new AppDbContext(_options);

            Flow flow = new Flow { Name = "Looping", PublicId = Guid.NewGuid() };
            db.Flows.Add(flow);
            db.SaveChanges();

            Execution execution = new Execution { FlowId = flow.Id, Status = ExecutionStatusEnum.RUNNING };
            db.Executions.Add(execution);
            db.SaveChanges();

            return execution.Id;
        }

        private object Pragma(string name)
        {
            using SqliteConnection connection = new SqliteConnection($"Data Source={_file};Pooling=False");
            connection.Open();

            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = $"PRAGMA {name};";
            return command.ExecuteScalar()!;
        }


        // ================================================================
        // Private types
        // ================================================================

        private sealed class FileContextFactory : IDbContextFactory<AppDbContext>
        {
            private readonly DbContextOptions<AppDbContext> _options;

            public FileContextFactory(DbContextOptions<AppDbContext> options)
            {
                _options = options;
            }

            public AppDbContext CreateDbContext()
            {
                return new AppDbContext(_options);
            }
        }

        private sealed class FakeLifetime : IHostApplicationLifetime
        {
            public bool IsStopAsked { get; private set; }

            public CancellationToken ApplicationStarted
            {
                get { return CancellationToken.None; }
            }

            public CancellationToken ApplicationStopping
            {
                get { return CancellationToken.None; }
            }

            public CancellationToken ApplicationStopped
            {
                get { return CancellationToken.None; }
            }

            public void StopApplication()
            {
                IsStopAsked = true;
            }
        }

        // An execution goes on until Finish: its walk over and its history written.
        private sealed class FakeExecutionEngine : IExecutionEngine
        {
            private readonly TaskCompletionSource _stopAsked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            private readonly TaskCompletionSource _finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            public bool IsExecuting { get; set; }

            public Task StopAsked
            {
                get { return _stopAsked.Task; }
            }

            public Task Completion
            {
                get
                {
                    if (IsExecuting)
                        return _finished.Task;

                    return Task.CompletedTask;
                }
            }

            public void Finish()
            {
                IsExecuting = false;
                _finished.TrySetResult();
            }

            public bool Stop()
            {
                _stopAsked.TrySetResult();
                return true;
            }

            public Task<int> StartAsync(ExecutionStartDto dto, CancellationToken ct)
            {
                throw new NotSupportedException();
            }

            public ExecutionStateDto GetState()
            {
                return new ExecutionStateDto
                {
                    State = IsExecuting ? EngineStateEnum.EXECUTING : EngineStateEnum.FINISHED,
                    IsExecuting = IsExecuting,
                };
            }

            public bool Pause()
            {
                return false;
            }

            public bool Continue()
            {
                return false;
            }

            public bool StepInto()
            {
                return false;
            }

            public bool StepOver()
            {
                return false;
            }

            public void SetBreakpoints(IEnumerable<int> flowStepIds)
            {
            }

            public bool IsExecutingFlow(int flowId)
            {
                return false;
            }
        }

        private sealed class FakePipes : IHostedService
        {
            public bool IsStopped { get; private set; }

            public Task StartAsync(CancellationToken cancellationToken)
            {
                return Task.CompletedTask;
            }

            public Task StopAsync(CancellationToken cancellationToken)
            {
                IsStopped = true;
                return Task.CompletedTask;
            }
        }
    }
}
