using System.Drawing;
using Core.Models.Business;
using Platform.Linux.Tests.Native;

namespace Platform.Linux.Tests.Screen
{
    /// <summary>
    /// A monitor that the desktop shares: whoever asks for it gets what it shows, and where the pointer is
    /// over it, through a test's PipeWire. A second one waits until the first has gone.
    /// </summary>
    internal sealed class FakeMonitor : IDisposable
    {
        // How its pixels are laid out, as PipeWire numbers them. The last has ten bits a colour, as HDR has.
        public const uint RGBX = 7;
        public const uint BGRX = 8;
        public const uint RGBA = 11;
        public const uint BGRA = 12;
        public const uint TEN_BITS = 80;

        // What can be wrong with its pictures, as fake-monitor.c numbers it.
        public const int CORRUPTED_HEADER = 1;
        public const int CORRUPTED_IMAGE = 2;
        public const int NO_STRIDE = 3;

        private static readonly TimeSpan LONG_ENOUGH = TimeSpan.FromSeconds(10);

        private readonly nint _monitor;
        private readonly uint _layout;
        private bool _isUnplugged;

        /// <summary>
        /// Shows the picture and is as big. One without pixels only gives it its size, with nothing on it yet.
        /// A bare one sends its pictures and nothing beside them, so not where the pointer is either.
        /// </summary>
        public FakeMonitor(TestPipeWire pipeWire, RawImage picture, uint layout = BGRX, bool isBare = false)
        {
            _layout = layout;
            _monitor = NativeFakeMonitor.Open(pipeWire.SocketPath, layout, picture.Width, picture.Height, isBare);
            _monitor.ShouldNotBe(0);
            SpinWait.SpinUntil(() => NativeFakeMonitor.Node(_monitor) != 0, LONG_ENOUGH).ShouldBeTrue();

            NodeId = NativeFakeMonitor.Node(_monitor);
            Size = new Size(picture.Width, picture.Height);
            if (!picture.IsEmpty)
                Show(picture);
        }

        /// <summary>What PipeWire calls it.</summary>
        public uint NodeId { get; }

        /// <summary>Its place and size in the desktop's own space. Null where the desktop does not say.</summary>
        public Point? Position { get; set; } = Point.Empty;
        public Size? Size { get; set; }

        /// <summary>One of another size is a new resolution.</summary>
        public void Show(RawImage picture)
        {
            byte[] pixels = picture.Pixels.ToArray();
            for (int i = 0; i < pixels.Length; i += 4)
            {
                if (_layout == RGBX || _layout == RGBA)
                    (pixels[i], pixels[i + 2]) = (pixels[i + 2], pixels[i]);

                // Its fourth byte says nothing there, so anything can be in it.
                if (_layout == RGBX || _layout == BGRX)
                    pixels[i + 3] = 77;
            }

            NativeFakeMonitor.Show(_monitor, pixels, picture.Width, picture.Height);
        }

        /// <summary>Only that part of its next pictures is the monitor.</summary>
        public void ShowOnly(Rectangle part)
        {
            NativeFakeMonitor.SetPart(_monitor, part.X, part.Y, part.Width, part.Height);
        }

        /// <summary>What is wrong with its next pictures.</summary>
        public void Spoil(int flaw)
        {
            NativeFakeMonitor.SetFlaw(_monitor, flaw);
        }

        /// <summary>From here on it sends nothing until something on it changes, not even to who comes back.</summary>
        public void Freeze()
        {
            NativeFakeMonitor.SetSilent(_monitor, true);
        }

        /// <summary>Null where it is over no part of it.</summary>
        public void MovePointer(Point? place)
        {
            NativeFakeMonitor.MovePointer(_monitor, place.HasValue, place?.X ?? 0, place?.Y ?? 0);
        }

        /// <summary>Whether anyone is being sent what it shows.</summary>
        public bool IsWatched()
        {
            return NativeFakeMonitor.IsWatched(_monitor);
        }

        /// <summary>How many pictures a second it was last asked for at most.</summary>
        public int MaxFps()
        {
            return NativeFakeMonitor.MaxFps(_monitor);
        }

        /// <summary>Whoever asks for it is told why they get nothing.</summary>
        public void Refuse(string why)
        {
            NativeFakeMonitor.Refuse(_monitor, why);
        }

        /// <summary>Whoever watches it is cut off.</summary>
        public void CutOff()
        {
            NativeFakeMonitor.CutOff(_monitor);
        }

        /// <summary>Unplugs it. Whoever watches it is told nothing.</summary>
        public void Dispose()
        {
            if (_isUnplugged)
                return;

            _isUnplugged = true;
            NativeFakeMonitor.Close(_monitor);
        }
    }
}
