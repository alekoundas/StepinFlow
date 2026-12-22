using Platform.Linux.Models;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;

namespace Platform.Linux.Native
{
    /// <summary>
    /// libstepinflow-screen, the C library beside the backend (stepinflow-screen.c).
    /// The ScreenCast streams through PipeWire, and the monitors and the keymap as Wayland describes them.
    /// </summary>
    internal static partial class NativeScreen
    {
        private const string LIBRARY = "stepinflow-screen";
        private const int TEXT_SIZE = 256;

        public const int STATE_FAILED = -1;
        public const int STATE_CONNECTING = 0;
        public const int STATE_PAUSED = 1;
        public const int STATE_STREAMING = 2;

        [LibraryImport(LIBRARY, EntryPoint = "sflw_screen_open")]
        private static partial nint sflw_screen_open(int fd, byte[] error, int errorSize);

        [LibraryImport(LIBRARY, EntryPoint = "sflw_screen_add_stream")]
        private static partial int sflw_screen_add_stream(nint screen, uint nodeId, int maxFps);

        [LibraryImport(LIBRARY, EntryPoint = "sflw_screen_state")]
        private static partial int sflw_screen_state(nint screen, int index, byte[] error, int errorSize);

        [LibraryImport(LIBRARY, EntryPoint = "sflw_screen_set_active")]
        private static partial void sflw_screen_set_active(nint screen, int active);

        [LibraryImport(LIBRARY, EntryPoint = "sflw_screen_set_max_fps")]
        private static partial int sflw_screen_set_max_fps(nint screen, int maxFps);

        [LibraryImport(LIBRARY, EntryPoint = "sflw_screen_image")]
        private static partial ulong sflw_screen_image(nint screen, int index, out int width, out int height);

        [LibraryImport(LIBRARY, EntryPoint = "sflw_screen_copy")]
        private static partial ulong sflw_screen_copy(nint screen, int index, int x, int y, int width, int height, byte[] destination, long destinationSize);

        [LibraryImport(LIBRARY, EntryPoint = "sflw_screen_cursor")]
        private static partial int sflw_screen_cursor(nint screen, int index, out int x, out int y);

        [LibraryImport(LIBRARY, EntryPoint = "sflw_screen_close")]
        private static partial void sflw_screen_close(nint screen);

        [LibraryImport(LIBRARY, EntryPoint = "sflw_outputs_read")]
        private static partial nint sflw_outputs_read(byte[] error, int errorSize);

        [LibraryImport(LIBRARY, EntryPoint = "sflw_outputs_count")]
        private static partial int sflw_outputs_count(nint outputs);

        [LibraryImport(LIBRARY, EntryPoint = "sflw_outputs_get")]
        private static partial int sflw_outputs_get(nint outputs, int index, byte[] name, int nameSize, byte[] description, int descriptionSize,
            out int logicalX, out int logicalY, out int logicalWidth, out int logicalHeight,
            out int modeWidth, out int modeHeight, out int scale, out int transform);

        [LibraryImport(LIBRARY, EntryPoint = "sflw_outputs_free")]
        private static partial void sflw_outputs_free(nint outputs);

        [LibraryImport(LIBRARY, EntryPoint = "sflw_keymap_read")]
        private static partial nint sflw_keymap_read(byte[] error, int errorSize);

        [LibraryImport(LIBRARY, EntryPoint = "sflw_keymap_free")]
        private static partial void sflw_keymap_free(nint keymap);


        //==================================================
        // Public methods
        //==================================================

        /// <summary>PipeWire through the descriptor OpenPipeWireRemote gave, which stays the caller's. Zero, with the reason, when it fails.</summary>
        public static nint Open(SafeHandle pipeWire, out string error)
        {
            byte[] text = new byte[TEXT_SIZE];
            nint screen = sflw_screen_open((int)pipeWire.DangerousGetHandle(), text, text.Length);
            error = ToText(text);
            return screen;
        }

