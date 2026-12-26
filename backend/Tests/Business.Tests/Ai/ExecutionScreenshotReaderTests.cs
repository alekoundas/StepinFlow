using Business.Ai;
using Core.Enums;
using Core.Models.Business;
using Core.Models.Database;
using static Tests.Shared.TestToken;

namespace Business.Tests.Ai
{
    /// <summary>
    /// Which of an execution's pictures a model is shown: the template images the failed step was
    /// looking for, the screen before it, and the screen at it, each with a label that says so.
    /// </summary>
    public sealed class ExecutionScreenshotReaderTests : IAsyncDisposable
    {
        private const string FOLDER = "Login 1";

        private readonly TestServices _services = new TestServices();
        private readonly IExecutionScreenshotReader _reader;
        private readonly Flow _flow = new Flow { Name = "Login" };
        private readonly List<FlowStep> _steps = new List<FlowStep>();

        public ExecutionScreenshotReaderTests()
        {
            _services.ChooseLocalModel("completion", "tools", "vision");
            _reader = _services.Service<IExecutionScreenshotReader>();
        }

        public ValueTask DisposeAsync()
        {
            return _services.DisposeAsync();
        }

        private FlowStep AddStep(string name, params (string Name, byte[]? Picture)[] templates)
        {
            FlowStep step = new FlowStep
            {
                Name = name,
                FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE,
                OrderNumber = _steps.Count,
                FlowStepTemplates = templates.Select((x, i) => new FlowStepTemplate { OrderNumber = i, FlowTemplate = new FlowTemplate { Name = x.Name, TemplateImage = x.Picture, Flow = _flow } }).ToList(),
            };

            _steps.Add(step);
            return step;
        }

        private void SaveFlow()
        {
            _services.Database.SaveFlow(_flow, _steps.ToArray());
        }

        // The screenshot's file holds its step's place, so the picture says which one it is.
        private ExecutionStep Executed(FlowStep step, int sequence, StepOutcomeEnum outcome = StepOutcomeEnum.SUCCESS, bool hasScreenshot = true)
        {
            string? fileName = null;
            if (hasScreenshot)
            {
                fileName = $"{sequence}.jpg";
                string path = _services.Paths.GetExecutionScreenshotPath(FOLDER, fileName).ShouldNotBeNull();
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllBytes(path, [(byte)sequence]);
            }

            return new ExecutionStep { Name = step.Name, FlowStepId = step.Id, FlowStepType = step.FlowStepType, Sequence = sequence, Outcome = outcome, ScreenshotFileName = fileName };
        }

        private Task<IReadOnlyList<AiImage>> ReadAsync(int? errorFlowStepId, params ExecutionStep[] steps)
        {
            Execution execution = new Execution { FlowId = _flow.Id, Status = ExecutionStatusEnum.FAILED, ScreenshotFolderName = FOLDER, ErrorFlowStepId = errorFlowStepId };
            return _reader.GetForExecutionAsync(_services.Database.SaveExecution(execution, steps), Ct);
        }

        // ================================================================
        // Which ones
        // ================================================================

        [Fact]
        public async Task The_template_comes_first_then_the_screen_before_and_the_screen_at_the_failure()
        {
            FlowStep open = AddStep("Open the page");
            FlowStep find = AddStep("Find the field", ("field", [1, 2]));
            SaveFlow();

            IReadOnlyList<AiImage> images = await ReadAsync(find.Id, Executed(open, 1), Executed(find, 2, StepOutcomeEnum.FAILURE));

            images.Select(x => x.Name).ShouldBe(["Template \"field\"", "Earlier screen \"Open the page\"", "Screen at \"Find the field\""]);
            images.Select(x => x.MediaType).ShouldBe(["image/png", "image/jpeg", "image/jpeg"]);
            images[0].Label.ShouldBe("The template image it was searching for, \"field\". Anything erased from it shows as white and was not part of the search.");
            images[1].Label.ShouldBe("The screen just BEFORE the step that failed. Nothing executed in between these two.");
            images[2].Label.ShouldBe("The screen AT the step that failed. This is what the search actually looked at.");

            // What was erased from the template shows as white, and the screens are made smaller.
            images[0].Bytes.ShouldBe([1, 2, 8]);
            _services.Codec.DownscaledTo.ShouldBe([1200, 1200]);
        }

