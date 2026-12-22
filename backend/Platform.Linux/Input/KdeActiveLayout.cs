using Platform.Linux.DBus;
using System.Collections.Concurrent;
using Tmds.DBus.Protocol;

namespace Platform.Linux.Input
{
    /// <summary>KDE's active layout, as KWin tells its panel's layout indicator. KWin answers only where the keymap has more than one.</summary>
    public sealed class KdeActiveLayout : IActiveLayout, IDisposable
    {
        // KWin takes a few milliseconds. One that has not answered by then is stuck.
        private const int ANSWERS_WITHIN_MS = 5_000;

        private const string NO_BUS = "this session has no D-Bus session bus, which KWin is asked over.";
        private const string NO_ANSWER = "KWin does not answer.";

        // Connects with the first request, and anew after a break. Null in a session without a bus.
        private readonly DBusConnection? _connection;

        public KdeActiveLayout() : this(DBusAddress.Session)
        {
        }

        /// <summary>For a test, which brings a bus of its own, and KWin on it.</summary>
        public KdeActiveLayout(string? sessionBus)
        {
            if (!string.IsNullOrEmpty(sessionBus))
                _connection = new DBusConnection(new DBusConnectionOptions(sessionBus) { AutoConnect = true });
        }


        // ================================================================
        // Public methods
        // ================================================================

        public int Read()
        {
            if (_connection == null)
                throw new InvalidOperationException(NO_BUS);

            // Its own, so an answer that comes too late reaches nobody.
            BlockingCollection<Answer> answers = new BlockingCollection<Answer>();
            _ = AskAsync(_connection, answers);

            if (!answers.TryTake(out Answer? answer, ANSWERS_WITHIN_MS))
                throw new InvalidOperationException(NO_ANSWER);

            if (answer.WhyNot.Length > 0)
                throw new InvalidOperationException(answer.WhyNot);

            return answer.Layout;
        }


        // ================================================================
        // Private methods
        // ================================================================

        // Never throws.
        private static async Task AskAsync(DBusConnection connection, BlockingCollection<Answer> answers)
        {
            try
            {
                uint layout = await DBusKdeKeyboard.GetLayoutAsync(connection);
                answers.Add(new Answer((int)layout, string.Empty));
            }
            catch (Exception ex)
            {
                answers.Add(new Answer(0, ex.Message));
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
        private sealed record Answer(int Layout, string WhyNot);
    }
}
