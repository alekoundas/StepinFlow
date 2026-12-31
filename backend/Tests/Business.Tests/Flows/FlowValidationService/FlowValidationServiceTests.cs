using Business.Flows.FlowValidationService;
using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using DataAccess;
using System.Drawing;
using Tests.Shared;
using Tests.Shared.Fakes;
using static Business.Tests.Flows.Issues;
using static Tests.Shared.TestToken;

namespace Business.Tests.Flows
{
    /// <summary>Which steps the rules look at, what they are told of this PC, and the list that comes of it.</summary>
    public sealed class FlowValidationServiceTests
    {
        private const int WINDOW_ID = 1;
        private const int DELETED_ID = 99;

        private readonly StepTree _tree = new StepTree();
        private readonly List<FlowArea> _areas = [new FlowArea { Id = WINDOW_ID, Name = "Editor", Type = FlowAreaTypeEnum.APPLICATION, LaunchCommand = "editor.exe" }];
        private readonly List<FlowInput> _inputs = [];
        private readonly FakeOcrService _ocr = new FakeOcrService();
        private readonly FakeProcessService _processes = new FakeProcessService();
        private readonly FakeScreenService _screen = new FakeScreenService();
        private readonly FakeSystemPermissionService _permissions = new FakeSystemPermissionService();
        private readonly FlowValidationService _validation;

        public FlowValidationServiceTests()
        {
            _validation = new FlowValidationService(_ocr, _processes, _screen, _permissions);
        }

        private FlowValidationResultDto Validate(bool isQaTest = false)
        {
            List<string> names = _areas.Select(x => x.Name).Concat(_inputs.Select(x => x.Name)).ToList();

            return _validation.Validate(_tree.Steps, new Dictionary<int, int>(), _areas, [], _inputs, names, new Dictionary<int, string>(), isQaTest);
        }

        // One that waits for any text in the window, so nothing is wrong with it but its empty branches.
        private FlowStep Reading(string name, string reader = "", FlowStep? parent = null)
        {
            FlowStep read = _tree.Add(FlowStepTypeEnum.SEARCH_TEXT, name, parent);
            (read.FlowAreaId, read.OcrLanguage, read.ConditionType) = (WINDOW_ID, reader, ConditionTypeEnum.IS_NOT_EMPTY);

            return read;
        }

        private FlowStep Launch(string commandLine, int? areaId = null)
        {
            FlowStep launch = _tree.Add(FlowStepTypeEnum.SYSTEM_COMMAND, "Launch");
            (launch.ShellCommandMode, launch.ShellCommandValue, launch.FlowAreaId) = (ShellCommandModeEnum.LAUNCH_APP, commandLine, areaId);

            return launch;
        }

        // ================================================================
        // The steps the rules look at
        // ================================================================

        // Whatever else is wrong with it means nothing until it does something. A branch does nothing
        // on its own.
        [Fact]
        public void A_flow_with_no_steps_is_told_only_that()
        {
            _areas.Add(new FlowArea { Id = 2, Name = "Editor" });
            FlowValidationResultDto expected = new FlowValidationResultDto
            {
                HasErrors = true,
                Issues = [new FlowValidationIssueDto { Severity = ValidationSeverityEnum.ERROR, Code = FlowValidationCodeEnum.FLOW_HAS_NO_STEPS, Message = "This flow has no steps yet." }],
            };

            Validate().ShouldBeEquivalentTo(expected);

            _tree.Add(FlowStepTypeEnum.SUCCESS, "Success");
            Validate().ShouldBeEquivalentTo(expected);
        }

