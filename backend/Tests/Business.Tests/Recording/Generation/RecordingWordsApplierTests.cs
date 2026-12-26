using Business.FlowScript.Models;
using Business.Recording.Draft;
using Business.Recording.Draft.Models;
using Business.Recording.Generation;
using Business.Recording.Generation.Models;
using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using Tests.Shared.Fakes;

namespace Business.Tests.Recording.Generation
{
    /// <summary>
    /// A model's words on a draft: what will do is taken, field by field, and what will not costs
    /// that field alone and is said.
    /// </summary>
    public sealed class RecordingWordsApplierTests
    {
        private readonly RecordingResultDto _recording = new RecordingResultDto();
        private readonly ReviewedRecordingDto _reviewed = new ReviewedRecordingDto();
        private readonly AppliedWords _applied = new AppliedWords();

        private void Click(string text, string stage = "")
        {
            int index = _recording.Actions.Count;
            _recording.Actions.Add(new RecordedActionDto { Index = index, Kind = RecordedActionKindEnum.CLICK, LocationX = 400, LocationY = 300, ScreenshotIndex = index, WaitedMilliseconds = 1000 });
            _recording.ClickedElements.Add(new ClickedElementDto { ActionIndex = index, X = 380, Y = 290, Width = 40, Height = 20, Text = text, FoundBy = ElementFoundByEnum.MODEL });
            _reviewed.Actions.Add(new ReviewedActionDto { ActionIndex = index, Choice = ReviewChoiceEnum.WAIT_AND_CLICK, StageName = stage });
        }

        private void Appeared(int actionIndex, params string[] lines)
        {
            _recording.ScreenChanges.Add(new ScreenChangeDto { ActionIndex = actionIndex, Appeared = lines.ToList() });
        }

        private RecordingDraft Draft(bool hasMainArea = true)
        {
            FlowScriptSchema flow = new FlowScriptSchema { Flow = new Flow { Name = "Buy", IsQaTest = true } };
            if (hasMainArea)
                flow.Areas.Add(new FlowArea { Name = "Browser", IsMain = true, Type = FlowAreaTypeEnum.APPLICATION, ProcessName = "chrome", ScalesWith = ScalesWithEnum.DPI });

            return new RecordingDraftBuilder(new FakeImageCodecService())
                .Build(flow, _recording, _reviewed, x => new RecordingScreenDto { ActionIndex = x, Image = [1], Width = 800, Height = 600, Dpi = 96 }, null, null);
        }

        private void Name(RecordingDraft draft, params StepWords[] steps)
        {
            RecordingWordsApplier.ApplyNames(draft, RecordingOutline.Of(draft, _recording), new RecordingWords { Steps = steps.ToList() }, _applied);
        }

        private void Stage(RecordingDraft draft, params StageWords[] stages)
        {
            RecordingWordsApplier.ApplyTest(draft, RecordingOutline.Of(draft, _recording), new RecordingWords { Stages = stages.ToList() }, _recording, _applied);
        }

        private void Check(RecordingDraft draft, params CheckWords[] checks)
        {
            RecordingWordsApplier.ApplyTest(draft, RecordingOutline.Of(draft, _recording), new RecordingWords { Checks = checks.ToList() }, _recording, _applied);
        }

        private static List<DraftItem> SearchesOf(RecordingDraft draft)
        {
            return draft.Items.Where(x => x.Kind == DraftItemKindEnum.SEARCH).ToList();
        }

        // Every entry in order, a stage as the script writes it.
        private static List<string> Entries(RecordingDraft draft)
        {
            return draft.Items.Select(x => x.Kind == DraftItemKindEnum.STAGE ? $"## {x.Step.Name}" : x.Step.Name).Where(x => x.Length > 0).ToList();
        }

        // ================================================================
        // Names
        // ================================================================

        [Fact]
        public void A_search_takes_the_name_the_comment_and_the_failure_written_for_it()
        {
            Click("Login");
            Click("Cart");
            RecordingDraft draft = Draft();

            Name(draft, new StepWords { Id = "S1", Name = "Open the sign-in form", Comment = "The form is behind this button.", NotFound = "The sign-in button never showed." });

            DraftItem search = SearchesOf(draft)[0];
            search.Step.Name.ShouldBe("Open the sign-in form");
            search.Step.CodeComment.ShouldBe("The form is behind this button.\nrecorded after a 1.0s wait");
            search.End!.Message.ShouldBe("The sign-in button never showed.");

            DraftItem other = SearchesOf(draft)[1];
            (other.Step.Name, other.Step.CodeComment, other.End!.Message).ShouldBe(("Find Cart", "recorded after a 1.0s wait", "Find Cart found nothing within 10.0s"));
            _applied.NotTaken.ShouldBeEmpty();
        }

