using System.Drawing;
using System.Text.Json;

using Business.AppSettings;
using Business.Engine;
using Business.Engine.History;
using Business.Engine.Memory;
using Business.Engine.Workers;
using Business.FlowScript;
using Business.Tests.Fakes;
using Core.Enums;
using Core.Models.Business;
using Core.Models.Database;
using Core.Models.Dtos;
using Core.Paths;
using DataAccess;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Tests.Shared;
using Tests.Shared.Fakes;
using static Tests.Shared.TestToken;

namespace Business.Tests.Engine
{
    /// <summary>
    /// The engine end to end on SQLite: what it broadcasts, the Execution row it leaves, how it ends,
    /// and how the debugger holds it. Every step passes and does nothing unless a test says what a
    /// step of that name does.
    /// </summary>
    public sealed class ExecutionEngineTests : IDisposable
    {
        private static readonly TimeSpan TIMEOUT = TimeSpan.FromSeconds(10);

        private readonly TestDatabase _database = new TestDatabase();
        private readonly FakeIpcBroadcastService _broadcast = new FakeIpcBroadcastService();
        private readonly ScriptedWorkers _workers = new ScriptedWorkers();
        private readonly FakeMouseService _mouse = new FakeMouseService();
        private readonly FakeKeyboardService _keyboard = new FakeKeyboardService();
        private readonly PathService _paths = new PathService(Directory.CreateTempSubdirectory("stepinflow-engine-").FullName);

        public void Dispose()
        {
            _database.Dispose();
            Directory.Delete(_paths.GetAppDataPath(), recursive: true);
        }

        private ExecutionEngine Engine()
        {
            EngineMemory memory = new EngineMemory(new FakeImageCodecService(), TimeProvider.System);
            FlowScriptService flowScriptService = new FlowScriptService(_database, TestDataService.For(_database), _paths);
            ExecutionHistoryService history = new ExecutionHistoryService(_database, new AppSettingService(_database), new FakeGitRepositoryService(), flowScriptService, _paths, TimeProvider.System, NullLogger<ExecutionHistoryService>.Instance);

            return new ExecutionEngine(_database, _workers, memory, history, _broadcast, _mouse, _keyboard, TimeProvider.System, NullLogger<ExecutionEngine>.Instance);
        }

        private async Task<ExecutionStatusEnum?> ExecuteAsync(int flowId)
        {
            ExecutionEngine engine = Engine();
            await engine.StartAsync(new ExecutionStartDto { FlowId = flowId }, Ct);
            await engine.Completion.WaitAsync(TIMEOUT, Ct);

            return Ended()!.Status;
        }

        private async Task<ExecutionEngine> HeldAtAsync(int flowId, params FlowStep[] breakpoints)
        {
            ExecutionEngine engine = Engine();
            await engine.StartAsync(new ExecutionStartDto { FlowId = flowId, Breakpoints = [.. breakpoints.Select(x => x.Id)] }, Ct);
            await _broadcast.SentAsync(PausedAt(breakpoints[0])).WaitAsync(TIMEOUT, Ct);

            return engine;
        }

        private static Func<object?, bool> PausedAt(FlowStep step)
        {
            return x => x is ExecutionEventDto e && e.Type == ExecutionEventTypeEnum.PAUSED && e.FlowStepId == step.Id;
        }

        private static bool IsEnd(object? payload)
        {
            return payload is ExecutionEventDto e && e.Type == ExecutionEventTypeEnum.EXECUTION_ENDED;
        }

        // Done once the walk has parked before that step so many times.
        private Task PausedAtAsync(FlowStep step, int times)
        {
            return _broadcast.SentAsync(x => Events().Count(e => e.Type == ExecutionEventTypeEnum.PAUSED && e.FlowStepId == step.Id) >= times);
        }

        private List<ExecutionEventDto> Events()
        {
            lock (_broadcast.Sent)
            {
                return _broadcast.Sent
                    .Select(x => x.Payload)
                    .OfType<ExecutionEventDto>()
                    .ToList();
            }
        }

        private ExecutionEventDto? Ended()
        {
            return Events().FirstOrDefault(x => x.Type == ExecutionEventTypeEnum.EXECUTION_ENDED);
        }

        private List<string> Started()
        {
            return Events()
                .Where(x => x.Type == ExecutionEventTypeEnum.STEP_STARTED)
                .Select(x => x.Name)
                .ToList();
        }

        private List<Execution> ExecutionRows()
        {
            using AppDbContext db = _database.CreateDbContext();
            return db.Executions.ToList();
        }

        private static FlowStep Wait(string name = "Wait")
        {
            return new FlowStep { Name = name, FlowStepType = FlowStepTypeEnum.WAIT };
        }

        private static FlowStep Under(FlowStep parent, FlowStep child)
        {
            child.ParentFlowStep = parent;
            return child;
        }

        private static FlowStep FindAll(string name)
        {
            return new FlowStep { Name = name, FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, SearchMode = SearchModeEnum.FIND_ALL };
        }

        private static FlowStep Find(string name)
        {
            return new FlowStep { Name = name, FlowStepType = FlowStepTypeEnum.SEARCH_TEXT };
        }

        private static FlowStep End(bool isSuccess)
        {
            return new FlowStep { Name = "End", FlowStepType = FlowStepTypeEnum.END_EXECUTION, EndExecutionAsSuccess = isSuccess };
        }

        private static FlowStep SuccessOf(FlowStep step)
        {
            return Under(step, new FlowStep { Name = step.Name + " succeeded", FlowStepType = FlowStepTypeEnum.SUCCESS });
        }

        private static FlowStep FailureOf(FlowStep step)
        {
            return Under(step, new FlowStep { Name = step.Name + " failed", FlowStepType = FlowStepTypeEnum.FAILURE });
        }

