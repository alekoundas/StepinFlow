using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>A deleted location. The steps that went there stay, and say what they miss.</summary>
    public sealed class DeleteFlowPointHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task A_step_that_started_or_ended_there_stays_without_it()
        {
            FlowPoint chest = new FlowPoint { Name = "Chest" };
            FlowPoint kept = new FlowPoint { Name = "Kept" };
            FlowStep away = new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_DRAG, Name = "Away", FlowPoint = chest, FlowPointEnd = kept };
            FlowStep back = new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_DRAG, Name = "Back", FlowPoint = kept, FlowPointEnd = chest };
            int flowId = _app.Database.SaveFlow(new Flow { Name = "Pan", FlowPoints = [chest, kept] }, away, back);

            await _app.DoAsync("FlowPoint.delete", chest.Id);

            (await _app.CallAsync<FlowDto>("Flow.get", flowId)).FlowPoints.Select(x => x.Name).ShouldBe(["Kept"]);
            FlowStepDto first = await _app.CallAsync<FlowStepDto>("FlowStep.get", away.Id);
            FlowStepDto second = await _app.CallAsync<FlowStepDto>("FlowStep.get", back.Id);
            (first.FlowPointId, first.FlowPointEndId, second.FlowPointId, second.FlowPointEndId).ShouldBe((null, kept.Id, kept.Id, null));
        }

        [Fact]
        public async Task A_location_that_is_gone_is_refused()
        {
            (await _app.RefusedAsync("FlowPoint.delete", 7)).ShouldBe("Entity doesnt exist in the Database!");
        }
    }
}
