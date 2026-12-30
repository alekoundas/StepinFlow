using System.Runtime.InteropServices;

namespace Platform.Linux.Tests.Native
{
    /// <summary>
    /// libfake-monitor, the C library beside the tests: a monitor that the desktop shares through PipeWire
    /// (fake-monitor.c, whose comments these calls keep to).
    /// </summary>
    internal static class NativeFakeMonitor
    {
        private const string LIBRARY = "fake-monitor";

        [DllImport(LIBRARY, EntryPoint = "fake_monitor_open", CharSet = CharSet.Ansi, BestFitMapping = false, ThrowOnUnmappableChar = true)]
        public static extern nint Open(string socket, uint format, int width, int height, bool isBare);

        [DllImport(LIBRARY, EntryPoint = "fake_monitor_node")]
        public static extern uint Node(nint monitor);

        [DllImport(LIBRARY, EntryPoint = "fake_monitor_show")]
        public static extern void Show(nint monitor, byte[] pixels, int width, int height);

        [DllImport(LIBRARY, EntryPoint = "fake_monitor_set_part")]
        public static extern void SetPart(nint monitor, int x, int y, int width, int height);

        [DllImport(LIBRARY, EntryPoint = "fake_monitor_set_flaw")]
        public static extern void SetFlaw(nint monitor, int flaw);

        [DllImport(LIBRARY, EntryPoint = "fake_monitor_set_silent")]
        public static extern void SetSilent(nint monitor, bool isSilent);

        [DllImport(LIBRARY, EntryPoint = "fake_monitor_move_pointer")]
        public static extern void MovePointer(nint monitor, bool isOver, int x, int y);

        [DllImport(LIBRARY, EntryPoint = "fake_monitor_is_watched")]
        public static extern bool IsWatched(nint monitor);

        [DllImport(LIBRARY, EntryPoint = "fake_monitor_max_fps")]
        public static extern int MaxFps(nint monitor);

        [DllImport(LIBRARY, EntryPoint = "fake_monitor_refuse", CharSet = CharSet.Ansi, BestFitMapping = false, ThrowOnUnmappableChar = true)]
        public static extern void Refuse(nint monitor, string why);

        [DllImport(LIBRARY, EntryPoint = "fake_monitor_cut_off")]
        public static extern void CutOff(nint monitor);

        [DllImport(LIBRARY, EntryPoint = "fake_monitor_hold_up")]
        public static extern void HoldUp(nint screen);

        [DllImport(LIBRARY, EntryPoint = "fake_monitor_let_go")]
        public static extern void LetGo(nint screen);

        [DllImport(LIBRARY, EntryPoint = "fake_monitor_close")]
        public static extern void Close(nint monitor);
    }
}
