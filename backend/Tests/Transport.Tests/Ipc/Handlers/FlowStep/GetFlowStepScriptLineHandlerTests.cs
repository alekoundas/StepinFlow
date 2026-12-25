using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using Core.Models.Dtos.FlowScript;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The line a step on its form will print as. Each type's line is the printer's to test.</summary>
    public sealed class GetFlowStepScriptLineHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task It_names_what_the_form_has_only_as_ids()
        {
            FlowArea area = new FlowArea { Name = "Map" };
            _app.Database.SaveFlow(new Flow { Name = "Pan", FlowAreas = [area] });
            FlowStepDto form = new FlowStepDto
            {
                FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE,
                Name = "Find",
                CodeComment = "The chest.",
                FlowAreaId = area.Id,
                TimeoutMilliseconds = 5000,
                SearchMode = SearchModeEnum.WAIT_UNTIL_FOUND,
                FlowStepTemplates =
                [
                    new FlowStepTemplateDto { Accuracy = 0.9f, FlowTemplate = new FlowTemplateDto { Name = "template-aaaaa.png" } },
                    new FlowStepTemplateDto { FlowTemplateId = 7 },
                ],
            };

            FlowStepScriptLineDto line = await _app.CallAsync<FlowStepScriptLineDto>("FlowStep.getScriptLine", form);

            line.Script.Split('\n')[0].TrimEnd().ShouldBe("# The chest.");
            line.Script.ShouldContain("template-aaaaa.png");
            (line.Name, line.AreaName, line.PointName).ShouldBe(("Find", "Map", null));
        }

        // Every type's form asks for its line as soon as it opens.
        [Theory]
        [MemberData(nameof(Types))]
        public async Task A_form_with_nothing_filled_in_has_a_line_too(FlowStepTypeEnum type)
        {
            FlowStepScriptLineDto line = await _app.CallAsync<FlowStepScriptLineDto>("FlowStep.getScriptLine", new FlowStepDto { FlowStepType = type });

            line.Script.ShouldNotBeNullOrWhiteSpace();
        }

        public static TheoryData<FlowStepTypeEnum> Types()
        {
            return new TheoryData<FlowStepTypeEnum>(Enum.GetValues<FlowStepTypeEnum>());
        }

        // Sent by no form of StepinFlow's own, and still an answer with a reason.
        [Fact]
        public async Task A_step_of_a_type_no_line_is_written_for_is_refused()
        {
            (await _app.RefusedAsync("FlowStep.getScriptLine", new FlowStepDto { FlowStepType = (FlowStepTypeEnum)99 })).ShouldBe("No writer writes a 99 step.");
        }
    }
}
