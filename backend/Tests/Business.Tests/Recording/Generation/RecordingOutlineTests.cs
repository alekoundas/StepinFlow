using System.Globalization;
using Business.FlowScript.Models;
using Business.Recording.Draft;
using Business.Recording.Draft.Models;
using Business.Recording.Generation;
using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using Tests.Shared.Fakes;

namespace Business.Tests.Recording.Generation
{
    /// <summary>
    /// What a model reads of a draft: the task, the searches by their ids, what the screen said at
    /// each, and what was done once it found what it waited for.
    /// </summary>
    public sealed class RecordingOutlineTests
    {
        private readonly FlowScriptSchema _flow = new FlowScriptSchema { Flow = new Flow { Name = "Sign in", Description = "Signs in to the shop." } };
        private readonly RecordingResultDto _recording = new RecordingResultDto();
        private readonly List<DraftItem> _items = [];

        private RecordingOutline Outline()
        {
            RecordingDraft draft = new RecordingDraft(_flow, _recording, x => null, new FakeImageCodecService(), null, null);
            draft.Items.AddRange(_items);

            return RecordingOutline.Of(draft, _recording);
        }

        private DraftItem Search(string name, bool isCheck = false, SearchModeEnum mode = SearchModeEnum.WAIT_UNTIL_FOUND)
        {
            DraftItem search = new DraftItem
            {
                Kind = DraftItemKindEnum.SEARCH,
                Step = new FlowStep { Name = name, FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, SearchMode = mode },
                ActionIndex = _items.Count,
                IsCheck = isCheck,
            };

            _items.Add(search);
            return search;
        }

        private void Do(FlowStep step)
        {
            _items.Add(new DraftItem { Kind = DraftItemKindEnum.STEP, Step = step });
        }

        private void Stage(string name)
        {
            _items.Add(new DraftItem { Kind = DraftItemKindEnum.STAGE, Step = new FlowStep { Name = name, FlowStepType = FlowStepTypeEnum.STAGE_MARKER } });
        }

        // What the outline says is done after a search, for these steps alone. Null when it says nothing.
        private string? Then(params FlowStep[] steps)
        {
            _items.Clear();
            Search("Find Login");
            foreach (FlowStep step in steps)
                Do(step);

            const string THEN = "    then: ";
            return Outline().Text.Split('\n').SingleOrDefault(x => x.StartsWith(THEN, StringComparison.Ordinal))?[THEN.Length..];
        }

        private static FlowStep Click(CursorButtonTypeEnum button, CursorButtonActionTypeEnum action)
        {
            return new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_CLICK, CursorButtonType = button, CursorButtonActionType = action };
        }

        private static FlowStep Typed(string text, string comment = "")
        {
            return new FlowStep { FlowStepType = FlowStepTypeEnum.KEYBOARD_INPUT, KeyboardInputType = KeyboardInputTypeEnum.TEXT, KeyboardInputText = text, CodeComment = comment };
        }

        private static FlowStep Key(KeyboardKeyActionTypeEnum? action, string key)
        {
            return new FlowStep { FlowStepType = FlowStepTypeEnum.KEYBOARD_INPUT, KeyboardInputType = KeyboardInputTypeEnum.COMBINATION, KeyboardKeyActionType = action, KeyboardInputText = key };
        }

        private static FlowStep Command(ShellCommandModeEnum mode)
        {
            return new FlowStep { FlowStepType = FlowStepTypeEnum.SYSTEM_COMMAND, ShellCommandMode = mode, ShellCommandValue = "cleanup.exe /quiet" };
        }

        // ================================================================
        // The task
        // ================================================================

        [Fact]
        public void It_opens_with_the_task_the_flow_and_where_it_works()
        {
            _flow.Areas.Add(new FlowArea { Name = "Browser", IsMain = true, Type = FlowAreaTypeEnum.APPLICATION, ProcessName = "chrome" });

            Outline().Text.ShouldBe("""
                The task, in the tester's words: Signs in to the shop.
                The flow is called "Sign in" and is an automation.
                It works in the window of chrome.

                The searches, in the order they were recorded:
                """.ReplaceLineEndings("\n"));
        }

        [Fact]
        public void A_task_of_several_lines_is_said_on_one_and_one_not_written_is_said_so()
        {
            _flow.Flow.Description = "Signs in.\r\n\r\n\tThen  buys.\n";
            Outline().Text.ShouldStartWith("The task, in the tester's words: Signs in. Then buys.\n");

            _flow.Flow.Description = " \n ";
            Outline().Text.ShouldStartWith("The task, in the tester's words: not written\n");
        }

