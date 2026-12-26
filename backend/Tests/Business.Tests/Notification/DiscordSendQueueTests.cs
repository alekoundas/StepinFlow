using Business.Notification;
using Core.Models.Business;
using Microsoft.Extensions.Time.Testing;
using Tests.Shared.Fakes;
using static Tests.Shared.TestToken;

namespace Business.Tests.Notification
{
    /// <summary>
    /// Messages leave one after another, away from the flow that sends them. Each bot takes one
    /// message in so many seconds, and one more is dropped at once instead of kept for later.
    /// </summary>
    public sealed class DiscordSendQueueTests : IAsyncDisposable
    {
        private static readonly TimeSpan HALF_A_MINUTE = TimeSpan.FromSeconds(30);

        private readonly FakeTimeProvider _clock = new FakeTimeProvider();
        private readonly TestServices _services;
        private readonly DiscordSendQueue _queue;

        public DiscordSendQueueTests()
        {
            _services = new TestServices(_clock);
            _queue = (DiscordSendQueue)_services.Service<IDiscordSendQueue>();
        }

        public ValueTask DisposeAsync()
        {
            return _services.DisposeAsync();
        }

        private static DiscordMessage Message(string content, int botId = 1)
        {
            return new DiscordMessage { DiscordBotId = botId, WebhookUrl = FakeDiscord.WEBHOOK, Content = content };
        }

        private async Task<string> ArrivedAsync()
        {
            return (await _services.Discord.TakenAsync()).Content;
        }

        [Fact]
        public async Task A_flow_does_not_wait_for_Discord()
        {
            _services.Discord.Hold();

            _queue.Enqueue(Message("first"), TimeSpan.Zero).ShouldBeTrue();
            _queue.Enqueue(Message("second"), TimeSpan.Zero).ShouldBeTrue();

            _services.Discord.Release();
            (await ArrivedAsync()).ShouldBe("first");
            (await ArrivedAsync()).ShouldBe("second");
        }

        [Fact]
        public async Task A_bot_s_next_message_is_dropped_until_its_time_is_up()
        {
            _queue.Enqueue(Message("first"), HALF_A_MINUTE).ShouldBeTrue();
            _queue.Enqueue(Message("at once"), HALF_A_MINUTE).ShouldBeFalse();

            _clock.Advance(TimeSpan.FromSeconds(29.9));
            _queue.Enqueue(Message("too early"), HALF_A_MINUTE).ShouldBeFalse();

            // Counted from the last one sent, not from the last one dropped.
            _clock.Advance(TimeSpan.FromSeconds(0.1));
            _queue.Enqueue(Message("in time"), HALF_A_MINUTE).ShouldBeTrue();
            _queue.Enqueue(Message("again at once"), HALF_A_MINUTE).ShouldBeFalse();

            (await ArrivedAsync()).ShouldBe("first");
            (await ArrivedAsync()).ShouldBe("in time");
        }

        [Fact]
        public async Task Each_bot_has_a_time_of_its_own()
        {
            _queue.Enqueue(Message("one", botId: 1), HALF_A_MINUTE).ShouldBeTrue();
            _queue.Enqueue(Message("two", botId: 2), HALF_A_MINUTE).ShouldBeTrue();
            _queue.Enqueue(Message("one again", botId: 1), HALF_A_MINUTE).ShouldBeFalse();

            (await ArrivedAsync()).ShouldBe("one");
            (await ArrivedAsync()).ShouldBe("two");
        }

        [Fact]
        public async Task Of_several_messages_at_the_very_same_moment_one_is_taken()
        {
            const int MESSAGES = 4;

            // It is a matter of luck whether they meet, so many times.
            for (int botId = 1; botId <= 300; botId++)
            {
                DiscordMessage message = Message("It failed.", botId);
                using Barrier together = new Barrier(MESSAGES);

                bool[] taken = await Task.WhenAll(Enumerable.Range(0, MESSAGES).Select(_ => Task.Factory.StartNew(() =>
                {
                    together.SignalAndWait();
                    return _queue.Enqueue(message, HALF_A_MINUTE);
                }, Ct, TaskCreationOptions.LongRunning, TaskScheduler.Default)));

                taken.Count(x => x).ShouldBe(1);
            }
        }

        [Fact]
        public async Task A_bot_without_a_limit_drops_nothing()
        {
            _queue.Enqueue(Message("first"), TimeSpan.Zero).ShouldBeTrue();
            _queue.Enqueue(Message("second"), TimeSpan.Zero).ShouldBeTrue();

            // Nor does it start a time for one that has a limit.
            _queue.Enqueue(Message("third"), HALF_A_MINUTE).ShouldBeTrue();

            (await ArrivedAsync()).ShouldBe("first");
            (await ArrivedAsync()).ShouldBe("second");
            (await ArrivedAsync()).ShouldBe("third");
        }

        [Fact]
        public async Task One_Discord_refuses_does_not_hold_up_the_next()
        {
            // Discord takes no empty message.
            _queue.Enqueue(Message(string.Empty), TimeSpan.Zero);
            _queue.Enqueue(Message("next"), TimeSpan.Zero);

            (await ArrivedAsync()).ShouldBe("next");
            _services.Log.Entries.ShouldHaveSingleItem().ShouldContain("Discord refused a notification");
        }

        [Fact]
        public async Task Closing_the_app_gives_up_on_what_is_still_waiting()
        {
            _services.Discord.Hold();
            _queue.Enqueue(Message("on its way"), TimeSpan.Zero);
            _queue.Enqueue(Message("waiting"), TimeSpan.Zero);

            await _queue.DisposeAsync();

            _queue.Enqueue(Message("too late"), TimeSpan.Zero).ShouldBeFalse();
            _services.Discord.Release();
            _services.Web.Requests.Count.ShouldBeLessThanOrEqualTo(1);
        }

        // As .NET asks of any dispose.
        [Fact]
        public async Task Disposing_it_twice_does_not_throw()
        {
            await _queue.DisposeAsync();

            await Should.NotThrowAsync(_queue.DisposeAsync().AsTask());
        }
    }
}
