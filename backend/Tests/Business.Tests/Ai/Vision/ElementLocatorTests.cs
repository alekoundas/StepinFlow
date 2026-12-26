using System.Drawing;
using Business.Ai.Vision;
using Business.Ai.Vision.Models;
using Core.Enums;
using Core.Models.Business;
using Core.Paths;
using Tests.Shared;

namespace Business.Tests.Ai.Vision
{
    /// <summary>
    /// The element under a click, by a model that sees one around every coloured pixel. Where it
    /// has nothing to say, the element is a box around the click and the note says why.
    /// </summary>
    public sealed class ElementLocatorTests : IDisposable
    {
        private const string NO_MODEL = "The element model is not installed, so this is a box around the click.";
        private const string NO_ELEMENT = "The model found no element under the click, so this is a box around it.";
        private const string TOO_BIG = "The element is bigger than the 640 pixels looked at around the click, so this is a box around it.";

        private readonly PathService _paths;
        private readonly ElementLocator _locator;

        public ElementLocatorTests()
        {
            string folder = Directory.CreateTempSubdirectory("stepinflow-elements-").FullName;
            _paths = new PathService(folder, aiModelsPath: Path.Combine(folder, "AiModels"));
            _locator = new ElementLocator(_paths);
        }

        public void Dispose()
        {
            _locator.Dispose();
            Directory.Delete(_paths.GetAppDataPath(), recursive: true);
        }

        private void LoadModel(float reach)
        {
            TestModelFiles.WriteElementDetector(_paths, reach);
            _locator.Load().ShouldBeTrue();
        }

        // A black screenshot with a few coloured pixels in it.
        private static RawImage Screenshot(int width, int height, params (int X, int Y, Color Colour)[] pixels)
        {
            RawImage image = new RawImage { Width = width, Height = height, Stride = width * 4, Pixels = new byte[width * height * 4] };
            foreach ((int x, int y, Color colour) in pixels)
            {
                int at = (y * image.Stride) + (x * 4);
                image.Pixels[at] = colour.B;
                image.Pixels[at + 1] = colour.G;
                image.Pixels[at + 2] = colour.R;
            }

            return image;
        }

        private static void ShouldBeAroundTheClick(LocatedElement element, Rectangle bounds, string note)
        {
            (element.FoundBy, element.Bounds, element.Score, element.Note).ShouldBe((ElementFoundByEnum.FALLBACK, bounds, null, note));
        }

        // ================================================================
        // What the model found
        // ================================================================

        // Cells of 8 pixels, and two of them to each side of the middle of the one at 96.
        [Fact]
        public void The_element_under_the_click_is_the_one_the_model_found()
        {
            LoadModel(reach: 2);

            LocatedElement element = _locator.Locate(Screenshot(640, 640, (98, 103, Color.Red)), new Point(90, 110), 96);

            (element.FoundBy, element.Bounds, element.Note).ShouldBe((ElementFoundByEnum.MODEL, Rectangle.FromLTRB(84, 84, 116, 116), null));
            element.Score.ShouldNotBeNull().ShouldBe(1f, 0.001f);
        }

        [Fact]
        public void The_model_says_how_sure_it_is()
        {
            LoadModel(reach: 2);

            LocatedElement element = _locator.Locate(Screenshot(640, 640, (100, 100, Color.FromArgb(128, 0, 0))), new Point(100, 100), 96);

            element.Score.ShouldNotBeNull().ShouldBe(0.52f, 0.001f);
        }

        // Of a big screenshot, the 640 pixels around the click, moved in where the screenshot ends.
        [Theory]
        [InlineData(500, 400, 488, 388)]
        [InlineData(20, 10, 4, 0)]
        [InlineData(990, 790, 972, 772)]
        public void Where_the_element_is_counts_from_the_screenshot_s_corner(int clickX, int clickY, int left, int top)
        {
            LoadModel(reach: 2);
            RawImage screenshot = Screenshot(1000, 800, (clickX, clickY, Color.Red));

            LocatedElement element = _locator.Locate(screenshot, new Point(clickX, clickY), 96);

            element.FoundBy.ShouldBe(ElementFoundByEnum.MODEL);
            element.Bounds.Location.ShouldBe(new Point(left, top));
            element.Bounds.Contains(clickX, clickY).ShouldBeTrue();
        }

