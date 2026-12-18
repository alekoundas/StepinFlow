using Business.Flows.FlowValidationService;
using Business.Tests.Fakes;
using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using System.Drawing;

namespace Business.Tests.Flows.Validation
{
    public sealed class FlowValidationServiceTests
    {
        private readonly List<FlowStep> _steps = new List<FlowStep>();
        private readonly Dictionary<int, int> _templateCounts = new Dictionary<int, int>();
        private readonly List<FlowArea> _areas = new List<FlowArea>();
        private readonly List<FlowPoint> _points = new List<FlowPoint>();
        private readonly List<FlowInput> _inputs = new List<FlowInput>();
        private readonly Dictionary<int, string> _webhooklessBots = new Dictionary<int, string>();
        private bool _isQaTest;
        private readonly FakeOcrService _ocr = new FakeOcrService();
        private readonly FakeProcessService _processes = new FakeProcessService();
        private readonly FakeScreenService _screen = new FakeScreenService();
        private readonly FakeSystemPermissionService _permissions = new FakeSystemPermissionService();

        private FlowStep Add(FlowStepTypeEnum type, string name, FlowStep? parent = null)
        {
            FlowStep step = new FlowStep { Id = _steps.Count + 1, FlowStepType = type, Name = name, ParentFlowStepId = parent?.Id, OrderNumber = _steps.Count };
            _steps.Add(step);
            return step;
        }

        // A search with everything it needs, so a test only sees the problem it made.
        private FlowStep Search(string name, FlowStep? parent = null)
        {
            FlowStep search = Add(FlowStepTypeEnum.SEARCH_IMAGE, name, parent);
            search.FlowAreaId = 100;
            _templateCounts[search.Id] = 1;
            _areas.Add(new FlowArea { Id = 100, Name = "Area " + name, Type = FlowAreaTypeEnum.MONITOR });
            return search;
        }

        // A text search with everything it needs, reading with the reader given.
        private FlowStep ReadText(string reader)
        {
            FlowStep read = Add(FlowStepTypeEnum.SEARCH_TEXT, "Find Invoices");
            read.FlowAreaId = 100;
            read.ConditionType = ConditionTypeEnum.CONTAINS;
            read.ConditionText = "Invoices";
            read.OcrLanguage = reader;
            _areas.Add(new FlowArea { Id = 100, Name = "Invoices area", Type = FlowAreaTypeEnum.MONITOR });
            return read;
        }

        private FlowStep Branch(FlowStep parent, FlowStepTypeEnum type)
        {
            return Add(type, string.Empty, parent);
        }

        private FlowStep AddLaunch(string name, int? areaId, string commandLine)
        {
            FlowStep launch = Add(FlowStepTypeEnum.SYSTEM_COMMAND, name);
            launch.ShellCommandMode = ShellCommandModeEnum.LAUNCH_APP;
            launch.FlowAreaId = areaId;
            launch.ShellCommandValue = commandLine;
            return launch;
        }

        private FlowValidationResultDto Validate()
        {
            List<string> names = _areas.Select(x => x.Name).Concat(_points.Select(x => x.Name)).Concat(_inputs.Select(x => x.Name)).ToList();
            return new FlowValidationService(_ocr, _processes, _screen, _permissions).Validate(_steps, _templateCounts, _areas.DistinctBy(x => x.Id).ToList(), _points, _inputs, names, _webhooklessBots, _isQaTest);
        }

        private List<FlowValidationCodeEnum> CodesOn(FlowStep step)
        {
            return Validate().Issues.Where(x => x.FlowStepId == step.Id).Select(x => x.Code).ToList();
        }

        // ================================================================
        // One step at a time
        // ================================================================

        [Fact]
        public void An_empty_flow_is_an_error()
        {
            FlowValidationResultDto result = Validate();

            result.HasErrors.ShouldBeTrue();
            result.Issues.Single().Code.ShouldBe(FlowValidationCodeEnum.FLOW_HAS_NO_STEPS);
        }

        [Fact]
        public void An_image_search_needs_an_area_and_a_template()
        {
            FlowStep search = Add(FlowStepTypeEnum.SEARCH_IMAGE, "Find");

            List<FlowValidationCodeEnum> codes = CodesOn(search);

            codes.ShouldContain(FlowValidationCodeEnum.AREA_MISSING);
            codes.ShouldContain(FlowValidationCodeEnum.NO_TEMPLATES);
        }

        // A script does not carry the language, so a text search from a file or a recording has
        // none. It reads with Latin, the same on every machine, so there is nothing to say.
        [Fact]
        public void A_text_search_with_no_language_is_valid()
        {
            FlowStep read = ReadText(string.Empty);

            CodesOn(read).Where(x => x != FlowValidationCodeEnum.BRANCHES_EMPTY).ShouldBeEmpty();
        }

        // A flow from a repository can name a reader this machine has not downloaded.
        [Fact]
        public void A_text_search_whose_reader_is_not_downloaded_is_an_error()
        {
            FlowStep read = ReadText("greek");

            FlowValidationIssueDto issue = Validate().Issues.Single(x => x.Code == FlowValidationCodeEnum.OCR_READER_NOT_DOWNLOADED);

            issue.FlowStepId.ShouldBe(read.Id);
            issue.Severity.ShouldBe(ValidationSeverityEnum.ERROR);
            issue.Message.ShouldContain("Greek");
        }

        // A read that only has to read something, as a recorded notification's does, compares with nothing.
        [Theory]
        [InlineData(ConditionTypeEnum.CONTAINS, true)]
        [InlineData(ConditionTypeEnum.MATCHES_REGEX, true)]
        [InlineData(ConditionTypeEnum.IS_NOT_EMPTY, false)]
        [InlineData(ConditionTypeEnum.IS_EMPTY, false)]
        public void A_text_search_needs_text_only_when_its_rule_compares_with_some(ConditionTypeEnum rule, bool isMissing)
        {
            FlowStep read = ReadText(string.Empty);
            (read.ConditionType, read.ConditionText) = (rule, "  ");

            CodesOn(read).Contains(FlowValidationCodeEnum.SEARCH_TEXT_MISSING).ShouldBe(isMissing);
        }

        [Fact]
        public void A_text_search_whose_reader_is_downloaded_is_valid()
        {
            _ocr.Downloaded("greek");
            FlowStep read = ReadText("greek");

            CodesOn(read).Where(x => x != FlowValidationCodeEnum.BRANCHES_EMPTY).ShouldBeEmpty();
        }

        [Fact]
        public void A_window_step_needs_an_area_and_that_area_a_window_or_a_browser_tab()
        {
            _areas.Add(new FlowArea { Id = 1, Name = "Browser", Type = FlowAreaTypeEnum.APPLICATION });
            _areas.Add(new FlowArea { Id = 2, Name = "Screen", Type = FlowAreaTypeEnum.MONITOR });
            _areas.Add(new FlowArea { Id = 3, Name = "Cart", Type = FlowAreaTypeEnum.BROWSER_TAB });

            FlowStep focus = Add(FlowStepTypeEnum.WINDOW_FOCUS, "Focus");
            focus.FlowAreaId = 1;
            FlowStep nowhere = Add(FlowStepTypeEnum.WINDOW_FOCUS, "Focus nothing");
            FlowStep monitor = Add(FlowStepTypeEnum.WINDOW_FOCUS, "Focus a monitor");
            monitor.FlowAreaId = 2;
            FlowStep tab = Add(FlowStepTypeEnum.WINDOW_FOCUS, "Focus a tab");
            tab.FlowAreaId = 3;

            // A window step has Success and Failure, so empty ones are warned about too.
            List<FlowValidationCodeEnum> ErrorsOn(FlowStep step)
            {
                return CodesOn(step).Where(x => x != FlowValidationCodeEnum.BRANCHES_EMPTY).ToList();
            }

            ErrorsOn(focus).ShouldBeEmpty();
            ErrorsOn(nowhere).ShouldBe([FlowValidationCodeEnum.AREA_MISSING]);
            ErrorsOn(monitor).ShouldBe([FlowValidationCodeEnum.AREA_NOT_A_WINDOW]);
            ErrorsOn(tab).ShouldBeEmpty();
        }

