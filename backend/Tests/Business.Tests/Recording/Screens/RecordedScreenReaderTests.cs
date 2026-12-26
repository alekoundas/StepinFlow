using System.Drawing;
using Business.Recording.Models.Session;
using Business.Recording.Screens;
using Core.Enums;
using Core.Models.Business;
using Core.Models.Dtos;
using Tests.Shared.Fakes;
using static Tests.Shared.TestToken;

namespace Business.Tests.Recording.Screens
{
    /// <summary>Every press's screenshot read whole, and each compared with the one before it, the last with the screen the recording stopped on.</summary>
    public sealed class RecordedScreenReaderTests
    {
        private readonly FakeOcrService _ocr = new FakeOcrService();
        private readonly RecordedScreenReader _reader;
        private readonly Dictionary<int, RecordedPress> _presses = new Dictionary<int, RecordedPress>();

        private const int LAST_SCREEN_DPI = 144;

        // What the fake OCR reads does not depend on the picture.
        private static readonly RecordingScreenshot LAST_SCREEN = new RecordingScreenshot(
            new DateTime(2026, 11, 8, 12, 0, 0, DateTimeKind.Utc),
            new RecordingTarget(new Rectangle(0, 0, 800, 600), LAST_SCREEN_DPI, WindowHandle.None, 0),
            new RawImage { Width = 1, Height = 1, Stride = 4, Pixels = [0, 0, 0, 255] });

        public RecordedScreenReaderTests()
        {
            _reader = new RecordedScreenReader(_ocr, new FakeImageCodecService());
        }

        private RecordedActionDto Click(int index)
        {
            _presses[index] = new RecordedPress { Index = index, MainAreaBounds = new Rectangle(0, 0, 800, 600), Dpi = 96, Screenshot = [1] };
            return new RecordedActionDto { Index = index, Kind = RecordedActionKindEnum.CLICK, ScreenshotIndex = index };
        }

        private static IReadOnlyList<OcrWord> Screen(params string[] lines)
        {
            return lines.Select((x, i) => new OcrWord { Text = x, Bounds = new Rectangle(10, 10 + i * 30, x.Length * 8, 14), LineIndex = i }).ToList();
        }

        private async Task<List<ScreenChangeDto>> ReadAsync(params RecordedActionDto[] actions)
        {
            RecordedScreens screens = await _reader.ReadAsync(actions, x => _presses.GetValueOrDefault(x), [], null, (done, total) => { }, Ct);
            return screens.Changes;
        }

        [Fact]
        public async Task Each_press_is_compared_with_the_one_before()
        {
            _ocr.ReadsWords(
                Screen("Username", "Password", "Login"),
                Screen("Products", "Sauce Labs Backpack", "Add to cart"),
                Screen("Products", "Sauce Labs Backpack", "Remove"));

            List<ScreenChangeDto> changes = await ReadAsync(Click(0), Click(3), Click(5));

            changes.Select(x => (x.ActionIndex, x.NextActionIndex)).ShouldBe([(0, 3), (3, 5)]);
            changes[0].IsNewScreen.ShouldBeTrue();
            changes[1].Appeared.ShouldBe(["Remove"]);
            changes[1].Gone.ShouldBe(["Add to cart"]);
            changes[1].IsNewScreen.ShouldBeFalse();
        }

        // Typing keeps no screenshot of its own: what it did shows at the next press.
        [Fact]
        public async Task An_action_with_no_press_is_passed_over()
        {
            _ocr.ReadsWords(Screen("Username"), Screen("Products"));
            RecordedActionDto typing = new RecordedActionDto { Index = 1, Kind = RecordedActionKindEnum.TYPING };

            List<ScreenChangeDto> changes = await ReadAsync(Click(0), typing, Click(2));

            ScreenChangeDto change = changes.ShouldHaveSingleItem();
            (change.ActionIndex, change.NextActionIndex).ShouldBe((0, 2));
            _ocr.WordReadCount.ShouldBe(2);
        }