        [Fact]
        public void A_QA_test_is_said_to_be_one()
        {
            _flow.Flow.IsQaTest = true;

            Outline().Text.ShouldContain("\nThe flow is called \"Sign in\" and is a QA test.\n");
        }

        [Theory]
        [InlineData(FlowAreaTypeEnum.BROWSER_TAB, "chrome", "shop.example.com", "a browser tab at shop.example.com")]
        [InlineData(FlowAreaTypeEnum.BROWSER_TAB, "chrome", "", "the window of chrome")]
        [InlineData(FlowAreaTypeEnum.APPLICATION, "chrome", "shop.example.com", "the window of chrome")]
        [InlineData(FlowAreaTypeEnum.APPLICATION, "", "", "the window \"Shop\"")]
        public void It_says_what_the_flow_works_in(FlowAreaTypeEnum type, string process, string address, string said)
        {
            _flow.Areas.Add(new FlowArea { Name = "Shop", IsMain = true, Type = type, ProcessName = process, TabAddress = address });

            Outline().Text.ShouldContain($"\nIt works in {said}.\n");
        }

        [Fact]
        public void A_flow_with_no_main_area_works_in_no_window_of_its_own()
        {
            _flow.Areas.Add(new FlowArea { Name = "Corner", Type = FlowAreaTypeEnum.CUSTOM });

            Outline().Text.ShouldContain("\nIt works in no window of its own.\n");
        }

        // ================================================================
        // The searches
        // ================================================================

        [Fact]
        public void Every_search_has_an_id_in_the_order_recorded_and_stages_stand_between_them()
        {
            Stage("Sign in");
            DraftItem email = Search("Find Email");
            Do(Typed("{{email}}"));
            Stage("Buy");
            DraftItem cart = Search("Find Cart");
            Do(Click(CursorButtonTypeEnum.LEFT_BUTTON, CursorButtonActionTypeEnum.SINGLE_CLICK));
            Search("Find Pay");
            Do(Key(KeyboardKeyActionTypeEnum.PRESS, "Enter"));

            RecordingOutline outline = Outline();

            outline.Text.ShouldEndWith("""
                The searches, in the order they were recorded:

                ## Sign in

                S1  Find Email
                    then: type {{email}}

                ## Buy

                S2  Find Cart
                    then: click

                S3  Find Pay
                    then: press Enter
                """.ReplaceLineEndings("\n"));
            outline.Searches.Keys.ShouldBe(["S1", "S2", "S3"]);
            outline.Searches["s1"].ShouldBeSameAs(email);
            outline.Searches["S2"].ShouldBeSameAs(cart);
        }

        [Fact]
        public void A_check_is_told_from_a_click_s_search_with_what_it_waits_for()
        {
            Search("Find Email");
            Search("Check Welcome", isCheck: true);
            Search("Check Loading gone", isCheck: true, mode: SearchModeEnum.WAIT_UNTIL_NOT_FOUND);

            string[] lines = Outline().Text.Split('\n');

            lines.ShouldContain("S1  Find Email");
            lines.ShouldContain("S2  Check Welcome   (a check the tester marked: waits until it is there)");
            lines.ShouldContain("S3  Check Loading gone   (a check the tester marked: waits until it has gone)");
        }

        // What the click brought comes after what was clicked, as it happened.
        [Fact]
        public void What_the_screen_said_stands_around_what_was_done()
        {
            Search("Find Login");
            Do(Click(CursorButtonTypeEnum.LEFT_BUTTON, CursorButtonActionTypeEnum.SINGLE_CLICK));
            _recording.PressedElements.Add(new PressedElementDto { ActionIndex = 0, Role = "button", Name = "Login" });
            _recording.ScreenChanges.Add(new ScreenChangeDto { ActionIndex = 0, NextActionIndex = 1, Appeared = ["Products"] });

            Outline().Text.ShouldEndWith("""
                S1  Find Login
                    screen: what was pressed, as its application names it: button "Login"
                    then: click
                    screen: after the click appeared "Products"
                """.ReplaceLineEndings("\n"));
        }

        [Fact]
        public void What_was_done_before_the_first_search_is_not_listed()
        {
            Do(Key(KeyboardKeyActionTypeEnum.PRESS, "F5"));
            Search("Find Login");

            Outline().Text.ShouldNotContain("F5");
        }

        // ================================================================
        // What was done
        // ================================================================

