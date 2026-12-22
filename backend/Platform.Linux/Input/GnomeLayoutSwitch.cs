using Platform.Linux.DBus;
using Platform.Linux.Models;
using Platform.Linux.SystemPermission.Window;
using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using Tmds.DBus.Protocol;

namespace Platform.Linux.Input
{
    /// <summary>
    /// GNOME's keyboard layouts, which only GNOME Shell switches: StepinFlow's extension inside it does,
    /// gnome-extension/extension.js. Window control, one of Home's permissions, puts it there.
    /// </summary>
    public sealed class GnomeLayoutSwitch : ILayoutSwitch, IDisposable
    {
        // GNOME Shell takes a few milliseconds. One that has not answered by then is stuck.
        private const int ANSWERS_WITHIN_MS = 5_000;

        // gsettings reads a file, in a few milliseconds.
        private const int GSETTINGS_ANSWERS_WITHIN_MS = 2_000;
        private const string GSETTINGS = "gsettings";

        private const string NO_BUS = "this session has no D-Bus session bus, which GNOME Shell is asked over.";
        private const string NO_ANSWER = "GNOME Shell does not answer.";
        private const string NOT_THERE = "GNOME tells StepinFlow which keyboard layout is active, and switches it, only with window control. Allow it on Home. GNOME also turns window control off while the screen is locked.";
        private const string OLDER_LOADED = "GNOME still has the StepinFlow extension from before it could read and switch keyboard layouts. Sign out and in again.";

        // Connects with the first request, and anew after a break. Null in a session without a bus.
        private readonly DBusConnection? _connection;
        private readonly string _gsettings;

        public GnomeLayoutSwitch() : this(DBusAddress.Session, GSETTINGS)
        {
        }

        /// <summary>For a test, which brings a bus of its own with GNOME Shell on it, and a gsettings of its own.</summary>
        public GnomeLayoutSwitch(string? sessionBus, string gsettings)
        {
            if (!string.IsNullOrEmpty(sessionBus))
                _connection = new DBusConnection(new DBusConnectionOptions(sessionBus) { AutoConnect = true });

            _gsettings = gsettings;
        }


        // ================================================================
        // Public methods
        // ================================================================

        // GNOME's keymap holds the system language's layout after the person's own, and nothing switches
        // to it, so with one input source of theirs the first layout is the active one.
        public int ActiveLayout()
        {
            int? sources = InputSourceCount();
            if (sources != null && sources <= 1)
                return 0;

            return (int)Ask((DBusConnection connection) => DBusGnomeShell.GetLayoutAsync(connection));
        }

        public void SwitchTo(int layout)
        {
            Ask(async (DBusConnection connection) =>
            {
                await DBusGnomeShell.SetLayoutAsync(connection, (uint)layout);
                return true;
            });
        }


        // ================================================================
        // Private methods
        // ================================================================

        // The input sources in GNOME's settings, none for GNOME's own default; null where gsettings does not say.
        private int? InputSourceCount()
        {
            ProcessStartInfo startInfo = new ProcessStartInfo
            {
                FileName = _gsettings,
                RedirectStandardOutput = true,
                UseShellExecute = false,
            };

            startInfo.ArgumentList.Add("get");
            startInfo.ArgumentList.Add("org.gnome.desktop.input-sources");
            startInfo.ArgumentList.Add("sources");

            try
            {
                using Process process = new Process { StartInfo = startInfo };
                process.Start();

                // Its answer is a line, which the pipe holds whole, so it is read once the program is over.
                if (!process.WaitForExit(GSETTINGS_ANSWERS_WITHIN_MS))
                {
                    process.Kill();
                    Console.Error.WriteLine("[Keyboard] gsettings did not say GNOME's input sources in time.");
                    return null;
                }

                if (process.ExitCode != 0)
                    return null;

                return SourceCount(process.StandardOutput.ReadToEnd().Trim());
            }
            catch (Win32Exception ex)
            {
                Console.Error.WriteLine("[Keyboard] gsettings could not start: " + ex.Message);
                return null;
            }
        }

        // GVariant's text for a list of pairs: [('xkb', 'us'), ('ibus', 'anthy')], and @a(ss) [] for none.
        private static int? SourceCount(string text)
        {
            if (text == "@a(ss) []")
                return 0;

            if (!text.StartsWith('[') || !text.EndsWith(']'))
                return null;

            return text.Count(x => x == '(');
        }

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
            catch (DBusErrorReplyException ex) when (DBusGnomeShell.IsNotThere(ex))
            {
                answers.Add(new Answer<T>(default!, await WhyNotThereAsync(connection)));
            }
            catch (Exception ex)
            {
                answers.Add(new Answer<T>(default!, ex.Message));
            }
        }

        // An extension at work that does not answer is a version from before, until the person signs out.
        private static async Task<string> WhyNotThereAsync(DBusConnection connection)
        {
            try
            {
                GnomeExtensionInfo? extension = await DBusGnomeShell.GetExtensionAsync(connection, GnomeExtensionFiles.UUID);
                if (extension != null && extension.IsActive)
                    return OLDER_LOADED;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("[Keyboard] GNOME Shell did not say how StepinFlow's extension stands: " + ex.Message);
            }

            return NOT_THERE;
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
        private sealed record Answer<T>(T Value, string WhyNot);
    }
}
