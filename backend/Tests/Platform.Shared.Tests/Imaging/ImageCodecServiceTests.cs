using Core.Enums;
using Core.Models.Business;
using OpenCvSharp;
using Platform.Shared.Imaging;

namespace Platform.Shared.Tests.Imaging
{
    /// <summary>
    /// Screenshots and template images to and from the BGRA pixels a capture holds.
    /// Test:
    /// 1) A PNG gives back exactly the pixels it was made from, and a padded row comes back without its padding
    /// 2) Every PNG a flow may hold decodes to BGRA: grey, colour, a palette with a transparent entry, 16 bits
    /// 3) A JPEG keeps the colour, drops the alpha and is encoded at the quality asked for
    /// 4) Nothing in is nothing out, and bytes that are not an image are refused
    /// 5) A template's erased pixels turn white, its half transparent ones keep their colour
    /// 6) A screenshot shrinks to the longest edge asked for, one already that small comes back as it was
    /// </summary>
    public sealed class ImageCodecServiceTests
    {
        private readonly ImageCodecService _codec = new ImageCodecService();

        // Neighbouring bytes differ, the alpha included, so a channel swapped or dropped shows.
        private static RawImage Picture(int width, int height, int stride)
        {
            byte[] pixels = new byte[stride * height];
            for (int index = 0; index < pixels.Length; index++)
                pixels[index] = (byte)(index * 7 + index / 5);

            return new RawImage { Width = width, Height = height, Stride = stride, Pixels = pixels };
        }

        [Fact]
        public void A_png_gives_back_exactly_the_pixels_it_was_made_from()
        {
            RawImage picture = Picture(37, 23, 37 * 4);

            RawImage decoded = _codec.Decode(_codec.Encode(picture, ScreenshotFormatEnum.PNG, 100));

            (decoded.Width, decoded.Height, decoded.Stride).ShouldBe((37, 23, 37 * 4));
            decoded.Pixels.ShouldBe(picture.Pixels);
        }

        [Fact]
        public void A_padded_row_comes_back_without_its_padding()
        {
            RawImage padded = Picture(10, 6, 10 * 4 + 12);

            RawImage decoded = _codec.Decode(_codec.Encode(padded, ScreenshotFormatEnum.PNG, 100));

            decoded.Stride.ShouldBe(10 * 4);
            for (int row = 0; row < 6; row++)
                decoded.Pixels.AsSpan(row * 40, 40).ToArray().ShouldBe(padded.Pixels.AsSpan(row * padded.Stride, 40).ToArray());
        }

        [Fact]
        public void A_grey_png_decodes_to_bgra()
        {
            using Mat grey = Mat.FromPixelData(1, 3, MatType.CV_8UC1, new byte[] { 0, 128, 255 });

            RawImage decoded = _codec.Decode(grey.ImEncode(".png"));

            decoded.Pixels.ShouldBe(new byte[] { 0, 0, 0, 255, 128, 128, 128, 255, 255, 255, 255, 255 });
        }

        [Fact]
        public void A_colour_png_without_alpha_decodes_to_opaque_bgra()
        {
            using Mat colour = Mat.FromPixelData(1, 2, MatType.CV_8UC3, new byte[] { 10, 20, 30, 40, 50, 60 });

            RawImage decoded = _codec.Decode(colour.ImEncode(".png"));

            decoded.Pixels.ShouldBe(new byte[] { 10, 20, 30, 255, 40, 50, 60, 255 });
        }

        // Written by hand: four entries at two bits a pixel, the last one half transparent, as an
        // image optimiser leaves a template. The first row goes through them in order, the second back.
        [Fact]
        public void A_palette_png_decodes_to_bgra_with_its_transparent_entry()
        {
            byte[] png = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Assets", "Templates", "palette.png"));

            RawImage decoded = _codec.Decode(png);

            (decoded.Width, decoded.Height).ShouldBe((4, 2));
            decoded.Pixels.ShouldBe(new byte[]
            {
                40, 30, 200, 255, 60, 180, 10, 255, 220, 70, 50, 255, 240, 240, 240, 128,
                240, 240, 240, 128, 220, 70, 50, 255, 60, 180, 10, 255, 40, 30, 200, 255,
            });
        }

