using System.Drawing;

using Business.Input;
using Core.Enums;
using Core.Ports;
using static Business.Tests.TestToken;

namespace Business.Tests.Input
{
    /// <summary>
    /// What a click, a drag and a scroll are made of: the presses, the moves and the waits in one list, in
    /// the order the machine would get them.
    /// </summary>
    public sealed class MouseServiceTests
    {
        private readonly FakeMousePlatform _machine = new FakeMousePlatform();
        private readonly MouseService _mouseService;

        public MouseServiceTests()
        {
            _mouseService = new MouseService(_machine, new InstantClock(_machine.Actions));
        }

        [Fact]
        public async Task A_click_waits_out_the_move_before_it()
        {
            await _mouseService.ClickAsync(CursorButtonTypeEnum.RIGHT_BUTTON);

            _machine.Actions.ShouldBe(["wait 16", "RIGHT_BUTTON down", "RIGHT_BUTTON up"]);
        }

        [Fact]
        public async Task A_double_click_is_two_clicks_a_moment_apart()
        {
            await _mouseService.DoubleClickAsync(CursorButtonTypeEnum.LEFT_BUTTON);

            _machine.Actions.ShouldBe(["wait 16", "LEFT_BUTTON down", "LEFT_BUTTON up", "wait 40", "LEFT_BUTTON down", "LEFT_BUTTON up"]);
        }

        [Fact]
        public async Task A_button_stays_down_from_its_hold_to_its_release()
        {
            await _mouseService.HoldButtonAsync(CursorButtonTypeEnum.LEFT_BUTTON);
            _machine.Actions.ShouldBe(["wait 16", "LEFT_BUTTON down"]);

            _machine.Actions.Clear();
            await _mouseService.ReleaseButtonAsync(CursorButtonTypeEnum.LEFT_BUTTON);
            _machine.Actions.ShouldBe(["wait 16", "LEFT_BUTTON up"]);
        }

        [Fact]
        public async Task A_drag_travels_from_its_start_to_its_end_in_twenty_moves()
        {
            string? whyNot = await _mouseService.DragAsync(new Point(100, 50), new Point(300, 10), CursorButtonTypeEnum.LEFT_BUTTON);

            List<string> travel = Enumerable.Range(1, 20)
                .SelectMany(x => new[] { "wait 16", $"move {100 + x * 10},{50 - x * 2}" })
                .ToList();
            whyNot.ShouldBeNull();
            _machine.Actions.ShouldBe(["move 100,50", "wait 16", "LEFT_BUTTON down", .. travel, "wait 16", "LEFT_BUTTON up"]);
        }

        [Fact]
        public async Task A_drag_whose_start_is_not_reached_presses_nothing()
        {
            _machine.Reaches = x => false;

            string? whyNot = await _mouseService.DragAsync(new Point(100, 50), new Point(300, 10), CursorButtonTypeEnum.LEFT_BUTTON);

            whyNot.ShouldBe("100,50 is out of reach.");
            _machine.Actions.ShouldBe(["move 100,50"]);
        }

        // The end lies past the edge of the screen, at x 200.
        [Fact]
        public async Task A_drag_whose_end_is_not_reached_says_so_with_the_button_let_go_of()
        {
            _machine.Reaches = x => x.X < 200;

            string? whyNot = await _mouseService.DragAsync(new Point(100, 50), new Point(300, 50), CursorButtonTypeEnum.LEFT_BUTTON);

            whyNot.ShouldBe("300,50 is out of reach.");
            _machine.Actions[^1].ShouldBe("LEFT_BUTTON up");
        }

        // Two monitors of different heights leave a gap that neither shows.
        [Fact]
        public async Task A_drag_may_cross_a_gap_between_two_screens()
        {
            _machine.Reaches = x => x.X < 150 || x.X > 250;

            string? whyNot = await _mouseService.DragAsync(new Point(100, 50), new Point(300, 50), CursorButtonTypeEnum.LEFT_BUTTON);

            whyNot.ShouldBeNull();
        }

