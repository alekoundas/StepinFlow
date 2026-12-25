using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using DataAccess;
using Microsoft.EntityFrameworkCore;
using Tests.Shared;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>A deleted Discord bot, refused while a flow still sends through it.</summary>
    public sealed class DeleteDiscordBotHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task A_bot_nothing_sends_through_is_gone_and_a_deleted_flow_lets_go_of_it_alone()
        {
            int id = await BotAsync();
            int other = await BotAsync();
            FlowStep warn = Notify("Warn", other);
            _app.Database.SaveFlow(new Flow { Name = "Deleted", IsDeleted = true, IsHidden = true }, Notify("Tell", id), warn);
            _app.Database.SaveFlow(new Flow { Name = "Claim rewards" });

            await _app.DoAsync("DiscordBot.delete", id);

            (await _app.CallAsync<LazyResponseDto<DiscordBotDto>>("DiscordBot.getLazy", new LazyRequestDto())).Data.ShouldHaveSingleItem().Id.ShouldBe(other);
            await using AppDbContext db = _app.Database.CreateDbContext();
            (await db.FlowSteps.SingleAsync(x => x.Id == warn.Id, TestToken.Ct)).DiscordBotId.ShouldBe(other);
        }

        [Fact]
        public async Task A_bot_still_in_use_is_refused_and_the_steps_are_named()
        {
            int id = await BotAsync();
            FlowStep loop = new FlowStep { FlowStepType = FlowStepTypeEnum.LOOP, Name = "Loop" };
            FlowStep warn = Notify("Warn", id);
            warn.ParentFlowStep = loop;
            _app.Database.SaveFlow(new Flow { Name = "Claim rewards" }, Notify("Tell", id), loop, warn);
            _app.Database.SaveFlow(new Flow { Name = "Open the map" });

            (await _app.RefusedAsync("DiscordBot.delete", id))
                .ShouldBe("2 step(s) still send through this bot: Claim rewards - Tell, Claim rewards - Warn. Point them at another bot, or remove them, then delete it.");
        }

        [Theory]
        [InlineData(5, "F - 1, F - 2, F - 3, F - 4, F - 5.")]
        [InlineData(7, "F - 1, F - 2, F - 3, F - 4, F - 5 and 2 more.")]
        public async Task Of_many_steps_the_first_five_are_named(int steps, string named)
        {
            int id = await BotAsync();
            _app.Database.SaveFlow(new Flow { Name = "F" }, Enumerable.Range(1, steps).Select(x => Notify($"{x}", id)).ToArray());

            (await _app.RefusedAsync("DiscordBot.delete", id)).ShouldStartWith($"{steps} step(s) still send through this bot: {named}");
        }

        [Fact]
        public async Task A_bot_that_is_gone_is_refused()
        {
            (await _app.RefusedAsync("DiscordBot.delete", 7)).ShouldBe("That Discord bot no longer exists.");
        }

        private Task<int> BotAsync()
        {
            return _app.CallAsync<int>("DiscordBot.create", new DiscordBotDto { Name = "Alerts" });
        }

        private static FlowStep Notify(string name, int botId)
        {
            return new FlowStep { FlowStepType = FlowStepTypeEnum.NOTIFY, Name = name, DiscordBotId = botId };
        }
    }
}
