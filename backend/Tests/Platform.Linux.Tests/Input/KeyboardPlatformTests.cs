using System.Diagnostics;
using Core.Enums.Business;
using Platform.Linux.Input;
using Platform.Linux.RemoteDesktop;
using Platform.Linux.Tests.RemoteDesktop;
using Platform.Linux.Tests.Wayland;
using Tests.Shared;
using static Platform.Linux.Tests.Input.TestKeymap;
using static Tests.Shared.TestToken;

namespace Platform.Linux.Tests.Input
{
    /// <summary>A flow's keys and texts as they reach the desktop, on <see cref="TestKeymap"/>'s layouts.</summary>
    [Collection(NonParallelCollection.NAME)]
    public sealed class KeyboardPlatformTests : IDisposable
    {
        private static readonly TimeSpan LONG_ENOUGH = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan A_MOMENT = TimeSpan.FromMilliseconds(300);

        private readonly TestEnvironment _environment = new TestEnvironment();
        private readonly FakeActiveLayout _activeLayout = new FakeActiveLayout();

        public KeyboardPlatformTests()
        {
            _environment.Set("LC_ALL", LOCALE);
        }

        public void Dispose()
        {
            _environment.Dispose();
        }

        [Fact]
        public async Task A_key_goes_by_its_place_and_one_no_keyboard_has_goes_nowhere()
        {
            _environment.SetDesktop("wayland", "GNOME");
            await using AllowedDesktop desktop = await AllowedDesktop.StartAsync(TestPicture.Colours(64, 48));
            using RemoteDesktopSession session = await desktop.OpenAsync();
            KeyboardPlatform keyboard = new KeyboardPlatform(session, _activeLayout, TimeProvider.System);

            keyboard.KeyDown(KeyCodeEnum.C);
            keyboard.KeyDown(KeyCodeEnum.Unknown);
            keyboard.KeyUp(KeyCodeEnum.Unknown);
            keyboard.KeyUp(KeyCodeEnum.C);

            session.Presses().WaitForAnswers();
            desktop.Service.Presses().ShouldBe([$"NotifyKeyboardKeycode {C_KEY} 1", $"NotifyKeyboardKeycode {C_KEY} 0"]);
        }

        // With Shift and AltGr held where the layout has the letter so.
        [Theory]
        [InlineData(ENGLISH, "e1", "+18 -18 +2 -2")]
        [InlineData(ENGLISH, "E", "+42 +18 -18 -42")]
        [InlineData(GREEK, "ψ\n", "+46 -46 +28 -28")]
        [InlineData(GREEK, "€", "+100 +18 -18 -100")]
        [InlineData(GREEK, "²", "+42 +100 +3 -3 -100 -42")]
        public async Task KDE_gets_a_text_as_a_hand_presses_its_keys(int layout, string text, string expected)
        {
            _environment.SetDesktop("wayland", "KDE");
            await using FakeCompositor compositor = FakeCompositor.Start(_environment);
            compositor.Keymap = KEYMAP;
            await using AllowedDesktop desktop = await AllowedDesktop.StartAsync(TestPicture.Colours(64, 48));
            using RemoteDesktopSession session = await desktop.OpenAsync();
            KeyboardPlatform keyboard = new KeyboardPlatform(session, _activeLayout, TimeProvider.System);
            _activeLayout.Layout = layout;

            keyboard.TypeText(text, Ct).ShouldBeNull();

            Typed(desktop, session, "NotifyKeyboardKeycode").ShouldBe(expected);
        }

        // It finds their keys itself, and holds what they need.
        [Theory]
        [InlineData(ENGLISH, "e1", "+101 -101 +49 -49")]
        [InlineData(ENGLISH, "E", "+69 -69")]
        [InlineData(GREEK, "ψ", "+2040 -2040")]
        public async Task GNOME_gets_its_letters(int layout, string text, string expected)
        {
            _environment.SetDesktop("wayland", "GNOME");
            await using FakeCompositor compositor = FakeCompositor.Start(_environment);
            compositor.Keymap = KEYMAP;
            await using AllowedDesktop desktop = await AllowedDesktop.StartAsync(TestPicture.Colours(64, 48));
            using RemoteDesktopSession session = await desktop.OpenAsync();
            KeyboardPlatform keyboard = new KeyboardPlatform(session, _activeLayout, TimeProvider.System);
            _activeLayout.Layout = layout;

            keyboard.TypeText(text, Ct).ShouldBeNull();

            Typed(desktop, session, "NotifyKeyboardKeysym").ShouldBe(expected);
        }

        // A program takes an accented letter ahead of what is still in its queue.
        [Fact]
        public async Task An_accent_waits_for_the_answers_to_what_was_typed_before_it_and_other_letters_do_not()
        {
            SkipUnlessComposed();
            _environment.SetDesktop("wayland", "KDE");
            await using FakeCompositor compositor = FakeCompositor.Start(_environment);
            compositor.Keymap = KEYMAP;
            await using AllowedDesktop desktop = await AllowedDesktop.StartAsync(TestPicture.Colours(64, 48));
            using RemoteDesktopSession session = await desktop.OpenAsync();
            KeyboardPlatform keyboard = new KeyboardPlatform(session, _activeLayout, TimeProvider.System);
            _activeLayout.Layout = GREEK;
            TaskCompletionSource answered = new TaskCompletionSource();
            desktop.Service.AnswersAfter = answered.Task;

            keyboard.TypeText("εψ", Ct).ShouldBeNull();
            Task<string?> typing = Task.Run(() => keyboard.TypeText("έ", Ct), Ct);
            SpinWait.SpinUntil(() => typing.IsCompleted, A_MOMENT).ShouldBeFalse();
            long began = Stopwatch.GetTimestamp();
            answered.SetResult();

            (await typing.WaitAsync(LONG_ENOUGH, Ct)).ShouldBeNull();

            // A tenth of a second before the accent, and another before its letter. A timer can end a little early.
            Stopwatch.GetElapsedTime(began).TotalMilliseconds.ShouldBeGreaterThan(190);
            Typed(desktop, session, "NotifyKeyboardKeycode").ShouldBe("+18 -18 +46 -46 +39 -39 +18 -18");
        }

