using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;

namespace Business.Flows.FlowValidationService.Rules
{
    /// <summary>
    /// What will not survive another screen. Warnings where the flow still executes here, so somebody
    /// knows it will not execute the same way anywhere else; an error where the monitor an area is on
    /// is not connected.
    /// </summary>
    internal static class FlowPortabilityValidator
    {
        // Validate what will not survive another screen
        // 1. Check the step's area is not placed in screen coordinates
        // 2. Check the step's points are not screen coordinates
        // 3. Check the monitor the step's area or points are on is connected
        public static void Validate(
            IReadOnlyList<FlowStep> authoredSteps,
            IReadOnlyList<FlowArea> areas,
            IReadOnlyList<FlowPoint> points,
            IReadOnlySet<string> connectedMonitors,
            FlowValidationResultDto result)
        {
            Dictionary<int, FlowArea> areasById = areas.ToDictionary(x => x.Id);
            Dictionary<int, FlowPoint> pointsById = points.ToDictionary(x => x.Id);

            foreach (FlowStep step in authoredSteps)
            {
                // Check 1 Area in screen coordinates
                if (step.FlowAreaId != null && areasById.TryGetValue(step.FlowAreaId.Value, out FlowArea? area) && IsOnScreen(area, areasById))
                {
                    result.Issues.Add(new FlowValidationIssueDto
                    {
                        FlowStepId = step.Id,
                        FlowStepName = step.Name,
                        Severity = ValidationSeverityEnum.WARNING,
                        Code = FlowValidationCodeEnum.SCREEN_COORDINATES,
                        Message = $"\"{area.Name}\" is placed in screen coordinates, so this step only works on a screen laid out like this one. Put it inside a window or a monitor.",
                    });
                }

                // Check 2 Points in screen coordinates
                ValidatePoint(result, step, step.FlowPointId, pointsById, areasById);
                ValidatePoint(result, step, step.FlowPointEndId, pointsById, areasById);

                // Check 3 Monitor
                ValidateMonitor(result, step, pointsById, areasById, connectedMonitors);
            }
        }


        // ================================================================
        // Private methods
        // ================================================================

        // Validate point
        // 1. Check it is not a screen coordinate: measured from nothing, or from a region in screen coordinates
        private static void ValidatePoint(
            FlowValidationResultDto result,
            FlowStep step,
            int? pointId,
            Dictionary<int, FlowPoint> pointsById,
            Dictionary<int, FlowArea> areasById)
        {
            if (pointId == null || !pointsById.TryGetValue(pointId.Value, out FlowPoint? point))
                return;

            // Check 1 Screen coordinate
            bool isOnScreen = point.FlowAreaId == null;
            if (!isOnScreen && areasById.TryGetValue(point.FlowAreaId!.Value, out FlowArea? area))
                isOnScreen = IsOnScreen(area, areasById);

            if (!isOnScreen)
                return;

            result.Issues.Add(new FlowValidationIssueDto
            {
                FlowStepId = step.Id,
                FlowStepName = step.Name,
                Severity = ValidationSeverityEnum.WARNING,
                Code = FlowValidationCodeEnum.SCREEN_COORDINATES,
                Message = $"\"{point.Name}\" is a screen coordinate, so this step only works on a screen laid out like this one. Measure it from a window or a monitor.",
            });
        }

        // Validate monitor
        // 1. Check the monitor that the step's area, or a point it uses is connected
        private static void ValidateMonitor(
            FlowValidationResultDto result,
            FlowStep step,
            Dictionary<int, FlowPoint> pointsById,
            Dictionary<int, FlowArea> areasById,
            IReadOnlySet<string> connectedMonitors)
        {
            // None is known before Linux's desktop control is given, so none can be told missing.
            if (connectedMonitors.Count == 0)
                return;

            // Check 1 Monitor
            List<int?> usedAreaIds = [step.FlowAreaId, AreaIdOf(step.FlowPointId, pointsById), AreaIdOf(step.FlowPointEndId, pointsById)];
            List<FlowArea> missing = new List<FlowArea>();

            foreach (int? areaId in usedAreaIds)
            {
                FlowArea? monitor = MonitorOf(areaId, areasById);

                // Primary, the empty name, is on every PC.
                if (monitor == null || monitor.MonitorDeviceName.Length == 0 || connectedMonitors.Contains(monitor.MonitorDeviceName))
                    continue;

                if (!missing.Contains(monitor))
                    missing.Add(monitor);
            }

            foreach (FlowArea monitor in missing)
                result.Issues.Add(new FlowValidationIssueDto
                {
                    FlowStepId = step.Id,
                    FlowStepName = step.Name,
                    Severity = ValidationSeverityEnum.ERROR,
                    Code = FlowValidationCodeEnum.MONITOR_NOT_CONNECTED,
                    Message = $"\"{monitor.Name}\" is on monitor \"{monitor.MonitorDeviceName}\", which is not connected. Pick a connected monitor for it, or Primary.",
                });
        }

        private static int? AreaIdOf(int? pointId, Dictionary<int, FlowPoint> pointsById)
        {
            if (pointId == null || !pointsById.TryGetValue(pointId.Value, out FlowPoint? point))
                return null;

            return point.FlowAreaId;
        }

        // The monitor area that an area is, or that a region sits inside. Only a region is placed in
        // its parent.
        private static FlowArea? MonitorOf(int? areaId, Dictionary<int, FlowArea> areasById)
        {
            if (areaId == null || !areasById.TryGetValue(areaId.Value, out FlowArea? current))
                return null;

            // Bounded by the area count, so a parent chain that circles back cannot spin forever.
            int guard = areasById.Count + 1;

            while (guard-- > 0)
            {
                if (current.Type == FlowAreaTypeEnum.MONITOR)
                    return current;

                if (current.Type != FlowAreaTypeEnum.CUSTOM || current.ParentFlowAreaId == null)
                    return null;

                if (!areasById.TryGetValue(current.ParentFlowAreaId.Value, out FlowArea? parent))
                    return null;

                current = parent;
            }

            return null;
        }

        // A region with no parent is wherever it was drawn on this screen, and so is anything inside it.
        private static bool IsOnScreen(FlowArea area, Dictionary<int, FlowArea> areasById)
        {
            FlowArea current = area;

            // Bounded by the area count, so a parent chain that circles back cannot spin forever.
            int guard = areasById.Count + 1;

            while (guard-- > 0)
            {
                if (current.Type != FlowAreaTypeEnum.CUSTOM)
                    return false;

                if (current.ParentFlowAreaId == null)
                    return true;

                if (!areasById.TryGetValue(current.ParentFlowAreaId.Value, out FlowArea? parent))
                    return false;

                current = parent;
            }

            return false;
        }
    }
}
