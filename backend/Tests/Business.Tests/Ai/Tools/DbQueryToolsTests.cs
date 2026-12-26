using System.Text.Json;
using Business.Ai.Tools;
using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using Tests.Shared;

namespace Business.Tests.Ai.Tools
{
    /// <summary>
    /// What the model reads of the database: what the pages show and no more, so nothing deleted,
    /// no key, no webhook, and what was typed only when it may see the screen.
    /// </summary>
    public sealed class DbQueryToolsTests : IDisposable
    {
        private const string HIDDEN = "(hidden)";

        private readonly TestDatabase _database = new TestDatabase();
        private readonly DbQueryTools _tools;
        private readonly DbQueryTools _withoutTheScreen;

        public DbQueryToolsTests()
        {
            _tools = new DbQueryTools(_database, canSendScreenData: true);
            _withoutTheScreen = new DbQueryTools(_database, canSendScreenData: false);
        }

        public void Dispose()
        {
            _database.Dispose();
        }

        private static FlowStep Step(FlowStepTypeEnum type, string name, FlowStep? parent = null)
        {
            return new FlowStep { FlowStepType = type, Name = name, ParentFlowStep = parent };
        }

        // ================================================================
        // Flows
        // ================================================================

        [Fact]
        public async Task Every_flow_is_listed_by_name_with_how_much_is_in_it()
        {
            Flow login = new Flow { Name = "Login", Description = "Signs in.", FlowAreas = [new FlowArea { Name = "Page" }], FlowPoints = [new FlowPoint { Name = "Corner" }, new FlowPoint { Name = "Middle" }] };
            FlowStep find = Step(FlowStepTypeEnum.SEARCH_IMAGE, "Find");
            FlowStep found = Step(FlowStepTypeEnum.SUCCESS, "Success", find);
            _database.SaveFlow(login, find, found, Step(FlowStepTypeEnum.FAILURE, "Failure", find), Step(FlowStepTypeEnum.CURSOR_CLICK, "Click", found));
            _database.SaveFlow(new Flow { Name = "Close the banner", IsSubFlow = true });
            _database.SaveFlow(new Flow { Name = "Deleted", IsHidden = true });

            IReadOnlyList<DbQueryTools.FlowSummary> flows = (await _tools.SearchFlows("")).Rows;

            flows.Select(x => (x.Name, x.Description, x.IsSubFlow)).ShouldBe([("Close the banner", "", true), ("Login", "Signs in.", false)]);
            (flows[1].Id, flows[1].StepCount, flows[1].AreaCount, flows[1].PointCount).ShouldBe((login.Id, 2, 1, 2));
        }

        [Theory]
        [InlineData("price", "Oil price")]
        [InlineData("OIL", "Oil price")]
        [InlineData("signs", "Login")]
        [InlineData("chrome.exe", "Login")]
        [InlineData("oi", "Oil price")]
        [InlineData("\"oil\", login", "Login,Oil price")]
        [InlineData("google chrome", "Login")]
        [InlineData("firefox", "")]
        [InlineData("one two three four oil", "")]
        [InlineData(" ", "Login,Oil price")]
        [InlineData("x", "Login,Oil price")]
        public async Task Flows_are_found_by_any_word_of_the_name_or_the_description(string text, string found)
        {
            _database.SaveFlow(new Flow { Name = "Login", Description = "Signs in with Chrome." });
            _database.SaveFlow(new Flow { Name = "Oil price" });

            string.Join(',', (await _tools.SearchFlows(text)).Rows.Select(x => x.Name)).ShouldBe(found);
        }

        [Fact]
        public async Task A_flow_s_areas_say_what_they_are_inside_and_what_they_scale_with()
        {
            FlowArea game = new FlowArea { Name = "Game", Type = FlowAreaTypeEnum.APPLICATION, ProcessName = "Firestone.exe", TitlePattern = "Firestone", ScalesWith = ScalesWithEnum.AREA, AuthoredDpi = 144 };
            FlowArea map = new FlowArea { Name = "Map", Type = FlowAreaTypeEnum.CUSTOM, ParentFlowArea = game, Width = 200, Height = 100 };
            FlowArea screen = new FlowArea { Name = "Screen", Type = FlowAreaTypeEnum.MONITOR };
            FlowArea second = new FlowArea { Name = "Second screen", Type = FlowAreaTypeEnum.MONITOR, MonitorDeviceName = "DISPLAY2", ScalesWith = ScalesWithEnum.DPI };
            int flowId = _database.SaveFlow(new Flow { Name = "Claim", FlowAreas = [second, screen, map, game] });

            DbQueryTools.FlowDetail flow = (await _tools.GetFlow(flowId)).ShouldNotBeNull();

            flow.Areas.Select(x => (x.Name, x.Type, x.ParentName, x.ScalesWith, x.Monitor)).ShouldBe(
            [
                ("Game", "APPLICATION", null, "AREA 16:9", ""),
                ("Map", "CUSTOM", "Game", "AREA 16:9 (from Game)", ""),
                ("Screen", "MONITOR", null, "DPI (default)", "primary"),
                ("Second screen", "MONITOR", null, "DPI", "DISPLAY2"),
            ]);
            (flow.Areas[0].Id, flow.Areas[0].ProcessName, flow.Areas[0].TitlePattern, flow.Areas[0].AuthoredDpi).ShouldBe((game.Id, "Firestone.exe", "Firestone", 144));
            (flow.Areas[1].Width, flow.Areas[1].Height).ShouldBe((200, 100));
        }

