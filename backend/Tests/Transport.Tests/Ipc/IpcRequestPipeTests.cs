using System.Buffers.Binary;
using System.Globalization;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using Core.Models.Database;
using Microsoft.Extensions.Logging.Abstractions;
using ProtoBuf;
using Transport.Ipc;
using Transport.Ipc.Protobuf;
using static Tests.Shared.TestToken;

namespace Transport.Tests.Ipc
{
    /// <summary>
    /// Calls over a real named pipe of the test's own, answered by the app: one that changes state holds
    /// back everything after it, the rest go side by side, and every answer arrives whole.
    /// </summary>
    public sealed class IpcRequestPipeTests : IAsyncDisposable
    {
        private const string OLLAMA = $"{TestModels.OLLAMA}/api/tags";
        private const string NO_MODELS = """{"models":[]}""";

        private static readonly TimeSpan PATIENCE = TimeSpan.FromSeconds(10);

        private readonly TestApp _app = new TestApp();
        private readonly string _name = "stepinflow-test-" + Guid.NewGuid().ToString("N");
        private readonly CancellationTokenSource _closing = new CancellationTokenSource();
        private readonly NamedPipeServerStream _server;
        private readonly NamedPipeClientStream _client;
        private Task _handling = Task.CompletedTask;

        // Buffered as the app's pipe is.
        public IpcRequestPipeTests()
        {
            _server = new NamedPipeServerStream(_name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 64 * 1024, 64 * 1024);
            _client = new NamedPipeClientStream(".", _name, PipeDirection.InOut, PipeOptions.Asynchronous);
        }

        public async ValueTask DisposeAsync()
        {
            await _closing.CancelAsync();
            await _client.DisposeAsync();
            await StoppedAsync();
            await _server.DisposeAsync();
            await _app.DisposeAsync();
            _closing.Dispose();
        }

        private async Task ConnectAsync()
        {
            Task waiting = _server.WaitForConnectionAsync(Ct);
            await _client.ConnectAsync(Ct);
            await waiting;

            IpcRequestPipe pipe = new IpcRequestPipe(_app.Service<IIpcDispatcher>(), NullLogger<IpcRequestPipe>.Instance);
            _handling = pipe.HandleRequestsAsync(_server, _closing.Token);
        }

        private static byte[] BytesOf(string action, string id, string payload)
        {
            using MemoryStream ms = new MemoryStream();
            Serializer.Serialize(ms, new IpcRequest { Action = action, CorrelationId = id, Payload = Encoding.UTF8.GetBytes(payload) });

            return ms.ToArray();
        }

        private async Task SendAsync(string action, string id, string payload = "{}")
        {
            byte[] bytes = BytesOf(action, id, payload);

            // No flush: on Windows it waits for the other end to have read everything.
            await SendLengthAsync(bytes.Length);
            await _client.WriteAsync(bytes, Ct).AsTask().WaitAsync(PATIENCE, Ct);
        }

        private async Task SendLengthAsync(int length)
        {
            byte[] prefix = new byte[4];
            BinaryPrimitives.WriteInt32BigEndian(prefix, length);
            await _client.WriteAsync(prefix, Ct);
        }

        private async Task<IpcResponse> ReceiveAsync()
        {
            byte[] prefix = new byte[4];
            await _client.ReadExactlyAsync(prefix, Ct).AsTask().WaitAsync(PATIENCE, Ct);

            byte[] bytes = new byte[BinaryPrimitives.ReadInt32BigEndian(prefix)];
            await _client.ReadExactlyAsync(bytes, Ct).AsTask().WaitAsync(PATIENCE, Ct);

            return Serializer.Deserialize<IpcResponse>(new ReadOnlyMemory<byte>(bytes));
        }

        private static JsonElement DataOf(IpcResponse response)
        {
            return JsonSerializer.Deserialize<JsonElement>(response.Payload).GetProperty("data");
        }

        private static int NumberOf(string? text)
        {
            return int.Parse(text ?? string.Empty, CultureInfo.InvariantCulture);
        }

        // Closing is how the loop ends; the cancellation it ends with is not a fault.
        private async Task StoppedAsync()
        {
            try
            {
                await _handling.WaitAsync(PATIENCE, Ct);
            }
            catch (OperationCanceledException)
            {
            }
        }

        [Fact]
        public async Task One_that_takes_long_holds_back_neither_a_read_nor_a_save()
        {
            TaskCompletionSource<string> models = new TaskCompletionSource<string>();
            _app.Web.Answers(OLLAMA, _ => models.Task);
            await ConnectAsync();

            await SendAsync("Lookup.aiModels", "models");
            await SendAsync("Flow.search", "search", "\"\"");
            (await ReceiveAsync()).CorrelationId.ShouldBe("search");
            await SendAsync("Flow.create", "save", """{"name":"Buy"}""");
            (await ReceiveAsync()).CorrelationId.ShouldBe("save");

            models.SetResult(NO_MODELS);
            (await ReceiveAsync()).CorrelationId.ShouldBe("models");
        }

