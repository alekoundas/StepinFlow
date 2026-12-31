using Business.Flows.FlowValidationService.Rules;
using Core.Enums;
using Core.Helpers;
using Core.Models.Business;
using Core.Models.Database;
using Core.Models.Dtos;
using static Business.Tests.Flows.Issues;

namespace Business.Tests.Flows
{
    /// <summary>Whether the steps agree with each other: what each one reads, leaves or is under.</summary>
    public sealed class FlowStructureValidatorTests
    {
        private const int DELETED_ID = 99;

        private readonly StepTree _tree = new StepTree();

        // The names of the flow's areas, points and inputs.
        private readonly List<string> _otherNames = [];

        private FlowValidationResultDto Validate()
        {
            List<FlowStep> every = _tree.Steps.Where(x => !TreeStepHelper.IsBranchChild(x.FlowStepType)).ToList();
            List<FlowStep> enabled = TreeStepHelper.WithoutDisabled(_tree.Steps);
            Dictionary<int, StepChainNode> byStepId = _tree.Steps.ToDictionary(x => x.Id, x => new StepChainNode(x.Id, x.ParentFlowStepId, x.FlowStepType, x.Name, x.OrderNumber, x.SearchMode));
            FlowValidationResultDto result = new FlowValidationResultDto();

            FlowStructureValidator.Validate(every.Where(enabled.Contains).ToList(), every, byStepId, _tree.Steps.ToLookup(x => x.ParentFlowStepId), _otherNames, result);

            return result;
        }

        private List<(ValidationSeverityEnum, FlowValidationCodeEnum, string)> IssuesOf(FlowStep step)
        {
            return On(Validate(), step);
        }

        // ================================================================
        // End Execution
        // ================================================================

        [Fact]
        public void An_end_execution_under_another_never_decides_anything()
        {
            FlowStep first = _tree.Add(FlowStepTypeEnum.END_EXECUTION, "Stop");
            FlowStep second = _tree.Add(FlowStepTypeEnum.END_EXECUTION, "Stop again", first);
            FlowStep search = _tree.Add(FlowStepTypeEnum.SEARCH_IMAGE, "Find", _tree.Add(FlowStepTypeEnum.LOOP, "Retry", second));
            FlowStep third = _tree.Add(FlowStepTypeEnum.END_EXECUTION, "Stop at last", _tree.Failure(search));

            IssuesOf(first).ShouldBeEmpty();
            IssuesOf(second).ShouldBe([Error(FlowValidationCodeEnum.END_EXECUTION_UNREACHABLE, "\"Stop\" already ended the execution, so this one never decides anything.")]);
            IssuesOf(third).ShouldBe([Error(FlowValidationCodeEnum.END_EXECUTION_UNREACHABLE, "\"Stop again\" already ended the execution, so this one never decides anything.")]);
        }

        [Fact]
        public void An_end_execution_beside_another_or_deep_in_the_flow_is_fine()
        {
            FlowStep search = _tree.Add(FlowStepTypeEnum.SEARCH_IMAGE, "Find", _tree.Add(FlowStepTypeEnum.LOOP, "Retry"));
            FlowStep failed = _tree.Add(FlowStepTypeEnum.END_EXECUTION, "Failed", _tree.Failure(search));
            FlowStep passed = _tree.Add(FlowStepTypeEnum.END_EXECUTION, "Passed", _tree.Success(search));
            FlowStep last = _tree.Add(FlowStepTypeEnum.END_EXECUTION, "Last");

            IssuesOf(failed).ShouldBeEmpty();
            IssuesOf(passed).ShouldBeEmpty();
            IssuesOf(last).ShouldBeEmpty();
        }

        // ================================================================
        // Break
        // ================================================================

        [Fact]
        public void A_break_needs_the_step_it_leaves()
        {
            FlowStep leave = _tree.Add(FlowStepTypeEnum.BREAK, "Break");

            IssuesOf(leave).ShouldBe([Error(FlowValidationCodeEnum.BREAK_TARGET_MISSING, "Pick the step to break out of. A Break goes inside a loop or a check.")]);
        }

        [Fact]
        public void A_break_leaves_the_check_it_is_under_and_the_loop_around_it()
        {
            FlowStep loop = _tree.Add(FlowStepTypeEnum.LOOP, "Retry");
            FlowStep search = _tree.Add(FlowStepTypeEnum.SEARCH_IMAGE, "Find", loop);
            FlowStep leave = _tree.Add(FlowStepTypeEnum.BREAK, "Break", _tree.Failure(search));

            leave.FlowStepReferenceId = search.Id;
            IssuesOf(leave).ShouldBeEmpty();

            leave.FlowStepReferenceId = loop.Id;
            IssuesOf(leave).ShouldBeEmpty();
        }

