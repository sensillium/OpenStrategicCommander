using System.ComponentModel;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using StratComm.Core;
using IOPath = System.IO.Path;

namespace StratComm.App;

public partial class MainWindow : Window
{
    // Laid out as on the device: three pairs of numbered buttons, then + over -.
    private static readonly (DeviceButton Button, string Name, string Pad)[] ButtonNames =
    [
        (DeviceButton.Button1, "1", "A"), (DeviceButton.Button2, "2", "B"), (DeviceButton.Button3, "3", "X"), (DeviceButton.Plus, "+", "Start"),
        (DeviceButton.Button4, "4", "Y"), (DeviceButton.Button5, "5", "L bumper"), (DeviceButton.Button6, "6", "R bumper"), (DeviceButton.Minus, "−", "Back"),
        (DeviceButton.Record, "Record", "Right stick click"),
    ];

    private static readonly (ShiftKeys Shift, string Name)[] SetNames =
    [
        (ShiftKeys.None, "No Shift"), (ShiftKeys.Shift1, "Shift 1"), (ShiftKeys.Shift2, "Shift 2"), (ShiftKeys.Shift3, "Shift 3"),
    ];

    private static readonly (AxisOutput Output, string Text)[] TiltOutputs =
        [(AxisOutput.Controller, "Left stick"), (AxisOutput.Keys, "Keys"), (AxisOutput.Off, "Nothing")];
    private static readonly (AxisOutput Output, string Text)[] TwistOutputs =
        [(AxisOutput.Controller, "Right stick"), (AxisOutput.Keys, "Keys"), (AxisOutput.Off, "Nothing")];

    private static readonly SendInputKeySender Keys = new();

    private readonly StrategicCommander _device = new();
    private readonly Mapper _mapper = new(Keys);
    private readonly DispatcherTimer _refresh = new() { Interval = TimeSpan.FromMilliseconds(33) };
    private readonly DispatcherTimer _saveSoon = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private readonly DispatcherTimer _watchGame = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private readonly Dictionary<(ShiftKeys Shift, DeviceButton Button), KeyTile> _tiles = [];
    private readonly Dictionary<DeviceButton, KeyTile> _directions = [];
    private readonly Dictionary<ShiftKeys, Border> _sets = [];
    private readonly RadioButton[] _switches = new RadioButton[3];

    private readonly Lock _padGate = new();
    private VirtualController? _pad;
    private Settings _settings = Settings.Load();
    private Profile _profile = new();
    private string _profilePath = "";
    private int _switch = 1;
    private bool _loading;
    private bool _closed;
    private bool _exiting;
    private string? _inFront;

    public MainWindow(string? profilePath)
    {
        _loading = true;
        InitializeComponent();
        BuildButtons();
        BuildAxes();
        FollowGame.IsChecked = _settings.FollowGame;
        StartWithWindows.IsChecked = _settings.StartWithWindows;
        _loading = false;
        _saveSoon.Tick += (_, _) => Save();
        _watchGame.Tick += (_, _) => CheckGame();

        string[] candidates =
        [
            profilePath ?? "", _settings.LastProfile ?? "",
            IOPath.Combine(Settings.ProfileFolder, "Default.json"),
            IOPath.Combine(Settings.Folder, "default.json"), // where the first version kept it
        ];
        if (candidates.FirstOrDefault(File.Exists) is not { } path) UseProfile(new Profile(), profilePath ?? candidates[2]);
        else if (!OpenProfile(path)) UseProfile(new Profile(), FreePath("New profile"));

        _device.Connected += state => { _mapper.Reset(state); _device.SetLeds(_mapper.Leds); UpdatePad(); };
        _device.Disconnected += () => { _mapper.Reset(DeviceState.Idle); UpdatePad(); };
        _device.StateReceived += (state, arrived) =>
        {
            var before = _mapper.State.Layer;
            _mapper.Process(state, arrived);
            UpdatePad();
            if (state.Layer != before) _device.SetLeds(_mapper.Leds);
        };
        _refresh.Tick += (_, _) => ShowDevice();
    }

    public event Action<string>? ProfileChanged;

    /// <summary>Raised the first time the window is closed to the notification area.</summary>
    public event Action? HiddenFirstTime;

    public string ProfileName => IOPath.GetFileNameWithoutExtension(_profilePath);

