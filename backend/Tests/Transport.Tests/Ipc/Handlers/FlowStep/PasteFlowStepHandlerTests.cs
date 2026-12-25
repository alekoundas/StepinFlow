using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>A copied step put down in its own flow. What a copy keeps and lets go of is the data service's to test.</summary>
    public sealed class PasteFlowStepHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();
        private readonly FlowStep _loop = new FlowStep { FlowStepType = FlowStepTypeEnum.LOOP, Name = "Loop", LoopCount = 3 };
        private readonly FlowStep _wait;
        private readonly int _flowId;

        public PasteFlowStepHandlerTests()
        {
            _wait = new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, Name = "Wait 1s", WaitForMilliseconds = 1000, ParentFlowStep = _loop };
            _flowId = _app.Database.SaveFlow(new Flow { Name = "Claim rewards" }, _loop, _wait);
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task The_copy_is_answered_so_that_it_can_be_selected()
        {
            int id = await _app.CallAsync<int>("FlowStep.paste", new FlowStepPasteDto { FlowStepId = _loop.Id, TargetFlowId = _flowId, TargetIndex = 1 });

            List<TreeNodeDto> tree = await _app.CallAsync<List<TreeNodeDto>>("FlowStep.getTreeNodesRecursive", _flowId);
            tree.Select(x => (x.EntityId, x.Name, x.Children.Count())).ShouldBe([(_loop.Id, "Loop", 1), (id, "Loop 2", 1)]);
            (await _app.CallAsync<FlowStepDto>("FlowStep.get", id)).LoopCount.ShouldBe(3);
        }

        [Fact]
        public async Task A_place_it_cannot_go_to_is_refused()
        {
            (await _app.RefusedAsync("FlowStep.paste", new FlowStepPasteDto { FlowStepId = _loop.Id, TargetParentFlowStepId = _wait.Id })).ShouldBe("\"Wait 1s\" holds steps in its branches, not directly.");
            (await _app.RefusedAsync("FlowStep.paste", new FlowStepPasteDto { FlowStepId = 99, TargetFlowId = _flowId })).ShouldBe("The copied step no longer exists.");
        }
    }
}
