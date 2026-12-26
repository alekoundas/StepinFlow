using Business.FlowScript;
using Core.Models.Dtos;

namespace Transport.Ipc.Handlers
{
    /// <summary>The flow as Export writes it, for the editor's Script tab. Nothing is written to disk.</summary>
    internal class RenderFlowScriptHandler
    {
        private readonly IFlowScriptService _flowScriptService;

        public RenderFlowScriptHandler(IFlowScriptService flowScriptService)
        {
            _flowScriptService = flowScriptService;
        }

        public async Task<ResultDto<string>> HandleAsync(int flowId, CancellationToken ct)
        {
            string script = await _flowScriptService.RenderAsync(flowId, ct);
            return ResultDto<string>.Success(script);
        }
    }
}
