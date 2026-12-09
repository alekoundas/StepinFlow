using Core.Enums;

namespace Core.Ports
{
    // Dependency Inversion Principle(DIP)
    public interface ISystemActionService
    {
        void Run(SystemActionTypeEnum action);

        /// <summary>Schedules the PC to shut down after the delay. Never throws: null when it is scheduled, else why not.</summary>
        string? ScheduleShutdown(TimeSpan delay);

        /// <summary>Calls off a scheduled shutdown. Never throws: null when one was called off, else why not.</summary>
        string? CancelShutdown();
    }
}
