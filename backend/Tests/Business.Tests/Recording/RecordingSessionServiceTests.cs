using System.Drawing;
using Business.AppSettings;
using Business.Recording.Elements;
using Business.Recording.Models.Session;
using Business.Recording.Screens;
using Business.Recording.Session;
using Business.Tests.Fakes;
using Core.Enums;
using Core.Enums.Business;
using Core.Models.Business;
using Core.Models.Business.AreaPointResolution;
using Core.Models.Database;
using Core.Models.Dtos;
using DataAccess;
using Microsoft.Extensions.Time.Testing;
using Tests.Shared;
using Tests.Shared.Fakes;
using static Tests.Shared.TestToken;

namespace Business.Tests.Recording
{
    /// <summary>
    /// A recording against a flow's main area. The clock stands still, so the screenshot taken at
    /// start is the only one, and it is the one from before every press.
    /// </summary>
    public sealed class RecordingSessionServiceTests : IDisposable
    {
        private const int OWN = 42;
        private const int BROWSER = 9;

        private static readonly Rectangle BOUNDS = new Rectangle(100, 100, 800, 600);
        private static readonly WindowHandle BROWSER_WINDOW = new WindowHandle(7);
        private static readonly TopLevelWindow MAIN = new TopLevelWindow(BROWSER_WINDOW, BROWSER, "Swag Labs");
        private static readonly TopLevelWindow STEPINFLOW = new TopLevelWindow(new WindowHandle(1), OWN, "StepinFlow");

        private readonly TestDatabase _database = new TestDatabase();
        private readonly FakeInputListenerService _listener = new FakeInputListenerService();
        private readonly FakeScreenshotService _screenshots = new FakeScreenshotService();
        private readonly FakeImageCodecService _codec = new FakeImageCodecService();
        private readonly FakeIpcBroadcastService _broadcast = new FakeIpcBroadcastService();
        private readonly FakeWindowService _windows = new FakeWindowService();
        private readonly FakeAreaPointResolver _resolver = new FakeAreaPointResolver();
        private readonly FakeTimeProvider _clock = new FakeTimeProvider(new DateTimeOffset(2026, 10, 9, 12, 0, 0, TimeSpan.Zero));
        private readonly FakeOcrService _ocr = new FakeOcrService();
        private readonly FakeAccessibleElementService _accessibility = new FakeAccessibleElementService();
        private readonly FakeElementLocator _locator = new FakeElementLocator();
        private readonly RecordingSessionService _session;

        public RecordingSessionServiceTests()
        {
            ClickedElementFinder finder = new ClickedElementFinder(_locator, new FakeOcrService().Reads("Checkout"), _codec, new FakeImageMatchService());
            ClickedElementGrouper grouper = new ClickedElementGrouper(new FakeImageMatchService(), _codec);
            RecordedScreenReader screens = new RecordedScreenReader(_ocr, _codec);
            _session = new RecordingSessionService(_listener, _screenshots, _codec, new AppSettingService(_database), _broadcast, _windows, _resolver, finder, grouper, screens, _accessibility, _database, _clock);

            _resolver.AreasByName["Browser"] = AreaResolution.Ok(BOUNDS, BROWSER_WINDOW, dpi: 120);
            _windows.With(BROWSER_WINDOW, "chrome", "Swag Labs", BOUNDS, BROWSER);
            _windows.Pointed = MAIN;
            _windows.InFront = MAIN;
        }

        public void Dispose()
        {
            _session.Dispose();
            _database.Dispose();
        }

        private int NewFlow(bool withMainArea)
        {
            FlowArea browser = new FlowArea { Name = "Browser", Type = FlowAreaTypeEnum.APPLICATION, ProcessName = "chrome.exe", IsMain = withMainArea };

            return _database.SaveFlow(new Flow { Name = "Recorded", FlowAreas = [browser] });
        }

        // What the setup's "Also add a step that resizes the window" writes.
        private void AddResize(int flowId, int width, int height)
        {
            using AppDbContext db = _database.CreateDbContext();

            int mainAreaId = db.FlowAreas.Single(x => x.FlowId == flowId && x.IsMain).Id;
            db.FlowSteps.Add(new FlowStep { RootId = flowId, FlowId = flowId, Name = "Resize Browser", FlowStepType = FlowStepTypeEnum.WINDOW_RESIZE, FlowAreaId = mainAreaId, WindowWidth = width, WindowHeight = height });
            db.SaveChanges();
        }

        private void Raise(RecordedInputTypeEnum type, int x = 500, int y = 400)
        {
            _listener.Raise(new RecordedInput
            {
                Type = type,
                PhysicalX = x,
                PhysicalY = y,
                CursorButtonType = CursorButtonTypeEnum.LEFT_BUTTON,
                KeyCode = KeyCodeEnum.A,
                CreatedOn = _clock.GetLocalNow().DateTime,
            });
        }

        // A key as the hook names it, which is how a hotkey is stored.
        private void RaiseKey(RecordedInputTypeEnum type, KeyCodeEnum key, string name)
        {
            _listener.Raise(new RecordedInput
            {
                Type = type,
                KeyCode = key,
                KeyChar = name,
                CreatedOn = _clock.GetLocalNow().DateTime,
            });
        }

