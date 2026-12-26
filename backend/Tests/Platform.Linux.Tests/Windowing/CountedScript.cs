using Platform.Linux.Models;
using Platform.Linux.Windowing;
using Platform.Linux.Windowing.Enums;
using Platform.Linux.Windowing.Models;

namespace Platform.Linux.Tests.Windowing
{
    /// <summary>A desktop's real script, and how often it was asked for each thing.</summary>
    internal sealed class CountedScript : IWindowScript, IDisposable
    {
        private readonly IWindowScript _script;
        private readonly List<WindowRequestTypeEnum> _asked = new List<WindowRequestTypeEnum>();

        public CountedScript(IWindowScript script)
        {
            _script = script;
        }

        public int TimesAsked(WindowRequestTypeEnum type)
        {
            return _asked.Count(x => x == type);
        }

        public List<DesktopWindow> Ask(WindowRequest request)
        {
            _asked.Add(request.Type);
            return _script.Ask(request);
        }

        public void Dispose()
        {
            ((IDisposable)_script).Dispose();
        }
    }
}
