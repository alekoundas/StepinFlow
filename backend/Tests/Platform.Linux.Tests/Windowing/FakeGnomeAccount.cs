namespace Platform.Linux.Tests.Windowing
{
    /// <summary>What a person's account keeps for GNOME from one sign-in to the next. Deletes it at the end of the test.</summary>
    public sealed class FakeGnomeAccount : IDisposable
    {
        /// <summary>The version GNOME has at the next sign-in.</summary>
        public string GnomeVersion { get; set; } = "50.1";

        public string ExtensionsFolder { get; } = Directory.CreateTempSubdirectory("sflw-extensions-").FullName;

        /// <summary>The extensions turned on in GNOME's Extensions app, by uuid, and the switch above them all.</summary>
        public HashSet<string> TurnedOn { get; } = new HashSet<string>();
        public bool AreExtensionsOn { get; set; } = true;

        public void Dispose()
        {
            Directory.Delete(ExtensionsFolder, recursive: true);
        }
    }
}