        private void Type(KeyCodeEnum key, string name, string character)
        {
            RaiseKey(RecordedInputTypeEnum.KEY_DOWN, key, name);
            _listener.Raise(new RecordedInput { Type = RecordedInputTypeEnum.KEY_TYPED, KeyCode = key, TypedCharacter = character, CreatedOn = _clock.GetLocalNow().DateTime });
            RaiseKey(RecordedInputTypeEnum.KEY_UP, key, name);
        }

        // A word OCR read on the screenshot, one engine line per line number.
        private static OcrWord Word(string text, int line)
        {
            return new OcrWord { Text = text, Bounds = new Rectangle(10, 10 + line * 30, text.Length * 8, 14), LineIndex = line };
        }

        // The stop key stops on a thread of its own, so the hook is never held up.
        private static async Task WaitUntilAsync(Func<bool> condition)
        {
            using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(Ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));

            while (!condition())
                await Task.Delay(10, timeout.Token);
        }

        // What every window was last told.
        private RecordingProgressDto LastProgress()
        {
            lock (_broadcast.Sent)
                return (RecordingProgressDto)_broadcast.Sent.Last(x => x.Payload is RecordingProgressDto).Payload!;
        }

        private List<RecordingProgressDto> AllProgress()
        {
            lock (_broadcast.Sent)
                return _broadcast.Sent.Select(x => x.Payload).OfType<RecordingProgressDto>().ToList();
        }

        // A stop works the recording through in the background.
        private async Task<RecordingResultDto> WaitUntilReadyAsync()
        {
            await WaitUntilAsync(() => LastProgress().State == RecordingStateEnum.READY);
            return _session.GetResult().ShouldNotBeNull();
        }

        // ================================================================
        // Starting
        // ================================================================

        // Otherwise the Stop click, and anything typed into StepinFlow, would be recorded.
        [Fact]
        public async Task Without_StepinFlow_s_own_process_nothing_is_recorded()
        {
            ResultDto<bool> started = await _session.StartAsync(NewFlow(withMainArea: true), 0, Ct);

            started.IsSuccess.ShouldBeFalse();
            _listener.IsRecording.ShouldBeFalse();
        }

        [Fact]
        public async Task A_flow_with_no_main_area_is_not_recorded()
        {
            ResultDto<bool> started = await _session.StartAsync(NewFlow(withMainArea: false), OWN, Ct);

            started.IsSuccess.ShouldBeFalse();
            _session.IsRecording.ShouldBeFalse();
            _listener.IsRecording.ShouldBeFalse();
        }

        // As on a Linux desktop that does not say which layout is active: every letter would be a press.
        [Fact]
        public async Task A_listener_that_refuses_says_why_and_nothing_is_recorded()
        {
            _listener.WhyNot = "What you type cannot be recorded: the desktop did not say.";

            ResultDto<bool> started = await _session.StartAsync(NewFlow(withMainArea: true), OWN, Ct);

            started.ErrorMessage.ShouldBe(_listener.WhyNot);
            _session.IsRecording.ShouldBeFalse();
        }

        // The tester may have changed the size while arranging their windows.
        [Fact]
        public async Task A_flow_that_resizes_its_main_window_is_recorded_at_that_size()
        {
            int flowId = NewFlow(withMainArea: true);
            AddResize(flowId, 1280, 720);

            (await _session.StartAsync(flowId, OWN, Ct)).IsSuccess.ShouldBeTrue();

            _windows.Actions.ShouldBe(["resize 1280x720 inside"]);
        }

        [Fact]
        public async Task A_main_window_that_keeps_another_size_is_not_recorded()
        {
            int flowId = NewFlow(withMainArea: true);
            AddResize(flowId, 1280, 720);
            _windows.Place(BROWSER_WINDOW, new Rectangle(0, 0, 1920, 1080));
            _windows.KeepsItsSize = true;

            ResultDto<bool> started = await _session.StartAsync(flowId, OWN, Ct);

            started.ErrorMessage.ShouldNotBeNull().ShouldStartWith("The window's inside stayed 1920 x 1080 rather than 1280 x 720.");
            _session.IsRecording.ShouldBeFalse();
        }

        // A sign-in on another site is still the page being recorded.
        [Fact]
        public async Task A_website_s_tab_is_followed_in_its_window_once_its_page_leaves_the_address()
        {
            int flowId = NewFlow(withMainArea: true);
            using (AppDbContext db = _database.CreateDbContext())
            {
                FlowArea area = db.FlowAreas.Single(x => x.FlowId == flowId);
                area.Type = FlowAreaTypeEnum.BROWSER_TAB;
                area.TabAddress = "shop.example.com";
                db.SaveChanges();
            }

            (await _session.StartAsync(flowId, OWN, Ct)).IsSuccess.ShouldBeTrue();

            Rectangle signIn = new Rectangle(100, 180, 800, 520);
            _resolver.AreasByName.Clear();
            _resolver.TabPages[BROWSER_WINDOW] = AreaResolution.Ok(signIn, BROWSER_WINDOW);

            await WaitUntilAsync(() =>
            {
                _clock.Advance(TimeSpan.FromMilliseconds(250));
                return _screenshots.Captured.Count >= 2;
            });

            _screenshots.Captured[0].ShouldBe(BOUNDS);
            _screenshots.Captured.Skip(1).ShouldAllBe(x => x == signIn);
        }

        [Fact]
        public async Task A_main_window_that_is_not_open_is_named_and_nothing_is_recorded()
        {
            _resolver.AreasByName.Clear();

            ResultDto<bool> started = await _session.StartAsync(NewFlow(withMainArea: true), OWN, Ct);

            started.ErrorMessage.ShouldBe("No window matches \"Browser\".");
            _listener.IsRecording.ShouldBeFalse();
        }

