using Core.Enums;
using Core.Ports;
using Platform.Windows.Native;
using SharpHook.Providers;
using SharpHook.Simulation;
using System.Drawing;

namespace Platform.Windows.Input
{
    /// <summary>
    /// The cursor through SendInput and GetCursorPos, the buttons and the wheel through SharpHook, and the
    /// wheel settings from the Windows mouse options.
    /// </summary>
    internal sealed class MousePlatform : IMousePlatform, IDisposable
    {
        private const string DID_NOT_MOVE = "The cursor did not move. The window in front is probably running as administrator.";

        // WHEEL_DELTA: one notch in Windows wheel units.
        private const short WHEEL_NOTCH = 120;

        private readonly IEventSimulator _simulator;

        public MousePlatform() : this(UioHookProvider.Instance)
        {
        }

        /// <summary>For a test, which takes the presses itself.</summary>
        public MousePlatform(IEventSimulationProvider provider)
        {
            _simulator = EventSimulator.Create("StepinFlow", provider);
        }


        // ================================================================
        // Public methods
        // ================================================================

        public Point CursorPosition()
        {
            return NativeCursor.CurrentPosition();
        }

        // Not through SharpHook: its absolute coordinates are DPI virtualized, and everything stored is in
        // physical pixels.
        public string? MoveCursor(int x, int y)
        {
            if (!NativeCursor.MoveCursor(x, y))
                return DID_NOT_MOVE;

            return null;
        }

        public void ButtonDown(CursorButtonTypeEnum button)
        {
            _simulator.SimulateMousePress(SharpHookMap.Button(button));
        }

        public void ButtonUp(CursorButtonTypeEnum button)
        {
            _simulator.SimulateMouseRelease(SharpHookMap.Button(button));
        }

        public void ScrollNotch(CursorScrollDirectionTypeEnum direction)
        {
            // SharpHook's sign: positive is up or left.
            short rotation = -WHEEL_NOTCH;
            if (direction == CursorScrollDirectionTypeEnum.UP || direction == CursorScrollDirectionTypeEnum.LEFT)
                rotation = WHEEL_NOTCH;

            _simulator.SimulateMouseWheel(rotation, SharpHookMap.Wheel(direction));
        }

        public uint ScrollPerNotch(bool isHorizontal)
        {
            return NativeWheel.ScrollPerNotch(isHorizontal);
        }

        // GetCursorPos and the hook always know where the cursor is.
        public void StartFollowingCursor()
        {
        }

        public void StopFollowingCursor()
        {
        }


        // ================================================================
        // Dispose
        // ================================================================
        public void Dispose()
        {
            _simulator.Dispose();
        }
    }
}
