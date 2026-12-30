using System.Drawing;
using Core.Models.Business;

namespace Tests.Shared
{
    /// <summary>Pictures to put on the screen, the same ones every time.</summary>
    public static class TestPicture
    {
        private const int SQUARE = 4;
        private const int BYTES_PER_PIXEL = 4;
        private const byte MIDDLE = 128;

        /// <summary>Small grey squares at random, so no part of it looks like another.</summary>
        public static RawImage Noise(int width, int height, int seed = 1)
        {
            Random random = new Random(seed);
            byte[,] greys = new byte[(height / SQUARE) + 1, (width / SQUARE) + 1];
            for (int y = 0; y < greys.GetLength(0); y++)
            {
                for (int x = 0; x < greys.GetLength(1); x++)
                    greys[y, x] = (byte)random.Next(0, 256);
            }

            byte[] pixels = new byte[width * height * BYTES_PER_PIXEL];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                    SetGrey(pixels, ((y * width) + x) * BYTES_PER_PIXEL, greys[y / SQUARE, x / SQUARE]);
            }

            return new RawImage { Width = width, Height = height, Stride = width * BYTES_PER_PIXEL, Pixels = pixels };
        }

        /// <summary>Every pixel in a colour of its own, so one in the wrong place or colour is noticed.</summary>
        public static RawImage Colours(int width, int height, int seed = 1)
        {
            byte[] pixels = new byte[width * height * BYTES_PER_PIXEL];
            new Random(seed).NextBytes(pixels);
            for (int i = 3; i < pixels.Length; i += BYTES_PER_PIXEL)
                pixels[i] = byte.MaxValue;

            return new RawImage { Width = width, Height = height, Stride = width * BYTES_PER_PIXEL, Pixels = pixels };
        }

        /// <summary>A rectangle of it. All zeros where it reaches over the edge.</summary>
        public static RawImage Part(RawImage image, Rectangle part)
        {
            byte[] pixels = new byte[part.Width * part.Height * BYTES_PER_PIXEL];
            Rectangle inside = Rectangle.Intersect(part, new Rectangle(0, 0, image.Width, image.Height));
            for (int y = inside.Top; y < inside.Bottom; y++)
            {
                int from = (y * image.Stride) + (inside.Left * BYTES_PER_PIXEL);
                int to = (((y - part.Top) * part.Width) + inside.Left - part.Left) * BYTES_PER_PIXEL;
                Array.Copy(image.Pixels, from, pixels, to, inside.Width * BYTES_PER_PIXEL);
            }

            return new RawImage { Width = part.Width, Height = part.Height, Stride = part.Width * BYTES_PER_PIXEL, Pixels = pixels };
        }

        /// <summary>The same shapes with less between light and dark, as a disabled button has.</summary>
        public static RawImage Faded(RawImage image, float contrast)
        {
            byte[] pixels = new byte[image.Pixels.Length];
            for (int i = 0; i < pixels.Length; i += BYTES_PER_PIXEL)
                SetGrey(pixels, i, (byte)(MIDDLE + ((image.Pixels[i] - MIDDLE) * contrast)));

            return new RawImage { Width = image.Width, Height = image.Height, Stride = image.Stride, Pixels = pixels };
        }

        private static void SetGrey(byte[] pixels, int index, byte grey)
        {
            pixels[index] = grey;
            pixels[index + 1] = grey;
            pixels[index + 2] = grey;
            pixels[index + 3] = byte.MaxValue;
        }
    }
}
