using Business.Flows.DataService;
using Core.Helpers;
using Core.Models.Dtos;

namespace Transport.Ipc.Handlers
{
    /// <summary>
    /// A new flow with a copy of everything the flow has, under the name the form gave it.
    /// </summary>
    internal class CloneFlowHandler
    {
        private readonly DataService _dataService;

        public CloneFlowHandler(DataService dataService)
        {
            _dataService = dataService;
        }

        public Task<ResultDto<int>> HandleAsync(CloneFlowDto dto, CancellationToken ct)
        {
            string? invalidName = FileNameHelper.Validate(dto.Name);
            if (invalidName != null)
                return Task.FromResult(ResultDto<int>.Failure(invalidName));

            return _dataService.Flow.CloneAsync(dto, ct);
        }
    }
}
