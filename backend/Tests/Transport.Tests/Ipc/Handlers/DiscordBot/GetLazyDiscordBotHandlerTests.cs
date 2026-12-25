using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The Discord bots of Settings.</summary>
    public sealed class GetLazyDiscordBotHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        // A deleted flow's steps stay until the cleanup, and count for nothing.
        [Fact]
        public async Task Every_bot_comes_by_name_with_the_steps_that_send_through_it()
        {
            int team = await _app.CallAsync<int>("DiscordBot.create", new DiscordBotDto { Name = "Team" });
            await _app.CallAsync<int>("DiscordBot.create", new DiscordBotDto { Name = "Alerts" });
            FlowStep loop = new FlowStep { FlowStepType = FlowStepTypeEnum.LOOP, Name = "Loop" };
            _app.Database.SaveFlow(new Flow { Name = "Claim rewards" }, loop, Notify(team), Notify(team, loop));
            _app.Database.SaveFlow(new Flow { Name = "Deleted", IsDeleted = true, IsHidden = true }, Notify(team));

            LazyResponseDto<DiscordBotDto> bots = await _app.CallAsync<LazyResponseDto<DiscordBotDto>>("DiscordBot.getLazy", new LazyRequestDto());

            bots.Data.Select(x => (x.Name, x.FlowStepsCount)).ShouldBe([("Alerts", 0), ("Team", 2)]);
            bots.TotalRecords.ShouldBe(2);
        }

        private static FlowStep Notify(int botId, FlowStep? parent = null)
        {
            return new FlowStep { FlowStepType = FlowStepTypeEnum.NOTIFY, Name = "Tell", DiscordBotId = botId, ParentFlowStep = parent };
        }
    }
}
