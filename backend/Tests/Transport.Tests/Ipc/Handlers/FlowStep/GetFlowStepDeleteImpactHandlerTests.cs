using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>What the question before a delete counts.</summary>
    public sealed class GetFlowStepDeleteImpactHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        // One read from inside goes with everything else, so it is nothing to ask about.
        [Fact]
        public async Task It_counts_every_step_under_it_and_the_steps_outside_that_read_one_of_them()
        {
            FlowStep loop = new FlowStep { FlowStepType = FlowStepTypeEnum.LOOP, Name = "Loop" };
            FlowStep search = new FlowStep { FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, Name = "Find", ParentFlowStep = loop };
            FlowStep success = new FlowStep { FlowStepType = FlowStepTypeEnum.SUCCESS, Name = "Success", ParentFlowStep = search };
            FlowStep inside = new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_RELOCATE, Name = "Move", ParentFlowStep = success, FlowStepReference = search };
            FlowStep start = new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_DRAG, Name = "Drag from", FlowStepReference = search };
            FlowStep end = new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_DRAG, Name = "Drag to", FlowStepReferenceEnd = search };
            _app.Database.SaveFlow(new Flow { Name = "Another" }, new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, Name = "Wait" });
            _app.Database.SaveFlow(new Flow { Name = "Log in" }, loop, search, success, inside, start, end);

            (await ImpactAsync(loop)).ShouldBe((3, 2));
            (await ImpactAsync(inside)).ShouldBe((0, 0));
        }

        [Fact]
        public async Task A_step_that_is_gone_is_refused()
        {
            (await _app.RefusedAsync("FlowStep.getDeleteImpact", 7)).ShouldBe("Entity doesnt exist in the Database!");
        }

        private async Task<(int Descendants, int Referencing)> ImpactAsync(FlowStep step)
        {
            FlowStepDeleteImpactDto impact = await _app.CallAsync<FlowStepDeleteImpactDto>("FlowStep.getDeleteImpact", step.Id);

            return (impact.DescendantCount, impact.ReferencingStepCount);
        }
    }
}