        // ================================================================
        // Disabled steps
        // ================================================================

        [Fact]
        public void Whats_wrong_with_a_disabled_step_or_under_it_is_not_said()
        {
            FlowStep move = Add(FlowStepTypeEnum.CURSOR_RELOCATE, "Move");
            move.IsDisabled = true;
            FlowStep loop = Add(FlowStepTypeEnum.LOOP, "Loop");
            loop.IsDisabled = true;
            Add(FlowStepTypeEnum.CURSOR_RELOCATE, "Move under it", loop);

            FlowValidationResultDto result = Validate();

            result.Issues.ShouldBeEmpty();
            result.HasErrors.ShouldBeFalse();
        }

        // The branch is not empty: it has a step in it, greyed out.
        [Fact]
        public void Disabling_the_only_step_in_a_branch_does_not_call_it_empty()
        {
            FlowStep search = Search("Find");
            FlowStep wait = Add(FlowStepTypeEnum.WAIT, "Wait", Branch(search, FlowStepTypeEnum.SUCCESS));
            wait.WaitForMilliseconds = 100;
            wait.IsDisabled = true;
            Branch(search, FlowStepTypeEnum.FAILURE);

            CodesOn(search).ShouldNotContain(FlowValidationCodeEnum.BRANCHES_EMPTY);
        }

        // It is still a line of the script, which reads by name.
        [Fact]
        public void A_disabled_step_keeps_its_name()
        {
            FlowStep disabled = Add(FlowStepTypeEnum.WAIT, "Wait");
            disabled.IsDisabled = true;
            FlowStep enabled = Add(FlowStepTypeEnum.WAIT, "Wait");

            CodesOn(enabled).ShouldContain(FlowValidationCodeEnum.NAME_DUPLICATE);
            CodesOn(disabled).ShouldContain(FlowValidationCodeEnum.NAME_DUPLICATE);
        }

        [Fact]
        public void A_disabled_release_lets_go_of_nothing()
        {
            FlowStep hold = Add(FlowStepTypeEnum.KEYBOARD_INPUT, "Hold");
            (hold.KeyboardInputType, hold.KeyboardInputText, hold.KeyboardKeyActionType) = (KeyboardInputTypeEnum.COMBINATION, "Shift", KeyboardKeyActionTypeEnum.HOLD);
            FlowStep release = Add(FlowStepTypeEnum.KEYBOARD_INPUT, "Release");
            (release.KeyboardInputType, release.KeyboardInputText, release.KeyboardKeyActionType) = (KeyboardInputTypeEnum.COMBINATION, "Shift", KeyboardKeyActionTypeEnum.RELEASE);

            CodesOn(hold).ShouldNotContain(FlowValidationCodeEnum.KEYS_NOT_RELEASED);

            release.IsDisabled = true;

            CodesOn(hold).ShouldContain(FlowValidationCodeEnum.KEYS_NOT_RELEASED);
        }

        [Fact]
        public void A_disabled_check_is_held_to_nothing_and_a_disabled_end_ends_nothing()
        {
            _isQaTest = true;
            FlowStep parked = Search("Parked");
            parked.IsDisabled = true;
            Add(FlowStepTypeEnum.WAIT, "Under it", Branch(parked, FlowStepTypeEnum.SUCCESS));

            FlowStep search = Search("Find");
            FlowStep end = Add(FlowStepTypeEnum.END_EXECUTION, "End", Branch(search, FlowStepTypeEnum.FAILURE));

            CodesOn(parked).ShouldBeEmpty();
            CodesOn(search).ShouldNotContain(FlowValidationCodeEnum.CHECK_CANNOT_FAIL);

            end.IsDisabled = true;

            CodesOn(search).ShouldContain(FlowValidationCodeEnum.CHECK_CANNOT_FAIL);
        }

        // A tab's program is the whole browser, every window and tab of it.
        [Fact]
        public void A_close_may_be_forced_on_an_application_and_never_on_a_browser_tab()
        {
            _areas.Add(new FlowArea { Id = 1, Name = "Editor", Type = FlowAreaTypeEnum.APPLICATION });
            _areas.Add(new FlowArea { Id = 2, Name = "Cart", Type = FlowAreaTypeEnum.BROWSER_TAB });

            FlowStep Close(string name, int areaId, bool isForced)
            {
                FlowStep close = Add(FlowStepTypeEnum.WINDOW_CLOSE, name);
                close.FlowAreaId = areaId;
                close.IsCloseForced = isForced;
                return close;
            }

            FlowStep editor = Close("Close the editor", 1, true);
            FlowStep tab = Close("Close the cart", 2, false);
            FlowStep forcedTab = Close("Force the cart", 2, true);

            List<FlowValidationCodeEnum> ErrorsOn(FlowStep step)
            {
                return CodesOn(step).Where(x => x != FlowValidationCodeEnum.BRANCHES_EMPTY).ToList();
            }

            ErrorsOn(editor).ShouldBeEmpty();
            ErrorsOn(tab).ShouldBeEmpty();
            ErrorsOn(forcedTab).ShouldBe([FlowValidationCodeEnum.CLOSE_FORCED_ON_TAB]);
        }

        // A launch can leave the program to the area it opens, but something has to start it.
        [Fact]
        public void A_launch_with_no_command_needs_an_area_that_says_what_starts_it()
        {
            _areas.Add(new FlowArea { Id = 1, Name = "Game", Type = FlowAreaTypeEnum.APPLICATION, LaunchCommand = "steam://rungameid/1013320" });
            _areas.Add(new FlowArea { Id = 2, Name = "Editor", Type = FlowAreaTypeEnum.APPLICATION });

            FlowStep Launch(string name, int? areaId)
            {
                FlowStep launch = Add(FlowStepTypeEnum.SYSTEM_COMMAND, name);
                launch.ShellCommandMode = ShellCommandModeEnum.LAUNCH_APP;
                launch.FlowAreaId = areaId;
                return launch;
            }

            FlowStep game = Launch("Launch the game", 1);
            FlowStep editor = Launch("Launch the editor", 2);
            FlowStep nothing = Launch("Launch nothing", null);

            CodesOn(game).ShouldNotContain(FlowValidationCodeEnum.COMMAND_PARAMETER_MISSING);
            CodesOn(editor).ShouldContain(FlowValidationCodeEnum.COMMAND_PARAMETER_MISSING);
            Validate().Issues.Single(x => x.FlowStepId == editor.Id && x.Code == FlowValidationCodeEnum.COMMAND_PARAMETER_MISSING)
                .Message.ShouldStartWith("Nothing starts \"Editor\".");
            CodesOn(nothing).ShouldContain(FlowValidationCodeEnum.COMMAND_PARAMETER_MISSING);
        }