        // ================================================================
        // A press
        // ================================================================

        [Fact]
        public async Task A_press_keeps_the_main_area_and_the_screenshot_from_before_it()
        {
            (await _session.StartAsync(NewFlow(withMainArea: true), OWN, Ct)).IsSuccess.ShouldBeTrue();
            _clock.Advance(TimeSpan.FromMilliseconds(10));

            Raise(RecordedInputTypeEnum.BUTTON_DOWN);
            Raise(RecordedInputTypeEnum.BUTTON_UP);
            IReadOnlyList<RecordedInput> events = await _session.StopAsync(Ct);
            await WaitUntilReadyAsync();

            events[0].Window.ShouldBe(RecordedWindowEnum.MAIN_AREA);
            events[0].HasScreenshot.ShouldBeTrue();

            RecordedPress press = _session.GetPress(0).ShouldNotBeNull();
            (press.MainAreaBounds, press.Dpi).ShouldBe((BOUNDS, 120));
            press.Screenshot.ShouldNotBeEmpty();

            // The main area, beside what the stop works out from it.
            _screenshots.Captured.ShouldBe([BOUNDS]);
            _codec.Encoded.Select(x => (x.Width, x.Height)).ShouldContain((800, 600));
        }

        [Fact]
        public async Task A_press_on_StepinFlow_is_never_recorded()
        {
            await _session.StartAsync(NewFlow(withMainArea: true), OWN, Ct);
            _windows.Pointed = STEPINFLOW;

            Raise(RecordedInputTypeEnum.BUTTON_DOWN);
            Raise(RecordedInputTypeEnum.BUTTON_UP);

            (await _session.StopAsync(Ct)).ShouldBeEmpty();
            (await WaitUntilReadyAsync()).Actions.ShouldBeEmpty();
        }

        // ================================================================
        // Pausing
        // ================================================================

        [Fact]
        public async Task A_paused_recording_keeps_nothing_until_it_resumes()
        {
            await _session.StartAsync(NewFlow(withMainArea: true), OWN, Ct);

            _session.Pause();
            Raise(RecordedInputTypeEnum.BUTTON_DOWN);
            Raise(RecordedInputTypeEnum.BUTTON_UP);
            _session.Resume();
            Raise(RecordedInputTypeEnum.KEY_DOWN);
            Raise(RecordedInputTypeEnum.KEY_UP);

            (await _session.StopAsync(Ct)).Select(x => x.Type).ShouldBe(
            [
                RecordedInputTypeEnum.RESUMED,
                RecordedInputTypeEnum.KEY_DOWN,
                RecordedInputTypeEnum.KEY_UP,
            ]);
        }

        // ================================================================
        // Gestures
        // ================================================================

        private void Gesture(RecordingGestureEnum gesture)
        {
            _listener.Raise(new RecordedInput { Type = RecordedInputTypeEnum.GESTURE, PhysicalX = 500, PhysicalY = 400, Gesture = gesture, CreatedOn = _clock.GetLocalNow().DateTime });
        }

        // Paused, a Ctrl + click is the tester's own, and the application must get it.
        [Fact]
        public async Task The_gestures_are_held_back_while_recording_and_never_while_paused()
        {
            _database.SaveSetting(AppSettingKeyEnum.RECORDING_HOTKEY_CHECK, "VcLeftControl+LEFT_BUTTON");
            _database.SaveSetting(AppSettingKeyEnum.RECORDING_HOTKEY_SUBSTITUTE, "VcLeftAlt+VcF11");

            await _session.StartAsync(NewFlow(withMainArea: true), OWN, Ct);
            _listener.HeldBack.Select(x => (x.Gesture, x.Press)).ShouldBe(
            [
                (RecordingGestureEnum.CHECK, "LEFT_BUTTON"),
                (RecordingGestureEnum.SUBSTITUTE, "VcF11"),
            ]);

            _session.Pause();
            _listener.HeldBack.ShouldBeEmpty();

            _session.Resume();
            _listener.HeldBack.Count.ShouldBe(2);

            await _session.StopAsync(Ct);
            _listener.HeldBack.ShouldBeEmpty();
        }

        [Fact]
        public async Task A_gesture_cleared_in_settings_holds_nothing_back()
        {
            _database.SaveSetting(AppSettingKeyEnum.RECORDING_HOTKEY_CHECK, string.Empty);

            await _session.StartAsync(NewFlow(withMainArea: true), OWN, Ct);

            _listener.HeldBack.ShouldHaveSingleItem().Gesture.ShouldBe(RecordingGestureEnum.SUBSTITUTE);
        }

        [Fact]
        public async Task A_check_marked_while_recording_is_kept_without_the_ctrl_held_for_it()
        {
            await _session.StartAsync(NewFlow(withMainArea: true), OWN, Ct);

            RaiseKey(RecordedInputTypeEnum.KEY_DOWN, KeyCodeEnum.LeftCtrl, "VcLeftControl");
            Gesture(RecordingGestureEnum.CHECK);
            RaiseKey(RecordedInputTypeEnum.KEY_UP, KeyCodeEnum.LeftCtrl, "VcLeftControl");

            IReadOnlyList<RecordedInput> recorded = await _session.StopAsync(Ct);

            RecordedInput check = recorded.ShouldHaveSingleItem();
            (check.Type, check.Gesture, check.HasScreenshot).ShouldBe((RecordedInputTypeEnum.GESTURE, RecordingGestureEnum.CHECK, true));
            (await WaitUntilReadyAsync()).Actions.ShouldHaveSingleItem().Kind.ShouldBe(RecordedActionKindEnum.CHECK);
        }

