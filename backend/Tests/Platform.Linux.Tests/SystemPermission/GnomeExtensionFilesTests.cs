using Platform.Linux.SystemPermission.Window;
using System.Text.Json;

namespace Platform.Linux.Tests.SystemPermission
{
    /// <summary>StepinFlow's extension in a folder of extensions. Needs no Linux.</summary>
    public sealed class GnomeExtensionFilesTests : IDisposable
    {
        // As on an account that has no extension yet.
        private readonly string _data = Directory.CreateTempSubdirectory("sflw-data-").FullName;
        private readonly GnomeExtensionFiles _files;

        public GnomeExtensionFilesTests()
        {
            _files = new GnomeExtensionFiles(Path.Combine(_data, "gnome-shell", "extensions"));
        }

        private string Folder
        {
            get { return Path.Combine(_data, "gnome-shell", "extensions", GnomeExtensionFiles.UUID); }
        }

        public void Dispose()
        {
            Directory.Delete(_data, recursive: true);
        }

        // GNOME Shell leaves out one whose folder has another name.
        [Fact]
        public void Its_folder_is_named_by_the_uuid_in_its_metadata()
        {
            _files.Install();

            using JsonDocument metadata = JsonDocument.Parse(File.ReadAllText(Path.Combine(Folder, "metadata.json")));
            metadata.RootElement.GetProperty("uuid").GetString().ShouldBe(Path.GetFileName(Folder));
        }

        // GNOME would look for a newer one of the same name on its extension site, whoever put it there.
        [Fact]
        public void It_names_no_version_of_its_own()
        {
            _files.Install();

            using JsonDocument metadata = JsonDocument.Parse(File.ReadAllText(Path.Combine(Folder, "metadata.json")));
            metadata.RootElement.TryGetProperty("version", out _).ShouldBeFalse();
        }

        [Fact]
        public void It_is_to_be_turned_on_once_after_an_install()
        {
            _files.AreInstalled().ShouldBeFalse();
            _files.AreToBeTurnedOn().ShouldBeFalse();

            _files.Install();
            _files.AreInstalled().ShouldBeTrue();
            _files.AreToBeTurnedOn().ShouldBeTrue();

            _files.SayTurnedOn();
            _files.AreInstalled().ShouldBeTrue();
            _files.AreToBeTurnedOn().ShouldBeFalse();
        }

        [Fact]
        public void An_update_replaces_only_what_differs()
        {
            _files.Install();
            _files.Update().ShouldBeFalse();

            File.WriteAllText(Path.Combine(Folder, "metadata.json"), "{}");
            _files.Update().ShouldBeTrue();
            _files.Update().ShouldBeFalse();

            File.Delete(Path.Combine(Folder, "extension.js"));
            _files.Update().ShouldBeTrue();
            File.ReadAllText(Path.Combine(Folder, "extension.js")).ShouldContain("export default class");
        }

        [Fact]
        public void A_removal_leaves_the_other_extensions_alone()
        {
            _files.Remove();

            _files.Install();
            string other = Directory.CreateDirectory(Path.Combine(_data, "gnome-shell", "extensions", "another@one")).FullName;
            _files.Remove();

            _files.AreInstalled().ShouldBeFalse();
            Directory.Exists(Folder).ShouldBeFalse();
            Directory.Exists(other).ShouldBeTrue();
        }

        [Theory]
        [InlineData("46.0", true)]
        [InlineData("50.1", true)]
        [InlineData("51.beta", true)]
        [InlineData("45.9", false)]
        [InlineData("5", false)]
        public void It_knows_a_GNOME_by_its_first_number(string version, bool isKnown)
        {
            GnomeExtensionFiles.Supports(version).ShouldBe(isKnown);
        }
    }
}
