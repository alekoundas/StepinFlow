namespace Platform.Linux.Tests.Windowing
{
    /// <summary>A window for <see cref="FakeKWin"/>: an ordinary X11 program's, but for what a test sets.</summary>
    public sealed class FakeWindow
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public int ProcessId { get; set; } = 41;
        public string Title { get; set; } = "Firestone";
        public string WindowClass { get; set; } = "Firestone.x86_64";

        /// <summary>Its outside, in KWin's logical space. One that fills the screen goes back to it.</summary>
        public double X { get; set; } = 100;
        public double Y { get; set; } = 80;
        public double Width { get; set; } = 1280;
        public double Height { get; set; } = 750;

        public double TitleBar { get; set; } = 30;
        public double Border { get; set; } = 2;

        /// <summary>What its title bar becomes with its first new size.</summary>
        public double TitleBarOnceResized { get; set; }

        /// <summary>How long a Wayland program takes to draw itself at a new place. 0 is an X11 one.</summary>
        public int DrawsAfterMs { get; set; }

        public bool IsMinimized { get; set; }
        public bool IsFullScreen { get; set; }
        public bool IsMaximized { get; set; }
        public bool IsTiled { get; set; }
        public bool IsFixedSize { get; set; }

        /// <summary>It has the keys.</summary>
        public bool IsInFront { get; set; }
        public bool TakesKeys { get; set; } = true;

        public bool IsCloseable { get; set; } = true;
        public bool AsksBeforeClosing { get; set; }

        /// <summary>Closed, and still fading out.</summary>
        public bool HasClosed { get; set; }

        /// <summary>The id of the window it is a dialog of.</summary>
        public string DialogOf { get; set; } = string.Empty;

        /// <summary>Or a "panel", a "menu", or one of "KWin's own".</summary>
        public string Kind { get; set; } = "application";
    }
}
