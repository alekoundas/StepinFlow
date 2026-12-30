using Microsoft.Win32.SafeHandles;
using Platform.Linux.Tests.Native;
using System.Buffers.Binary;
using System.Net.Sockets;
using System.Text;

namespace Platform.Linux.Tests.Wayland
{
    /// <summary>
    /// Stands in for the desktop's Wayland compositor, on a socket of its own: it tells its monitors and
    /// hands over its keymap. A request it does not have ends the connection with an error, as on a real one.
    /// </summary>
    public sealed class FakeCompositor : IAsyncDisposable
    {
        private const uint DISPLAY = 1;
        private const int HEADER_SIZE = 8;

        private const int CURRENT_MODE = 1;
        private const int KEYBOARD = 2;
        private const int NO_KEYMAP = 0;
        private const int XKB_KEYMAP = 1;

        // Wayland numbers each interface's requests, and its events, by their order in the protocol.
        private static readonly Dictionary<string, string[]> REQUESTS = new Dictionary<string, string[]>
        {
            ["wl_display"] = ["sync", "get_registry"],
            ["wl_registry"] = ["bind"],
            ["wl_output"] = ["release"],
            ["zxdg_output_manager_v1"] = ["destroy", "get_xdg_output"],
            ["zxdg_output_v1"] = ["destroy"],
            ["wl_seat"] = ["get_pointer", "get_keyboard", "get_touch", "release"],
            ["wl_keyboard"] = ["release"],
        };

        private static readonly Dictionary<string, string[]> EVENTS = new Dictionary<string, string[]>
        {
            ["wl_display"] = ["error", "delete_id"],
            ["wl_callback"] = ["done"],
            ["wl_registry"] = ["global", "global_remove"],
            ["wl_output"] = ["geometry", "mode", "done", "scale", "name", "description"],
            ["zxdg_output_v1"] = ["logical_position", "logical_size", "done", "name", "description"],
            ["wl_seat"] = ["capabilities", "name"],
            ["wl_keyboard"] = ["keymap", "enter", "leave", "key", "modifiers", "repeat_info"],
        };

        private readonly string _folder = Directory.CreateTempSubdirectory("sflw-wayland-").FullName;
        private readonly Socket _listener = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        private readonly CancellationTokenSource _closing = new CancellationTokenSource();
        private readonly ITestOutputHelper? _output = TestContext.Current.TestOutputHelper;
        private readonly Task _serving;

        private FakeCompositor(TestEnvironment environment)
        {
            string socket = Path.Combine(_folder, "wayland-0");
            _listener.Bind(new UnixDomainSocketEndPoint(socket));
            _listener.Listen();
            environment.Set("WAYLAND_DISPLAY", socket);
            _serving = Task.Run(ServeAsync);
        }

        public List<FakeOutput> Outputs { get; } = new List<FakeOutput>();

        /// <summary>The newest version it has of each part. Zero where it has none.</summary>
        public int OutputVersion { get; set; } = 4;
        public int XdgOutputVersion { get; set; } = 3;
        public int SeatVersion { get; set; } = 8;

        public bool HasKeyboard { get; set; } = true;

        /// <summary>Null where it leaves the keys to each program.</summary>
        public string? Keymap { get; set; }

        /// <summary>Whether the keymap's file ends with a zero byte, as GNOME's and KDE's do.</summary>
        public bool EndsKeymap { get; set; } = true;

        /// <summary>After how many requests it goes away.</summary>
        public int LeavesAfter { get; set; } = int.MaxValue;

        /// <summary>How often a program has come to it.</summary>
        public int Visits { get; private set; }

        /// <summary>From here on it is the desktop the environment names. Skips the test on Windows.</summary>
        public static FakeCompositor Start(TestEnvironment environment)
        {
            Assert.SkipUnless(OperatingSystem.IsLinux(), "Only Linux has Wayland.");
            return new FakeCompositor(environment);
        }

        public async ValueTask DisposeAsync()
        {
            await _closing.CancelAsync();
            await _serving;
            _listener.Dispose();
            _closing.Dispose();
            Directory.Delete(_folder, recursive: true);
        }


        // ================================================================
        // Private methods
        // ================================================================

