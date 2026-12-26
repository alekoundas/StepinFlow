namespace Tests.Shared.Fakes
{
    /// <summary>A message FakeDiscord took.</summary>
    public sealed class DiscordPost
    {
        public string Content { get; init; } = string.Empty;

        /// <summary>Null is the name the webhook has at Discord.</summary>
        public string? Username { get; init; }

        /// <summary>Null is the picture the webhook has at Discord.</summary>
        public string? AvatarUrl { get; init; }

        /// <summary>Each attached picture, by its file name.</summary>
        public IReadOnlyDictionary<string, byte[]> Pictures { get; init; } = new Dictionary<string, byte[]>();
    }
}