        [Fact]
        public async Task A_scroll_turns_the_wheel_a_notch_at_a_time()
        {
            await _mouseService.ScrollAsync(CursorScrollDirectionTypeEnum.DOWN, 3, Ct);

            _machine.Actions.ShouldBe(["wait 16", "scroll DOWN", "wait 20", "scroll DOWN", "wait 20", "scroll DOWN"]);
        }

        [Fact]
        public async Task A_stop_lands_between_two_notches()
        {
            using CancellationTokenSource stop = new CancellationTokenSource();
            _machine.OnScroll = stop.Cancel;

            await Should.ThrowAsync<OperationCanceledException>(() => _mouseService.ScrollAsync(CursorScrollDirectionTypeEnum.DOWN, 500, stop.Token));

            _machine.Actions.ShouldBe(["wait 16", "scroll DOWN"]);
        }

        [Fact]
        public async Task A_button_nothing_released_is_let_go_of_once()
        {
            await _mouseService.HoldButtonAsync(CursorButtonTypeEnum.LEFT_BUTTON);
            await _mouseService.HoldButtonAsync(CursorButtonTypeEnum.RIGHT_BUTTON);
            await _mouseService.ReleaseButtonAsync(CursorButtonTypeEnum.LEFT_BUTTON);

            _machine.Actions.Clear();
            _mouseService.ReleaseHeld();
            _mouseService.ReleaseHeld();

            _machine.Actions.ShouldBe(["RIGHT_BUTTON up"]);
        }

        // On Linux a move throws once the desktop has ended the session.
        [Fact]
        public async Task A_drag_that_breaks_on_the_way_is_among_what_is_held()
        {
            _machine.Reaches = x => x.X < 200 ? true : throw new InvalidOperationException("Desktop control is off.");
            await Should.ThrowAsync<InvalidOperationException>(() => _mouseService.DragAsync(new Point(100, 50), new Point(300, 50), CursorButtonTypeEnum.LEFT_BUTTON));

            _machine.Actions.Clear();
            _mouseService.ReleaseHeld();

            _machine.Actions.ShouldBe(["LEFT_BUTTON up"]);
        }


        // ================================================================
        // Private types
        // ================================================================

        private sealed class FakeMousePlatform : IMousePlatform
        {
            public List<string> Actions { get; } = new List<string>();

            public Func<Point, bool> Reaches { get; set; } = x => true;

            public Action? OnScroll { get; set; }

            public string? MoveCursor(int x, int y)
            {
                Actions.Add($"move {x},{y}");

                if (!Reaches(new Point(x, y)))
                    return $"{x},{y} is out of reach.";

                return null;
            }

            public void ButtonDown(CursorButtonTypeEnum button)
            {
                Actions.Add($"{button} down");
            }

            public void ButtonUp(CursorButtonTypeEnum button)
            {
                Actions.Add($"{button} up");
            }

            public void ScrollNotch(CursorScrollDirectionTypeEnum direction)
            {
                Actions.Add($"scroll {direction}");
                OnScroll?.Invoke();
            }

            public Point CursorPosition()
            {
                throw new NotImplementedException();
            }

            public uint ScrollPerNotch(bool isHorizontal)
            {
                throw new NotImplementedException();
            }

            public void StartFollowingCursor()
            {
                throw new NotImplementedException();
            }

            public void StopFollowingCursor()
            {
                throw new NotImplementedException();
            }
        }

        // A clock whose waits are over at once, each noted among the presses: "wait 16".
        private sealed class InstantClock : TimeProvider
        {
            private readonly List<string> _actions;

            public InstantClock(List<string> actions)
            {
                _actions = actions;
            }

            public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
            {
                _actions.Add($"wait {dueTime.TotalMilliseconds}");
                callback(state);

                return new EndedTimer();
            }
        }

        private sealed class EndedTimer : ITimer
        {
            public bool Change(TimeSpan dueTime, TimeSpan period)
            {
                return false;
            }

            public void Dispose()
            {
            }

            public ValueTask DisposeAsync()
            {
                return ValueTask.CompletedTask;
            }
        }
    }
}
