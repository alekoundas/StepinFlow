using Platform.Linux.Models;
using System.Drawing;

namespace Platform.Linux.Screen
{
    /// <summary>
    /// Physical pixels, which Core keeps, against the compositor's logical space, which Wayland and the RemoteDesktop session use.
    /// A monitor's physical size is its stream image size, and its corner is its logical corner times the largest scale among the monitors
    /// So no two overlap whatever their scales.
    /// </summary>
    internal static class MonitorLayout
    {
        /// <summary>
        /// The shared monitors, each named by the Wayland output at the same logical place. 
        /// A size of zero in imageSizes, before a stream first image, falls back on the logical size times the outputs scale.
        /// </summary>
        public static List<SharedMonitor> Build(IReadOnlyList<ScreenCastStream> streams, IReadOnlyList<Size> imageSizes, IReadOnlyList<WaylandOutput> outputs)
        {
            List<SharedMonitor> monitors = new List<SharedMonitor>();
            double largestScale = 1;

            for (int i = 0; i < streams.Count; i++)
            {
                WaylandOutput? output = OutputOf(streams[i], streams.Count, outputs);
                Rectangle logical = LogicalBoundsOf(streams[i], output, imageSizes[i]);

                Size image = imageSizes[i];
                if (image.Width <= 0 || image.Height <= 0)
                {
                    int scale = 1;
                    if (output != null && output.Scale > 0)
                        scale = output.Scale;

                    image = new Size(logical.Width * scale, logical.Height * scale);
                }

                if (logical.Width > 0)
                    largestScale = Math.Max(largestScale, image.Width / (double)logical.Width);

                monitors.Add(new SharedMonitor
                {
                    DeviceId = output?.Name ?? string.Empty,
                    FriendlyName = output?.Description ?? string.Empty,
                    NodeId = streams[i].NodeId,
                    StreamIndex = i,
                    LogicalBounds = logical,
                    Bounds = new Rectangle(Point.Empty, image),
                });
            }

            foreach (SharedMonitor monitor in monitors)
            {
                Point corner = new Point((int)Math.Round(monitor.LogicalBounds.X * largestScale), (int)Math.Round(monitor.LogicalBounds.Y * largestScale));
                monitor.Bounds = new Rectangle(corner, monitor.Bounds.Size);

                if (monitor.DeviceId.Length == 0)
                    monitor.DeviceId = "stream-" + monitor.StreamIndex;
                if (monitor.FriendlyName.Length == 0)
                    monitor.FriendlyName = monitor.DeviceId;
            }

            // Wayland has no primary monitor. The one at the logical origin is where desktops put it.
            SharedMonitor? primary = monitors.FirstOrDefault(x => x.LogicalBounds.Location == Point.Empty) ?? monitors.FirstOrDefault();
            if (primary != null)
                primary.IsPrimary = true;

            return monitors;
        }

        /// <summary>The monitor holding a point in physical pixels; null when none does.</summary>
        public static SharedMonitor? MonitorAt(IReadOnlyList<SharedMonitor> monitors, Point physical)
        {
            return monitors.FirstOrDefault(x => x.Bounds.Contains(physical));
        }

        /// <summary>A point in physical pixels as KDE's absolute move takes it, as the spec has it: in the monitor stream's logical space, from its corner.</summary>
        public static PointF ToStreamLogical(SharedMonitor monitor, Point physical)
        {
            double x = (physical.X - monitor.Bounds.X) * monitor.LogicalBounds.Width / (double)monitor.Bounds.Width;
            double y = (physical.Y - monitor.Bounds.Y) * monitor.LogicalBounds.Height / (double)monitor.Bounds.Height;

            return new PointF((float)x, (float)y);
        }

        /// <summary>A point in physical pixels in the monitor stream's own pixels, from its corner, as GNOME's absolute move reads it.</summary>
        public static PointF ToStreamPixels(SharedMonitor monitor, Point physical)
        {
            return new PointF(physical.X - monitor.Bounds.X, physical.Y - monitor.Bounds.Y);
        }

        /// <summary>A point on a stream's image, where the cursor metadata puts the pointer, in physical pixels.</summary>
        public static Point ToPhysical(SharedMonitor monitor, Point streamPixel)
        {
            return new Point(monitor.Bounds.X + streamPixel.X, monitor.Bounds.Y + streamPixel.Y);
        }

