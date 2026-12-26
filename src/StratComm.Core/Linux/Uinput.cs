using System.Buffers.Binary;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace StratComm.Core;

/// <summary>
/// A virtual input device made by the kernel's uinput driver. It works the same under Wayland and X11.
/// The kernel removes it, and releases anything held, when this object is disposed or the app ends.
/// </summary>
internal sealed class UinputDevice : IDisposable
{
    public const ushort Sync = 0, Key = 1, Axis = 3;

    private const string DevicePath = "/dev/uinput";
    private const int EventSize = 24; // struct input_event on 64-bit systems: 16 bytes of time, then type, code and value

    public readonly record struct Range(ushort Axis, int Minimum, int Maximum, int Fuzz = 0, int Flat = 0);

    private readonly SafeFileHandle _file;
    private byte[] _buffer = new byte[EventSize * 32];
    private int _used;

    private UinputDevice(SafeFileHandle file) => _file = file;

    public static UinputDevice? TryCreate(string name, ushort vendor, ushort product, ushort version,
        IEnumerable<ushort> keys, IReadOnlyList<Range> axes, out string? error)
    {
        var file = Libc.Open(DevicePath, Libc.WriteOnly | Libc.NonBlock, out int code);
        if (file.IsInvalid)
        {
            file.Dispose();
            error = code switch
            {
                Libc.AccessDenied or Libc.NotPermitted => $"You do not have permission to use {DevicePath}. Run packaging/linux/install.sh to set it up.",
                Libc.NoEntry or Libc.NoDevice or Libc.NoDeviceAddress => "The uinput kernel module is not loaded. Run packaging/linux/install.sh to set it up.",
                _ => $"{DevicePath} could not be opened (error {code}).",
            };
            return null;
        }

        bool ok = Set(100, Key); // UI_SET_EVBIT
        foreach (var key in keys) ok &= Set(101, key); // UI_SET_KEYBIT
        if (axes.Count > 0) ok &= Set(100, Axis);
        foreach (var axis in axes)
        {
            // struct uinput_abs_setup: the axis, padding, then value, minimum, maximum, fuzz, flat and resolution.
            var setup = new byte[28];
            BinaryPrimitives.WriteUInt16LittleEndian(setup, axis.Axis);
            int[] values = [0, axis.Minimum, axis.Maximum, axis.Fuzz, axis.Flat, 0];
            for (int i = 0; i < values.Length; i++) BinaryPrimitives.WriteInt32LittleEndian(setup.AsSpan(4 + i * 4), values[i]);
            ok &= Set(103, axis.Axis) // UI_SET_ABSBIT
                && Libc.Control(file, Libc.Code(1, 'U', 4, setup.Length), setup) >= 0; // UI_ABS_SETUP
        }

        // struct uinput_setup: bus, vendor, product, version, an 80-byte name, then the number of force feedback effects.
        var identity = new byte[92];
        BinaryPrimitives.WriteUInt16LittleEndian(identity, 3); // USB
        BinaryPrimitives.WriteUInt16LittleEndian(identity.AsSpan(2), vendor);
        BinaryPrimitives.WriteUInt16LittleEndian(identity.AsSpan(4), product);
        BinaryPrimitives.WriteUInt16LittleEndian(identity.AsSpan(6), version);
        Encoding.ASCII.GetBytes(name, identity.AsSpan(8, 79));
        ok = ok && Libc.Control(file, Libc.Code(1, 'U', 3, identity.Length), identity) >= 0 // UI_DEV_SETUP
            && Libc.Control(file, Libc.Code(0, 'U', 1, 0), 0) >= 0; // UI_DEV_CREATE
        if (!ok)
        {
            error = $"Linux did not accept the virtual device (error {Marshal.GetLastPInvokeError()}).";
            file.Dispose();
            return null;
        }
        error = null;
        return new UinputDevice(file);

        bool Set(uint number, nint value) => Libc.Control(file, Libc.Code(1, 'U', number, sizeof(int)), value) >= 0;
    }

    public void Add(ushort type, ushort code, int value)
    {
        if (_used + EventSize > _buffer.Length) Array.Resize(ref _buffer, _buffer.Length * 2);
        var item = _buffer.AsSpan(_used, EventSize);
        item.Clear(); // the kernel fills in the time
        BinaryPrimitives.WriteUInt16LittleEndian(item[16..], type);
        BinaryPrimitives.WriteUInt16LittleEndian(item[18..], code);
        BinaryPrimitives.WriteInt32LittleEndian(item[20..], value);
        _used += EventSize;
    }

