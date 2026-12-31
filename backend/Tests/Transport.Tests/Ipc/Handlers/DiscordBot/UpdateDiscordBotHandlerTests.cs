using Core.Models.Dtos;
using Tests.Shared;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>A Discord bot saved from its form.</summary>
    public sealed class UpdateDiscordBotHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task Every_field_of_the_form_is_saved_and_answered()
        {
            await _app.CallAsync<int>("DiscordBot.create", new DiscordBotDto { Name = "Alerts", WebhookUrl = "https://discord.com/api/webhooks/1/made-up" });
            DiscordBotDto form = await SavedAsync();
            FormFields.ChangeAll(form);

            DiscordBotDto answer = await _app.CallAsync<DiscordBotDto>("DiscordBot.update", form);

            FormFields.Of(answer, "FlowStepsCount").ShouldBe(FormFields.Of(form, "FlowStepsCount"));
            FormFields.Of(await SavedAsync(), "FlowStepsCount").ShouldBe(FormFields.Of(form, "FlowStepsCount"));
        }

        [Fact]
        public async Task A_bot_that_is_gone_is_refused()
        {
            (await _app.RefusedAsync("DiscordBot.update", new DiscordBotDto { Id = 7, Name = "Alerts" })).ShouldBe("That Discord bot no longer exists.");
        }

        private async Task<DiscordBotDto> SavedAsync()
        {
            return (await _app.CallAsync<LazyResponseDto<DiscordBotDto>>("DiscordBot.getLazy", new LazyRequestDto())).Data.Single();
        }
    }
}
