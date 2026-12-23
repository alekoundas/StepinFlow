using Platform.Linux.SystemActions;
using System.Globalization;

namespace Platform.Linux.Tests.SystemActions
{
    /// <summary>
    /// Over a folder laid out as /proc is, with one process in it that is a game, a package's
    /// program or any other. It is alone while it executes, since it moves the person's data folder.
    /// </summary>
    [Collection(NonParallelCollection.NAME)]
    public sealed class LauncherFinderTests : IDisposable
    {
        private const string LINUX_ONLY = "A process's program is a link, which Windows lets only an administrator make.";
        private const string DATA_HOME = "XDG_DATA_HOME";
        private const int PROCESS = 41;

        private readonly string _folder = Directory.CreateTempSubdirectory("sflw-launchers-").FullName;
        private readonly string? _dataHome = Environment.GetEnvironmentVariable(DATA_HOME);
        private readonly ProcessTable _processes;

        public LauncherFinderTests()
        {
            _processes = new ProcessTable(_folder);
            Environment.SetEnvironmentVariable(DATA_HOME, Path.Combine(_folder, "data"));
        }

        public void Dispose()
        {
            Environment.SetEnvironmentVariable(DATA_HOME, _dataHome);
            Directory.Delete(_folder, recursive: true);
        }

        // Its program is Proton's, and from a Flatpak Steam its package is Steam's.
        [Fact]
        public void A_steam_game_is_started_by_its_link_before_anything_else()
        {
            Assert.SkipUnless(OperatingSystem.IsLinux(), LINUX_ONLY);
            NewFile("data/flatpak/exports/bin/com.valvesoftware.Steam");
            Add(NewFile("steamapps/common/Proton 9.0/files/bin/wine64-preloader"), "app-flatpak-com.valvesoftware.Steam-4821.scope", "SteamAppId=1013320");

            LauncherFinder.Find(_processes, PROCESS).ShouldBe("steam://rungameid/1013320");
        }

        [Theory]
        [InlineData("SteamAppId=0")]
        [InlineData("SteamAppId=")]
        [InlineData("SteamAppId=1013320; rm")]
        [InlineData("SteamAppIdentity=1013320")]
        [InlineData("HOME=/home/someone")]
        public void A_program_that_is_no_game_is_started_by_its_file(string variable)
        {
            Assert.SkipUnless(OperatingSystem.IsLinux(), LINUX_ONLY);
            string program = NewFile("bin/app");
            Add(program, "app-gnome-app-4821.scope", variable);

            LauncherFinder.Find(_processes, PROCESS).ShouldBe(program);
        }

        // The program runs from the folder the file is mounted at, which goes when it quits.
        [Fact]
        public void An_AppImages_program_is_started_by_its_file()
        {
            Assert.SkipUnless(OperatingSystem.IsLinux(), LINUX_ONLY);
            string appImage = NewFile("My Apps/App.AppImage");
            Add(NewFile("mount/usr/bin/app"), "app-gnome-app-4821.scope", $"APPIMAGE={appImage}", $"APPDIR={_folder}/mount");

            LauncherFinder.Find(_processes, PROCESS).ShouldBe(appImage);
        }

        [Fact]
        public void An_AppImages_program_whose_file_is_gone_is_started_by_its_path()
        {
            Assert.SkipUnless(OperatingSystem.IsLinux(), LINUX_ONLY);
            string program = NewFile("mount/usr/bin/app");
            Add(program, "app-gnome-app-4821.scope", $"APPIMAGE={_folder}/Gone.AppImage", $"APPDIR={_folder}/mount");

            LauncherFinder.Find(_processes, PROCESS).ShouldBe(program);
        }

        // It inherits the two variables, from a folder not the AppImage's.
        [Fact]
        public void What_an_AppImage_starts_is_started_by_its_own_program()
        {
            Assert.SkipUnless(OperatingSystem.IsLinux(), LINUX_ONLY);
            string program = NewFile("bin/app");
            Add(program, "app-gnome-app-4821.scope", $"APPIMAGE={NewFile("App.AppImage")}", $"APPDIR={_folder}/mount");

            LauncherFinder.Find(_processes, PROCESS).ShouldBe(program);
        }

        [Fact]
        public void A_Flatpaks_program_is_started_by_its_launcher()
        {
            Assert.SkipUnless(OperatingSystem.IsLinux(), LINUX_ONLY);
            string launcher = NewFile("data/flatpak/exports/bin/org.example.App");
            Add("/app/bin/no-such-program", "app-flatpak-org.example.App-4821.scope");

            LauncherFinder.Find(_processes, PROCESS).ShouldBe(launcher);
        }

        // Its path is the one inside its sandbox, where nothing outside can start it.
        [Fact]
        public void A_Flatpaks_program_without_a_launcher_is_started_by_nothing()
        {
            Assert.SkipUnless(OperatingSystem.IsLinux(), LINUX_ONLY);
            Add("/app/bin/no-such-program", "app-flatpak-org.example.App-4821.scope");

            LauncherFinder.Find(_processes, PROCESS).ShouldBeNull();
        }

        // As one a classic snap's terminal starts: it stays in the snap's scope.
        [Fact]
        public void A_program_a_snap_starts_is_started_by_its_file()
        {
            Assert.SkipUnless(OperatingSystem.IsLinux(), LINUX_ONLY);
            string program = NewFile("bin/app");
            Add(program, "snap.code.code-0f8e6d2c-4b1a-4c3e-9d7f-1a2b3c4d5e6f.scope");

            LauncherFinder.Find(_processes, PROCESS).ShouldBe(program);
        }

        [Fact]
        public void A_program_an_update_replaced_is_started_by_its_path()
        {
            Assert.SkipUnless(OperatingSystem.IsLinux(), LINUX_ONLY);
            string program = NewFile("bin/app");
            Add(program + " (deleted)", "app-gnome-app-4821.scope");

            LauncherFinder.Find(_processes, PROCESS).ShouldBe(program);
        }


        // ================================================================
        // Private methods
        // ================================================================

        private string NewFile(string path)
        {
            string file = Path.Combine(_folder, path);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, "");
            return file;
        }

        private void Add(string program, string unit, params string[] environment)
        {
            string folder = Directory.CreateDirectory(Path.Combine(_folder, PROCESS.ToString(CultureInfo.InvariantCulture))).FullName;

            File.CreateSymbolicLink(Path.Combine(folder, "exe"), program);
            File.WriteAllText(Path.Combine(folder, "cgroup"), $"0::/user.slice/user-1000.slice/user@1000.service/app.slice/{unit}\n");
            File.WriteAllText(Path.Combine(folder, "environ"), string.Concat(environment.Select(x => x + '\0')));
        }
    }
}
