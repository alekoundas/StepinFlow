using Core.Models.Dtos;

namespace Business.Cleanup
{
    /// <summary>
    /// Takes what the deletes left - a deleted execution's steps, screenshots and row, a deleted
    /// flow's rows - then hands the freed space back to the disk. Started from Home whenever the
    /// person chooses.
    /// </summary>
    public interface ICleanupService
    {
        Task<CleanupStatusDto> GetStatusAsync(CancellationToken ct);

        /// <summary>Starts it in the background. False when one is going already.</summary>
        bool Start();
    }
}
