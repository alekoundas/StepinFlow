using System.Buffers.Binary;
using System.IO.Pipes;
using System.Text;
using Core.Enums;
using Core.Paths;
using Microsoft.Extensions.Logging.Abstractions;
using ProtoBuf;
using Transport.Ipc;
using Transport.Ipc.Protobuf;
using static Tests.Shared.TestToken;

namespace Transport.Tests.Ipc
{
    /// <summary>
    /// What the app tells the frontend without being asked, over the app's pipe, under a name of the
    /// test's own. It is live news: only a frontend that is there hears it.
    /// </summary>
    public sealed class IpcBroadcastPipeTests : IAsyncDisposable
    {
        private static readonly TimeSpan PATIENCE = TimeSpan.FromSeconds(10);

        private readonly string _folder = Directory.CreateTempSubdirectory("stepinflow-broadcasts-").FullName;
        private readonly CancellationTokenSource _closing = new CancellationTokenSource();
        private readonly PathService _paths;
        private readonly IpcBroadcastService _broadcasts;
        private readonly Task _listening;

        public IpcBroadcastPipeTests()
        {
            _paths = new PathService(_folder, _folder);
            IpcBroadcastPipe pipe = new IpcBroadcastPipe(_paths, NullLogger<IpcBroadcastPipe>.Instance);
            _broadcasts = new IpcBroadcastService(pipe);
            _listening = pipe.StartBackgroundService(_closing.Token);
        }

        public async ValueTask DisposeAsync()
        {
            await _closing.CancelAsync();
            await _listening.WaitAsync(PATIENCE, Ct);
            _closing.Dispose();
            Directory.Delete(_folder, recursive: true);
        }

        // A frontend that connects, hears one thing and goes away. As Electron does, it connects again
        // when the pipe it reached was the one closing.
        private async Task<IpcBroadcast> HearAsync()
        {
            for (int attempt = 1; ; attempt++)
            {
                await using NamedPipeClientStream frontend = new NamedPipeClientStream(".", _paths.GetPipePathBroadcast(), PipeDirection.InOut, PipeOptions.Asynchronous);

                try
                {
                    await frontend.ConnectAsync(PATIENCE, Ct);

                    byte[] prefix = new byte[4];
                    await frontend.ReadExactlyAsync(prefix, Ct).AsTask().WaitAsync(PATIENCE, Ct);
                    byte[] bytes = new byte[BinaryPrimitives.ReadInt32BigEndian(prefix)];
                    await frontend.ReadExactlyAsync(bytes, Ct).AsTask().WaitAsync(PATIENCE, Ct);

                    return Serializer.Deserialize<IpcBroadcast>(new ReadOnlyMemory<byte>(bytes));
                }
                catch (IOException) when (attempt < 10)
                {
                }
            }
        }

        // Over and over: what is told before the pipe has seen the frontend is dropped.
        private async Task<IpcBroadcast> TellAsync(string text)
        {
            Task<IpcBroadcast> hearing = HearAsync();
            while (!hearing.IsCompleted)
            {
                await _broadcasts.SendAsync(BroadcastTypeEnum.LOG, text);
                await Task.Delay(10, Ct);
            }

            return await hearing;
        }

        private static string TextOf(IpcBroadcast broadcast)
        {
            return Encoding.UTF8.GetString(broadcast.Payload.ShouldNotBeNull());
        }

        [Fact]
        public async Task It_arrives_under_its_name()
        {
            IpcBroadcast heard = await TellAsync("hello");

            (heard.Type, TextOf(heard)).ShouldBe(("LOG", "\"hello\""));
        }

        [Fact]
        public async Task What_was_told_while_nobody_was_there_is_not_told_later()
        {
            for (int i = 0; i < 2_000; i++)
                await _broadcasts.SendAsync(BroadcastTypeEnum.LOG, "old");

            TextOf(await TellAsync("new")).ShouldBe("\"new\"");
        }

        [Fact]
        public async Task A_frontend_that_comes_back_hears_what_happens_then()
        {
            TextOf(await TellAsync("first")).ShouldBe("\"first\"");

            TextOf(await TellAsync("second")).ShouldBe("\"second\"");
        }
    }
}
