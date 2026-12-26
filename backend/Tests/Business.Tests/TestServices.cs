using Business.Ai.Providers;
using Business.Tests.Fakes;
using Core.Enums;
using Core.Paths;
using Core.Ports;
using DataAccess;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Logging;
using Tests.Shared;
using Tests.Shared.Fakes;

namespace Business.Tests
{
    /// <summary>
    /// Business put together as in the app, on a database and a data folder of the test's.
    /// Only what is outside StepinFlow is faked: the ports, and the network with Ollama and Discord on it.
    /// </summary>
    public sealed class TestServices : IAsyncDisposable
    {
        public const string LOCAL_MODEL = "qwen3.5:4b";
        public const string CLOUD_MODEL = "gpt-4o";

        private readonly ServiceProvider _services;

        public TestServices(TimeProvider? clock = null)
        {
            string folder = Directory.CreateTempSubdirectory("stepinflow-business-").FullName;
            Paths = new PathService(folder, folder, Path.Combine(folder, "AiModels"));
            Database = TestDatabase.InFile(Paths.GetDatabaseFilePath());
            Ollama = new FakeOllama(Web);
            Discord = new FakeDiscord(Web);

            ServiceCollection services = new ServiceCollection();
            services.AddLogging(x => x.AddProvider(Log));
            services.AddSingleton(clock ?? TimeProvider.System);
            services.AddSingleton<IPathService>(Paths);
            DataAccessRegistration.Register(services, Paths.GetDatabaseFilePath());
            BusinessRegistration.Register(services);

            services.AddSingleton<IAccessibleElementService>(Elements);
            services.AddSingleton<IBrowserTabService>(BrowserTabs);
            services.AddSingleton<IGitService>(Git);
            services.AddSingleton<IImageCodecService>(Codec);
            services.AddSingleton<IImageMatchService>(Matches);
            services.AddSingleton<IInputListenerPlatform>(Input);
            services.AddSingleton<IIpcBroadcastService>(Broadcasts);
            services.AddSingleton<IKeyTextService>(KeyText);
            services.AddSingleton<IKeyboardPlatform>(Keyboard);
            services.AddSingleton<IMousePlatform>(Mouse);
            services.AddSingleton<IOcrService>(Ocr);
            services.AddSingleton<IProcessService>(Processes);
            services.AddSingleton<IScreenService>(Screens);
            services.AddSingleton<IScreenshotService>(Screenshots);
            services.AddSingleton<IShellService>(Shell);
            services.AddSingleton<ISystemActionService>(SystemActions);
            services.AddSingleton<ISystemPermissionService>(Permissions);
            services.AddSingleton<IWindowService>(Windows);
            services.PostConfigureAll<HttpClientFactoryOptions>(x => x.HttpMessageHandlerBuilderActions.Add(builder => builder.PrimaryHandler = Web));

            // Of two registered for a service, the last one is given.
            services.AddSingleton<IAiClientFactory>(x => new CloudPlayedByOllama(ActivatorUtilities.CreateInstance<AiClientFactory>(x)));

            _services = services.BuildServiceProvider();
        }

        public PathService Paths { get; }
        public TestDatabase Database { get; }
        public TestLog Log { get; } = new TestLog("Business");

        public FakeWeb Web { get; } = new FakeWeb();
        public FakeOllama Ollama { get; }
        public FakeDiscord Discord { get; }

        public FakeAccessibleElementService Elements { get; } = new FakeAccessibleElementService();
        public FakeBrowserTabService BrowserTabs { get; } = new FakeBrowserTabService();
        public FakeGitService Git { get; } = new FakeGitService();
        public FakeImageCodecService Codec { get; } = new FakeImageCodecService();
        public FakeImageMatchService Matches { get; } = new FakeImageMatchService();
        public FakeInputListenerPlatform Input { get; } = new FakeInputListenerPlatform();
        public FakeIpcBroadcastService Broadcasts { get; } = new FakeIpcBroadcastService();
        public FakeKeyTextService KeyText { get; } = new FakeKeyTextService();
        public FakeKeyboardPlatform Keyboard { get; } = new FakeKeyboardPlatform();
        public FakeMousePlatform Mouse { get; } = new FakeMousePlatform();
        public FakeOcrService Ocr { get; } = new FakeOcrService();
        public FakeProcessService Processes { get; } = new FakeProcessService();
        public FakeScreenService Screens { get; } = new FakeScreenService();
        public FakeScreenshotService Screenshots { get; } = new FakeScreenshotService();
        public FakeShellService Shell { get; } = new FakeShellService();
        public FakeSystemActionService SystemActions { get; } = new FakeSystemActionService();
        public FakeSystemPermissionService Permissions { get; } = new FakeSystemPermissionService();
        public FakeWindowService Windows { get; } = new FakeWindowService();


        // ================================================================
        // Public methods
        // ================================================================

        /// <summary>One of the app's own services, as the app would make it.</summary>
        public T Service<T>() where T : notnull
        {
            return _services.GetRequiredService<T>();
        }

        /// <summary>A local model, downloaded and chosen in Settings, that can do these.</summary>
        public void ChooseLocalModel(params string[] capabilities)
        {
            Ollama.Has(LOCAL_MODEL, capabilities);
            Database.SaveSetting(AppSettingKeyEnum.AI_OLLAMA_MODEL, LOCAL_MODEL);
        }

        /// <summary>A cloud model, chosen in Settings on top of the local one.</summary>
        public void ChooseCloudModel(bool canSeeTheScreen)
        {
            Database.SaveSetting(AppSettingKeyEnum.AI_CLOUD_PROVIDER, nameof(AiCloudProviderEnum.OPENAI));
            Database.SaveSetting(AppSettingKeyEnum.AI_CLOUD_MODEL, CLOUD_MODEL);
            Database.SaveSetting(AppSettingKeyEnum.AI_API_KEY, "made-up");
            Database.SaveSetting(AppSettingKeyEnum.AI_SEND_SCREEN_CONTENT, canSeeTheScreen ? "true" : "false");
        }

        public async ValueTask DisposeAsync()
        {
            await using (AppDbContext db = Service<IDbContextFactory<AppDbContext>>().CreateDbContext())
                SqliteConnection.ClearPool((SqliteConnection)db.Database.GetDbConnection());

            await _services.DisposeAsync();
            Database.Dispose();
            Directory.Delete(Paths.GetAppDataPath(), recursive: true);
        }
    }
}