        // Steam takes a game's arguments in a link of its own, so these would never reach it.
        [Fact]
        public void A_launch_of_an_area_started_by_a_link_takes_no_arguments()
        {
            _areas.Add(new FlowArea { Id = 1, Name = "Game", Type = FlowAreaTypeEnum.APPLICATION, LaunchCommand = "steam://rungameid/1013320" });
            _areas.Add(new FlowArea { Id = 2, Name = "Editor", Type = FlowAreaTypeEnum.APPLICATION, LaunchCommand = "\"C:\\Program Files\\Editor\\editor.exe\"" });

            FlowStep game = Add(FlowStepTypeEnum.SYSTEM_COMMAND, "Launch the game");
            game.ShellCommandMode = ShellCommandModeEnum.LAUNCH_APP;
            game.FlowAreaId = 1;
            game.ShellArguments = "-windowed";
            FlowStep editor = Add(FlowStepTypeEnum.SYSTEM_COMMAND, "Launch the editor");
            editor.ShellCommandMode = ShellCommandModeEnum.LAUNCH_APP;
            editor.FlowAreaId = 2;
            editor.ShellArguments = "notes.txt";

            CodesOn(game).ShouldContain(FlowValidationCodeEnum.LAUNCH_ARGUMENTS_ON_LINK);
            CodesOn(editor).ShouldNotContain(FlowValidationCodeEnum.LAUNCH_ARGUMENTS_ON_LINK);
        }

        // A flow from another PC or system can name a program this machine does not have: a
        // Windows path on Linux, say.
        [Fact]
        public void A_launch_of_a_program_this_machine_lacks_is_an_error()
        {
            _processes.MissingPrograms.Add("C:\\Program Files\\Mozilla Firefox\\firefox.exe");
            _processes.MissingPrograms.Add("notes.exe");
            _areas.Add(new FlowArea { Id = 1, Name = "Shop", Type = FlowAreaTypeEnum.BROWSER_TAB, LaunchCommand = "\"C:\\Program Files\\Mozilla Firefox\\firefox.exe\"" });
            _areas.Add(new FlowArea { Id = 2, Name = "Editor", Type = FlowAreaTypeEnum.APPLICATION, LaunchCommand = "editor.exe" });

            FlowStep shop = AddLaunch("Launch the shop", 1, string.Empty);
            FlowStep editor = AddLaunch("Launch the editor", 2, string.Empty);
            FlowStep notes = AddLaunch("Launch the notes", null, "notes.exe today.txt");

            Validate().Issues.Single(x => x.FlowStepId == shop.Id && x.Code == FlowValidationCodeEnum.LAUNCH_PROGRAM_NOT_FOUND)
                .Message.ShouldBe("\"Shop\" is started by C:\\Program Files\\Mozilla Firefox\\firefox.exe, which is not on this machine. On the Areas tab, pick it under Browser while it is open, or change Started by.");
            CodesOn(editor).ShouldNotContain(FlowValidationCodeEnum.LAUNCH_PROGRAM_NOT_FOUND);
            Validate().Issues.Single(x => x.FlowStepId == notes.Id && x.Code == FlowValidationCodeEnum.LAUNCH_PROGRAM_NOT_FOUND)
                .Message.ShouldBe("This launches notes.exe, which is not on this machine. Change the program and arguments.");
        }

        [Theory]
        [InlineData("steam://rungameid/1013320")]
        [InlineData("ms-settings:display")]
        [InlineData("{{folder}}\\editor.exe")]
        [InlineData("tools/editor.exe --safe")]
        public void A_launch_known_only_when_it_happens_is_not_looked_for(string commandLine)
        {
            AddLaunch("Launch it", null, commandLine);

            Validate();

            _processes.LookedFor.ShouldBeEmpty();
        }

        // The script writes text between <[ and ]>, so text holding either one could not be exported.
        [Theory]
        [InlineData("Login <[ failed")]
        [InlineData("Login ]> failed")]
        public void Text_holding_a_script_quote_is_an_error(string message)
        {
            FlowStep notify = Add(FlowStepTypeEnum.NOTIFY, "Tell");
            notify.Message = message;

            CodesOn(notify).ShouldContain(FlowValidationCodeEnum.QUOTE_INSIDE);
        }

        // An import adds a bot its file named with no webhook. Sending nothing stops nothing, so it is
        // a warning, and it names the bot to fill in.
        [Fact]
        public void A_notify_through_a_bot_with_no_webhook_yet_is_a_warning_naming_it()
        {
            FlowStep notify = Add(FlowStepTypeEnum.NOTIFY, "Tell");
            notify.DiscordBotId = 7;
            _webhooklessBots[7] = "Alerts";

            FlowValidationIssueDto issue = Validate().Issues.Single(x => x.FlowStepId == notify.Id);

            issue.Code.ShouldBe(FlowValidationCodeEnum.DISCORD_BOT_NO_WEBHOOK);
            issue.Severity.ShouldBe(ValidationSeverityEnum.WARNING);
            issue.Message.ShouldStartWith("\"Alerts\" has no webhook yet");
        }

        [Fact]
        public void A_notify_through_a_bot_with_a_webhook_is_fine()
        {
            FlowStep notify = Add(FlowStepTypeEnum.NOTIFY, "Tell");
            notify.DiscordBotId = 8;
            _webhooklessBots[7] = "Alerts";

            CodesOn(notify).ShouldBeEmpty();
        }

        // The fields are checked together, but the end of one and the start of the next are not a quote.
        [Fact]
        public void Two_fields_that_meet_at_a_quote_are_not_one()
        {
            FlowStep notify = Add(FlowStepTypeEnum.NOTIFY, "Tell <");
            notify.Message = "[ done";

            CodesOn(notify).ShouldNotContain(FlowValidationCodeEnum.QUOTE_INSIDE);
        }

        [Theory]
        [InlineData(ConditionTypeEnum.EQUALS, "", "", FlowValidationCodeEnum.CONDITION_VALUE_MISSING)]
        [InlineData(ConditionTypeEnum.BETWEEN, "1", "", FlowValidationCodeEnum.CONDITION_RANGE_INCOMPLETE)]
        public void A_condition_needs_what_it_compares_against(ConditionTypeEnum condition, string text, string textEnd, FlowValidationCodeEnum code)
        {
            FlowStep search = Search("Read");
            FlowStep check = Add(FlowStepTypeEnum.CHECK_VALUE, "Check", Branch(search, FlowStepTypeEnum.SUCCESS));
            check.FlowStepReferenceId = search.Id;
            check.ConditionType = condition;
            check.ConditionText = text;
            check.ConditionTextEnd = textEnd;

            CodesOn(check).ShouldContain(code);
        }

        [Fact]
        public void An_empty_condition_needs_nothing_to_compare_against()
        {
            FlowStep search = Search("Read");
            FlowStep check = Add(FlowStepTypeEnum.CHECK_VALUE, "Check", Branch(search, FlowStepTypeEnum.SUCCESS));
            check.FlowStepReferenceId = search.Id;
            check.ConditionType = ConditionTypeEnum.IS_EMPTY;

            CodesOn(check).ShouldNotContain(FlowValidationCodeEnum.CONDITION_VALUE_MISSING);
        }

        // ================================================================
        // Steps that read other steps
        // ================================================================

