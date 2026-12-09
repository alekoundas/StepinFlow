using Core.Enums;
using Core.Ports;

namespace Platform.Linux.SystemActions
{
    /// <summary>
    /// Stands in until phase 16.1 asks logind over D-Bus: refuses every action.
    /// </summary>
    public sealed class SystemActionService : ISystemActionService
    {
        private const string NOT_ON_LINUX_YET = "Locking, sleeping and shutting down are not available on Linux yet.";

        public void Run(SystemActionTypeEnum action)
        {
            throw new PlatformNotSupportedException(NOT_ON_LINUX_YET);
        }

        public string? ScheduleShutdown(TimeSpan delay)
        {
            throw new PlatformNotSupportedException(NOT_ON_LINUX_YET);
        }

        public string? CancelShutdown()
        {
            throw new PlatformNotSupportedException(NOT_ON_LINUX_YET);
        }
    }
}
