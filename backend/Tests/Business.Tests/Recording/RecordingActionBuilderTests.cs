using System.Globalization;

using Business.Recording.ActionBuilder;
using Core.Enums;
using Core.Enums.Business;
using Core.Models.Business;
using Core.Models.Dtos;

namespace Business.Tests.Recording
{
    /// <summary>
    /// What raw input folds into: the actions a person would say they did.
    /// </summary>
    public sealed class RecordingActionBuilderTests
    {
        private static readonly DateTime START = new DateTime(2026, 10, 9, 12, 0, 0);

        private readonly List<RecordedInput> _events = new List<RecordedInput>();
        private readonly HashSet<KeyCodeEnum> _keysDown = new HashSet<KeyCodeEnum>();

        private List<RecordedActionDto> Build()
        {
            return RecordingActionBuilder.Build(_events);
        }

        private RecordingActionBuilderTests Press(int ms, int x, int y, CursorButtonTypeEnum button = CursorButtonTypeEnum.LEFT_BUTTON)
        {
            _events.Add(new RecordedInput { Type = RecordedInputTypeEnum.BUTTON_DOWN, PhysicalX = x, PhysicalY = y, CursorButtonType = button, CreatedOn = START.AddMilliseconds(ms), Index = _events.Count });
            return this;
        }

        private RecordingActionBuilderTests Release(int ms, int x, int y, CursorButtonTypeEnum button = CursorButtonTypeEnum.LEFT_BUTTON)
        {
            _events.Add(new RecordedInput { Type = RecordedInputTypeEnum.BUTTON_UP, PhysicalX = x, PhysicalY = y, CursorButtonType = button, CreatedOn = START.AddMilliseconds(ms), Index = _events.Count });
            return this;
        }

        private RecordingActionBuilderTests Click(int ms, int x, int y)
        {
            return Press(ms, x, y).Release(ms + 50, x, y);
        }

        // Wheel units as Windows reports them: 120 to a notch.
        private RecordingActionBuilderTests Turn(int ms, CursorScrollDirectionTypeEnum direction, int rotation)
        {
            _events.Add(new RecordedInput { Type = RecordedInputTypeEnum.CURSOR_SCROLL, PhysicalX = 10, PhysicalY = 20, ScrollDirection = direction, ScrollRotation = rotation, ScrollUnitsPerNotch = 120, CreatedOn = START.AddMilliseconds(ms) });
            return this;
        }

        private RecordingActionBuilderTests Scroll(int ms, CursorScrollDirectionTypeEnum direction, int notches = 1)
        {
            return Turn(ms, direction, notches * 120);
        }

        // The hook writes the character the layout typed onto every key, as these do: a US layout's,
        // unless the test says what the key typed.
        private RecordingActionBuilderTests Down(int ms, KeyCodeEnum key, string? typed = null)
        {
            string? character = typed ?? UsCharacter(key);
            _keysDown.Add(key);

            _events.Add(new RecordedInput { Type = RecordedInputTypeEnum.KEY_DOWN, KeyCode = key, CreatedOn = START.AddMilliseconds(ms) });

            if (character != null)
                _events.Add(new RecordedInput { Type = RecordedInputTypeEnum.KEY_TYPED, KeyCode = key, TypedCharacter = character, CreatedOn = START.AddMilliseconds(ms) });

            return this;
        }

        // What a US layout types for the letters, digits and space these tests press.
        private string? UsCharacter(KeyCodeEnum key)
        {
            bool isShifted = IsDown(KeyCodeEnum.LeftShift, KeyCodeEnum.RightShift);

            if (IsDown(KeyCodeEnum.LeftCtrl, KeyCodeEnum.RightCtrl) || IsDown(KeyCodeEnum.LeftAlt, KeyCodeEnum.RightAlt) || IsDown(KeyCodeEnum.LeftMeta, KeyCodeEnum.RightMeta))
                return null;

            if (key == KeyCodeEnum.Space)
                return " ";

            if (key >= KeyCodeEnum.Num0 && key <= KeyCodeEnum.Num9 && !isShifted)
                return (key - KeyCodeEnum.Num0).ToString(CultureInfo.InvariantCulture);

            string name = key.ToString();
            if (name.Length != 1)
                return null;

            if (isShifted)
                return name;

            return name.ToLowerInvariant();
        }

        private RecordingActionBuilderTests Up(int ms, KeyCodeEnum key)
        {
            _keysDown.Remove(key);

            _events.Add(new RecordedInput { Type = RecordedInputTypeEnum.KEY_UP, KeyCode = key, CreatedOn = START.AddMilliseconds(ms) });
            return this;
        }

        private bool IsDown(KeyCodeEnum left, KeyCodeEnum right)
        {
            return _keysDown.Contains(left) || _keysDown.Contains(right);
        }

