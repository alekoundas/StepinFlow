using System.ComponentModel;
using System.Diagnostics;
using Core.Enums;
using Core.Models.Dtos;
using Core.Ports;
using Platform.Linux.RemoteDesktop;

namespace Platform.Linux.SystemPermission.Input
{
    /// <summary>
    /// Input monitoring: StepinFlow may hear the keyboard and mouse. Linux lets a program read the
    /// input devices only once they are opened up to it. Request writes a udev rule that opens them to
    /// whoever is signed in at the screen, as Linux already opens the sound card and the webcam to
    /// them, and Stop removes it. Both run as root through pkexec, which asks for an admin password in
    /// the desktop's own dialog. Granted while a full keyboard opens for reading. The hook runs while
    /// it is granted: Stop stops it, as a device already open stays readable after the rule is gone.
    /// </summary>
    public sealed class InputPermission
    {
        private const string RULE_PATH = "/etc/udev/rules.d/70-stepinflow-input.rules";

        // Before 73-seat-late.rules, which turns the uaccess tag into read access for the person at the screen.
        private const string RULE =
            "# Written by StepinFlow: the person signed in at the screen may read the keyboard and the mouse.\n"
            + "# Removed by Stop on StepinFlow's Home.\n"
            + "SUBSYSTEM==\"input\", KERNEL==\"event*\", ENV{ID_INPUT_KEY}==\"1\", TAG+=\"uaccess\"\n"
            + "SUBSYSTEM==\"input\", KERNEL==\"event*\", ENV{ID_INPUT_MOUSE}==\"1\", TAG+=\"uaccess\"\n"
            + "SUBSYSTEM==\"input\", KERNEL==\"event*\", ENV{ID_INPUT_TOUCHPAD}==\"1\", TAG+=\"uaccess\"\n";

        // $1 is the rule. Udev reads it again and applies it to the devices already there.
        private const string WRITE_SCRIPT =
            "printf '%s' \"$1\" > " + RULE_PATH + " || exit 1\n"
            + "udevadm control --reload\n"
            + "udevadm trigger --subsystem-match=input --action=change\n"
            + "udevadm settle --timeout=10\n"
            + "exit 0\n";

        // The read access already given stays on the devices after the rule is gone, so it is taken
        // off them too; the trigger gives it back where udev's own rules give it, as to gamepads.
        private const string REMOVE_SCRIPT =
            "rm -f " + RULE_PATH + " || exit 1\n"
            + "udevadm control --reload\n"
            + "for device in /dev/input/event*; do setfacl -x \"u:$PKEXEC_UID\" \"$device\" 2>/dev/null; done\n"
            + "udevadm trigger --subsystem-match=input --action=change\n"
            + "udevadm settle --timeout=10\n"
            + "exit 0\n";

        // pkexec's exit codes for a password dialog the person closed, and for a refused or missing one.
        private const int PKEXEC_DISMISSED = 126;
        private const int PKEXEC_NOT_AUTHORIZED = 127;

        private readonly IInputListenerPlatform _inputListenerPlatform;
        private readonly Action _onChanged;

        // Guards the state, its message and the hook's stop.
        private readonly Lock _lock = new Lock();

        private PermissionStateEnum _state = PermissionStateEnum.NOT_GRANTED;
        private string _message = string.Empty;

        // Stops the hook; set while it runs.
        private CancellationTokenSource? _listening;

        /// <summary>onChanged is called after every change, on the thread that made it, and must return at once.</summary>
        public InputPermission(IInputListenerPlatform inputListenerPlatform, Action onChanged)
        {
            _inputListenerPlatform = inputListenerPlatform;
            _onChanged = onChanged;

            string unsupportedReason = LinuxDesktop.UnsupportedReason();
            if (unsupportedReason.Length > 0)
            {
                _state = PermissionStateEnum.UNSUPPORTED;
                _message = unsupportedReason;
            }
            else if (InputDevices.KeyboardOpens())
            {
                _state = PermissionStateEnum.GRANTED;
            }
        }


        // ================================================================
        // Public methods
        // ================================================================

        public PermissionStatusDto GetStatus()
        {
            lock (_lock)
                return new PermissionStatusDto { State = _state, Message = _message };
        }

        /// <summary>WAITING until the password dialog is answered. False when it is on, requested or unsupported already.</summary>
        public bool Request()
        {
            lock (_lock)
            {
                if (_state != PermissionStateEnum.NOT_GRANTED)
                    return false;

                _state = PermissionStateEnum.WAITING;
                _message = string.Empty;
            }

            _onChanged();
            _ = RequestAsync();
            return true;
        }

        /// <summary>WAITING until the password dialog is answered. False when it is not on.</summary>
        public bool Stop()
        {
            lock (_lock)
            {
                if (_state != PermissionStateEnum.GRANTED)
                    return false;

                _state = PermissionStateEnum.WAITING;
                _message = string.Empty;
            }

            _onChanged();
            _ = StopAsync();
            return true;
        }

        /// <summary>Starts the hook where input monitoring is on already, as at launch.</summary>
        public void ListenIfGranted()
        {
            lock (_lock)
            {
                if (_state != PermissionStateEnum.GRANTED)
                    return;
            }

            Listen();
        }

        /// <summary>Stops the hook, as when StepinFlow closes; it runs on a thread that would keep the app open.</summary>
        public void StopListening()
        {
            CancellationTokenSource? listening;
            lock (_lock)
            {
                listening = _listening;
                _listening = null;
            }

            listening?.Cancel();
        }