        [Fact]
        public void A_move_needs_a_point_or_a_result()
        {
            FlowStep move = Add(FlowStepTypeEnum.CURSOR_RELOCATE, "Move");

            CodesOn(move).ShouldContain(FlowValidationCodeEnum.POINT_MISSING);
        }

        // A click and a scroll act where the cursor is; the move above them says where.
        [Theory]
        [InlineData(FlowStepTypeEnum.CURSOR_CLICK)]
        [InlineData(FlowStepTypeEnum.CURSOR_SCROLL)]
        public void A_click_or_a_scroll_needs_no_point(FlowStepTypeEnum type)
        {
            FlowStep step = Add(type, "Act");
            step.LoopCount = 1;

            CodesOn(step).ShouldNotContain(FlowValidationCodeEnum.POINT_MISSING);
        }

        [Fact]
        public void A_move_can_read_a_search_it_sits_under_on_the_success_side()
        {
            FlowStep search = Search("Find");
            FlowStep move = Add(FlowStepTypeEnum.CURSOR_RELOCATE, "Move", Branch(search, FlowStepTypeEnum.SUCCESS));
            move.FlowStepReferenceId = search.Id;

            CodesOn(move).ShouldBeEmpty();
        }

        [Fact]
        public void A_move_cannot_read_a_search_from_its_failure_side()
        {
            FlowStep search = Search("Find");
            FlowStep move = Add(FlowStepTypeEnum.CURSOR_RELOCATE, "Move", Branch(search, FlowStepTypeEnum.FAILURE));
            move.FlowStepReferenceId = search.Id;

            CodesOn(move).ShouldContain(FlowValidationCodeEnum.STEP_RESULT_UNREACHABLE);
        }

        // Waiting until it finds nothing is only a condition, so there is no location to move to.
        [Fact]
        public void A_move_cannot_read_a_search_that_waits_until_it_finds_nothing()
        {
            FlowStep search = Search("Spinner gone");
            search.SearchMode = SearchModeEnum.WAIT_UNTIL_NOT_FOUND;
            FlowStep move = Add(FlowStepTypeEnum.CURSOR_RELOCATE, "Move", Branch(search, FlowStepTypeEnum.SUCCESS));
            move.FlowStepReferenceId = search.Id;

            CodesOn(move).ShouldBe([FlowValidationCodeEnum.STEP_RESULT_NOT_GIVEN]);
        }

        [Fact]
        public void A_value_check_cannot_read_text_that_waits_until_it_stops_matching()
        {
            FlowStep read = Add(FlowStepTypeEnum.SEARCH_TEXT, "Loading gone");
            read.SearchMode = SearchModeEnum.WAIT_UNTIL_NOT_FOUND;
            FlowStep check = Add(FlowStepTypeEnum.CHECK_VALUE, "Check", Branch(read, FlowStepTypeEnum.SUCCESS));
            check.FlowStepReferenceId = read.Id;

            CodesOn(check).ShouldContain(FlowValidationCodeEnum.STEP_RESULT_NOT_GIVEN);
        }

        [Fact]
        public void An_end_execution_under_another_can_never_decide()
        {
            FlowStep first = Add(FlowStepTypeEnum.END_EXECUTION, "Stop");
            FlowStep second = Add(FlowStepTypeEnum.END_EXECUTION, "Stop again", first);

            CodesOn(second).ShouldContain(FlowValidationCodeEnum.END_EXECUTION_UNREACHABLE);
            CodesOn(first).ShouldNotContain(FlowValidationCodeEnum.END_EXECUTION_UNREACHABLE);
        }

        [Theory]
        [InlineData(FlowStepTypeEnum.FAILURE)]
        [InlineData(FlowStepTypeEnum.SUCCESS)]
        public void A_notify_can_report_on_a_search_it_sits_under_on_either_side(FlowStepTypeEnum side)
        {
            FlowStep search = Search("Find");
            FlowStep notify = Add(FlowStepTypeEnum.NOTIFY, "Tell", Branch(search, side));
            notify.FlowStepReferenceId = search.Id;

            CodesOn(notify).ShouldNotContain(FlowValidationCodeEnum.REPORTED_STEP_UNREACHABLE);
        }

        [Fact]
        public void A_notify_cannot_report_on_a_search_beside_it()
        {
            FlowStep search = Search("Find");
            FlowStep notify = Add(FlowStepTypeEnum.NOTIFY, "Tell");
            notify.FlowStepReferenceId = search.Id;

            CodesOn(notify).ShouldContain(FlowValidationCodeEnum.REPORTED_STEP_UNREACHABLE);
        }

        [Fact]
        public void A_break_needs_a_target()
        {
            FlowStep leave = Add(FlowStepTypeEnum.BREAK, "Break");

            CodesOn(leave).ShouldContain(FlowValidationCodeEnum.BREAK_TARGET_MISSING);
        }

        [Fact]
        public void A_break_can_leave_the_check_it_sits_under()
        {
            FlowStep search = Search("Find");
            FlowStep leave = Add(FlowStepTypeEnum.BREAK, "Break", Branch(search, FlowStepTypeEnum.SUCCESS));
            leave.FlowStepReferenceId = search.Id;

            CodesOn(leave).ShouldBeEmpty();
        }

        [Fact]
        public void A_break_can_leave_a_loop_further_up()
        {
            FlowStep loop = Add(FlowStepTypeEnum.LOOP, "Retry");
            loop.LoopCount = 3;
            FlowStep search = Search("Find", loop);
            FlowStep leave = Add(FlowStepTypeEnum.BREAK, "Break", Branch(search, FlowStepTypeEnum.SUCCESS));
            leave.FlowStepReferenceId = loop.Id;

            CodesOn(leave).ShouldBeEmpty();
        }

        [Fact]
        public void A_break_cannot_leave_a_step_beside_it()
        {
            FlowStep wait = Add(FlowStepTypeEnum.WAIT, "Wait");
            wait.WaitForMilliseconds = 100;
            FlowStep leave = Add(FlowStepTypeEnum.BREAK, "Break");
            leave.FlowStepReferenceId = wait.Id;

            CodesOn(leave).ShouldContain(FlowValidationCodeEnum.BREAK_TARGET_UNREACHABLE);
        }

        // Leaving a branch is leaving its check, so the check is what is named.
        [Fact]
        public void A_break_cannot_name_a_success_or_failure_row()
        {
            FlowStep search = Search("Find");
            FlowStep success = Branch(search, FlowStepTypeEnum.SUCCESS);
            FlowStep leave = Add(FlowStepTypeEnum.BREAK, "Break", success);
            leave.FlowStepReferenceId = success.Id;

            CodesOn(leave).ShouldContain(FlowValidationCodeEnum.BREAK_TARGET_UNREACHABLE);
        }

        // ================================================================
        // Names
        // ================================================================

        [Fact]
        public void A_variable_nothing_defines_is_an_error()
        {
            FlowStep type = Add(FlowStepTypeEnum.KEYBOARD_INPUT, "Type");
            type.KeyboardInputText = "{{password}}";

            CodesOn(type).ShouldContain(FlowValidationCodeEnum.VARIABLE_UNKNOWN);
        }

        [Fact]
        public void A_variable_is_known_from_an_input_or_a_step_above()
        {
            _inputs.Add(new FlowInput { Name = "username", DefaultValue = "ops@example.com" });
            FlowStep read = Add(FlowStepTypeEnum.SEARCH_TEXT, "Read the total");
            FlowStep type = Add(FlowStepTypeEnum.KEYBOARD_INPUT, "Type", Branch(read, FlowStepTypeEnum.SUCCESS));
            type.KeyboardInputText = "{{username}} {{Read the total}}";

            CodesOn(type).ShouldBeEmpty();
        }

