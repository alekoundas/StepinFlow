using System.Drawing;

using Business.Searching;
using Business.Tests.Fakes;
using Core.Enums;
using Core.Models.Business.AreaPointResolution;
using Core.Models.Business.ImageMatch;

namespace Business.Tests.Searching
{
    public sealed class ImageSearcherTests
    {
        private static readonly Rectangle Bounds = new Rectangle(100, 200, 1920, 1080);

        // Fakes
        private readonly FakeScreenshotService _screenshots = new FakeScreenshotService();
        private readonly FakeImageMatchService _matcher = new FakeImageMatchService();


        // ================================================================
        // Private methods
        // ================================================================
        private ImageSearchResult Search(AreaResolution area, IReadOnlyList<SearchTemplate> templates, bool stopAtFirstHit = true, SearchSettings? settings = null)
        {
            return new ImageSearcher(_screenshots, _matcher).Search(area, settings ?? new SearchSettings(), templates, stopAtFirstHit);
        }

        private static AreaResolution Area(ScalesWithEnum scalesWith, int dpi = 96)
        {
            return AreaResolution.Ok(Bounds, scalesWith: scalesWith, dpi: dpi);
        }

        // A game's own area, of a game of that shape.
        private static AreaResolution Game(int width, int height, int aspectRatioWidth = 16, int aspectRatioHeight = 9)
        {
            return AreaResolution.Ok(new Rectangle(0, 0, width, height), scalesWith: ScalesWithEnum.AREA, aspectRatioWidth: aspectRatioWidth, aspectRatioHeight: aspectRatioHeight);
        }

        // The first byte of the image is which template it is, as far as the fake matcher knows.
        private static SearchTemplate Template(byte id, int authoredDpi = 0, int width = 0, int height = 0, float accuracy = 0.8f, int clickOffsetX = 0, int clickOffsetY = 0)
        {
            return new SearchTemplate { Image = [id], Accuracy = accuracy, AuthoredDpi = authoredDpi, AuthoredFlowAreaWidth = width, AuthoredFlowAreaHeight = height, ClickOffsetX = clickOffsetX, ClickOffsetY = clickOffsetY };
        }

        // A hit at each x, so a test can tell whose hits came back by where they are.
        private static TemplateMatchOutcome At(params int[] xs)
        {
            return new TemplateMatchOutcome { Matches = xs.Select(x => new TemplateMatchResult { X = x, Width = 10, Height = 10, Score = 0.9f, Scale = 1f }).ToList() };
        }

        // The right shape with the wrong colour or contrast, and the best under the bar.
        private static TemplateMatchOutcome Refused(float score, MatchRefusalEnum refusedBy, float nearMiss)
        {
            return new TemplateMatchOutcome
            {
                Refused = [new TemplateMatchResult { Width = 10, Height = 10, Score = score, Scale = 1f, RefusedBy = refusedBy }],
                Rejected = [new TemplateMatchResult { Width = 10, Height = 10, Score = nearMiss, Scale = 1f }],
            };
        }





        // ================================================================
        // How much a template is scaled
        // ================================================================

        [Theory]
        [InlineData(96, 120, 1.25f)]
        [InlineData(120, 96, 0.8f)]
        [InlineData(0, 120, 1f)]
        public void In_a_DPI_area_a_template_scales_by_the_DPI_now_over_the_DPI_it_was_captured_at(int authoredDpi, int dpiNow, float ratio)
        {
            Search(Area(ScalesWithEnum.DPI, dpiNow), [Template(1, authoredDpi: authoredDpi, width: 100, height: 100)]);

            _matcher.Requests.Single().ScaleRatio.ShouldBe(ratio);
        }

        // A game draws its picture in the largest rectangle of its shape that fits its window, and
        // fills the rest with more of its world or with bars. Firestone, captured at 1753 x 909, as
        // measured: maximised on 4K, twice as wide, tall and narrow, and at 300%.
        [Theory]
        [InlineData(3840, 2071, 2.2783f)]
        [InlineData(3751, 909, 1f)]
        [InlineData(549, 1665, 0.3397f)]
        [InlineData(1735, 853, 0.9384f)]
        public void In_an_AREA_area_a_template_follows_the_height_of_the_game_s_picture(int width, int height, float ratio)
        {
            Search(Game(width, height), [Template(1, width: 1753, height: 909)]);

            _matcher.Requests.Single().ScaleRatio.ShouldBe(ratio, 0.0001);
        }

