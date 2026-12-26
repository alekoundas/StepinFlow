using Business.Ai.AiModels;
using Core.Models.Dtos;


namespace Transport.Ipc.Handlers.Ai
{
    /// <summary>
    /// Starts a download and comes straight back. It runs for minutes, so how it is going arrives
    /// on the broadcast pipe rather than on this call.
    /// </summary>
    internal class DownloadAiModelHandler
    {
        private readonly IAiModelService _modelService;

        public DownloadAiModelHandler(IAiModelService modelService)
        {
            _modelService = modelService;
        }

        public async Task<ResultDto<bool>> HandleAsync(string model, CancellationToken ct)
        {
            bool isStarted = await _modelService.StartModelDownloadAsync(model, ct);

            if (!isStarted)
                return ResultDto<bool>.Failure("A model is already downloading. Wait for it to finish, then download the next.");

            return ResultDto<bool>.Success(true);
        }
    }
}
