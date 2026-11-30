using Business.FlowScript;
using Core.Helpers;
using Core.Models.Dtos;
using Core.Models.Dtos.FlowScript;

namespace Transport.Ipc.Handlers
{
    /// <summary>Where an export goes unless told otherwise, and the scripts already there.</summary>
    public class GetFlowScriptExportFolderHandler
    {
        private readonly IFlowScriptService _flowScriptService;

        public GetFlowScriptExportFolderHandler(IFlowScriptService flowScriptService)
        {
            _flowScriptService = flowScriptService;
        }

        public Task<ResultDto<FlowScriptExportFolderDto>> HandleAsync(CancellationToken ct)
        {
            string folderPath = PathHelper.GetExportDataPath();

            FlowScriptExportFolderDto folder = new FlowScriptExportFolderDto
            {
                FolderPath = folderPath,
                Scripts = _flowScriptService.ListScripts(folderPath),
            };

            return Task.FromResult(ResultDto<FlowScriptExportFolderDto>.Success(folder));
        }
    }
}
