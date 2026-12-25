using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using Core.Models.Dtos.FlowScript;
using Microsoft.Extensions.Time.Testing;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The editor's "Record steps here": a recording goes into a flow that has steps already.</summary>
    public sealed class InsertRecordingDraftHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp(new FakeTimeProvider());
        private readonly TestRecording _recording;

        public InsertRecordingDraftHandlerTests()
        {
            _recording = new TestRecording(_app);
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task The_steps_go_in_where_the_editor_was_and_the_others_stay()
        {
            FlowStep first = new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, Name = "First", WaitForMilliseconds = 1 };
            FlowStep last = new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, Name = "Last", WaitForMilliseconds = 1 };
            FlowArea window = new FlowArea { Name = "Shop", Type = FlowAreaTypeEnum.APPLICATION, ProcessName = "shop.exe", IsMain = true };
            int flowId = _app.Database.SaveFlow(new Flow { Name = "Buy", FlowAreas = [window] }, first, last);
            await _recording.RecordAsync(flowId);

            FlowScriptImportResultDto inserted = await _app.CallAsync<FlowScriptImportResultDto>("Recording.insertDraft", new RecordingDraftPositionDto { FlowId = flowId, Index = 1 });

            (inserted.IsSuccess, inserted.FlowId, inserted.FlowName, inserted.TemplateCount).ShouldBe((true, flowId, "Buy", 1));
            List<TreeNodeDto> steps = await _app.CallAsync<List<TreeNodeDto>>("FlowStep.getTreeNodesRecursive", flowId);
            steps.Select(x => x.Name).ShouldBe(["First", "Find Checkout", "Last"]);
            (steps[0].EntityId, steps[2].EntityId).ShouldBe((first.Id, last.Id));
        }

        [Fact]
        public async Task Before_it_is_ready_and_reviewed_or_with_nowhere_to_go_it_is_refused()
        {
            int flowId = await _recording.SetUpAsync();
            RecordingDraftPositionDto position = new RecordingDraftPositionDto { FlowId = flowId, ParentFlowStepId = 99 };
            (await _app.RefusedAsync("Recording.insertDraft", position)).ShouldBe("The recording is not ready yet.");

            await _recording.StartAsync(flowId);
            RecordingResultDto recording = await _recording.StopAsync();
            (await _app.RefusedAsync("Recording.insertDraft", position)).ShouldBe("Review the recording first.");

            await _recording.ReviewAsync(recording);
            (await _app.RefusedAsync("Recording.insertDraft", position)).ShouldBe("The step the recording goes under is no longer in the flow.");
        }
    }
}
