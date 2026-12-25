using Core.Models.Database;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>A deleted input. A step that still types it is the validator's to name.</summary>
    public sealed class DeleteFlowInputHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task Only_that_input_is_gone()
        {
            FlowInput player = new FlowInput { Name = "player" };
            int flowId = _app.Database.SaveFlow(new Flow { Name = "Log in", FlowInputs = [player, new FlowInput { Name = "password" }] });

            await _app.DoAsync("FlowInput.delete", player.Id);

            (await _app.CallAsync<FlowDto>("Flow.get", flowId)).FlowInputs.Select(x => x.Name).ShouldBe(["password"]);
        }

        [Fact]
        public async Task An_input_that_is_gone_is_refused()
        {
            (await _app.RefusedAsync("FlowInput.delete", 7)).ShouldBe("Entity doesnt exist in the Database!");
        }
    }
}
