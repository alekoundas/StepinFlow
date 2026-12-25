using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>One step for its form. Its fields are covered by the save that fills them all.</summary>
    public sealed class GetFlowStepHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task Its_templates_come_in_their_order_and_say_how_many_steps_share_each()
        {
            Flow flow = new Flow { Name = "Log in" };
            FlowTemplate shared = new FlowTemplate { Flow = flow, Name = "template-aaaaa.png" };
            FlowTemplate own = new FlowTemplate { Flow = flow, Name = "template-bbbbb.png" };
            FlowStep search = new FlowStep
            {
                FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE,
                Name = "Find",
                FlowStepTemplates = [new FlowStepTemplate { FlowTemplate = own, OrderNumber = 1 }, new FlowStepTemplate { FlowTemplate = shared, OrderNumber = 0 }],
            };
            FlowStep again = new FlowStep { FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, Name = "Find again", FlowStepTemplates = [new FlowStepTemplate { FlowTemplate = shared }] };
            _app.Database.SaveFlow(flow, search, again);

            FlowStepDto step = await _app.CallAsync<FlowStepDto>("FlowStep.get", search.Id);

            step.FlowStepTemplates.Select(x => (x.FlowTemplate!.Name, x.FlowTemplate.FlowStepsCount)).ShouldBe([("template-aaaaa.png", 2), ("template-bbbbb.png", 1)]);
        }

        [Fact]
        public async Task A_step_that_is_not_there_is_refused()
        {
            (await _app.RefusedAsync("FlowStep.get", 7)).ShouldBe("Entity doesnt exist in the Database!");
        }
    }
}
