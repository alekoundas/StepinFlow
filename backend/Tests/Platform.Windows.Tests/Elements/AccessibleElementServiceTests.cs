using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Core.Models.Business;
using Core.Ports;
using Platform.Windows.Elements;
using Platform.Windows.Tests.Desktops;
using Tests.Shared.Ports;

namespace Platform.Windows.Tests.Elements
{
    /// <summary>UI Automation asked about windows of the test's own, on a desktop nobody sees.</summary>
    public sealed class AccessibleElementServiceTests : BaseAccessibleElementServiceTests, IDisposable
    {
        private const string TITLE = "Checkout";

        private readonly HiddenDesktop _desktop = new HiddenDesktop();
        private readonly List<HiddenWindow> _open = new List<HiddenWindow>();
        private readonly IAccessibleElementService _elements;

        public AccessibleElementServiceTests()
        {
            _elements = _desktop.Reach<IAccessibleElementService>(new AccessibleElementService());
        }

        public void Dispose()
        {
            foreach (HiddenWindow window in _open)
                window.Dispose();

            _desktop.Dispose();
        }

        protected override Task<(IAccessibleElementService Elements, Rectangle AddToCart, Rectangle Pay)> OpenAsync()
        {
            Button addToCart = new Button { Text = "Add to cart", Bounds = new Rectangle(20, 20, 150, 40) };
            Button pay = new Button { Text = "Pay", Bounds = new Rectangle(20, 100, 150, 40) };
            HiddenWindow window = Open(() => FormWith(addToCart, pay));

            return Task.FromResult((_elements, PlaceOf(window, addToCart), PlaceOf(window, pay)));
        }


        // ================================================================
        // What it is
        // ================================================================

        // Each of UI Automation's kinds that Windows Forms has a role for.
        [Fact]
        public void Each_kind_has_its_name_in_English()
        {
            List<(AccessibleRole Role, string Said)> kinds =
            [
                (AccessibleRole.PushButton, "button"), (AccessibleRole.CheckButton, "check box"), (AccessibleRole.ComboBox, "combo box"), (AccessibleRole.Text, "text field"),
                (AccessibleRole.Link, "link"), (AccessibleRole.Graphic, "image"), (AccessibleRole.ListItem, "list item"), (AccessibleRole.List, "list"),
                (AccessibleRole.MenuPopup, "menu"), (AccessibleRole.MenuBar, "menu bar"), (AccessibleRole.MenuItem, "menu item"), (AccessibleRole.ProgressBar, "progress bar"),
                (AccessibleRole.RadioButton, "radio button"), (AccessibleRole.ScrollBar, "scroll bar"), (AccessibleRole.Slider, "slider"), (AccessibleRole.SpinButton, "spinner"),
                (AccessibleRole.StatusBar, "status bar"), (AccessibleRole.PageTabList, "tab"), (AccessibleRole.PageTab, "tab item"), (AccessibleRole.StaticText, "text"),
                (AccessibleRole.ToolBar, "tool bar"), (AccessibleRole.ToolTip, "tool tip"), (AccessibleRole.Outline, "tree"), (AccessibleRole.OutlineItem, "tree item"),
                (AccessibleRole.Grouping, "group"), (AccessibleRole.Grip, "thumb"), (AccessibleRole.Cell, "data item"), (AccessibleRole.Document, "document"),
                (AccessibleRole.SplitButton, "split button"), (AccessibleRole.Window, "window"), (AccessibleRole.Pane, "pane"), (AccessibleRole.ColumnHeader, "header"),
                (AccessibleRole.Table, "table"), (AccessibleRole.TitleBar, "title bar"), (AccessibleRole.Separator, "separator"),
            ];

            List<Button> controls = kinds.Select((x, i) => new Button { AccessibleRole = x.Role, Bounds = new Rectangle(10 + i % 7 * 90, 10 + i / 7 * 40, 80, 30) }).ToList();
            HiddenWindow window = Open(() => FormWith(controls.ToArray<Control>()));

            List<(AccessibleRole Role, string Said)> said = controls.Select(x => (x.AccessibleRole, At(window, x).Role)).ToList();

            said.ShouldBe(kinds);
        }

