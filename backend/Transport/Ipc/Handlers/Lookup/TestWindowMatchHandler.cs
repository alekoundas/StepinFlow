using Core.Ports;
using Core.Enums;
using Core.Helpers;
using Core.Models.Business;
using Core.Models.Dtos;
using System.Drawing;

namespace Transport.Ipc.Handlers
{
    internal class TestWindowMatchHandler
    {
        private readonly IWindowService _windowService;

        public TestWindowMatchHandler(IWindowService windowService)
        {
            _windowService = windowService;
        }

        public Task<ResultDto<WindowMatchTestResultDto>> HandleAsync(WindowMatchTestRequestDto dto, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(dto.ProcessName) && string.IsNullOrWhiteSpace(dto.TitlePattern))
                return Task.FromResult(ResultDto<WindowMatchTestResultDto>.Failure("Pick an application or type a title first, or this matches whatever window is in front."));

            WindowQuery query = new WindowQuery
            {
                ProcessName = dto.ProcessName,
                TitlePattern = dto.TitlePattern,
                TitleMatchMode = dto.TitleMatchMode,
            };

            if (dto.TitleMatchMode == TitleMatchModeEnum.REGEX && !string.IsNullOrEmpty(dto.TitlePattern))
            {
                string patternError = RegexHelper.PatternError(dto.TitlePattern);
                if (patternError.Length > 0)
                    return Task.FromResult(ResultDto<WindowMatchTestResultDto>.Failure($"That title pattern is not a valid regex: {patternError}"));
            }

            List<SystemWindow> windows = _windowService.ListWindows()
                .Where(x => WindowNameMatchHelper.Matches(x, query))
                .ToList();

            if (dto.BringsToFront && windows.Count > 0)
                _windowService.FocusWindow(windows[0].Handle);

            // Measured after it came to the front: a minimised one has no size before.
            List<WindowMatchDto> matches = new List<WindowMatchDto>();
            foreach (SystemWindow window in windows)
            {
                Rectangle bounds = _windowService.GetWindowBounds(window.Handle, dto.IgnoreWindowBorders);

                matches.Add(new WindowMatchDto
                {
                    Title = window.Title,
                    ProcessName = window.ProcessName,
                    X = bounds.X,
                    Y = bounds.Y,
                    Width = bounds.Width,
                    Height = bounds.Height,
                });
            }

            return Task.FromResult(ResultDto<WindowMatchTestResultDto>.Success(new WindowMatchTestResultDto { Matches = matches }));
        }
    }
}
