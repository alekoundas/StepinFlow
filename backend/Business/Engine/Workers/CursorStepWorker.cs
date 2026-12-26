using System.Drawing;
using Business.Engine.Memory;
using Business.AreaPoint;
using Business.Input;
using Core.Enums;
using Core.Models.Database;
using Core.Models.Business.AreaPointResolution;


namespace Business.Engine.Workers
{
    /// <summary>
    /// Move, click, drag and scroll. 
    /// Click and scroll carry no location of their own. 
    /// </summary>
    internal class CursorStepWorker : IStepWorker
    {
        private readonly IMouseService _mouseService;
        private readonly IAreaPointResolver _areaPointResolver;

        public CursorStepWorker(IMouseService mouseService, IAreaPointResolver areaPointResolver)
        {
            _mouseService = mouseService;
            _areaPointResolver = areaPointResolver;
        }

        public async Task<ExecutionStep> ExecuteAsync(FlowStep step, IEngineMemory memory, CancellationToken ct)
        {
            switch (step.FlowStepType)
            {
                case FlowStepTypeEnum.CURSOR_RELOCATE:
                    return await MoveAsync(step, memory, ct);

                case FlowStepTypeEnum.CURSOR_CLICK:
                    return await ClickAsync(step);

                case FlowStepTypeEnum.CURSOR_SCROLL:
                    return await ScrollAsync(step, ct);

                case FlowStepTypeEnum.CURSOR_DRAG:
                    return await DragAsync(step, memory, ct);

                default:
                    return ExecutionStep.Failure($"{step.FlowStepType} is not a cursor step.");
            }
        }


        // ================================================================
        // Private methods
        // ================================================================

        private async Task<ExecutionStep> MoveAsync(FlowStep step, IEngineMemory memory, CancellationToken ct)
        {
            Point? target = await ResolvePointAsync(step.FlowPointId, step.FlowStepReferenceId, memory, ct);
            if (target == null)
                return ExecutionStep.Failure("There is nowhere to move to.");

            string? whyNot = _mouseService.MoveCursor(target.Value.X, target.Value.Y);
            if (whyNot != null)
                return ExecutionStep.Failure(whyNot);

            return ExecutionStep.Success(target.Value);
        }

        private async Task<ExecutionStep> ClickAsync(FlowStep step)
        {
            Point at = _mouseService.CursorPosition();
            CursorButtonTypeEnum button = step.CursorButtonType ?? CursorButtonTypeEnum.LEFT_BUTTON;

            switch (step.CursorButtonActionType)
            {
                case CursorButtonActionTypeEnum.DOUBLE_CLICK:
                    await _mouseService.DoubleClickAsync(button);
                    break;

                // Held and released are two halves of one gesture, so each is a step of its own and
                // whatever executes between them happens with the button down.
                case CursorButtonActionTypeEnum.HOLD_CLICK:
                    await _mouseService.HoldButtonAsync(button);
                    break;

                case CursorButtonActionTypeEnum.RELEASE_CLICK:
                    await _mouseService.ReleaseButtonAsync(button);
                    break;

                default:
                    await _mouseService.ClickAsync(button);
                    break;
            }

            return ExecutionStep.Success(at);
        }

        private async Task<ExecutionStep> ScrollAsync(FlowStep step, CancellationToken ct)
        {
            Point at = _mouseService.CursorPosition();

            int notches = Math.Max(step.LoopCount, 1);
            CursorScrollDirectionTypeEnum direction = step.CursorScrollDirectionType ?? CursorScrollDirectionTypeEnum.DOWN;

            await _mouseService.ScrollAsync(direction, notches, ct);

            return ExecutionStep.Success(at);
        }

        private async Task<ExecutionStep> DragAsync(FlowStep step, IEngineMemory memory, CancellationToken ct)
        {
            Point? from = await ResolvePointAsync(step.FlowPointId, step.FlowStepReferenceId, memory, ct);
            if (from == null)
                return ExecutionStep.Failure("There is nowhere to drag from.");

            Point? to = await ResolvePointAsync(step.FlowPointEndId, step.FlowStepReferenceEndId, memory, ct);
            if (to == null)
                return ExecutionStep.Failure("There is nowhere to drag to.");

            string? whyNot = await _mouseService.DragAsync(from.Value, to.Value, step.CursorButtonType ?? CursorButtonTypeEnum.LEFT_BUTTON);
            if (whyNot != null)
                return ExecutionStep.Failure(whyNot);

            return ExecutionStep.Success(to.Value);
        }

        // A saved point, or the result of an earlier search.
        private async Task<Point?> ResolvePointAsync(int? flowPointId, int? flowStepReferenceId, IEngineMemory memory, CancellationToken ct)
        {
            if (flowPointId == null)
                return memory.GetStepLocationFrom(flowStepReferenceId);

            PointResolution resolution = await _areaPointResolver.ResolvePointAsync(flowPointId.Value, ct);
            if (!resolution.IsResolved)
                return null;

            return resolution.Point;
        }
    }
}
