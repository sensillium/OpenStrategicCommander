// Self-contained tests: no packages needed. Run with: dotnet run --project src/StratComm.Tests
using StratComm.Core;

int failed = 0;
void Check(string name, object? expected, object? actual)
{
    bool ok = Equals(expected, actual);
    if (!ok) failed++;
    Console.WriteLine(ok ? $"pass  {name}" : $"FAIL  {name}: expected {expected}, got {actual}");
}
DeviceState Parse(string hex)
{
    if (!DeviceState.TryParse(Convert.FromHexString(hex.Replace("-", "")), out var s)) throw new Exception("rejected " + hex);
    return s;
}

// Reports captured from a real device.
Check("button 1", DeviceButton.Button1, Parse("01-00-00-00-00-01-30").Pressed);
Check("button 6", DeviceButton.Button6, Parse("01-00-00-00-00-20-30").Pressed);
Check("minus", DeviceButton.Minus, Parse("01-00-00-00-00-80-30").Pressed);
Check("shift 3", new Layer(1, ShiftKeys.Shift3), Parse("01-00-00-00-00-00-34").Layer);
Check("switch 2", 2, Parse("01-00-00-00-00-00-20").Layer.Switch);
Check("switch 3 with record", (3, DeviceButton.Record), (Parse("01-00-00-00-00-00-18").Layer.Switch, Parse("01-00-00-00-00-00-18").Pressed));
Check("small x", 25, Parse("01-19-00-00-00-00-10").X);
// Constructed from the bit layout.
Check("x minimum", (-512, 0, 0), (Parse("01-00-02-00-00-00-30").X, Parse("01-00-02-00-00-00-30").Y, Parse("01-00-02-00-00-00-30").Twist));
Check("y maximum", (0, 511, 0), (Parse("01-00-FC-07-00-00-30").X, Parse("01-00-FC-07-00-00-30").Y, Parse("01-00-FC-07-00-00-30").Twist));
Check("twist -1", (0, 0, -1), (Parse("01-00-00-F0-3F-00-30").X, Parse("01-00-00-F0-3F-00-30").Y, Parse("01-00-00-F0-3F-00-30").Twist));
Check("wrong id rejected", false, DeviceState.TryParse(new byte[7], out _));
Check("short report rejected", false, DeviceState.TryParse(new byte[] { 1, 0 }, out _));

var leds = new LedState().With(Led.Button2, LedMode.Blink).With(Led.Record, LedMode.On);
Check("led report", "01-08-10", BitConverter.ToString(leds.ToFeatureReport()));
Check("led on replaces blink", "01-04-10", BitConverter.ToString(leds.With(Led.Button2, LedMode.On).ToFeatureReport()));

var a = new KeyCode(0x41, 0x1E, false);
var b = new KeyCode(0x42, 0x30, false);
var layer1 = new Layer(1, ShiftKeys.None);
var profile = new Profile();
profile[layer1, DeviceButton.Button1] = new Binding(new KeyChord(a, Ctrl: true), "Attack");
profile[layer1, DeviceButton.Button2] = new Binding(new KeyChord(b, Ctrl: true));
profile[new Layer(1, ShiftKeys.Shift1), DeviceButton.Button1] = new Binding(new KeyChord(b));

var sent = new Recorder();
var mapper = new Mapper(sent);
mapper.SetProfile(profile);
DeviceState On(DeviceButton pressed, ShiftKeys shift = ShiftKeys.None) => new(0, 0, 0, pressed, new Layer(1, shift));
string Step(DeviceState s) { sent.Log.Clear(); mapper.Process(s, 0); return string.Join(" ", sent.Log); }

