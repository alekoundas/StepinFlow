using System.Drawing;
using Business.Ai.Vision;
using Business.Ai.Vision.Models;
using Business.Recording.Models.Session;
using Core.Enums;
using Core.Helpers;
using Core.Models.Business;
using Core.Models.Dtos;
using Core.Ports;

namespace Business.Recording.Elements
{
    /// <summary>
    /// Per click, drag and gesture: the element under the press, found in the screenshot of the main area
    /// from just before it, and the text on it, read by OCR. The rectangle is what the draft cuts
    /// a template from; the text is what names the step.
    ///
    /// Where the detector finds nothing, it is cut by the edges its application gives, when there are
    /// words in them. A field without any looks like the next one, and what was typed in one changes,
    /// so both are left at the box around the click.
    ///
    /// A press outside the main area is not looked at: there is no screenshot of where it landed.
    /// Read text is screen data, so it reaches a cloud model only through the screen data gate.
    ///
    /// A gesture's press is found while the recording is paused to ask about it, and the stop's
    /// finding takes it as it was. One at a time, since the detector reads one image at once.
    /// </summary>
    internal sealed class ClickedElementFinder : IClickedElementFinder, IDisposable
    {
        private const string NOTHING_THERE = "There is nothing to see there, so a search for it would find the wrong place.";

        // At 96 dpi, scaled with the screen's. Anything bigger is a card or a page of text.
        private const int MAXIMUM_WIDTH = 640;
        private const int MAXIMUM_HEIGHT = 160;

        // OCR reads a magnifier as a Q.
        private const int MINIMUM_LETTERS = 2;

        // Pressed as a whole. The edges of a group or a page are those of what a press sits in.
        private static readonly HashSet<string> WHOLE_ROLES = ["button", "split button", "link", "check box", "radio button", "menu item", "tab item", "list item", "tree item", "data item", "header item", "combo box", "text field", "text"];

        private readonly IElementLocator _elementLocator;
        private readonly IOcrService _ocrService;
        private readonly IImageCodecService _imageCodecService;
        private readonly IImageMatchService _imageMatchService;
        private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);

        public ClickedElementFinder(IElementLocator elementLocator, IOcrService ocrService, IImageCodecService imageCodecService, IImageMatchService imageMatchService)
        {
            _elementLocator = elementLocator;
            _ocrService = ocrService;
            _imageCodecService = imageCodecService;
            _imageMatchService = imageMatchService;
        }


        // ================================================================
        // Public methods
        // ================================================================

        public async Task<IReadOnlyList<ClickedElementDto>> FindAsync(
            IReadOnlyList<RecordedActionDto> actions,
            Func<int, RecordedPress?> pressOf,
            Func<int, AccessibleElement?> pressedOf,
            IReadOnlyDictionary<int, ClickedElementDto> foundByPress,
            Action<int, int> onProgress,
            CancellationToken ct = default)
        {
            List<RecordedActionDto> clicks = actions.Where(x => IsPress(x, pressOf)).ToList();
            List<ClickedElementDto> elements = new List<ClickedElementDto>();

            onProgress(0, clicks.Count);

            await _gate.WaitAsync(ct);
            try
            {
                for (int done = 0; done < clicks.Count; done++)
                {
                    ct.ThrowIfCancellationRequested();

                    RecordedActionDto click = clicks[done];
                    ClickedElementDto? found;
                    if (click.PressIndex != null && foundByPress.TryGetValue(click.PressIndex.Value, out ClickedElementDto? asked))
                    {
                        found = ForAction(asked, click.Index);
                    }
                    else
                    {
                        _elementLocator.Load();
                        found = await FindOneAsync(click, pressOf, pressedOf, ct);
                    }

                    if (found != null)
                        elements.Add(found);

                    onProgress(done + 1, clicks.Count);
                }
            }
            finally
            {
                // Hundreds of megabytes the app has no use for between recordings, loaded here or by a gesture.
                _elementLocator.Unload();
                _gate.Release();
            }

            return elements;
        }

        public async Task<ClickedElementDto?> FindAtAsync(RecordedPress press, int screenX, int screenY, AccessibleElement? pressed, CancellationToken ct = default)
        {
            await _gate.WaitAsync(ct);
            try
            {
                _elementLocator.Load();
                return await FindAtPressAsync(press, screenX, screenY, pressed, -1, ct);
            }
            finally
            {
                _gate.Release();
            }
        }

        public void Unload()
        {
            _gate.Wait();
            try
            {
                _elementLocator.Unload();
            }
            finally
            {
                _gate.Release();
            }
        }

        public void Dispose()
        {
            _gate.Dispose();
        }


        // ================================================================
        // Private methods
        // ================================================================

        // A step marked instead of a click too, for a notification that reads the words there.
        private static bool IsPress(RecordedActionDto action, Func<int, RecordedPress?> pressOf)
        {
            bool isPointed = action.Kind == RecordedActionKindEnum.CLICK
                || action.Kind == RecordedActionKindEnum.DRAG
                || action.Kind == RecordedActionKindEnum.CHECK
                || action.Kind == RecordedActionKindEnum.SUBSTITUTE;
            return isPointed && action.ScreenshotIndex != null && pressOf(action.ScreenshotIndex.Value) != null;
        }

