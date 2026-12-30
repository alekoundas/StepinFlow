namespace Platform.Linux.Tests.Windowing
{
    /// <summary>A window for <see cref="FakeKWin"/> and <see cref="FakeGnomeShell"/>: an ordinary X11 program's, but for what a test sets.</summary>
    public sealed class FakeWindow
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public int ProcessId { get; set; } = 41;
        public string Title { get; set; } = "Firestone";
        public string WindowClass { get; set; } = "Firestone.x86_64";

        /// <summary>Its outside, in the desktop's logical space. One that fills the screen goes back to it.</summary>
        public double X { get; set; } = 100;
        public double Y { get; set; } = 80;
        public double Width { get; set; } = 1280;
        public double Height { get; set; } = 750;

        public double TitleBar { get; set; } = 30;
        public double Border { get; set; } = 2;

        /// <summary>How far the program paints around a window whose title bar it draws itself. GNOME alone counts it to the inside.</summary>
        public double Shadow { get; set; }

        /// <summary>What its title bar becomes with its first new size.</summary>
        public double TitleBarOnceResized { get; set; }

        /// <summary>Its program ends as it is told a new size, and never draws at it.</summary>
        public bool EndsWhenResized { get; set; }

        /// <summary>How long a Wayland program takes to draw itself at a new place. 0 is an X11 one.</summary>
        public int DrawsAfterMs { get; set; }

        /// <summary>Maximised no more, it draws itself at two places on the way before it is back.</summary>
        public bool ComesBackInSteps { get; set; }

        public bool IsMinimized { get; set; }
        public bool IsFullScreen { get; set; }
        public bool IsMaximized { get; set; }
        public bool IsTiled { get; set; }
        public bool IsFixedSize { get; set; }

        /// <summary>One that is not showing. GNOME alone is asked for it, as KWin looks itself.</summary>
        public bool IsOnAnotherWorkspace { get; set; }

        /// <summary>It has the keys.</summary>
        public bool IsInFront { get; set; }
        public bool TakesKeys { get; set; } = true;

        /// <summary>How long a program under Wine or Proton takes to take them itself. GNOME alone waits for it.</summary>
        public int TakesKeysAfterMs { get; set; }

        public bool IsCloseable { get; set; } = true;
        public bool AsksBeforeClosing { get; set; }

        /// <summary>Closed, and still fading out.</summary>
        public bool HasClosed { get; set; }

        /// <summary>The id of the window it is a dialog of.</summary>
        public string DialogOf { get; set; } = string.Empty;

        /// <summary>
        /// Or a "panel", a "menu", or an "unmanaged" one, which the window manager leaves alone. On GNOME
        /// a type of Mutter's own too, UTILITY say.
        /// </summary>
        public string Kind { get; set; } = "application";
    }
}