        // Leaving a Success or Failure is leaving its check, so the check is what it names. Nothing is
        // left to go on to after an End Execution.
        [Fact]
        public void A_break_leaves_nothing_else()
        {
            FlowStep end = _tree.Add(FlowStepTypeEnum.END_EXECUTION, "Stop");
            FlowStep search = _tree.Add(FlowStepTypeEnum.SEARCH_IMAGE, "Find", end);
            FlowStep success = _tree.Success(search);
            FlowStep leave = _tree.Add(FlowStepTypeEnum.BREAK, "Break", success);
            FlowStep beside = _tree.Add(FlowStepTypeEnum.LOOP, "Beside it", success);

            foreach ((int targetId, string name) in new[] { (end.Id, "Stop"), (success.Id, "Success"), (beside.Id, "Beside it"), (leave.Id, "Break"), (DELETED_ID, "that step") })
            {
                leave.FlowStepReferenceId = targetId;

                string written = $"\"{name}\"";
                IssuesOf(leave).ShouldBe([Error(FlowValidationCodeEnum.BREAK_TARGET_UNREACHABLE, $"This step is not inside {written}, so it cannot break out of it.")]);
            }
        }

        // ================================================================
        // Move and Drag
        // ================================================================

        // A click and a scroll act where the cursor is; the move above them says where.
        [Theory]
        [InlineData(FlowStepTypeEnum.CURSOR_CLICK)]
        [InlineData(FlowStepTypeEnum.CURSOR_SCROLL)]
        [InlineData(FlowStepTypeEnum.CURSOR_RELOCATE, "")]
        [InlineData(FlowStepTypeEnum.CURSOR_DRAG, "", "drop ")]
        public void A_cursor_step_needs_each_point_it_goes_to(FlowStepTypeEnum type, params string[] points)
        {
            FlowStep step = _tree.Add(type, "Do it");

            IssuesOf(step).ShouldBe(points.Select(x => Error(FlowValidationCodeEnum.POINT_MISSING, $"There is no {x}point to act on. Pick a saved point, or a search whose result gives one.")));

            (step.FlowPointId, step.FlowPointEndId) = (1, 2);
            IssuesOf(step).ShouldBeEmpty();
        }

        // One end is no answer for the other.
        [Fact]
        public void A_drag_is_told_which_of_its_points_is_missing()
        {
            FlowStep drag = _tree.Add(FlowStepTypeEnum.CURSOR_DRAG, "Drag");

            drag.FlowPointId = 1;
            IssuesOf(drag).ShouldBe([Error(FlowValidationCodeEnum.POINT_MISSING, "There is no drop point to act on. Pick a saved point, or a search whose result gives one.")]);

            (drag.FlowPointId, drag.FlowPointEndId) = (null, 1);
            IssuesOf(drag).ShouldBe([Error(FlowValidationCodeEnum.POINT_MISSING, "There is no point to act on. Pick a saved point, or a search whose result gives one.")]);
        }

        [Fact]
        public void A_point_is_read_from_a_search_above_on_its_success_side()
        {
            FlowStep outer = _tree.Add(FlowStepTypeEnum.SEARCH_IMAGE, "Find the window");
            FlowStep inner = _tree.Add(FlowStepTypeEnum.SEARCH_TEXT, "Find Save", _tree.Add(FlowStepTypeEnum.LOOP, "Retry", _tree.Success(outer)));
            FlowStep drag = _tree.Add(FlowStepTypeEnum.CURSOR_DRAG, "Drag", _tree.Success(inner));
            (drag.FlowStepReferenceId, drag.FlowStepReferenceEndId) = (inner.Id, outer.Id);

            IssuesOf(drag).ShouldBeEmpty();
        }

        [Fact]
        public void A_point_is_read_from_no_other_step()
        {
            FlowStep search = _tree.Add(FlowStepTypeEnum.SEARCH_IMAGE, "Find");
            FlowStep drag = _tree.Add(FlowStepTypeEnum.CURSOR_DRAG, "Drag", _tree.Failure(search));
            FlowStep beside = _tree.Add(FlowStepTypeEnum.SEARCH_IMAGE, "Find beside it");

            (drag.FlowStepReferenceId, drag.FlowStepReferenceEndId) = (search.Id, beside.Id);
            IssuesOf(drag).ShouldBe(
            [
                Error(FlowValidationCodeEnum.STEP_RESULT_UNREACHABLE, "The point reads \"Find\", which no longer executes above this step on the Success side."),
                Error(FlowValidationCodeEnum.STEP_RESULT_UNREACHABLE, "The drop point reads \"Find beside it\", which no longer executes above this step on the Success side."),
            ]);

            (drag.FlowStepReferenceId, drag.FlowPointEndId) = (DELETED_ID, 1);
            IssuesOf(drag).ShouldBe([Error(FlowValidationCodeEnum.STEP_RESULT_UNREACHABLE, "The point reads \"that step\", which no longer executes above this step on the Success side.")]);
        }

        // Waiting until it finds nothing is only a condition: there is no place to move to.
        [Theory]
        [InlineData(FlowStepTypeEnum.SEARCH_IMAGE)]
        [InlineData(FlowStepTypeEnum.SEARCH_TEXT)]
        public void A_search_that_waits_until_it_finds_nothing_gives_no_point(FlowStepTypeEnum type)
        {
            FlowStep gone = _tree.Add(type, "Spinner gone");
            gone.SearchMode = SearchModeEnum.WAIT_UNTIL_NOT_FOUND;
            FlowStep drag = _tree.Add(FlowStepTypeEnum.CURSOR_DRAG, "Drag", _tree.Success(gone));
            (drag.FlowStepReferenceId, drag.FlowStepReferenceEndId) = (gone.Id, gone.Id);

            IssuesOf(drag).ShouldBe(
            [
                Error(FlowValidationCodeEnum.STEP_RESULT_NOT_GIVEN, "The point reads \"Spinner gone\", which waits until it finds nothing and so gives no point."),
                Error(FlowValidationCodeEnum.STEP_RESULT_NOT_GIVEN, "The drop point reads \"Spinner gone\", which waits until it finds nothing and so gives no point."),
            ]);
        }

