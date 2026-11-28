using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.IO.Pipes;

using Microsoft.Extensions.Logging.Abstractions;
using ProtoBuf;
using Transport.Ipc;
using Transport.Ipc.Models;
using Transport.Ipc.Protobuf;

namespace Transport.Tests.Ipc
{
    /// <summary>
    /// The order requests are answered in, over a real named pipe of the test's own: one that waits
    /// its turn holds back everything after it, the rest go side by side, and every answer arrives
    /// whole.
    /// </summary>
    public sealed class IpcRequestPipeTests : IAsyncDisposable
    {
        private static readonly TimeSpan PATIENCE = TimeSpan.FromSeconds(10);

        private readonly string _name = "stepinflow-test-" + Guid.NewGuid().ToString("N");
        private readonly HeldDispatcher _dispatcher = new HeldDispatcher();
        private readonly CancellationTokenSource _closing = new CancellationTokenSource();
        private readonly NamedPipeServerStream _server;
        private readonly NamedPipeClientStream _client;
        private Task _handling = Task.CompletedTask;

        // Buffered as the app's pipe is: with none, a request sent while one is held in its turn
        // would wait for the read that the turn is holding back.
        public IpcRequestPipeTests()
        {
            _server = new NamedPipeServerStream(_name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 64 * 1024, 64 * 1024);
            _client = new NamedPipeClientStream(".", _name, PipeDirection.InOut, PipeOptions.Asynchronous);
        }

        private static CancellationToken Ct
        {
            get { return TestContext.Current.CancellationToken; }
        }

        public async ValueTask DisposeAsync()
        {
            _dispatcher.ReleaseAll();
            await _closing.CancelAsync();
            await _client.DisposeAsync();
            await StoppedAsync();
            await _server.DisposeAsync();
            _closing.Dispose();
        }

        private async Task ConnectAsync()
        {
            Task waiting = _server.WaitForConnectionAsync(Ct);
            await _client.ConnectAsync(Ct);
            await waiting;

            IpcRequestPipe pipe = new IpcRequestPipe(_dispatcher, NullLogger<IpcRequestPipe>.Instance);
            _handling = pipe.HandleRequestsAsync(_server, _closing.Token);
        }

        private async Task SendAsync(string action, string id)
        {
            using MemoryStream ms = new MemoryStream();
            Serializer.Serialize(ms, new IpcRequest { Action = action, CorrelationId = id });
            byte[] bytes = ms.ToArray();

            byte[] prefix = new byte[4];
            BinaryPrimitives.WriteInt32BigEndian(prefix, bytes.Length);

            // No flush: on Windows it waits for the other end to have read everything.
            await _client.WriteAsync(prefix, Ct);
            await _client.WriteAsync(bytes, Ct);
        }