        [Fact]
        public void With_a_name_alone_the_rest_stays_and_its_failure_says_the_new_name()
        {
            Click("Login");
            RecordingDraft draft = Draft();

            Name(draft, new StepWords { Id = "S1", Name = "Open the sign-in form" });

            DraftItem search = SearchesOf(draft).Single();
            search.Step.CodeComment.ShouldBe("recorded after a 1.0s wait");
            search.End!.Message.ShouldBe("Open the sign-in form found nothing within 10.0s");
        }

        [Fact]
        public void A_name_is_put_on_one_line_without_quotes_brackets_or_full_stop()
        {
            Click("Login");
            RecordingDraft draft = Draft();

            Name(draft, new StepWords { Id = " s1 ", Name = "\n“Open the <[ sign-in ]>\r\n  form.”" });

            SearchesOf(draft).Single().Step.Name.ShouldBe("Open the sign-in form");
        }

        [Fact]
        public void A_name_of_three_letters_is_taken_and_one_shorter_is_left_and_said()
        {
            Click("Login");
            Click("Cart");
            RecordingDraft draft = Draft();

            Name(draft, new StepWords { Id = "S1", Name = "Pay" }, new StepWords { Id = "S2", Name = "OK" });

            SearchesOf(draft).Select(x => x.Step.Name).ShouldBe(["Pay", "Find Cart"]);
            _applied.NotTaken.ShouldBe(["The name for S2 was too short, so it is still \"Find Cart\"."]);
        }

        [Fact]
        public void A_name_of_sixty_letters_is_taken_and_one_longer_is_left_and_said()
        {
            Click("Login");
            Click("Cart");
            RecordingDraft draft = Draft();

            Name(draft, new StepWords { Id = "S1", Name = new string('a', 60) }, new StepWords { Id = "S2", Name = new string('b', 61), Comment = "Why it is there." });

            SearchesOf(draft).Select(x => x.Step.Name).ShouldBe([new string('a', 60), "Find Cart"]);
            SearchesOf(draft)[1].Step.CodeComment.ShouldStartWith("Why it is there.\n");
            _applied.NotTaken.ShouldBe(["The name for S2 was longer than a line, so it is still \"Find Cart\"."]);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("\" . \"")]
        public void Left_without_a_name_a_search_keeps_its_own_and_takes_the_rest(string? name)
        {
            Click("Login");
            RecordingDraft draft = Draft();

            Name(draft, new StepWords { Id = "S1", Name = name, Comment = "The form is behind this button." });

            FlowStep search = SearchesOf(draft).Single().Step;
            (search.Name, search.CodeComment).ShouldBe(("Find Login", "The form is behind this button.\nrecorded after a 1.0s wait"));
            _applied.NotTaken.ShouldBeEmpty();
        }

        [Fact]
        public void The_same_name_for_two_searches_is_numbered()
        {
            Click("Login");
            Click("Cart");
            RecordingDraft draft = Draft();

            Name(draft, new StepWords { Id = "S1", Name = "Find the button" }, new StepWords { Id = "S2", Name = "Find the button" });

            SearchesOf(draft).Select(x => x.Step.Name).ShouldBe(["Find the button", "Find the button 2"]);
        }

        [Fact]
        public void Words_for_a_search_the_draft_does_not_have_are_passed_over()
        {
            Click("Login");
            RecordingDraft draft = Draft();

            Name(draft, new StepWords { Id = "S2", Name = "Find the cart" }, new StepWords { Id = null, Name = "Find the cart" }, new StepWords { Name = "" });

            SearchesOf(draft).Single().Step.Name.ShouldBe("Find Login");
            _applied.NotTaken.ShouldBeEmpty();
        }

        [Fact]
        public void A_long_comment_or_failure_is_cut_at_two_hundred_letters()
        {
            Click("Login");
            RecordingDraft draft = Draft();

            Name(draft, new StepWords { Id = "S1", Comment = new string('c', 201), NotFound = new string('f', 201) });

            DraftItem search = SearchesOf(draft).Single();
            search.Step.CodeComment.ShouldBe(new string('c', 200) + "\nrecorded after a 1.0s wait");
            search.End!.Message.ShouldBe(new string('f', 200));
        }

        // ================================================================
        // Questions and notes
        // ================================================================

        [Fact]
        public void Questions_and_notes_are_kept_once_each_and_blank_ones_not_at_all()
        {
            Click("Login");
            RecordingDraft draft = Draft();
            RecordingOutline outline = RecordingOutline.Of(draft, _recording);

            RecordingWordsApplier.ApplyNames(draft, outline, new RecordingWords { Questions = ["\"Which user?\"", null, " "], Notes = ["Check the email.", ""] }, _applied);
            RecordingWordsApplier.ApplyTest(draft, outline, new RecordingWords { Questions = ["which user?", "Which shop?"], Notes = ["CHECK THE EMAIL.", new string('n', 301)] }, _recording, _applied);

            _applied.Questions.ShouldBe(["Which user?", "Which shop?"]);
            _applied.Notes.ShouldBe(["Check the email.", new string('n', 300)]);
        }