        // Then a saved point says where, whatever step it read before.
        [Fact]
        public void A_saved_point_comes_before_a_step()
        {
            FlowStep move = _tree.Add(FlowStepTypeEnum.CURSOR_RELOCATE, "Move");
            (move.FlowPointId, move.FlowStepReferenceId) = (1, DELETED_ID);

            IssuesOf(move).ShouldBeEmpty();
        }

        // ================================================================
        // Check Value and Notify
        // ================================================================

        [Fact]
        public void A_check_needs_the_step_it_checks()
        {
            FlowStep check = _tree.Add(FlowStepTypeEnum.CHECK_VALUE, "Check", _tree.Success(_tree.Add(FlowStepTypeEnum.SEARCH_TEXT, "Read")));
            _tree.Add(FlowStepTypeEnum.WAIT, "Wait", _tree.Success(check));

            IssuesOf(check).ShouldBe([Error(FlowValidationCodeEnum.STEP_RESULT_MISSING, "Pick the step whose result is checked.")]);
        }

        [Fact]
        public void A_check_reads_a_step_above_on_its_success_side()
        {
            FlowStep read = _tree.Add(FlowStepTypeEnum.SEARCH_TEXT, "Read");
            FlowStep command = _tree.Add(FlowStepTypeEnum.SYSTEM_COMMAND, "Count files", _tree.Success(read));
            FlowStep check = _tree.Add(FlowStepTypeEnum.CHECK_VALUE, "Check", _tree.Success(command));
            _tree.Add(FlowStepTypeEnum.WAIT, "Wait", _tree.Success(check));

            check.FlowStepReferenceId = command.Id;
            IssuesOf(check).ShouldBeEmpty();

            check.FlowStepReferenceId = read.Id;
            IssuesOf(check).ShouldBeEmpty();
        }

        [Fact]
        public void A_check_reads_no_other_step()
        {
            FlowStep read = _tree.Add(FlowStepTypeEnum.SEARCH_TEXT, "Read");
            FlowStep check = _tree.Add(FlowStepTypeEnum.CHECK_VALUE, "Check", _tree.Failure(read));
            _tree.Add(FlowStepTypeEnum.WAIT, "Wait", _tree.Success(check));
            FlowStep beside = _tree.Add(FlowStepTypeEnum.SEARCH_TEXT, "Read beside it");

            foreach ((int sourceId, string name) in new[] { (read.Id, "Read"), (beside.Id, "Read beside it"), (DELETED_ID, "that step") })
            {
                check.FlowStepReferenceId = sourceId;

                string written = $"\"{name}\"";
                IssuesOf(check).ShouldBe([Error(FlowValidationCodeEnum.STEP_RESULT_UNREACHABLE, $"This checks {written}, which no longer executes above this step on the Success side.")]);
            }
        }

        [Fact]
        public void A_check_reads_no_text_that_waits_until_it_stops_matching()
        {
            FlowStep read = _tree.Add(FlowStepTypeEnum.SEARCH_TEXT, "Loading gone");
            read.SearchMode = SearchModeEnum.WAIT_UNTIL_NOT_FOUND;
            FlowStep check = _tree.Add(FlowStepTypeEnum.CHECK_VALUE, "Check", _tree.Success(read));
            check.FlowStepReferenceId = read.Id;
            _tree.Add(FlowStepTypeEnum.WAIT, "Wait", _tree.Success(check));

            IssuesOf(check).ShouldBe([Error(FlowValidationCodeEnum.STEP_RESULT_NOT_GIVEN, "This checks \"Loading gone\", which waits until its text stops matching and so gives no value.")]);
        }

        // What it includes is optional, and a failure is what it is most used to tell.
        [Fact]
        public void A_notify_includes_no_step_or_one_it_is_under_on_either_side()
        {
            FlowStep search = _tree.Add(FlowStepTypeEnum.SEARCH_IMAGE, "Find");
            FlowStep onSuccess = _tree.Add(FlowStepTypeEnum.NOTIFY, "Found", _tree.Success(search));
            FlowStep onFailure = _tree.Add(FlowStepTypeEnum.NOTIFY, "Not found", _tree.Add(FlowStepTypeEnum.LOOP, "Retry", _tree.Failure(search)));

            IssuesOf(onSuccess).ShouldBeEmpty();

            (onSuccess.FlowStepReferenceId, onFailure.FlowStepReferenceId) = (search.Id, search.Id);
            IssuesOf(onSuccess).ShouldBeEmpty();
            IssuesOf(onFailure).ShouldBeEmpty();
        }

        [Fact]
        public void A_notify_includes_no_other_step()
        {
            FlowStep loop = _tree.Add(FlowStepTypeEnum.LOOP, "Retry");
            FlowStep search = _tree.Add(FlowStepTypeEnum.SEARCH_IMAGE, "Find", loop);
            FlowStep notify = _tree.Add(FlowStepTypeEnum.NOTIFY, "Tell", loop);

            foreach (int sourceId in new[] { search.Id, loop.Id, DELETED_ID })
            {
                notify.FlowStepReferenceId = sourceId;

                IssuesOf(notify).ShouldBe([Error(FlowValidationCodeEnum.REPORTED_STEP_UNREACHABLE, "The step whose result this includes is no longer one it sits under.")]);
            }
        }

