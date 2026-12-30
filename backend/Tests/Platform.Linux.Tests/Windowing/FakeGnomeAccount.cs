namespace Platform.Linux.Tests.Windowing
{
    /// <summary>What a person's account keeps for GNOME from one sign-in to the next. Deletes it at the end of the test.</summary>
    public sealed class FakeGnomeAccount : IDisposable
    {
        /// <summary>The version GNOME has at the next sign-in.</summary>
        public string GnomeVersion { get; set; } = "50.1";

        /// <summary>Where its programs keep what is theirs, as XDG_DATA_HOME says.</summary>
        public string DataFolder { get; } = Directory.CreateTempSubdirectory("sflw-gnome-").FullName;

        public FakeGnomeAccount()
        {
            Directory.CreateDirectory(ExtensionsFolder);
        }

        public string ExtensionsFolder
        {
            get { return Path.Combine(DataFolder, "gnome-shell", "extensions"); }
        }

        /// <summary>The extensions turned on in GNOME's Extensions app, by uuid, and the switch above them all.</summary>
        public HashSet<string> TurnedOn { get; } = new HashSet<string>();
        public bool AreExtensionsOn { get; set; } = true;

        public void Dispose()
        {
            Directory.Delete(DataFolder, recursive: true);
        }
    }
}