        // The row is where it is fixed, so the issue names the input rather than each step typing it.
        [Fact]
        public void A_secret_a_step_types_with_no_value_saved_is_an_error_on_the_input()
        {
            _inputs.Add(new FlowInput { Name = "password", IsSecret = true });
            FlowStep type = Add(FlowStepTypeEnum.KEYBOARD_INPUT, "Type");
            type.KeyboardInputText = "{{password}}";

            FlowValidationIssueDto issue = Validate().Issues.Single(x => x.Code == FlowValidationCodeEnum.INPUT_VALUE_MISSING);

            issue.FlowStepId.ShouldBeNull();
            issue.FlowStepName.ShouldBe("password");
            issue.Severity.ShouldBe(ValidationSeverityEnum.ERROR);
            issue.Message.ShouldContain("never shown again");
            CodesOn(type).ShouldBeEmpty();
        }

        [Fact]
        public void A_secret_with_its_value_saved_is_valid()
        {
            _inputs.Add(new FlowInput { Name = "password", IsSecret = true, SecretValue = "set" });
            FlowStep type = Add(FlowStepTypeEnum.KEYBOARD_INPUT, "Type");
            type.KeyboardInputText = "{{password}}";

            Validate().Issues.ShouldNotContain(x => x.Code == FlowValidationCodeEnum.INPUT_VALUE_MISSING);
        }

        [Fact]
        public void An_input_a_step_types_with_an_empty_value_is_an_error()
        {
            _inputs.Add(new FlowInput { Name = "username" });
            FlowStep type = Add(FlowStepTypeEnum.KEYBOARD_INPUT, "Type");
            type.KeyboardInputText = "{{username}}";

            Validate().Issues.Single(x => x.Code == FlowValidationCodeEnum.INPUT_VALUE_MISSING).FlowStepName.ShouldBe("username");
        }

        // Only a step typing it would stop; and a disabled one is not executed.
        [Fact]
        public void An_input_with_no_value_that_no_step_types_is_valid()
        {
            _inputs.Add(new FlowInput { Name = "password", IsSecret = true });
            FlowStep type = Add(FlowStepTypeEnum.KEYBOARD_INPUT, "Type");
            type.KeyboardInputText = "{{password}}";
            type.IsDisabled = true;
            Add(FlowStepTypeEnum.KEYBOARD_INPUT, "Type more").KeyboardInputText = "hello";

            Validate().Issues.ShouldNotContain(x => x.Code == FlowValidationCodeEnum.INPUT_VALUE_MISSING);
        }

        [Fact]
        public void Width_and_height_are_names_like_any_other()
        {
            FlowStep type = Add(FlowStepTypeEnum.KEYBOARD_INPUT, "Type");
            type.KeyboardInputText = "{{width}}x{{height}}";

            CodesOn(type).ShouldContain(FlowValidationCodeEnum.VARIABLE_UNKNOWN);
        }

        // What a step read is kept whichever way it went, and only for the steps under it.
        [Fact]
        public void A_steps_value_is_read_on_either_side_of_it_and_nowhere_else()
        {
            FlowStep read = Add(FlowStepTypeEnum.SEARCH_TEXT, "Read the total");
            FlowStep onSuccess = Add(FlowStepTypeEnum.KEYBOARD_INPUT, "Type", Branch(read, FlowStepTypeEnum.SUCCESS));
            onSuccess.KeyboardInputText = "{{Read the total}}";
            FlowStep onFailure = Add(FlowStepTypeEnum.NOTIFY, "Tell", Branch(read, FlowStepTypeEnum.FAILURE));
            onFailure.Message = "The total was {{Read the total}}";
            onFailure.DiscordBotId = 1;
            FlowStep after = Add(FlowStepTypeEnum.END_EXECUTION, "End");
            after.Message = "The total was {{Read the total}}";

            CodesOn(onSuccess).ShouldBeEmpty();
            CodesOn(onFailure).ShouldBeEmpty();
            CodesOn(after).ShouldBe([FlowValidationCodeEnum.STEP_RESULT_UNREACHABLE]);
        }

        [Fact]
        public void A_variable_of_a_step_that_keeps_no_value_is_an_error()
        {
            FlowStep find = Search("Find");
            FlowStep type = Add(FlowStepTypeEnum.KEYBOARD_INPUT, "Type", Branch(find, FlowStepTypeEnum.SUCCESS));
            type.KeyboardInputText = "{{Find}}";

            FlowStep gone = Add(FlowStepTypeEnum.SEARCH_TEXT, "Banner gone");
            gone.SearchMode = SearchModeEnum.WAIT_UNTIL_NOT_FOUND;
            FlowStep tell = Add(FlowStepTypeEnum.NOTIFY, "Tell", Branch(gone, FlowStepTypeEnum.SUCCESS));
            tell.Message = "{{Banner gone}}";
            tell.DiscordBotId = 1;

            CodesOn(type).ShouldBe([FlowValidationCodeEnum.STEP_RESULT_NOT_GIVEN]);
            CodesOn(tell).ShouldBe([FlowValidationCodeEnum.STEP_RESULT_NOT_GIVEN]);
        }

        [Fact]
        public void A_step_named_like_an_area_is_a_duplicate()
        {
            FlowStep step = Add(FlowStepTypeEnum.WAIT, "Browser");
            _areas.Add(new FlowArea { Id = 7, Name = "browser" });

            CodesOn(step).ShouldContain(FlowValidationCodeEnum.NAME_DUPLICATE);
        }

        [Fact]
        public void An_area_and_a_point_with_one_name_are_a_duplicate_with_no_step_to_blame()
        {
            Add(FlowStepTypeEnum.WAIT, "Wait");
            _areas.Add(new FlowArea { Id = 7, Name = "Header" });
            _points.Add(new FlowPoint { Id = 8, Name = "Header" });

            Validate().Issues.ShouldContain(x => x.Code == FlowValidationCodeEnum.NAME_DUPLICATE && x.FlowStepId == null);
        }

        // ================================================================
        // Where an issue sits
        // ================================================================

        // The rules go a step at a time in the order the steps were loaded; the list reads as the
        // tree does.
        [Fact]
        public void Issues_come_in_the_order_of_the_tree_the_flows_own_first()
        {
            FlowStep later = Add(FlowStepTypeEnum.SEARCH_IMAGE, "Find later");
            later.OrderNumber = 99;
            FlowStep outer = Search("Find outer");
            FlowStep inner = Add(FlowStepTypeEnum.SEARCH_IMAGE, "Find inner", Branch(outer, FlowStepTypeEnum.SUCCESS));
            _areas.Add(new FlowArea { Id = 200, Name = "Browser" });
            _areas.Add(new FlowArea { Id = 201, Name = "Browser" });

            Validate().Issues
                .Select(x => x.FlowStepId)
                .Where(x => x == null || x == inner.Id || x == later.Id)
                .Distinct()
                .ShouldBe([null, inner.Id, later.Id]);
        }