        private RecordingActionBuilderTests Key(int ms, KeyCodeEnum key, string? typed = null)
        {
            return Down(ms, key, typed).Up(ms + 30, key);
        }

        // ================================================================
        // Clicks and drags
        // ================================================================

        [Fact]
        public void A_press_and_release_in_place_is_one_click()
        {
            Click(0, 100, 200).Key(100, KeyCodeEnum.A);

            RecordedActionDto click = Build()[0];

            click.Kind.ShouldBe(RecordedActionKindEnum.CLICK);
            (click.LocationX, click.LocationY).ShouldBe((100, 200));
            click.CursorButtonType.ShouldBe(CursorButtonTypeEnum.LEFT_BUTTON);
            click.CursorButtonActionType.ShouldBe(CursorButtonActionTypeEnum.SINGLE_CLICK);
            click.Summary.ShouldBe("Clicked at 100, 200");
        }

        [Fact]
        public void A_release_within_five_pixels_is_still_a_click()
        {
            Press(0, 100, 200).Release(50, 105, 195).Key(100, KeyCodeEnum.A);

            Build()[0].Kind.ShouldBe(RecordedActionKindEnum.CLICK);
        }

        [Fact]
        public void A_release_further_away_is_a_drag_from_the_press_to_the_release()
        {
            Press(0, 100, 200).Release(300, 160, 200).Key(400, KeyCodeEnum.A);

            RecordedActionDto drag = Build()[0];

            drag.Kind.ShouldBe(RecordedActionKindEnum.DRAG);
            (drag.LocationX, drag.LocationY, drag.LocationEndX, drag.LocationEndY).ShouldBe((100, 200, 160, 200));
        }

        [Fact]
        public void Two_presses_close_together_at_one_spot_are_a_double_click()
        {
            Click(0, 100, 200).Click(150, 103, 202).Key(400, KeyCodeEnum.A);

            List<RecordedActionDto> actions = Build();

            actions[0].CursorButtonActionType.ShouldBe(CursorButtonActionTypeEnum.DOUBLE_CLICK);
            actions[1].Kind.ShouldBe(RecordedActionKindEnum.TYPING);
        }

        [Fact]
        public void Two_presses_more_than_half_a_second_apart_are_two_clicks()
        {
            Click(0, 100, 200).Click(520, 100, 200).Key(700, KeyCodeEnum.A);

            Build().Count(x => x.Kind == RecordedActionKindEnum.CLICK).ShouldBe(2);
        }

        [Fact]
        public void Two_presses_at_different_spots_are_two_clicks()
        {
            Click(0, 100, 200).Click(150, 140, 200).Key(400, KeyCodeEnum.A);

            Build().Count(x => x.Kind == RecordedActionKindEnum.CLICK).ShouldBe(2);
        }

        [Fact]
        public void A_click_names_the_screenshot_taken_at_its_press()
        {
            Click(0, 100, 200).Key(100, KeyCodeEnum.A);
            _events[0].HasScreenshot = true;

            Build()[0].ScreenshotIndex.ShouldBe(0);
        }

        // The click that stops the recording lands on StepinFlow, and the session never records
        // it, so the last click here is one the tester meant.
        [Fact]
        public void The_last_click_is_kept()
        {
            Key(0, KeyCodeEnum.A).Click(100, 100, 200);

            Build().Last().Kind.ShouldBe(RecordedActionKindEnum.CLICK);
        }

        [Fact]
        public void A_click_carries_the_window_it_landed_on()
        {
            Click(0, 100, 200);
            _events[0].Window = RecordedWindowEnum.SAME_APPLICATION;

            Build()[0].Window.ShouldBe(RecordedWindowEnum.SAME_APPLICATION);
        }

        // ================================================================
        // Gestures
        // ================================================================

        private RecordingActionBuilderTests Gesture(int ms, int x, int y, RecordingGestureEnum gesture)
        {
            _events.Add(new RecordedInput { Type = RecordedInputTypeEnum.GESTURE, PhysicalX = x, PhysicalY = y, Gesture = gesture, CreatedOn = START.AddMilliseconds(ms), Index = _events.Count });
            return this;
        }

        [Fact]
        public void A_check_is_marked_where_the_cursor_was()
        {
            Gesture(0, 100, 200, RecordingGestureEnum.CHECK);

            RecordedActionDto check = Build().ShouldHaveSingleItem();

            check.Kind.ShouldBe(RecordedActionKindEnum.CHECK);
            (check.LocationX, check.LocationY).ShouldBe((100, 200));
            check.Summary.ShouldBe("Marked a check at 100, 200");
        }