        // A 4:3 game in a 16:9 window has bars at the sides; a 16:9 game in a 4:3 window, above and below.
        [Theory]
        [InlineData(4, 3, 1024, 768, 1280, 720, 0.9375f)]
        [InlineData(16, 9, 1280, 720, 1024, 768, 0.8f)]
        public void A_letterboxed_game_s_picture_is_measured_inside_its_bars(int aspectRatioWidth, int aspectRatioHeight, int capturedWidth, int capturedHeight, int width, int height, float ratio)
        {
            Search(Game(width, height, aspectRatioWidth, aspectRatioHeight), [Template(1, width: capturedWidth, height: capturedHeight)]);

            _matcher.Requests.Single().ScaleRatio.ShouldBe(ratio, 0.0001);
        }

        // The game sized what is in the region, so the region's own size says nothing.
        [Fact]
        public void In_a_region_of_a_game_a_template_follows_the_game_s_area()
        {
            AreaResolution region = AreaResolution.Ok(new Rectangle(4, 112, 1571, 640), scalesWith: ScalesWithEnum.AREA, scalingAreaSize: new Size(1753, 909));

            Search(region, [Template(1, width: 1753, height: 909)]);

            _matcher.Requests.Single().ScaleRatio.ShouldBe(1f);
        }

        [Theory]
        [InlineData(0, 0)]
        [InlineData(960, 0)]
        [InlineData(0, 540)]
        public void In_an_AREA_area_a_template_with_no_size_recorded_keeps_its_size(int width, int height)
        {
            Search(Area(ScalesWithEnum.AREA), [Template(1, width: width, height: height)]);

            _matcher.Requests.Single().ScaleRatio.ShouldBe(1f);
        }

        [Fact]
        public void An_AREA_area_does_not_also_apply_the_DPI()
        {
            Search(Area(ScalesWithEnum.AREA, dpi: 192), [Template(1, authoredDpi: 96, width: 1920, height: 1080)]);

            _matcher.Requests.Single().ScaleRatio.ShouldBe(1f);
        }

        // ================================================================
        // What the matcher is asked
        // ================================================================

        [Fact]
        public void The_mode_is_the_steps_and_the_accuracy_is_each_templates_own()
        {
            SearchTemplate strict = Template(1, accuracy: 0.95f);
            SearchTemplate loose = Template(2, accuracy: 0.7f);

            Search(Area(ScalesWithEnum.DPI), [strict, loose], settings: new SearchSettings { Mode = TemplateMatchModeEnum.SHAPE_AND_COLOUR });

            _matcher.Requests.Select(x => (x.Mode, x.AccuracyThreshold)).ShouldBe(
            [
                (TemplateMatchModeEnum.SHAPE_AND_COLOUR, 0.95f),
                (TemplateMatchModeEnum.SHAPE_AND_COLOUR, 0.7f),
            ]);
        }

        [Theory]
        [InlineData(SearchModeEnum.FIND_ALL, 12)]
        [InlineData(SearchModeEnum.FIND_BEST, 1)]
        [InlineData(SearchModeEnum.WAIT_UNTIL_FOUND, 1)]
        public void Only_FIND_ALL_asks_for_more_than_one_match(SearchModeEnum mode, int maxMatches)
        {
            Search(Area(ScalesWithEnum.DPI), [Template(1)], settings: new SearchSettings { SearchMode = mode, MaxMatches = 12 });

            _matcher.Requests.Single().MaxMatches.ShouldBe(maxMatches);
        }

        [Fact]
        public void The_screenshot_is_of_the_area_and_nothing_else()
        {
            Search(Area(ScalesWithEnum.DPI), [Template(1)]);

            _screenshots.Captured.ShouldBe([Bounds]);
        }

        // ================================================================
        // Several templates
        // ================================================================

        [Fact]
        public void The_first_template_in_the_list_that_matches_ends_the_search()
        {
            _matcher.Found(2, 0.9f, x: 2).Found(3, 0.9f, x: 3);

            ImageSearchResult result = Search(Area(ScalesWithEnum.DPI), [Template(1), Template(2), Template(3)]);

            result.Hits.ShouldBe([new Point(2, 0)]);
            _matcher.Requests.Count.ShouldBe(2);
        }

