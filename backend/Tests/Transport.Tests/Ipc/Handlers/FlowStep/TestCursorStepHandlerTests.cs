using System.Drawing;
using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The Test button of a Move and a Drag, which moves the cursor as an execution would.</summary>
    public sealed class TestCursorStepHandlerTests : IAsyncDisposable
    {
        private const string OUT_OF_REACH = "is out of reach.";

        private readonly TestApp _app = new TestApp();
        private readonly FlowPoint _start = new FlowPoint { Name = "Start", LocationX = 10, LocationY = 20 };
        private readonly FlowPoint _end = new FlowPoint { Name = "End", LocationX = 30, LocationY = 40 };
        private readonly FlowPoint _lost;

        public TestCursorStepHandlerTests()
        {
            FlowArea window = new FlowArea { Name = "Game", Type = FlowAreaTypeEnum.APPLICATION, ProcessName = "game.exe" };
            _lost = new FlowPoint { Name = "In a closed window", FlowArea = window };
            _app.Database.SaveFlow(new Flow { Name = "Pan", FlowAreas = [window], FlowPoints = [_start, _end, _lost] });
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        private static FlowStepDto Step(FlowStepTypeEnum type, FlowPoint? from, FlowPoint? to = null)
        {
            return new FlowStepDto { FlowStepType = type, FlowPointId = from?.Id, FlowPointEndId = to?.Id };
        }

        [Fact]
        public async Task A_move_goes_to_its_location()
        {
            await _app.DoAsync("FlowStep.testCursor", Step(FlowStepTypeEnum.CURSOR_RELOCATE, _end));

            _app.Mouse.Actions.ShouldBe(["move 30,40"]);
        }

        [Theory]
        [InlineData(null, "LEFT_BUTTON")]
        [InlineData(CursorButtonTypeEnum.RIGHT_BUTTON, "RIGHT_BUTTON")]
        public async Task A_drag_holds_its_button_from_one_location_to_the_other(CursorButtonTypeEnum? button, string held)
        {
            FlowStepDto drag = Step(FlowStepTypeEnum.CURSOR_DRAG, _start, _end);
            drag.CursorButtonType = button;

            await _app.DoAsync("FlowStep.testCursor", drag);

            List<string> actions = _app.Mouse.Actions;
            actions.Take(2).ShouldBe(["move 10,20", $"{held} down"]);
            actions.TakeLast(2).ShouldBe(["move 30,40", $"{held} up"]);
        }

        [Theory]
        [InlineData(FlowStepTypeEnum.CURSOR_RELOCATE)]
        [InlineData(FlowStepTypeEnum.CURSOR_DRAG)]
        public async Task A_location_the_cursor_cannot_get_to_is_told(FlowStepTypeEnum type)
        {
            _app.Mouse.Reaches = x => x != new Point(10, 20);

            (await _app.RefusedAsync("FlowStep.testCursor", Step(type, _start, _end))).ShouldBe($"10,20 {OUT_OF_REACH}");
        }

        // A step result exists only while the flow executes.
        [Fact]
        public async Task A_step_that_goes_by_a_result_is_not_tested()
        {
            const string WHY = "A step result exists only while the flow executes, so only saved locations can be tested.";

            (await _app.RefusedAsync("FlowStep.testCursor", Step(FlowStepTypeEnum.CURSOR_RELOCATE, null))).ShouldBe(WHY);
            (await _app.RefusedAsync("FlowStep.testCursor", Step(FlowStepTypeEnum.CURSOR_DRAG, _start))).ShouldBe(WHY);
            (await _app.RefusedAsync("FlowStep.testCursor", Step(FlowStepTypeEnum.CURSOR_DRAG, null, _end))).ShouldBe(WHY);
            _app.Mouse.Actions.ShouldBeEmpty();
        }

        [Fact]
        public async Task A_location_that_is_not_on_screen_moves_nothing()
        {
            const string WHY = "No window matches \"Game\".";

            (await _app.RefusedAsync("FlowStep.testCursor", Step(FlowStepTypeEnum.CURSOR_RELOCATE, _lost))).ShouldBe(WHY);
            (await _app.RefusedAsync("FlowStep.testCursor", Step(FlowStepTypeEnum.CURSOR_DRAG, _lost, _end))).ShouldBe(WHY);
            (await _app.RefusedAsync("FlowStep.testCursor", Step(FlowStepTypeEnum.CURSOR_DRAG, _start, _lost))).ShouldBe(WHY);
            _app.Mouse.Actions.ShouldBeEmpty();
        }

        [Fact]
        public async Task A_step_that_moves_nothing_cannot_be_tested()
        {
            (await _app.RefusedAsync("FlowStep.testCursor", Step(FlowStepTypeEnum.CURSOR_CLICK, _start))).ShouldBe("Only a Move or a Drag can be tested.");
        }
    }
}