        // Steps in between that kept nothing may have changed the screen.
        [Fact]
        public async Task An_earlier_screen_from_further_back_says_how_far()
        {
            FlowStep start = AddStep("Start the browser");
            FlowStep open = AddStep("Open the page");
            FlowStep wait = AddStep("Wait");
            FlowStep find = AddStep("Find the field");
            SaveFlow();

            IReadOnlyList<AiImage> images = await ReadAsync(find.Id, Executed(start, 1, hasScreenshot: false), Executed(open, 2), Executed(wait, 3, hasScreenshot: false), Executed(find, 4, StepOutcomeEnum.FAILURE));

            images[0].Label.ShouldStartWith("The screen at an earlier step, \"Open the page\", 2 steps before the one that failed.");
        }

        [Fact]
        public async Task A_failure_at_the_first_screen_has_nothing_before_it()
        {
            FlowStep find = AddStep("Find the field");
            SaveFlow();

            (await ReadAsync(find.Id, Executed(find, 1, StepOutcomeEnum.FAILURE))).ShouldHaveSingleItem().Name.ShouldBe("Screen at \"Find the field\"");
        }

        // A failure further on was caught by its Failure branch; the one that ended it is what is asked about.
        [Fact]
        public async Task The_step_that_ended_it_is_the_one_shown_even_with_others_failed_after_it()
        {
            FlowStep ended = AddStep("Find the field");
            FlowStep caught = AddStep("Find the banner");
            SaveFlow();

            IReadOnlyList<AiImage> images = await ReadAsync(ended.Id, Executed(ended, 1, StepOutcomeEnum.FAILURE), Executed(caught, 2, StepOutcomeEnum.FAILURE));

            images.ShouldHaveSingleItem().Name.ShouldBe("Screen at \"Find the field\"");
        }

        [Fact]
        public async Task With_no_step_having_ended_it_the_last_failure_is_shown()
        {
            FlowStep first = AddStep("Find the field");
            FlowStep second = AddStep("Find the banner");
            FlowStep last = AddStep("Close");
            SaveFlow();

            IReadOnlyList<AiImage> images = await ReadAsync(null, Executed(first, 1, StepOutcomeEnum.FAILURE), Executed(second, 2, StepOutcomeEnum.FAILURE), Executed(last, 3));

            images[^1].Name.ShouldBe("Screen at \"Find the banner\"");
        }

        // The step that ended it kept no screenshot, as a check on a value does.
        [Fact]
        public async Task A_failure_that_kept_no_screen_gives_the_last_one_that_did()
        {
            FlowStep read = AddStep("Read the price");
            FlowStep check = AddStep("Check the price");
            SaveFlow();

            IReadOnlyList<AiImage> images = await ReadAsync(check.Id, Executed(read, 1), Executed(check, 2, StepOutcomeEnum.FAILURE, hasScreenshot: false));

            images.ShouldHaveSingleItem().Bytes.ShouldBe([1]);
        }

        [Fact]
        public async Task Only_two_templates_are_shown_in_the_order_they_are_looked_for()
        {
            FlowStep find = AddStep("Find the field", ("one", [1]), ("two", [2]), ("three", [3]));
            SaveFlow();

            IReadOnlyList<AiImage> images = await ReadAsync(find.Id, Executed(find, 1, StepOutcomeEnum.FAILURE));

            images.Select(x => x.Name).ShouldBe(["Template \"one\"", "Template \"two\"", "Screen at \"Find the field\""]);
        }

        [Fact]
        public async Task A_template_without_a_picture_is_left_out()
        {
            FlowStep find = AddStep("Find the field", ("not cut yet", null), ("broken", []), ("field", [1]));
            SaveFlow();

            IReadOnlyList<AiImage> images = await ReadAsync(find.Id, Executed(find, 1, StepOutcomeEnum.FAILURE));

            images.Select(x => x.Name).ShouldBe(["Template \"field\"", "Screen at \"Find the field\""]);
        }

