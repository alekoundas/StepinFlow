using Business.FlowScript;
using Core.Models.Dtos;
using Core.Models.Dtos.FlowScript;
using Core.Paths;

namespace Transport.Ipc.Handlers
{
    /// <summary>Where an export goes unless told otherwise, and the scripts already there.</summary>
    internal class GetFlowScriptExportFolderHandler
    {
        private readonly IFlowScriptService _flowScriptService;
        private readonly IPathService _pathService;

        public GetFlowScriptExportFolderHandler(IFlowScriptService flowScriptService, IPathService pathService)
        {
            _flowScriptService = flowScriptService;
            _pathService = pathService;
        }

        public Task<ResultDto<FlowScriptExportFolderDto>> HandleAsync(CancellationToken ct)
        {
            string folderPath = _pathService.GetExportDataPath();

            FlowScriptExportFolderDto folder = new FlowScriptExportFolderDto
            {
                FolderPath = folderPath,
                Scripts = _flowScriptService.ListScripts(folderPath),
            };

            return Task.FromResult(ResultDto<FlowScriptExportFolderDto>.Success(folder));
        }
    }
}
