using Business.AreaPoint;
using Business.Input;
using Core.Enums;
using Core.Models.Business.AreaPointResolution;
using Core.Models.Dtos;

namespace Transport.Ipc.Handlers
{
    /// <summary>
    /// Moves or drags the real cursor between the step's saved locations, worked out the way an
    /// execution does, so the test shows what the flow will do. A step result exists only while the
    /// flow executes, so a step that reads one is not tested.
    /// </summary>
    internal class TestCursorStepHandler
    {
        private readonly IAreaPointResolver _areaPointResolver;
        private readonly IMouseService _mouseService;

        public TestCursorStepHandler(IAreaPointResolver areaPointResolver, IMouseService mouseService)
        {
            _areaPointResolver = areaPointResolver;
            _mouseService = mouseService;
        }

        public async Task<ResultDto<bool>> HandleAsync(FlowStepDto dto, CancellationToken ct)
        {
            bool isDrag = dto.FlowStepType == FlowStepTypeEnum.CURSOR_DRAG;
            if (dto.FlowStepType != FlowStepTypeEnum.CURSOR_RELOCATE && !isDrag)
                return ResultDto<bool>.Failure("Only a Move or a Drag can be tested.");

            if (dto.FlowPointId == null || (isDrag && dto.FlowPointEndId == null))
                return ResultDto<bool>.Failure("A step result exists only while the flow executes, so only saved locations can be tested.");

            if (isDrag)
                return await DragAsync(dto, ct);

            return await MoveAsync(dto, ct);
        }


        // ================================================================
        // Private methods
        // ================================================================

        private async Task<ResultDto<bool>> MoveAsync(FlowStepDto dto, CancellationToken ct)
        {
            PointResolution target = await _areaPointResolver.ResolvePointAsync(dto.FlowPointId!.Value, ct);
            if (!target.IsResolved)
                return ResultDto<bool>.Failure(target.Error!);

            string? whyNot = _mouseService.MoveCursor(target.Point.X, target.Point.Y);
            if (whyNot != null)
                return ResultDto<bool>.Failure(whyNot);

            return ResultDto<bool>.Success(true);
        }

        private async Task<ResultDto<bool>> DragAsync(FlowStepDto dto, CancellationToken ct)
        {
            PointResolution from = await _areaPointResolver.ResolvePointAsync(dto.FlowPointId!.Value, ct);
            if (!from.IsResolved)
                return ResultDto<bool>.Failure(from.Error!);

            PointResolution to = await _areaPointResolver.ResolvePointAsync(dto.FlowPointEndId!.Value, ct);
            if (!to.IsResolved)
                return ResultDto<bool>.Failure(to.Error!);

            string? whyNot = await _mouseService.DragAsync(from.Point, to.Point, dto.CursorButtonType ?? CursorButtonTypeEnum.LEFT_BUTTON);
            if (whyNot != null)
                return ResultDto<bool>.Failure(whyNot);

            return ResultDto<bool>.Success(true);
        }
    }
}
