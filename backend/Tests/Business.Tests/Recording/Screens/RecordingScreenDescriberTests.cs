using System.Drawing;
using System.Net;
using System.Text.Json;
using Business.Ai.Helpers;
using Business.Recording.Screens;
using Core.Enums;
using Core.Models.Business;
using Core.Models.Dtos;
using Tests.Shared.Fakes;
using static Tests.Shared.TestToken;

namespace Business.Tests.Recording.Screens
{
    /// <summary>
    /// The local model looking at the screens worth a look: the first, every one where a new page
    /// began, and every kept click nothing else named.
    /// </summary>
    public sealed class RecordingScreenDescriberTests : IAsyncDisposable
    {
        private const string PAGE = "The research screen of a fantasy game.";

        private readonly TestServices _services = new TestServices();
        private readonly IRecordingScreenDescriber _describer;
        private readonly RecordingResultDto _recording = new RecordingResultDto();
        private readonly ReviewedRecordingDto _reviewed = new ReviewedRecordingDto();
        private readonly List<(int Done, int Total)> _progress = [];

        // The screenshot kept at a press, by its action.
        private Func<int, RecordingScreenDto?> _screenAt = ScreenOf;

        public RecordingScreenDescriberTests()
        {
            _services.ChooseLocalModel("completion", "vision");
            _describer = _services.Service<IRecordingScreenDescriber>();

            // A small model adds the verb and the full stop it was told not to.
            ModelSees(PAGE, "Click settings gear.");
        }

        public ValueTask DisposeAsync()
        {
            return _services.DisposeAsync();
        }

        private List<OllamaChat> Asked
        {
            get { return _services.Ollama.Chats; }
        }

        private static bool IsAboutPage(OllamaChat chat)
        {
            return chat.Messages.Single().Text == AiPromptHelper.DescribePage;
        }

        private void ModelSees(string page, string element)
        {
            _services.Ollama.Says(chat => IsAboutPage(chat) ? page : element);
        }

        private static RecordingScreenDto ScreenOf(int actionIndex)
        {
            return new RecordingScreenDto { ActionIndex = actionIndex, Image = [1, (byte)actionIndex], Width = 800, Height = 600, Dpi = 96 };
        }

        private RecordedActionDto Press(string text, RecordedActionKindEnum kind = RecordedActionKindEnum.CLICK, ReviewChoiceEnum choice = ReviewChoiceEnum.WAIT_AND_CLICK)
        {
            int index = _recording.Actions.Count;
            RecordedActionDto action = new RecordedActionDto { Index = index, Kind = kind, ScreenshotIndex = index };
            _recording.Actions.Add(action);
            _recording.ClickedElements.Add(new ClickedElementDto { ActionIndex = index, Width = 40, Height = 20, Text = text, FoundBy = ElementFoundByEnum.MODEL, Image = [2, (byte)index] });
            _reviewed.Actions.Add(new ReviewedActionDto { ActionIndex = index, Choice = choice });

            return action;
        }

        private void NewPageAt(int actionIndex)
        {
            _recording.ScreenChanges.Add(new ScreenChangeDto { ActionIndex = actionIndex - 1, NextActionIndex = actionIndex, IsNewScreen = true });
        }

        private Task<IReadOnlyList<ScreenDescriptionDto>> DescribeAsync()
        {
            return _describer.DescribeAsync(_recording, _reviewed, _screenAt, (done, total) => _progress.Add((done, total)), Ct);
        }

        // ================================================================
        // What is looked at
        // ================================================================

        [Fact]
        public async Task The_first_screen_and_every_new_page_are_described_from_their_screenshots()
        {
            Press("Login");
            Press("Add to cart");
            Press("Checkout");
            NewPageAt(1);
            _recording.ScreenChanges.Add(new ScreenChangeDto { ActionIndex = 1, NextActionIndex = 2 });

            IReadOnlyList<ScreenDescriptionDto> seen = await DescribeAsync();

            seen.Select(x => (x.ActionIndex, x.Page, x.Element)).ShouldBe([(0, PAGE, null), (1, PAGE, null)]);
            _services.Codec.DownscaledTo.ShouldBe([1200, 1200]);
            Asked.SelectMany(x => x.Messages.Single().Images).ShouldBe([[1, 0], [1, 1]]);
            _progress.ShouldBe([(0, 2), (1, 2), (2, 2)]);
        }

