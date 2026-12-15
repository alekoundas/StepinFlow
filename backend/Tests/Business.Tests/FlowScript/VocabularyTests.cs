using Business.FlowScript.Catalogs;
using Business.FlowScript.Enums;
using Business.FlowScript.Export;
using Business.FlowScript.Export.Writers.Header;
using Business.FlowScript.Export.Writers.Steps;
using Business.FlowScript.Import;
using Business.FlowScript.Import.Lexing;
using Business.FlowScript.Models;
using Core.Enums;
using Core.Models.Database;

namespace Business.Tests.FlowScript
{
    /// <summary>
    /// Every word the grammar writes, read back. A word that meant one thing on the way out and
    /// another on the way in is a round trip that cannot be relied on.
    /// </summary>
    public sealed class VocabularyTests
    {
        private static FlowScriptSchema Read(string body)
        {
            return Scanner.Read("Flow: Test\n" + body);
        }

        [Fact]
        public void Every_keyword_is_written_for_its_step_and_read_back_as_it()
        {
            List<string> wrong = new List<string>();

            foreach (ScriptKeyword keyword in ScriptKeywordCatalog.All)
            {
                // The catalogue also holds the smaller vocabularies - a title match, a scroll
                // direction - which are not steps and have their own tests below.
                if (keyword.Type is not FlowStepTypeEnum type)
                    continue;

                FlowStep step = new FlowStep { FlowStepType = type };

                if (keyword.Modifier is SearchModeEnum searchMode)
                    step.SearchMode = searchMode;

                if (keyword.Modifier is KeyboardInputTypeEnum keyboardInputType)
                    step.KeyboardInputType = keyboardInputType;

                if (keyword.Modifier is ShellCommandModeEnum shellCommandMode)
                    step.ShellCommandMode = shellCommandMode;

                string line = Printer.StepWriter(step, new FlowScriptSchema()).Write();
                ScriptToken first = ScriptTokenizer.Tokenize(ScriptLineSplitter.Split(line).Single())[0];
                ScriptKeyword? read = ScriptKeywordCatalog.Get<FlowStepTypeEnum>(first.Value);

                if (first.Value != keyword.Text || read != keyword)
                    wrong.Add($"{keyword.Text}: written \"{line}\", read back as \"{read?.Text}\"");
            }

            wrong.ShouldBeEmpty();
        }

        // Keyword throws on a gap, so a value added to one of these enums without a row fails here
        // rather than on somebody's export.
        [Fact]
        public void Every_value_the_printer_writes_has_a_keyword()
        {
            List<Enum> values = new List<Enum>();
            values.AddRange(Enum.GetValues<ScriptSymbolEnum>().Cast<Enum>());
            values.AddRange(Enum.GetValues<ConditionTypeEnum>().Cast<Enum>());
            values.AddRange(Enum.GetValues<TitleMatchModeEnum>().Cast<Enum>());
            values.AddRange(Enum.GetValues<FlowKindEnum>().Cast<Enum>());
            values.AddRange(Enum.GetValues<TemplateMatchModeEnum>().Cast<Enum>());
            values.AddRange(Enum.GetValues<ScalesWithEnum>().Cast<Enum>());
            values.AddRange(Enum.GetValues<CursorScrollDirectionTypeEnum>().Cast<Enum>());
            values.AddRange(Enum.GetValues<SystemActionTypeEnum>().Cast<Enum>());

            // A plain left click is never written, and Shell and Launch are steps of their own.
            values.AddRange(Enum.GetValues<CursorButtonTypeEnum>().Where(x => x != CursorButtonTypeEnum.LEFT_BUTTON).Cast<Enum>());
            values.AddRange(Enum.GetValues<CursorButtonActionTypeEnum>().Where(x => x != CursorButtonActionTypeEnum.SINGLE_CLICK).Cast<Enum>());
            values.AddRange(Enum.GetValues<ShellCommandModeEnum>().Where(x => x != ShellCommandModeEnum.CUSTOM && x != ShellCommandModeEnum.LAUNCH_APP).Cast<Enum>());

            values.Where(x => ScriptKeywordCatalog.Get(x) == null).ShouldBeEmpty();
        }

