using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>What a drag and drop would do, asked before it is done.</summary>
    public sealed class GetFlowStepMovePreviewHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();
        private readonly FlowStep _search = new FlowStep { FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, Name = "Find" };
        private readonly FlowStep _success;
        private readonly FlowStep _loop;
        private readonly FlowStep _move;
        private readonly int _flowId;

        public GetFlowStepMovePreviewHandlerTests()
        {
            _success = new FlowStep { FlowStepType = FlowStepTypeEnum.SUCCESS, Name = "Success", ParentFlowStep = _search };
            _loop = new FlowStep { FlowStepType = FlowStepTypeEnum.LOOP, Name = "Loop", ParentFlowStep = _success };
            _move = new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_RELOCATE, Name = "Move", ParentFlowStep = _loop, FlowStepReference = _search };
            _flowId = _app.Database.SaveFlow(new Flow { Name = "Claim rewards" }, _search, _success, _loop, _move);
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        private Task<FlowStepMovePreviewDto> PreviewAsync(FlowStep step, int? parentId, int? flowId = null)
        {
            return _app.CallAsync<FlowStepMovePreviewDto>("FlowStep.getMovePreview", new FlowStepMoveDto { FlowStepId = step.Id, TargetParentFlowStepId = parentId, TargetFlowId = flowId });
        }

        [Fact]
        public async Task It_says_what_moves_where_and_which_step_loses_what_it_reads()
        {
            FlowStepMovePreviewDto preview = await PreviewAsync(_loop, null, _flowId);

            (preview.IsValid, preview.ErrorMessage, preview.IsReorderOnly).ShouldBe((true, null, false));
            (preview.MovedStepName, preview.TargetParentName, preview.MovedDescendantCount).ShouldBe(("Loop", "the top level of the flow", 1));
            FlowStepBrokenReferenceDto broken = preview.BrokenReferences.ShouldHaveSingleItem();
            (broken.FlowStepId, broken.FlowStepName, broken.ReferencedStepName, broken.IsEndReference).ShouldBe((_move.Id, "Move", "Find", false));
        }

        [Fact]
        public async Task A_step_dropped_beside_its_own_neighbours_only_changes_places()
        {
            FlowStepMovePreviewDto preview = await PreviewAsync(_loop, _success.Id);

            (preview.IsValid, preview.IsReorderOnly, preview.TargetParentName).ShouldBe((true, true, "Success"));
            preview.BrokenReferences.ShouldBeEmpty();
        }

        [Fact]
        public async Task A_drop_that_cannot_be_done_says_why()
        {
            FlowStepMovePreviewDto preview = await PreviewAsync(_search, _loop.Id);

            (preview.IsValid, preview.ErrorMessage, preview.MovedStepName).ShouldBe((false, "A step cannot be dropped inside one of its own children.", "Find"));
        }

        [Fact]
        public async Task A_step_that_is_gone_is_refused()
        {
            (await _app.RefusedAsync("FlowStep.getMovePreview", new FlowStepMoveDto { FlowStepId = 99, TargetFlowId = _flowId })).ShouldBe("Entity doesnt exist in the Database!");
        }
    }
}
