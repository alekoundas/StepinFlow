using System.Drawing;

using Business.Engine.Memory;
using Business.Engine.Workers;
using Business.Tests.Fakes;
using Core.Enums;
using Core.Models.Business.AreaPointResolution;
using Core.Models.Database;
using static Business.Tests.TestToken;

namespace Business.Tests.Engine.Workers
{
    /// <summary>
    /// Clicks, drags, scrolls and moves. The fake mouse records what it was told as readable lines -
    /// "move 200,80" - so an assertion reads like the flow rather than like a mock.
    ///
    /// What is worth pinning is that nothing happens when the target cannot be worked out: a cursor
    /// step that quietly clicks the wrong place is worse than one that fails.
    /// </summary>
    public sealed class CursorStepWorkerTests
    {
        private readonly FakeMouseService _mouse = new FakeMouseService { Position = new Point(10, 20) };
        private readonly FakeAreaPointResolver _resolver = new FakeAreaPointResolver();

        private async Task<ExecutionStep> Cursor(FlowStep step, params FlowStep[] others)
        {
            EngineMemory memory = WorkerMemory.For([step, .. others]);
            return await new CursorStepWorker(_mouse, _resolver).ExecuteAsync(step, memory, Ct);
        }

        [Fact]
        public async Task A_move_goes_to_a_saved_point()
        {
            _resolver.Points[5] = PointResolution.Ok(new Point(200, 80));

            ExecutionStep result = await Cursor(new FlowStep { Id = 1, FlowStepType = FlowStepTypeEnum.CURSOR_RELOCATE, FlowPointId = 5 });

            _mouse.Actions.ShouldBe(["move 200,80"]);
            result.Location.ShouldBe(new Point(200, 80));
        }

        [Fact]
        public async Task A_move_goes_to_where_an_earlier_search_found_something()
        {
            FlowStep search = new FlowStep { Id = 2, Name = "Find", FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE };
            FlowStep move = new FlowStep { Id = 1, FlowStepType = FlowStepTypeEnum.CURSOR_RELOCATE, FlowStepReferenceId = 2 };
            EngineMemory memory = WorkerMemory.For(move, search);
            WorkerMemory.Executed(memory, search, location: new Point(300, 400));

            await new CursorStepWorker(_mouse, _resolver).ExecuteAsync(move, memory, Ct);

            _mouse.Actions.ShouldBe(["move 300,400"]);
        }

        [Fact]
        public async Task A_move_with_nowhere_to_go_fails_and_does_nothing()
        {
            ExecutionStep result = await Cursor(new FlowStep { Id = 1, FlowStepType = FlowStepTypeEnum.CURSOR_RELOCATE, FlowPointId = 5 });

            result.Outcome.ShouldBe(StepOutcomeEnum.FAILURE);
            _mouse.Actions.ShouldBeEmpty();
        }

        [Fact]
        public async Task A_cursor_that_will_not_move_is_a_failure_not_a_silent_pass()
        {
            _resolver.Points[5] = PointResolution.Ok(new Point(200, 80));
            _mouse.CannotMove = "The cursor did not move.";

            ExecutionStep result = await Cursor(new FlowStep { Id = 1, FlowStepType = FlowStepTypeEnum.CURSOR_RELOCATE, FlowPointId = 5 });

            (result.Outcome, result.Message).ShouldBe((StepOutcomeEnum.FAILURE, _mouse.CannotMove));
        }

        [Theory]
        [InlineData(null, "click LEFT_BUTTON")]
        [InlineData(CursorButtonActionTypeEnum.DOUBLE_CLICK, "double click LEFT_BUTTON")]
        [InlineData(CursorButtonActionTypeEnum.HOLD_CLICK, "hold LEFT_BUTTON")]
        [InlineData(CursorButtonActionTypeEnum.RELEASE_CLICK, "release LEFT_BUTTON")]
        public async Task A_click_happens_where_the_cursor_already_is(CursorButtonActionTypeEnum? action, string done)
        {
            ExecutionStep result = await Cursor(new FlowStep { Id = 1, FlowStepType = FlowStepTypeEnum.CURSOR_CLICK, CursorButtonActionType = action });

            _mouse.Actions.ShouldBe([done]);
            result.Location.ShouldBe(new Point(10, 20));
        }

        [Fact]
        public async Task A_drag_goes_from_one_point_to_the_other()
        {
            _resolver.Points[5] = PointResolution.Ok(new Point(1, 2));
            _resolver.Points[6] = PointResolution.Ok(new Point(3, 4));

            ExecutionStep result = await Cursor(new FlowStep { Id = 1, FlowStepType = FlowStepTypeEnum.CURSOR_DRAG, FlowPointId = 5, FlowPointEndId = 6 });

            _mouse.Actions.ShouldBe(["drag 1,2 to 3,4 LEFT_BUTTON"]);
            (result.Outcome, result.Location).ShouldBe((StepOutcomeEnum.SUCCESS, new Point(3, 4)));
        }

        [Fact]
        public async Task A_drag_that_does_not_get_there_fails_with_why()
        {
            _resolver.Points[5] = PointResolution.Ok(new Point(1, 2));
            _resolver.Points[6] = PointResolution.Ok(new Point(3, 4));
            _mouse.CannotMove = "The cursor did not move.";

            ExecutionStep result = await Cursor(new FlowStep { Id = 1, FlowStepType = FlowStepTypeEnum.CURSOR_DRAG, FlowPointId = 5, FlowPointEndId = 6 });

            (result.Outcome, result.Message).ShouldBe((StepOutcomeEnum.FAILURE, _mouse.CannotMove));
        }

        [Theory]
        [InlineData(CursorScrollDirectionTypeEnum.DOWN, "scroll DOWN 3")]
        [InlineData(CursorScrollDirectionTypeEnum.UP, "scroll UP 3")]
        [InlineData(CursorScrollDirectionTypeEnum.LEFT, "scroll LEFT 3")]
        [InlineData(CursorScrollDirectionTypeEnum.RIGHT, "scroll RIGHT 3")]
        public async Task A_scroll_turns_the_wheel_its_count_in_its_direction(CursorScrollDirectionTypeEnum direction, string done)
        {
            ExecutionStep result = await Cursor(new FlowStep { Id = 1, FlowStepType = FlowStepTypeEnum.CURSOR_SCROLL, CursorScrollDirectionType = direction, LoopCount = 3 });

            _mouse.Actions.ShouldBe([done]);
            result.Location.ShouldBe(new Point(10, 20));
        }
    }
}
