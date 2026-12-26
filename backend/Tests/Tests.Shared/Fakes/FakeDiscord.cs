using System.Net;
using System.Text.Json;
using System.Threading.Channels;
using static Tests.Shared.TestToken;

namespace Tests.Shared.Fakes
{
    /// <summary>
    /// Discord, with one webhook. It takes a message as its own description says, and refuses one
    /// that is empty or too long.
    /// </summary>
    public sealed class FakeDiscord
    {
        public const string WEBHOOK = "https://discord.com/api/webhooks/1/made-up";

        private const int LONGEST_CONTENT = 2000;
        private const int LONGEST_USERNAME = 80;

        private readonly Channel<DiscordPost> _taken = Channel.CreateUnbounded<DiscordPost>();
        private TaskCompletionSource? _held;

        public FakeDiscord(FakeWeb web)
        {
            web.AnswersWith(WEBHOOK, TakeAsync);
        }

        /// <summary>What it answers every message with instead of taking it. Null is taking them.</summary>
        public HttpStatusCode? Refuses { get; set; }


        // ================================================================
        // Public methods
        // ================================================================

        /// <summary>The next message it took, waiting for one still on its way.</summary>
        public Task<DiscordPost> TakenAsync()
        {
            return _taken.Reader.ReadAsync(Ct).AsTask().WaitAsync(TimeSpan.FromSeconds(30), Ct);
        }

        /// <summary>Answers nobody until Release, as when it is slow.</summary>
        public void Hold()
        {
            _held = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        public void Release()
        {
            _held?.TrySetResult();
        }


        // ================================================================
        // Private methods
        // ================================================================

        private async Task<HttpResponseMessage> TakeAsync(HttpRequestMessage request)
        {
            DiscordPost post = await ReadAsync((MultipartFormDataContent)request.Content!);

            if (_held != null)
                await _held.Task;

            if (Refuses != null)
                return new HttpResponseMessage(Refuses.Value);

            bool isEmpty = post.Content.Length == 0 && post.Pictures.Count == 0;
            bool isNameLong = post.Username is { Length: 0 or > LONGEST_USERNAME };
            if (isEmpty || post.Content.Length > LONGEST_CONTENT || isNameLong)
                return new HttpResponseMessage(HttpStatusCode.BadRequest);

            _taken.Writer.TryWrite(post);
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        }

        private static async Task<DiscordPost> ReadAsync(MultipartFormDataContent form)
        {
            JsonElement message = default;
            Dictionary<string, byte[]> pictures = new Dictionary<string, byte[]>();

            foreach (HttpContent part in form)
            {
                string name = part.Headers.ContentDisposition!.Name!.Trim('"');
                if (name == "payload_json")
                {
                    message = JsonSerializer.Deserialize<JsonElement>(await part.ReadAsStringAsync());
                    continue;
                }

                // Its description numbers the files from 0.
                if (name != $"files[{pictures.Count}]" || part.Headers.ContentType?.MediaType != "image/png")
                    throw new NotSupportedException($"FakeDiscord does not know the part {name}.");

                pictures[part.Headers.ContentDisposition.FileName!.Trim('"')] = await part.ReadAsByteArrayAsync();
            }

            return new DiscordPost
            {
                Content = TextOf(message, "content") ?? string.Empty,
                Username = TextOf(message, "username"),
                AvatarUrl = TextOf(message, "avatar_url"),
                Pictures = pictures,
            };
        }

        private static string? TextOf(JsonElement message, string name)
        {
            if (!message.TryGetProperty(name, out JsonElement value))
                return null;

            return value.GetString();
        }
    }
}
