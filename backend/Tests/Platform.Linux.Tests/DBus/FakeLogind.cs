using Tmds.DBus.Protocol;

namespace Platform.Linux.Tests.DBus
{
    /// <summary>
    /// Stands where logind stands, on a bus of the test's own, so nothing really locks, sleeps or
    /// shuts down. It answers as logind does and keeps what it was asked.
    /// </summary>
    public sealed class FakeLogind : IPathMethodHandler, IAsyncDisposable
    {
        private const string DBUS_MANAGER = "org.freedesktop.login1.Manager";
        private const string SESSION_PATH = "/org/freedesktop/login1/session/auto";

        private readonly TestBus _bus;
        private readonly DBusConnection _connection;
        private readonly List<Inhibitor> _inhibitors = new List<Inhibitor>();
        private readonly TaskCompletionSource _asleep = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        private FakeLogind(TestBus bus)
        {
            _bus = bus;
            _connection = new DBusConnection(bus.Address);
        }

        public string BusAddress
        {
            get { return _bus.Address; }
        }

        /// <summary>Each call but a read, as its object and its method.</summary>
        public List<string> Asked { get; } = new List<string>();

        /// <summary>What every action is refused with, when it should be, and the error's name.</summary>
        public string? WhyNot { get; set; }
        public string WhyNotError { get; set; } = "org.freedesktop.DBus.Error.AccessDenied";

        /// <summary>The name of the error for what a program blocks: systemd 257's, or the one before it.</summary>
        public string BlockedError { get; set; } = "org.freedesktop.login1.BlockedByInhibitorLock";

        /// <summary>What is scheduled, and when, in microseconds since 1970: the largest number for never.</summary>
        public string Scheduled { get; set; } = string.Empty;
        public ulong ScheduledAt { get; set; } = ulong.MaxValue;

        /// <summary>The person's session, as the desktop tells it.</summary>
        public bool IsLocked { get; set; }
        public bool IsIdle { get; set; }
        public bool IsInFront { get; set; } = true;

        /// <summary>How many times it has said how the person's session is.</summary>
        public int TimesTold { get; private set; }

        /// <summary>Done once it was asked to sleep and its answer is through.</summary>
        public Task Asleep
        {
            get { return _asleep.Task; }
        }

        public string Path
        {
            get { return "/org/freedesktop/login1"; }
        }

        // The sessions are under it.
        public bool HandlesChildPaths
        {
            get { return true; }
        }

        /// <summary>Skips the test where no bus can be made for it, as on Windows.</summary>
        public static async Task<FakeLogind> StartAsync()
        {
            FakeLogind logind = new FakeLogind(await TestBus.StartAsync());
            await logind._connection.ConnectAsync();
            logind._connection.AddMethodHandler(logind);
            await logind._connection.RequestNameAsync("org.freedesktop.login1", RequestNameOptions.None);

            return logind;
        }

        public void WakeUp()
        {
            SendPrepareForSleep(false);
        }

        /// <summary>As when it crashes.</summary>
        public void End()
        {
            _connection.Dispose();
        }

        /// <summary>The bus crashes, and everyone on it is cut off.</summary>
        public async Task CrashBusAsync()
        {
            await _bus.CrashAsync();
        }

        /// <summary>A program holds something back, such as "sleep:shutdown", and either blocks it or delays it.</summary>
        public void Inhibit(string what, string who, string why, string mode)
        {
            _inhibitors.Add(new Inhibitor(what, who, why, mode));
        }

