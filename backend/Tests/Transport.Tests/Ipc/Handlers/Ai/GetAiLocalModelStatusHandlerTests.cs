using System.Net;
using Core.Enums;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The line about the local model that every AI page shows.</summary>
    public sealed class GetAiLocalModelStatusHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();
        private readonly TestModels _models;

        public GetAiLocalModelStatusHandlerTests()
        {
            _models = new TestModels(_app);
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        private async Task<AiLocalModelStateEnum> StateAsync()
        {
            return (await _app.CallAsync<AiLocalModelStatusDto>("Ai.getLocalModelStatus")).State;
        }

        [Fact]
        public async Task Each_thing_still_missing_is_told_until_the_model_is_in_memory()
        {
            (await StateAsync()).ShouldBe(AiLocalModelStateEnum.NOT_ANSWERING);

            _models.OllamaHas("gemma3:4b");
            _app.Web.Answers($"{TestModels.OLLAMA}/api/ps", HttpStatusCode.OK, """{"models":[]}""");
            (await StateAsync()).ShouldBe(AiLocalModelStateEnum.NOT_CHOSEN);

            await _models.ChooseLocalAsync(TestModels.LOCAL);
            (await StateAsync()).ShouldBe(AiLocalModelStateEnum.NOT_DOWNLOADED);

            _models.OllamaHas("gemma3:4b", TestModels.LOCAL);
            (await StateAsync()).ShouldBe(AiLocalModelStateEnum.NOT_IN_MEMORY);

            _app.Web.Answers($"{TestModels.OLLAMA}/api/ps", HttpStatusCode.OK, $$"""{"models":[{"name":"{{TestModels.LOCAL}}","size":3221225472}]}""");
            AiLocalModelStatusDto status = await _app.CallAsync<AiLocalModelStatusDto>("Ai.getLocalModelStatus");
            (status.State, status.Model, status.MemoryBytes, status.CloudModel).ShouldBe((AiLocalModelStateEnum.IN_MEMORY, TestModels.LOCAL, 3221225472, ""));
        }

        [Fact]
        public async Task A_cloud_model_that_answers_instead_is_named()
        {
            await _models.ChooseCloudAsync(canSeeTheScreen: false);

            (await _app.CallAsync<AiLocalModelStatusDto>("Ai.getLocalModelStatus")).CloudModel.ShouldBe(TestModels.CLOUD);
        }
    }
}