        // For a browser, the title is the page's.
        [Fact]
        public async Task Another_title_on_the_main_area_s_window_is_a_new_title()
        {
            RecordedActionDto login = Click(0);
            login.Window = RecordedWindowEnum.MAIN_AREA;
            login.WindowTitle = "Swag Labs - Login";
            RecordedActionDto products = Click(2);
            products.Window = RecordedWindowEnum.MAIN_AREA;
            products.WindowTitle = "Swag Labs - Products";
            RecordedActionDto taskbar = Click(4);
            taskbar.Window = RecordedWindowEnum.OTHER;
            taskbar.WindowTitle = "Taskbar";

            List<ScreenChangeDto> changes = await ReadAsync(login, products, taskbar);

            (changes[0].IsNewTitle, changes[0].Title).ShouldBe((true, "Swag Labs - Products"));
            (changes[1].IsNewTitle, changes[1].Title).ShouldBe((false, null));
        }

        [Fact]
        public async Task One_press_has_nothing_to_compare_with()
        {
            List<ScreenChangeDto> changes = await ReadAsync(Click(0));

            changes.ShouldBeEmpty();
            _ocr.WordReadCount.ShouldBe(1);
        }

        // What the last click did shows only on the screen the recording stopped on.
        [Fact]
        public async Task The_last_press_is_compared_with_the_screen_the_recording_stopped_on()
        {
            _ocr.ReadsWords(
                Screen("Checkout: Overview", "Finish"),
                Screen("Checkout: Complete!", "Thank you for your order!", "Back Home"));
            RecordedActionDto finish = Click(4);
            finish.Window = RecordedWindowEnum.MAIN_AREA;
            finish.WindowTitle = "Swag Labs";
            List<(int, int)> progress = [];

            RecordedScreens screens = await _reader.ReadAsync([finish], x => _presses.GetValueOrDefault(x), [], LAST_SCREEN, (done, total) => progress.Add((done, total)), Ct);

            ScreenChangeDto change = screens.Changes.ShouldHaveSingleItem();
            (change.ActionIndex, change.NextActionIndex).ShouldBe((4, null));
            change.Appeared.ShouldContain("Thank you for your order!");
            (change.IsNewTitle, change.Title).ShouldBe((false, null));
            progress.ShouldBe([(0, 2), (1, 2), (2, 2)]);
        }

        // Each read takes about a second.
        [Fact]
        public async Task A_cancel_reads_no_further_screen()
        {
            await Should.ThrowAsync<OperationCanceledException>(() => CancelledAfterOneAsync([Click(0), Click(1)], null));
            _ocr.WordReadCount.ShouldBe(1);

            await Should.ThrowAsync<OperationCanceledException>(() => CancelledAfterOneAsync([Click(0)], LAST_SCREEN));
            _ocr.WordReadCount.ShouldBe(2);
        }

        private async Task CancelledAfterOneAsync(IReadOnlyList<RecordedActionDto> actions, RecordingScreenshot? lastScreen)
        {
            using CancellationTokenSource cancel = new CancellationTokenSource();
            Action<int, int> onProgress = (done, total) =>
            {
                if (done == 1)
                    cancel.Cancel();
            };

            await _reader.ReadAsync(actions, x => _presses.GetValueOrDefault(x), [], lastScreen, onProgress, cancel.Token);
        }

        [Fact]
        public async Task Every_line_read_is_kept_once_in_the_order_first_read()
        {
            _ocr.ReadsWords(
                Screen("Products", "Add to cart"),
                Screen("Products", "Remove"));

            RecordedScreens screens = await _reader.ReadAsync([Click(0)], x => _presses.GetValueOrDefault(x), [], LAST_SCREEN, (done, total) => { }, Ct);

            screens.Lines.ShouldBe(["Products", "Add to cart", "Remove"]);
        }

