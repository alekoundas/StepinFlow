using Core.Models.Database;
using Core.Models.Dtos;
using DataAccess;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>An input saved from its form, whose saved secret the form never has.</summary>
    public sealed class UpdateFlowInputHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();
        private readonly FlowInput _password = new FlowInput { Name = "password", IsSecret = true, SecretValue = "hunter2", OrderNumber = 3 };
        private readonly int _flowId;

        public UpdateFlowInputHandlerTests()
        {
            _flowId = _app.Database.SaveFlow(new Flow { Name = "Log in", FlowInputs = [new FlowInput { Name = "player" }, _password] });
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Theory]
        [InlineData("", "hunter2")]
        [InlineData("changed", "changed")]
        public async Task A_secret_left_empty_stays_and_one_typed_takes_its_place(string typed, string saved)
        {
            FlowInputDto form = await FormAsync();
            form.Name = "secret word";
            form.NewSecretValue = typed;

            FlowInputDto answer = await _app.CallAsync<FlowInputDto>("FlowInput.update", form);

            (answer.Name, answer.HasSecretValue, answer.NewSecretValue, answer.OrderNumber).ShouldBe(("secret word", true, string.Empty, 3));
            Saved().SecretValue.ShouldBe(saved);
        }

        [Fact]
        public async Task A_secret_made_plain_forgets_its_value()
        {
            FlowInputDto form = await FormAsync();
            form.IsSecret = false;
            form.DefaultValue = "1234";

            FlowInputDto answer = await _app.CallAsync<FlowInputDto>("FlowInput.update", form);

            (answer.IsSecret, answer.HasSecretValue, answer.DefaultValue).ShouldBe((false, false, "1234"));
            Saved().SecretValue.ShouldBeEmpty();
        }

        [Fact]
        public async Task A_name_that_is_taken_gets_a_number()
        {
            FlowInputDto form = await FormAsync();
            form.Name = "player";

            (await _app.CallAsync<FlowInputDto>("FlowInput.update", form)).Name.ShouldBe("player 2");
        }

        [Fact]
        public async Task An_input_without_a_name_and_one_that_is_gone_are_refused()
        {
            FlowInputDto form = await FormAsync();
            form.Name = " ";

            (await _app.RefusedAsync("FlowInput.update", form)).ShouldBe("An input needs a name: the steps type it as {{name}}.");
            (await _app.RefusedAsync("FlowInput.update", new FlowInputDto { Id = 99, Name = "player" })).ShouldBe("Entity doesnt exist in the Database!");
            Saved().Name.ShouldBe("password");
        }

        private async Task<FlowInputDto> FormAsync()
        {
            return (await _app.CallAsync<FlowDto>("Flow.get", _flowId)).FlowInputs.Single(x => x.Id == _password.Id);
        }

        private FlowInput Saved()
        {
            using AppDbContext db = _app.Database.CreateDbContext();

            return db.FlowInputs.Single(x => x.Id == _password.Id);
        }
    }
}