        // A single-page application keeps its words and changes its title.
        [Fact]
        public async Task A_new_title_is_a_new_page_too()
        {
            Press("Login");
            Press("Checkout");
            _recording.ScreenChanges.Add(new ScreenChangeDto { ActionIndex = 0, NextActionIndex = 1, IsNewTitle = true });

            IReadOnlyList<ScreenDescriptionDto> seen = await DescribeAsync();

            seen.Select(x => x.ActionIndex).ShouldBe([0, 1]);
        }

        [Fact]
        public async Task Only_a_click_nothing_named_is_named_from_its_cutout()
        {
            Press("Login");
            Press("");
            Press("");
            Press("  ");
            _recording.PressedElements.Add(new PressedElementDto { ActionIndex = 2, Role = "link", Name = "Shopping cart" });
            _recording.PressedElements.Add(new PressedElementDto { ActionIndex = 3, Role = "button", Name = " " });
            _services.Codec.DecodedSize = new Size(64, 64);

            IReadOnlyList<ScreenDescriptionDto> seen = await DescribeAsync();

            seen.Where(x => x.Element != null).Select(x => (x.ActionIndex, x.Element)).ShouldBe([(1, "settings gear"), (3, "settings gear")]);
            Asked.Where(x => !IsAboutPage(x)).SelectMany(x => x.Messages.Single().Images).ShouldBe([[2, 1], [2, 3]]);
        }

        [Fact]
        public async Task A_first_click_nothing_named_has_both_its_page_and_its_element()
        {
            Press("");

            IReadOnlyList<ScreenDescriptionDto> seen = await DescribeAsync();

            seen.Select(x => (x.ActionIndex, x.Page, x.Element)).ShouldBe([(0, PAGE, "settings gear")]);
            Asked.Select(IsAboutPage).ShouldBe([true, false]);
        }

        [Theory]
        [InlineData(RecordedActionKindEnum.CLICK, true)]
        [InlineData(RecordedActionKindEnum.DRAG, true)]
        [InlineData(RecordedActionKindEnum.CHECK, true)]
        [InlineData(RecordedActionKindEnum.SUBSTITUTE, false)]
        [InlineData(RecordedActionKindEnum.SCROLL, false)]
        public async Task Only_a_press_on_an_element_is_named_from_its_cutout(RecordedActionKindEnum kind, bool isNamed)
        {
            Press("Login");
            Press("", kind);

            IReadOnlyList<ScreenDescriptionDto> seen = await DescribeAsync();

            seen.Any(x => x.ActionIndex == 1).ShouldBe(isNamed);
        }

        [Fact]
        public async Task A_click_on_nothing_or_with_no_cutout_is_not_looked_at()
        {
            Press("Login");
            Press("");
            Press("");
            Press("");
            _recording.ClickedElements[1].FoundBy = ElementFoundByEnum.NOTHING;
            _recording.ClickedElements[2].Image = [];
            _recording.ClickedElements.RemoveAt(3);

            IReadOnlyList<ScreenDescriptionDto> seen = await DescribeAsync();

            seen.ShouldHaveSingleItem().ActionIndex.ShouldBe(0);
            Asked.ShouldHaveSingleItem();
        }

        [Fact]
        public async Task A_click_left_out_in_Review_is_not_looked_at()
        {
            Press("", choice: ReviewChoiceEnum.LEAVE_OUT);
            Press("Login");

            IReadOnlyList<ScreenDescriptionDto> seen = await DescribeAsync();

            // The first one kept is the first screen.
            seen.Select(x => (x.ActionIndex, x.Page, x.Element)).ShouldBe([(1, PAGE, null)]);
        }

        // The nearest screenshot before a press is of what was there then, not at the press.
        [Fact]
        public async Task A_page_with_no_screenshot_of_its_own_press_is_not_described()
        {
            Press("Login");
            Press("Checkout");
            Press("Pay");
            NewPageAt(1);
            NewPageAt(2);
            _screenAt = x => x == 2 ? null : ScreenOf(0);

            IReadOnlyList<ScreenDescriptionDto> seen = await DescribeAsync();

            seen.ShouldHaveSingleItem().ActionIndex.ShouldBe(0);
        }