Check("press sends modifier first", "+1D +1E", Step(On(DeviceButton.Button1)));
Check("held button does not repeat", "", Step(On(DeviceButton.Button1)));
Check("shared Ctrl pressed once", "+30", Step(On(DeviceButton.Button1 | DeviceButton.Button2)));
Check("shared Ctrl stays down", "-1E", Step(On(DeviceButton.Button2)));
Check("last release frees Ctrl", "-30 -1D", Step(On(DeviceButton.None)));
Step(On(DeviceButton.Button1));
Check("layer change keeps key", "", Step(On(DeviceButton.Button1, ShiftKeys.Shift1)));
Check("release matches original press", "-1E -1D", Step(On(DeviceButton.None, ShiftKeys.Shift1)));
Check("shift layer key", "+30", Step(On(DeviceButton.Button1, ShiftKeys.Shift1)));
sent.Log.Clear();
mapper.ReleaseAll();
Check("release all", "-30", string.Join(" ", sent.Log));
Check("late release is silent", "", Step(On(DeviceButton.None)));
Check("mapped button is kept from controller", PadButtons.None, mapper.Pad.Buttons);
mapper.Enabled = false;
Check("disabled sends nothing", "", Step(On(DeviceButton.Button1)));
Check("disabled key goes to controller", PadButtons.A, mapper.Pad.Buttons);
Step(On(DeviceButton.None));
Check("controller button released", PadButtons.None, mapper.Pad.Buttons);

var tilt = new TiltSettings(DeadZone: 0);
var twist = new TwistSettings(DeadZone: 0);
var pad = PadReport.From(new DeviceState(0, -512, 511, DeviceButton.None, new Layer(1, ShiftKeys.Shift2)), DeviceButton.Button1 | DeviceButton.Plus, tilt, twist);
Check("controller report", new PadReport(PadButtons.A | PadButtons.Start, 0, 255, 0, short.MaxValue, short.MaxValue, 0), pad);
Check("controller at rest", new PadReport(), PadReport.From(DeviceState.Idle, DeviceButton.None, new TiltSettings(), new TwistSettings()));
short LeftX(int x, TiltSettings t) => PadReport.From(DeviceState.Idle with { X = x }, DeviceButton.None, t, twist).LeftX;
Check("inside dead zone", (short)0, LeftX(100, new TiltSettings(DeadZone: 100)));
Check("full tilt past dead zone", short.MaxValue, LeftX(511, new TiltSettings(DeadZone: 100)));
Check("reversed tilt", (short)-short.MaxValue, LeftX(511, new TiltSettings(DeadZone: 100, ReverseX: true)));
Check("tilt switched off", (short)0, LeftX(511, new TiltSettings(AxisOutput.Off)));

var steer = new Profile
{
    Tilt = new TiltSettings(AxisOutput.Keys, 100, Up: new KeyChord(a), Right: new KeyChord(b)),
    Twist = new TwistSettings(AxisOutput.Keys, 100, Left: new KeyChord(b, Ctrl: true)),
};
mapper.Enabled = true;
mapper.SetProfile(steer);
DeviceState Move(int x, int y, int turn = 0) => new(x, y, turn, DeviceButton.None, layer1);
Check("small tilt sends nothing", "", Step(Move(60, 60)));
Check("tilt away sends up", "+1E", Step(Move(0, -300)));
Check("diagonal adds right", "+30", Step(Move(300, -300)));
Check("edge of dead zone holds", "-30", Step(Move(0, -95)));
Check("centre lets go", "-1E", Step(Move(0, 0)));
Check("twist left", "+1D +30", Step(Move(0, 0, -200)));
Check("controller ignores key axes", (short)0, mapper.Pad.RightX);
Check("twist back", "-30 -1D", Step(Move(0, 0)));

var copy = Profile.FromJson(profile.ToJson());
Check("profile round trip", profile.ToJson(), copy.ToJson());
Check("profile keeps key and name", new Binding(new KeyChord(a, Ctrl: true), "Attack"), copy[layer1, DeviceButton.Button1]);
Check("profile keeps tilt", steer.Tilt, Profile.FromJson(steer.ToJson()).Tilt);
steer.Twist = new TwistSettings(DeadZone: 0);
Check("profile keeps zero dead zone", steer.Twist, Profile.FromJson(steer.ToJson()).Twist);
var old = Profile.FromJson("[{\"Switch\":2,\"Shift\":\"Shift1\",\"Button\":\"Button3\",\"Chord\":{\"Key\":{\"VirtualKey\":65,\"ScanCode\":30}}}]");
Check("first version profile opens", new Binding(new KeyChord(a)), old[new Layer(2, ShiftKeys.Shift1), DeviceButton.Button3]);
Check("leds show mapped buttons", new LedState(0x0005), copy.LedsFor(layer1));

