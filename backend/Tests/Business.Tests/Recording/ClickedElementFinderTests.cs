using System.Drawing;
using Business.Recording.Elements;
using Business.Recording.Models.Session;
using Business.Tests.Fakes;
using Core.Enums;
using Core.Models.Business;
using Core.Models.Dtos;
using Tests.Shared.Fakes;
using static Tests.Shared.TestToken;

namespace Business.Tests.Recording
{
    /// <summary>
    /// What each click hit: found in the main area's screenshot from before the press, at the
    /// press's place inside it, with the text on it read.
    /// </summary>
    public sealed class ClickedElementFinderTests : IDisposable
    {
        private static readonly Rectangle MAIN_AREA = new Rectangle(100, 50, 800, 600);

        private readonly FakeElementLocator _locator = new FakeElementLocator();
        private readonly FakeOcrService _ocr = new FakeOcrService();
        private readonly FakeImageMatchService _matcher = new FakeImageMatchService();
        private readonly ClickedElementFinder _finder;
        private readonly Dictionary<int, RecordedPress> _presses = new Dictionary<int, RecordedPress>();
        private readonly Dictionary<int, AccessibleElement> _pressed = new Dictionary<int, AccessibleElement>();
        private readonly Dictionary<int, ClickedElementDto> _foundWhileAsking = new Dictionary<int, ClickedElementDto>();

        public ClickedElementFinderTests()
        {
            _finder = new ClickedElementFinder(_locator, _ocr, new FakeImageCodecService(), _matcher);
        }

        public void Dispose()
        {
            _finder.Dispose();
        }

        private RecordedActionDto Click(int index, int screenX, int screenY, RecordedActionKindEnum kind = RecordedActionKindEnum.CLICK, int dpi = 96)
        {
            _presses[index] = new RecordedPress { Index = index, MainAreaBounds = MAIN_AREA, Dpi = dpi, Screenshot = [1] };
            return new RecordedActionDto { Index = index, Kind = kind, LocationX = screenX, LocationY = screenY, ScreenshotIndex = index, PressIndex = index };
        }

        private Task<IReadOnlyList<ClickedElementDto>> FindAsync(params RecordedActionDto[] actions)
        {
            return _finder.FindAsync(actions, x => _presses.GetValueOrDefault(x), x => _pressed.GetValueOrDefault(x), _foundWhileAsking, (done, total) => { }, Ct);
        }

        [Fact]
        public async Task A_click_is_found_at_its_place_in_the_main_area_and_its_text_read()
        {
            _ocr.Reads("Sign  in\n");

            IReadOnlyList<ClickedElementDto> elements = await FindAsync(Click(0, 400, 350));

            _locator.Located.ShouldBe([new Point(300, 300)]);
            ClickedElementDto found = elements.ShouldHaveSingleItem();
            (found.ActionIndex, found.X, found.Y, found.Width, found.Height).ShouldBe((0, 280, 290, 40, 20));
            found.Text.ShouldBe("Sign in");
            found.FoundBy.ShouldBe(ElementFoundByEnum.MODEL);
            found.Image.ShouldNotBeEmpty();
        }

        // Faint text on a small button often reads only when enlarged.
        [Fact]
        public async Task Text_that_does_not_read_is_read_again_at_twice_the_size()
        {
            _ocr.Reads("", "+ New");

            IReadOnlyList<ClickedElementDto> elements = await FindAsync(Click(0, 400, 350));

            elements.Single().Text.ShouldBe("+ New");
            _ocr.ReadCount.ShouldBe(2);
        }

        // An empty page looks the same everywhere, so a search for it clicks wherever it looks first.
        [Fact]
        public async Task A_box_around_the_click_with_nothing_to_see_in_it_is_told_apart()
        {
            _locator.FoundBy = ElementFoundByEnum.FALLBACK;
            _matcher.ShowsDetail = false;

            IReadOnlyList<ClickedElementDto> elements = await FindAsync(Click(0, 400, 350));

            ClickedElementDto found = elements.ShouldHaveSingleItem();
            found.FoundBy.ShouldBe(ElementFoundByEnum.NOTHING);
            found.Note.ShouldBe("There is nothing to see there, so a search for it would find the wrong place.");
        }

