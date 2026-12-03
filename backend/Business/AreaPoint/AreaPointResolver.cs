using Core.Ports;
using Core.Enums;
using Core.Models.Business;
using Core.Models.Database;
using DataAccess;
using Microsoft.EntityFrameworkCore;
using System.Drawing;
using Core.Models.Business.AreaPointResolution;

namespace Business.AreaPoint
{
    public sealed class AreaPointResolver : IAreaPointResolver
    {
        private readonly IDbContextFactory<AppDbContext> _dbContextFactory;
        private readonly IWindowService _windowService;
        private readonly IScreenService _screenService;
        private readonly BrowserTabFinder _browserTabFinder;

        public AreaPointResolver(IDbContextFactory<AppDbContext> dbContextFactory, IWindowService windowService, IScreenService screenService, BrowserTabFinder browserTabFinder)
        {
            _dbContextFactory = dbContextFactory;
            _windowService = windowService;
            _screenService = screenService;
            _browserTabFinder = browserTabFinder;
        }


        // ================================================================
        // Public methods
        // ================================================================

        public async Task<AreaResolution> ResolveAreaAsync(int flowAreaId, CancellationToken ct = default)
        {
            await using AppDbContext dbContext = await _dbContextFactory.CreateDbContextAsync(ct);

            FlowArea? area = await dbContext.FlowAreas
                .AsNoTracking()
                .Include(x => x.ParentFlowArea)
                .FirstOrDefaultAsync(x => x.Id == flowAreaId, ct);

            if (area == null)
                return AreaResolution.Fail("The area no longer exists.", AreaUnresolvedEnum.NOT_SET_UP);

            return ResolveArea(area);
        }

        public async Task<PointResolution> ResolvePointAsync(int flowPointId, CancellationToken ct = default)
        {
            await using AppDbContext dbContext = await _dbContextFactory.CreateDbContextAsync(ct);

            FlowPoint? point = await dbContext.FlowPoints
                .AsNoTracking()
                .Include(x => x.FlowArea)
                .ThenInclude(x => x!.ParentFlowArea)
                .FirstOrDefaultAsync(x => x.Id == flowPointId, ct);

            if (point == null)
                return PointResolution.Fail("The point no longer exists.");

            return ResolvePoint(point);
        }

        public async Task<PointResolution> ResolvePointAsync(FlowPoint point, CancellationToken ct = default)
        {
            if (point.FlowAreaId == null)
                return ResolvePoint(point);

            await using AppDbContext dbContext = await _dbContextFactory.CreateDbContextAsync(ct);

            FlowArea? area = await dbContext.FlowAreas
                .AsNoTracking()
                .Include(x => x.ParentFlowArea)
                .FirstOrDefaultAsync(x => x.Id == point.FlowAreaId, ct);

            if (area == null)
                return PointResolution.Fail("The area it is measured from is not saved yet.");

            point.FlowArea = area;
            return ResolvePoint(point);
        }

        public AreaResolution ResolveArea(FlowArea area)
        {
            AreaResolution placed;
            switch (area.Type)
            {
                case FlowAreaTypeEnum.MONITOR:
                    placed = ResolveMonitor(area);
                    break;

                case FlowAreaTypeEnum.APPLICATION:
                    placed = ResolveApplication(area);
                    break;

                case FlowAreaTypeEnum.BROWSER_TAB:
                    placed = ResolveBrowserTab(area);
                    break;

                case FlowAreaTypeEnum.CUSTOM:
                default:
                    placed = ResolveCustom(area);
                    break;
            }

            if (!placed.IsResolved)
                return placed;

            return WithScaling(area, placed);
        }

        public AreaResolution ResolveTabPage(FlowArea area, WindowHandle window)
        {
            // A closed or minimised window has no inside, and its page would be read off screen.
            if (_windowService.GetWindowBounds(window, true).IsEmpty)
                return AreaResolution.Fail($"\"{area.Name}\"'s window is closed or minimised.", AreaUnresolvedEnum.NOT_ON_SCREEN);

            Rectangle page = _browserTabFinder.PageBounds(window);
            if (page.Width <= 0 || page.Height <= 0)
                return AreaResolution.Fail($"\"{area.Name}\"'s page cannot be measured.", AreaUnresolvedEnum.NO_SIZE);

            return WithScaling(area, AreaResolution.Ok(page, window));
        }

