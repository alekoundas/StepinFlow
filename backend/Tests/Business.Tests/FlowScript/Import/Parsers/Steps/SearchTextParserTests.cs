using Business.FlowScript.Import.Parsers.Steps;
using Core.Enums;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Import.Parsers.Steps
{
    public sealed class SearchTextParserTests
    {
        private readonly LinesAbove _above = new LinesAbove();

        private FlowStep Read(string line)
        {
            return new SearchTextParser(TestLine.Tokens(line), _above.Scope).Parse();
        }

        [Theory]
        [InlineData("Check Text <[ Total ]> is empty", SearchModeEnum.FIND_BEST)]
        [InlineData("Wait For Text <[ Total ]> is empty", SearchModeEnum.WAIT_UNTIL_FOUND)]
        [InlineData("Wait Until No Text <[ Total ]> is empty", SearchModeEnum.WAIT_UNTIL_NOT_FOUND)]
        public void Its_word_says_how_it_searches_and_the_rest_can_be_left_out(string line, SearchModeEnum mode)
        {
            Read(line).ShouldBeEquivalentTo(new FlowStep { FlowStepType = FlowStepTypeEnum.SEARCH_TEXT, SearchMode = mode, Name = "Total", ConditionType = ConditionTypeEnum.IS_EMPTY });
        }

        [Fact]
        public void Every_clause_is_read_in_the_order_it_is_written()
        {
            FlowStep step = Read(@"Wait For Text <[ Total ]> matches <[ total: (\d+) ]> in <[ Cart badge ]> keep <[ (\d+) ]> timeout 10000ms");

            step.ShouldBeEquivalentTo(new FlowStep
            {
                FlowStepType = FlowStepTypeEnum.SEARCH_TEXT,
                SearchMode = SearchModeEnum.WAIT_UNTIL_FOUND,
                Name = "Total",
                ConditionType = ConditionTypeEnum.MATCHES_REGEX,
                ConditionText = @"total: (\d+)",
                FlowArea = _above.Badge,
                ResultExtractPattern = @"(\d+)",
                TimeoutMilliseconds = 10000,
            });
        }

        [Fact]
        public void A_wait_with_no_timeout_waits_for_ever()
        {
            Read("Wait For Text <[ Total ]> is empty no timeout").TimeoutMilliseconds.ShouldBe(0);
        }

        [Theory]
        [InlineData("Find Image <[ Total ]> is empty", 1, """Unexpected "Find Image", expected "Wait Until No Text", "Wait For Text" or "Check Text".""")]
        [InlineData("Check Text", 11, """Unexpected end of the line, expected "<[".""")]
        [InlineData("Check Text <[ Total ]> nearly <[ 5 ]>", 24, """Unexpected "nearly", expected "is not empty", "is empty", "is not", "is", "does not contain", "contains", "matches", "between", ">", "<", "has length", "longer than" or "shorter than".""")]
        [InlineData("Check Text <[ Total ]> is empty now", 33, """Unexpected "now", expected "in", "keep", "timeout", "no timeout" or the end of the line.""")]
        [InlineData("Check Text <[ Total ]> is empty keep <[ x ]> in <[ Browser ]>", 46, """Unexpected "in", expected "timeout", "no timeout" or the end of the line.""")]
        [InlineData("Check Text <[ Total ]> is empty keep x", 38, """Unexpected "x", expected "<[".""")]
        [InlineData("Check Text <[ Total ]> is empty timeout 10s", 41, """Unexpected "10s", expected a number ending in "ms".""")]
        [InlineData("Check Text <[ Total ]> is empty no timeout now", 44, """Unexpected "now", expected the end of the line.""")]
        public void A_line_it_cannot_read_is_refused_where_it_goes_wrong(string line, int column, string message)
        {
            TestLine.Refusal(() => Read(line)).ShouldBe((column, message));
        }
    }
}