        [Fact]
        public async Task A_flow_s_points_say_what_they_are_measured_from()
        {
            FlowArea game = new FlowArea { Name = "Game" };
            FlowPoint claim = new FlowPoint { Name = "Claim", FlowArea = game, OffsetMode = AreaSizingModeEnum.RATIO, RatioX = 0.5f, RatioY = 0.25f };
            FlowPoint corner = new FlowPoint { Name = "Corner", LocationX = 10, LocationY = 20, AuthoredDpi = 96 };
            FlowStep loop = Step(FlowStepTypeEnum.LOOP, "Loop");
            int flowId = _database.SaveFlow(new Flow { Name = "Claim", Description = "Every hour.", IsSubFlow = true, FlowAreas = [game], FlowPoints = [corner, claim] }, loop, Step(FlowStepTypeEnum.WAIT, "Wait", loop));

            DbQueryTools.FlowDetail flow = (await _tools.GetFlow(flowId)).ShouldNotBeNull();

            flow.Points.ShouldBe(
            [
                new DbQueryTools.PointSummary(claim.Id, "Claim", "Game", "RATIO", 0, 0, 0.5f, 0.25f, 0),
                new DbQueryTools.PointSummary(corner.Id, "Corner", null, "ABSOLUTE_PX", 10, 20, 0, 0, 96),
            ]);
            (flow.Id, flow.Name, flow.Description, flow.IsSubFlow, flow.StepCount).ShouldBe((flowId, "Claim", "Every hour.", true, 2));
        }

        // ================================================================
        // Steps
        // ================================================================

        [Fact]
        public async Task A_flow_s_steps_are_listed_without_the_branches_they_stand_in()
        {
            FlowArea page = new FlowArea { Name = "Page" };
            Flow other = new Flow { Name = "Other" };
            int otherId = _database.SaveFlow(other, Step(FlowStepTypeEnum.WAIT, "Not this one"));

            FlowStep find = Step(FlowStepTypeEnum.SEARCH_IMAGE, "Find");
            find.FlowArea = page;
            FlowStep found = Step(FlowStepTypeEnum.SUCCESS, "Success", find);
            FlowStep call = Step(FlowStepTypeEnum.SUB_FLOW, "Call", found);
            call.SubFlowId = otherId;
            FlowStep command = Step(FlowStepTypeEnum.SYSTEM_COMMAND, "Open");
            command.ShellCommandValue = "explorer";
            FlowStep program = Step(FlowStepTypeEnum.SYSTEM_COMMAND, "Start");
            program.ShellArguments = "--fast";
            FlowStep check = Step(FlowStepTypeEnum.CHECK_VALUE, "Check");
            check.ConditionText = "Welcome";
            int flowId = _database.SaveFlow(new Flow { Name = "Login", FlowAreas = [page] }, find, found, Step(FlowStepTypeEnum.FAILURE, "Failure", find), call, command, program, check);

            IReadOnlyList<DbQueryTools.FlowStepSummary> steps = (await _tools.GetFlowSteps(flowId, "")).Rows;

            steps.Select(x => x.Step).ShouldBe(
            [
                new DbQueryTools.StepSummary(find.Id, flowId, "Find", "SEARCH_IMAGE", "Page", "", "", "", null, page.Id, null),
                new DbQueryTools.StepSummary(call.Id, flowId, "Call", "SUB_FLOW", null, "", "", "", otherId, null, null),
                new DbQueryTools.StepSummary(command.Id, flowId, "Open", "SYSTEM_COMMAND", null, "", "explorer", "", null, null, null),
                new DbQueryTools.StepSummary(program.Id, flowId, "Start", "SYSTEM_COMMAND", null, "", "--fast", "", null, null, null),
                new DbQueryTools.StepSummary(check.Id, flowId, "Check", "CHECK_VALUE", null, "", "", "Welcome", null, null, null),
            ]);
            (await _tools.GetFlowSteps(flowId, "SYSTEM_COMMAND")).Rows.Select(x => x.Step.Name).ShouldBe(["Open", "Start"]);
            (await _tools.GetFlowSteps(flowId, "SOMETHING_ELSE")).Rows.ShouldBeEmpty();
        }

        // A click in a Failure branch is not a click the flow always does.
        [Fact]
        public async Task Each_step_comes_where_the_editor_shows_it_and_says_how_deep_it_stands()
        {
            FlowStep find = Step(FlowStepTypeEnum.SEARCH_IMAGE, "Find the button");
            FlowStep found = Step(FlowStepTypeEnum.SUCCESS, "Success", find);
            FlowStep missed = Step(FlowStepTypeEnum.FAILURE, "Failure", find);
            FlowStep check = Step(FlowStepTypeEnum.CHECK_VALUE, "Check the price", found);
            FlowStep cheap = Step(FlowStepTypeEnum.SUCCESS, "Success", check);
            FlowStep loop = Step(FlowStepTypeEnum.LOOP, "Try again");
            int flowId = _database.SaveFlow(
                new Flow { Name = "Buy" },
                loop, find, found, missed, check, cheap,
                Step(FlowStepTypeEnum.WAIT, "Wait", loop),
                Step(FlowStepTypeEnum.CURSOR_CLICK, "Click buy", cheap),
                Step(FlowStepTypeEnum.WAIT, "Wait for the next price", found),
                Step(FlowStepTypeEnum.CURSOR_CLICK, "Close the banner", missed),
                Step(FlowStepTypeEnum.WAIT, "Wait at the end"));

            (await _tools.GetFlowSteps(flowId, "")).Rows.Select(x => (x.Depth, x.Branch, x.Step.Name)).ShouldBe(
            [
                (0, null, "Try again"),
                (1, null, "Wait"),
                (0, null, "Find the button"),
                (1, "SUCCESS", "Check the price"),
                (2, "SUCCESS", "Click buy"),
                (1, "SUCCESS", "Wait for the next price"),
                (1, "FAILURE", "Close the banner"),
                (0, null, "Wait at the end"),
            ]);
            (await _tools.GetFlowSteps(flowId, "CURSOR_CLICK")).Rows.Select(x => (x.Depth, x.Branch, x.Step.Name)).ShouldBe([(2, "SUCCESS", "Click buy"), (1, "FAILURE", "Close the banner")]);
        }

