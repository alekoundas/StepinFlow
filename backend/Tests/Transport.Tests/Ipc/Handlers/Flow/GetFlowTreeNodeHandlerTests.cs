using Core.Models.Database;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The flow at the top of its own tree.</summary>
    public sealed class GetFlowTreeNodeHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task It_can_be_dropped_on_and_opened_but_not_dragged()
        {
            int id = _app.Database.SaveFlow(new Flow { Name = "Claim rewards" });

            List<TreeNodeDto> nodes = await _app.CallAsync<List<TreeNodeDto>>("Flow.getTreeNodes", id);

            TreeNodeDto node = nodes.ShouldHaveSingleItem();
            (node.Key, node.EntityId, node.Name, node.IsFlow, node.IsNew).ShouldBe(($"flow-{id}", id, "Claim rewards", true, false));
            (node.Droppable, node.Draggable, node.Selectable, node.Leaf).ShouldBe((true, false, true, false));
            (node.ParentFlowId, node.ParentFlowStepId, node.flowStepType).ShouldBe((null, null, null));
        }

        [Fact]
        public async Task A_flow_that_is_not_there_has_no_node()
        {
            (await _app.CallAsync<List<TreeNodeDto>>("Flow.getTreeNodes", 7)).ShouldBeEmpty();
        }
    }
}
