using Business.Flows.FlowValidationService.Rules;
using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using System.Reflection;
using static Business.Tests.Flows.Issues;

namespace Business.Tests.Flows
{
    /// <summary>What a step needs of its own, whatever stands around it.</summary>
    public sealed class FlowStepValidatorTests
    {
        private const int STEP_ID = 5;
        private const int WINDOW_ID = 1;
        private const int TAB_ID = 2;
        private const int MONITOR_ID = 3;
        private const int REGION_ID = 4;
        private const int DELETED_ID = 99;

        private const string QUOTE_MESSAGE = "Text in this step can't contain \"<[\" or \"]>\".";

        private readonly Dictionary<int, int> _templateCounts = [];
        private readonly HashSet<string> _installedReaders = ["latin"];
        private readonly HashSet<string> _missingPrograms = [];
        private readonly Dictionary<int, string> _webhooklessBots = [];

        private readonly List<FlowArea> _areas =
        [
            new FlowArea { Id = WINDOW_ID, Name = "Editor", Type = FlowAreaTypeEnum.APPLICATION },
            new FlowArea { Id = TAB_ID, Name = "Cart", Type = FlowAreaTypeEnum.BROWSER_TAB },
            new FlowArea { Id = MONITOR_ID, Name = "Screen", Type = FlowAreaTypeEnum.MONITOR },
            new FlowArea { Id = REGION_ID, Name = "Toolbar", Type = FlowAreaTypeEnum.CUSTOM },
        ];

        private static FlowStep Step(FlowStepTypeEnum type)
        {
            return new FlowStep { Id = STEP_ID, FlowStepType = type, Name = "Do it" };
        }

        private List<(ValidationSeverityEnum, FlowValidationCodeEnum, string)> IssuesOf(FlowStep step)
        {
            FlowValidationResultDto result = new FlowValidationResultDto();
            FlowStepValidator.Validate([step], _templateCounts, _areas, _installedReaders, _missingPrograms, _webhooklessBots, result);
            result.Issues.Count.ShouldBe(On(result, step).Count);

            return On(result, step);
        }

        // ================================================================
        // A new step
        // ================================================================

        // As added to a flow, with nothing filled in but its name.
        [Theory]
        [InlineData(FlowStepTypeEnum.WAIT)]
        [InlineData(FlowStepTypeEnum.LOOP, FlowValidationCodeEnum.LOOP_COUNT_MISSING)]
        [InlineData(FlowStepTypeEnum.BREAK)]
        [InlineData(FlowStepTypeEnum.SYSTEM_COMMAND, FlowValidationCodeEnum.COMMAND_MISSING)]
        [InlineData(FlowStepTypeEnum.SYSTEM_ACTION)]
        [InlineData(FlowStepTypeEnum.SUB_FLOW, FlowValidationCodeEnum.SUB_FLOW_MISSING)]
        [InlineData(FlowStepTypeEnum.NOTIFY, FlowValidationCodeEnum.DISCORD_BOT_MISSING)]
        [InlineData(FlowStepTypeEnum.END_EXECUTION)]
        [InlineData(FlowStepTypeEnum.STAGE_MARKER)]
        [InlineData(FlowStepTypeEnum.CURSOR_DRAG)]
        [InlineData(FlowStepTypeEnum.CURSOR_CLICK)]
        [InlineData(FlowStepTypeEnum.CURSOR_SCROLL)]
        [InlineData(FlowStepTypeEnum.CURSOR_RELOCATE)]
        [InlineData(FlowStepTypeEnum.WINDOW_FOCUS, FlowValidationCodeEnum.AREA_MISSING)]
        [InlineData(FlowStepTypeEnum.WINDOW_RESIZE, FlowValidationCodeEnum.AREA_MISSING, FlowValidationCodeEnum.WINDOW_SIZE_MISSING)]
        [InlineData(FlowStepTypeEnum.WINDOW_RELOCATE, FlowValidationCodeEnum.AREA_MISSING, FlowValidationCodeEnum.POINT_MISSING)]
        [InlineData(FlowStepTypeEnum.WINDOW_CLOSE, FlowValidationCodeEnum.AREA_MISSING)]
        [InlineData(FlowStepTypeEnum.KEYBOARD_INPUT)]
        [InlineData(FlowStepTypeEnum.SEARCH_IMAGE, FlowValidationCodeEnum.AREA_MISSING, FlowValidationCodeEnum.NO_TEMPLATES)]
        [InlineData(FlowStepTypeEnum.SEARCH_TEXT, FlowValidationCodeEnum.AREA_MISSING, FlowValidationCodeEnum.SEARCH_TEXT_MISSING)]
        [InlineData(FlowStepTypeEnum.CHECK_VALUE, FlowValidationCodeEnum.CONDITION_TYPE_MISSING)]
        public void A_new_step_says_what_it_still_needs(FlowStepTypeEnum type, params FlowValidationCodeEnum[] needs)
        {
            List<(ValidationSeverityEnum Severity, FlowValidationCodeEnum Code, string Message)> issues = IssuesOf(Step(type));

            issues.Select(x => x.Code).ShouldBe(needs);
            issues.ShouldAllBe(x => x.Severity == ValidationSeverityEnum.ERROR);
        }

