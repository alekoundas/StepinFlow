using Core.Enums;
using Core.Ports;

namespace Business.Tests.Fakes
{
    public sealed class FakeSystemActionService : ISystemActionService
    {
        public List<SystemActionTypeEnum> Ran { get; } = new List<SystemActionTypeEnum>();

        // Each shutdown scheduled, each called off, and why the next one fails when it should.
        public List<TimeSpan> ShutdownsScheduled { get; } = new List<TimeSpan>();
        public int ShutdownsCancelled { get; private set; }
        public string? ShutdownError { get; set; }

        public void Run(SystemActionTypeEnum action)
        {
            Ran.Add(action);
        }

        public string? ScheduleShutdown(TimeSpan delay)
        {
            if (ShutdownError != null)
                return ShutdownError;

            ShutdownsScheduled.Add(delay);
            return null;
        }

        public string? CancelShutdown()
        {
            if (ShutdownError != null)
                return ShutdownError;

            ShutdownsCancelled++;
            return null;
        }
    }
}