        // With something wrong for each set of rules. What is disabled is not executed, and neither is
        // what is under it.
        [Fact]
        public void Every_rule_is_held_against_the_steps_that_are_executed_and_no_other()
        {
            _areas.Add(new FlowArea { Id = 2, Name = "Drawn box", Type = FlowAreaTypeEnum.CUSTOM });
            _inputs.Add(new FlowInput { Name = "password", IsSecret = true });
            FlowStep loop = _tree.Add(FlowStepTypeEnum.LOOP, "Retry");
            FlowStep search = _tree.Add(FlowStepTypeEnum.SEARCH_IMAGE, "Find", loop);
            search.FlowAreaId = 2;
            _tree.Typing("Type", "{{password}}", loop);

            Validate(isQaTest: true).Issues.Select(x => (x.FlowStepName, x.Code)).ShouldBe(
            [
                ("password", FlowValidationCodeEnum.INPUT_VALUE_MISSING),
                ("Retry", FlowValidationCodeEnum.LOOP_COUNT_MISSING),
                ("Find", FlowValidationCodeEnum.NO_TEMPLATES),
                ("Find", FlowValidationCodeEnum.BRANCHES_EMPTY),
                ("Find", FlowValidationCodeEnum.SCREEN_COORDINATES),
                ("Find", FlowValidationCodeEnum.CHECK_CANNOT_FAIL),
            ]);

            loop.IsDisabled = true;
            FlowValidationResultDto disabled = Validate(isQaTest: true);

            disabled.Issues.ShouldBeEmpty();
            disabled.HasErrors.ShouldBeFalse();
        }

        // It is still a line of the script: its name is taken, the branch it is in is not empty, and
        // there is a step of the name another one reads.
        [Fact]
        public void A_disabled_step_still_counts_for_the_steps_around_it()
        {
            FlowStep read = Reading("Read the total");
            FlowStep parked = _tree.Add(FlowStepTypeEnum.WAIT, "Wait", _tree.Success(read));
            parked.IsDisabled = true;
            FlowStep wait = _tree.Add(FlowStepTypeEnum.WAIT, "Wait");
            _tree.Add(FlowStepTypeEnum.LOOP, "Old retry").IsDisabled = true;
            FlowStep type = _tree.Typing("Type", "{{Old retry}}");

            Validate().Issues.Select(x => (x.FlowStepId, x.Code)).ShouldBe(
            [
                (parked.Id, FlowValidationCodeEnum.NAME_DUPLICATE),
                (wait.Id, FlowValidationCodeEnum.NAME_DUPLICATE),
                (type.Id, FlowValidationCodeEnum.STEP_RESULT_NOT_GIVEN),
            ]);
        }

        // A disabled End Execution ends nothing.
        [Fact]
        public void A_QA_tests_check_ends_it_only_with_an_enabled_end_execution()
        {
            FlowStep read = Reading("Read the total");
            FlowStep end = _tree.Add(FlowStepTypeEnum.END_EXECUTION, "Fail", _tree.Failure(read));
            Validate(isQaTest: true).Issues.ShouldBeEmpty();

            end.IsDisabled = true;
            Validate(isQaTest: true).Issues.Select(x => (x.FlowStepId, x.Code)).ShouldBe([(read.Id, FlowValidationCodeEnum.CHECK_CANNOT_FAIL)]);
        }

        // An automation's search may only decide which way it goes.
        [Fact]
        public void Only_a_QA_tests_checks_have_to_be_able_to_fail()
        {
            FlowStep read = Reading("Read the total");
            _tree.Add(FlowStepTypeEnum.WAIT, "Wait", _tree.Success(read));

            Validate(isQaTest: true).Issues.Select(x => x.Code).ShouldBe([FlowValidationCodeEnum.CHECK_CANNOT_FAIL]);
            Validate(isQaTest: false).Issues.ShouldBeEmpty();
        }

        // ================================================================
        // What this PC has
        // ================================================================

        // The three of them look through files, programs and monitors. A step whose type was changed
        // keeps what it was set to, and so does an area.
        [Fact]
        public void This_PC_is_asked_nothing_the_flow_does_not_need()
        {
            Reading("Read", "greek").IsDisabled = true;
            Launch("notes.exe").IsDisabled = true;
            Launch("notes.exe").FlowStepType = FlowStepTypeEnum.WAIT;
            Launch("notes.exe").ShellCommandMode = ShellCommandModeEnum.KILL_PROCESS;
            Launch("notes.exe").ShellCommandMode = ShellCommandModeEnum.CUSTOM;
            _areas.Add(new FlowArea { Id = 2, Name = "Primary", Type = FlowAreaTypeEnum.MONITOR });
            _areas.Add(new FlowArea { Id = 3, Name = "Notes", Type = FlowAreaTypeEnum.APPLICATION, MonitorDeviceName = "HDMI-1" });

            Validate();

            _ocr.LanguagesAskedCount.ShouldBe(0);
            _processes.LookedFor.ShouldBeEmpty();
            _screen.AskedCount.ShouldBe(0);
        }

