using Tmds.DBus.Protocol;

namespace Platform.Linux.DBus
{
    /// <summary>
    /// The calls the desktop answers later, as they can wait on the person in a dialog. 
    /// Each gets a request object, whose Response signal carries the answer.
    /// </summary>
    internal static class DBusRequest
    {
        private const string DBUS_INTERFACE = "org.freedesktop.portal.Request";              // A request's Response signal, and its Close, which takes its dialog away
        private const string DBUS_REQUEST_PATH = "/org/freedesktop/portal/desktop/request/"; // Where each request's own object appears, which sends its answer

        private const uint RESPONSE_SUCCESS = 0;
        private const uint RESPONSE_CANCELLED = 1;


        // ================================================================
        // Public methods
        // ================================================================

        /// <summary>A handle_token. The last part of a request or a session path, new for each call.</summary>
        public static string NewToken()
        {
            return "stepinflow_" + Guid.NewGuid().ToString("N");
        }

        /// <summary>
        /// Sends a call made with handle_token token and waits for its answer. 
        /// Throws when the person refuses or the desktop ends it. Cancelling closes it, dialog and all.
        /// </summary>
        public static async Task<Dictionary<string, VariantValue>> CallAsync(DBusConnection connection, string token, MessageBuffer call, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();

            // The request path is known before the call, so the watch starts first.
            // The answer can come before the call own reply does.
            string path = DBUS_REQUEST_PATH + (connection.UniqueName ?? string.Empty).TrimStart(':').Replace('.', '_') + "/" + token;
            TaskCompletionSource<RequestResponse> response = new TaskCompletionSource<RequestResponse>(TaskCreationOptions.RunContinuationsAsynchronously);

            // Watch for the response.
            using IDisposable watch = await connection.WatchSignalAsync(DBusDesktop.DBUS_SERVICE, path, DBUS_INTERFACE, "Response",
                (Message message, object? state) => ReadResponse(message),
                (Notification<RequestResponse> notification) =>
                {
                    if (notification.HasValue)
                        response.TrySetResult(notification.Value);
                    else
                        response.TrySetException(new InvalidOperationException("The connection to the desktop closed.", notification.CompletionReason));
                },
                ObserverFlags.EmitOnConnectionClosed | ObserverFlags.EmitOnConnectionFailed | ObserverFlags.EmitOnOwnerChanged,
                emitOnCapturedContext: false);

            using CancellationTokenRegistration cancelled = ct.Register(() =>
            {
                MessageBuffer messageBuffer = CloseMessage(connection, path);
                connection.TrySendMessage(messageBuffer);
                response.TrySetCanceled(ct);
            });

            // Make the request to Desktop.
            await connection.CallMethodAsync(call, (Message message, object? state) => ReadObjectPath(message));
            RequestResponse answer = await response.Task;

            if (answer.Code == RESPONSE_CANCELLED)
                throw new InvalidOperationException("Access was refused in the desktop's dialog.");
            if (answer.Code != RESPONSE_SUCCESS)
                throw new InvalidOperationException("The desktop ended the request for access.");

            return answer.Results;
        }


        // ================================================================
        // Private methods
        // ================================================================

        private static MessageBuffer CloseMessage(DBusConnection connection, string path)
        {
            using MessageWriter writer = connection.GetMessageWriter();
            writer.WriteMethodCallHeader(DBusDesktop.DBUS_SERVICE, path, DBUS_INTERFACE, "Close", flags: MessageFlags.NoReplyExpected);
            return writer.CreateMessage();
        }

        // A request answer:
        // 0 when allowed
        // 1 when the person cancelled
        // 2 when it ended another way
        private static RequestResponse ReadResponse(Message message)
        {
            Reader reader = message.GetBodyReader();
            uint code = reader.ReadUInt32();
            Dictionary<string, VariantValue> results = reader.ReadDictionaryOfStringToVariantValue();
            return new RequestResponse(code, results);
        }

        // The call own reply. the path of the request, which CallAsync watches already.
        private static string ReadObjectPath(Message message)
        {
            Reader reader = message.GetBodyReader();
            return reader.ReadObjectPathAsString();
        }


        // ================================================================
        // Private types
        // ================================================================

        private sealed record RequestResponse(uint Code, Dictionary<string, VariantValue> Results);
    }
}
