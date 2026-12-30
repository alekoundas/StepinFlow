using System.Globalization;

using Business.FlowScript.Import.Parsers.Header;
using Business.FlowScript.Import.Parsers.Steps;
using Business.FlowScript.Models;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Import.Parsers
{
    /// <summary>
    /// The values every parser reads the same way, each through a line that has one: what counts as
    /// one, up to its limits, and what does not.
    /// </summary>
    public sealed class BaseParserTests
    {
        private readonly LinesAbove _above = new LinesAbove();

        // ================================================================
        // A whole number, a number
        // ================================================================

        private int WholeNumber(string text)
        {
            return new CursorScrollParser(TestLine.Tokens("Scroll down " + text), _above.Scope).Parse().LoopCount;
        }

        [Theory]
        [InlineData("0", 0)]
        [InlineData("007", 7)]
        [InlineData("2147483647", int.MaxValue)]
        [InlineData("-2147483648", int.MinValue)]
        public void A_whole_number_is_read_up_to_the_limits_of_its_column(string text, int number)
        {
            WholeNumber(text).ShouldBe(number);
        }

        [Theory]
        [InlineData("2147483648")]
        [InlineData("-2147483649")]
        [InlineData("1.0")]
        [InlineData("1,000")]
        [InlineData("5x")]
        [InlineData("+5")]
        [InlineData("-")]
        [InlineData("five")]
        public void Anything_else_is_no_whole_number(string text)
        {
            TestLine.Refusal(() => WholeNumber(text)).ShouldBe((13, $"Unexpected \"{text}\", expected a whole number."));
        }

        private float Number(string text)
        {
            return new PointParser(TestLine.Tokens($"<[ Menu ]> on screen ratio {text} 0"), _above.Scope).Parse().RatioX;
        }

        [Theory]
        [InlineData("1", 1f)]
        [InlineData("0.97", 0.97f)]
        [InlineData("0.123456", 0.123456f)]
        [InlineData("-0.5", -0.5f)]
        public void A_number_may_have_decimals_after_a_point(string text, float number)
        {
            Number(text).ShouldBe(number);
        }

        [Theory]
        [InlineData("0,5")]
        [InlineData("1.2.3")]
        [InlineData("50%")]
        [InlineData("5ms")]
        [InlineData(".5")]
        [InlineData("half")]
        public void Anything_else_is_no_number(string text)
        {
            TestLine.Refusal(() => Number(text)).ShouldBe((28, $"Unexpected \"{text}\", expected a number."));
        }

        // Swedish has a decimal comma and a minus of its own.
        [Fact]
        public void A_file_reads_the_same_whatever_the_PC_writes_its_own_numbers_with()
        {
            CultureInfo before = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("sv-SE");
            try
            {
                WholeNumber("-5").ShouldBe(-5);
                Number("-0.25").ShouldBe(-0.25f);
            }
            finally
            {
                CultureInfo.CurrentCulture = before;
            }
        }

        // ================================================================
        // A number with its unit
        // ================================================================

        private int Milliseconds(string text)
        {
            return new WaitParser(TestLine.Tokens("Wait " + text), _above.Scope).Parse().WaitForMilliseconds;
        }

        [Theory]
        [InlineData("0ms", 0)]
        [InlineData("800ms", 800)]
        [InlineData("2147483647ms", int.MaxValue)]
        public void A_time_is_a_whole_number_of_milliseconds(string text, int milliseconds)
        {
            Milliseconds(text).ShouldBe(milliseconds);
        }

        [Theory]
        [InlineData("800")]
        [InlineData("-1ms")]
        [InlineData("1.5ms")]
        [InlineData("15s")]
        [InlineData("800MS")]
        [InlineData("2147483648ms")]
        [InlineData("ms")]
        public void Anything_else_is_no_time(string text)
        {
            TestLine.Refusal(() => Milliseconds(text)).ShouldBe((6, $"Unexpected \"{text}\", expected a number ending in \"ms\"."));
        }

        private static int Dpi(string text)
        {
            return new TemplateParser(TestLine.Tokens("<[ a.png ]> click 1 2 at " + text)).Parse().AuthoredDpi;
        }

        [Theory]
        [InlineData("1dpi", 1)]
        [InlineData("120dpi", 120)]
        public void A_DPI_is_a_whole_number_above_zero(string text, int dpi)
        {
            Dpi(text).ShouldBe(dpi);
        }

        [Theory]
        [InlineData("120")]
        [InlineData("0dpi")]
        [InlineData("-96dpi")]
        [InlineData("1.5dpi")]
        [InlineData("120DPI")]
        [InlineData("dpi")]
        public void Anything_else_is_no_DPI(string text)
        {
            TestLine.Refusal(() => Dpi(text)).ShouldBe((26, $"Unexpected \"{text}\", expected a number ending in \"dpi\"."));
        }

        // ================================================================
        // Two numbers in one word
        // ================================================================

        private static (int Width, int Height) Size(string text)
        {
            FlowTemplate template = new TemplateParser(TestLine.Tokens("<[ a.png ]> click 1 2 captured " + text)).Parse();

            return (template.AuthoredFlowAreaWidth, template.AuthoredFlowAreaHeight);
        }

        [Fact]
        public void A_size_is_two_whole_numbers_joined_by_an_x()
        {
            Size("1920x1080").ShouldBe((1920, 1080));
        }

        [Theory]
        [InlineData("800")]
        [InlineData("800x")]
        [InlineData("x600")]
        [InlineData("800X600")]
        [InlineData("8.5x6")]
        [InlineData("8x6.5")]
        [InlineData("1x2x3")]
        public void Anything_else_is_no_size(string text)
        {
            TestLine.Refusal(() => Size(text)).ShouldBe((32, $"Unexpected \"{text}\", expected a width and a height joined by \"x\"."));
        }

        private (int Width, int Height) AspectRatio(string text)
        {
            FlowArea area = new AreaParser(TestLine.Tokens("<[ A ]> monitor primary scales with area " + text), _above.Scope).Parse();

            return (area.AspectRatioWidth, area.AspectRatioHeight);
        }

        [Theory]
        [InlineData("16:9", 16, 9)]
        [InlineData("9:16", 9, 16)]
        [InlineData("1:1", 1, 1)]
        public void An_aspect_ratio_is_two_whole_numbers_above_zero_joined_by_a_colon(string text, int width, int height)
        {
            AspectRatio(text).ShouldBe((width, height));
        }

        [Theory]
        [InlineData("16")]
        [InlineData("16:")]
        [InlineData("16x9")]
        [InlineData("16:9:1")]
        [InlineData("0:9")]
        [InlineData("16:0")]
        [InlineData("-16:9")]
        [InlineData("16:-9")]
        [InlineData("1.5:1")]
        [InlineData("wide")]
        public void Anything_else_is_no_aspect_ratio(string text)
        {
            TestLine.Refusal(() => AspectRatio(text)).ShouldBe((42, $"Unexpected \"{text}\", expected an aspect ratio such as \"16:9\"."));
        }

        // ================================================================
        // What a refusal says
        // ================================================================

        // Every word passed over since the last one read could have stood there, and none before it.
        [Fact]
        public void A_refusal_names_all_that_could_have_stood_there()
        {
            TestLine.Refusal(() => Milliseconds("800ms now")).ShouldBe((12, """Unexpected "now", expected "to" or the end of the line."""));
            TestLine.Refusal(() => Milliseconds("800ms to 900ms now")).ShouldBe((21, """Unexpected "now", expected the end of the line."""));
        }

        // The tokenizer gives every quote a text, if only an empty one, and a parser takes nothing on trust.
        [Fact]
        public void A_quote_without_its_text_is_refused()
        {
            List<ScriptToken> stage = TestLine.Tokens("## Sign in").ToList();
            stage.RemoveAll(x => x.Value == "Sign in");
            TestLine.Refusal(() => new StageMarkerParser(stage, _above.Scope).Parse()).ShouldBe((11, "Unexpected end of the line."));

            List<ScriptToken> check = TestLine.Tokens("Check Value <[ Large ]> <[ {{Read the total}} ]> is empty").ToList();
            check.RemoveAll(x => x.Value == "{{Read the total}}");
            TestLine.Refusal(() => new CheckValueParser(check, _above.Scope).Parse()).ShouldBe((47, """Unexpected "]>"."""));

            List<ScriptToken> id = TestLine.Tokens("Id: 8f14e45f-ea2b-4c3f-9f1a-77f0d2a3b111").ToList();
            id.RemoveAll(x => x.Value.StartsWith("8f14e45f", StringComparison.Ordinal));
            TestLine.Refusal(() => new FlowIdParser(id).Parse()).ShouldBe((41, "Unexpected end of the line, expected an id."));
        }
    }
}