        [Fact]
        public void Two_checks_at_one_spot_are_two_rather_than_a_double_click()
        {
            Gesture(0, 100, 200, RecordingGestureEnum.CHECK).Gesture(200, 100, 200, RecordingGestureEnum.CHECK);

            Build().Select(x => x.Kind).ShouldBe([RecordedActionKindEnum.CHECK, RecordedActionKindEnum.CHECK]);
        }

        [Fact]
        public void A_check_right_after_a_click_at_its_spot_is_no_double_click_either()
        {
            Click(0, 100, 200).Gesture(200, 100, 200, RecordingGestureEnum.CHECK);

            List<RecordedActionDto> actions = Build();

            actions.Select(x => x.Kind).ShouldBe([RecordedActionKindEnum.CLICK, RecordedActionKindEnum.CHECK]);
            actions[0].CursorButtonActionType.ShouldBe(CursorButtonActionTypeEnum.SINGLE_CLICK);
        }

        // Made with a key, it comes in the middle of a word as easily as between two clicks.
        [Fact]
        public void A_check_between_two_keys_parts_what_was_typed()
        {
            Down(0, KeyCodeEnum.A).Up(50, KeyCodeEnum.A).Gesture(100, 100, 200, RecordingGestureEnum.CHECK).Down(200, KeyCodeEnum.B).Up(250, KeyCodeEnum.B);

            Build().Select(x => (x.Kind, x.Text)).ShouldBe(
            [
                (RecordedActionKindEnum.TYPING, "a"),
                (RecordedActionKindEnum.CHECK, null),
                (RecordedActionKindEnum.TYPING, "b"),
            ]);
        }

        [Fact]
        public void A_substitute_is_a_step_that_is_not_a_click()
        {
            Gesture(0, 100, 200, RecordingGestureEnum.SUBSTITUTE).Click(500, 300, 400);

            Build().Select(x => x.Kind).ShouldBe([RecordedActionKindEnum.SUBSTITUTE, RecordedActionKindEnum.CLICK]);
        }

        // ================================================================
        // Scrolling
        // ================================================================

        [Fact]
        public void Notches_in_one_direction_are_one_scroll()
        {
            Scroll(0, CursorScrollDirectionTypeEnum.DOWN).Scroll(40, CursorScrollDirectionTypeEnum.DOWN, 2).Scroll(80, CursorScrollDirectionTypeEnum.UP);

            List<RecordedActionDto> actions = Build();

            actions.Select(x => (x.ScrollDirection, x.ScrollAmount)).ShouldBe(
            [
                (CursorScrollDirectionTypeEnum.DOWN, 3),
                (CursorScrollDirectionTypeEnum.UP, 1),
            ]);
        }

        [Fact]
        public void A_key_pressed_between_notches_leaves_the_scroll_whole()
        {
            Scroll(0, CursorScrollDirectionTypeEnum.DOWN).Key(20, KeyCodeEnum.A).Scroll(80, CursorScrollDirectionTypeEnum.DOWN);

            List<RecordedActionDto> actions = Build();

            actions.Select(x => x.Kind).ShouldBe([RecordedActionKindEnum.SCROLL, RecordedActionKindEnum.TYPING]);
            actions[0].ScrollAmount.ShouldBe(2);
        }

        [Fact]
        public void A_touchpad_s_slices_add_up_to_whole_notches()
        {
            for (int i = 0; i < 8; i++)
                Turn(i * 10, CursorScrollDirectionTypeEnum.DOWN, 30);

            Build().Single().ScrollAmount.ShouldBe(2);
        }

        [Fact]
        public void A_turn_short_of_a_notch_is_still_one()
        {
            Turn(0, CursorScrollDirectionTypeEnum.UP, 30);

            Build().Single().ScrollAmount.ShouldBe(1);
        }

        // Nothing between a press and its release is skipped over.
        [Fact]
        public void A_scroll_during_a_drag_is_kept_after_it()
        {
            Press(0, 100, 200).Scroll(100, CursorScrollDirectionTypeEnum.DOWN).Release(300, 160, 200);

            Build().Select(x => x.Kind).ShouldBe([RecordedActionKindEnum.DRAG, RecordedActionKindEnum.SCROLL]);
        }

        // ================================================================
        // Keys
        // ================================================================

        [Fact]
        public void Letters_typed_in_a_row_are_one_entry_and_shift_raises_them()
        {
            Down(0, KeyCodeEnum.LeftShift).Key(10, KeyCodeEnum.H).Up(50, KeyCodeEnum.LeftShift).Key(100, KeyCodeEnum.I).Key(200, KeyCodeEnum.Space).Key(300, KeyCodeEnum.Num1);

            RecordedActionDto typed = Build().ShouldHaveSingleItem();

            typed.Kind.ShouldBe(RecordedActionKindEnum.TYPING);
            typed.Text.ShouldBe("Hi 1");
        }