        private async Task ServeAsync()
        {
            try
            {
                while (true)
                {
                    using Socket client = await _listener.AcceptAsync(_closing.Token);
                    Visits++;
                    try
                    {
                        await AnswerAsync(client);
                    }
                    catch (IOException)
                    {
                        // It left with some of the answers unread.
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // Closed.
            }
        }

        private async Task AnswerAsync(Socket client)
        {
            Dictionary<uint, Part> parts = new Dictionary<uint, Part> { [DISPLAY] = new Part(DISPLAY, "wl_display", 1) };
            using NetworkStream requests = new NetworkStream(client);
            byte[] header = new byte[HEADER_SIZE];

            for (int answered = 0; answered < LeavesAfter; answered++)
            {
                if (await requests.ReadAtLeastAsync(header, HEADER_SIZE, throwOnEndOfStream: false, _closing.Token) < HEADER_SIZE)
                    return;

                uint sizeAndRequest = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(4));
                byte[] arguments = new byte[(sizeAndRequest >> 16) - HEADER_SIZE];
                await requests.ReadExactlyAsync(arguments, _closing.Token);

                Part asked = parts[BinaryPrimitives.ReadUInt32LittleEndian(header)];
                string request = asked.Interface + "." + REQUESTS[asked.Interface][sizeAndRequest & 0xffff];
                string? refusal = Answer(client, parts, asked, request, arguments);
                if (refusal != null)
                {
                    _output?.WriteLine($"Refused {request}: {refusal}");
                    Send(client, parts[DISPLAY], "error", asked.Id, 0, refusal);
                    return;
                }
            }
        }

        // Why it refuses the request; null where it does not.
        private string? Answer(Socket client, Dictionary<uint, Part> parts, Part asked, string request, byte[] arguments)
        {
            switch (request)
            {
                case "wl_display.sync":
                    uint callback = Number(arguments, 0);
                    Send(client, new Part(callback, "wl_callback", 1), "done", 0);
                    Send(client, asked, "delete_id", callback);
                    return null;

                case "wl_display.get_registry":
                    Part registry = Add(parts, Number(arguments, 0), "wl_registry", 1);
                    foreach (Global global in Globals())
                        Send(client, registry, "global", global.Name, global.Interface, global.Version);
                    return null;

                case "wl_registry.bind":
                    return Bind(client, parts, arguments);

                case "zxdg_output_manager_v1.get_xdg_output":
                    Part xdgOutput = Add(parts, Number(arguments, 0), "zxdg_output_v1", asked.Version);
                    xdgOutput.Output = parts[Number(arguments, 1)].Output;
                    DescribeXdgOutput(client, xdgOutput, xdgOutput.Output!);
                    return null;

                case "wl_seat.get_keyboard":
                    if (!HasKeyboard)
                        return "the seat never had a keyboard";
                    HandOverKeymap(client, Add(parts, Number(arguments, 0), "wl_keyboard", asked.Version));
                    return null;

                default:
                    return "it is not needed for what StepinFlow reads";
            }
        }

        // What it has, each with the number it is asked for by.
        private List<Global> Globals()
        {
            List<Global> globals = new List<Global>();
            if (SeatVersion > 0)
                globals.Add(new Global(1, "wl_seat", SeatVersion, null));

            globals.Add(new Global(2, "wl_compositor", 6, null));
            if (XdgOutputVersion > 0)
                globals.Add(new Global(3, "zxdg_output_manager_v1", XdgOutputVersion, null));

            foreach (FakeOutput output in Outputs)
                globals.Add(new Global((uint)globals.Count + 10, "wl_output", OutputVersion, output));

            return globals;
        }

        // Number, interface, version and the new part's id.
        private string? Bind(Socket client, Dictionary<uint, Part> parts, byte[] arguments)
        {
            Global? global = Globals().Find(x => x.Name == Number(arguments, 0));
            int version = (int)Number(arguments, arguments.Length / 4 - 2);
            if (global == null || version > global.Version)
                return $"there is no version {version} of it";

            Part part = Add(parts, Number(arguments, arguments.Length / 4 - 1), global.Interface, version);
            part.Output = global.Output;

            if (part.Output != null)
                DescribeOutput(client, part, part.Output);
            else if (part.Interface == "wl_seat")
                DescribeSeat(client, part);

            return null;
        }

        private static void DescribeOutput(Socket client, Part part, FakeOutput output)
        {
            Send(client, part, "geometry", output.Place.X, output.Place.Y, 597, 336, 0, "Dell Inc.", "DELL U2720Q", output.Transform);
            Send(client, part, "mode", CURRENT_MODE, output.Mode.Width, output.Mode.Height, 60_000);
            Send(client, part, "mode", 0, 640, 480, 60_000);

            if (part.Version >= 4)
            {
                Send(client, part, "name", output.Name);
                Send(client, part, "description", output.Description);
            }
            if (part.Version >= 2)
            {
                Send(client, part, "scale", output.Scale);
                Send(client, part, "done");
            }
        }

        private static void DescribeXdgOutput(Socket client, Part part, FakeOutput output)
        {
            Send(client, part, "logical_position", output.Logical.X, output.Logical.Y);
            Send(client, part, "logical_size", output.Logical.Width, output.Logical.Height);

            if (part.Version >= 2)
            {
                Send(client, part, "name", output.Name);
                Send(client, part, "description", output.Description);
            }
            if (part.Version <= 2)
                Send(client, part, "done");
        }

        private void DescribeSeat(Socket client, Part part)
        {
            if (part.Version >= 2)
                Send(client, part, "name", "seat0");

            Send(client, part, "capabilities", HasKeyboard ? KEYBOARD : 0);
        }

        private void HandOverKeymap(Socket client, Part keyboard)
        {
            string path = Path.Combine(_folder, "keymap");
            byte[] keymap = Encoding.UTF8.GetBytes(Keymap + (EndsKeymap ? "\0" : string.Empty));
            File.WriteAllBytes(path, keymap);

            using SafeFileHandle file = File.OpenHandle(path);
            NativeSocket.Send(client, Message(keyboard, "keymap", Keymap == null ? NO_KEYMAP : XKB_KEYMAP, keymap.Length), file);

            if (keyboard.Version >= 4)
                Send(client, keyboard, "repeat_info", 25, 600);
        }

        private static Part Add(Dictionary<uint, Part> parts, uint id, string @interface, int version)
        {
            Part part = new Part(id, @interface, version);
            parts[id] = part;
            return part;
        }

        private static uint Number(byte[] arguments, int place)
        {
            return BinaryPrimitives.ReadUInt32LittleEndian(arguments.AsSpan(place * 4));
        }

        private static void Send(Socket client, Part from, string name, params object[] arguments)
        {
            try
            {
                client.Send(Message(from, name, arguments));
            }
            catch (SocketException)
            {
                // It has left.
            }
        }

        // The part it is from, its size and number, and its arguments, each on a multiple of four bytes.
        private static byte[] Message(Part from, string name, params object[] arguments)
        {
            using MemoryStream message = new MemoryStream();
            using BinaryWriter writer = new BinaryWriter(message);
            writer.Write(from.Id);
            writer.Write(0);

            foreach (object argument in arguments)
            {
                if (argument is string text)
                {
                    byte[] bytes = Encoding.UTF8.GetBytes(text + "\0");
                    writer.Write(bytes.Length);
                    writer.Write(bytes);
                    writer.Write(new byte[(4 - bytes.Length % 4) % 4]);
                }
                else if (argument is uint id)
                {
                    writer.Write(id);
                }
                else
                {
                    writer.Write((int)argument);
                }
            }

            byte[] whole = message.ToArray();
            BinaryPrimitives.WriteInt32LittleEndian(whole.AsSpan(4), whole.Length << 16 | Array.IndexOf(EVENTS[from.Interface], name));
            return whole;
        }


        // ================================================================
        // Private types
        // ================================================================

        // What a program has of the compositor, by the id the program gave it.
        private sealed class Part
        {
            public Part(uint id, string @interface, int version)
            {
                Id = id;
                Interface = @interface;
                Version = version;
            }

            public uint Id { get; }
            public string Interface { get; }
            public int Version { get; }
            public FakeOutput? Output { get; set; }
        }

        private sealed record Global(uint Name, string Interface, int Version, FakeOutput? Output);
    }
}
