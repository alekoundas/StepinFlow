using Core.Helpers;

namespace Core.Paths
{
    public sealed class PathService : IPathService
    {
        private const string EXECUTION_HISTORY = "Execution History";

        private readonly string _appDataPath;
        private readonly string _aiModelsPath;
        private readonly string? _runtimePath; // Linux only, the pipes' sockets go in it.

        // Create: on a new Linux account the folder may be missing, and the path is then empty.
        public PathService() : this(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create), "StepinFlow"),
            Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR"))
        {
        }

        /// <summary> For a test, which brings folders of its own. </summary>
        public PathService(string appDataPath, string? runtimePath = null, string? aiModelsPath = null)
        {
            _appDataPath = appDataPath;
            _runtimePath = runtimePath;
            _aiModelsPath = aiModelsPath ?? Path.Combine(AppContext.BaseDirectory, "AiModels");
        }


        // ================================================================
        // Public methods
        // ================================================================

        /// <summary> Get the root app folder path. Creates it if missing. </summary>
        public string GetAppDataPath()
        {
            if (!Directory.Exists(_appDataPath))
                Directory.CreateDirectory(_appDataPath);

            return _appDataPath;
        }

        /// <summary>
        /// Linux only, makes the root app folder its owner's alone (700). Older Ubuntu and Debian
        /// let every account on the PC read a home folder; Windows' profile folder is the person's own.
        /// </summary>
        public void MakeAppDataPathPrivate()
        {
            if (OperatingSystem.IsWindows())
                return;

            File.SetUnixFileMode(GetAppDataPath(), UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        /// <summary> Get ".../Database/StepinFlowSQLite.db" path. Creates the folder if missing. </summary>
        public string GetDatabaseFilePath()
        {
            string path = Path.Combine(_appDataPath, "Database");

            if (!Directory.Exists(path))
                Directory.CreateDirectory(path);

            return Path.Combine(path, "StepinFlowSQLite.db");
        }

        /// <summary> Get ".../AiDocumentsIndex" path. Creates it if missing. </summary>
        public string GetAiDocumentsIndexDataPath()
        {
            string path = Path.Combine(_appDataPath, "AiDocumentsIndex");

            if (!Directory.Exists(path))
                Directory.CreateDirectory(path);

            return path;
        }

        /// <summary>
        /// Get ".../AiModels" path form AppContext. This folder exists inside the app code.
        /// `npm run models` fetches it.
        /// </summary>
        public string GetAiModelsPath()
        {
            return _aiModelsPath;
        }

        /// <summary> Get ".../OcrReaders" path. Creates it if missing. </summary>
        public string GetOcrReadersPath()
        {
            string path = Path.Combine(_appDataPath, "OcrReaders");

            if (!Directory.Exists(path))
                Directory.CreateDirectory(path);

            return path;
        }

        /// <summary> Get ".../Temp" path. Creates it if missing. </summary>
        public string GetTempDataPath()
        {
            string path = Path.Combine(_appDataPath, "Temp");

            if (!Directory.Exists(path))
                Directory.CreateDirectory(path);

            return path;
        }

        /// <summary> Get ".../Export" path. Creates it if missing. </summary>
        public string GetExportDataPath()
        {
            string path = Path.Combine(_appDataPath, "Export");

            if (!Directory.Exists(path))
                Directory.CreateDirectory(path);

            return path;
        }

        /// <summary> Get ".../Repository" path. Creates it if missing. </summary>
        public string GetRepositoryPath()
        {
            string path = Path.Combine(_appDataPath, "Repository");

            if (!Directory.Exists(path))
                Directory.CreateDirectory(path);

            return path;
        }

        /// <summary> Get ".../Execution History" path. Creates it if missing. </summary>
        public string GetExecutionHistoryDataPath()
        {
            string path = Path.Combine(_appDataPath, EXECUTION_HISTORY);

            if (!Directory.Exists(path))
                Directory.CreateDirectory(path);

            return path;
        }

        /// <summary> The folder one execution's screenshots go in, "{flowName} - {startedOn}", inside ".../Execution History". </summary>
        public string GetExecutionFolderName(string flowName, DateTime startedOn)
        {
            string safeName = FileNameHelper.Clean(flowName, "Flow");

            return $"{safeName} - {startedOn:yyyy-MM-dd HH.mm.ss}";
        }

        /// <summary> ".../Execution History/{folderName}", where one execution's screenshots are. Null when the name would land anywhere but directly inside the history. Creates nothing. </summary>
        public string? GetExecutionFolderPath(string? folderName)
        {
            return GetPathDirectlyInside(Path.Combine(_appDataPath, EXECUTION_HISTORY), folderName);
        }

        /// <summary> ".../Execution History/{folderName}/{fileName}", one screenshot an execution kept. Null when either name would land anywhere but directly inside the folder before it. Creates nothing. </summary>
        public string? GetExecutionScreenshotPath(string? folderName, string? fileName)
        {
            string? folder = GetExecutionFolderPath(folderName);
            if (folder == null)
                return null;

            return GetPathDirectlyInside(folder, fileName);
        }

        /// <summary>
        /// Where the broadcast pipe to Electron is.
        /// Windows names a pipe
        /// Linux it is a socket in the persons own runtime folder, which .NET takes as a rooted path.
        /// Electron's pipePath(backend-service.ts) builds the same one.
        /// </summary>
        public string GetPipePathBroadcast()
        {
            return GetPipePath("broadcast");
        }

        /// <summary>
        /// Where the request pipe to Electron is.
        /// Windows names a pipe
        /// Linux it is a socket in the persons own runtime folder, which .NET takes as a rooted path.
        /// Electron's pipePath(backend-service.ts) builds the same one.
        /// </summary>
        public string GetPipePathRequest()
        {
            return GetPipePath("request");
        }


        // ================================================================
        // Private methods
        // ================================================================

        // "stepinflow-request" for the app: named after its data folder, so a test's pipes are its own.
        private string GetPipePath(string name)
        {
            string pipeName = $"{Path.GetFileName(_appDataPath).ToLowerInvariant()}-{name}";
            if (OperatingSystem.IsWindows())
                return pipeName;

            if (string.IsNullOrEmpty(_runtimePath))
                throw new InvalidOperationException("XDG_RUNTIME_DIR is not set, so there is no folder of the person's own for the backend's sockets.");

            return Path.Combine(_runtimePath, $"{pipeName}.sock");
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