        [Fact]
        public void An_answer_with_nothing_in_it_changes_nothing()
        {
            Click("Login");
            RecordingDraft draft = Draft();
            RecordingOutline outline = RecordingOutline.Of(draft, _recording);

            RecordingWordsApplier.ApplyNames(draft, outline, new RecordingWords(), _applied);
            RecordingWordsApplier.ApplyTest(draft, outline, new RecordingWords(), _recording, _applied);

            Entries(draft).ShouldBe(["Find Login"]);
            _applied.NotTaken.ShouldBeEmpty();
            _applied.Questions.ShouldBeEmpty();
            _applied.Notes.ShouldBeEmpty();
        }

        // ================================================================
        // Stages
        // ================================================================

        [Fact]
        public void A_stage_goes_before_the_search_it_is_named_for_with_its_comment()
        {
            Click("Login");
            Click("Cart");
            RecordingDraft draft = Draft();

            Stage(draft, new StageWords { Before = "s2 ", Name = "\"Fill the cart.\"", Comment = "One item is enough." });

            Entries(draft).ShouldBe(["Find Login", "## Fill the cart", "Find Cart"]);
            draft.Items.Single(x => x.Kind == DraftItemKindEnum.STAGE).Step.CodeComment.ShouldBe("One item is enough.");
        }

        [Fact]
        public void A_stage_name_of_forty_letters_is_taken_and_one_longer_is_left_out_and_said()
        {
            Click("Login");
            Click("Cart");
            RecordingDraft draft = Draft();

            Stage(draft, new StageWords { Before = "S1", Name = new string('a', 40) }, new StageWords { Before = "S2", Name = new string('b', 41) });

            Entries(draft).ShouldBe([$"## {new string('a', 40)}", "Find Login", "Find Cart"]);
            _applied.NotTaken.ShouldBe(["The stage before S2 had a name longer than a stage's, so it was left out."]);
        }

        [Fact]
        public void Where_the_tester_began_a_stage_theirs_stands()
        {
            Click("Login", stage: "Sign in");
            RecordingDraft draft = Draft();

            Stage(draft, new StageWords { Before = "S1", Name = "Log in" });

            Entries(draft).ShouldBe(["## Sign in", "Find Login"]);
            _applied.NotTaken.ShouldBe(["A stage already begins at S1, so \"Log in\" was left out."]);
        }

        [Fact]
        public void A_stage_with_no_name_or_no_search_of_the_draft_is_passed_over()
        {
            Click("Login");
            RecordingDraft draft = Draft();

            Stage(draft, new StageWords { Before = "S1", Name = " . " }, new StageWords { Before = "S2", Name = "Buy" }, new StageWords { Name = "Buy" });

            Entries(draft).ShouldBe(["Find Login"]);
            _applied.NotTaken.ShouldBeEmpty();
        }

        // ================================================================
        // Checks
        // ================================================================

        [Fact]
        public void A_check_for_words_that_appeared_after_a_click_waits_for_them_right_after_it()
        {
            Click("Login");
            Click("Cart");
            Appeared(0, "Our Products", "Sauce Labs Backpack");
            RecordingDraft draft = Draft();

            Check(draft, new CheckWords { After = "s1", Words = "products", Name = "The shop is open.", Comment = "Only shown signed in.", NotFound = "Signing in never got through." });

            Entries(draft).ShouldBe(["Find Login", "The shop is open", "Find Cart"]);
            DraftItem check = SearchesOf(draft)[1];
            (check.IsCheck, check.IsProposed).ShouldBe((true, true));
            (check.Step.FlowStepType, check.Step.ConditionType, check.Step.ConditionText).ShouldBe((FlowStepTypeEnum.SEARCH_TEXT, ConditionTypeEnum.CONTAINS, "products"));
            check.Step.CodeComment.ShouldBe("Only shown signed in.");
            check.End!.Message.ShouldBe("Signing in never got through.");
        }

        [Theory]
        [InlineData(null)]
        [InlineData("OK")]
        [InlineData("The page that lists every product the shop sells came up at last")]
        public void A_check_whose_name_will_not_do_is_named_by_its_words(string? name)
        {
            Click("Login");
            Appeared(0, "Our Products");
            RecordingDraft draft = Draft();

            Check(draft, new CheckWords { After = "S1", Words = "Our Products", Name = name });

            DraftItem check = SearchesOf(draft)[1];
            check.Step.Name.ShouldBe("Check Our Products");
            check.End!.Message.ShouldBe("Check Our Products found nothing within 10.0s");
        }

