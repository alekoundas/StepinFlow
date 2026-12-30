using System.Windows.Forms;

namespace Platform.Windows.Tests.Desktops
{
    /// <summary>What every window on the hidden desktop is made from.</summary>
    public class HiddenForm : Form
    {
        private const int WM_GETTITLEBARINFOEX = 0x033F;

        // UI Automation asks a window about its title bar, and Windows asks what draws the screen.
        // For a desktop nobody sees the answer may never come, and the person's windows freeze meanwhile.
        protected override void WndProc(ref Message m)
        {
            if (m.Msg != WM_GETTITLEBARINFOEX)
                base.WndProc(ref m);
        }
    }
}
