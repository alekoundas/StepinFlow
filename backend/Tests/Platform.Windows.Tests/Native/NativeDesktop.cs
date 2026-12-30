using System.Runtime.InteropServices;

namespace Platform.Windows.Tests.Native
{
    /// <summary>A desktop beside the person's, and the threads on it, which .NET has no calls for.</summary>
    internal static class NativeDesktop
    {
        private const uint GENERIC_ALL = 0x10000000;
        private const uint WM_QUIT = 0x0012;
        private const int UOI_IO = 6;

        [DllImport("user32.dll", EntryPoint = "CreateDesktopW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateDesktop(string name, IntPtr device, IntPtr mode, uint flags, uint access, IntPtr security);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetThreadDesktop(IntPtr desktop);

        [DllImport("user32.dll")]
        private static extern IntPtr GetThreadDesktop(uint threadId);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CloseDesktop(IntPtr desktop);

        [DllImport("user32.dll", EntryPoint = "PostThreadMessageW")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool PostThreadMessage(uint threadId, uint message, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();

        [DllImport("imm32.dll", EntryPoint = "ImmDisableIME")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DisableInputMethods(uint threadId);

        [DllImport("user32.dll", EntryPoint = "GetUserObjectInformationW")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetUserObjectInformation(IntPtr handle, int index, out int value, int length, IntPtr lengthNeeded);


        // ================================================================
        // Public methods
        // ================================================================

        /// <summary>Zero where this session may not make one.</summary>
        public static IntPtr Create(string name)
        {
            return CreateDesktop(name, IntPtr.Zero, IntPtr.Zero, 0, GENERIC_ALL, IntPtr.Zero);
        }

        /// <summary>Puts the calling thread on it. Refused once the thread has a window.</summary>
        public static bool Enter(IntPtr desktop)
        {
            return SetThreadDesktop(desktop) && GetThreadDesktop(GetCurrentThreadId()) == desktop;
        }

        /// <summary>
        /// Takes Windows' input methods from the calling thread, before its first window.
        /// On a desktop nobody sees they hold up a window for seconds as it opens, or for good as it closes.
        /// </summary>
        public static void LeaveOutInputMethods()
        {
            DisableInputMethods(0);
        }

        /// <summary>Refused while a thread is on it.</summary>
        public static bool Close(IntPtr desktop)
        {
            return CloseDesktop(desktop);
        }

        /// <summary>Whether the calling thread's is the one the person sees, which it is not while the PC is locked.</summary>
        public static bool IsShown()
        {
            return GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()), UOI_IO, out int isShown, sizeof(int), IntPtr.Zero) && isShown != 0;
        }

        public static uint CurrentThread()
        {
            return GetCurrentThreadId();
        }

        /// <summary>Ends a thread's message loop, and does nothing to one that has ended.</summary>
        public static void EndMessageLoop(uint threadId)
        {
            PostThreadMessage(threadId, WM_QUIT, IntPtr.Zero, IntPtr.Zero);
        }
    }
}
