using Core.Catalogs;
using Core.Enums;
using Core.Enums.Business;
using Core.Helpers;
using Core.Models.Business;
using Core.Models.Database;
using Core.Models.Dtos;

namespace Business.Flows.FlowValidationService.Rules
{
    /// <summary>
    /// Whether the steps still agree with each other 
    /// ex. the search a cursor step reads, the branch it now sits in. What a drag and drop quietly breaks.
    /// </summary>
    public static class FlowStructureValidator
    {
        // Click and scroll act where the cursor already is, so only these carry a position.
        private static readonly FlowStepTypeEnum[] PositionedCursorTypes =
        [
            FlowStepTypeEnum.CURSOR_RELOCATE,
            FlowStepTypeEnum.CURSOR_DRAG,
        ];


        // ================================================================
        // Public  methods
        // ================================================================

        public static void Validate(
            IReadOnlyList<FlowStep> authoredSteps,
            IReadOnlyList<FlowStep> everyAuthoredStep,
            IReadOnlyDictionary<int, StepChainNode> byStepId,
            ILookup<int?, FlowStep> childrenByParentId,
            IReadOnlyList<string> flowNames,
            FlowValidationResultDto result)
        {
            foreach (FlowStep step in authoredSteps)
            {
                if (PositionedCursorTypes.Contains(step.FlowStepType))
                    ValidateCursor(result, step, byStepId);

                if (step.FlowStepType == FlowStepTypeEnum.CHECK_VALUE)
                    ValidateValueSource(result, step, byStepId);

                if (step.FlowStepType == FlowStepTypeEnum.NOTIFY)
                    ValidateNotify(result, step, byStepId);

                if (step.FlowStepType == FlowStepTypeEnum.END_EXECUTION)
                    ValidateEndExecution(result, step, byStepId);

                if (step.FlowStepType == FlowStepTypeEnum.BREAK)
                    ValidateBreak(result, step, byStepId);

                // A step that branches and has nothing in.
                if (TreeStepHelper.HasBranchChildren(step.FlowStepType) && IsEveryBranchEmpty(step, childrenByParentId))
                    result.Issues.Add(new FlowValidationIssueDto
                    {
                        FlowStepId = step.Id,
                        FlowStepName = step.Name,
                        Severity = ValidationSeverityEnum.WARNING,
                        Code = FlowValidationCodeEnum.BRANCHES_EMPTY,
                        Message = "Success and Failure are both empty.",
                    });
            }

            // A disabled step keeps its name: it is still a line of the script, which reads by name.
            ValidateNamesAreUnique(everyAuthoredStep, flowNames, result);
            ValidateVariables(authoredSteps, everyAuthoredStep, byStepId, flowNames, result);
            ValidateHeldKeys(childrenByParentId, result);
        }


        // ================================================================
        // Private methods
        // ================================================================

        // Steps under an End Execution are its cleanup, and the verdict is already latched by the
        // time they run. A second End Execution down there reads as a decision and is not one.
        private static void ValidateEndExecution(FlowValidationResultDto result, FlowStep step, IReadOnlyDictionary<int, StepChainNode> byStepId)
        {
            if (!byStepId.TryGetValue(step.Id, out StepChainNode node))
                return;

            int? currentId = node.ParentFlowStepId;
            int guard = byStepId.Count + 1;

            while (currentId != null && guard-- > 0)
            {
                if (!byStepId.TryGetValue(currentId.Value, out StepChainNode current))
                    return;

                if (current.FlowStepType == FlowStepTypeEnum.END_EXECUTION)
                {
                    result.Issues.Add(new FlowValidationIssueDto
                    {
                        FlowStepId = step.Id,
                        FlowStepName = step.Name,
                        Severity = ValidationSeverityEnum.ERROR,
                        Code = FlowValidationCodeEnum.END_EXECUTION_UNREACHABLE,
                        Message = $"\"{current.Name}\" already ended the execution, so this one never decides anything.",
                    });
                    return;
                }

                currentId = current.ParentFlowStepId;
            }
        }

