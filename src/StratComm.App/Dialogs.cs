using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using StratComm.Core;

namespace StratComm.App;

/// <summary>Waits for one key press. Every key, including Esc and Tab, can be chosen, so Cancel is mouse only.</summary>
internal sealed partial class KeyDialog : Window
{
    private const int WmKeyDown = 0x100, WmKeyUp = 0x101, WmSysKeyDown = 0x104, WmSysKeyUp = 0x105;
    private const int VkShift = 0x10, VkControl = 0x11, VkAlt = 0x12, VkPrintScreen = 0x2C, VkLeftWin = 0x5B, VkRightWin = 0x5C;

    [LibraryImport("user32.dll")]
    private static partial short GetKeyState(int key);

    /// <summary>The chosen key, or null if the user chose to clear it.</summary>
    public KeyChord? Chord { get; private set; }

    public KeyDialog(Window owner, string target)
    {
        Owner = owner;
        Title = $"Set key for {target}";
        Dialogs.Setup(this);

        var clear = new Button { Content = "Clear key", Focusable = false, MinWidth = 90 };
        clear.Click += (_, _) => DialogResult = true;
        var cancel = new Button { Content = "Cancel", Focusable = false, MinWidth = 90, Margin = new Thickness(8, 0, 0, 0) };
        cancel.Click += (_, _) => DialogResult = false;
        Content = Dialogs.Page(new TextBlock { Text = "Press a key, with Ctrl, Shift or Alt if you want them." }, clear, cancel);

        ComponentDispatcher.ThreadPreprocessMessage += Filter;
        Closed += (_, _) => ComponentDispatcher.ThreadPreprocessMessage -= Filter;
    }

    private void Filter(ref MSG m, ref bool handled)
    {
        bool down = m.message is WmKeyDown or WmSysKeyDown;
        if (!down && m.message is not (WmKeyUp or WmSysKeyUp)) return;
        handled = true;

        int virtualKey = (int)m.wParam;
        bool isModifier = virtualKey is VkShift or VkControl or VkAlt or VkLeftWin or VkRightWin;
        // A modifier counts on release, so it can be held for a combination or chosen by itself.
        // Print Screen also counts on release, because Windows reports nothing when it goes down.
        bool onRelease = isModifier || virtualKey == VkPrintScreen;
        if (down == onRelease || DialogResult is not null) return;

        long detail = m.lParam.ToInt64();
        var key = new KeyCode((ushort)virtualKey, (ushort)(detail >> 16 & 0xFF), (detail >> 24 & 1) != 0);
        // Use the same code as combinations do, so the two are counted as one key.
        foreach (var standard in (KeyCode[])[KeyCode.Ctrl, KeyCode.Shift, KeyCode.Alt, KeyCode.Win])
            if (key.ScanCode == standard.ScanCode && key.Extended == standard.Extended) key = standard;
        Chord = new KeyChord(key, Held(VkControl), Held(VkShift), Held(VkAlt));
        DialogResult = true;

        static bool Held(int modifier) => GetKeyState(modifier) < 0;
    }
}

/// <summary>Asks for a short piece of text.</summary>
internal sealed class TextDialog : Window
{
    private readonly TextBox _text;

    public string Value => _text.Text.Trim();

    public TextDialog(Window owner, string title, string prompt, string value)
    {
        Owner = owner;
        Title = title;
        Dialogs.Setup(this);

        _text = new TextBox { Text = value, Width = 280, MaxLength = 60, Margin = new Thickness(0, 8, 0, 0) };
        _text.SelectAll();
        var ok = new Button { Content = "OK", IsDefault = true, MinWidth = 90 };
        ok.Click += (_, _) => DialogResult = true;
        var cancel = new Button { Content = "Cancel", IsCancel = true, MinWidth = 90, Margin = new Thickness(8, 0, 0, 0) };
        var question = new StackPanel();
        question.Children.Add(new TextBlock { Text = prompt });
        question.Children.Add(_text);
        Content = Dialogs.Page(question, ok, cancel);
        Loaded += (_, _) => _text.Focus();
    }
}

internal static class Dialogs
{
    public static void Setup(Window window)
    {
        window.SizeToContent = SizeToContent.WidthAndHeight;
        window.ResizeMode = ResizeMode.NoResize;
        window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        window.ShowInTaskbar = false;
    }

    public static UIElement Page(UIElement body, params Button[] buttons)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 20, 0, 0) };
        foreach (var button in buttons) row.Children.Add(button);
        var page = new StackPanel { Margin = new Thickness(20) };
        page.Children.Add(body);
        page.Children.Add(row);
        return page;
    }
}