        // ================================================================
        // Asking at a gesture
        // ================================================================

        private async Task<RecordingGestureAskDto> AskedAsync(bool isFound = true)
        {
            await WaitUntilAsync(() => LastProgress().Asking != null && (!isFound || LastProgress().Asking!.IsElementFound));
            return LastProgress().Asking!;
        }

        [Fact]
        public async Task A_check_pauses_the_recording_and_asks_with_what_it_pressed_found_meanwhile()
        {
            await _session.StartAsync(NewFlow(withMainArea: true), OWN, Ct);

            Gesture(RecordingGestureEnum.CHECK);
            RecordingGestureAskDto asking = await AskedAsync();

            (asking.PressIndex, asking.Gesture).ShouldBe((0, RecordingGestureEnum.CHECK));
            LastProgress().State.ShouldBe(RecordingStateEnum.PAUSED);
            _listener.HeldBack.ShouldBeEmpty();

            RecordingGestureDto gesture = _session.GetGesture().ShouldNotBeNull();
            (gesture.LocationX, gesture.LocationY, gesture.X, gesture.Width, gesture.Dpi).ShouldBe((500, 400, BOUNDS.X, BOUNDS.Width, 120));
            gesture.Image.ShouldNotBeNull();
            gesture.Element.ShouldNotBeNull().Text.ShouldBe("Checkout");
        }

        // Asked of its application at the same moment, and cut by the edges it gives once it answers.
        [Fact]
        public async Task A_gesture_waits_for_what_its_application_says_it_pressed()
        {
            _locator.FoundBy = ElementFoundByEnum.FALLBACK;
            _accessibility.OnScreen.Add(new AccessibleElement { Role = "text field", Bounds = new Rectangle(400, 380, 200, 40) });
            _accessibility.AnswerMilliseconds = 100;
            await _session.StartAsync(NewFlow(withMainArea: true), OWN, Ct);

            Gesture(RecordingGestureEnum.CHECK);
            await AskedAsync();

            ClickedElementDto element = _session.GetGesture().ShouldNotBeNull().Element.ShouldNotBeNull();
            (element.X, element.Y, element.Width, element.FoundBy).ShouldBe((300, 280, 200, ElementFoundByEnum.APPLICATION));
        }

        // A notification marked instead of a click may read the words where it was marked.
        [Fact]
        public async Task A_step_that_is_not_a_click_asks_with_what_it_pressed_found_meanwhile()
        {
            await _session.StartAsync(NewFlow(withMainArea: true), OWN, Ct);

            Gesture(RecordingGestureEnum.SUBSTITUTE);
            RecordingGestureAskDto asking = await AskedAsync();

            asking.Gesture.ShouldBe(RecordingGestureEnum.SUBSTITUTE);
            _session.GetGesture().ShouldNotBeNull().Element.ShouldNotBeNull().Text.ShouldBe("Checkout");
        }

        [Fact]
        public async Task With_the_setting_off_a_gesture_is_only_marked_for_Review()
        {
            _database.SaveSetting(AppSettingKeyEnum.RECORDING_GESTURE_ASK, "false");
            await _session.StartAsync(NewFlow(withMainArea: true), OWN, Ct);

            Gesture(RecordingGestureEnum.CHECK);
            await _session.StopAsync(Ct);

            AllProgress().ShouldAllBe(x => x.Asking == null && x.State != RecordingStateEnum.PAUSED);
        }

        // The time spent answering is no wait the flow has to make: the resume marks it.
        [Fact]
        public async Task An_answer_is_kept_for_Review_and_the_recording_resumes_with_the_keyboard_given_back()
        {
            await _session.StartAsync(NewFlow(withMainArea: true), OWN, Ct);
            Gesture(RecordingGestureEnum.CHECK);
            RecordingGestureAskDto asking = await AskedAsync();
            _windows.Actions.Clear();

            ReviewedActionDto answer = new ReviewedActionDto { Choice = ReviewChoiceEnum.CHECK_GONE, NotifyOnFailure = true, DiscordBotId = 7, FailureMessage = "It stayed" };
            ResultDto<bool> decided = _session.DecideGesture(new RecordingGestureDecisionDto { PressIndex = asking.PressIndex, Answer = answer });

            decided.IsSuccess.ShouldBeTrue();
            _session.IsPaused.ShouldBeFalse();
            LastProgress().Asking.ShouldBeNull();
            _windows.Actions.ShouldBe(["focus"]);

            Raise(RecordedInputTypeEnum.BUTTON_DOWN);
            Raise(RecordedInputTypeEnum.BUTTON_UP);
            (await _session.StopAsync(Ct)).Select(x => x.Type).ShouldBe(
            [
                RecordedInputTypeEnum.GESTURE,
                RecordedInputTypeEnum.RESUMED,
                RecordedInputTypeEnum.BUTTON_DOWN,
                RecordedInputTypeEnum.BUTTON_UP,
            ]);

            RecordingResultDto result = await WaitUntilReadyAsync();
            ReviewedActionDto kept = result.GestureAnswers.ShouldHaveSingleItem();
            (kept.ActionIndex, kept.Choice, kept.DiscordBotId, kept.FailureMessage).ShouldBe((0, ReviewChoiceEnum.CHECK_GONE, (int?)7, "It stayed"));
            result.ClickedElements.Select(x => (x.ActionIndex, x.Text)).ShouldBe([(0, "Checkout"), (1, "Checkout")]);
        }

