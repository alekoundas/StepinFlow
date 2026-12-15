using Core.Models.Business;
using Platform.Linux.Shell;

namespace Platform.Linux.Tests.DBus
{
    /// <summary>A D-Bus bus of the test's own, so nothing it asks reaches the PC.</summary>
    public sealed class TestBus : IAsyncDisposable
    {
        private readonly string _processId;

        private TestBus(string address, string processId)
        {
            _processId = processId;
            Address = address;
        }

        public string Address { get; }

        /// <summary>Skips the test where no bus can be made for it, as on Windows.</summary>
        public static async Task<TestBus> StartAsync()
        {
            Assert.SkipUnless(File.Exists("/usr/bin/dbus-daemon"), "Only where dbus-daemon is installed, as on Linux.");

            // Into the background, saying its address and its process id on a line each.
            ShellOutput bus = await new ShellService().ExecuteAsync("dbus-daemon --session --fork --print-address=1 --print-pid=1", string.Empty, CancellationToken.None);
            string[] lines = bus.StandardOutput.Split('\n');

            return new TestBus(lines[0], lines[1]);
        }

        public async ValueTask DisposeAsync()
        {
            await new ShellService().ExecuteAsync($"kill {_processId}", string.Empty, CancellationToken.None);
        }
    }
}
