using System.Net;
using Core.Models.Dtos;
using Tests.Shared.Fakes;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The Test button of a bot's form, before it is saved.</summary>
    public sealed class TestDiscordBotHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task One_message_goes_out_in_the_bots_name()
        {
            await _app.DoAsync("DiscordBot.test", new TestDiscordBotDto { WebhookUrl = $" {FakeDiscord.WEBHOOK} ", BotName = "Butler", AvatarUrl = "https://example.com/butler.png" });

            DiscordPost post = await _app.Discord.TakenAsync();
            (post.Username, post.AvatarUrl).ShouldBe(("Butler", "https://example.com/butler.png"));
            post.Content.ShouldContain("test message");
            _app.Web.Requests.Count.ShouldBe(1);
        }

        [Fact]
        public async Task A_message_Discord_does_not_take_says_what_to_check()
        {
            _app.Discord.Refuses = HttpStatusCode.NotFound;

            (await _app.RefusedAsync("DiscordBot.test", new TestDiscordBotDto { WebhookUrl = FakeDiscord.WEBHOOK }))
                .ShouldBe("Discord would not take the message. Check the URL is a webhook URL and has not been deleted.");
        }

        [Fact]
        public async Task Without_an_address_nothing_is_sent()
        {
            (await _app.RefusedAsync("DiscordBot.test", new TestDiscordBotDto { WebhookUrl = " " })).ShouldBe("Paste the webhook URL first.");

            _app.Web.Requests.ShouldBeEmpty();
        }
    }
}
