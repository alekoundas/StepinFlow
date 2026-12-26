using Business.Input;
using Core.Models.Dtos;

namespace Transport.Ipc.Handlers
{
    internal class SystemMoveCursorHandler
    {
        private readonly IMouseService _mouseService;

        public SystemMoveCursorHandler(IMouseService mouseService)
        {
            _mouseService = mouseService;
        }

        public async Task<ResultDto<bool>> HandleAsync(ScreenPointDto dto, CancellationToken ct)
        {
            string? whyNot = _mouseService.MoveCursor(dto.X, dto.Y);
            if (whyNot != null)
                return ResultDto<bool>.Failure(whyNot);

            return ResultDto<bool>.Success(true);
        }
    }
}