        // ================================================================
        // Private methods
        // ================================================================

        // Writes the rule, unless the keyboard opens already, as after the hook failed, and starts the
        // hook once it opens. Never throws.
        private async Task RequestAsync()
        {
            string failure = string.Empty;
            if (!InputDevices.KeyboardOpens())
                failure = await AsRootAsync(WRITE_SCRIPT, RULE);

            bool opens = InputDevices.KeyboardOpens();

            lock (_lock)
            {
                if (opens)
                {
                    _state = PermissionStateEnum.GRANTED;
                    _message = string.Empty;
                }
                else
                {
                    _state = PermissionStateEnum.NOT_GRANTED;
                    _message = failure;
                    if (failure.Length == 0)
                        _message = "The rule is in place, but the keyboard does not open yet. Signing out and back in applies it.";
                }
            }

            if (opens)
                Listen();

            _onChanged();
        }

        // Removes the rule and checks the keyboard no longer opens. Never throws.
        private async Task StopAsync()
        {
            string failure = await AsRootAsync(REMOVE_SCRIPT, string.Empty);
            bool opens = InputDevices.KeyboardOpens();

            lock (_lock)
            {
                if (opens)
                {
                    _state = PermissionStateEnum.GRANTED;
                    _message = failure;
                    if (failure.Length == 0)
                        _message = "The rule is gone, but the keyboard still opens, as it does for an account in the input group. Signing out and back in ends what the rule gave.";
                }
                else
                {
                    _state = PermissionStateEnum.NOT_GRANTED;
                    _message = string.Empty;
                }
            }

            if (!opens)
                StopListening();

            _onChanged();
        }

        // Starts the hook, unless it runs already. One that cannot start, or ends by itself, turns
        // input monitoring off with why, and Request starts it again without the password.
        private void Listen()
        {
            CancellationTokenSource listening;
            lock (_lock)
            {
                if (_listening != null)
                    return;

                listening = new CancellationTokenSource();
                _listening = listening;
            }

            _ = ListenAsync(listening);
        }

        private async Task ListenAsync(CancellationTokenSource listening)
        {
            string why = "StepinFlow stopped hearing the keyboard and mouse. Request starts it again.";
            try
            {
                await _inputListenerPlatform.StartGlobalHookAsync(listening.Token);
            }
            catch (Exception ex)
            {
                why = "The keyboard opens, but StepinFlow could not listen to it: " + ex.Message + " Request tries again.";
            }

            lock (_lock)
            {
                if (_listening == listening)
                    _listening = null;

                // Stopped on purpose: by Stop, or as StepinFlow closes.
                if (listening.IsCancellationRequested || _state != PermissionStateEnum.GRANTED)
                    return;

                _state = PermissionStateEnum.NOT_GRANTED;
                _message = why;
            }

            Console.Error.WriteLine("[InputPermission] " + why);
            _onChanged();
        }

        // Runs a script as root through pkexec. Empty when it went through; otherwise why not, in a
        // sentence for the person.
        private static async Task<string> AsRootAsync(string script, string argument)
        {
            if (HasNoNewPrivileges())
            {
                Console.Error.WriteLine("[InputPermission] StepinFlow has no new privileges, so pkexec cannot become root.");
                return "The program that started StepinFlow keeps it from ever becoming admin, so no password dialog can show. Start StepinFlow from a terminal or the app menu instead, then try again.";
            }

            ProcessStartInfo startInfo = new ProcessStartInfo
            {
                FileName = "pkexec",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };

            // sh, then the script, then $0 and $1 for it.
            startInfo.ArgumentList.Add("/bin/sh");
            startInfo.ArgumentList.Add("-c");
            startInfo.ArgumentList.Add(script);
            startInfo.ArgumentList.Add("sh");
            startInfo.ArgumentList.Add(argument);

            try
            {
                using Process process = new Process { StartInfo = startInfo };
                process.Start();

                // Read before waiting, or a full pipe stops the program.
                Task<string> standardOutput = process.StandardOutput.ReadToEndAsync();
                Task<string> standardError = process.StandardError.ReadToEndAsync();
                await process.WaitForExitAsync();
                await standardOutput;
                string error = (await standardError).Trim();

                if (process.ExitCode == 0)
                    return string.Empty;

                Console.Error.WriteLine($"[InputPermission] pkexec exited with {process.ExitCode}: {error}");

                if (process.ExitCode == PKEXEC_DISMISSED)
                    return "The password dialog was closed, so nothing changed.";

                if (process.ExitCode == PKEXEC_NOT_AUTHORIZED)
                    return "The password was not accepted, or the desktop could not show its password dialog.";

                return "The rule could not be changed: " + error;
            }
            catch (Win32Exception ex)
            {
                Console.Error.WriteLine("[InputPermission] pkexec could not start: " + ex.Message);
                return "This system has no pkexec, which asks for the admin password. Install it, then try again.";
            }
        }

        // Linux's no-new-privileges flag: no process can drop it, every child keeps it, and a setuid
        // program such as pkexec stays the person under it.
        private static bool HasNoNewPrivileges()
        {
            try
            {
                return File.ReadLines("/proc/self/status").Any(x => x.StartsWith("NoNewPrivs:", StringComparison.Ordinal) && x.EndsWith('1'));
            }
            catch (IOException)
            {
                return false;
            }
        }
    }
}
