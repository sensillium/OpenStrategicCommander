using StratComm.Core;

namespace StratComm.App;

/// <summary>Waits for one key press. Every key, including Esc and Tab, can be chosen, so Cancel is mouse only.</summary>
internal sealed class KeyCaptureDialog : Form, IMessageFilter
{
    private const int WmKeyDown = 0x100, WmKeyUp = 0x101, WmSysKeyDown = 0x104, WmSysKeyUp = 0x105;

    /// <summary>The chosen key, or null if the user chose to clear it.</summary>
    public KeyChord? Chord { get; private set; }

    public KeyCaptureDialog(string target)
    {
        Text = $"Set key for {target}";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Font;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(16);

        var prompt = new Label { Text = "Press a key, with Ctrl, Shift or Alt if you want them.", AutoSize = true, Margin = new Padding(3, 3, 3, 16) };
        var clear = new Button { Text = "Clear key", AutoSize = true, DialogResult = DialogResult.OK };
        var cancel = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };
        var buttons = new FlowLayoutPanel { AutoSize = true };
        buttons.Controls.AddRange([clear, cancel]);
        var layout = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Dock = DockStyle.Fill };
        layout.Controls.AddRange([prompt, buttons]);
        Controls.Add(layout);

        Load += (_, _) => Application.AddMessageFilter(this);
        FormClosed += (_, _) => Application.RemoveMessageFilter(this);
    }

    public bool PreFilterMessage(ref Message m)
    {
        bool down = m.Msg is WmKeyDown or WmSysKeyDown;
        if (!down && m.Msg is not (WmKeyUp or WmSysKeyUp)) return false;

        var virtualKey = (Keys)(int)m.WParam;
        bool isModifier = virtualKey is Keys.ControlKey or Keys.ShiftKey or Keys.Menu or Keys.LWin or Keys.RWin;
        // A modifier counts on release, so it can be held for a combination or chosen by itself.
        // Print Screen also counts on release, because Windows reports nothing when it goes down.
        bool onRelease = isModifier || virtualKey == Keys.PrintScreen;
        if (down == onRelease) return true;

        long detail = m.LParam.ToInt64();
        var key = new KeyCode((ushort)virtualKey, (ushort)(detail >> 16 & 0xFF), (detail >> 24 & 1) != 0);
        // Use the same code as combinations do, so the two are counted as one key.
        foreach (var standard in (KeyCode[])[KeyCode.Ctrl, KeyCode.Shift, KeyCode.Alt, KeyCode.Win])
            if (key.ScanCode == standard.ScanCode && key.Extended == standard.Extended) key = standard;
        var held = ModifierKeys;
        Chord = new KeyChord(key, held.HasFlag(Keys.Control), held.HasFlag(Keys.Shift), held.HasFlag(Keys.Alt));
        DialogResult = DialogResult.OK;
        return true;
    }
}
