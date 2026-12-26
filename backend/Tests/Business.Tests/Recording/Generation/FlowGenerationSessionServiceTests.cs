using System.Text.Json;
using Business.Recording.Generation;
using Core.Enums;
using Core.Models.Dtos;
using DataAccess;
using Tests.Shared.Fakes;
using static Tests.Shared.TestToken;

namespace Business.Tests.Recording.Generation
{
    /// <summary>
    /// One generation or revision at a time, in the background, said by broadcast. The generation
    /// is the real one, and goes on when the test lets the model answer.
    /// </summary>
    public sealed class FlowGenerationSessionServiceTests : IAsyncDisposable
    {
        private static readonly TimeSpan PATIENCE = TimeSpan.FromSeconds(30);

        private readonly TestServices _services = new TestServices();
        private readonly InvoicesRecording _invoices;
        private readonly IFlowGenerationSessionService _session;

        public FlowGenerationSessionServiceTests()
        {
            _services.ChooseLocalModel("completion");
            _invoices = new InvoicesRecording(_services);
            _session = _services.Service<IFlowGenerationSessionService>();
        }

        public ValueTask DisposeAsync()
        {
            return _services.DisposeAsync();
        }

        private Task<ResultDto<bool>> StartAsync(int flowId)
        {
            return _session.StartAsync(flowId, _invoices.Recorded, _invoices.Reviewed, InvoicesRecording.ScreenAt);
        }

        private Task<ResultDto<bool>> ReviseAsync(int flowId)
        {
            return _session.StartRevisionAsync(new RecordingDraftRevisionDto { FlowId = flowId, Changes = "Sign out at the end." }, []);
        }

        private Task SaidAsync(Func<FlowGenerationProgressDto, bool> match)
        {
            return _services.Broadcasts.SentAsync(x => x is FlowGenerationProgressDto progress && match(progress));
        }

        private Task DoneAsync()
        {
            return SaidAsync(x => x.State == FlowGenerationStateEnum.DONE);
        }

        private List<FlowGenerationProgressDto> Progress()
        {
            lock (_services.Broadcasts.Sent)
                return _services.Broadcasts.Sent.Where(x => x.Type == BroadcastTypeEnum.FLOW_GENERATION_PROGRESS).Select(x => (FlowGenerationProgressDto)x.Payload!).ToList();
        }

        // One that did not wait would be there by now.
        private void NothingMoreIsAsked(int asked)
        {
            SpinWait.SpinUntil(() => _invoices.Asked.Count > asked, TimeSpan.FromMilliseconds(300)).ShouldBeFalse();
        }

        private List<string> StepsOf(int flowId)
        {
            using AppDbContext db = _services.Database.CreateDbContext();
            return db.FlowSteps.Where(x => x.RootId == flowId && x.Name != "").OrderBy(x => x.Id).Select(x => x.Name).ToList();
        }

        // ================================================================
        // A generation
        // ================================================================

        [Fact]
        public async Task A_generation_says_DONE_and_its_result_is_there()
        {
            int flowId = await _invoices.NewFlowAsync();
            OllamaStream answer = _services.Ollama.StartsWriting();

            (await StartAsync(flowId)).IsSuccess.ShouldBeTrue();
            await answer.AskedAsync();
            _session.GetResult().ShouldBeNull();

            await answer.WriteTextAsync(JsonSerializer.Serialize(InvoicesRecording.Named("Find the email field")));
            answer.End();
            await DoneAsync();

            _session.GetResult().ShouldNotBeNull().IsModelDraft.ShouldBeTrue();
            StepsOf(flowId).ShouldContain("Find the email field");
        }

        [Fact]
        public async Task Every_stage_is_said_in_turn_and_the_end_keeps_what_was_said_of_the_model()
        {
            int flowId = await _invoices.NewFlowAsync();
            _invoices.ModelSays(InvoicesRecording.Named("Find the email field"));

            await StartAsync(flowId);
            await DoneAsync();

            List<FlowGenerationProgressDto> progress = Progress();
            progress.Select(x => x.Stage).Distinct().ShouldBe(
            [
                FlowGenerationStageEnum.LOOKING_AT_SCREENS,
                FlowGenerationStageEnum.WRITING_DRAFT,
                FlowGenerationStageEnum.ASKING_MODEL,
                FlowGenerationStageEnum.SAVING,
                FlowGenerationStageEnum.NONE,
            ]);

            FlowGenerationProgressDto done = progress[^1];
            (done.State, done.Model, done.IsReadTextSent, done.Attempt, done.AttemptCount).ShouldBe((FlowGenerationStateEnum.DONE, TestServices.LOCAL_MODEL, true, 1, 2));
            done.ScriptLength.ShouldBe(_invoices.Asked.Single().Messages[0].Text.Length);
            done.ErrorMessage.ShouldBeNull();
        }