        // ================================================================
        // Empty branches
        // ================================================================

        [Theory]
        [InlineData(FlowStepTypeEnum.SEARCH_IMAGE)]
        [InlineData(FlowStepTypeEnum.SEARCH_TEXT)]
        [InlineData(FlowStepTypeEnum.SYSTEM_COMMAND)]
        [InlineData(FlowStepTypeEnum.WINDOW_FOCUS)]
        [InlineData(FlowStepTypeEnum.WINDOW_RESIZE)]
        [InlineData(FlowStepTypeEnum.WINDOW_RELOCATE)]
        [InlineData(FlowStepTypeEnum.WINDOW_CLOSE)]
        public void A_step_with_nothing_in_either_branch_is_a_warning(FlowStepTypeEnum type)
        {
            FlowStep step = _tree.Add(type, "Do it");
            IssuesOf(step).ShouldBe([Warning(FlowValidationCodeEnum.BRANCHES_EMPTY, "Success and Failure are both empty.")]);

            _tree.Success(step);
            FlowStep failure = _tree.Failure(step);
            IssuesOf(step).ShouldBe([Warning(FlowValidationCodeEnum.BRANCHES_EMPTY, "Success and Failure are both empty.")]);

            _tree.Add(FlowStepTypeEnum.WAIT, "Wait", failure);
            IssuesOf(step).ShouldBeEmpty();
        }

        // It has a step in it, greyed out.
        [Fact]
        public void A_branch_with_only_a_disabled_step_is_not_empty()
        {
            FlowStep search = _tree.Add(FlowStepTypeEnum.SEARCH_IMAGE, "Find");
            _tree.Add(FlowStepTypeEnum.WAIT, "Wait", _tree.Success(search)).IsDisabled = true;

            IssuesOf(search).ShouldBeEmpty();
        }

        [Fact]
        public void An_empty_loop_has_no_branches_to_fill()
        {
            IssuesOf(_tree.Add(FlowStepTypeEnum.LOOP, "Retry")).ShouldBeEmpty();
        }

        // ================================================================
        // Names
        // ================================================================

        private static (ValidationSeverityEnum, FlowValidationCodeEnum, string) UsedTwice(string name)
        {
            return Error(FlowValidationCodeEnum.NAME_DUPLICATE, $"\"{name}\" is used more than once. Steps, areas and points share one set of names, because the script refers to them by name.");
        }

        [Fact]
        public void Steps_of_one_name_are_each_told_whatever_the_case_and_the_spaces_around_it()
        {
            FlowStep first = _tree.Add(FlowStepTypeEnum.LOOP, "Retry");
            FlowStep second = _tree.Add(FlowStepTypeEnum.LOOP, " RETRY ", first);
            FlowStep other = _tree.Add(FlowStepTypeEnum.LOOP, "Retry 2");

            IssuesOf(first).ShouldBe([UsedTwice("Retry")]);
            IssuesOf(second).ShouldBe([UsedTwice(" RETRY ")]);
            IssuesOf(other).ShouldBeEmpty();
        }

        // It is still a line of the script, which is read by name.
        [Fact]
        public void A_disabled_step_keeps_its_name()
        {
            FlowStep disabled = _tree.Add(FlowStepTypeEnum.LOOP, "Retry");
            disabled.IsDisabled = true;
            FlowStep enabled = _tree.Add(FlowStepTypeEnum.LOOP, "Retry");

            IssuesOf(disabled).ShouldBe([UsedTwice("Retry")]);
            IssuesOf(enabled).ShouldBe([UsedTwice("Retry")]);
        }

        // The step is where it is fixed, so the area is not told as well.
        [Fact]
        public void A_step_and_an_area_of_one_name_are_told_on_the_step()
        {
            FlowStep step = _tree.Add(FlowStepTypeEnum.LOOP, "Browser");
            _otherNames.AddRange(["browser", "Header"]);

            FlowValidationResultDto result = Validate();

            On(result, step).ShouldBe([UsedTwice("Browser")]);
            OnTheFlow(result).ShouldBeEmpty();
        }

        [Fact]
        public void Areas_points_and_inputs_of_one_name_are_told_once_with_no_step_to_blame()
        {
            FlowStep step = _tree.Add(FlowStepTypeEnum.LOOP, "Retry");
            _otherNames.AddRange(["Header", "email", " HEADER", "header", "Email", "Footer"]);

            FlowValidationResultDto result = Validate();

            OnTheFlow(result).ShouldBe(
            [
                ("Header", Error(FlowValidationCodeEnum.NAME_DUPLICATE, "\"Header\" is used by more than one area or point.")),
                ("email", Error(FlowValidationCodeEnum.NAME_DUPLICATE, "\"email\" is used by more than one area or point.")),
            ]);
            On(result, step).ShouldBeEmpty();
        }