        // A name nothing defines can never translate, so the step will stop the execution when it
        // gets there. Better said now, while the person who typed it is looking at it.
        private static void ValidateVariables(
            IReadOnlyList<FlowStep> authoredSteps,
            IReadOnlyList<FlowStep> everyAuthoredStep,
            IReadOnlyDictionary<int, StepChainNode> byStepId,
            IReadOnlyList<string> flowNames,
            FlowValidationResultDto result)
        {
            HashSet<string> known = new HashSet<string>(flowNames, StringComparer.OrdinalIgnoreCase);

            ILookup<string, FlowStep> stepsByName = everyAuthoredStep.ToLookup(x => x.Name.Trim(), StringComparer.OrdinalIgnoreCase);

            foreach (FlowStep step in authoredSteps)
            {
                IEnumerable<string> names = VariableTranslator.VariableBearingText(step)
                    .SelectMany(VariableTranslator.Names)
                    .Distinct(StringComparer.OrdinalIgnoreCase);

                foreach (string name in names)
                {
                    if (stepsByName.Contains(name))
                    {
                        ValidateStepValue(result, step, byStepId[stepsByName[name].First().Id], byStepId);
                    }
                    else if (!known.Contains(name))
                    {
                        result.Issues.Add(new FlowValidationIssueDto
                        {
                            FlowStepId = step.Id,
                            FlowStepName = step.Name,
                            Severity = ValidationSeverityEnum.ERROR,
                            Code = FlowValidationCodeEnum.VARIABLE_UNKNOWN,
                            Message = $"Nothing in this flow is called \"{name}\", so this step can never fill it in.",
                        });
                    }
                }
            }
        }

        // {{name}} of a step is what that step read or printed, kept for the steps under it.
        private static void ValidateStepValue(FlowValidationResultDto result, FlowStep step, StepChainNode source, IReadOnlyDictionary<int, StepChainNode> byId)
        {
            string written = "{{" + source.Name.Trim() + "}}";

            if (TreeStepHelper.GivesNoResult(source))
            {
                result.Issues.Add(new FlowValidationIssueDto
                {
                    FlowStepId = step.Id,
                    FlowStepName = step.Name,
                    Severity = ValidationSeverityEnum.ERROR,
                    Code = FlowValidationCodeEnum.STEP_RESULT_NOT_GIVEN,
                    Message = $"{written} reads \"{source.Name}\", which waits until its text stops matching and so keeps no value.",
                });
                return;
            }

            if (!TreeStepHelper.GivesValue(source))
            {
                result.Issues.Add(new FlowValidationIssueDto
                {
                    FlowStepId = step.Id,
                    FlowStepName = step.Name,
                    Severity = ValidationSeverityEnum.ERROR,
                    Code = FlowValidationCodeEnum.STEP_RESULT_NOT_GIVEN,
                    Message = $"{written} reads \"{source.Name}\", which keeps no value. Only a Read Text or a System Command step keeps what it read or printed.",
                });
                return;
            }

            if (!TreeStepHelper.CanReadValueOf(byId, step.Id, source.Id))
            {
                result.Issues.Add(new FlowValidationIssueDto
                {
                    FlowStepId = step.Id,
                    FlowStepName = step.Name,
                    Severity = ValidationSeverityEnum.ERROR,
                    Code = FlowValidationCodeEnum.STEP_RESULT_UNREACHABLE,
                    Message = $"{written} reads \"{source.Name}\", which is not above this step, so it has no value here. A step's value is kept for the steps under it.",
                });
            }
        }

        // Steps, areas and points are one namespace, because the script refers to all three by
        // name. A duplicate makes "Move to <[ Find button ]>" ambiguous, and makes execution history
        // correlate two different steps into one trend.
        private static void ValidateNamesAreUnique(IReadOnlyList<FlowStep> authoredSteps, IReadOnlyList<string> flowNames, FlowValidationResultDto result)
        {
            IReadOnlyList<string> duplicates = FlowNameHelper.Duplicates(
                authoredSteps.Select(x => x.Name).Concat(flowNames));

            if (duplicates.Count == 0)
                return;

            HashSet<string> duplicated = new HashSet<string>(duplicates, StringComparer.OrdinalIgnoreCase);

            foreach (FlowStep step in authoredSteps.Where(x => duplicated.Contains(x.Name.Trim())))
            {
                result.Issues.Add(new FlowValidationIssueDto
                {
                    FlowStepId = step.Id,
                    FlowStepName = step.Name,
                    Severity = ValidationSeverityEnum.ERROR,
                    Code = FlowValidationCodeEnum.NAME_DUPLICATE,
                    Message = $"\"{step.Name}\" is used more than once. Steps, areas and points share one set of names, because the script refers to them by name.",
                });
            }

            // A name shared by two areas, or an area and a point, has no step to hang the message
            // on - but it is the same problem and has to be sayable.
            foreach (string name in duplicates.Where(x => !authoredSteps.Any(s => string.Equals(s.Name.Trim(), x, StringComparison.OrdinalIgnoreCase))))
            {
                result.Issues.Add(new FlowValidationIssueDto
                {
                    FlowStepName = name,
                    Severity = ValidationSeverityEnum.ERROR,
                    Code = FlowValidationCodeEnum.NAME_DUPLICATE,
                    Message = $"\"{name}\" is used by more than one area or point.",
                });
            }
        }

