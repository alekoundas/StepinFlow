using Business.FlowScript.Catalogs;
using Business.FlowScript.Enums;
using Core.Enums;

namespace Business.Tests.FlowScript.Catalogs
{
    public sealed class ScriptKeywordCatalogTests
    {
        // The printer throws on a gap, so a value added to one of these enums without a word fails
        // here rather than on somebody's export.
        [Fact]
        public void Every_value_the_printer_writes_has_a_word()
        {
            List<Enum> values = new List<Enum>();
            values.AddRange(Enum.GetValues<ScriptSymbolEnum>().Cast<Enum>());
            values.AddRange(Enum.GetValues<FlowStepTypeEnum>().Cast<Enum>());
            values.AddRange(Enum.GetValues<ConditionTypeEnum>().Cast<Enum>());
            values.AddRange(Enum.GetValues<TitleMatchModeEnum>().Cast<Enum>());
            values.AddRange(Enum.GetValues<FlowKindEnum>().Cast<Enum>());
            values.AddRange(Enum.GetValues<TemplateMatchModeEnum>().Cast<Enum>());
            values.AddRange(Enum.GetValues<ScalesWithEnum>().Cast<Enum>());
            values.AddRange(Enum.GetValues<CursorScrollDirectionTypeEnum>().Cast<Enum>());
            values.AddRange(Enum.GetValues<SystemActionTypeEnum>().Cast<Enum>());
            values.AddRange(Enum.GetValues<CursorButtonTypeEnum>().Cast<Enum>());
            values.AddRange(Enum.GetValues<CursorButtonActionTypeEnum>().Cast<Enum>());
            values.AddRange(Enum.GetValues<KeyboardKeyActionTypeEnum>().Cast<Enum>());
            values.AddRange(Enum.GetValues<ShellCommandModeEnum>().Cast<Enum>());

            // A plain left click and a plain press are never written, and Shell and Launch are steps of their own.
            values.Where(x => ScriptKeywordCatalog.Get(x) == null).ShouldBe(
            [
                CursorButtonTypeEnum.LEFT_BUTTON,
                CursorButtonActionTypeEnum.SINGLE_CLICK,
                KeyboardKeyActionTypeEnum.PRESS,
                ShellCommandModeEnum.CUSTOM,
                ShellCommandModeEnum.LAUNCH_APP,
            ], ignoreOrder: true);
        }

        // The second of two would never be read.
        [Fact]
        public void No_word_stands_for_two_values_of_one_kind()
        {
            ScriptKeywordCatalog.All.GroupBy(x => (x.Type.GetType(), x.Text)).Where(x => x.Count() > 1).Select(x => x.Key.Text).ShouldBeEmpty();
        }

        // The second of two would never be written.
        [Fact]
        public void No_value_has_two_words()
        {
            ScriptKeywordCatalog.All.GroupBy(x => (x.Type, x.Modifier)).Where(x => x.Count() > 1).Select(x => x.Key.Type).ShouldBeEmpty();
        }

        [Fact]
        public void Only_a_comment_a_stage_and_the_flows_name_and_id_take_the_rest_of_their_line()
        {
            ScriptKeywordCatalog.All.Where(x => x.TakesRestOfLine).Select(x => x.Text).ShouldBe(["#", "##", "Flow:", "Id:"], ignoreOrder: true);
        }

        // ================================================================
        // From a word to its value
        // ================================================================

        [Fact]
        public void A_word_with_two_meanings_is_read_as_the_one_asked_for()
        {
            ScriptKeywordCatalog.GetTypeOfKeyword<CursorButtonTypeEnum>("right").ShouldBe(CursorButtonTypeEnum.RIGHT_BUTTON);
            ScriptKeywordCatalog.GetTypeOfKeyword<CursorScrollDirectionTypeEnum>("right").ShouldBe(CursorScrollDirectionTypeEnum.RIGHT);
            ScriptKeywordCatalog.GetTypeOfKeyword<CursorButtonActionTypeEnum>("hold").ShouldBe(CursorButtonActionTypeEnum.HOLD_CLICK);
            ScriptKeywordCatalog.GetTypeOfKeyword<KeyboardKeyActionTypeEnum>("hold").ShouldBe(KeyboardKeyActionTypeEnum.HOLD);
            ScriptKeywordCatalog.GetTypeOfKeyword<ConditionTypeEnum>("is").ShouldBe(ConditionTypeEnum.EQUALS);
            ScriptKeywordCatalog.GetTypeOfKeyword<TitleMatchModeEnum>("is").ShouldBe(TitleMatchModeEnum.EQUALS);
            ScriptKeywordCatalog.GetTypeOfKeyword<ScalesWithEnum>("dpi").ShouldBe(ScalesWithEnum.DPI);
            ScriptKeywordCatalog.GetTypeOfKeyword<ScriptSymbolEnum>("dpi").ShouldBe(ScriptSymbolEnum.DPI);
        }

        // "left" scrolls, but no click is written with it.
        [Theory]
        [InlineData("left")]
        [InlineData("Right")]
        [InlineData("right ")]
        [InlineData("")]
        public void Any_other_word_has_no_value(string word)
        {
            ScriptKeywordCatalog.GetTypeOfKeyword<CursorButtonTypeEnum>(word).ShouldBeNull();
            ScriptKeywordCatalog.Get<CursorButtonTypeEnum>(word).ShouldBeNull();
        }

        // ================================================================
        // From a value to its word
        // ================================================================

        [Fact]
        public void A_value_is_written_with_its_word()
        {
            ScriptKeywordCatalog.GetTextOfKeyword(ConditionTypeEnum.NOT_CONTAINS).ShouldBe("does not contain");
            ScriptKeywordCatalog.GetTextOfKeyword(FlowStepTypeEnum.SEARCH_IMAGE, SearchModeEnum.FIND_ALL).ShouldBe("Find All Images");
            ScriptKeywordCatalog.GetTextOfKeyword(FlowStepTypeEnum.SEARCH_TEXT, SearchModeEnum.WAIT_UNTIL_FOUND).ShouldBe("Wait For Text");
        }

        [Fact]
        public void Two_values_that_no_word_stands_for_together_have_none()
        {
            ScriptKeywordCatalog.Get(FlowStepTypeEnum.SEARCH_TEXT, SearchModeEnum.FIND_ALL).ShouldBeNull();
            ScriptKeywordCatalog.Get(FlowStepTypeEnum.WAIT, SearchModeEnum.FIND_ALL).ShouldBeNull();
        }

        [Fact]
        public void Writing_a_value_without_a_word_is_an_error()
        {
            Should.Throw<InvalidOperationException>(() => ScriptKeywordCatalog.GetTextOfKeyword(CursorButtonTypeEnum.LEFT_BUTTON))
                .Message.ShouldBe("No keyword in the catalog writes CursorButtonTypeEnum.LEFT_BUTTON.");
            Should.Throw<InvalidOperationException>(() => ScriptKeywordCatalog.GetTextOfKeyword(FlowStepTypeEnum.SEARCH_TEXT, SearchModeEnum.FIND_ALL))
                .Message.ShouldBe("No keyword in the catalog writes FlowStepTypeEnum.SEARCH_TEXT with SearchModeEnum.FIND_ALL.");
        }
    }
}