    /// <summary>Marks the end of changes that happen at the same moment.</summary>
    public void AddSync() => Add(Sync, 0, 0);

    public bool Flush()
    {
        int size = _used;
        _used = 0;
        if (size == 0 || Libc.Write(_file, _buffer, size) == size) return true;
        Trace.WriteLine($"Writing to uinput failed: {Marshal.GetLastPInvokeError()}");
        return false;
    }

    public void Dispose() => _file.Dispose();
}

/// <summary>Sends keys through a virtual keyboard.</summary>
public sealed class UinputKeySender : IKeySender, IDisposable
{
    private readonly Lock _gate = new();
    private UinputDevice? _keyboard;
    private bool _disposed;

    /// <summary>
    /// Makes the keyboard, or returns the reason it could not. Can be called again, so the app picks up
    /// a permission that was granted after it started.
    /// </summary>
    public string? Open()
    {
        lock (_gate)
        {
            if (_keyboard is not null || _disposed) return null;
            _keyboard = UinputDevice.TryCreate("Strategic Commander keyboard", 0x045E, 0x0033, 1, LinuxKeys.All, [], out var error);
            return error;
        }
    }

    public void Send(IReadOnlyList<(KeyCode Key, bool Down)> events)
    {
        lock (_gate)
        {
            if (_keyboard is null) return;
            foreach (var (key, down) in events)
            {
                if (LinuxKeys.ToLinux(key) is not { } code) continue;
                _keyboard.Add(UinputDevice.Key, code, down ? 1 : 0);
                _keyboard.AddSync(); // one at a time, so a modifier always arrives before its key
            }
            _keyboard.Flush();
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            _keyboard?.Dispose();
            _keyboard = null;
        }
    }
}

/// <summary>A virtual Xbox 360 controller with the same buttons, axes and ID as the kernel's own driver gives a real one.</summary>
public sealed class UinputController : IDisposable
{
    private const ushort AbsX = 0, AbsY = 1, AbsZ = 2, AbsRx = 3, AbsRy = 4, AbsRz = 5, HatX = 16, HatY = 17;
    private const ushort Guide = 0x13C;

    private static readonly (PadButtons Button, ushort Code)[] Buttons =
    [
        (PadButtons.A, 0x130), (PadButtons.B, 0x131), (PadButtons.X, 0x133), (PadButtons.Y, 0x134),
        (PadButtons.LeftShoulder, 0x136), (PadButtons.RightShoulder, 0x137),
        (PadButtons.Back, 0x13A), (PadButtons.Start, 0x13B),
        (PadButtons.LeftStick, 0x13D), (PadButtons.RightStick, 0x13E),
    ];

    private readonly UinputDevice _device;

    private UinputController(UinputDevice device) => _device = device;

    public static UinputController? TryCreate(out string? error)
    {
        UinputDevice.Range[] axes =
        [
            new(AbsX, -32768, 32767, 16, 128), new(AbsY, -32768, 32767, 16, 128),
            new(AbsRx, -32768, 32767, 16, 128), new(AbsRy, -32768, 32767, 16, 128),
            new(AbsZ, 0, 255), new(AbsRz, 0, 255), new(HatX, -1, 1), new(HatY, -1, 1),
        ];
        // Unused parts of a real controller are included, because games recognise it by the whole set.
        var device = UinputDevice.TryCreate("Microsoft X-Box 360 pad", 0x045E, 0x028E, 0x0110, Buttons.Select(b => b.Code).Append(Guide), axes, out error);
        return device is null ? null : new UinputController(device);
    }

    public bool Submit(PadReport report)
    {
        // The kernel passes on only what has changed.
        foreach (var (button, code) in Buttons) _device.Add(UinputDevice.Key, code, (report.Buttons & button) != 0 ? 1 : 0);
        _device.Add(UinputDevice.Axis, AbsX, report.LeftX);
        _device.Add(UinputDevice.Axis, AbsY, Down(report.LeftY));
        _device.Add(UinputDevice.Axis, AbsRx, report.RightX);
        _device.Add(UinputDevice.Axis, AbsRy, Down(report.RightY));
        _device.Add(UinputDevice.Axis, AbsZ, report.LeftTrigger);
        _device.Add(UinputDevice.Axis, AbsRz, report.RightTrigger);
        _device.AddSync();
        return _device.Flush();

        // Linux counts down as positive, the opposite of Windows.
        static int Down(short up) => Math.Min(-up, short.MaxValue);
    }

    public void Dispose() => _device.Dispose();
}
