using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;

namespace Business.Tests.Flows
{
    /// <summary>What validation says, as a test compares it: how much it matters, its code and its words.</summary>
    internal static class Issues
    {
        public static (ValidationSeverityEnum, FlowValidationCodeEnum, string) Error(FlowValidationCodeEnum code, string message)
        {
            return (ValidationSeverityEnum.ERROR, code, message);
        }

        public static (ValidationSeverityEnum, FlowValidationCodeEnum, string) Warning(FlowValidationCodeEnum code, string message)
        {
            return (ValidationSeverityEnum.WARNING, code, message);
        }

        public static (ValidationSeverityEnum, FlowValidationCodeEnum, string) Note(FlowValidationCodeEnum code, string message)
        {
            return (ValidationSeverityEnum.INFO, code, message);
        }

        /// <summary>What is said of this step, each naming it.</summary>
        public static List<(ValidationSeverityEnum, FlowValidationCodeEnum, string)> On(FlowValidationResultDto result, FlowStep step)
        {
            List<FlowValidationIssueDto> issues = result.Issues.Where(x => x.FlowStepId == step.Id).ToList();
            issues.ShouldAllBe(x => x.FlowStepName == step.Name);

            return issues.Select(x => (x.Severity, x.Code, x.Message)).ToList();
        }

        /// <summary>What is said of no step, with what it names instead.</summary>
        public static List<(string, (ValidationSeverityEnum, FlowValidationCodeEnum, string))> OnTheFlow(FlowValidationResultDto result)
        {
            return result.Issues.Where(x => x.FlowStepId == null).Select(x => (x.FlowStepName, (x.Severity, x.Code, x.Message))).ToList();
        }
    }
}