        [Theory]
        [InlineData("Add to cart", "Add to cart")]
        [InlineData("  Add\r\n   to  cart ", "Add to cart")]
        [InlineData("", "")]
        public void Its_name_reads_as_one_line(string name, string said)
        {
            Button button = new Button { AccessibleName = name, Bounds = new Rectangle(20, 20, 150, 40) };
            HiddenWindow window = Open(() => FormWith(button));

            At(window, button).Name.ShouldBe(said);
        }

        [Fact]
        public void One_that_cannot_be_used_yet_says_so()
        {
            Button on = new Button { Text = "Add to cart", Bounds = new Rectangle(20, 20, 150, 40) };
            Button off = new Button { Text = "Pay", Bounds = new Rectangle(20, 100, 150, 40), Enabled = false };
            HiddenWindow window = Open(() => FormWith(on, off));

            At(window, on).IsEnabled.ShouldBeTrue();
            At(window, off).IsEnabled.ShouldBeFalse();
        }

        [Fact]
        public void Only_what_can_be_ticked_says_whether_it_is()
        {
            CheckBox ticked = new CheckBox { Checked = true, Bounds = new Rectangle(10, 10, 100, 30) };
            CheckBox empty = new CheckBox { Bounds = new Rectangle(10, 50, 100, 30) };
            CheckBox half = new CheckBox { ThreeState = true, CheckState = CheckState.Indeterminate, Bounds = new Rectangle(10, 90, 100, 30) };
            CheckBox pressed = new CheckBox { Appearance = Appearance.Button, Checked = true, Bounds = new Rectangle(10, 130, 100, 30) };
            RadioButton chosen = new RadioButton { Checked = true, Bounds = new Rectangle(10, 170, 100, 30) };
            RadioButton other = new RadioButton { Bounds = new Rectangle(10, 210, 100, 30) };
            Button button = new Button { Bounds = new Rectangle(10, 250, 100, 30) };
            TabControl tabs = new TabControl { Bounds = new Rectangle(10, 290, 300, 60) };
            tabs.TabPages.Add("Chosen too, and not ticked");
            HiddenWindow window = Open(() => FormWith(ticked, empty, half, pressed, chosen, other, button, tabs));

            At(window, ticked).IsChecked.ShouldBe(true);
            At(window, empty).IsChecked.ShouldBe(false);
            At(window, half).IsChecked.ShouldBe(false);
            At(window, pressed).IsChecked.ShouldBe(true);
            At(window, chosen).IsChecked.ShouldBe(true);
            At(window, other).IsChecked.ShouldBe(false);
            At(window, button).IsChecked.ShouldBeNull();

            AccessibleElement tab = At(window, tabs, new Point(30, 10));
            (tab.Role, tab.IsChecked).ShouldBe(("tab item", null));
        }


        // ================================================================
        // What is in it
        // ================================================================

        [Theory]
        [InlineData("", false)]
        [InlineData("   ", false)]
        [InlineData("John Smith", true)]
        public void A_field_is_filled_once_something_is_typed_in_it(string typed, bool isFilled)
        {
            TextBox field = new TextBox { Text = typed, PlaceholderText = "you@example.com", Bounds = new Rectangle(20, 20, 200, 30) };
            HiddenWindow window = Open(() => FormWith(field));

            AccessibleElement element = At(window, field);

            (element.Role, element.IsFilled, element.IsPassword).ShouldBe(("text field", isFilled, false));
        }

        [Fact]
        public void A_field_that_hides_what_is_typed_is_a_password()
        {
            TextBox field = new TextBox { UseSystemPasswordChar = true, AccessibleName = "Password", Bounds = new Rectangle(20, 20, 200, 30) };
            HiddenWindow window = Open(() => FormWith(field));

            AccessibleElement element = At(window, field);

            (element.Role, element.Name, element.IsPassword).ShouldBe(("text field", "Password", true));
        }

