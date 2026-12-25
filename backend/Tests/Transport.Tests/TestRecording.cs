using System.Drawing;
using Core.Enums;
using Core.Enums.Business;
using Core.Models.Business;
using Core.Models.Dtos;
using Tests.Shared;

namespace Transport.Tests
{
    /// <summary>
    /// Somebody working in an application's window while a TestApp records them. What they do is heard as
    /// the system hears it, and wherever they press is the button "Checkout". The app's clock has to stand
    /// still: how long they took between two presses is recorded too.
    /// </summary>
    public sealed class TestRecording
    {
        private const int APPLICATION = 9;
        private const int STEPINFLOW = 42;

        private static readonly Point PRESSED = new Point(500, 400);

        private readonly TestApp _app;

        public TestRecording(TestApp app)
        {
            WindowHandle window = new WindowHandle(7);

            _app = app;
            _app.Windows.With(window, "shop.exe", "Shop", new Rectangle(100, 100, 800, 600), APPLICATION);
            _app.Windows.Pointed = new TopLevelWindow(window, APPLICATION, "Shop");
            _app.Windows.InFront = _app.Windows.Pointed;
            _app.Screenshots.Screen = TestPicture.Noise(1000, 800);
            _app.Elements.Element = new AccessibleElement { Role = "button", Name = "Checkout", Bounds = new Rectangle(450, 380, 100, 40) };
            _app.Ocr.Reads("Checkout");
        }

        /// <summary>Makes the flow it goes into, as the page's first step does, and gives its id.</summary>
        public Task<int> SetUpAsync(bool isQaTest = false)
        {
            RecordingSetupDto setup = new RecordingSetupDto { Name = "Buy", Description = "Buys what is in the cart.", IsQaTest = isQaTest, ProcessName = "shop.exe" };

            return _app.CallAsync<int>("Recording.setup", setup);
        }

        public Task StartAsync(int flowId)
        {
            return _app.DoAsync("Recording.start", new RecordingStartDto { FlowId = flowId, ElectronProcessId = STEPINFLOW });
        }

        public void Click()
        {
            _app.Input.Raise(Pressed(RecordedInputTypeEnum.BUTTON_DOWN));
            _app.Input.Raise(Pressed(RecordedInputTypeEnum.BUTTON_UP));
        }

        /// <summary>Types small letters.</summary>
        public void Type(string letters)
        {
            foreach (char letter in letters)
            {
                KeyCodeEnum key = Enum.Parse<KeyCodeEnum>(letter.ToString(), ignoreCase: true);
                _app.Input.Raise(new RecordedInput { Type = RecordedInputTypeEnum.KEY_DOWN, KeyCode = key, KeyChar = key.ToString(), CreatedOn = Now() });
                _app.Input.Raise(new RecordedInput { Type = RecordedInputTypeEnum.KEY_TYPED, KeyCode = key, TypedCharacter = letter.ToString(), CreatedOn = Now() });
                _app.Input.Raise(new RecordedInput { Type = RecordedInputTypeEnum.KEY_UP, KeyCode = key, KeyChar = key.ToString(), CreatedOn = Now() });
            }
        }

        /// <summary>Marks a check where the button is, and waits until the recording asks about it. Gives the press it asks about.</summary>
        public async Task<int> MarkCheckAsync()
        {
            RecordedInput gesture = Pressed(RecordedInputTypeEnum.GESTURE);
            gesture.Gesture = RecordingGestureEnum.CHECK;
            _app.Input.Raise(gesture);

            int pressIndex = -1;
            await _app.Broadcasts.SentAsync(x =>
            {
                if (x is not RecordingProgressDto { Asking.IsElementFound: true } progress)
                    return false;

                pressIndex = progress.Asking.PressIndex;
                return true;
            });

            return pressIndex;
        }

        /// <summary>Stops, and gives the recording once it has been worked through.</summary>
        public async Task<RecordingResultDto> StopAsync()
        {
            await _app.DoAsync("Recording.stop");
            await _app.Broadcasts.SentAsync(x => x is RecordingProgressDto { State: RecordingStateEnum.READY });

            return await _app.CallAsync<RecordingResultDto>("Recording.getResult");
        }

        /// <summary>Sends the review as Review first shows it: wait for each click's button, make what was typed an input.</summary>
        public Task ReviewAsync(RecordingResultDto recording)
        {
            ReviewedRecordingDto reviewed = new ReviewedRecordingDto();

            foreach (RecordedActionDto action in recording.Actions)
            {
                ReviewedActionDto review = new ReviewedActionDto { ActionIndex = action.Index, Choice = ReviewChoiceEnum.KEEP };
                reviewed.Actions.Add(review);

                if (action.Kind == RecordedActionKindEnum.TYPING)
                {
                    review.Choice = ReviewChoiceEnum.INPUT;
                    review.InputName = "checkout";
                }

                ClickedElementDto? element = recording.ClickedElements.FirstOrDefault(x => x.ActionIndex == action.Index);
                if (element == null)
                    continue;

                review.Choice = ReviewChoiceEnum.WAIT_AND_CLICK;
                review.ElementX = element.X;
                review.ElementY = element.Y;
                review.ElementWidth = element.Width;
                review.ElementHeight = element.Height;
                review.SearchText = element.Text;
            }

            return _app.DoAsync("Recording.review", reviewed);
        }

        /// <summary>Records a click and "abc" typed after it, and reviews it.</summary>
        public async Task<RecordingResultDto> RecordAsync(int flowId)
        {
            await StartAsync(flowId);
            Click();
            Type("abc");
            RecordingResultDto recording = await StopAsync();
            await ReviewAsync(recording);

            return recording;
        }

        private RecordedInput Pressed(RecordedInputTypeEnum type)
        {
            return new RecordedInput { Type = type, PhysicalX = PRESSED.X, PhysicalY = PRESSED.Y, CursorButtonType = CursorButtonTypeEnum.LEFT_BUTTON, CreatedOn = Now() };
        }

        private DateTime Now()
        {
            return _app.Service<TimeProvider>().GetLocalNow().DateTime;
        }
    }
}
