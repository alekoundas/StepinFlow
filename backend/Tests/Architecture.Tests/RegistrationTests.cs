using Business;
using Core.Paths;
using Core.Ports;
using DataAccess;
using Microsoft.Extensions.DependencyInjection;
using Platform.Linux;
using Platform.Shared;
using Platform.Windows;
using Transport;

namespace Architecture.Tests
{
    /// <summary>What the projects register, put together as Program.cs does. Registering makes nothing, so Linux's own is checked on Windows too.</summary>
    public sealed class RegistrationTests : IDisposable
    {
        private const string DESKTOP = "XDG_CURRENT_DESKTOP";

        private readonly string _folder = Directory.CreateTempSubdirectory("sflw-services-").FullName;
        private readonly string? _desktop = Environment.GetEnvironmentVariable(DESKTOP);

        public void Dispose()
        {
            Environment.SetEnvironmentVariable(DESKTOP, _desktop);
            Directory.Delete(_folder, recursive: true);
        }

        [Fact]
        public void On_Windows_every_service_finds_what_it_asks_for()
        {
            ServiceCollection services = RegisterAll(PlatformWindowsRegistration.Register);

            ShouldBuild(services);
        }

        [Theory]
        [InlineData("KDE")]
        [InlineData("ubuntu:GNOME")]
        public void On_Linux_every_service_finds_what_it_asks_for(string desktop)
        {
            Environment.SetEnvironmentVariable(DESKTOP, desktop);

            ServiceCollection services = RegisterAll(PlatformLinuxRegistration.Register);

            ShouldBuild(services);
            // Windows has none, so whoever asks for it can do without, and only a recording would show it missing.
            services.ShouldContain(x => x.ServiceType == typeof(IKeyTextService));
        }

        private ServiceCollection RegisterAll(Action<IServiceCollection> registerSystem)
        {
            PathService paths = new PathService(_folder);
            ServiceCollection services = new ServiceCollection();
            services.AddLogging();
            services.AddSingleton<IPathService>(paths);
            services.AddSingleton(TimeProvider.System);

            DataAccessRegistration.Register(services, paths.GetDatabaseFilePath());
            PlatformSharedRegistration.Register(services);
            registerSystem(services);
            BusinessRegistration.Register(services);
            TransportRegistration.Register(services);
            return services;
        }

        private static void ShouldBuild(ServiceCollection services)
        {
            Should.NotThrow(() => services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true }).Dispose());
        }
    }
}
