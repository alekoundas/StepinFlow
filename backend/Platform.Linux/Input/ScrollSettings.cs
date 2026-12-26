using System.Globalization;

namespace Platform.Linux.Input
{
    /// <summary>
    /// How many lines a notch of the wheel scrolls, where the desktop has a setting for it.
    /// Plasma(KDE) keeps it as WheelScrollLines in kdeglobals' [KDE] group, which Qt applications read.
    /// Older Plasma kept it in kcminputrc's [Mouse] group (*unchecked*). 
    /// GNOME has no such setting, each application decides how far a notch goes.
    /// </summary>
    internal static class ScrollSettings
    {
        /// <summary>The lines a notch scrolls in the signed-in person's settings; null when the desktop has none.</summary>
        public static uint? LinesPerNotch()
        {
            string config = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME") ?? string.Empty;
            if (config.Length == 0)
                config = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config");

            return LinesPerNotch(ReadIfThere(Path.Combine(config, "kdeglobals")), "KDE")
                ?? LinesPerNotch(ReadIfThere(Path.Combine(config, "kcminputrc")), "Mouse");
        }

        /// <summary>WheelScrollLines in one group of a KDE settings file; null when it is not set there.</summary>
        public static uint? LinesPerNotch(string settings, string group)
        {
            bool isInGroup = false;

            foreach (string raw in settings.Split('\n'))
            {
                string line = raw.Trim();
                if (line.StartsWith('['))
                {
                    isInGroup = line == "[" + group + "]";
                    continue;
                }

                int equals = line.IndexOf('=');
                if (!isInGroup || equals < 0 || line[..equals].Trim() != "WheelScrollLines")
                    continue;

                if (uint.TryParse(line[(equals + 1)..].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out uint lines) && lines > 0)
                    return lines;
            }

            return null;
        }


        // ================================================================
        // Private methods
        // ================================================================

        private static string ReadIfThere(string path)
        {
            if (!File.Exists(path))
                return string.Empty;

            return File.ReadAllText(path);
        }
    }
}
