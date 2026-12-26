using System.ComponentModel;
using System.Diagnostics;

namespace Platform.Linux.Input
{
    /// <summary>
    /// GNOME's active layout, from the settings GNOME Shell keeps: the input sources the person added, and
    /// the order they last used them in, which GNOME Shell saves each time they switch.
    /// </summary>
    internal sealed class GnomeActiveLayout : IActiveLayout
    {
        // gsettings reads a file, in a few milliseconds.
        private const int GSETTINGS_ANSWERS_WITHIN_MS = 2_000;
        private const string GSETTINGS = "gsettings";

        private const string SCHEMA = "org.gnome.desktop.input-sources";
        private const string SOURCES = "sources";
        private const string LAST_USED = "mru-sources";

        private const string NOT_SAID = "GNOME's settings do not say which keyboard layout is active.";

        // GNOME's keymap holds three of the person's layouts at a time, and the system language's after them.
        private const int LAYOUTS_AT_A_TIME = 3;

        private readonly string _gsettings;

        public GnomeActiveLayout() : this(GSETTINGS)
        {
        }

        /// <summary>For a test, which brings a gsettings of its own.</summary>
        public GnomeActiveLayout(string gsettings)
        {
            _gsettings = gsettings;
        }


        // ================================================================
        // Public methods
        // ================================================================

        // As GNOME Shell picks it when it starts: the last used, where at least two of those used are
        // still there, and otherwise the first. With none of the person's, GNOME types on its own default.
        public int Read()
        {
            string settings = ReadSettings();
            List<string> sources = SourcesIn(settings, SOURCES);
            if (sources.Count == 0)
                return 0;

            List<string> lastUsed = SourcesIn(settings, LAST_USED).Where(sources.Contains).ToList();
            string active = sources[0];
            if (lastUsed.Count > 1)
                active = lastUsed[0];

            return sources.IndexOf(active) % LAYOUTS_AT_A_TIME;
        }


        // ================================================================
        // Private methods
        // ================================================================

        // A line for each setting. Throws why gsettings does not say them.
        private string ReadSettings()
        {
            ProcessStartInfo startInfo = new ProcessStartInfo
            {
                FileName = _gsettings,
                RedirectStandardOutput = true,
                UseShellExecute = false,
            };

            startInfo.ArgumentList.Add("list-recursively");
            startInfo.ArgumentList.Add(SCHEMA);

            try
            {
                using Process process = new Process { StartInfo = startInfo };
                process.Start();

                // Its few lines fit in the pipe, so they are read once the program is over.
                if (!process.WaitForExit(GSETTINGS_ANSWERS_WITHIN_MS))
                {
                    process.Kill();
                    throw new InvalidOperationException(NOT_SAID);
                }

                return process.StandardOutput.ReadToEnd();
            }
            catch (Win32Exception ex)
            {
                throw new InvalidOperationException("gsettings, which reads GNOME's settings, could not start: " + ex.Message);
            }
        }

        // The setting's input sources, each by its kind and name: xkb us. GVariant's text for them is
        // [('xkb', 'us'), ('ibus', 'anthy')], and @a(ss) [] for none, so each second part is a kind or a name.
        private static List<string> SourcesIn(string settings, string key)
        {
            string start = $"{SCHEMA} {key} ";
            string? line = settings.Split('\n').FirstOrDefault(x => x.StartsWith(start, StringComparison.Ordinal));
            if (line == null)
                throw new InvalidOperationException(NOT_SAID);

            string[] parts = line.Split('\'');
            List<string> sources = new List<string>();
            for (int i = 1; i + 2 < parts.Length; i += 4)
                sources.Add(parts[i] + " " + parts[i + 2]);

            return sources;
        }
    }
}
