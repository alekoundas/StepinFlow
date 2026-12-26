using Business.Ai.AiDocuments;
using Core.Models.Business;

namespace Business.Tests.Ai.AiDocuments
{
    /// <summary>
    /// The user guide cut into pieces, each of which is read alone: it says what page and section
    /// it is of, and is no longer than the embedder reads.
    /// </summary>
    public sealed class AiDocumentChunkerTests
    {
        private const string SOURCE = "areas.md";
        private const int LONGEST = 2000;

        private static IReadOnlyList<AiDocumentChunk> Split(params string[] lines)
        {
            return AiDocumentChunker.Split(string.Join("\n", lines), SOURCE);
        }

        private static string Line(string word, int length)
        {
            return $"{word} ".PadRight(length, '.');
        }

        // ================================================================
        // Sections
        // ================================================================

        [Fact]
        public void Each_section_is_a_piece_that_says_what_it_is_of()
        {
            IReadOnlyList<AiDocumentChunk> chunks = Split("# Areas", "", "Where a flow works.", "", "## Main area", "", "One of them is the main one.", "", "## Monitors", "", "A whole screen.");

            chunks.ShouldBe(
            [
                new AiDocumentChunk(SOURCE, "Areas", "", "Areas\n\nWhere a flow works.", 0),
                new AiDocumentChunk(SOURCE, "Areas", "Main area", "Areas > Main area\n\nOne of them is the main one.", 1),
                new AiDocumentChunk(SOURCE, "Areas", "Monitors", "Areas > Monitors\n\nA whole screen.", 2),
            ]);
            chunks.Select(x => x.Citation).ShouldBe(["Areas", "Areas > Main area", "Areas > Monitors"]);
        }

        [Fact]
        public void A_file_saved_on_Windows_reads_the_same()
        {
            string[] lines = ["# Areas", "", "Where a flow works.", "", "## Main area", "One."];

            AiDocumentChunker.Split(string.Join("\r\n", lines), SOURCE).ShouldBe(Split(lines));
        }

        [Fact]
        public void A_page_without_a_title_goes_by_its_file()
        {
            Split("Where a flow works.").ShouldBe([new AiDocumentChunk(SOURCE, SOURCE, "", "areas.md\n\nWhere a flow works.", 0)]);
        }

        [Fact]
        public void A_smaller_heading_stays_in_its_section()
        {
            Split("# Areas", "## Main area", "One.", "### By its title", "Two.").ShouldHaveSingleItem().Text.ShouldBe("Areas > Main area\n\nOne.\n### By its title\nTwo.");
        }

        // A script starts its comments with a #.
        [Fact]
        public void A_heading_inside_an_example_is_part_of_the_example()
        {
            string[] example = ["```sflw", "# not a title", "## not a section", "```"];

            AiDocumentChunk chunk = Split(["# Flow format", "## Comments", .. example, "After it."]).ShouldHaveSingleItem();

            chunk.Text.ShouldBe($"Flow format > Comments\n\n{string.Join("\n", example)}\nAfter it.");
        }

        [Fact]
        public void A_section_with_nothing_in_it_is_no_piece()
        {
            Split("# Areas", "", "## Main area", "  ", "", "## Monitors", "A whole screen.").ShouldHaveSingleItem().Heading.ShouldBe("Monitors");
        }

        [Fact]
        public void Empty_lines_in_a_row_count_as_one()
        {
            Split("# Areas", "", "", "Where a flow works.", "", " ", "", "A window or a screen.", "", "").ShouldHaveSingleItem().Text.ShouldBe("Areas\n\nWhere a flow works.\n\nA window or a screen.");
        }

        [Theory]
        [InlineData("")]
        [InlineData(" \n\n ")]
        [InlineData("# Areas")]
        public void A_page_with_nothing_on_it_has_no_pieces(string markdown)
        {
            AiDocumentChunker.Split(markdown, SOURCE).ShouldBeEmpty();
        }

        // ================================================================
        // Too long for one piece
        // ================================================================

        [Fact]
        public void A_long_section_is_cut_between_its_paragraphs_and_every_piece_says_what_it_is_of()
        {
            string one = Line("one", 900);
            string two = Line("two", 900);
            string three = Line("three", 900);

            IReadOnlyList<AiDocumentChunk> chunks = Split("# Areas", "## Main area", one, "", two, "", three);

            chunks.Select(x => x.Text).ShouldBe([$"Areas > Main area\n\n{one}\n\n{two}", $"Areas > Main area\n\n{three}"]);
            chunks.Select(x => x.Ordinal).ShouldBe([0, 1]);
        }

        // A paragraph too long by itself is a table or an example, and a line of either is whole.
        [Fact]
        public void A_long_table_is_cut_between_its_rows()
        {
            List<string> rows = Enumerable.Range(0, 60).Select(x => Line($"| row {x:00} |", 100)).ToList();

            IReadOnlyList<AiDocumentChunk> chunks = Split(["# Settings", "## All of them", .. rows]);

            chunks.Count.ShouldBe(4);
            chunks.ShouldAllBe(x => x.Text.Length <= LONGEST && x.Text.StartsWith("Settings > All of them\n\n", StringComparison.Ordinal));
            chunks.SelectMany(x => x.Text.Split('\n').Skip(2)).ShouldBe(rows);
        }

        [Fact]
        public void An_example_is_kept_whole_over_its_empty_lines()
        {
            string before = Line("before", 1700);
            string[] example = ["```sflw", Line("one", 200), "", Line("two", 200), "```"];

            IReadOnlyList<AiDocumentChunk> chunks = Split(["# Areas", before, "", .. example]);

            chunks.Select(x => x.Text).ShouldBe([$"Areas\n\n{before}", $"Areas\n\n{string.Join("\n", example)}"]);
        }

        [Fact]
        public void A_line_too_long_by_itself_is_a_piece_of_its_own()
        {
            string line = Line("long", LONGEST + 1);

            Split("# Areas", line, "After it.").Select(x => x.Text).ShouldBe([$"Areas\n\n{line}", "Areas\n\nAfter it."]);
        }

        // Each paragraph is followed by an empty line, and the one after the last counts as well.
        [Theory]
        [InlineData(1991, 1)]
        [InlineData(1992, 2)]
        public void Paragraphs_share_a_piece_as_long_as_it_holds_them(int length, int pieces)
        {
            string first = Line("first", 100);
            string second = Line("second", length - first.Length);

            Split("# Area", first, "", second).Count.ShouldBe(pieces);
        }

        [Theory]
        [InlineData(1992, 1)]
        [InlineData(1993, 2)]
        public void Rows_share_a_piece_as_long_as_it_holds_them(int length, int piecesBeforeTheLast)
        {
            string first = Line("| first |", 100);
            string second = Line("| second |", length - first.Length);
            string last = Line("| last |", LONGEST - 100);

            Split("# Area", first, second, last).Count.ShouldBe(piecesBeforeTheLast + 1);
        }

        // The heading counts too: it is part of what the embedder reads.
        [Theory]
        [InlineData(1992, 1)]
        [InlineData(1993, 2)]
        public void A_piece_is_filled_up_to_what_the_embedder_reads(int length, int pieces)
        {
            string first = Line("first", 100);
            string second = Line("second", length - first.Length);

            IReadOnlyList<AiDocumentChunk> chunks = Split("# Area", first, second);

            chunks.Count.ShouldBe(pieces);
            chunks.Max(x => x.Text.Length).ShouldBeLessThanOrEqualTo(LONGEST);
        }
    }
}
