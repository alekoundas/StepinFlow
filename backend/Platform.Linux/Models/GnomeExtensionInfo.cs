namespace Platform.Linux.Models
{
    /// <summary>An extension as GNOME Shell has it.</summary>
    internal class GnomeExtensionInfo
    {
        /// <summary>Turned on. It stays so while the screen is locked, when GNOME lets it do nothing.</summary>
        public bool IsEnabled { get; set; }

        /// <summary>At work, which it is a moment after it is turned on. Not while the screen is locked.</summary>
        public bool IsActive { get; set; }

        /// <summary>Its metadata.json does not name this GNOME version, so GNOME does not load it.</summary>
        public bool IsOutOfDate { get; set; }

        /// <summary>What it threw as GNOME loaded it. Empty when it did not.</summary>
        public string Error { get; set; } = string.Empty;
    }
}
