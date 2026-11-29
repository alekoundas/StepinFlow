using Business.AppSettings;
using Core.Catalogs;
using Core.Enums;
using Core.Models.Business;
using Core.Ports;

namespace Business.Engine.Debugging
{
    /// <summary>
    /// The debugger's hotkeys, whatever window is in front. While an execution goes on the hook
    /// hears every key a person presses, and a match calls the engine as its button on the
    /// execution page does. The engine refuses what does not apply, and the page follows from its
    /// events. A key a flow presses never arrives - the hook marks it as simulated - so a flow that
    /// presses F9 cannot pause itself.
    ///
    /// A combination is stored in the hook's names in the order it was pressed, "VcLeftControl+VcF9":
    /// its last key completes it, with exactly its keys down. A key held down repeats, and only its
    /// first press counts.
    /// </summary>
    public sealed class DebuggerHotkeyService : IDebuggerHotkeyService
    {
        private const char SEPARATOR = '+';

        private readonly IExecutionEngine _executionEngine;
        private readonly IInputRecordService _inputRecordService;
        private readonly IAppSettingService _appSettingService;

        // Bound on the request thread, read on the hook's.
        private readonly Lock _lock = new Lock();
        private readonly Dictionary<DebuggerHotkeyEnum, string[]> _combinations = new Dictionary<DebuggerHotkeyEnum, string[]>();
        private readonly HashSet<string> _held = new HashSet<string>();

        public DebuggerHotkeyService(IExecutionEngine executionEngine, IInputRecordService inputRecordService, IAppSettingService appSettingService)
        {
            _executionEngine = executionEngine;
            _inputRecordService = inputRecordService;
            _appSettingService = appSettingService;

            // Subscribed once, as the recording session is: the hook raises nothing until it is
            // asked to listen, and the subscriptions cannot drift out of balance.
            inputRecordService.PersonKeyChanged += OnPersonKeyChanged;
        }

        public async Task BindAsync(CancellationToken ct)
        {
            Bind(DebuggerHotkeyEnum.CONTINUE, await _appSettingService.GetTextAsync(AppSettingCatalog.HotkeyContinue, ct));
            Bind(DebuggerHotkeyEnum.STEP_INTO, await _appSettingService.GetTextAsync(AppSettingCatalog.HotkeyStepInto, ct));
            Bind(DebuggerHotkeyEnum.STEP_OVER, await _appSettingService.GetTextAsync(AppSettingCatalog.HotkeyStepOver, ct));
            Bind(DebuggerHotkeyEnum.PAUSE, await _appSettingService.GetTextAsync(AppSettingCatalog.HotkeyPause, ct));
            Bind(DebuggerHotkeyEnum.STOP, await _appSettingService.GetTextAsync(AppSettingCatalog.HotkeyStop, ct));
        }

        public async Task ListenUntilAsync(Task executionCompletion)
        {
            // A key let go while nothing listened was never heard, so what was held then is not.
            lock (_lock)
            {
                _held.Clear();
            }

            _inputRecordService.StartListeningForKeys();

            try
            {
                await executionCompletion;
            }
            finally
            {
                _inputRecordService.StopListeningForKeys();
            }
        }


        // ================================================================
        // Private methods
        // ================================================================

        // An empty combination unbinds the hotkey.
        private void Bind(DebuggerHotkeyEnum hotkey, string combination)
        {
            string[] keys = combination.Split(SEPARATOR, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            lock (_lock)
            {
                if (keys.Length == 0)
                    _combinations.Remove(hotkey);
                else
                    _combinations[hotkey] = keys;
            }
        }

        private void OnPersonKeyChanged(RecordedInput input)
        {
            DebuggerHotkeyEnum? hotkey = Read(input);
            if (hotkey == null)
                return;

            switch (hotkey.Value)
            {
                case DebuggerHotkeyEnum.CONTINUE:
                    _executionEngine.Continue();
                    break;

                case DebuggerHotkeyEnum.STEP_INTO:
                    _executionEngine.StepInto();
                    break;

                case DebuggerHotkeyEnum.STEP_OVER:
                    _executionEngine.StepOver();
                    break;

                case DebuggerHotkeyEnum.PAUSE:
                    _executionEngine.Pause();
                    break;

                case DebuggerHotkeyEnum.STOP:
                    _executionEngine.Stop();
                    break;
            }
        }

        // The hotkey this key completed, if any. Every key is followed, so what is held is known.
        private DebuggerHotkeyEnum? Read(RecordedInput input)
        {
            string? name = input.KeyChar;
            if (name == null)
                return null;

            lock (_lock)
            {
                if (input.Type == RecordedInputTypeEnum.KEY_UP)
                {
                    _held.Remove(name);
                    return null;
                }

                if (input.Type != RecordedInputTypeEnum.KEY_DOWN || !_held.Add(name))
                    return null;

                foreach (KeyValuePair<DebuggerHotkeyEnum, string[]> combination in _combinations)
                {
                    string[] keys = combination.Value;
                    if (keys[^1] == name && _held.SetEquals(keys))
                        return combination.Key;
                }

                return null;
            }
        }
    }
}
