using Core.Models.Database;
using Core.Models.Dtos;
using DataAccess;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>A new input, from its form.</summary>
    public sealed class CreateFlowInputHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();
        private readonly int _flowId;

        public CreateFlowInputHandlerTests()
        {
            _flowId = _app.Database.SaveFlow(new Flow { Name = "Log in", FlowInputs = [new FlowInput { Name = "player", OrderNumber = 4 }] });
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task An_input_goes_after_the_flows_others_under_a_name_of_its_own()
        {
            int id = await _app.CallAsync<int>("FlowInput.create", new FlowInputDto { FlowId = _flowId, Name = "Player", DefaultValue = "Ann", NewSecretValue = "left from before" });

            FlowInput saved = Saved(id);
            (saved.Name, saved.DefaultValue, saved.IsSecret, saved.SecretValue, saved.OrderNumber).ShouldBe(("Player 2", "Ann", false, string.Empty, 5));
        }

        [Fact]
        public async Task A_secret_is_saved_and_only_said_to_be()
        {
            int id = await _app.CallAsync<int>("FlowInput.create", new FlowInputDto { FlowId = _flowId, Name = "password", IsSecret = true, NewSecretValue = "hunter2", DefaultValue = "left from before" });

            FlowInput saved = Saved(id);
            (saved.SecretValue, saved.DefaultValue).ShouldBe(("hunter2", string.Empty));
            FlowInputDto shown = (await _app.CallAsync<FlowDto>("Flow.get", _flowId)).FlowInputs.Single(x => x.Id == id);
            (shown.HasSecretValue, shown.NewSecretValue, shown.DefaultValue).ShouldBe((true, string.Empty, string.Empty));
        }

        [Theory]
        [InlineData("")]
        [InlineData("  ")]
        public async Task An_input_without_a_name_is_refused(string name)
        {
            (await _app.RefusedAsync("FlowInput.create", new FlowInputDto { FlowId = _flowId, Name = name })).ShouldBe("An input needs a name: the steps type it as {{name}}.");
        }

        private FlowInput Saved(int id)
        {
            using AppDbContext db = _app.Database.CreateDbContext();

            return db.FlowInputs.Single(x => x.Id == id);
        }
    }
}
