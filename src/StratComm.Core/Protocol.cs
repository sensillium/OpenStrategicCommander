namespace StratComm.Core;

/// <summary>Buttons that can be given a key. Values match the bits in <see cref="DeviceState.Pressed"/>.</summary>
[Flags]
public enum DeviceButton
{
    None = 0,
    Button1 = 0x001,
    Button2 = 0x002,
    Button3 = 0x004,
    Button4 = 0x008,
    Button5 = 0x010,
    Button6 = 0x020,
    Plus = 0x040,
    Minus = 0x080,
    Record = 0x100,

    // Not real buttons: tilt and twist count as these when they are set to send keys.
    TiltUp = 0x200,
    TiltDown = 0x400,
    TiltLeft = 0x800,
    TiltRight = 0x1000,
    TwistLeft = 0x2000,
    TwistRight = 0x4000,
}

[Flags]
public enum ShiftKeys
{
    None = 0,
    Shift1 = 1,
    Shift2 = 2,
    Shift3 = 4,
}

/// <summary>The switch position (1-3) plus the Shift buttons held: selects which set of keys is active.</summary>
public readonly record struct Layer(int Switch, ShiftKeys Shift);

/// <summary>One decoded input report. Axes run from -512 to 511 and rest at 0.</summary>
public readonly record struct DeviceState(int X, int Y, int Twist, DeviceButton Pressed, Layer Layer)
{
    public const int ReportLength = 7;
    public const byte ReportId = 1;

    public static readonly DeviceState Idle = new(0, 0, 0, DeviceButton.None, new Layer(1, ShiftKeys.None));

    public static bool TryParse(ReadOnlySpan<byte> report, out DeviceState state)
    {
        state = Idle;
        if (report.Length != ReportLength || report[0] != ReportId) return false;

        int x = SignExtend10((report[2] & 0x03) << 8 | report[1]);
        int y = SignExtend10((report[3] & 0x0F) << 6 | report[2] >> 2);
        int twist = SignExtend10((report[4] & 0x3F) << 4 | report[3] >> 4);
        var pressed = (DeviceButton)(report[5] | (report[6] & 0x08) << 5);
        int position = (report[6] & 0x30) switch { 0x30 => 1, 0x20 => 2, _ => 3 };
        state = new DeviceState(x, y, twist, pressed, new Layer(position, (ShiftKeys)(report[6] & 0x07)));
        return true;
    }

    private static int SignExtend10(int value) => value << 22 >> 22;
}

public enum Led { Button1, Button2, Button3, Button4, Button5, Button6, Record }

public enum LedMode { Off, On, Blink }

/// <summary>State of all seven lights. Each light has an "on" bit followed by a "blink" bit.</summary>
public readonly record struct LedState(ushort Bits)
{
    public const byte ReportId = 1;

    public LedState With(Led led, LedMode mode)
    {
        int shift = (int)led * 2;
        // Only one of the two bits may be set: the device rejects "on" and "blink" together.
        int bits = mode switch { LedMode.On => 1, LedMode.Blink => 2, _ => 0 };
        return new LedState((ushort)(Bits & ~(3 << shift) | bits << shift));
    }

    public byte[] ToFeatureReport() => [ReportId, (byte)Bits, (byte)(Bits >> 8)];
}