        [Fact]
        public async Task Steps_are_found_across_flows_by_any_text_they_hold()
        {
            FlowArea window = new FlowArea { Name = "Browser", ProcessName = "chrome.exe", TitlePattern = "Swag Labs" };
            FlowStep find = Step(FlowStepTypeEnum.SEARCH_IMAGE, "Find the field");
            find.FlowArea = window;
            FlowStep type = Step(FlowStepTypeEnum.KEYBOARD_INPUT, "Type");
            type.KeyboardInputText = "standard_user";
            _database.SaveFlow(new Flow { Name = "Login", FlowAreas = [window] }, find, type);

            FlowStep command = Step(FlowStepTypeEnum.SYSTEM_COMMAND, "Open");
            command.ShellCommandValue = "explorer";
            FlowStep program = Step(FlowStepTypeEnum.SYSTEM_COMMAND, "Start");
            program.ShellArguments = "--fast";
            FlowStep check = Step(FlowStepTypeEnum.CHECK_VALUE, "Check");
            check.ConditionText = "Welcome";
            _database.SaveFlow(new Flow { Name = "Files" }, command, program, check);

            (await NamesOfAsync("field")).ShouldBe(["Find the field"]);
            (await NamesOfAsync("browser")).ShouldBe(["Find the field"]);
            (await NamesOfAsync("Google Chrome")).ShouldBe(["Find the field"]);
            (await NamesOfAsync(".exe")).ShouldBe(["Find the field"]);
            (await NamesOfAsync("swag")).ShouldBe(["Find the field"]);
            (await NamesOfAsync("standard_user")).ShouldBe(["Type"]);
            (await NamesOfAsync("explorer.exe")).ShouldBe(["Open"]);
            (await NamesOfAsync("fast welcome")).ShouldBe(["Start", "Check"], ignoreOrder: true);
            (await NamesOfAsync("fast welcome", "CHECK_VALUE")).ShouldBe(["Check"]);
            (await NamesOfAsync("firefox")).ShouldBeEmpty();
        }

        private async Task<List<string>> NamesOfAsync(string text, string type = "")
        {
            return (await _tools.SearchSteps(text, type)).Rows.Select(x => x.Name).ToList();
        }

        // "What do my flows type?" has a type of step and no text.
        [Theory]
        [InlineData("")]
        [InlineData(" ")]
        [InlineData("x")]
        public async Task With_nothing_to_search_for_every_step_of_the_type_is_listed(string text)
        {
            FlowStep loop = Step(FlowStepTypeEnum.LOOP, "Loop");
            _database.SaveFlow(new Flow { Name = "Login" }, Step(FlowStepTypeEnum.WAIT, "Wait"), Step(FlowStepTypeEnum.KEYBOARD_INPUT, "Type the name"));
            _database.SaveFlow(new Flow { Name = "Oil price" }, loop, Step(FlowStepTypeEnum.KEYBOARD_INPUT, "Type the price", loop));

            (await NamesOfAsync(text, "KEYBOARD_INPUT")).ShouldBe(["Type the name", "Type the price"]);
            (await NamesOfAsync(text)).ShouldBe(["Wait", "Type the name", "Loop", "Type the price"]);
        }

        [Fact]
        public async Task A_deleted_flow_s_steps_are_not_found()
        {
            _database.SaveFlow(new Flow { Name = "Login", IsHidden = true }, Step(FlowStepTypeEnum.KEYBOARD_INPUT, "Type the name"));

            (await NamesOfAsync("name")).ShouldBeEmpty();
            (await NamesOfAsync("", "KEYBOARD_INPUT")).ShouldBeEmpty();
        }