        [Fact]
        public void An_issue_names_the_steps_above_it_from_the_top()
        {
            FlowStep outer = Search("Find outer");
            FlowStep success = Branch(outer, FlowStepTypeEnum.SUCCESS);
            success.Name = "Success";
            FlowStep inner = Add(FlowStepTypeEnum.SEARCH_IMAGE, "Find inner", success);

            FlowValidationIssueDto issue = Validate().Issues.First(x => x.FlowStepId == inner.Id);

            issue.ParentFlowStepIds.ShouldBe([outer.Id, success.Id]);
            issue.Path.ShouldBe(["Find outer", "Success"]);
        }

        // ================================================================
        // Warnings
        // ================================================================

        [Fact]
        public void A_warning_alone_is_not_an_error()
        {
            Search("Find");

            FlowValidationResultDto result = Validate();

            result.Issues.ShouldNotBeEmpty();
            result.HasErrors.ShouldBeFalse();
        }

        // ================================================================
        // Screen coordinates
        // ================================================================

        [Fact]
        public void Every_step_using_something_in_screen_coordinates_is_warned_and_nothing_else()
        {
            _areas.Add(new FlowArea { Id = 1, Name = "Screen", Type = FlowAreaTypeEnum.MONITOR });
            _areas.Add(new FlowArea { Id = 2, Name = "Drawn box", Type = FlowAreaTypeEnum.CUSTOM });
            _areas.Add(new FlowArea { Id = 3, Name = "Inside the box", Type = FlowAreaTypeEnum.CUSTOM, ParentFlowAreaId = 2 });
            _areas.Add(new FlowArea { Id = 4, Name = "Inside the screen", Type = FlowAreaTypeEnum.CUSTOM, ParentFlowAreaId = 1 });
            _points.Add(new FlowPoint { Id = 10, Name = "Loose point" });
            _points.Add(new FlowPoint { Id = 11, Name = "Anchored point", FlowAreaId = 1 });
            _points.Add(new FlowPoint { Id = 12, Name = "Point in the box", FlowAreaId = 2 });

            FlowStep box = Add(FlowStepTypeEnum.SEARCH_TEXT, "Search the box");
            box.FlowAreaId = 2;
            FlowStep insideBox = Add(FlowStepTypeEnum.SEARCH_TEXT, "Search inside the box");
            insideBox.FlowAreaId = 3;
            FlowStep insideScreen = Add(FlowStepTypeEnum.SEARCH_TEXT, "Search inside the screen");
            insideScreen.FlowAreaId = 4;
            FlowStep drag = Add(FlowStepTypeEnum.CURSOR_DRAG, "Drag");
            drag.FlowPointId = 10;
            drag.FlowPointEndId = 11;
            FlowStep move = Add(FlowStepTypeEnum.CURSOR_RELOCATE, "Move");
            move.FlowPointId = 12;

            List<int?> warned = Validate().Issues
                .Where(x => x.Code == FlowValidationCodeEnum.SCREEN_COORDINATES)
                .Select(x => x.FlowStepId)
                .ToList();

            warned.ShouldBe([box.Id, insideBox.Id, drag.Id, move.Id], ignoreOrder: true);
        }

        // Parents that circle back reach no screen. Followed by a method calling itself, they
        // overflowed the stack.
        [Fact]
        public void Areas_whose_parents_circle_back_are_in_no_screen_coordinates()
        {
            _areas.Add(new FlowArea { Id = 1, Name = "Drawn box", Type = FlowAreaTypeEnum.CUSTOM, ParentFlowAreaId = 2 });
            _areas.Add(new FlowArea { Id = 2, Name = "Inside the box", Type = FlowAreaTypeEnum.CUSTOM, ParentFlowAreaId = 1 });
            FlowStep search = Add(FlowStepTypeEnum.SEARCH_TEXT, "Search the box");
            search.FlowAreaId = 1;

            Validate().Issues.ShouldNotContain(x => x.Code == FlowValidationCodeEnum.SCREEN_COORDINATES);
        }

        // ================================================================
        // Monitors
        // ================================================================

        // As in a flow made on another PC, or made on Windows and executed on Linux, whose monitors are
        // named by their connectors.
        [Fact]
        public void A_step_on_a_monitor_this_PC_lacks_is_an_error_naming_it()
        {
            _screen.WithMonitor("DP-1", new Rectangle(0, 0, 1920, 1080), 96, isPrimary: true);
            _areas.Add(new FlowArea { Id = 1, Name = "Right screen", Type = FlowAreaTypeEnum.MONITOR, MonitorDeviceName = @"\\.\DISPLAY2" });
            FlowStep search = Add(FlowStepTypeEnum.SEARCH_TEXT, "Find Invoices");
            search.FlowAreaId = 1;

            FlowValidationIssueDto issue = Validate().Issues.Single(x => x.Code == FlowValidationCodeEnum.MONITOR_NOT_CONNECTED);

            (issue.FlowStepId, issue.Severity).ShouldBe((search.Id, ValidationSeverityEnum.ERROR));
            issue.Message.ShouldContain("\"Right screen\"");
            issue.Message.ShouldContain(@"""\\.\DISPLAY2""");
        }

        // A region inside the monitor and a point measured from it are on it too. A drag between two
        // such points is told once.
        [Fact]
        public void A_region_in_a_missing_monitor_and_points_measured_from_one_are_an_error_once_a_step()
        {
            _screen.WithMonitor(@"\\.\DISPLAY1", new Rectangle(0, 0, 1920, 1080), 96, isPrimary: true);
            _areas.Add(new FlowArea { Id = 1, Name = "Right screen", Type = FlowAreaTypeEnum.MONITOR, MonitorDeviceName = @"\\.\DISPLAY2" });
            _areas.Add(new FlowArea { Id = 2, Name = "Toolbar", Type = FlowAreaTypeEnum.CUSTOM, ParentFlowAreaId = 1 });
            _points.Add(new FlowPoint { Id = 10, Name = "Start", FlowAreaId = 1 });
            _points.Add(new FlowPoint { Id = 11, Name = "End", FlowAreaId = 2 });

            FlowStep search = Add(FlowStepTypeEnum.SEARCH_TEXT, "Find Save");
            search.FlowAreaId = 2;
            FlowStep drag = Add(FlowStepTypeEnum.CURSOR_DRAG, "Drag");
            drag.FlowPointId = 10;
            drag.FlowPointEndId = 11;

            List<int?> flagged = Validate().Issues
                .Where(x => x.Code == FlowValidationCodeEnum.MONITOR_NOT_CONNECTED)
                .Select(x => x.FlowStepId)
                .ToList();

            flagged.ShouldBe([search.Id, drag.Id], ignoreOrder: true);
        }

        // Primary is on every PC, and a monitor's name matches whatever its case, as an execution
        // matches it.
        [Fact]
        public void Primary_and_a_connected_monitor_are_no_error()
        {
            _screen.WithMonitor(@"\\.\DISPLAY1", new Rectangle(0, 0, 1920, 1080), 96, isPrimary: true);
            _areas.Add(new FlowArea { Id = 1, Name = "Primary", Type = FlowAreaTypeEnum.MONITOR });
            _areas.Add(new FlowArea { Id = 2, Name = "Left screen", Type = FlowAreaTypeEnum.MONITOR, MonitorDeviceName = @"\\.\display1" });
            FlowStep onPrimary = Add(FlowStepTypeEnum.SEARCH_TEXT, "Find on the primary");
            onPrimary.FlowAreaId = 1;
            FlowStep onLeft = Add(FlowStepTypeEnum.SEARCH_TEXT, "Find on the left");
            onLeft.FlowAreaId = 2;

            Validate().Issues.ShouldNotContain(x => x.Code == FlowValidationCodeEnum.MONITOR_NOT_CONNECTED);
        }

