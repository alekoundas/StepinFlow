using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>
    /// The header's search.
    /// Test:
    /// 1) A word finds flows by name or description, and steps by name, with the flow they are in
    /// 2) Every word has to be there, in any order and either case, up to four of them
    /// 3) A flow hidden by the branch is not found, and neither are its steps
    /// 4) A %, _ or \ typed is looked for as itself
    /// 5) Nothing typed finds nothing
    /// 6) No more than eight flows and twelve steps come back
    /// </summary>
    public sealed class SearchFlowsHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        private Task<List<FlowSearchHitDto>> SearchAsync(string text)
        {
            return _app.CallAsync<List<FlowSearchHitDto>>("Flow.search", text);
        }

        // Under each step a Success row of the same name, which the search is not to find.
        private int Save(Flow flow, params string[] stepNames)
        {
            List<FlowStep> steps = new List<FlowStep>();
            foreach (string stepName in stepNames)
            {
                FlowStep step = new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, Name = stepName };
                steps.Add(step);
                steps.Add(new FlowStep { FlowStepType = FlowStepTypeEnum.SUCCESS, Name = stepName, ParentFlowStep = step });
            }

            return _app.Database.SaveFlow(flow, steps.ToArray());
        }

        [Fact]
        public async Task A_word_finds_flows_and_the_steps_named_with_it()
        {
            int invoices = Save(new Flow { Name = "Download invoices", Description = "Saves last month's invoices." }, "Find invoice row", "Wait 2s");
            Save(new Flow { Name = "Weekly stock export", Description = "Exports the invoice report too.", IsSubFlow = true, IsQaTest = true }, "Open stock");
            Save(new Flow { Name = "Login", Description = "Signs in." }, "Type password");

            List<FlowSearchHitDto> hits = await SearchAsync("invoice");

            hits.Where(x => x.FlowStepId == null).Select(x => (x.FlowName, x.IsSubFlow, x.IsQaTest)).ShouldBe([("Download invoices", false, false), ("Weekly stock export", true, true)]);

            FlowSearchHitDto step = hits.Single(x => x.FlowStepId != null);
            (step.FlowStepName, step.FlowId, step.FlowName, step.FlowStepType).ShouldBe(("Find invoice row", invoices, "Download invoices", FlowStepTypeEnum.WAIT));
        }

        [Fact]
        public async Task Every_word_has_to_be_there_in_any_order_and_case()
        {
            Save(new Flow { Name = "Download invoices" });
            Save(new Flow { Name = "Download reports" });

            List<FlowSearchHitDto> hits = await SearchAsync("INVOICES download");

            hits.Select(x => x.FlowName).ShouldBe(["Download invoices"]);
        }

        [Fact]
        public async Task A_fifth_word_is_not_looked_at_and_one_typed_twice_counts_once()
        {
            Save(new Flow { Name = "Download the new invoices" });

            (await SearchAsync("download Download the new invoices tomorrow")).Select(x => x.FlowName).ShouldBe(["Download the new invoices"]);
        }

        [Fact]
        public async Task A_hidden_flow_and_its_steps_are_not_found()
        {
            Save(new Flow { Name = "Checkout smoke", IsHidden = true }, "Find checkout");

            (await SearchAsync("checkout")).ShouldBeEmpty();
        }

        [Theory]
        [InlineData("10%", "Discount 10%", "Discount 100")]
        [InlineData("a_b", "Open a_b", "Open axb")]
        [InlineData(@"in\out", @"Move in\out", "Move in out")]
        public async Task What_sql_reads_as_a_wildcard_is_looked_for_as_itself(string typed, string found, string notFound)
        {
            Save(new Flow { Name = "Steps" }, found, notFound);

            (await SearchAsync(typed)).Select(x => x.FlowStepName).ShouldBe([found]);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public async Task Nothing_typed_finds_nothing(string text)
        {
            Save(new Flow { Name = "Login" }, "Type password");

            (await SearchAsync(text)).ShouldBeEmpty();
        }

        [Fact]
        public async Task The_first_eight_flows_and_twelve_steps_by_name_come_back()
        {
            for (int i = 0; i < 10; i++)
                Save(new Flow { Name = $"Invoice {i}" }, $"Invoice step {i}a", $"Invoice step {i}b");

            List<FlowSearchHitDto> hits = await SearchAsync("invoice");

            hits.Where(x => x.FlowStepId == null).Select(x => x.FlowName).ShouldBe(Enumerable.Range(0, 8).Select(x => $"Invoice {x}"));
            hits.Where(x => x.FlowStepId != null).Select(x => x.FlowStepName).ShouldBe(Enumerable.Range(0, 6).SelectMany(x => new[] { $"Invoice step {x}a", $"Invoice step {x}b" }));
        }
    }
}
