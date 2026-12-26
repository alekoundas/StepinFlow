using Business.Engine;
using Business.Engine.Debugging;
using Business.Engine.History;
using Business.Engine.Memory;
using Business.Engine.Workers;
using Business.Notification;
using Business.Shell;
using Business.Searching;
using Business.AreaPoint;
using Business.Input;
using Business.Flows.DataService;
using Business.Flows.DataService.DataHandlers;
using Business.FlowScript;
using Business.Flows.FlowValidationService;
using Business.Ai;
using Business.AppSettings;
using Business.Recording.Draft;
using Business.Recording.Elements;
using Business.Recording.Generation;
using Business.Recording.Screens;
using Business.Recording.Session;
using Business.Recording.Setup;
using Business.Ai.Providers;
using Business.Ai.Helpers;
using Business.Ai.AiDocuments;
using Business.Ai.AiModels;
using Business.Ai.Vision;
using Business.Ai.ScriptRevision;
using Business.Repository;
using Business.ScreenText;
using Business.Cleanup;
using Business.Cleanup.Cleaners;
using Core.Catalogs;
using Microsoft.Extensions.DependencyInjection;

namespace Business
{
    public static class BusinessRegistration
    {
        public static void Register(IServiceCollection services)
        {
            // Services
            services.AddSingleton<BrowserTabFinder>();
            services.AddSingleton<IMouseService, MouseService>();
            services.AddSingleton<IKeyboardService, KeyboardService>();
            services.AddSingleton<IInputListenerService, InputListenerService>();
            services.AddSingleton<IAreaPointResolver, AreaPointResolver>();
            services.AddSingleton<IImageSearcher, ImageSearcher>();
            services.AddSingleton<IShellCommandExecutor, ShellCommandExecutor>();
            services.AddSingleton<IAppSettingService, AppSettingService>();
            services.AddSingleton<IRecordingSessionService, RecordingSessionService>();
            services.AddSingleton<IClickedElementFinder, ClickedElementFinder>();
            services.AddSingleton<IClickedElementGrouper, ClickedElementGrouper>();
            services.AddSingleton<IRecordedScreenReader, RecordedScreenReader>();
            services.AddSingleton<IRecordingScreenDescriber, RecordingScreenDescriber>();
            services.AddSingleton<IRecordingDraftBuilder, RecordingDraftBuilder>();
            services.AddSingleton<IRecordingWordsService, RecordingWordsService>();
            services.AddSingleton<IFlowGenerationService, FlowGenerationService>();
            services.AddSingleton<IFlowGenerationSessionService, FlowGenerationSessionService>();
            services.AddSingleton<IElementLocator, ElementLocator>();
            services.AddSingleton<IRecordingSetupService, RecordingSetupService>();

            // Validation
            services.AddSingleton<IFlowValidationService, FlowValidationService>();

            // Data services
            services.AddSingleton<FlowDataService>();
            services.AddSingleton<FlowStepDataService>();
            services.AddSingleton<FlowAreaDataService>();
            services.AddSingleton<FlowPointDataService>();
            services.AddSingleton<FlowInputDataService>();
            services.AddSingleton<FlowTemplateDataService>();
            services.AddSingleton<DiscordBotDataService>();
            services.AddSingleton<ExecutionDataService>();
            services.AddSingleton<DataService>();

            // Flow script
            services.AddSingleton<IFlowScriptService, FlowScriptService>();

            // Repository.
            services.AddSingleton<FlowChangeQueue>();
            services.AddSingleton<IGitRepositoryService, GitRepositoryService>();
            services.AddSingleton<IFlowRestoreService, FlowRestoreService>();
            services.AddSingleton<IBranchSwitchService, BranchSwitchService>();

            // Execution engine workers
            services.AddSingleton<PassThroughStepWorker>();
            services.AddSingleton<WaitStepWorker>();
            services.AddSingleton<NotifyStepWorker>();
            services.AddSingleton<CursorStepWorker>();
            services.AddSingleton<WindowStepWorker>();
            services.AddSingleton<KeyboardStepWorker>();
            services.AddSingleton<SearchImageStepWorker>();
            services.AddSingleton<SearchTextStepWorker>();
            services.AddSingleton<CheckValueStepWorker>();
            services.AddSingleton<SystemCommandStepWorker>();
            services.AddSingleton<SystemActionStepWorker>();
            services.AddSingleton<EndExecutionStepWorker>();
            services.AddSingleton<IStepWorkerFactory, StepWorkerFactory>();

            // Execution engine 
            services.AddSingleton<IEngineMemory, EngineMemory>();
            services.AddSingleton<IExecutionHistoryService, ExecutionHistoryService>();
            services.AddSingleton<IExecutionEngine, ExecutionEngine>();
            services.AddSingleton<IDebuggerHotkeyService, DebuggerHotkeyService>();

            // Cleanup
            services.AddSingleton<ExecutionCleaner>();
            services.AddSingleton<FlowCleaner>();
            services.AddSingleton<DatabaseFileCleaner>();
            services.AddSingleton<ICleanupService, CleanupService>();

            // AI.
            // Singletons: they hold nothing between calls, and the recording's generation and the chat's answers, both singletons, ask them.
            // The client is rebuilt from settings each time, so changing provider or key in Settings takes effect on the next question.
            services.AddSingleton<IOllamaService, OllamaService>();
            services.AddSingleton<IAiProviderService, AiProviderService>();
            services.AddSingleton<IAiClientFactory, AiClientFactory>();
            services.AddSingleton<IScriptRevisionService, ScriptRevisionService>();
            services.AddSingleton<IAiModelService, AiModelService>();
            services.AddSingleton<IFlowQuestionService, FlowQuestionService>();
            services.AddSingleton<IExecutionScreenshotReader, ExecutionScreenshotReader>();
            services.AddSingleton<IAiChatSessionService, AiChatSessionService>();
            services.AddSingleton<IAiModelDownloadService, AiModelDownloadService>();

            // Singletons, unlike the rest of AI: these hold the loaded onnx model and the built index, which cost seconds to produce and nothing to keep.
            services.AddSingleton<IEmbeddingService, OnnxEmbeddingService>();
            services.AddSingleton<IAiDocumentIndexService, AiDocumentIndexService>();
            services.AddSingleton<IFlowExampleIndex, FlowExampleIndex>();

            // Ollama is on this machine, so a short timeout is right.
            services.AddHttpClient(nameof(OllamaService), client =>
            {
                client.Timeout = TimeSpan.FromSeconds(5);
            }).ConfigurePrimaryHttpMessageHandler(OllamaConnectionHelper.CreateHandler);

            // Infinite for downloading 9 gigabytes.
            services.AddHttpClient(nameof(AiModelDownloadService), client =>
            {
                client.Timeout = Timeout.InfiniteTimeSpan;
            })
            .ConfigurePrimaryHttpMessageHandler(OllamaConnectionHelper.CreateHandler)
            .AddHttpMessageHandler(() => new OllamaErrorHandler());

            // What the model answers through. HttpClient's own 100 seconds, as when OllamaSharp made its own client.
            services.AddHttpClient(nameof(AiClientFactory))
                .ConfigurePrimaryHttpMessageHandler(OllamaConnectionHelper.CreateHandler)
                .AddHttpMessageHandler(() => new OllamaErrorHandler());

            // A text reader is eight megabytes or so.
            services.AddHttpClient(nameof(OcrReaderDownloadService), client =>
            {
                client.Timeout = TimeSpan.FromMinutes(5);
            });
            services.AddSingleton<IOcrReaderDownloadService>(x => ActivatorUtilities.CreateInstance<OcrReaderDownloadService>(x, OcrReaderCatalog.All));

            // Notifications.
            // The queue is a singleton because the throttle is per bot and has to be remembered between flows, not per request.
            services.AddHttpClient(nameof(DiscordNotifier), client =>
            {
                client.Timeout = TimeSpan.FromSeconds(15);
            });
            services.AddSingleton<IDiscordNotifier, DiscordNotifier>();
            services.AddSingleton<IDiscordSendQueue, DiscordSendQueue>();
        }
    }
}
