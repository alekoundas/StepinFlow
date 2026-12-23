using SharpHook.Data;
using SharpHook.Providers;

namespace Platform.Windows.Tests.Input
{
    /// <summary>Takes the presses SharpHook would hand to Windows, so nothing is pressed for real.</summary>
    public sealed class FakeSimulationProvider : IEventSimulationProvider
    {
        public List<UioHookEvent> Posted { get; } = new List<UioHookEvent>();
        public List<string> Texts { get; } = new List<string>();

        public ulong PostTextDelayLinux { get; set; }

        public UioHookResult PostEvent(ref UioHookEvent @event)
        {
            Posted.Add(@event);
            return UioHookResult.Success;
        }

        public UioHookResult PostEvents(UioHookEvent[] events, uint size)
        {
            Posted.AddRange(events.Take((int)size));
            return UioHookResult.Success;
        }

        public UioHookResult PostText(string text)
        {
            Texts.Add(text);
            return UioHookResult.Success;
        }

        public UioHookResult InitializeVirtualDevices(string applicationName)
        {
            return UioHookResult.Success;
        }

        public UioHookResult DestroyVirtualDevices()
        {
            return UioHookResult.Success;
        }
    }
}
