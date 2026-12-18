namespace Core.Helpers
{
    public static class PathHelper
    {
        // Create: on a new Linux account the folder may be missing, and the path is then empty.
        private static readonly string _appDataPath = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create);
        private static readonly string _appFolderName = "StepinFlow";


        /// <summary> Get the root app folder path. Creates it if missing. </summary>
        public static string GetAppDataPath()
        {
            string appDataFolder = Path.Combine(_appDataPath, _appFolderName);

            if (!Directory.Exists(appDataFolder))
                Directory.CreateDirectory(appDataFolder);

            return appDataFolder;
        }

        /// <summary>
        /// Linux only, makes the root app folder its owner's alone (700). Older Ubuntu and Debian
        /// let every account on the PC read a home folder; Windows' profile folder is the person's own.
        /// </summary>
        public static void MakeAppDataPathPrivate()
        {
            if (OperatingSystem.IsWindows())
                return;

            File.SetUnixFileMode(GetAppDataPath(), UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        /// <summary> Get ".../Database/StepinFlowSQLite.db" path. Creates the folder if missing. </summary>
        public static string GetDatabaseFilePath()
        {
            string path = Path.Combine(_appDataPath, _appFolderName, "Database");

            if (!Directory.Exists(path))
                Directory.CreateDirectory(path);

            return Path.Combine(path, "StepinFlowSQLite.db");
        }

        /// <summary> Get ".../AiDocumentsIndex" path. Creates it if missing. </summary>
        public static string GetAiDocumentsIndexDataPath()
        {
            string path = Path.Combine(_appDataPath, _appFolderName, "AiDocumentsIndex");

            if (!Directory.Exists(path))
                Directory.CreateDirectory(path);

            return path;
        }

        /// <summary>
        /// Get ".../AiModels" path form AppContext. This folder exists inside the app code.
        /// `npm run models` fetches it.
        /// </summary>
        public static string GetAiModelsPath()
        {
            return Path.Combine(AppContext.BaseDirectory, "AiModels");
        }

        /// <summary> Get ".../OcrReaders" path. Creates it if missing. </summary>
        public static string GetOcrReadersPath()
        {
            string path = Path.Combine(_appDataPath, _appFolderName, "OcrReaders");

            if (!Directory.Exists(path))
                Directory.CreateDirectory(path);

            return path;
        }

        /// <summary> Get ".../Temp" path. Creates it if missing. </summary>
        public static string GetTempDataPath()
        {
            string path = Path.Combine(_appDataPath, _appFolderName, "Temp");

            if (!Directory.Exists(path))
                Directory.CreateDirectory(path);

            return path;
        }

        /// <summary> Get ".../Export" path. Creates it if missing. </summary>
        public static string GetExportDataPath()
        {
            string path = Path.Combine(_appDataPath, _appFolderName, "Export");

            if (!Directory.Exists(path))
                Directory.CreateDirectory(path);

            return path;
        }

        /// <summary> Get ".../Repository" path. Creates it if missing. </summary>
        public static string GetRepositoryPath()
        {
            string path = Path.Combine(_appDataPath, _appFolderName, "Repository");

            if (!Directory.Exists(path))
                Directory.CreateDirectory(path);

            return path;
        }

        /// <summary> Get ".../Execution History" path. Creates it if missing. </summary>
        public static string GetExecutionHistoryDataPath()
        {
            string path = Path.Combine(_appDataPath, _appFolderName, "Execution History");

            if (!Directory.Exists(path))
                Directory.CreateDirectory(path);

            return path;
        }

        /// <summary> The folder one execution's screenshots go in, "{flowName} - {startedOn}", inside ".../Execution History". </summary>
        public static string GetExecutionFolderName(string flowName, DateTime startedOn)
        {
            string safeName = FileNameHelper.Clean(flowName, "Flow");

            return $"{safeName} - {startedOn:yyyy-MM-dd HH.mm.ss}";
        }

        /// <summary> "{historyFolder}/{folderName}", where one execution's screenshots are. Null when the name would land anywhere but directly inside the history. Creates nothing. </summary>
        public static string? GetExecutionFolderPath(string historyFolder, string? folderName)
        {
            return GetPathDirectlyInside(historyFolder, folderName);
        }

        /// <summary> "{historyFolder}/{folderName}/{fileName}", one screenshot an execution kept. Null when either name would land anywhere but directly inside the folder before it. Creates nothing. </summary>
        public static string? GetExecutionScreenshotPath(string historyFolder, string? folderName, string? fileName)
        {
            string? folder = GetPathDirectlyInside(historyFolder, folderName);
            if (folder == null)
                return null;

            return GetPathDirectlyInside(folder, fileName);
        }

        /// <summary>
        /// Where a pipe to Electron is.
        /// Windows names a pipe
        /// Linux it is a socket in the persons own runtime folder, which .NET takes as a rooted path.
        /// Electron's pipePath(backend-service.ts) builds the same one.
        /// </summary>
        public static string GetPipePath(string name)
        {
            if (OperatingSystem.IsWindows())
                return name;

            string? runtimeFolder = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR");
            if (string.IsNullOrEmpty(runtimeFolder))
                throw new InvalidOperationException("XDG_RUNTIME_DIR is not set, so there is no folder of the person's own for the backend's sockets.");

            return Path.Combine(runtimeFolder, $"{name}.sock");
        }


        // The names are the database's: one that would reach outside the folder, or deeper, or be the
        // folder itself, gives null. Where the path lands is checked, not the name, since Windows drops
        // trailing dots and spaces: "..." lands on the folder itself.
        private static string? GetPathDirectlyInside(string folder, string? name)
        {
            if (string.IsNullOrEmpty(name) || name.Contains('\0')) // GetFullPath throws on a null character.
                return null;

            string parent = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
            string path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.Combine(parent, name)));
            if (Path.GetDirectoryName(path) != parent)
                return null;

            return path;
        }
    }
}