        // Each kind of step uses a few of the fifty columns, and only those are worth reading.
        [Fact]
        public async Task A_step_is_read_with_the_settings_its_type_uses()
        {
            FlowArea page = new FlowArea { Name = "Page" };
            Flow flow = new Flow { Name = "Login", FlowAreas = [page] };
            FlowStep find = Step(FlowStepTypeEnum.SEARCH_IMAGE, "Find");
            find.FlowArea = page;
            find.SearchMode = SearchModeEnum.WAIT_UNTIL_FOUND;
            find.TimeoutMilliseconds = 5000;
            find.FlowStepTemplates =
            [
                new FlowStepTemplate { OrderNumber = 1, FlowTemplate = new FlowTemplate { Name = "second", Flow = flow } },
                new FlowStepTemplate { OrderNumber = 0, Accuracy = 0.9f, FlowTemplate = new FlowTemplate { Name = "first", Flow = flow, ClickOffsetX = 1, ClickOffsetY = 2, AuthoredFlowAreaWidth = 1920, AuthoredFlowAreaHeight = 1080, AuthoredDpi = 144 } },
            ];
            _database.SaveFlow(flow, find);

            DbQueryTools.StepDetail step = (await _tools.GetFlowStepDetail(find.Id)).ShouldNotBeNull();

            (step.Id, step.FlowId, step.Name, step.Type).ShouldBe((find.Id, flow.Id, "Find", "SEARCH_IMAGE"));
            step.Settings.Keys.ShouldBe(["FlowAreaId", "FlowStepReferenceId", "SearchMode", "TemplateMatchMode", "MaxMatches", "PollIntervalMilliseconds", "TimeoutMilliseconds"]);
            (step.Settings["SearchMode"], step.Settings["TimeoutMilliseconds"], step.Settings["FlowStepReferenceId"]).ShouldBe(("WAIT_UNTIL_FOUND", 5000, null));
            step.Area.ShouldNotBeNull().Name.ShouldBe("Page");
            step.Templates.Select(x => x.Name).ShouldBe(["first", "second"]);
            step.Templates[0].ShouldBe(new DbQueryTools.TemplateSummary(find.FlowStepTemplates.Last().Id, "first", 0.9f, 1, 2, 1920, 1080, 144));
        }

        [Fact]
        public async Task A_step_with_no_area_or_template_says_so_and_a_disabled_one_that_it_is()
        {
            FlowStep wait = Step(FlowStepTypeEnum.WAIT, "Wait");
            wait.IsDisabled = true;
            _database.SaveFlow(new Flow { Name = "Login" }, wait);

            DbQueryTools.StepDetail step = (await _tools.GetFlowStepDetail(wait.Id)).ShouldNotBeNull();

            step.Settings.ShouldBe(new Dictionary<string, object?> { ["WaitForMilliseconds"] = 0, ["WaitForMillisecondsMax"] = 0, ["IsDisabled"] = true });
            step.Area.ShouldBeNull();
            step.Templates.ShouldBeEmpty();
        }

        [Fact]
        public async Task A_flow_s_steps_are_counted_by_type_however_deep_they_are()
        {
            FlowStep loop = Step(FlowStepTypeEnum.LOOP, "Loop");
            int flowId = _database.SaveFlow(new Flow { Name = "Login" }, loop, Step(FlowStepTypeEnum.WAIT, "One", loop), Step(FlowStepTypeEnum.WAIT, "Two"), Step(FlowStepTypeEnum.SUCCESS, "Success", loop));

            (await _tools.CountStepsByType(flowId)).ShouldBe([new DbQueryTools.StepTypeCount("LOOP", 1), new DbQueryTools.StepTypeCount("WAIT", 2)], ignoreOrder: true);
        }

        [Fact]
        public async Task What_a_flow_checks_is_said_with_what_a_failure_does()
        {
            FlowStep stage = Step(FlowStepTypeEnum.STAGE_MARKER, "Sign in");
            FlowStep welcome = Step(FlowStepTypeEnum.SEARCH_TEXT, "Find the welcome");
            welcome.CodeComment = "The page greets who signed in.";
            FlowStep failure = Step(FlowStepTypeEnum.FAILURE, "Failure", welcome);
            FlowStep end = Step(FlowStepTypeEnum.END_EXECUTION, "End", failure);
            end.Message = "Nobody was greeted.";

            FlowStep banner = Step(FlowStepTypeEnum.SEARCH_IMAGE, "Find the banner");
            FlowStep bannerFailure = Step(FlowStepTypeEnum.FAILURE, "Failure", banner);
            FlowStep offEnd = Step(FlowStepTypeEnum.END_EXECUTION, "End", bannerFailure);
            offEnd.IsDisabled = true;
            FlowStep found = Step(FlowStepTypeEnum.SUCCESS, "Success", banner);
            FlowStep closing = Step(FlowStepTypeEnum.SEARCH_IMAGE, "Find its close button", found);
            FlowStep total = Step(FlowStepTypeEnum.SEARCH_TEXT, "Find the total");

            FlowStep off = Step(FlowStepTypeEnum.SEARCH_IMAGE, "Switched off");
            off.IsDisabled = true;
            int flowId = _database.SaveFlow(new Flow { Name = "Login" }, stage, welcome, failure, end, banner, total, bannerFailure, offEnd, found, closing, off);

            (await _tools.GetFlowChecks(flowId)).Rows.ShouldBe(
            [
                new DbQueryTools.FlowCheckSummary(welcome.Id, "Find the welcome", "The page greets who signed in.", "SEARCH_TEXT", "Sign in", true, "Nobody was greeted."),
                new DbQueryTools.FlowCheckSummary(banner.Id, "Find the banner", "", "SEARCH_IMAGE", "Sign in", false, null),
                new DbQueryTools.FlowCheckSummary(closing.Id, "Find its close button", "", "SEARCH_IMAGE", "Sign in", false, null),
                new DbQueryTools.FlowCheckSummary(total.Id, "Find the total", "", "SEARCH_TEXT", "Sign in", false, null),
            ]);
        }

        // ================================================================
        // Executions
        // ================================================================

