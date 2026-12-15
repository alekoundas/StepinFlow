using Core.Ports;
using System.Globalization;

namespace Business.Tests.Fakes
{
    /// <summary>Does nothing to the PC: keeps what it was asked, and refuses the next one when told to.</summary>
    public sealed class FakeSystemActionService : ISystemActionService
    {
        public List<string> Asked { get; } = new List<string>();
        public string? WhyNot { get; set; }

        public Task<string?> LockAsync(CancellationToken ct)
        {
            Asked.Add("lock");
            return Task.FromResult(WhyNot);
        }

        public Task<string?> SleepAsync(CancellationToken ct)
        {
            Asked.Add("sleep");
            return Task.FromResult(WhyNot);
        }

        public Task<string?> ScheduleShutdownAsync(TimeSpan delay, CancellationToken ct)
        {
            string seconds = delay.TotalSeconds.ToString(CultureInfo.InvariantCulture);
            Asked.Add($"shut down in {seconds}s");
            return Task.FromResult(WhyNot);
        }

        public Task<string?> CancelShutdownAsync(CancellationToken ct)
        {
            Asked.Add("cancel the shutdown");
            return Task.FromResult(WhyNot);
        }
    }
}