        // Linux names the monitors only once desktop control is on, so before then none is missing.
        [Fact]
        public void Before_desktop_control_no_monitor_is_missing()
        {
            _permissions.DesktopState = PermissionStateEnum.NOT_GRANTED;
            _screen.WithMonitor("DP-1", new Rectangle(0, 0, 1920, 1080), 96, isPrimary: true);
            _areas.Add(new FlowArea { Id = 1, Name = "Right screen", Type = FlowAreaTypeEnum.MONITOR, MonitorDeviceName = "HDMI-1" });
            FlowStep search = Add(FlowStepTypeEnum.SEARCH_TEXT, "Find Invoices");
            search.FlowAreaId = 1;

            Validate().Issues.ShouldNotContain(x => x.Code == FlowValidationCodeEnum.MONITOR_NOT_CONNECTED);
        }

        // ================================================================
        // Held keys
        // ================================================================

        private FlowStep Keys(string name, string keys, KeyboardKeyActionTypeEnum keyAction, FlowStep? parent = null)
        {
            FlowStep step = Add(FlowStepTypeEnum.KEYBOARD_INPUT, name, parent);
            step.KeyboardInputType = KeyboardInputTypeEnum.COMBINATION;
            step.KeyboardInputText = keys;
            step.KeyboardKeyActionType = keyAction;
            return step;
        }

        [Fact]
        public void Keys_held_with_nothing_letting_them_go_are_a_warning()
        {
            FlowStep hold = Keys("Hold", "Ctrl", KeyboardKeyActionTypeEnum.HOLD);

            CodesOn(hold).ShouldBe([FlowValidationCodeEnum.KEYS_NOT_RELEASED]);
        }

        // Written the other way round, in other case, it lets go of the same keys.
        [Fact]
        public void Keys_let_go_of_further_down_are_fine()
        {
            FlowStep hold = Keys("Hold", "Ctrl+Shift", KeyboardKeyActionTypeEnum.HOLD);
            FlowStep search = Search("Find");
            FlowStep success = Branch(search, FlowStepTypeEnum.SUCCESS);
            Keys("Release", "shift+ctrl", KeyboardKeyActionTypeEnum.RELEASE, success);

            CodesOn(hold).ShouldBeEmpty();
        }

        [Fact]
        public void A_release_above_the_hold_or_of_other_keys_does_not_count()
        {
            Keys("Release first", "Ctrl", KeyboardKeyActionTypeEnum.RELEASE);
            FlowStep hold = Keys("Hold", "Ctrl", KeyboardKeyActionTypeEnum.HOLD);
            Keys("Release Shift", "Shift", KeyboardKeyActionTypeEnum.RELEASE);

            CodesOn(hold).ShouldBe([FlowValidationCodeEnum.KEYS_NOT_RELEASED]);
        }

        // ================================================================
        // Keys a step cannot read
        // ================================================================

        [Fact]
        public void A_press_naming_something_that_is_no_key_is_an_error_naming_it()
        {
            FlowStep press = Keys("Press", "Ctrl+Nope", KeyboardKeyActionTypeEnum.PRESS);

            FlowValidationIssueDto issue = Validate().Issues.Single(x => x.FlowStepId == press.Id);

            (issue.Code, issue.Severity).ShouldBe((FlowValidationCodeEnum.KEYS_INVALID, ValidationSeverityEnum.ERROR));
            issue.Message.ShouldContain("\"Nope\"");
        }

        [Fact]
        public void A_hold_and_its_release_naming_no_key_are_errors()
        {
            FlowStep hold = Keys("Hold", "Shift+Nope", KeyboardKeyActionTypeEnum.HOLD);
            FlowStep release = Keys("Release", "Shift+Nope", KeyboardKeyActionTypeEnum.RELEASE);

            CodesOn(hold).ShouldBe([FlowValidationCodeEnum.KEYS_INVALID]);
            CodesOn(release).ShouldBe([FlowValidationCodeEnum.KEYS_INVALID]);
        }

        // A hold puts its keys down in any order; a press is its modifiers and then one key.
        [Fact]
        public void A_key_before_the_last_is_an_error_in_a_press_only()
        {
            FlowStep press = Keys("Press", "C+Ctrl", KeyboardKeyActionTypeEnum.PRESS);
            FlowStep hold = Keys("Hold", "C+Ctrl", KeyboardKeyActionTypeEnum.HOLD);
            Keys("Release", "Ctrl+C", KeyboardKeyActionTypeEnum.RELEASE);

            CodesOn(press).ShouldBe([FlowValidationCodeEnum.KEYS_INVALID]);
            CodesOn(hold).ShouldBeEmpty();
        }

        // Filled in as it executes, typed as written, or nothing to press.
        [Fact]
        public void A_variable_typed_text_and_an_empty_press_are_not_read_as_keys()
        {
            Keys("Press the shortcut", "Ctrl+{{shortcut}}", KeyboardKeyActionTypeEnum.PRESS);
            Keys("Press nothing", string.Empty, KeyboardKeyActionTypeEnum.PRESS);
            FlowStep typed = Add(FlowStepTypeEnum.KEYBOARD_INPUT, "Type");
            typed.KeyboardInputText = "Nope+Nope";

            Validate().Issues.ShouldNotContain(x => x.Code == FlowValidationCodeEnum.KEYS_INVALID);
        }

        [Fact]
        public void A_key_by_its_other_name_is_fine()
        {
            FlowStep press = Keys("Press", "Win+Up", KeyboardKeyActionTypeEnum.PRESS);

            CodesOn(press).ShouldBeEmpty();
        }

        // ================================================================
        // Where a step sits
        // ================================================================

        [Fact]
        public void A_step_under_one_that_holds_none_is_an_error_naming_both()
        {
            FlowStep press = Keys("Press F11", "F11", KeyboardKeyActionTypeEnum.PRESS);
            FlowStep wait = Add(FlowStepTypeEnum.WAIT, "Wait", press);

            FlowValidationIssueDto issue = Validate().Issues.Single(x => x.FlowStepId == wait.Id);

            (issue.Code, issue.Severity).ShouldBe((FlowValidationCodeEnum.STEP_MISPLACED, ValidationSeverityEnum.ERROR));
            issue.Message.ShouldContain("\"Wait\"");
            issue.Message.ShouldContain("\"Press F11\"");
        }

        // The walk takes a press's children whatever it did, so this would end every execution.
        [Fact]
        public void A_failure_under_a_step_without_branches_is_an_error()
        {
            FlowStep press = Keys("Press F11", "F11", KeyboardKeyActionTypeEnum.PRESS);
            FlowStep failure = Branch(press, FlowStepTypeEnum.FAILURE);
            FlowStep stop = Add(FlowStepTypeEnum.END_EXECUTION, "Stop", failure);

            CodesOn(failure).ShouldBe([FlowValidationCodeEnum.STEP_MISPLACED]);
            CodesOn(stop).ShouldNotContain(FlowValidationCodeEnum.STEP_MISPLACED);
        }

        [Fact]
        public void A_step_under_a_check_itself_rather_than_in_a_branch_is_an_error()
        {
            FlowStep search = Search("Find");
            Add(FlowStepTypeEnum.WAIT, "Wait in Success", Branch(search, FlowStepTypeEnum.SUCCESS));
            Branch(search, FlowStepTypeEnum.FAILURE);
            FlowStep wait = Add(FlowStepTypeEnum.WAIT, "Wait", search);

            FlowValidationIssueDto issue = Validate().Issues.Single(x => x.FlowStepId == wait.Id);

            issue.Code.ShouldBe(FlowValidationCodeEnum.STEP_MISPLACED);
            issue.Message.ShouldContain("never executes");
        }