        [Theory]
        [InlineData(3)]
        [InlineData(60)]
        public void A_check_s_name_may_have_three_to_sixty_letters(int letters)
        {
            Click("Login");
            Appeared(0, "Our Products");
            RecordingDraft draft = Draft();

            Check(draft, new CheckWords { After = "S1", Words = "Our Products", Name = new string('a', letters) });

            SearchesOf(draft)[1].Step.Name.ShouldBe(new string('a', letters));
        }

        [Fact]
        public void Four_letters_are_enough_to_check_for()
        {
            Click("Login");
            Appeared(0, "Cart (1)");
            RecordingDraft draft = Draft();

            Check(draft, new CheckWords { After = "S1", Words = "Cart" });

            SearchesOf(draft)[1].Step.ConditionText.ShouldBe("Cart");
        }

        // As a note in the request shows them: quoted, and cut short with an ellipsis.
        [Theory]
        [InlineData("\"Our Products\"")]
        [InlineData("“Our Products…”")]
        [InlineData("Our Products…")]
        [InlineData("Our  Products.")]
        public void The_words_are_taken_without_the_quotes_and_the_ellipsis_round_them(string words)
        {
            Click("Login");
            Appeared(0, "Our Products for you");
            RecordingDraft draft = Draft();

            Check(draft, new CheckWords { After = "S1", Words = words });

            SearchesOf(draft)[1].Step.ConditionText.ShouldBe("Our Products");
        }

        [Fact]
        public void A_check_for_words_seen_only_after_another_click_is_left_out_and_said()
        {
            Click("Login");
            Click("Cart");
            Appeared(0, "Products");
            RecordingDraft draft = Draft();

            Check(draft, new CheckWords { After = "S2", Words = "Products" });

            Entries(draft).ShouldBe(["Find Login", "Find Cart"]);
            _applied.NotTaken.ShouldBe(["A check for \"Products\" after S2 was left out: no screenshot showed those words appear after that click."]);
        }

        [Fact]
        public void Checks_for_too_few_letters_the_same_words_again_or_no_search_are_passed_over()
        {
            Click("Login");
            Appeared(0, "Products", "Pay", "1 234 567");
            RecordingDraft draft = Draft();

            Check(draft,
                new CheckWords { After = "S1", Words = "Products", Name = "The shop is open" },
                new CheckWords { After = "S1", Words = "PRODUCTS", Name = "The shop is open again" },
                new CheckWords { After = "S1", Words = "Pay" },
                new CheckWords { After = "S1", Words = "1 234 567" },
                new CheckWords { After = "S1" },
                new CheckWords { After = "S2", Words = "Products" },
                new CheckWords { Words = "Products" });

            Entries(draft).ShouldBe(["Find Login", "The shop is open"]);
            _applied.NotTaken.ShouldBeEmpty();
        }

        [Fact]
        public void With_no_window_to_read_there_is_no_check()
        {
            Click("Login");
            Appeared(0, "Products");
            RecordingDraft draft = Draft(hasMainArea: false);

            Check(draft, new CheckWords { After = "S1", Words = "Products" });

            Entries(draft).ShouldBe(["Find Login"]);
        }

        // ================================================================
        // What makes it a test
        // ================================================================

        [Fact]
        public void A_draft_with_no_stage_gets_one_and_every_draft_ends_passed()
        {
            Click("Login");
            RecordingDraft draft = Draft();

            RecordingWordsApplier.MakeTest(draft, "Buy one item\nof every kind the shop has to sell today");
            RecordingWordsApplier.MakeTest(draft, "Again");

            Entries(draft).ShouldBe(["## Buy one item of every kind the shop has", "Find Login"]);
            FlowStep passed = draft.Items.Where(x => x.Step.FlowStepType == FlowStepTypeEnum.END_EXECUTION).ShouldHaveSingleItem().Step;
            draft.Items[^1].Step.ShouldBeSameAs(passed);
            (passed.EndExecutionAsSuccess, passed.Message).ShouldBe((true, "everything the test looks for was seen"));
        }

        [Fact]
        public void A_draft_with_a_stage_keeps_the_ones_it_has()
        {
            Click("Login");
            Click("Cart", stage: "Fill the cart");
            RecordingDraft draft = Draft();

            RecordingWordsApplier.MakeTest(draft, "Buy");

            Entries(draft).ShouldBe(["Find Login", "## Fill the cart", "Find Cart"]);
        }

        [Fact]
        public void A_draft_that_looks_for_nothing_has_no_stage_and_still_ends_passed()
        {
            RecordingDraft draft = Draft();

            RecordingWordsApplier.MakeTest(draft, "Buy");

            draft.Items.ShouldHaveSingleItem().Step.FlowStepType.ShouldBe(FlowStepTypeEnum.END_EXECUTION);
        }
    }
}