        [Fact]
        public void A_text_search_is_told_whether_its_reader_is_on_this_PC()
        {
            FlowStep read = Reading("Read the total", "greek");
            _tree.Add(FlowStepTypeEnum.WAIT, "Wait", _tree.Success(read));

            On(Validate(), read).ShouldBe([Error(FlowValidationCodeEnum.OCR_READER_NOT_DOWNLOADED, "The Greek text reader is not downloaded on this machine. Download it in Settings, under Text recognition.")]);

            _ocr.Downloaded("greek");
            On(Validate(), read).ShouldBeEmpty();
        }

        // As it was typed or picked: with or without its folder, quotes or arguments.
        [Theory]
        [InlineData("notes.exe", "notes.exe")]
        [InlineData("notes.exe today.txt", "notes.exe")]
        [InlineData("\"C:\\Program Files\\Editor\\editor.exe\" --safe", "C:\\Program Files\\Editor\\editor.exe")]
        [InlineData("/usr/bin/editor --safe", "/usr/bin/editor")]
        public void A_launch_is_told_whether_its_program_is_on_this_PC(string commandLine, string program)
        {
            FlowStep launch = Launch(commandLine);
            _tree.Add(FlowStepTypeEnum.WAIT, "Wait", _tree.Success(launch));

            On(Validate(), launch).ShouldBeEmpty();
            _processes.LookedFor.ShouldBe([program]);

            _processes.MissingPrograms.Add(program);
            On(Validate(), launch).ShouldBe([Error(FlowValidationCodeEnum.LAUNCH_PROGRAM_NOT_FOUND, $"This launches {program}, which is not on this machine. Change the program and arguments.")]);
        }

        // The step's own command is left over from before an area was picked.
        [Fact]
        public void A_launch_of_an_area_is_told_about_the_areas_program()
        {
            Launch("notes.exe", WINDOW_ID);
            Validate();
            _processes.LookedFor.ShouldBe(["editor.exe"]);

            _processes.LookedFor.Clear();
            Launch("notes.exe", DELETED_ID);
            Validate();
            _processes.LookedFor.ShouldBe(["editor.exe", "notes.exe"]);
        }

        // A {{name}} is filled in as it executes, a link opens whatever this PC opens it with, and a
        // relative path is looked for in the folder the step starts it in.
        [Theory]
        [InlineData("")]
        [InlineData("steam://rungameid/1013320")]
        [InlineData("ms-settings:display")]
        [InlineData("{{editor}}")]
        [InlineData("/opt/{{folder}}/editor")]
        [InlineData("tools/editor.exe --safe")]
        [InlineData("./editor")]
        public void A_program_known_only_as_it_launches_is_not_looked_for(string commandLine)
        {
            Launch(commandLine);

            Validate();

            _processes.LookedFor.ShouldBeEmpty();
        }

        // On Linux a backslash is a letter of a program's name.
        [Fact]
        public void A_backslash_makes_a_relative_path_on_Windows_only()
        {
            Launch("tools\\editor.exe");

            Validate();

            List<string> expected = [];
            if (!OperatingSystem.IsWindows())
                expected.Add("tools\\editor.exe");

            _processes.LookedFor.ShouldBe(expected);
        }

        // An execution finds its monitor in any case.
        [Fact]
        public void A_step_is_told_whether_its_monitor_is_connected()
        {
            _areas.Add(new FlowArea { Id = 2, Name = "Right screen", Type = FlowAreaTypeEnum.MONITOR, MonitorDeviceName = "HDMI-1" });
            _screen.WithMonitor("DP-1", new Rectangle(0, 0, 1920, 1080), 96, isPrimary: true);
            FlowStep move = _tree.Add(FlowStepTypeEnum.WAIT, "Wait");
            move.FlowAreaId = 2;

            On(Validate(), move).ShouldBe([Error(FlowValidationCodeEnum.MONITOR_NOT_CONNECTED, "\"Right screen\" is on monitor \"HDMI-1\", which is not connected. Pick a connected monitor for it, or Primary.")]);

            _screen.WithMonitor("hdmi-1", new Rectangle(1920, 0, 1920, 1080), 96);
            On(Validate(), move).ShouldBeEmpty();
        }

