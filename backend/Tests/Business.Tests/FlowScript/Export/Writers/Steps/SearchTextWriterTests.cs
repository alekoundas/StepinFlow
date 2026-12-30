using Business.FlowScript.Export.Writers.Steps;
using Core.Enums;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Export.Writers.Steps
{
    public sealed class SearchTextWriterTests
    {
        [Theory]
        [InlineData(SearchModeEnum.FIND_BEST, "Check Text      <[ Paid ]>   is empty")]
        [InlineData(SearchModeEnum.WAIT_UNTIL_FOUND, "Wait For Text   <[ Paid ]>   is empty   no timeout")]
        [InlineData(SearchModeEnum.WAIT_UNTIL_NOT_FOUND, "Wait Until No Text  <[ Paid ]>   is empty   no timeout")]
        public void How_it_searches_is_the_word_its_line_starts_with(SearchModeEnum mode, string line)
        {
            new SearchTextWriter(new FlowStep { Name = "Paid", SearchMode = mode, ConditionType = ConditionTypeEnum.IS_EMPTY }).Write().ShouldBe(line);
        }

        [Fact]
        public void Everything_a_search_has_stands_in_one_order()
        {
            FlowStep step = new FlowStep
            {
                Name = "Read the total",
                SearchMode = SearchModeEnum.WAIT_UNTIL_FOUND,
                ConditionType = ConditionTypeEnum.MATCHES_REGEX,
                ConditionText = @"total: (\d+)",
                FlowArea = new FlowArea { Name = "Cart badge" },
                ResultExtractPattern = @"(\d+)",
                TimeoutMilliseconds = 10000,
            };

            new SearchTextWriter(step).Write().ShouldBe(@"Wait For Text   <[ Read the total ]>   matches <[ total: (\d+) ]>   in <[ Cart badge ]>   keep <[ (\d+) ]>   timeout 10000ms");
        }

        [Fact]
        public void A_blank_pattern_keeps_the_whole_text_and_is_not_written()
        {
            new SearchTextWriter(new FlowStep { Name = "Paid", ConditionType = ConditionTypeEnum.IS_EMPTY, ResultExtractPattern = "  " }).Write().ShouldBe("Check Text      <[ Paid ]>   is empty");
        }
    }
}
