using Core.Enums;
using Core.Models.Dtos;

namespace Transport.Tests
{
    /// <summary>
    /// The models chosen in a TestApp's Settings: a local one, downloaded into its Ollama, and a cloud
    /// one that can only be chosen.
    /// </summary>
    public sealed class TestModels
    {
        public const string LOCAL = "qwen3.5:4b";
        public const string CLOUD = "gpt-4o";

        private readonly TestApp _app;

        public TestModels(TestApp app)
        {
            _app = app;
        }

        /// <summary>Starts Ollama, with a model that can do these, and chooses it.</summary>
        public async Task StartOllamaAsync(params string[] capabilities)
        {
            _app.Ollama.IsRunning = true;
            _app.Ollama.Has(LOCAL, capabilities);
            await ChooseLocalAsync(LOCAL);
        }

        public Task ChooseLocalAsync(string model)
        {
            return SetAsync(AppSettingKeyEnum.AI_OLLAMA_MODEL, model);
        }

        /// <summary>Chooses the cloud model. A test only looks at what that changes: nothing may ever be sent to it.</summary>
        public async Task ChooseCloudAsync(bool canSeeTheScreen)
        {
            await SetAsync(AppSettingKeyEnum.AI_CLOUD_PROVIDER, nameof(AiCloudProviderEnum.OPENAI));
            await SetAsync(AppSettingKeyEnum.AI_CLOUD_MODEL, CLOUD);
            await SetAsync(AppSettingKeyEnum.AI_API_KEY, "made-up");
            await SetAsync(AppSettingKeyEnum.AI_SEND_SCREEN_CONTENT, canSeeTheScreen ? "true" : "false");
        }

        public Task LeaveCloudAsync()
        {
            return SetAsync(AppSettingKeyEnum.AI_CLOUD_PROVIDER, nameof(AiCloudProviderEnum.NONE));
        }

        private Task SetAsync(AppSettingKeyEnum key, string value)
        {
            return _app.DoAsync("Settings.set", new SetAppSettingDto { Key = key, Value = value });
        }
    }
}
