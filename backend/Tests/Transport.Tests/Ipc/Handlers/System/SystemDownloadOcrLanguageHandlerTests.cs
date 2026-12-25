using System.Net;
using Core.Catalogs;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>A text reader's Download button. One that arrives whole is OcrReaderDownloadService's to test.</summary>
    public sealed class SystemDownloadOcrLanguageHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task The_one_that_came_with_StepinFlow_is_not_downloaded()
        {
            await _app.DoAsync("System.downloadOcrLanguage", "latin");

            _app.Web.Requests.ShouldBeEmpty();
        }

        [Fact]
        public async Task Without_the_internet_it_says_why()
        {
            string address = $"{OcrReaderCatalog.RELEASE_URL}/ocr-reader-greek.onnx";

            (await _app.RefusedAsync("System.downloadOcrLanguage", "greek")).ShouldBe($"Could not download the Greek reader. Nothing is at {address}.");
        }

        // Its hash is not the one the catalog has.
        [Fact]
        public async Task A_file_that_is_not_the_reader_is_not_kept()
        {
            _app.Web.Answers($"{OcrReaderCatalog.RELEASE_URL}/ocr-reader-greek.onnx", HttpStatusCode.OK, "something else");

            (await _app.RefusedAsync("System.downloadOcrLanguage", "greek")).ShouldBe("The Greek reader that arrived is not the one expected, so it was not kept.");

            Directory.EnumerateFiles(_app.Paths.GetAppDataPath(), "ocr-reader-*", SearchOption.AllDirectories).ShouldBeEmpty();
        }

        [Fact]
        public async Task A_reader_nobody_knows_is_refused()
        {
            (await _app.RefusedAsync("System.downloadOcrLanguage", "klingon")).ShouldBe("\"klingon\" is not a text reader this app knows.");
        }
    }
}
