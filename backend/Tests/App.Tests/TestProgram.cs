using System.Buffers.Binary;
using System.Diagnostics;
using System.Globalization;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using Core.Enums;
using ProtoBuf;
using Transport.Ipc.Protobuf;
using static Tests.Shared.TestToken;

namespace App.Tests
{
    /// <summary>
    /// The whole program, started as Electron starts it, in a home folder of the test's. It hears nothing
    /// of the desktop the tests are started from, so it asks that one for no permission.
    /// </summary>
    internal sealed class TestProgram : IAsyncDisposable
    {
        private static readonly TimeSpan PATIENCE = TimeSpan.FromSeconds(60);

        private readonly Process _process;
        private readonly Task<string> _output;
        private readonly Task<string> _errors;
        private readonly NamedPipeClientStream _requests;
        private readonly NamedPipeClientStream _events;

        public TestProgram(string home, params (string Name, string Value)[] variables)
        {
            string runtime = Directory.CreateDirectory(Path.Combine(home, "run")).FullName;
            _requests = new NamedPipeClientStream(".", Path.Combine(runtime, "stepinflow-request.sock"), PipeDirection.InOut, PipeOptions.Asynchronous);
            _events = new NamedPipeClientStream(".", Path.Combine(runtime, "stepinflow-broadcast.sock"), PipeDirection.InOut, PipeOptions.Asynchronous);

            ProcessStartInfo start = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "App"))
            {
                WorkingDirectory = home, // As from the desktop's menu.
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };

            // All it keeps of the test's own is where .NET and the system's programs are.
            List<string> others = start.Environment.Keys.Except(["PATH", "DOTNET_ROOT"]).ToList();
            foreach (string name in others)
                start.Environment.Remove(name);

            start.Environment["HOME"] = home;
            start.Environment["TMPDIR"] = home;
            start.Environment["XDG_RUNTIME_DIR"] = runtime;
            start.Environment["ORT_DISABLE_TELEMETRY"] = "1";
            foreach ((string name, string value) in variables)
                start.Environment[name] = value;

            _process = Process.Start(start)!;
            _output = _process.StandardOutput.ReadToEndAsync(Ct);
            _errors = _process.StandardError.ReadToEndAsync(Ct);
        }


        // ================================================================
        // Public methods
        // ================================================================

        /// <summary>One call of the frontend's, answered with this data.</summary>
        public async Task<JsonElement> AskAsync(string action, object payload)
        {
            if (!_requests.IsConnected)
                await _requests.ConnectAsync(PATIENCE, Ct);

            using MemoryStream message = new MemoryStream();
            Serializer.Serialize(message, new IpcRequest { Action = action, CorrelationId = "1", Payload = JsonSerializer.SerializeToUtf8Bytes(payload) });

            byte[] length = new byte[4];
            BinaryPrimitives.WriteInt32BigEndian(length, (int)message.Length);
            await _requests.WriteAsync(length, Ct);
            await _requests.WriteAsync(message.ToArray(), Ct);

            IpcResponse response = await ReadAsync<IpcResponse>(_requests);
            response.Error.ShouldBeNullOrEmpty();
            JsonElement answer = JsonSerializer.Deserialize<JsonElement>(response.Payload);
            answer.GetProperty("isSuccess").GetBoolean().ShouldBeTrue(answer.ToString());

            return answer.GetProperty("data");
        }

        /// <summary>From here on the frontend is there to be told things.</summary>
        public Task ListenAsync()
        {
            return _events.ConnectAsync(PATIENCE, Ct);
        }

        /// <summary>Done once the frontend has been told this, whatever else it is told before.</summary>
        public async Task HearAsync(BroadcastTypeEnum type, string text)
        {
            IpcBroadcast told;
            do
                told = await ReadAsync<IpcBroadcast>(_events);
            while (told.Type != type.ToString() || Encoding.UTF8.GetString(told.Payload ?? []) != text);
        }

        /// <summary>Closes its input, which is how Electron ends it, and gives its exit code.</summary>
        public Task<int> CloseAsync()
        {
            _process.StandardInput.Close();
            return EndedAsync();
        }

        /// <summary>Ends it as the system does when the person signs out, and gives its exit code.</summary>
        public async Task<int> TerminateAsync()
        {
            using Process kill = Process.Start("kill", ["-TERM", _process.Id.ToString(CultureInfo.InvariantCulture)]);
            await kill.WaitForExitAsync(Ct);

            return await EndedAsync();
        }

        public Task KillAsync()
        {
            _process.Kill();
            return EndedAsync();
        }

        /// <summary>All it wrote, once it has ended.</summary>
        public Task<string> OutputAsync()
        {
            return _output.WaitAsync(PATIENCE, Ct);
        }

        /// <summary>All it wrote as an error, once it has ended.</summary>
        public Task<string> ErrorsAsync()
        {
            return _errors.WaitAsync(PATIENCE, Ct);
        }

        public async ValueTask DisposeAsync()
        {
            _process.Kill();
            await _process.WaitForExitAsync(CancellationToken.None);
            _process.Dispose();
            await _requests.DisposeAsync();
            await _events.DisposeAsync();
        }


        // ================================================================
        // Private methods
        // ================================================================

        private async Task<int> EndedAsync()
        {
            await _process.WaitForExitAsync(Ct).WaitAsync(PATIENCE, Ct);
            return _process.ExitCode;
        }

        private static async Task<T> ReadAsync<T>(NamedPipeClientStream pipe)
        {
            byte[] length = new byte[4];
            await pipe.ReadExactlyAsync(length, Ct).AsTask().WaitAsync(PATIENCE, Ct);
            byte[] message = new byte[BinaryPrimitives.ReadInt32BigEndian(length)];
            await pipe.ReadExactlyAsync(message, Ct).AsTask().WaitAsync(PATIENCE, Ct);

            return Serializer.Deserialize<T>(new ReadOnlyMemory<byte>(message));
        }
    }
}