        [Fact]
        public void A_16_bit_png_decodes_to_8_bit_bgra()
        {
            using Mat deep = Mat.FromPixelData(1, 2, MatType.CV_16UC3, new ushort[] { 0, 32896, 65535, 257, 514, 771 });

            RawImage decoded = _codec.Decode(deep.ImEncode(".png"));

            decoded.Pixels.ShouldBe(new byte[] { 0, 128, 255, 255, 1, 2, 3, 255 });
        }

        // A capture's alpha byte is not always 255, and a JPEG of it must not come out black.
        [Fact]
        public void A_jpeg_keeps_the_colour_and_drops_the_alpha()
        {
            byte[] pixels = new byte[16 * 16 * 4];
            for (int index = 0; index < pixels.Length; index += 4)
            {
                pixels[index] = 50;
                pixels[index + 1] = 100;
                pixels[index + 2] = 200;
            }

            byte[] jpeg = _codec.Encode(new RawImage { Width = 16, Height = 16, Stride = 16 * 4, Pixels = pixels }, ScreenshotFormatEnum.JPEG, 90);

            using Mat file = Cv2.ImDecode(jpeg, ImreadModes.Unchanged);
            file.Channels().ShouldBe(3);

            RawImage decoded = _codec.Decode(jpeg);
            decoded.Pixels[0].ShouldBeInRange((byte)47, (byte)53);
            decoded.Pixels[1].ShouldBeInRange((byte)97, (byte)103);
            decoded.Pixels[2].ShouldBeInRange((byte)197, (byte)203);
            decoded.Pixels.Where((x, index) => index % 4 == 3).ShouldAllBe(x => x == 255);
        }

        [Fact]
        public void A_higher_jpeg_quality_makes_a_larger_file()
        {
            RawImage picture = Picture(64, 64, 64 * 4);

            byte[] low = _codec.Encode(picture, ScreenshotFormatEnum.JPEG, 30);
            byte[] high = _codec.Encode(picture, ScreenshotFormatEnum.JPEG, 90);

            high.Length.ShouldBeGreaterThan(low.Length);
        }

        [Fact]
        public void Nothing_in_is_nothing_out()
        {
            _codec.Encode(new RawImage(), ScreenshotFormatEnum.PNG, 100).ShouldBeEmpty();
            _codec.Decode([]).IsEmpty.ShouldBeTrue();
        }

        [Fact]
        public void Bytes_that_are_not_an_image_are_refused()
        {
            Should.Throw<ArgumentException>(() => _codec.Decode([1, 2, 3]));
        }

        [Fact]
        public void Erased_pixels_turn_white_and_half_transparent_ones_keep_their_colour()
        {
            using Mat template = Mat.FromPixelData(1, 3, MatType.CV_8UC4, new byte[] { 10, 20, 30, 255, 40, 50, 60, 128, 70, 80, 90, 0 });

            byte[]? flattened = _codec.FlattenErasedPixels(template.ImEncode(".png"));

            flattened.ShouldNotBeNull();
            _codec.Decode(flattened).Pixels.ShouldBe(new byte[] { 10, 20, 30, 255, 40, 50, 60, 255, 255, 255, 255, 255 });
        }

        [Fact]
        public void Bytes_that_are_not_an_image_flatten_to_nothing()
        {
            _codec.FlattenErasedPixels([1, 2, 3]).ShouldBeNull();
        }

        [Theory]
        [InlineData(400, 200, 100, 50)]
        [InlineData(200, 400, 50, 100)]
        public void A_large_screenshot_shrinks_to_the_longest_edge_asked_for(int width, int height, int shrunkWidth, int shrunkHeight)
        {
            byte[] jpeg = _codec.Encode(Picture(width, height, width * 4), ScreenshotFormatEnum.JPEG, 80);

            RawImage shrunk = _codec.Decode(_codec.Downscale(jpeg, 100, 80));

            (shrunk.Width, shrunk.Height).ShouldBe((shrunkWidth, shrunkHeight));
        }

        [Fact]
        public void A_screenshot_already_that_small_comes_back_as_it_was()
        {
            byte[] jpeg = _codec.Encode(Picture(100, 50, 100 * 4), ScreenshotFormatEnum.JPEG, 80);

            _codec.Downscale(jpeg, 100, 80).ShouldBeSameAs(jpeg);
        }
    }
}