        [Fact]
        public void An_element_ends_where_the_screenshot_does()
        {
            LoadModel(reach: 2);

            LocatedElement element = _locator.Locate(Screenshot(100, 80, (95, 75, Color.Red)), new Point(95, 75), 96);

            (element.FoundBy, element.Bounds).ShouldBe((ElementFoundByEnum.MODEL, Rectangle.FromLTRB(76, 60, 100, 80)));
        }

        // The blue one is the row, the red one the icon in it.
        [Fact]
        public void A_click_on_an_icon_in_a_row_is_the_icon()
        {
            LoadModel(reach: 2);
            RawImage screenshot = Screenshot(640, 640, (300, 300, Color.Blue), (300, 300, Color.FromArgb(200, 0, 255)));

            _locator.Locate(screenshot, new Point(300, 300), 96).Bounds.ShouldBe(Rectangle.FromLTRB(284, 284, 316, 316));
            _locator.Locate(screenshot, new Point(250, 300), 96).Bounds.ShouldBe(Rectangle.FromLTRB(240, 240, 368, 368));
        }

        // ================================================================
        // A box around the click
        // ================================================================

        [Fact]
        public void Without_the_model_it_is_a_box_around_the_click()
        {
            _locator.Load().ShouldBeFalse();

            ShouldBeAroundTheClick(_locator.Locate(Screenshot(640, 640), new Point(300, 200), 96), new Rectangle(268, 168, 64, 64), NO_MODEL);
        }

        // As big as it looks on that monitor. 0 is a monitor that did not say.
        [Theory]
        [InlineData(96, 64)]
        [InlineData(192, 128)]
        [InlineData(144, 96)]
        [InlineData(0, 64)]
        public void The_box_grows_with_the_monitor_s_scale(int dpi, int size)
        {
            Rectangle bounds = _locator.Locate(Screenshot(640, 640), new Point(300, 300), dpi).Bounds;

            bounds.ShouldBe(new Rectangle(300 - (size / 2), 300 - (size / 2), size, size));
        }

        [Fact]
        public void The_box_ends_where_the_screenshot_does()
        {
            _locator.Locate(Screenshot(640, 640), new Point(10, 630), 96).Bounds.ShouldBe(Rectangle.FromLTRB(0, 598, 42, 640));
        }

        [Fact]
        public void A_click_on_nothing_the_model_knows_is_a_box_around_it()
        {
            LoadModel(reach: 2);
            RawImage screenshot = Screenshot(640, 640, (100, 100, Color.Red));

            ShouldBeAroundTheClick(_locator.Locate(screenshot, new Point(300, 300), 96), new Rectangle(268, 268, 64, 64), NO_ELEMENT);
        }

        // Its cells of 32 pixels reach 192 to each side, past one edge of the 640 around the click.
        [Theory]
        [InlineData(176, 336)]
        [InlineData(464, 336)]
        [InlineData(336, 176)]
        [InlineData(336, 464)]
        public void An_element_that_goes_on_past_what_the_model_saw_is_a_box_around_the_click(int x, int y)
        {
            LoadModel(reach: 6);

            LocatedElement cut = _locator.Locate(Screenshot(2000, 2000, (680 + x, 680 + y, Color.Blue)), new Point(1000, 1000), 96);
            LocatedElement whole = _locator.Locate(Screenshot(640, 640, (x, y, Color.Blue)), new Point(320, 320), 96);

            ShouldBeAroundTheClick(cut, new Rectangle(968, 968, 64, 64), TOO_BIG);

            // Past the edge of the screenshot itself there is nothing more of it.
            whole.FoundBy.ShouldBe(ElementFoundByEnum.MODEL);
            whole.Bounds.ShouldBe(Rectangle.Intersect(new Rectangle(x - 192, y - 192, 384, 384), new Rectangle(0, 0, 640, 640)));
        }