        [Fact]
        public async Task Executions_are_listed_newest_first_and_a_deleted_one_is_not()
        {
            int login = _database.SaveFlow(new Flow { Name = "Login" });
            int price = _database.SaveFlow(new Flow { Name = "Oil price" });
            int first = _database.SaveExecution(new Execution { FlowId = login, Status = ExecutionStatusEnum.COMPLETED, StepCount = 12 });
            _database.SaveExecution(new Execution { FlowId = login, Status = ExecutionStatusEnum.FAILED, IsDeleted = true });
            int last = _database.SaveExecution(new Execution { FlowId = price, Status = ExecutionStatusEnum.ERRORED, ErrorMessage = "No tab was found." });

            IReadOnlyList<DbQueryTools.ExecutionSummary> executions = (await _tools.GetExecutions(0)).Rows;

            executions.Select(x => (x.Id, x.FlowId, x.FlowName, x.Status, x.StepCount, x.ErrorMessage)).ShouldBe(
            [
                (last, price, "Oil price", "ERRORED", 0, "No tab was found."),
                (first, login, "Login", "COMPLETED", 12, ""),
            ]);
            (await _tools.GetExecutions(login)).Rows.ShouldHaveSingleItem().Id.ShouldBe(first);
        }

        [Fact]
        public async Task An_execution_s_steps_say_which_failure_ended_it_and_which_was_caught()
        {
            Flow flow = new Flow { Name = "Login" };
            FlowStep banner = Step(FlowStepTypeEnum.SEARCH_IMAGE, "Find the banner");
            FlowStepTemplate template = new FlowStepTemplate { Accuracy = 0.9f, FlowTemplate = new FlowTemplate { Name = "banner", Flow = flow } };
            banner.FlowStepTemplates = [template];
            FlowStep command = Step(FlowStepTypeEnum.SYSTEM_COMMAND, "Open");
            FlowStep check = Step(FlowStepTypeEnum.CHECK_VALUE, "Check the price");
            _database.SaveFlow(flow, banner, command, check);

            // Another one ended where this one went on.
            _database.SaveExecution(new Execution { FlowId = flow.Id, Status = ExecutionStatusEnum.FAILED, ErrorFlowStepId = banner.Id });

            int executionId = _database.SaveExecution(
                new Execution { FlowId = flow.Id, Status = ExecutionStatusEnum.FAILED, ErrorFlowStepId = check.Id },
                new ExecutionStep { Name = "Find the banner", FlowStepId = banner.Id, FlowStepType = banner.FlowStepType, Outcome = StepOutcomeEnum.FAILURE, BestScore = 0.55f, BestTemplateId = template.Id, DurationMilliseconds = 40 },
                new ExecutionStep { Name = "Open", FlowStepId = command.Id, FlowStepType = command.FlowStepType, Outcome = StepOutcomeEnum.SUCCESS, Value = "ok", ExitCode = 3, Depth = 1 },
                new ExecutionStep { Name = "Find what was deleted", FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, Outcome = StepOutcomeEnum.FAILURE, BestScore = 0.1f, BestTemplateId = 999 },
                new ExecutionStep { Name = "Check the price", FlowStepId = check.Id, FlowStepType = check.FlowStepType, Outcome = StepOutcomeEnum.FAILURE, Message = "104 is not above 200." });

            DbQueryTools.LastExecutionSteps read = await _tools.GetExecutionSteps(executionId);

            (read.EarlierStepsLeftOut, read.ErroredAtStep).ShouldBe((0, null));
            read.Steps.ShouldBe(
            [
                new DbQueryTools.ExecutionStepSummary(0, 0, "Find the banner", "SEARCH_IMAGE", "FAILURE", false, true, 40, null, null, null, 0.55f, "banner", 0.9f),
                new DbQueryTools.ExecutionStepSummary(1, 1, "Open", "SYSTEM_COMMAND", "SUCCESS", false, false, 0, "ok", null, 3, null, null, null),
                new DbQueryTools.ExecutionStepSummary(2, 0, "Find what was deleted", "SEARCH_IMAGE", "FAILURE", false, true, 0, null, null, null, 0.1f, null, null),
                new DbQueryTools.ExecutionStepSummary(3, 0, "Check the price", "CHECK_VALUE", "FAILURE", true, false, 0, null, "104 is not above 200.", null, null, null, null),
            ]);
        }

        [Fact]
        public async Task Of_a_check_that_ended_it_only_the_last_failure_is_blamed()
        {
            FlowStep check = Step(FlowStepTypeEnum.CHECK_VALUE, "Check the price");
            int flowId = _database.SaveFlow(new Flow { Name = "Oil price" }, check);

            DbQueryTools.LastExecutionSteps read = await ExecutedAsync(flowId, ExecutionStatusEnum.FAILED, check,
                StepOutcomeEnum.FAILURE, StepOutcomeEnum.SUCCESS, StepOutcomeEnum.FAILURE, StepOutcomeEnum.SUCCESS);

            read.Steps.Select(x => (x.EndedExecution, x.WasHandled)).ShouldBe([(false, true), (false, false), (true, false), (false, false)]);
        }

