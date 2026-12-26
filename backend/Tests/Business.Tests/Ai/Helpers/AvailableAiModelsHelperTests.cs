using System.Globalization;
using Business.Ai.Helpers;
using Core.Models.Dtos;

namespace Business.Tests.Ai.Helpers
{
    /// <summary>The models suggested to somebody who has none, a list kept by hand.</summary>
    public sealed class AvailableAiModelsHelperTests
    {
        [Fact]
        public void Every_one_calls_tools_and_sees_images()
        {
            AvailableAiModelsHelper.Suggestions.ShouldAllBe(x => x.Capabilities.Contains("tools") && x.Capabilities.Contains("vision"));
        }

        // Without its tag Ollama would download another size than the one that is said.
        [Fact]
        public void Every_one_is_named_with_its_tag_and_once()
        {
            List<string> names = AvailableAiModelsHelper.Suggestions.Select(x => x.Name).ToList();

            names.ShouldAllBe(x => OllamaUrlHelper.NormaliseModelName(x) == x);
            names.ShouldBeUnique();
        }

        [Fact]
        public void The_smallest_is_first()
        {
            List<decimal> sizes = AvailableAiModelsHelper.Suggestions.Select(Gigabytes).ToList();

            sizes.ShouldBe(sizes.Order());
            sizes[0].ShouldBeLessThan(4);
        }

        // Written as "about 3.3 GB".
        private static decimal Gigabytes(AiModelSuggestionDto model)
        {
            string[] words = model.Size.Split(' ');
            (words[0], words[2]).ShouldBe(("about", "GB"));

            return decimal.Parse(words[1], CultureInfo.InvariantCulture);
        }
    }
}
