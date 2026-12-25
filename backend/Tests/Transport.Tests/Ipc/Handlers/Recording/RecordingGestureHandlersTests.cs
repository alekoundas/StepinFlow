using Core.Enums;
using Core.Models.Dtos;
using Microsoft.Extensions.Time.Testing;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The window that asks what a Ctrl + click was for: its question, a rule tried in it, and its answer.</summary>
    public sealed class RecordingGestureHandlersTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp(new FakeTimeProvider());
        private readonly TestRecording _recording;

        public RecordingGestureHandlersTests()
        {
            _recording = new TestRecording(_app);
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task The_question_shows_where_it_was_pressed_and_what_is_there()
        {
            await _recording.StartAsync(await _recording.SetUpAsync());
            int pressIndex = await _recording.MarkCheckAsync();

            RecordingGestureDto question = await _app.CallAsync<RecordingGestureDto>("Recording.getGesture");

            (question.PressIndex, question.Gesture, question.LocationX, question.LocationY).ShouldBe((pressIndex, RecordingGestureEnum.CHECK, 500, 400));
            (question.X, question.Y, question.Width, question.Height, question.Dpi).ShouldBe((100, 100, 800, 600, 96));
            question.Image.ShouldNotBeNull();
            (question.IsElementFound, question.Element?.Text).ShouldBe((true, "Checkout"));
        }

        [Fact]
        public async Task With_nothing_asked_there_is_no_question()
        {
            (await _app.CallNullableAsync<RecordingGestureDto>("Recording.getGesture")).ShouldBeNull();
        }

        [Theory]
        [InlineData(ConditionTypeEnum.CONTAINS, "Check", null, true)]
        [InlineData(ConditionTypeEnum.EQUALS, "Check", null, false)]
        [InlineData(ConditionTypeEnum.IS_NOT_EMPTY, null, null, true)]
        [InlineData(ConditionTypeEnum.BETWEEN, "1", "5", false)]
        public async Task A_rule_is_tried_on_the_words_read_there(ConditionTypeEnum rule, string? text, string? textEnd, bool passes)
        {
            await _recording.StartAsync(await _recording.SetUpAsync());
            int pressIndex = await _recording.MarkCheckAsync();

            RecordingGestureRuleDto tried = new RecordingGestureRuleDto { PressIndex = pressIndex, ConditionType = rule, Text = text, TextEnd = textEnd };

            (await _app.CallAsync<bool>("Recording.testGestureRule", tried)).ShouldBe(passes);
        }

        [Fact]
        public async Task An_answer_is_kept_for_Review_and_the_recording_goes_on()
        {
            await _recording.StartAsync(await _recording.SetUpAsync());
            int pressIndex = await _recording.MarkCheckAsync();
            ReviewedActionDto answer = new ReviewedActionDto { Choice = ReviewChoiceEnum.CHECK_THERE, SearchBy = SearchByEnum.TEXT, SearchText = "Checkout" };

            await _app.DoAsync("Recording.decideGesture", new RecordingGestureDecisionDto { PressIndex = pressIndex, Answer = answer });
            _recording.Type("abc");
            RecordingResultDto recording = await _recording.StopAsync();

            recording.Actions.Select(x => x.Kind).ShouldBe([RecordedActionKindEnum.CHECK, RecordedActionKindEnum.TYPING]);
            ReviewedActionDto kept = recording.GestureAnswers.ShouldHaveSingleItem();
            (kept.ActionIndex, kept.Choice, kept.SearchBy, kept.SearchText).ShouldBe((0, ReviewChoiceEnum.CHECK_THERE, SearchByEnum.TEXT, "Checkout"));
        }

        [Fact]
        public async Task Left_for_Review_nothing_is_kept_and_the_recording_goes_on()
        {
            await _recording.StartAsync(await _recording.SetUpAsync());
            int pressIndex = await _recording.MarkCheckAsync();

            await _app.DoAsync("Recording.decideGesture", new RecordingGestureDecisionDto { PressIndex = pressIndex });
            _recording.Type("abc");
            RecordingResultDto recording = await _recording.StopAsync();

            recording.Actions.Count.ShouldBe(2);
            recording.GestureAnswers.ShouldBeEmpty();
        }

        // Answered twice, or resumed from the bar meanwhile.
        [Fact]
        public async Task An_answer_to_what_is_no_longer_asked_is_refused()
        {
            await _recording.StartAsync(await _recording.SetUpAsync());
            int pressIndex = await _recording.MarkCheckAsync();
            await _app.DoAsync("Recording.resume");

            (await _app.RefusedAsync("Recording.decideGesture", new RecordingGestureDecisionDto { PressIndex = pressIndex })).ShouldBe("The recording is no longer asking about that.");
        }
    }
}