    /// <summary>Starts the device. Separate from showing the window, which may stay hidden.</summary>
    public async void Start()
    {
        if (_settings.StartWithWindows) StartUp.Set(true);
        Mapper.WarmUp(Keys);
        _device.Start();
        _refresh.Start();
        _watchGame.Start();
        if (_settings.Controller) await SetController(true);
    }

    public void BringForward()
    {
        if (_closed) return;
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
    }

    /// <summary>Closes for good. Closing the window in the usual way only hides it.</summary>
    public void Exit()
    {
        _exiting = true;
        Close();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (_exiting) return;
        e.Cancel = true;
        Hide();
        if (_settings.TrayHintShown) return;
        _settings = _settings with { TrayHintShown = true };
        _settings.Save();
        HiddenFirstTime?.Invoke();
    }

    protected override void OnClosed(EventArgs e)
    {
        _closed = true;
        _refresh.Stop();
        _watchGame.Stop();
        if (_saveSoon.IsEnabled) Save();
        _mapper.Enabled = false;
        _device.Dispose();
        DetachPad()?.Dispose();
        base.OnClosed(e);
    }

    private void BuildButtons()
    {
        for (int i = 0; i < 3; i++)
        {
            int position = i + 1;
            var choice = new RadioButton { Content = $"Switch {position}", GroupName = "Switch", IsChecked = i == 0, MinWidth = 0, Margin = new Thickness(0, 0, 12, 0) };
            choice.Checked += (_, _) =>
            {
                if (_loading) return;
                Follow.IsChecked = false;
                _switch = position;
                ShowKeys();
            };
            _switches[i] = choice;
            Switches.Children.Add(choice);
        }

        foreach (var (shift, setName) in SetNames)
        {
            var grid = new Grid();
            for (int i = 0; i < 4; i++) grid.ColumnDefinitions.Add(new ColumnDefinition());
            for (int i = 0; i < 3; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            for (int i = 0; i < ButtonNames.Length; i++)
            {
                var (button, name, _) = ButtonNames[i];
                var tile = new KeyTile(name, canRename: true, button == DeviceButton.Record ? 50 : 68);
                Grid.SetRow(tile, i / 4);
                Grid.SetColumn(tile, i % 4);
                if (button == DeviceButton.Record) Grid.SetColumnSpan(tile, 4);
                tile.SetKey += () => EditKey(shift, button, $"{name}, {setName}, Switch {_switch}");
                tile.Rename += () => RenameKey(shift, button);
                tile.Clear += () => Change(p => p[new Layer(_switch, shift), button] = null);
                _tiles[(shift, button)] = tile;
                grid.Children.Add(tile);
            }

            var stack = new StackPanel();
            stack.Children.Add(new TextBlock { Text = setName, FontWeight = FontWeights.SemiBold, Margin = new Thickness(4, 0, 0, 4) });
            stack.Children.Add(grid);
            var card = new Border { Child = stack, CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(2), Padding = new Thickness(6), Margin = new Thickness(4) };
            _sets[shift] = card;
            Sets.Children.Add(card);
        }
        ShowActiveSet(null);
    }

    private void BuildAxes()
    {
        TiltOutput.ItemsSource = TiltOutputs.Select(o => o.Text).ToList();
        TwistOutput.ItemsSource = TwistOutputs.Select(o => o.Text).ToList();
        Add(TiltUp, DeviceButton.TiltUp, "Up", (p, k) => p.Tilt = p.Tilt with { Up = k });
        Add(TiltDown, DeviceButton.TiltDown, "Down", (p, k) => p.Tilt = p.Tilt with { Down = k });
        Add(TiltLeft, DeviceButton.TiltLeft, "Left", (p, k) => p.Tilt = p.Tilt with { Left = k });
        Add(TiltRight, DeviceButton.TiltRight, "Right", (p, k) => p.Tilt = p.Tilt with { Right = k });
        Add(TwistLeft, DeviceButton.TwistLeft, "Left", (p, k) => p.Twist = p.Twist with { Left = k });
        Add(TwistRight, DeviceButton.TwistRight, "Right", (p, k) => p.Twist = p.Twist with { Right = k });

        void Add(ContentControl place, DeviceButton direction, string name, Action<Profile, KeyChord?> set)
        {
            var tile = new KeyTile(name, canRename: false, 50);
            tile.SetKey += () =>
            {
                if (AskForKey($"{(IsTwist(direction) ? "twist" : "tilt")} {name.ToLowerInvariant()}", out var chord)) Change(p => set(p, chord));
            };
            tile.Clear += () => Change(p => set(p, null));
            _directions[direction] = tile;
            place.Content = tile;
        }
    }

    private static bool IsTwist(DeviceButton direction) => direction is DeviceButton.TwistLeft or DeviceButton.TwistRight;

    /// <summary>Copies the latest device state to the window. Runs on a timer so drawing never delays input.</summary>
    private void ShowDevice()
    {
        if (!IsVisible) return;
        bool connected = _device.IsConnected;
        var state = _mapper.State;
        Status.Text = connected ? "Device connected" : "Device not found. Plug it in and it will connect.";
        StatusLight.SetResourceReference(Shape.FillProperty, connected ? "SystemFillColorSuccessBrush" : "SystemFillColorCautionBrush");

        if (connected && Follow.IsChecked == true && state.Layer.Switch != _switch)
        {
            _switch = state.Layer.Switch;
            _loading = true;
            _switches[_switch - 1].IsChecked = true;
            _loading = false;
            ShowKeys();
        }
        bool showingLayer = connected && state.Layer.Switch == _switch;
        ShowActiveSet(showingLayer ? state.Layer.Shift : null);
        foreach (var ((shift, button), tile) in _tiles)
            tile.IsDown = showingLayer && shift == state.Layer.Shift && (state.Pressed & button) != 0;

        var tilt = _profile.Tilt;
        var twist = _profile.Twist;
        var (x, y) = AxisMath.Orient(state, tilt);
        TiltPicture.Show(x, y, tilt.DeadZone);
        TwistPicture.Show(AxisMath.Orient(state, twist), twist.DeadZone);
        var directions = AxisMath.Directions(state, tilt, twist, DeviceButton.None);
        foreach (var (direction, tile) in _directions) tile.IsDown = connected && (directions & direction) != 0;

        var (count, average, max) = _mapper.Timing;
        Timing.Text = count == 0 ? "Key delay: no keys sent yet" : $"Key delay: {average:F2} ms average, {max:F2} ms longest, {count} sent";
    }

    private void ShowActiveSet(ShiftKeys? active)
    {
        foreach (var (shift, card) in _sets)
            card.SetResourceReference(Border.BorderBrushProperty, shift == active ? "AccentFillColorDefaultBrush" : "CardStrokeColorDefaultBrush");
    }

    private void ShowKeys()
    {
        bool controller = Controller.IsChecked == true;
        foreach (var ((shift, button), tile) in _tiles)
        {
            var binding = _profile[new Layer(_switch, shift), button];
            var pad = ButtonNames.First(b => b.Button == button).Pad;
            tile.Show(binding?.Name ?? binding?.Chord.ToString(), controller ? pad : "Not set", binding is { Name: not null } ? $"{binding.Name}: {binding.Chord}" : null);
        }

        foreach (var (direction, tile) in _directions)
        {
            var output = IsTwist(direction) ? _profile.Twist.Output : _profile.Tilt.Output;
            tile.IsEnabled = output == AxisOutput.Keys;
            if (output == AxisOutput.Keys) tile.Show(_profile.KeyFor(default, direction)?.ToString(), "Not set");
            else tile.Show(null, output == AxisOutput.Controller ? "Stick" : "Nothing");
        }
    }

    private void ShowProfile()
    {
        _loading = true;
        TiltOutput.SelectedIndex = Array.FindIndex(TiltOutputs, o => o.Output == _profile.Tilt.Output);
        TiltZone.Value = ToPercent(_profile.Tilt.DeadZone);
        TiltReverseX.IsChecked = _profile.Tilt.ReverseX;
        TiltReverseY.IsChecked = _profile.Tilt.ReverseY;
        TwistOutput.SelectedIndex = Array.FindIndex(TwistOutputs, o => o.Output == _profile.Twist.Output);
        TwistZone.Value = ToPercent(_profile.Twist.DeadZone);
        TwistReverse.IsChecked = _profile.Twist.Reverse;
        GameButton.Content = _profile.Game is { } game ? IOPath.GetFileName(game) : "Choose...";
        GameButton.ToolTip = _profile.Game ?? "Choose the game this profile is for";
        ShowZones();
        _loading = false;
        ShowKeys();
    }

    private void ShowZones()
    {
        TiltZoneText.Text = $"{TiltZone.Value:F0}%";
        TwistZoneText.Text = $"{TwistZone.Value:F0}%";
    }

    private static double ToPercent(int deadZone) => Math.Round(deadZone * 100.0 / AxisMath.Max);

    private static int FromPercent(double percent) => (int)Math.Round(Math.Round(percent) * AxisMath.Max / 100);

    private void AxisEdited(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        ShowZones();
        Change(p =>
        {
            p.Tilt = p.Tilt with
            {
                Output = TiltOutputs[TiltOutput.SelectedIndex].Output,
                DeadZone = FromPercent(TiltZone.Value),
                ReverseX = TiltReverseX.IsChecked == true,
                ReverseY = TiltReverseY.IsChecked == true,
            };
            p.Twist = p.Twist with
            {
                Output = TwistOutputs[TwistOutput.SelectedIndex].Output,
                DeadZone = FromPercent(TwistZone.Value),
                Reverse = TwistReverse.IsChecked == true,
            };
        });
    }

    private void EditKey(ShiftKeys shift, DeviceButton button, string target)
    {
        var layer = new Layer(_switch, shift); // fixed now, so moving the switch meanwhile does not change the target
        if (!AskForKey(target, out var chord)) return;
        Change(p => p[layer, button] = chord is null ? null : new Binding(chord, p[layer, button]?.Name));
    }

    private void RenameKey(ShiftKeys shift, DeviceButton button)
    {
        var layer = new Layer(_switch, shift);
        if (_profile[layer, button] is not { } binding)
        {
            Warn("Set a key first, then give it a name.");
            return;
        }
        var dialog = new TextDialog(this, "Name this key", $"What does {binding.Chord} do?", binding.Name ?? "");
        if (dialog.ShowDialog() == true) Change(p => p[layer, button] = binding with { Name = dialog.Value.Length == 0 ? null : dialog.Value });
    }

    private bool AskForKey(string target, out KeyChord? chord)
    {
        var dialog = new KeyDialog(this, target);
        _mapper.Enabled = false;
        bool chosen = dialog.ShowDialog() == true;
        _mapper.Enabled = SendKeys.IsChecked == true;
        chord = dialog.Chord;
        return chosen;
    }

    private void Change(Action<Profile> change)
    {
        _mapper.Edit(change);
        _device.SetLeds(_mapper.Leds);
        UpdatePad();
        ShowKeys();
        // Delayed, so that dragging a slider writes the file once.
        _saveSoon.Stop();
        _saveSoon.Start();
    }

    private void SendKeysChanged(object sender, RoutedEventArgs e)
    {
        if (!_loading) _mapper.Enabled = SendKeys.IsChecked == true;
    }

    private async void ControllerChanged(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        await SetController(Controller.IsChecked == true);
        if (_closed) return;
        _settings = _settings with { Controller = Controller.IsChecked == true };
        _settings.Save();
    }

    private async Task SetController(bool on)
    {
        Controller.IsEnabled = false;
        string? error = null;
        // Plugging in can take a second, so it is kept off the window thread.
        var pad = on ? await Task.Run(() => VirtualController.TryCreate(out error)) : null;
        if (_closed)
        {
            pad?.Dispose();
            return;
        }
        DetachPad()?.Dispose();
        lock (_padGate) _pad = pad;
        UpdatePad();
        _loading = true;
        Controller.IsChecked = pad is not null;
        _loading = false;
        Controller.IsEnabled = true;
        ShowKeys();
        if (on && pad is null) Warn(error ?? "The controller could not be started.");
    }

    private void UpdatePad()
    {
        lock (_padGate) _pad?.Submit(_mapper.Pad);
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

    /// <summary>The saved profiles, plus the current one if it is kept somewhere else.</summary>
    private List<string> ProfilePaths()
    {
        var paths = Directory.Exists(Settings.ProfileFolder) ? Directory.GetFiles(Settings.ProfileFolder, "*.json").ToList() : [];
        if (!paths.Contains(_profilePath, StringComparer.OrdinalIgnoreCase)) paths.Add(_profilePath);
        return paths;
    }

    private void ListProfiles()
    {
        _loading = true;
        var items = ProfilePaths().Order(StringComparer.CurrentCultureIgnoreCase).Select(p => new ProfileItem(p)).ToList();
        Profiles.ItemsSource = items;
        Profiles.SelectedItem = items.First(p => p.Path.Equals(_profilePath, StringComparison.OrdinalIgnoreCase));
        _loading = false;
    }

    private sealed record ProfileItem(string Path)
    {
        public override string ToString() => IOPath.GetFileNameWithoutExtension(Path);
    }

    private void ProfileChosen(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || Profiles.SelectedItem is not ProfileItem item) return;
        if (!OpenProfile(item.Path)) ListProfiles();
    }

    private void NewClicked(object sender, RoutedEventArgs e) => AddProfile("New profile", new Profile());

    private void CopyClicked(object sender, RoutedEventArgs e)
    {
        var copy = Profile.FromJson(_profile.ToJson());
        copy.Game = null; // a game loads one profile, and that stays the original
        AddProfile("Copy profile", copy);
    }

    private void AddProfile(string title, Profile profile)
    {
        var dialog = new TextDialog(this, title, "Name, such as the game it is for:", "");
        if (dialog.ShowDialog() != true || dialog.Value.Length == 0) return;
        if (dialog.Value.IndexOfAny(IOPath.GetInvalidFileNameChars()) >= 0)
        {
            Warn("A profile name cannot contain any of these: \\ / : * ? \" < > |");
            return;
        }
        var path = IOPath.Combine(Settings.ProfileFolder, dialog.Value + ".json");
        if (File.Exists(path))
        {
            Warn($"There is already a profile called {dialog.Value}.");
            return;
        }
        UseProfile(profile, path);
        Save();
    }

    private void GameClicked(object sender, RoutedEventArgs e)
    {
        var dialog = new GameDialog(this, _profile.Game);
        if (dialog.ShowDialog() != true) return;
        Change(p => p.Game = dialog.Game);
        ShowProfile();
    }

    private void StartWithWindowsChanged(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        bool on = StartWithWindows.IsChecked == true;
        if (!StartUp.Set(on)) Warn("Windows did not allow the start-up setting to be changed.");
        _settings = _settings with { StartWithWindows = on };
        _settings.Save();
    }

    private void FollowGameChanged(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        _inFront = null;
        _settings = _settings with { FollowGame = FollowGame.IsChecked == true };
        _settings.Save();
    }

    /// <summary>
    /// Loads a profile when its game comes to the front. Nothing changes on leaving the game,
    /// and a profile picked by hand stays until a game with its own profile comes forward.
    /// </summary>
    private void CheckGame()
    {
        if (FollowGame.IsChecked != true || OwnedWindows.Count > 0) return;
        if (Games.InFront() is not { } program || program == _inFront) return;
        _inFront = program;
        if (_saveSoon.IsEnabled) Save();
        var path = Games.FindProfile(ProfilePaths(), program, _profilePath);
        if (path is not null && !path.Equals(_profilePath, StringComparison.OrdinalIgnoreCase)) OpenProfile(path);
    }

    private void OpenClicked(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "Profiles (*.json)|*.json" };
        if (dialog.ShowDialog(this) == true) OpenProfile(dialog.FileName);
    }