        [Fact]
        public void Each_step_is_told_its_own()
        {
            FlowStep call = new FlowStep { Id = 1, FlowStepType = FlowStepTypeEnum.SUB_FLOW, Name = "Pay" };
            FlowStep wait = new FlowStep { Id = 2, FlowStepType = FlowStepTypeEnum.WAIT, Name = "Wait" };
            FlowStep loop = new FlowStep { Id = 3, FlowStepType = FlowStepTypeEnum.LOOP, Name = "Retry" };
            FlowValidationResultDto result = new FlowValidationResultDto();

            FlowStepValidator.Validate([call, wait, loop], _templateCounts, _areas, _installedReaders, _missingPrograms, _webhooklessBots, result);

            result.Issues.Select(x => (x.FlowStepId, x.FlowStepName, x.Code)).ShouldBe([(1, "Pay", FlowValidationCodeEnum.SUB_FLOW_MISSING), (3, "Retry", FlowValidationCodeEnum.LOOP_COUNT_MISSING)]);
        }

        // ================================================================
        // Its name and its texts
        // ================================================================

        [Theory]
        [InlineData("")]
        [InlineData("  ")]
        public void A_step_with_no_name_is_a_warning(string name)
        {
            FlowStep step = Step(FlowStepTypeEnum.CURSOR_CLICK);
            step.Name = name;

            IssuesOf(step).ShouldBe([Warning(FlowValidationCodeEnum.NAME_MISSING, "This step has no name.")]);
        }

        // The script writes these between <[ and ]>, so one holding either could not be exported. It
        // writes the others another way.
        [Theory]
        [InlineData("Login <[ failed")]
        [InlineData("Login ]> failed")]
        public void A_script_quote_is_an_error_in_every_text_the_script_quotes(string text)
        {
            List<string> refused = [];
            List<PropertyInfo> texts = typeof(FlowStep).GetProperties().Where(x => x.PropertyType == typeof(string)).ToList();

            foreach (PropertyInfo field in texts)
            {
                FlowStep step = Step(FlowStepTypeEnum.CURSOR_CLICK);
                field.SetValue(step, text);

                if (IssuesOf(step).Contains(Error(FlowValidationCodeEnum.QUOTE_INSIDE, QUOTE_MESSAGE)))
                    refused.Add(field.Name);
            }

            texts.Select(x => x.Name).Except(refused).ShouldBe([nameof(FlowStep.CodeComment), nameof(FlowStep.ShellSuccessExitCodes), nameof(FlowStep.OcrLanguage)], ignoreOrder: true);
        }

        [Fact]
        public void Quotes_in_several_texts_are_one_issue()
        {
            FlowStep step = Step(FlowStepTypeEnum.CURSOR_CLICK);
            (step.Name, step.Message, step.ConditionText) = ("<[ Click ]>", "<[", "]>");

            IssuesOf(step).ShouldBe([Error(FlowValidationCodeEnum.QUOTE_INSIDE, QUOTE_MESSAGE)]);
        }

        // The texts are looked at together, but the end of one and the start of the next make no quote.
        [Theory]
        [InlineData("Tell <", "[ done")]
        [InlineData("Tell ]", "> done")]
        [InlineData("Tell < [", "] > done")]
        [InlineData("Tell [<", ">] done")]
        public void Two_texts_that_meet_at_a_quote_and_half_a_quote_are_fine(string name, string message)
        {
            FlowStep step = Step(FlowStepTypeEnum.CURSOR_CLICK);
            (step.Name, step.Message) = (name, message);

            IssuesOf(step).ShouldBeEmpty();
        }

