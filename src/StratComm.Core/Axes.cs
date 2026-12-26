namespace StratComm.Core;

public enum AxisOutput { Controller, Keys, Off }

/// <summary>What tilting the top does. The dead zone uses device units, from 0 to 511.</summary>
public sealed record TiltSettings(
    AxisOutput Output = AxisOutput.Controller,
    int DeadZone = AxisMath.DefaultDeadZone,
    bool ReverseX = false,
    bool ReverseY = false,
    KeyChord? Up = null,
    KeyChord? Down = null,
    KeyChord? Left = null,
    KeyChord? Right = null);

/// <summary>What twisting the top does.</summary>
public sealed record TwistSettings(
    AxisOutput Output = AxisOutput.Controller,
    int DeadZone = AxisMath.DefaultDeadZone,
    bool Reverse = false,
    KeyChord? Left = null,
    KeyChord? Right = null);

public static class AxisMath
{
    public const int Max = 511;
    public const int DefaultDeadZone = 50;

    // A direction lets go slightly later than it takes hold, so a hand resting on the edge does not make keys chatter.
    private const int ReleaseMargin = 16;
    private const double PressShare = 0.42, ReleaseShare = 0.34; // either side of sin(22.5 degrees), for eight directions

    /// <summary>Tilt with X to the right and Y away from the user, both positive.</summary>
    public static (int X, int Y) Orient(DeviceState state, TiltSettings tilt) =>
        (tilt.ReverseX ? -state.X : state.X, tilt.ReverseY ? state.Y : -state.Y);

    public static int Orient(DeviceState state, TwistSettings twist) => twist.Reverse ? -state.Twist : state.Twist;

    /// <summary>The tilt and twist directions that count as pressed, given those already held.</summary>
    public static DeviceButton Directions(DeviceState state, TiltSettings tilt, TwistSettings twist, DeviceButton held)
    {
        var result = DeviceButton.None;
        if (tilt.Output == AxisOutput.Keys)
        {
            var (x, y) = Orient(state, tilt);
            const DeviceButton any = DeviceButton.TiltUp | DeviceButton.TiltDown | DeviceButton.TiltLeft | DeviceButton.TiltRight;
            double size = Math.Sqrt(x * x + y * y);
            if (Beyond(size, tilt.DeadZone, (held & any) != 0))
            {
                Add(DeviceButton.TiltRight, x);
                Add(DeviceButton.TiltLeft, -x);
                Add(DeviceButton.TiltUp, y);
                Add(DeviceButton.TiltDown, -y);
            }

            void Add(DeviceButton direction, int amount)
            {
                if (amount > size * ((held & direction) != 0 ? ReleaseShare : PressShare)) result |= direction;
            }
        }
        if (twist.Output == AxisOutput.Keys)
        {
            int angle = Orient(state, twist);
            if (angle > 0 && Beyond(angle, twist.DeadZone, held.HasFlag(DeviceButton.TwistRight))) result |= DeviceButton.TwistRight;
            if (angle < 0 && Beyond(-angle, twist.DeadZone, held.HasFlag(DeviceButton.TwistLeft))) result |= DeviceButton.TwistLeft;
        }
        return result;
    }

    /// <summary>Stick position from tilt. Movement starts from zero at the edge of the dead zone.</summary>
    public static (short X, short Y) Stick(int x, int y, int deadZone)
    {
        double size = Math.Sqrt((double)x * x + (double)y * y);
        if (size <= deadZone) return (0, 0);
        double scale = (size - deadZone) / (Max - deadZone) / size;
        return (ToShort(x * scale), ToShort(y * scale));
    }

    private static bool Beyond(double size, int deadZone, bool held) => size > Math.Max(0, held ? deadZone - ReleaseMargin : deadZone);

    private static short ToShort(double value) => (short)Math.Round(Math.Clamp(value, -1, 1) * short.MaxValue);
}