        [Fact]
        public async Task A_generation_that_fails_says_DONE_with_why_and_has_no_result()
        {
            (await StartAsync(99)).IsSuccess.ShouldBeTrue();
            await DoneAsync();

            Progress()[^1].ErrorMessage.ShouldBe("Nothing was saved. There is no flow 99 to export.");
            _session.GetResult().ShouldBeNull();
        }

        [Fact]
        public async Task The_next_generation_takes_the_last_one_s_result_away_as_it_starts()
        {
            int flowId = await _invoices.NewFlowAsync();
            _invoices.ModelSays(InvoicesRecording.Named("Find the email field"));
            await StartAsync(flowId);
            await DoneAsync();
            OllamaStream answer = _services.Ollama.StartsWriting();

            (await StartAsync(flowId)).IsSuccess.ShouldBeTrue();

            _session.GetResult().ShouldBeNull();
            await answer.AskedAsync();
        }

        // ================================================================
        // One at a time
        // ================================================================

        [Fact]
        public async Task A_second_start_or_revision_while_one_is_going_is_refused()
        {
            int flowId = await _invoices.NewFlowAsync();
            OllamaStream answer = _services.Ollama.StartsWriting();
            await StartAsync(flowId);
            await answer.AskedAsync();

            (await StartAsync(flowId)).ErrorMessage.ShouldBe("The flow is already being generated.");
            (await ReviseAsync(flowId)).ErrorMessage.ShouldBe("The flow is already being generated.");

            _services.Ollama.Chats.ShouldHaveSingleItem();
        }