        // An engine whose step named Slow executes until it is cancelled.
        private ExecutionEngine Slow(out TaskCompletionSource started)
        {
            TaskCompletionSource executing = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _workers.Does("Slow", async ct =>
            {
                executing.TrySetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, ct);
                return ExecutionStep.Success();
            });

            started = executing;
            return Engine();
        }


        // ================================================================
        // Inputs
        // ================================================================

        // A secret's value comes from the database, since the script never holds one.
        [Fact]
        public async Task A_step_types_each_inputs_value_and_a_secrets_saved_value()
        {
            Flow login = new Flow
            {
                Name = "Login",
                FlowInputs =
                [
                    new FlowInput { Name = "username", DefaultValue = "standard_user" },
                    new FlowInput { Name = "password", IsSecret = true, SecretValue = "secret_sauce" },
                ],
            };
            int flowId = _database.SaveFlow(login, new FlowStep { Name = "Sign in", FlowStepType = FlowStepTypeEnum.KEYBOARD_INPUT, KeyboardInputText = "{{username}} {{password}}" });

            await ExecuteAsync(flowId);

            _workers.Typed.ShouldBe(["standard_user secret_sauce"]);
        }

        [Fact]
        public async Task The_started_flows_input_wins_over_a_sub_flows_of_the_same_name()
        {
            Flow open = new Flow { Name = "Open the site", FlowInputs = [new FlowInput { Name = "site", DefaultValue = "sub.example.com" }] };
            int subFlowId = _database.SaveFlow(open, new FlowStep { Name = "Open the site", FlowStepType = FlowStepTypeEnum.KEYBOARD_INPUT, KeyboardInputText = "{{site}}" });

            Flow login = new Flow { Name = "Login", FlowInputs = [new FlowInput { Name = "site", DefaultValue = "main.example.com" }] };
            int flowId = _database.SaveFlow(login, new FlowStep { Name = "Open it", FlowStepType = FlowStepTypeEnum.SUB_FLOW, SubFlowId = subFlowId });

            await ExecuteAsync(flowId);

            _workers.Typed.ShouldBe(["main.example.com"]);
        }

        // ================================================================
        // Secret inputs
        // ================================================================

        private static Flow Login(params FlowInput[] inputs)
        {
            return new Flow { Name = "Login", FlowInputs = inputs };
        }

        private static FlowInput Password()
        {
            return new FlowInput { Name = "password", IsSecret = true, SecretValue = "hunter2" };
        }

        // Every column of its rows, every event and every line of the log.
        private static async Task<string> LeftBehindByAsync(TestServices services, int flowId)
        {
            ExecutionEngine engine = (ExecutionEngine)services.Service<IExecutionEngine>();
            await engine.StartAsync(new ExecutionStartDto { FlowId = flowId }, Ct);
            await engine.Completion.WaitAsync(TIMEOUT, Ct);

            List<string?> left = new List<string?>(services.Log.Entries);
            lock (services.Broadcasts.Sent)
                left.AddRange(services.Broadcasts.Sent.Select(x => JsonSerializer.Serialize(x.Payload)));

            await using AppDbContext db = services.Database.CreateDbContext();
            await db.Executions.LoadAsync(Ct);
            await db.ExecutionSteps.LoadAsync(Ct);
            left.AddRange(db.ChangeTracker.Entries().SelectMany(x => x.Properties).Select(x => x.CurrentValue?.ToString()));

            return string.Join('\n', left);
        }

        private static FlowStep Command(string line)
        {
            return new FlowStep { Name = "Sign in", FlowStepType = FlowStepTypeEnum.SYSTEM_COMMAND, ShellCommandValue = line };
        }

        // With the app's own workers and history: a password could stay behind in any of them.
        [Fact]
        public async Task A_secret_reaches_the_program_and_stays_behind_nowhere()
        {
            await using TestServices services = new TestServices();
            services.Shell.Answer = new ShellOutput(0, "Signed in", "hunter2 is a weak one");
            int flowId = services.Database.SaveFlow(Login(new FlowInput { Name = "user", DefaultValue = "anna" }, Password()), Command("login --user {{user}} --password {{password}}"));

            string left = await LeftBehindByAsync(services, flowId);

            services.Shell.Executed.ShouldBe(["login --user anna --password hunter2 | "]);
            left.ShouldNotContain("hunter2");
            left.ShouldContain("login --user anna --password ***");
            left.ShouldContain("*** is a weak one");
        }

        [Fact]
        public async Task Nor_does_it_stay_in_the_sentence_that_says_why_a_step_failed()
        {
            await using TestServices services = new TestServices();
            services.Processes.LaunchError = "The system cannot find the file specified.";

            // The whole line is the program, since its quote is never closed.
            FlowStep launch = new FlowStep { Name = "Open", FlowStepType = FlowStepTypeEnum.SYSTEM_COMMAND, ShellCommandMode = ShellCommandModeEnum.LAUNCH_APP, ShellCommandValue = "\"login --password {{password}}" };
            FlowStep notOpened = FailureOf(launch);
            FlowStep tell = Under(notOpened, new FlowStep { Name = "Tell", FlowStepType = FlowStepTypeEnum.NOTIFY, FlowStepReference = launch, DiscordBot = new DiscordBot { Name = "Alerts", WebhookUrl = FakeDiscord.WEBHOOK } });
            FlowStep press = new FlowStep { Name = "Press", FlowStepType = FlowStepTypeEnum.KEYBOARD_INPUT, KeyboardInputType = KeyboardInputTypeEnum.COMBINATION, KeyboardInputText = "{{password}}" };
            int flowId = services.Database.SaveFlow(Login(Password()), launch, notOpened, tell, press);

            string left = await LeftBehindByAsync(services, flowId);

            left.ShouldNotContain("hunter2");
            left.ShouldContain("login --password ***: The system cannot find the file specified.");
            left.ShouldContain("\"***\" is not a key combination this can press.");
            (await services.Discord.TakenAsync()).Content.ShouldContain("login --password ***: The system cannot find the file specified.");
        }

