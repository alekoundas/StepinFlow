using Core.Catalogs;
using Core.Enums;
using Core.Models.Business;

namespace Core.Tests.Models
{
    /// <summary>A recording gesture's binding, as its setting stores it.</summary>
    public sealed class PressGestureTests
    {
        [Fact]
        public void Modifiers_and_a_button_are_a_gesture()
        {
            PressGesture gesture = PressGesture.Parse(RecordingGestureEnum.CHECK, "VcLeftControl+VcLeftShift+LEFT_BUTTON").ShouldNotBeNull();

            gesture.Gesture.ShouldBe(RecordingGestureEnum.CHECK);
            gesture.Modifiers.ShouldBe([KeyCatalog.CTRL, KeyCatalog.SHIFT], ignoreOrder: true);
            gesture.Press.ShouldBe("LEFT_BUTTON");
        }

        [Fact]
        public void Modifiers_and_a_key_are_a_gesture()
        {
            PressGesture gesture = PressGesture.Parse(RecordingGestureEnum.SUBSTITUTE, "VcLeftControl+VcF11").ShouldNotBeNull();

            gesture.Gesture.ShouldBe(RecordingGestureEnum.SUBSTITUTE);
            gesture.Modifiers.ShouldBe([KeyCatalog.CTRL]);
            gesture.Press.ShouldBe("VcF11");
        }

        // With nothing held a press is a click or a key typed, and a letter is no modifier the hook can see held.
        [Theory]
        [InlineData("")]
        [InlineData("LEFT_BUTTON")]
        [InlineData("VcF8")]
        [InlineData("VcLeftControl+VcLeftShift")]
        [InlineData("VcC+LEFT_BUTTON")]
        [InlineData("VcC+VcF8")]
        [InlineData("VcLeftControl+FOURTH_BUTTON")]
        public void Anything_else_is_no_gesture(string combination)
        {
            PressGesture.Parse(RecordingGestureEnum.CHECK, combination).ShouldBeNull();
        }

        // Bound with the left Ctrl, pressed with the right: a modifier is either side, as everywhere.
        [Fact]
        public void Either_side_of_the_keyboard_holds_the_modifier()
        {
            PressGesture gesture = PressGesture.Parse(RecordingGestureEnum.CHECK, "VcLeftControl+LEFT_BUTTON")!;

            gesture.Matches(new HashSet<string> { PressGesture.ModifierOf("VcRightControl")! }, "LEFT_BUTTON").ShouldBeTrue();
        }

        [Theory]
        [InlineData("LEFT_BUTTON", "RIGHT_BUTTON")]
        [InlineData("VcF8", "VcF9")]
        public void Another_modifier_held_with_it_or_another_press_is_not_it(string press, string another)
        {
            PressGesture gesture = PressGesture.Parse(RecordingGestureEnum.CHECK, $"VcLeftControl+{press}")!;

            gesture.Matches(new HashSet<string> { KeyCatalog.CTRL }, press).ShouldBeTrue();
            gesture.Matches(new HashSet<string> { KeyCatalog.CTRL, KeyCatalog.SHIFT }, press).ShouldBeFalse();
            gesture.Matches(new HashSet<string> { KeyCatalog.CTRL }, another).ShouldBeFalse();
        }
    }
}