        // It says that it failed, not why. A step deleted since has no more to do with it than any other.
        [Fact]
        public async Task An_execution_that_names_no_check_blames_none()
        {
            int flowId = _database.SaveFlow(new Flow { Name = "Oil price" });
            int executionId = _database.SaveExecution(
                new Execution { FlowId = flowId, Status = ExecutionStatusEnum.FAILED },
                new ExecutionStep { Name = "Check the price", FlowStepType = FlowStepTypeEnum.CHECK_VALUE, Outcome = StepOutcomeEnum.FAILURE });

            DbQueryTools.ExecutionStepSummary step = (await _tools.GetExecutionSteps(executionId)).Steps.ShouldHaveSingleItem();

            (step.EndedExecution, step.WasHandled).ShouldBe((false, true));
        }

        // The pass that crashed left no step of its own, and the ones before it went on.
        [Fact]
        public async Task A_crash_blames_no_pass_and_names_the_step_beside_them()
        {
            FlowStep find = Step(FlowStepTypeEnum.SEARCH_IMAGE, "Find Login");
            int flowId = _database.SaveFlow(new Flow { Name = "Login" }, find);

            DbQueryTools.LastExecutionSteps read = await ExecutedAsync(flowId, ExecutionStatusEnum.ERRORED, find, StepOutcomeEnum.SUCCESS, StepOutcomeEnum.FAILURE);

            read.ErroredAtStep.ShouldBe("Find Login");
            read.Steps.Select(x => (x.EndedExecution, x.WasHandled)).ShouldBe([(false, false), (false, true)]);

            // At its first step nothing else names it, and the answer still links to it.
            _tools.TakeSeenSteps();
            (await ExecutedAsync(flowId, ExecutionStatusEnum.ERRORED, find)).ErroredAtStep.ShouldBe("Find Login");
            ShouldKnowOnly(flowId, find.Id, "Find Login");
        }

        [Fact]
        public async Task A_crash_at_a_step_deleted_since_has_no_name_to_give()
        {
            int flowId = _database.SaveFlow(new Flow { Name = "Login" });
            int executionId = _database.SaveExecution(new Execution { FlowId = flowId, Status = ExecutionStatusEnum.ERRORED, ErrorFlowStepId = 999 });

            (await _tools.GetExecutionSteps(executionId)).ErroredAtStep.ShouldBeNull();
        }

        // An execution that ended at that step, after its earlier passes came to this.
        private Task<DbQueryTools.LastExecutionSteps> ExecutedAsync(int flowId, ExecutionStatusEnum status, FlowStep endedAt, params StepOutcomeEnum[] outcomes)
        {
            Execution execution = new Execution { FlowId = flowId, Status = status, ErrorFlowStepId = endedAt.Id };
            ExecutionStep[] steps = outcomes.Select(x => new ExecutionStep { Name = endedAt.Name, FlowStepId = endedAt.Id, FlowStepType = endedAt.FlowStepType, Outcome = x }).ToArray();

            return _tools.GetExecutionSteps(_database.SaveExecution(execution, steps));
        }

        [Fact]
        public async Task A_deleted_execution_s_steps_are_not_read()
        {
            int flowId = _database.SaveFlow(new Flow { Name = "Login" });
            int deleted = _database.SaveExecution(new Execution { FlowId = flowId, IsDeleted = true }, new ExecutionStep { Name = "Wait", FlowStepType = FlowStepTypeEnum.WAIT });

            (await _tools.GetExecutionSteps(deleted)).Steps.ShouldBeEmpty();
        }

        [Fact]
        public async Task How_executions_ended_is_counted_without_the_deleted_ones()
        {
            int login = _database.SaveFlow(new Flow { Name = "Login" });
            int price = _database.SaveFlow(new Flow { Name = "Oil price" });
            _database.SaveExecution(new Execution { FlowId = login, Status = ExecutionStatusEnum.COMPLETED });
            _database.SaveExecution(new Execution { FlowId = login, Status = ExecutionStatusEnum.COMPLETED });
            _database.SaveExecution(new Execution { FlowId = login, Status = ExecutionStatusEnum.FAILED, IsDeleted = true });
            _database.SaveExecution(new Execution { FlowId = price, Status = ExecutionStatusEnum.STOPPED });

            (await _tools.CountExecutionOutcomes(0)).ShouldBe([new DbQueryTools.ExecutionOutcomeCount("COMPLETED", 2), new DbQueryTools.ExecutionOutcomeCount("STOPPED", 1)], ignoreOrder: true);
            (await _tools.CountExecutionOutcomes(login)).ShouldBe([new DbQueryTools.ExecutionOutcomeCount("COMPLETED", 2)]);
        }

        // ================================================================
        // Settings and Discord bots
        // ================================================================

        [Fact]
        public async Task The_settings_are_read_as_they_stand_without_the_secrets()
        {
            _database.SaveSetting(AppSettingKeyEnum.AI_OLLAMA_MODEL, "qwen3.5:4b");
            _database.SaveSetting(AppSettingKeyEnum.AI_API_KEY, "sk-made-up");
            _database.SaveSetting(AppSettingKeyEnum.GIT_REMOTE_TOKEN, "ghp-made-up");

            IReadOnlyList<DbQueryTools.SettingSummary> settings = await _tools.GetSettings();

            DbQueryTools.SettingSummary model = settings.Single(x => x.Key == nameof(AppSettingKeyEnum.AI_OLLAMA_MODEL));
            (model.Value, model.IsChanged).ShouldBe(("qwen3.5:4b", true));
            DbQueryTools.SettingSummary address = settings.Single(x => x.Key == nameof(AppSettingKeyEnum.AI_OLLAMA_URL));
            (address.Value, address.IsChanged).ShouldBe(("http://localhost:11434", false));
            settings.ShouldAllBe(x => x.Label.Length > 0 && x.Description.Length > 0);
            JsonSerializer.Serialize(settings).ShouldNotContain("made-up");
        }