        // The walk takes the first Success, so what is in a second one never executes.
        [Fact]
        public void A_second_branch_of_a_kind_is_an_error()
        {
            FlowStep search = Search("Find");
            Add(FlowStepTypeEnum.WAIT, "Wait first", Branch(search, FlowStepTypeEnum.SUCCESS));
            Branch(search, FlowStepTypeEnum.FAILURE);
            FlowStep second = Branch(search, FlowStepTypeEnum.SUCCESS);
            Add(FlowStepTypeEnum.WAIT, "Wait second", second);

            CodesOn(second).ShouldBe([FlowValidationCodeEnum.STEP_MISPLACED]);
        }

        [Fact]
        public void A_branch_at_the_top_of_the_flow_is_an_error()
        {
            FlowStep success = Add(FlowStepTypeEnum.SUCCESS, string.Empty);
            Add(FlowStepTypeEnum.WAIT, "Wait", success);

            CodesOn(success).ShouldBe([FlowValidationCodeEnum.STEP_MISPLACED]);
        }

        // Branches, loops and the steps under an End Execution all hold steps.
        [Fact]
        public void Steps_in_what_holds_them_are_fine()
        {
            FlowStep search = Search("Find");
            FlowStep loop = Add(FlowStepTypeEnum.LOOP, "Repeat", Branch(search, FlowStepTypeEnum.SUCCESS));
            loop.LoopCount = 2;
            Add(FlowStepTypeEnum.WAIT, "Wait in the loop", loop);
            FlowStep stop = Add(FlowStepTypeEnum.END_EXECUTION, "Stop", Branch(search, FlowStepTypeEnum.FAILURE));
            Add(FlowStepTypeEnum.WAIT, "Wait before stopping", stop);

            Validate().Issues.ShouldNotContain(x => x.Code == FlowValidationCodeEnum.STEP_MISPLACED);
        }

        [Fact]
        public void A_disabled_step_is_misplaced_nowhere()
        {
            FlowStep press = Keys("Press F11", "F11", KeyboardKeyActionTypeEnum.PRESS);
            FlowStep wait = Add(FlowStepTypeEnum.WAIT, "Wait", press);
            wait.IsDisabled = true;

            Validate().Issues.ShouldNotContain(x => x.Code == FlowValidationCodeEnum.STEP_MISPLACED);
        }

        // Every walk of the tree keeps a stack of its own, as the walker does: .NET cannot catch a
        // stack overflow, so the backend would close instead. On a small stack, a walk that calls
        // itself for each level runs out long before the bottom.
        [Fact]
        public void A_flow_nested_ten_thousand_deep_is_checked_to_the_bottom()
        {
            const int DEPTH = 10000;
            const int STACK_SIZE = 256 * 1024;

            Keys("Hold Shift", "Shift", KeyboardKeyActionTypeEnum.HOLD);
            FlowStep parent = Add(FlowStepTypeEnum.LOOP, "Loop 1");
            parent.LoopCount = 1;
            for (int level = 2; level <= DEPTH; level++)
            {
                FlowStep loop = Add(FlowStepTypeEnum.LOOP, "Loop " + level, parent);
                loop.LoopCount = 1;
                parent = loop;
            }

            Keys("Release Shift", "Shift", KeyboardKeyActionTypeEnum.RELEASE, parent);
            FlowStep press = Keys("Press F11", "F11", KeyboardKeyActionTypeEnum.PRESS, parent);
            FlowStep wait = Add(FlowStepTypeEnum.WAIT, "Wait", press);

            FlowValidationResultDto? result = null;
            Exception? error = null;
            Thread thread = new Thread(() =>
            {
                try
                {
                    result = Validate();
                }
                catch (Exception exception)
                {
                    error = exception;
                }
            }, STACK_SIZE);
            thread.Start();
            thread.Join();

            error.ShouldBeNull();
            result.ShouldNotBeNull();
            FlowValidationIssueDto misplaced = result.Issues.Single(x => x.Code == FlowValidationCodeEnum.STEP_MISPLACED);
            misplaced.FlowStepId.ShouldBe(wait.Id);
            misplaced.ParentFlowStepIds.Count.ShouldBe(DEPTH + 1);
            result.Issues.ShouldNotContain(x => x.Code == FlowValidationCodeEnum.KEYS_NOT_RELEASED);
        }

        // ================================================================
        // A QA test's checks
        // ================================================================

        // A search whose Failure branch only carries on, as one with its End Execution removed does.
        private FlowStep CheckThatCarriesOn(string name, FlowStep? parent = null)
        {
            FlowStep search = Search(name, parent);
            Add(FlowStepTypeEnum.WAIT, "Wait", Branch(search, FlowStepTypeEnum.FAILURE));

            return search;
        }

        [Fact]
        public void A_QA_test_s_check_whose_failure_ends_nothing_is_a_note_that_blocks_nothing()
        {
            _isQaTest = true;
            FlowStep check = CheckThatCarriesOn("Find Saved");

            FlowValidationResultDto result = Validate();

            FlowValidationIssueDto note = result.Issues.Single(x => x.Code == FlowValidationCodeEnum.CHECK_CANNOT_FAIL);
            (note.FlowStepId, note.Severity).ShouldBe((check.Id, ValidationSeverityEnum.INFO));
            result.HasErrors.ShouldBeFalse();
        }

        // Under a check in its Failure branch, whichever way that one goes, is still where its failure ends up.
        [Fact]
        public void A_check_whose_failure_ends_the_execution_however_deep_has_no_note()
        {
            _isQaTest = true;
            FlowStep first = Search("Find Email");
            Add(FlowStepTypeEnum.END_EXECUTION, "Stop", Branch(first, FlowStepTypeEnum.FAILURE));
            FlowStep second = Search("Find Saved");
            FlowStep retry = CheckThatCarriesOn("Find Retry", Branch(second, FlowStepTypeEnum.FAILURE));
            Add(FlowStepTypeEnum.END_EXECUTION, "Stop again", Branch(retry, FlowStepTypeEnum.SUCCESS));

            Validate().Issues.Where(x => x.Code == FlowValidationCodeEnum.CHECK_CANNOT_FAIL).Select(x => x.FlowStepId).ShouldBe([retry.Id]);
        }

        // An automation's search may only decide which way it goes, and the verdict is decided by
        // the time the steps under an End Execution execute.
        [Fact]
        public void An_automation_s_checks_and_those_under_an_end_execution_have_no_note()
        {
            CheckThatCarriesOn("Find Saved");
            Validate().Issues.ShouldNotContain(x => x.Code == FlowValidationCodeEnum.CHECK_CANNOT_FAIL);

            _steps.Clear();
            _isQaTest = true;
            FlowStep first = Search("Find Email");
            FlowStep stop = Add(FlowStepTypeEnum.END_EXECUTION, "Stop", Branch(first, FlowStepTypeEnum.FAILURE));
            CheckThatCarriesOn("Find Dialog", stop);
            Validate().Issues.ShouldNotContain(x => x.Code == FlowValidationCodeEnum.CHECK_CANNOT_FAIL);
        }
    }
}
