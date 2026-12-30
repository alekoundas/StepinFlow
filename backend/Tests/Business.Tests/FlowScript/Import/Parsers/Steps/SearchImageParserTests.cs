using Business.FlowScript.Import.Parsers.Steps;
using Core.Enums;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Import.Parsers.Steps
{
    public sealed class SearchImageParserTests
    {
        private readonly LinesAbove _above = new LinesAbove();

        private FlowStep Read(string line)
        {
            return new SearchImageParser(TestLine.Tokens(line), _above.Scope).Parse();
        }

        [Theory]
        [InlineData("Find Image <[ Login ]>", SearchModeEnum.FIND_BEST)]
        [InlineData("Find All Images <[ Login ]>", SearchModeEnum.FIND_ALL)]
        [InlineData("Wait For Image <[ Login ]>", SearchModeEnum.WAIT_UNTIL_FOUND)]
        [InlineData("Wait For Still Image <[ Login ]>", SearchModeEnum.WAIT_UNTIL_STILL)]
        [InlineData("Wait Until No Image <[ Login ]>", SearchModeEnum.WAIT_UNTIL_NOT_FOUND)]
        public void Its_word_says_how_it_searches_and_the_rest_can_be_left_out(string line, SearchModeEnum mode)
        {
            Read(line).ShouldBeEquivalentTo(new FlowStep { FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, SearchMode = mode, Name = "Login", FlowStepTemplates = new List<FlowStepTemplate>() });
        }

        [Fact]
        public void Every_clause_is_read_in_the_order_it_is_written()
        {
            FlowStep step = Read("Wait For Image <[ Login ]> template <[ login-button.png ]> accuracy 0.97 template <[ login-button.png ]> match shape and colour in <[ Browser ]> timeout 10000ms");

            step.ShouldBeEquivalentTo(new FlowStep
            {
                FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE,
                SearchMode = SearchModeEnum.WAIT_UNTIL_FOUND,
                Name = "Login",
                FlowStepTemplates = new List<FlowStepTemplate>
                {
                    new FlowStepTemplate { OrderNumber = 0, Accuracy = 0.97f, FlowTemplate = _above.Button },
                    new FlowStepTemplate { OrderNumber = 1, Accuracy = 0.8f, FlowTemplate = _above.Button },
                },
                TemplateMatchMode = TemplateMatchModeEnum.SHAPE_AND_COLOUR,
                FlowArea = _above.Browser,
                TimeoutMilliseconds = 10000,
            });
        }

        // The picture is the one its line under Templates describes, however many steps name it.
        [Fact]
        public void A_template_is_the_row_its_own_line_made()
        {
            FlowStep step = Read("Find Image <[ Login ]> template <[ login-button.png ]>");

            step.FlowStepTemplates.ShouldHaveSingleItem().FlowTemplate.ShouldBeSameAs(_above.Button);
        }

        [Fact]
        public void A_template_with_no_line_is_reported_at_its_name_and_kept_by_it()
        {
            FlowStep step = Read("Find Image <[ Login ]> template <[ gone.png ]> accuracy 0.9");

            step.FlowStepTemplates.ShouldHaveSingleItem().ShouldBeEquivalentTo(new FlowStepTemplate { Accuracy = 0.9f, FlowTemplate = new FlowTemplate { Name = "gone.png" } });
            _above.Diagnostics.ShouldHaveSingleItem().ShouldSatisfyAllConditions(
                x => x.Code.ShouldBe(DiagnosticCodeEnum.TEMPLATE_UNKNOWN),
                x => x.Column.ShouldBe(36));
        }

        [Theory]
        [InlineData("Find Image <[ Login ]> match shape", TemplateMatchModeEnum.SHAPE)]
        [InlineData("Find Image <[ Login ]> match shape and colour", TemplateMatchModeEnum.SHAPE_AND_COLOUR)]
        public void What_a_template_is_matched_by_can_be_named(string line, TemplateMatchModeEnum mode)
        {
            Read(line).TemplateMatchMode.ShouldBe(mode);
        }

        [Fact]
        public void A_wait_with_no_timeout_waits_for_ever()
        {
            Read("Wait For Image <[ Login ]> no timeout").TimeoutMilliseconds.ShouldBe(0);
        }

        [Theory]
        [InlineData("Check Text <[ Login ]>", 1, """Unexpected "Check Text", expected "Wait For Still Image", "Wait Until No Image", "Find All Images", "Wait For Image" or "Find Image".""")]
        [InlineData("Find Image", 11, """Unexpected end of the line, expected "<[".""")]
        [InlineData("Find Image <[ Login ]> quickly", 24, """Unexpected "quickly", expected "template", "match", "in", "timeout", "no timeout" or the end of the line.""")]
        [InlineData("Find Image <[ Login ]> template login.png", 33, """Unexpected "login.png", expected "<[".""")]
        [InlineData("Find Image <[ Login ]> template <[ login-button.png ]> accuracy high", 65, """Unexpected "high", expected a number.""")]
        [InlineData("Find Image <[ Login ]> template <[ login-button.png ]> 0.9", 56, """Unexpected "0.9", expected "accuracy", "template", "match", "in", "timeout", "no timeout" or the end of the line.""")]
        [InlineData("Find Image <[ Login ]> match colour", 30, """Unexpected "colour", expected "shape and colour" or "shape".""")]
        [InlineData("Find Image <[ Login ]> in <[ Browser ]> match shape", 41, """Unexpected "match", expected "timeout", "no timeout" or the end of the line.""")]
        [InlineData("Find Image <[ Login ]> timeout soon", 32, """Unexpected "soon", expected a number ending in "ms".""")]
        [InlineData("Find Image <[ Login ]> no timeout timeout 5ms", 35, """Unexpected "timeout", expected the end of the line.""")]
        public void A_line_it_cannot_read_is_refused_where_it_goes_wrong(string line, int column, string message)
        {
            TestLine.Refusal(() => Read(line)).ShouldBe((column, message));
        }
    }
}
