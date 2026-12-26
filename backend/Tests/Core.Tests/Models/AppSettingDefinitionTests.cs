using System.Globalization;
using Core.Enums;
using Core.Models.Business;

namespace Core.Tests.Models
{
    /// <summary>What each kind of setting takes and gives. A setting is stored as text, and a person can edit its row by hand.</summary>
    public sealed class AppSettingDefinitionTests
    {
        private static IntAppSettingDefinition Number(int defaultValue = 50, int minimum = 5, int maximum = 100)
        {
            return new IntAppSettingDefinition(AppSettingKeyEnum.EXECUTION_SCREENSHOT_LIMIT, "Label", "Description", defaultValue, minimum, maximum);
        }

        private static BoolAppSettingDefinition Switch(bool defaultValue)
        {
            return new BoolAppSettingDefinition(AppSettingKeyEnum.RECORDING_GESTURE_ASK, "Label", "Description", defaultValue);
        }

        [Theory]
        [InlineData("70", 70)]
        [InlineData(" 70 ", 70)]
        [InlineData("5", 5)]
        [InlineData("4", 5)]
        [InlineData("-1", 5)]
        [InlineData("100", 100)]
        [InlineData("101", 100)]
        [InlineData(null, 50)]
        [InlineData("", 50)]
        [InlineData("many", 50)]
        [InlineData("7.5", 50)]
        [InlineData("99999999999", 50)]
        public void A_number_stays_within_its_limits_and_what_is_none_is_the_default(string? stored, int read)
        {
            Number().Parse(stored).ShouldBe(read);
        }

        [Theory]
        [InlineData(70, "70")]
        [InlineData(4, "5")]
        [InlineData(101, "100")]
        public void A_number_is_written_within_its_limits(int value, string written)
        {
            Number().ToText(value).ShouldBe(written);
        }

        // Swedish writes a minus of its own.
        [Fact]
        public void A_number_reads_the_same_in_every_language()
        {
            CultureInfo before = CultureInfo.CurrentCulture;
            IntAppSettingDefinition number = Number(defaultValue: -5, minimum: -10, maximum: 10);

            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("sv-SE");
            try
            {
                number.DefaultAsText.ShouldBe("-5");
                number.ToText(-7).ShouldBe("-7");
                number.Parse("-7").ShouldBe(-7);
            }
            finally
            {
                CultureInfo.CurrentCulture = before;
            }
        }

        [Theory]
        [InlineData("true", false, true)]
        [InlineData("True", false, true)]
        [InlineData("false", true, false)]
        [InlineData(null, true, true)]
        [InlineData("", false, false)]
        [InlineData("yes", true, true)]
        [InlineData("1", false, false)]
        public void A_switch_is_on_or_off_and_what_is_neither_is_the_default(string? stored, bool defaultValue, bool read)
        {
            Switch(defaultValue).Parse(stored).ShouldBe(read);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void A_switch_reads_its_own_default_back(bool defaultValue)
        {
            BoolAppSettingDefinition definition = Switch(defaultValue);

            definition.Parse(definition.DefaultAsText).ShouldBe(defaultValue);
        }

        [Fact]
        public void Each_kind_says_what_the_Settings_page_shows_it_as()
        {
            AppSettingDefinition text = new TextAppSettingDefinition(AppSettingKeyEnum.AI_OLLAMA_URL, "Label", "Description", defaultValue: "http://localhost:11434");
            AppSettingDefinition secret = new TextAppSettingDefinition(AppSettingKeyEnum.AI_API_KEY, "Label", "Description", isSecret: true);
            AppSettingDefinition choice = new ChoiceAppSettingDefinition(AppSettingKeyEnum.AI_CLOUD_PROVIDER, "Label", "Description", defaultValue: "NONE", options: ["NONE", "OPENAI"]);
            AppSettingDefinition hotkey = new HotkeyAppSettingDefinition(AppSettingKeyEnum.HOTKEY_STOP, "Label", "Description", "VcF8");
            AppSettingDefinition gesture = new GestureAppSettingDefinition(AppSettingKeyEnum.RECORDING_HOTKEY_CHECK, RecordingGestureEnum.CHECK, "Label", "Description", "VcLeftControl+VcF8");

            (Number().Kind, Number().DefaultAsText).ShouldBe((AppSettingKindEnum.INT, "50"));
            (Switch(true).Kind, Switch(true).DefaultAsText).ShouldBe((AppSettingKindEnum.BOOL, "true"));
            (text.Kind, text.DefaultAsText).ShouldBe((AppSettingKindEnum.TEXT, "http://localhost:11434"));
            (secret.Kind, secret.DefaultAsText).ShouldBe((AppSettingKindEnum.SECRET, ""));
            (choice.Kind, choice.DefaultAsText).ShouldBe((AppSettingKindEnum.CHOICE, "NONE"));
            (hotkey.Kind, hotkey.DefaultAsText).ShouldBe((AppSettingKindEnum.HOTKEY, "VcF8"));
            (gesture.Kind, gesture.DefaultAsText).ShouldBe((AppSettingKindEnum.GESTURE, "VcLeftControl+VcF8"));
        }

        [Fact]
        public void Only_a_number_has_limits()
        {
            AppSettingDefinition number = Number();
            AppSettingDefinition other = Switch(true);

            (number.Minimum, number.Maximum).ShouldBe((5, 100));
            (other.Minimum, other.Maximum).ShouldBe((null, null));
        }
    }
}