        public PointResolution ResolvePoint(FlowPoint point)
        {
            if (point.FlowArea == null)
                return PointResolution.Ok(new Point(point.LocationX, point.LocationY));

            AreaResolution area = ResolveArea(point.FlowArea);
            if (!area.IsResolved)
                return PointResolution.Fail(area.Error!);

            Rectangle bounds = area.Bounds;

            // Pixels were captured at the point's DPI. Inside a DPI area its contents are that much
            // bigger or smaller on another monitor, so the offset is too. Inside an AREA area RATIO
            // is the portable form, and pixels are left as they are.
            float scale = DpiScale(area, point.AuthoredDpi);

            // Both modes measure from the area's top left. Two ways to say the same thing would
            // just be a trap.
            Point resolved;
            if (point.OffsetMode == AreaSizingModeEnum.RATIO)
            {
                resolved = new Point(
                    bounds.X + (int)MathF.Floor(point.RatioX * bounds.Width),
                    bounds.Y + (int)MathF.Floor(point.RatioY * bounds.Height));
            }
            else
            {
                resolved = new Point(
                    bounds.X + Scaled(point.LocationX, scale),
                    bounds.Y + Scaled(point.LocationY, scale));
            }

            return PointResolution.Ok(Clamp(resolved, bounds));
        }



        // ================================================================
        // Private methods
        // ================================================================

        private AreaResolution ResolveMonitor(FlowArea area)
        {
            IReadOnlyList<MonitorInfo> monitors = _screenService.GetAllMonitors();

            // Empty is the primary monitor: the one choice that means the same thing on another PC.
            if (area.MonitorDeviceName.Length == 0)
            {
                MonitorInfo? primary = monitors.FirstOrDefault(x => x.IsPrimary);
                if (primary == null)
                    return AreaResolution.Fail("No primary monitor was found.", AreaUnresolvedEnum.NOT_ON_SCREEN);

                return AreaResolution.Ok(primary.Bounds);
            }

            MonitorInfo? monitor = monitors.FirstOrDefault(x => string.Equals(x.DeviceId, area.MonitorDeviceName, StringComparison.OrdinalIgnoreCase));
            if (monitor == null)
                return AreaResolution.Fail($"Monitor \"{area.MonitorDeviceName}\" is not connected.", AreaUnresolvedEnum.NOT_ON_SCREEN);

            return AreaResolution.Ok(monitor.Bounds);
        }

        private AreaResolution ResolveApplication(FlowArea area)
        {
            WindowQuery query = new WindowQuery
            {
                ProcessName = area.ProcessName,
                TitlePattern = area.TitlePattern,
                TitleMatchMode = area.TitleMatchMode,
                IgnoreWindowBorders = area.IgnoreWindowBorders,
            };

            WindowHandle hwnd = _windowService.FindWindow(query);
            if (!hwnd.IsValid)
                return AreaResolution.Fail($"No window matches \"{area.Name}\".", AreaUnresolvedEnum.NOT_ON_SCREEN);

            Rectangle bounds = _windowService.GetWindowBounds(hwnd, area.IgnoreWindowBorders);
            if (bounds.Width <= 0 || bounds.Height <= 0)
                return AreaResolution.Fail($"\"{area.Name}\" was found but has no visible area.", AreaUnresolvedEnum.NO_SIZE);

            return AreaResolution.Ok(bounds, hwnd);
        }

        // The page of the tab, while it is in front. A search never switches tabs behind the user's
        // back, so one behind is not on screen.
        private AreaResolution ResolveBrowserTab(FlowArea area)
        {
            WindowHandle window = _browserTabFinder.FindInFront(area);
            if (!window.IsValid)
                return AreaResolution.Fail($"No {area.ProcessName} window has \"{area.TabAddress}\" in front, so \"{area.Name}\" is not on screen.", AreaUnresolvedEnum.NOT_ON_SCREEN);

            Rectangle page = _browserTabFinder.PageBounds(window);
            if (page.Width <= 0 || page.Height <= 0)
                return AreaResolution.Fail($"\"{area.Name}\" is in front, but its page cannot be measured.", AreaUnresolvedEnum.NO_SIZE);

            return AreaResolution.Ok(page, window);
        }