        // About two seconds a look, so a long recording is not looked at whole.
        [Fact]
        public async Task At_most_eight_pages_and_twelve_elements_are_looked_at_in_the_order_they_came()
        {
            for (int i = 0; i < 14; i++)
            {
                Press("");
                NewPageAt(i);
            }

            IReadOnlyList<ScreenDescriptionDto> seen = await DescribeAsync();

            seen.Where(x => x.Page != null).Select(x => x.ActionIndex).ShouldBe(Enumerable.Range(0, 8));
            seen.Where(x => x.Element != null).Select(x => x.ActionIndex).ShouldBe(Enumerable.Range(0, 12));

            List<bool> pageThenElement = Enumerable.Range(0, 8).SelectMany(_ => new[] { true, false }).ToList();
            Asked.Select(IsAboutPage).ShouldBe([.. pageThenElement, false, false, false, false]);
            _progress[^1].ShouldBe((20, 20));
        }

        [Fact]
        public async Task A_recording_with_nothing_to_look_at_asks_nothing()
        {
            _recording.Actions.Add(new RecordedActionDto { Index = 0, Kind = RecordedActionKindEnum.TYPING, Text = "hello" });
            _reviewed.Actions.Add(new ReviewedActionDto { ActionIndex = 0, Choice = ReviewChoiceEnum.INPUT });

            (await DescribeAsync()).ShouldBeEmpty();

            _services.Web.Requests.ShouldBeEmpty();
            _progress.ShouldBe([(0, 0)]);
        }

        // ================================================================
        // How the model is asked
        // ================================================================

        // Sixteen pixels is too little for a model to see.
        [Theory]
        [InlineData(20, 16, 80, 64)]
        [InlineData(32, 40, 64, 80)]
        [InlineData(5, 200, 20, 800)]
        [InlineData(40, 60, 80, 120)]
        [InlineData(63, 63, 126, 126)]
        public async Task A_small_cutout_is_enlarged_four_times_at_most(int width, int height, int sentWidth, int sentHeight)
        {
            Press("");
            _services.Codec.DecodedSize = new Size(width, height);

            await DescribeAsync();

            RawImage sent = _services.Codec.Encoded.ShouldHaveSingleItem();
            (sent.Width, sent.Height).ShouldBe((sentWidth, sentHeight));
            Asked[1].Messages.Single().Images.ShouldBe([[1]]);
        }

        [Theory]
        [InlineData(64, 64)]
        [InlineData(0, 0)]
        public async Task A_cutout_large_enough_or_one_that_cannot_be_read_goes_as_it_is(int width, int height)
        {
            Press("");
            _services.Codec.DecodedSize = new Size(width, height);

            await DescribeAsync();

            _services.Codec.Encoded.ShouldBeEmpty();
            Asked[1].Messages.Single().Images.ShouldBe([[2, 0]]);
        }

        [Fact]
        public async Task A_page_may_be_described_in_a_hundred_tokens_and_an_element_in_thirty()
        {
            Press("");

            await DescribeAsync();

            List<JsonElement> options = Asked.Select(x => x.Request.GetProperty("options")).ToList();
            options.Select(x => x.GetProperty("num_predict").GetInt32()).ShouldBe([100, 30]);
            options.Select(x => x.GetProperty("temperature").GetDouble()).ShouldBe([0, 0]);
        }

        // ================================================================
        // What it says
        // ================================================================

        [Theory]
        [InlineData("\"Settings gear\"", "Settings gear")]
        [InlineData("“Settings gear”", "Settings gear")]
        [InlineData("`Settings gear`", "Settings gear")]
        [InlineData("Click on settings gear", "settings gear")]
        [InlineData("click the settings gear.", "settings gear")]
        [InlineData("CLICK settings gear . ", "settings gear")]
        [InlineData("\n\n  Settings gear  \nIt opens the settings.", "Settings gear")]
        [InlineData("Clickable gear", "Clickable gear")]
        public async Task An_element_s_name_is_the_first_line_without_quotes_verb_or_full_stop(string answer, string name)
        {
            Press("");
            ModelSees(PAGE, answer);

            (await DescribeAsync()).Single().Element.ShouldBe(name);
        }

        [Fact]
        public async Task A_page_is_described_in_a_sentence_which_keeps_its_full_stop()
        {
            Press("Login");
            ModelSees("\"Click the button to sign in.\"\nIt has two fields.", "");

            (await DescribeAsync()).Single().Page.ShouldBe("Click the button to sign in.");
        }

