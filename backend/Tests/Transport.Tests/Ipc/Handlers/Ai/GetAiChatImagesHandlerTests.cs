using System.Drawing;
using Business.Engine;
using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using Tests.Shared;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The pictures Ask AI says it would show the model, of the execution that is open.</summary>
    public sealed class GetAiChatImagesHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();
        private readonly TestModels _models;

        public GetAiChatImagesHandlerTests()
        {
            _models = new TestModels(_app);
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        // Finds the chest, then looks in vain for a key.
        private async Task<int> ExecuteAsync(ExecutionHistoryLevelEnum level)
        {
            _app.Screens.WithMonitor("MAIN", new Rectangle(0, 0, 60, 40), 96, isPrimary: true);
            _app.Screenshots.Screen = TestPicture.Noise(60, 40);
            Flow flow = new Flow { Name = "Claim rewards" };
            FlowArea screen = new FlowArea { Flow = flow, Name = "Screen", Type = FlowAreaTypeEnum.MONITOR };
            FlowTemplate chest = new FlowTemplate { Flow = flow, Name = "template-aaaaa.png", TemplateImage = _app.Png(_app.Screenshots.Capture(new Rectangle(10, 10, 20, 15))) };
            FlowTemplate key = new FlowTemplate { Flow = flow, Name = "template-bbbbb.png", TemplateImage = _app.Png(TestPicture.Noise(20, 15, seed: 2)) };
            FlowStep find = new FlowStep { FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, Name = "Find the chest", FlowArea = screen, FlowStepTemplates = [new FlowStepTemplate { FlowTemplate = chest }] };
            FlowStep miss = new FlowStep { FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, Name = "Find the key", FlowArea = screen, FlowStepTemplates = [new FlowStepTemplate { FlowTemplate = key }] };
            int flowId = _app.Database.SaveFlow(flow, find, miss);

            int executionId = await _app.CallAsync<int>("Execution.start", new ExecutionStartDto { FlowId = flowId, HistoryLevel = level });
            await _app.Service<IExecutionEngine>().Completion;

            return executionId;
        }

        [Fact]
        public async Task What_it_looked_for_and_the_screens_before_and_at_the_failure_are_named()
        {
            await _models.StartOllamaAsync("completion", "tools", "vision");
            int executionId = await ExecuteAsync(ExecutionHistoryLevelEnum.STEPS_AND_IMAGES);

            List<string> names = await _app.CallAsync<List<string>>("Ai.getChatImages", executionId);

            names.ShouldBe(["Template \"template-bbbbb.png\"", "Earlier screen \"Find the chest\"", "Screen at \"Find the key\""]);
        }

        [Fact]
        public async Task An_execution_that_kept_no_pictures_has_none_to_show()
        {
            await _models.StartOllamaAsync("completion", "tools", "vision");
            int executionId = await ExecuteAsync(ExecutionHistoryLevelEnum.STEPS);

            (await _app.CallAsync<List<string>>("Ai.getChatImages", executionId)).ShouldBeEmpty();
            (await _app.CallAsync<List<string>>("Ai.getChatImages", 99)).ShouldBeEmpty();
        }

        [Fact]
        public async Task A_model_that_cannot_see_or_may_not_is_shown_none()
        {
            await _models.StartOllamaAsync("completion", "tools");
            int executionId = await ExecuteAsync(ExecutionHistoryLevelEnum.STEPS_AND_IMAGES);
            (await _app.CallAsync<List<string>>("Ai.getChatImages", executionId)).ShouldBeEmpty();

            await _models.ChooseCloudAsync(canSeeTheScreen: false);
            (await _app.CallAsync<List<string>>("Ai.getChatImages", executionId)).ShouldBeEmpty();
        }
    }
}