        // ================================================================
        // Windows
        // ================================================================

        // With everything a window step can need, so each of them only lacks what a test takes away.
        private static FlowStep WindowStep(FlowStepTypeEnum type, int? areaId)
        {
            FlowStep step = Step(type);
            (step.FlowAreaId, step.WindowWidth, step.WindowHeight, step.FlowPointId) = (areaId, 1, 1, 8);

            return step;
        }

        [Theory]
        [InlineData(FlowStepTypeEnum.WINDOW_FOCUS)]
        [InlineData(FlowStepTypeEnum.WINDOW_RESIZE)]
        [InlineData(FlowStepTypeEnum.WINDOW_RELOCATE)]
        [InlineData(FlowStepTypeEnum.WINDOW_CLOSE)]
        public void A_window_step_acts_on_a_window_or_a_browser_tab(FlowStepTypeEnum type)
        {
            IssuesOf(WindowStep(type, WINDOW_ID)).ShouldBeEmpty();
            IssuesOf(WindowStep(type, TAB_ID)).ShouldBeEmpty();

            IssuesOf(WindowStep(type, null)).ShouldBe([Error(FlowValidationCodeEnum.AREA_MISSING, "Pick the window this step acts on.")]);
            IssuesOf(WindowStep(type, MONITOR_ID)).ShouldBe([Error(FlowValidationCodeEnum.AREA_NOT_A_WINDOW, "\"Screen\" is not a window, so there is nothing to focus, resize, move or close. Pick an application or a browser tab.")]);
            IssuesOf(WindowStep(type, REGION_ID)).ShouldBe([Error(FlowValidationCodeEnum.AREA_NOT_A_WINDOW, "\"Toolbar\" is not a window, so there is nothing to focus, resize, move or close. Pick an application or a browser tab.")]);
        }

        [Theory]
        [InlineData(1, 0)]
        [InlineData(0, 1)]
        [InlineData(-1, 600)]
        [InlineData(800, -1)]
        public void A_resize_needs_a_width_and_a_height(int width, int height)
        {
            FlowStep resize = WindowStep(FlowStepTypeEnum.WINDOW_RESIZE, WINDOW_ID);
            (resize.WindowWidth, resize.WindowHeight) = (width, height);

            IssuesOf(resize).ShouldBe([Error(FlowValidationCodeEnum.WINDOW_SIZE_MISSING, "Give the window a size to resize to.")]);
        }

        [Fact]
        public void Moving_a_window_needs_a_point_to_move_it_to()
        {
            FlowStep relocate = WindowStep(FlowStepTypeEnum.WINDOW_RELOCATE, WINDOW_ID);
            relocate.FlowPointId = null;

            IssuesOf(relocate).ShouldBe([Error(FlowValidationCodeEnum.POINT_MISSING, "There is no point to move the window to.")]);
        }

        [Theory]
        [InlineData(FlowStepTypeEnum.WINDOW_FOCUS)]
        [InlineData(FlowStepTypeEnum.WINDOW_CLOSE)]
        public void A_focus_and_a_close_need_neither_a_size_nor_a_point(FlowStepTypeEnum type)
        {
            FlowStep step = Step(type);
            step.FlowAreaId = WINDOW_ID;

            IssuesOf(step).ShouldBeEmpty();
        }

        // A tab's program is the whole browser, every window and tab of it.
        [Fact]
        public void A_close_is_forced_on_an_application_and_never_on_a_browser_tab()
        {
            FlowStep editor = WindowStep(FlowStepTypeEnum.WINDOW_CLOSE, WINDOW_ID);
            FlowStep tab = WindowStep(FlowStepTypeEnum.WINDOW_CLOSE, TAB_ID);
            (editor.IsCloseForced, tab.IsCloseForced) = (true, true);

            IssuesOf(editor).ShouldBeEmpty();
            IssuesOf(tab).ShouldBe([Error(FlowValidationCodeEnum.CLOSE_FORCED_ON_TAB, "\"Cart\" is a browser tab, and forcing it would end the whole browser, every tab in it. A tab closes the way Ctrl+W closes it, or stays open.")]);
        }

        // A step whose type was changed keeps what it was set to before.
        [Fact]
        public void Forcing_counts_on_a_close_alone()
        {
            FlowStep focus = WindowStep(FlowStepTypeEnum.WINDOW_FOCUS, TAB_ID);
            focus.IsCloseForced = true;

            IssuesOf(focus).ShouldBeEmpty();
        }

