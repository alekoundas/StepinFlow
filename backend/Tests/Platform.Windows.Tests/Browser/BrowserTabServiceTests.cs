using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Core.Models.Business;
using Core.Ports;
using Platform.Windows.Browser;
using Platform.Windows.Tests.Desktops;
using Tests.Shared.Ports;

namespace Platform.Windows.Tests.Browser
{
    /// <summary>
    /// A browser's tabs read through UI Automation, from windows of the test's own on a desktop nobody sees.
    /// Windows Forms' tabs, text boxes and rich text box answer as a browser's tabs, address bar and page do.
    /// </summary>
    public sealed class BrowserTabServiceTests : BaseBrowserTabServiceTests, IDisposable
    {
        private static readonly Rectangle PAGE = new Rectangle(10, 90, 600, 300);

        private readonly HiddenDesktop _desktop = new HiddenDesktop();
        private readonly List<HiddenWindow> _open = new List<HiddenWindow>();
        private readonly IBrowserTabService _tabs;

        public BrowserTabServiceTests()
        {
            _tabs = _desktop.Reach<IBrowserTabService>(new BrowserTabService());
        }

        public void Dispose()
        {
            foreach (HiddenWindow window in _open)
                window.Dispose();

            _desktop.Dispose();
        }

        protected override Task<(IBrowserTabService Tabs, WindowHandle Window)> OpenAsync(int front, params string[] addresses)
        {
            HiddenWindow window = Open(() =>
            {
                TextBox bar = new TextBox { Text = addresses[front], Bounds = new Rectangle(10, 50, 500, 30) };
                TabControl strip = new TabControl { Bounds = new Rectangle(10, 10, 600, 30) };
                strip.TabPages.AddRange(addresses.Select(x => new TabPage(x)).ToArray());
                strip.SelectedIndex = front;
                strip.SelectedIndexChanged += (sender, e) => bar.Text = addresses[strip.SelectedIndex];

                return FormWith(strip, bar, new RichTextBox { Text = "A page", Bounds = PAGE });
            });

            return Task.FromResult((_tabs, window.Handle));
        }


        // ================================================================
        // The address
        // ================================================================

        // Firefox's address bar is a combo box.
        [Fact]
        public void A_combo_box_is_an_address_bar_too()
        {
            HiddenWindow window = Open(() => FormWith(
                new ComboBox { Text = "example.org", Bounds = new Rectangle(10, 50, 500, 30) },
                new RichTextBox { Bounds = PAGE }));

            _tabs.Read(window.Handle).Address.ShouldBe("example.org");
        }

        [Fact]
        public void A_field_in_the_page_is_never_the_address()
        {
            HiddenWindow window = Open(() =>
            {
                RichTextBox page = new RichTextBox { Bounds = PAGE };
                page.Controls.Add(new TextBox { Text = "typed into the page", Bounds = new Rectangle(20, 20, 200, 30) });
                return FormWith(page, new TextBox { Text = "example.org", Bounds = new Rectangle(10, 50, 500, 30) });
            });

            _tabs.Read(window.Handle).Address.ShouldBe("example.org");
        }

        [Fact]
        public void The_first_field_with_something_in_it_is_the_address()
        {
            HiddenWindow window = Open(() => FormWith(
                new TextBox { Bounds = new Rectangle(10, 10, 200, 30) },
                new TextBox { Text = "example.org", Bounds = new Rectangle(10, 50, 200, 30) },
                new TextBox { Text = "a search", Bounds = new Rectangle(300, 50, 200, 30) }));

            _tabs.Read(window.Handle).Address.ShouldBe("example.org");
        }

        [Fact]
        public void A_window_with_no_address_no_tabs_and_no_page_says_so()
        {
            HiddenWindow window = Open(() => FormWith(new Button { Text = "Open", Bounds = new Rectangle(10, 10, 200, 30) }));

            BrowserWindow read = _tabs.Read(window.Handle);

            (read.Address, read.Page, read.TabCount, read.FrontTab).ShouldBe((null, Rectangle.Empty, 0, -1));
        }


        // ================================================================
        // The page
        // ================================================================

        [Fact]
        public void The_page_is_where_it_is_on_the_screen()
        {
            Rectangle place = Rectangle.Empty;
            HiddenWindow window = Open(() =>
            {
                RichTextBox page = new RichTextBox { Bounds = PAGE };
                HiddenForm form = FormWith(page);
                form.Shown += (sender, e) => place = form.RectangleToScreen(page.Bounds);
                return form;
            });

            _tabs.Read(window.Handle).Page.ShouldBe(window.Ask(() => place));
        }

        // A page switched away from is still there, out of sight, and may be the bigger one.
        [Fact]
        public void The_page_in_sight_wins_over_a_bigger_one_out_of_it()
        {
            HiddenWindow window = Open(() => FormWith(
                new HiddenPage { Bounds = new Rectangle(10, 90, 600, 300) },
                new RichTextBox { Bounds = new Rectangle(10, 90, 300, 200) }));

            _tabs.Read(window.Handle).Page.Size.ShouldBe(new Size(300, 200));
        }