        // A step with no name has a rule of its own, and every search has a Success.
        [Fact]
        public void Steps_with_no_name_and_branches_share_none()
        {
            _tree.Add(FlowStepTypeEnum.LOOP, "");
            _tree.Add(FlowStepTypeEnum.LOOP, " ");
            _tree.Add(FlowStepTypeEnum.WAIT, "Wait", _tree.Success(_tree.Add(FlowStepTypeEnum.SEARCH_IMAGE, "Find")));
            _tree.Add(FlowStepTypeEnum.WAIT, "Success", _tree.Success(_tree.Add(FlowStepTypeEnum.SEARCH_IMAGE, "Find again")));

            Validate().Issues.ShouldBeEmpty();
        }

        // ================================================================
        // {{names}}
        // ================================================================

        private static (ValidationSeverityEnum, FlowValidationCodeEnum, string) Unknown(string name)
        {
            return Error(FlowValidationCodeEnum.VARIABLE_UNKNOWN, $"Nothing in this flow is called \"{name}\", so this step can never fill it in.");
        }

        [Fact]
        public void A_name_nothing_has_is_an_error_told_once_a_step()
        {
            FlowStep first = _tree.Typing("Type", "{{password}} {{ PASSWORD }} {{user name}}");
            first.Message = "{{Password}}";
            FlowStep second = _tree.Typing("Type more", "{{password}}");

            IssuesOf(first).ShouldBe([Unknown("password"), Unknown("user name")]);
            IssuesOf(second).ShouldBe([Unknown("password")]);
        }

        // Each text a step fills in as it executes, and no other: a pattern has braces of its own.
        [Fact]
        public void Names_are_looked_for_in_every_text_that_is_filled_in()
        {
            List<FlowStep> filledIn =
            [
                new FlowStep { KeyboardInputText = "{{gone}}" },
                new FlowStep { ShellCommandValue = "{{gone}}" },
                new FlowStep { ShellArguments = "{{gone}}" },
                new FlowStep { Message = "{{gone}}" },
                new FlowStep { ConditionText = "{{gone}}" },
                new FlowStep { ConditionTextEnd = "{{gone}}" },
            ];
            FlowStep asItIs = new FlowStep { Name = "{{gone}}", CodeComment = "{{gone}}", ResultExtractPattern = "{{gone}}", ShellWorkingDirectory = "{{gone}}", OcrLanguage = "{{gone}}" };

            foreach (FlowStep step in filledIn)
            {
                _tree.Steps.Clear();
                (step.Id, step.FlowStepType, step.Name) = (1, FlowStepTypeEnum.LOOP, "Do it");
                _tree.Steps.Add(step);

                IssuesOf(step).ShouldBe([Unknown("gone")]);
            }

            _tree.Steps.Clear();
            asItIs.FlowStepType = FlowStepTypeEnum.LOOP;
            _tree.Steps.Add(asItIs);
            IssuesOf(asItIs).ShouldBeEmpty();
        }

        [Fact]
        public void The_name_of_an_input_is_known_in_any_case()
        {
            _otherNames.AddRange(["email", "user name"]);
            FlowStep type = _tree.Typing("Type", "{{Email}} {{ user name }} {{{{escaped}}}}");

            IssuesOf(type).ShouldBeEmpty();
        }

        // What a step read or printed is kept whichever way it went, for the steps under it.
        [Theory]
        [InlineData(FlowStepTypeEnum.SEARCH_TEXT)]
        [InlineData(FlowStepTypeEnum.SYSTEM_COMMAND)]
        public void A_steps_value_is_known_on_either_side_of_it_and_nowhere_else(FlowStepTypeEnum type)
        {
            FlowStep read = _tree.Add(type, "Total");
            FlowStep onSuccess = _tree.Typing("Type", "{{total}}", _tree.Success(read));
            FlowStep onFailure = _tree.Typing("Type anyway", "{{ Total }}", _tree.Add(FlowStepTypeEnum.LOOP, "Retry", _tree.Failure(read)));
            FlowStep after = _tree.Typing("Type after", "{{TOTAL}}");
            read.ConditionText = "{{Total}}";

            IssuesOf(onSuccess).ShouldBeEmpty();
            IssuesOf(onFailure).ShouldBeEmpty();

            (ValidationSeverityEnum, FlowValidationCodeEnum, string) notAbove = Error(FlowValidationCodeEnum.STEP_RESULT_UNREACHABLE, "{{Total}} reads \"Total\", which is not above this step, so it has no value here. A step's value is kept for the steps under it.");
            IssuesOf(after).ShouldBe([notAbove]);
            IssuesOf(read).ShouldBe([notAbove]);
        }

        [Fact]
        public void A_step_that_keeps_no_value_is_an_error_wherever_it_is()
        {
            FlowStep find = _tree.Add(FlowStepTypeEnum.SEARCH_IMAGE, "Find");
            FlowStep under = _tree.Typing("Type", "{{Find}}", _tree.Success(find));
            FlowStep after = _tree.Typing("Type after", "{{Type}}");

            IssuesOf(under).ShouldBe([Error(FlowValidationCodeEnum.STEP_RESULT_NOT_GIVEN, "{{Find}} reads \"Find\", which keeps no value. Only a Read Text or a System Command step keeps what it read or printed.")]);
            IssuesOf(after).ShouldBe([Error(FlowValidationCodeEnum.STEP_RESULT_NOT_GIVEN, "{{Type}} reads \"Type\", which keeps no value. Only a Read Text or a System Command step keeps what it read or printed.")]);
        }

