using Business.Recording.Models.Session;
using Core.Models.Business;
using Core.Models.Dtos;

namespace Business.Recording.Elements
{
    internal interface IClickedElementFinder
    {
        /// <summary>
        /// The element each click, drag and gesture of a stopped recording hit. Seconds per click on
        /// the cpu, so it is never done while recording. A press found already, while the recording
        /// was paused to ask about it, is taken as it was found. pressedOf is what a press's application
        /// said it landed on. onProgress is told the clicks done and the clicks there are. The detector
        /// is let go after.
        /// </summary>
        Task<IReadOnlyList<ClickedElementDto>> FindAsync(
            IReadOnlyList<RecordedActionDto> actions,
            Func<int, RecordedPress?> pressOf,
            Func<int, AccessibleElement?> pressedOf,
            IReadOnlyDictionary<int, ClickedElementDto> foundByPress,
            Action<int, int> onProgress,
            CancellationToken ct = default);

        /// <summary>
        /// What one press hit, at a point on the screen, while the recording is paused at it. pressed is
        /// what its application said it landed on. The detector stays loaded for the next, and the
        /// stop's finding lets it go. Null when the point is outside the press's screenshot.
        /// </summary>
        Task<ClickedElementDto?> FindAtAsync(RecordedPress press, int screenX, int screenY, AccessibleElement? pressed, CancellationToken ct = default);

        /// <summary>Lets the detector go, for a recording discarded with it loaded.</summary>
        void Unload();
    }
}
