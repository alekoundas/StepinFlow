using Core.Enums;

namespace Business.Engine.Workers
{
    /// <summary>
    /// Which worker executes each step type, all on one screen. The switch names every type and has
    /// no default, so a type added to the enum and not here is a build error rather than a step that
    /// quietly does nothing.
    ///
    /// Workers are singletons because they hold no state. If one ever needs per-step state, that
    /// stops being true and this is where it breaks.
    /// </summary>
    internal sealed class StepWorkerFactory : IStepWorkerFactory
    {
        private readonly PassThroughStepWorker _passThrough;
        private readonly WaitStepWorker _wait;
        private readonly NotifyStepWorker _notify;
        private readonly CursorStepWorker _cursor;
        private readonly WindowStepWorker _window;
        private readonly KeyboardStepWorker _keyboard;
        private readonly SearchImageStepWorker _searchImage;
        private readonly SearchTextStepWorker _searchText;
        private readonly CheckValueStepWorker _checkValue;
        private readonly SystemCommandStepWorker _systemCommand;
        private readonly SystemActionStepWorker _systemAction;
        private readonly EndExecutionStepWorker _endExecution;

        public StepWorkerFactory(
            PassThroughStepWorker passThrough,
            WaitStepWorker wait,
            NotifyStepWorker notify,
            CursorStepWorker cursor,
            WindowStepWorker window,
            KeyboardStepWorker keyboard,
            SearchImageStepWorker searchImage,
            SearchTextStepWorker searchText,
            CheckValueStepWorker checkValue,
            SystemCommandStepWorker systemCommand,
            SystemActionStepWorker systemAction,
            EndExecutionStepWorker endExecution)
        {
            _passThrough = passThrough;
            _wait = wait;
            _notify = notify;
            _cursor = cursor;
            _window = window;
            _keyboard = keyboard;
            _searchImage = searchImage;
            _searchText = searchText;
            _checkValue = checkValue;
            _systemCommand = systemCommand;
            _systemAction = systemAction;
            _endExecution = endExecution;
        }


        // ================================================================
        // Public methods
        // ================================================================

        public IStepWorker GetWorker(FlowStepTypeEnum flowStepType)
        {
#pragma warning disable CS8524 // Only named step types arrive. A named one missing is CS8509, which fails the build.
            return flowStepType switch
            {
                FlowStepTypeEnum.WAIT => _wait,
                FlowStepTypeEnum.NOTIFY => _notify,

                FlowStepTypeEnum.CURSOR_RELOCATE or FlowStepTypeEnum.CURSOR_CLICK or FlowStepTypeEnum.CURSOR_SCROLL or FlowStepTypeEnum.CURSOR_DRAG => _cursor,
                FlowStepTypeEnum.WINDOW_FOCUS or FlowStepTypeEnum.WINDOW_RESIZE or FlowStepTypeEnum.WINDOW_RELOCATE or FlowStepTypeEnum.WINDOW_CLOSE => _window,
                FlowStepTypeEnum.KEYBOARD_INPUT => _keyboard,

                FlowStepTypeEnum.SEARCH_IMAGE => _searchImage,
                FlowStepTypeEnum.SEARCH_TEXT => _searchText,
                FlowStepTypeEnum.CHECK_VALUE => _checkValue,

                FlowStepTypeEnum.SYSTEM_COMMAND => _systemCommand,
                FlowStepTypeEnum.SYSTEM_ACTION => _systemAction,
                FlowStepTypeEnum.END_EXECUTION => _endExecution,

                // What these do is where the walk goes next, which is the walker's.
                FlowStepTypeEnum.LOOP or FlowStepTypeEnum.BREAK or FlowStepTypeEnum.SUB_FLOW or FlowStepTypeEnum.STAGE_MARKER or FlowStepTypeEnum.SUCCESS or FlowStepTypeEnum.FAILURE => _passThrough,
            };
#pragma warning restore CS8524
        }
    }
}
