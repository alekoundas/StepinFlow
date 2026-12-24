using Tmds.DBus.Protocol;

namespace Platform.Linux.Tests.DBus
{
    /// <summary>One path's calls, and those of the paths below it where it says so, handed to a fake.</summary>
    public sealed class PathHandler : IPathMethodHandler
    {
        private readonly Action<MethodContext> _handle;

        public PathHandler(string path, bool handlesChildPaths, Action<MethodContext> handle)
        {
            Path = path;
            HandlesChildPaths = handlesChildPaths;
            _handle = handle;
        }

        public string Path { get; }

        public bool HandlesChildPaths { get; }

        public ValueTask HandleMethodAsync(MethodContext context)
        {
            _handle(context);
            return ValueTask.CompletedTask;
        }
    }
}
