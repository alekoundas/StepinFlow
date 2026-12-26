using System.IO.Pipelines;
using System.Net;
using System.Text;
using System.Text.Json;
using static Tests.Shared.TestToken;

namespace Tests.Shared.Fakes
{
    /// <summary>
    /// An answer FakeOllama is still giving, written line by line by the test. As with Ollama, nothing
    /// at all arrives before the first line.
    /// </summary>
    public sealed class OllamaStream
    {
        private const string LOST = "The connection was lost.";

        private static readonly TimeSpan PATIENCE = TimeSpan.FromSeconds(30);

        private readonly Pipe _pipe = new Pipe();
        private readonly TaskCompletionSource _asked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _begun = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>What FakeOllama gives when it is asked.</summary>
        public async Task<HttpResponseMessage> AnswerAsync()
        {
            _asked.TrySetResult();
            await _begun.Task;

            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(_pipe.Reader.AsStream()) };
        }

        /// <summary>Done once it has been asked for.</summary>
        public Task AskedAsync()
        {
            return _asked.Task.WaitAsync(PATIENCE, Ct);
        }

        /// <summary>A few words of what the model writes.</summary>
        public Task WriteTextAsync(string text)
        {
            return WriteLineAsync(new { message = new { role = "assistant", content = text }, done = false });
        }

        public async Task WriteLineAsync(object line)
        {
            _begun.TrySetResult();
            await _pipe.Writer.WriteAsync(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(line) + "\n"), Ct);
        }

        public void End()
        {
            _begun.TrySetResult();
            _pipe.Writer.Complete();
        }

        /// <summary>The connection is lost part way.</summary>
        public void Break()
        {
            _begun.TrySetException(new HttpRequestException(LOST));
            _pipe.Writer.Complete(new IOException(LOST));
        }
    }
}
