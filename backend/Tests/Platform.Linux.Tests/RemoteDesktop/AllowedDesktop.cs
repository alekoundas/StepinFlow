using System.Drawing;
using Core.Models.Business;
using Core.Paths;
using Platform.Linux.RemoteDesktop;
using Platform.Linux.Tests.DBus;
using Platform.Linux.Tests.Screen;
using Tmds.DBus.Protocol;
using static Tests.Shared.TestToken;

namespace Platform.Linux.Tests.RemoteDesktop
{
    /// <summary>
    /// A test's desktop, whose person allows StepinFlow what it asks: its bus, its service, its PipeWire and
    /// the monitors they share.
    /// </summary>
    internal sealed class AllowedDesktop : IAsyncDisposable
    {
        private readonly PathService _paths = new PathService(Directory.CreateTempSubdirectory("sflw-allowed-").FullName);

        private AllowedDesktop(TestBus bus, TestPipeWire pipeWire, FakeRemoteDesktop service, List<FakeMonitor> monitors)
        {
            Bus = bus;
            PipeWire = pipeWire;
            Service = service;
            Monitors = monitors;
        }

        public TestBus Bus { get; }
        public TestPipeWire PipeWire { get; }
        public FakeRemoteDesktop Service { get; }
        public List<FakeMonitor> Monitors { get; }

        /// <summary>With a monitor for each picture, side by side at 100%. Skips the test where PipeWire or D-Bus is not installed.</summary>
        public static async Task<AllowedDesktop> StartAsync(params RawImage[] pictures)
        {
            TestPipeWire.SkipUnlessInstalled();
            TestBus bus = await TestBus.StartAsync(DBusAddress.Session);
            TestPipeWire pipeWire = await TestPipeWire.StartAsync();
            FakeRemoteDesktop service = await FakeRemoteDesktop.StartAsync(bus.Address);
            service.PipeWire = pipeWire;

            List<FakeMonitor> monitors = new List<FakeMonitor>();
            int left = 0;
            foreach (RawImage picture in pictures)
            {
                monitors.Add(new FakeMonitor(pipeWire, picture) { Position = new Point(left, 0) });
                left += picture.Width;
            }
            service.Monitors.AddRange(monitors);

            return new AllowedDesktop(bus, pipeWire, service, monitors);
        }

        /// <summary>A session that is open on it, for the desktop that the environment names.</summary>
        public async Task<RemoteDesktopSession> OpenAsync()
        {
            RemoteDesktopSession session = new RemoteDesktopSession(new DesktopPermissionToken(_paths), TimeProvider.System);
            await session.OpenAsync((string reason) => { }, Ct);

            // Off the thread that reads its connection, which a test waiting for the desktop would block.
            await Task.Yield();
            return session;
        }

        public async ValueTask DisposeAsync()
        {
            Service.Dispose();
            Monitors.ForEach(x => x.Dispose());
            await Bus.DisposeAsync();
            await PipeWire.DisposeAsync();
            Directory.Delete(_paths.GetAppDataPath(), recursive: true);
        }
    }
}