        // Caps Lock may have been on before the recording started, and the layout has applied it.
        [Fact]
        public void Caps_Lock_is_already_in_the_characters_typed()
        {
            Key(0, KeyCodeEnum.O, "O").Key(100, KeyCodeEnum.K, "K").Key(200, KeyCodeEnum.Num1);

            Build().ShouldHaveSingleItem().Text.ShouldBe("OK1");
        }

        [Fact]
        public void Another_layout_types_its_own_letters()
        {
            Key(0, KeyCodeEnum.A, "α").Key(100, KeyCodeEnum.B, "β");

            Build().ShouldHaveSingleItem().Text.ShouldBe("αβ");
        }

        // Which symbol Shift gives is the layout's to say, and it has.
        [Fact]
        public void A_symbol_typed_with_Shift_stays_in_the_entry()
        {
            Down(0, KeyCodeEnum.LeftShift).Key(10, KeyCodeEnum.H).Up(40, KeyCodeEnum.LeftShift).Key(100, KeyCodeEnum.I)
                .Down(200, KeyCodeEnum.LeftShift).Key(210, KeyCodeEnum.Num1, "!").Up(260, KeyCodeEnum.LeftShift);

            Build().ShouldHaveSingleItem().Text.ShouldBe("Hi!");
        }

        // Ctrl and Alt together are AltGr - "@" on a German keyboard - and replayed as the keys, for
        // the layout to make the "@" again.
        [Fact]
        public void AltGr_is_held_around_its_key()
        {
            Down(0, KeyCodeEnum.LeftCtrl).Down(5, KeyCodeEnum.RightAlt).Key(50, KeyCodeEnum.Q, "@").Up(100, KeyCodeEnum.RightAlt).Up(110, KeyCodeEnum.LeftCtrl);

            Build().Select(x => (x.Kind, x.Text)).ShouldBe(
            [
                (RecordedActionKindEnum.KEY_HOLD, "Ctrl"),
                (RecordedActionKindEnum.KEY_HOLD, "Alt"),
                (RecordedActionKindEnum.KEY_COMBINATION, "Q"),
                (RecordedActionKindEnum.KEY_RELEASE, "Alt"),
                (RecordedActionKindEnum.KEY_RELEASE, "Ctrl"),
            ]);
        }

        // Linux has one key for it, which says it typed nothing yet, so "€" is a letter like any other.
        [Fact]
        public void AltGr_on_Linux_is_part_of_the_text()
        {
            Key(0, KeyCodeEnum.Num5).Down(100, KeyCodeEnum.RightAlt, "").Key(150, KeyCodeEnum.E, "€").Up(200, KeyCodeEnum.RightAlt).Key(300, KeyCodeEnum.A);

            Build().ShouldHaveSingleItem().Text.ShouldBe("5€a");
        }

        [Fact]
        public void Shift_with_AltGr_on_Linux_is_part_of_the_text()
        {
            Down(0, KeyCodeEnum.LeftShift).Down(10, KeyCodeEnum.RightAlt, "").Key(50, KeyCodeEnum.Num1, "¹").Up(100, KeyCodeEnum.RightAlt).Up(110, KeyCodeEnum.LeftShift);

            Build().ShouldHaveSingleItem().Text.ShouldBe("¹");
        }

        [Fact]
        public void A_key_that_types_nothing_under_AltGr_on_Linux_ends_the_text()
        {
            Down(0, KeyCodeEnum.RightAlt, "").Key(50, KeyCodeEnum.E, "€").Key(150, KeyCodeEnum.Enter).Up(200, KeyCodeEnum.RightAlt).Key(300, KeyCodeEnum.A);

            Build().Select(x => (x.Kind, x.Text)).ShouldBe(
            [
                (RecordedActionKindEnum.TYPING, "€"),
                (RecordedActionKindEnum.KEY_COMBINATION, "Enter"),
                (RecordedActionKindEnum.TYPING, "a"),
            ]);
        }

        [Fact]
        public void Ctrl_with_AltGr_on_Linux_is_still_a_shortcut()
        {
            Down(0, KeyCodeEnum.RightAlt, "").Down(10, KeyCodeEnum.LeftCtrl).Key(50, KeyCodeEnum.E).Up(100, KeyCodeEnum.LeftCtrl).Up(110, KeyCodeEnum.RightAlt);

            Build().Select(x => x.Text).ShouldBe(["Ctrl", "E", "Ctrl"]);
        }

        // Linux says an accent key typed nothing yet, and the letter after it has the accent.
        [Fact]
        public void An_accent_key_on_Linux_is_part_of_its_letter()
        {
            Key(0, KeyCodeEnum.K, "κ").Key(100, KeyCodeEnum.Semicolon, "").Key(200, KeyCodeEnum.E, "έ").Key(300, KeyCodeEnum.R, "ρ");

            Build().ShouldHaveSingleItem().Text.ShouldBe("κέρ");
        }

