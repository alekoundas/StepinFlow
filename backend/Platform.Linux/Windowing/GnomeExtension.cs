using Platform.Linux.DBus;
using Platform.Linux.Models;
using Platform.Linux.RemoteDesktop;
using System.Collections.Concurrent;
using Tmds.DBus.Protocol;

namespace Platform.Linux.Windowing
{
    /// <summary>
    /// StepinFlow's extension inside GNOME Shell, gnome-extension/extension.js, which finds, places and
    /// closes GNOME's windows. Window control, one of Home's permissions, puts it there.
    /// </summary>
    public sealed class GnomeExtension : IWindowScript, IDisposable
    {
        // GNOME Shell takes a few milliseconds. One that has not answered by then is stuck.
        private const int ANSWERS_WITHIN_MS = 5_000;

        private const string NO_BUS = "this session has no D-Bus session bus, which GNOME Shell is asked over.";
        private const string NO_ANSWER = "GNOME Shell does not answer.";
        private const string NOT_THERE = "window control is off. Allow it on Home. GNOME also turns it off while the screen is locked.";

        private readonly string _unsupportedReason;

        // Connects with the first request, and anew after a break. Null in a session without a bus.
        private readonly DBusConnection? _connection;

        public GnomeExtension() : this(DBusAddress.Session, LinuxDesktop.UnsupportedReason())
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

        public List<LinuxWindow> Ask(WindowRequest request)
        {
            if (_unsupportedReason.Length > 0)
                throw new InvalidOperationException(_unsupportedReason);

            if (_connection == null)
                throw WindowScriptMessages.Failure(NO_BUS);

            // Its own, so an answer that comes too late reaches nobody.
            BlockingCollection<Answer> answers = new BlockingCollection<Answer>();
            _ = AskAsync(_connection, WindowScriptMessages.Write(request), answers);

            if (!answers.TryTake(out Answer? answer, ANSWERS_WITHIN_MS))
                throw WindowScriptMessages.Failure(NO_ANSWER);

            if (answer.WhyNot.Length > 0)
                throw WindowScriptMessages.Failure(answer.WhyNot);

            return WindowScriptMessages.ReadWindows(answer.Text);
        }


        // ================================================================
        // Private methods
        // ================================================================

        // Never throws.
        private static async Task AskAsync(DBusConnection connection, string request, BlockingCollection<Answer> answers)
        {
            try
            {
                answers.Add(new Answer(await DBusGnomeShell.AskWindowsAsync(connection, request), string.Empty));
            }
            catch (DBusErrorReplyException ex) when (DBusGnomeShell.IsNotThere(ex))
            {
                answers.Add(new Answer(string.Empty, NOT_THERE));
            }
            catch (Exception ex)
            {
                answers.Add(new Answer(string.Empty, ex.Message));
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

        // What the extension said, or why nothing did.
        private sealed record Answer(string Text, string WhyNot);
    }
}
