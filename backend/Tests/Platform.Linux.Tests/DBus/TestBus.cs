using Core.Models.Business;
using Platform.Linux.Shell;

namespace Platform.Linux.Tests.DBus
{
    /// <summary>A D-Bus bus of the test's own, so nothing it asks reaches the PC.</summary>
    public sealed class TestBus : IAsyncDisposable
    {
        // A session's own, but that it starts no program that is installed on the PC.
        private const string CONFIG = """
            <busconfig>
              <type>session</type>
              <listen>unix:tmpdir=/tmp</listen>
              <servicedir>services</servicedir>
              <policy context="default">
                <allow send_destination="*" eavesdrop="true"/>
                <allow eavesdrop="true"/>
                <allow own="*"/>
              </policy>
            </busconfig>
            """;

        private readonly string _folder;
        private readonly string _processId;
        private bool _isGone;

        private TestBus(string folder, string address, string processId)
        {
            _folder = folder;
            _processId = processId;
            Address = address;
        }

        public string Address { get; }

        /// <summary>Skips the test where no bus can be made for it, as on Windows. Without an address it takes one of its own.</summary>
        public static async Task<TestBus> StartAsync(string? address = null)
        {
            Assert.SkipUnless(File.Exists("/usr/bin/dbus-daemon"), "Only where dbus-daemon is installed, as on Linux.");

            string folder = Directory.CreateTempSubdirectory("sflw-bus-").FullName;
            Directory.CreateDirectory(Path.Combine(folder, "services"));
            await File.WriteAllTextAsync(Path.Combine(folder, "bus.conf"), CONFIG, CancellationToken.None);

            string at = string.Empty;
            if (address != null)
                at = $"--address={address}";

            // Into the background, saying its address and its process id on a line each.
            ShellOutput bus = await new ShellService().ExecuteAsync($"dbus-daemon --config-file={folder}/bus.conf --fork --print-address=1 --print-pid=1 {at}", string.Empty, CancellationToken.None);
            string[] lines = bus.StandardOutput.Split('\n');

            return new TestBus(folder, lines[0], lines[1]);
        }

        /// <summary>
        /// A service that is installed and not there yet, so the first call to it starts its program and waits
        /// until someone has its name. All that program does is make the file whose path this gives.
        /// </summary>
        public string Install(string service)
        {
            string started = Path.Combine(_folder, "started");
            File.WriteAllText(Path.Combine(_folder, "services", service + ".service"), $"[D-BUS Service]\nName={service}\nExec=/bin/touch {started}\n");
            return started;
        }

        /// <summary>Everyone on it is cut off at once, and nobody is told who went first.</summary>
        public async Task CrashAsync()
        {
            await EndAsync("KILL");
        }

        public async ValueTask DisposeAsync()
        {
            if (!_isGone)
                await EndAsync("TERM");

            Directory.Delete(_folder, recursive: true);
        }


        // ================================================================
        // Private methods
        // ================================================================

        // Until it is gone, as it takes its address with it, which the next test's may have by then.
        private async Task EndAsync(string signal)
        {
            _isGone = true;
            await new ShellService().ExecuteAsync($"kill -{signal} {_processId}; tail --pid={_processId} -s 0.01 -f /dev/null", string.Empty, CancellationToken.None);
        }
    }
}
