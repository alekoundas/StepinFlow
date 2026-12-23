using Core.Helpers;

namespace Platform.Linux.SystemActions
{
    /// <summary>
    /// What starts a process's app again. For a packaged app its program's path would not: an
    /// AppImage's program runs from a folder that goes when it quits, a Snap's from one named by its
    /// revision, and a Flatpak's path is the one inside its sandbox.
    /// </summary>
    public static class LauncherFinder
    {
        // Steam's, in the environment of each game it starts.
        private const string STEAM_GAME = "SteamAppId";

        // An AppImage's file and the folder it runs its program from, in that program's environment.
        private const string APP_IMAGE = "APPIMAGE";
        private const string APP_IMAGE_FOLDER = "APPDIR";

        // Where Snap mounts each snap, Ubuntu's and then Fedora's, each with its launchers in bin.
        private static readonly string[] SNAP_FOLDERS = ["/snap", "/var/lib/snapd/snap"];


        // ================================================================
        // Public methods
        // ================================================================

        /// <summary>Its Steam game's link, its package's launcher, or its program's file. Null when none can be read.</summary>
        public static string? Find(ProcessTable processes, int processId)
        {
            // First: a game under Proton executes Proton's program, and one from a Snap or Flatpak
            // Steam runs in Steam's package.
            string? game = SteamGameOf(processes, processId);
            if (game != null)
                return CommandLineHelper.STEAM_GAME_LINK + game;

            string? program = processes.ProgramOf(processId);
            if (program == null)
                return null;

            string? launcher = AppImageOf(processes, processId, program) ?? PackageLauncherOf(processes, processId, program);
            if (launcher != null && File.Exists(launcher))
                return launcher;

            // A Flatpak's is the path inside its sandbox, where nothing outside can start it.
            if (!File.Exists(program))
                return null;

            return program;
        }


        // ================================================================
        // Private methods
        // ================================================================

        private static string? SteamGameOf(ProcessTable processes, int processId)
        {
            string? game = processes.VariableOf(processId, STEAM_GAME);
            if (string.IsNullOrEmpty(game) || game == "0" || !game.All(char.IsAsciiDigit))
                return null;

            return game;
        }

        // What an AppImage's program starts gets both variables too, from a folder not the AppImage's.
        private static string? AppImageOf(ProcessTable processes, int processId, string program)
        {
            string? folder = processes.VariableOf(processId, APP_IMAGE_FOLDER);
            if (folder == null || !program.StartsWith(folder.TrimEnd('/') + "/", StringComparison.Ordinal))
                return null;

            return processes.VariableOf(processId, APP_IMAGE);
        }

        private static string? PackageLauncherOf(ProcessTable processes, int processId, string program)
        {
            string? unit = AppScope.UnitOf(processes.CgroupOf(processId));
            if (unit == null)
                return null;

            string? snapCommand = AppScope.SnapCommandOf(unit);
            if (snapCommand != null)
                return SnapLauncherOf(snapCommand, program);

            string? flatpak = AppScope.FlatpakIdOf(unit);
            if (flatpak != null)
                return FlatpakLauncherOf(flatpak);

            return null;
        }

        // A classic snap's scope also holds the system's programs it starts, which its launcher does not.
        private static string? SnapLauncherOf(string command, string program)
        {
            // The command is the snap's name, or the snap's and its app's with a dot between.
            string snap = command.Split('.')[0];
            if (!SNAP_FOLDERS.Any(x => program.StartsWith($"{x}/{snap}/", StringComparison.Ordinal)))
                return null;

            foreach (string folder in SNAP_FOLDERS)
            {
                string launcher = $"{folder}/bin/{command}";
                if (File.Exists(launcher))
                    return launcher;
            }

            return null;
        }

        // The person's own installation's, else the system's.
        private static string? FlatpakLauncherOf(string id)
        {
            string dataHome = Environment.GetEnvironmentVariable("XDG_DATA_HOME") ?? string.Empty;
            if (dataHome.Length == 0)
                dataHome = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share");

            string[] installations = [Path.Combine(dataHome, "flatpak"), "/var/lib/flatpak"];
            foreach (string installation in installations)
            {
                string launcher = Path.Combine(installation, "exports", "bin", id);
                if (File.Exists(launcher))
                    return launcher;
            }

            return null;
        }
    }
}
