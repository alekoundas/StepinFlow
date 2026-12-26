using Business.FlowScript;
using Core.Models.Dtos;
using Core.Models.Dtos.FlowScript;

namespace Transport.Ipc.Handlers
{
    internal class ImportFlowScriptHandler
    {
        private readonly IFlowScriptService _flowScriptService;

        public ImportFlowScriptHandler(IFlowScriptService flowScriptService)
        {
            _flowScriptService = flowScriptService;
        }

        public async Task<ResultDto<FlowScriptImportResultDto>> HandleAsync(FlowScriptImportRequestDto dto, CancellationToken ct)
        {
            try
            {
                FlowScriptImportResultDto result = await _flowScriptService.ImportAsync(dto.ScriptPath, ct);

                // A file that will not parse is not a failure of the call: the errors carry lines
                // and the editor puts them next to the text, so the result comes back as success.
                return ResultDto<FlowScriptImportResultDto>.Success(result);
            }
            catch (Exception ex)
            {
                return ResultDto<FlowScriptImportResultDto>.Failure(ex.Message);
            }
        }
    }
}