        [Fact]
        public void Every_condition_is_written_and_read_back_the_same()
        {
            List<string> wrong = new List<string>();

            foreach (ConditionTypeEnum condition in Enum.GetValues<ConditionTypeEnum>())
            {
                FlowStep step = new FlowStep { FlowStepType = FlowStepTypeEnum.SEARCH_TEXT, Name = "x", ConditionType = condition, ConditionText = @"a ""quoted"" \value\", ConditionTextEnd = "9" };
                string written = new SearchTextWriter(step).Write();
                FlowStep read = Read("Steps:\n" + written).Steps.Single();

                string expectedText = string.Empty;
                if (condition != ConditionTypeEnum.IS_EMPTY && condition != ConditionTypeEnum.IS_NOT_EMPTY)
                    expectedText = step.ConditionText;

                string expectedEnd = string.Empty;
                if (condition == ConditionTypeEnum.BETWEEN)
                    expectedEnd = step.ConditionTextEnd;

                if (read.ConditionType != condition || read.ConditionText != expectedText || read.ConditionTextEnd != expectedEnd)
                    wrong.Add($"{condition}: written \"{written}\", read back as {read.ConditionType} \"{read.ConditionText}\" \"{read.ConditionTextEnd}\"");
            }

            wrong.ShouldBeEmpty();
        }

        [Theory]
        [InlineData(TitleMatchModeEnum.EQUALS)]
        [InlineData(TitleMatchModeEnum.CONTAINS)]
        [InlineData(TitleMatchModeEnum.STARTS_WITH)]
        [InlineData(TitleMatchModeEnum.REGEX)]
        public void A_title_match_is_read_back_as_written(TitleMatchModeEnum mode)
        {
            FlowScriptSchema schema = Read($"Areas:\n  <[ W ]>  window process <[ p ]> title {ScriptKeywordCatalog.GetTextOfKeyword(mode)} <[ x ]>");

            schema.Areas.Single().TitleMatchMode.ShouldBe(mode);
        }

        [Theory]
        [InlineData(CursorScrollDirectionTypeEnum.UP)]
        [InlineData(CursorScrollDirectionTypeEnum.DOWN)]
        [InlineData(CursorScrollDirectionTypeEnum.LEFT)]
        [InlineData(CursorScrollDirectionTypeEnum.RIGHT)]
        public void A_scroll_direction_is_read_back_as_written(CursorScrollDirectionTypeEnum direction)
        {
            FlowScriptSchema schema = Read($"Steps:\nScroll {ScriptKeywordCatalog.GetTextOfKeyword(direction)} 3");

            schema.Steps.Single().CursorScrollDirectionType.ShouldBe(direction);
        }

        [Fact]
        public void Every_button_and_action_is_read_back_as_written()
        {
            foreach (CursorButtonTypeEnum button in Enum.GetValues<CursorButtonTypeEnum>())
            {
                foreach (CursorButtonActionTypeEnum action in Enum.GetValues<CursorButtonActionTypeEnum>())
                {
                    FlowStep step = new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_CLICK, CursorButtonType = button, CursorButtonActionType = action };
                    string written = new CursorClickWriter(step).Write();
                    FlowStep read = Read("Steps:\n" + written).Steps.Single();

                    (read.CursorButtonType, read.CursorButtonActionType).ShouldBe((button, action), written);
                }
            }
        }

        [Fact]
        public void A_plain_left_click_writes_no_button()
        {
            FlowStep step = new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_CLICK, CursorButtonType = CursorButtonTypeEnum.LEFT_BUTTON, CursorButtonActionType = CursorButtonActionTypeEnum.SINGLE_CLICK };

            new CursorClickWriter(step).Write().ShouldBe("Click");
        }

        [Theory]
        [InlineData(TemplateMatchModeEnum.SHAPE)]
        [InlineData(TemplateMatchModeEnum.SHAPE_AND_COLOUR)]
        public void A_match_mode_is_read_back_as_written(TemplateMatchModeEnum mode)
        {
            FlowScriptSchema schema = Read($"Templates:\n  <[ a.png ]> click 1 2\nSteps:\nFind Image <[ x ]> template <[ a.png ]> match {ScriptKeywordCatalog.GetTextOfKeyword(mode)}");

            schema.Diagnostics.ShouldBeEmpty();
            schema.Steps.Single().TemplateMatchMode.ShouldBe(mode);
        }

        [Theory]
        [InlineData(ScalesWithEnum.DPI, "")]
        [InlineData(ScalesWithEnum.AREA, " 16:9")]
        public void What_an_area_scales_with_is_read_back_as_written(ScalesWithEnum scalesWith, string aspectRatio)
        {
            FlowScriptSchema schema = Read($"Areas:\n  <[ A ]> monitor primary   scales with {ScriptKeywordCatalog.GetTextOfKeyword(scalesWith)}{aspectRatio}");

            schema.Diagnostics.ShouldBeEmpty();
            schema.Areas.Single().ScalesWith.ShouldBe(scalesWith);
        }

        [Theory]
        [InlineData(21, 9)]
        [InlineData(9, 16)]
        public void A_game_s_shape_is_read_back_as_written(int aspectRatioWidth, int aspectRatioHeight)
        {
            FlowArea area = new FlowArea { Name = "A", Type = FlowAreaTypeEnum.APPLICATION, ProcessName = "game.exe", ScalesWith = ScalesWithEnum.AREA, AspectRatioWidth = aspectRatioWidth, AspectRatioHeight = aspectRatioHeight };
            string written = new AreaWriter(area).Write();
            FlowArea read = Read("Areas:\n  " + written).Areas.Single();

            (read.AspectRatioWidth, read.AspectRatioHeight).ShouldBe((aspectRatioWidth, aspectRatioHeight), written);
        }