        // A save after the read may be seen already, one before it always is.
        [Fact]
        public async Task A_read_sent_after_a_save_never_misses_it()
        {
            int id = _app.Database.SaveFlow(new Flow { Name = "0" });
            await ConnectAsync();

            for (int i = 1; i <= 20; i++)
            {
                await SendAsync("Flow.update", "save", $$"""{"id":{{id}},"name":"{{i}}"}""");
                await SendAsync("Flow.get", $"{i}", $"{id}");
            }

            for (int i = 0; i < 40; i++)
            {
                IpcResponse answer = await ReceiveAsync();
                if (answer.CorrelationId != "save")
                    NumberOf(DataOf(answer).GetProperty("name").GetString()).ShouldBeGreaterThanOrEqualTo(NumberOf(answer.CorrelationId));
            }
        }

        // Each answer a letter of its own, so two interleaved would show.
        [Fact]
        public async Task Large_answers_written_at_the_same_moment_arrive_whole()
        {
            List<int> ids = Enumerable.Range(0, 40).Select(x => _app.Database.SaveFlow(new Flow { Name = $"{x}", Description = new string((char)('0' + x), 200_000) })).ToList();
            await ConnectAsync();

            foreach (int id in ids)
                await SendAsync("Flow.get", $"{id}", $"{id}");

            for (int i = 0; i < ids.Count; i++)
            {
                IpcResponse answer = await ReceiveAsync();
                int asked = ids.IndexOf(NumberOf(answer.CorrelationId));
                DataOf(answer).GetProperty("description").GetString().ShouldBe(new string((char)('0' + asked), 200_000));
            }
        }

        // The buffer has 131,072 bytes, four of them for the length, and a larger one has twice as many or more.
        [Theory]
        [InlineData(131_068)]
        [InlineData(131_069)]
        [InlineData(131_072)]
        [InlineData(131_073)]
        [InlineData(1_048_577)]
        public async Task A_request_as_long_as_the_buffer_or_longer_arrives_whole(int length)
        {
            int rest = BytesOf("Flow.create", "save", FormOf(new string('x', 100_000))).Length - 100_000;
            string description = new string('x', length - rest);
            BytesOf("Flow.create", "save", FormOf(description)).Length.ShouldBe(length);
            await ConnectAsync();

            await SendAsync("Flow.create", "save", FormOf(description));
            string id = DataOf(await ReceiveAsync()).ToString();
            await SendAsync("Flow.get", "get", id);

            DataOf(await ReceiveAsync()).GetProperty("description").GetString().ShouldBe(description);
        }

        private static string FormOf(string description)
        {
            return $$"""{"name":"Buy","description":"{{description}}"}""";
        }

        // Before the services the answer uses are disposed.
        [Fact]
        public async Task Closing_waits_for_the_answers_still_going()
        {
            using ManualResetEventSlim isThere = new ManualResetEventSlim();
            TaskCompletionSource asked = new TaskCompletionSource();
            _app.Web.Answers(OLLAMA, _ =>
            {
                asked.SetResult();
                isThere.Wait(PATIENCE);
                return Task.FromResult(NO_MODELS);
            });
            await ConnectAsync();
            await SendAsync("Lookup.aiModels", "models");
            await asked.Task;

            await _closing.CancelAsync();
            await Task.Delay(200, Ct);
            _handling.IsCompleted.ShouldBeFalse();

            isThere.Set();
            await StoppedAsync();
            _handling.IsCompleted.ShouldBeTrue();
        }

        // The pipe is out of step: every length read after it would be wrong too.
        [Theory]
        [InlineData(-1)]
        [InlineData(int.MaxValue)]
        public async Task A_length_no_request_has_ends_the_connection(int length)
        {
            await ConnectAsync();

            await SendLengthAsync(length);

            await Should.NotThrowAsync(_handling.WaitAsync(PATIENCE, Ct));
        }

        [Fact]
        public async Task A_frontend_that_goes_away_in_the_middle_of_a_request_ends_the_connection()
        {
            await ConnectAsync();
            await SendLengthAsync(100);
            await _client.WriteAsync(new byte[10], Ct);

            await _client.DisposeAsync();

            await Should.NotThrowAsync(_handling.WaitAsync(PATIENCE, Ct));
        }

        [Fact]
        public async Task An_answer_nobody_is_left_to_read_is_dropped()
        {
            TaskCompletionSource<string> models = new TaskCompletionSource<string>();
            _app.Web.Answers(OLLAMA, _ => models.Task);
            await ConnectAsync();
            await SendAsync("Lookup.aiModels", "models");

            await _client.DisposeAsync();
            models.SetResult(NO_MODELS);

            await Should.NotThrowAsync(_handling.WaitAsync(PATIENCE, Ct));
        }
    }
}
