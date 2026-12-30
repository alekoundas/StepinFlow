using Business.FlowScript.Import.Parsers.Header;

namespace Business.Tests.FlowScript.Import.Parsers.Header
{
    public sealed class FlowIdParserTests
    {
        private const string FLOW_ID = "8f14e45f-ea2b-4c3f-9f1a-77f0d2a3b111";

        private static Guid Read(string line)
        {
            return new FlowIdParser(TestLine.Tokens(line)).Parse();
        }

        [Fact]
        public void An_id_is_the_rest_of_its_line()
        {
            Read("Id:      " + FLOW_ID).ShouldBe(Guid.Parse(FLOW_ID));
        }

        [Theory]
        [InlineData("Flow: Login", 1, """Unexpected "Flow:", expected "Id:".""")]
        [InlineData("Id:", 4, """Unexpected "", expected an id.""")]
        [InlineData("Id: nope", 5, """Unexpected "nope", expected an id.""")]
        [InlineData("Id: 8f14e45f-ea2b-4c3f-9f1a-77f0d2a3b111 now", 5, """Unexpected "8f14e45f-ea2b-4c3f-9f1a-77f0d2a3b111 now", expected an id.""")]
        public void A_line_it_cannot_read_is_refused_where_it_goes_wrong(string line, int column, string message)
        {
            TestLine.Refusal(() => Read(line)).ShouldBe((column, message));
        }

        [Fact]
        public void A_second_id_is_refused()
        {
            TestLine.Refusal(() => new FlowIdParser(TestLine.TokensWithTextTwice("Id: " + FLOW_ID)).Parse()).ShouldBe((5, $"""Unexpected "{FLOW_ID}", expected the end of the line."""));
        }
    }
}
