using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>What is wrong with a flow, for the marks on its tree. Each check is the validator's to test.</summary>
    public sealed class ValidateFlowHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task An_issue_names_its_step_and_the_steps_above_it()
        {
            FlowStep loop = new FlowStep { FlowStepType = FlowStepTypeEnum.LOOP, Name = "Loop", LoopCount = 2 };
            FlowStep move = new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_RELOCATE, Name = "Move", ParentFlowStep = loop };
            int id = _app.Database.SaveFlow(new Flow { Name = "Claim rewards" }, loop, move);

            FlowValidationResultDto result = await _app.CallAsync<FlowValidationResultDto>("Flow.validate", id);

            result.HasErrors.ShouldBeTrue();
            FlowValidationIssueDto issue = result.Issues.ShouldHaveSingleItem();
            (issue.FlowStepId, issue.FlowStepName, issue.Severity, issue.Code).ShouldBe((move.Id, "Move", ValidationSeverityEnum.ERROR, FlowValidationCodeEnum.POINT_MISSING));
            issue.ParentFlowStepIds.ShouldBe([loop.Id]);
            issue.Path.ShouldBe(["Loop"]);
            issue.Message.ShouldNotBeNullOrWhiteSpace();
        }

        [Fact]
        public async Task A_flow_with_nothing_wrong_has_no_issues()
        {
            int id = _app.Database.SaveFlow(new Flow { Name = "Claim rewards" }, new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, Name = "Wait", WaitForMilliseconds = 100 });

            FlowValidationResultDto result = await _app.CallAsync<FlowValidationResultDto>("Flow.validate", id);

            result.HasErrors.ShouldBeFalse();
            result.Issues.ShouldBeEmpty();
        }
    }
}
