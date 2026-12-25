using System.Drawing;
using Core.Enums;
using Core.Models.Business;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The Test button of an application area: which windows it matches, before it is saved.</summary>
    public sealed class TestWindowMatchHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public TestWindowMatchHandlerTests()
        {
            _app.Windows
                .With(new WindowHandle(1), "explorer", "Swag Labs photos", new Rectangle(0, 0, 500, 400))
                .With(new WindowHandle(2), "chrome", "Swag Labs - Cart", new Rectangle(100, 131, 1280, 720))
                .With(new WindowHandle(3), "chrome", "News", new Rectangle(50, 50, 640, 360))
                .With(new WindowHandle(4), "chrome", "Swag Labs", new Rectangle(200, 231, 800, 600));
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        private async Task<List<WindowMatchDto>> MatchesAsync(WindowMatchTestRequestDto form)
        {
            return (await _app.CallAsync<WindowMatchTestResultDto>("Lookup.testWindowMatch", form)).Matches;
        }

        [Fact]
        public async Task Every_window_that_matches_is_told_with_its_size_the_front_one_first()
        {
            List<WindowMatchDto> matches = await MatchesAsync(new WindowMatchTestRequestDto { ProcessName = "chrome.exe", TitlePattern = "Swag" });

            matches.Select(x => (x.Title, x.ProcessName, x.X, x.Y, x.Width, x.Height)).ShouldBe([
                ("Swag Labs - Cart", "chrome", 100, 131, 1280, 720),
                ("Swag Labs", "chrome", 200, 231, 800, 600),
            ]);
        }

        [Fact]
        public async Task A_title_can_be_matched_by_a_pattern()
        {
            List<WindowMatchDto> matches = await MatchesAsync(new WindowMatchTestRequestDto { TitlePattern = "^Swag Labs$", TitleMatchMode = TitleMatchModeEnum.REGEX });

            matches.Select(x => x.Title).ShouldBe(["Swag Labs"]);
        }

        // It would be a broken pattern.
        [Fact]
        public async Task A_title_in_plain_words_can_hold_any_character()
        {
            _app.Windows.With(new WindowHandle(9), "notepad", "Notes (draft");

            (await MatchesAsync(new WindowMatchTestRequestDto { TitlePattern = "(draft" })).ShouldHaveSingleItem().Title.ShouldBe("Notes (draft");
        }

        [Fact]
        public async Task An_area_that_keeps_the_title_bar_and_borders_is_told_the_whole_window()
        {
            List<WindowMatchDto> matches = await MatchesAsync(new WindowMatchTestRequestDto { ProcessName = "chrome", TitlePattern = "Cart", IgnoreWindowBorders = false });

            WindowMatchDto match = matches.ShouldHaveSingleItem();
            (match.X, match.Y, match.Width, match.Height).ShouldBe((92, 100, 1296, 759));
        }

        // Both are minimised, and have no size until they are back.
        [Theory]
        [InlineData(true, 1280)]
        [InlineData(false, 0)]
        public async Task The_first_match_alone_is_brought_to_the_front_when_asked_and_measured_there(bool bringsToFront, int width)
        {
            _app.Windows.Minimised.Add(new WindowHandle(2));
            _app.Windows.Minimised.Add(new WindowHandle(4));

            List<WindowMatchDto> matches = await MatchesAsync(new WindowMatchTestRequestDto { ProcessName = "chrome", TitlePattern = "Swag", BringsToFront = bringsToFront });

            matches.Select(x => x.Width).ShouldBe([width, 0]);
        }

        [Fact]
        public async Task Nothing_matching_is_an_answer_too()
        {
            (await MatchesAsync(new WindowMatchTestRequestDto { ProcessName = "notepad", BringsToFront = true })).ShouldBeEmpty();

            _app.Windows.Actions.ShouldBeEmpty();
        }

        [Fact]
        public async Task A_matcher_that_names_nothing_or_has_a_broken_pattern_is_refused()
        {
            WindowMatchTestRequestDto broken = new WindowMatchTestRequestDto { TitlePattern = "(unclosed", TitleMatchMode = TitleMatchModeEnum.REGEX };

            (await _app.RefusedAsync("Lookup.testWindowMatch", new WindowMatchTestRequestDto())).ShouldBe("Pick an application or type a title first, or this matches whatever window is in front.");
            (await _app.RefusedAsync("Lookup.testWindowMatch", broken)).ShouldStartWith("That title pattern is not a valid regex: ");
        }
    }
}
