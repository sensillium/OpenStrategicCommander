using Avalonia.Input;
using StratComm.Core;

namespace StratComm.App;

/// <summary>Turns a key press in the window into the code that profiles hold. It goes by position, not by layout.</summary>
internal static class PhysicalKeys
{
    private static readonly Dictionary<PhysicalKey, ushort> Codes = new()
    {
        [PhysicalKey.Escape] = 1, [PhysicalKey.Minus] = 12, [PhysicalKey.Equal] = 13, [PhysicalKey.Backspace] = 14, [PhysicalKey.Tab] = 15,
        [PhysicalKey.BracketLeft] = 26, [PhysicalKey.BracketRight] = 27, [PhysicalKey.Enter] = 28, [PhysicalKey.ControlLeft] = 29,
        [PhysicalKey.Semicolon] = 39, [PhysicalKey.Quote] = 40, [PhysicalKey.Backquote] = 41, [PhysicalKey.ShiftLeft] = 42, [PhysicalKey.Backslash] = 43,
        [PhysicalKey.Comma] = 51, [PhysicalKey.Period] = 52, [PhysicalKey.Slash] = 53, [PhysicalKey.ShiftRight] = 54,
        [PhysicalKey.NumPadMultiply] = 55, [PhysicalKey.AltLeft] = 56, [PhysicalKey.Space] = 57, [PhysicalKey.CapsLock] = 58,
        [PhysicalKey.F11] = 87, [PhysicalKey.F12] = 88, [PhysicalKey.NumLock] = 69, [PhysicalKey.ScrollLock] = 70,
        [PhysicalKey.NumPad7] = 71, [PhysicalKey.NumPad8] = 72, [PhysicalKey.NumPad9] = 73, [PhysicalKey.NumPadSubtract] = 74,
        [PhysicalKey.NumPad4] = 75, [PhysicalKey.NumPad5] = 76, [PhysicalKey.NumPad6] = 77, [PhysicalKey.NumPadAdd] = 78,
        [PhysicalKey.NumPad1] = 79, [PhysicalKey.NumPad2] = 80, [PhysicalKey.NumPad3] = 81, [PhysicalKey.NumPad0] = 82, [PhysicalKey.NumPadDecimal] = 83,
        [PhysicalKey.IntlBackslash] = 86, [PhysicalKey.NumPadEnter] = 96, [PhysicalKey.ControlRight] = 97, [PhysicalKey.NumPadDivide] = 98,
        [PhysicalKey.PrintScreen] = 99, [PhysicalKey.AltRight] = 100, [PhysicalKey.Home] = 102, [PhysicalKey.ArrowUp] = 103, [PhysicalKey.PageUp] = 104,
        [PhysicalKey.ArrowLeft] = 105, [PhysicalKey.ArrowRight] = 106, [PhysicalKey.End] = 107, [PhysicalKey.ArrowDown] = 108, [PhysicalKey.PageDown] = 109,
        [PhysicalKey.Insert] = 110, [PhysicalKey.Delete] = 111, [PhysicalKey.Pause] = 119,
        [PhysicalKey.MetaLeft] = 125, [PhysicalKey.MetaRight] = 126, [PhysicalKey.ContextMenu] = 127,
        [PhysicalKey.AudioVolumeMute] = 113, [PhysicalKey.AudioVolumeDown] = 114, [PhysicalKey.AudioVolumeUp] = 115,
        [PhysicalKey.MediaTrackNext] = 163, [PhysicalKey.MediaPlayPause] = 164, [PhysicalKey.MediaTrackPrevious] = 165, [PhysicalKey.MediaStop] = 166,
    };

    static PhysicalKeys()
    {
        Add(2, PhysicalKey.Digit1, PhysicalKey.Digit2, PhysicalKey.Digit3, PhysicalKey.Digit4, PhysicalKey.Digit5,
            PhysicalKey.Digit6, PhysicalKey.Digit7, PhysicalKey.Digit8, PhysicalKey.Digit9, PhysicalKey.Digit0);
        Add(16, PhysicalKey.Q, PhysicalKey.W, PhysicalKey.E, PhysicalKey.R, PhysicalKey.T, PhysicalKey.Y, PhysicalKey.U, PhysicalKey.I, PhysicalKey.O, PhysicalKey.P);
        Add(30, PhysicalKey.A, PhysicalKey.S, PhysicalKey.D, PhysicalKey.F, PhysicalKey.G, PhysicalKey.H, PhysicalKey.J, PhysicalKey.K, PhysicalKey.L);
        Add(44, PhysicalKey.Z, PhysicalKey.X, PhysicalKey.C, PhysicalKey.V, PhysicalKey.B, PhysicalKey.N, PhysicalKey.M);
        Add(59, PhysicalKey.F1, PhysicalKey.F2, PhysicalKey.F3, PhysicalKey.F4, PhysicalKey.F5, PhysicalKey.F6, PhysicalKey.F7, PhysicalKey.F8, PhysicalKey.F9, PhysicalKey.F10);
        Add(183, PhysicalKey.F13, PhysicalKey.F14, PhysicalKey.F15, PhysicalKey.F16, PhysicalKey.F17, PhysicalKey.F18,
            PhysicalKey.F19, PhysicalKey.F20, PhysicalKey.F21, PhysicalKey.F22, PhysicalKey.F23, PhysicalKey.F24);

        static void Add(ushort first, params PhysicalKey[] keys)
        {
            foreach (var key in keys) Codes[key] = first++;
        }
    }

    public static KeyCode? ToKeyCode(PhysicalKey key) => Codes.TryGetValue(key, out ushort code) ? LinuxKeys.FromLinux(code) : null;
}
