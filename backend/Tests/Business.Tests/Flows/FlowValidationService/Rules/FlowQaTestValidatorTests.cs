using Business.Flows.FlowValidationService.Rules;
using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using static Business.Tests.Flows.Issues;

namespace Business.Tests.Flows
{
    /// <summary>A QA test's checks can each fail it: one that cannot proves nothing.</summary>
    public sealed class FlowQaTestValidatorTests
    {
        private static readonly (ValidationSeverityEnum, FlowValidationCodeEnum, string) CANNOT_FAIL = Note(FlowValidationCodeEnum.CHECK_CANNOT_FAIL, "Failing this check never fails the execution: nothing under its Failure branch ends it. Add End Execution failed there if the test is meant to prove it.");

        private readonly StepTree _tree = new StepTree();

        private List<(ValidationSeverityEnum, FlowValidationCodeEnum, string)> IssuesOf(FlowStep step)
        {
            FlowValidationResultDto result = new FlowValidationResultDto();
            FlowQaTestValidator.Validate(_tree.Steps, result);

            return On(result, step);
        }

        [Theory]
        [InlineData(FlowStepTypeEnum.SEARCH_IMAGE)]
        [InlineData(FlowStepTypeEnum.SEARCH_TEXT)]
        [InlineData(FlowStepTypeEnum.CHECK_VALUE)]
        public void A_check_whose_failure_ends_nothing_has_a_note(FlowStepTypeEnum type)
        {
            FlowStep check = _tree.Add(type, "Find Saved");
            IssuesOf(check).ShouldBe([CANNOT_FAIL]);

            _tree.Add(FlowStepTypeEnum.WAIT, "Wait", _tree.Failure(check));
            IssuesOf(check).ShouldBe([CANNOT_FAIL]);
        }

        // Going on as passed is not failing, and on the Success side it does not fail when the check does.
        [Fact]
        public void A_check_that_ends_the_execution_as_passed_or_when_it_succeeds_has_one_too()
        {
            FlowStep check = _tree.Add(FlowStepTypeEnum.SEARCH_IMAGE, "Find Saved");
            _tree.Add(FlowStepTypeEnum.END_EXECUTION, "Fail", _tree.Success(check));
            _tree.Add(FlowStepTypeEnum.END_EXECUTION, "Pass", _tree.Failure(check)).EndExecutionAsSuccess = true;

            IssuesOf(check).ShouldBe([CANNOT_FAIL]);
        }

        [Fact]
        public void A_check_whose_failure_fails_the_execution_has_none()
        {
            FlowStep check = _tree.Add(FlowStepTypeEnum.SEARCH_IMAGE, "Find Saved");
            _tree.Add(FlowStepTypeEnum.END_EXECUTION, "Fail", _tree.Failure(check));

            IssuesOf(check).ShouldBeEmpty();
        }

        // Whichever way the retry goes, it is still where the first one's failure ends up.
        [Fact]
        public void Nor_has_one_whose_failure_fails_it_further_down()
        {
            FlowStep check = _tree.Add(FlowStepTypeEnum.SEARCH_IMAGE, "Find Saved");
            FlowStep retry = _tree.Add(FlowStepTypeEnum.SEARCH_IMAGE, "Find Retry", _tree.Failure(check));
            _tree.Add(FlowStepTypeEnum.END_EXECUTION, "Fail", _tree.Success(retry));

            IssuesOf(check).ShouldBeEmpty();
            IssuesOf(retry).ShouldBe([CANNOT_FAIL]);
        }

        // They have branches, but they do what they are told rather than prove anything.
        [Theory]
        [InlineData(FlowStepTypeEnum.SYSTEM_COMMAND)]
        [InlineData(FlowStepTypeEnum.WINDOW_FOCUS)]
        [InlineData(FlowStepTypeEnum.WINDOW_CLOSE)]
        [InlineData(FlowStepTypeEnum.WAIT)]
        public void A_step_that_checks_nothing_has_none(FlowStepTypeEnum type)
        {
            IssuesOf(_tree.Add(type, "Do it")).ShouldBeEmpty();
        }

        // By then the test has passed or failed.
        [Fact]
        public void A_check_under_an_end_execution_has_none()
        {
            FlowStep end = _tree.Add(FlowStepTypeEnum.END_EXECUTION, "Stop");
            FlowStep direct = _tree.Add(FlowStepTypeEnum.SEARCH_IMAGE, "Find Dialog", end);
            FlowStep deeper = _tree.Add(FlowStepTypeEnum.SEARCH_IMAGE, "Find Close", _tree.Add(FlowStepTypeEnum.LOOP, "Retry", _tree.Success(direct)));

            IssuesOf(direct).ShouldBeEmpty();
            IssuesOf(deeper).ShouldBeEmpty();
        }

        [Fact]
        public void A_check_whose_parents_are_gone_or_circle_back_has_one()
        {
            FlowStep orphan = _tree.Add(FlowStepTypeEnum.SEARCH_IMAGE, "Orphan");
            orphan.ParentFlowStepId = 99;
            FlowStep first = _tree.Add(FlowStepTypeEnum.LOOP, "First");
            FlowStep second = _tree.Add(FlowStepTypeEnum.LOOP, "Second", first);
            first.ParentFlowStepId = second.Id;
            FlowStep circled = _tree.Add(FlowStepTypeEnum.SEARCH_IMAGE, "Circled", second);

            IssuesOf(orphan).ShouldBe([CANNOT_FAIL]);
            IssuesOf(circled).ShouldBe([CANNOT_FAIL]);
        }
    }
}
