using Business.FlowScript.Import.Parsers.Header;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Import.Parsers.Header
{
    public sealed class InputParserTests
    {
        private static FlowInput Read(string line)
        {
            return new InputParser(TestLine.Tokens(line)).Parse();
        }

        [Theory]
        [InlineData("<[ email ]>", "", false)]
        [InlineData("<[ email ]> default <[ ops@example.com ]>", "ops@example.com", false)]
        [InlineData("<[ email ]> default <[  ]>", "", false)]
        [InlineData("<[ email ]> secret", "", true)]
        public void An_input_has_a_default_or_is_a_secret_or_neither(string line, string value, bool isSecret)
        {
            Read(line).ShouldBeEquivalentTo(new FlowInput { Name = "email", DefaultValue = value, IsSecret = isSecret });
        }

        // A secret's value never stands in a file.
        [Theory]
        [InlineData("email", 1, """Unexpected "email", expected "<[".""")]
        [InlineData("<[ email ]> hidden", 13, """Unexpected "hidden", expected "default", "secret" or the end of the line.""")]
        [InlineData("<[ email ]> default x", 21, """Unexpected "x", expected "<[".""")]
        [InlineData("<[ email ]> secret default <[ x ]>", 20, """Unexpected "default", expected the end of the line.""")]
        [InlineData("<[ email ]> default <[ x ]> secret", 29, """Unexpected "secret", expected the end of the line.""")]
        public void A_line_it_cannot_read_is_refused_where_it_goes_wrong(string line, int column, string message)
        {
            TestLine.Refusal(() => Read(line)).ShouldBe((column, message));
        }
    }
}