        // A screen scaled to 150% draws text half as large again, which the reader allows for.
        [Fact]
        public async Task Each_screen_is_read_at_the_dpi_it_was_captured_at()
        {
            RecordedActionDto click = Click(0);
            _presses[0] = new RecordedPress { Index = 0, MainAreaBounds = new Rectangle(0, 0, 800, 600), Dpi = 120, Screenshot = [1] };

            await _reader.ReadAsync([click], x => _presses.GetValueOrDefault(x), [], null, (done, total) => { }, Ct);
            _ocr.LastDpi.ShouldBe(120);

            await _reader.ReadAsync([click], x => _presses.GetValueOrDefault(x), [], LAST_SCREEN, (done, total) => { }, Ct);
            _ocr.LastDpi.ShouldBe(LAST_SCREEN_DPI);
        }

        // ================================================================
        // Which page each press was on
        // ================================================================

        private async Task<List<int>> PagesAsync(params RecordedActionDto[] actions)
        {
            RecordedScreens screens = await _reader.ReadAsync(actions, x => _presses.GetValueOrDefault(x), [], null, (done, total) => { }, Ct);
            screens.Pages.Select(x => x.ActionIndex).ShouldBe(actions.Select(x => x.Index));

            return screens.Pages.Select(x => x.Page).ToList();
        }

        [Fact]
        public async Task A_page_stays_the_same_page_while_only_some_of_it_changes()
        {
            _ocr.ReadsWords(
                Screen("Products", "Sauce Labs Backpack", "Add to cart"),
                Screen("Products", "Sauce Labs Backpack", "Remove"));

            (await PagesAsync(Click(0), Click(1))).ShouldBe([1, 1]);
        }

        // A menu left or a dialog closed is the page it was opened from, not one more.
        [Fact]
        public async Task A_page_come_back_to_has_the_number_it_had()
        {
            _ocr.ReadsWords(
                Screen("Username", "Password", "Login"),
                Screen("Products", "Sauce Labs Backpack", "Add to cart"),
                Screen("Your Cart", "Checkout", "Continue Shopping"),
                Screen("Products", "Sauce Labs Backpack", "Remove"),
                Screen("Username", "Password", "Login"));

            (await PagesAsync(Click(0), Click(1), Click(2), Click(3), Click(4))).ShouldBe([1, 2, 3, 2, 1]);
        }

        // A single-page application keeps most of its words and changes its title.
        [Fact]
        public async Task The_same_words_under_another_title_are_another_page()
        {
            (await PagesAsync(ClickIn("Inbox", 0), ClickIn("Sent", 1), ClickIn("Drafts", 2), ClickIn("Inbox", 3))).ShouldBe([1, 2, 3, 1]);
        }

        // A click on the taskbar has no title to go by, so the words alone say which page is behind it.
        [Fact]
        public async Task Without_a_title_it_is_the_latest_page_with_those_words()
        {
            IReadOnlyList<OcrWord> mail = Screen("Search mail", "Compose", "Settings");
            _ocr.ReadsWords(mail, mail, Screen("Your name", "Your photo", "Save"), mail);

            (await PagesAsync(ClickIn("Inbox", 0), ClickIn("Sent", 1), ClickIn("Profile", 2), Click(3))).ShouldBe([1, 2, 3, 2]);
        }

        private RecordedActionDto ClickIn(string title, int index)
        {
            RecordedActionDto click = Click(index);
            (click.Window, click.WindowTitle) = (RecordedWindowEnum.MAIN_AREA, title);

            return click;
        }

        // ================================================================
        // The line under a click
        // ================================================================

        // A click in the main area, which is at the screen's corner here.
        private RecordedActionDto ClickAt(int index, int x, int y)
        {
            RecordedActionDto click = Click(index);
            (click.LocationX, click.LocationY) = (x, y);

            return click;
        }