        // The database lets no step keep an area that is gone.
        [Fact]
        public void An_area_that_is_not_the_flows_is_not_judged()
        {
            FlowStep close = WindowStep(FlowStepTypeEnum.WINDOW_CLOSE, DELETED_ID);
            close.IsCloseForced = true;

            IssuesOf(close).ShouldBeEmpty();
        }

        // ================================================================
        // Searches
        // ================================================================

        private FlowStep ImageSearch(int templates)
        {
            FlowStep search = Step(FlowStepTypeEnum.SEARCH_IMAGE);
            search.FlowAreaId = MONITOR_ID;
            _templateCounts[STEP_ID] = templates;

            return search;
        }

        // Reading the word Invoices anywhere on the screen.
        private static FlowStep TextSearch(string reader)
        {
            FlowStep search = Step(FlowStepTypeEnum.SEARCH_TEXT);
            (search.FlowAreaId, search.OcrLanguage, search.ConditionType, search.ConditionText) = (MONITOR_ID, reader, ConditionTypeEnum.CONTAINS, "Invoices");

            return search;
        }

        [Fact]
        public void An_image_search_needs_an_area_to_look_in()
        {
            FlowStep search = ImageSearch(templates: 1);
            IssuesOf(search).ShouldBeEmpty();

            search.FlowAreaId = null;

            IssuesOf(search).ShouldBe([Error(FlowValidationCodeEnum.AREA_MISSING, "There is no area to work in.")]);
        }

        [Fact]
        public void An_image_search_needs_a_template()
        {
            FlowStep search = ImageSearch(templates: 0);
            IssuesOf(search).ShouldBe([Error(FlowValidationCodeEnum.NO_TEMPLATES, "There is nothing to look for: add a template.")]);

            _templateCounts.Clear();
            _templateCounts[STEP_ID + 1] = 3;

            IssuesOf(search).ShouldBe([Error(FlowValidationCodeEnum.NO_TEMPLATES, "There is nothing to look for: add a template.")]);
        }

        [Fact]
        public void A_text_search_needs_an_area_to_look_in()
        {
            FlowStep search = TextSearch("latin");
            IssuesOf(search).ShouldBeEmpty();

            search.FlowAreaId = null;

            IssuesOf(search).ShouldBe([Error(FlowValidationCodeEnum.AREA_MISSING, "There is no area to work in.")]);
        }

        // A flow from a file or a recording names no reader: it reads with Latin, which is on every machine.
        [Fact]
        public void A_text_search_reads_with_Latin_when_it_names_no_reader()
        {
            IssuesOf(TextSearch(string.Empty)).ShouldBeEmpty();

            _installedReaders.Clear();

            IssuesOf(TextSearch(string.Empty)).ShouldBe([Error(FlowValidationCodeEnum.OCR_READER_NOT_DOWNLOADED, "The Latin text reader is missing from the app. Reinstall it.")]);
        }

        // A flow from a repository can name a reader this machine never downloaded.
        [Fact]
        public void A_text_search_needs_its_reader_downloaded()
        {
            IssuesOf(TextSearch("greek")).ShouldBe([Error(FlowValidationCodeEnum.OCR_READER_NOT_DOWNLOADED, "The Greek text reader is not downloaded on this machine. Download it in Settings, under Text recognition.")]);

            _installedReaders.Add("greek");

            IssuesOf(TextSearch("greek")).ShouldBeEmpty();
            IssuesOf(TextSearch("GREEK")).ShouldBeEmpty();
        }

        [Fact]
        public void A_text_search_with_a_reader_nobody_knows_is_an_error()
        {
            IssuesOf(TextSearch("klingon")).ShouldBe([Error(FlowValidationCodeEnum.OCR_READER_NOT_DOWNLOADED, "\"klingon\" is not a text reader this app knows. Pick one.")]);
        }

