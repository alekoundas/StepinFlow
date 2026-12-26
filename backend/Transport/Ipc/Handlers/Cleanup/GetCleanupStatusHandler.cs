using Business.Cleanup;
using Core.Models.Dtos;

namespace Transport.Ipc.Handlers
{
    /// <summary>What the deletes left, for the card on Home.</summary>
    internal class GetCleanupStatusHandler
    {
        private readonly ICleanupService _cleanupService;

        public GetCleanupStatusHandler(ICleanupService cleanupService)
        {
            _cleanupService = cleanupService;
        }

        public async Task<ResultDto<CleanupStatusDto>> HandleAsync(CancellationToken ct)
        {
            CleanupStatusDto status = await _cleanupService.GetStatusAsync(ct);
            return ResultDto<CleanupStatusDto>.Success(status);
        }
    }
}
