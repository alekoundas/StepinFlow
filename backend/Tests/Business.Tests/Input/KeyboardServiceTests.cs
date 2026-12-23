using Business.Input;
using Core.Enums.Business;
using Core.Ports;

namespace Business.Tests.Input
{
    /// <summary>What a combination and a hold are made of: the presses, in the order the machine would get them.</summary>
    public sealed class KeyboardServiceTests
    {
        private readonly FakeKeyboardPlatform _machine = new FakeKeyboardPlatform();
        private readonly KeyboardService _keyboardService;

        public KeyboardServiceTests()
        {
            _keyboardService = new KeyboardService(_machine);
        }

        [Fact]
        public void A_combination_goes_down_in_order_and_comes_up_in_reverse()
        {
            _keyboardService.PressCombination([KeyCodeEnum.LeftCtrl, KeyCodeEnum.LeftShift], KeyCodeEnum.T);

            _machine.Actions.ShouldBe(["LeftCtrl down", "LeftShift down", "T down", "T up", "LeftShift up", "LeftCtrl up"]);
        }

        [Fact]
        public void Held_keys_go_down_in_order_and_come_up_in_reverse()
        {
            _keyboardService.HoldKeys([KeyCodeEnum.LeftCtrl, KeyCodeEnum.LeftShift]);
            _machine.Actions.ShouldBe(["LeftCtrl down", "LeftShift down"]);

            _machine.Actions.Clear();
            _keyboardService.ReleaseKeys([KeyCodeEnum.LeftCtrl, KeyCodeEnum.LeftShift]);
            _machine.Actions.ShouldBe(["LeftShift up", "LeftCtrl up"]);
        }

        [Fact]
        public void Keys_nothing_released_are_let_go_of_once()
        {
            _keyboardService.HoldKeys([KeyCodeEnum.LeftCtrl, KeyCodeEnum.LeftShift, KeyCodeEnum.A]);
            _keyboardService.ReleaseKeys([KeyCodeEnum.LeftShift]);

            _machine.Actions.Clear();
            _keyboardService.ReleaseHeld();
            _keyboardService.ReleaseHeld();

            _machine.Actions.ShouldBe(["A up", "LeftCtrl up"]);
        }


        // ================================================================
        // Private types
        // ================================================================

        private sealed class FakeKeyboardPlatform : IKeyboardPlatform
        {
            public List<string> Actions { get; } = new List<string>();

            public void KeyDown(KeyCodeEnum key)
            {
                Actions.Add($"{key} down");
            }

            public void KeyUp(KeyCodeEnum key)
            {
                Actions.Add($"{key} up");
            }

            public string? TypeText(string text, CancellationToken ct)
            {
                throw new NotImplementedException();
            }
        }
    }
}
