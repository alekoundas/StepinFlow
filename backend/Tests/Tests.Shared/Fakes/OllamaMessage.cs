namespace Tests.Shared.Fakes
{
    /// <summary>One message of a question FakeOllama was asked.</summary>
    public sealed class OllamaMessage
    {
        /// <summary>user, assistant or tool.</summary>
        public string Role { get; init; } = string.Empty;

        public string Text { get; init; } = string.Empty;
        public IReadOnlyList<byte[]> Images { get; init; } = [];

        /// <summary>The tool a result is from. Empty in every other message.</summary>
        public string ToolName { get; init; } = string.Empty;

        /// <summary>The call a result answers. Empty in every other message.</summary>
        public string ToolCallId { get; init; } = string.Empty;
    }
}