        [Theory]
        [InlineData(ElementFoundByEnum.MODEL, "", false)]
        [InlineData(ElementFoundByEnum.FALLBACK, "Cancel", false)]
        [InlineData(ElementFoundByEnum.FALLBACK, "", true)]
        public async Task An_element_words_or_a_picture_with_something_in_it_stays_as_it_was_found(ElementFoundByEnum foundBy, string text, bool showsDetail)
        {
            _locator.FoundBy = foundBy;
            _locator.Note = "The locator's own.";
            _ocr.Reads(text);
            _matcher.ShowsDetail = showsDetail;

            IReadOnlyList<ClickedElementDto> elements = await FindAsync(Click(0, 400, 350));

            ClickedElementDto found = elements.ShouldHaveSingleItem();
            found.FoundBy.ShouldBe(foundBy);
            found.Note.ShouldBe("The locator's own.");
        }

        [Fact]
        public async Task A_press_outside_the_main_area_finds_nothing()
        {
            IReadOnlyList<ClickedElementDto> elements = await FindAsync(Click(0, 20, 20));

            elements.ShouldBeEmpty();
            _locator.Located.ShouldBeEmpty();
        }

        // A step marked instead of a click too: a notification may read the words there.
        [Fact]
        public async Task Only_presses_with_a_screenshot_are_looked_at()
        {
            RecordedActionDto typing = new RecordedActionDto { Index = 1, Kind = RecordedActionKindEnum.TYPING };
            RecordedActionDto withoutScreenshot = new RecordedActionDto { Index = 2, Kind = RecordedActionKindEnum.CLICK, LocationX = 400, LocationY = 350 };

            IReadOnlyList<ClickedElementDto> elements = await FindAsync(
                Click(0, 400, 350),
                typing,
                withoutScreenshot,
                Click(3, 500, 400, RecordedActionKindEnum.DRAG),
                Click(4, 450, 380, RecordedActionKindEnum.CHECK),
                Click(5, 450, 420, RecordedActionKindEnum.SUBSTITUTE));

            elements.Select(x => x.ActionIndex).ShouldBe([0, 3, 4, 5]);
        }

        // Hundreds of megabytes the app has no use for until the next recording.
        [Fact]
        public async Task The_model_is_let_go_after_the_batch()
        {
            await FindAsync(Click(0, 400, 350));

            _locator.IsLoaded.ShouldBeFalse();
            _locator.UnloadCount.ShouldBe(1);
        }

        // ================================================================
        // By the edges its application gives
        // ================================================================

        // As in a text field clicked beside its words.
        [Fact]
        public async Task What_the_model_did_not_find_is_cut_by_its_applications_edges()
        {
            _locator.FoundBy = ElementFoundByEnum.FALLBACK;
            _locator.Note = "The model found nothing.";
            _ocr.Reads("Username", "me");
            _pressed[0] = new AccessibleElement { Role = "text field", Bounds = new Rectangle(260, 330, 292, 39) };

            IReadOnlyList<ClickedElementDto> elements = await FindAsync(Click(0, 400, 350));

            ClickedElementDto found = elements.ShouldHaveSingleItem();
            (found.X, found.Y, found.Width, found.Height).ShouldBe((160, 280, 292, 39));
            (found.Text, found.FoundBy, found.Note).ShouldBe(("Username", ElementFoundByEnum.APPLICATION, null));
            _ocr.ReadCount.ShouldBe(1);
        }

        [Fact]
        public async Task What_the_model_found_stays_as_the_model_found_it()
        {
            _ocr.Reads("Username");
            _pressed[0] = new AccessibleElement { Role = "text field", Bounds = new Rectangle(260, 330, 292, 39) };

            IReadOnlyList<ClickedElementDto> elements = await FindAsync(Click(0, 400, 350));

            ClickedElementDto found = elements.ShouldHaveSingleItem();
            (found.X, found.Width, found.FoundBy).ShouldBe((280, 40, ElementFoundByEnum.MODEL));
        }

