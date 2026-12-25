using System.Drawing;
using Business.Engine;
using Core.Enums;
using Core.Models.Business;
using Core.Models.Database;
using Core.Models.Dtos;
using Tests.Shared;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The picture a search looked at, on an execution's page.</summary>
    public sealed class GetExecutionStepScreenshotHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();
        private readonly FlowStep _find;
        private readonly FlowStep _after = new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, Name = "After", WaitForMilliseconds = 1 };
        private readonly int _flowId;

        public GetExecutionStepScreenshotHandlerTests()
        {
            RawImage screen = TestPicture.Noise(60, 40);
            _app.Screens.WithMonitor("MAIN", new Rectangle(0, 0, 60, 40), 96, isPrimary: true);
            _app.Screenshots.Screen = screen;

            Flow flow = new Flow { Name = "Claim rewards" };
            FlowTemplate chest = new FlowTemplate { Flow = flow, Name = "template-aaaaa.png", TemplateImage = _app.Png(_app.Screenshots.Capture(new Rectangle(10, 10, 20, 15))) };
            _find = new FlowStep
            {
                FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE,
                Name = "Find the chest",
                FlowArea = new FlowArea { Flow = flow, Name = "Screen", Type = FlowAreaTypeEnum.MONITOR },
                FlowStepTemplates = [new FlowStepTemplate { FlowTemplate = chest }],
            };
            _flowId = _app.Database.SaveFlow(flow, _find, _after);
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        private async Task<int> StartAsync(ExecutionHistoryLevelEnum level, params int[] breakpoints)
        {
            return await _app.CallAsync<int>("Execution.start", new ExecutionStartDto { FlowId = _flowId, HistoryLevel = level, Breakpoints = [.. breakpoints] });
        }

        private async Task<ExecutionStepDto> SearchOfAsync(int executionId)
        {
            return (await _app.CallAsync<ExecutionDto>("Execution.get", executionId)).ExecutionSteps.Single(x => x.FlowStepId == _find.Id);
        }

        // In memory while it goes on, on the disk once it has ended.
        [Fact]
        public async Task The_picture_is_the_same_while_it_executes_and_after()
        {
            int executionId = await StartAsync(ExecutionHistoryLevelEnum.STEPS_AND_IMAGES, _after.Id);
            await _app.Broadcasts.SentAsync(x => x is ExecutionEventDto { Type: ExecutionEventTypeEnum.PAUSED });
            ExecutionStepDto going = await SearchOfAsync(executionId);
            byte[] kept = await _app.CallAsync<byte[]>("Execution.getStepScreenshot", going.Id);

            await _app.DoAsync("Execution.continue");
            await _app.Service<IExecutionEngine>().Completion;
            ExecutionStepDto ended = await SearchOfAsync(executionId);
            byte[] written = await _app.CallAsync<byte[]>("Execution.getStepScreenshot", going.Id);

            (going.ScreenshotFileName, ended.ScreenshotFileName).ShouldBe((null, "0 Find the chest.jpg"));
            kept.ShouldNotBeEmpty();
            written.ShouldBe(kept);
        }

        [Fact]
        public async Task A_step_that_kept_none_and_a_folder_that_was_cleared_have_no_picture()
        {
            int stepsOnly = await StartAsync(ExecutionHistoryLevelEnum.STEPS);
            await _app.Service<IExecutionEngine>().Completion;
            int withImages = await StartAsync(ExecutionHistoryLevelEnum.STEPS_AND_IMAGES);
            await _app.Service<IExecutionEngine>().Completion;
            Directory.Delete((await _app.CallAsync<List<ExecutionFeedItemDto>>("Execution.getFeed", new ExecutionFeedRequestDto()))[0].ScreenshotFolderPath.ShouldNotBeNull(), recursive: true);

            (await _app.CallNullableAsync<string>("Execution.getStepScreenshot", (await SearchOfAsync(stepsOnly)).Id)).ShouldBeNull();
            (await _app.CallNullableAsync<string>("Execution.getStepScreenshot", (await SearchOfAsync(withImages)).Id)).ShouldBeNull();
            (await _app.CallNullableAsync<string>("Execution.getStepScreenshot", 99)).ShouldBeNull();
        }

        [Fact]
        public async Task A_deleted_executions_picture_is_not_shown()
        {
            int executionId = await StartAsync(ExecutionHistoryLevelEnum.STEPS_AND_IMAGES);
            await _app.Service<IExecutionEngine>().Completion;
            int stepId = (await SearchOfAsync(executionId)).Id;
            await _app.DoAsync("Execution.delete", executionId);

            (await _app.CallNullableAsync<string>("Execution.getStepScreenshot", stepId)).ShouldBeNull();
        }
    }
}
