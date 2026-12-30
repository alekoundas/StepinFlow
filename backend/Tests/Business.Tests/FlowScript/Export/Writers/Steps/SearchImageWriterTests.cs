using Business.FlowScript.Export.Writers.Steps;
using Core.Enums;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Export.Writers.Steps
{
    public sealed class SearchImageWriterTests
    {
        private static FlowStepTemplate Template(string name, int orderNumber, float accuracy)
        {
            return new FlowStepTemplate { OrderNumber = orderNumber, Accuracy = accuracy, FlowTemplate = new FlowTemplate { Name = name } };
        }

        [Theory]
        [InlineData(SearchModeEnum.FIND_BEST, "Find Image      <[ Login ]>")]
        [InlineData(SearchModeEnum.FIND_ALL, "Find All Images <[ Login ]>")]
        [InlineData(SearchModeEnum.WAIT_UNTIL_FOUND, "Wait For Image  <[ Login ]>   no timeout")]
        [InlineData(SearchModeEnum.WAIT_UNTIL_STILL, "Wait For Still Image  <[ Login ]>   no timeout")]
        [InlineData(SearchModeEnum.WAIT_UNTIL_NOT_FOUND, "Wait Until No Image  <[ Login ]>   no timeout")]
        public void How_it_searches_is_the_word_its_line_starts_with(SearchModeEnum mode, string line)
        {
            new SearchImageWriter(new FlowStep { Name = "Login", SearchMode = mode }).Write().ShouldBe(line);
        }

        // In the order they are tried, each with its accuracy straight after it.
        [Fact]
        public void The_templates_stand_in_their_order()
        {
            FlowStep step = new FlowStep { Name = "Login", FlowStepTemplates = [Template("b.png", 1, 0.9f), Template("c.png", 2, 1f), Template("a.png", 0, 0.8f)] };

            new SearchImageWriter(step).Write().ShouldBe("Find Image      <[ Login ]>   template <[ a.png ]> accuracy 0.8  template <[ b.png ]> accuracy 0.9  template <[ c.png ]> accuracy 1");
        }

        [Theory]
        [InlineData(1f, "1")]
        [InlineData(0.97f, "0.97")]
        [InlineData(0.9725f, "0.9725")]
        [InlineData(0.97256f, "0.9726")]
        [InlineData(0f, "0")]
        public void An_accuracy_has_up_to_four_decimals(float accuracy, string text)
        {
            FlowStep step = new FlowStep { Name = "Login", FlowStepTemplates = [Template("a.png", 0, accuracy)] };

            new SearchImageWriter(step).Write().ShouldBe("Find Image      <[ Login ]>   template <[ a.png ]> accuracy " + text);
        }

        [Fact]
        public void Everything_a_search_has_stands_in_one_order()
        {
            FlowStep step = new FlowStep
            {
                Name = "Login",
                SearchMode = SearchModeEnum.WAIT_UNTIL_FOUND,
                TemplateMatchMode = TemplateMatchModeEnum.SHAPE_AND_COLOUR,
                FlowStepTemplates = [Template("a.png", 0, 0.8f)],
                FlowArea = new FlowArea { Name = "Browser" },
                TimeoutMilliseconds = 10000,
            };

            new SearchImageWriter(step).Write().ShouldBe("Wait For Image  <[ Login ]>   template <[ a.png ]> accuracy 0.8   match shape and colour   in <[ Browser ]>   timeout 10000ms");
        }
    }
}
