using Core.Enums;
using Core.Models.Database;
using DataAccess;
using DataAccess.Interceptors;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Tests.Shared
{
    /// <summary>
    /// A real SQLite database, one per test, built by the real migrations.
    /// They build one for the whole test program, and each test gets a copy of it.
    /// </summary>
    public sealed class TestDatabase : IDbContextFactory<AppDbContext>, IDisposable
    {
        private static readonly Lazy<SqliteConnection> MIGRATED = new Lazy<SqliteConnection>(Migrate);
        private static readonly Lazy<byte[]> MIGRATED_FILE = new Lazy<byte[]>(MigrateFile);

        // A database in memory lives inside its connection, so this one stays open and every context gets it.
        private readonly SqliteConnection _connection;
        private readonly DbContextOptions<AppDbContext> _options;

        public TestDatabase(TimeProvider? clock = null, params IInterceptor[] interceptors)
            : this(CopyTo("Data Source=:memory:"), clock, interceptors)
        {
        }

        private TestDatabase(SqliteConnection connection, TimeProvider? clock, IInterceptor[] interceptors)
        {
            _connection = connection;

            DbContextOptionsBuilder<AppDbContext> builder = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection);
            if (clock != null)
                builder.AddInterceptors(new TimestampInterceptor(clock));

            builder.AddInterceptors(interceptors);
            _options = builder.Options;
        }


        // ================================================================
        // Public methods
        // ================================================================

        /// <summary>In a file as the app has it once launched, for what opens connections of its own.</summary>
        public static TestDatabase InFile(string path)
        {
            File.WriteAllBytes(path, MIGRATED_FILE.Value);
            SqliteConnection connection = new SqliteConnection($"Data Source={path}");
            connection.Open();

            return new TestDatabase(connection, null, []);
        }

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

        /// <summary>Stores a setting, as the Settings page does.</summary>
        public void SaveSetting(AppSettingKeyEnum key, string value)
        {
            using AppDbContext db = CreateDbContext();
            db.AppSettings.RemoveRange(db.AppSettings.Where(x => x.Key == key));
            db.SaveChanges();

            db.AppSettings.Add(new AppSetting { Key = key, Value = value });
            db.SaveChanges();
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

        /// <summary>Every row of every table, to see that a change that failed left nothing behind.</summary>
        public List<string> EveryRow()
        {
            using AppDbContext db = CreateDbContext();
            List<string> tables = db.Model.GetEntityTypes().Select(x => x.GetTableName()!).Distinct().Order().ToList();
            List<string> rows = [];

            foreach (string table in tables)
            {
                using SqliteCommand command = _connection.CreateCommand();
                command.CommandText = $"SELECT * FROM \"{table}\"";
                using SqliteDataReader reader = command.ExecuteReader();

                while (reader.Read())
                    rows.Add($"{table}: {string.Join(", ", Enumerable.Range(0, reader.FieldCount).Select(x => ColumnOf(reader, x)))}");
            }

            return rows;
        }

        public void Dispose()
        {
            SqliteConnection.ClearPool(_connection);
            _connection.Dispose();
        }


        // ================================================================
        // Private methods
        // ================================================================

        private static string ColumnOf(SqliteDataReader reader, int column)
        {
            object value = reader.GetValue(column);
            if (value is byte[] bytes)
                value = Convert.ToHexString(bytes);

            return $"{reader.GetName(column)} {value}";
        }

        private static SqliteConnection Migrate()
        {
            SqliteConnection connection = new SqliteConnection("Data Source=:memory:");
            connection.Open();

            using AppDbContext db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options);
            AppDbContextInitialize.Migrate(db);

            return connection;
        }

        // As bytes: SQLite waits for the disk with every file it copies.
        private static byte[] MigrateFile()
        {
            string path = Path.GetTempFileName();
            using (SqliteConnection connection = CopyTo($"Data Source={path};Pooling=False"))
            {
                using AppDbContext db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options);
                AppDbContextInitialize.SetWALMode(db);
                AppDbContextInitialize.SetVacuumMode(db);
            }

            byte[] file = File.ReadAllBytes(path);
            File.Delete(path);

            return file;
        }

        private static SqliteConnection CopyTo(string connectionString)
        {
            SqliteConnection connection = new SqliteConnection(connectionString);
            connection.Open();
            lock (MIGRATED)
                MIGRATED.Value.BackupDatabase(connection);

            return connection;
        }
    }
}
