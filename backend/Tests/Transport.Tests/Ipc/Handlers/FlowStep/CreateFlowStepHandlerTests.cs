using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using DataAccess;
using Tests.Shared;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>A new step, from its form. How it is named and placed is the data service's to test.</summary>
    public sealed class CreateFlowStepHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task Every_field_of_the_form_is_saved()
        {
            FlowArea area = new FlowArea { Name = "Map" };
            FlowPoint start = new FlowPoint { Name = "Start" };
            FlowPoint end = new FlowPoint { Name = "End" };
            FlowStep loop = new FlowStep { FlowStepType = FlowStepTypeEnum.LOOP, Name = "Loop" };
            FlowStep search = new FlowStep { FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, Name = "Find" };
            int flowId = _app.Database.SaveFlow(new Flow { Name = "Pan", FlowAreas = [area], FlowPoints = [start, end] }, loop, search);
            DiscordBot bot = new DiscordBot { Name = "Phone" };
            using (AppDbContext db = _app.Database.CreateDbContext())
            {
                db.DiscordBots.Add(bot);
                db.SaveChanges();
            }

            FlowStepDto form = new FlowStepDto();
            FormFields.ChangeAll(form);
            form.FlowStepType = FlowStepTypeEnum.SEARCH_TEXT;
            form.RootId = flowId;
            form.ParentFlowStepId = loop.Id;
            form.FlowAreaId = area.Id;
            form.FlowPointId = start.Id;
            form.FlowPointEndId = end.Id;
            form.FlowStepReferenceId = search.Id;
            form.FlowStepReferenceEndId = loop.Id;
            form.SubFlowId = flowId;
            form.DiscordBotId = bot.Id;

            int id = await _app.CallAsync<int>("FlowStep.create", form);

            FlowStepDto saved = await _app.CallAsync<FlowStepDto>("FlowStep.get", id);
            FormFields.Of(saved).ShouldBe(FormFields.Of(form));
        }

        [Fact]
        public async Task A_check_comes_with_its_two_branches()
        {
            int flowId = _app.Database.SaveFlow(new Flow { Name = "Log in" });

            int id = await _app.CallAsync<int>("FlowStep.create", new FlowStepDto { FlowStepType = FlowStepTypeEnum.SEARCH_TEXT, Name = "Find", RootId = flowId, FlowId = flowId });

            List<TreeNodeDto> children = await _app.CallAsync<List<TreeNodeDto>>("FlowStep.getTreeNodes", new TreeNodeRequestDto { Id = id });
            children.Select(x => (x.flowStepType, x.Name)).ShouldBe([(FlowStepTypeEnum.SUCCESS, "Success"), (FlowStepTypeEnum.FAILURE, "Failure")]);
        }

        [Fact]
        public async Task Its_pictures_become_the_flows_templates_in_the_order_given()
        {
            int flowId = _app.Database.SaveFlow(new Flow { Name = "Log in" });
            FlowTemplateDto first = new FlowTemplateDto();
            FormFields.ChangeAll(first);
            first.TemplateImage = _app.Png(TestPicture.Noise(40, 20));
            FlowStepDto form = new FlowStepDto
            {
                FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE,
                Name = "Find",
                RootId = flowId,
                FlowId = flowId,
                FlowStepTemplates =
                [
                    new FlowStepTemplateDto { Accuracy = 0.7f, FlowTemplate = first },
                    new FlowStepTemplateDto { Accuracy = 0.95f, FlowTemplate = new FlowTemplateDto { TemplateImage = _app.Png(TestPicture.Noise(30, 30)) } },
                ],
            };

            int id = await _app.CallAsync<int>("FlowStep.create", form);

            FlowStepDto saved = await _app.CallAsync<FlowStepDto>("FlowStep.get", id);
            saved.FlowStepTemplates.Select(x => (x.OrderNumber, x.Accuracy, x.FlowStepId)).ShouldBe([(0, 0.7f, id), (1, 0.95f, id)]);
            FlowTemplateDto template = saved.FlowStepTemplates.First().FlowTemplate!;
            template.TemplateImage.ShouldBe(first.TemplateImage);
            template.Name.ShouldMatch("^template-[0-9a-z]{5}\\.png$");
            FormFields.Of(template, "Name", "FlowId", "FlowStepsCount").ShouldBe(FormFields.Of(first, "Name", "FlowId", "FlowStepsCount"));
        }
    }
}
