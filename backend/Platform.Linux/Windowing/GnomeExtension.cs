using Platform.Linux.DBus;
using Platform.Linux.Models;
using Platform.Linux.RemoteDesktop;
using Platform.Linux.Windowing.Models;
using Tmds.DBus.Protocol;

namespace Platform.Linux.Windowing
{
    /// <summary>
    /// StepinFlow's extension inside GNOME Shell, gnome-extension/extension.js, which finds, places and
    /// closes GNOME's windows. Window control, one of Home's permissions, puts it there.
    /// </summary>
    internal sealed class GnomeExtension : IWindowScript, IDisposable
    {
        private const string NO_BUS = "this session has no D-Bus session bus, which GNOME Shell is asked over.";
        private const string NO_ANSWER = "GNOME Shell does not answer.";
        private const string NOT_THERE = "window control is off. Allow it on Home. GNOME also turns it off while the screen is locked.";

        private readonly string _unsupportedReason;

        // Connects with the first request, and anew after a break. Null in a session without a bus.
        private readonly DBusConnection? _connection;

        public GnomeExtension() : this(DBusAddress.Session, DesktopEnvironment.UnsupportedReason())
        {
        }

        /// <summary>For a test, which brings a bus of its own, and GNOME Shell on it.</summary>
        public GnomeExtension(string? sessionBus, string unsupportedReason)
        {
            _unsupportedReason = unsupportedReason;
            if (!string.IsNullOrEmpty(sessionBus))
                _connection = new DBusConnection(new DBusConnectionOptions(sessionBus) { AutoConnect = true });
        }


        // ================================================================
        // Public methods
        // ================================================================

        public List<DesktopWindow> Ask(WindowRequest request)
        {
            if (_unsupportedReason.Length > 0)
                throw new InvalidOperationException(_unsupportedReason);

            if (_connection == null)
                throw WindowScriptMessages.Failure(NO_BUS);

            string text = WindowScriptMessages.Write(request);
            string answer;
            try
            {
                answer = DBusCalls.WaitFor(DBusGnomeShell.AskWindowsAsync(_connection, text));
            }
            catch (TimeoutException)
            {
                throw WindowScriptMessages.Failure(NO_ANSWER);
            }
            catch (DBusErrorReplyException ex) when (DBusGnomeShell.IsNotThere(ex))
            {
                throw WindowScriptMessages.Failure(NOT_THERE);
            }
            catch (Exception ex)
            {
                throw WindowScriptMessages.Failure(ex.Message);
            }

            return WindowScriptMessages.ReadWindows(answer);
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
