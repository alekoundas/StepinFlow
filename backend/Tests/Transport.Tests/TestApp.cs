using System.Text.Json;
using System.Text.Json.Serialization;
using Business;
using Business.Engine;
using Core.Enums;
using Core.Models.Business;
using Core.Models.Database;
using Core.Models.Dtos;
using Core.Paths;
using Core.Ports;
using DataAccess;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Platform.Shared;
using Tests.Shared;
using Tests.Shared.Fakes;
using Transport.Ipc;
using Transport.Ipc.Protobuf;
using static Tests.Shared.TestToken;

namespace Transport.Tests
{
    /// <summary>
    /// StepinFlow without its window: the app's own services, on a database and a data folder of the test's.
    /// A call goes in as the JSON the frontend sends, and its answer is read as the frontend reads it.
    /// Only the ports that reach the PC, and the network, are faked.
    /// </summary>
    public sealed class TestApp : IAsyncDisposable
    {
        private static readonly JsonSerializerOptions JSON = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            MaxDepth = 1000,
            Converters = { new JsonStringEnumConverter() },
        };

        private readonly ServiceProvider _services;

        public TestApp(TimeProvider? clock = null)
        {
            // Without the models: the first recorded press would load one, which takes seconds.
            string folder = Directory.CreateTempSubdirectory("stepinflow-calls-").FullName;
            Paths = new PathService(folder, folder, Path.Combine(folder, "AiModels"));
            Database = TestDatabase.InFile(Paths.GetDatabaseFilePath());
            Ollama = new FakeOllama(Web) { IsRunning = false };
            Discord = new FakeDiscord(Web);

            ServiceCollection services = new ServiceCollection();
            services.AddLogging();
            services.AddSingleton(clock ?? TimeProvider.System);
            services.AddSingleton<IPathService>(Paths);
            DataAccessRegistration.Register(services, Paths.GetDatabaseFilePath());
            PlatformSharedRegistration.Register(services);
            BusinessRegistration.Register(services);
            TransportRegistration.Register(services);

            // Of two registered for a port, the last one is given.
            services.AddSingleton<IAccessibleElementService>(Elements);
            services.AddSingleton<IBrowserTabService>(BrowserTabs);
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

            _services = services.BuildServiceProvider();
        }

        public PathService Paths { get; }
        public TestDatabase Database { get; }

        public FakeAccessibleElementService Elements { get; } = new FakeAccessibleElementService();
        public FakeBrowserTabService BrowserTabs { get; } = new FakeBrowserTabService();
        public FakeDiscord Discord { get; }
        public FakeInputListenerPlatform Input { get; } = new FakeInputListenerPlatform();
        public FakeIpcBroadcastService Broadcasts { get; } = new FakeIpcBroadcastService();
        public FakeKeyTextService KeyText { get; } = new FakeKeyTextService();
        public FakeKeyboardPlatform Keyboard { get; } = new FakeKeyboardPlatform();
        public FakeMousePlatform Mouse { get; } = new FakeMousePlatform();
        public FakeOcrService Ocr { get; } = new FakeOcrService();
        public FakeOllama Ollama { get; }
        public FakeProcessService Processes { get; } = new FakeProcessService();
        public FakeScreenService Screens { get; } = new FakeScreenService();
        public FakeScreenshotService Screenshots { get; } = new FakeScreenshotService();
        public FakeShellService Shell { get; } = new FakeShellService();
        public FakeSystemActionService SystemActions { get; } = new FakeSystemActionService();
        public FakeSystemPermissionService Permissions { get; } = new FakeSystemPermissionService();
        public FakeWeb Web { get; } = new FakeWeb();
        public FakeWindowService Windows { get; } = new FakeWindowService();


        // ================================================================
        // Public methods
        // ================================================================

        /// <summary>The data of an answer that has to have some.</summary>
        public async Task<T> CallAsync<T>(string action, object? payload = null)
        {
            T? data = await CallNullableAsync<T>(action, payload);
            if (data is null)
                throw new ShouldAssertException($"{action} answered nothing.");

            return data;
        }

