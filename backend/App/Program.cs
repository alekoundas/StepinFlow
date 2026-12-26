using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.ML.OnnxRuntime;

using Transport;
using Transport.Ipc;

using Business;
using Business.Engine;
using Business.Ai.AiDocuments;
using Business.Repository;

using DataAccess;

using Platform.Shared;

using Core.Paths;
using Core.Ports;


namespace App
{
    internal sealed class Program
    {
        public static async Task Main(string[] args)
        {
            PathService pathService = new PathService();

#if WINDOWS
            // DPI aware! without it Windows virtualizes every rect to 96.
            Platform.Windows.Native.NativeScreenMetrics.EnablePerMonitorDpiAwareness();
#else
            // Linux only, before anything writes to the data folder!
            // Makes the root app folder its owner alone (700). 
            if (!OperatingSystem.IsWindows()) // `dotnet ef` executes this build on Windows too.
                File.SetUnixFileMode(pathService.GetAppDataPath(), UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
#endif

            // Before a model is loaded, which is when the reports begin.
            TurnOffUsageReports();

            HostApplicationBuilder builder = Host.CreateApplicationBuilder(args);

            // Logging. Electron writes the backend's output to main.log, which rotates at 1 MB, and EF
            // Core's every SQL command at Information filled it in under two minutes. HttpClient logs
            // every request twice, with a stack trace each time Ollama is not running.
            builder.Logging.ClearProviders();
            builder.Logging.AddConsole();
            builder.Logging.AddFilter("Microsoft.EntityFrameworkCore", LogLevel.Warning);
            builder.Logging.AddFilter("System.Net.Http.HttpClient", LogLevel.Warning);


            builder.Services.AddSingleton<IPathService>(pathService);

            // TimeProvider offers an abstraction over the DateTime.UtcNow. That means the methods are easy to unit test.
            builder.Services.AddSingleton(TimeProvider.System);

            // What each project brings.
            DataAccessRegistration.Register(builder.Services, pathService.GetDatabaseFilePath());
            PlatformSharedRegistration.Register(builder.Services);

#if WINDOWS
            Platform.Windows.PlatformWindowsRegistration.Register(builder.Services);
#else
            Platform.Linux.PlatformLinuxRegistration.Register(builder.Services);
#endif

            BusinessRegistration.Register(builder.Services);
            TransportRegistration.Register(builder.Services);


            // Localization (JSON)
            //builder.Services.AddSingleton<IStringLocalizerFactory, JsonLocalizerFactory>();
            //builder.Services.AddTransient(typeof(IStringLocalizer), typeof(JsonLocalizer));


            // On launch: the database first, then the rest side by side.
            builder.Services.AddHostedService(x => ActivatorUtilities.CreateInstance<HostedLifecycleService>(x, Console.OpenStandardInput())); // The database before anything starts; stops when Electron closes stdin, the engine first.
            builder.Services.AddHostedService<HostedRequestPipeListener>();    // Requests from Electron.
            builder.Services.AddHostedService<HostedBroadcastPipeListener>();  // Events to Electron.
            builder.Services.AddHostedService<HostedGitRepositoryService>();   // The repository folder, kept a copy of the flows.
            builder.Services.AddHostedService<HostedAiDocumentIndexService>(); // The help docs, embedded once.
            builder.Services.AddHostedService<HostedSystemPermissionService>(); // Linux only. Desktop control asked for, and the hook started where input monitoring is on.
            // On Linux the hook runs while input monitoring is on, which SystemPermissionService starts and stops.
            if (OperatingSystem.IsWindows())
                builder.Services.AddHostedService<HostedSharpHookService>(); // The global input hook: hotkeys and recording.


            IHost app = builder.Build();
            await app.RunAsync();
        }


        // ================================================================
        // Private methods
        // ================================================================

        // ONNX Runtime, which executes the models, reports its use to Microsoft unless it is told not to. On Windows
        // it does so through Windows' own diagnostics, and this ends it. On Linux and macOS it sends them itself,
        // which ORT_DISABLE_TELEMETRY prevents: Electron sets it, since only whoever starts this process can.
        private static void TurnOffUsageReports()
        {
            try
            {
                OrtEnv.Instance().DisableTelemetryEvents();
            }
            catch (Exception ex)
            {
                // Without the library nothing is reported, and what needs a model says so itself.
                Console.Error.WriteLine($"[OnnxRuntime] Could not be loaded: {ex.GetBaseException().Message}");
            }
        }
    }



    // Main Pipe
    internal sealed class HostedRequestPipeListener : BackgroundService
    {
        private readonly IpcRequestPipe _ipcRequestPipe;

        public HostedRequestPipeListener(IpcRequestPipe ipcRequestPipe)
        {
            _ipcRequestPipe = ipcRequestPipe;
        }

        protected override Task ExecuteAsync(CancellationToken cancellationToken)
        {
            return _ipcRequestPipe.StartBackgroundService(cancellationToken);
        }
    }

    // Broadcast Pipe
    internal sealed class HostedBroadcastPipeListener : BackgroundService
    {
        private readonly IpcBroadcastPipe _ipcBroadcastPipe;

        public HostedBroadcastPipeListener(IpcBroadcastPipe ipcBroadcastPipe)
        {
            _ipcBroadcastPipe = ipcBroadcastPipe;
        }

        protected override Task ExecuteAsync(CancellationToken cancellationToken)
        {
            return _ipcBroadcastPipe.StartBackgroundService(cancellationToken);
        }
    }