        // Linux names its monitors only once desktop control is given.
        [Theory]
        [InlineData(PermissionStateEnum.NOT_GRANTED)]
        [InlineData(PermissionStateEnum.WAITING)]
        [InlineData(PermissionStateEnum.UNSUPPORTED)]
        public void Before_desktop_control_no_monitor_is_told_missing(PermissionStateEnum state)
        {
            _permissions.DesktopState = state;
            _screen.WithMonitor("DP-1", new Rectangle(0, 0, 1920, 1080), 96, isPrimary: true);
            _areas.Add(new FlowArea { Id = 2, Name = "Right screen", Type = FlowAreaTypeEnum.MONITOR, MonitorDeviceName = "HDMI-1" });
            _tree.Add(FlowStepTypeEnum.WAIT, "Wait").FlowAreaId = 2;

            Validate().Issues.ShouldBeEmpty();
            _screen.AskedCount.ShouldBe(0);
        }

        // ================================================================
        // The list
        // ================================================================

        [Fact]
        public void Only_an_error_is_an_error()
        {
            Reading("Read the total");

            FlowValidationResultDto fine = Validate(isQaTest: true);
            fine.Issues.Select(x => x.Severity).ShouldBe([ValidationSeverityEnum.WARNING, ValidationSeverityEnum.INFO]);
            fine.HasErrors.ShouldBeFalse();

            _tree.Add(FlowStepTypeEnum.LOOP, "Retry");
            Validate(isQaTest: true).HasErrors.ShouldBeTrue();
        }

        // The steps come from the database in any order, and each rule goes through all of them
        // before the next one does.
        [Fact]
        public void Issues_are_listed_as_the_tree_shows_their_steps()
        {
            _areas.Add(new FlowArea { Id = 2, Name = "Editor" });
            FlowStep last = _tree.Add(FlowStepTypeEnum.LOOP, "Last");
            FlowStep first = _tree.Add(FlowStepTypeEnum.LOOP, "First");
            FlowStep innerLast = _tree.Add(FlowStepTypeEnum.LOOP, "Inner last", first);
            FlowStep innerFirst = _tree.Add(FlowStepTypeEnum.LOOP, "Inner first", first);
            _tree.Add(FlowStepTypeEnum.BREAK, "Deepest", innerFirst);
            (first.OrderNumber, last.OrderNumber, innerFirst.OrderNumber, innerLast.OrderNumber) = (0, 1, 0, 1);

            Validate().Issues.Select(x => x.FlowStepName).ShouldBe(["Editor", "First", "Inner first", "Deepest", "Inner last", "Last"]);
        }

        [Fact]
        public void An_issue_names_the_steps_above_it_from_the_top_down()
        {
            _areas.Add(new FlowArea { Id = 2, Name = "Editor" });
            FlowStep read = Reading("Read the total");
            FlowStep success = _tree.Success(read);
            FlowStep outer = _tree.Add(FlowStepTypeEnum.LOOP, "Retry", success);
            FlowStep inner = _tree.Add(FlowStepTypeEnum.LOOP, "Retry again", outer);

            List<FlowValidationIssueDto> issues = Validate().Issues;

            issues.Select(x => x.FlowStepId).ShouldBe([null, outer.Id, inner.Id]);
            issues[0].Path.ShouldBeEmpty();
            issues[0].ParentFlowStepIds.ShouldBeEmpty();
            issues[1].Path.ShouldBe(["Read the total", "Success"]);
            issues[1].ParentFlowStepIds.ShouldBe([read.Id, success.Id]);
            issues[2].Path.ShouldBe(["Read the total", "Success", "Retry"]);
            issues[2].ParentFlowStepIds.ShouldBe([read.Id, success.Id, outer.Id]);
        }

