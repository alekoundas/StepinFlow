using System.Text.Json.Serialization;

namespace Platform.Linux.Windowing.Enums
{
    /// <summary>What KDE's kwin-windows.js and GNOME's extension.js can be asked, by these names.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter<WindowRequestTypeEnum>))]
    internal enum WindowRequestTypeEnum
    {
        /// <summary>Every application's windows, the one in front first.</summary>
        LIST,

        /// <summary>The window at a point.</summary>
        AT,

        /// <summary>The window keys go to.</summary>
        FRONT,

        /// <summary>One window, as it is now.</summary>
        FIND,

        /// <summary>Brings it to the front, and keys to it.</summary>
        FOCUS,

        /// <summary>Takes it out of the taskbar, full screen, maximised or a tile, whichever it is in.</summary>
        RESTORE,

        /// <summary>Gives it a place and a size.</summary>
        PLACE,

        /// <summary>Asks it to close, as its X does.</summary>
        CLOSE,
    }
}