        private static void ValidateBreak(FlowValidationResultDto result, FlowStep step, IReadOnlyDictionary<int, StepChainNode> byId)
        {
            if (step.FlowStepReferenceId == null)
            {
                result.Issues.Add(new FlowValidationIssueDto
                {
                    FlowStepId = step.Id,
                    FlowStepName = step.Name,
                    Severity = ValidationSeverityEnum.ERROR,
                    Code = FlowValidationCodeEnum.BREAK_TARGET_MISSING,
                    Message = "Pick the step to break out of. A Break goes inside a loop or a check.",
                });
                return;
            }

            if (TreeStepHelper.CanBreakOutOf(byId, step.Id, step.FlowStepReferenceId.Value))
                return;

            string name = "that step";
            if (byId.TryGetValue(step.FlowStepReferenceId.Value, out StepChainNode target))
                name = target.Name;

            result.Issues.Add(new FlowValidationIssueDto
            {
                FlowStepId = step.Id,
                FlowStepName = step.Name,
                Severity = ValidationSeverityEnum.ERROR,
                Code = FlowValidationCodeEnum.BREAK_TARGET_UNREACHABLE,
                Message = $"This step is not inside \"{name}\", so it cannot break out of it.",
            });
        }

        private static void ValidateCursor(FlowValidationResultDto result, FlowStep step, IReadOnlyDictionary<int, StepChainNode> byId)
        {
            ValidatePoint(result, step, byId, step.FlowPointId, step.FlowStepReferenceId, "");

            if (step.FlowStepType == FlowStepTypeEnum.CURSOR_DRAG)
                ValidatePoint(result, step, byId, step.FlowPointEndId, step.FlowStepReferenceEndId, "drop ");
        }

        private static void ValidatePoint(
            FlowValidationResultDto result,
            FlowStep step,
            IReadOnlyDictionary<int, StepChainNode> byId,
            int? flowPointId,
            int? referenceId,
            string label)
        {
            if (flowPointId != null)
                return;

            // Neither set says nothing about which was meant, so the message offers both.
            if (referenceId == null)
            {
                result.Issues.Add(new FlowValidationIssueDto
                {
                    FlowStepId = step.Id,
                    FlowStepName = step.Name,
                    Severity = ValidationSeverityEnum.ERROR,
                    Code = FlowValidationCodeEnum.POINT_MISSING,
                    Message = $"There is no {label}point to act on. Pick a saved point, or a search whose result gives one.",
                });
                return;
            }

            if (!TreeStepHelper.CanReadResultOf(byId, step.Id, referenceId.Value))
            {
                string name;
                if (byId.TryGetValue(referenceId.Value, out StepChainNode reference))
                    name = reference.Name;
                else
                    name = "that step";

                result.Issues.Add(new FlowValidationIssueDto
                {
                    FlowStepId = step.Id,
                    FlowStepName = step.Name,
                    Severity = ValidationSeverityEnum.ERROR,
                    Code = FlowValidationCodeEnum.STEP_RESULT_UNREACHABLE,
                    Message = $"The {label}point reads \"{name}\", which no longer executes above this step on the Success side.",
                });
                return;
            }

            StepChainNode source = byId[referenceId.Value];
            if (TreeStepHelper.GivesNoResult(source))
                result.Issues.Add(new FlowValidationIssueDto
                {
                    FlowStepId = step.Id,
                    FlowStepName = step.Name,
                    Severity = ValidationSeverityEnum.ERROR,
                    Code = FlowValidationCodeEnum.STEP_RESULT_NOT_GIVEN,
                    Message = $"The {label}point reads \"{source.Name}\", which waits until it finds nothing and so gives no point.",
                });
        }

