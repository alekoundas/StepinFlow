using System.Drawing;

using Core.Ports;
using Core.Enums;
using Core.Helpers;
using Core.Models.Business;
using Core.Models.Database;

namespace Business.Engine.Memory
{
    /// <summary>
    /// What one execution holds in memory while it walks.
    ///
    /// Two things, both bounded, so an execution going for three weeks holds no more than one going
    /// for three seconds:
    /// 1) the execution steps a step below can still read - dropped as the walk leaves a branch.
    /// 2) the hits a FIND_ALL search came back with - dropped with the step that produced them.
    ///
    /// Screenshots are not held here. Each belongs to the step that took it and goes with that step
    /// to the history, which keeps the last few.
    ///
    /// Nothing here is written anywhere. An execution with history off keeps all of it and saves
    /// none of it, which is why turning history off can never change what a flow does.
    /// </summary>
    internal sealed class EngineMemory : IEngineMemory
    {
        private const int SCREENSHOT_QUALITY = 60;// Enough to see what was on screen

        private readonly IImageCodecService _imageCodecService;
        private readonly TimeProvider _timeProvider;

        private readonly Dictionary<int, ExecutionStep> _executionStepsById = new Dictionary<int, ExecutionStep>();      // One per step - a loop overwrites its own
        private readonly Dictionary<int, IReadOnlyList<Point>> _matchesByStepId = new Dictionary<int, IReadOnlyList<Point>>();// Every hit a FIND_ALL came back with

        private IReadOnlyDictionary<string, string> _inputValues = new Dictionary<string, string>();
        private bool _keepsScreenshots;

        public EngineMemory(IImageCodecService imageCodecService, TimeProvider timeProvider)
        {
            _imageCodecService = imageCodecService;
            _timeProvider = timeProvider;
        }

        public IReadOnlyDictionary<int, FlowStep> StepsById { get; private set; } = new Dictionary<int, FlowStep>();


        // ================================================================
        // Public methods
        // ================================================================

        public void Reset(IReadOnlyDictionary<int, FlowStep> stepsById, IReadOnlyDictionary<string, string> inputValues, bool keepsScreenshots)
        {
            StepsById = stepsById;
            _inputValues = inputValues;
            _keepsScreenshots = keepsScreenshots;

            _executionStepsById.Clear();
            _matchesByStepId.Clear();
        }


        // Execution steps
        public void RecordExecutionStep(int flowStepId, ExecutionStep executionStep)
        {
            _executionStepsById[flowStepId] = executionStep;
        }

        public void ForgetExecutionStep(int flowStepId)
        {
            _executionStepsById.Remove(flowStepId);
            _matchesByStepId.Remove(flowStepId);
        }


        public ExecutionStep? GetExecutionStepFrom(int flowStepId)
        {
            _executionStepsById.TryGetValue(flowStepId, out ExecutionStep? executionStep);
            return executionStep;
        }

        public Point? GetStepLocationFrom(int? flowStepReferenceId)
        {
            if (flowStepReferenceId == null)
                return null;

            ExecutionStep? executionStep = GetExecutionStepFrom(flowStepReferenceId.Value);
            return executionStep?.Location;
        }


        // Search matches
        public void RecordMatches(int flowStepId, IReadOnlyList<Point> matches)
        {
            _matchesByStepId[flowStepId] = matches;
        }

        public IReadOnlyList<Point>? GetMatchesFrom(int flowStepId)
        {
            _matchesByStepId.TryGetValue(flowStepId, out IReadOnlyList<Point>? matches);
            return matches;
        }


        public VariableTranslationResult TranslateVariables(string? text)
        {
            if (string.IsNullOrEmpty(text))
                return new VariableTranslationResult { Text = text ?? string.Empty };

            // Built per call rather than kept: a step's result changes as the walk goes, and a map
            // built once would answer with what was true earlier. The inputs first, then the steps.
            Dictionary<string, string> values = new Dictionary<string, string>(_inputValues, StringComparer.OrdinalIgnoreCase);

            foreach (KeyValuePair<int, FlowStep> pair in StepsById)
            {
                if (string.IsNullOrWhiteSpace(pair.Value.Name))
                    continue;

                ExecutionStep? result = GetExecutionStepFrom(pair.Key);
                if (result?.Value == null)
                    continue;

                values[pair.Value.Name.Trim()] = result.Value;
            }

            return VariableTranslator.Translate(text, values);
        }

        public ExecutionScreenshot? EncodeForHistory(RawImage screenshot, FlowStep flowStep)
        {
            if (!_keepsScreenshots || screenshot.IsEmpty)
                return null;

            byte[] encoded = _imageCodecService.Encode(screenshot, ScreenshotFormatEnum.JPEG, SCREENSHOT_QUALITY);

            return new ExecutionScreenshot(encoded, flowStep.Name, _timeProvider.GetLocalNow().DateTime);
        }
    }
}
