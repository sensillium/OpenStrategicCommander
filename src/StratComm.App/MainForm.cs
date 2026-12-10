using System.Text.Json;
using StratComm.Core;

namespace StratComm.App;

internal sealed class MainForm : Form
{
    private static readonly string DataFolder =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "OpenStrategicCommander");
    private static readonly string SettingsFile = Path.Combine(DataFolder, "settings.json");

    private sealed record Settings(string? LastProfile = null, bool Controller = false);

    private static readonly (DeviceButton Button, string Name)[] Names =
    [
        (DeviceButton.Button1, "1"), (DeviceButton.Button2, "2"), (DeviceButton.Button3, "3"),
        (DeviceButton.Button4, "4"), (DeviceButton.Button5, "5"), (DeviceButton.Button6, "6"),
        (DeviceButton.Plus, "+"), (DeviceButton.Minus, "−"), (DeviceButton.Record, "Record"),
    ];

    private readonly StrategicCommander _device = new();
    private readonly Mapper _mapper = new(new SendInputKeySender());
    private readonly System.Windows.Forms.Timer _refresh = new() { Interval = 33 };

    private readonly Label _status = new() { AutoSize = true };
    private readonly Label _timing = new() { AutoSize = true };
    private readonly CheckBox _follow = new() { Text = "Follow the device", Checked = true, AutoSize = true };
    private readonly CheckBox _send = new() { Text = "Send keys", Checked = true, AutoSize = true };
    private readonly CheckBox _controller = new() { Text = "Act as an Xbox controller", AutoSize = true };
    private readonly RadioButton[] _switch = new RadioButton[3];
    private readonly CheckBox[] _shift = new CheckBox[3];
    private readonly Dictionary<DeviceButton, Button> _buttons = [];
    private readonly (Label Value, AxisBar Bar)[] _axes = new (Label, AxisBar)[3];

    private readonly Lock _padGate = new();
    private VirtualController? _pad;
    private Settings _settings = ReadSettings();
    private Profile _profile = new();
    private string _profilePath;
    private Layer _layer = new(1, ShiftKeys.None);
    private bool _showingDevice;

    public MainForm(string? profilePath)
    {
        _profilePath = profilePath ?? (File.Exists(_settings.LastProfile) ? _settings.LastProfile : null) ?? Path.Combine(DataFolder, "default.json");

        AutoScaleMode = AutoScaleMode.Font;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BuildLayout();

        _device.Connected += state => { _mapper.Reset(state); _device.SetLeds(_mapper.Leds); UpdatePad(state); };
        _device.Disconnected += () => { _mapper.Reset(DeviceState.Idle); UpdatePad(DeviceState.Idle); };
        _device.StateReceived += (state, arrived) =>
        {
            var before = _mapper.State.Layer;
            _mapper.Process(state, arrived);
            UpdatePad(state);
            if (state.Layer != before) _device.SetLeds(_mapper.Leds);
        };
        _refresh.Tick += (_, _) => ShowDevice();
        _send.CheckedChanged += (_, _) => _mapper.Enabled = _send.Checked;
        _controller.CheckedChanged += async (_, _) => await ControllerToggled();
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        if (!File.Exists(_profilePath) || !OpenProfile(_profilePath)) UseProfile(new Profile(), File.Exists(_profilePath) ? FreePath() : _profilePath);
        Mapper.WarmUp();
        _device.Start();
        _refresh.Start();
        _controller.Checked = _settings.Controller;
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _refresh.Stop();
        _mapper.Enabled = false;
        _device.Dispose();
        DetachPad()?.Dispose();
        base.OnFormClosed(e);
    }

    private void BuildLayout()
    {
        var menu = new MenuStrip();
        var file = new ToolStripMenuItem("&Profile");
        file.DropDownItems.Add("&Open...", null, (_, _) => ChooseOpen());
        file.DropDownItems.Add("&Save as...", null, (_, _) => ChooseSave());
        menu.Items.Add(file);

        var layers = Row();
        for (int i = 0; i < 3; i++)
        {
            _switch[i] = new RadioButton { Text = $"Switch {i + 1}", AutoSize = true, Checked = i == 0 };
            _switch[i].CheckedChanged += (_, _) => LayerEdited();
            layers.Controls.Add(_switch[i]);
        }
        var shifts = Row();
        for (int i = 0; i < 3; i++)
        {
            _shift[i] = new CheckBox { Text = $"Shift {i + 1}", AutoSize = true };
            _shift[i].CheckedChanged += (_, _) => LayerEdited();
            shifts.Controls.Add(_shift[i]);
        }
        shifts.Controls.Add(_follow);

        var grid = new TableLayoutPanel { ColumnCount = 3, AutoSize = true };
        foreach (var (id, name) in Names)
        {
            var button = new Button { Size = LogicalToDeviceUnits(new Size(150, 56)), FlatStyle = FlatStyle.Flat, UseMnemonic = false };
            button.Click += (_, _) => EditKey(id, name);
            _buttons[id] = button;
            grid.Controls.Add(button);
        }

        var axes = new TableLayoutPanel { ColumnCount = 3, AutoSize = true };
        string[] axisNames = ["X", "Y", "Twist"];
        for (int i = 0; i < 3; i++)
        {
            var bar = new AxisBar { Size = LogicalToDeviceUnits(new Size(320, 16)), AccessibleName = axisNames[i], Anchor = AnchorStyles.Left };
            var value = new Label { Text = "0", AutoSize = true, Anchor = AnchorStyles.Left };
            _axes[i] = (value, bar);
            axes.Controls.Add(new Label { Text = axisNames[i], AutoSize = true, Anchor = AnchorStyles.Left });
            axes.Controls.Add(bar);
            axes.Controls.Add(value);
        }

        var top = Row();
        top.Controls.AddRange([_status, _send, _controller]);
        var page = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Dock = DockStyle.Fill, Padding = new Padding(12) };
        page.Controls.AddRange([top, layers, shifts, grid, axes, _timing]);
        Controls.Add(page);
        Controls.Add(menu);
        MainMenuStrip = menu;

        static FlowLayoutPanel Row() => new() { AutoSize = true, WrapContents = false };
    }

    /// <summary>Copies the latest device state to the window. Runs on a timer so drawing never delays input.</summary>
    private void ShowDevice()
    {
        bool connected = _device.IsConnected;
        var state = _mapper.State;
        _status.Text = connected ? "Device connected" : "Device not found. Plug it in and it will connect.";

        if (connected && _follow.Checked && state.Layer != _layer)
        {
            _showingDevice = true;
            _layer = state.Layer;
            for (int i = 0; i < 3; i++)
            {
                _switch[i].Checked = _layer.Switch == i + 1;
                _shift[i].Checked = ((int)_layer.Shift >> i & 1) != 0;
            }
            _showingDevice = false;
            ShowKeys();
        }

        foreach (var (id, button) in _buttons)
        {
            bool pressed = connected && (state.Pressed & id) != 0;
            button.FlatAppearance.BorderSize = pressed ? 4 : 1;
        }

        int[] values = [state.X, state.Y, state.Twist];
        for (int i = 0; i < 3; i++)
        {
            _axes[i].Bar.SetValue(values[i]);
            _axes[i].Value.Text = values[i].ToString();
        }

        var (count, average, max) = _mapper.Timing;
        _timing.Text = count == 0 ? "Key delay: no keys sent yet" : $"Key delay: {average:F2} ms average, {max:F2} ms longest, {count} sent";
    }

    private void LayerEdited()
    {
        if (_showingDevice) return;
        _follow.Checked = false;
        var shift = ShiftKeys.None;
        for (int i = 0; i < 3; i++) if (_shift[i].Checked) shift |= (ShiftKeys)(1 << i);
        _layer = new Layer(Math.Max(0, Array.FindIndex(_switch, s => s.Checked)) + 1, shift);
        ShowKeys();
    }

    private void ShowKeys()
    {
        foreach (var (id, name) in Names) _buttons[id].Text = $"{name}\n{_profile[_layer, id]?.ToString() ?? "Not set"}";
    }

    private void EditKey(DeviceButton id, string name)
    {
        var layer = _layer; // fixed now, so letting go of Shift while typing does not change the target
        using var dialog = new KeyCaptureDialog(name);
        _mapper.Enabled = false;
        var result = dialog.ShowDialog(this);
        _mapper.Enabled = _send.Checked;
        if (result != DialogResult.OK) return;

        _mapper.SetKey(layer, id, dialog.Chord);
        _device.SetLeds(_mapper.Leds);
        ShowKeys();
        Save();
    }

    private void ChooseOpen()
    {
        using var dialog = new OpenFileDialog { Filter = "Profiles (*.json)|*.json" };
        if (dialog.ShowDialog(this) == DialogResult.OK) OpenProfile(dialog.FileName);
    }

    private void ChooseSave()
    {
        using var dialog = new SaveFileDialog { Filter = "Profiles (*.json)|*.json", DefaultExt = "json" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        UseProfile(_profile, dialog.FileName);
        Save();
    }

    private bool OpenProfile(string path)
    {
        try
        {
            UseProfile(Profile.Load(path), path);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            MessageBox.Show(this, $"Could not open {path}\n\n{ex.Message}", "Strategic Commander", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }
    }

    private void UseProfile(Profile profile, string path)
    {
        _profile = profile;
        _profilePath = path;
        _mapper.SetProfile(profile);
        _device.SetLeds(_mapper.Leds);
        Text = $"Strategic Commander - {Path.GetFileNameWithoutExtension(path)}";
        ShowKeys();
    }

    private void Save()
    {
        try
        {
            _profile.Save(_profilePath);
            SaveSettings(_settings with { LastProfile = Path.GetFullPath(_profilePath) });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, $"Could not save {_profilePath}\n\n{ex.Message}", "Strategic Commander", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    /// <summary>A new file name, so a profile that failed to open is never overwritten.</summary>
    private static string FreePath()
    {
        for (int i = 1; ; i++)
        {
            var path = Path.Combine(DataFolder, $"profile-{i}.json");
            if (!File.Exists(path)) return path;
        }
    }

    private static Settings ReadSettings()
    {
        try
        {
            return JsonSerializer.Deserialize<Settings>(File.ReadAllText(SettingsFile)) ?? new Settings();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return new Settings();
        }
    }

    private void SaveSettings(Settings settings)
    {
        _settings = settings;
        Directory.CreateDirectory(DataFolder);
        File.WriteAllText(SettingsFile, JsonSerializer.Serialize(settings));
    }

    private async Task ControllerToggled()
    {
        _controller.Enabled = false;
        bool on = _controller.Checked;
        string? error = null;
        // Plugging in can take a second, so it is kept off the window thread.
        var pad = on ? await Task.Run(() => VirtualController.TryCreate(out error)) : null;
        if (IsDisposed)
        {
            pad?.Dispose();
            return;
        }
        DetachPad()?.Dispose();
        lock (_padGate) _pad = pad;
        UpdatePad(_mapper.State);
        _controller.Enabled = true;

        if (on && pad is null)
        {
            _controller.Checked = false;
            MessageBox.Show(this, error, "Strategic Commander", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        try
        {
            if (_settings.Controller != on) SaveSettings(_settings with { Controller = on });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Only the choice for next time is lost.
        }
    }

    private void UpdatePad(DeviceState state)
    {
        lock (_padGate) _pad?.Submit(PadReport.From(state, _mapper.Unmapped));
    }

    private VirtualController? DetachPad()
    {
        lock (_padGate)
        {
            var pad = _pad;
            _pad = null;
            return pad;
        }
    }
}