        // A search that only has to read something, as a recorded notification's does, compares with nothing.
        [Theory]
        [InlineData(null, true)]
        [InlineData(ConditionTypeEnum.EQUALS, true)]
        [InlineData(ConditionTypeEnum.NOT_EQUALS, true)]
        [InlineData(ConditionTypeEnum.CONTAINS, true)]
        [InlineData(ConditionTypeEnum.NOT_CONTAINS, true)]
        [InlineData(ConditionTypeEnum.MATCHES_REGEX, true)]
        [InlineData(ConditionTypeEnum.IS_EMPTY, false)]
        [InlineData(ConditionTypeEnum.IS_NOT_EMPTY, false)]
        public void A_text_search_needs_a_text_only_when_its_rule_compares_with_one(ConditionTypeEnum? rule, bool isNeeded)
        {
            FlowStep search = TextSearch("latin");
            (search.ConditionType, search.ConditionText) = (rule, "  ");

            List<(ValidationSeverityEnum, FlowValidationCodeEnum, string)> expected = [];
            if (isNeeded)
                expected.Add(Error(FlowValidationCodeEnum.SEARCH_TEXT_MISSING, "There is no text to look for."));

            IssuesOf(search).ShouldBe(expected);
        }

        // ================================================================
        // Commands
        // ================================================================

        private static FlowStep Command(ShellCommandModeEnum mode, string value, int? areaId = null)
        {
            FlowStep command = Step(FlowStepTypeEnum.SYSTEM_COMMAND);
            (command.ShellCommandMode, command.ShellCommandValue, command.FlowAreaId) = (mode, value, areaId);

            return command;
        }

        private void StartedBy(int areaId, string commandLine)
        {
            _areas.Single(x => x.Id == areaId).LaunchCommand = commandLine;
        }

        [Theory]
        [InlineData(ShellCommandModeEnum.CUSTOM, FlowValidationCodeEnum.COMMAND_MISSING, "There is no command to execute.")]
        [InlineData(ShellCommandModeEnum.KILL_PROCESS, FlowValidationCodeEnum.COMMAND_PARAMETER_MISSING, "\"Kill a process\" needs a process name.")]
        [InlineData(ShellCommandModeEnum.IS_PROCESS_RUNNING, FlowValidationCodeEnum.COMMAND_PARAMETER_MISSING, "\"Is a process running\" needs a process name.")]
        [InlineData(ShellCommandModeEnum.CHECK_INTERNET, FlowValidationCodeEnum.COMMAND_PARAMETER_MISSING, "\"Check internet\" needs a host.")]
        [InlineData(ShellCommandModeEnum.LAUNCH_APP, FlowValidationCodeEnum.COMMAND_PARAMETER_MISSING, "\"Launch an app\" needs a program and arguments.")]
        public void Every_kind_of_command_needs_its_value(ShellCommandModeEnum mode, FlowValidationCodeEnum code, string message)
        {
            IssuesOf(Command(mode, "")).ShouldBe([Error(code, message)]);
            IssuesOf(Command(mode, " ")).ShouldBe([Error(code, message)]);
            IssuesOf(Command(mode, "editor.exe")).ShouldBeEmpty();
        }

        [Fact]
        public void A_launch_of_an_area_needs_something_that_starts_it()
        {
            StartedBy(WINDOW_ID, " ");

            IssuesOf(Command(ShellCommandModeEnum.LAUNCH_APP, "editor.exe", WINDOW_ID)).ShouldBe([Error(FlowValidationCodeEnum.COMMAND_PARAMETER_MISSING, "Nothing starts \"Editor\". Say what does on the Areas tab, under Started by.")]);

            StartedBy(WINDOW_ID, "editor.exe");

            IssuesOf(Command(ShellCommandModeEnum.LAUNCH_APP, "", WINDOW_ID)).ShouldBeEmpty();
        }

        // Then its own command is what it starts.
        [Fact]
        public void A_launch_of_an_area_that_is_not_the_flows_needs_a_command()
        {
            IssuesOf(Command(ShellCommandModeEnum.LAUNCH_APP, "editor.exe", DELETED_ID)).ShouldBeEmpty();
            IssuesOf(Command(ShellCommandModeEnum.LAUNCH_APP, "", DELETED_ID)).ShouldBe([Error(FlowValidationCodeEnum.COMMAND_PARAMETER_MISSING, "\"Launch an app\" needs a program and arguments.")]);
        }

        // Only a launch opens an area; the others are about what they name.
        [Fact]
        public void An_area_starts_nothing_for_any_other_command()
        {
            StartedBy(WINDOW_ID, "editor.exe");

            IssuesOf(Command(ShellCommandModeEnum.KILL_PROCESS, "", WINDOW_ID)).ShouldBe([Error(FlowValidationCodeEnum.COMMAND_PARAMETER_MISSING, "\"Kill a process\" needs a process name.")]);
        }