        [Fact]
        public async Task A_resume_from_the_bar_while_it_asks_leaves_the_gesture_for_Review()
        {
            await _session.StartAsync(NewFlow(withMainArea: true), OWN, Ct);
            Gesture(RecordingGestureEnum.CHECK);
            RecordingGestureAskDto asking = await AskedAsync();

            _session.Resume();
            ResultDto<bool> late = _session.DecideGesture(new RecordingGestureDecisionDto { PressIndex = asking.PressIndex, Answer = new ReviewedActionDto { Choice = ReviewChoiceEnum.CHECK_THERE } });

            late.IsSuccess.ShouldBeFalse();
            _session.GetGesture().ShouldBeNull();
            await _session.StopAsync(Ct);
            (await WaitUntilReadyAsync()).GestureAnswers.ShouldBeEmpty();
        }

        [Fact]
        public async Task A_stop_while_it_asks_leaves_the_gesture_for_Review()
        {
            await _session.StartAsync(NewFlow(withMainArea: true), OWN, Ct);
            Gesture(RecordingGestureEnum.SUBSTITUTE);
            await AskedAsync(isFound: false);

            await _session.StopAsync(Ct);

            LastProgress().Asking.ShouldBeNull();
            RecordingResultDto result = await WaitUntilReadyAsync();
            result.Actions.ShouldHaveSingleItem().Kind.ShouldBe(RecordedActionKindEnum.SUBSTITUTE);
            result.GestureAnswers.ShouldBeEmpty();
        }

        // As an execution tests it, against what was read on what the check pressed.
        [Theory]
        [InlineData(ConditionTypeEnum.CONTAINS, "check", "", true)]
        [InlineData(ConditionTypeEnum.EQUALS, "Checkout", "", true)]
        [InlineData(ConditionTypeEnum.MATCHES_REGEX, "^Check", "", true)]
        [InlineData(ConditionTypeEnum.GREATER_THAN, "1", "", false)]
        [InlineData(ConditionTypeEnum.IS_NOT_EMPTY, "", "", true)]
        public async Task A_check_s_rule_is_tested_against_the_words_read_on_what_it_pressed(ConditionTypeEnum rule, string text, string end, bool passes)
        {
            await _session.StartAsync(NewFlow(withMainArea: true), OWN, Ct);
            Gesture(RecordingGestureEnum.CHECK);
            RecordingGestureAskDto asking = await AskedAsync();

            _session.TestGestureRule(new RecordingGestureRuleDto { PressIndex = asking.PressIndex, ConditionType = rule, Text = text, TextEnd = end }).ShouldBe(passes);
        }

        // ================================================================
        // The recording bar's hotkeys
        // ================================================================

        [Fact]
        public async Task The_pause_key_pauses_and_resumes_and_is_never_recorded()
        {
            await _session.StartAsync(NewFlow(withMainArea: true), OWN, Ct);

            RaiseKey(RecordedInputTypeEnum.KEY_DOWN, KeyCodeEnum.F9, "VcF9");
            RaiseKey(RecordedInputTypeEnum.KEY_UP, KeyCodeEnum.F9, "VcF9");
            _session.IsPaused.ShouldBeTrue();
            LastProgress().State.ShouldBe(RecordingStateEnum.PAUSED);

            Raise(RecordedInputTypeEnum.BUTTON_DOWN);
            Raise(RecordedInputTypeEnum.BUTTON_UP);

            RaiseKey(RecordedInputTypeEnum.KEY_DOWN, KeyCodeEnum.F9, "VcF9");
            RaiseKey(RecordedInputTypeEnum.KEY_UP, KeyCodeEnum.F9, "VcF9");
            _session.IsPaused.ShouldBeFalse();

            (await _session.StopAsync(Ct)).Select(x => x.Type).ShouldBe([RecordedInputTypeEnum.RESUMED]);
        }

        // Paused, the tester may be getting the next part ready, which a stage can begin at.
        [Fact]
        public async Task The_stage_button_marks_where_a_stage_begins_paused_or_not()
        {
            await _session.StartAsync(NewFlow(withMainArea: true), OWN, Ct);

            _session.MarkStage();
            _session.Pause();
            _session.MarkStage();

            (await _session.StopAsync(Ct)).Select(x => x.Type).ShouldBe([RecordedInputTypeEnum.STAGE, RecordedInputTypeEnum.STAGE]);
            (await WaitUntilReadyAsync()).Actions.Select(x => x.Kind).ShouldBe([RecordedActionKindEnum.STAGE, RecordedActionKindEnum.STAGE]);
        }

        // It was the stage key.
        [Fact]
        public async Task F8_is_recorded_like_any_other_key()
        {
            await _session.StartAsync(NewFlow(withMainArea: true), OWN, Ct);

            RaiseKey(RecordedInputTypeEnum.KEY_DOWN, KeyCodeEnum.F8, "VcF8");
            RaiseKey(RecordedInputTypeEnum.KEY_UP, KeyCodeEnum.F8, "VcF8");

            (await _session.StopAsync(Ct)).Select(x => x.Type).ShouldBe([RecordedInputTypeEnum.KEY_DOWN, RecordedInputTypeEnum.KEY_UP]);
        }

