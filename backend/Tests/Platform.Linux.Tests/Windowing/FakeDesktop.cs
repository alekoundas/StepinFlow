namespace Platform.Linux.Tests.Windowing
{
    /// <summary>What fake-kwin.mjs executes a script on.</summary>
    public sealed class FakeDesktop
    {
        /// <summary>From the back to the front, as KWin lists them.</summary>
        public List<FakeWindow> Windows { get; set; } = new List<FakeWindow>();

        /// <summary>Plasma 6.0, which tells a script less about a window.</summary>
        public bool IsOldPlasma { get; set; }

        /// <summary>What KWin throws at a script that asks for its windows. Empty when it lists them.</summary>
        public string Error { get; set; } = string.Empty;

        /// <summary>Makes KWin's waits, of 25 and 30 seconds, that many times shorter.</summary>
        public int TimesFaster { get; set; } = 1;
    }
}