        private AreaResolution ResolveCustom(FlowArea area)
        {
            if (area.ParentFlowAreaId == null || area.ParentFlowArea == null)
            {
                Rectangle absolute = new Rectangle(area.LocationX, area.LocationY, area.Width, area.Height);

                if (absolute.Width <= 0 || absolute.Height <= 0)
                    return AreaResolution.Fail($"\"{area.Name}\" has no size.", AreaUnresolvedEnum.NOT_SET_UP);

                return AreaResolution.Ok(absolute);
            }

            AreaResolution parent = ResolveArea(area.ParentFlowArea);
            if (!parent.IsResolved)
                return AreaResolution.Fail(parent.Error!, parent.Unresolved!.Value);

            Rectangle parentBounds = parent.Bounds;

            // The child sits in its parent, so the parent's physics moves it: pixels written at the
            // child's authored DPI grow with a DPI parent's monitor. Its own setting only governs
            // what is inside it - a game canvas in a browser tab moves with the tab's DPI and
            // scales its templates with its own size.
            float scale = DpiScale(parent, area.AuthoredDpi);

            Rectangle bounds;
            if (area.SizingMode == AreaSizingModeEnum.RATIO)
            {
                bounds = new Rectangle(
                    parentBounds.X + (int)MathF.Floor(area.RatioX * parentBounds.Width),
                    parentBounds.Y + (int)MathF.Floor(area.RatioY * parentBounds.Height),
                    (int)MathF.Floor(area.RatioWidth * parentBounds.Width),
                    (int)MathF.Floor(area.RatioHeight * parentBounds.Height));
            }
            else
            {
                bounds = new Rectangle(
                    parentBounds.X + Scaled(area.LocationX, scale),
                    parentBounds.Y + Scaled(area.LocationY, scale),
                    Scaled(area.Width, scale),
                    Scaled(area.Height, scale));
            }

            bounds = Rectangle.Intersect(bounds, parentBounds);

            if (bounds.Width <= 0 || bounds.Height <= 0)
                return AreaResolution.Fail($"\"{area.Name}\" falls outside the area it sits in.", AreaUnresolvedEnum.NO_SIZE);

            // It follows its parent unless it has its own setting, so it carries the parent's.
            return AreaResolution.Ok(bounds, default, parent.ScalesWith, parent.Dpi, parent.ScalingAreaSize, parent.AspectRatioWidth, parent.AspectRatioHeight);
        }


        // Its own setting makes it a game's area, which sizes what is inside it, regions included.
        // Without one it keeps what it came with: its parent's for a CUSTOM area, DPI for the rest.
        private AreaResolution WithScaling(FlowArea area, AreaResolution placed)
        {
            ScalesWithEnum scalesWith = placed.ScalesWith;
            Size scalingAreaSize = placed.ScalingAreaSize;
            int aspectRatioWidth = placed.AspectRatioWidth;
            int aspectRatioHeight = placed.AspectRatioHeight;

            if (area.ScalesWith != null)
            {
                scalesWith = area.ScalesWith.Value;
                scalingAreaSize = placed.Bounds.Size;
                aspectRatioWidth = area.AspectRatioWidth;
                aspectRatioHeight = area.AspectRatioHeight;
            }

            // A DPI area's contents keep their size whatever its parent's does, so it measures on itself.
            if (scalesWith == ScalesWithEnum.DPI)
                scalingAreaSize = placed.Bounds.Size;

            return AreaResolution.Ok(placed.Bounds, placed.Window, scalesWith, DpiAt(placed.Bounds), scalingAreaSize, aspectRatioWidth, aspectRatioHeight);
        }

        // The monitor holding the largest part of the area decides its DPI - the rule Windows uses
        // to give a window its DPI. An area on no monitor at all takes the primary's.
        private int DpiAt(Rectangle bounds)
        {
            IReadOnlyList<MonitorInfo> monitors = _screenService.GetAllMonitors();

            MonitorInfo? best = null;
            long bestOverlap = 0;
            foreach (MonitorInfo monitor in monitors)
            {
                Rectangle overlap = Rectangle.Intersect(bounds, monitor.Bounds);
                long size = (long)overlap.Width * overlap.Height;

                if (size > bestOverlap)
                {
                    bestOverlap = size;
                    best = monitor;
                }
            }

            if (best == null)
                best = monitors.FirstOrDefault(x => x.IsPrimary);

            if (best == null)
                return 96;

            return best.Dpi;
        }

        // How much bigger pixels written at authoredDpi are inside this area now. Only a DPI area's
        // contents follow the monitor, and nothing recorded leaves them as they are.
        private static float DpiScale(AreaResolution area, int authoredDpi)
        {
            if (area.ScalesWith != ScalesWithEnum.DPI || authoredDpi <= 0 || area.Dpi <= 0)
                return 1f;

            return (float)area.Dpi / authoredDpi;
        }

        private static int Scaled(int pixels, float scale)
        {
            return (int)MathF.Round(pixels * scale);
        }

        private static Point Clamp(Point point, Rectangle bounds)
        {
            return new Point(
                Math.Clamp(point.X, bounds.Left, Math.Max(bounds.Left, bounds.Right - 1)),
                Math.Clamp(point.Y, bounds.Top, Math.Max(bounds.Top, bounds.Bottom - 1)));
        }
    }
}
