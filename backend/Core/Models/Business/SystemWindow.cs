namespace Core.Models.Business
{
    /// <summary>One of the open windows, with what tells it from the others.</summary>
    public sealed class SystemWindow
    {
        public WindowHandle Handle { get; init; }
        public string Title { get; init; } = string.Empty;
        public int ProcessId { get; init; }

        /// <summary>Empty when its process cannot be told.</summary>
        public string ProcessName { get; init; } = string.Empty;

        /// <summary>What its program calls itself on Linux. Empty on Windows.</summary>
        public string WindowClass { get; init; } = string.Empty;
    }
}
