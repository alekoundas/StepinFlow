using Business.Cleanup;
using Core.Models.Dtos;

namespace Transport.Ipc.Handlers
{
    /// <summary>Starts the cleanup and returns. CLEANUP_PROGRESS says how it goes.</summary>
    internal class StartCleanupHandler
    {
        private readonly ICleanupService _cleanupService;

        public StartCleanupHandler(ICleanupService cleanupService)
        {
            _cleanupService = cleanupService;
        }

        public Task<ResultDto<bool>> HandleAsync(CancellationToken ct)
        {
            if (!_cleanupService.Start())
                return Task.FromResult(ResultDto<bool>.Failure("A cleanup is going already."));

            return Task.FromResult(ResultDto<bool>.Success(true));
        }
    }
}