        private static void ValidateValueSource(FlowValidationResultDto result, FlowStep step, IReadOnlyDictionary<int, StepChainNode> byId)
        {
            if (step.FlowStepReferenceId == null)
            {
                result.Issues.Add(new FlowValidationIssueDto
                {
                    FlowStepId = step.Id,
                    FlowStepName = step.Name,
                    Severity = ValidationSeverityEnum.ERROR,
                    Code = FlowValidationCodeEnum.STEP_RESULT_MISSING,
                    Message = "Pick the step whose result is checked.",
                });
                return;
            }

            if (!TreeStepHelper.CanReadResultOf(byId, step.Id, step.FlowStepReferenceId.Value))
            {
                string name;
                if (byId.TryGetValue(step.FlowStepReferenceId.Value, out StepChainNode reference))
                    name = reference.Name;
                else
                    name = "that step";

                result.Issues.Add(new FlowValidationIssueDto
                {
                    FlowStepId = step.Id,
                    FlowStepName = step.Name,
                    Severity = ValidationSeverityEnum.ERROR,
                    Code = FlowValidationCodeEnum.STEP_RESULT_UNREACHABLE,
                    Message = $"This checks \"{name}\", which no longer executes above this step on the Success side.",
                });
                return;
            }

            StepChainNode source = byId[step.FlowStepReferenceId.Value];
            if (TreeStepHelper.GivesNoResult(source))
                result.Issues.Add(new FlowValidationIssueDto
                {
                    FlowStepId = step.Id,
                    FlowStepName = step.Name,
                    Severity = ValidationSeverityEnum.ERROR,
                    Code = FlowValidationCodeEnum.STEP_RESULT_NOT_GIVEN,
                    Message = $"This checks \"{source.Name}\", which waits until its text stops matching and so gives no value.",
                });
        }

        private static void ValidateNotify(FlowValidationResultDto result, FlowStep step, IReadOnlyDictionary<int, StepChainNode> byId)
        {
            if (step.FlowStepReferenceId is int referenceId)
            {
                if (!TreeStepHelper.CanReportOn(byId, step.Id, referenceId))
                    result.Issues.Add(new FlowValidationIssueDto
                    {
                        FlowStepId = step.Id,
                        FlowStepName = step.Name,
                        Severity = ValidationSeverityEnum.ERROR,
                        Code = FlowValidationCodeEnum.REPORTED_STEP_UNREACHABLE,
                        Message = "The step whose result this includes is no longer one it sits under.",
                    });
            }
        }

        private static bool IsEveryBranchEmpty(FlowStep step, ILookup<int?, FlowStep> childrenByParent)
        {
            return childrenByParent[step.Id].All(branch => !childrenByParent[branch.Id].Any());
        }

        // Keys held with no release of them anywhere below stay down for the rest of the execution,
        // and every key typed after them reads as a shortcut. The engine lets go when the execution
        // ends; this says so while the flow is being written.
        private static void ValidateHeldKeys(ILookup<int?, FlowStep> childrenByParentId, FlowValidationResultDto result)
        {
            List<FlowStep> inOrder = new List<FlowStep>();
            AddInScriptOrder(null, childrenByParentId, inOrder);

            for (int index = 0; index < inOrder.Count; index++)
            {
                FlowStep hold = inOrder[index];
                if (!IsKeyAction(hold, KeyboardKeyActionTypeEnum.HOLD))
                    continue;

                bool isReleased = inOrder
                    .Skip(index + 1)
                    .Any(x => IsKeyAction(x, KeyboardKeyActionTypeEnum.RELEASE) && IsSameKeys(hold.KeyboardInputText, x.KeyboardInputText));

                if (!isReleased)
                {
                    result.Issues.Add(new FlowValidationIssueDto
                    {
                        FlowStepId = hold.Id,
                        FlowStepName = hold.Name,
                        Severity = ValidationSeverityEnum.WARNING,
                        Code = FlowValidationCodeEnum.KEYS_NOT_RELEASED,
                        Message = $"Nothing below lets go of {hold.KeyboardInputText}, so it stays held until the execution ends.",
                    });
                }
            }
        }

        // The order the script writes them: each step, then what sits under it.
        private static void AddInScriptOrder(int? parentId, ILookup<int?, FlowStep> childrenByParentId, List<FlowStep> inOrder)
        {
            foreach (FlowStep step in childrenByParentId[parentId].Where(x => !x.IsDisabled).OrderBy(x => x.OrderNumber))
            {
                inOrder.Add(step);
                AddInScriptOrder(step.Id, childrenByParentId, inOrder);
            }
        }

        private static bool IsKeyAction(FlowStep step, KeyboardKeyActionTypeEnum keyAction)
        {
            return step.FlowStepType == FlowStepTypeEnum.KEYBOARD_INPUT
                && step.KeyboardInputType == KeyboardInputTypeEnum.COMBINATION
                && step.KeyboardKeyActionType == keyAction;
        }

        // "ctrl+shift" lets go of what "Shift+Ctrl" held.
        private static bool IsSameKeys(string held, string released)
        {
            if (!KeyCatalog.TryParseKeys(held, out List<KeyCodeEnum> heldKeys) || !KeyCatalog.TryParseKeys(released, out List<KeyCodeEnum> releasedKeys))
                return string.Equals(held.Trim(), released.Trim(), StringComparison.OrdinalIgnoreCase);

            return heldKeys.ToHashSet().SetEquals(releasedKeys);
        }
    }
}