        // Steam takes a game's arguments in a link of its own, so these would never reach the game.
        [Fact]
        public void A_launch_gives_a_program_arguments_and_a_link_none()
        {
            FlowStep launch = Command(ShellCommandModeEnum.LAUNCH_APP, "", WINDOW_ID);
            launch.ShellArguments = "-windowed";

            StartedBy(WINDOW_ID, "\"C:\\Program Files\\Editor\\editor.exe\"");
            IssuesOf(launch).ShouldBeEmpty();

            StartedBy(WINDOW_ID, "steam://rungameid/1013320");
            IssuesOf(launch).ShouldBe([Error(FlowValidationCodeEnum.LAUNCH_ARGUMENTS_ON_LINK, "\"Editor\" is started by a link, and a link takes no arguments. A Steam game's are set in Steam, in its launch options.")]);

            launch.ShellArguments = " ";
            IssuesOf(launch).ShouldBeEmpty();
        }

        // A flow from another PC or system can name a program this machine lacks.
        [Fact]
        public void A_launch_of_a_program_this_machine_lacks_is_an_error()
        {
            _missingPrograms.Add("notes.exe");

            IssuesOf(Command(ShellCommandModeEnum.LAUNCH_APP, "notes.exe today.txt")).ShouldBe([Error(FlowValidationCodeEnum.LAUNCH_PROGRAM_NOT_FOUND, "This launches notes.exe, which is not on this machine. Change the program and arguments.")]);
            IssuesOf(Command(ShellCommandModeEnum.LAUNCH_APP, "editor.exe notes.exe")).ShouldBeEmpty();
            IssuesOf(Command(ShellCommandModeEnum.KILL_PROCESS, "notes.exe")).ShouldBeEmpty();
            IssuesOf(Command(ShellCommandModeEnum.CUSTOM, "notes.exe")).ShouldBeEmpty();
        }

        [Theory]
        [InlineData(WINDOW_ID, "\"Editor\" is started by C:\\Tools\\it.exe, which is not on this machine. On the Areas tab, pick it under Application while it is open, or change Started by.")]
        [InlineData(TAB_ID, "\"Cart\" is started by C:\\Tools\\it.exe, which is not on this machine. On the Areas tab, pick it under Browser while it is open, or change Started by.")]
        public void A_launch_of_an_area_whose_program_this_machine_lacks_says_where_to_pick_it(int areaId, string message)
        {
            _missingPrograms.Add("C:\\Tools\\it.exe");
            StartedBy(areaId, "\"C:\\Tools\\it.exe\" --safe");

            IssuesOf(Command(ShellCommandModeEnum.LAUNCH_APP, "", areaId)).ShouldBe([Error(FlowValidationCodeEnum.LAUNCH_PROGRAM_NOT_FOUND, message)]);
        }

        // ================================================================
        // Waits and loops
        // ================================================================

        // With no longest it always waits the same.
        [Theory]
        [InlineData(800, 0, true)]
        [InlineData(800, 801, true)]
        [InlineData(0, 1, true)]
        [InlineData(0, 0, true)]
        [InlineData(800, 800, false)]
        [InlineData(800, 200, false)]
        [InlineData(1, 1, false)]
        public void A_waits_longest_is_longer_than_its_shortest(int shortest, int longest, bool isFine)
        {
            FlowStep wait = Step(FlowStepTypeEnum.WAIT);
            (wait.WaitForMilliseconds, wait.WaitForMillisecondsMax) = (shortest, longest);

            List<(ValidationSeverityEnum, FlowValidationCodeEnum, string)> expected = [];
            if (!isFine)
                expected.Add(Error(FlowValidationCodeEnum.WAIT_RANGE_INVALID, "The longest wait has to be longer than the shortest."));

            IssuesOf(wait).ShouldBe(expected);
        }

        [Theory]
        [InlineData(1, false, true)]
        [InlineData(0, true, true)]
        [InlineData(0, false, false)]
        [InlineData(-1, false, false)]
        public void A_loop_executes_at_least_once_or_for_ever(int count, bool isInfinite, bool isFine)
        {
            FlowStep loop = Step(FlowStepTypeEnum.LOOP);
            (loop.LoopCount, loop.IsLoopInfinite) = (count, isInfinite);

            List<(ValidationSeverityEnum, FlowValidationCodeEnum, string)> expected = [];
            if (!isFine)
                expected.Add(Error(FlowValidationCodeEnum.LOOP_COUNT_MISSING, "A loop executes at least once, or for ever."));

            IssuesOf(loop).ShouldBe(expected);
        }

