using System.Drawing;

using Core.Enums;
using Core.Enums.Business;
using Core.Ports;

namespace Business.Tests.Fakes
{
    /// <summary>The mouse and keyboard as a list of what they were told to do, one line each.</summary>
    public sealed class FakeInputSimulatorService : IInputSimulatorService
    {
        public List<string> Actions { get; } = new List<string>();
        public Point Position { get; set; }

        // False is a cursor that would not move - an elevated window in front.
        public bool CursorMoves { get; set; } = true;

        public bool MoveCursor(int x, int y)
        {
            Actions.Add($"move {x},{y}");

            if (CursorMoves)
                Position = new Point(x, y);

            return CursorMoves;
        }

        public Point CursorPosition()
        {
            return Position;
        }

        public void SimulateMouseClick(int x, int y, CursorButtonTypeEnum button)
        {
            Actions.Add($"click {x},{y} {button}");
        }

        public void SimulateMouseDoubleClick(int x, int y, CursorButtonTypeEnum button)
        {
            Actions.Add($"double click {x},{y} {button}");
        }

        public void SimulateMouseDown(int x, int y, CursorButtonTypeEnum button)
        {
            Actions.Add($"down {x},{y} {button}");
        }

        public void SimulateMouseUp(int x, int y, CursorButtonTypeEnum button)
        {
            Actions.Add($"up {x},{y} {button}");
        }

        public void SimulateMouseScroll(int x, int y, CursorScrollDirectionTypeEnum direction, int notches, CancellationToken ct)
        {
            Actions.Add($"scroll {x},{y} {direction} {notches}");
        }

        public void SimulateMouseDrag(int fromX, int fromY, int toX, int toY, CursorButtonTypeEnum button)
        {
            Actions.Add($"drag {fromX},{fromY} to {toX},{toY} {button}");
        }

        // Why the keyboard types nothing, as on a Linux desktop whose active layout lacks a character. Null types.
        public string? CannotType { get; set; }

        public string? SimulateKeyboard(string text, CancellationToken ct)
        {
            if (CannotType == null)
                Actions.Add($"type {text}");

            return CannotType;
        }

        public void SimulateKeyPress(KeyCodeEnum key)
        {
            Actions.Add($"press {key}");
        }

        // What a combination does to the window in front - closes its tab, say.
        public Action? OnCombination { get; set; }

        public void SimulateKeyCombination(IReadOnlyList<KeyCodeEnum> modifiers, KeyCodeEnum key)
        {
            Actions.Add($"press {string.Join("+", modifiers.Append(key))}");
            OnCombination?.Invoke();
        }

        public void SimulateKeysDown(IReadOnlyList<KeyCodeEnum> keys)
        {
            Actions.Add($"hold {string.Join("+", keys)}");
        }

        public void SimulateKeysUp(IReadOnlyList<KeyCodeEnum> keys)
        {
            Actions.Add($"release {string.Join("+", keys)}");
        }

        public void ReleaseHeld()
        {
            Actions.Add("release everything held");
        }
    }
}