        [Theory]
        [InlineData("scales with area")]
        [InlineData("scales with area 16x9")]
        [InlineData("scales with area 0:9")]
        [InlineData("scales with area 16:9:1")]
        public void Area_size_without_a_shape_is_refused(string scaling)
        {
            Read("Areas:\n  <[ A ]> monitor primary   " + scaling).Diagnostics.ShouldNotBeEmpty();
        }

        [Fact]
        public void A_browser_tab_is_read_back_as_written()
        {
            FlowArea area = new FlowArea { Name = "A", Type = FlowAreaTypeEnum.BROWSER_TAB, ProcessName = "chrome.exe", TabAddress = "shop.example.com/cart", LaunchCommand = "chrome.exe" };
            string written = new AreaWriter(area).Write();
            FlowArea read = Read("Areas:\n  " + written).Areas.Single();

            (read.Type, read.ProcessName, read.TabAddress, read.LaunchCommand).ShouldBe((FlowAreaTypeEnum.BROWSER_TAB, "chrome.exe", "shop.example.com/cart", "chrome.exe"), written);
        }

        // A title changes with a notification count, and a browser's own title is its front tab's.
        [Theory]
        [InlineData("window process <[ chrome.exe ]> tab title contains <[ Shop ]>")]
        [InlineData("window process <[ chrome.exe ]> title contains <[ Shop ]> tab <[ shop.example.com ]>")]
        public void A_tab_found_by_a_title_is_refused(string line)
        {
            Read("Areas:\n  <[ A ]> " + line).Diagnostics.ShouldNotBeEmpty();
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void A_window_with_or_without_its_frame_is_read_back_as_written(bool ignoreWindowBorders)
        {
            FlowArea area = new FlowArea { Name = "A", Type = FlowAreaTypeEnum.APPLICATION, ProcessName = "game.exe", IgnoreWindowBorders = ignoreWindowBorders };
            string written = new AreaWriter(area).Write();
            FlowArea read = Read("Areas:\n  " + written).Areas.Single();

            (read.Type, read.IgnoreWindowBorders).ShouldBe((FlowAreaTypeEnum.APPLICATION, ignoreWindowBorders), written);
        }

        // ================================================================
        // Launching an area
        // ================================================================

        [Fact]
        public void A_launch_of_an_area_is_read_with_its_arguments()
        {
            FlowScriptSchema schema = Read("Areas:\n  <[ App ]> window process <[ app.exe ]> started by <[ \"C:\\Program Files\\App\\app.exe\" ]>\nSteps:\nLaunch <[ Open it ]> opens <[ App ]> with <[ --profile test ]>");

            schema.Diagnostics.ShouldBeEmpty();
            schema.Areas.Single().LaunchCommand.ShouldBe("\"C:\\Program Files\\App\\app.exe\"");
            FlowStep launch = schema.Steps.Single();
            (launch.FlowArea?.Name, launch.ShellArguments, launch.ShellCommandValue).ShouldBe(("App", "--profile test", ""));
        }

        // Empty rather than left out, so the line still reads and the validation can say so.
        [Fact]
        public void A_launch_with_no_name_is_written_with_an_empty_one()
        {
            FlowStep step = new FlowStep { FlowStepType = FlowStepTypeEnum.SYSTEM_COMMAND, ShellCommandMode = ShellCommandModeEnum.LAUNCH_APP, ShellCommandValue = "app.exe" };

            FlowScriptSchema schema = Read("Steps:\n" + new SystemCommandWriter(step).Write());

            schema.Diagnostics.ShouldBeEmpty();
            (schema.Steps.Single().Name, schema.Steps.Single().ShellCommandValue).ShouldBe((string.Empty, "app.exe"));
        }

        // ================================================================
        // The flow's kind, and the sub-flow a step calls
        // ================================================================

        [Theory]
        [InlineData(false, false)]
        [InlineData(true, false)]
        [InlineData(false, true)]
        [InlineData(true, true)]
        public void A_flows_kind_is_read_back_as_written(bool isQaTest, bool isSubFlow)
        {
            Flow flow = new Flow { Name = "Test", IsQaTest = isQaTest, IsSubFlow = isSubFlow };
            string written = new FlowKindWriter(flow).Write();
            FlowScriptSchema read = Read(written);

            (read.HasKind, read.Flow.IsQaTest, read.Flow.IsSubFlow).ShouldBe((true, isQaTest, isSubFlow), written);
        }

        [Fact]
        public void A_file_with_no_kind_line_says_it_has_none()
        {
            Read("Steps:\nWait 800ms").HasKind.ShouldBeFalse();
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void A_sub_flow_line_is_read_back_with_its_id_or_without(bool hasId)
        {
            Guid? publicId = hasId ? Guid.Parse("3b0c1d52-6f7e-4a8b-9c0d-1e2f3a4b5c6d") : null;
            FlowStep step = new FlowStep { FlowStepType = FlowStepTypeEnum.SUB_FLOW };
            string written = new SubFlowWriter(step, new SubFlowReference { Name = "Check out", PublicId = publicId }).Write();

            SubFlowReference read = Read("Steps:\n" + written).SubFlows.Values.Single();

            (read.Name, read.PublicId).ShouldBe(("Check out", publicId), written);
        }

        // ================================================================
        // Numbers - each with its unit, or not a number the grammar takes
        // ================================================================

        [Theory]
        [InlineData("800ms", 800)]
        [InlineData("0ms", 0)]
        [InlineData("800", null)]
        [InlineData("-800ms", null)]
        [InlineData("15s", null)]
        [InlineData("1.5ms", null)]
        [InlineData("ms", null)]
        public void A_duration_is_a_whole_number_of_milliseconds(string text, int? milliseconds)
        {
            FlowScriptSchema schema = Read("Steps:\nWait " + text);

            if (milliseconds == null)
                schema.Diagnostics.ShouldHaveSingleItem().Code.ShouldBe(DiagnosticCodeEnum.TOKEN_UNEXPECTED);
            else
                schema.Steps.Single().WaitForMilliseconds.ShouldBe(milliseconds.Value);
        }

        // Never a delay of none, which would shut the PC down at once.
        [Theory]
        [InlineData("SHUTDOWN_IN 90000ms", 90000)]
        [InlineData("SHUTDOWN_IN 0ms", 0)]
        [InlineData("SHUTDOWN_IN", null)]
        [InlineData("SHUTDOWN_IN -5ms", null)]
        [InlineData("SLEEP_PC 5ms", null)]
        public void A_shutdown_says_how_long_until_then_and_no_other_action_does(string text, int? milliseconds)
        {
            FlowScriptSchema schema = Read("Steps:\nSystem " + text);

            if (milliseconds == null)
                schema.Diagnostics.ShouldHaveSingleItem().Code.ShouldBe(DiagnosticCodeEnum.TOKEN_UNEXPECTED);
            else
                (schema.Steps.Single().SystemActionType, schema.Steps.Single().WaitForMilliseconds).ShouldBe((SystemActionTypeEnum.SHUTDOWN_IN, milliseconds.Value));
        }

        [Theory]
        [InlineData("120dpi", 120)]
        [InlineData("120", null)]
        [InlineData("0dpi", null)]
        [InlineData("-96dpi", null)]
        [InlineData("dpi", null)]
        public void A_DPI_is_a_positive_number_ending_in_dpi(string text, int? dpi)
        {
            FlowScriptSchema schema = Read("Points:\n  <[ P ]> on screen offset 1 2 at " + text);

            if (dpi == null)
                schema.Diagnostics.ShouldHaveSingleItem().Code.ShouldBe(DiagnosticCodeEnum.TOKEN_UNEXPECTED);
            else
                schema.Points.Single().AuthoredDpi.ShouldBe(dpi.Value);
        }

        [Theory]
        [InlineData("800x600", 800, 600)]
        [InlineData("800x", 0, 0)]
        [InlineData("800", 0, 0)]
        [InlineData("1x2x3", 0, 0)]
        public void A_size_is_two_whole_numbers_joined_by_x(string text, int width, int height)
        {
            FlowScriptSchema schema = Read("Templates:\n  <[ a.png ]> click 0 0 captured " + text + "\nSteps:\nFind Image <[ Find ]> template <[ a.png ]>");

            if (width == 0)
            {
                schema.Diagnostics.First().Code.ShouldBe(DiagnosticCodeEnum.TOKEN_UNEXPECTED);
                return;
            }

            FlowTemplate template = schema.Steps.Single().FlowStepTemplates.Single().FlowTemplate;
            (template.AuthoredFlowAreaWidth, template.AuthoredFlowAreaHeight).ShouldBe((width, height));
        }

        [Theory]
        [InlineData("120 40", 120, 40)]
        [InlineData("-4 10", -4, 10)]
        public void A_click_is_two_whole_numbers(string text, int x, int y)
        {
            FlowScriptSchema schema = Read("Templates:\n  <[ a.png ]> click " + text + "\nSteps:\nFind Image <[ Find ]> template <[ a.png ]>");
            FlowTemplate template = schema.Steps.Single().FlowStepTemplates.Single().FlowTemplate;

            (template.ClickOffsetX, template.ClickOffsetY).ShouldBe((x, y));
        }
    }
}