        [Fact]
        public void A_text_that_waits_until_it_stops_matching_keeps_no_value()
        {
            FlowStep gone = _tree.Add(FlowStepTypeEnum.SEARCH_TEXT, " Banner gone ");
            gone.SearchMode = SearchModeEnum.WAIT_UNTIL_NOT_FOUND;
            FlowStep type = _tree.Typing("Type", "{{banner gone}}", _tree.Success(gone));

            IssuesOf(type).ShouldBe([Error(FlowValidationCodeEnum.STEP_RESULT_NOT_GIVEN, "{{Banner gone}} reads \" Banner gone \", which waits until its text stops matching and so keeps no value.")]);
        }

        // The name is taken twice, which is told on its own.
        [Fact]
        public void A_name_a_step_and_an_input_share_is_the_steps()
        {
            _otherNames.Add("Total");
            _tree.Add(FlowStepTypeEnum.LOOP, "Total");
            FlowStep type = _tree.Typing("Type", "{{Total}}");

            IssuesOf(type).ShouldBe([Error(FlowValidationCodeEnum.STEP_RESULT_NOT_GIVEN, "{{Total}} reads \"Total\", which keeps no value. Only a Read Text or a System Command step keeps what it read or printed.")]);
        }

        // The branch rows are called Success and Failure in every flow, and nobody named them.
        [Fact]
        public void A_branch_is_no_name_a_step_can_use()
        {
            FlowStep read = _tree.Add(FlowStepTypeEnum.SEARCH_TEXT, "Read");
            FlowStep type = _tree.Typing("Type", "{{Success}}", _tree.Success(read));

            IssuesOf(type).ShouldBe([Unknown("Success")]);
        }

        // Disabled, it is not executed, and neither is what is under it.
        [Fact]
        public void A_disabled_steps_names_are_not_looked_at()
        {
            FlowStep type = _tree.Typing("Type", "{{gone}}");
            type.IsDisabled = true;

            IssuesOf(type).ShouldBeEmpty();
        }

        // ================================================================
        // Held keys
        // ================================================================

        private static (ValidationSeverityEnum, FlowValidationCodeEnum, string) StaysHeld(string keys)
        {
            return Warning(FlowValidationCodeEnum.KEYS_NOT_RELEASED, $"Nothing below lets go of {keys}, so it stays held until the execution ends.");
        }

        [Fact]
        public void Keys_held_with_nothing_letting_them_go_are_a_warning()
        {
            FlowStep hold = _tree.Keys("Hold", "Ctrl", KeyboardKeyActionTypeEnum.HOLD);
            FlowStep press = _tree.Keys("Press", "Ctrl+S", KeyboardKeyActionTypeEnum.PRESS);
            FlowStep old = _tree.Keys("Press as before", "Ctrl", null);

            IssuesOf(hold).ShouldBe([StaysHeld("Ctrl")]);
            IssuesOf(press).ShouldBeEmpty();
            IssuesOf(old).ShouldBeEmpty();
        }

        // Keys that read as none are the same when they are written the same.
        [Theory]
        [InlineData("Ctrl", "Ctrl", true)]
        [InlineData("Ctrl+Shift", "shift + ctrl", true)]
        [InlineData("Ctrl+Shift", "Ctrl+Shift+Ctrl", true)]
        [InlineData("Ctrl+Shift", "Ctrl", false)]
        [InlineData("Ctrl", "Ctrl+Shift", false)]
        [InlineData("Shift", "Ctrl", false)]
        [InlineData("{{key}}", " {{KEY}} ", true)]
        [InlineData("{{key}}", "Ctrl", false)]
        [InlineData("Ctrl", "{{key}}", false)]
        public void A_release_lets_go_of_the_same_keys_in_any_order_and_case(string held, string released, bool isReleased)
        {
            _otherNames.Add("key");
            FlowStep hold = _tree.Keys("Hold", held, KeyboardKeyActionTypeEnum.HOLD);
            _tree.Keys("Release", released, KeyboardKeyActionTypeEnum.RELEASE);

            List<(ValidationSeverityEnum, FlowValidationCodeEnum, string)> expected = [];
            if (!isReleased)
                expected.Add(StaysHeld(held));

            IssuesOf(hold).ShouldBe(expected);
        }

        // Below as the script writes it: under a step is after it, and before the next one.
        [Fact]
        public void Only_a_release_further_down_the_script_lets_go()
        {
            FlowStep last = _tree.Add(FlowStepTypeEnum.LOOP, "Last");
            FlowStep first = _tree.Add(FlowStepTypeEnum.LOOP, "First");
            FlowStep release = _tree.Keys("Release", "Ctrl", KeyboardKeyActionTypeEnum.RELEASE, _tree.Add(FlowStepTypeEnum.LOOP, "Inside", first));
            FlowStep hold = _tree.Keys("Hold", "Ctrl", KeyboardKeyActionTypeEnum.HOLD, first);
            last.OrderNumber = 50;

            IssuesOf(hold).ShouldBe([StaysHeld("Ctrl")]);

            release.ParentFlowStepId = last.Id;
            IssuesOf(hold).ShouldBeEmpty();
        }

        [Fact]
        public void One_release_lets_go_of_every_hold_above_it()
        {
            FlowStep first = _tree.Keys("Hold", "Ctrl", KeyboardKeyActionTypeEnum.HOLD);
            FlowStep second = _tree.Keys("Hold again", "Ctrl", KeyboardKeyActionTypeEnum.HOLD);
            _tree.Keys("Release", "Ctrl", KeyboardKeyActionTypeEnum.RELEASE);

            IssuesOf(first).ShouldBeEmpty();
            IssuesOf(second).ShouldBeEmpty();
        }