        /// <summary>The stream's index for the other calls, or -1.</summary>
        public static int AddStream(nint screen, uint nodeId, int maxFps)
        {
            return sflw_screen_add_stream(screen, nodeId, maxFps);
        }

        public static int State(nint screen, int index, out string error)
        {
            byte[] text = new byte[TEXT_SIZE];
            int state = sflw_screen_state(screen, index, text, text.Length);
            error = ToText(text);
            return state;
        }

        public static void SetActive(nint screen, bool isActive)
        {
            sflw_screen_set_active(screen, isActive ? 1 : 0);
        }

        /// <summary>Every stream at most maxFps images a second from now on, by asking for its format again. -1 when one refused.</summary>
        public static int SetMaxFps(nint screen, int maxFps)
        {
            return sflw_screen_set_max_fps(screen, maxFps);
        }

        /// <summary>How many images have come so far, 0 for none, and the newest one's size.</summary>
        public static ulong Image(nint screen, int index, out Size size)
        {
            ulong sequence = sflw_screen_image(screen, index, out int width, out int height);
            size = new Size(width, height);
            return sequence;
        }

        /// <summary>
        /// A rectangle of the newest image, in the stream's pixels, into BGRA rows of
        /// region.Width * 4 bytes. Returns the image's sequence number, 0 when there is none yet.
        /// </summary>
        public static ulong Copy(nint screen, int index, Rectangle region, byte[] destination)
        {
            return sflw_screen_copy(screen, index, region.X, region.Y, region.Width, region.Height, destination, destination.LongLength);
        }

        /// <summary>Where the pointer is on the stream, in its pixels; null when it is not over it.</summary>
        public static Point? Cursor(nint screen, int index)
        {
            if (sflw_screen_cursor(screen, index, out int x, out int y) == 0)
                return null;

            return new Point(x, y);
        }

        public static void Close(nint screen)
        {
            sflw_screen_close(screen);
        }

        /// <summary>The compositor's monitors; null, with the reason, when there is no Wayland display.</summary>
        public static List<WaylandOutput>? ReadOutputs(out string error)
        {
            byte[] text = new byte[TEXT_SIZE];
            nint outputs = sflw_outputs_read(text, text.Length);
            error = ToText(text);

            if (outputs == 0)
                return null;

            try
            {
                List<WaylandOutput> result = new List<WaylandOutput>();
                int count = sflw_outputs_count(outputs);

                for (int i = 0; i < count; i++)
                {
                    byte[] name = new byte[TEXT_SIZE];
                    byte[] description = new byte[TEXT_SIZE];

                    if (sflw_outputs_get(outputs, i, name, name.Length, description, description.Length,
                        out int logicalX, out int logicalY, out int logicalWidth, out int logicalHeight,
                        out int modeWidth, out int modeHeight, out int scale, out int transform) == 0)
                        continue;

                    result.Add(new WaylandOutput
                    {
                        Name = ToText(name),
                        Description = ToText(description),
                        LogicalBounds = new Rectangle(logicalX, logicalY, logicalWidth, logicalHeight),
                        ModeSize = new Size(modeWidth, modeHeight),
                        Scale = scale,
                        Transform = transform,
                    });
                }

                return result;
            }
            finally
            {
                sflw_outputs_free(outputs);
            }
        }

        /// <summary>The compositor's keymap as XKB text, each of the person's layouts in it; null, with the reason, when it gives none.</summary>
        public static string? ReadKeymap(out string error)
        {
            byte[] text = new byte[TEXT_SIZE];
            nint keymap = sflw_keymap_read(text, text.Length);
            error = ToText(text);

            if (keymap == 0)
                return null;

            try
            {
                return Marshal.PtrToStringUTF8(keymap);
            }
            finally
            {
                sflw_keymap_free(keymap);
            }
        }


        //==================================================
        // Private methods
        //==================================================

        private static string ToText(byte[] text)
        {
            int length = Array.IndexOf(text, (byte)0);
            if (length < 0)
                length = text.Length;

            return Encoding.UTF8.GetString(text, 0, length);
        }
    }
}
