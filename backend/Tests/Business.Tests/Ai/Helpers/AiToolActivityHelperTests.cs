using System.ComponentModel;
using System.Reflection;
using System.Text.Json;
using Business.Ai.Helpers;
using Business.Ai.Tools;

namespace Business.Tests.Ai.Helpers
{
    /// <summary>What the panel shows while the model looks things up: plain words, never a method name.</summary>
    public sealed class AiToolActivityHelperTests
    {
        private static readonly Dictionary<int, string> FLOW_NAMES = new Dictionary<int, string> { [17] = "Price - Crude Oil" };

        private static string Describe(string tool, params (string Name, object? Value)[] arguments)
        {
            return AiToolActivityHelper.Describe(tool, arguments.ToDictionary(x => x.Name, x => x.Value), FLOW_NAMES);
        }

        [Theory]
        [InlineData(nameof(DbQueryTools.GetFlow), "Read Price - Crude Oil")]
        [InlineData(nameof(DbQueryTools.GetFlowSteps), "Read the steps of Price - Crude Oil")]
        [InlineData(nameof(DbQueryTools.GetExecutions), "Listed the executions of Price - Crude Oil")]
        [InlineData(nameof(DbQueryTools.CountStepsByType), "Counted the steps of Price - Crude Oil")]
        [InlineData(nameof(DbQueryTools.GetFlowChecks), "Read what Price - Crude Oil checks")]
        [InlineData(nameof(DbQueryTools.CountExecutionOutcomes), "Counted how the executions of Price - Crude Oil ended")]
        public void A_flow_is_said_by_its_name(string tool, string said)
        {
            Describe(tool, ("flowId", 17)).ShouldBe(said);
        }

        // The model writes the arguments, so they come as JSON.
        [Fact]
        public void A_flow_written_by_the_model_is_said_by_its_name_too()
        {
            Describe(nameof(DbQueryTools.GetFlow), ("flowId", JsonSerializer.SerializeToElement(17))).ShouldBe("Read Price - Crude Oil");
            Describe(nameof(DbQueryTools.GetFlow), ("flowId", JsonSerializer.SerializeToElement("17"))).ShouldBe("Read Price - Crude Oil");
        }

        [Fact]
        public void A_flow_with_no_name_to_hand_is_said_by_its_id()
        {
            Describe(nameof(DbQueryTools.GetFlowSteps), ("flowId", 99)).ShouldBe("Read the steps of flow 99");
        }

        [Fact]
        public void Flow_zero_means_every_flow()
        {
            Describe(nameof(DbQueryTools.GetExecutions), ("flowId", 0)).ShouldBe("Listed your latest executions");
            Describe(nameof(DbQueryTools.CountExecutionOutcomes), ("flowId", 0)).ShouldBe("Counted how your executions ended");
        }

        [Fact]
        public void A_step_and_an_execution_are_said_by_their_ids()
        {
            Describe(nameof(DbQueryTools.GetFlowStepDetail), ("flowStepId", 12)).ShouldBe("Read how step 12 is set up");
            Describe(nameof(DbQueryTools.GetExecutionSteps), ("executionId", 102)).ShouldBe("Read the steps of execution 102");
        }

        [Fact]
        public void A_search_says_what_it_looked_for()
        {
            Describe(nameof(DbQueryTools.SearchSteps), ("text", "chrome")).ShouldBe("Searched your steps for \"chrome\"");
            Describe(nameof(DbQueryTools.SearchSteps), ("text", "")).ShouldBe("Searched your steps");
            Describe(nameof(DbQueryTools.SearchFlows), ("text", "oil")).ShouldBe("Searched your flows for \"oil\"");
            Describe(nameof(DbQueryTools.SearchFlows), ("text", "")).ShouldBe("Listed your flows");
        }

        [Fact]
        public void What_has_no_arguments_is_said_without_any()
        {
            AiToolActivityHelper.Describe(nameof(AiDocumentTools.SearchAiDocuments), null, FLOW_NAMES).ShouldBe("Searched the user guide");
            AiToolActivityHelper.Describe(nameof(DbQueryTools.GetSettings), null, FLOW_NAMES).ShouldBe("Read your settings");
            AiToolActivityHelper.Describe(nameof(DbQueryTools.GetDiscordBots), null, FLOW_NAMES).ShouldBe("Read your Discord bots");
            AiToolActivityHelper.Describe(nameof(DbQueryTools.SearchFlows), null, FLOW_NAMES).ShouldBe("Listed your flows");
            Describe(nameof(DbQueryTools.SearchFlows), ("text", null)).ShouldBe("Listed your flows");
        }

        [Fact]
        public void A_tool_it_does_not_know_still_reads_as_words()
        {
            Describe("SomethingNew").ShouldBe("Looked something up");
        }

        [Fact]
        public void Every_tool_the_model_can_call_has_its_own_words()
        {
            List<string> tools = new[] { typeof(DbQueryTools), typeof(AiDocumentTools) }
                .SelectMany(x => x.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                .Where(x => x.GetCustomAttribute<DescriptionAttribute>() != null)
                .Select(x => x.Name)
                .ToList();

            tools.Count.ShouldBe(13);
            tools.Select(x => Describe(x, ("flowId", 17), ("text", "x"), ("executionId", 1), ("flowStepId", 1))).ShouldAllBe(x => x != "Looked something up");
        }
    }
}
