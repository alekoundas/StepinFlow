using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The Check page dropping a check a model added.</summary>
    public sealed class DropProposedCheckHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();
        private readonly int _flowId;

        public DropProposedCheckHandlerTests()
        {
            FlowArea window = new FlowArea { Name = "Shop", Type = FlowAreaTypeEnum.APPLICATION, ProcessName = "shop.exe", IsMain = true };
            FlowStep paid = new FlowStep { FlowStepType = FlowStepTypeEnum.SEARCH_TEXT, Name = "Paid", FlowArea = window, ConditionType = ConditionTypeEnum.CONTAINS, ConditionText = "Thank you" };
            FlowStep shipped = new FlowStep { FlowStepType = FlowStepTypeEnum.SEARCH_TEXT, Name = "Shipped", FlowArea = window, ConditionType = ConditionTypeEnum.CONTAINS, ConditionText = "On its way" };
            _flowId = _app.Database.SaveFlow(new Flow { Name = "Buy", FlowAreas = [window] }, paid, shipped);
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task The_flow_is_saved_without_it_and_the_others_can_still_be_dropped()
        {
            ProposedCheckDropDto drop = new ProposedCheckDropDto { FlowId = _flowId, Name = "Paid", Undecided = ["Paid", "Shipped"] };

            FlowGenerationResultDto saved = await _app.CallAsync<FlowGenerationResultDto>("Recording.dropProposedCheck", drop);

            saved.Import.IsSuccess.ShouldBeTrue();
            saved.ProposedChecks.Select(x => x.Name).ShouldBe(["Shipped"]);
            string script = await _app.CallAsync<string>("FlowScript.render", _flowId);
            script.ShouldBe(saved.Script);
            script.ShouldNotContain("Paid");
        }

        [Theory]
        [InlineData(" ", "Say which check to drop.")]
        [InlineData("Refunded", "The flow no longer has a check called \"Refunded\".")]
        public async Task A_check_that_is_not_there_is_refused(string name, string refusal)
        {
            (await _app.RefusedAsync("Recording.dropProposedCheck", new ProposedCheckDropDto { FlowId = _flowId, Name = name })).ShouldBe(refusal);
        }
    }
}