        // Hidden there too, a step below could no longer check it or type it.
        [Fact]
        public async Task What_a_program_prints_itself_stays_as_it_printed_it()
        {
            await using TestServices services = new TestServices();
            services.Shell.Answer = new ShellOutput(0, "Signed in with hunter2", string.Empty);

            FlowStep signIn = Command("login --password {{password}}");
            FlowStep signedIn = SuccessOf(signIn);
            FlowStep check = Under(signedIn, new FlowStep { Name = "Check it", FlowStepType = FlowStepTypeEnum.CHECK_VALUE, FlowStepReference = signIn, ConditionType = ConditionTypeEnum.EQUALS, ConditionText = "Signed in with {{password}}" });
            FlowStep passed = SuccessOf(check);
            FlowStep type = Under(passed, new FlowStep { Name = "Type it", FlowStepType = FlowStepTypeEnum.KEYBOARD_INPUT, KeyboardInputText = "{{Sign in}}" });
            int flowId = services.Database.SaveFlow(Login(Password()), signIn, signedIn, check, passed, type);

            string left = await LeftBehindByAsync(services, flowId);

            services.Keyboard.Actions.ShouldBe(["type Signed in with hunter2"]);
            left.ShouldContain("Signed in with hunter2");
            left.ShouldNotContain("login --password hunter2");
        }

        [Fact]
        public async Task One_secret_inside_another_leaves_nothing_of_the_longer_one()
        {
            await using TestServices services = new TestServices();
            FlowInput old = new FlowInput { Name = "old password", IsSecret = true, SecretValue = "hunter2" };
            FlowInput next = new FlowInput { Name = "new password", IsSecret = true, SecretValue = "hunter2-hunter22" };
            int flowId = services.Database.SaveFlow(Login(old, next), Command("passwd {{old password}} {{new password}} --now"));

            string left = await LeftBehindByAsync(services, flowId);

            left.ShouldContain("passwd *** *** --now");
        }

        [Fact]
        public async Task A_secret_with_no_value_saved_hides_nothing()
        {
            await using TestServices services = new TestServices();
            FlowInput notSaved = new FlowInput { Name = "password", IsSecret = true };
            int flowId = services.Database.SaveFlow(Login(notSaved), Command("login --user anna"));

            string left = await LeftBehindByAsync(services, flowId);

            left.ShouldContain("login --user anna");
        }

        [Fact]
        public async Task A_sub_flows_own_secret_is_hidden_and_not_that_of_a_flow_it_never_calls()
        {
            await using TestServices services = new TestServices();
            services.Database.SaveFlow(new Flow { Name = "Another", FlowInputs = [new FlowInput { Name = "user", IsSecret = true, SecretValue = "anna" }] });
            int subFlowId = services.Database.SaveFlow(new Flow { Name = "Sign in", FlowInputs = [Password()] }, Command("login --user anna --password {{password}}"));
            int flowId = services.Database.SaveFlow(Login(), new FlowStep { Name = "Sign in first", FlowStepType = FlowStepTypeEnum.SUB_FLOW, SubFlowId = subFlowId });

            string left = await LeftBehindByAsync(services, flowId);

            left.ShouldNotContain("hunter2");
            left.ShouldContain("login --user anna --password ***");
        }

        // The started flow's input wins, and what it gives openly is no secret of the sub-flow's.
        [Fact]
        public async Task An_open_input_is_not_hidden_because_a_sub_flow_calls_its_own_a_secret()
        {
            await using TestServices services = new TestServices();
            int subFlowId = services.Database.SaveFlow(new Flow { Name = "Sign in", FlowInputs = [Password()] }, Command("login --password {{password}}"));
            FlowInput open = new FlowInput { Name = "password", DefaultValue = "everybody" };
            int flowId = services.Database.SaveFlow(Login(open), new FlowStep { Name = "Sign in as a guest", FlowStepType = FlowStepTypeEnum.SUB_FLOW, SubFlowId = subFlowId });

            string left = await LeftBehindByAsync(services, flowId);

            services.Shell.Executed.ShouldBe(["login --password everybody | "]);
            left.ShouldContain("login --password everybody");
        }


        // ================================================================
        // How it ends
        // ================================================================

        [Fact]
        public async Task An_automation_that_reaches_its_end_completed()
        {
            int flowId = _database.SaveFlow(new Flow { Name = "Login" }, Wait());

            (await ExecuteAsync(flowId)).ShouldBe(ExecutionStatusEnum.COMPLETED);
        }

