using Core.Models.Dtos;
using Tests.Shared;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>A new Discord bot, from its form.</summary>
    public sealed class CreateDiscordBotHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task Every_field_of_the_form_is_saved_under_an_id_of_its_own()
        {
            DiscordBotDto form = new DiscordBotDto { Id = 5 };
            FormFields.ChangeAll(form);

            int id = await _app.CallAsync<int>("DiscordBot.create", form);

            DiscordBotDto saved = (await _app.CallAsync<LazyResponseDto<DiscordBotDto>>("DiscordBot.getLazy", new LazyRequestDto())).Data.ShouldHaveSingleItem();
            saved.Id.ShouldBe(id);
            id.ShouldNotBe(form.Id);
            FormFields.Of(saved, "FlowStepsCount").ShouldBe(FormFields.Of(form, "FlowStepsCount"));
        }
    }
}