        [Fact]
        public async Task A_step_deleted_since_still_shows_its_screen()
        {
            FlowStep find = AddStep("Find the field", ("field", [1]));
            SaveFlow();
            ExecutionStep executed = Executed(find, 1, StepOutcomeEnum.FAILURE);
            executed.FlowStepId = null;

            (await ReadAsync(null, executed)).ShouldHaveSingleItem().Name.ShouldBe("Screen at \"Find the field\"");
        }

        // ================================================================
        // Nothing to show
        // ================================================================

        [Fact]
        public async Task A_screenshot_cleaned_up_since_is_left_out()
        {
            FlowStep open = AddStep("Open the page");
            FlowStep find = AddStep("Find the field");
            SaveFlow();
            ExecutionStep[] steps = [Executed(open, 1), Executed(find, 2, StepOutcomeEnum.FAILURE)];
            File.Delete(_services.Paths.GetExecutionScreenshotPath(FOLDER, "1.jpg")!);

            (await ReadAsync(find.Id, steps)).ShouldHaveSingleItem().Name.ShouldBe("Screen at \"Find the field\"");
            _services.Log.Entries.ShouldBeEmpty();
        }

        [Fact]
        public async Task A_screenshot_that_cannot_be_read_is_left_out_and_logged()
        {
            FlowStep find = AddStep("Find the field");
            SaveFlow();
            ExecutionStep step = Executed(find, 1, StepOutcomeEnum.FAILURE);

            await using FileStream inUse = new FileStream(_services.Paths.GetExecutionScreenshotPath(FOLDER, "1.jpg")!, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

            (await ReadAsync(find.Id, step)).ShouldBeEmpty();
            _services.Log.Entries.ShouldHaveSingleItem().ShouldStartWith("Warning: Could not read the screenshot 1.jpg.");
        }

        [Fact]
        public async Task An_execution_that_kept_no_screenshots_shows_nothing()
        {
            FlowStep find = AddStep("Find the field", ("field", [1]));
            SaveFlow();

            (await ReadAsync(find.Id, Executed(find, 1, StepOutcomeEnum.FAILURE, hasScreenshot: false))).ShouldBeEmpty();

            Execution noFolder = new Execution { FlowId = _flow.Id, Status = ExecutionStatusEnum.FAILED };
            (await _reader.GetForExecutionAsync(_services.Database.SaveExecution(noFolder, Executed(find, 1)), Ct)).ShouldBeEmpty();
        }

        [Fact]
        public async Task An_execution_deleted_or_never_there_shows_nothing()
        {
            FlowStep find = AddStep("Find the field");
            SaveFlow();
            Execution deleted = new Execution { FlowId = _flow.Id, Status = ExecutionStatusEnum.FAILED, ScreenshotFolderName = FOLDER, IsDeleted = true };

            (await _reader.GetForExecutionAsync(_services.Database.SaveExecution(deleted, Executed(find, 1)), Ct)).ShouldBeEmpty();
            (await _reader.GetForExecutionAsync(999, Ct)).ShouldBeEmpty();
        }

        // ================================================================
        // Whether they may go
        // ================================================================

        [Fact]
        public async Task A_model_that_cannot_see_is_shown_nothing()
        {
            _services.ChooseLocalModel("completion", "tools");
            FlowStep find = AddStep("Find the field");
            SaveFlow();

            (await _reader.IsAllowedAsync(Ct)).ShouldBeFalse();
            (await ReadAsync(find.Id, Executed(find, 1))).ShouldBeEmpty();
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task A_cloud_model_is_shown_them_only_once_allowed(bool canSeeTheScreen)
        {
            _services.ChooseCloudModel(canSeeTheScreen);
            FlowStep find = AddStep("Find the field");
            SaveFlow();

            (await _reader.IsAllowedAsync(Ct)).ShouldBe(canSeeTheScreen);
            (await ReadAsync(find.Id, Executed(find, 1))).Count.ShouldBe(canSeeTheScreen ? 1 : 0);
        }
    }
}
