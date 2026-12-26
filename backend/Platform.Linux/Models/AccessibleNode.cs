namespace Platform.Linux.Models
{
    /// <summary>
    /// One thing of a program on the accessibility bus, as AT-SPI names it: a window, a control or
    /// the program itself.
    /// </summary>
    internal class AccessibleNode
    {
        /// <summary>The program's own name on the bus, such as :1.242.</summary>
        public string BusName { get; set; } = string.Empty;

        public string Path { get; set; } = string.Empty;
    }
}
