using System.Runtime.InteropServices;
using System.Text;

namespace StratComm.Core;

/// <summary>
/// Asks the X server which window is in front. On a Wayland desktop this covers everything that runs through
/// XWayland, which includes Wine and Proton games unless they are told otherwise. Wayland has no common way to
/// ask about its own windows, so while one of those is in front the answer is that nothing is.
/// </summary>
public sealed class XWindows : IDisposable
{
    private const uint AnyType = 0;
    private const int KeycodeOffset = 8; // X numbers keys 8 higher than Linux does

    private IntPtr _connection;
    private uint _root;

    public sealed record Window(string Title, string Program);

    /// <summary>Full path of the program in front, or null if it is not known.</summary>
    public string? InFront() =>
        Connect() && Numbers(_root, "_NET_ACTIVE_WINDOW") is [var window, ..] && window != 0 ? ProgramOf(window) : null;

    /// <summary>The open windows and the programs they belong to.</summary>
    public List<Window> List()
    {
        var windows = new List<Window>();
        if (!Connect()) return windows;
        foreach (uint window in Numbers(_root, "_NET_CLIENT_LIST"))
        {
            var title = Encoding.UTF8.GetString(Property(window, "_NET_WM_NAME"));
            if (title.Length == 0) title = Encoding.Latin1.GetString(Property(window, "WM_NAME"));
            if (title.Length > 0 && ProgramOf(window) is { } program) windows.Add(new Window(title, program));
        }
        return windows;
    }

    /// <summary>What a key prints in the current keyboard layout, or null if it prints nothing simple.</summary>
    public string? KeyName(ushort linuxCode)
    {
        if (linuxCode + KeycodeOffset > 255 || !Connect()) return null;
        var reply = xcb_get_keyboard_mapping_reply(_connection, xcb_get_keyboard_mapping(_connection, (byte)(linuxCode + KeycodeOffset), 1), IntPtr.Zero);
        if (reply == IntPtr.Zero) return null;
        try
        {
            if (Marshal.ReadInt32(reply, 4) == 0) return null;
            uint symbol = (uint)Marshal.ReadInt32(reply, 32);
            // Latin-1 characters stand for themselves and other Unicode ones have a marker added.
            uint character = symbol is > 0x20 and < 0x7F or > 0xA0 and <= 0xFF ? symbol : symbol >> 24 == 1 ? symbol & 0xFFFFFF : 0;
            return character != 0 && Rune.IsValid(character) ? new Rune(character).ToString().ToUpperInvariant() : null;
        }
        finally
        {
            free(reply);
        }
    }

    public void Dispose()
    {
        if (_connection != IntPtr.Zero) xcb_disconnect(_connection);
        _connection = IntPtr.Zero;
    }

    private string? ProgramOf(uint window) =>
        Numbers(window, "_NET_WM_PID") is [var process, ..] && process != 0 ? LinuxGames.PathOf((int)process) : null;

    private bool Connect()
    {
        if (_connection != IntPtr.Zero)
        {
            if (xcb_connection_has_error(_connection) == 0) return true;
            Dispose(); // the X server restarted
        }
        try
        {
            _connection = xcb_connect(IntPtr.Zero, IntPtr.Zero);
        }
        catch (DllNotFoundException)
        {
            return false;
        }
        if (xcb_connection_has_error(_connection) != 0)
        {
            Dispose();
            return false;
        }
        _root = (uint)Marshal.ReadInt32(xcb_setup_roots_iterator(xcb_get_setup(_connection)).Screen);
        return true;
    }

    private uint[] Numbers(uint window, string name) => MemoryMarshal.Cast<byte, uint>(Property(window, name)).ToArray();

    /// <summary>A window property, or nothing if the window has closed or does not have it.</summary>
    private byte[] Property(uint window, string name)
    {
        var text = Encoding.ASCII.GetBytes(name);
        var atomReply = xcb_intern_atom_reply(_connection, xcb_intern_atom(_connection, 1, (ushort)text.Length, text), IntPtr.Zero);
        if (atomReply == IntPtr.Zero) return [];
        uint atom = (uint)Marshal.ReadInt32(atomReply, 8);
        free(atomReply);
        if (atom == 0) return [];

        var reply = xcb_get_property_reply(_connection, xcb_get_property(_connection, 0, window, atom, AnyType, 0, 4096), IntPtr.Zero);
        if (reply == IntPtr.Zero) return [];
        try
        {
            var value = new byte[Marshal.ReadInt32(reply, 16) * (Marshal.ReadByte(reply, 1) / 8)];
            Marshal.Copy(reply + 32, value, 0, value.Length);
            return value;
        }
        finally
        {
            free(reply);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ScreenIterator
    {
        public IntPtr Screen;
        public int Remaining, Index;
    }

    // xcb and not Xlib, because Xlib ends the whole app when a window closes while it is being asked about.
    private const string Xcb = "libxcb.so.1";

    [DllImport(Xcb)] private static extern IntPtr xcb_connect(IntPtr display, IntPtr screen);
    [DllImport(Xcb)] private static extern int xcb_connection_has_error(IntPtr connection);
    [DllImport(Xcb)] private static extern void xcb_disconnect(IntPtr connection);
    [DllImport(Xcb)] private static extern IntPtr xcb_get_setup(IntPtr connection);
    [DllImport(Xcb)] private static extern ScreenIterator xcb_setup_roots_iterator(IntPtr setup);
    [DllImport(Xcb)] private static extern uint xcb_intern_atom(IntPtr connection, byte onlyIfExists, ushort length, byte[] name);
    [DllImport(Xcb)] private static extern IntPtr xcb_intern_atom_reply(IntPtr connection, uint cookie, IntPtr error);
    [DllImport(Xcb)] private static extern uint xcb_get_property(IntPtr connection, byte delete, uint window, uint property, uint type, uint offset, uint length);
    [DllImport(Xcb)] private static extern IntPtr xcb_get_property_reply(IntPtr connection, uint cookie, IntPtr error);
    [DllImport(Xcb)] private static extern uint xcb_get_keyboard_mapping(IntPtr connection, byte first, byte count);
    [DllImport(Xcb)] private static extern IntPtr xcb_get_keyboard_mapping_reply(IntPtr connection, uint cookie, IntPtr error);
    [DllImport("libc")] private static extern void free(IntPtr memory);
}
