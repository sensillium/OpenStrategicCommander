namespace StratComm.Core;

/// <summary>
/// Key codes on Linux. Profiles store PC scan codes on every system, so a profile made on Windows works here.
/// Linux numbers the original PC keys by scan code and the later, "extended" ones separately.
/// </summary>
public static class LinuxKeys
{
    /// <summary>One key: its Linux code, the scan code and Windows virtual key that profiles hold, and a name.</summary>
    private sealed record Row(ushort Linux, ushort Scan, bool Extended, ushort Virtual, string Name);

    private static readonly Row[] Table =
    [
        new(1, 0x01, false, 0x1B, "Esc"),
        new(2, 0x02, false, 0x31, "1"), new(3, 0x03, false, 0x32, "2"), new(4, 0x04, false, 0x33, "3"), new(5, 0x05, false, 0x34, "4"),
        new(6, 0x06, false, 0x35, "5"), new(7, 0x07, false, 0x36, "6"), new(8, 0x08, false, 0x37, "7"), new(9, 0x09, false, 0x38, "8"),
        new(10, 0x0A, false, 0x39, "9"), new(11, 0x0B, false, 0x30, "0"), new(12, 0x0C, false, 0xBD, "-"), new(13, 0x0D, false, 0xBB, "="),
        new(14, 0x0E, false, 0x08, "Backspace"), new(15, 0x0F, false, 0x09, "Tab"),
        new(16, 0x10, false, 0x51, "Q"), new(17, 0x11, false, 0x57, "W"), new(18, 0x12, false, 0x45, "E"), new(19, 0x13, false, 0x52, "R"),
        new(20, 0x14, false, 0x54, "T"), new(21, 0x15, false, 0x59, "Y"), new(22, 0x16, false, 0x55, "U"), new(23, 0x17, false, 0x49, "I"),
        new(24, 0x18, false, 0x4F, "O"), new(25, 0x19, false, 0x50, "P"), new(26, 0x1A, false, 0xDB, "["), new(27, 0x1B, false, 0xDD, "]"),
        new(28, 0x1C, false, 0x0D, "Enter"), new(29, 0x1D, false, 0xA2, "Ctrl"),
        new(30, 0x1E, false, 0x41, "A"), new(31, 0x1F, false, 0x53, "S"), new(32, 0x20, false, 0x44, "D"), new(33, 0x21, false, 0x46, "F"),
        new(34, 0x22, false, 0x47, "G"), new(35, 0x23, false, 0x48, "H"), new(36, 0x24, false, 0x4A, "J"), new(37, 0x25, false, 0x4B, "K"),
        new(38, 0x26, false, 0x4C, "L"), new(39, 0x27, false, 0xBA, ";"), new(40, 0x28, false, 0xDE, "'"), new(41, 0x29, false, 0xC0, "`"),
        new(42, 0x2A, false, 0xA0, "Shift"), new(43, 0x2B, false, 0xDC, "\\"),
        new(44, 0x2C, false, 0x5A, "Z"), new(45, 0x2D, false, 0x58, "X"), new(46, 0x2E, false, 0x43, "C"), new(47, 0x2F, false, 0x56, "V"),
        new(48, 0x30, false, 0x42, "B"), new(49, 0x31, false, 0x4E, "N"), new(50, 0x32, false, 0x4D, "M"), new(51, 0x33, false, 0xBC, ","),
        new(52, 0x34, false, 0xBE, "."), new(53, 0x35, false, 0xBF, "/"), new(54, 0x36, false, 0xA1, "Right Shift"),
        new(55, 0x37, false, 0x6A, "Num *"), new(56, 0x38, false, 0xA4, "Alt"), new(57, 0x39, false, 0x20, "Space"), new(58, 0x3A, false, 0x14, "Caps Lock"),
        new(59, 0x3B, false, 0x70, "F1"), new(60, 0x3C, false, 0x71, "F2"), new(61, 0x3D, false, 0x72, "F3"), new(62, 0x3E, false, 0x73, "F4"),
        new(63, 0x3F, false, 0x74, "F5"), new(64, 0x40, false, 0x75, "F6"), new(65, 0x41, false, 0x76, "F7"), new(66, 0x42, false, 0x77, "F8"),
        new(67, 0x43, false, 0x78, "F9"), new(68, 0x44, false, 0x79, "F10"), new(87, 0x57, false, 0x7A, "F11"), new(88, 0x58, false, 0x7B, "F12"),
        new(183, 0x64, false, 0x7C, "F13"), new(184, 0x65, false, 0x7D, "F14"), new(185, 0x66, false, 0x7E, "F15"), new(186, 0x67, false, 0x7F, "F16"),
        new(187, 0x68, false, 0x80, "F17"), new(188, 0x69, false, 0x81, "F18"), new(189, 0x6A, false, 0x82, "F19"), new(190, 0x6B, false, 0x83, "F20"),
        new(191, 0x6C, false, 0x84, "F21"), new(192, 0x6D, false, 0x85, "F22"), new(193, 0x6E, false, 0x86, "F23"), new(194, 0x76, false, 0x87, "F24"),
        // Windows marks Num Lock as extended and Pause as not, though both have scan code 45.
        new(69, 0x45, true, 0x90, "Num Lock"), new(119, 0x45, false, 0x13, "Pause"), new(70, 0x46, false, 0x91, "Scroll Lock"),
        new(71, 0x47, false, 0x67, "Num 7"), new(72, 0x48, false, 0x68, "Num 8"), new(73, 0x49, false, 0x69, "Num 9"), new(74, 0x4A, false, 0x6D, "Num -"),
        new(75, 0x4B, false, 0x64, "Num 4"), new(76, 0x4C, false, 0x65, "Num 5"), new(77, 0x4D, false, 0x66, "Num 6"), new(78, 0x4E, false, 0x6B, "Num +"),
        new(79, 0x4F, false, 0x61, "Num 1"), new(80, 0x50, false, 0x62, "Num 2"), new(81, 0x51, false, 0x63, "Num 3"), new(82, 0x52, false, 0x60, "Num 0"),
        new(83, 0x53, false, 0x6E, "Num ."), new(86, 0x56, false, 0xE2, "<"),
        new(96, 0x1C, true, 0x0D, "Num Enter"), new(97, 0x1D, true, 0xA3, "Right Ctrl"), new(98, 0x35, true, 0x6F, "Num /"),
        new(99, 0x37, true, 0x2C, "Print Screen"), new(100, 0x38, true, 0xA5, "Right Alt"),
        new(102, 0x47, true, 0x24, "Home"), new(103, 0x48, true, 0x26, "Up"), new(104, 0x49, true, 0x21, "Page Up"), new(105, 0x4B, true, 0x25, "Left"),
        new(106, 0x4D, true, 0x27, "Right"), new(107, 0x4F, true, 0x23, "End"), new(108, 0x50, true, 0x28, "Down"), new(109, 0x51, true, 0x22, "Page Down"),
        new(110, 0x52, true, 0x2D, "Insert"), new(111, 0x53, true, 0x2E, "Delete"),
        new(125, 0x5B, true, 0x5B, "Super"), new(126, 0x5C, true, 0x5C, "Right Super"), new(127, 0x5D, true, 0x5D, "Menu"),
        new(113, 0x20, true, 0xAD, "Mute"), new(114, 0x2E, true, 0xAE, "Volume Down"), new(115, 0x30, true, 0xAF, "Volume Up"),
        new(163, 0x19, true, 0xB0, "Next Track"), new(165, 0x10, true, 0xB1, "Previous Track"),
        new(166, 0x24, true, 0xB2, "Stop"), new(164, 0x22, true, 0xB3, "Play/Pause"),
    ];

