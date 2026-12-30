using System.Drawing;
using Core.Models.Business;
using Core.Ports;
using Shouldly;
using Xunit;

namespace Tests.Shared.Ports
{
    /// <summary>
    /// What Business counts on from a screenshot on any system. Windows' service passes these on the
    /// screen the tests execute on, and so does the fake that stands in for it.
    /// </summary>
    public abstract class BaseScreenshotServiceTests
    {
        protected abstract IScreenshotService Screenshots { get; }

        /// <summary>False where no monitor shows anything, as while the PC is locked.</summary>
        protected virtual bool IsShown
        {
            get { return true; }
        }

        [Theory]
        [InlineData(0, 10)]
        [InlineData(10, 0)]
        [InlineData(-10, 10)]
        [InlineData(10, -10)]
        public void An_empty_rectangle_gives_an_empty_screenshot(int width, int height)
        {
            Screenshots.Capture(new Rectangle(0, 0, width, height)).IsEmpty.ShouldBeTrue();
        }

        [Fact]
        public void A_screenshot_is_as_big_as_its_rectangle()
        {
            Assert.SkipUnless(IsShown, "Nothing is on the screen here.");

            RawImage screenshot = Screenshots.Capture(new Rectangle(3, 5, 33, 21));

            ShouldBeWhole(screenshot, 33, 21);
        }

        [Fact]
        public void Where_no_monitor_is_it_is_as_big_and_black()
        {
            Assert.SkipUnless(IsShown, "Nothing is on the screen here.");

            RawImage screenshot = Screenshots.Capture(new Rectangle(-32000, -32000, 160, 28));

            ShouldBeWhole(screenshot, 160, 28);
            screenshot.Pixels.ShouldAllBe(x => x == 0);
        }

        private static void ShouldBeWhole(RawImage screenshot, int width, int height)
        {
            (screenshot.Width, screenshot.Height).ShouldBe((width, height));
            screenshot.Stride.ShouldBeGreaterThanOrEqualTo(width * 4);
            screenshot.Pixels.Length.ShouldBe(screenshot.Stride * height);
        }
    }
}
