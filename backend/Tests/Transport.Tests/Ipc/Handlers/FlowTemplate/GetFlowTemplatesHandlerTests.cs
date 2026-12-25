using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The Templates tab: a flow's pictures.</summary>
    public sealed class GetFlowTemplatesHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task Every_template_of_the_flow_comes_by_name_with_its_picture_and_how_many_steps_use_it()
        {
            Flow flow = new Flow { Name = "Claim rewards" };
            FlowTemplate chest = new FlowTemplate
            {
                Flow = flow,
                Name = "template-bbbbb.png",
                TemplateImage = [1, 2, 3],
                ClickOffsetX = 1,
                ClickOffsetY = 2,
                AuthoredFlowAreaWidth = 3,
                AuthoredFlowAreaHeight = 4,
                AuthoredDpi = 5,
            };
            FlowTemplate map = new FlowTemplate { Flow = flow, Name = "template-aaaaa.png" };
            int flowId = _app.Database.SaveFlow(flow, Search("Find", chest, map), Search("Find again", chest));
            Flow other = new Flow { Name = "Another" };
            _app.Database.SaveFlow(other, Search("Elsewhere", new FlowTemplate { Flow = other, Name = "template-ccccc.png" }));

            List<FlowTemplateDto> templates = await _app.CallAsync<List<FlowTemplateDto>>("FlowTemplate.getByFlow", flowId);

            templates.Select(x => (x.Name, x.FlowStepsCount)).ShouldBe([("template-aaaaa.png", 1), ("template-bbbbb.png", 2)]);
            FlowTemplateDto last = templates.Last();
            (last.Id, last.FlowId, last.ClickOffsetX, last.ClickOffsetY).ShouldBe((chest.Id, flowId, 1, 2));
            (last.AuthoredFlowAreaWidth, last.AuthoredFlowAreaHeight, last.AuthoredDpi).ShouldBe((3, 4, 5));
            last.TemplateImage.ShouldBe([1, 2, 3]);
        }

        private static FlowStep Search(string name, params FlowTemplate[] templates)
        {
            return new FlowStep
            {
                FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE,
                Name = name,
                FlowStepTemplates = templates.Select(x => new FlowStepTemplate { FlowTemplate = x }).ToList(),
            };
        }
    }
}
