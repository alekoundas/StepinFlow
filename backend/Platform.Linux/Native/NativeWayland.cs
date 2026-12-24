using Platform.Linux.Models;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;

namespace Platform.Linux.Native
{
    /// <summary>
    /// libstepinflow-screen's Wayland half (stepinflow-wayland.c): the monitors and the keymap as
    /// Wayland describes them.
    /// </summary>
    internal static partial class NativeWayland
    {
        private const string LIBRARY = "stepinflow-screen";
        private const int TEXT_SIZE = 256;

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

        /// <summary>The compositor's monitors; null, with the reason, when there is no Wayland display.</summary>
        public static List<WaylandOutput>? ReadOutputs(out string error)
        {
            byte[] text = new byte[TEXT_SIZE];
            nint outputs = sflw_outputs_read(text, text.Length);
            error = Encoding.UTF8.GetString(text).TrimEnd('\0');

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
                        Name = Encoding.UTF8.GetString(name).TrimEnd('\0'),
                        Description = Encoding.UTF8.GetString(description).TrimEnd('\0'),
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
            error = Encoding.UTF8.GetString(text).TrimEnd('\0');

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
    }
}