        [Fact]
        public void A_click_is_said_with_its_button_and_whether_it_was_double()
        {
            Then(Click(CursorButtonTypeEnum.LEFT_BUTTON, CursorButtonActionTypeEnum.SINGLE_CLICK)).ShouldBe("click");
            Then(Click(CursorButtonTypeEnum.LEFT_BUTTON, CursorButtonActionTypeEnum.DOUBLE_CLICK)).ShouldBe("double click");
            Then(Click(CursorButtonTypeEnum.RIGHT_BUTTON, CursorButtonActionTypeEnum.SINGLE_CLICK)).ShouldBe("right click");
            Then(Click(CursorButtonTypeEnum.RIGHT_BUTTON, CursorButtonActionTypeEnum.DOUBLE_CLICK)).ShouldBe("right double click");
        }

        [Fact]
        public void A_drag_and_a_scroll_are_said_in_words()
        {
            Then(new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_DRAG }).ShouldBe("drag to a spot");
            Then(new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_SCROLL, CursorScrollDirectionType = CursorScrollDirectionTypeEnum.UP }).ShouldBe("scroll up");
            Then(new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_SCROLL }).ShouldBe("scroll down");
        }

        [Fact]
        public void Typed_text_is_an_input_s_name_or_the_text_with_what_its_comment_says()
        {
            Then(Typed("{{email}}")).ShouldBe("type {{email}}");
            Then(Typed("hello")).ShouldBe("type \"hello\"");
            Then(Typed("say \"hi\"")).ShouldBe("type \"say 'hi'\"");
            Then(Typed("wrong", "wrong on purpose")).ShouldBe("type \"wrong\" (wrong on purpose)");
        }

        [Fact]
        public void Long_typed_text_is_cut_short()
        {
            Then(Typed(new string('a', 40))).ShouldBe($"type \"{new string('a', 40)}\"");
            Then(Typed(new string('a', 41))).ShouldBe($"type \"{new string('a', 40)}…\"");
        }

        [Fact]
        public void A_key_is_pressed_held_or_released()
        {
            Then(Key(KeyboardKeyActionTypeEnum.HOLD, "Ctrl"), Key(null, "C"), Key(KeyboardKeyActionTypeEnum.RELEASE, "Ctrl"), Key(KeyboardKeyActionTypeEnum.PRESS, "Enter"))
                .ShouldBe("hold Ctrl, press C, release Ctrl, press Enter");
        }

        [Fact]
        public void A_notification_a_wait_and_a_command_are_said_in_words()
        {
            Then(new FlowStep { FlowStepType = FlowStepTypeEnum.NOTIFY, Message = "All done" }).ShouldBe("tell Discord");
            Then(new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, WaitForMilliseconds = 1500 }).ShouldBe("wait 1.5s");
            Then(Command(ShellCommandModeEnum.LAUNCH_APP)).ShouldBe("open an application");
            Then(Command(ShellCommandModeEnum.CUSTOM)).ShouldBe("execute a command");
        }

        [Fact]
        public void A_wait_is_written_with_a_point_wherever_the_computer_is()
        {
            CultureInfo.CurrentCulture = new CultureInfo("el-GR");

            Then(new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, WaitForMilliseconds = 1500 }).ShouldBe("wait 1.5s");
        }

        [Fact]
        public void A_move_is_not_said()
        {
            Then(new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_RELOCATE }).ShouldBeNull();
        }

        [Fact]
        public void Clicks_on_every_one_like_it_are_said_as_one()
        {
            Search("Find Download");
            DraftItem every = new DraftItem { Kind = DraftItemKindEnum.EVERY, Step = new FlowStep { Name = "Find every Download", FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE } };
            every.InSuccess.Add(Click(CursorButtonTypeEnum.LEFT_BUTTON, CursorButtonActionTypeEnum.SINGLE_CLICK));
            _items.Add(every);
            Do(Key(KeyboardKeyActionTypeEnum.PRESS, "Enter"));

            Outline().Text.ShouldEndWith("\n    then: find every one like it on the screen and click each, press Enter");
        }

        [Fact]
        public void A_read_is_said_with_what_is_done_with_what_it_read()
        {
            Search("Find Total");
            DraftItem read = new DraftItem { Kind = DraftItemKindEnum.READ, Step = new FlowStep { Name = "Read Total", FlowStepType = FlowStepTypeEnum.SEARCH_TEXT } };
            read.InSuccess.Add(new FlowStep { FlowStepType = FlowStepTypeEnum.NOTIFY });
            read.InSuccess.Add(new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_RELOCATE });
            _items.Add(read);

            Outline().Text.ShouldEndWith("\n    then: read the text in an area, tell Discord with it");
        }
    }
}
