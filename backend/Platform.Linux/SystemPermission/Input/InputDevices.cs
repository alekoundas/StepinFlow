using System.Globalization;
using Microsoft.Win32.SafeHandles;

namespace Platform.Linux.SystemPermission.Input
{
    /// <summary>
    /// The input devices, as the kernel lists them in /dev/input and describes them in sysfs.
    /// </summary>
    public static class InputDevices
    {
        private const string DEVICES_FOLDER = "/dev/input";
        private const string SYSFS_FOLDER = "/sys/class/input";

        // Every key from Esc to D: what udev's input_id calls a full keyboard. Not bit 0, KEY_RESERVED.
        private const ulong FULL_KEYBOARD_KEYS = 0xFFFFFFFE;


        // ================================================================
        // Public methods
        // ================================================================

        /// <summary>
        /// Whether a full keyboard opens for reading: what listening needs, and what StepinFlow's
        /// rule gives. A gamepad with a key or two opens for the person anyway, so it does not count.
        /// </summary>
        public static bool KeyboardOpens()
        {
            if (!Directory.Exists(SYSFS_FOLDER))
                return false;

            foreach (string folder in Directory.EnumerateDirectories(SYSFS_FOLDER, "event*"))
            {
                string keys = ReadOrEmpty(Path.Combine(folder, "device", "capabilities", "key"));
                if (IsFullKeyboard(keys) && Opens(Path.Combine(DEVICES_FOLDER, Path.GetFileName(folder))))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Whether a device's keys, as sysfs writes them, are a full keyboard's. Sysfs writes the
        /// key bitmap as hexadecimal words, the lowest last.
        /// </summary>
        public static bool IsFullKeyboard(string keys)
        {
            string[] words = keys.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (words.Length == 0)
                return false;

            if (!ulong.TryParse(words[^1], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out ulong lowest))
                return false;

            return (lowest & FULL_KEYBOARD_KEYS) == FULL_KEYBOARD_KEYS;
        }


        // ================================================================
        // Private methods
        // ================================================================

        // Opened and closed at once: opening reads nothing and takes the device from no one.
        private static bool Opens(string path)
        {
            try
            {
                using SafeFileHandle handle = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                return true;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
            catch (IOException)
            {
                return false;
            }
        }

        private static string ReadOrEmpty(string path)
        {
            try
            {
                return File.ReadAllText(path);
            }
            catch (UnauthorizedAccessException)
            {
                return string.Empty;
            }
            catch (IOException)
            {
                return string.Empty;
            }
        }
    }
}
