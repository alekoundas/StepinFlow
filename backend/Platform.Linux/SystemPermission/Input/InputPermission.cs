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

        private readonly IInputListenerPlatform _inputListenerPlatform;
        private readonly PermissionState _state;

        // Stops the hook; null while none runs.
        private CancellationTokenSource? _listening;

        public InputPermission(IInputListenerPlatform inputListenerPlatform, Action onChanged)
        {
            _inputListenerPlatform = inputListenerPlatform;

            string unsupportedReason = DesktopEnvironment.UnsupportedReason();
            bool isGranted = unsupportedReason.Length == 0 && InputDevices.KeyboardOpens();
            _state = new PermissionState(unsupportedReason, isGranted, onChanged);
        }


        // ================================================================
        // Public methods
        // ================================================================

        public PermissionStatusDto GetStatus()
        {
            return _state.Get();
        }

        /// <summary>WAITING until the password dialog is answered. False when it is on, requested or unsupported already.</summary>
        public bool Request()
        {
            if (!_state.Change(PermissionStateEnum.NOT_GRANTED, PermissionStateEnum.WAITING, string.Empty))
                return false;

            _ = RequestAsync();
            return true;
        }

        /// <summary>WAITING until the password dialog is answered. False when it is not on.</summary>
        public bool Stop()
        {
            if (!_state.Change(PermissionStateEnum.GRANTED, PermissionStateEnum.WAITING, string.Empty))
                return false;

            _ = StopAsync();
            return true;
        }

        /// <summary>Starts the hook where input monitoring is on already, as at launch.</summary>
        public void ListenIfGranted()
        {
            if (_state.Get().State == PermissionStateEnum.GRANTED)
                Listen();
        }

        /// <summary>Stops the hook, as when StepinFlow closes; it runs on a thread that would keep the app open.</summary>
        public void StopListening()
        {
            Interlocked.Exchange(ref _listening, null)?.Cancel();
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
                failure = await AdminScript.ExecuteAsync(WRITE_SCRIPT, RULE);

            if (InputDevices.KeyboardOpens())
            {
                _state.Set(PermissionStateEnum.GRANTED, string.Empty);
                Listen();
                return;
            }

            if (failure.Length == 0)
                failure = "The rule is in place, but the keyboard does not open yet. Signing out and back in applies it.";

            _state.Set(PermissionStateEnum.NOT_GRANTED, failure);
        }

        // Removes the rule and checks the keyboard no longer opens. Never throws.
        private async Task StopAsync()
        {
            string failure = await AdminScript.ExecuteAsync(REMOVE_SCRIPT, string.Empty);

            if (!InputDevices.KeyboardOpens())
            {
                _state.Set(PermissionStateEnum.NOT_GRANTED, string.Empty);
                StopListening();
                return;
            }

            if (failure.Length == 0)
                failure = "The rule is gone, but the keyboard still opens, as it does for an account in the input group. Signing out and back in ends what the rule gave.";

            _state.Set(PermissionStateEnum.GRANTED, failure);
        }

        // Starts the hook, unless it runs already. One that cannot start, or ends by itself, turns
        // input monitoring off with why, and Request starts it again without the password.
        private void Listen()
        {
            CancellationTokenSource listening = new CancellationTokenSource();
            if (Interlocked.CompareExchange(ref _listening, listening, null) == null)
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

            Interlocked.CompareExchange(ref _listening, null, listening);

            // Unless it was stopped on purpose: by Stop, or as StepinFlow closes.
            if (!listening.IsCancellationRequested && _state.Change(PermissionStateEnum.GRANTED, PermissionStateEnum.NOT_GRANTED, why))
                Console.Error.WriteLine("[InputPermission] " + why);
        }
    }
}