        [Fact]
        public void AltGr_or_an_accent_key_with_nothing_after_it_is_no_action()
        {
            Key(0, KeyCodeEnum.RightAlt, "").Key(100, KeyCodeEnum.Semicolon, "");

            Build().ShouldBeEmpty();
        }

        // GNOME offers Caps Lock for the Compose key.
        [Fact]
        public void Caps_Lock_as_the_Compose_key_leaves_the_text_whole()
        {
            Key(0, KeyCodeEnum.A).Key(100, KeyCodeEnum.CapsLock, "").Key(200, KeyCodeEnum.Quote, "").Key(300, KeyCodeEnum.E, "é");

            Build().ShouldHaveSingleItem().Text.ShouldBe("aé");
        }

        // Alt opens a menu, whatever the layout says the key typed.
        [Fact]
        public void A_letter_under_Alt_is_pressed_even_with_a_character()
        {
            Down(0, KeyCodeEnum.LeftAlt).Key(50, KeyCodeEnum.F, "f").Up(150, KeyCodeEnum.LeftAlt);

            Build().Select(x => x.Text).ShouldBe(["Alt", "F", "Alt"]);
        }

        [Fact]
        public void A_key_that_types_a_control_character_is_pressed()
        {
            Key(0, KeyCodeEnum.Enter, "\r");

            RecordedActionDto press = Build().ShouldHaveSingleItem();

            press.Kind.ShouldBe(RecordedActionKindEnum.KEY_COMBINATION);
            press.Text.ShouldBe("Enter");
        }

        // A key the list lacks, as a Japanese keyboard's Kana key is, would be a press of nothing.
        [Fact]
        public void A_key_outside_the_list_that_types_nothing_is_left_out()
        {
            Key(0, KeyCodeEnum.A).Down(100, KeyCodeEnum.Unknown).Down(200, KeyCodeEnum.Unknown).Up(250, KeyCodeEnum.Unknown).Key(300, KeyCodeEnum.Enter);

            Build().Select(x => (x.Kind, x.Text)).ShouldBe(
            [
                (RecordedActionKindEnum.TYPING, "a"),
                (RecordedActionKindEnum.KEY_COMBINATION, "Enter"),
            ]);
        }

        [Fact]
        public void A_key_outside_the_list_that_types_a_character_is_text()
        {
            Key(0, KeyCodeEnum.Unknown, "ö");

            RecordedActionDto typing = Build().ShouldHaveSingleItem();

            (typing.Kind, typing.Text).ShouldBe((RecordedActionKindEnum.TYPING, "ö"));
        }

        // Every modifier is a hold of its own, and the key goes between: replayed, that is Ctrl+C.
        // A modifier is often let go a moment before the letter, and the release still comes after it.
        [Fact]
        public void Ctrl_and_a_letter_is_a_hold_around_the_key_even_when_ctrl_comes_up_first()
        {
            Down(0, KeyCodeEnum.LeftCtrl).Down(50, KeyCodeEnum.C).Up(80, KeyCodeEnum.LeftCtrl).Up(100, KeyCodeEnum.C);

            Build().Select(x => (x.Kind, x.Text)).ShouldBe(
            [
                (RecordedActionKindEnum.KEY_HOLD, "Ctrl"),
                (RecordedActionKindEnum.KEY_COMBINATION, "C"),
                (RecordedActionKindEnum.KEY_RELEASE, "Ctrl"),
            ]);
        }

        [Fact]
        public void Modifiers_are_held_in_the_order_they_went_down()
        {
            Down(0, KeyCodeEnum.LeftShift).Down(10, KeyCodeEnum.RightCtrl).Key(50, KeyCodeEnum.S);

            Build().Select(x => x.Text).ShouldBe(["Shift", "Ctrl", "S"]);
        }

        [Fact]
        public void Enter_ends_the_typing_and_stands_on_its_own()
        {
            Key(0, KeyCodeEnum.A).Key(100, KeyCodeEnum.B).Key(200, KeyCodeEnum.Enter).Key(300, KeyCodeEnum.C);

            Build().Select(x => (x.Kind, x.Text)).ShouldBe(
            [
                (RecordedActionKindEnum.TYPING, "ab"),
                (RecordedActionKindEnum.KEY_COMBINATION, "Enter"),
                (RecordedActionKindEnum.TYPING, "c"),
            ]);
        }

