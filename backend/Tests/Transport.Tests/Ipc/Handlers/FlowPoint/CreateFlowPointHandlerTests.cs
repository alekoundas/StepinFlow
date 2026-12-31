using Core.Models.Database;
using Core.Models.Dtos;
using Tests.Shared;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>A new location, from its form.</summary>
    public sealed class CreateFlowPointHandlerTests : IAsyncDisposable
    {
        private static readonly string[] READ_ONLY = ["FlowStepsCount", "FlowAreaName"];

        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task Every_field_of_the_form_is_saved()
        {
            FlowArea map = new FlowArea { Name = "Map" };
            int flowId = _app.Database.SaveFlow(new Flow { Name = "Claim rewards", FlowAreas = [map] });
            FlowPointDto form = new FlowPointDto();
            FormFields.ChangeAll(form);
            form.FlowId = flowId;
            form.FlowAreaId = map.Id;

            int id = await _app.CallAsync<int>("FlowPoint.create", form);

            FlowPointDto saved = (await _app.CallAsync<FlowDto>("Flow.get", flowId)).FlowPoints.ShouldHaveSingleItem();
            saved.Id.ShouldBe(id);
            FormFields.Of(saved, READ_ONLY).ShouldBe(FormFields.Of(form, READ_ONLY));
        }

        [Fact]
        public async Task A_name_that_is_taken_gets_a_number()
        {
            int flowId = _app.Database.SaveFlow(new Flow { Name = "Claim rewards", FlowAreas = [new FlowArea { Name = "Chest" }] });

            await _app.CallAsync<int>("FlowPoint.create", new FlowPointDto { FlowId = flowId, Name = "chest" });

            (await _app.CallAsync<FlowDto>("Flow.get", flowId)).FlowPoints.ShouldHaveSingleItem().Name.ShouldBe("chest 2");
        }
    }
}