        [Fact]
        public async Task A_qa_test_that_reaches_its_end_without_saying_is_inconclusive()
        {
            int flowId = _database.SaveFlow(new Flow { Name = "Login", IsQaTest = true }, Wait());

            (await ExecuteAsync(flowId)).ShouldBe(ExecutionStatusEnum.INCONCLUSIVE);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task An_End_Execution_decides_the_verdict_of_either_kind(bool isQaTest)
        {
            FlowStep end = new FlowStep { Name = "End", FlowStepType = FlowStepTypeEnum.END_EXECUTION, EndExecutionAsSuccess = false, Message = "did not sign in" };
            int flowId = _database.SaveFlow(new Flow { Name = "Login", IsQaTest = isQaTest }, Wait(), end);

            (await ExecuteAsync(flowId)).ShouldBe(ExecutionStatusEnum.FAILED);
            ExecutionRows().ShouldHaveSingleItem().ErrorFlowStepId.ShouldBeNull();
        }

        // The page marks it as the execution ends, from the event, and later from the row. What the
        // cleanup comes to does not matter.
        [Fact]
        public async Task A_failed_test_says_which_check_failed_it()
        {
            FlowStep find = Find("Find the welcome");
            FlowStep failed = FailureOf(find);
            FlowStep end = Under(failed, End(isSuccess: false));
            int flowId = _database.SaveFlow(new Flow { Name = "Login" }, Wait("Open"), find, failed, end, Under(end, Find("Find the close button")), Wait("Never"));
            _workers.Fails("Find the welcome");
            _workers.Fails("Find the close button");

            (await ExecuteAsync(flowId)).ShouldBe(ExecutionStatusEnum.FAILED);

            Started().ShouldBe(["Open", "Find the welcome", "End", "Find the close button"]);
            ExecutionRows().ShouldHaveSingleItem().ErrorFlowStepId.ShouldBe(find.Id);
            Ended()!.FlowStepId.ShouldBe(find.Id);
        }

        // As when it looks for an error that should not be there.
        [Fact]
        public async Task A_test_that_passes_because_a_check_failed_has_none_to_say()
        {
            FlowStep find = Find("Find an error");
            FlowStep failed = FailureOf(find);
            int flowId = _database.SaveFlow(new Flow { Name = "Login" }, find, failed, Under(failed, End(isSuccess: true)));
            _workers.Fails("Find an error");

            (await ExecuteAsync(flowId)).ShouldBe(ExecutionStatusEnum.COMPLETED);

            ExecutionRows().ShouldHaveSingleItem().ErrorFlowStepId.ShouldBeNull();
            Ended()!.FlowStepId.ShouldBeNull();
        }

        [Fact]
        public async Task A_crash_in_the_cleanup_of_a_failed_test_is_what_is_said()
        {
            FlowStep find = Find("Find the welcome");
            FlowStep failed = FailureOf(find);
            FlowStep end = Under(failed, End(isSuccess: false));
            FlowStep close = Under(end, Wait("Close"));
            int flowId = _database.SaveFlow(new Flow { Name = "Login" }, find, failed, end, close);
            _workers.Fails("Find the welcome");
            _workers.Does("Close", ct => throw new InvalidOperationException("The window went away."));

            (await ExecuteAsync(flowId)).ShouldBe(ExecutionStatusEnum.ERRORED);

            ExecutionRows().ShouldHaveSingleItem().ErrorFlowStepId.ShouldBe(close.Id);
            Ended()!.FlowStepId.ShouldBe(close.Id);
        }

        // Never broadcast, so it is on no execution's history either.
        [Fact]
        public async Task A_disabled_step_and_everything_under_it_are_skipped_and_the_next_step_is_executed()
        {
            FlowStep loop = new FlowStep { Name = "Disabled loop", FlowStepType = FlowStepTypeEnum.LOOP, LoopCount = 1, IsDisabled = true };
            FlowStep leaf = Wait("Disabled leaf");
            leaf.IsDisabled = true;

            int flowId = _database.SaveFlow(new Flow { Name = "Login" }, Wait("Before"), loop, Under(loop, Wait("Under it")), leaf, Wait("After"));

            await ExecuteAsync(flowId);

            Started().ShouldBe(["Before", "After"]);
        }

        [Fact]
        public async Task A_disabled_End_Execution_decides_nothing()
        {
            FlowStep end = new FlowStep { Name = "End", FlowStepType = FlowStepTypeEnum.END_EXECUTION, EndExecutionAsSuccess = false, IsDisabled = true };
            int flowId = _database.SaveFlow(new Flow { Name = "Login" }, end, Wait("After"));

            (await ExecuteAsync(flowId)).ShouldBe(ExecutionStatusEnum.COMPLETED);
            Started().ShouldBe(["After"]);
        }

        [Fact]
        public async Task Each_step_is_broadcast_as_it_starts_and_finishes_then_the_end_and_the_row_agrees()
        {
            int flowId = _database.SaveFlow(new Flow { Name = "Login" }, Wait("First"), Wait("Second"));

            await ExecuteAsync(flowId);

            Events().Select(x => (x.Type, x.Name)).ShouldBe(
            [
                (ExecutionEventTypeEnum.STEP_STARTED, "First"),
                (ExecutionEventTypeEnum.STEP_FINISHED, "First"),
                (ExecutionEventTypeEnum.STEP_STARTED, "Second"),
                (ExecutionEventTypeEnum.STEP_FINISHED, "Second"),
                (ExecutionEventTypeEnum.EXECUTION_ENDED, string.Empty),
            ]);

            Execution row = ExecutionRows().ShouldHaveSingleItem();
            row.Status.ShouldBe(ExecutionStatusEnum.COMPLETED);
            row.StepCount.ShouldBe(2);
            row.CompletedAt.ShouldNotBeNull();
            row.ErrorFlowStepId.ShouldBeNull();
        }

        [Fact]
        public async Task A_worker_that_throws_errors_the_execution_on_its_step()
        {
            FlowStep broken = Wait("Broken");
            int flowId = _database.SaveFlow(new Flow { Name = "Login" }, Wait("First"), broken, Wait("Never"));
            _workers.Does("Broken", ct => throw new InvalidOperationException("The screen went away."));

            (await ExecuteAsync(flowId)).ShouldBe(ExecutionStatusEnum.ERRORED);

            Started().ShouldBe(["First", "Broken"]);
            Execution row = ExecutionRows().ShouldHaveSingleItem();
            row.Status.ShouldBe(ExecutionStatusEnum.ERRORED);
            row.ErrorFlowStepId.ShouldBe(broken.Id);
            row.ErrorMessage.ShouldBe("The screen went away.");
        }

        // A release under the failed step is never reached, and Ctrl would stay down on the machine.
        [Fact]
        public async Task What_a_step_left_held_is_let_go_of_as_the_execution_ends()
        {
            int flowId = _database.SaveFlow(new Flow { Name = "Login" }, Wait("Broken"));
            _workers.Does("Broken", ct => throw new InvalidOperationException("The screen went away."));

            (await ExecuteAsync(flowId)).ShouldBe(ExecutionStatusEnum.ERRORED);

            _keyboard.Actions.ShouldBe(["release everything held"]);
            _mouse.Actions.ShouldBe(["release everything held"]);
        }

        [Fact]
        public async Task A_key_that_stays_down_does_not_keep_a_button_down()
        {
            int flowId = _database.SaveFlow(new Flow { Name = "Login" }, Wait("Fine"));
            _keyboard.CannotRelease = "Desktop control is off.";

            (await ExecuteAsync(flowId)).ShouldBe(ExecutionStatusEnum.COMPLETED);

            _mouse.Actions.ShouldBe(["release everything held"]);
        }

        [Fact]
        public async Task Stop_during_a_step_ends_the_execution_as_stopped_not_errored()
        {
            int flowId = _database.SaveFlow(new Flow { Name = "Login" }, Wait("Slow"), Wait("Never"));
            TaskCompletionSource started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _workers.Does("Slow", async ct =>
            {
                started.TrySetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, ct);
                return ExecutionStep.Success();
            });

            ExecutionEngine engine = Engine();
            await engine.StartAsync(new ExecutionStartDto { FlowId = flowId }, Ct);
            await started.Task.WaitAsync(TIMEOUT, Ct);

            engine.Stop();
            await engine.Completion.WaitAsync(TIMEOUT, Ct);

            Started().ShouldBe(["Slow"]);
            Execution row = ExecutionRows().ShouldHaveSingleItem();
            row.Status.ShouldBe(ExecutionStatusEnum.STOPPED);
            row.ErrorFlowStepId.ShouldBeNull();
            engine.IsExecuting.ShouldBeFalse();
        }

