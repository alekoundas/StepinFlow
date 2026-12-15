namespace Core.Ports
{
    /// <summary>
    /// Locks, sleeps and shuts down the PC. Each one answers null when it is done, else why not, for
    /// the step to show; only cancelling throws.
    /// </summary>
    public interface ISystemActionService
    {
        Task<string?> LockAsync(CancellationToken ct);

        /// <summary>Answers once the PC is awake again, so the next step does not execute on its way to sleep.</summary>
        Task<string?> SleepAsync(CancellationToken ct);

        /// <summary>Shuts the PC down after the delay, without waiting for it. Refused while a shutdown is scheduled already.</summary>
        Task<string?> ScheduleShutdownAsync(TimeSpan delay, CancellationToken ct);

        /// <summary>Calls off the scheduled shutdown. Done too when none is scheduled.</summary>
        Task<string?> CancelShutdownAsync(CancellationToken ct);
    }
}
