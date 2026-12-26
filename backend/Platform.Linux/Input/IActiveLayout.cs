namespace Platform.Linux.Input
{
    /// <summary>
    /// Which of the keymap's layouts is active, the one every key types on. KWin says so to any program
    /// that asks; GNOME Shell to none, but its settings do.
    /// </summary>
    internal interface IActiveLayout
    {
        /// <summary>Its place in the keymap. Throws why the desktop does not say.</summary>
        int Read();
    }
}