        // The tree shows neither, so they are at the end. Going up in a circle ends after as many
        // steps as there are.
        [Fact]
        public void Steps_whose_parents_are_gone_or_circle_back_are_listed_last()
        {
            FlowStep orphan = _tree.Add(FlowStepTypeEnum.LOOP, "Orphan");
            orphan.ParentFlowStepId = DELETED_ID;
            FlowStep first = _tree.Add(FlowStepTypeEnum.LOOP, "First");
            FlowStep second = _tree.Add(FlowStepTypeEnum.LOOP, "Second", first);
            first.ParentFlowStepId = second.Id;
            FlowStep top = _tree.Add(FlowStepTypeEnum.LOOP, "Top");

            List<FlowValidationIssueDto> issues = Validate().Issues;

            issues.Select(x => x.FlowStepId).ShouldBe([top.Id, orphan.Id, first.Id, second.Id]);
            issues.Select(x => x.Path.Count).ShouldBe([0, 0, _tree.Steps.Count, _tree.Steps.Count]);
        }

        // .NET cannot catch a stack overflow, so the backend would close instead. On a small stack a
        // walk that calls itself for each level ends long before the bottom.
        [Fact]
        public void A_step_ten_thousand_deep_is_placed_under_all_of_them()
        {
            const int DEPTH = 10_000;
            const int STACK_SIZE = 256 * 1024;

            FlowStep? parent = null;
            for (int level = 1; level <= DEPTH; level++)
            {
                parent = _tree.Add(FlowStepTypeEnum.LOOP, "Loop " + level, parent);
                parent.LoopCount = 1;
            }

            _tree.Add(FlowStepTypeEnum.LOOP, "Deepest", parent);

            FlowValidationResultDto result = new FlowValidationResultDto();
            Thread thread = new Thread(() => result = Validate(isQaTest: true), STACK_SIZE);
            thread.Start();
            thread.Join();

            FlowValidationIssueDto issue = result.Issues.ShouldHaveSingleItem();
            issue.ParentFlowStepIds.SequenceEqual(Enumerable.Range(1, DEPTH)).ShouldBeTrue("each loop above it, from the top down");
        }

        // ================================================================
        // Saved flows
        // ================================================================

        // With a use for everything loaded: what an area is and is in, what starts it, where a point is
        // measured from, how many templates a search has, an input's value and a bot's webhook.
        private static int SaveSoundFlow(TestDatabase database, string name)
        {
            FlowArea window = new FlowArea { Name = "Editor", Type = FlowAreaTypeEnum.APPLICATION, LaunchCommand = "editor.exe" };
            FlowArea header = new FlowArea { Name = "Header", Type = FlowAreaTypeEnum.CUSTOM, ParentFlowArea = window };
            FlowPoint corner = new FlowPoint { Name = "Corner", FlowArea = window };
            FlowTemplate picture = new FlowTemplate { Name = "save.png", TemplateImage = [1] };
            Flow flow = new Flow
            {
                Name = name,
                IsQaTest = true,
                FlowAreas = [window, header],
                FlowPoints = [corner],
                FlowInputs = [new FlowInput { Name = "email", DefaultValue = "ops@example.com" }, new FlowInput { Name = "password", IsSecret = true, SecretValue = "hunter2" }],
                FlowTemplates = [picture],
            };

            FlowStep launch = new FlowStep { Name = "Launch", FlowStepType = FlowStepTypeEnum.SYSTEM_COMMAND, ShellCommandMode = ShellCommandModeEnum.LAUNCH_APP, FlowArea = window };
            FlowStep launched = new FlowStep { Name = "Success", FlowStepType = FlowStepTypeEnum.SUCCESS, ParentFlowStep = launch };
            FlowStep search = new FlowStep { Name = "Find Save", FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, FlowArea = header, ParentFlowStep = launched, FlowStepTemplates = [new FlowStepTemplate { FlowTemplate = picture }] };
            FlowStep missed = new FlowStep { Name = "Failure", FlowStepType = FlowStepTypeEnum.FAILURE, ParentFlowStep = search };
            FlowStep end = new FlowStep { Name = "Fail", FlowStepType = FlowStepTypeEnum.END_EXECUTION, ParentFlowStep = missed };
            FlowStep notify = new FlowStep { Name = "Tell", FlowStepType = FlowStepTypeEnum.NOTIFY, DiscordBot = new DiscordBot { Name = "Alerts", WebhookUrl = FakeDiscord.WEBHOOK } };
            FlowStep move = new FlowStep { Name = "Move", FlowStepType = FlowStepTypeEnum.CURSOR_RELOCATE, FlowPoint = corner };
            FlowStep type = new FlowStep { Name = "Type", FlowStepType = FlowStepTypeEnum.KEYBOARD_INPUT, KeyboardInputText = "{{email}} {{password}}" };

            return database.SaveFlow(flow, launch, launched, search, missed, end, notify, move, type);
        }

