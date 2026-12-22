using Platform.Linux.DBus;
using System.Collections.Concurrent;
using Tmds.DBus.Protocol;

namespace Platform.Linux.Input
{
    /// <summary>KDE's keyboard layouts, which KWin switches for any program that asks, as it does for its panel's switcher.</summary>
    public sealed class KdeLayoutSwitch : ILayoutSwitch, IDisposable
    {
        // KWin takes a few milliseconds. One that has not answered by then is stuck.
        private const int ANSWERS_WITHIN_MS = 5_000;

        private const string NO_BUS = "this session has no D-Bus session bus, which KWin is asked over.";
        private const string NO_ANSWER = "KWin does not answer.";
        private const string NO_SUCH_LAYOUT = "the keyboard layouts changed while it was typed.";

        // Connects with the first request, and anew after a break. Null in a session without a bus.
        private readonly DBusConnection? _connection;

        public KdeLayoutSwitch() : this(DBusAddress.Session)
        {
        }

        /// <summary>For a test, which brings a bus of its own, and KWin on it.</summary>
        public KdeLayoutSwitch(string? sessionBus)
        {
            if (!string.IsNullOrEmpty(sessionBus))
                _connection = new DBusConnection(new DBusConnectionOptions(sessionBus) { AutoConnect = true });
        }


        // ================================================================
        // Public methods
        // ================================================================

        public int ActiveLayout()
        {
            return (int)Ask((DBusConnection connection) => DBusKdeKeyboard.GetLayoutAsync(connection));
        }

        public void SwitchTo(int layout)
        {
            if (!Ask((DBusConnection connection) => DBusKdeKeyboard.SetLayoutAsync(connection, (uint)layout)))
                throw new InvalidOperationException(NO_SUCH_LAYOUT);
        }


        // ================================================================
        // Private methods
        // ================================================================

        private T Ask<T>(Func<DBusConnection, Task<T>> call)
        {
            if (_connection == null)
                throw new InvalidOperationException(NO_BUS);

            // Its own, so an answer that comes too late reaches nobody.
            BlockingCollection<Answer<T>> answers = new BlockingCollection<Answer<T>>();
            _ = AskAsync(_connection, call, answers);

            if (!answers.TryTake(out Answer<T>? answer, ANSWERS_WITHIN_MS))
                throw new InvalidOperationException(NO_ANSWER);

            if (answer.WhyNot.Length > 0)
                throw new InvalidOperationException(answer.WhyNot);

            return answer.Value;
        }

        // Never throws.
        private static async Task AskAsync<T>(DBusConnection connection, Func<DBusConnection, Task<T>> call, BlockingCollection<Answer<T>> answers)
        {
            try
            {
                answers.Add(new Answer<T>(await call(connection), string.Empty));
            }
            catch (Exception ex)
            {
                answers.Add(new Answer<T>(default!, ex.Message));
            }
        }


        // ================================================================
        // Dispose
        // ================================================================

        public void Dispose()
        {
            _connection?.Dispose();
        }


        // ================================================================
        // Private types
        // ================================================================

        // What KWin said, or why nothing did.
        private sealed record Answer<T>(T Value, string WhyNot);
    }
}
