using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using Tests.Shared;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>A template changed on its own, for every step that uses it.</summary>
    public sealed class UpdateFlowTemplateHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        // Its name is its file's name in the repository.
        [Fact]
        public async Task Every_field_but_its_name_is_saved_and_answered()
        {
            FlowTemplateDto form = await SavedTemplateAsync();
            string name = form.Name;
            FormFields.ChangeAll(form);
            form.TemplateImage = _app.Png(TestPicture.Noise(20, 20, seed: 2));

            FlowTemplateDto answer = await _app.CallAsync<FlowTemplateDto>("FlowTemplate.update", form);

            FlowTemplateDto saved = (await _app.CallAsync<List<FlowTemplateDto>>("FlowTemplate.getByFlow", form.FlowId)).ShouldHaveSingleItem();
            (answer.Name, saved.Name).ShouldBe((name, name));
            FormFields.Of(saved, "Name", "FlowStepsCount").ShouldBe(FormFields.Of(form, "Name", "FlowStepsCount"));
            FormFields.Of(answer, "Name", "FlowStepsCount").ShouldBe(FormFields.Of(form, "Name", "FlowStepsCount"));
            saved.TemplateImage.ShouldBe(form.TemplateImage);
        }

        [Theory]
        [InlineData(null)]
        [InlineData(new byte[0])]
        public async Task A_form_without_the_picture_keeps_the_saved_one(byte[]? sent)
        {
            FlowTemplateDto form = await SavedTemplateAsync();
            byte[]? picture = form.TemplateImage;
            form.TemplateImage = sent;

            (await _app.CallAsync<FlowTemplateDto>("FlowTemplate.update", form)).TemplateImage.ShouldBe(picture);
        }

        [Fact]
        public async Task A_template_that_is_gone_is_refused()
        {
            (await _app.RefusedAsync("FlowTemplate.update", new FlowTemplateDto { Id = 7 })).ShouldBe("Entity doesnt exist in the Database!");
        }

        private async Task<FlowTemplateDto> SavedTemplateAsync()
        {
            Flow flow = new Flow { Name = "Claim rewards" };
            FlowTemplate template = new FlowTemplate { Flow = flow, Name = "template-aaaaa.png", TemplateImage = _app.Png(TestPicture.Noise(20, 20)) };
            FlowStep search = new FlowStep { FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, Name = "Find", FlowStepTemplates = [new FlowStepTemplate { FlowTemplate = template }] };
            int flowId = _app.Database.SaveFlow(flow, search);

            return (await _app.CallAsync<List<FlowTemplateDto>>("FlowTemplate.getByFlow", flowId)).Single();
        }
    }
}
