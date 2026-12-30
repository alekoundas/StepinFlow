using Business.FlowScript.Import.Parsers.Header;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Import.Parsers.Header
{
    public sealed class FlowKindParserTests
    {
        private static Flow Read(string line)
        {
            return new FlowKindParser(TestLine.Tokens(line)).Parse();
        }

        [Theory]
        [InlineData("Kind: automation", false, false)]
        [InlineData("Kind: automation sub-flow", false, true)]
        [InlineData("Kind: qa test", true, false)]
        [InlineData("Kind: qa test sub-flow", true, true)]
        public void A_flow_is_an_automation_or_a_test_and_a_sub_flow_or_not(string line, bool isQaTest, bool isSubFlow)
        {
            Flow kind = Read(line);

            (kind.IsQaTest, kind.IsSubFlow).ShouldBe((isQaTest, isSubFlow));
        }

        [Theory]
        [InlineData("Flow: Login", 1, """Unexpected "Flow:", expected "Kind:".""")]
        [InlineData("Kind:", 6, """Unexpected end of the line, expected "automation" or "qa test".""")]
        [InlineData("Kind: sub-flow", 7, """Unexpected "sub-flow", expected "automation" or "qa test".""")]
        [InlineData("Kind: qa test now", 15, """Unexpected "now", expected "sub-flow" or the end of the line.""")]
        [InlineData("Kind: qa test sub-flow now", 24, """Unexpected "now", expected the end of the line.""")]
        public void A_line_it_cannot_read_is_refused_where_it_goes_wrong(string line, int column, string message)
        {
            TestLine.Refusal(() => Read(line)).ShouldBe((column, message));
        }
    }
}
