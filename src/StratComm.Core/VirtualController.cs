using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace StratComm.Core;

[Flags]
public enum PadButtons : ushort
{
    None = 0,
    Start = 0x0010,
    Back = 0x0020,
    LeftStick = 0x0040,
    RightStick = 0x0080,
    LeftShoulder = 0x0100,
    RightShoulder = 0x0200,
    A = 0x1000,
    B = 0x2000,
    X = 0x4000,
    Y = 0x8000,
}

/// <summary>An Xbox 360 controller report. The layout is fixed by the driver.</summary>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct PadReport(
    PadButtons Buttons, byte LeftTrigger, byte RightTrigger, short LeftX, short LeftY, short RightX, short RightY)
{
    /// <summary>
    /// Tilt is the left stick and twist is the right stick's X axis. Shift 1 and 2 are the triggers.
    /// Only buttons in <paramref name="buttons"/> are included, so those that send a key can be left out.
    /// </summary>
    public static PadReport From(DeviceState state, DeviceButton buttons, TiltSettings tilt, TwistSettings twist)
    {
        var pad = PadButtons.None;
        if (buttons.HasFlag(DeviceButton.Button1)) pad |= PadButtons.A;
        if (buttons.HasFlag(DeviceButton.Button2)) pad |= PadButtons.B;
        if (buttons.HasFlag(DeviceButton.Button3)) pad |= PadButtons.X;
        if (buttons.HasFlag(DeviceButton.Button4)) pad |= PadButtons.Y;
        if (buttons.HasFlag(DeviceButton.Button5)) pad |= PadButtons.LeftShoulder;
        if (buttons.HasFlag(DeviceButton.Button6)) pad |= PadButtons.RightShoulder;
        if (buttons.HasFlag(DeviceButton.Plus)) pad |= PadButtons.Start;
        if (buttons.HasFlag(DeviceButton.Minus)) pad |= PadButtons.Back;
        if (buttons.HasFlag(DeviceButton.Record)) pad |= PadButtons.RightStick;
        var shift = state.Layer.Shift;
        if (shift.HasFlag(ShiftKeys.Shift3)) pad |= PadButtons.LeftStick;

        var left = (X: (short)0, Y: (short)0);
        if (tilt.Output == AxisOutput.Controller)
        {
            var (x, y) = AxisMath.Orient(state, tilt);
            left = AxisMath.Stick(x, y, tilt.DeadZone);
        }
        short right = twist.Output == AxisOutput.Controller ? AxisMath.Stick(AxisMath.Orient(state, twist), 0, twist.DeadZone).X : (short)0;

        return new PadReport(
            pad,
            shift.HasFlag(ShiftKeys.Shift1) ? (byte)255 : (byte)0,
            shift.HasFlag(ShiftKeys.Shift2) ? (byte)255 : (byte)0,
            left.X,
            left.Y,
            right,
            0);
    }
}

/// <summary>
/// A virtual Xbox 360 controller made by the ViGEmBus driver, which other software such as Sunshine installs.
/// Windows removes the controller when this object is disposed or the app ends.
/// </summary>
public sealed class VirtualController : IDisposable
{
    private static readonly Guid BusInterface = new("96E42B22-F5E9-42F8-B043-ED0F932F014F");
    private const int MaxSerial = 64;

    private readonly SafeFileHandle _bus;
    private readonly uint _serial;

    private VirtualController(SafeFileHandle bus, uint serial) => (_bus, _serial) = (bus, serial);

    /// <summary>Plugs in a controller, or returns null with the reason.</summary>
    public static VirtualController? TryCreate(out string? error)
    {
        if (Native.FindDevicePath(BusInterface, null) is not { } path)
        {
            error = "The ViGEmBus driver is not installed.";
            return null;
        }
        var bus = Native.CreateFile(path, Native.GenericRead | Native.GenericWrite, Native.ShareReadWrite, IntPtr.Zero, Native.OpenExisting, 0, IntPtr.Zero);
        if (bus.IsInvalid)
        {
            error = $"The ViGEmBus driver could not be opened (error {Marshal.GetLastPInvokeError()}).";
            bus.Dispose();
            return null;
        }

        uint[] version = [8, 1];
        if (!Control(bus, 0x803, version))
        {
            error = "This version of the ViGEmBus driver is not supported.";
            bus.Dispose();
            return null;
        }
        // Serial numbers are shared with other programs, so take the first free one.
        for (uint serial = 1; serial <= MaxSerial; serial++)
        {
            uint[] plugIn = [16, serial, 0, 0x028E_045E]; // type 0 is an Xbox 360 controller, then its USB ID
            if (!Control(bus, 0x801, plugIn)) continue;
            uint[] ready = [8, serial];
            Control(bus, 0x804, ready);
            error = null;
            return new VirtualController(bus, serial);
        }
        error = $"Windows did not accept a new controller (error {Marshal.GetLastPInvokeError()}).";
        bus.Dispose();
        return null;
    }

    public bool Submit(PadReport report)
    {
        var request = new Native.PadRequest { Size = (uint)Marshal.SizeOf<Native.PadRequest>(), Serial = _serial, Report = report };
        return Native.DeviceIoControl(_bus, Code(0xA02), ref request, (int)request.Size, IntPtr.Zero, 0, out _, IntPtr.Zero);
    }

    public void Dispose()
    {
        if (_bus.IsClosed) return;
        uint[] unplug = [8, _serial];
        Control(_bus, 0x802, unplug);
        _bus.Dispose();
    }

    private static bool Control(SafeFileHandle bus, uint function, uint[] request) =>
        Native.DeviceIoControl(bus, Code(function), request, request.Length * sizeof(uint), IntPtr.Zero, 0, out _, IntPtr.Zero);

    private static uint Code(uint function) => 0x2A8000 | function << 2;
}
