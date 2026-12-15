using Core.Enums;
using Core.Helpers;
using Core.Models.Database;

namespace Core.Tests.Helpers
{
    public sealed class FlowStepNameHelperTests
    {
        [Theory]
        [InlineData(CursorButtonActionTypeEnum.SINGLE_CLICK, CursorButtonTypeEnum.LEFT_BUTTON, "Click")]
        [InlineData(CursorButtonActionTypeEnum.SINGLE_CLICK, CursorButtonTypeEnum.RIGHT_BUTTON, "Right click")]
        [InlineData(CursorButtonActionTypeEnum.DOUBLE_CLICK, CursorButtonTypeEnum.LEFT_BUTTON, "Double click")]
        [InlineData(CursorButtonActionTypeEnum.DOUBLE_CLICK, CursorButtonTypeEnum.MIDDLE_BUTTON, "Double middle click")]
        [InlineData(CursorButtonActionTypeEnum.HOLD_CLICK, CursorButtonTypeEnum.LEFT_BUTTON, "Hold left button")]
        [InlineData(CursorButtonActionTypeEnum.RELEASE_CLICK, CursorButtonTypeEnum.RIGHT_BUTTON, "Release right button")]
        public void A_click_says_which_button_and_how(CursorButtonActionTypeEnum action, CursorButtonTypeEnum button, string expected)
        {
            FlowStep step = new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_CLICK, CursorButtonActionType = action, CursorButtonType = button };

            FlowStepNameHelper.NameOf(step).ShouldBe(expected);
        }

