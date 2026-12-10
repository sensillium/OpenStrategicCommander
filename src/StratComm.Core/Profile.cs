using System.Text.Json;
using System.Text.Json.Serialization;

namespace StratComm.Core;

/// <summary>The keys given to each button on each layer.</summary>
public sealed class Profile
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly Dictionary<(Layer, DeviceButton), KeyChord> _keys = [];

    public sealed record Entry(int Switch, ShiftKeys Shift, DeviceButton Button, KeyChord Chord);

    public KeyChord? this[Layer layer, DeviceButton button]
    {
        get => _keys.GetValueOrDefault((layer, button));
        set
        {
            if (value is null) _keys.Remove((layer, button));
            else _keys[(layer, button)] = value;
        }
    }

    /// <summary>Lights every button that does something on this layer.</summary>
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

    public string ToJson() => JsonSerializer.Serialize(
        _keys.Select(k => new Entry(k.Key.Item1.Switch, k.Key.Item1.Shift, k.Key.Item2, k.Value))
            .OrderBy(e => e.Switch).ThenBy(e => e.Shift).ThenBy(e => e.Button), Json);

    public static Profile FromJson(string json)
    {
        var profile = new Profile();
        foreach (var e in JsonSerializer.Deserialize<List<Entry>>(json, Json) ?? [])
        {
            if (e?.Chord is null) throw new JsonException("A profile entry has no key.");
            profile[new Layer(e.Switch, e.Shift), e.Button] = e.Chord;
        }
        return profile;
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
