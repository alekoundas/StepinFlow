using Core.Ports;
using Platform.Linux.DBus;
using Platform.Linux.Models;
using Tmds.DBus.Protocol;

namespace Platform.Linux.SystemActions
{
    /// <summary>
    /// Asks logind, over a connection to the system bus of its own for each action.
    /// </summary>
    internal sealed class SystemActionService : ISystemActionService
    {
        private readonly TimeProvider _timeProvider;
        private readonly string? _systemBus;
        private readonly string? _sessionBus;

        public SystemActionService(TimeProvider timeProvider) : this(timeProvider, DBusAddress.System, DBusAddress.Session)
        {
        }

        /// <summary>For a test, which brings buses of its own, so nothing really sleeps or shuts down.</summary>
        public SystemActionService(TimeProvider timeProvider, string? systemBus, string? sessionBus)
        {
            _timeProvider = timeProvider;
            _systemBus = systemBus;
            _sessionBus = sessionBus;
        }


        // ================================================================
        // Public methods
        // ================================================================

        public Task<string?> LockAsync(CancellationToken ct)
        {
            return AskAsync(DBusLogind.LockAsync, null, ct);
        }

        public Task<string?> SleepAsync(CancellationToken ct)
        {
            return AskAsync(DBusLogind.SleepAsync, DBusLogind.SLEEP, ct);
        }

        public Task<string?> ScheduleShutdownAsync(TimeSpan delay, CancellationToken ct)
        {
            return AskAsync((DBusConnection connection) => DBusLogind.ScheduleShutdownAsync(connection, _timeProvider.GetUtcNow() + delay), DBusLogind.SHUTDOWN, ct);
        }

        public Task<string?> CancelShutdownAsync(CancellationToken ct)
        {
            return AskAsync(DBusLogind.CancelShutdownAsync, null, ct);
        }


        // ================================================================
        // Private methods
        // ================================================================

        // Null when it is done, else why not. what is logind's name for it, or null where no program can
        // hold it back.
        private async Task<string?> AskAsync(Func<DBusConnection, Task> ask, string? what, CancellationToken ct)
        {
            if (string.IsNullOrEmpty(_systemBus))
                return "This system has no D-Bus system bus, which locking, sleeping and shutting down go through.";

            using DBusConnection connection = new DBusConnection(_systemBus);
            try
            {
                await connection.ConnectAsync();
                await ask(connection).WaitAsync(ct);
                return null;
            }
            catch (DBusErrorReplyException ex)
            {
                string? heldBack = null;
                if (what != null && DBusLogind.IsHeldBack(ex))
                    heldBack = await WhoHoldsBackAsync(connection, what).WaitAsync(ct);

                return heldBack ?? ex.ErrorMessage;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                return ex.Message;
            }
        }

        // logind refuses without saying which program holds it back. Null when none is found.
        private async Task<string?> WhoHoldsBackAsync(DBusConnection connection, string what)
        {
            try
            {
                List<PowerBlocker> blockers = await DBusLogind.ListBlockersAsync(connection, what);

                // GNOME's session manager holds it back for its programs, and knows which.
                if (blockers.RemoveAll(x => x.Reason == DBusGnomeSession.REASON) > 0 && !string.IsNullOrEmpty(_sessionBus))
                {
                    using DBusConnection session = new DBusConnection(_sessionBus);
                    await session.ConnectAsync();
                    blockers.AddRange(await DBusGnomeSession.ListBlockersAsync(session, what));
                }

                if (blockers.Count == 0)
                    return null;

                List<string> programs = new List<string>();
                foreach (PowerBlocker blocker in blockers)
                {
                    string program = blocker.Program;
                    if (blocker.Reason.Length > 0)
                        program += $" ({blocker.Reason})";

                    programs.Add(program);
                }

                string doing = "shutting down";
                if (what == DBusLogind.SLEEP)
                    doing = "sleeping";

                return $"This PC is kept from {doing} by {string.Join(", ", programs)}.";
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("[SystemAction] What holds it back could not be read: " + ex.Message);
                return null;
            }
        }
    }
}
