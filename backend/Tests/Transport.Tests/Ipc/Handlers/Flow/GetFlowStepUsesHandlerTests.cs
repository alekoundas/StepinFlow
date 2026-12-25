using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>What the editor's tabs read to say which steps use an area, a location, an input or a template.</summary>
    public sealed class GetFlowStepUsesHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task A_step_says_which_area_locations_inputs_and_templates_it_uses()
        {
            FlowArea area = new FlowArea { Name = "Billing portal", Type = FlowAreaTypeEnum.MONITOR };
            FlowPoint start = new FlowPoint { Name = "Start" };
            FlowPoint end = new FlowPoint { Name = "End" };
            Flow flow = new Flow { Name = "Invoices", FlowAreas = [area], FlowPoints = [start, end] };
            FlowStep search = new FlowStep
            {
                FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE,
                Name = "Email field",
                FlowArea = area,
                FlowStepTemplates = [new FlowStepTemplate { FlowTemplate = new FlowTemplate { Flow = flow, Name = "template-e4m2q.png" } }],
            };
            FlowStep found = new FlowStep { FlowStepType = FlowStepTypeEnum.SUCCESS, Name = "Success", ParentFlowStep = search };
            FlowStep type = new FlowStep { FlowStepType = FlowStepTypeEnum.KEYBOARD_INPUT, Name = "Type", KeyboardInputText = "{{email}} and {{EMAIL}}", ParentFlowStep = found };
            FlowStep drag = new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_DRAG, Name = "Drag", FlowPoint = start, FlowPointEnd = end };
            int id = _app.Database.SaveFlow(flow, search, found, type, drag);

            List<FlowStepUseDto> uses = await _app.CallAsync<List<FlowStepUseDto>>("Flow.getStepUses", id);

            uses.Select(x => (x.FlowStepId, x.Name, x.FlowStepType)).ShouldBe([
                (search.Id, "Email field", FlowStepTypeEnum.SEARCH_IMAGE),
                (type.Id, "Type", FlowStepTypeEnum.KEYBOARD_INPUT),
                (drag.Id, "Drag", FlowStepTypeEnum.CURSOR_DRAG),
            ], ignoreOrder: true);
            uses.Select(x => x.FlowStepId).ShouldBeInOrder();
            uses.Single(x => x.FlowStepId == search.Id).FlowAreaId.ShouldBe(area.Id);
            uses.Single(x => x.FlowStepId == search.Id).TemplateNames.ShouldBe(["template-e4m2q.png"]);
            uses.Single(x => x.FlowStepId == type.Id).VariableNames.ShouldBe(["email"]);
            uses.Single(x => x.FlowStepId == type.Id).TemplateNames.ShouldBeEmpty();
            uses.Single(x => x.FlowStepId == drag.Id).FlowPointId.ShouldBe(start.Id);
            uses.Single(x => x.FlowStepId == drag.Id).FlowPointEndId.ShouldBe(end.Id);
        }
    }
}
