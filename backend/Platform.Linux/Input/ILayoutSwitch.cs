namespace Platform.Linux.Input
{
    /// <summary>
    /// Which of the desktop's keyboard layouts types, and a switch to another. KDE switches them for any
    /// program that asks; GNOME only for its own shell, so StepinFlow's extension does it there.
    /// </summary>
    public interface ILayoutSwitch
    {
        /// <summary>The layout that types, by its place in the keymap. Throws why the desktop does not say.</summary>
        int ActiveLayout();

        /// <summary>Has another layout type, and returns once the desktop types on it. Throws why it does not.</summary>
        void SwitchTo(int layout);
    }
}