        [Fact]
        public async Task The_Discord_bots_are_read_without_their_webhooks()
        {
            DiscordBot bot = new DiscordBot { Name = "Alerts", BotName = "StepinFlow", WebhookUrl = "https://discord.com/api/webhooks/1/made-up", RateLimitSeconds = 30 };
            using (DataAccess.AppDbContext db = _database.CreateDbContext())
            {
                db.DiscordBots.Add(bot);
                db.SaveChanges();
            }

            IReadOnlyList<DbQueryTools.BotSummary> bots = (await _tools.GetDiscordBots()).Rows;

            bots.ShouldBe([new DbQueryTools.BotSummary(bot.Id, "Alerts", "StepinFlow", 30)]);
            JsonSerializer.Serialize(bots).ShouldNotContain("made-up");
        }

        // ================================================================
        // What was typed
        // ================================================================

        [Fact]
        public async Task What_was_typed_is_kept_from_a_model_that_may_not_see_the_screen()
        {
            FlowStep type = Step(FlowStepTypeEnum.KEYBOARD_INPUT, "Fill in the password");
            type.KeyboardInputText = "secret_sauce";
            type.KeyboardInputType = KeyboardInputTypeEnum.TEXT;
            int flowId = _database.SaveFlow(new Flow { Name = "Login" }, type, Step(FlowStepTypeEnum.WAIT, "Wait"));

            (await _withoutTheScreen.GetFlowSteps(flowId, "")).Rows.Select(x => (x.Step.Id, x.Step.Name, x.Step.TypedText)).ShouldBe([(type.Id, "Fill in the password", HIDDEN), (type.Id + 1, "Wait", "")]);
            (await _withoutTheScreen.SearchSteps("password", "")).Rows.ShouldHaveSingleItem().TypedText.ShouldBe(HIDDEN);
            DbQueryTools.StepDetail step = (await _withoutTheScreen.GetFlowStepDetail(type.Id)).ShouldNotBeNull();
            (step.Settings["KeyboardInputText"], step.Settings["KeyboardInputType"]).ShouldBe((HIDDEN, "TEXT"));

            (await _tools.GetFlowSteps(flowId, "KEYBOARD_INPUT")).Rows.ShouldHaveSingleItem().Step.TypedText.ShouldBe("secret_sauce");
            (await _tools.GetFlowStepDetail(type.Id)).ShouldNotBeNull().Settings["KeyboardInputText"].ShouldBe("secret_sauce");
        }

        // Being told that some flow types it says as much as reading it.
        [Fact]
        public async Task Nor_can_it_find_out_by_searching_for_it()
        {
            FlowStep type = Step(FlowStepTypeEnum.KEYBOARD_INPUT, "Fill in the password");
            type.KeyboardInputText = "secret_sauce";
            _database.SaveFlow(new Flow { Name = "Login" }, type);

            (await _withoutTheScreen.SearchSteps("secret_sauce", "")).Rows.ShouldBeEmpty();
            (await _tools.SearchSteps("secret_sauce", "")).Rows.ShouldHaveSingleItem();
        }

        // ================================================================
        // The rest
        // ================================================================

        [Fact]
        public async Task What_is_not_there_is_said_as_nothing()
        {
            (await _tools.GetFlow(999)).ShouldBeNull();
            (await _tools.GetFlowStepDetail(999)).ShouldBeNull();
            (await _tools.GetFlowSteps(999, "")).Rows.ShouldBeEmpty();
            (await _tools.GetFlowChecks(999)).Rows.ShouldBeEmpty();
            (await _tools.GetExecutionSteps(999)).Steps.ShouldBeEmpty();
            (await _tools.CountStepsByType(999)).ShouldBeEmpty();
            (await _tools.GetDiscordBots()).Rows.ShouldBeEmpty();
        }

        // A model has room for so much, and one that is not told of the rest calls fifty all there are.
        [Fact]
        public async Task A_long_list_is_cut_at_fifty_and_says_how_many_it_left_out()
        {
            for (int i = 0; i < 52; i++)
            {
                int flowId = _database.SaveFlow(new Flow { Name = $"Flow {i:00}" }, Step(FlowStepTypeEnum.WAIT, "Wait"), Step(FlowStepTypeEnum.CURSOR_CLICK, "Click"));
                _database.SaveExecution(new Execution { FlowId = flowId });
            }
            int deleted = _database.SaveFlow(new Flow { Name = "Flow 99", IsHidden = true }, Step(FlowStepTypeEnum.CURSOR_CLICK, "Click"));
            _database.SaveExecution(new Execution { FlowId = deleted, IsDeleted = true });

            DbQueryTools.FirstRows<DbQueryTools.FlowSummary> flows = await _tools.SearchFlows("flow");
            (flows.LeftOut, flows.Rows.Count, flows.Rows[0].Name, flows.Rows[^1].Name).ShouldBe((2, 50, "Flow 00", "Flow 49"));

            DbQueryTools.FirstRows<DbQueryTools.StepSummary> steps = await _tools.SearchSteps("", "CURSOR_CLICK");
            (steps.LeftOut, steps.Rows.Count, _tools.TakeSeenSteps().Count).ShouldBe((2, 50, 50));

            // The newest are the ones asked about.
            DbQueryTools.FirstRows<DbQueryTools.ExecutionSummary> executions = await _tools.GetExecutions(0);
            (executions.LeftOut, executions.Rows.Count, executions.Rows[0].FlowName, executions.Rows[^1].FlowName).ShouldBe((2, 50, "Flow 51", "Flow 02"));

            DbQueryTools.FirstRows<DbQueryTools.FlowSummary> one = await _tools.SearchFlows("07");
            (one.LeftOut, one.Rows.Count).ShouldBe((0, 1));
        }

