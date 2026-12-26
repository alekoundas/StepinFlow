using System.Text.Json;

namespace Tests.Shared.Fakes
{
    /// <summary>One question FakeOllama was asked, with all that was said before it.</summary>
    public sealed class OllamaChat
    {
        public string Model { get; init; } = string.Empty;

        /// <summary>What the model is told to be, before anything is said.</summary>
        public string Instructions { get; init; } = string.Empty;

        /// <summary>Everything said but the instructions, the oldest first.</summary>
        public IReadOnlyList<OllamaMessage> Messages { get; init; } = [];

        /// <summary>The names of the tools it may use.</summary>
        public IReadOnlyList<string> Tools { get; init; } = [];

        /// <summary>The whole request, for what is not above.</summary>
        public JsonElement Request { get; init; }
    }
}
