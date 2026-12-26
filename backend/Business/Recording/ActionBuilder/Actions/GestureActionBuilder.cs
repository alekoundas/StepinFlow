using Business.Recording.Models;
using Core.Enums;
using Core.Models.Business;
using Core.Models.Dtos;

namespace Business.Recording.ActionBuilder.Actions
{
    /// <summary>
    /// A recording gesture as what it marks at its spot: CHECK, or SUBSTITUTE for a step that is not a click.
    /// </summary>
    internal static class GestureActionBuilder
    {
        // ================================================================
        // Public methods
        // ================================================================

        public static void Build(RecordedInput gesture, RecordingReader reader)
        {
            RecordedActionKindEnum kind = RecordedActionKindEnum.CHECK;
            string summary = $"Marked a check at {gesture.PhysicalX}, {gesture.PhysicalY}";
            if (gesture.Gesture == RecordingGestureEnum.SUBSTITUTE)
            {
                kind = RecordedActionKindEnum.SUBSTITUTE;
                summary = "Marked a step that is not a click";
            }

            RecordedActionDto action = new RecordedActionDto
            {
                Kind = kind,
                Summary = summary,
                WindowTitle = gesture.WindowTitle,
                Window = gesture.Window,
                ScreenshotIndex = gesture.HasScreenshot ? gesture.Index : null,
                PressIndex = gesture.Index,
                LocationX = gesture.PhysicalX,
                LocationY = gesture.PhysicalY,
            };

            reader.AddHandled(new HumanAction(action, [gesture]));
        }
    }
}