        private async Task<IpcResponse> ReceiveAsync()
        {
            byte[] prefix = new byte[4];
            await _client.ReadExactlyAsync(prefix, Ct).AsTask().WaitAsync(PATIENCE, Ct);

            byte[] bytes = new byte[BinaryPrimitives.ReadInt32BigEndian(prefix)];
            await _client.ReadExactlyAsync(bytes, Ct).AsTask().WaitAsync(PATIENCE, Ct);

            return Serializer.Deserialize<IpcResponse>(new ReadOnlyMemory<byte>(bytes));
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
        public async Task Requests_that_change_nothing_are_answered_side_by_side()
        {
            await ConnectAsync();
            _dispatcher.Release("page");

            await SendAsync("Read.explain", "explain");
            await SendAsync("Read.page", "page");

            (await ReceiveAsync()).CorrelationId.ShouldBe("page");

            _dispatcher.Release("explain");
            (await ReceiveAsync()).CorrelationId.ShouldBe("explain");
        }

        // So nothing reads the state from before a change it was sent after.
        [Fact]
        public async Task A_request_that_changes_state_holds_back_every_request_after_it()
        {
            await ConnectAsync();
            _dispatcher.Release("page");

            await SendAsync("Write.save", "save");
            await SendAsync("Read.page", "page");
            await _dispatcher.StartedAsync("save");

            Task<IpcResponse> first = ReceiveAsync();
            await Task.Delay(200, Ct);
            first.IsCompleted.ShouldBeFalse();
            _dispatcher.HasStarted("page").ShouldBeFalse();

            _dispatcher.Release("save");
            (await first).CorrelationId.ShouldBe("save");
            (await ReceiveAsync()).CorrelationId.ShouldBe("page");
        }

        // A read going already keeps the database's snapshot it started with.
        [Fact]
        public async Task A_request_that_changes_state_does_not_wait_for_the_ones_already_going()
        {
            await ConnectAsync();
            _dispatcher.Release("save");

            await SendAsync("Read.explain", "explain");
            await _dispatcher.StartedAsync("explain");
            await SendAsync("Write.save", "save");

            (await ReceiveAsync()).CorrelationId.ShouldBe("save");

            _dispatcher.Release("explain");
            (await ReceiveAsync()).CorrelationId.ShouldBe("explain");
        }

        [Fact]
        public async Task Answers_written_at_the_same_moment_arrive_whole()
        {
            await ConnectAsync();
            List<string> ids = Enumerable.Range(0, 40).Select(x => "screenshot " + x).ToList();

            foreach (string id in ids)
                await SendAsync("Read.screenshot", id);

            foreach (string id in ids)
                await _dispatcher.StartedAsync(id);

            // Each answer its own byte, so two interleaved would show.
            for (int i = 0; i < ids.Count; i++)
                _dispatcher.Release(ids[i], Enumerable.Repeat((byte)i, 200_000).ToArray());

            List<IpcResponse> answers = new List<IpcResponse>();
            for (int i = 0; i < ids.Count; i++)
                answers.Add(await ReceiveAsync());

            answers.Select(x => x.CorrelationId).ShouldBe(ids, ignoreOrder: true);
            foreach (IpcResponse answer in answers)
            {
                byte expected = (byte)ids.IndexOf(answer.CorrelationId);
                answer.Payload.Length.ShouldBe(200_000);
                answer.Payload.ShouldAllBe(x => x == expected);
            }
        }

        // Before the services the answer uses are disposed.
        [Fact]
        public async Task Closing_waits_for_the_answers_still_going()
        {
            await ConnectAsync();
            await SendAsync("Read.explain", "explain");
            await _dispatcher.StartedAsync("explain");

            await _closing.CancelAsync();
            await Task.Delay(200, Ct);
            _handling.IsCompleted.ShouldBeFalse();

            _dispatcher.Release("explain");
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

            byte[] prefix = new byte[4];
            BinaryPrimitives.WriteInt32BigEndian(prefix, length);
            await _client.WriteAsync(prefix, Ct);

            await Should.NotThrowAsync(_handling.WaitAsync(PATIENCE, Ct));
        }


        // ================================================================
        // Private types
        // ================================================================

        // An action starting Write. waits its turn, as a save does, and any other goes side by
        // side. Each is answered once the test releases it, or at once when released before it came.
        private sealed class HeldDispatcher : IIpcDispatcher
        {
            private readonly ConcurrentDictionary<string, Hold> _holds = new ConcurrentDictionary<string, Hold>();

            public IpcCall Prepare(IpcRequest request, CancellationToken ct)
            {
                Hold hold = HoldOf(request.CorrelationId);
                bool waitsItsTurn = request.Action.StartsWith("Write.", StringComparison.Ordinal);

                return new IpcCall
                {
                    WaitsItsTurn = waitsItsTurn,
                    Answer = async () =>
                    {
                        hold.Started.TrySetResult();
                        byte[] payload = await hold.Released.Task;

                        return new IpcResponse { Action = request.Action, CorrelationId = request.CorrelationId, Payload = payload };
                    }
                };
            }

            public Task StartedAsync(string id)
            {
                return HoldOf(id).Started.Task.WaitAsync(PATIENCE);
            }

            public bool HasStarted(string id)
            {
                return HoldOf(id).Started.Task.IsCompleted;
            }

            public void Release(string id, byte[]? payload = null)
            {
                HoldOf(id).Released.TrySetResult(payload ?? []);
            }

            public void ReleaseAll()
            {
                foreach (Hold hold in _holds.Values)
                    hold.Released.TrySetResult([]);
            }

            private Hold HoldOf(string id)
            {
                return _holds.GetOrAdd(id, _ => new Hold(
                    new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously),
                    new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously)));
            }
        }

        private sealed record Hold(TaskCompletionSource Started, TaskCompletionSource<byte[]> Released);
    }
}