        [Fact]
        public async Task The_stop_key_stops_the_recording()
        {
            await _session.StartAsync(NewFlow(withMainArea: true), OWN, Ct);

            Raise(RecordedInputTypeEnum.BUTTON_DOWN);
            Raise(RecordedInputTypeEnum.BUTTON_UP);
            RaiseKey(RecordedInputTypeEnum.KEY_DOWN, KeyCodeEnum.F10, "VcF10");
            RecordingResultDto recording = await WaitUntilReadyAsync();

            _session.IsRecording.ShouldBeFalse();
            _listener.IsRecording.ShouldBeFalse();
            recording.Actions.Select(x => x.Kind).ShouldBe([RecordedActionKindEnum.CLICK]);
        }

        // ================================================================
        // The live list
        // ================================================================

        // Typed text may be a password, so the live list counts it.
        [Fact]
        public async Task A_stop_folds_the_recording_and_counts_typed_text()
        {
            await _session.StartAsync(NewFlow(withMainArea: true), OWN, Ct);

            Type(KeyCodeEnum.H, "VcH", "h");
            Type(KeyCodeEnum.I, "VcI", "i");
            await _session.StopAsync(Ct);
            await WaitUntilReadyAsync();

            RecordingProgressDto progress = LastProgress();
            progress.ActionCount.ShouldBe(1);
            progress.RecentActions.Single().Line.ShouldBe("Typed 2 characters");
        }

        [Fact]
        public async Task A_discarded_recording_keeps_nothing()
        {
            await _session.StartAsync(NewFlow(withMainArea: true), OWN, Ct);

            Raise(RecordedInputTypeEnum.BUTTON_DOWN);
            Raise(RecordedInputTypeEnum.BUTTON_UP);
            await _session.DiscardAsync(Ct);

            _session.IsRecording.ShouldBeFalse();
            _session.GetResult().ShouldBeNull();
            _session.GetPress(0).ShouldBeNull();
            LastProgress().State.ShouldBe(RecordingStateEnum.NONE);
        }

        // ================================================================
        // After the stop
        // ================================================================

        [Fact]
        public async Task A_stop_finds_what_each_click_hit_and_says_how_far_it_has_got()
        {
            await _session.StartAsync(NewFlow(withMainArea: true), OWN, Ct);
            Raise(RecordedInputTypeEnum.BUTTON_DOWN);
            Raise(RecordedInputTypeEnum.BUTTON_UP);
            await _session.StopAsync(Ct);

            RecordingResultDto recording = await WaitUntilReadyAsync();

            ClickedElementDto found = recording.ClickedElements.ShouldHaveSingleItem();
            found.Text.ShouldBe("Checkout");
            (found.X, found.Y).ShouldBe((380, 290));

            RecordingProgressDto lastClick = AllProgress().Last(x => x.Stage == RecordingStageEnum.FINDING_ELEMENTS);
            (lastClick.StageNumber, lastClick.StageCount).ShouldBe((1, 3));
            (lastClick.StageDone, lastClick.StageTotal).ShouldBe((1, 1));

            RecordingProgressDto lastGrouped = AllProgress().Last(x => x.Stage == RecordingStageEnum.GROUPING_CLICKS);
            (lastGrouped.StageNumber, lastGrouped.StageCount).ShouldBe((2, 3));

            // The press, and the screen the recording stopped on.
            RecordingProgressDto lastRead = AllProgress().Last(x => x.Stage == RecordingStageEnum.READING_SCREENS);
            (lastRead.StageNumber, lastRead.StageCount).ShouldBe((3, 3));
            (lastRead.StageDone, lastRead.StageTotal).ShouldBe((2, 2));

            RecordingProgressDto ready = LastProgress();
            (ready.Stage, ready.StageNumber, ready.ErrorMessage).ShouldBe((RecordingStageEnum.NONE, 0, null));
        }

        [Fact]
        public async Task A_stop_reads_what_changed_on_the_screen_from_one_press_to_the_next()
        {
            _ocr.ReadsWords([Word("Login", 0)], [Word("Products", 0)]);

            await _session.StartAsync(NewFlow(withMainArea: true), OWN, Ct);
            Raise(RecordedInputTypeEnum.BUTTON_DOWN, 300, 300);
            Raise(RecordedInputTypeEnum.BUTTON_UP, 300, 300);
            _clock.Advance(TimeSpan.FromSeconds(2));
            Raise(RecordedInputTypeEnum.BUTTON_DOWN, 300, 400);
            Raise(RecordedInputTypeEnum.BUTTON_UP, 300, 400);
            await _session.StopAsync(Ct);

            RecordingResultDto recording = await WaitUntilReadyAsync();

            List<int> clicks = recording.Actions.Where(x => x.Kind == RecordedActionKindEnum.CLICK).Select(x => x.Index).ToList();
            recording.ScreenChanges.Count.ShouldBe(2);
            ScreenChangeDto change = recording.ScreenChanges[0];
            (change.ActionIndex, change.NextActionIndex).ShouldBe((clicks[0], clicks[1]));
            change.Appeared.ShouldBe(["Products"]);
            change.Gone.ShouldBe(["Login"]);
            change.IsNewScreen.ShouldBeTrue();
        }