        // One screenshot decoded at a time: a recording's worth of them would be hundreds of megabytes.
        private Task<ClickedElementDto?> FindOneAsync(RecordedActionDto action, Func<int, RecordedPress?> pressOf, Func<int, AccessibleElement?> pressedOf, CancellationToken ct)
        {
            int index = action.ScreenshotIndex!.Value;
            return FindAtPressAsync(pressOf(index)!, action.LocationX, action.LocationY, pressedOf(index), action.Index, ct);
        }

        private async Task<ClickedElementDto?> FindAtPressAsync(RecordedPress press, int screenX, int screenY, AccessibleElement? pressed, int actionIndex, CancellationToken ct)
        {
            RawImage image = _imageCodecService.Decode(press.Screenshot);
            Rectangle whole = new Rectangle(0, 0, image.Width, image.Height);

            Point point = new Point(screenX - press.MainAreaBounds.X, screenY - press.MainAreaBounds.Y);
            if (!whole.Contains(point))
                return null;

            LocatedElement element = _elementLocator.Locate(image, point, press.Dpi);

            Cut? cut = null;
            if (element.FoundBy == ElementFoundByEnum.FALLBACK && pressed != null)
                cut = await CutByItsApplicationAsync(image, press, point, pressed, ct);

            cut ??= await CutAsync(image, element, press.Dpi, ct);
            byte[] picture = _imageCodecService.Encode(cut.Image, ScreenshotFormatEnum.PNG, 100);

            Rectangle bounds = cut.Element.Bounds;
            ElementFoundByEnum foundBy = cut.Element.FoundBy;
            string? note = cut.Element.Note;
            if (foundBy == ElementFoundByEnum.FALLBACK && cut.Text.Length == 0 && !_imageMatchService.HasDetail(picture))
            {
                foundBy = ElementFoundByEnum.NOTHING;
                note = NOTHING_THERE;
            }

            return new ClickedElementDto
            {
                ActionIndex = actionIndex,
                X = bounds.X,
                Y = bounds.Y,
                Width = bounds.Width,
                Height = bounds.Height,
                Text = cut.Text,
                FoundBy = foundBy,
                Note = note,
                Image = picture,
            };
        }

        // Null where its edges are not its own, are too big, or have no words in them that stay.
        private async Task<Cut?> CutByItsApplicationAsync(RawImage image, RecordedPress press, Point point, AccessibleElement pressed, CancellationToken ct)
        {
            if (!WHOLE_ROLES.Contains(pressed.Role) || pressed.IsFilled)
                return null;

            Rectangle edges = pressed.Bounds;
            edges.Offset(-press.MainAreaBounds.X, -press.MainAreaBounds.Y);
            edges.Intersect(new Rectangle(0, 0, image.Width, image.Height));

            bool isTooBig = edges.Width > MAXIMUM_WIDTH * press.Dpi / 96 || edges.Height > MAXIMUM_HEIGHT * press.Dpi / 96;
            if (isTooBig || !edges.Contains(point))
                return null;

            LocatedElement element = new LocatedElement { Bounds = edges, FoundBy = ElementFoundByEnum.APPLICATION };
            Cut cut = await CutAsync(image, element, press.Dpi, ct);
            if (cut.Text.Count(char.IsLetterOrDigit) < MINIMUM_LETTERS)
                return null;

            return cut;
        }

        private async Task<Cut> CutAsync(RawImage image, LocatedElement element, int dpi, CancellationToken ct)
        {
            RawImage crop = RawImageHelper.Crop(image, new Rectangle(0, 0, image.Width, image.Height), element.Bounds);
            string text = await ReadTextAsync(crop, dpi, ct);

            return new Cut(element, crop, text);
        }

        // Found before its action had a number.
        private static ClickedElementDto ForAction(ClickedElementDto found, int actionIndex)
        {
            return new ClickedElementDto
            {
                ActionIndex = actionIndex,
                X = found.X,
                Y = found.Y,
                Width = found.Width,
                Height = found.Height,
                Text = found.Text,
                FoundBy = found.FoundBy,
                Note = found.Note,
                Image = found.Image,
            };
        }

        // On one line, as a name is. An element OCR cannot read is kept, with no text.
        // Faint text on a small button often reads only at twice the size, so that is the second try.
        private async Task<string> ReadTextAsync(RawImage crop, int dpi, CancellationToken ct)
        {
            try
            {
                string read = await _ocrService.ReadAsync(crop, string.Empty, dpi, ct);
                if (string.IsNullOrWhiteSpace(read))
                {
                    RawImage enlarged = RawImageHelper.Enlarge(crop, 2);
                    read = await _ocrService.ReadAsync(enlarged, string.Empty, dpi, ct);
                }

                string[] words = read.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                return string.Join(' ', words);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Console.Error.WriteLine($"[ClickedElementFinder] Could not read the text on an element: {ex.Message}");
                return string.Empty;
            }
        }


        // ================================================================
        // Private types
        // ================================================================

        // An element cut out of the screenshot, and the text on it.
        private sealed record Cut(LocatedElement Element, RawImage Image, string Text);
    }
}
