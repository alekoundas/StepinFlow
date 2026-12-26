using System.Net;
using Business.Notification;
using Core.Models.Business;
using Tests.Shared.Fakes;
using static Tests.Shared.TestToken;

namespace Business.Tests.Notification
{
    /// <summary>One message to one webhook. Whoever has a webhook's address can post to it, so no log may hold one.</summary>
    public sealed class DiscordNotifierTests : IAsyncDisposable
    {
        private readonly TestServices _services = new TestServices();
        private readonly IDiscordNotifier _notifier;

        public DiscordNotifierTests()
        {
            _notifier = _services.Service<IDiscordNotifier>();
        }

        public ValueTask DisposeAsync()
        {
            return _services.DisposeAsync();
        }

        private static DiscordMessage Message(string content = "Checkout failed")
        {
            return new DiscordMessage { WebhookUrl = FakeDiscord.WEBHOOK, BotName = "StepinFlow", Content = content };
        }

        private void LogShouldSay(string words)
        {
            _services.Log.Entries.ShouldHaveSingleItem().ShouldStartWith(words);
            _services.Log.Entries.ShouldAllBe(x => !x.Contains("webhooks", StringComparison.OrdinalIgnoreCase));
        }

        [Fact]
        public async Task A_message_arrives_under_the_bot_s_name_and_picture()
        {
            DiscordMessage message = Message();
            message.AvatarUrl = "https://example.com/bot.png";

            (await _notifier.SendAsync(message, Ct)).ShouldBeTrue();

            DiscordPost post = await _services.Discord.TakenAsync();
            (post.Content, post.Username, post.AvatarUrl).ShouldBe(("Checkout failed", "StepinFlow", "https://example.com/bot.png"));
            post.Pictures.ShouldBeEmpty();
            _services.Log.Entries.ShouldBeEmpty();
        }

        // Discord refuses an empty name. Left out, it takes the one the webhook has there.
        [Theory]
        [InlineData("")]
        [InlineData("  ")]
        public async Task A_bot_without_a_name_or_a_picture_keeps_those_it_has_at_Discord(string blank)
        {
            DiscordMessage message = Message();
            message.BotName = blank;
            message.AvatarUrl = blank;

            (await _notifier.SendAsync(message, Ct)).ShouldBeTrue();

            DiscordPost post = await _services.Discord.TakenAsync();
            (post.Username, post.AvatarUrl).ShouldBe((null, null));
        }

        [Fact]
        public async Task Pictures_go_along_even_without_words()
        {
            DiscordMessage message = Message(content: "");
            message.Attachments.Add(new DiscordAttachment { FileName = "before.png", Bytes = [1, 2] });
            message.Attachments.Add(new DiscordAttachment { FileName = "after.png", Bytes = [3] });

            (await _notifier.SendAsync(message, Ct)).ShouldBeTrue();

            DiscordPost post = await _services.Discord.TakenAsync();
            post.Pictures.Keys.ShouldBe(["before.png", "after.png"]);
            post.Pictures["before.png"].ShouldBe([1, 2]);
            post.Pictures["after.png"].ShouldBe([3]);
        }

        [Theory]
        [InlineData(2000, 2000)]
        [InlineData(2001, 2000)]
        [InlineData(9000, 2000)]
        public async Task A_message_is_never_longer_than_Discord_takes(int written, int sent)
        {
            (await _notifier.SendAsync(Message(new string('x', written)), Ct)).ShouldBeTrue();

            (await _services.Discord.TakenAsync()).Content.Length.ShouldBe(sent);
        }

        [Theory]
        [InlineData("StepinFlow", "StepinFlow")]
        [InlineData(" ", "(unnamed bot)")]
        public async Task A_refusal_is_logged_with_the_bot_s_name(string botName, string logged)
        {
            _services.Discord.Refuses = HttpStatusCode.TooManyRequests;
            DiscordMessage message = Message();
            message.BotName = botName;

            (await _notifier.SendAsync(message, Ct)).ShouldBeFalse();

            LogShouldSay($"Warning: Discord refused a notification from {logged}: TooManyRequests");
        }

        [Theory]
        [InlineData("https://elsewhere.example.com/api/webhooks/1/made-up")]
        [InlineData("discord.com/api/webhooks/1/made-up")]
        [InlineData("https://")]
        [InlineData("")]
        public async Task An_address_nothing_answers_at_is_logged_and_never_thrown(string address)
        {
            DiscordMessage message = Message();
            message.WebhookUrl = address;

            (await _notifier.SendAsync(message, Ct)).ShouldBeFalse();

            LogShouldSay("Warning: Discord notification from StepinFlow failed to send.");
        }

        [Fact]
        public async Task A_message_given_up_on_is_never_thrown_either()
        {
            using CancellationTokenSource given = new CancellationTokenSource();
            _services.Discord.Hold();
            Task<bool> sending = _notifier.SendAsync(Message(), given.Token);
            sending.IsCompleted.ShouldBeFalse();

            await given.CancelAsync();

            (await sending).ShouldBeFalse();
        }
    }
}
