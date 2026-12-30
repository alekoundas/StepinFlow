using Business.FlowScript.Diagnostics;
using Business.FlowScript.Import.Parsers.Steps;
using Core.Enums;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Import.Parsers
{
    /// <summary>
    /// The clauses more than one step takes, each through a line that has it. A name nothing above
    /// declares is reported at the name, and the rest of the line is still read.
    /// </summary>
    public sealed class BaseStepParserTests
    {
        private readonly LinesAbove _above = new LinesAbove();

        private void ShouldHaveReported(string name, string kind, int column)
        {
            Diagnostic diagnostic = _above.Diagnostics.ShouldHaveSingleItem();

            (diagnostic.Code, diagnostic.Line, diagnostic.Column).ShouldBe((DiagnosticCodeEnum.NAME_UNKNOWN, 1, column));
            diagnostic.Message.ShouldBe($"Nothing above this line is called \"{name}\", so there is no {kind} to point at.");
        }

        // ================================================================
        // Where it goes, and where
        // ================================================================

        // A point and a step are told apart by the word ahead of the name, whatever else has the name.
        [Theory]
        [InlineData("point <[ Nowhere ]>", "Nowhere", "point", 18)]
        [InlineData("point <[ Read the total ]>", "Read the total", "point", 18)]
        [InlineData("point <[  ]>", "", "point", 19)]
        [InlineData("<[ Nobody ]>", "Nobody", "step", 12)]
        [InlineData("<[ Origin ]>", "Origin", "step", 12)]
        public void A_target_nothing_above_declares_is_reported_at_its_name(string target, string name, string kind, int column)
        {
            FlowStep step = new CursorRelocateParser(TestLine.Tokens("Move to " + target), _above.Scope).Parse();

            (step.FlowPoint, step.FlowStepReference).ShouldBe((null, null));
            ShouldHaveReported(name, kind, column);
        }

        [Theory]
        [InlineData("<[ Nowhere ]>", "Nowhere", 26)]
        [InlineData("<[ Origin ]>", "Origin", 26)]
        [InlineData("<[ x ]>", "x", 26)]
        [InlineData("<[  ]>", "", 27)]
        public void An_area_to_look_in_that_nothing_above_declares_is_reported_at_its_name(string area, string name, int column)
        {
            // Its own quote, not the step's name when both are the same text.
            FlowStep step = new SearchImageParser(TestLine.Tokens($"Find Image <[ x ]> in {area} timeout 5ms"), _above.Scope).Parse();

            (step.FlowArea, step.TimeoutMilliseconds).ShouldBe((null, 5));
            ShouldHaveReported(name, "area", column);
        }

        [Fact]
        public void A_window_nothing_above_declares_is_reported_at_its_name()
        {
            FlowStep step = new WindowResizeParser(TestLine.Tokens("Resize Window <[ Fit ]> <[ Nowhere ]> size 640 480"), _above.Scope).Parse();

            (step.FlowArea, step.WindowWidth, step.WindowHeight).ShouldBe((null, 640, 480));
            ShouldHaveReported("Nowhere", "area", 28);
        }

        // ================================================================
        // A condition
        // ================================================================

        private FlowStep ReadCondition(string condition)
        {
            return new CheckValueParser(TestLine.Tokens("Check Value <[ Large ]> <[  ]> " + condition), _above.Scope).Parse();
        }

        [Theory]
        [InlineData("is <[ a ]>", ConditionTypeEnum.EQUALS, "a", "")]
        [InlineData("is not <[ a ]>", ConditionTypeEnum.NOT_EQUALS, "a", "")]
        [InlineData("contains <[ a ]>", ConditionTypeEnum.CONTAINS, "a", "")]
        [InlineData("does not contain <[ a ]>", ConditionTypeEnum.NOT_CONTAINS, "a", "")]
        [InlineData(@"matches <[ (\d+) ]>", ConditionTypeEnum.MATCHES_REGEX, @"(\d+)", "")]
        [InlineData("is empty", ConditionTypeEnum.IS_EMPTY, "", "")]
        [InlineData("is not empty", ConditionTypeEnum.IS_NOT_EMPTY, "", "")]
        [InlineData("> <[ 5 ]>", ConditionTypeEnum.GREATER_THAN, "5", "")]
        [InlineData("< <[ 5 ]>", ConditionTypeEnum.LESS_THAN, "5", "")]
        [InlineData("between <[ 1 ]> and <[ 9 ]>", ConditionTypeEnum.BETWEEN, "1", "9")]
        [InlineData("has length <[ 5 ]>", ConditionTypeEnum.LENGTH_EQUALS, "5", "")]
        [InlineData("longer than <[ 5 ]>", ConditionTypeEnum.LENGTH_GREATER_THAN, "5", "")]
        [InlineData("shorter than <[ 5 ]>", ConditionTypeEnum.LENGTH_LESS_THAN, "5", "")]
        [InlineData("is <[  ]>", ConditionTypeEnum.EQUALS, "", "")]
        public void A_condition_is_its_words_and_what_they_compare_with(string condition, ConditionTypeEnum type, string text, string end)
        {
            FlowStep step = ReadCondition(condition);

            (step.ConditionType, step.ConditionText, step.ConditionTextEnd).ShouldBe((type, text, end));
        }

        [Theory]
        [InlineData("is", 34, """Unexpected end of the line, expected "<[".""")]
        [InlineData("is <[ x", 39, """Unexpected end of the line, expected "]>".""")]
        [InlineData("is empty <[ x ]>", 41, """Unexpected "<[", expected the end of the line.""")]
        [InlineData("is <[ x ]> and <[ y ]>", 43, """Unexpected "and", expected the end of the line.""")]
        [InlineData("between <[ 1 ]>", 47, """Unexpected end of the line, expected "and".""")]
        [InlineData("between <[ 1 ]> <[ 9 ]>", 48, """Unexpected "<[", expected "and".""")]
        [InlineData("between <[ 1 ]> and", 51, """Unexpected end of the line, expected "<[".""")]
        [InlineData("between <[ 1 ]> and <[ 9", 56, """Unexpected end of the line, expected "]>".""")]
        public void A_condition_takes_as_many_values_as_its_words_do(string condition, int column, string message)
        {
            TestLine.Refusal(() => ReadCondition(condition)).ShouldBe((column, message));
        }
    }
}