        public ValueTask HandleMethodAsync(MethodContext context)
        {
            string method = context.Request.MemberAsString ?? string.Empty;
            bool isRead = method == "Get" || method == "GetAll" || method == "ListInhibitors";
            if (!isRead)
                Asked.Add($"{context.Request.PathAsString} {method}");

            if (!isRead && WhyNot != null)
            {
                context.ReplyError(WhyNotError, WhyNot);
                return ValueTask.CompletedTask;
            }

            Reader arguments = context.Request.GetBodyReader();

            switch (method)
            {
                case "Get":
                    ReplyScheduled(context);
                    break;

                case "GetAll" when context.Request.PathAsString == SESSION_PATH:
                    ReplySession(context);
                    TimesTold++;
                    break;

                case "ListInhibitors":
                    ReplyInhibitors(context);
                    break;

                case "ScheduleShutdown" when IsBlocked("shutdown"):
                case "Suspend" when IsBlocked("sleep"):
                    context.ReplyError(BlockedError, "Operation denied due to active block inhibitor");
                    break;

                case "ScheduleShutdown":
                    Scheduled = arguments.ReadString();
                    ScheduledAt = arguments.ReadUInt64();
                    ReplyDone(context);
                    break;

                case "CancelScheduledShutdown":
                    bool isCancelled = Scheduled.Length > 0;
                    Scheduled = string.Empty;
                    ScheduledAt = ulong.MaxValue;
                    ReplyWhether(context, isCancelled);
                    break;

                case "Lock":
                    ReplyDone(context);
                    break;

                // A sleep takes the schedule's place, at the time 0. The first false ends an earlier
                // sleep, and was still on its way.
                case "Suspend":
                    Scheduled = "suspend";
                    ScheduledAt = 0;
                    SendPrepareForSleep(false);
                    SendPrepareForSleep(true);
                    ReplyDone(context);
                    _ = TellAsleepAsync();
                    break;

                default:
                    context.ReplyUnknownMethodError();
                    break;
            }

            return ValueTask.CompletedTask;
        }

        public async ValueTask DisposeAsync()
        {
            _connection.Dispose();
            await _bus.DisposeAsync();
        }


        // ================================================================
        // Private methods
        // ================================================================

        private bool IsBlocked(string what)
        {
            return _inhibitors.Any(x => x.Mode == "block" && x.What.Split(':').Contains(what));
        }

        // The bus passes messages on in order, so its answer to this one comes after that reply is through.
        private async Task TellAsleepAsync()
        {
            await _connection.ListServicesAsync();
            _asleep.TrySetResult();
        }

        private void SendPrepareForSleep(bool isGoingToSleep)
        {
            using MessageWriter writer = _connection.GetMessageWriter();
            writer.WriteSignalHeader(null, Path, DBUS_MANAGER, "PrepareForSleep", "b");
            writer.WriteBool(isGoingToSleep);
            _connection.TrySendMessage(writer.CreateMessage());
        }

        private static void ReplyDone(MethodContext context)
        {
            using MessageWriter writer = context.CreateReplyWriter(null);
            context.Reply(writer.CreateMessage());
        }

        private static void ReplyWhether(MethodContext context, bool value)
        {
            using MessageWriter writer = context.CreateReplyWriter("b");
            writer.WriteBool(value);
            context.Reply(writer.CreateMessage());
        }

        private void ReplyScheduled(MethodContext context)
        {
            using MessageWriter writer = context.CreateReplyWriter("v");
            writer.WriteVariant(VariantValue.Struct(VariantValue.String(Scheduled), VariantValue.UInt64(ScheduledAt)));
            context.Reply(writer.CreateMessage());
        }

        private void ReplySession(MethodContext context)
        {
            using MessageWriter writer = context.CreateReplyWriter("a{sv}");
            writer.WriteDictionary(new Dictionary<string, VariantValue>
            {
                { "Type", VariantValue.String("wayland") },
                { "Active", VariantValue.Bool(IsInFront) },
                { "IdleHint", VariantValue.Bool(IsIdle) },
                { "LockedHint", VariantValue.Bool(IsLocked) },
            });
            context.Reply(writer.CreateMessage());
        }

        // The last two are the program's user and process.
        private void ReplyInhibitors(MethodContext context)
        {
            using MessageWriter writer = context.CreateReplyWriter("a(ssssuu)");
            ArrayStart list = writer.WriteArrayStart(DBusType.Struct);
            foreach (Inhibitor inhibitor in _inhibitors)
            {
                writer.WriteStructureStart();
                writer.WriteString(inhibitor.What);
                writer.WriteString(inhibitor.Who);
                writer.WriteString(inhibitor.Why);
                writer.WriteString(inhibitor.Mode);
                writer.WriteUInt32(1000);
                writer.WriteUInt32(4242);
            }
            writer.WriteArrayEnd(list);
            context.Reply(writer.CreateMessage());
        }


        // ================================================================
        // Private types
        // ================================================================

        private sealed record Inhibitor(string What, string Who, string Why, string Mode);
    }
}
