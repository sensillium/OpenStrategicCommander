using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using StratComm.Core;

namespace StratComm.App;

/// <summary>Waits for one key press. Every key, including Esc and Tab, can be chosen, so Cancel is mouse only.</summary>
internal sealed class KeyDialog : Window
{
    private readonly HashSet<PhysicalKey> _held = [];
    private bool _done;

    /// <summary>The chosen key, or null if the user chose to clear it.</summary>
    public KeyChord? Chord { get; private set; }

    public KeyDialog(string target)
    {
        Title = $"Set key for {target}";
        Dialogs.Setup(this);

        var clear = new Button { Content = "Clear key", Focusable = false };
        clear.Click += (_, _) => Finish(true);
        var cancel = new Button { Content = "Cancel", Focusable = false };
        cancel.Click += (_, _) => Finish(false);
        Content = Dialogs.Page(new TextBlock { Text = "Press a key, with Ctrl, Shift or Alt if you want them." }, clear, cancel);

        AddHandler(KeyDownEvent, KeyPressed, RoutingStrategies.Tunnel);
        AddHandler(KeyUpEvent, KeyReleased, RoutingStrategies.Tunnel);
    }

    private void KeyPressed(object? sender, KeyEventArgs e)
    {
        e.Handled = true;
        // A modifier counts on release, so it can be held for a combination or chosen by itself.
        if (IsModifier(e.PhysicalKey)) _held.Add(e.PhysicalKey);
        else Choose(e.PhysicalKey);
    }

    private void KeyReleased(object? sender, KeyEventArgs e)
    {
        e.Handled = true;
        // Only a modifier pressed in this window: the user may still be letting go of a key that opened it.
        // Print Screen also counts on release, because the desktop may take the press for itself.
        if (_held.Remove(e.PhysicalKey) || e.PhysicalKey == PhysicalKey.PrintScreen) Choose(e.PhysicalKey);
    }

    private void Choose(PhysicalKey physical)
    {
        if (_done || PhysicalKeys.ToKeyCode(physical) is not { } key) return;
        Chord = new KeyChord(key,
            Held(PhysicalKey.ControlLeft, PhysicalKey.ControlRight),
            Held(PhysicalKey.ShiftLeft, PhysicalKey.ShiftRight),
            Held(PhysicalKey.AltLeft, PhysicalKey.AltRight));
        Finish(true);

        bool Held(PhysicalKey left, PhysicalKey right) => _held.Contains(left) || _held.Contains(right);
    }

    private static bool IsModifier(PhysicalKey key) => key is PhysicalKey.ControlLeft or PhysicalKey.ControlRight
        or PhysicalKey.ShiftLeft or PhysicalKey.ShiftRight or PhysicalKey.AltLeft or PhysicalKey.AltRight
        or PhysicalKey.MetaLeft or PhysicalKey.MetaRight;

    private void Finish(bool chosen)
    {
        if (_done) return;
        _done = true;
        Close(chosen);
    }
}

/// <summary>Asks for a short piece of text.</summary>
internal sealed class TextDialog : Window
{
    private readonly TextBox _text;

    public string Value => (_text.Text ?? "").Trim();

    public TextDialog(string title, string prompt, string value)
    {
        Title = title;
        Dialogs.Setup(this);

        _text = new TextBox { Text = value, Width = 320, MaxLength = 60 };
        var ok = new Button { Content = "OK", IsDefault = true };
        ok.Click += (_, _) => Close(true);
        var cancel = new Button { Content = "Cancel", IsCancel = true };
        cancel.Click += (_, _) => Close(false);
        Content = Dialogs.Page(new StackPanel { Spacing = 8, Children = { new TextBlock { Text = prompt }, _text } }, ok, cancel);
        Opened += (_, _) =>
        {
            _text.Focus();
            _text.SelectAll();
        };
    }
}

/// <summary>Shows a problem.</summary>
internal sealed class MessageDialog : Window
{
    public MessageDialog(string message)
    {
        Title = "Strategic Commander";
        Dialogs.Setup(this);
        var ok = new Button { Content = "OK", IsDefault = true, IsCancel = true };
        ok.Click += (_, _) => Close();
        Content = Dialogs.Page(new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, MaxWidth = 440 }, ok);
    }
}

internal static class Dialogs
{
    public static void Setup(Window window)
    {
        window.Icon = App.Icon();
        window.SizeToContent = SizeToContent.WidthAndHeight;
        window.CanResize = false;
        window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        window.ShowInTaskbar = false;
    }

    public static Control Page(Control body, params Button[] buttons)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 8 };
        foreach (var button in buttons)
        {
            button.MinWidth = 90;
            button.HorizontalContentAlignment = HorizontalAlignment.Center;
            row.Children.Add(button);
        }
        return new StackPanel { Margin = new Thickness(20), Spacing = 20, Children = { body, row } };
    }
}
