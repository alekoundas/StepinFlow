using Platform.Linux.Input;
using Platform.Linux.Tests.DBus;

namespace Platform.Linux.Tests.Input
{
    /// <summary>KDE's active layout, with <see cref="FakeKdeKeyboard"/> for KWin.</summary>
    public sealed class KdeActiveLayoutTests
    {
        [Fact]
        public async Task It_is_the_one_KWin_types_on_each_time_it_is_asked()
        {
            await using TestBus bus = await TestBus.StartAsync();
            using FakeKdeKeyboard kwin = await FakeKdeKeyboard.StartAsync(bus);
            using KdeActiveLayout activeLayout = new KdeActiveLayout(bus.Address);

            activeLayout.Read().ShouldBe(0);
            kwin.Layout = 2;

            activeLayout.Read().ShouldBe(2);
        }

        [Fact]
        public async Task Without_KWin_it_says_what_D_Bus_said()
        {
            await using TestBus bus = await TestBus.StartAsync();
            using KdeActiveLayout activeLayout = new KdeActiveLayout(bus.Address);

            Should.Throw<InvalidOperationException>(() => activeLayout.Read()).Message.ShouldContain("org.kde.keyboard");
        }

        // Waits for as long as StepinFlow does, five seconds.
        [Fact]
        public async Task A_KWin_that_does_not_answer_is_named()
        {
            await using TestBus bus = await TestBus.StartAsync();
            using FakeKdeKeyboard kwin = await FakeKdeKeyboard.StartAsync(bus);
            kwin.AnswersAfter = new TaskCompletionSource().Task;
            using KdeActiveLayout activeLayout = new KdeActiveLayout(bus.Address);

            Should.Throw<InvalidOperationException>(() => activeLayout.Read()).Message.ShouldBe("KWin does not answer.");
        }

        [Fact]
        public void Without_a_session_bus_it_says_so()
        {
            using KdeActiveLayout activeLayout = new KdeActiveLayout(null);

            Should.Throw<InvalidOperationException>(() => activeLayout.Read()).Message.ShouldContain("no D-Bus session bus");
        }
    }
}
