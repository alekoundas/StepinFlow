using Platform.Linux.Models;
using Tmds.DBus.Protocol;

namespace Platform.Linux.DBus
{
    /// <summary>
    /// logind, the part of systemd that knows who is signed in and whether they are there, and locks,
    /// sleeps and shuts down the PC. It is on the system bus, not on the person's own, and takes these
    /// from whoever sits at the PC without a password. The desktop's own Suspend and Power Off ask it
    /// too.
    /// </summary>
    internal static class DBusLogind
    {
        // What a program can hold back, as logind names it.
        public const string SLEEP = "sleep";
        public const string SHUTDOWN = "shutdown";

        private const string DBUS_SERVICE = "org.freedesktop.login1";
        private const string DBUS_OBJECT_PATH = "/org/freedesktop/login1";
        private const string DBUS_MANAGER = "org.freedesktop.login1.Manager";            // Sleep and shutdown, which are the whole PC's
        private const string DBUS_SESSION = "org.freedesktop.login1.Session";            // One sign-in, which is what locks
        private const string DBUS_SESSION_PATH = "/org/freedesktop/login1/session/auto"; // The person's own. "self" fails for an app started from the desktop's menu, which belongs to no session
        private const string DBUS_PROPERTIES = "org.freedesktop.DBus.Properties";

        private const string POWER_OFF = "poweroff";


        // ================================================================
        // Public methods
        // ================================================================

        /// <summary>Has logind tell the desktop to lock, which it does on its own after.</summary>
        public static async Task LockAsync(DBusConnection connection)
        {
            MessageBuffer messageBuffer = CallMessage(connection, DBUS_SESSION_PATH, DBUS_SESSION, "Lock");
            await connection.CallMethodAsync(messageBuffer);
        }

        /// <summary>Puts the PC to sleep and answers once it is awake again.</summary>
        public static async Task SleepAsync(DBusConnection connection)
        {
            // logind answers the call before the PC sleeps. Its signal says true on the way in and
            // false on the way out; a false with no true before it ends an earlier sleep.
            bool isAsleep = false;
            TaskCompletionSource awake = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            using IDisposable watch = await connection.WatchSignalAsync(DBUS_SERVICE, DBUS_OBJECT_PATH, DBUS_MANAGER, "PrepareForSleep",
                (Message message, object? state) => ReadBool(message),
                (Notification<bool> notification) =>
                {
                    if (!notification.HasValue)
                        awake.TrySetException(notification.CompletionReason ?? new InvalidOperationException("The connection to logind closed."));
                    else if (notification.Value)
                        isAsleep = true;
                    else if (isAsleep)
                        awake.TrySetResult();
                },
                ObserverFlags.EmitOnConnectionClosed,
                emitOnCapturedContext: false);

            MessageBuffer messageBuffer = SuspendMessage(connection);
            await connection.CallMethodAsync(messageBuffer);
            await awake.Task;
        }

        /// <summary>Throws when one is scheduled already, as Windows refuses: logind would replace it without a word.</summary>
        public static async Task ScheduleShutdownAsync(DBusConnection connection, DateTimeOffset at)
        {
            // What is scheduled and when, (st). Only the time tells: it is the largest number while
            // nothing is, and 0 after a sleep, which leaves its own name there.
            MessageBuffer messageBuffer = ScheduledShutdownMessage(connection);
            VariantValue scheduled = await connection.CallMethodAsync(messageBuffer, (Message message, object? state) => ReadVariant(message));
            ulong when = DBusReplies.Unwrap(DBusReplies.Unwrap(scheduled).GetItem(1)).GetUInt64();
            if (when != 0 && when != ulong.MaxValue)
                throw new InvalidOperationException("A shutdown or a restart is already scheduled.");

            messageBuffer = ScheduleShutdownMessage(connection, at);
            await connection.CallMethodAsync(messageBuffer);
        }

        /// <summary>Does nothing when none is scheduled.</summary>
        public static async Task CancelShutdownAsync(DBusConnection connection)
        {
            MessageBuffer messageBuffer = CallMessage(connection, DBUS_OBJECT_PATH, DBUS_MANAGER, "CancelScheduledShutdown");
            await connection.CallMethodAsync(messageBuffer);
        }

        /// <summary>Whether a program holding it back is why logind refused, which systemd says by name since 257.</summary>
        public static bool IsHeldBack(DBusErrorReplyException refusal)
        {
            return refusal.ErrorName == "org.freedesktop.login1.BlockedByInhibitorLock"
                || refusal.ErrorName == "org.freedesktop.DBus.Error.InteractiveAuthorizationRequired";
        }

