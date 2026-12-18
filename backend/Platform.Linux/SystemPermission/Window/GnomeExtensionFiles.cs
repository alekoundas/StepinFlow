using System.Reflection;
using System.Text.Json;

namespace Platform.Linux.SystemPermission.Window
{
    /// <summary>
    /// StepinFlow's extension for GNOME as files: the ones that came with StepinFlow, and their place
    /// among the person's own extensions, a folder GNOME Shell looks through as it starts.
    /// </summary>
    public sealed class GnomeExtensionFiles
    {
        /// <summary>The extension's name to GNOME, which its folder has to have too.</summary>
        public const string UUID = "stepinflow@alekoundas.github.io";

        private const string METADATA = "metadata.json";
        private const string SCRIPT = "extension.js";

        // Beside them from the install until GNOME Shell was asked to turn the extension on: it cannot
        // be before the next sign-in, and one the person turned off later has to stay off.
        private const string NOT_TURNED_ON_YET = "not-turned-on-yet";

        private readonly string _folder;

        public GnomeExtensionFiles() : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify), "gnome-shell", "extensions"))
        {
        }

        /// <summary>For a test, which brings a folder of its own for the extensions.</summary>
        public GnomeExtensionFiles(string extensionsFolder)
        {
            _folder = Path.Combine(extensionsFolder, UUID);
        }


        // ================================================================
        // Public methods
        // ================================================================

        public bool AreInstalled()
        {
            return File.Exists(Path.Combine(_folder, METADATA));
        }

        public void Install()
        {
            Directory.CreateDirectory(_folder);
            File.WriteAllText(Path.Combine(_folder, NOT_TURNED_ON_YET), string.Empty);
            File.WriteAllBytes(Path.Combine(_folder, SCRIPT), Shipped(SCRIPT));
            File.WriteAllBytes(Path.Combine(_folder, METADATA), Shipped(METADATA));
        }

        /// <summary>Puts the ones that came with StepinFlow in the place of installed ones that differ, and says whether any did.</summary>
        public bool Update()
        {
            bool isUpdated = false;
            foreach (string name in new[] { SCRIPT, METADATA })
            {
                string file = Path.Combine(_folder, name);
                byte[] shipped = Shipped(name);
                if (File.Exists(file) && File.ReadAllBytes(file).AsSpan().SequenceEqual(shipped))
                    continue;

                File.WriteAllBytes(file, shipped);
                isUpdated = true;
            }

            return isUpdated;
        }

        public bool AreToBeTurnedOn()
        {
            return File.Exists(Path.Combine(_folder, NOT_TURNED_ON_YET));
        }

        public void SayTurnedOn()
        {
            File.Delete(Path.Combine(_folder, NOT_TURNED_ON_YET));
        }

        public void Remove()
        {
            if (Directory.Exists(_folder))
                Directory.Delete(_folder, recursive: true);
        }

        /// <summary>Whether the extension that came with StepinFlow names this GNOME: 50.1, say, by its 50.</summary>
        public static bool Supports(string gnomeVersion)
        {
            using JsonDocument metadata = JsonDocument.Parse(Shipped(METADATA));
            string major = gnomeVersion.Split('.')[0];

            return metadata.RootElement.GetProperty("shell-version").EnumerateArray().Any(x => x.GetString() == major);
        }


        // ================================================================
        // Private methods
        // ================================================================

        private static byte[] Shipped(string name)
        {
            using Stream resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("gnome-extension/" + name)!;
            using MemoryStream bytes = new MemoryStream();
            resource.CopyTo(bytes);
            return bytes.ToArray();
        }
    }
}
