using Tmds.DBus.Protocol;

namespace Platform.Linux.DBus
{
    /// <summary>
    /// The desktop Session interface: an open session ending, whether the desktop or StepinFlow ends it.
    /// </summary>
    internal static class DBusSession
    {
        private const string DBUS_INTERFACE = "org.freedesktop.portal.Session"; // The session's Closed signal, and its Close


        // ================================================================
        // Public methods
        // ================================================================

        /// <summary>Calls onEnded, with why, when the desktop closes the session, its service goes or the connection drops.</summary>
        public static ValueTask<IDisposable> WatchClosedAsync(DBusConnection connection, string session, Action<string> onEnded)
        {
            return connection.WatchSignalAsync(DBusDesktop.DBUS_SERVICE, session, DBUS_INTERFACE, "Closed",
                (Message message, object? state) => true,
                (Notification<bool> notification) =>
                {
                    if (notification.HasValue)
                        onEnded("The desktop ended StepinFlow's access: someone stopped it there, or the screen was locked.");
                    else
                        onEnded("The connection to the desktop closed.");
                },
                ObserverFlags.EmitOnConnectionClosed | ObserverFlags.EmitOnConnectionFailed | ObserverFlags.EmitOnOwnerChanged,
                emitOnCapturedContext: false);
        }

        /// <summary>
        /// Close a session.
        /// </summary>
        public static void Close(DBusConnection connection, string session)
        {
            using MessageWriter writer = connection.GetMessageWriter();
            writer.WriteMethodCallHeader(DBusDesktop.DBUS_SERVICE, session, DBUS_INTERFACE, "Close", flags: MessageFlags.NoReplyExpected);
            MessageBuffer messageBuffer = writer.CreateMessage();

            connection.TrySendMessage(messageBuffer);
        }
    }
}
