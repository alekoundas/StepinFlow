using Core.Models.Database;
using DataAccess;
using DataAccess.Interceptors;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Tests.Shared
{
    /// <summary>
    /// A real SQLite database in memory, one per test, built by the real migrations.
    /// They build one for the whole test program, and each test gets a copy of it.
    /// </summary>
    public sealed class TestDatabase : IDbContextFactory<AppDbContext>, IDisposable
    {
        private static readonly Lazy<SqliteConnection> MIGRATED = new Lazy<SqliteConnection>(Migrate);

        // The database lives inside its connection, so this one stays open and every context gets it.
        private readonly SqliteConnection _connection = new SqliteConnection("Data Source=:memory:");
        private readonly DbContextOptions<AppDbContext> _options;

        public TestDatabase(TimeProvider? clock = null, params IInterceptor[] interceptors)
        {
            _connection.Open();
            lock (MIGRATED)
                MIGRATED.Value.BackupDatabase(_connection);

            DbContextOptionsBuilder<AppDbContext> builder = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection);
            if (clock != null)
                builder.AddInterceptors(new TimestampInterceptor(clock));

            builder.AddInterceptors(interceptors);
            _options = builder.Options;
        }


        // ================================================================
        // Public methods
        // ================================================================

        public AppDbContext CreateDbContext()
        {
            return new AppDbContext(_options);
        }

        /// <summary>
        /// Saves a flow with its steps, each in its place among those it stands with, and gives the flow's id.
        /// A nested step names its parent with ParentFlowStep.
        /// </summary>
        public int SaveFlow(Flow flow, params FlowStep[] steps)
        {
            using AppDbContext db = CreateDbContext();
            db.Flows.Add(flow);
            db.SaveChanges();

            for (int i = 0; i < steps.Length; i++)
            {
                FlowStep step = steps[i];
                step.RootId = flow.Id;
                step.OrderNumber = steps.Take(i).Count(x => x.ParentFlowStep == step.ParentFlowStep);

                if (step.ParentFlowStep == null)
                    step.FlowId = flow.Id;

                db.FlowSteps.Add(step);
            }

            db.SaveChanges();
            return flow.Id;
        }

        /// <summary>Saves an execution with its steps, numbered from zero, and gives its id.</summary>
        public int SaveExecution(Execution execution, params ExecutionStep[] steps)
        {
            for (int i = 0; i < steps.Length; i++)
                steps[i].Sequence = i;

            execution.ExecutionSteps = steps.ToList();

            using AppDbContext db = CreateDbContext();
            db.Executions.Add(execution);
            db.SaveChanges();

            return execution.Id;
        }

        public void Dispose()
        {
            _connection.Dispose();
        }


        // ================================================================
        // Private methods
        // ================================================================

        private static SqliteConnection Migrate()
        {
            SqliteConnection connection = new SqliteConnection("Data Source=:memory:");
            connection.Open();

            using AppDbContext db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options);
            db.Database.Migrate();

            return connection;
        }
    }
}
