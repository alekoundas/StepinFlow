using System.Globalization;

using Business.Recording.Models;
using Core.Enums;
using Core.Enums.Business;
using Core.Models.Business;
using Core.Models.Dtos;

namespace Business.Recording.ActionBuilder.Actions
{
    /// <summary>
    /// Handle any leftover keys: Enter, Tab, an arrow, an F-key, etc.
    /// </summary>
    internal static class KeyPressActionBuilder
    {
        // From here a key is said to be held: about where a keyboard starts to repeat it. By time, as
        // Linux tells no repeats.
        private const int HELD_FROM_MS = 500;


        // ================================================================
        // Public methods
        // ================================================================

        public static void Build(RecordedInput down, RecordingReader reader)
        {
            List<RecordedInput> inputs = reader.GetKeyLongPressInputs(down);

            // A key outside KeyCodeEnum that typed nothing is no step anything could press.
            if (down.KeyCode == KeyCodeEnum.Unknown)
            {
                reader.MarkAsHandled(inputs);
                return;
            }

            RecordedActionDto press = Pressed(inputs);
            reader.AddHandled(new HumanAction(press, inputs));
        }


        // ================================================================
        // Private methods
        // ================================================================

        // One press is what the tester did, and the repeats are part of it, never replayed.
        private static RecordedActionDto Pressed(IReadOnlyList<RecordedInput> inputs)
        {
            RecordedInput down = inputs[0];
            RecordedInput last = inputs[^1];
            KeyCodeEnum key = down.KeyCode ?? throw new ArgumentException("Unknown Key.", nameof(inputs));

            RecordedActionDto press = new RecordedActionDto
            {
                Kind = RecordedActionKindEnum.KEY_COMBINATION,
                WindowTitle = down.WindowTitle,
                Text = key.ToString(),
            };

            // Log how long was held: until its key-up, or its last repeat when the recording stopped first.
            TimeSpan heldFor = last.CreatedOn - down.CreatedOn;
            press.HoldMilliseconds = (int)Math.Round(heldFor.TotalMilliseconds);

            press.Summary = $"Pressed {press.Text}";
            if (press.HoldMilliseconds >= HELD_FROM_MS)
            {
                double seconds = Math.Round(press.HoldMilliseconds / 1000d, 1);
                press.Summary += $", held {seconds.ToString(CultureInfo.InvariantCulture)}s";
            }

            return press;
        }
    }
}