        // Two clicks before the first progress is on the page.
        [Fact]
        public async Task Of_several_starts_at_the_same_moment_one_goes()
        {
            int flowId = await _invoices.NewFlowAsync();
            OllamaStream answer = _services.Ollama.StartsWriting();

            ResultDto<bool>[] started = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() => StartAsync(flowId), Ct)));

            started.Count(x => x.IsSuccess).ShouldBe(1);
            await answer.AskedAsync();
        }

        // ================================================================
        // A cancel
        // ================================================================

        [Fact]
        public async Task A_cancel_saves_nothing_and_says_NONE()
        {
            int flowId = await _invoices.NewFlowAsync();
            List<string> before = StepsOf(flowId);
            OllamaStream answer = _services.Ollama.StartsWriting();
            await StartAsync(flowId);
            await answer.AskedAsync();

            await _session.CancelAsync();

            List<FlowGenerationProgressDto> progress = Progress();
            progress[^1].State.ShouldBe(FlowGenerationStateEnum.NONE);
            progress.ShouldNotContain(x => x.State == FlowGenerationStateEnum.DONE);
            _session.GetResult().ShouldBeNull();
            StepsOf(flowId).ShouldBe(before);
            _services.Web.GivenUp.ShouldBe([$"POST {FakeOllama.ADDRESS}/api/chat"]);
        }

        [Fact]
        public async Task Another_can_start_after_a_cancel()
        {
            int flowId = await _invoices.NewFlowAsync();
            OllamaStream answer = _services.Ollama.StartsWriting();
            await StartAsync(flowId);
            await answer.AskedAsync();
            await _session.CancelAsync();
            _invoices.ModelSays(InvoicesRecording.Named("Find the email field"));

            (await StartAsync(flowId).WaitAsync(PATIENCE, Ct)).IsSuccess.ShouldBeTrue();
            await DoneAsync();

            StepsOf(flowId).ShouldContain("Find the email field");
        }

        // Until then it may still save, or say how far it is.
        [Fact]
        public async Task A_cancel_comes_back_once_the_generation_has_ended()
        {
            int flowId = await _invoices.NewFlowAsync();
            TaskCompletionSource reached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            using ManualResetEventSlim goOn = new ManualResetEventSlim();
            await _session.StartAsync(flowId, _invoices.Recorded, _invoices.Reviewed, x =>
            {
                reached.TrySetResult();
                goOn.Wait(PATIENCE, Ct);
                return InvoicesRecording.ScreenAt(x);
            });
            await reached.Task.WaitAsync(PATIENCE, Ct);

            Task cancelling = _session.CancelAsync();

            SpinWait.SpinUntil(() => cancelling.IsCompleted, TimeSpan.FromMilliseconds(300)).ShouldBeFalse();
            goOn.Set();
            await cancelling;
            Progress()[^1].State.ShouldBe(FlowGenerationStateEnum.NONE);
        }

        // The app does not wait for a model as it closes.
        [Fact]
        public async Task Closing_the_app_ends_the_generation()
        {
            int flowId = await _invoices.NewFlowAsync();
            OllamaStream answer = _services.Ollama.StartsWriting();
            await StartAsync(flowId);
            await answer.AskedAsync();

            ((IDisposable)_session).Dispose();

            SpinWait.SpinUntil(() => _services.Web.GivenUp.Count == 1, PATIENCE).ShouldBeTrue();
        }

        [Fact]
        public async Task A_cancel_after_the_end_takes_the_result_away()
        {
            int flowId = await _invoices.NewFlowAsync();
            _invoices.ModelSays(InvoicesRecording.Named("Find the email field"));
            await StartAsync(flowId);
            await DoneAsync();

            await _session.CancelAsync();

            _session.GetResult().ShouldBeNull();
            Progress()[^1].State.ShouldBe(FlowGenerationStateEnum.NONE);
        }

        [Fact]
        public async Task A_cancel_with_nothing_going_says_NONE()
        {
            await _session.CancelAsync();

            Progress().ShouldHaveSingleItem().State.ShouldBe(FlowGenerationStateEnum.NONE);
        }

        // ================================================================
        // A revision
        // ================================================================

        // The Check page's "Ask for changes".
        [Fact]
        public async Task A_revision_says_DONE_and_its_result_is_there()
        {
            int flowId = await _invoices.NewFlowAsync();
            _invoices.ModelRevises(script => script + "\nWait  500ms\n");

            (await ReviseAsync(flowId)).IsSuccess.ShouldBeTrue();
            await DoneAsync();

            _invoices.Asked.Single().Messages[0].Text.ShouldContain("Sign out at the end.");
            _session.GetResult().ShouldNotBeNull().IsModelDraft.ShouldBeTrue();
            _session.GetResult()!.Script.ShouldContain("500ms");
        }

        [Fact]
        public async Task A_revision_is_cancelled_as_a_generation_is()
        {
            int flowId = await _invoices.NewFlowAsync();
            OllamaStream answer = _services.Ollama.StartsWriting();
            await ReviseAsync(flowId);
            await answer.AskedAsync();
            (await StartAsync(flowId)).ErrorMessage.ShouldBe("The flow is already being generated.");

            await _session.CancelAsync();

            Progress()[^1].State.ShouldBe(FlowGenerationStateEnum.NONE);
            _session.GetResult().ShouldBeNull();
        }

        // ================================================================
        // A cloud model's request, shown before it is sent
        // ================================================================

        [Fact]
        public async Task A_request_waiting_to_be_sent_goes_once_it_is_sent()
        {
            _services.ChooseCloudModel(canSeeTheScreen: true);
            int flowId = await _invoices.NewFlowAsync();
            _invoices.ModelSays(InvoicesRecording.Named("Find the email field"));
            await StartAsync(flowId);
            await SaidAsync(x => x.Stage == FlowGenerationStageEnum.WAITING_TO_SEND);
            NothingMoreIsAsked(0);
            string shown = Progress()[^1].Request.ShouldNotBeNull();

            _session.Send().IsSuccess.ShouldBeTrue();
            await DoneAsync();

            _invoices.Asked.ShouldHaveSingleItem().Messages[0].Text.ShouldBe(shown);
        }

        [Fact]
        public async Task Send_with_no_request_waiting_is_refused()
        {
            _session.Send().ErrorMessage.ShouldBe("No request is waiting to be sent.");

            int flowId = await _invoices.NewFlowAsync();
            OllamaStream answer = _services.Ollama.StartsWriting();
            await StartAsync(flowId);
            await answer.AskedAsync();

            _session.Send().ErrorMessage.ShouldBe("No request is waiting to be sent.");
        }

        [Fact]
        public async Task A_cancel_while_the_request_waits_sends_nothing()
        {
            _services.ChooseCloudModel(canSeeTheScreen: true);
            int flowId = await _invoices.NewFlowAsync();
            await StartAsync(flowId);
            await SaidAsync(x => x.Stage == FlowGenerationStageEnum.WAITING_TO_SEND);

            await _session.CancelAsync();

            Progress()[^1].State.ShouldBe(FlowGenerationStateEnum.NONE);
            _invoices.Asked.ShouldBeEmpty();
            _session.Send().ErrorMessage.ShouldBe("No request is waiting to be sent.");
        }

        // The Send of the one before is not this one's.
        [Fact]
        public async Task A_second_request_waits_for_a_Send_of_its_own()
        {
            _services.ChooseCloudModel(canSeeTheScreen: true);
            int flowId = await _invoices.NewFlowAsync();
            _invoices.ModelSays(InvoicesRecording.Named("Find the email field"));
            await StartAsync(flowId);
            await SaidAsync(x => x.Stage == FlowGenerationStageEnum.WAITING_TO_SEND);
            _session.Send();
            await DoneAsync();
            _services.Broadcasts.Sent.Clear();

            await StartAsync(flowId);
            await SaidAsync(x => x.Stage == FlowGenerationStageEnum.WAITING_TO_SEND);

            NothingMoreIsAsked(1);
        }
    }
}