        private async Task<string?> LineUnderAsync(RecordedActionDto click, params ClickedElementDto[] elements)
        {
            RecordedScreens screens = await _reader.ReadAsync([click], x => _presses.GetValueOrDefault(x), elements, null, (done, total) => { }, Ct);
            return screens.LineTexts.GetValueOrDefault(click.Index);
        }

        // The element's rectangle may cut a word in half; the whole screenshot does not.
        [Fact]
        public async Task The_line_under_a_click_is_read_whole()
        {
            _ocr.ReadsWords(Screen("Accepted usernames", "standard_user", "Login"));

            (await LineUnderAsync(ClickAt(0, 20, 45))).ShouldBe("standard_user");
        }

        // The screenshot is the main area's alone, and a click is where it is on the screen.
        [Fact]
        public async Task A_click_is_found_in_a_main_area_anywhere_on_the_screen()
        {
            _ocr.ReadsWords(Screen("Accepted usernames", "standard_user", "Login"));
            RecordedActionDto click = ClickAt(0, 120, 95);
            _presses[0] = new RecordedPress { Index = 0, MainAreaBounds = new Rectangle(100, 50, 800, 600), Dpi = 96, Screenshot = [1] };

            (await LineUnderAsync(click)).ShouldBe("standard_user");
        }

        [Fact]
        public async Task Of_two_lines_on_each_other_a_click_is_on_the_smaller()
        {
            _ocr.ReadsWords([Line(0, "WELCOME", 0, 0, 400, 60), Line(1, "Sign in to go on", 10, 20, 100, 14)]);

            (await LineUnderAsync(ClickAt(0, 20, 25))).ShouldBe("Sign in to go on");
            (await LineUnderAsync(ClickAt(0, 300, 25))).ShouldBe("WELCOME");
        }

        private static OcrWord Line(int index, string text, int x, int y, int width, int height)
        {
            return new OcrWord { Text = text, Bounds = new Rectangle(x, y, width, height), LineIndex = index };
        }

        // A text field is clicked in its middle, beside its placeholder.
        [Fact]
        public async Task A_click_beside_its_words_takes_the_nearest_line_its_element_touches()
        {
            _ocr.ReadsWords(Screen("Username", "Password", "Login"));
            ClickedElementDto field = new ClickedElementDto { ActionIndex = 0, X = 5, Y = 35, Width = 400, Height = 24 };

            (await LineUnderAsync(ClickAt(0, 300, 47), field)).ShouldBe("Password");
        }

        // By how far the click is from the middle of each.
        [Theory]
        [InlineData(210, 160, "Stay signed in")]
        [InlineData(60, 130, "Email")]
        [InlineData(320, 250, "Forgot your password?")]
        public async Task An_element_with_many_lines_is_named_by_the_nearest(int x, int y, string line)
        {
            _ocr.ReadsWords(
            [
                Line(0, "Sign in", 40, 20, 200, 40),
                Line(1, "Email", 40, 100, 50, 14),
                Line(2, "Password", 40, 160, 80, 14),
                Line(3, "Forgot your password?", 260, 160, 150, 14),
                Line(4, "Stay signed in", 70, 220, 100, 14),
                Line(5, "Continue", 180, 270, 90, 20),
            ]);
            ClickedElementDto form = new ClickedElementDto { ActionIndex = 0, X = 20, Y = 10, Width = 420, Height = 300 };

            (await LineUnderAsync(ClickAt(0, x, y), form)).ShouldBe(line);
        }

        [Fact]
        public async Task A_click_on_no_words_has_no_line()
        {
            _ocr.ReadsWords(Screen("Username", "Password", "Login"));
            ClickedElementDto icon = new ClickedElementDto { ActionIndex = 0, X = 580, Y = 380, Width = 40, Height = 40 };

            (await LineUnderAsync(ClickAt(0, 600, 400), icon)).ShouldBeNull();
        }
    }
}
