using Business.FlowScript.Diagnostics;
using Business.FlowScript.Import.Parsers.Header;
using Core.Enums;
using Core.Helpers;

namespace Business.Tests.FlowScript.Import.Parsers.Header
{
    public sealed class FlowNameParserTests
    {
        private static string Read(string line)
        {
            return new FlowNameParser(TestLine.Tokens(line)).Parse();
        }

        [Fact]
        public void A_name_is_the_rest_of_its_line()
        {
            Read("Flow:    Login and add to cart").ShouldBe("Login and add to cart");
        }

        // The name is the file the flow exports to, and the repository it lands in is cloned onto Windows too.
        [Theory]
        [InlineData("Flow:", "", 6)]
        [InlineData("Flow: Is it up?", "Is it up?", 7)]
        [InlineData("Flow:    CON", "CON", 10)]
        public void A_name_no_file_can_have_is_refused_with_the_reason(string line, string name, int column)
        {
            Diagnostic diagnostic = Should.Throw<ScriptSyntaxException>(() => { Read(line); }).Diagnostic;

            (diagnostic.Code, diagnostic.Severity, diagnostic.Line, diagnostic.Column).ShouldBe((DiagnosticCodeEnum.FLOW_NAME_INVALID, DiagnosticSeverityEnum.ERROR, 1, column));
            diagnostic.Message.ShouldBe(FileNameHelper.Validate(name).ShouldNotBeNull());
        }

        [Fact]
        public void A_line_that_starts_with_anything_else_is_refused()
        {
            TestLine.Refusal(() => Read("Id: 1")).ShouldBe((1, """Unexpected "Id:", expected "Flow:"."""));
        }

        [Fact]
        public void A_second_name_is_refused()
        {
            TestLine.Refusal(() => new FlowNameParser(TestLine.TokensWithTextTwice("Flow: Login")).Parse()).ShouldBe((7, """Unexpected "Login", expected the end of the line."""));
        }
    }
}
