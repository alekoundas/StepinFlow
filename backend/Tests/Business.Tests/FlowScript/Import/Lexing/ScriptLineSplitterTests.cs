using Business.FlowScript.Import.Lexing;
using Business.FlowScript.Models;

namespace Business.Tests.FlowScript.Import.Lexing
{
    public sealed class ScriptLineSplitterTests
    {
        [Fact]
        public void Every_line_ending_splits_and_lines_are_numbered_from_one()
        {
            IReadOnlyList<ScriptLine> lines = ScriptLineSplitter.Split("a\r\nb\rc\nd");

            lines.Select(x => x.Raw).ShouldBe(["a", "b", "c", "d"]);
            lines.Select(x => x.Number).ShouldBe([1, 2, 3, 4]);
        }

        // So a mistake on the line after is reported by the number an editor shows.
        [Fact]
        public void Blank_lines_are_counted()
        {
            ScriptLineSplitter.Split("a\n\n  \n\nb\n").Select(x => x.Raw).ShouldBe(["a", "", "", "", "b", ""]);
            ScriptLineSplitter.Split("").Select(x => (x.Number, x.Raw)).ShouldBe([(1, "")]);
        }

        [Fact]
        public void Trailing_whitespace_is_not_part_of_the_line()
        {
            ScriptLineSplitter.Split("Wait 800ms   \t").Single().Raw.ShouldBe("Wait 800ms");
        }

        [Theory]
        [InlineData("Wait 800ms", 0)]
        [InlineData(" Wait 800ms", 1)]
        [InlineData("  Wait 800ms", 2)]
        [InlineData("\tWait 800ms", 1)]
        [InlineData("\t Wait 800ms", 2)]
        [InlineData("", 0)]
        [InlineData("   ", 0)]
        public void Each_space_or_tab_in_front_is_one_level(string text, int leadingSpaces)
        {
            ScriptLineSplitter.Split(text).Single().LeadingSpaces.ShouldBe(leadingSpaces);
        }
    }
}