        // ================================================================
        // Sub-flows and Discord bots
        // ================================================================

        [Fact]
        public void A_sub_flow_step_needs_the_flow_it_calls()
        {
            FlowStep call = Step(FlowStepTypeEnum.SUB_FLOW);
            IssuesOf(call).ShouldBe([Error(FlowValidationCodeEnum.SUB_FLOW_MISSING, "Pick the flow to call.")]);

            call.SubFlowId = 3;

            IssuesOf(call).ShouldBeEmpty();
        }

        // An import adds a bot its file named with no webhook. It sends nothing, which stops nothing.
        [Fact]
        public void A_notify_needs_a_bot_and_is_warned_of_one_with_no_webhook()
        {
            _webhooklessBots[7] = "Alerts";
            FlowStep notify = Step(FlowStepTypeEnum.NOTIFY);
            IssuesOf(notify).ShouldBe([Error(FlowValidationCodeEnum.DISCORD_BOT_MISSING, "Pick the bot to send through.")]);

            notify.DiscordBotId = 7;
            IssuesOf(notify).ShouldBe([Warning(FlowValidationCodeEnum.DISCORD_BOT_NO_WEBHOOK, "\"Alerts\" has no webhook yet, so this sends nothing. Paste it in under Settings, Discord bots.")]);

            notify.DiscordBotId = 8;
            IssuesOf(notify).ShouldBeEmpty();
        }

        // ================================================================
        // Conditions
        // ================================================================

        // Until it says what to check for, what it checks against means nothing.
        [Fact]
        public void A_check_needs_what_it_checks_for()
        {
            FlowStep check = Step(FlowStepTypeEnum.CHECK_VALUE);
            check.ConditionType = null;

            IssuesOf(check).ShouldBe([Error(FlowValidationCodeEnum.CONDITION_TYPE_MISSING, "Pick what to check for.")]);
        }

        [Theory]
        [InlineData(ConditionTypeEnum.EQUALS, true)]
        [InlineData(ConditionTypeEnum.NOT_EQUALS, true)]
        [InlineData(ConditionTypeEnum.CONTAINS, true)]
        [InlineData(ConditionTypeEnum.NOT_CONTAINS, true)]
        [InlineData(ConditionTypeEnum.MATCHES_REGEX, true)]
        [InlineData(ConditionTypeEnum.IS_EMPTY, false)]
        [InlineData(ConditionTypeEnum.IS_NOT_EMPTY, false)]
        [InlineData(ConditionTypeEnum.GREATER_THAN, true)]
        [InlineData(ConditionTypeEnum.LESS_THAN, true)]
        [InlineData(ConditionTypeEnum.LENGTH_EQUALS, true)]
        [InlineData(ConditionTypeEnum.LENGTH_GREATER_THAN, true)]
        [InlineData(ConditionTypeEnum.LENGTH_LESS_THAN, true)]
        public void A_check_needs_a_value_only_when_it_compares_with_one(ConditionTypeEnum condition, bool isNeeded)
        {
            FlowStep check = Step(FlowStepTypeEnum.CHECK_VALUE);
            (check.ConditionType, check.ConditionText) = (condition, " ");

            List<(ValidationSeverityEnum, FlowValidationCodeEnum, string)> expected = [];
            if (isNeeded)
                expected.Add(Error(FlowValidationCodeEnum.CONDITION_VALUE_MISSING, "There is nothing to check the result against."));

            IssuesOf(check).ShouldBe(expected);

            check.ConditionText = "5";
            IssuesOf(check).ShouldBeEmpty();
        }

