using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using Tests.Shared;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>A step saved from its form.</summary>
    public sealed class UpdateFlowStepHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        // Disabled is the tree's to say, not the form's.
        [Fact]
        public async Task Every_field_of_the_form_is_saved_and_answered()
        {
            FlowStep search = new FlowStep { FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, Name = "Find" };
            _app.Database.SaveFlow(new Flow { Name = "Log in" }, search);
            FlowStepDto form = await _app.CallAsync<FlowStepDto>("FlowStep.get", search.Id);
            FormFields.ChangeAll(form);
            form.FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE;

            FlowStepDto answer = await _app.CallAsync<FlowStepDto>("FlowStep.update", form);

            FlowStepDto saved = await _app.CallAsync<FlowStepDto>("FlowStep.get", search.Id);
            form.IsDisabled = false;
            FormFields.Of(answer).ShouldBe(FormFields.Of(form));
            FormFields.Of(saved).ShouldBe(FormFields.Of(form));
        }

        // The list of templates sends them back without their pictures.
        [Fact]
        public async Task A_template_sent_without_its_picture_keeps_it()
        {
            byte[] picture = _app.Png(TestPicture.Noise(40, 20));
            FlowStepDto form = await SearchWithAsync(picture);
            FlowTemplateDto template = form.FlowStepTemplates.Single().FlowTemplate!;
            template.TemplateImage = null;
            template.ClickOffsetX = 7;

            await _app.CallAsync<FlowStepDto>("FlowStep.update", form);

            FlowStepDto saved = await _app.CallAsync<FlowStepDto>("FlowStep.get", form.Id);
            FlowTemplateDto kept = saved.FlowStepTemplates.ShouldHaveSingleItem().FlowTemplate!;
            kept.TemplateImage.ShouldBe(picture);
            (kept.Id, kept.Name, kept.ClickOffsetX).ShouldBe((template.Id, template.Name, 7));
        }

        [Fact]
        public async Task A_template_taken_off_its_only_step_is_gone_from_the_flow()
        {
            FlowStepDto form = await SearchWithAsync(_app.Png(TestPicture.Noise(40, 20)));
            form.FlowStepTemplates = [];

            await _app.CallAsync<FlowStepDto>("FlowStep.update", form);

            (await _app.CallAsync<List<FlowTemplateDto>>("FlowTemplate.getByFlow", form.RootId)).ShouldBeEmpty();
        }

        [Fact]
        public async Task A_name_typed_that_is_taken_is_refused_and_nothing_is_saved()
        {
            FlowStep search = new FlowStep { FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, Name = "Find" };
            _app.Database.SaveFlow(new Flow { Name = "Log in", FlowInputs = [new FlowInput { Name = "player" }] }, search);
            FlowStepDto form = await _app.CallAsync<FlowStepDto>("FlowStep.get", search.Id);
            form.Name = " Player ";
            form.CodeComment = "Changed.";

            (await _app.RefusedAsync("FlowStep.update", form)).ShouldStartWith("\"Player\" is already used in this flow.");

            FlowStepDto saved = await _app.CallAsync<FlowStepDto>("FlowStep.get", search.Id);
            (saved.Name, saved.CodeComment).ShouldBe(("Find", string.Empty));
        }

        [Fact]
        public async Task A_step_that_is_gone_is_refused()
        {
            (await _app.RefusedAsync("FlowStep.update", new FlowStepDto { Id = 7, Name = "Find" })).ShouldBe("Entity doesnt exist in the Database!");
        }

        private async Task<FlowStepDto> SearchWithAsync(byte[] picture)
        {
            int flowId = _app.Database.SaveFlow(new Flow { Name = "Log in" });
            FlowStepDto form = new FlowStepDto
            {
                FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE,
                Name = "Find",
                RootId = flowId,
                FlowId = flowId,
                FlowStepTemplates = [new FlowStepTemplateDto { FlowTemplate = new FlowTemplateDto { TemplateImage = picture } }],
            };
            int id = await _app.CallAsync<int>("FlowStep.create", form);

            return await _app.CallAsync<FlowStepDto>("FlowStep.get", id);
        }
    }
}
