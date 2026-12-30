using Business.FlowScript.Import.Parsers.Structure;

namespace Business.Tests.FlowScript.Import.Parsers.Structure
{
    public sealed class CommentParserTests
    {
        private static string Read(string line)
        {
            return new CommentParser(TestLine.Tokens(line)).Parse();
        }

        [Theory]
        [InlineData("# A fresh profile every time.", "A fresh profile every time.")]
        [InlineData("#No space", "No space")]
        [InlineData("# Wait <[ x ]> # and more", "Wait <[ x ]> # and more")]
        [InlineData("#", "")]
        public void A_comment_is_the_rest_of_its_line(string line, string comment)
        {
            Read(line).ShouldBe(comment);
        }

        [Fact]
        public void A_line_that_starts_with_anything_else_is_refused()
        {
            TestLine.Refusal(() => Read("## Sign in")).ShouldBe((1, """Unexpected "##", expected "#"."""));
        }

        [Fact]
        public void A_second_text_is_refused()
        {
            TestLine.Refusal(() => new CommentParser(TestLine.TokensWithTextTwice("# Later")).Parse()).ShouldBe((3, """Unexpected "Later", expected the end of the line."""));
        }
    }
}
