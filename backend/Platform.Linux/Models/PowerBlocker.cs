namespace Platform.Linux.Models
{
    /// <summary>
    /// A program that asked for the PC not to sleep or shut down.
    /// </summary>
    internal class PowerBlocker
    {
        /// <summary>As it names itself: org.gnome.Ptyxis, or PackageKit.</summary>
        public string Program { get; set; } = string.Empty;

        /// <summary>In its own words. Can be empty.</summary>
        public string Reason { get; set; } = string.Empty;
    }
}
