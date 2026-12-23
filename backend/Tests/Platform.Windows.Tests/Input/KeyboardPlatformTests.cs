using Core.Enums.Business;
using Platform.Windows.Input;
using SharpHook.Data;

namespace Platform.Windows.Tests.Input
{
    /// <summary>The keys and the text as SharpHook gets them. A stand-in takes them, so nothing is pressed for real.</summary>
    public sealed class KeyboardPlatformTests : IDisposable
    {
        private readonly FakeSimulationProvider _provider = new FakeSimulationProvider();
        private readonly KeyboardPlatform _keyboard;

        public KeyboardPlatformTests()
        {
            _keyboard = new KeyboardPlatform(_provider);
        }

        public void Dispose()
        {
            _keyboard.Dispose();
        }

        [Fact]
        public void A_key_goes_down_and_up_on_its_own()
        {
            _keyboard.KeyDown(KeyCodeEnum.LeftCtrl);
            _keyboard.KeyUp(KeyCodeEnum.LeftCtrl);

            _provider.Posted.Select(x => (x.Type, x.Keyboard.KeyCode)).ShouldBe(
            [
                (EventType.KeyPressed, KeyCode.VcLeftControl),
                (EventType.KeyReleased, KeyCode.VcLeftControl),
            ]);
        }

        [Fact]
        public void Text_goes_as_its_characters_whatever_the_layout()
        {
            _keyboard.TypeText("Γειά 😀", TestContext.Current.CancellationToken).ShouldBeNull();

            _provider.Texts.ShouldBe(["Γειά 😀"]);
            _provider.Posted.ShouldBeEmpty();
        }
    }
}
