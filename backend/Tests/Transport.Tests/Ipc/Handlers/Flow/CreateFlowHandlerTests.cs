using Core.Models.Database;
using Core.Models.Dtos;
using DataAccess;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>A new flow, from its form.</summary>
    public sealed class CreateFlowHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Theory]
        [InlineData(false, false)]
        [InlineData(true, false)]
        [InlineData(false, true)]
        public async Task A_flow_is_saved_as_its_form_has_it(bool isSubFlow, bool isQaTest)
        {
            FlowDto form = new FlowDto { Name = "Claim rewards", Description = "Every morning.", IsSubFlow = isSubFlow, IsQaTest = isQaTest };

            int id = await _app.CallAsync<int>("Flow.create", form);

            Flow flow = Saved(id);
            (flow.Name, flow.Description, flow.IsSubFlow, flow.IsQaTest, flow.IsHidden, flow.IsDeleted).ShouldBe(("Claim rewards", "Every morning.", isSubFlow, isQaTest, false, false));
            flow.CreatedOn.ShouldBeGreaterThan(DateTime.MinValue);
        }

        // Its identity in a script is given here once. One that comes from outside is another flow's.
        [Fact]
        public async Task A_new_flow_is_never_given_the_id_of_another()
        {
            Flow first = new Flow { Name = "Claim rewards" };
            _app.Database.SaveFlow(first);

            int id = await _app.CallAsync<int>("Flow.create", new FlowDto { Id = first.Id, PublicId = first.PublicId, Name = "Open the map" });

            id.ShouldNotBe(first.Id);
            Saved(id).PublicId.ShouldNotBe(first.PublicId);
            Saved(first.Id).Name.ShouldBe("Claim rewards");
        }

        [Theory]
        [InlineData("", "The name is empty.")]
        [InlineData("   ", "The name is empty.")]
        [InlineData("Claim: rewards", "The name becomes a file name, so it can't contain")]
        [InlineData(".rewards", "The name becomes a file name, so it can't start with a space or a dot.")]
        [InlineData("rewards ", "The name becomes a file name, so it can't end in a space or a dot.")]
        [InlineData("con", "is a device name on Windows, so it can't be a file name.")]
        public async Task A_name_no_file_can_have_is_refused(string name, string why)
        {
            string refusal = await _app.RefusedAsync("Flow.create", new FlowDto { Name = name });

            refusal.ShouldContain(why);
            NamesSaved().ShouldBeEmpty();
        }

        [Fact]
        public async Task A_name_another_flow_has_is_refused_in_any_case()
        {
            _app.Database.SaveFlow(new Flow { Name = "Claim rewards" });

            string refusal = await _app.RefusedAsync("Flow.create", new FlowDto { Name = "CLAIM rewards" });

            refusal.ShouldStartWith("Another flow is already called \"Claim rewards\".");
            NamesSaved().ShouldBe(["Claim rewards"]);
        }

        // It has no file on this branch.
        [Fact]
        public async Task The_name_of_a_flow_the_branch_hid_is_free()
        {
            _app.Database.SaveFlow(new Flow { Name = "Claim rewards", IsHidden = true });

            await _app.CallAsync<int>("Flow.create", new FlowDto { Name = "Claim rewards" });

            NamesSaved().ShouldBe(["Claim rewards", "Claim rewards"]);
        }

        private Flow Saved(int id)
        {
            using AppDbContext db = _app.Database.CreateDbContext();

            return db.Flows.Single(x => x.Id == id);
        }

        private List<string> NamesSaved()
        {
            using AppDbContext db = _app.Database.CreateDbContext();

            return db.Flows.Select(x => x.Name).ToList();
        }
    }
}
