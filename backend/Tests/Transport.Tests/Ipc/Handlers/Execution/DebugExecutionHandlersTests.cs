using Business.Engine;
using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The debugger's buttons: Pause, Continue, StepInto, StepOver, Stop and the breakpoints. Which state takes which is the engine's to test.</summary>
    public sealed class DebugExecutionHandlersTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();
        private readonly FlowStep _first = new FlowStep { FlowStepType = FlowStepTypeEnum.LOOP, Name = "First", LoopCount = 1 };
        private readonly FlowStep _inside;
        private readonly FlowStep _second = Wait("Second");
        private readonly FlowStep _third = Wait("Third");
        private readonly int _flowId;

        public DebugExecutionHandlersTests()
        {
            _inside = Wait("Inside");
            _inside.ParentFlowStep = _first;
            _flowId = _app.Database.SaveFlow(new Flow { Name = "Debugged" }, _first, _inside, _second, _third);
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        // Held before its first step.
        private async Task<int> StartHeldAsync()
        {
            int executionId = await _app.CallAsync<int>("Execution.start", new ExecutionStartDto { FlowId = _flowId, Breakpoints = [_first.Id] });
            await HeldAsync("First");

            return executionId;
        }

        private Task HeldAsync(string step)
        {
            return _app.Broadcasts.SentAsync(x => x is ExecutionEventDto held && held.Type == ExecutionEventTypeEnum.PAUSED && held.Name == step);
        }

        [Theory]
        [InlineData("Execution.pause")]
        [InlineData("Execution.continue")]
        [InlineData("Execution.stepInto")]
        [InlineData("Execution.stepOver")]
        [InlineData("Execution.stop")]
        public async Task With_nothing_executing_a_button_is_refused(string action)
        {
            (await _app.RefusedAsync(action)).ShouldBe("Nothing is executing.");
            (await _app.RefusedAsync("Execution.setBreakpoints", new List<int> { 1 })).ShouldBe("Nothing is executing.");
        }

        [Fact]
        public async Task StepInto_holds_at_the_step_inside()
        {
            await StartHeldAsync();

            (await _app.CallAsync<bool>("Execution.stepInto")).ShouldBeTrue();

            await HeldAsync("Inside");
        }

        [Fact]
        public async Task StepOver_holds_at_the_step_after()
        {
            await StartHeldAsync();

            (await _app.CallAsync<bool>("Execution.stepOver")).ShouldBeTrue();

            await HeldAsync("Second");
            _app.Broadcasts.Sent.ShouldNotContain(x => IsHeldAt(x.Payload, "Inside"));
        }

        [Fact]
        public async Task Continue_goes_on_to_the_breakpoint_set_meanwhile()
        {
            await StartHeldAsync();

            (await _app.CallAsync<bool>("Execution.setBreakpoints", new List<int> { _third.Id })).ShouldBeTrue();
            (await _app.CallAsync<bool>("Execution.continue")).ShouldBeTrue();

            await HeldAsync("Third");
            _app.Broadcasts.Sent.ShouldNotContain(x => IsHeldAt(x.Payload, "Second"));
        }

        // Answered false rather than refused: the key and the button may both be pressed at once.
        [Fact]
        public async Task A_button_that_does_not_apply_now_answers_so()
        {
            await StartHeldAsync();

            (await _app.CallAsync<bool>("Execution.pause")).ShouldBeFalse();
        }

        [Fact]
        public async Task Pause_holds_at_the_next_step()
        {
            await _app.StartWaitingAsync();

            (await _app.CallAsync<bool>("Execution.pause")).ShouldBeTrue();

            (await _app.CallAsync<ExecutionStateDto>("Execution.getState")).State.ShouldBe(EngineStateEnum.PAUSED);
        }

        [Fact]
        public async Task Stop_ends_it_as_stopped()
        {
            int executionId = await StartHeldAsync();

            (await _app.CallAsync<bool>("Execution.stop")).ShouldBeTrue();
            await _app.Service<IExecutionEngine>().Completion;

            (await _app.CallAsync<ExecutionDto>("Execution.get", executionId)).Status.ShouldBe(ExecutionStatusEnum.STOPPED);
        }

        private static bool IsHeldAt(object? payload, string step)
        {
            return payload is ExecutionEventDto held && held.Type == ExecutionEventTypeEnum.PAUSED && held.Name == step;
        }

        private static FlowStep Wait(string name)
        {
            return new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, Name = name, WaitForMilliseconds = 1 };
        }
    }
}