        // Auto-repeat arrives as more key-downs with no key-up between them.
        [Fact]
        public void A_held_key_is_one_press_that_says_how_long()
        {
            Down(0, KeyCodeEnum.Backspace).Down(500, KeyCodeEnum.Backspace).Down(530, KeyCodeEnum.Backspace).Up(1200, KeyCodeEnum.Backspace);

            RecordedActionDto held = Build().ShouldHaveSingleItem();

            held.HoldMilliseconds.ShouldBe(1200);
            held.Summary.ShouldBe("Pressed Backspace, held 1.2s");
        }

        [Theory]
        [InlineData(499, "Pressed Delete")]
        [InlineData(500, "Pressed Delete, held 0.5s")]
        public void A_key_is_held_by_its_time_as_Linux_tells_no_repeats(int milliseconds, string summary)
        {
            Down(0, KeyCodeEnum.Delete).Up(milliseconds, KeyCodeEnum.Delete);

            Build().ShouldHaveSingleItem().Summary.ShouldBe(summary);
        }

        // Win on its own opens the Start menu.
        [Fact]
        public void A_modifier_pressed_on_its_own_is_held_and_released()
        {
            Key(0, KeyCodeEnum.LeftMeta);

            Build().Select(x => (x.Kind, x.Text)).ShouldBe(
            [
                (RecordedActionKindEnum.KEY_HOLD, "Win"),
                (RecordedActionKindEnum.KEY_RELEASE, "Win"),
            ]);
        }

        [Fact]
        public void A_space_typed_with_Shift_still_down_stays_in_the_entry()
        {
            Down(0, KeyCodeEnum.LeftShift).Key(10, KeyCodeEnum.I).Key(60, KeyCodeEnum.Space).Up(100, KeyCodeEnum.LeftShift).Key(150, KeyCodeEnum.A);

            Build().ShouldHaveSingleItem().Text.ShouldBe("I a");
        }

        // Fast typing overlaps keys: the next goes down before the last comes up.
        [Fact]
        public void Keys_that_overlap_are_each_typed_once()
        {
            Down(0, KeyCodeEnum.T).Down(40, KeyCodeEnum.H).Up(60, KeyCodeEnum.T).Down(80, KeyCodeEnum.E).Up(100, KeyCodeEnum.H).Up(130, KeyCodeEnum.E);

            Build().ShouldHaveSingleItem().Text.ShouldBe("the");
        }

        [Fact]
        public void A_modifier_after_typing_ends_the_entry()
        {
            Key(0, KeyCodeEnum.A).Key(100, KeyCodeEnum.B).Down(200, KeyCodeEnum.LeftCtrl).Key(250, KeyCodeEnum.A).Up(300, KeyCodeEnum.LeftCtrl);

            Build().Select(x => (x.Kind, x.Text)).ShouldBe(
            [
                (RecordedActionKindEnum.TYPING, "ab"),
                (RecordedActionKindEnum.KEY_HOLD, "Ctrl"),
                (RecordedActionKindEnum.KEY_COMBINATION, "A"),
                (RecordedActionKindEnum.KEY_RELEASE, "Ctrl"),
            ]);
        }

        [Fact]
        public void Ctrl_held_over_two_letters_is_one_hold_around_both()
        {
            Down(0, KeyCodeEnum.LeftCtrl).Key(50, KeyCodeEnum.C).Key(150, KeyCodeEnum.V).Up(250, KeyCodeEnum.LeftCtrl);

            Build().Select(x => x.Text).ShouldBe(["Ctrl", "C", "V", "Ctrl"]);
        }

        // Shift is in a capital, but Shift+Tab is not a character: Shift is held around it.
        [Fact]
        public void Shift_over_a_key_that_types_nothing_is_held_around_it()
        {
            Down(0, KeyCodeEnum.LeftShift).Key(50, KeyCodeEnum.Tab).Up(150, KeyCodeEnum.LeftShift);

            Build().Select(x => (x.Kind, x.Text)).ShouldBe(
            [
                (RecordedActionKindEnum.KEY_HOLD, "Shift"),
                (RecordedActionKindEnum.KEY_COMBINATION, "Tab"),
                (RecordedActionKindEnum.KEY_RELEASE, "Shift"),
            ]);
        }

        // ================================================================
        // Typing entries
        // ================================================================

        [Fact]
        public void A_Backspace_inside_an_entry_takes_back_what_it_typed()
        {
            Key(0, KeyCodeEnum.H).Key(100, KeyCodeEnum.I).Key(200, KeyCodeEnum.X).Key(300, KeyCodeEnum.Backspace).Key(400, KeyCodeEnum.S);

            Build().ShouldHaveSingleItem().Text.ShouldBe("his");
        }

