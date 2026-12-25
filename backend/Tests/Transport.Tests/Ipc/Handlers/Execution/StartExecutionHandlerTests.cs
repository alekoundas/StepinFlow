using Business.Engine;
using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using Core.Models.Dtos.Repository;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The Execute button: a flow that is ready starts, and one that is not says why.</summary>
    public sealed class StartExecutionHandlerTests : IAsyncDisposable
    {
        private const string NO_POINT = "There is no point to act on. Pick a saved point, or a search whose result gives one.";

        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        private int Flow(string name, params FlowStep[] steps)
        {
            return _app.Database.SaveFlow(new Flow { Name = name }, steps);
        }

        private Task<int> StartAsync(int flowId)
        {
            return _app.CallAsync<int>("Execution.start", new ExecutionStartDto { FlowId = flowId });
        }

        private async Task<string> RefusalAsync(int flowId)
        {
            string refusal = await _app.RefusedAsync("Execution.start", new ExecutionStartDto { FlowId = flowId });
            (await _app.CallAsync<List<ExecutionDto>>("Execution.getList", flowId)).ShouldBeEmpty();

            return refusal;
        }

        [Fact]
        public async Task Every_step_is_executed_and_kept_in_the_history()
        {
            int flowId = Flow("Move about", Command("start the game"), Wait("Wait", 1));

            int executionId = await StartAsync(flowId);
            await _app.Service<IExecutionEngine>().Completion;

            ExecutionDto execution = await _app.CallAsync<ExecutionDto>("Execution.get", executionId);
            (execution.FlowId, execution.Status, execution.StepCount, execution.ErrorMessage).ShouldBe((flowId, ExecutionStatusEnum.COMPLETED, 2, ""));
            execution.ExecutionSteps.Select(x => (x.Sequence, x.Name, x.Outcome)).ShouldBe([(0, "start the game", StepOutcomeEnum.SUCCESS), (1, "Wait", StepOutcomeEnum.SUCCESS)]);
            _app.Shell.Executed.ShouldHaveSingleItem().ShouldStartWith("start the game");
        }

        [Fact]
        public async Task A_sub_flow_called_twice_is_executed_twice()
        {
            int login = Flow("Login", Command("log in"));
            FlowStep again = Call(login);
            again.Name = "Call it again";
            int flowId = Flow("Two players", Call(login), again);

            await StartAsync(flowId);
            await _app.Service<IExecutionEngine>().Completion;

            _app.Shell.Executed.Count(x => x.StartsWith("log in", StringComparison.Ordinal)).ShouldBe(2);
        }

        [Fact]
        public async Task With_history_off_only_the_execution_itself_is_kept()
        {
            int flowId = Flow("Wait", Wait("Wait", 1));

            int executionId = await _app.CallAsync<int>("Execution.start", new ExecutionStartDto { FlowId = flowId, HistoryLevel = ExecutionHistoryLevelEnum.NONE });
            await _app.Service<IExecutionEngine>().Completion;

            ExecutionDto execution = await _app.CallAsync<ExecutionDto>("Execution.get", executionId);
            (execution.HistoryLevel, execution.StepCount, execution.ExecutionSteps.Count()).ShouldBe((ExecutionHistoryLevelEnum.NONE, 1, 0));
        }

        // The script is kept only when the commit cannot say what executed.
        [Fact]
        public async Task It_keeps_the_commit_the_flow_was_at()
        {
            TestRepository repository = new TestRepository(_app);
            int flowId = repository.AddFlow("Login", 1);
            await repository.StartAsync();
            string? commit = (await _app.CallAsync<List<RepositoryCommitDto>>("Repository.getFlowHistory", flowId))[0].Sha;

            int asCommitted = await StartAsync(flowId);
            await _app.Service<IExecutionEngine>().Completion;
            await repository.SetWaitAsync(flowId, 2);
            int changed = await StartAsync(flowId);
            await _app.Service<IExecutionEngine>().Completion;

            ExecutionDto first = await _app.CallAsync<ExecutionDto>("Execution.get", asCommitted);
            ExecutionDto second = await _app.CallAsync<ExecutionDto>("Execution.get", changed);
            (first.CommitSha, first.HasUncommittedChanges, first.Script).ShouldBe((commit, false, null));
            (second.CommitSha, second.HasUncommittedChanges).ShouldBe((commit, true));
            second.Script.ShouldNotBeNull().ShouldContain("2ms");
        }

        [Fact]
        public async Task It_holds_before_the_first_breakpoint()
        {
            FlowStep second = Wait("Second", 1);
            int flowId = Flow("Debugged", Wait("First", 1), second);

            await _app.CallAsync<int>("Execution.start", new ExecutionStartDto { FlowId = flowId, Breakpoints = [second.Id] });
            await _app.Broadcasts.SentAsync(x => x is ExecutionEventDto { Type: ExecutionEventTypeEnum.PAUSED, Name: "Second" });

            ExecutionStateDto state = await _app.CallAsync<ExecutionStateDto>("Execution.getState");
            (state.State, state.StepCount).ShouldBe((EngineStateEnum.PAUSED, 1));
        }

        // Settings may have changed them since the last execution, and nothing listens between two.
        [Fact]
        public async Task The_debugger_keys_of_Settings_work_until_the_execution_ends()
        {
            await _app.DoAsync("Settings.set", new SetAppSettingDto { Key = AppSettingKeyEnum.HOTKEY_STOP, Value = "VcF7" });
            int executionId = await _app.StartWaitingAsync();

            _app.Input.RaiseKey("VcF7");
            await _app.Service<IExecutionEngine>().Completion;

            (await _app.CallAsync<ExecutionDto>("Execution.get", executionId)).Status.ShouldBe(ExecutionStatusEnum.STOPPED);
        }

        // Without them a flow could not see, or could not be stopped.
        [Fact]
        public async Task A_permission_that_is_off_keeps_every_flow_from_starting()
        {
            int flowId = Flow("Wait", Wait("Wait", 1));

            _app.Permissions.BrowserTabsState = PermissionStateEnum.NOT_GRANTED;
            (await RefusalAsync(flowId)).ShouldBe("Browser tabs are off, so a flow cannot read a browser's tabs. Allow them from Home.");

            _app.Permissions.InputState = PermissionStateEnum.WAITING;
            (await RefusalAsync(flowId)).ShouldBe("Input monitoring is off, so no hotkey could pause or stop a flow. Allow it from Home.");

            _app.Permissions.DesktopState = PermissionStateEnum.NOT_GRANTED;
            (await RefusalAsync(flowId)).ShouldBe("Desktop control is off, so a flow cannot see the screen or press keys. Allow it from Home.");
        }

        [Fact]
        public async Task With_every_permission_on_it_starts()
        {
            _app.Permissions.BrowserTabsState = PermissionStateEnum.GRANTED;

            (await StartAsync(Flow("Wait", Wait("Wait", 1)))).ShouldBeGreaterThan(0);
        }

        [Fact]
        public async Task A_second_flow_is_refused_while_one_is_executing()
        {
            await _app.StartWaitingAsync();

            (await RefusalAsync(Flow("Another", Wait("Wait", 1)))).ShouldBe("A flow is already executing. Stop it first - two flows cannot share the mouse.");
        }

        // Its steps stay until the cleanup on Home, so a page left open could still ask.
        [Fact]
        public async Task A_deleted_flow_is_refused()
        {
            int flowId = Flow("Deleted", Wait("Wait", 1));
            await _app.DoAsync("Flow.delete", flowId);

            (await RefusalAsync(flowId)).ShouldBe("That flow is not there any more.");
        }

        [Fact]
        public async Task A_flow_with_errors_is_refused_and_says_where_the_first_is()
        {
            FlowStep second = BrokenMove();
            second.Name = "Move on";
            int broken = Flow("Broken", BrokenMove(), second);
            int caller = Flow("Caller", Call(broken));

            (await RefusalAsync(broken)).ShouldBe($"\"Broken\" has errors to fix before it can execute. \"Move\": {NO_POINT}");
            (await RefusalAsync(caller)).ShouldBe($"\"Broken\" has errors to fix before it can execute. \"Move\": {NO_POINT}");
        }

        // The sub-flow has no step of its own to be found by, only the one that calls it.
        [Fact]
        public async Task A_flow_that_calls_an_empty_sub_flow_is_refused()
        {
            int caller = Flow("Caller", Call(Flow("Empty")));

            (await RefusalAsync(caller)).ShouldBe("\"Empty\" has errors to fix before it can execute. This flow has no steps yet.");
        }

        // A half-built step can be parked, and the rest tried.
        [Fact]
        public async Task What_is_wrong_in_a_disabled_step_or_the_sub_flow_it_calls_stops_nothing()
        {
            FlowStep move = BrokenMove();
            move.IsDisabled = true;
            FlowStep call = Call(Flow("Broken", BrokenMove()));
            call.IsDisabled = true;

            (await StartAsync(Flow("Parked", move, call, Wait("Wait", 1)))).ShouldBeGreaterThan(0);
        }

        private static FlowStep Wait(string name, int milliseconds)
        {
            return new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, Name = name, WaitForMilliseconds = milliseconds };
        }

        private static FlowStep Command(string command)
        {
            return new FlowStep { FlowStepType = FlowStepTypeEnum.SYSTEM_COMMAND, Name = command, ShellCommandMode = ShellCommandModeEnum.CUSTOM, ShellCommandValue = command };
        }

        private static FlowStep BrokenMove()
        {
            return new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_RELOCATE, Name = "Move" };
        }

        private static FlowStep Call(int flowId)
        {
            return new FlowStep { FlowStepType = FlowStepTypeEnum.SUB_FLOW, Name = "Call it", SubFlowId = flowId };
        }
    }
}