    private static readonly Dictionary<(ushort, bool), Row> ByScan = Table.ToDictionary(r => (r.Scan, r.Extended));
    private static readonly Dictionary<ushort, Row> ByLinux = Table.ToDictionary(r => r.Linux);
    private static readonly Dictionary<ushort, Row> ByVirtual = Table.DistinctBy(r => r.Virtual).ToDictionary(r => r.Virtual);

    /// <summary>Gives the name a key has in the user's keyboard layout, or null. Set by the app.</summary>
    public static Func<ushort, string?>? LayoutName { get; set; }

    /// <summary>Every Linux code that can be sent.</summary>
    public static IEnumerable<ushort> All => Table.Select(r => r.Linux);

    public static ushort? ToLinux(KeyCode key) => Find(key)?.Linux;

    public static KeyCode? FromLinux(ushort code) =>
        ByLinux.TryGetValue(code, out var row) ? new KeyCode(row.Virtual, row.Scan, row.Extended) : null;

    public static string NameOf(KeyCode key)
    {
        if (Find(key) is not { } row) return $"Key {key.VirtualKey:X2}";
        // Only keys that print something differ between layouts.
        return (row.Name.Length == 1 ? LayoutName?.Invoke(row.Linux) : null) ?? row.Name;
    }

    private static Row? Find(KeyCode key)
    {
        // Some keys have no scan code on Windows, and Pause and Num Lock share one.
        if (key.ScanCode is not 0 and not 0x45 && ByScan.TryGetValue((key.ScanCode, key.Extended), out var row)) return row;
        return ByVirtual.GetValueOrDefault(key.VirtualKey);
    }
}