        // Typed as it is written, "Ctrl" is four letters.
        [Fact]
        public void Typed_text_holds_and_lets_go_of_nothing()
        {
            FlowStep typing = _tree.Keys("Type", "Ctrl", KeyboardKeyActionTypeEnum.HOLD);
            typing.KeyboardInputType = KeyboardInputTypeEnum.TEXT;
            FlowStep hold = _tree.Keys("Hold", "Ctrl", KeyboardKeyActionTypeEnum.HOLD);
            _tree.Keys("Type more", "Ctrl", KeyboardKeyActionTypeEnum.RELEASE).KeyboardInputType = KeyboardInputTypeEnum.TEXT;

            // Its type was changed, and it kept the keys it had.
            _tree.Keys("Wait", "Ctrl", KeyboardKeyActionTypeEnum.RELEASE).FlowStepType = FlowStepTypeEnum.WAIT;

            IssuesOf(typing).ShouldBeEmpty();
            IssuesOf(hold).ShouldBe([StaysHeld("Ctrl")]);
        }

        [Fact]
        public void A_disabled_step_holds_and_lets_go_of_nothing()
        {
            FlowStep parked = _tree.Keys("Hold parked", "Shift", KeyboardKeyActionTypeEnum.HOLD);
            parked.IsDisabled = true;
            FlowStep hold = _tree.Keys("Hold", "Ctrl", KeyboardKeyActionTypeEnum.HOLD);
            FlowStep loop = _tree.Add(FlowStepTypeEnum.LOOP, "Parked");
            _tree.Keys("Release", "Ctrl", KeyboardKeyActionTypeEnum.RELEASE, loop);

            IssuesOf(parked).ShouldBeEmpty();
            IssuesOf(hold).ShouldBeEmpty();

            loop.IsDisabled = true;
            IssuesOf(hold).ShouldBe([StaysHeld("Ctrl")]);
        }

        // ================================================================
        // Where a step sits
        // ================================================================

        private static (ValidationSeverityEnum, FlowValidationCodeEnum, string) Misplaced(string message)
        {
            return Error(FlowValidationCodeEnum.STEP_MISPLACED, message);
        }

        // Branches, loops and an End Execution's cleanup hold steps.
        [Fact]
        public void Steps_in_what_holds_them_are_fine()
        {
            FlowStep search = _tree.Add(FlowStepTypeEnum.SEARCH_IMAGE, "Find");
            _tree.Add(FlowStepTypeEnum.WAIT, "Wait in the loop", _tree.Add(FlowStepTypeEnum.LOOP, "Retry", _tree.Success(search)));
            _tree.Add(FlowStepTypeEnum.WAIT, "Wait before stopping", _tree.Add(FlowStepTypeEnum.END_EXECUTION, "Stop", _tree.Failure(search)));

            Validate().Issues.ShouldBeEmpty();
        }

        // Rows of an older version have no name.
        [Fact]
        public void A_branch_at_the_top_of_the_flow_is_an_error()
        {
            FlowStep success = _tree.Add(FlowStepTypeEnum.SUCCESS, "");
            FlowStep failure = _tree.Add(FlowStepTypeEnum.FAILURE, "Failure");

            IssuesOf(success).ShouldBe([Misplaced("This Success is at the top of the flow, with no step above it to branch from.")]);
            IssuesOf(failure).ShouldBe([Misplaced("This Failure is at the top of the flow, with no step above it to branch from.")]);
        }

        [Fact]
        public void A_step_under_a_check_itself_rather_than_in_a_branch_never_executes()
        {
            FlowStep search = _tree.Add(FlowStepTypeEnum.SEARCH_IMAGE, "Find");
            _tree.Add(FlowStepTypeEnum.WAIT, "Wait in Success", _tree.Success(search));
            FlowStep wait = _tree.Add(FlowStepTypeEnum.WAIT, "Wait", search);

            IssuesOf(wait).ShouldBe([Misplaced("\"Wait\" is under \"Find\" itself rather than in its Success or Failure, so it never executes.")]);
        }

        // The walk takes the first by its place, so what is in the second never executes.
        [Fact]
        public void A_second_branch_of_a_kind_never_executes()
        {
            FlowStep search = _tree.Add(FlowStepTypeEnum.SEARCH_IMAGE, "Find");
            FlowStep success = _tree.Success(search);
            FlowStep failure = _tree.Failure(search);
            FlowStep secondFailure = _tree.Failure(search);
            FlowStep secondSuccess = _tree.Success(search);
            _tree.Add(FlowStepTypeEnum.WAIT, "Wait", success);

            IssuesOf(success).ShouldBeEmpty();
            IssuesOf(failure).ShouldBeEmpty();
            IssuesOf(secondFailure).ShouldBe([Misplaced("\"Find\" already has a Failure, so what is in this second one never executes.")]);
            IssuesOf(secondSuccess).ShouldBe([Misplaced("\"Find\" already has a Success, so what is in this second one never executes.")]);

            success.OrderNumber = 50;
            IssuesOf(success).ShouldBe([Misplaced("\"Find\" already has a Success, so what is in this second one never executes.")]);
            IssuesOf(secondSuccess).ShouldBeEmpty();
        }

