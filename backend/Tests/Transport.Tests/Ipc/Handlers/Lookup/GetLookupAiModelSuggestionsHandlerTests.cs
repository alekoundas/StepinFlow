using System.Net;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The models Settings suggests downloading.</summary>
    public sealed class GetLookupAiModelSuggestionsHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        // Its tag is part of its name: the 9b is another download.
        [Fact]
        public async Task The_one_downloaded_already_is_marked()
        {
            _app.Web.Answers("http://localhost:11434/api/tags", HttpStatusCode.OK, """{"models":[{"name":"qwen3.5:4b"}]}""");

            IReadOnlyList<AiModelSuggestionDto> suggestions = await _app.CallAsync<IReadOnlyList<AiModelSuggestionDto>>("Lookup.aiModelSuggestions");

            suggestions.Count.ShouldBeGreaterThan(1);
            suggestions.Where(x => x.IsInstalled).Select(x => x.Name).ShouldBe(["qwen3.5:4b"]);
        }

        [Fact]
        public async Task Without_Ollama_they_are_all_still_offered()
        {
            IReadOnlyList<AiModelSuggestionDto> suggestions = await _app.CallAsync<IReadOnlyList<AiModelSuggestionDto>>("Lookup.aiModelSuggestions");

            suggestions.ShouldNotBeEmpty();
            suggestions.ShouldAllBe(x => !x.IsInstalled && x.Size.Length > 0 && x.Description.Length > 0);
        }
    }
}
