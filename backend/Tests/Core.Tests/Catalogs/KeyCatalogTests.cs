using Core.Catalogs;
using Core.Enums.Business;

namespace Core.Tests.Catalogs
{
    public sealed class KeyCatalogTests
    {
        [Fact]
        public void Modifiers_come_before_the_key_and_ignore_case()
        {
            KeyCatalog.TryParse("ctrl + SHIFT + c", out List<KeyCodeEnum> modifiers, out KeyCodeEnum key).ShouldBeTrue();

            modifiers.ShouldBe([KeyCodeEnum.LeftCtrl, KeyCodeEnum.LeftShift]);
            key.ShouldBe(KeyCodeEnum.C);
        }

        [Theory]
        [InlineData("Control+Enter", KeyCodeEnum.LeftCtrl)]
        [InlineData("Win+Tab", KeyCodeEnum.LeftMeta)]
        [InlineData("Cmd+Tab", KeyCodeEnum.LeftMeta)]
        [InlineData("Super+Tab", KeyCodeEnum.LeftMeta)]
        [InlineData("Alt+F4", KeyCodeEnum.LeftAlt)]
        public void Each_modifier_has_its_other_names(string text, KeyCodeEnum modifier)
        {
            KeyCatalog.TryParse(text, out List<KeyCodeEnum> modifiers, out _).ShouldBeTrue();

            modifiers.ShouldBe([modifier]);
        }

        [Fact]
        public void A_key_alone_has_no_modifiers()
        {
            KeyCatalog.TryParse("Escape", out List<KeyCodeEnum> modifiers, out KeyCodeEnum key).ShouldBeTrue();

            modifiers.ShouldBeEmpty();
            key.ShouldBe(KeyCodeEnum.Escape);
        }

        [Theory]
        [InlineData("Win", new KeyCodeEnum[0], KeyCodeEnum.LeftMeta)]
        [InlineData("Ctrl+Shift", new[] { KeyCodeEnum.LeftCtrl }, KeyCodeEnum.LeftShift)]
        public void A_modifier_on_its_own_is_a_key_to_press(string text, KeyCodeEnum[] expectedModifiers, KeyCodeEnum expectedKey)
        {
            KeyCatalog.TryParse(text, out List<KeyCodeEnum> modifiers, out KeyCodeEnum key).ShouldBeTrue();

            modifiers.ShouldBe(expectedModifiers);
            key.ShouldBe(expectedKey);
        }

        // Empty is an accent key or AltGr on Linux, whose part comes with the next key.
        [Theory]
        [InlineData("a", true)]
        [InlineData("€", true)]
        [InlineData("", true)]
        [InlineData("\r", false)]
        [InlineData("\b", false)]
        [InlineData(null, false)]
        public void A_key_typed_text_unless_it_is_a_control_character_or_nothing(string? typed, bool isText)
        {
            KeyCatalog.IsText(typed).ShouldBe(isText);
        }

        [Theory]
        [InlineData("")]
        [InlineData("  ")]
        [InlineData("+")]
        [InlineData("Ctrl+Nope")]
        [InlineData("C+Ctrl")]
        [InlineData("Ctrl+Unknown")]
        public void Anything_else_is_refused(string text)
        {
            KeyCatalog.TryParse(text, out _, out _).ShouldBeFalse();
        }

        [Fact]
        public void A_digit_is_the_number_key()
        {
            KeyCatalog.TryParse("Ctrl+1", out _, out KeyCodeEnum key).ShouldBeTrue();

            key.ShouldBe(KeyCodeEnum.Num1);
        }

        [Fact]
        public void Two_keys_joined_by_a_comma_are_refused_not_combined()
        {
            KeyCatalog.TryParse("Ctrl+A,B", out _, out _).ShouldBeFalse();
        }

        // What a hold puts down, every key named in order.
        [Theory]
        [InlineData("Ctrl", new[] { KeyCodeEnum.LeftCtrl })]
        [InlineData("ctrl + shift", new[] { KeyCodeEnum.LeftCtrl, KeyCodeEnum.LeftShift })]
        [InlineData("Shift+A", new[] { KeyCodeEnum.LeftShift, KeyCodeEnum.A })]
        public void Every_key_a_hold_names_is_read_in_order(string text, KeyCodeEnum[] expected)
        {
            KeyCatalog.TryParseKeys(text, out List<KeyCodeEnum> keys).ShouldBeTrue();

            keys.ShouldBe(expected);
        }

        [Fact]
        public void A_hold_naming_no_key_is_refused()
        {
            KeyCatalog.TryParseKeys("Ctrl+Nope", out _).ShouldBeFalse();
        }

        // The recorder writes the member's name, so every one must read back as itself.
        [Fact]
        public void Every_key_is_read_by_the_name_the_recorder_writes()
        {
            foreach (KeyCodeEnum written in Enum.GetValues<KeyCodeEnum>().Where(x => x != KeyCodeEnum.Unknown))
            {
                KeyCatalog.TryParse(written.ToString(), out List<KeyCodeEnum> modifiers, out KeyCodeEnum key).ShouldBeTrue(written.ToString());

                modifiers.ShouldBeEmpty();
                key.ShouldBe(written);
            }
        }

        [Theory]
        [InlineData("Up", KeyCodeEnum.ArrowUp)]
        [InlineData("Down", KeyCodeEnum.ArrowDown)]
        [InlineData("Left", KeyCodeEnum.ArrowLeft)]
        [InlineData("Right", KeyCodeEnum.ArrowRight)]
        [InlineData("Esc", KeyCodeEnum.Escape)]
        [InlineData("Del", KeyCodeEnum.Delete)]
        [InlineData("Ins", KeyCodeEnum.Insert)]
        [InlineData("PgUp", KeyCodeEnum.PageUp)]
        [InlineData("pgdn", KeyCodeEnum.PageDown)]
        [InlineData("Return", KeyCodeEnum.Enter)]
        [InlineData("Menu", KeyCodeEnum.ContextMenu)]
        public void A_key_has_its_other_names_too(string name, KeyCodeEnum expected)
        {
            KeyCatalog.TryParse($"Win+{name}", out List<KeyCodeEnum> modifiers, out KeyCodeEnum key).ShouldBeTrue();
            KeyCatalog.TryParseKeys(name, out List<KeyCodeEnum> keys).ShouldBeTrue();

            (modifiers.Single(), key).ShouldBe((KeyCodeEnum.LeftMeta, expected));
            keys.ShouldBe([expected]);
        }

        [Theory]
        [InlineData("Ctrl", true)]
        [InlineData("super", true)]
        [InlineData("PgDn", true)]
        [InlineData("F24", true)]
        [InlineData("7", true)]
        [InlineData("Nope", false)]
        [InlineData("Unknown", false)]
        [InlineData("Ctrl+C", false)]
        public void A_name_is_one_key_or_not(string name, bool isKey)
        {
            KeyCatalog.IsKeyName(name).ShouldBe(isKey);
        }
    }
}
