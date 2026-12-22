namespace Platform.Linux.Tests.Windowing
{
    /// <summary>What fake-kwin.mjs and fake-gnome.mjs execute StepinFlow's scripts on.</summary>
    public sealed class FakeDesktop
    {
        /// <summary>From the back to the front.</summary>
        public List<FakeWindow> Windows { get; set; } = new List<FakeWindow>();

        /// <summary>The oldest StepinFlow knows: Plasma 6.0, which tells a script less about a window, or GNOME 46.</summary>
        public bool IsOldVersion { get; set; }

        /// <summary>What the window manager throws at a script that asks for its windows. Empty when it lists them.</summary>
        public string Error { get; set; } = string.Empty;

        /// <summary>Makes KWin's waits, of 25 and 30 seconds, that many times shorter.</summary>
        public int TimesFaster { get; set; } = 1;

        /// <summary>How many keyboard layouts Mutter's keymap has. The first types until one switches.</summary>
        public int LayoutCount { get; set; } = 2;
    }
}