        [Fact]
        public void With_none_in_sight_the_biggest_is_the_page()
        {
            HiddenWindow window = Open(() => FormWith(
                new HiddenPage { Bounds = new Rectangle(10, 90, 300, 200) },
                new HiddenPage { Bounds = new Rectangle(10, 90, 600, 300) },
                new HiddenPage { Bounds = new Rectangle(10, 90, 620, 50) }));

            _tabs.Read(window.Handle).Page.Size.ShouldBe(new Size(600, 300));
        }

        [Fact]
        public void A_minimised_window_has_no_page()
        {
            HiddenWindow window = Open(() =>
            {
                HiddenForm form = FormWith(
                    new TextBox { Text = "example.org", Bounds = new Rectangle(10, 50, 500, 30) },
                    new HiddenPage { Bounds = PAGE });
                form.WindowState = FormWindowState.Minimized;
                return form;
            });

            BrowserWindow read = _tabs.Read(window.Handle);

            read.Page.ShouldBe(Rectangle.Empty);
            read.Address.ShouldBe("example.org");
        }


        // ================================================================
        // Bringing a tab to the front
        // ================================================================

        [Fact]
        public void A_tab_that_cannot_be_selected_is_pressed()
        {
            int pressed = 0;
            HiddenWindow window = Open(() =>
            {
                Button tab = new Button { Text = "A page", AccessibleRole = AccessibleRole.PageTab, Bounds = new Rectangle(10, 10, 200, 30) };
                tab.Click += (sender, e) => pressed++;
                return FormWith(tab);
            });

            _tabs.Read(window.Handle).TabCount.ShouldBe(1);
            _tabs.SelectTab(window.Handle, 0).ShouldBeTrue();

            window.Ask(() => pressed).ShouldBe(1);
        }

        [Fact]
        public void A_tab_that_refuses_is_not_brought_to_the_front()
        {
            HiddenWindow window = Open(() => FormWith(new RefusingTab { Text = "A page", AccessibleRole = AccessibleRole.PageTab, Bounds = new Rectangle(10, 10, 200, 30) }));

            _tabs.Read(window.Handle).TabCount.ShouldBe(1);
            _tabs.SelectTab(window.Handle, 0).ShouldBeFalse();
        }


        // ================================================================
        // Windows that do not answer
        // ================================================================

        [Fact]
        public void A_window_that_has_closed_has_nothing_to_read()
        {
            HiddenWindow window = Open(() => FormWith(new TextBox { Text = "example.org", Bounds = new Rectangle(10, 50, 500, 30) }));
            window.Dispose();

            _tabs.Read(window.Handle).Address.ShouldBeNull();
            _tabs.SelectTab(window.Handle, 0).ShouldBeFalse();
        }

        // Not a browser's own controls any more, and reading on would take as long as the window is big.
        [Fact]
        public void A_window_of_thousands_of_things_is_not_read_to_its_end()
        {
            HiddenWindow window = Open(() =>
            {
                ListView rows = new ListView { View = View.Details, VirtualMode = true, VirtualListSize = 3100, Bounds = PAGE };
                rows.Columns.Add("Name");
                rows.RetrieveVirtualItem += (sender, e) => e.Item = new ListViewItem($"Row {e.ItemIndex}");
                return FormWith(rows, new TextBox { Text = "example.org", Bounds = new Rectangle(10, 50, 500, 30) });
            });

            _tabs.Read(window.Handle).Address.ShouldBeNull();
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

        // Read in the order given, which is the order they are drawn in.
        private static HiddenForm FormWith(params Control[] controls)
        {
            HiddenForm form = new HiddenForm { Text = "A page - Browser", StartPosition = FormStartPosition.Manual, Bounds = new Rectangle(100, 80, 700, 500) };
            form.Controls.AddRange(controls);
            return form;
        }


        // ================================================================
        // Private types
        // ================================================================

        // As a tab behind has one, and each tab while another window covers them.
        private sealed class HiddenPage : Button
        {
            protected override AccessibleObject CreateAccessibilityInstance()
            {
                return new HiddenObject(this);
            }

            private sealed class HiddenObject : ControlAccessibleObject
            {
                public HiddenObject(Control owner) : base(owner)
                {
                }

                public override AccessibleRole Role
                {
                    get { return AccessibleRole.Document; }
                }

                public override AccessibleStates State
                {
                    get { return AccessibleStates.Offscreen; }
                }
            }
        }

        // As one that goes while it is asked.
        private sealed class RefusingTab : Button
        {
            private const int UIA_E_ELEMENTNOTAVAILABLE = unchecked((int)0x80040201);

            protected override AccessibleObject CreateAccessibilityInstance()
            {
                return new RefusingObject(this);
            }

            private sealed class RefusingObject : ButtonBaseAccessibleObject
            {
                public RefusingObject(Control owner) : base(owner)
                {
                }

                public override void DoDefaultAction()
                {
                    Marshal.ThrowExceptionForHR(UIA_E_ELEMENTNOTAVAILABLE);
                }
            }
        }
    }
}
