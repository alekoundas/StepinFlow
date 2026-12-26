using System.Net;
using Business.Engine.Memory;
using Business.Engine.Workers;
using Core.Enums;
using Core.Models.Database;
using DataAccess;
using Microsoft.Extensions.Time.Testing;
using Tests.Shared.Fakes;
using static Tests.Shared.TestToken;

namespace Business.Tests.Engine.Workers
{
    /// <summary>
    /// A step that posts to Discord. It never fails: a message that could not be sent is no reason
    /// to stop an execution. What a message says of each kind of step is NotifyMessageBuilderTests'.
    /// </summary>
    public sealed class NotifyStepWorkerTests : IAsyncDisposable
    {
        private readonly FakeTimeProvider _clock = new FakeTimeProvider();
        private readonly TestServices _services;
        private readonly int _flowId;

        public NotifyStepWorkerTests()
        {
            _services = new TestServices(_clock);
            _flowId = _services.Database.SaveFlow(new Flow { Name = "Login smoke" });
        }

        public ValueTask DisposeAsync()
        {
            return _services.DisposeAsync();
        }

        private int SaveBot(string webhookUrl = FakeDiscord.WEBHOOK)
        {
            DiscordBot bot = new DiscordBot { Name = "Alerts", BotName = "StepinFlow", AvatarUrl = "https://example.com/bot.png", WebhookUrl = webhookUrl, RateLimitSeconds = 30 };

            using AppDbContext db = _services.Database.CreateDbContext();
            db.DiscordBots.Add(bot);
            db.SaveChanges();

            return bot.Id;
        }

        private FlowStep Notify(int? botId, string message = "checkout failed", int? reportedStepId = null)
        {
            return new FlowStep { Id = 1, RootId = _flowId, FlowStepType = FlowStepTypeEnum.NOTIFY, DiscordBotId = botId, Message = message, FlowStepReferenceId = reportedStepId };
        }

        private async Task<ExecutionStep> ExecuteAsync(FlowStep notify, EngineMemory? memory = null)
        {
            ExecutionStep result = await _services.Service<NotifyStepWorker>().ExecuteAsync(notify, memory ?? WorkerMemory.For(notify), Ct);

            result.Outcome.ShouldBe(StepOutcomeEnum.SUCCESS);
            return result;
        }

        // ================================================================
        // Sent
        // ================================================================

        [Fact]
        public async Task A_message_goes_through_the_bot_s_webhook_with_the_flow_s_name()
        {
            ExecutionStep result = await ExecuteAsync(Notify(SaveBot()));

            DiscordPost post = await _services.Discord.TakenAsync();
            (post.Content, post.Username, post.AvatarUrl).ShouldBe(("**Login smoke**\ncheckout failed", "StepinFlow", "https://example.com/bot.png"));
            result.Message.ShouldBeNull();
        }

        [Fact]
        public async Task The_step_it_reports_on_is_named_with_how_it_went()
        {
            FlowStep command = new FlowStep { Id = 2, Name = "Disk space", FlowStepType = FlowStepTypeEnum.SYSTEM_COMMAND };
            FlowStep notify = Notify(SaveBot(), "look at the server", reportedStepId: 2);
            EngineMemory memory = WorkerMemory.For(notify, command);

            // As the engine keeps it before it goes on under the step.
            ExecutionStep executed = ExecutionStep.Success();
            executed.ExitCode = 0;
            executed.Value = "C: 41 GB free";
            memory.RecordExecutionStep(command.Id, executed);

            await ExecuteAsync(notify, memory);

            (await _services.Discord.TakenAsync()).Content.ShouldBe("**Login smoke — Disk space — System Command**\nExit code 0.\n```\nC: 41 GB free\n```\n\nlook at the server");
        }

        [Fact]
        public async Task A_step_it_reports_on_that_was_not_executed_is_said_so()
        {
            FlowStep search = new FlowStep { Id = 2, Name = "Find login", FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE };
            FlowStep notify = Notify(SaveBot(), message: "", reportedStepId: 2);

            await ExecuteAsync(notify, WorkerMemory.For(notify, search));

            (await _services.Discord.TakenAsync()).Content.ShouldBe("**Login smoke — Find login — Search Image**\nNo result yet: it has not been executed.");
        }

        [Fact]
        public async Task A_step_it_reports_on_that_the_flow_no_longer_has_is_left_out()
        {
            await ExecuteAsync(Notify(SaveBot(), reportedStepId: 77));

            (await _services.Discord.TakenAsync()).Content.ShouldBe("**Login smoke**\ncheckout failed");
        }

        [Fact]
        public async Task The_flow_s_inputs_are_filled_in()
        {
            FlowStep notify = Notify(SaveBot(), "{{shop}} is closed");

            await ExecuteAsync(notify, WorkerMemory.WithInputs(new Dictionary<string, string> { ["shop"] = "The corner shop" }, notify));

            (await _services.Discord.TakenAsync()).Content.ShouldBe("**Login smoke**\nThe corner shop is closed");
        }

        // ================================================================
        // Not sent
        // ================================================================

        [Fact]
        public async Task A_second_message_waits_for_the_bot_s_time_and_is_dropped_until_then()
        {
            int botId = SaveBot();
            await ExecuteAsync(Notify(botId, "first"));

            _clock.Advance(TimeSpan.FromSeconds(29));
            (await ExecuteAsync(Notify(botId, "too early"))).Message.ShouldBe("Dropped: sent again inside the bot's rate limit.");

            _clock.Advance(TimeSpan.FromSeconds(1));
            (await ExecuteAsync(Notify(botId, "in time"))).Message.ShouldBeNull();

            (await _services.Discord.TakenAsync()).Content.ShouldEndWith("first");
            (await _services.Discord.TakenAsync()).Content.ShouldEndWith("in time");
        }

        [Fact]
        public async Task No_bot_sends_nothing()
        {
            (await ExecuteAsync(Notify(botId: null))).Message.ShouldBe("No bot selected, so nothing was sent.");

            _services.Web.Requests.ShouldBeEmpty();
        }

        [Fact]
        public async Task A_deleted_bot_sends_nothing()
        {
            (await ExecuteAsync(Notify(botId: 999))).Message.ShouldBe("That bot no longer exists.");

            _services.Web.Requests.ShouldBeEmpty();
        }

        // An import adds a bot its file named with no webhook, for the person to paste one in.
        [Theory]
        [InlineData("")]
        [InlineData(" ")]
        public async Task A_bot_with_no_webhook_yet_sends_nothing_and_says_where_to_paste_it(string webhookUrl)
        {
            ExecutionStep result = await ExecuteAsync(Notify(SaveBot(webhookUrl)));

            result.Message.ShouldBe("\"Alerts\" has no webhook yet, so nothing was sent. Paste it in under Settings, Discord bots.");
            _services.Web.Requests.ShouldBeEmpty();
        }

        [Fact]
        public async Task A_message_Discord_refuses_is_not_the_step_s_failure()
        {
            _services.Discord.Refuses = HttpStatusCode.NotFound;

            (await ExecuteAsync(Notify(SaveBot()))).Message.ShouldBeNull();
        }
    }
}
