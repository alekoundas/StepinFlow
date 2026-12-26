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
using Tests.Shared;
using static Tests.Shared.TestToken;

namespace App.Tests
{
    /// <summary>
    /// The backend's start and stop. The database is ready before anything else starts, and an execution
    /// still going has written its history before anything else stops. What it reads as its stdin is a real
    /// pipe, since a read on one cannot be cancelled, and that is what a stop must not wait for.
    /// </summary>
    public sealed class HostedLifecycleServiceTests : IAsyncDisposable
    {
        private const long INCREMENTAL = 2;

        // As long as Electron waits before it kills the backend.
        private static readonly TimeSpan PATIENCE = TimeSpan.FromSeconds(10);

        private readonly AnonymousPipeServerStream _electron = new AnonymousPipeServerStream(PipeDirection.Out);
        private readonly AnonymousPipeClientStream _stdin;
        private readonly TestHost _host;

        public HostedLifecycleServiceTests()
        {
            _stdin = new AnonymousPipeClientStream(PipeDirection.In, _electron.ClientSafePipeHandle);

            _host = new TestHost(services =>
            {
                services.AddHostedService(x => ActivatorUtilities.CreateInstance<HostedLifecycleService>(x, _stdin));
                services.AddHostedService<Neighbour>();
            });
        }

        public async ValueTask DisposeAsync()
        {
            await _electron.DisposeAsync();
            await _host.DisposeAsync();
            await _stdin.DisposeAsync();
        }

        // ================================================================
        // The start
        // ================================================================

        [Fact]
        public async Task A_new_database_is_ready_before_anything_else_starts()
        {
            await _host.StartAsync();

            _host.HostedService<Neighbour>().MissingAtStart.ShouldBeEmpty();
            Pragma("journal_mode").ShouldBe("wal");
            Pragma("auto_vacuum").ShouldBe(INCREMENTAL);
            _host.Log.Entries.ShouldBeEmpty();
        }

        // As on the launch after the app went away with it going.
        [Fact]
        public async Task An_execution_left_going_is_abandoned()
        {
            using TestDatabase database = TestDatabase.InFile(_host.Paths.GetDatabaseFilePath());
            database.SaveExecution(new Execution { Flow = new Flow { Name = "Looping" }, Status = ExecutionStatusEnum.RUNNING });

            await _host.StartAsync();

            OnlyExecution(database).Status.ShouldBe(ExecutionStatusEnum.ABANDONED);
        }

        // SQLite makes the whole file again to switch, and this one has an index nobody else can make.
        [Fact]
        public async Task A_database_that_cannot_give_its_space_back_is_used_as_it_is()
        {
            using (TestDatabase.InFile(_host.Paths.GetDatabaseFilePath()))
            using (SqliteConnection connection = Open())
            {
                connection.CreateFunction("shout", (string text) => text.ToUpperInvariant(), isDeterministic: true);

                using SqliteCommand command = connection.CreateCommand();
                command.CommandText = "PRAGMA auto_vacuum = NONE; VACUUM; CREATE INDEX Shouted ON Flows (shout(Name));";
                command.ExecuteNonQuery();
            }

            await _host.StartAsync();

            _host.Log.Entries.ShouldHaveSingleItem().ShouldStartWith("Warning: The database could not switch on incremental vacuum");
            _host.HostedService<Neighbour>().MissingAtStart.ShouldBeEmpty();
        }

        // ================================================================
        // The stop
        // ================================================================

        [Fact]
        public async Task Closing_stdin_stops_the_app()
        {
            await _host.StartAsync();
            Task stopped = _host.StoppedAsync();
            await StdinIsReadAsync();
            stopped.IsCompleted.ShouldBeFalse();

            await _electron.DisposeAsync();

            await stopped.WaitAsync(PATIENCE, Ct);
        }

        [Fact]
        public async Task A_stop_asked_for_elsewhere_does_not_wait_for_stdin()
        {
            await _host.StartAsync();
            await StdinIsReadAsync();

            await _host.StopAsync().WaitAsync(PATIENCE, Ct);
        }

        // The neighbour is registered after it, so it would stop first if the order were all there was.
        [Fact]
        public async Task An_execution_still_going_is_stopped_and_writes_its_history_before_anything_else_stops()
        {
            using TestDatabase database = TestDatabase.InFile(_host.Paths.GetDatabaseFilePath());
            int flowId = database.SaveFlow(new Flow { Name = "Waiting" },
                new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, Name = "Short", WaitForMilliseconds = 1 },
                new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, Name = "Long", WaitForMilliseconds = 600_000 });

            await _host.StartAsync();
            IExecutionEngine engine = _host.Service<IExecutionEngine>();
            await engine.StartAsync(new ExecutionStartDto { FlowId = flowId }, Ct);
            SpinWait.SpinUntil(() => engine.GetState().StepCount == 1, PATIENCE).ShouldBeTrue();

            await _electron.DisposeAsync();
            await _host.StoppedAsync().WaitAsync(PATIENCE, Ct);

            _host.HostedService<Neighbour>().ExecutionAtStop.ShouldBe(ExecutionStatusEnum.STOPPED);
            OnlyExecution(database).ExecutionSteps.Select(x => x.Name).ShouldBe(["Short"]);
        }


        // ================================================================
        // Private methods
        // ================================================================

        // More than a pipe holds, so it is written only once the other end reads.
        private Task StdinIsReadAsync()
        {
            return _electron.WriteAsync(new byte[1_000_000], Ct).AsTask().WaitAsync(PATIENCE, Ct);
        }

        private static Execution OnlyExecution(TestDatabase database)
        {
            using AppDbContext db = database.CreateDbContext();
            return db.Executions.Include(x => x.ExecutionSteps).Single();
        }

        private object? Pragma(string name)
        {
            using SqliteConnection connection = Open();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = $"PRAGMA {name};";

            return command.ExecuteScalar();
        }

        private SqliteConnection Open()
        {
            SqliteConnection connection = new SqliteConnection($"Data Source={_host.Paths.GetDatabaseFilePath()};Pooling=False");
            connection.Open();

            return connection;
        }


        // ================================================================
        // Private types
        // ================================================================

        // Another part of the app, such as a pipe, and what it finds in the database as it starts and as it is stopped.
        private sealed class Neighbour : IHostedService
        {
            private readonly IDbContextFactory<AppDbContext> _dbContextFactory;

            public Neighbour(IDbContextFactory<AppDbContext> dbContextFactory)
            {
                _dbContextFactory = dbContextFactory;
            }

            public List<string> MissingAtStart { get; private set; } = ["Not started"];
            public ExecutionStatusEnum? ExecutionAtStop { get; private set; }

            public async Task StartAsync(CancellationToken cancellationToken)
            {
                await using AppDbContext db = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
                MissingAtStart = db.Database.GetPendingMigrations().ToList();
            }

            public async Task StopAsync(CancellationToken cancellationToken)
            {
                await using AppDbContext db = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
                ExecutionAtStop = (await db.Executions.SingleOrDefaultAsync(cancellationToken))?.Status;
            }
        }
    }
}
