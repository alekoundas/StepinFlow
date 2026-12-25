using System.Drawing;
using Core.Enums;
using Core.Helpers;
using Core.Models.Business;
using Core.Models.Database;
using Core.Models.Dtos;
using Tests.Shared;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>
    /// The Test button of an image search, on a screen that shows random squares. The template is
    /// cut out of it at 160,100, inside an area that starts at 100,50.
    /// </summary>
    public sealed class TestImageSearchHandlerTests : IAsyncDisposable
    {
        private static readonly Rectangle SPOT = new Rectangle(160, 100, 40, 32);

        private readonly TestApp _app = new TestApp();
        private readonly RawImage _screen = TestPicture.Noise(400, 300);
        private readonly FlowArea _area = new FlowArea { Name = "Map", LocationX = 100, LocationY = 50, Width = 200, Height = 160 };

        public TestImageSearchHandlerTests()
        {
            _app.Screenshots.Screen = _screen;
            _app.Database.SaveFlow(new Flow { Name = "Claim rewards", FlowAreas = [_area] });
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        private Task<ImageSearchTestResultDto> SearchAsync(FlowStepDto step)
        {
            return _app.CallAsync<ImageSearchTestResultDto>("FlowStep.testImageSearch", step);
        }

        private FlowStepDto Step(params FlowStepTemplateDto[] templates)
        {
            return new FlowStepDto { FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, FlowAreaId = _area.Id, FlowStepTemplates = templates };
        }

        private FlowStepTemplateDto Template(RawImage from, Rectangle spot, string name)
        {
            RawImage cut = RawImageHelper.Crop(from, new Rectangle(0, 0, from.Width, from.Height), spot);

            return new FlowStepTemplateDto { Id = 5, Accuracy = 0.9f, FlowTemplate = new FlowTemplateDto { Name = name, TemplateImage = _app.Png(cut), ClickOffsetX = 10, ClickOffsetY = 6 } };
        }

        [Fact]
        public async Task A_template_on_screen_is_found_where_it_is_with_its_click_point()
        {
            ImageSearchTestResultDto result = await SearchAsync(Step(Template(_screen, SPOT, "template-aaaaa.png")));

            (result.IsResolved, result.ErrorMessage, result.WouldSucceed, result.TotalMatches).ShouldBe((true, null, true, 1));
            (result.SearchAreaX, result.SearchAreaY, result.SearchAreaWidth, result.SearchAreaHeight).ShouldBe((100, 50, 200, 160));
            result.Screenshot.ShouldNotBeNull().Take(2).ShouldBe(new byte[] { 0xFF, 0xD8 }, "a JPEG");

            ImageSearchTestImageDto image = result.Images.ShouldHaveSingleItem();
            (image.FlowStepTemplateId, image.Name, image.IsFound, image.MatchCount, image.Scale).ShouldBe((5, "template-aaaaa.png", true, 1, 1f));
            (image.BestX, image.BestY).ShouldBe((170, 106), "on the screen");
            image.BestScore.ShouldBeGreaterThan(0.99f);
            ImageSearchTestMatchDto match = image.Matches.First();
            (match.IsAccepted, match.X, match.Y, match.Width, match.Height, match.ClickX, match.ClickY).ShouldBe((true, 60, 50, 40, 32, 70, 56), "in the area");
        }

        // "0.4 against your 0.9" and "not there at all" are two different answers.
        [Fact]
        public async Task A_template_that_is_not_there_comes_with_how_close_it_got()
        {
            ImageSearchTestResultDto result = await SearchAsync(Step(Template(TestPicture.Noise(400, 300, seed: 2), SPOT, "template-bbbbb.png")));

            (result.IsResolved, result.WouldSucceed, result.TotalMatches).ShouldBe((true, false, 0));
            ImageSearchTestImageDto image = result.Images.ShouldHaveSingleItem();
            (image.IsFound, image.MatchCount).ShouldBe((false, 0));
            image.BestScore.ShouldBeInRange(0.01f, 0.89f);
            image.Matches.ShouldNotBeEmpty();
            image.Matches.ShouldAllBe(x => !x.IsAccepted);
        }

        // The page draws it, with what the shape scored and what refused it.
        [Fact]
        public async Task A_template_of_the_right_shape_and_faded_is_refused_for_its_contrast()
        {
            _app.Screenshots.Screen = TestPicture.Faded(_screen, 0.5f);
            FlowStepDto step = Step(Template(_screen, SPOT, "template-aaaaa.png"));
            step.TemplateMatchMode = TemplateMatchModeEnum.SHAPE_AND_COLOUR;

            ImageSearchTestResultDto result = await SearchAsync(step);

            result.WouldSucceed.ShouldBeFalse();
            ImageSearchTestMatchDto refused = result.Images.ShouldHaveSingleItem().Matches.First();
            (refused.IsAccepted, refused.RefusedBy, refused.X, refused.Y).ShouldBe((false, MatchRefusalEnum.CONTRAST, 60, 50));
            refused.Contrast.ShouldNotBeNull().ShouldBeLessThan(result.ContrastMin);
            refused.Colour.ShouldNotBeNull().ShouldBeLessThan(refused.ColourLimit.ShouldNotBeNull());
        }

        // The page names each, though an execution stops at Max matches.
        [Fact]
        public async Task Every_template_is_looked_for_and_the_total_stops_at_max_matches()
        {
            FlowStepDto step = Step(Template(_screen, SPOT, "template-aaaaa.png"), Template(_screen, new Rectangle(220, 60, 40, 32), "template-bbbbb.png"));
            step.SearchMode = SearchModeEnum.FIND_ALL;

            step.MaxMatches = 5;
            ImageSearchTestResultDto all = await SearchAsync(step);
            step.MaxMatches = 1;
            ImageSearchTestResultDto one = await SearchAsync(step);

            all.TotalMatches.ShouldBe(2);
            one.TotalMatches.ShouldBe(1);
            one.Images.Select(x => (x.Name, x.IsFound)).ShouldBe([("template-aaaaa.png", true), ("template-bbbbb.png", true)]);
        }

        [Fact]
        public async Task A_search_that_cannot_be_made_says_why()
        {
            FlowStepTemplateDto template = Template(_screen, SPOT, "template-aaaaa.png");
            FlowStepDto noArea = Step(template);
            noArea.FlowAreaId = null;
            FlowStepDto lostArea = Step(template);
            lostArea.FlowAreaId = 99;
            FlowStepDto plain = Step(Template(TestPicture.Faded(_screen, contrast: 0), SPOT, "template-aaaaa.png"));

            (await ReasonAsync(noArea)).ShouldBe("Pick a search area first.");
            (await ReasonAsync(lostArea)).ShouldBe("The area no longer exists.");
            (await ReasonAsync(plain)).ShouldBe("Template 1: it is one plain colour, so there is nothing to find it by.");
        }

        private async Task<string?> ReasonAsync(FlowStepDto step)
        {
            ImageSearchTestResultDto result = await SearchAsync(step);
            result.IsResolved.ShouldBeFalse();

            return result.ErrorMessage;
        }
    }
}
