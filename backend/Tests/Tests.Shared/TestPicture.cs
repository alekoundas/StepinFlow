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
