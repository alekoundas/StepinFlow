using System.Text.Json;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The bots a Notify step can send through.</summary>
    public sealed class GetLookupDiscordBotHandlerTests : IAsyncDisposable
    {
        private const string WEBHOOK = "https://discord.com/api/webhooks/1/made-up";

        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task Every_bot_comes_by_name_with_how_often_it_sends()
        {
            int team = await _app.CallAsync<int>("DiscordBot.create", new DiscordBotDto { Name = "Team", WebhookUrl = WEBHOOK, RateLimitSeconds = 30 });
            int alerts = await _app.CallAsync<int>("DiscordBot.create", new DiscordBotDto { Name = "Alerts", WebhookUrl = WEBHOOK });

            LookupResponseDto response = await _app.CallAsync<LookupResponseDto>("Lookup.discordBot", new LookupRequestDto());

            response.Data.Select(x => (x.Value, x.Label, x.Description)).ShouldBe([
                ($"{alerts}", "Alerts", "one message every 10s at most"),
                ($"{team}", "Team", "one message every 30s at most"),
            ]);
        }

        [Theory]
        [InlineData("ert", new[] { "Alerts" })]
        [InlineData("TEAM", new[] { "Team" })]
        [InlineData("ομά", new[] { "ΟΜΆΔΑ" })]
        [InlineData(" ", new[] { "Alerts", "Team", "ΟΜΆΔΑ" })]
        [InlineData("nobody", new string[0])]
        public async Task What_is_typed_narrows_them_in_capitals_or_not(string typed, string[] names)
        {
            foreach (string name in new[] { "Team", "Alerts", "ΟΜΆΔΑ" })
                await _app.CallAsync<int>("DiscordBot.create", new DiscordBotDto { Name = name, WebhookUrl = WEBHOOK });

            LookupResponseDto response = await _app.CallAsync<LookupResponseDto>("Lookup.discordBot", new LookupRequestDto { SearchText = typed });

            response.Data.Select(x => x.Label).ShouldBe(names);
        }

        // Whoever has the address can post through it, and a drop-down has no use for it.
        [Fact]
        public async Task The_webhook_address_stays_behind()
        {
            await _app.CallAsync<int>("DiscordBot.create", new DiscordBotDto { Name = "Team", WebhookUrl = WEBHOOK });

            JsonElement response = await _app.CallAsync<JsonElement>("Lookup.discordBot", new LookupRequestDto());

            response.GetRawText().ShouldNotContain("made-up");
        }
    }
}
