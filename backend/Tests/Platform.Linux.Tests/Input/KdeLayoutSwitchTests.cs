using Platform.Linux.Input;
using Platform.Linux.Tests.DBus;

namespace Platform.Linux.Tests.Input
{
    /// <summary>KDE's keyboard layouts switched, with <see cref="FakeKdeKeyboard"/> for KWin.</summary>
    public sealed class KdeLayoutSwitchTests
    {
        [Fact]
        public async Task It_switches_to_a_layout_and_reads_it_back()
        {
            await using TestBus bus = await TestBus.StartAsync();
            using FakeKdeKeyboard kwin = await FakeKdeKeyboard.StartAsync(bus, layoutCount: 3);
            using KdeLayoutSwitch layouts = new KdeLayoutSwitch(bus.Address);

            layouts.ActiveLayout().ShouldBe(0);
            layouts.SwitchTo(2);

            kwin.Layout.ShouldBe(2);
            layouts.ActiveLayout().ShouldBe(2);
        }

        // As when the person removes one between reading the keymap and the switch.
        [Fact]
        public async Task A_layout_KDE_does_not_have_is_refused()
        {
            await using TestBus bus = await TestBus.StartAsync();
            using FakeKdeKeyboard kwin = await FakeKdeKeyboard.StartAsync(bus, layoutCount: 2);
            using KdeLayoutSwitch layouts = new KdeLayoutSwitch(bus.Address);

            Should.Throw<InvalidOperationException>(() => layouts.SwitchTo(2)).Message.ShouldBe("the keyboard layouts changed while it was typed.");
            kwin.Layout.ShouldBe(0);
        }

        [Fact]
        public async Task Without_KWin_it_says_what_D_Bus_said()
        {
            await using TestBus bus = await TestBus.StartAsync();
            using KdeLayoutSwitch layouts = new KdeLayoutSwitch(bus.Address);

            Should.Throw<InvalidOperationException>(() => layouts.ActiveLayout()).Message.ShouldContain("org.kde.keyboard");
        }

        [Fact]
        public void Without_a_session_bus_it_says_so()
        {
            using KdeLayoutSwitch layouts = new KdeLayoutSwitch(null);

            Should.Throw<InvalidOperationException>(() => layouts.SwitchTo(1)).Message.ShouldContain("no D-Bus session bus");
        }
    }
}