        [Theory]
        [InlineData("KDE")]
        [InlineData("GNOME")]
        public async Task A_text_the_layout_lacks_a_letter_of_is_not_begun(string named)
        {
            _environment.SetDesktop("wayland", named);
            await using FakeCompositor compositor = FakeCompositor.Start(_environment);
            compositor.Keymap = KEYMAP;
            await using AllowedDesktop desktop = await AllowedDesktop.StartAsync(TestPicture.Colours(64, 48));
            using RemoteDesktopSession session = await desktop.OpenAsync();
            KeyboardPlatform keyboard = new KeyboardPlatform(session, _activeLayout, TimeProvider.System);

            keyboard.TypeText("eψ😀", Ct).ShouldBe("The text could not be typed: the active keyboard layout, English (US), does not have ψ 😀. "
                + "StepinFlow types on the active layout only, so switch to one that has the whole text.");

            session.Presses().WaitForAnswers();
            desktop.Service.Presses().ShouldBeEmpty();
        }

        // GNOME switches it a moment after the shortcut's keys.
        [Fact]
        public async Task A_layout_GNOME_is_still_switching_to_is_waited_for()
        {
            _environment.SetDesktop("wayland", "GNOME");
            await using FakeCompositor compositor = FakeCompositor.Start(_environment);
            compositor.Keymap = KEYMAP;
            await using AllowedDesktop desktop = await AllowedDesktop.StartAsync(TestPicture.Colours(64, 48));
            using RemoteDesktopSession session = await desktop.OpenAsync();
            KeyboardPlatform keyboard = new KeyboardPlatform(session, _activeLayout, TimeProvider.System);

            Task<string?> typing = Task.Run(() => keyboard.TypeText("ψ", Ct), Ct);
            SpinWait.SpinUntil(() => _activeLayout.Reads > 0, LONG_ENOUGH).ShouldBeTrue();
            _activeLayout.Layout = GREEK;

            (await typing.WaitAsync(LONG_ENOUGH, Ct)).ShouldBeNull();
            Typed(desktop, session, "NotifyKeyboardKeysym").ShouldBe("+2040 -2040");
        }

        [Fact]
        public async Task A_desktop_that_does_not_say_which_layout_is_active_is_told()
        {
            _environment.SetDesktop("wayland", "KDE");
            await using FakeCompositor compositor = FakeCompositor.Start(_environment);
            compositor.Keymap = KEYMAP;
            await using AllowedDesktop desktop = await AllowedDesktop.StartAsync(TestPicture.Colours(64, 48));
            using RemoteDesktopSession session = await desktop.OpenAsync();
            KeyboardPlatform keyboard = new KeyboardPlatform(session, _activeLayout, TimeProvider.System);
            _activeLayout.WhyNot = "the desktop did not say.";

            keyboard.TypeText("e", Ct).ShouldBe("The text could not be typed: the desktop did not say.");
        }

        [Fact]
        public async Task Stopped_it_ends_before_the_next_letter_and_leaves_no_accent_without_its_own()
        {
            SkipUnlessComposed();
            _environment.SetDesktop("wayland", "KDE");
            await using FakeCompositor compositor = FakeCompositor.Start(_environment);
            compositor.Keymap = KEYMAP;
            await using AllowedDesktop desktop = await AllowedDesktop.StartAsync(TestPicture.Colours(64, 48));
            using RemoteDesktopSession session = await desktop.OpenAsync();
            KeyboardPlatform keyboard = new KeyboardPlatform(session, _activeLayout, TimeProvider.System);
            _activeLayout.Layout = GREEK;
            TaskCompletionSource answered = new TaskCompletionSource();
            desktop.Service.AnswersAfter = answered.Task;
            using CancellationTokenSource stop = new CancellationTokenSource();

            // Stopped between the accent and its letter, which waits for the answer to it.
            Task<string?> typing = Task.Run(() => keyboard.TypeText("έέ", stop.Token), Ct);
            SpinWait.SpinUntil(() => desktop.Service.Presses().Count > 0, LONG_ENOUGH).ShouldBeTrue();
            await stop.CancelAsync();
            answered.SetResult();

            (await typing.WaitAsync(LONG_ENOUGH, Ct)).ShouldBeNull();
            Typed(desktop, session, "NotifyKeyboardKeycode").ShouldBe("+39 -39 +18 -18");
        }


        // ================================================================
        // Private methods
        // ================================================================

        // Each as + and its number as it goes down, and - as it comes up, once the desktop has answered them all.
        private static string Typed(AllowedDesktop desktop, RemoteDesktopSession session, string method)
        {
            session.Presses().WaitForAnswers();

            List<string> typed = new List<string>();
            foreach (string press in desktop.Service.Presses())
            {
                string[] parts = press.Split(' ');
                parts[0].ShouldBe(method);
                typed.Add((parts[2] == "1" ? "+" : "-") + parts[1]);
            }

            return string.Join(' ', typed);
        }
    }
}