        // Never from the point or step it goes to, which could be renamed under it.
        [Fact]
        public void A_move_and_a_drag_say_nothing_of_where_they_go()
        {
            FlowStep find = new FlowStep { Name = "Find login" };
            FlowPoint corner = new FlowPoint { Name = "Corner" };

            FlowStepNameHelper.NameOf(new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_RELOCATE, FlowStepReference = find }).ShouldBe("Move cursor");
            FlowStepNameHelper.NameOf(new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_DRAG, FlowStepReference = find, FlowPointEnd = corner }).ShouldBe("Drag");
            FlowStepNameHelper.NameOf(new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_DRAG, CursorButtonType = CursorButtonTypeEnum.RIGHT_BUTTON }).ShouldBe("Right drag");
        }

        [Fact]
        public void A_scroll_and_a_wait_say_how_much()
        {
            FlowStepNameHelper.NameOf(new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_SCROLL, CursorScrollDirectionType = CursorScrollDirectionTypeEnum.UP, LoopCount = 3 }).ShouldBe("Scroll up 3");
            FlowStepNameHelper.NameOf(new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, WaitForMilliseconds = 90_000 }).ShouldBe("Wait 1m 30s");
            FlowStepNameHelper.NameOf(new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, WaitForMilliseconds = 500, WaitForMillisecondsMax = 2000 }).ShouldBe("Wait 500ms to 2s");
        }

        // What was typed is the user's: cut short, and kept clear of the brackets names are quoted in.
        [Fact]
        public void Typing_says_what_is_typed_and_keys_what_is_pressed()
        {
            FlowStep typing = new FlowStep { FlowStepType = FlowStepTypeEnum.KEYBOARD_INPUT, KeyboardInputType = KeyboardInputTypeEnum.TEXT, KeyboardInputText = "hello <[ there ]> and a great deal more besides" };
            FlowStep hold = new FlowStep { FlowStepType = FlowStepTypeEnum.KEYBOARD_INPUT, KeyboardInputType = KeyboardInputTypeEnum.COMBINATION, KeyboardKeyActionType = KeyboardKeyActionTypeEnum.HOLD, KeyboardInputText = "Ctrl" };

            FlowStepNameHelper.NameOf(typing).ShouldBe("Type hello there and a great deal m...");
            FlowStepNameHelper.NameOf(hold).ShouldBe("Hold Ctrl");
            FlowStepNameHelper.NameOf(new FlowStep { FlowStepType = FlowStepTypeEnum.KEYBOARD_INPUT }).ShouldBe("Type text");
        }

        [Fact]
        public void A_window_step_says_what_it_does_and_not_which_window_since_its_area_can_be_renamed()
        {
            FlowStepNameHelper.NameOf(new FlowStep { FlowStepType = FlowStepTypeEnum.WINDOW_FOCUS, FlowArea = new FlowArea { Name = "Browser" } }).ShouldBe("Focus window");
            FlowStepNameHelper.NameOf(new FlowStep { FlowStepType = FlowStepTypeEnum.WINDOW_RESIZE, WindowWidth = 1280, WindowHeight = 720 }).ShouldBe("Resize window to 1280x720");
            FlowStepNameHelper.NameOf(new FlowStep { FlowStepType = FlowStepTypeEnum.WINDOW_RELOCATE, FlowPoint = new FlowPoint { Name = "Left half" } }).ShouldBe("Move window");
            FlowStepNameHelper.NameOf(new FlowStep { FlowStepType = FlowStepTypeEnum.WINDOW_CLOSE }).ShouldBe("Close window");
            FlowStepNameHelper.NameOf(new FlowStep { FlowStepType = FlowStepTypeEnum.WINDOW_CLOSE, IsCloseForced = true }).ShouldBe("Close window, forced");
        }

        // The delay is a shutdown's alone, whatever another action still holds in the field.
        [Theory]
        [InlineData(SystemActionTypeEnum.LOCK_WORKSTATION, 90_000, "Lock workstation")]
        [InlineData(SystemActionTypeEnum.SLEEP_PC, 0, "Sleep PC")]
        [InlineData(SystemActionTypeEnum.SHUTDOWN_IN, 90_000, "Shut down in 1m 30s")]
        [InlineData(SystemActionTypeEnum.SHUTDOWN_IN, 0, "Shut down")]
        [InlineData(SystemActionTypeEnum.CANCEL_SHUTDOWN, 90_000, "Cancel shutdown")]
        public void A_system_action_says_what_it_does_and_a_shutdown_how_long_until_then(SystemActionTypeEnum action, int milliseconds, string name)
        {
            FlowStepNameHelper.NameOf(new FlowStep { FlowStepType = FlowStepTypeEnum.SYSTEM_ACTION, SystemActionType = action, WaitForMilliseconds = milliseconds }).ShouldBe(name);
        }

        // Nothing points at either, so the name only labels the tree.
        [Fact]
        public void An_end_says_its_verdict_and_a_notify_what_it_is()
        {
            FlowStepNameHelper.NameOf(new FlowStep { FlowStepType = FlowStepTypeEnum.END_EXECUTION, Message = "no login" }).ShouldBe("End as failed");
            FlowStepNameHelper.NameOf(new FlowStep { FlowStepType = FlowStepTypeEnum.END_EXECUTION, EndExecutionAsSuccess = true }).ShouldBe("End as passed");
            FlowStepNameHelper.NameOf(new FlowStep { FlowStepType = FlowStepTypeEnum.NOTIFY, Message = "done" }).ShouldBe("Notify");
        }

        [Fact]
        public void Other_steps_keep_the_name_they_were_given()
        {
            FlowStepNameHelper.IsNamedBySettings(FlowStepTypeEnum.SEARCH_IMAGE).ShouldBeFalse();
            FlowStepNameHelper.NameOf(new FlowStep { FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, Name = "Find login" }).ShouldBe("Find login");
        }

        [Theory]
        [InlineData(FlowStepTypeEnum.WINDOW_FOCUS, "", true)]
        [InlineData(FlowStepTypeEnum.WINDOW_FOCUS, "Focus window", true)]
        [InlineData(FlowStepTypeEnum.WINDOW_FOCUS, "focus WINDOW", true)]
        [InlineData(FlowStepTypeEnum.WINDOW_FOCUS, "Focus window 2", false)]
        [InlineData(FlowStepTypeEnum.WINDOW_FOCUS, "Bring it up", false)]
        [InlineData(FlowStepTypeEnum.WINDOW_CLOSE, "Close window", true)]
        [InlineData(FlowStepTypeEnum.WINDOW_RELOCATE, "Focus window", false)]
        [InlineData(FlowStepTypeEnum.SEARCH_IMAGE, "", false)]
        [InlineData(FlowStepTypeEnum.SEARCH_IMAGE, "Find login", false)]
        public void Only_a_window_step_can_still_have_the_name_its_settings_give(FlowStepTypeEnum type, string name, bool hasIt)
        {
            FlowStepNameHelper.IsNamedBySettings(type).ShouldBeFalse();
            FlowStepNameHelper.HasSettingsName(new FlowStep { FlowStepType = type, Name = name }).ShouldBe(hasIt);
        }
    }
}
