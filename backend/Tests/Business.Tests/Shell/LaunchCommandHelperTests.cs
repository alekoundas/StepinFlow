using Business.Shell;
using Business.Tests.Fakes;

namespace Business.Tests.Shell
{
    /// <summary>
    /// What an area is started by, from the program an open window of it belongs to. A Steam game
    /// is started through Steam, found from the library the program sits in.
    /// </summary>
    public sealed class LaunchCommandHelperTests : IDisposable
    {
        private const string MANIFEST = "\"AppState\"\n{\n\t\"appid\"\t\t\"1013320\"\n\t\"name\"\t\t\"Firestone Idle RPG\"\n\t\"installdir\"\t\t\"Firestone\"\n\t\"UserConfig\"\n\t{\n\t\t\"appid\"\t\t\"1\"\n\t}\n}\n";

        private readonly string _folder = Path.Combine(Path.GetTempPath(), "sflw-launch-" + Guid.NewGuid().ToString("N")[..8]);

        public void Dispose()
        {
            if (Directory.Exists(_folder))
                Directory.Delete(_folder, recursive: true);
        }

        [Fact]
        public void A_program_is_started_as_it_is()
        {
            LaunchCommandHelper.Of(@"C:\Tools\app.exe").ShouldBe(@"C:\Tools\app.exe");
        }

        [Fact]
        public void A_program_with_a_space_in_its_path_is_quoted()
        {
            LaunchCommandHelper.Of(@"C:\Program Files\App\app.exe").ShouldBe("\"C:\\Program Files\\App\\app.exe\"");
        }

        [Fact]
        public void A_game_in_a_steam_library_is_started_through_steam()
        {
            string program = Library(manifest: MANIFEST, "Firestone", "bin", "Firestone.exe");

            LaunchCommandHelper.Of(program).ShouldBe("steam://rungameid/1013320");
        }

        // The id belongs to whichever manifest names the folder, not to the first one there.
        [Fact]
        public void The_manifest_naming_its_folder_gives_the_id()
        {
            string program = Library(manifest: MANIFEST.Replace("Firestone\"", "Other\"", StringComparison.Ordinal), "Firestone", "Firestone.exe");
            File.WriteAllText(Path.Combine(_folder, "steamapps", "appmanifest_7.acf"), MANIFEST.Replace("1013320", "7", StringComparison.Ordinal));

            LaunchCommandHelper.Of(program).ShouldBe("steam://rungameid/7");
        }

        [Fact]
        public void A_game_no_manifest_names_is_started_by_its_program()
        {
            string program = Library(manifest: null, "Firestone", "Firestone.exe");

            LaunchCommandHelper.Of(program).ShouldBe(program.Contains(' ', StringComparison.Ordinal) ? $"\"{program}\"" : program);
        }

        // Proton's program, in Steam's library, would give Proton's id, and a Flatpak Steam's launcher Steam.
        [Fact]
        public void A_process_steam_started_a_game_as_is_started_by_its_game_first()
        {
            FakeProcessService processes = new FakeProcessService();
            processes.SteamGames[7] = "1013320";
            processes.Launchers[7] = "/var/lib/flatpak/exports/bin/com.valvesoftware.Steam";
            processes.ExecutablePaths[7] = "/home/me/.steam/steam/steamapps/common/Proton 9.0/files/bin/wine64-preloader";

            LaunchCommandHelper.OfProcess(processes, 7).ShouldBe("steam://rungameid/1013320");
        }

        [Fact]
        public void A_process_of_a_packaged_app_is_started_by_its_launcher()
        {
            FakeProcessService processes = new FakeProcessService();
            processes.Launchers[7] = "/snap/bin/firefox";
            processes.Launchers[8] = "/home/me/My Apps/App.AppImage";
            processes.ExecutablePaths[7] = "/snap/firefox/7423/usr/lib/firefox/firefox";

            LaunchCommandHelper.OfProcess(processes, 7).ShouldBe("/snap/bin/firefox");
            LaunchCommandHelper.OfProcess(processes, 8).ShouldBe("\"/home/me/My Apps/App.AppImage\"");
        }

        [Fact]
        public void Any_other_process_is_started_by_its_program_and_one_that_will_not_say_by_nothing()
        {
            FakeProcessService processes = new FakeProcessService();
            processes.ExecutablePaths[7] = @"C:\Program Files\App\app.exe";

            LaunchCommandHelper.OfProcess(processes, 7).ShouldBe("\"C:\\Program Files\\App\\app.exe\"");
            LaunchCommandHelper.OfProcess(processes, 8).ShouldBeNull();
        }


        // ================================================================
        // Private methods
        // ================================================================

        // <folder>\steamapps\common\<path>, the program file at its end.
        private string Library(string? manifest, params string[] path)
        {
            string steamApps = Path.Combine(_folder, "steamapps");
            string program = Path.Combine([steamApps, "common", .. path]);

            Directory.CreateDirectory(Path.GetDirectoryName(program)!);
            File.WriteAllText(program, "");

            if (manifest != null)
                File.WriteAllText(Path.Combine(steamApps, "appmanifest_1013320.acf"), manifest);

            return program;
        }
    }
}
