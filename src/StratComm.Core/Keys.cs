using System.Diagnostics;
using System.Runtime.InteropServices;

namespace StratComm.Core;

/// <summary>A physical key. Games often read scan codes, so that is what is stored and sent.</summary>
public readonly record struct KeyCode(ushort VirtualKey, ushort ScanCode, bool Extended)
{
    public static readonly KeyCode Ctrl = new(0xA2, 0x1D, false);
    public static readonly KeyCode Shift = new(0xA0, 0x2A, false);
    public static readonly KeyCode Alt = new(0xA4, 0x38, false);
    public static readonly KeyCode Win = new(0x5B, 0x5B, true);

    public override string ToString() => OperatingSystem.IsWindows() ? WindowsName() : LinuxKeys.NameOf(this);

    private string WindowsName()
    {
        if (VirtualKey is >= 0x7C and <= 0x87) return $"F{VirtualKey - 0x7C + 13}"; // Windows has no names for F13 to F24
        var buffer = new char[64];
        int length = Native.GetKeyNameText(ScanCode << 16 | (Extended ? 1 << 24 : 0), buffer, buffer.Length);
        return length > 0 ? new string(buffer, 0, length) : $"Key {VirtualKey:X2}";
    }
}

/// <summary>A key with optional modifiers, such as Ctrl+Shift+A.</summary>
public sealed record KeyChord(KeyCode Key, bool Ctrl = false, bool Shift = false, bool Alt = false, bool Win = false)
{
    /// <summary>The keys in the order they are pressed.</summary>
    public IEnumerable<KeyCode> Sequence()
    {
        if (Ctrl) yield return KeyCode.Ctrl;
        if (Shift) yield return KeyCode.Shift;
        if (Alt) yield return KeyCode.Alt;
        if (Win) yield return KeyCode.Win;
        yield return Key;
    }

    public override string ToString() =>
        (Ctrl ? "Ctrl+" : "") + (Shift ? "Shift+" : "") + (Alt ? "Alt+" : "") + (Win ? "Win+" : "") + Key;
}

public interface IKeySender
{
    void Send(IReadOnlyList<(KeyCode Key, bool Down)> events);
}

/// <summary>Sends keys to whichever window is active, through SendInput.</summary>
public sealed class SendInputKeySender : IKeySender
{
    // These two share a scan code and can only be told apart by virtual key.
    private const ushort VkPause = 0x13, VkNumLock = 0x90;

    public void Send(IReadOnlyList<(KeyCode Key, bool Down)> events)
    {
        if (events.Count == 0) return;
        var inputs = new Native.Input[events.Count];
        for (int i = 0; i < inputs.Length; i++)
        {
            var (key, down) = events[i];
            bool byVirtualKey = key.ScanCode == 0 || key.VirtualKey is VkPause or VkNumLock;
            inputs[i] = new Native.Input
            {
                Type = Native.InputKeyboard,
                VirtualKey = byVirtualKey ? key.VirtualKey : (ushort)0,
                ScanCode = key.ScanCode,
                Flags = (byVirtualKey ? 0 : Native.KeyScanCode) | (key.Extended ? Native.KeyExtended : 0) | (down ? 0 : Native.KeyUp),
            };
        }
        if (Native.SendInput(inputs.Length, inputs, Marshal.SizeOf<Native.Input>()) != inputs.Length)
            Trace.WriteLine($"SendInput failed: {Marshal.GetLastPInvokeError()}");
    }
}
