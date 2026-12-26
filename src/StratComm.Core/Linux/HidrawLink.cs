using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace StratComm.Core;

/// <summary>The device through the kernel's hidraw interface, which gives the same reports as Windows does.</summary>
internal sealed class HidrawLink : IHidLink
{
    private const string HardwareId = ":0000045E:00000033"; // after the bus number

    private readonly SafeFileHandle _file;
    private readonly SafeFileHandle _cancel = Libc.NewEvent();

    private HidrawLink(SafeFileHandle file) => _file = file;

    public static HidOpenResult TryOpen(out IHidLink? link)
    {
        link = null;
        if (FindDevice() is not { } path) return HidOpenResult.NotFound;
        var file = Libc.Open(path, Libc.ReadWrite | Libc.NonBlock, out int error);
        if (file.IsInvalid)
        {
            file.Dispose();
            return error is Libc.AccessDenied or Libc.NotPermitted ? HidOpenResult.Denied : HidOpenResult.NotFound;
        }
        link = new HidrawLink(file);
        return HidOpenResult.Opened;
    }

    private static string? FindDevice()
    {
        try
        {
            foreach (var entry in Directory.EnumerateDirectories("/sys/class/hidraw"))
            {
                try
                {
                    var id = File.ReadLines(Path.Combine(entry, "device/uevent")).FirstOrDefault(l => l.StartsWith("HID_ID="));
                    if (id?.EndsWith(HardwareId, StringComparison.OrdinalIgnoreCase) == true) return "/dev/" + Path.GetFileName(entry);
                }
                catch (IOException)
                {
                    // Another device was unplugged while its details were being read.
                }
            }
        }
        catch (DirectoryNotFoundException)
        {
            // No HID device of any kind is connected.
        }
        return null;
    }

    public bool Read(byte[] buffer, out int length)
    {
        length = 0;
        while (true)
        {
            Libc.PollItem[] items =
            [
                new() { File = (int)_file.DangerousGetHandle(), Events = Libc.PollIn },
                new() { File = (int)_cancel.DangerousGetHandle(), Events = Libc.PollIn },
            ];
            if (Libc.Poll(items, 2, -1) < 0)
            {
                if (Marshal.GetLastPInvokeError() == Libc.Interrupted) continue;
                return false;
            }
            if (items[1].Result != 0) return false;
            // Anything but data, such as an error or hang-up, means the device was unplugged.
            if ((items[0].Result & Libc.PollIn) == 0) return false;
            length = (int)Libc.Read(_file, buffer, buffer.Length);
            if (length > 0) return true;
            if (length < 0 && Marshal.GetLastPInvokeError() == Libc.Interrupted) continue;
            return false;
        }
    }

    public void CancelRead()
    {
        if (!_cancel.IsClosed) Libc.Write(_cancel, BitConverter.GetBytes(1UL), sizeof(ulong));
    }

    // HIDIOCGINPUT, in Linux 5.11 and later. Without it the state is known after the first change.
    public bool GetInput(byte[] report) => Libc.Control(_file, Libc.Code(3, 'H', 0x0A, report.Length), report) >= 0;

    // HIDIOCSFEATURE
    public bool SetFeature(byte[] report, out int error)
    {
        bool ok = Libc.Control(_file, Libc.Code(3, 'H', 0x06, report.Length), report) >= 0;
        error = Marshal.GetLastPInvokeError();
        return ok;
    }

    public void Dispose()
    {
        _file.Dispose();
        _cancel.Dispose();
    }
}
