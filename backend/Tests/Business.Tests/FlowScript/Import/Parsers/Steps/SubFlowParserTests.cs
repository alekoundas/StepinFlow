using Business.FlowScript.Import.Parsers.Steps;
using Core.Enums;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Import.Parsers.Steps
{
    public sealed class SubFlowParserTests
    {
        private const string CHECKOUT_ID = "3b0c1d52-6f7e-4a8b-9c0d-1e2f3a4b5c6d";

        private readonly LinesAbove _above = new LinesAbove();

        private FlowStep Read(string line)
        {
            return new SubFlowParser(TestLine.Tokens(line), _above.Scope).Parse();
        }

        [Fact]
        public void A_sub_flow_is_called_by_its_name_and_id()
        {
            FlowStep step = Read($"Sub Flow <[ Pay ]> <[ Checkout ]> id <[ {CHECKOUT_ID} ]>");

            step.ShouldBeEquivalentTo(new FlowStep { FlowStepType = FlowStepTypeEnum.SUB_FLOW, Name = "Pay", SubFlow = new Flow { Name = "Checkout", PublicId = Guid.Parse(CHECKOUT_ID) } });
        }

        // A line a person or a model wrote may leave the id out.
        [Theory]
        [InlineData("Sub Flow <[ Pay ]> <[ Checkout ]>", "Checkout")]
        [InlineData("Sub Flow <[ Pay ]> <[  ]>", "")]
        public void A_sub_flow_can_be_called_by_its_name_alone(string line, string name)
        {
            Read(line).ShouldBeEquivalentTo(new FlowStep { FlowStepType = FlowStepTypeEnum.SUB_FLOW, Name = "Pay", SubFlow = new Flow { Name = name, PublicId = Guid.Empty } });
        }

        [Theory]
        [InlineData("Loop <[ Pay ]> <[ Checkout ]>", 1, """Unexpected "Loop", expected "Sub Flow".""")]
        [InlineData("Sub Flow", 9, """Unexpected end of the line, expected "<[".""")]
        [InlineData("Sub Flow <[ Pay ]>", 19, """Unexpected end of the line, expected "<[".""")]
        [InlineData("Sub Flow <[ Pay ]> <[ Checkout ]> now", 35, """Unexpected "now", expected "id" or the end of the line.""")]
        [InlineData("Sub Flow <[ Pay ]> <[ Checkout ]> id", 37, """Unexpected end of the line, expected "<[".""")]
        [InlineData("Sub Flow <[ Pay ]> <[ Checkout ]> id <[ nope ]>", 41, """Unexpected "nope", expected an id.""")]
        [InlineData("Sub Flow <[ Pay ]> <[ Checkout ]> id <[ 3b0c1d52-6f7e-4a8b-9c0d-1e2f3a4b5c6d ]> now", 81, """Unexpected "now", expected the end of the line.""")]
        public void A_line_it_cannot_read_is_refused_where_it_goes_wrong(string line, int column, string message)
        {
            TestLine.Refusal(() => Read(line)).ShouldBe((column, message));
        }
    }
}
