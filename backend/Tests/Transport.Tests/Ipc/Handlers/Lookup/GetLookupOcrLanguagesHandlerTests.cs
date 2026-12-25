using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The text readers, for a text step and for Settings.</summary>
    public sealed class GetLookupOcrLanguagesHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task Each_reader_says_whether_it_is_on_this_machine()
        {
            _app.Ocr.Downloaded("greek");

            IReadOnlyList<OcrLanguageDto> readers = await _app.CallAsync<IReadOnlyList<OcrLanguageDto>>("Lookup.ocrLanguages");

            readers.Where(x => x.IsInstalled).Select(x => (x.Tag, x.DisplayName, x.IsBuiltIn)).ShouldBe([("latin", "Latin", true), ("greek", "Greek", false)]);
            readers.ShouldContain(x => !x.IsInstalled);
        }
    }
}