        // What it sits in, edges the click is not in, a field with something typed in it, an empty one,
        // and one with only an icon in it.
        [Theory]
        [InlineData("group", 330, false, "Username")]
        [InlineData("text field", 300, false, "Username")]
        [InlineData("text field", 330, true, "John Smith")]
        [InlineData("text field", 330, false, "")]
        [InlineData("text field", 330, false, "Q")]
        public async Task The_box_stays_where_its_applications_edges_would_not_do(string role, int top, bool isFilled, string read)
        {
            _locator.FoundBy = ElementFoundByEnum.FALLBACK;
            _ocr.Reads(read);
            _pressed[0] = new AccessibleElement { Role = role, Bounds = new Rectangle(260, top, 292, 39), IsFilled = isFilled };

            IReadOnlyList<ClickedElementDto> elements = await FindAsync(Click(0, 400, 350));

            ClickedElementDto found = elements.ShouldHaveSingleItem();
            (found.X, found.Y, found.Width, found.FoundBy).ShouldBe((280, 290, 40, ElementFoundByEnum.FALLBACK));
        }

        // Bigger is a card or a page of text. At 200% a field has twice the pixels.
        [Theory]
        [InlineData(96, 640, 160, ElementFoundByEnum.APPLICATION)]
        [InlineData(96, 641, 160, ElementFoundByEnum.FALLBACK)]
        [InlineData(96, 640, 161, ElementFoundByEnum.FALLBACK)]
        [InlineData(192, 700, 320, ElementFoundByEnum.APPLICATION)]
        [InlineData(192, 700, 321, ElementFoundByEnum.FALLBACK)]
        public async Task How_big_its_edges_may_be_goes_by_the_monitors_scale(int dpi, int width, int height, ElementFoundByEnum foundBy)
        {
            _locator.FoundBy = ElementFoundByEnum.FALLBACK;
            _ocr.Reads("Username");
            _pressed[0] = new AccessibleElement { Role = "text field", Bounds = new Rectangle(110, 200, width, height) };

            IReadOnlyList<ClickedElementDto> elements = await FindAsync(Click(0, 400, 350, dpi: dpi));

            elements.ShouldHaveSingleItem().FoundBy.ShouldBe(foundBy);
        }

        [Fact]
        public async Task Edges_that_go_on_past_the_main_area_end_at_it()
        {
            _locator.FoundBy = ElementFoundByEnum.FALLBACK;
            _ocr.Reads("Order 1024");
            _pressed[0] = new AccessibleElement { Role = "list item", Bounds = new Rectangle(40, 330, 300, 39) };

            IReadOnlyList<ClickedElementDto> elements = await FindAsync(Click(0, 200, 350));

            ClickedElementDto found = elements.ShouldHaveSingleItem();
            (found.X, found.Y, found.Width, found.Height).ShouldBe((0, 280, 240, 39));
        }

        // ================================================================
        // A check asked about while the recording is paused
        // ================================================================

        [Fact]
        public async Task A_press_is_found_while_asking_and_the_model_stays_loaded_for_the_next()
        {
            _ocr.Reads("Remove");
            RecordedActionDto check = Click(0, 400, 350, RecordedActionKindEnum.CHECK);

            ClickedElementDto? found = await _finder.FindAtAsync(_presses[0], check.LocationX, check.LocationY, null, Ct);

            found.ShouldNotBeNull().Text.ShouldBe("Remove");
            (found.X, found.Y).ShouldBe((280, 290));
            _locator.IsLoaded.ShouldBeTrue();
            _locator.UnloadCount.ShouldBe(0);
        }

        // Found once, and given its action's number, which it had none of while recording.
        [Fact]
        public async Task The_stop_takes_a_press_found_while_asking_as_it_was_and_lets_the_model_go()
        {
            _ocr.Reads("Remove", "Checkout");
            RecordedActionDto check = Click(0, 400, 350, RecordedActionKindEnum.CHECK);
            _foundWhileAsking[0] = (await _finder.FindAtAsync(_presses[0], check.LocationX, check.LocationY, null, Ct))!;
            check.Index = 4;

            IReadOnlyList<ClickedElementDto> elements = await FindAsync(check, Click(5, 500, 400));

            elements.Select(x => (x.ActionIndex, x.Text)).ShouldBe([(4, "Remove"), (5, "Checkout")]);
            _locator.Located.Count.ShouldBe(2);
            _locator.IsLoaded.ShouldBeFalse();
        }

        [Fact]
        public async Task A_recording_discarded_with_the_model_loaded_lets_it_go()
        {
            RecordedActionDto check = Click(0, 400, 350, RecordedActionKindEnum.CHECK);
            await _finder.FindAtAsync(_presses[0], check.LocationX, check.LocationY, null, Ct);

            _finder.Unload();

            _locator.IsLoaded.ShouldBeFalse();
        }
    }
}