        [Theory]
        [InlineData("1", "9")]
        [InlineData("1", " ", FlowValidationCodeEnum.CONDITION_RANGE_INCOMPLETE)]
        [InlineData(" ", "9", FlowValidationCodeEnum.CONDITION_VALUE_MISSING)]
        [InlineData("", "", FlowValidationCodeEnum.CONDITION_VALUE_MISSING, FlowValidationCodeEnum.CONDITION_RANGE_INCOMPLETE)]
        public void A_range_needs_both_its_ends(string from, string to, params FlowValidationCodeEnum[] codes)
        {
            Dictionary<FlowValidationCodeEnum, string> messages = new Dictionary<FlowValidationCodeEnum, string>
            {
                [FlowValidationCodeEnum.CONDITION_VALUE_MISSING] = "There is nothing to check the result against.",
                [FlowValidationCodeEnum.CONDITION_RANGE_INCOMPLETE] = "A range needs both ends.",
            };
            FlowStep check = Step(FlowStepTypeEnum.CHECK_VALUE);
            (check.ConditionType, check.ConditionText, check.ConditionTextEnd) = (ConditionTypeEnum.BETWEEN, from, to);

            IssuesOf(check).ShouldBe(codes.Select(x => Error(x, messages[x])));
        }

        // ================================================================
        // Keys
        // ================================================================

        private static FlowStep Keys(string keys, KeyboardKeyActionTypeEnum? keyAction)
        {
            FlowStep step = Step(FlowStepTypeEnum.KEYBOARD_INPUT);
            (step.KeyboardInputType, step.KeyboardInputText, step.KeyboardKeyActionType) = (KeyboardInputTypeEnum.COMBINATION, keys, keyAction);

            return step;
        }

        [Theory]
        [InlineData("Ctrl+Shift+S", KeyboardKeyActionTypeEnum.PRESS)]
        [InlineData("Win+Up", KeyboardKeyActionTypeEnum.PRESS)]
        [InlineData("f5", null)]
        [InlineData("Shift", KeyboardKeyActionTypeEnum.HOLD)]
        [InlineData("C+Ctrl", KeyboardKeyActionTypeEnum.HOLD)]
        [InlineData("W+D", KeyboardKeyActionTypeEnum.RELEASE)]
        public void Keys_the_step_can_read_are_fine(string keys, KeyboardKeyActionTypeEnum? keyAction)
        {
            IssuesOf(Keys(keys, keyAction)).ShouldBeEmpty();
        }

        // A hold puts its keys down in any order; a press is its modifiers and then one key.
        [Theory]
        [InlineData("Ctrl+Nope", KeyboardKeyActionTypeEnum.PRESS, "\"Nope\" is not a key.")]
        [InlineData("Ctrl + Nope + Never", KeyboardKeyActionTypeEnum.PRESS, "\"Nope\" is not a key.")]
        [InlineData("Shift+Nope", KeyboardKeyActionTypeEnum.HOLD, "\"Nope\" is not a key.")]
        [InlineData("Shift+Nope", KeyboardKeyActionTypeEnum.RELEASE, "\"Nope\" is not a key.")]
        [InlineData("C+Ctrl", KeyboardKeyActionTypeEnum.PRESS, "A press is one key with Ctrl, Alt, Shift or Win before it, which \"C+Ctrl\" is not.")]
        [InlineData("W+D", null, "A press is one key with Ctrl, Alt, Shift or Win before it, which \"W+D\" is not.")]
        [InlineData("+", KeyboardKeyActionTypeEnum.PRESS, "This names no key.")]
        [InlineData(" ", KeyboardKeyActionTypeEnum.HOLD, "This names no key.")]
        public void Keys_the_step_cannot_read_are_an_error_naming_them(string keys, KeyboardKeyActionTypeEnum? keyAction, string message)
        {
            IssuesOf(Keys(keys, keyAction)).ShouldBe([Error(FlowValidationCodeEnum.KEYS_INVALID, message)]);
        }

        // Nothing to press, filled in as it executes, or typed as it is written.
        [Fact]
        public void No_keys_a_variable_and_typed_text_are_not_read_as_keys()
        {
            FlowStep typing = Keys("Nope+Nope", KeyboardKeyActionTypeEnum.PRESS);
            typing.KeyboardInputType = KeyboardInputTypeEnum.TEXT;
            FlowStep old = Keys("Nope+Nope", KeyboardKeyActionTypeEnum.PRESS);
            old.KeyboardInputType = null;

            IssuesOf(Keys("", KeyboardKeyActionTypeEnum.PRESS)).ShouldBeEmpty();
            IssuesOf(Keys("Ctrl+{{shortcut}}", KeyboardKeyActionTypeEnum.PRESS)).ShouldBeEmpty();
            IssuesOf(typing).ShouldBeEmpty();
            IssuesOf(old).ShouldBeEmpty();
        }
    }
}
