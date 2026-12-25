using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using DataAccess;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>A deleted step, and what goes with it.</summary>
    public sealed class DeleteFlowStepHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task Everything_under_it_goes_too_and_a_step_that_read_it_reads_nothing()
        {
            Flow flow = new Flow { Name = "Log in" };
            FlowStep search = new FlowStep
            {
                FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE,
                Name = "Find",
                FlowStepTemplates = [new FlowStepTemplate { FlowTemplate = new FlowTemplate { Flow = flow, Name = "template-aaaaa.png" } }],
            };
            FlowStep success = new FlowStep { FlowStepType = FlowStepTypeEnum.SUCCESS, Name = "Success", ParentFlowStep = search };
            FlowStep move = new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_RELOCATE, Name = "Move", ParentFlowStep = success };
            FlowStep after = new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_DRAG, Name = "Drag", FlowStepReference = search, FlowStepReferenceEnd = search };
            int flowId = _app.Database.SaveFlow(flow, search, success, move, after);

            await _app.DoAsync("FlowStep.delete", search.Id);

            using AppDbContext db = _app.Database.CreateDbContext();
            FlowStep left = db.FlowSteps.ShouldHaveSingleItem();
            (left.Id, left.FlowStepReferenceId, left.FlowStepReferenceEndId).ShouldBe((after.Id, null, null));
            (await _app.CallAsync<List<FlowTemplateDto>>("FlowTemplate.getByFlow", flowId)).ShouldBeEmpty();
        }

        [Fact]
        public async Task A_step_that_is_gone_is_refused()
        {
            (await _app.RefusedAsync("FlowStep.delete", 7)).ShouldBe("Entity doesnt exist in the Database!");
        }
    }
}