        [Fact]
        public async Task A_long_answer_is_cut_short_with_an_ellipsis()
        {
            Press("");
            ModelSees(new string('p', 201), new string('e', 61));
            ScreenDescriptionDto cut = (await DescribeAsync()).Single();
            cut.Page.ShouldBe(new string('p', 200) + "…");
            cut.Element.ShouldBe(new string('e', 60) + "…");

            ModelSees(new string('p', 200), new string('e', 60));
            ScreenDescriptionDto whole = (await DescribeAsync()).Single();
            whole.Page.ShouldBe(new string('p', 200));
            whole.Element.ShouldBe(new string('e', 60));

            // No space before the ellipsis.
            ModelSees(PAGE, new string('e', 59) + " and more");
            (await DescribeAsync()).Single().Element.ShouldBe(new string('e', 59) + "…");
        }

        [Theory]
        [InlineData("")]
        [InlineData("\n \n")]
        [InlineData("\"\"")]
        [InlineData(".")]
        public async Task An_answer_that_says_nothing_is_none(string answer)
        {
            Press("Login");
            Press("");
            ModelSees(answer.Replace(".", ""), answer);

            (await DescribeAsync()).ShouldBeEmpty();

            _progress[^1].ShouldBe((2, 2));
        }

        // ================================================================
        // When it cannot be asked
        // ================================================================

        [Fact]
        public async Task A_local_model_that_cannot_take_a_picture_is_not_asked()
        {
            _services.ChooseLocalModel("completion");
            Press("");

            (await DescribeAsync()).ShouldBeEmpty();

            Asked.ShouldBeEmpty();
            _progress.ShouldBe([(0, 0)]);
        }

        [Fact]
        public async Task With_no_local_model_chosen_nothing_is_asked()
        {
            _services.Database.SaveSetting(AppSettingKeyEnum.AI_OLLAMA_MODEL, "");
            Press("");

            (await DescribeAsync()).ShouldBeEmpty();

            Asked.ShouldBeEmpty();
            _progress.ShouldBe([(0, 0)]);
        }

        [Fact]
        public async Task With_Ollama_not_running_nothing_is_asked()
        {
            _services.Ollama.IsRunning = false;
            Press("");

            (await DescribeAsync()).ShouldBeEmpty();

            Asked.ShouldBeEmpty();
            _progress.ShouldBe([(0, 0)]);
        }

        [Fact]
        public async Task With_Ollama_gone_right_after_it_said_what_the_model_can_do_nothing_is_asked()
        {
            Press("");
            _services.Web.Answers($"{FakeOllama.ADDRESS}/api/show", _ =>
            {
                _services.Ollama.IsRunning = false;
                return Task.FromResult("""{ "capabilities": ["completion", "vision"] }""");
            });

            (await DescribeAsync()).ShouldBeEmpty();

            _progress.ShouldBe([(0, 0)]);
        }

        [Fact]
        public async Task A_look_that_fails_is_passed_over()
        {
            Press("Login");
            Press("");
            _services.Ollama.Says(chat => IsAboutPage(chat) ? throw new HttpRequestException("Ollama stopped.") : "cart icon");

            IReadOnlyList<ScreenDescriptionDto> seen = await DescribeAsync();

            seen.Select(x => (x.ActionIndex, x.Page, x.Element)).ShouldBe([(1, null, "cart icon")]);
            _services.Log.Entries.ShouldBe(["Warning: The local model could not look at the press of action 0. Ollama stopped."]);
            _progress[^1].ShouldBe((2, 2));
        }

        [Fact]
        public async Task A_model_that_refuses_every_look_leaves_the_recording_as_it_was()
        {
            Press("");
            _services.Ollama.Refuses(HttpStatusCode.BadRequest, "the image is too large");

            (await DescribeAsync()).ShouldBeEmpty();

            _services.Log.Entries.Count.ShouldBe(2);
        }

        [Fact]
        public async Task Giving_up_is_passed_on_and_ends_the_looks()
        {
            Press("Login");
            Press("");
            OllamaStream answer = _services.Ollama.StartsWriting();
            using CancellationTokenSource giveUp = CancellationTokenSource.CreateLinkedTokenSource(Ct);

            Task<IReadOnlyList<ScreenDescriptionDto>> looking = _describer.DescribeAsync(_recording, _reviewed, _screenAt, (done, total) => _progress.Add((done, total)), giveUp.Token);
            await answer.AskedAsync();
            await giveUp.CancelAsync();

            await Should.ThrowAsync<OperationCanceledException>(looking);
            Asked.ShouldHaveSingleItem();
            _progress.ShouldBe([(0, 2)]);
            _services.Log.Entries.ShouldBeEmpty();
        }
    }
}