        [Fact]
        public void Not_stopping_keeps_every_templates_hit()
        {
            _matcher.Found(1, 0.9f).Found(2, 0.9f);

            ImageSearchResult result = Search(Area(ScalesWithEnum.DPI), [Template(1), Template(2)], stopAtFirstHit: false);

            result.Hits.Count.ShouldBe(2);
        }

        // ================================================================
        // Max matches
        // ================================================================

        [Fact]
        public void Max_matches_is_shared_by_the_templates_the_first_in_the_list_first()
        {
            _matcher.Answer(1, At(1, 2, 3)).Answer(2, At(11, 12, 13));

            ImageSearchResult result = Search(Area(ScalesWithEnum.DPI), [Template(1), Template(2)], stopAtFirstHit: false, settings: new SearchSettings { SearchMode = SearchModeEnum.FIND_ALL, MaxMatches = 4 });

            result.Hits.Select(x => x.X).ShouldBe([1, 2, 3, 11]);
        }

        // ================================================================
        // What comes back
        // ================================================================

        [Fact]
        public void A_hit_is_where_to_click_with_the_offset_scaled_like_the_template()
        {
            _matcher.Found(1, 0.9f, x: 5, y: 5, scale: 2f);
            SearchTemplate template = Template(1, clickOffsetX: 10, clickOffsetY: 4);

            ImageSearchResult result = Search(Area(ScalesWithEnum.DPI), [template]);

            result.Hits.ShouldBe([new Point(25, 13)]);
        }

        [Fact]
        public void The_closest_score_and_which_template_reached_it_are_kept_when_nothing_passes()
        {
            _matcher.NotFound(1, 0.4f).NotFound(2, 0.78f).NotFound(3, 0.6f);

            ImageSearchResult result = Search(Area(ScalesWithEnum.DPI), [Template(1), Template(2), Template(3)]);

            result.Hits.ShouldBeEmpty();
            result.BestScore.ShouldBe(0.78f);
            result.BestTemplateIndex.ShouldBe(1);
        }

        // A refused one is over its bar, so it is not the closest score: it is kept on its own.
        [Fact]
        public void The_best_shape_its_colour_refused_and_its_template_are_kept_apart_from_the_closest_score()
        {
            _matcher
                .Answer(1, Refused(0.88f, MatchRefusalEnum.CONTRAST, nearMiss: 0.4f))
                .Answer(2, Refused(0.97f, MatchRefusalEnum.COLOUR, nearMiss: 0.6f));

            ImageSearchResult result = Search(Area(ScalesWithEnum.DPI), [Template(1), Template(2)]);

            result.Hits.ShouldBeEmpty();
            result.BestRefused!.Score.ShouldBe(0.97f);
            result.BestRefused.RefusedBy.ShouldBe(MatchRefusalEnum.COLOUR);
            result.BestRefusedTemplateIndex.ShouldBe(1);
            result.BestScore.ShouldBe(0.6f);
        }

        [Fact]
        public void Nothing_refused_leaves_no_refusal()
        {
            _matcher.NotFound(1, 0.4f);

            ImageSearchResult result = Search(Area(ScalesWithEnum.DPI), [Template(1)]);

            result.BestRefused.ShouldBeNull();
            result.BestRefusedTemplateIndex.ShouldBeNull();
        }

        [Fact]
        public void A_template_that_cannot_be_searched_fails_the_search_naming_it()
        {
            _matcher.Answer(2, new TemplateMatchOutcome { Error = "scaled by 4.00 it is bigger than the area." });

            ImageSearchResult result = Search(Area(ScalesWithEnum.DPI), [Template(1), Template(2)]);

            result.Error.ShouldBe("Template 2: scaled by 4.00 it is bigger than the area.");
        }

        [Fact]
        public void An_area_with_no_size_is_an_error_not_an_empty_search()
        {
            ImageSearchResult result = Search(AreaResolution.Ok(Rectangle.Empty), [Template(1)]);

            result.Error.ShouldNotBeNull();
            _screenshots.Captured.ShouldBeEmpty();
        }
    }
}
