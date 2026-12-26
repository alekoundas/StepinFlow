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
    internal static class FlowStructureValidator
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

        // Validate the flow's structure
        // 1. Check each Move, Drag, Check Value, Notify, End Execution and Break step by its own rules
        // 2. Check a step with branches has something in them
        // 3. Check names are unique, a disabled step's too, as the script still names it
        // 4. Check each {{name}} stands for something the step can read
        // 5. Check each key held is let go of further down
        // 6. Check each step sits where the walk executes it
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
                // Check 1 The step's own rules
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

                // Check 2 Branches not empty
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

            // Check 3 Unique names
            ValidateNamesAreUnique(everyAuthoredStep, flowNames, result);

            // Check 4 Variables
            ValidateVariables(authoredSteps, everyAuthoredStep, byStepId, flowNames, result);

            // Check 5 Held keys
            ValidateHeldKeys(childrenByParentId, result);

            // Check 6 Step position
            ValidateStepPosition(childrenByParentId, result);
        }


        // ================================================================
        // Private methods
        // ================================================================

        // Validate End Execution
        // 1. Check it is not in another End Execution's cleanup, where the verdict is already set
        private static void ValidateEndExecution(FlowValidationResultDto result, FlowStep step, IReadOnlyDictionary<int, StepChainNode> byStepId)
        {
            if (!byStepId.TryGetValue(step.Id, out StepChainNode node))
                return;

            // Check 1 Not in another's cleanup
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

        // Validate variables
        // 1. Check a {{name}} of a step reads a value that step gives here
        // 2. Check any other {{name}} is an area, a point or an input of this flow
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
                    // Check 1 A step's value
                    if (stepsByName.Contains(name))
                    {
                        ValidateStepValue(result, step, byStepId[stepsByName[name].First().Id], byStepId);
                        continue;
                    }

                    // Check 2 An area, point or input
                    if (!known.Contains(name))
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

        // Validate a step's value
        // 1. Check the step is not waiting until it finds nothing, which keeps no value
        // 2. Check it is a Read Text or a System Command, the steps that keep one
        // 3. Check it executes above the step that reads it
        private static void ValidateStepValue(FlowValidationResultDto result, FlowStep step, StepChainNode source, IReadOnlyDictionary<int, StepChainNode> byId)
        {
            string written = "{{" + source.Name.Trim() + "}}";

            // Check 1 Not waiting until it finds nothing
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

            // Check 2 Keeps a value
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

            // Check 3 Executes above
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

        // Validate names are unique
        // 1. Check no step shares its name with another step, an area, a point or an input
        // 2. Check no two areas, points or inputs share a name
        private static void ValidateNamesAreUnique(IReadOnlyList<FlowStep> authoredSteps, IReadOnlyList<string> flowNames, FlowValidationResultDto result)
        {
            IReadOnlyList<string> duplicates = FlowNameHelper.Duplicates(
                authoredSteps.Select(x => x.Name).Concat(flowNames));

            if (duplicates.Count == 0)
                return;

            HashSet<string> duplicated = new HashSet<string>(duplicates, StringComparer.OrdinalIgnoreCase);

            // Check 1 A step's name
            IEnumerable<FlowStep> stepsNamedTwice = authoredSteps.Where(x => duplicated.Contains(x.Name.Trim()));
            foreach (FlowStep step in stepsNamedTwice)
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

            // Check 2 An area's, point's or input's name
            IEnumerable<string> namesOfNoStep = duplicates.Where(x => !authoredSteps.Any(s => string.Equals(s.Name.Trim(), x, StringComparison.OrdinalIgnoreCase)));
            foreach (string name in namesOfNoStep)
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

        // Validate Break
        // 1. Check it names the step to break out of
        // 2. Check it is inside that step
        private static void ValidateBreak(FlowValidationResultDto result, FlowStep step, IReadOnlyDictionary<int, StepChainNode> byId)
        {
            // Check 1 Step to break out of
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

            // Check 2 Inside that step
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

        // Validate Move or Drag
        // 1. Check the point it moves to, or where a drag starts
        // 2. Check where a drag drops
        private static void ValidateCursor(FlowValidationResultDto result, FlowStep step, IReadOnlyDictionary<int, StepChainNode> byId)
        {
            // Check 1 Point
            ValidatePoint(result, step, byId, step.FlowPointId, step.FlowStepReferenceId, "");

            // Check 2 Drop point
            if (step.FlowStepType == FlowStepTypeEnum.CURSOR_DRAG)
                ValidatePoint(result, step, byId, step.FlowPointEndId, step.FlowStepReferenceEndId, "drop ");
        }

        // Validate point
        // 1. Check there is one: a saved point, or a search whose result gives one
        // 2. Check that search executes above this step, on its Success side
        // 3. Check that search gives a point, rather than waiting until it finds nothing
        private static void ValidatePoint(
            FlowValidationResultDto result,
            FlowStep step,
            IReadOnlyDictionary<int, StepChainNode> byId,
            int? flowPointId,
            int? referenceId,
            string label)
        {
            // Check 1 A point
            if (flowPointId != null)
                return;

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

            // Check 2 Search above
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

            // Check 3 Search gives a point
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

        // Validate Check Value's source
        // 1. Check it names the step whose result it checks
        // 2. Check that step executes above it, on its Success side
        // 3. Check that step gives a value, rather than waiting until it finds nothing
        private static void ValidateValueSource(FlowValidationResultDto result, FlowStep step, IReadOnlyDictionary<int, StepChainNode> byId)
        {
            // Check 1 Step to check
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

            // Check 2 Step above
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

            // Check 3 Step gives a value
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

        // Validate Notify
        // 1. Check the step whose result it includes is one it sits under
        private static void ValidateNotify(FlowValidationResultDto result, FlowStep step, IReadOnlyDictionary<int, StepChainNode> byId)
        {
            // Check 1 Reported step above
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

        // Validate step position
        // 1. Check a Success or Failure is not at the top of the flow
        // 2. Check what is under a step with branches is its Success or Failure, nothing else
        // 3. Check a step with branches has no second Success or Failure
        // 4. Check a Success or Failure is under a step with branches
        // 5. Check nothing is under a step that holds no steps
        private static void ValidateStepPosition(ILookup<int?, FlowStep> childrenByParentId, FlowValidationResultDto result)
        {
            // A stack rather than recursion, as in the walker, so no depth of nesting can overflow it.
            Stack<FlowStep?> parents = new Stack<FlowStep?>();
            parents.Push(null);

            while (parents.Count > 0)
            {
                FlowStep? parent = parents.Pop();
                bool isTop = parent == null;
                bool hasBranches = parent != null && TreeStepHelper.HasBranchChildren(parent.FlowStepType);
                bool holdsNoSteps = parent != null && TreeStepHelper.IsLeaf(parent.FlowStepType);

                string parentName = parent?.Name ?? "";
                if (parent != null && TreeStepHelper.IsBranchChild(parent.FlowStepType))
                    parentName = TreeStepHelper.BranchName(parent.FlowStepType);

                List<FlowStep> children = childrenByParentId[parent?.Id]
                    .Where(x => !x.IsDisabled)
                    .OrderBy(x => x.OrderNumber)
                    .ToList();

                HashSet<FlowStepTypeEnum> branchesSeen = new HashSet<FlowStepTypeEnum>();

                foreach (FlowStep step in children)
                {
                    bool isBranch = TreeStepHelper.IsBranchChild(step.FlowStepType);
                    bool isSecondBranch = isBranch && branchesSeen.Contains(step.FlowStepType);
                    if (isBranch)
                        branchesSeen.Add(step.FlowStepType);

                    string branch = TreeStepHelper.BranchName(step.FlowStepType);
                    string? message = null;

                    // Check 1 Branch at the top
                    if (isTop && isBranch)
                        message = $"This {branch} is at the top of the flow, with no step above it to branch from.";

                    // Check 2 Step outside the branches
                    if (hasBranches && !isBranch)
                        message = $"\"{step.Name}\" is under \"{parentName}\" itself rather than in its Success or Failure, so it never executes.";

                    // Check 3 Second Success or Failure
                    if (hasBranches && isSecondBranch)
                        message = $"\"{parentName}\" already has a {branch}, so what is in this second one never executes.";

                    // Check 4 Branch of a step without branches
                    if (!isTop && !hasBranches && isBranch)
                        message = $"This {branch} is under \"{parentName}\", which has no branches: only a search, a check, a command or a window step has a Success and a Failure.";

                    // Check 5 Step under one that holds none
                    if (holdsNoSteps && !isBranch)
                        message = $"\"{step.Name}\" is under \"{parentName}\", which holds no steps.";

                    if (message != null)
                        result.Issues.Add(new FlowValidationIssueDto
                        {
                            FlowStepId = step.Id,
                            FlowStepName = step.Name,
                            Severity = ValidationSeverityEnum.ERROR,
                            Code = FlowValidationCodeEnum.STEP_MISPLACED,
                            Message = message,
                        });

                    parents.Push(step);
                }
            }
        }

        // Validate held keys
        // 1. Check each key held is let go of further down, or it stays held until the execution ends
        private static void ValidateHeldKeys(ILookup<int?, FlowStep> childrenByParentId, FlowValidationResultDto result)
        {
            List<FlowStep> inOrder = InScriptOrder(childrenByParentId);

            for (int index = 0; index < inOrder.Count; index++)
            {
                FlowStep hold = inOrder[index];
                if (!IsKeyAction(hold, KeyboardKeyActionTypeEnum.HOLD))
                    continue;

                // Check 1 Let go of further down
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
        private static List<FlowStep> InScriptOrder(ILookup<int?, FlowStep> childrenByParentId)
        {
            List<FlowStep> inOrder = new List<FlowStep>();

            // A stack rather than recursion, as in the walker. Null stands for the top of the flow.
            Stack<FlowStep?> pending = new Stack<FlowStep?>();
            pending.Push(null);

            while (pending.Count > 0)
            {
                FlowStep? step = pending.Pop();
                if (step != null)
                    inOrder.Add(step);

                List<FlowStep> children = childrenByParentId[step?.Id]
                    .Where(x => !x.IsDisabled)
                    .OrderBy(x => x.OrderNumber)
                    .ToList();

                // Last to first, so the first is taken next.
                for (int index = children.Count - 1; index >= 0; index--)
                    pending.Push(children[index]);
            }

            return inOrder;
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
