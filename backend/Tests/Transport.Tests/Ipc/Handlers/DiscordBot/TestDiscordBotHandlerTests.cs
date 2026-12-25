using System.Net;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The Test button of a bot's form, before it is saved.</summary>
    public sealed class TestDiscordBotHandlerTests : IAsyncDisposable
    {
        private const string WEBHOOK = "https://discord.com/api/webhooks/1/made-up";

        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task One_message_goes_out_in_the_bots_name()
        {
            _app.Web.Answers(WEBHOOK, HttpStatusCode.NoContent);

            await _app.DoAsync("DiscordBot.test", new TestDiscordBotDto { WebhookUrl = $" {WEBHOOK} ", BotName = "Butler", AvatarUrl = "https://example.com/butler.png" });

            string sent = _app.Web.Requests.ShouldHaveSingleItem();
            sent.ShouldStartWith($"POST {WEBHOOK} ");
            sent.ShouldContain("\"username\":\"Butler\"");
            sent.ShouldContain("\"avatar_url\":\"https://example.com/butler.png\"");
            sent.ShouldContain("test message");
        }

        [Fact]
        public async Task A_message_Discord_does_not_take_says_what_to_check()
        {
            _app.Web.Answers(WEBHOOK, HttpStatusCode.NotFound);

            (await _app.RefusedAsync("DiscordBot.test", new TestDiscordBotDto { WebhookUrl = WEBHOOK }))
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
