using System.Reflection;
using Business.Ai.Helpers;
using Business.Ai.Tools;
using Core.Enums;

namespace Business.Tests.Ai.Helpers
{
    /// <summary>
    /// The model's standing instructions name tools, statuses and step types of the code. One renamed
    /// there would leave the model calling something that is gone.
    /// </summary>
    public sealed class AiPromptHelperTests
    {
        private static readonly char[] AROUND_WORDS = [' ', '\n', '\r', '.', ',', ';', ':', '(', ')', '"', '/', '`', '\''];

        private static List<string> Words(string text)
        {
            return text.Split(AROUND_WORDS, StringSplitOptions.RemoveEmptyEntries).Distinct().ToList();
        }

        // The first call to make for each question it shows, as "SearchSteps(text: "chrome", flowStepType: "")".
        private static List<string> CallsShown()
        {
            return AiPromptHelper.AskAboutFlows.Split('\n')
                .Where(x => x.Contains("->", StringComparison.Ordinal) && x.TrimStart().StartsWith("- \"", StringComparison.Ordinal))
                .SelectMany(x => x[(x.IndexOf("->", StringComparison.Ordinal) + 2)..].Split(", then "))
                .Select(x => x.Trim())
                .ToList();
        }

        // Each name stands before a colon, outside the quotes: question: "how do I …?"
        private static List<string> ArgumentsOf(string call)
        {
            return call.Split('"')
                .Where((_, i) => i % 2 == 0)
                .SelectMany(x => x.Split([' ', '(', ',']))
                .Where(x => x.EndsWith(':'))
                .Select(x => x.TrimEnd(':'))
                .ToList();
        }

        private static MethodInfo ToolOf(string call)
        {
            string name = call[..call.IndexOf('(', StringComparison.Ordinal)];
            MethodInfo? tool = typeof(DbQueryTools).GetMethod(name) ?? typeof(AiDocumentTools).GetMethod(name);

            return tool.ShouldNotBeNull($"There is no tool {name}.");
        }

        [Fact]
        public void Every_call_it_shows_is_one_a_tool_takes()
        {
            List<string> calls = CallsShown();
            calls.Count.ShouldBeGreaterThan(15);
            calls.SelectMany(ArgumentsOf).ShouldContain("flowStepType");

            foreach (string call in calls)
            {
                List<string> parameters = ToolOf(call).GetParameters().Select(x => x.Name!).ToList();

                ArgumentsOf(call).ShouldBeSubsetOf(parameters, call);
            }
        }

        [Fact]
        public void Every_tool_status_and_step_type_it_names_exists()
        {
            List<string> known = typeof(DbQueryTools).GetMethods().Select(x => x.Name)
                .Concat(typeof(AiDocumentTools).GetMethods().Select(x => x.Name))
                .Concat(Enum.GetNames<ExecutionStatusEnum>())
                .Concat(Enum.GetNames<StepOutcomeEnum>())
                .Concat(Enum.GetNames<FlowStepTypeEnum>())
                .Concat(Enum.GetNames<SearchModeEnum>())
                .Concat(Enum.GetNames<ScalesWithEnum>())
                .Concat(Enum.GetNames<TemplateMatchModeEnum>())
                .ToList();

            // The two left out are plain English.
            List<string> named = Words(AiPromptHelper.AskAboutFlows)
                .Where(x => x.Length > 2 && x.All(letter => char.IsUpper(letter) || letter == '_'))
                .Except(["OCR", "GUI"])
                .ToList();

            named.Count.ShouldBeGreaterThan(10);
            named.ShouldBeSubsetOf(known);
        }

        // EndedExecution, flowStepType: a capital inside the word.
        [Fact]
        public void Every_field_it_names_is_one_a_tool_takes_or_gives_back()
        {
            List<MethodInfo> tools = typeof(DbQueryTools).GetMethods().Concat(typeof(AiDocumentTools).GetMethods()).ToList();
            List<string> known = tools.Select(x => x.Name)
                .Concat(tools.SelectMany(x => x.GetParameters()).Select(x => x.Name!))
                .Concat(typeof(DbQueryTools).GetNestedTypes().SelectMany(x => x.GetProperties()).Select(x => x.Name))
                .ToList();

            List<string> named = Words(AiPromptHelper.AskAboutFlows)
                .Where(x => x.Any(char.IsLower) && x.Skip(1).Any(char.IsUpper))
                .ToList();

            named.ShouldContain("LeftOut");
            named.ShouldBeSubsetOf(known);
        }

        [Fact]
        public void The_page_a_question_is_asked_on_is_said_with_the_ids_to_look_up()
        {
            AiPromptHelper.LookingAtFlow(17, "Login").ShouldStartWith("The user is looking at the flow \"Login\" (flow id 17).");

            string execution = AiPromptHelper.LookingAtExecution(102, 17, "Login", null);
            execution.ShouldStartWith("The user is looking at execution 102 of the flow \"Login\" (flow id 17).");
            execution.ShouldContain("GetExecutionSteps(102)");
            execution.ShouldNotContain("GetFlowStepDetail");

            AiPromptHelper.LookingAtExecution(102, 17, "Login", 5).ShouldBe($"{execution} The question is about step 5, so read it with GetFlowStepDetail(5) too.");
        }
    }
}
