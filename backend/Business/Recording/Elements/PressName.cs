using Core.Enums;
using Core.Models.Dtos;

namespace Business.Recording.Elements
{
    /// <summary>
    /// What a press is called, in Review and in the step it becomes, the first of these there is:
    /// its name as its application has it, when that names the thing itself rather than what it
    /// sits in; the words read on it - the whole line under the click first, where its rectangle is
    /// only a box around the click and cuts the words; what the local model called it; and last
    /// what it sits in.
    /// </summary>
    internal static class PressName
    {
        // What a press sits in rather than what was pressed: its name says where, not what.
        private static readonly HashSet<string> SURROUNDING_ROLES = ["", "dialog", "window", "document", "group", "list", "tool bar", "data grid", "table", "tree", "pane", "menu bar", "status bar", "title bar", "custom"];

        /// <summary>Empty when nothing names it.</summary>
        public static string Of(int actionIndex, RecordingResultDto recording)
        {
            PressedElementDto? pressed = recording.PressedElements.FirstOrDefault(x => x.ActionIndex == actionIndex);
            if (pressed != null && pressed.Name.Length > 0 && !SURROUNDING_ROLES.Contains(pressed.Role))
                return pressed.Name;

            ClickedElementDto? element = recording.ClickedElements.FirstOrDefault(x => x.ActionIndex == actionIndex);
            string read = element?.Text ?? string.Empty;
            string line = element?.LineText ?? string.Empty;

            if (element?.FoundBy == ElementFoundByEnum.FALLBACK && line.Length > 0)
                return line;

            if (read.Length > 0)
                return read;

            if (line.Length > 0)
                return line;

            string seen = recording.ScreenDescriptions.FirstOrDefault(x => x.ActionIndex == actionIndex)?.Element ?? string.Empty;
            if (seen.Length > 0)
                return seen;

            return pressed?.Name ?? string.Empty;
        }
    }
}