        [Fact]
        public async Task A_stopped_execution_keeps_the_count_of_the_steps_it_executed()
        {
            int flowId = _database.SaveFlow(new Flow { Name = "Login" }, Wait("First"), Wait("Second"), Wait("Slow"), Wait("Never"));
            TaskCompletionSource started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _workers.Does("Slow", async ct =>
            {
                started.TrySetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, ct);
                return ExecutionStep.Success();
            });

            ExecutionEngine engine = Engine();
            await engine.StartAsync(new ExecutionStartDto { FlowId = flowId }, Ct);
            await started.Task.WaitAsync(TIMEOUT, Ct);
            engine.GetState().StepCount.ShouldBe(2);

            engine.Stop();
            await engine.Completion.WaitAsync(TIMEOUT, Ct);

            Execution row = ExecutionRows().ShouldHaveSingleItem();
            row.Status.ShouldBe(ExecutionStatusEnum.STOPPED);
            row.StepCount.ShouldBe(2);
        }

        [Fact]
        public async Task An_errored_execution_keeps_the_count_of_the_steps_it_executed()
        {
            int flowId = _database.SaveFlow(new Flow { Name = "Login" }, Wait("First"), Wait("Broken"), Wait("Never"));
            _workers.Does("Broken", ct => throw new InvalidOperationException("The screen went away."));

            (await ExecuteAsync(flowId)).ShouldBe(ExecutionStatusEnum.ERRORED);

            ExecutionRows().ShouldHaveSingleItem().StepCount.ShouldBe(1);
        }


        // ================================================================
        // The state
        // ================================================================

        [Fact]
        public async Task The_state_says_which_execution_it_is_and_how_far_it_got_and_keeps_it_after_the_end()
        {
            FlowStep second = Wait("Second");
            int flowId = _database.SaveFlow(new Flow { Name = "Login" }, Wait("First"), second);

            ExecutionEngine engine = Engine();
            int executionId = await engine.StartAsync(new ExecutionStartDto { FlowId = flowId, Breakpoints = [second.Id] }, Ct);
            await _broadcast.SentAsync(PausedAt(second)).WaitAsync(TIMEOUT, Ct);

            ExecutionStateDto held = engine.GetState();
            held.State.ShouldBe(EngineStateEnum.PAUSED);
            held.IsExecuting.ShouldBeTrue();
            held.ExecutionId.ShouldBe(executionId);
            held.FlowId.ShouldBe(flowId);
            held.StepCount.ShouldBe(1);

            engine.Stop();
            await engine.Completion.WaitAsync(TIMEOUT, Ct);

            ExecutionStateDto ended = engine.GetState();
            ended.State.ShouldBe(EngineStateEnum.FINISHED);
            ended.IsExecuting.ShouldBeFalse();
            ended.ExecutionId.ShouldBe(executionId);
            ended.StepCount.ShouldBe(1);
        }


        // ================================================================
        // One at a time
        // ================================================================

        [Fact]
        public async Task A_second_start_is_refused_while_one_is_going()
        {
            FlowStep first = Wait("First");
            int flowId = _database.SaveFlow(new Flow { Name = "Login" }, first);
            ExecutionEngine engine = await HeldAtAsync(flowId, first);

            await Should.ThrowAsync<InvalidOperationException>(() => engine.StartAsync(new ExecutionStartDto { FlowId = flowId }, Ct));

            engine.Stop();
            await engine.Completion.WaitAsync(TIMEOUT, Ct);

            ExecutionRows().ShouldHaveSingleItem().Status.ShouldBe(ExecutionStatusEnum.STOPPED);
        }

        // The flow is read before the claim, so a refused one has its steps and inputs read too, and
        // must not put them where the execution going keeps its own.
        [Fact]
        public async Task A_refused_start_leaves_the_steps_and_inputs_of_the_execution_going_alone()
        {
            FlowStep first = Wait("First");
            Flow going = new Flow { Name = "Going", FlowInputs = [new FlowInput { Name = "site", DefaultValue = "going.example.com" }] };
            int flowId = _database.SaveFlow(going, first, new FlowStep { Name = "Type", FlowStepType = FlowStepTypeEnum.KEYBOARD_INPUT, KeyboardInputText = "{{site}}" });

            Flow refused = new Flow { Name = "Refused", FlowInputs = [new FlowInput { Name = "site", DefaultValue = "refused.example.com" }] };
            int otherFlowId = _database.SaveFlow(refused, new FlowStep { Name = "Type", FlowStepType = FlowStepTypeEnum.KEYBOARD_INPUT, KeyboardInputText = "{{site}}" });

            ExecutionEngine engine = await HeldAtAsync(flowId, first);

            await Should.ThrowAsync<InvalidOperationException>(() => engine.StartAsync(new ExecutionStartDto { FlowId = otherFlowId }, Ct));
            engine.IsExecutingFlow(otherFlowId).ShouldBeFalse();
            engine.IsExecutingFlow(flowId).ShouldBeTrue();

            engine.Continue();
            await engine.Completion.WaitAsync(TIMEOUT, Ct);

            _workers.Typed.ShouldBe(["going.example.com"]);
        }

        // Once the engine is claimed, it is given back if the Execution row cannot be written.
        [Fact]
        public async Task A_start_whose_history_cannot_be_written_leaves_the_engine_free()
        {
            ExecutionEngine engine = Engine();

            Exception? thrown = await Record.ExceptionAsync(() => engine.StartAsync(new ExecutionStartDto { FlowId = 999 }, Ct));

            thrown.ShouldNotBeNull();
            engine.IsExecuting.ShouldBeFalse();

            int flowId = _database.SaveFlow(new Flow { Name = "Login" }, Wait());
            await engine.StartAsync(new ExecutionStartDto { FlowId = flowId }, Ct);
            await engine.Completion.WaitAsync(TIMEOUT, Ct);

            Ended()!.Status.ShouldBe(ExecutionStatusEnum.COMPLETED);
        }

        [Fact]
        public async Task A_start_that_fails_before_the_walk_leaves_the_engine_free()
        {
            int flowId = _database.SaveFlow(new Flow { Name = "Login" }, Wait());
            ExecutionEngine engine = Engine();
            using CancellationTokenSource cancelled = new CancellationTokenSource();
            await cancelled.CancelAsync();

            Exception? thrown = await Record.ExceptionAsync(() => engine.StartAsync(new ExecutionStartDto { FlowId = flowId }, cancelled.Token));

            thrown.ShouldBeAssignableTo<OperationCanceledException>();
            engine.IsExecuting.ShouldBeFalse();

            await engine.StartAsync(new ExecutionStartDto { FlowId = flowId }, Ct);
            await engine.Completion.WaitAsync(TIMEOUT, Ct);

            Ended()!.Status.ShouldBe(ExecutionStatusEnum.COMPLETED);
        }


        // The engine lets go only once the history is written, so a start can no longer reset it under
        // the execution still closing. Until the end has reached the page, a start is refused.
        [Fact]
        public async Task The_engine_lets_go_once_the_history_is_written_and_takes_a_start_once_the_end_is_sent()
        {
            int flowId = _database.SaveFlow(new Flow { Name = "Login" }, Wait());
            _broadcast.HoldAt(IsEnd);

            ExecutionEngine engine = Engine();
            await engine.StartAsync(new ExecutionStartDto { FlowId = flowId }, Ct);
            await _broadcast.SentAsync(IsEnd).WaitAsync(TIMEOUT, Ct);

            engine.IsExecuting.ShouldBeFalse();
            ExecutionRows().ShouldHaveSingleItem().Status.ShouldBe(ExecutionStatusEnum.COMPLETED);

            InvalidOperationException refused = await Should.ThrowAsync<InvalidOperationException>(() => engine.StartAsync(new ExecutionStartDto { FlowId = flowId }, Ct));
            refused.Message.ShouldContain("still finishing");

            _broadcast.Release();
            await engine.Completion.WaitAsync(TIMEOUT, Ct);

            await engine.StartAsync(new ExecutionStartDto { FlowId = flowId }, Ct);
            await engine.Completion.WaitAsync(TIMEOUT, Ct);

            ExecutionRows().Count.ShouldBe(2);
            ExecutionRows().ShouldAllBe(x => x.Status == ExecutionStatusEnum.COMPLETED);
        }


        // ================================================================
        // The commands
        // ================================================================

        // A Pause landing as an execution ended used to write over FINISHED, and every later start
        // was refused until the app restarted.
        [Fact]
        public async Task A_command_after_the_end_is_refused_and_leaves_the_engine_free()
        {
            int flowId = _database.SaveFlow(new Flow { Name = "Login" }, Wait());
            ExecutionEngine engine = Engine();
            await engine.StartAsync(new ExecutionStartDto { FlowId = flowId }, Ct);
            await engine.Completion.WaitAsync(TIMEOUT, Ct);

            engine.Pause().ShouldBeFalse();
            engine.Continue().ShouldBeFalse();
            engine.StepInto().ShouldBeFalse();
            engine.StepOver().ShouldBeFalse();
            engine.Stop().ShouldBeFalse();
            engine.IsExecuting.ShouldBeFalse();

            await engine.StartAsync(new ExecutionStartDto { FlowId = flowId }, Ct);
            await engine.Completion.WaitAsync(TIMEOUT, Ct);

            ExecutionRows().Count.ShouldBe(2);
        }

        [Fact]
        public async Task Each_command_applies_only_in_the_states_its_button_is_on_in()
        {
            int flowId = _database.SaveFlow(new Flow { Name = "Login" }, Wait("Slow"));
            ExecutionEngine engine = Slow(out TaskCompletionSource started);
            await engine.StartAsync(new ExecutionStartDto { FlowId = flowId }, Ct);
            await started.Task.WaitAsync(TIMEOUT, Ct);

            engine.Continue().ShouldBeFalse();
            engine.StepInto().ShouldBeFalse();
            engine.StepOver().ShouldBeFalse();

            engine.Pause().ShouldBeTrue();
            engine.Pause().ShouldBeFalse();

            engine.Stop().ShouldBeTrue();
            engine.Stop().ShouldBeFalse();

            await engine.Completion.WaitAsync(TIMEOUT, Ct);
            Ended()!.Status.ShouldBe(ExecutionStatusEnum.STOPPED);
        }

        // From the key as from the button, so the page can say so while the history is written.
        [Fact]
        public async Task Stop_is_broadcast_at_once_and_ahead_of_the_end()
        {
            int flowId = _database.SaveFlow(new Flow { Name = "Login" }, Wait("Slow"));
            TaskCompletionSource started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            List<ExecutionEventTypeEnum> saidByThen = new List<ExecutionEventTypeEnum>();
            _workers.Does("Slow", async ct =>
            {
                Task waiting = Task.Delay(Timeout.InfiniteTimeSpan, ct);

                // Registered last, so called first: nothing has ended yet.
                ct.Register(() => saidByThen.AddRange(Events().Select(x => x.Type)));

                started.TrySetResult();
                await waiting;
                return ExecutionStep.Success();
            });

            ExecutionEngine engine = Engine();
            await engine.StartAsync(new ExecutionStartDto { FlowId = flowId }, Ct);
            await started.Task.WaitAsync(TIMEOUT, Ct);

            engine.Stop();
            saidByThen.ShouldBe([ExecutionEventTypeEnum.STEP_STARTED, ExecutionEventTypeEnum.STOPPING]);

            await engine.Completion.WaitAsync(TIMEOUT, Ct);
            Events().Select(x => x.Type).ShouldBe([ExecutionEventTypeEnum.STEP_STARTED, ExecutionEventTypeEnum.STOPPING, ExecutionEventTypeEnum.EXECUTION_ENDED]);
        }


        // ================================================================
        // FIND_ALL
        // ================================================================

        [Fact]
        public async Task A_find_all_search_executes_once_and_serves_each_further_hit_as_a_step_of_its_own()
        {
            FlowStep find = FindAll("Find all");
            FlowStep found = SuccessOf(find);
            int flowId = _database.SaveFlow(new Flow { Name = "Login" }, find, found, Under(found, Wait("Click")), Wait("After"));
            _workers.Finds("Find all", new Point(10, 10), new Point(20, 10), new Point(30, 10));
            _workers.ReadsLocationOf("Click", "Find all");

            (await ExecuteAsync(flowId)).ShouldBe(ExecutionStatusEnum.COMPLETED);

            _workers.Executed.ShouldBe(["Find all", "Click", "Click", "Click", "After"]);
            _workers.Locations.ShouldBe([new Point(10, 10), new Point(20, 10), new Point(30, 10)]);
            Events()
                .Where(x => x.Type == ExecutionEventTypeEnum.STEP_FINISHED && x.Name == "Find all")
                .Select(x => x.MatchIndex)
                .ShouldBe([0, 1, 2]);
            ExecutionRows().ShouldHaveSingleItem().StepCount.ShouldBe(7);
        }

        // As a breakpoint on a loop holds on every pass.
        [Fact]
        public async Task A_breakpoint_on_a_find_all_search_holds_before_each_of_its_hits()
        {
            FlowStep find = FindAll("Find all");
            FlowStep found = SuccessOf(find);
            int flowId = _database.SaveFlow(new Flow { Name = "Login" }, find, found, Under(found, Wait("Click")));
            _workers.Finds("Find all", new Point(10, 10), new Point(20, 10), new Point(30, 10));

            ExecutionEngine engine = await HeldAtAsync(flowId, find);

            engine.Continue();
            await PausedAtAsync(find, 2).WaitAsync(TIMEOUT, Ct);
            Started().ShouldBe(["Find all", "Click"]);

            engine.Continue();
            await PausedAtAsync(find, 3).WaitAsync(TIMEOUT, Ct);

            engine.Continue();
            await engine.Completion.WaitAsync(TIMEOUT, Ct);

            Started().ShouldBe(["Find all", "Click", "Find all", "Click", "Find all", "Click"]);
            _workers.Executed.ShouldBe(["Find all", "Click", "Click", "Click"]);
        }


        // ================================================================
        // The debugger
        // ================================================================

        [Fact]
        public async Task A_breakpoint_holds_the_walk_until_Continue()
        {
            FlowStep second = Wait("Second");
            int flowId = _database.SaveFlow(new Flow { Name = "Login" }, Wait("First"), second);

            ExecutionEngine engine = await HeldAtAsync(flowId, second);

            Started().ShouldBe(["First"]);
            engine.Completion.IsCompleted.ShouldBeFalse();

            engine.Continue();
            await engine.Completion.WaitAsync(TIMEOUT, Ct);

            Started().ShouldBe(["First", "Second"]);
            Ended()!.Status.ShouldBe(ExecutionStatusEnum.COMPLETED);
        }

        [Fact]
        public async Task Step_Into_executes_one_step_and_holds_at_the_next()
        {
            FlowStep first = Wait("First");
            FlowStep second = Wait("Second");
            int flowId = _database.SaveFlow(new Flow { Name = "Login" }, first, second, Wait("Third"));

            ExecutionEngine engine = await HeldAtAsync(flowId, first);

            engine.StepInto();
            await _broadcast.SentAsync(PausedAt(second)).WaitAsync(TIMEOUT, Ct);

            Started().ShouldBe(["First"]);

            engine.Continue();
            await engine.Completion.WaitAsync(TIMEOUT, Ct);

            Started().ShouldBe(["First", "Second", "Third"]);
        }

        [Fact]
        public async Task Step_Over_executes_what_is_under_the_step_and_holds_after_it()
        {
            FlowStep loop = new FlowStep { Name = "Loop", FlowStepType = FlowStepTypeEnum.LOOP, LoopCount = 1 };
            FlowStep after = Wait("After");
            int flowId = _database.SaveFlow(new Flow { Name = "Login" }, loop, Under(loop, Wait("Inside 1")), Under(loop, Wait("Inside 2")), after);

            ExecutionEngine engine = await HeldAtAsync(flowId, loop);

            engine.StepOver();
            await _broadcast.SentAsync(PausedAt(after)).WaitAsync(TIMEOUT, Ct);

            Started().ShouldBe(["Loop", "Inside 1", "Inside 2"]);

            engine.Continue();
            await engine.Completion.WaitAsync(TIMEOUT, Ct);
        }

        // What every debugger does: a breakpoint wins over the step being stepped past.
        [Fact]
        public async Task A_breakpoint_inside_a_stepped_over_subtree_still_holds_there()
        {
            FlowStep loop = new FlowStep { Name = "Loop", FlowStepType = FlowStepTypeEnum.LOOP, LoopCount = 1 };
            FlowStep inside = Under(loop, Wait("Inside 2"));
            int flowId = _database.SaveFlow(new Flow { Name = "Login" }, loop, Under(loop, Wait("Inside 1")), inside, Wait("After"));

            ExecutionEngine engine = await HeldAtAsync(flowId, loop, inside);

            engine.StepOver();
            await _broadcast.SentAsync(PausedAt(inside)).WaitAsync(TIMEOUT, Ct);

            Started().ShouldBe(["Loop", "Inside 1"]);

            engine.Continue();
            await engine.Completion.WaitAsync(TIMEOUT, Ct);

            Started().ShouldBe(["Loop", "Inside 1", "Inside 2", "After"]);
        }

        [Fact]
        public async Task Stop_while_held_ends_the_execution_as_stopped()
        {
            FlowStep first = Wait("First");
            int flowId = _database.SaveFlow(new Flow { Name = "Login" }, first);

            ExecutionEngine engine = await HeldAtAsync(flowId, first);

            engine.Stop();
            await engine.Completion.WaitAsync(TIMEOUT, Ct);

            Started().ShouldBeEmpty();
            Ended()!.Status.ShouldBe(ExecutionStatusEnum.STOPPED);
        }


        // Every step passes and does nothing, unless a test says what a step of that name does.
        private sealed class ScriptedWorkers : IStepWorkerFactory, IStepWorker
        {
            private readonly Dictionary<string, Func<CancellationToken, Task<ExecutionStep>>> _byName = new Dictionary<string, Func<CancellationToken, Task<ExecutionStep>>>();

            private readonly Dictionary<string, IReadOnlyList<Point>> _hitsByName = new Dictionary<string, IReadOnlyList<Point>>();
            private readonly Dictionary<string, string> _readsByName = new Dictionary<string, string>();

            /// <summary>What each Type step would have typed, its names filled in.</summary>
            public List<string> Typed { get; } = new List<string>();

            /// <summary>Every step a worker was asked to execute, by name.</summary>
            public List<string> Executed { get; } = new List<string>();

            /// <summary>Where each step told to read a location found it.</summary>
            public List<Point?> Locations { get; } = new List<Point?>();

            public void Does(string stepName, Func<CancellationToken, Task<ExecutionStep>> work)
            {
                _byName[stepName] = work;
            }

            public void Fails(string stepName)
            {
                Does(stepName, ct => Task.FromResult(ExecutionStep.Failure()));
            }

            /// <summary>Makes the FIND_ALL search of that name find these, all off one screenshot.</summary>
            public void Finds(string stepName, params Point[] hits)
            {
                _hitsByName[stepName] = hits;
            }

            public void ReadsLocationOf(string stepName, string sourceName)
            {
                _readsByName[stepName] = sourceName;
            }

            public IStepWorker GetWorker(FlowStepTypeEnum flowStepType)
            {
                return this;
            }

            public Task<ExecutionStep> ExecuteAsync(FlowStep step, IEngineMemory memory, CancellationToken ct)
            {
                Executed.Add(step.Name);

                if (_readsByName.TryGetValue(step.Name, out string? sourceName))
                    Locations.Add(memory.GetStepLocationFrom(memory.StepsById.Values.First(x => x.Name == sourceName).Id));

                if (_hitsByName.TryGetValue(step.Name, out IReadOnlyList<Point>? hits))
                {
                    memory.RecordMatches(step.Id, hits);

                    ExecutionStep found = ExecutionStep.Success(hits[0]);
                    found.MatchIndex = 0;
                    found.MatchCount = hits.Count;
                    return Task.FromResult(found);
                }

                if (step.FlowStepType == FlowStepTypeEnum.KEYBOARD_INPUT)
                    Typed.Add(memory.TranslateVariables(step.KeyboardInputText).Text);

                if (_byName.TryGetValue(step.Name, out Func<CancellationToken, Task<ExecutionStep>>? work))
                    return work(ct);

                return Task.FromResult(ExecutionStep.Success());
            }
        }
    }
}
