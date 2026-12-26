using Business;
using Core.Paths;
using DataAccess;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Platform.Shared;
using Tests.Shared;
using Transport;
using static Tests.Shared.TestToken;

namespace App.Tests
{
    /// <summary>
    /// A host as Program.cs makes it, with the app's own services on a data folder of the test's.
    /// Nothing is faked, so a test does here only what reaches nothing of the PC.
    /// </summary>
    internal sealed class TestHost : IAsyncDisposable
    {
        private readonly IHost _host;
        private Task _stopped = Task.CompletedTask;

        public TestHost(Action<IServiceCollection> addHostedServices)
        {
            string folder = Directory.CreateTempSubdirectory("stepinflow-host-").FullName;
            Paths = new PathService(folder, folder, Path.Combine(folder, "AiModels"));

            HostApplicationBuilder builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
            builder.Logging.AddProvider(Log);
            builder.Services.AddSingleton<IPathService>(Paths);
            builder.Services.AddSingleton(TimeProvider.System);
            DataAccessRegistration.Register(builder.Services, Paths.GetDatabaseFilePath());
            PlatformSharedRegistration.Register(builder.Services);
#if WINDOWS
            Platform.Windows.PlatformWindowsRegistration.Register(builder.Services);
#else
            Platform.Linux.PlatformLinuxRegistration.Register(builder.Services);
#endif
            BusinessRegistration.Register(builder.Services);
            TransportRegistration.Register(builder.Services);
            addHostedServices(builder.Services);

            _host = builder.Build();
        }

        public PathService Paths { get; }
        public TestLog Log { get; } = new TestLog("App");


        // ================================================================
        // Public methods
        // ================================================================

        /// <summary>As RunAsync starts it, whose wait for the end goes on in the background.</summary>
        public async Task StartAsync()
        {
            await _host.StartAsync(Ct);
            _stopped = _host.WaitForShutdownAsync(CancellationToken.None);
        }

        /// <summary>As the system asks for it when the person signs out.</summary>
        public Task StopAsync()
        {
            Service<IHostApplicationLifetime>().StopApplication();
            return _stopped;
        }

        /// <summary>Done once something has stopped it.</summary>
        public Task StoppedAsync()
        {
            return _stopped;
        }

        /// <summary>One of the app's own services.</summary>
        public T Service<T>() where T : notnull
        {
            return _host.Services.GetRequiredService<T>();
        }

        public T HostedService<T>() where T : IHostedService
        {
            return _host.Services.GetServices<IHostedService>().OfType<T>().Single();
        }

        public async ValueTask DisposeAsync()
        {
            await StopAsync();

            await using (AppDbContext db = Service<IDbContextFactory<AppDbContext>>().CreateDbContext())
                SqliteConnection.ClearPool((SqliteConnection)db.Database.GetDbConnection());

            await ((IAsyncDisposable)_host).DisposeAsync();
            Directory.Delete(Paths.GetAppDataPath(), recursive: true);
        }
    }
}