        [Fact]
        public void A_list_to_choose_from_is_filled_once_something_is_chosen()
        {
            ComboBox chosen = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Bounds = new Rectangle(20, 20, 200, 30) };
            ComboBox empty = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Bounds = new Rectangle(20, 100, 200, 30) };
            chosen.Items.Add("Greece");
            chosen.SelectedIndex = 0;
            HiddenWindow window = Open(() => FormWith(chosen, empty));

            (At(window, chosen).Role, At(window, chosen).IsFilled).ShouldBe(("combo box", true));
            (At(window, empty).Role, At(window, empty).IsFilled).ShouldBe(("combo box", false));
        }

        // How far a bar has come is a value too.
        [Fact]
        public void Only_a_field_can_be_filled()
        {
            Button button = new Button { Text = "Pay", Bounds = new Rectangle(20, 20, 200, 30) };
            ProgressBar bar = new ProgressBar { Value = 50, Bounds = new Rectangle(20, 100, 200, 30) };
            HiddenWindow window = Open(() => FormWith(button, bar));

            At(window, button).IsFilled.ShouldBeFalse();
            (At(window, bar).Role, At(window, bar).IsFilled).ShouldBe(("progress bar", false));
        }

        // As a field drawn by its own program, which tells its kind and nothing of what is in it.
        [Fact]
        public void A_field_that_does_not_say_counts_as_filled()
        {
            Panel field = new Panel { AccessibleRole = AccessibleRole.ComboBox, Bounds = new Rectangle(20, 20, 200, 30) };
            HiddenWindow window = Open(() => FormWith(field));

            At(window, field).IsFilled.ShouldBeTrue();
        }


        // ================================================================
        // What it sits in
        // ================================================================

        [Fact]
        public void What_it_sits_in_is_said_from_the_nearest_where_it_has_a_name()
        {
            Button button = new Button { Text = "Pay", Bounds = new Rectangle(20, 30, 100, 40) };
            Panel nameless = new Panel { Bounds = new Rectangle(10, 20, 300, 100) };
            GroupBox shipping = new GroupBox { Text = "Shipping", Bounds = new Rectangle(10, 10, 400, 200) };
            nameless.Controls.Add(button);
            shipping.Controls.Add(nameless);
            HiddenWindow window = Open(() => FormWith(shipping));

            InsideOf(At(window, button)).ShouldBe([("group", "Shipping"), ("window", TITLE)]);
        }

        [Fact]
        public void No_more_than_the_four_nearest_are_said()
        {
            Button button = new Button { Text = "Pay", Bounds = new Rectangle(5, 20, 100, 30) };
            Control outermost = Nest(button, ["First", "Second", "Third", "Fourth", "Fifth"]);
            HiddenWindow window = Open(() => FormWith(outermost));

            InsideOf(At(window, button)).ShouldBe([("group", "First"), ("group", "Second"), ("group", "Third"), ("group", "Fourth")]);
        }

        [Fact]
        public void What_is_far_above_is_not_looked_for()
        {
            Button button = new Button { Text = "Pay", Bounds = new Rectangle(0, 0, 100, 30) };
            Control outermost = Nest(button, Enumerable.Repeat(string.Empty, 30).ToArray());
            HiddenWindow window = Open(() => FormWith(outermost));

            AccessibleElement element = At(window, button);

            element.Name.ShouldBe("Pay");
            element.Inside.ShouldBeEmpty();
        }

        [Fact]
        public void A_window_that_waits_for_an_answer_is_a_dialog()
        {
            Button button = new Button { Text = "Yes", Bounds = new Rectangle(20, 20, 100, 40) };
            using HiddenForm dialog = new HiddenForm { Text = "Delete it?", StartPosition = FormStartPosition.Manual, Bounds = new Rectangle(150, 150, 300, 200) };
            using ManualResetEventSlim isShown = new ManualResetEventSlim();
            dialog.Controls.Add(button);
            dialog.Shown += (sender, e) => isShown.Set();
            HiddenForm owner = FormWith();
            HiddenWindow window = Open(() => owner);

            window.Ask(() => owner.BeginInvoke(() => dialog.ShowDialog(owner)));
            isShown.Wait(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken).ShouldBeTrue();
            AccessibleElement element = At(window, button);
            window.Ask(() => dialog.DialogResult = DialogResult.Cancel);

            InsideOf(element)[0].ShouldBe(("dialog", "Delete it?"));
        }


        // ================================================================
        // Programs that do not answer
        // ================================================================

        [Fact]
        public void What_a_program_does_not_say_is_left_out()
        {
            SilentButton button = new SilentButton { Text = "Pay", Bounds = new Rectangle(20, 20, 150, 40) };
            HiddenWindow window = Open(() => FormWith(button));

            AccessibleElement element = At(window, button);

            (element.Role, element.Name).ShouldBe((string.Empty, string.Empty));
        }

        [Fact]
        public void A_program_that_hangs_says_nothing()
        {
            Button button = new Button { Text = "Pay", Bounds = new Rectangle(20, 20, 150, 40) };
            HiddenForm form = FormWith(button);
            HiddenWindow window = Open(() => form);
            Point middle = MiddleOf(PlaceOf(window, button));
            using ManualResetEventSlim isAnswered = new ManualResetEventSlim();

            // Spun, as a wait on an STA thread still answers what is asked of its window.
            window.Ask(() => form.BeginInvoke(() => SpinWait.SpinUntil(() => isAnswered.IsSet, TimeSpan.FromSeconds(30))));
            AccessibleElement? element = _elements.ElementAt(middle);
            isAnswered.Set();

            element.ShouldBeNull();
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

        private static HiddenForm FormWith(params Control[] controls)
        {
            HiddenForm form = new HiddenForm { Text = TITLE, StartPosition = FormStartPosition.Manual, Bounds = new Rectangle(100, 80, 700, 500) };
            form.Controls.AddRange(controls);
            return form;
        }

        // Each inside the next, as big as the window, so what is in the first shows.
        private static Control Nest(Control control, string[] names)
        {
            Control inner = control;
            foreach (string name in names)
            {
                Control outer = name.Length > 0 ? new GroupBox { Text = name } : new Panel();
                outer.Bounds = new Rectangle(0, 0, 600, 400);
                outer.Controls.Add(inner);
                inner = outer;
            }

            return inner;
        }

        private AccessibleElement At(HiddenWindow window, Control control)
        {
            return _elements.ElementAt(MiddleOf(PlaceOf(window, control))).ShouldNotBeNull();
        }

        private AccessibleElement At(HiddenWindow window, Control control, Point inIt)
        {
            Point point = window.Ask(() => control.PointToScreen(inIt));
            return _elements.ElementAt(point).ShouldNotBeNull();
        }

        private static Rectangle PlaceOf(HiddenWindow window, Control control)
        {
            return window.Ask(() => control.Parent!.RectangleToScreen(control.Bounds));
        }

        private static Point MiddleOf(Rectangle place)
        {
            return new Point(place.Left + place.Width / 2, place.Top + place.Height / 2);
        }

        private static List<(string Role, string Name)> InsideOf(AccessibleElement element)
        {
            return element.Inside.Select(x => (x.Role, x.Name)).ToList();
        }


        // ================================================================
        // Private types
        // ================================================================

        // Gone as it is asked what it is.
        private sealed class SilentButton : Button
        {
            private const int UIA_E_ELEMENTNOTAVAILABLE = unchecked((int)0x80040201);

            protected override AccessibleObject CreateAccessibilityInstance()
            {
                return new SilentObject(this);
            }

            private sealed class SilentObject : ControlAccessibleObject
            {
                public SilentObject(Control owner) : base(owner)
                {
                }

                public override AccessibleRole Role
                {
                    get
                    {
                        Marshal.ThrowExceptionForHR(UIA_E_ELEMENTNOTAVAILABLE);
                        return AccessibleRole.None;
                    }
                }

                public override string? Name
                {
                    get
                    {
                        Marshal.ThrowExceptionForHR(UIA_E_ELEMENTNOTAVAILABLE);
                        return null;
                    }
                }
            }
        }
    }
}
