using Business.FlowScript.Export.Writers.Header;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Export.Writers.Header
{
    public sealed class FlowKindWriterTests
    {
        [Theory]
        [InlineData(false, false, "Kind:    automation")]
        [InlineData(true, false, "Kind:    qa test")]
        [InlineData(false, true, "Kind:    automation   sub-flow")]
        [InlineData(true, true, "Kind:    qa test   sub-flow")]
        public void A_kind_says_whether_it_tests_and_whether_other_flows_call_it(bool isQaTest, bool isSubFlow, string line)
        {
            new FlowKindWriter(new Flow { IsQaTest = isQaTest, IsSubFlow = isSubFlow }).Write().ShouldBe(line);
        }
    }
}
