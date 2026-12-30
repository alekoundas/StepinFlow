using System.Globalization;
using Business.FlowScript.Export.Writers.Header;
using Business.FlowScript.Export.Writers.Steps;
using Core.Enums;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Export.Writers
{
    /// <summary>
    /// What every line is laid out by, each through a writer that uses it.
    /// </summary>
    public sealed class BaseWriterTests
    {
        // Lined up in a column, and two spaces past it when what stands before is too long for it.
        [Theory]
        [InlineData("1234567890123", "<[ 1234567890123 ]> monitor primary")]
        [InlineData("12345678901234", "<[ 12345678901234 ]>  monitor primary")]
        [InlineData("123456789012345", "<[ 123456789012345 ]>  monitor primary")]
        public void What_follows_a_name_starts_in_its_column(string name, string line)
        {
            new AreaWriter(new FlowArea { Name = name, Type = FlowAreaTypeEnum.MONITOR }).Write().ShouldBe(line);
        }

        // A minus and a comma of the PC's own would make a file only that PC could read.
        [Fact]
        public void Numbers_are_written_the_same_whatever_language_the_PC_is_in()
        {
            CultureInfo before = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("sv-SE");

                new PointWriter(new FlowPoint { Name = "Menu", OffsetMode = AreaSizingModeEnum.ABSOLUTE_PX, LocationX = -12, LocationY = -5, AuthoredDpi = 120 }).Write().ShouldBe("<[ Menu ]>          on screen   offset -12 -5   at 120dpi");
                new PointWriter(new FlowPoint { Name = "Menu", OffsetMode = AreaSizingModeEnum.RATIO, RatioX = -0.5f, RatioY = 0.25f }).Write().ShouldBe("<[ Menu ]>          on screen   ratio -0.50 0.25");
                new SearchImageWriter(new FlowStep { Name = "x", FlowStepTemplates = [new FlowStepTemplate { Accuracy = 0.95f, FlowTemplate = new FlowTemplate { Name = "a.png" } }] }).Write().ShouldBe("Find Image      <[ x ]>   template <[ a.png ]> accuracy 0.95");
            }
            finally
            {
                CultureInfo.CurrentCulture = before;
            }
        }

        // As fine as the forms keep a position, which is a hundredth of a percent: 0.2 px of 1920.
        [Theory]
        [InlineData(0f, "0.00")]
        [InlineData(1f, "1.00")]
        [InlineData(0.5f, "0.50")]
        [InlineData(0.125f, "0.125")]
        [InlineData(0.1234f, "0.1234")]
        [InlineData(0.9999f, "0.9999")]
        [InlineData(0.0001f, "0.0001")]
        [InlineData(-0.0567f, "-0.0567")]
        [InlineData(0.33333f, "0.3333")]
        public void A_ratio_has_two_decimals_and_two_more_when_it_needs_them(float ratio, string text)
        {
            new PointWriter(new FlowPoint { Name = "Menu", OffsetMode = AreaSizingModeEnum.RATIO, RatioX = ratio, RatioY = 1 }).Write().ShouldBe($"<[ Menu ]>          on screen   ratio {text} 1.00");
        }

        [Fact]
        public void Writing_a_line_twice_gives_the_same_line()
        {
            WaitWriter writer = new WaitWriter(new FlowStep { WaitForMilliseconds = 800 });

            writer.Write().ShouldBe("Wait            800ms");
            writer.Write().ShouldBe("Wait            800ms");
        }
    }
}