        // What the last click did shows on no press of its own.
        [Fact]
        public async Task A_stop_keeps_the_screen_it_was_left_on_and_reads_what_the_last_click_did()
        {
            _ocr.ReadsWords([Word("Finish", 0)], [Word("Thank you for your order", 0)]);

            await _session.StartAsync(NewFlow(withMainArea: true), OWN, Ct);
            Raise(RecordedInputTypeEnum.BUTTON_DOWN, 300, 300);
            Raise(RecordedInputTypeEnum.BUTTON_UP, 300, 300);
            await _session.StopAsync(Ct);

            RecordingResultDto recording = await WaitUntilReadyAsync();

            int click = recording.Actions.Single(x => x.Kind == RecordedActionKindEnum.CLICK).Index;
            ScreenChangeDto change = recording.ScreenChanges.ShouldHaveSingleItem();
            (change.ActionIndex, change.NextActionIndex).ShouldBe((click, null));
            change.Appeared.ShouldBe(["Thank you for your order"]);
            recording.ScreenLines.ShouldBe(["Finish", "Thank you for your order"]);
        }

        [Fact]
        public async Task A_press_is_asked_of_its_application_where_it_landed()
        {
            _accessibility.OnScreen.Add(new AccessibleElement
            {
                Role = "button",
                Name = "Add to cart",
                Bounds = new Rectangle(250, 380, 100, 40),
                IsEnabled = false,
                Inside = [new AccessibleElement { Role = "document", Name = "Swag Labs" }],
            });

            await _session.StartAsync(NewFlow(withMainArea: true), OWN, Ct);
            Raise(RecordedInputTypeEnum.BUTTON_DOWN, 300, 400);
            Raise(RecordedInputTypeEnum.BUTTON_UP, 300, 400);
            await _session.StopAsync(Ct);

            RecordingResultDto recording = await WaitUntilReadyAsync();

            _accessibility.Asked.ShouldBe([new Point(300, 400)]);
            PressedElementDto pressed = recording.PressedElements.ShouldHaveSingleItem();
            pressed.ActionIndex.ShouldBe(recording.Actions.Single(x => x.Kind == RecordedActionKindEnum.CLICK).Index);
            (pressed.Role, pressed.Name, pressed.IsEnabled).ShouldBe(("button", "Add to cart", false));
            pressed.Inside.ShouldBe(["document \"Swag Labs\""]);
        }

        [Fact]
        public async Task A_click_the_model_did_not_find_is_cut_by_the_edges_its_application_gives()
        {
            _locator.FoundBy = ElementFoundByEnum.FALLBACK;
            _accessibility.OnScreen.Add(new AccessibleElement { Role = "text field", Bounds = new Rectangle(400, 380, 200, 40) });

            await _session.StartAsync(NewFlow(withMainArea: true), OWN, Ct);
            Raise(RecordedInputTypeEnum.BUTTON_DOWN);
            Raise(RecordedInputTypeEnum.BUTTON_UP);
            await _session.StopAsync(Ct);

            ClickedElementDto element = (await WaitUntilReadyAsync()).ClickedElements.ShouldHaveSingleItem();
            (element.X, element.Y, element.Width, element.FoundBy).ShouldBe((300, 280, 200, ElementFoundByEnum.APPLICATION));
        }

        // An application that draws its own pixels, a game, answers with its window.
        [Fact]
        public async Task A_press_answered_only_with_a_window_says_nothing()
        {
            _accessibility.OnScreen.Add(new AccessibleElement { Role = "pane", Name = "Firestone", Bounds = BOUNDS });

            await _session.StartAsync(NewFlow(withMainArea: true), OWN, Ct);
            Raise(RecordedInputTypeEnum.BUTTON_DOWN);
            Raise(RecordedInputTypeEnum.BUTTON_UP);
            await _session.StopAsync(Ct);

            RecordingResultDto recording = await WaitUntilReadyAsync();

            recording.PressedElements.ShouldBeEmpty();
        }

        // As Font Awesome and Material Design Icons have them.
        [Theory]
        [InlineData("\uF0C9", "")]
        [InlineData("\uF07A Cart", "Cart")]
        [InlineData("\U000F035C", "")]
        public async Task An_icon_font_s_picture_is_no_name(string name, string expected)
        {
            _accessibility.OnScreen.Add(new AccessibleElement { Role = "button", Name = name, Bounds = new Rectangle(480, 390, 40, 20) });

            await _session.StartAsync(NewFlow(withMainArea: true), OWN, Ct);
            Raise(RecordedInputTypeEnum.BUTTON_DOWN);
            Raise(RecordedInputTypeEnum.BUTTON_UP);
            await _session.StopAsync(Ct);

            RecordingResultDto recording = await WaitUntilReadyAsync();

            recording.PressedElements.ShouldHaveSingleItem().Name.ShouldBe(expected);
        }

        // Inside the window the words read are "Checkout", and at 10, 10, outside it, nothing is read.
        [Theory]
        [InlineData(300, "text field", "Username", "Username")]
        [InlineData(300, "group", "Login form", "Checkout")]
        [InlineData(300, "link", "Sauce Labs Backpack carry.allTheThings() with the sleek, streamlined Sly Pack", "Sauce Labs Backpack carry.allTheThings()")]
        [InlineData(10, "button", "Save", "Save")]
        [InlineData(10, "", "", null)]
        public async Task A_press_is_called_as_the_step_it_becomes_is_named(int at, string role, string name, string? called)
        {
            _accessibility.OnScreen.Add(new AccessibleElement { Role = role, Name = name, Bounds = new Rectangle(at - 10, at - 10, 40, 20) });

            await _session.StartAsync(NewFlow(withMainArea: true), OWN, Ct);
            Raise(RecordedInputTypeEnum.BUTTON_DOWN, at, at);
            Raise(RecordedInputTypeEnum.BUTTON_UP, at, at);
            await _session.StopAsync(Ct);

            RecordingResultDto recording = await WaitUntilReadyAsync();

            int click = recording.Actions.Single(x => x.Kind == RecordedActionKindEnum.CLICK).Index;
            recording.PressNames.GetValueOrDefault(click).ShouldBe(called);
        }

