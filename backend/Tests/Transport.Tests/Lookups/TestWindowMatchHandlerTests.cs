using System.Drawing;

using Core.Enums;
using Core.Models.Business;
using Core.Models.Dtos;
using Tests.Shared.Fakes;
using Transport.Ipc.Handlers;
using static Tests.Shared.TestToken;

namespace Transport.Tests.Lookups
{
    /// <summary>The window matcher's Test: every window it finds, measured the way the area measures one.</summary>
    public sealed class TestWindowMatchHandlerTests
    {
        private readonly FakeWindowService _windows = new FakeWindowService()
            .With(new WindowHandle(1), "explorer", "Swag Labs photos", new Rectangle(0, 0, 500, 400))
            .With(new WindowHandle(2), "chrome", "Swag Labs - Cart", new Rectangle(100, 131, 1280, 720))
            .With(new WindowHandle(3), "chrome", "News", new Rectangle(50, 50, 640, 360))
            .With(new WindowHandle(4), "chrome", "Swag Labs", new Rectangle(200, 231, 800, 600));

        private Task<ResultDto<WindowMatchTestResultDto>> TestAsync(WindowMatchTestRequestDto dto)
        {
            return new TestWindowMatchHandler(_windows).HandleAsync(dto, Ct);
        }

        [Fact]
        public async Task Every_window_that_matches_is_told_with_its_size_the_front_one_first()
        {
            ResultDto<WindowMatchTestResultDto> result = await TestAsync(new WindowMatchTestRequestDto { ProcessName = "chrome.exe", TitlePattern = "Swag" });

            result.Data!.Matches.Select(x => (x.Title, x.ProcessName, x.X, x.Y, x.Width, x.Height)).ShouldBe([
                ("Swag Labs - Cart", "chrome", 100, 131, 1280, 720),
                ("Swag Labs", "chrome", 200, 231, 800, 600),
            ]);
        }

        [Fact]
        public async Task An_area_that_keeps_the_title_bar_and_borders_is_told_the_whole_window()
        {
            ResultDto<WindowMatchTestResultDto> result = await TestAsync(new WindowMatchTestRequestDto { ProcessName = "chrome", TitlePattern = "Cart", IgnoreWindowBorders = false });

            WindowMatchDto match = result.Data!.Matches.ShouldHaveSingleItem();
            (match.X, match.Y, match.Width, match.Height).ShouldBe((92, 100, 1296, 759));
        }

        // Both are minimised, and have no size until they are back.
        [Theory]
        [InlineData(true, 1280)]
        [InlineData(false, 0)]
        public async Task The_first_match_alone_is_brought_to_the_front_when_asked_and_measured_there(bool bringsToFront, int width)
        {
            _windows.Minimised.Add(new WindowHandle(2));
            _windows.Minimised.Add(new WindowHandle(4));

            ResultDto<WindowMatchTestResultDto> result = await TestAsync(new WindowMatchTestRequestDto { ProcessName = "chrome", TitlePattern = "Swag", BringsToFront = bringsToFront });

            result.Data!.Matches.Select(x => x.Width).ShouldBe([width, 0]);
        }

        [Fact]
        public async Task A_matcher_that_names_nothing_or_has_a_broken_pattern_is_refused()
        {
            ResultDto<WindowMatchTestResultDto> nothing = await TestAsync(new WindowMatchTestRequestDto());
            ResultDto<WindowMatchTestResultDto> broken = await TestAsync(new WindowMatchTestRequestDto { TitlePattern = "(unclosed", TitleMatchMode = TitleMatchModeEnum.REGEX });

            nothing.ErrorMessage.ShouldStartWith("Pick an application or type a title first");
            broken.ErrorMessage.ShouldStartWith("That title pattern is not a valid regex");
        }
    }
}
