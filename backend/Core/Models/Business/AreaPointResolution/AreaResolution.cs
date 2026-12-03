using System.Drawing;
using Core.Enums;

namespace Core.Models.Business.AreaPointResolution
{
    public sealed class AreaResolution
    {
        public bool IsResolved { get; }
        public Rectangle Bounds { get; }
        public string? Error { get; }

        /// <summary>Why it was not found. Null when it was.</summary>
        public AreaUnresolvedEnum? Unresolved { get; }

        /// <summary>The window an application area found. None for every other type.</summary>
        public WindowHandle Window { get; }

        /// <summary>What makes this area's contents bigger or smaller: its own setting, else its parent's, else DPI.</summary>
        public ScalesWithEnum ScalesWith { get; }

        /// <summary>The DPI of the monitor holding most of the area, now.</summary>
        public int Dpi { get; }

        /// <summary>
        /// What its contents are sized by, now. For AREA the game's area, the nearest in the chain with its own AREA,
        /// so a region of a game measures on the whole game. For DPI its own size.
        /// </summary>
        public Size ScalingAreaSize { get; }

        /// <summary>For AREA, the shape of the game's picture, as its game area sets it.</summary>
        public int AspectRatioWidth { get; }
        public int AspectRatioHeight { get; }


        private AreaResolution(bool isResolved, Rectangle bounds, string? error, AreaUnresolvedEnum? unresolved, WindowHandle window, ScalesWithEnum scalesWith, int dpi, Size scalingAreaSize, int aspectRatioWidth, int aspectRatioHeight)
        {
            IsResolved = isResolved;
            Bounds = bounds;
            Error = error;
            Unresolved = unresolved;
            Window = window;
            ScalesWith = scalesWith;
            Dpi = dpi;
            ScalingAreaSize = scalingAreaSize;
            AspectRatioWidth = aspectRatioWidth;
            AspectRatioHeight = aspectRatioHeight;
        }


        // ================================================================
        // Public methods
        // ================================================================

        public static AreaResolution Ok(Rectangle bounds, WindowHandle window = default, ScalesWithEnum scalesWith = ScalesWithEnum.DPI, int dpi = 96, Size? scalingAreaSize = null, int aspectRatioWidth = 16, int aspectRatioHeight = 9)
        {
            return new AreaResolution(true, bounds, null, null, window, scalesWith, dpi, scalingAreaSize ?? bounds.Size, aspectRatioWidth, aspectRatioHeight);
        }

        public static AreaResolution Fail(string error, AreaUnresolvedEnum unresolved)
        {
            return new AreaResolution(false, Rectangle.Empty, error, unresolved, WindowHandle.None, ScalesWithEnum.DPI, 96, Size.Empty, 16, 9);
        }
    }
}
