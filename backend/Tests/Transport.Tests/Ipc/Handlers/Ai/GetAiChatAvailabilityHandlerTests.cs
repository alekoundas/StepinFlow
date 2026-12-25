using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>Whether Ask AI can be asked, and what would answer.</summary>
    public sealed class GetAiChatAvailabilityHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();
        private readonly TestModels _models;

        public GetAiChatAvailabilityHandlerTests()
        {
            _models = new TestModels(_app);
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task A_local_model_that_calls_tools_answers_and_may_see_the_screen()
        {
            await _models.StartOllamaAsync("completion", "tools");

            AiChatAvailabilityDto availability = await _app.CallAsync<AiChatAvailabilityDto>("Ai.getChatAvailability");

            (availability.IsAvailable, availability.Model, availability.IsCloud, availability.CanSendScreenData, availability.Reason).ShouldBe((true, TestModels.LOCAL, false, true, ""));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task A_cloud_model_may_see_the_screen_only_where_Settings_allows_it(bool canSeeTheScreen)
        {
            await _models.StartOllamaAsync("completion", "tools");
            await _models.ChooseCloudAsync(canSeeTheScreen);

            AiChatAvailabilityDto availability = await _app.CallAsync<AiChatAvailabilityDto>("Ai.getChatAvailability");

            (availability.IsAvailable, availability.Model, availability.IsCloud, availability.CanSendScreenData).ShouldBe((true, TestModels.CLOUD, true, canSeeTheScreen));
        }

        [Fact]
        public async Task Without_a_model_or_with_one_that_calls_no_tools_it_says_why()
        {
            AiChatAvailabilityDto without = await _app.CallAsync<AiChatAvailabilityDto>("Ai.getChatAvailability");
            (without.IsAvailable, without.Reason).ShouldBe((false, "AI is off until Ollama is running on this machine with a model downloaded. Choose the model in Settings."));

            await _models.StartOllamaAsync("completion");
            AiChatAvailabilityDto unable = await _app.CallAsync<AiChatAvailabilityDto>("Ai.getChatAvailability");
            (unable.IsAvailable, unable.Reason).ShouldBe((false, $"{TestModels.LOCAL} cannot call tools, so it cannot read your flows to answer. Choose one that can under Settings, AI, such as qwen3.5:4b."));
        }
    }
}