        [Fact]
        public async Task So_are_a_flow_s_checks_and_the_Discord_bots()
        {
            int flowId = _database.SaveFlow(new Flow { Name = "Long" }, Enumerable.Range(1, 53).Select(x => Step(FlowStepTypeEnum.SEARCH_TEXT, $"Check {x}")).ToArray());
            using (DataAccess.AppDbContext db = _database.CreateDbContext())
            {
                db.DiscordBots.AddRange(Enumerable.Range(1, 51).Reverse().Select(x => new DiscordBot { Name = $"Bot {x:00}" }));
                db.SaveChanges();
            }

            DbQueryTools.FirstRows<DbQueryTools.FlowCheckSummary> checks = await _tools.GetFlowChecks(flowId);
            (checks.LeftOut, checks.Rows.Count, checks.Rows[^1].Name, _tools.TakeSeenSteps().Count).ShouldBe((3, 50, "Check 50", 50));

            DbQueryTools.FirstRows<DbQueryTools.BotSummary> bots = await _tools.GetDiscordBots();
            (bots.LeftOut, bots.Rows.Count, bots.Rows[0].Name, bots.Rows[^1].Name).ShouldBe((1, 50, "Bot 01", "Bot 50"));
        }

        // An execution's end says how it went. One can be hundreds of thousands of steps long.
        [Fact]
        public async Task A_flow_gives_its_first_two_hundred_steps_and_an_execution_its_last()
        {
            FlowStep[] steps = Enumerable.Range(1, 201).Select(x => Step(FlowStepTypeEnum.WAIT, $"Wait {x}")).ToArray();
            int flowId = _database.SaveFlow(new Flow { Name = "Long" }, [.. steps, Step(FlowStepTypeEnum.CURSOR_CLICK, "Click at the end")]);
            ExecutionStep[] executed = steps.Select(x => new ExecutionStep { Name = x.Name, FlowStepId = x.Id, FlowStepType = x.FlowStepType }).ToArray();
            int executionId = _database.SaveExecution(new Execution { FlowId = flowId }, executed);

            DbQueryTools.FirstRows<DbQueryTools.FlowStepSummary> first = await _tools.GetFlowSteps(flowId, "");
            (first.LeftOut, first.Rows.Count, first.Rows[0].Step.Name, first.Rows[^1].Step.Name, _tools.TakeSeenSteps().Count).ShouldBe((2, 200, "Wait 1", "Wait 200", 200));

            // One type brings up what was cut.
            DbQueryTools.FirstRows<DbQueryTools.FlowStepSummary> clicks = await _tools.GetFlowSteps(flowId, "CURSOR_CLICK");
            (clicks.LeftOut, clicks.Rows.ShouldHaveSingleItem().Step.Name).ShouldBe((0, "Click at the end"));

            DbQueryTools.LastExecutionSteps last = await _tools.GetExecutionSteps(executionId);
            (last.EarlierStepsLeftOut, last.Steps.Count, last.Steps[0].Name, last.Steps[^1].Name).ShouldBe((1, 200, "Wait 2", "Wait 201"));
        }

        // The answer names steps, and the panel makes a link of each name it knows.
        [Fact]
        public async Task The_steps_it_gave_are_known_until_they_are_asked_for()
        {
            FlowStep find = Step(FlowStepTypeEnum.SEARCH_IMAGE, "Find");
            int flowId = _database.SaveFlow(new Flow { Name = "Login" }, find, Step(FlowStepTypeEnum.WAIT, ""));
            int executionId = _database.SaveExecution(
                new Execution { FlowId = flowId },
                new ExecutionStep { Name = "Look", FlowStepId = find.Id, FlowStepType = find.FlowStepType },
                new ExecutionStep { Name = "Look", FlowStepId = find.Id, FlowStepType = find.FlowStepType });

            await _tools.GetFlowSteps(flowId, "");
            ShouldKnowOnly(flowId, find.Id, "Find");

            await _tools.SearchSteps("find", "");
            ShouldKnowOnly(flowId, find.Id, "Find");

            await _tools.GetFlowStepDetail(find.Id);
            ShouldKnowOnly(flowId, find.Id, "Find");

            await _tools.GetFlowChecks(flowId);
            ShouldKnowOnly(flowId, find.Id, "Find");

            await _tools.GetExecutionSteps(executionId);
            ShouldKnowOnly(flowId, find.Id, "Look");
        }

        private void ShouldKnowOnly(int flowId, int flowStepId, string name)
        {
            AiChatStepReferenceDto step = _tools.TakeSeenSteps().ShouldHaveSingleItem();
            (step.FlowId, step.FlowStepId, step.Name).ShouldBe((flowId, flowStepId, name));
            _tools.TakeSeenSteps().ShouldBeEmpty();
        }
    }
}
