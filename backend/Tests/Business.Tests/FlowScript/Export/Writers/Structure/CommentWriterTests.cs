using Business.FlowScript.Export.Writers.Structure;

namespace Business.Tests.FlowScript.Export.Writers.Structure
{
    public sealed class CommentWriterTests
    {
        [Theory]
        [InlineData("A fresh profile every time.", "# A fresh profile every time.")]
        [InlineData("  indented\r", "# indented")]
        [InlineData("# a heading", "# # a heading")]
        [InlineData("", "#")]
        [InlineData("   ", "#")]
        public void A_comment_is_its_text_without_the_spaces_around_it(string comment, string line)
        {
            new CommentWriter(comment).Write().ShouldBe(line);
        }
    }
}