        // The walk takes a press's children whatever it did, so these would always execute.
        [Fact]
        public void A_branch_under_a_step_without_branches_is_an_error()
        {
            FlowStep press = _tree.Keys("Press F11", "F11", KeyboardKeyActionTypeEnum.PRESS);
            FlowStep failure = _tree.Failure(press);
            FlowStep stop = _tree.Add(FlowStepTypeEnum.END_EXECUTION, "Stop", failure);
            FlowStep inLoop = _tree.Success(_tree.Add(FlowStepTypeEnum.LOOP, "Retry"));

            IssuesOf(failure).ShouldBe([Misplaced("This Failure is under \"Press F11\", which has no branches: only a search, a check, a command or a window step has a Success and a Failure.")]);
            IssuesOf(inLoop).ShouldBe([Misplaced("This Success is under \"Retry\", which has no branches: only a search, a check, a command or a window step has a Success and a Failure.")]);
            IssuesOf(stop).ShouldBeEmpty();
        }

        // By what it is, since a row of an older version has no name.
        [Fact]
        public void A_branch_under_a_branch_is_an_error()
        {
            FlowStep failure = _tree.Failure(_tree.Add(FlowStepTypeEnum.SEARCH_IMAGE, "Find"));
            failure.Name = "";
            FlowStep success = _tree.Success(failure);

            IssuesOf(success).ShouldBe([Misplaced("This Success is under \"Failure\", which has no branches: only a search, a check, a command or a window step has a Success and a Failure.")]);
        }

        // Each of them, though the one above it is misplaced already.
        [Fact]
        public void A_step_under_one_that_holds_none_is_an_error()
        {
            FlowStep press = _tree.Keys("Press F11", "F11", KeyboardKeyActionTypeEnum.PRESS);
            FlowStep wait = _tree.Add(FlowStepTypeEnum.WAIT, "Wait", press);
            FlowStep click = _tree.Add(FlowStepTypeEnum.CURSOR_CLICK, "Click", wait);

            IssuesOf(press).ShouldBeEmpty();
            IssuesOf(wait).ShouldBe([Misplaced("\"Wait\" is under \"Press F11\", which holds no steps.")]);
            IssuesOf(click).ShouldBe([Misplaced("\"Click\" is under \"Wait\", which holds no steps.")]);
        }

        [Fact]
        public void A_disabled_step_and_what_is_under_it_are_misplaced_nowhere()
        {
            FlowStep press = _tree.Keys("Press F11", "F11", KeyboardKeyActionTypeEnum.PRESS);
            FlowStep wait = _tree.Add(FlowStepTypeEnum.WAIT, "Wait", press);
            _tree.Add(FlowStepTypeEnum.CURSOR_CLICK, "Click", wait);
            wait.IsDisabled = true;

            Validate().Issues.ShouldBeEmpty();
        }

        // ================================================================
        // A broken tree
        // ================================================================

        // Nothing keeps a stack of its own growing with the steps that hold each other, and nothing
        // looks for the top for ever.
        [Fact]
        public void Steps_whose_parents_circle_back_or_are_gone_are_looked_at_without_end()
        {
            FlowStep first = _tree.Add(FlowStepTypeEnum.LOOP, "First");
            FlowStep second = _tree.Add(FlowStepTypeEnum.LOOP, "Second", first);
            first.ParentFlowStepId = second.Id;
            FlowStep end = _tree.Add(FlowStepTypeEnum.END_EXECUTION, "Stop", second);
            FlowStep orphan = _tree.Add(FlowStepTypeEnum.END_EXECUTION, "Orphan");
            orphan.ParentFlowStepId = DELETED_ID;

            IssuesOf(end).ShouldBeEmpty();
            IssuesOf(orphan).ShouldBeEmpty();
        }

        // .NET cannot catch a stack overflow, so the backend would close instead. On a small stack a
        // walk that calls itself for each level ends long before the bottom.
        [Fact]
        public void A_flow_nested_ten_thousand_deep_is_checked_to_the_bottom()
        {
            const int DEPTH = 10_000;
            const int STACK_SIZE = 256 * 1024;

            FlowStep hold = _tree.Keys("Hold Shift", "Shift", KeyboardKeyActionTypeEnum.HOLD);
            FlowStep parent = _tree.Add(FlowStepTypeEnum.LOOP, "Loop 1");
            for (int level = 2; level <= DEPTH; level++)
                parent = _tree.Add(FlowStepTypeEnum.LOOP, "Loop " + level, parent);

            FlowStep press = _tree.Keys("Press F11", "F11", KeyboardKeyActionTypeEnum.PRESS, parent);
            FlowStep wait = _tree.Add(FlowStepTypeEnum.WAIT, "Wait", press);
            _tree.Keys("Release Shift", "Shift", KeyboardKeyActionTypeEnum.RELEASE, parent);

            FlowValidationResultDto result = new FlowValidationResultDto();
            Thread thread = new Thread(() => result = Validate(), STACK_SIZE);
            thread.Start();
            thread.Join();

            On(result, hold).ShouldBeEmpty();
            On(result, wait).ShouldBe([Misplaced("\"Wait\" is under \"Press F11\", which holds no steps.")]);
        }
    }
}
