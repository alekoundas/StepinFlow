using Core.Enums;
using Core.Ports;
using Transport.Ipc.Protobuf;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Transport.Ipc
{
    internal sealed class IpcBroadcastService : IIpcBroadcastService
    {
        private readonly IpcBroadcastPipe _ipcBroadcastPipe;
        private static readonly JsonSerializerOptions _jsonOptions = new JsonSerializerOptions
        {
            //PropertyNameCaseInsensitive = true, // JS -> .Net
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase, // .Net -> JS
            ReferenceHandler = ReferenceHandler.IgnoreCycles, // Ignore circular objects
            Converters = { new JsonStringEnumConverter() } // Add Enum to string converter
        };

        public IpcBroadcastService(IpcBroadcastPipe ipcBroadcastPipe)
        {
            _ipcBroadcastPipe = ipcBroadcastPipe;
        }


        // ================================================================
        // Public methods
        // ================================================================
        public ValueTask SendAsync<T>(BroadcastTypeEnum type, T payload)
        {
            byte[] payloadBytes = JsonSerializer.SerializeToUtf8Bytes(payload, _jsonOptions);

            IpcBroadcast message = new IpcBroadcast
            {
                Type = type.ToString(), // TODO change to typed
                Payload = payloadBytes
            };
            return _ipcBroadcastPipe.BroadcastAsync(message);
        }
    }
}
