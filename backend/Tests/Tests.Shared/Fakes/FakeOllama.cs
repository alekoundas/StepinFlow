using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Tests.Shared.Fakes
{
    /// <summary>
    /// Ollama, the program that keeps the local models and lets them write. It answers as its own
    /// description says, with the models a test downloads into it. They write what the test tells them to.
    /// </summary>
    public sealed class FakeOllama
    {
        public const string ADDRESS = "http://localhost:11434";

        private const string WRITTEN_AT = "2026-12-26T10:00:00Z";

        // It leaves out what a line does not have.
        private static readonly JsonSerializerOptions JSON = new JsonSerializerOptions { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

        private readonly ConcurrentDictionary<string, string[]> _models = new ConcurrentDictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        private readonly ConcurrentDictionary<string, string> _remoteHosts = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly ConcurrentQueue<Func<OllamaChat, Task<HttpResponseMessage>>> _next = new ConcurrentQueue<Func<OllamaChat, Task<HttpResponseMessage>>>();
        private Func<OllamaChat, HttpResponseMessage> _always;
        private OllamaStream? _download;
        private int _toolCalls;

        public FakeOllama(FakeWeb web)
        {
            _always = x => Written(x, ["Done."]);

            Serve(web, "/api/tags", _ => List());
            Serve(web, "/api/show", Describe);
            Serve(web, "/api/ps", _ => ListInMemory());
            Serve(web, "/api/generate", Unload);
            ServeAsync(web, "/api/pull", DownloadAsync);
            ServeAsync(web, "/api/chat", ChatAsync);
        }

        /// <summary>False is Ollama not started: nothing is at its address.</summary>
        public bool IsRunning { get; set; } = true;

        /// <summary>How many tokens each of its models can hold.</summary>
        public int ContextLength { get; set; } = 262_144;

        /// <summary>The bytes each model in memory takes, by its name.</summary>
        public Dictionary<string, long> InMemory { get; } = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);

        /// <summary>The questions it was asked, in order.</summary>
        public List<OllamaChat> Chats { get; } = new List<OllamaChat>();


        // ================================================================
        // Public methods
        // ================================================================

        /// <summary>Downloads a model, which can do these: completion, tools, vision.</summary>
        public FakeOllama Has(string model, params string[] capabilities)
        {
            _models[FullName(model)] = capabilities;
            return this;
        }

        /// <summary>Takes one of its cloud models, which its own servers answer for.</summary>
        public FakeOllama HasFromItsCloud(string model, params string[] capabilities)
        {
            _remoteHosts[FullName(model)] = "https://ollama.com";
            return Has(model, capabilities);
        }

        /// <summary>Whatever it is asked, it writes this, a piece at a time.</summary>
        public void Says(params string[] pieces)
        {
            _always = x => Written(x, pieces);
        }

        /// <summary>It writes this, by what it is asked.</summary>
        public void Says(Func<OllamaChat, string> text)
        {
            _always = x => Written(x, [text(x)]);
        }

        /// <summary>Whatever it is asked, it writes this as JSON.</summary>
        public void SaysJson(object answer)
        {
            Says(JsonSerializer.Serialize(answer));
        }

        /// <summary>
        /// It uses a tool first, which asks it again with what the tool gave. What it says on the way comes at once.
        /// The calls are call_1, call_2 and so on.
        /// </summary>
        public void UsesTool(string tool, object arguments, params string[] saying)
        {
            _toolCalls++;
            string id = $"call_{_toolCalls}";
            _next.Enqueue(x => Task.FromResult(Written(x, saying, new { id, function = new { index = 0, name = tool, arguments } })));
        }

        /// <summary>The next question is answered as slowly as the test writes.</summary>
        public OllamaStream StartsWriting()
        {
            OllamaStream stream = new OllamaStream();
            _next.Enqueue(x => AnswerAsync(x, stream));

            return stream;
        }

        /// <summary>The next download goes as the test writes it.</summary>
        public OllamaStream StartsDownloading()
        {
            _download = new OllamaStream();
            return _download;
        }

        /// <summary>Whatever it is asked, it refuses: 400 for what it cannot do, 500 for what went wrong in it.</summary>
        public void Refuses(HttpStatusCode status, string error)
        {
            _always = _ => Refused(status, error);
        }


        // ================================================================
        // Private methods
        // ================================================================

        private void Serve(FakeWeb web, string path, Func<JsonElement, HttpResponseMessage> answer)
        {
            ServeAsync(web, path, x => Task.FromResult(answer(x)));
        }

        private void ServeAsync(FakeWeb web, string path, Func<JsonElement, Task<HttpResponseMessage>> answer)
        {
            web.AnswersWith(ADDRESS + path, async request =>
            {
                if (!IsRunning)
                    throw new HttpRequestException("Nothing answered at localhost:11434.");

                string sent = await FakeWeb.SentAsync(request);
                JsonElement body = default;
                if (sent.Length > 0)
                    body = JsonSerializer.Deserialize<JsonElement>(sent);

                return await answer(body);
            });
        }

        private HttpResponseMessage List()
        {
            return Json(new { models = _models.Keys.Select(x => new { name = x, model = x, remote_host = _remoteHosts.GetValueOrDefault(x), size = 3_300_000_000 }) });
        }

        private HttpResponseMessage Describe(JsonElement request)
        {
            string model = ModelOf(request);
            if (!_models.TryGetValue(FullName(model), out string[]? capabilities))
                return NotFound(model);

            Dictionary<string, object> facts = new Dictionary<string, object>
            {
                ["general.architecture"] = "qwen35",
                ["general.parameter_count"] = 4_000_000_000,
                ["qwen35.context_length"] = ContextLength,
            };

            return Json(new { details = new { format = "gguf", family = "qwen35" }, model_info = facts, capabilities });
        }

        private HttpResponseMessage ListInMemory()
        {
            return Json(new { models = InMemory.Select(x => new { name = x.Key, model = x.Key, size = x.Value, size_vram = x.Value }) });
        }

        // No prompt and a keep_alive of 0 unload a model. StepinFlow asks nothing else here.
        private HttpResponseMessage Unload(JsonElement request)
        {
            string model = ModelOf(request);
            if (!_models.ContainsKey(FullName(model)))
                return NotFound(model);

            if (request.TryGetProperty("prompt", out JsonElement _) || request.GetProperty("keep_alive").GetInt32() != 0)
                throw new NotSupportedException("FakeOllama only unloads a model here.");

            InMemory.Remove(FullName(model));
            return Json(new { model, created_at = WRITTEN_AT, response = "", done = true, done_reason = "unload" });
        }

        private async Task<HttpResponseMessage> DownloadAsync(JsonElement request)
        {
            if (_download != null)
                return await _download.AnswerAsync();

            Has(ModelOf(request), "completion", "tools", "vision");

            if (!IsStreamed(request))
                return Json(new { status = "success" });

            return Lines(
                new { status = "pulling manifest" },
                new { status = "pulling 81fb60c7daa8", digest = "sha256:81fb60c7daa8", total = 3_300_000_000 },
                new { status = "pulling 81fb60c7daa8", digest = "sha256:81fb60c7daa8", total = 3_300_000_000, completed = 3_300_000_000 },
                new { status = "verifying sha256 digest" },
                new { status = "writing manifest" },
                new { status = "success" });
        }

        private async Task<HttpResponseMessage> ChatAsync(JsonElement request)
        {
            OllamaChat chat = Read(request);
            if (!_models.TryGetValue(FullName(chat.Model), out string[]? capabilities))
                return NotFound(chat.Model);

            if (chat.Tools.Count > 0 && !capabilities.Contains("tools"))
                return Refused(HttpStatusCode.BadRequest, $"{chat.Model} does not support tools");

            lock (Chats)
                Chats.Add(chat);

            if (_next.TryDequeue(out Func<OllamaChat, Task<HttpResponseMessage>>? next))
                return await next(chat);

            return _always(chat);
        }

        // Asked for the whole answer, it sends nothing before the last word.
        private static async Task<HttpResponseMessage> AnswerAsync(OllamaChat chat, OllamaStream stream)
        {
            HttpResponseMessage answer = await stream.AnswerAsync();
            if (IsStreamed(chat.Request))
                return answer;

            string lines = await answer.Content.ReadAsStringAsync();
            IEnumerable<string?> pieces = lines.Split('\n', StringSplitOptions.RemoveEmptyEntries)
                .Select(x => JsonSerializer.Deserialize<JsonElement>(x).GetProperty("message").GetProperty("content").GetString());

            return Written(chat, [string.Concat(pieces)]);
        }

        private static OllamaChat Read(JsonElement request)
        {
            List<OllamaMessage> messages = request.GetProperty("messages").EnumerateArray().Select(ReadMessage).ToList();

            List<string> tools = new List<string>();
            if (request.TryGetProperty("tools", out JsonElement offered) && offered.ValueKind == JsonValueKind.Array)
                tools = offered.EnumerateArray().Select(x => x.GetProperty("function").GetProperty("name").GetString()!).ToList();

            return new OllamaChat
            {
                Model = ModelOf(request),
                Instructions = string.Concat(messages.Where(x => x.Role == "system").Select(x => x.Text)),
                Messages = messages.Where(x => x.Role != "system").ToList(),
                Tools = tools,
                Request = request,
            };
        }

        private static OllamaMessage ReadMessage(JsonElement message)
        {
            List<byte[]> images = new List<byte[]>();
            if (message.TryGetProperty("images", out JsonElement sent) && sent.ValueKind == JsonValueKind.Array)
                images = sent.EnumerateArray().Select(x => x.GetBytesFromBase64()).ToList();

            return new OllamaMessage
            {
                Role = TextOf(message, "role"),
                Text = TextOf(message, "content"),
                Images = images,
                ToolName = TextOf(message, "tool_name"),
                ToolCallId = TextOf(message, "tool_call_id"),
            };
        }

        // Empty when it was left out.
        private static string TextOf(JsonElement message, string name)
        {
            if (!message.TryGetProperty(name, out JsonElement text))
                return string.Empty;

            return text.GetString() ?? string.Empty;
        }

        // Asked to stream, it sends a line for each piece and one that ends it. Otherwise all of it in one.
        private static HttpResponseMessage Written(OllamaChat chat, string[] pieces, params object[] toolCalls)
        {
            object[]? calls = null;
            if (toolCalls.Length > 0)
                calls = toolCalls;

            if (!IsStreamed(chat.Request))
                return Json(Line(chat, string.Concat(pieces), calls, isDone: true));

            List<object> lines = pieces.Where(x => x.Length > 0).Select(x => Line(chat, x, null, isDone: false)).ToList();
            if (calls != null)
                lines.Add(Line(chat, string.Empty, calls, isDone: false));

            lines.Add(Line(chat, string.Empty, null, isDone: true));

            return Lines(lines.ToArray());
        }

        private static bool IsStreamed(JsonElement request)
        {
            return !request.TryGetProperty("stream", out JsonElement stream) || stream.GetBoolean();
        }

        private static object Line(OllamaChat chat, string text, object[]? toolCalls, bool isDone)
        {
            return new { model = chat.Model, created_at = WRITTEN_AT, message = new { role = "assistant", content = text, tool_calls = toolCalls }, done = isDone };
        }

        private static HttpResponseMessage NotFound(string model)
        {
            return Refused(HttpStatusCode.NotFound, $"model '{model}' not found");
        }

        private static HttpResponseMessage Refused(HttpStatusCode status, string error)
        {
            return new HttpResponseMessage(status) { Content = new StringContent(JsonSerializer.Serialize(new { error })) };
        }

        private static HttpResponseMessage Json(object value)
        {
            return Lines(value);
        }

        private static HttpResponseMessage Lines(params object[] lines)
        {
            string body = string.Concat(lines.Select(x => JsonSerializer.Serialize(x, JSON) + "\n"));
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) };
        }

        private static string ModelOf(JsonElement request)
        {
            return request.GetProperty("model").GetString()!;
        }

        // A name without a tag is the latest one.
        private static string FullName(string model)
        {
            if (model.Contains(':'))
                return model;

            return $"{model}:latest";
        }
    }
}