        [Fact]
        public async Task Clicks_on_the_same_picture_in_two_places_come_back_as_one_moving_group()
        {
            await _session.StartAsync(NewFlow(withMainArea: true), OWN, Ct);
            Raise(RecordedInputTypeEnum.BUTTON_DOWN, 300, 300);
            Raise(RecordedInputTypeEnum.BUTTON_UP, 300, 300);
            _clock.Advance(TimeSpan.FromSeconds(2));
            Raise(RecordedInputTypeEnum.BUTTON_DOWN, 300, 400);
            Raise(RecordedInputTypeEnum.BUTTON_UP, 300, 400);
            await _session.StopAsync(Ct);

            RecordingResultDto recording = await WaitUntilReadyAsync();

            List<int> clicks = recording.Actions.Where(x => x.Kind == RecordedActionKindEnum.CLICK).Select(x => x.Index).ToList();
            ClickGroupDto group = recording.ClickGroups.ShouldHaveSingleItem();
            group.ActionIndexes.ShouldBe(clicks);
            group.IsMoving.ShouldBeTrue();
        }

        // The page, the bar and the stop key can all stop it at the same moment.
        [Fact]
        public async Task A_second_stop_works_nothing_through_again()
        {
            await _session.StartAsync(NewFlow(withMainArea: true), OWN, Ct);
            Raise(RecordedInputTypeEnum.BUTTON_DOWN);
            Raise(RecordedInputTypeEnum.BUTTON_UP);
            await _session.StopAsync(Ct);
            await WaitUntilReadyAsync();

            await _session.StopAsync(Ct);

            AllProgress().Count(x => x.State == RecordingStateEnum.READY).ShouldBe(1);
            LastProgress().State.ShouldBe(RecordingStateEnum.READY);
        }

        // Typing keeps no screenshot of its own; the screen it went into is the last click's.
        [Fact]
        public async Task Typed_text_shows_the_screen_of_the_last_click_before_it()
        {
            await _session.StartAsync(NewFlow(withMainArea: true), OWN, Ct);
            Raise(RecordedInputTypeEnum.BUTTON_DOWN);
            Raise(RecordedInputTypeEnum.BUTTON_UP);
            Type(KeyCodeEnum.H, "VcH", "h");
            await _session.StopAsync(Ct);

            RecordingResultDto recording = await WaitUntilReadyAsync();
            RecordedActionDto click = recording.Actions.Single(x => x.Kind == RecordedActionKindEnum.CLICK);
            RecordedActionDto typing = recording.Actions.Single(x => x.Kind == RecordedActionKindEnum.TYPING);

            RecordingScreenDto screen = _session.GetScreen(typing.Index).ShouldNotBeNull();
            screen.ActionIndex.ShouldBe(click.Index);
            (screen.X, screen.Y, screen.Width, screen.Height, screen.Dpi).ShouldBe((100, 100, 800, 600, 120));
            screen.Image.ShouldNotBeEmpty();
        }

        [Fact]
        public async Task A_review_is_kept_only_for_a_ready_recording_and_only_of_its_own_actions()
        {
            await _session.StartAsync(NewFlow(withMainArea: true), OWN, Ct);
            Raise(RecordedInputTypeEnum.BUTTON_DOWN);
            Raise(RecordedInputTypeEnum.BUTTON_UP);

            ReviewedRecordingDto early = new ReviewedRecordingDto { Actions = [new ReviewedActionDto { ActionIndex = 0, Choice = ReviewChoiceEnum.LEAVE_OUT }] };
            _session.Review(early).IsSuccess.ShouldBeFalse();

            await _session.StopAsync(Ct);
            RecordingResultDto recording = await WaitUntilReadyAsync();
            int click = recording.Actions.Single(x => x.Kind == RecordedActionKindEnum.CLICK).Index;

            ReviewedRecordingDto stranger = new ReviewedRecordingDto { Actions = [new ReviewedActionDto { ActionIndex = 99, Choice = ReviewChoiceEnum.KEEP }] };
            _session.Review(stranger).IsSuccess.ShouldBeFalse();

            ReviewedRecordingDto reviewed = new ReviewedRecordingDto { Actions = [new ReviewedActionDto { ActionIndex = click, Choice = ReviewChoiceEnum.WAIT_AND_CLICK }] };
            _session.Review(reviewed).IsSuccess.ShouldBeTrue();
            _session.GetReviewed().ShouldBeSameAs(reviewed);

            await _session.DiscardAsync(Ct);
            _session.GetReviewed().ShouldBeNull();
        }

        [Fact]
        public async Task There_is_no_result_until_the_recording_is_ready()
        {
            await _session.StartAsync(NewFlow(withMainArea: true), OWN, Ct);

            _session.GetResult().ShouldBeNull();
        }
    }
}
