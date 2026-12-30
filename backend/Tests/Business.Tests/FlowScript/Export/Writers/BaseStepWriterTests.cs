using Business.FlowScript.Export.Writers.Steps;
using Core.Enums;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Export.Writers
{
    /// <summary>
    /// The clauses more than one step has, each through a step that has it.
    /// </summary>
    public sealed class BaseStepWriterTests
    {
        // What the end text holds is written for a range alone.
        [Theory]
        [InlineData(ConditionTypeEnum.EQUALS, "is <[ 1 ]>")]
        [InlineData(ConditionTypeEnum.NOT_EQUALS, "is not <[ 1 ]>")]
        [InlineData(ConditionTypeEnum.CONTAINS, "contains <[ 1 ]>")]
        [InlineData(ConditionTypeEnum.NOT_CONTAINS, "does not contain <[ 1 ]>")]
        [InlineData(ConditionTypeEnum.MATCHES_REGEX, "matches <[ 1 ]>")]
        [InlineData(ConditionTypeEnum.IS_EMPTY, "is empty")]
        [InlineData(ConditionTypeEnum.IS_NOT_EMPTY, "is not empty")]
        [InlineData(ConditionTypeEnum.GREATER_THAN, "> <[ 1 ]>")]
        [InlineData(ConditionTypeEnum.LESS_THAN, "< <[ 1 ]>")]
        [InlineData(ConditionTypeEnum.BETWEEN, "between <[ 1 ]> and <[ 9 ]>")]
        [InlineData(ConditionTypeEnum.LENGTH_EQUALS, "has length <[ 1 ]>")]
        [InlineData(ConditionTypeEnum.LENGTH_GREATER_THAN, "longer than <[ 1 ]>")]
        [InlineData(ConditionTypeEnum.LENGTH_LESS_THAN, "shorter than <[ 1 ]>")]
        public void A_condition_is_its_words_and_what_they_compare_with(ConditionTypeEnum type, string words)
        {
            FlowStep step = new FlowStep { Name = "x", ConditionType = type, ConditionText = "1", ConditionTextEnd = "9" };

            new CheckValueWriter(step).Write().ShouldBe("Check Value     <[ x ]>   <[  ]> " + words);
            new SearchTextWriter(step).Write().ShouldBe("Check Text      <[ x ]>   " + words);
        }

        // Zero is for ever, and "timeout 0ms" would read as giving up at once.
        [Theory]
        [InlineData(SearchModeEnum.WAIT_UNTIL_FOUND, 0, "Wait For Image  <[ x ]>   no timeout")]
        [InlineData(SearchModeEnum.WAIT_UNTIL_FOUND, 1, "Wait For Image  <[ x ]>   timeout 1ms")]
        [InlineData(SearchModeEnum.WAIT_UNTIL_STILL, 5000, "Wait For Still Image  <[ x ]>   timeout 5000ms")]
        [InlineData(SearchModeEnum.WAIT_UNTIL_NOT_FOUND, 5000, "Wait Until No Image  <[ x ]>   timeout 5000ms")]
        [InlineData(SearchModeEnum.FIND_BEST, 5000, "Find Image      <[ x ]>")]
        [InlineData(SearchModeEnum.FIND_ALL, 5000, "Find All Images <[ x ]>")]
        public void Only_a_search_that_waits_says_for_how_long(SearchModeEnum mode, int timeout, string line)
        {
            new SearchImageWriter(new FlowStep { Name = "x", SearchMode = mode, TimeoutMilliseconds = timeout }).Write().ShouldBe(line);
        }
    }
}