        [Fact]
        public void A_held_Backspace_takes_back_a_character_for_every_repeat()
        {
            Key(0, KeyCodeEnum.A).Key(100, KeyCodeEnum.B).Key(200, KeyCodeEnum.C).Down(300, KeyCodeEnum.Backspace).Down(800, KeyCodeEnum.Backspace).Up(830, KeyCodeEnum.Backspace);

            Build().ShouldHaveSingleItem().Text.ShouldBe("a");
        }

        // What it took back was there before the recording, so the flow has to press it too.
        [Fact]
        public void A_Backspace_taking_back_more_than_the_entry_typed_stands_on_its_own()
        {
            Key(0, KeyCodeEnum.A).Down(100, KeyCodeEnum.Backspace).Down(600, KeyCodeEnum.Backspace).Up(630, KeyCodeEnum.Backspace);

            Build().Select(x => (x.Kind, x.Text)).ShouldBe(
            [
                (RecordedActionKindEnum.TYPING, "a"),
                (RecordedActionKindEnum.KEY_COMBINATION, "Backspace"),
            ]);
        }

        [Fact]
        public void A_Backspace_never_takes_back_a_whole_entry()
        {
            Key(0, KeyCodeEnum.A).Key(100, KeyCodeEnum.Backspace).Click(200, 100, 200);

            Build().Select(x => (x.Kind, x.Text)).ShouldBe(
            [
                (RecordedActionKindEnum.TYPING, "a"),
                (RecordedActionKindEnum.KEY_COMBINATION, "Backspace"),
                (RecordedActionKindEnum.CLICK, null),
            ]);
        }

        // Each repeat typed the character again, as the field showed.
        [Fact]
        public void A_held_character_types_every_repeat()
        {
            Down(0, KeyCodeEnum.A).Down(500, KeyCodeEnum.A).Down(530, KeyCodeEnum.A).Up(600, KeyCodeEnum.A);

            Build().ShouldHaveSingleItem().Text.ShouldBe("aaa");
        }

        // A dialog took focus mid-word, and the rest of it went there.
        [Fact]
        public void Typing_into_another_window_is_another_entry()
        {
            Key(0, KeyCodeEnum.A).Key(100, KeyCodeEnum.B);
            _events.First(x => x.KeyCode == KeyCodeEnum.B && x.Type == RecordedInputTypeEnum.KEY_DOWN).WindowHandle = new WindowHandle(7);

            Build().Select(x => x.Text).ShouldBe(["a", "b"]);
        }

        // ================================================================
        // Keys and clicks together
        // ================================================================

        [Fact]
        public void A_modifier_held_over_a_click_is_a_hold_before_it_and_a_release_after()
        {
            Down(0, KeyCodeEnum.LeftCtrl).Click(50, 100, 200).Up(150, KeyCodeEnum.LeftCtrl);

            Build().Select(x => (x.Kind, x.Text)).ShouldBe(
            [
                (RecordedActionKindEnum.KEY_HOLD, "Ctrl"),
                (RecordedActionKindEnum.CLICK, null),
                (RecordedActionKindEnum.KEY_RELEASE, "Ctrl"),
            ]);
        }

        // Read with the click, a Ctrl let go before the button stayed held for every key after it.
        [Fact]
        public void A_modifier_let_go_during_a_click_is_let_go()
        {
            Down(0, KeyCodeEnum.LeftCtrl).Press(50, 100, 200).Up(80, KeyCodeEnum.LeftCtrl).Release(100, 100, 200).Key(300, KeyCodeEnum.H);

            List<RecordedActionDto> actions = Build();

            actions.Select(x => x.Kind).ShouldBe(
            [
                RecordedActionKindEnum.KEY_HOLD,
                RecordedActionKindEnum.CLICK,
                RecordedActionKindEnum.KEY_RELEASE,
                RecordedActionKindEnum.TYPING,
            ]);
            actions[^1].Text.ShouldBe("h");
        }

        // Pressed again with Ctrl, the shortcut would let go of the Ctrl the click needs.
        [Fact]
        public void A_shortcut_under_a_held_modifier_leaves_the_modifier_to_the_hold()
        {
            Down(0, KeyCodeEnum.LeftCtrl).Key(50, KeyCodeEnum.C).Click(200, 100, 200).Up(300, KeyCodeEnum.LeftCtrl);

            Build().Select(x => x.Text).ShouldBe(["Ctrl", "C", null, "Ctrl"]);
        }

        [Fact]
        public void A_modifier_held_over_a_scroll_is_held_around_it()
        {
            Down(0, KeyCodeEnum.RightShift).Scroll(50, CursorScrollDirectionTypeEnum.DOWN).Up(100, KeyCodeEnum.RightShift);

            Build().Select(x => x.Kind).ShouldBe(
            [
                RecordedActionKindEnum.KEY_HOLD,
                RecordedActionKindEnum.SCROLL,
                RecordedActionKindEnum.KEY_RELEASE,
            ]);
        }

