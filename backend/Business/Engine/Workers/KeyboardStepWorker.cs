using Business.Engine.Memory;
using Business.Input;
using Core.Catalogs;
using Core.Enums;
using Core.Enums.Business;
using Core.Models.Business;
using Core.Models.Database;

using Core.Helpers;

namespace Business.Engine.Workers
{
    /// <summary>
    /// Typing, and shortcuts.
    ///
    /// The two are not the same thing said differently: "Ctrl+V" typed as text puts the six
    /// characters into whatever has focus, where pressed as keys it pastes.
    /// </summary>
    internal class KeyboardStepWorker : IStepWorker
    {
        private readonly IKeyboardService _keyboardService;

        public KeyboardStepWorker(IKeyboardService keyboardService)
        {
            _keyboardService = keyboardService;
        }

        public Task<ExecutionStep> ExecuteAsync(FlowStep step, IEngineMemory memory, CancellationToken ct)
        {
            if (string.IsNullOrEmpty(step.KeyboardInputText))
                return Task.FromResult(ExecutionStep.Success());

            VariableTranslationResult text = memory.TranslateVariables(step.KeyboardInputText);
            if (!text.IsTranslated)
                return Task.FromResult(ExecutionStep.Failure(VariableTranslator.DescribeUntranslated(text.Untranslated)));

            if (step.KeyboardInputType != KeyboardInputTypeEnum.COMBINATION)
            {
                string? whyNot = _keyboardService.TypeText(text.Text, ct);
                if (whyNot != null)
                    return Task.FromResult(ExecutionStep.Failure(whyNot));

                return Task.FromResult(ExecutionStep.Success());
            }

            KeyboardKeyActionTypeEnum keyAction = step.KeyboardKeyActionType ?? KeyboardKeyActionTypeEnum.PRESS;
            if (keyAction != KeyboardKeyActionTypeEnum.PRESS)
                return Task.FromResult(HoldOrRelease(keyAction, text.Text));

            if (!KeyCatalog.TryParse(text.Text, out List<KeyCodeEnum> modifiers, out KeyCodeEnum key))
                return Task.FromResult(ExecutionStep.Failure($"\"{text.Text}\" is not a key combination this can press."));

            _keyboardService.PressCombination(modifiers, key);

            return Task.FromResult(ExecutionStep.Success(message: $"Pressed {text.Text}"));
        }


        // ================================================================
        // Private methods
        // ================================================================

        // Two halves of one gesture, as a held click is: whatever executes between them does so with
        // the keys down. The engine lets go of anything still held when the execution ends.
        private ExecutionStep HoldOrRelease(KeyboardKeyActionTypeEnum keyAction, string combination)
        {
            if (!KeyCatalog.TryParseKeys(combination, out List<KeyCodeEnum> keys))
                return ExecutionStep.Failure($"\"{combination}\" is not a key combination this can hold.");

            if (keyAction == KeyboardKeyActionTypeEnum.HOLD)
            {
                _keyboardService.HoldKeys(keys);
                return ExecutionStep.Success(message: $"Holding {combination}");
            }

            _keyboardService.ReleaseKeys(keys);
            return ExecutionStep.Success(message: $"Released {combination}");
        }
    }
}
