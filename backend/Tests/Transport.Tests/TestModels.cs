using System.Net;
using System.Text.Json;
using Core.Enums;
using Core.Models.Dtos;

namespace Transport.Tests
{
    /// <summary>
    /// The models of a TestApp: one in Ollama, downloaded and chosen in Settings, that says what a test
    /// tells it to, and a cloud one that can only be chosen.
    /// </summary>
    public sealed class TestModels
    {
        public const string LOCAL = "qwen3.5:4b";
        public const string CLOUD = "gpt-4o";
        public const string OLLAMA = "http://localhost:11434";

        private readonly TestApp _app;

        public TestModels(TestApp app)
        {
            _app = app;
        }

        /// <summary>Starts Ollama, with a model that can do these.</summary>
        public async Task StartOllamaAsync(params string[] capabilities)
        {
            await ChooseLocalAsync(LOCAL);
            OllamaHas(LOCAL);
            _app.Web.Answers($"{OLLAMA}/api/show", HttpStatusCode.OK, Json(new { capabilities }));
        }

        public Task ChooseLocalAsync(string model)
        {
            return SetAsync(AppSettingKeyEnum.AI_OLLAMA_MODEL, model);
        }

        /// <summary>Which models are downloaded, whatever is chosen.</summary>
        public void OllamaHas(params string[] models)
        {
            _app.Web.Answers($"{OLLAMA}/api/tags", HttpStatusCode.OK, Json(new { models = models.Select(x => new { name = x }) }));
        }

        /// <summary>Whatever the local model is asked, it writes this.</summary>
        public void Says(string text)
        {
            _app.Web.Answers($"{OLLAMA}/api/chat", HttpStatusCode.OK, Written(text));
        }

        /// <summary>Whatever the local model is asked, it writes this as JSON.</summary>
        public void SaysJson(object answer)
        {
            Says(Json(answer));
        }

        /// <summary>The local model uses a tool first, and writes this once it has what the tool gave.</summary>
        public void UsesAToolThenSays(string tool, object arguments, string text)
        {
            object call = new { function = new { name = tool, arguments } };
            string calling = Json(new { model = LOCAL, message = new { role = "assistant", content = "", tool_calls = new[] { call } }, done = true });

            _app.Web.Answers($"{OLLAMA}/api/chat", x => Task.FromResult(x.Contains("\"role\":\"tool\"", StringComparison.Ordinal) ? Written(text) : calling));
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

        private static string Written(string text)
        {
            return Json(new { model = LOCAL, message = new { role = "assistant", content = text }, done = true });
        }

        private static string Json(object value)
        {
            return JsonSerializer.Serialize(value);
        }
    }
}
