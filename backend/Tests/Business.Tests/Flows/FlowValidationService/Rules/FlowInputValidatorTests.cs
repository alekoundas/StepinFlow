using Business.Flows.FlowValidationService.Rules;
using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using static Business.Tests.Flows.Issues;

namespace Business.Tests.Flows
{
    /// <summary>An input the steps type needs a value, and its own row is where one is given.</summary>
    public sealed class FlowInputValidatorTests
    {
        private static List<(string, (ValidationSeverityEnum, FlowValidationCodeEnum, string))> IssuesOf(IReadOnlyList<FlowStep> steps, params FlowInput[] inputs)
        {
            FlowValidationResultDto result = new FlowValidationResultDto();
            FlowInputValidator.Validate(steps, inputs, result);
            result.Issues.ShouldAllBe(x => x.FlowStepId == null);

            return OnTheFlow(result);
        }

        private static FlowStep Typing(string text)
        {
            return new FlowStep { FlowStepType = FlowStepTypeEnum.KEYBOARD_INPUT, Name = "Type", KeyboardInputText = text };
        }

        [Fact]
        public void An_input_without_a_value_is_an_error_on_its_own_row()
        {
            FlowInput password = new FlowInput { Name = "password", IsSecret = true };
            FlowInput username = new FlowInput { Name = "username" };

            IssuesOf([Typing("{{username}} {{password}}")], password, username).ShouldBe(
            [
                ("password", Error(FlowValidationCodeEnum.INPUT_VALUE_MISSING, "This secret has no value yet, so the steps that type {{password}} have nothing to type. Set it once on the Inputs tab: it stays in this machine's database and is never shown again.")),
                ("username", Error(FlowValidationCodeEnum.INPUT_VALUE_MISSING, "This input has no value, so the steps that type {{username}} have nothing to type. Give it one on the Inputs tab.")),
            ]);
        }

        [Fact]
        public void An_input_with_its_value_is_fine()
        {
            FlowInput password = new FlowInput { Name = "password", IsSecret = true, SecretValue = "set" };
            FlowInput username = new FlowInput { Name = "username", DefaultValue = "ops@example.com" };
            FlowInput blank = new FlowInput { Name = "separator", DefaultValue = " " };

            IssuesOf([Typing("{{username}}{{separator}}{{password}}")], password, username, blank).ShouldBeEmpty();
        }

        // A secret is typed from the value kept apart and any other from the one in the script.
        [Fact]
        public void The_value_of_the_other_kind_is_none()
        {
            FlowInput password = new FlowInput { Name = "password", IsSecret = true, DefaultValue = "hunter2" };
            FlowInput username = new FlowInput { Name = "username", SecretValue = "set" };

            IssuesOf([Typing("{{username}} {{password}}")], password, username).Select(x => x.Item1).ShouldBe(["password", "username"]);
        }

        // Only a step typing it would stop.
        [Fact]
        public void An_input_no_step_types_needs_no_value()
        {
            FlowInput password = new FlowInput { Name = "password", IsSecret = true };

            IssuesOf([Typing("password"), Typing("{{{{password}}}}"), Typing("{{passwords}}")], password).ShouldBeEmpty();
            IssuesOf([], password).ShouldBeEmpty();
        }

        [Fact]
        public void An_input_is_told_once_however_many_steps_type_it_and_however_they_write_it()
        {
            FlowInput password = new FlowInput { Name = " Password ", IsSecret = true };

            (string name, (ValidationSeverityEnum, FlowValidationCodeEnum, string Message) issue) = IssuesOf([Typing("{{password}}"), Typing("{{ PASSWORD }}{{Password}}")], password).ShouldHaveSingleItem();

            name.ShouldBe(" Password ");
            issue.Message.ShouldStartWith("This secret has no value yet, so the steps that type {{Password}} have nothing to type.");
        }

        // Each text a step fills in as it executes, and no other.
        [Fact]
        public void An_input_is_typed_in_every_text_that_is_filled_in()
        {
            FlowInput username = new FlowInput { Name = "username" };
            List<FlowStep> filledIn =
            [
                new FlowStep { KeyboardInputText = "{{username}}" },
                new FlowStep { ShellCommandValue = "{{username}}" },
                new FlowStep { ShellArguments = "{{username}}" },
                new FlowStep { Message = "{{username}}" },
                new FlowStep { ConditionText = "{{username}}" },
                new FlowStep { ConditionTextEnd = "{{username}}" },
            ];
            FlowStep asItIs = new FlowStep { Name = "{{username}}", CodeComment = "{{username}}", ResultExtractPattern = "{{username}}", ShellWorkingDirectory = "{{username}}" };

            foreach (FlowStep step in filledIn)
                IssuesOf([step], username).Count.ShouldBe(1);

            IssuesOf([asItIs], username).ShouldBeEmpty();
        }
    }
}
