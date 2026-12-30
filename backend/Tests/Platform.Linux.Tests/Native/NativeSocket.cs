using Microsoft.Win32.SafeHandles;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace Platform.Linux.Tests.Native
{
    /// <summary>Sends an open file beside a message, which .NET's own sockets cannot.</summary>
    internal static class NativeSocket
    {
        private const int SOL_SOCKET = 1;
        private const int SCM_RIGHTS = 1;

        [DllImport("libc")]
        private static extern nint sendmsg(int socket, ref MessageHeader message, int flags);

        /// <summary>False where the other side has left.</summary>
        public static bool Send(Socket socket, byte[] message, SafeFileHandle file)
        {
            GCHandle bytes = GCHandle.Alloc(message, GCHandleType.Pinned);
            MessagePart[] parts = [new MessagePart { Start = bytes.AddrOfPinnedObject(), Length = message.Length }];
            GCHandle pinnedParts = GCHandle.Alloc(parts, GCHandleType.Pinned);

            // The length is what it holds, without the bytes that fill it up to a multiple of eight.
            int size = Marshal.SizeOf<FileMessage>();
            int filled = size - sizeof(int);
            FileMessage[] files = [new FileMessage { Length = filled, Level = SOL_SOCKET, Type = SCM_RIGHTS, File = (int)file.DangerousGetHandle() }];
            GCHandle pinnedFiles = GCHandle.Alloc(files, GCHandleType.Pinned);

            try
            {
                MessageHeader header = new MessageHeader
                {
                    Parts = pinnedParts.AddrOfPinnedObject(),
                    PartCount = parts.Length,
                    Files = pinnedFiles.AddrOfPinnedObject(),
                    FilesLength = size,
                };
                return sendmsg((int)socket.Handle, ref header, 0) == message.Length;
            }
            finally
            {
                pinnedFiles.Free();
                pinnedParts.Free();
                bytes.Free();
            }
        }


        //==================================================
        // Structs
        //==================================================

        // msghdr
        [StructLayout(LayoutKind.Sequential)]
        private struct MessageHeader
        {
            public nint Name;
            public int NameLength;
            public nint Parts;
            public nint PartCount;
            public nint Files;
            public nint FilesLength;
            public int Flags;
        }

        // iovec
        [StructLayout(LayoutKind.Sequential)]
        private struct MessagePart
        {
            public nint Start;
            public nint Length;
        }

        // cmsghdr and the one descriptor after it
        [StructLayout(LayoutKind.Sequential)]
        private struct FileMessage
        {
            public nint Length;
            public int Level;
            public int Type;
            public int File;
        }
    }
}