        // The same names, and each of those things missing.
        private static int SaveBrokenFlow(TestDatabase database, string name)
        {
            FlowArea monitor = new FlowArea { Name = "Right screen", Type = FlowAreaTypeEnum.MONITOR, MonitorDeviceName = "HDMI-1" };
            FlowArea header = new FlowArea { Name = "Header", Type = FlowAreaTypeEnum.CUSTOM };
            FlowPoint corner = new FlowPoint { Name = "header" };
            Flow flow = new Flow
            {
                Name = name,
                IsQaTest = true,
                FlowAreas = [monitor, header],
                FlowPoints = [corner],
                FlowInputs = [new FlowInput { Name = "right screen" }, new FlowInput { Name = "password", IsSecret = true }],
            };

            FlowStep focus = new FlowStep { Name = "Focus", FlowStepType = FlowStepTypeEnum.WINDOW_FOCUS, FlowArea = monitor };
            FlowStep search = new FlowStep { Name = "Find Save", FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, FlowArea = header };
            FlowStep notify = new FlowStep { Name = "Tell", FlowStepType = FlowStepTypeEnum.NOTIFY, DiscordBot = new DiscordBot { Name = "Spares", WebhookUrl = " " } };
            FlowStep move = new FlowStep { Name = "Move", FlowStepType = FlowStepTypeEnum.CURSOR_RELOCATE, FlowPoint = corner };
            FlowStep type = new FlowStep { Name = "Type", FlowStepType = FlowStepTypeEnum.KEYBOARD_INPUT, KeyboardInputText = "{{right screen}} {{password}}" };

            return database.SaveFlow(flow, focus, search, notify, move, type);
        }

        [Fact]
        public async Task A_saved_flow_with_all_it_needs_has_nothing_wrong()
        {
            using TestDatabase database = new TestDatabase();
            int flowId = SaveSoundFlow(database, "Save a page");

            using AppDbContext db = database.CreateDbContext();
            FlowValidationResultDto result = await _validation.ValidateAsync(db, flowId, Ct);

            result.Issues.Select(x => x.Message).ShouldBeEmpty();
            result.HasErrors.ShouldBeFalse();
        }

        [Fact]
        public async Task A_saved_flow_is_told_of_all_it_lacks()
        {
            _screen.WithMonitor("DP-1", new Rectangle(0, 0, 1920, 1080), 96, isPrimary: true);
            using TestDatabase database = new TestDatabase();
            int flowId = SaveBrokenFlow(database, "Save a page");

            using AppDbContext db = database.CreateDbContext();
            FlowValidationResultDto result = await _validation.ValidateAsync(db, flowId, Ct);

            result.HasErrors.ShouldBeTrue();
            result.Issues.Where(x => x.FlowStepId == null).Select(x => (x.FlowStepName, x.Code)).ShouldBe(
            [
                ("Right screen", FlowValidationCodeEnum.NAME_DUPLICATE),
                ("Header", FlowValidationCodeEnum.NAME_DUPLICATE),
                ("right screen", FlowValidationCodeEnum.INPUT_VALUE_MISSING),
                ("password", FlowValidationCodeEnum.INPUT_VALUE_MISSING),
            ], ignoreOrder: true);
            result.Issues.Where(x => x.FlowStepId != null).Select(x => (x.FlowStepName, x.Code)).ShouldBe(
            [
                ("Focus", FlowValidationCodeEnum.AREA_NOT_A_WINDOW),
                ("Focus", FlowValidationCodeEnum.BRANCHES_EMPTY),
                ("Focus", FlowValidationCodeEnum.MONITOR_NOT_CONNECTED),
                ("Find Save", FlowValidationCodeEnum.NO_TEMPLATES),
                ("Find Save", FlowValidationCodeEnum.BRANCHES_EMPTY),
                ("Find Save", FlowValidationCodeEnum.SCREEN_COORDINATES),
                ("Find Save", FlowValidationCodeEnum.CHECK_CANNOT_FAIL),
                ("Tell", FlowValidationCodeEnum.DISCORD_BOT_NO_WEBHOOK),
                ("Move", FlowValidationCodeEnum.SCREEN_COORDINATES),
            ]);
            result.Issues.Single(x => x.FlowStepName == "Tell").Message.ShouldStartWith("\"Spares\" has no webhook yet");
            result.Issues.Single(x => x.FlowStepName == "password").Message.ShouldStartWith("This secret has no value yet");
        }