        /// <summary>A window in the compositor's logical space, in physical pixels, by the monitor showing most of it.</summary>
        public static Rectangle ToPhysical(IReadOnlyList<SharedMonitor> monitors, RectangleF logical)
        {
            SharedMonitor monitor = MonitorOf(monitors, logical);
            SizeF scale = ScaleOf(monitor);

            // Each edge on its own, so two windows side by side still meet.
            return Rectangle.FromLTRB(
                monitor.Bounds.X + Rounded((logical.Left - monitor.LogicalBounds.X) * scale.Width),
                monitor.Bounds.Y + Rounded((logical.Top - monitor.LogicalBounds.Y) * scale.Height),
                monitor.Bounds.X + Rounded((logical.Right - monitor.LogicalBounds.X) * scale.Width),
                monitor.Bounds.Y + Rounded((logical.Bottom - monitor.LogicalBounds.Y) * scale.Height));
        }

        /// <summary>A point in physical pixels in the compositor's logical space. Off every monitor, as the primary one would go on.</summary>
        public static PointF ToLogical(IReadOnlyList<SharedMonitor> monitors, Point physical)
        {
            SharedMonitor monitor = MonitorAt(monitors, physical) ?? PrimaryOf(monitors);
            SizeF scale = ScaleOf(monitor);

            return new PointF(
                monitor.LogicalBounds.X + (physical.X - monitor.Bounds.X) / scale.Width,
                monitor.LogicalBounds.Y + (physical.Y - monitor.Bounds.Y) / scale.Height);
        }

        /// <summary>A size in physical pixels in the compositor's logical space, for a window there, by the monitor showing most of it.</summary>
        public static SizeF ToLogical(IReadOnlyList<SharedMonitor> monitors, Size physical, RectangleF window)
        {
            SizeF scale = ScaleOf(MonitorOf(monitors, window));

            return new SizeF(physical.Width / scale.Width, physical.Height / scale.Height);
        }

        /// <summary>The rectangle covering every monitor, in physical pixels; empty with none.</summary>
        public static Rectangle VirtualBounds(IReadOnlyList<SharedMonitor> monitors)
        {
            Rectangle bounds = Rectangle.Empty;

            for (int i = 0; i < monitors.Count; i++)
            {
                if (i == 0)
                    bounds = monitors[i].Bounds;
                else
                    bounds = Rectangle.Union(bounds, monitors[i].Bounds);
            }

            return bounds;
        }


        // ================================================================
        // Private methods
        // ================================================================

        // The monitor showing most of a window, or the primary one when none shows any.
        private static SharedMonitor MonitorOf(IReadOnlyList<SharedMonitor> monitors, RectangleF logical)
        {
            SharedMonitor showing = PrimaryOf(monitors);
            float most = 0;

            foreach (SharedMonitor monitor in monitors)
            {
                RectangleF shown = RectangleF.Intersect(monitor.LogicalBounds, logical);
                if (shown.Width * shown.Height > most)
                {
                    most = shown.Width * shown.Height;
                    showing = monitor;
                }
            }

            return showing;
        }

        private static SharedMonitor PrimaryOf(IReadOnlyList<SharedMonitor> monitors)
        {
            return monitors.First(x => x.IsPrimary);
        }

        // How many physical pixels a logical one is.
        private static SizeF ScaleOf(SharedMonitor monitor)
        {
            return new SizeF(monitor.Bounds.Width / (float)monitor.LogicalBounds.Width, monitor.Bounds.Height / (float)monitor.LogicalBounds.Height);
        }

        private static int Rounded(float pixels)
        {
            return (int)MathF.Round(pixels, MidpointRounding.AwayFromZero);
        }

        // The Wayland monitor a stream shows: the one at the stream's place, or the only one when
        // there is one of each. Null when none matches.
        private static WaylandOutput? OutputOf(ScreenCastStream stream, int streamCount, IReadOnlyList<WaylandOutput> outputs)
        {
            if (stream.Position.HasValue)
            {
                WaylandOutput? atPlace = outputs.FirstOrDefault(x => x.LogicalBounds.Location == stream.Position.Value);
                if (atPlace != null)
                    return atPlace;
            }

            // One stream and one monitor can only be each other.
            if (streamCount == 1 && outputs.Count == 1)
                return outputs[0];

            return null;
        }

        // Where the stream sits in logical space: as the desktop described the stream, else as
        // Wayland describes its monitor, else at the corner with the image's own size.
        private static Rectangle LogicalBoundsOf(ScreenCastStream stream, WaylandOutput? output, Size image)
        {
            Point position = Point.Empty;
            if (stream.Position.HasValue)
                position = stream.Position.Value;
            else if (output != null)
                position = output.LogicalBounds.Location;

            Size size = image;
            if (stream.Size.HasValue)
                size = stream.Size.Value;
            else if (output != null)
                size = output.LogicalBounds.Size;

            return new Rectangle(position, size);
        }
    }
}
