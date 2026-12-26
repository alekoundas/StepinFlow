namespace Platform.Linux.Enums
{
    /// <summary>What a program's windows are made with, where that changes how it describes them.</summary>
    internal enum ToolkitEnum
    {
        /// <summary>GTK 3 and Qt, and any other.</summary>
        OTHER,

        /// <summary>Chrome, Edge and the like, and Electron's programs.</summary>
        CHROMIUM,

        /// <summary>Firefox.</summary>
        GECKO,

        /// <summary>GTK from its version 4 on.</summary>
        GTK_4,
    }
}