var folder = Directory.CreateTempSubdirectory("stratcomm-tests").FullName;
string Store(string name, string? game)
{
    var path = Path.Combine(folder, name + ".json");
    new Profile { Game = game }.Save(path);
    return path;
}
var desktop = Store("Desktop", null);
var first = Store("First", @"C:\Games\One\game.exe");
var second = Store("Second", @"C:\Games\Two\game.exe");
var variant = Store("Variant", @"C:\Games\One\game.exe");
var broken = Path.Combine(folder, "Broken.json");
File.WriteAllText(broken, "{ not a profile");
string[] all = [broken, desktop, variant, second, first];
Check("game finds its profile", first, Games.FindProfile(all, @"c:\games\one\GAME.exe", desktop));
Check("same file name elsewhere is another game", second, Games.FindProfile(all, @"C:\Games\Two\game.exe", desktop));
Check("chosen variant is kept", variant, Games.FindProfile(all, @"C:\Games\One\game.exe", variant));
Check("unknown program has no profile", null, Games.FindProfile(all, @"C:\Windows\notepad.exe", desktop));

// Linux key codes. The scan codes are what profiles made on Windows hold.
Check("letter keeps its number", (ushort)30, LinuxKeys.ToLinux(a));
Check("extended arrow", (ushort)103, LinuxKeys.ToLinux(new KeyCode(0x26, 0x48, true)));
Check("number pad 8 is not an arrow", (ushort)72, LinuxKeys.ToLinux(new KeyCode(0x68, 0x48, false)));
Check("pause", (ushort)119, LinuxKeys.ToLinux(new KeyCode(0x13, 0x45, false)));
Check("num lock", (ushort)69, LinuxKeys.ToLinux(new KeyCode(0x90, 0x45, true)));
Check("right ctrl from Windows", (ushort)97, LinuxKeys.ToLinux(new KeyCode(0x11, 0x1D, true)));
Check("key without a scan code", (ushort)114, LinuxKeys.ToLinux(new KeyCode(0xAE, 0, false)));
Check("unknown key is not sent", null, LinuxKeys.ToLinux(new KeyCode(0xFF, 0x7F, false)));
Check("every Linux key survives a profile", "", string.Join(" ", LinuxKeys.All.Where(c => LinuxKeys.ToLinux(LinuxKeys.FromLinux(c)!.Value) != c)));
Check("modifiers match combinations", (KeyCode.Ctrl, KeyCode.Shift, KeyCode.Alt, KeyCode.Win), (LinuxKeys.FromLinux(29)!.Value, LinuxKeys.FromLinux(42)!.Value, LinuxKeys.FromLinux(56)!.Value, LinuxKeys.FromLinux(125)!.Value));
Check("key name", "Page Up", LinuxKeys.NameOf(new KeyCode(0x21, 0x49, true)));

if (OperatingSystem.IsLinux())
{
    var library = Directory.CreateDirectory(Path.Combine(folder, "library")).FullName;
    var game = Path.Combine(library, "Game.exe");
    File.WriteAllText(game, "");
    var drives = Directory.CreateDirectory(Path.Combine(folder, "prefix", "dosdevices")).FullName;
    Directory.CreateSymbolicLink(Path.Combine(drives, "s:"), library);
    Directory.CreateSymbolicLink(Path.Combine(folder, "link"), library);
    string? Environment(string name) => name == "WINEPREFIX" ? Path.Combine(folder, "prefix") : null;
    Check("wine system drive", game, LinuxGames.ToLinuxPath("Z:" + game.Replace('/', '\\'), Environment));
    Check("wine other drive", game, LinuxGames.ToLinuxPath(@"S:\Game.exe", Environment));
    Check("links are followed", game, LinuxGames.ToLinuxPath("Z:" + Path.Combine(folder, "link", "Game.exe"), Environment));
    Check("wine unknown drive", @"Q:\Game.exe", LinuxGames.ToLinuxPath(@"Q:\Game.exe", Environment));
    Check("program of a process", LinuxGames.RealPath(System.Environment.ProcessPath!), LinuxGames.PathOf(System.Environment.ProcessId));
}
Directory.Delete(folder, recursive: true);

Console.WriteLine(failed == 0 ? "All tests passed." : $"{failed} test(s) failed.");
return failed == 0 ? 0 : 1;

sealed class Recorder : IKeySender
{
    public List<string> Log { get; } = [];
    public void Send(IReadOnlyList<(KeyCode Key, bool Down)> events) =>
        Log.AddRange(events.Select(e => (e.Down ? "+" : "-") + e.Key.ScanCode.ToString("X2")));
}