        /// <summary>The programs holding back SLEEP or SHUTDOWN, as each told logind. One that only delays it is none.</summary>
        public static async Task<List<PowerBlocker>> ListBlockersAsync(DBusConnection connection, string what)
        {
            MessageBuffer messageBuffer = CallMessage(connection, DBUS_OBJECT_PATH, DBUS_MANAGER, "ListInhibitors");
            return await connection.CallMethodAsync(messageBuffer, (Message message, object? state) => ReadBlockers(message, what));
        }

        /// <summary>
        /// Whether the person is away from their screen: it is locked or has gone idle, as the desktop
        /// tells logind, or another account has it.
        /// </summary>
        public static async Task<bool> IsPersonAwayAsync(DBusConnection connection)
        {
            MessageBuffer messageBuffer = SessionMessage(connection);
            Dictionary<string, VariantValue> session = await connection.CallMethodAsync(messageBuffer, (Message message, object? state) => ReadProperties(message));

            bool isLocked = DBusReplies.Unwrap(session["LockedHint"]).GetBool();
            bool isIdle = DBusReplies.Unwrap(session["IdleHint"]).GetBool();
            bool isInFront = DBusReplies.Unwrap(session["Active"]).GetBool();
            return isLocked || isIdle || !isInFront;
        }


        // ================================================================
        // Private methods
        // ================================================================

        // The calls' messages: the header names the interface and the method, then the arguments
        // follow in the order of the method's signature.
        private static MessageBuffer CallMessage(DBusConnection connection, string path, string @interface, string method)
        {
            using MessageWriter writer = connection.GetMessageWriter();
            writer.WriteMethodCallHeader(DBUS_SERVICE, path, @interface, method);
            return writer.CreateMessage();
        }

        private static MessageBuffer SuspendMessage(DBusConnection connection)
        {
            using MessageWriter writer = connection.GetMessageWriter();
            writer.WriteMethodCallHeader(DBUS_SERVICE, DBUS_OBJECT_PATH, DBUS_MANAGER, "Suspend", "b");
            writer.WriteBool(false); // Interactive: whether to ask for a password where one is needed, rather than refuse
            return writer.CreateMessage();
        }

        private static MessageBuffer ScheduledShutdownMessage(DBusConnection connection)
        {
            using MessageWriter writer = connection.GetMessageWriter();
            writer.WriteMethodCallHeader(DBUS_SERVICE, DBUS_OBJECT_PATH, DBUS_PROPERTIES, "Get", "ss");
            writer.WriteString(DBUS_MANAGER);
            writer.WriteString("ScheduledShutdown");
            return writer.CreateMessage();
        }

        private static MessageBuffer SessionMessage(DBusConnection connection)
        {
            using MessageWriter writer = connection.GetMessageWriter();
            writer.WriteMethodCallHeader(DBUS_SERVICE, DBUS_SESSION_PATH, DBUS_PROPERTIES, "GetAll", "s");
            writer.WriteString(DBUS_SESSION);
            return writer.CreateMessage();
        }

        private static MessageBuffer ScheduleShutdownMessage(DBusConnection connection, DateTimeOffset at)
        {
            using MessageWriter writer = connection.GetMessageWriter();
            writer.WriteMethodCallHeader(DBUS_SERVICE, DBUS_OBJECT_PATH, DBUS_MANAGER, "ScheduleShutdown", "st");
            writer.WriteString(POWER_OFF);
            writer.WriteUInt64((ulong)(at - DateTimeOffset.UnixEpoch).TotalMicroseconds);
            return writer.CreateMessage();
        }

        private static bool ReadBool(Message message)
        {
            Reader reader = message.GetBodyReader();
            return reader.ReadBool();
        }

        private static VariantValue ReadVariant(Message message)
        {
            Reader reader = message.GetBodyReader();
            return reader.ReadVariantValue();
        }

        private static Dictionary<string, VariantValue> ReadProperties(Message message)
        {
            Reader reader = message.GetBodyReader();
            return reader.ReadDictionaryOfStringToVariantValue();
        }

        // A lock for each program, (ssssuu): what it holds back, split by colons, then the program,
        // its reason, "block" or "delay", and its user and process.
        private static List<PowerBlocker> ReadBlockers(Message message, string what)
        {
            List<PowerBlocker> blockers = new List<PowerBlocker>();

            Reader reader = message.GetBodyReader();
            ArrayEnd end = reader.ReadArrayStart(DBusType.Struct);
            while (reader.HasNext(end))
            {
                reader.AlignStruct();
                string heldBack = reader.ReadString();
                string program = reader.ReadString();
                string reason = reader.ReadString();
                string mode = reader.ReadString();
                reader.ReadUInt32();
                reader.ReadUInt32();

                if (mode == "block" && heldBack.Split(':').Contains(what))
                    blockers.Add(new PowerBlocker { Program = program, Reason = reason });
            }

            return blockers;
        }
    }
}