        // As near to the edge as that, it most likely goes on: the model is a pixel or two out.
        [Theory]
        [InlineData(208, 336)]
        [InlineData(432, 336)]
        [InlineData(336, 208)]
        [InlineData(336, 432)]
        public void An_element_that_ends_two_pixels_before_the_edge_counts_as_going_on(int x, int y)
        {
            RawImage screenshot = Screenshot(2000, 2000, (680 + x, 680 + y, Color.Blue));

            LoadModel(reach: 206 / 32f);
            ShouldBeAroundTheClick(_locator.Locate(screenshot, new Point(1000, 1000), 96), new Rectangle(968, 968, 64, 64), TOO_BIG);
            _locator.Unload();

            LoadModel(reach: 205 / 32f);
            _locator.Locate(screenshot, new Point(1000, 1000), 96).FoundBy.ShouldBe(ElementFoundByEnum.MODEL);
        }

        // ================================================================
        // The model's file
        // ================================================================

        [Fact]
        public void A_download_that_stopped_half_way_is_no_model()
        {
            TestModelFiles.WriteElementDetector(_paths, reach: 2);
            string model = Path.Combine(_paths.GetAiModelsPath(), "element-detector.onnx");
            File.WriteAllBytes(model, File.ReadAllBytes(model)[..2000]);

            _locator.Load().ShouldBeFalse();
            _locator.Locate(Screenshot(640, 640), new Point(300, 200), 96).Note.ShouldBe(NO_MODEL);
        }

        // Hundreds of megabytes, so it is let go after each recording.
        [Fact]
        public void The_model_is_let_go_and_loaded_again()
        {
            LoadModel(reach: 2);
            _locator.Load().ShouldBeTrue();
            RawImage screenshot = Screenshot(640, 640, (100, 100, Color.Red));

            _locator.Unload();
            _locator.Locate(screenshot, new Point(100, 100), 96).Note.ShouldBe(NO_MODEL);
            _locator.Unload();

            _locator.Load().ShouldBeTrue();
            _locator.Locate(screenshot, new Point(100, 100), 96).FoundBy.ShouldBe(ElementFoundByEnum.MODEL);
        }

        // ================================================================
        // The real model
        // ================================================================

        [Fact]
        public void The_real_model_finds_a_button_on_a_page()
        {
            PathService paths = new PathService(_paths.GetAppDataPath());
            Assert.SkipUnless(File.Exists(Path.Combine(paths.GetAiModelsPath(), "element-detector.onnx")), "The element detector is not in AiModels. Run npm run models.");
            using ElementLocator real = new ElementLocator(paths);
            Rectangle button = new Rectangle(400, 300, 140, 44);
            RawImage page = Page(900, 700, button);

            real.Load().ShouldBeTrue();
            LocatedElement element = real.Locate(page, new Point(430, 320), 96);

            element.FoundBy.ShouldBe(ElementFoundByEnum.MODEL, element.Note);
            Rectangle both = Rectangle.Intersect(element.Bounds, button);
            (both.Width * both.Height).ShouldBeGreaterThan(button.Width * button.Height * 9 / 10);
            element.Bounds.Width.ShouldBeLessThan(button.Width + 20);
        }

        // A white page with a blue button, and white bars where its words would be.
        private static RawImage Page(int width, int height, Rectangle button)
        {
            RawImage image = Screenshot(width, height);
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    bool isWord = button.Contains(x, y) && Math.Abs(y - button.Y - 22) < 6 && x > button.X + 30 && x < button.Right - 30 && x % 9 < 6;
                    Color colour = button.Contains(x, y) && !isWord ? Color.RoyalBlue : Color.White;

                    int at = (y * image.Stride) + (x * 4);
                    image.Pixels[at] = colour.B;
                    image.Pixels[at + 1] = colour.G;
                    image.Pixels[at + 2] = colour.R;
                }
            }

            return image;
        }
    }
}
