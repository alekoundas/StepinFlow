using Business.FlowScript.Import.Parsers.Header;

namespace Business.Tests.FlowScript.Import.Parsers.Header
{
    public sealed class ScriptLanguageParserTests
    {
        private static int Read(string line)
        {
            return new ScriptLanguageParser(TestLine.Tokens(line)).Parse();
        }

        [Theory]
        [InlineData("Script Language: v1", 1)]
        [InlineData("Script Language: v12", 12)]
        public void A_version_is_a_v_and_a_whole_number(string line, int version)
        {
            Read(line).ShouldBe(version);
        }

        [Theory]
        [InlineData("Flow: Login", 1, """Unexpected "Flow:", expected "Script Language:".""")]
        [InlineData("Script Language:", 17, """Unexpected end of the line, expected a version such as "v1".""")]
        [InlineData("Script Language: 1", 18, """Unexpected "1", expected a version such as "v1".""")]
        [InlineData("Script Language: v", 18, """Unexpected "v", expected a version such as "v1".""")]
        [InlineData("Script Language: V1", 18, """Unexpected "V1", expected a version such as "v1".""")]
        [InlineData("Script Language: v0", 18, """Unexpected "v0", expected a version such as "v1".""")]
        [InlineData("Script Language: v-1", 18, """Unexpected "v-1", expected a version such as "v1".""")]
        [InlineData("Script Language: v1.0", 18, """Unexpected "v1.0", expected a version such as "v1".""")]
        [InlineData("Script Language: <[ v1 ]>", 18, """Unexpected "<[", expected a version such as "v1".""")]
        [InlineData("Script Language: v1 v2", 21, """Unexpected "v2", expected the end of the line.""")]
        public void A_line_it_cannot_read_is_refused_where_it_goes_wrong(string line, int column, string message)
        {
            TestLine.Refusal(() => Read(line)).ShouldBe((column, message));
        }
    }
}
