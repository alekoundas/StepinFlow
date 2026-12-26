using Platform.Linux.DBus;
using Tmds.DBus.Protocol;

namespace Platform.Linux.Input
{
    /// <summary>KDE's active layout, as KWin tells its panel's layout indicator. KWin answers only where the keymap has more than one.</summary>
    internal sealed class KdeActiveLayout : IActiveLayout, IDisposable
    {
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

            try
            {
                return (int)DBusCalls.WaitFor(DBusKdeKeyboard.GetLayoutAsync(_connection));
            }
            catch (TimeoutException)
            {
                throw new InvalidOperationException(NO_ANSWER);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(ex.Message);
            }
        }


        // ================================================================
        // Dispose
        // ================================================================

        public void Dispose()
        {
            _connection?.Dispose();
        }
    }
}
