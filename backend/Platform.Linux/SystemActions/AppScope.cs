using System.Globalization;
using System.Text;

namespace Platform.Linux.SystemActions
{
    /// <summary>
    /// The packaged app a process's systemd scope names. Snap starts each app in
    /// snap.firefox.firefox-&lt;uuid&gt;.scope and Flatpak in app-flatpak-org.mozilla.firefox-1234.scope,
    /// and what an app starts stays in its scope.
    /// </summary>
    public static class AppScope
    {
        private const string SNAP = "snap.";
        private const string FLATPAK = "app-flatpak-";
        private const string SCOPE = ".scope";

        // A uuid's length, 0f8e6d2c-4b1a-4c3e-9d7f-1a2b3c4d5e6f.
        private const int UUID_LENGTH = 36;


        // ================================================================
        // Public methods
        // ================================================================

        /// <summary>The scope's unit, the last part of a process's cgroup line: 0::/user.slice/.../app-gnome-firefox-1234.scope.</summary>
        public static string? UnitOf(string cgroup)
        {
            string[] lines = cgroup.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            foreach (string line in lines)
            {
                // The unified hierarchy's, the only one on a systemd of this decade.
                if (line.StartsWith("0::", StringComparison.Ordinal))
                    return line[(line.LastIndexOf('/') + 1)..].Trim();
            }

            return null;
        }

        /// <summary>
        /// The command Snap's launchers folder has for the app, as snapd names it: the snap's name when
        /// the app has it, firefox, else both with a dot between, libreoffice.writer. Null for any unit
        /// but a Snap app's, snap.&lt;snap&gt;.&lt;app&gt;-&lt;uuid&gt;.scope, or with a dot before the uuid as older
        /// snapd wrote it.
        /// </summary>
        public static string? SnapCommandOf(string unit)
        {
            if (!unit.StartsWith(SNAP, StringComparison.Ordinal) || !unit.EndsWith(SCOPE, StringComparison.Ordinal))
                return null;

            string named = unit[SNAP.Length..^SCOPE.Length];
            if (named.Length < UUID_LENGTH + 4 || !Guid.TryParseExact(named[^UUID_LENGTH..], "D", out _))
                return null;

            char before = named[^(UUID_LENGTH + 1)];
            if (before != '-' && before != '.')
                return null;

            // A hook's, snap.<snap>.hook.<hook>, is no app.
            string[] snapAndApp = named[..^(UUID_LENGTH + 1)].Split('.');
            if (snapAndApp.Length != 2 || snapAndApp[0].Length == 0 || snapAndApp[1].Length == 0)
                return null;

            // A second install of a snap is <snap>_<key>, and its app keeps the snap's own name.
            string snap = snapAndApp[0];
            string app = snapAndApp[1];
            if (app == snap.Split('_')[0])
                return snap;

            return $"{snap}.{app}";
        }

        /// <summary>The Flatpak app's id, org.mozilla.firefox. Null for any unit but its, app-flatpak-&lt;id&gt;-&lt;number&gt;.scope.</summary>
        public static string? FlatpakIdOf(string unit)
        {
            if (!unit.StartsWith(FLATPAK, StringComparison.Ordinal) || !unit.EndsWith(SCOPE, StringComparison.Ordinal))
                return null;

            string named = unit[FLATPAK.Length..^SCOPE.Length];
            int number = named.LastIndexOf('-');
            if (number <= 0 || number == named.Length - 1 || !named[(number + 1)..].All(char.IsAsciiDigit))
                return null;

            return Unescaped(named[..number]);
        }


        // ================================================================
        // Private methods
        // ================================================================

        // systemd's \xNN.
        private static string Unescaped(string name)
        {
            StringBuilder unescaped = new StringBuilder();

            for (int index = 0; index < name.Length; index++)
            {
                if (name[index] == '\\' && index + 3 < name.Length && name[index + 1] == 'x'
                    && int.TryParse(name.AsSpan(index + 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int code))
                {
                    unescaped.Append((char)code);
                    index += 3;
                    continue;
                }

                unescaped.Append(name[index]);
            }

            return unescaped.ToString();
        }
    }
}