        // The flow list badges from a batch and Start asks for one, so the two have to agree. Each
        // flow's names, templates and steps are its own.
        [Fact]
        public async Task A_batch_gives_each_flow_the_answer_it_gets_alone()
        {
            _screen.WithMonitor("DP-1", new Rectangle(0, 0, 1920, 1080), 96, isPrimary: true);
            using TestDatabase database = new TestDatabase();
            int sound = SaveSoundFlow(database, "Sound");
            int broken = SaveBrokenFlow(database, "Broken");
            int again = SaveSoundFlow(database, "Sound again");
            int empty = database.SaveFlow(new Flow { Name = "Empty" });
            int missing = empty + 1000;

            using AppDbContext db = database.CreateDbContext();
            IReadOnlyDictionary<int, FlowValidationResultDto> batch = await _validation.ValidateAsync(db, [sound, broken, again, empty, missing], Ct);

            batch.Keys.ShouldBe([sound, broken, again, empty, missing], ignoreOrder: true);
            foreach (int flowId in batch.Keys)
                batch[flowId].ShouldBeEquivalentTo(await _validation.ValidateAsync(db, flowId, Ct));

            batch[sound].Issues.ShouldBeEmpty();
            batch[again].Issues.ShouldBeEmpty();
            batch[broken].HasErrors.ShouldBeTrue();
            batch[empty].Issues.Select(x => x.Code).ShouldBe([FlowValidationCodeEnum.FLOW_HAS_NO_STEPS]);
            batch[missing].Issues.Select(x => x.Code).ShouldBe([FlowValidationCodeEnum.FLOW_HAS_NO_STEPS]);
        }

        [Fact]
        public async Task A_batch_of_none_is_none()
        {
            using TestDatabase database = new TestDatabase();
            using AppDbContext db = database.CreateDbContext();

            (await _validation.ValidateAsync(db, [], Ct)).ShouldBeEmpty();
        }

        [Fact]
        public async Task A_saved_automations_checks_need_not_fail_it()
        {
            using TestDatabase database = new TestDatabase();
            FlowArea window = new FlowArea { Name = "Editor", Type = FlowAreaTypeEnum.APPLICATION };
            FlowStep read = new FlowStep { Name = "Read", FlowStepType = FlowStepTypeEnum.SEARCH_TEXT, ConditionType = ConditionTypeEnum.IS_NOT_EMPTY, FlowArea = window };
            FlowStep success = new FlowStep { Name = "Success", FlowStepType = FlowStepTypeEnum.SUCCESS, ParentFlowStep = read };
            int flowId = database.SaveFlow(new Flow { Name = "Read a page", FlowAreas = [window] }, read, success, new FlowStep { Name = "Wait", FlowStepType = FlowStepTypeEnum.WAIT, ParentFlowStep = success });

            using AppDbContext db = database.CreateDbContext();

            (await _validation.ValidateAsync(db, flowId, Ct)).Issues.ShouldBeEmpty();
        }

        [Fact]
        public async Task A_caller_that_gives_up_gets_no_answer()
        {
            using TestDatabase database = new TestDatabase();
            int flowId = SaveSoundFlow(database, "Save a page");
            using CancellationTokenSource givenUp = new CancellationTokenSource();
            await givenUp.CancelAsync();

            using AppDbContext db = database.CreateDbContext();

            await Should.ThrowAsync<OperationCanceledException>(() => _validation.ValidateAsync(db, flowId, givenUp.Token));
            await Should.ThrowAsync<OperationCanceledException>(() => _validation.ValidateAsync(db, [flowId], givenUp.Token));
        }
    }
}
