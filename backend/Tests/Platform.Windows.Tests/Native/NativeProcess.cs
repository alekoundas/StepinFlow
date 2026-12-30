using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.AccessControl;

namespace Platform.Windows.Tests.Native
{
    /// <summary>What a program lets others do to it, which .NET has no call for.</summary>
    internal static class NativeProcess
    {
        private const uint DACL_SECURITY_INFORMATION = 0x00000004;

        // No one may end it (PROCESS_TERMINATE is 1), and anyone may ask about it.
        private const string NOT_TO_BE_ENDED = "D:(D;;0x1;;;WD)(A;;GA;;;WD)";

        [DllImport("advapi32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetKernelObjectSecurity(SafeHandle handle, uint information, byte[] descriptor);

        /// <summary>
        /// Has it refuse to be ended, as an elevated program does. The handle of who started it was given
        /// before, and still ends it.
        /// </summary>
        public static void RefuseToEnd(SafeHandle process)
        {
            RawSecurityDescriptor descriptor = new RawSecurityDescriptor(NOT_TO_BE_ENDED);
            byte[] bytes = new byte[descriptor.BinaryLength];
            descriptor.GetBinaryForm(bytes, 0);

            if (!SetKernelObjectSecurity(process, DACL_SECURITY_INFORMATION, bytes))
                throw new Win32Exception();
        }
    }
}
