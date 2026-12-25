using Core.Models.Database;
using Core.Models.Dtos;
using DataAccess;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The flow's form: its name and description, and nothing else of it.</summary>
    public sealed class UpdateFlowHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task The_name_and_description_are_saved_and_answered()
        {
            int id = _app.Database.SaveFlow(new Flow { Name = "Claim rewards", FlowInputs = [new FlowInput { Name = "player" }] });
            FlowDto form = await _app.CallAsync<FlowDto>("Flow.get", id);
            form.Name = "Claim all rewards";
            form.Description = "Every morning.";

            FlowDto answer = await _app.CallAsync<FlowDto>("Flow.update", form);

            (answer.Id, answer.Name, answer.Description).ShouldBe((id, "Claim all rewards", "Every morning."));
            FlowDto saved = await _app.CallAsync<FlowDto>("Flow.get", id);
            (saved.Name, saved.Description).ShouldBe(("Claim all rewards", "Every morning."));
            saved.FlowInputs.ShouldHaveSingleItem();
        }

        // A sub-flow stays one, since its callers point at it.
        [Fact]
        public async Task What_kind_of_flow_it_is_does_not_change()
        {
            int id = _app.Database.SaveFlow(new Flow { Name = "Log in", IsSubFlow = true, IsQaTest = true });

            await _app.CallAsync<FlowDto>("Flow.update", new FlowDto { Id = id, Name = "Log in", IsSubFlow = false, IsQaTest = false });

            Flow saved = Saved(id);
            (saved.IsSubFlow, saved.IsQaTest).ShouldBe((true, true));
        }

        [Fact]
        public async Task Its_own_name_in_another_case_is_free()
        {
            int id = _app.Database.SaveFlow(new Flow { Name = "log in" });

            await _app.CallAsync<FlowDto>("Flow.update", new FlowDto { Id = id, Name = "Log in" });

            Saved(id).Name.ShouldBe("Log in");
        }

        [Theory]
        [InlineData("open THE map", "Another flow is already called \"Open the map\".")]
        [InlineData("a?", "The name becomes a file name, so it can't contain")]
        public async Task A_name_it_cannot_have_is_refused(string name, string why)
        {
            _app.Database.SaveFlow(new Flow { Name = "Open the map" });
            int id = _app.Database.SaveFlow(new Flow { Name = "Log in" });

            (await _app.RefusedAsync("Flow.update", new FlowDto { Id = id, Name = name })).ShouldStartWith(why);
            Saved(id).Name.ShouldBe("Log in");
        }

        [Fact]
        public async Task A_flow_that_is_gone_is_refused()
        {
            (await _app.RefusedAsync("Flow.update", new FlowDto { Id = 7, Name = "Log in" })).ShouldBe("Flow not found");
        }

        private Flow Saved(int id)
        {
            using AppDbContext db = _app.Database.CreateDbContext();

            return db.Flows.Single(x => x.Id == id);
        }
    }
}