        /// <summary>A call that does something, and answers true once it has.</summary>
        public async Task DoAsync(string action, object? payload = null)
        {
            (await CallAsync<bool>(action, payload)).ShouldBeTrue($"{action} answered false.");
        }

        /// <summary>The data of an answer that may be nothing.</summary>
        public async Task<T?> CallNullableAsync<T>(string action, object? payload = null)
        {
            JsonElement answer = await AnswerAsync(action, payload);
            answer.GetProperty("isSuccess").GetBoolean().ShouldBeTrue($"{action}: {answer.GetProperty("errorMessage")}");

            return answer.GetProperty("data").Deserialize<T?>(JSON);
        }

        /// <summary>What a refused call tells the person.</summary>
        public async Task<string> RefusedAsync(string action, object? payload = null)
        {
            JsonElement answer = await AnswerAsync(action, payload);
            answer.GetProperty("isSuccess").GetBoolean().ShouldBeFalse($"{action} was not refused.");

            return answer.GetProperty("errorMessage").GetString().ShouldNotBeNull($"{action} was refused without a reason.");
        }

        /// <summary>The error of a call that did not get as far as an answer.</summary>
        public async Task<string> FailedAsync(string action, object? payload = null)
        {
            IpcResponse response = await SendAsync(action, payload);

            return response.Error.ShouldNotBeNull($"{action} did not fail.");
        }

        /// <summary>Starts a flow that does nothing but wait for a minute, and gives its execution.</summary>
        public async Task<int> StartWaitingAsync()
        {
            FlowStep wait = new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, Name = "Wait", WaitForMilliseconds = 60_000 };
            int flowId = Database.SaveFlow(new Flow { Name = "Waiting" }, wait);

            return await CallAsync<int>("Execution.start", new ExecutionStartDto { FlowId = flowId });
        }

        /// <summary>Stops the execution going on, and waits until it has ended.</summary>
        public async Task StopExecutionAsync()
        {
            await DoAsync("Execution.stop");
            await Service<IExecutionEngine>().Completion;
        }

        /// <summary>A template's picture, as the form's capture sends it.</summary>
        public byte[] Png(RawImage image)
        {
            return Service<IImageCodecService>().Encode(image, ScreenshotFormatEnum.PNG, 100);
        }

        /// <summary>One of the app's own services, for what no call starts.</summary>
        public T Service<T>() where T : notnull
        {
            return _services.GetRequiredService<T>();
        }

        public async ValueTask DisposeAsync()
        {
            IExecutionEngine engine = Service<IExecutionEngine>();
            if (engine.IsExecuting)
                engine.Stop();
            await engine.Completion;

            await using (AppDbContext db = Service<IDbContextFactory<AppDbContext>>().CreateDbContext())
                SqliteConnection.ClearPool((SqliteConnection)db.Database.GetDbConnection());

            await _services.DisposeAsync();
            Database.Dispose();

            // git marks its objects read only, and Windows will not delete a read only file.
            foreach (string file in Directory.EnumerateFiles(Paths.GetAppDataPath(), "*", SearchOption.AllDirectories))
                File.SetAttributes(file, FileAttributes.Normal);

            Directory.Delete(Paths.GetAppDataPath(), recursive: true);
        }


        // ================================================================
        // Private methods
        // ================================================================

        private async Task<JsonElement> AnswerAsync(string action, object? payload)
        {
            IpcResponse response = await SendAsync(action, payload);
            response.Error.ShouldBeNull(action);

            return JsonSerializer.Deserialize<JsonElement>(response.Payload, JSON);
        }

        // A call with nothing to say sends {}, as the frontend's does.
        private Task<IpcResponse> SendAsync(string action, object? payload)
        {
            IpcRequest request = new IpcRequest
            {
                Action = action,
                CorrelationId = "1",
                Payload = JsonSerializer.SerializeToUtf8Bytes(payload ?? new object(), JSON),
            };

            return Service<IIpcDispatcher>().Prepare(request, Ct).Answer();
        }
    }
}
