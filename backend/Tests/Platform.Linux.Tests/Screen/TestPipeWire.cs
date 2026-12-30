using System.Net.Sockets;
using System.Runtime.InteropServices;
using Core.Models.Business;
using Platform.Linux.Processes;
using Platform.Linux.Shell;
using static Tests.Shared.TestToken;

namespace Platform.Linux.Tests.Screen
{
    /// <summary>
    /// A PipeWire of the test's own, which passes on what the monitors show, so nothing is asked of the PC's.
    /// </summary>
    internal sealed class TestPipeWire : IAsyncDisposable
    {
        // What passes pictures on, and nothing that looks for a sound card or a camera.
        private const string CONFIG = """
            context.properties = {
                core.daemon = true
                core.name = pipewire-0
                support.dbus = false
            }
            context.spa-libs = {
                support.* = support/libspa-support
            }
            context.modules = [
                { name = libpipewire-module-protocol-native }
                { name = libpipewire-module-access }
                { name = libpipewire-module-client-node }
                { name = libpipewire-module-adapter }
                { name = libpipewire-module-link-factory }
            ]
            """;

        private static readonly TimeSpan LONG_ENOUGH = TimeSpan.FromSeconds(10);

        private readonly string _folder;
        private readonly string _processId;
        private readonly List<Socket> _connections = new List<Socket>();
        private bool _isGone;

        private TestPipeWire(string folder, string processId)
        {
            _folder = folder;
            _processId = processId;
            SocketPath = Path.Combine(folder, "pipewire-0");
        }

        public string SocketPath { get; }

        public static void SkipUnlessInstalled()
        {
            Assert.SkipUnless(OperatingSystem.IsLinux() && ProgramFinder.Find("pipewire") != null, "Only where PipeWire is installed, as on a Linux desktop.");
        }

        /// <summary>Skips the test where PipeWire is not installed, as on Windows.</summary>
        public static async Task<TestPipeWire> StartAsync()
        {
            SkipUnlessInstalled();
            string folder = Directory.CreateTempSubdirectory("sflw-pipewire-").FullName;
            await File.WriteAllTextAsync(Path.Combine(folder, "test.conf"), CONFIG, Ct);

            // Into the background, its socket in that folder too, saying its process id.
            ShellOutput started = await new ShellService().ExecuteAsync($"PIPEWIRE_RUNTIME_DIR={folder} pipewire -c {folder}/test.conf > {folder}/log 2>&1 & echo $!", string.Empty, CancellationToken.None);
            TestPipeWire pipeWire = new TestPipeWire(folder, started.StandardOutput.Trim());

            SpinWait.SpinUntil(pipeWire.IsListening, LONG_ENOUGH).ShouldBeTrue(await File.ReadAllTextAsync(Path.Combine(folder, "log"), Ct));
            return pipeWire;
        }

        /// <summary>A new connection to it, as the desktop hands one over. Whoever takes it closes it.</summary>
        public SafeHandle Connect()
        {
            Socket connection = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            connection.Connect(new UnixDomainSocketEndPoint(SocketPath));

            // Kept, as .NET closes the connection of a socket nobody holds.
            _connections.Add(connection);
            return connection.SafeHandle;
        }

        /// <summary>How many are connected to it, each monitor among them.</summary>
        public int Connections()
        {
            // Its state, 03 once connected, and its path are the sixth and the eighth of a line.
            return File.ReadLines("/proc/net/unix")
                .Select(x => x.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                .Count(x => x.Length == 8 && x[5] == "03" && x[7] == SocketPath);
        }

        /// <summary>Everyone on it is cut off at once.</summary>
        public async Task CrashAsync()
        {
            await EndAsync("KILL");
        }

        public async ValueTask DisposeAsync()
        {
            if (!_isGone)
                await EndAsync("TERM");

            _connections.ForEach(x => x.Dispose());
            Directory.Delete(_folder, recursive: true);
        }


        // ================================================================
        // Private methods
        // ================================================================

        // Its socket is there a moment before it answers on it.
        private bool IsListening()
        {
            try
            {
                Connect().Dispose();
                return true;
            }
            catch (SocketException)
            {
                return false;
            }
        }

        // Until it is gone, so nothing of it is left in the folder.
        private async Task EndAsync(string signal)
        {
            _isGone = true;
            await new ShellService().ExecuteAsync($"kill -{signal} {_processId}; tail --pid={_processId} -s 0.01 -f /dev/null", string.Empty, CancellationToken.None);
        }
    }
}