    // Sharphook global input recording hook.
    internal sealed class HostedSharpHookService : BackgroundService
    {
        private readonly IInputListenerPlatform _inputListenerPlatform;

        public HostedSharpHookService(IInputListenerPlatform inputListenerPlatform)
        {
            _inputListenerPlatform = inputListenerPlatform;
        }

        protected override Task ExecuteAsync(CancellationToken cancellationToken)
        {
            return _inputListenerPlatform.StartGlobalHookAsync(cancellationToken);
        }
    }


    // Git repository.
    // On new thread: making the repository and writing every flow is file work the host should not wait for.
    internal sealed class HostedGitRepositoryService : BackgroundService
    {
        private readonly IGitRepositoryService _gitRepositoryService;

        public HostedGitRepositoryService(IGitRepositoryService gitRepositoryService)
        {
            _gitRepositoryService = gitRepositoryService;
        }

        protected override Task ExecuteAsync(CancellationToken cancellationToken)
        {
            return Task.Run(() => _gitRepositoryService.StartBackgroundService(cancellationToken), cancellationToken);
        }
    }


    // Linux only. Executes once. Asks for desktop control at launch, and starts the hook where input monitoring is on;
    // Home asks for input monitoring once desktop control is answered. Window control is asked for from Home alone.
    internal sealed class HostedSystemPermissionService : BackgroundService
    {
        private readonly ISystemPermissionService _systemPermissionService;

        public HostedSystemPermissionService(ISystemPermissionService systemPermissionService)
        {
            _systemPermissionService = systemPermissionService;
        }

        protected override Task ExecuteAsync(CancellationToken cancellationToken)
        {
            _systemPermissionService.StartAtLaunch();
            return Task.CompletedTask;
        }
    }

    // Embed the docs once.
    internal sealed class HostedAiDocumentIndexService : BackgroundService
    {
        private readonly IAiDocumentIndexService _aiDocumentIndexService;
        private readonly ILogger<HostedAiDocumentIndexService> _logger;

        public HostedAiDocumentIndexService(IAiDocumentIndexService aiDocumentIndexService, ILogger<HostedAiDocumentIndexService> logger)
        {
            _aiDocumentIndexService = aiDocumentIndexService;
            _logger = logger;
        }

        protected override Task ExecuteAsync(CancellationToken cancellationToken)
        {
            return Task.Run(() =>
            {
                try
                {
                    if (_aiDocumentIndexService.IsAvailable())
                        _logger.LogInformation("Ai document index is ready.");
                    else
                        _logger.LogWarning("Ai document index is unavailable, so help questions are answered without the docs. The embedding model in AiModels is missing or unreadable.");
                }
                catch (Exception exception)
                {
                    // A background service that throws stops the host by default, and an index for
                    // the help docs is not worth the app failing to start over.
                    _logger.LogError(exception, "Building the ai document index failed.");
                }
            }, cancellationToken);
        }
    }


    // The app's start and stop.
    // The host waits for every StartingAsync before it starts any hosted service, and for every StoppingAsync before it stops one.
    // Start: the database. Stop: when the stdin closes, gracefully everything.
    internal sealed class HostedLifecycleService : BackgroundService, IHostedLifecycleService
    {
        private readonly IDbContextFactory<AppDbContext> _dbContextFactory;
        private readonly TimeProvider _timeProvider;
        private readonly ILogger<HostedLifecycleService> _logger;
        private readonly IHostApplicationLifetime _lifetime;
        private readonly IExecutionEngine _executionEngine;
        private readonly Stream _stdin;

        public HostedLifecycleService(
            IDbContextFactory<AppDbContext> dbContextFactory,
            TimeProvider timeProvider,
            ILogger<HostedLifecycleService> logger,
            IHostApplicationLifetime lifetime,
            IExecutionEngine executionEngine,
            Stream stdin)
        {
            _dbContextFactory = dbContextFactory;
            _timeProvider = timeProvider;
            _logger = logger;
            _lifetime = lifetime;
            _executionEngine = executionEngine;
            _stdin = stdin;
        }

        public async Task StartingAsync(CancellationToken cancellationToken)
        {
            // Run migrations and seed data.
            await using AppDbContext dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
            dbContext.Database.Migrate();
            AppDbContextInitialize.SetWALMode(dbContext);

            if (!AppDbContextInitialize.SetVacuumMode(dbContext))
                _logger.LogWarning("The database could not switch on incremental vacuum, so deleting keeps the file at its size.");

            await AppDbContextInitialize.AbandonUnfinishedExecutionsAsync(dbContext, _timeProvider);
        }

        protected override async Task ExecuteAsync(CancellationToken cancellationToken)
        {
            // Keep reading stdin until it closes (ex. Electron closes it)
            await _stdin.CopyToAsync(Stream.Null, CancellationToken.None).WaitAsync(cancellationToken);

            // Gently stop the WHOLE .NET!
            // 1) StoppingAsync below stops the execution still going.
            // 2) Stops hosted services one at a time, last registered goes first.
            // 3) Disposes the services in Main().
            _lifetime.StopApplication();
        }

        // Before any hosted service stops, so the execution writes its history while the pipes and the database are still there.
        public async Task StoppingAsync(CancellationToken cancellationToken)
        {
            if (_executionEngine.IsExecuting)
                _executionEngine.Stop();

            await _executionEngine.Completion.WaitAsync(cancellationToken);
        }

        public Task StartedAsync(CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }

        public Task StoppedAsync(CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }
    }
}
