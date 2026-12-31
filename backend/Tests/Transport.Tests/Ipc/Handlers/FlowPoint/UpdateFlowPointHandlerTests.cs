using Core.Models.Database;
using Core.Models.Dtos;
using Tests.Shared;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>A location saved from its form.</summary>
    public sealed class UpdateFlowPointHandlerTests : IAsyncDisposable
    {
        private static readonly string[] READ_ONLY = ["FlowStepsCount", "FlowAreaName"];

        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task Every_field_of_the_form_is_saved_and_answered()
        {
            FlowArea map = new FlowArea { Name = "Map" };
            int flowId = _app.Database.SaveFlow(new Flow { Name = "Claim rewards", FlowAreas = [map], FlowPoints = [new FlowPoint { Name = "Chest" }] });
            FlowPointDto form = await SavedAsync(flowId);
            FormFields.ChangeAll(form);
            form.FlowAreaId = map.Id;

            FlowPointDto answer = await _app.CallAsync<FlowPointDto>("FlowPoint.update", form);

            FormFields.Of(answer, READ_ONLY).ShouldBe(FormFields.Of(form, READ_ONLY));
            FormFields.Of(await SavedAsync(flowId), READ_ONLY).ShouldBe(FormFields.Of(form, READ_ONLY));
        }

        [Fact]
        public async Task A_location_that_is_gone_is_refused()
        {
            (await _app.RefusedAsync("FlowPoint.update", new FlowPointDto { Id = 7, Name = "Chest" })).ShouldBe("Entity doesnt exist in the Database!");
        }

        private async Task<FlowPointDto> SavedAsync(int flowId)
        {
            return (await _app.CallAsync<FlowDto>("Flow.get", flowId)).FlowPoints.Single();
        }
    }
}
