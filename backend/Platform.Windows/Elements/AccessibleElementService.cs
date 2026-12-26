using System.Drawing;
using System.Runtime.InteropServices;
using Core.Models.Business;
using Core.Ports;
using Platform.Windows.Native;
using static Platform.Windows.Native.NativeUiAutomation;

namespace Platform.Windows.Elements
{
    /// <summary>
    /// The element at a point, from Windows' UI Automation: what a screen reader would say about it.
    /// A browser and an ordinary desktop application answer with the element itself - Chromium has
    /// spoken UI Automation natively since Chrome 138 - and an application that draws its own
    /// pixels answers with its window, which says nothing the title does not.
    ///
    /// Asking turns on an application's accessibility tree if nothing had, which a browser builds for
    /// the whole page: the first press of a recording can cost it a moment.
    ///
    /// One automation object, free-threaded, asked from the thread pool: <see cref="NativeUiAutomation"/>.
    /// </summary>
    internal sealed class AccessibleElementService : IAccessibleElementService
    {
        // Deep enough for a button in a card in a list in a page in a browser.
        private const int MAXIMUM_DEPTH = 24;
        private const int MAXIMUM_INSIDE = 4;

        // UI Automation's control types, by their ids from 50000.
        private static readonly string[] ROLES =
        [
            "button", "calendar", "check box", "combo box", "text field", "link", "image", "list item", "list", "menu",
            "menu bar", "menu item", "progress bar", "radio button", "scroll bar", "slider", "spinner", "status bar", "tab", "tab item",
            "text", "tool bar", "tool tip", "tree", "tree item", "custom", "group", "thumb", "data grid", "data item",
            "document", "split button", "window", "pane", "header", "header item", "table", "title bar", "separator", "semantic zoom",
            "app bar",
        ];

        // What a press is worth saying it sat in.
        private static readonly HashSet<string> CONTAINERS = ["dialog", "window", "document", "group", "list", "list item", "menu", "tool bar", "tab item", "data grid", "table", "tree", "pane"];


        // ================================================================
        // Public methods
        // ================================================================

        public AccessibleElement? ElementAt(Point point)
        {
            IUIAutomation? automation = Automation;
            if (automation == null)
                return null;

            try
            {
                IUIAutomationElement element = automation.ElementFromPoint(point);

                return new AccessibleElement
                {
                    Role = RoleOf(element),
                    Name = NameOf(element),
                    Bounds = Bounds(element),
                    IsEnabled = Property(element, UIA_IS_ENABLED_PROPERTY_ID) is not false,
                    IsChecked = CheckedOf(element),
                    IsPassword = Property(element, UIA_IS_PASSWORD_PROPERTY_ID) is true,
                    IsFilled = IsFilled(element),
                    Inside = ContainersOf(automation, element),
                };
            }
            catch (Exception ex) when (ex is COMException or InvalidCastException)
            {
                // Gone as it was asked about, or an application that does not answer.
                return null;
            }
        }


        // ================================================================
        // Private methods
        // ================================================================

        // What it sits in that has a name, nearest first, short of the desktop itself.
        private static List<AccessibleElement> ContainersOf(IUIAutomation automation, IUIAutomationElement element)
        {
            IUIAutomationTreeWalker walker = automation.ControlViewWalker;
            List<AccessibleElement> containers = new List<AccessibleElement>();

            IUIAutomationElement? parent = walker.GetParentElement(element);
            for (int depth = 0; parent != null && depth < MAXIMUM_DEPTH && containers.Count < MAXIMUM_INSIDE; depth++)
            {
                IUIAutomationElement? above = walker.GetParentElement(parent);
                if (above == null)
                    break;

                string role = RoleOf(parent);
                string name = NameOf(parent);
                if (name.Length > 0 && CONTAINERS.Contains(role))
                    containers.Add(new AccessibleElement { Role = role, Name = name });

                parent = above;
            }

            return containers;
        }

        private static string RoleOf(IUIAutomationElement element)
        {
            if (Property(element, UIA_CONTROL_TYPE_PROPERTY_ID) is not int controlType)
                return string.Empty;

            int index = controlType - 50000;
            if (index < 0 || index >= ROLES.Length)
                return string.Empty;

            if (ROLES[index] == "window" && Property(element, UIA_IS_DIALOG_PROPERTY_ID) is true)
                return "dialog";

            return ROLES[index];
        }

        private static string NameOf(IUIAutomationElement element)
        {
            if (Property(element, UIA_NAME_PROPERTY_ID) is not string name)
                return string.Empty;

            return string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        }

        // A check box or a toggle by its state, a radio button by whether it is the one selected. Asked
        // only of an element that has the pattern: anything else answers with the default, unticked.
        private static bool? CheckedOf(IUIAutomationElement element)
        {
            if (Property(element, UIA_IS_TOGGLE_PATTERN_AVAILABLE_PROPERTY_ID) is true && Property(element, UIA_TOGGLE_STATE_PROPERTY_ID) is int state)
                return state == TOGGLE_STATE_ON;

            bool isSelectable = Property(element, UIA_IS_SELECTION_ITEM_PATTERN_AVAILABLE_PROPERTY_ID) is true;
            if (isSelectable && RoleOf(element) == "radio button" && Property(element, UIA_SELECTION_ITEM_IS_SELECTED_PROPERTY_ID) is bool isSelected)
                return isSelected;

            return null;
        }

        // A link has a value too, its address. A field that does not say counts as filled.
        private static bool IsFilled(IUIAutomationElement element)
        {
            string role = RoleOf(element);
            if (role != "text field" && role != "combo box")
                return false;

            bool hasValue = Property(element, UIA_IS_VALUE_PATTERN_AVAILABLE_PROPERTY_ID) is true;
            if (!hasValue || Property(element, UIA_VALUE_VALUE_PROPERTY_ID) is not string value)
                return true;

            return !string.IsNullOrWhiteSpace(value);
        }
    }
}