    private bool OpenProfile(string path)
    {
        try
        {
            UseProfile(Profile.Load(path), IOPath.GetFullPath(path));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            Warn($"Could not open {path}\n\n{ex.Message}");
            return false;
        }
        RememberProfile();
        return true;
    }

    private void UseProfile(Profile profile, string path)
    {
        if (_saveSoon.IsEnabled) Save(); // changes still waiting belong to the profile being left
        _profile = profile;
        _profilePath = path;
        _mapper.SetProfile(profile);
        _device.SetLeds(_mapper.Leds);
        UpdatePad();
        ListProfiles();
        ShowProfile();
        ProfileChanged?.Invoke(ProfileName);
    }

    private void Save()
    {
        _saveSoon.Stop();
        try
        {
            _profile.Save(_profilePath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Warn($"Could not save {_profilePath}\n\n{ex.Message}");
            return;
        }
        RememberProfile();
    }

    private void RememberProfile()
    {
        if (_settings.LastProfile == _profilePath) return;
        _settings = _settings with { LastProfile = _profilePath };
        _settings.Save();
    }

    /// <summary>An unused file name, so a profile that failed to open is never overwritten.</summary>
    private static string FreePath(string name)
    {
        for (int i = 1; ; i++)
        {
            var path = IOPath.Combine(Settings.ProfileFolder, $"{name} {i}.json");
            if (!File.Exists(path)) return path;
        }
    }

    private void Warn(string message)
    {
        if (IsVisible && !_closed) MessageBox.Show(this, message, "Strategic Commander", MessageBoxButton.OK, MessageBoxImage.Warning);
        else MessageBox.Show(message, "Strategic Commander", MessageBoxButton.OK, MessageBoxImage.Warning);
    }
}
