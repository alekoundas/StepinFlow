using Core.Catalogs;
using Core.Models.Business;
using Core.Models.Business.Ocr;
using Core.Models.Dtos;
using Core.Ports;

namespace Tests.Shared.Fakes
{
    /// <summary>Reads the next text, or the next screen of words, in the queue each time, and the last one for ever after.</summary>
    public sealed class FakeOcrService : IOcrService
    {
        private readonly Queue<string> _reads = new Queue<string>();
        private string _last = string.Empty;
        private readonly Queue<IReadOnlyList<OcrWord>> _wordReads = new Queue<IReadOnlyList<OcrWord>>();
        private IReadOnlyList<OcrWord> _lastWords = [];
        private readonly HashSet<string> _downloaded = new HashSet<string>();

        public int ReadCount { get; private set; }

        public int WordReadCount { get; private set; }

        /// <summary>How often it was asked which readers there are.</summary>
        public int LanguagesAskedCount { get; private set; }

        public FakeOcrService Reads(params string[] texts)
        {
            foreach (string text in texts)
                _reads.Enqueue(text);

            return this;
        }

        public FakeOcrService ReadsWords(params IReadOnlyList<OcrWord>[] screens)
        {
            foreach (IReadOnlyList<OcrWord> words in screens)
                _wordReads.Enqueue(words);

            return this;
        }

        /// <summary>The dpi of the last read, as the caller gave it.</summary>
        public int LastDpi { get; private set; }

        public Task<IReadOnlyList<OcrWord>> ReadWordsAsync(RawImage image, string language, int dpi, CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            WordReadCount++;
            LastDpi = dpi;

            if (image.IsEmpty)
                return Task.FromResult<IReadOnlyList<OcrWord>>([]);

            ThrowWithoutReader(language);

            if (_wordReads.Count > 0)
                _lastWords = _wordReads.Dequeue();

            return Task.FromResult(_lastWords);
        }

        public Task<string> ReadAsync(RawImage image, string language, int dpi, CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            ReadCount++;
            LastDpi = dpi;

            if (image.IsEmpty)
                return Task.FromResult(string.Empty);

            ThrowWithoutReader(language);

            if (_reads.Count > 0)
                _last = _reads.Dequeue();

            return Task.FromResult(_last);
        }

        /// <summary>Readers on this machine besides the built-in one, which is always there.</summary>
        public FakeOcrService Downloaded(params string[] readers)
        {
            foreach (string reader in readers)
                _downloaded.Add(reader);

            return this;
        }

        public IReadOnlyList<OcrLanguageDto> GetLanguages()
        {
            LanguagesAskedCount++;

            return OcrReaderCatalog.All
                .Select(x => new OcrLanguageDto
                {
                    Tag = x.Id,
                    DisplayName = x.Name,
                    IsBuiltIn = x.IsBuiltIn,
                    IsInstalled = IsInstalled(x),
                })
                .ToList();
        }

        private bool IsInstalled(OcrReader reader)
        {
            return reader.IsBuiltIn || _downloaded.Contains(reader.Id);
        }

        private void ThrowWithoutReader(string language)
        {
            OcrReader reader = OcrReaderCatalog.Find(language)
                ?? throw new InvalidOperationException($"\"{language}\" is not a text reader this app knows. Pick one in the step.");

            if (!IsInstalled(reader))
                throw new InvalidOperationException($"The {reader.Name} text reader is not downloaded. Download it in Settings, under Text recognition.");
        }
    }
}
