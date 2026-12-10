using System.Diagnostics;

namespace StratComm.Core;

/// <summary>
/// Turns button changes into key presses. A key stays down for as long as its button does, and the
/// key that was pressed is the one released, even if the switch or a Shift button moved in between.
/// </summary>
public sealed class Mapper(IKeySender sender)
{
    private static readonly DeviceButton[] Buttons = Enum.GetValues<DeviceButton>().Where(b => b != DeviceButton.None).ToArray();

    private readonly Lock _gate = new();
    private readonly Dictionary<DeviceButton, KeyChord> _held = [];
    private readonly Dictionary<KeyCode, int> _down = [];
    private readonly List<(KeyCode, bool)> _events = [];
    private Profile _profile = new();
    private DeviceState _state = DeviceState.Idle;
    private bool _enabled = true;
    private DeviceButton _unmapped;
    private long _sends, _totalTicks, _maxTicks;

    public DeviceState State { get { lock (_gate) return _state; } }

    /// <summary>Buttons held down that did not send a key, for use by a virtual controller.</summary>
    public DeviceButton Unmapped { get { lock (_gate) return _unmapped; } }

    /// <summary>When false, buttons send nothing. Turning it off releases held keys.</summary>
    public bool Enabled
    {
        get { lock (_gate) return _enabled; }
        set
        {
            lock (_gate)
            {
                _enabled = value;
                if (!value) ReleaseAllLocked();
            }
        }
    }

    /// <summary>Time from a report arriving to Windows accepting its key press.</summary>
    public (long Count, double AverageMs, double MaxMs) Timing
    {
        get
        {
            lock (_gate)
            {
                double ms = 1000.0 / Stopwatch.Frequency;
                return (_sends, _sends == 0 ? 0 : _totalTicks * ms / _sends, _maxTicks * ms);
            }
        }
    }

    public LedState Leds { get { lock (_gate) return _profile.LedsFor(_state.Layer); } }

    public void SetProfile(Profile profile)
    {
        lock (_gate) _profile = profile;
    }

    public void SetKey(Layer layer, DeviceButton button, KeyChord? chord)
    {
        lock (_gate) _profile[layer, button] = chord;
    }

    /// <summary>Accepts the state at connection without treating held buttons as new presses.</summary>
    public void Reset(DeviceState state)
    {
        lock (_gate)
        {
            ReleaseAllLocked();
            _unmapped = DeviceButton.None;
            _state = state;
        }
    }

    public void Process(DeviceState state, long arrived)
    {
        lock (_gate)
        {
            var changed = state.Pressed ^ _state.Pressed;
            _state = state;
            if (changed == DeviceButton.None) return;

            foreach (var button in Buttons)
            {
                if ((changed & button) == 0) continue;
                if ((state.Pressed & button) == 0)
                {
                    Release(button);
                    _unmapped &= ~button;
                }
                else if (_enabled && _profile[state.Layer, button] is { } chord) Press(button, chord);
                else _unmapped |= button;
            }
            if (_events.Count == 0) return;

            Flush();
            long ticks = Stopwatch.GetTimestamp() - arrived;
            _sends++;
            _totalTicks += ticks;
            _maxTicks = Math.Max(_maxTicks, ticks);
        }
    }

    public void ReleaseAll()
    {
        lock (_gate) ReleaseAllLocked();
    }

    /// <summary>
    /// Runs the press path once so the first real press does not wait for it to be compiled (about 15 ms).
    /// The only thing sent to Windows is the release of F24, which is not down.
    /// </summary>
    public static void WarmUp()
    {
        var f24 = new KeyCode(0x87, 0x76, false);
        var mapper = new Mapper(new NullKeySender());
        mapper.SetKey(DeviceState.Idle.Layer, DeviceButton.Button1, new KeyChord(f24, Ctrl: true));
        mapper.Process(DeviceState.Idle with { Pressed = DeviceButton.Button1 }, Stopwatch.GetTimestamp());
        mapper.Process(DeviceState.Idle, Stopwatch.GetTimestamp());
        new SendInputKeySender().Send([(f24, false)]);
    }

    private sealed class NullKeySender : IKeySender
    {
        public void Send(IReadOnlyList<(KeyCode Key, bool Down)> events) { }
    }

    private void ReleaseAllLocked()
    {
        foreach (var button in _held.Keys.ToArray()) Release(button);
        Flush();
    }

    private void Press(DeviceButton button, KeyChord chord)
    {
        _held[button] = chord;
        // Counted, so two buttons sharing Ctrl do not release it from under each other.
        foreach (var key in chord.Sequence())
        {
            int count = _down.GetValueOrDefault(key);
            _down[key] = count + 1;
            if (count == 0) _events.Add((key, true));
        }
    }

    private void Release(DeviceButton button)
    {
        if (!_held.Remove(button, out var chord)) return;
        foreach (var key in chord.Sequence().Reverse())
        {
            if (--_down[key] > 0) continue;
            _down.Remove(key);
            _events.Add((key, false));
        }
    }

    private void Flush()
    {
        sender.Send(_events);
        _events.Clear();
    }
}
