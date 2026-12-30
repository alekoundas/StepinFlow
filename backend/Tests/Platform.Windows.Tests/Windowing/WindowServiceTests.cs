using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Core.Models.Business;
using Core.Ports;
using Platform.Windows.Tests.Desktops;
using Platform.Windows.Windowing;
using Tests.Shared.Ports;

namespace Platform.Windows.Tests.Windowing
{
    /// <summary>Windows' windows: the test's own, on a desktop nobody sees.</summary>
    public sealed class WindowServiceTests : BaseWindowServiceTests, IDisposable
    {
        private readonly HiddenDesktop _desktop = new HiddenDesktop();
        private readonly List<HiddenWindow> _open = new List<HiddenWindow>();
        private readonly IWindowService _windows;

        public WindowServiceTests()
        {
            _windows = _desktop.Reach<IWindowService>(new WindowService());
        }

        public void Dispose()
        {
            foreach (HiddenWindow window in _open)
                window.Dispose();

            _desktop.Dispose();
        }

        protected override bool HasFront
        {
            get { return false; }
        }

        protected override Task<IWindowService> OpenAsync(params TestWindow[] windows)
        {
            foreach (TestWindow window in windows)
                Open(() => FormOf(window));

            return Task.FromResult(_windows);
        }


        // ================================================================
        // What only Windows has
        // ================================================================

        // As a program that carries on beside the clock does.
        [Fact]
        public void A_window_that_hid_itself_is_neither_listed_nor_open()
        {
            HiddenWindow window = Open(() => new HiddenForm { Text = "Player" });
            _windows.IsWindowOpen(window.Handle).ShouldBeTrue();

            window.Ask(() => Control.FromHandle(window.Handle.Value)!.Visible = false);

            _windows.ListWindows().ShouldBeEmpty();
            _windows.IsWindowOpen(window.Handle).ShouldBeFalse();
            _windows.GetProcessId(window.Handle).ShouldBe(Environment.ProcessId);
        }

        [Fact]
        public void A_window_is_listed_with_the_program_it_is_of()
        {
            HiddenWindow window = Open(() => new HiddenForm { Text = "Ψάρι é 🐟 - Notes" });

            SystemWindow listed = _windows.ListWindows().ShouldHaveSingleItem();

            listed.Handle.ShouldBe(window.Handle);
            listed.Title.ShouldBe("Ψάρι é 🐟 - Notes");
            listed.ProcessId.ShouldBe(Environment.ProcessId);
            listed.ProcessName.ShouldBe(Path.GetFileNameWithoutExtension(Environment.ProcessPath));
        }

        // A point lands on the button. The window a person sees is what it is in.
        [Fact]
        public void A_point_on_a_control_is_in_its_window()
        {
            HiddenWindow window = Open(() =>
            {
                HiddenForm form = new HiddenForm { Text = "Notes", StartPosition = FormStartPosition.Manual, Bounds = new Rectangle(100, 80, 700, 500) };
                form.Controls.Add(new Button { Text = "Save", Dock = DockStyle.Fill });
                return form;
            });

            _windows.GetWindowAt(new Point(400, 300)).Handle.ShouldBe(window.Handle);
        }

        // As while the PC is locked, or Windows asks whether a program may change it.
        [Fact]
        public void No_window_is_in_front_on_a_desktop_that_is_not_shown()
        {
            Open(() => new HiddenForm { Text = "Notes" });

            _windows.GetWindowInFront().Handle.ShouldBe(WindowHandle.None);
        }

        [Fact]
        public void A_title_bar_that_changes_with_the_size_is_measured_again()
        {
            HiddenWindow window = Open(() => new WrappingForm { Text = "Notes", StartPosition = FormStartPosition.Manual, Bounds = new Rectangle(100, 80, 900, 500) });

            _windows.ResizeWindow(window.Handle, 300, 400, ignoreWindowBorders: true).ShouldBeTrue();

            _windows.GetWindowBounds(window.Handle, ignoreWindowBorders: true).Size.ShouldBe(new Size(300, 400));
        }


        // ================================================================
        // Private methods
        // ================================================================

        private HiddenWindow Open(Func<HiddenForm> make)
        {
            HiddenWindow window = _desktop.Open(make);
            _open.Add(window);
            return window;
        }

        private static HiddenForm FormOf(TestWindow window)
        {
            HiddenForm form = new HiddenForm { Text = window.Title, StartPosition = FormStartPosition.Manual, Bounds = window.Place };

            if (window.IsFixedSize)
            {
                form.MinimumSize = window.Place.Size;
                form.MaximumSize = window.Place.Size;
            }

            if (window.IsMinimised)
                form.WindowState = FormWindowState.Minimized;

            if (window.AsksBeforeClosing)
                form.FormClosing += (sender, e) => e.Cancel = true;

            return form;
        }


        // ================================================================
        // Private types
        // ================================================================

        // Once narrow it has another line above its inside, as a menu that wraps does.
        private sealed class WrappingForm : HiddenForm
        {
            private const int WM_NCCALCSIZE = 0x0083;
            private const int LEFT = 0;
            private const int TOP = 4;
            private const int RIGHT = 8;

            protected override void WndProc(ref Message m)
            {
                base.WndProc(ref m);

                if (m.Msg != WM_NCCALCSIZE)
                    return;

                int width = Marshal.ReadInt32(m.LParam, RIGHT) - Marshal.ReadInt32(m.LParam, LEFT);
                if (width < 600)
                    Marshal.WriteInt32(m.LParam, TOP, Marshal.ReadInt32(m.LParam, TOP) + 20);
            }
        }
    }
}
