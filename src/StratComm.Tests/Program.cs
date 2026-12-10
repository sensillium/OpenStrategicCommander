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
profile[layer1, DeviceButton.Button1] = new KeyChord(a, Ctrl: true);
profile[layer1, DeviceButton.Button2] = new KeyChord(b, Ctrl: true);
profile[new Layer(1, ShiftKeys.Shift1), DeviceButton.Button1] = new KeyChord(b);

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
Check("mapped button is kept from controller", DeviceButton.None, mapper.Unmapped);
mapper.Enabled = false;
Check("disabled sends nothing", "", Step(On(DeviceButton.Button1)));
Check("disabled key goes to controller", DeviceButton.Button1, mapper.Unmapped);
Step(On(DeviceButton.None));
Check("controller button released", DeviceButton.None, mapper.Unmapped);

var pad = PadReport.From(new DeviceState(-512, -512, 511, DeviceButton.None, new Layer(1, ShiftKeys.Shift2)), DeviceButton.Button1 | DeviceButton.Plus);
Check("controller report", new PadReport(PadButtons.A | PadButtons.Start, 0, 255, short.MinValue, short.MaxValue, short.MaxValue, 0), pad);
Check("controller at rest", new PadReport(), PadReport.From(DeviceState.Idle, DeviceButton.None));

var copy = Profile.FromJson(profile.ToJson());
Check("profile round trip", profile.ToJson(), copy.ToJson());
Check("profile keeps chord", new KeyChord(a, Ctrl: true), copy[layer1, DeviceButton.Button1]);
Check("leds show mapped buttons", new LedState(0x0005), copy.LedsFor(layer1));

Console.WriteLine(failed == 0 ? "All tests passed." : $"{failed} test(s) failed.");
return failed == 0 ? 0 : 1;

sealed class Recorder : IKeySender
{
    public List<string> Log { get; } = [];
    public void Send(IReadOnlyList<(KeyCode Key, bool Down)> events) =>
        Log.AddRange(events.Select(e => (e.Down ? "+" : "-") + e.Key.ScanCode.ToString("X2")));
}
