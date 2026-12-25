using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using Tests.Shared;
using Transport.Ipc.Handlers;
using static Tests.Shared.TestToken;

namespace Transport.Tests.Flows
{
    /// <summary>
    /// What the editor's tabs read to say which steps use an area, a location, an input or a
    /// template.
    /// </summary>
    public sealed class GetFlowStepUsesHandlerTests : IDisposable
    {
        private readonly TestDatabase _database = new TestDatabase();

        public void Dispose()
        {
            _database.Dispose();
        }

        [Fact]
        public async Task A_step_says_which_area_inputs_and_templates_it_uses()
        {
            FlowArea area = new FlowArea { Name = "Billing portal", Type = FlowAreaTypeEnum.MONITOR };
            Flow flow = new Flow { Name = "Invoices", FlowAreas = [area] };
            FlowStep search = new FlowStep
            {
                FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE,
                Name = "Email field",
                FlowArea = area,
                FlowStepTemplates = [new FlowStepTemplate { FlowTemplate = new FlowTemplate { Flow = flow, Name = "template-e4m2q.png" } }],
            };
            FlowStep type = new FlowStep { FlowStepType = FlowStepTypeEnum.KEYBOARD_INPUT, Name = "Type", KeyboardInputText = "{{email}} and {{EMAIL}}" };
            int flowId = _database.SaveFlow(flow, search, type);

            ResultDto<List<FlowStepUseDto>> result = await new GetFlowStepUsesHandler(_database).HandleAsync(flowId, Ct);
            List<FlowStepUseDto> uses = result.Data!;

            FlowStepUseDto searchUse = uses.Single(x => x.FlowStepId == search.Id);
            searchUse.FlowAreaId.ShouldBe(area.Id);
            searchUse.TemplateNames.ShouldBe(["template-e4m2q.png"]);

            FlowStepUseDto typeUse = uses.Single(x => x.FlowStepId == type.Id);
            typeUse.VariableNames.ShouldBe(["email"]);
            typeUse.TemplateNames.ShouldBeEmpty();
        }
    }
}
