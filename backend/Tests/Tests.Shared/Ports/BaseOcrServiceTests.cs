using Core.Catalogs;
using Core.Models.Business;
using Core.Ports;
using Shouldly;
using Xunit;
using static Tests.Shared.TestToken;

namespace Tests.Shared.Ports
{
    /// <summary>
    /// What Business counts on from reading text. StepinFlow's reader passes these, and so does the fake
    /// that stands in for it, neither with a reader downloaded.
    /// </summary>
    public abstract class BaseOcrServiceTests
    {
        private static readonly RawImage PICTURE = TestPicture.Noise(64, 32);

        protected abstract IOcrService Ocr { get; }

        [Fact]
        public void Every_reader_of_the_catalog_is_listed()
        {
            Ocr.GetLanguages().Select(x => (x.Tag, x.DisplayName, x.IsBuiltIn))
                .ShouldBe(OcrReaderCatalog.All.Select(x => (x.Id, x.Name, x.IsBuiltIn)));
        }

        // One there is none of, and one that is not downloaded.
        [Theory]
        [InlineData("runes")]
        [InlineData("greek")]
        public async Task A_reader_that_is_not_there_is_told(string reader)
        {
            (await Should.ThrowAsync<InvalidOperationException>(() => Ocr.ReadAsync(PICTURE, reader, 96, Ct))).Message.ShouldNotBeNullOrWhiteSpace();
            (await Should.ThrowAsync<InvalidOperationException>(() => Ocr.ReadWordsAsync(PICTURE, reader, 96, Ct))).Message.ShouldNotBeNullOrWhiteSpace();
        }

        [Fact]
        public async Task An_empty_picture_has_no_text()
        {
            (await Ocr.ReadAsync(new RawImage(), string.Empty, 96, Ct)).ShouldBeEmpty();
            (await Ocr.ReadWordsAsync(new RawImage(), string.Empty, 96, Ct)).ShouldBeEmpty();
        }

        [Fact]
        public async Task A_read_that_was_cancelled_has_no_answer()
        {
            using CancellationTokenSource stop = new CancellationTokenSource();
            await stop.CancelAsync();

            await Should.ThrowAsync<OperationCanceledException>(() => Ocr.ReadAsync(PICTURE, string.Empty, 96, stop.Token));
            await Should.ThrowAsync<OperationCanceledException>(() => Ocr.ReadWordsAsync(PICTURE, string.Empty, 96, stop.Token));
        }
    }
}
