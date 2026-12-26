using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace StratComm.Core;

internal static class Libc
{
    public const int ReadOnly = 0, WriteOnly = 1, ReadWrite = 2, NonBlock = 0x800, CloseOnExec = 0x80000;
    public const short PollIn = 1;
    public const int NotPermitted = 1, NoEntry = 2, Interrupted = 4, NoDeviceAddress = 6, AccessDenied = 13, NoDevice = 19;

    [StructLayout(LayoutKind.Sequential)]
    public struct PollItem
    {
        public int File;
        public short Events;
        public short Result;
    }

    [DllImport("libc", EntryPoint = "open", SetLastError = true)]
    private static extern int OpenFile([MarshalAs(UnmanagedType.LPUTF8Str)] string path, int flags);

    [DllImport("libc", EntryPoint = "read", SetLastError = true)]
    public static extern nint Read(SafeFileHandle file, byte[] buffer, nint size);

    [DllImport("libc", EntryPoint = "write", SetLastError = true)]
    public static extern nint Write(SafeFileHandle file, byte[] buffer, nint size);

    [DllImport("libc", EntryPoint = "poll", SetLastError = true)]
    public static extern int Poll([In, Out] PollItem[] items, nuint count, int timeout);

    [DllImport("libc", EntryPoint = "eventfd", SetLastError = true)]
    private static extern int CreateEvent(uint value, int flags);

    // ioctl takes variable arguments, which .NET cannot declare. A pointer-sized third argument is
    // passed the same way as a fixed one on x64 and on arm64 Linux.
    [DllImport("libc", EntryPoint = "ioctl", SetLastError = true)]
    public static extern int Control(SafeFileHandle file, nuint request, nint value);

    [DllImport("libc", EntryPoint = "ioctl", SetLastError = true)]
    public static extern int Control(SafeFileHandle file, nuint request, [In, Out] byte[] value);

    [DllImport("libc", EntryPoint = "realpath")]
    private static extern IntPtr ResolvePath([MarshalAs(UnmanagedType.LPUTF8Str)] string path, IntPtr buffer);

    [DllImport("libc", EntryPoint = "free")]
    private static extern void Free(IntPtr memory);

    /// <summary>The path with every link in it followed, or the path itself if there is no such file.</summary>
    public static string RealPath(string path)
    {
        var result = ResolvePath(path, IntPtr.Zero);
        if (result == IntPtr.Zero) return path;
        var real = Marshal.PtrToStringUTF8(result)!;
        Free(result);
        return real;
    }

    /// <summary>Opens a device. On failure the handle is invalid and the error is the C error number.</summary>
    public static SafeFileHandle Open(string path, int flags, out int error)
    {
        int file = OpenFile(path, flags | CloseOnExec);
        error = file < 0 ? Marshal.GetLastPInvokeError() : 0;
        return new SafeFileHandle(file, true);
    }

    public static SafeFileHandle NewEvent() => new(CreateEvent(0, NonBlock | CloseOnExec), true);

    /// <summary>Builds an ioctl number: direction is 1 to send, 2 to receive and 3 for both.</summary>
    public static nuint Code(uint direction, char type, uint number, int size) =>
        direction << 30 | (uint)size << 16 | (uint)type << 8 | number;
}
