using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using DataAccess;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>A step dragged to another place, with everything under it.</summary>
    public sealed class MoveFlowStepHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();
        private readonly FlowStep _search = new FlowStep { FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, Name = "Find" };
        private readonly FlowStep _success;
        private readonly FlowStep _first;
        private readonly FlowStep _reader;
        private readonly FlowStep _last;
        private readonly FlowStep _wait = new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, Name = "Wait" };
        private readonly int _flowId;

        public MoveFlowStepHandlerTests()
        {
            _success = new FlowStep { FlowStepType = FlowStepTypeEnum.SUCCESS, Name = "Success", ParentFlowStep = _search };
            _first = new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, Name = "First", ParentFlowStep = _success };
            _reader = new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_DRAG, Name = "Drag", ParentFlowStep = _success, FlowStepReference = _search, FlowStepReferenceEnd = _search };
            _last = new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, Name = "Last", ParentFlowStep = _success };
            _flowId = _app.Database.SaveFlow(new Flow { Name = "Claim rewards" }, _search, _success, _first, _reader, _last, _wait);
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        private Task MoveAsync(FlowStep step, int? parentId, int? flowId, int index)
        {
            return _app.DoAsync("FlowStep.move", MoveTo(step.Id, parentId, flowId, index));
        }

        // Out of the branch it can no longer know where the search found its picture.
        [Fact]
        public async Task A_step_moved_to_the_top_leaves_its_neighbours_in_order_and_reads_nothing()
        {
            await MoveAsync(_reader, null, _flowId, 1);

            (await RowsAsync(_flowId, isFlow: true)).ShouldBe([("Find", 0), ("Drag", 1), ("Wait", 2)]);
            (await RowsAsync(_success.Id, isFlow: false)).ShouldBe([("First", 0), ("Last", 1)]);
            FlowStep moved = Saved(_reader);
            (moved.FlowId, moved.ParentFlowStepId, moved.RootId).ShouldBe((_flowId, null, _flowId));
            (moved.FlowStepReferenceId, moved.FlowStepReferenceEndId).ShouldBe((null, null));
        }

        [Fact]
        public async Task A_step_moved_under_another_takes_the_place_it_is_dropped_at()
        {
            await MoveAsync(_wait, _success.Id, null, 0);

            (await RowsAsync(_flowId, isFlow: true)).ShouldBe([("Find", 0)]);
            (await RowsAsync(_success.Id, isFlow: false)).ShouldBe([("Wait", 0), ("First", 1), ("Drag", 2), ("Last", 3)]);
            FlowStep moved = Saved(_wait);
            (moved.FlowId, moved.ParentFlowStepId).ShouldBe((null, _success.Id));
        }

        [Fact]
        public async Task A_step_moved_among_its_neighbours_keeps_what_it_reads()
        {
            await MoveAsync(_reader, _success.Id, null, 99);

            (await RowsAsync(_success.Id, isFlow: false)).ShouldBe([("First", 0), ("Last", 1), ("Drag", 2)]);
            FlowStep moved = Saved(_reader);
            (moved.FlowStepReferenceId, moved.FlowStepReferenceEndId).ShouldBe((_search.Id, _search.Id));
        }

        [Fact]
        public async Task A_drop_that_cannot_be_done_is_refused_and_moves_nothing()
        {
            (await _app.RefusedAsync("FlowStep.move", MoveTo(_wait.Id, _search.Id, null, 0))).ShouldBe("\"Find\" holds steps in its branches, not directly.");

            (await RowsAsync(_flowId, isFlow: true)).ShouldBe([("Find", 0), ("Wait", 1)]);
        }

        [Fact]
        public async Task A_step_that_is_gone_is_refused()
        {
            (await _app.RefusedAsync("FlowStep.move", MoveTo(99, null, _flowId, 0))).ShouldBe("Entity doesnt exist in the Database!");
        }

        private static FlowStepMoveDto MoveTo(int stepId, int? parentId, int? flowId, int index)
        {
            return new FlowStepMoveDto { FlowStepId = stepId, TargetParentFlowStepId = parentId, TargetFlowId = flowId, TargetIndex = index };
        }

        private async Task<List<(string Name, int OrderNumber)>> RowsAsync(int id, bool isFlow)
        {
            List<TreeNodeDto> rows = await _app.CallAsync<List<TreeNodeDto>>("FlowStep.getTreeNodes", new TreeNodeRequestDto { Id = id, IsFlow = isFlow });

            return rows.Select(x => (x.Name, x.OrderNumber)).ToList();
        }

        private FlowStep Saved(FlowStep step)
        {
            using AppDbContext db = _app.Database.CreateDbContext();

            return db.FlowSteps.Single(x => x.Id == step.Id);
        }
    }
}