        // Typed text is sent as characters, which a held Shift does not change, so the capitals stay in it.
        [Fact]
        public void Shift_held_over_a_click_holds_around_the_typing_too()
        {
            Down(0, KeyCodeEnum.LeftShift).Key(10, KeyCodeEnum.H).Click(100, 100, 200).Key(250, KeyCodeEnum.I).Up(300, KeyCodeEnum.LeftShift);

            Build().Select(x => (x.Kind, x.Text)).ShouldBe(
            [
                (RecordedActionKindEnum.KEY_HOLD, "Shift"),
                (RecordedActionKindEnum.TYPING, "H"),
                (RecordedActionKindEnum.CLICK, null),
                (RecordedActionKindEnum.TYPING, "I"),
                (RecordedActionKindEnum.KEY_RELEASE, "Shift"),
            ]);
        }

        [Fact]
        public void A_modifier_still_down_when_the_recording_stops_has_no_release()
        {
            Down(0, KeyCodeEnum.LeftCtrl).Click(50, 100, 200);

            Build().Select(x => x.Kind).ShouldBe([RecordedActionKindEnum.KEY_HOLD, RecordedActionKindEnum.CLICK]);
        }

        [Fact]
        public void Typing_on_either_side_of_a_click_is_two_entries()
        {
            Key(0, KeyCodeEnum.A).Click(100, 100, 200).Key(250, KeyCodeEnum.B);

            Build().Select(x => (x.Kind, x.Text)).ShouldBe(
            [
                (RecordedActionKindEnum.TYPING, "a"),
                (RecordedActionKindEnum.CLICK, null),
                (RecordedActionKindEnum.TYPING, "b"),
            ]);
        }

        // An entry ends at its last character, so slow typing is not followed by a pause it never had.
        [Fact]
        public void A_long_entry_is_measured_from_its_last_character()
        {
            Key(0, KeyCodeEnum.A).Key(300, KeyCodeEnum.B).Key(600, KeyCodeEnum.C).Key(900, KeyCodeEnum.D).Key(1100, KeyCodeEnum.Enter);

            Build().Select(x => x.Kind).ShouldBe([RecordedActionKindEnum.TYPING, RecordedActionKindEnum.KEY_COMBINATION]);
        }

        // ================================================================
        // Pauses and order
        // ================================================================

        [Fact]
        public void A_gap_of_more_than_550ms_is_a_pause_and_a_shorter_one_is_not()
        {
            Key(0, KeyCodeEnum.Enter).Key(400, KeyCodeEnum.Tab).Key(1430, KeyCodeEnum.Escape);

            List<RecordedActionDto> actions = Build();

            actions.Select(x => x.Kind).ShouldBe(
            [
                RecordedActionKindEnum.KEY_COMBINATION,
                RecordedActionKindEnum.KEY_COMBINATION,
                RecordedActionKindEnum.PAUSE,
                RecordedActionKindEnum.KEY_COMBINATION,
            ]);
            actions[2].PauseMilliseconds.ShouldBe(1000);
        }

        // The time spent paused is the tester's, not a wait the flow has to make.
        [Fact]
        public void A_pause_the_tester_took_is_not_a_wait()
        {
            Key(0, KeyCodeEnum.Enter);
            _events.Add(new RecordedInput { Type = RecordedInputTypeEnum.RESUMED, CreatedOn = START.AddMinutes(5) });
            Key(300_100, KeyCodeEnum.Tab);

            Build().Select(x => x.Kind).ShouldBe([RecordedActionKindEnum.KEY_COMBINATION, RecordedActionKindEnum.KEY_COMBINATION]);
        }

        // A mark takes no time: the click after it waited from the click before.
        [Fact]
        public void A_stage_is_an_action_in_its_place_that_takes_nothing_from_the_next_wait()
        {
            Click(0, 10, 10);
            _events.Add(new RecordedInput { Type = RecordedInputTypeEnum.STAGE, CreatedOn = START.AddMilliseconds(2000) });
            Click(3050, 10, 10);

            List<RecordedActionDto> actions = Build();

            actions.Select(x => x.Kind).ShouldBe(
            [
                RecordedActionKindEnum.CLICK,
                RecordedActionKindEnum.STAGE,
                RecordedActionKindEnum.PAUSE,
                RecordedActionKindEnum.CLICK,
            ]);
            actions[2].PauseMilliseconds.ShouldBe(3000);
            actions[3].WaitedMilliseconds.ShouldBe(3000);
        }

        [Fact]
        public void Actions_are_numbered_in_the_order_they_happened()
        {
            Key(0, KeyCodeEnum.Enter).Key(1000, KeyCodeEnum.Tab);

            Build().Select(x => x.Index).ShouldBe([0, 1, 2]);
        }
    }
}
