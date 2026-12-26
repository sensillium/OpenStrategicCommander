using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace StratComm.Core;

internal enum HidOpenResult { Opened, NotFound, Denied }

/// <summary>An open Strategic Commander. Lights can be set from one thread while another waits for input.</summary>
internal interface IHidLink : IDisposable
{
    /// <summary>Waits for a report. False means the device has gone or the read was cancelled.</summary>
    bool Read(byte[] buffer, out int length);

    void CancelRead();

    /// <summary>Asks for the current state. The first byte selects the report.</summary>
    bool GetInput(byte[] report);

    bool SetFeature(byte[] report, out int error);
}

internal sealed class WindowsHidLink : IHidLink
{
    private const string HardwareId = "vid_045e&pid_0033";

    // Two handles: Windows serialises calls on one synchronous handle, so a light update
    // on the reading handle would wait until the next input report arrived.
    private readonly SafeFileHandle _read, _feature;

    private WindowsHidLink(SafeFileHandle read, SafeFileHandle feature) => (_read, _feature) = (read, feature);

    public static HidOpenResult TryOpen(out IHidLink? link)
    {
        link = null;
        Native.HidD_GetHidGuid(out var hid);
        if (Native.FindDevicePath(hid, HardwareId) is not { } path) return HidOpenResult.NotFound;

        var read = Native.CreateFile(path, Native.GenericRead, Native.ShareReadWrite, IntPtr.Zero, Native.OpenExisting, 0, IntPtr.Zero);
        var feature = Native.CreateFile(path, Native.GenericRead | Native.GenericWrite, Native.ShareReadWrite, IntPtr.Zero, Native.OpenExisting, 0, IntPtr.Zero);
        if (read.IsInvalid || feature.IsInvalid)
        {
            read.Dispose();
            feature.Dispose();
            return HidOpenResult.NotFound;
        }
        link = new WindowsHidLink(read, feature);
        return HidOpenResult.Opened;
    }

    public bool Read(byte[] buffer, out int length) => Native.ReadFile(_read, buffer, buffer.Length, out length, IntPtr.Zero);

    public void CancelRead()
    {
        if (!_read.IsClosed) Native.CancelIoEx(_read, IntPtr.Zero);
    }

    public bool GetInput(byte[] report) => Native.HidD_GetInputReport(_feature, report, report.Length);

    public bool SetFeature(byte[] report, out int error)
    {
        bool ok = Native.HidD_SetFeature(_feature, report, report.Length);
        error = Marshal.GetLastPInvokeError();
        return ok;
    }

    public void Dispose()
    {
        _read.Dispose();
        _feature.Dispose();
    }
}
