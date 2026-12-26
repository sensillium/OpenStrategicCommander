using System.Text.Json;
using System.Text.Json.Serialization;

namespace StratComm.Core;

/// <summary>A key given to a button, with an optional name such as "Inventory".</summary>
public sealed record Binding(KeyChord Chord, string? Name = null);

/// <summary>Everything the device does in one game: a key for each button on each layer, plus tilt and twist.</summary>
public sealed class Profile
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly Dictionary<(Layer, DeviceButton), Binding> _keys = [];

    public sealed record Entry(int Switch, ShiftKeys Shift, DeviceButton Button, KeyChord Chord, string? Name = null);

    private sealed record Document(
        string? Game,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] TiltFile? Tilt,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] TwistFile? Twist,
        List<Entry>? Buttons);

    // The dead zone is always written, because 0 is a real choice and would otherwise be left out.
    private sealed record TiltFile(
        [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] AxisOutput Output,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] int DeadZone,
        bool ReverseX, bool ReverseY, KeyChord? Up, KeyChord? Down, KeyChord? Left, KeyChord? Right);

    private sealed record TwistFile(
        [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] AxisOutput Output,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] int DeadZone,
        bool Reverse, KeyChord? Left, KeyChord? Right);

    /// <summary>Full path of the program this profile is for. A path, because different games can share a file name.</summary>
    public string? Game { get; set; }

    public TiltSettings Tilt { get; set; } = new();

    public TwistSettings Twist { get; set; } = new();

    public Binding? this[Layer layer, DeviceButton button]
    {
        get => _keys.GetValueOrDefault((layer, button));
        set
        {
            if (value is null) _keys.Remove((layer, button));
            else _keys[(layer, button)] = value;
        }
    }

    /// <summary>The key for a button, or for a tilt or twist direction, which are the same on every layer.</summary>
    public KeyChord? KeyFor(Layer layer, DeviceButton button) => button switch
    {
        DeviceButton.TiltUp => Tilt.Up,
        DeviceButton.TiltDown => Tilt.Down,
        DeviceButton.TiltLeft => Tilt.Left,
        DeviceButton.TiltRight => Tilt.Right,
        DeviceButton.TwistLeft => Twist.Left,
        DeviceButton.TwistRight => Twist.Right,
        _ => this[layer, button]?.Chord,
    };

    /// <summary>Lights every button that has a key on this layer.</summary>
    public LedState LedsFor(Layer layer)
    {
        var leds = new LedState();
        for (var led = Led.Button1; led <= Led.Record; led++)
        {
            var button = led == Led.Record ? DeviceButton.Record : (DeviceButton)(1 << (int)led);
            if (this[layer, button] is not null) leds = leds.With(led, LedMode.On);
        }
        return leds;
    }

    public string ToJson() => JsonSerializer.Serialize(new Document(
        Game,
        new TiltFile(Tilt.Output, Tilt.DeadZone, Tilt.ReverseX, Tilt.ReverseY, Tilt.Up, Tilt.Down, Tilt.Left, Tilt.Right),
        new TwistFile(Twist.Output, Twist.DeadZone, Twist.Reverse, Twist.Left, Twist.Right),
        _keys.Select(k => new Entry(k.Key.Item1.Switch, k.Key.Item1.Shift, k.Key.Item2, k.Value.Chord, k.Value.Name))
            .OrderBy(e => e.Switch).ThenBy(e => e.Shift).ThenBy(e => e.Button).ToList()), Json);

    public static Profile FromJson(string json)
    {
        // The first version of the app saved only the list of buttons.
        var document = json.AsSpan().TrimStart().StartsWith("[")
            ? new Document(null, null, null, JsonSerializer.Deserialize<List<Entry>>(json, Json))
            : JsonSerializer.Deserialize<Document>(json, Json) ?? throw new JsonException("The profile is empty.");

        var profile = new Profile { Game = document.Game };
        if (document.Tilt is { } tilt)
            profile.Tilt = new TiltSettings(tilt.Output, Limit(tilt.DeadZone), tilt.ReverseX, tilt.ReverseY, tilt.Up, tilt.Down, tilt.Left, tilt.Right);
        if (document.Twist is { } twist)
            profile.Twist = new TwistSettings(twist.Output, Limit(twist.DeadZone), twist.Reverse, twist.Left, twist.Right);
        foreach (var e in document.Buttons ?? [])
        {
            if (e?.Chord is null) throw new JsonException("A profile entry has no key.");
            profile[new Layer(e.Switch, e.Shift), e.Button] = new Binding(e.Chord, e.Name);
        }
        return profile;

        static int Limit(int deadZone) => Math.Clamp(deadZone, 0, AxisMath.Max - 1);
    }

    public static Profile Load(string path) => FromJson(File.ReadAllText(path));

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temporary = path + ".tmp";
        File.WriteAllText(temporary, ToJson());
        File.Move(temporary, path, overwrite: true);
    }
}
