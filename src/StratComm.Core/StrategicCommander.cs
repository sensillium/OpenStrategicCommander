using System.Diagnostics;

namespace StratComm.Core;

/// <summary>
/// Connection to a Strategic Commander through the HID driver built into Windows or Linux.
/// Reports are delivered on a dedicated high-priority thread; lights are written from another thread,
/// so a slow light update can never hold up input.
/// </summary>
public sealed class StrategicCommander : IDisposable
{
    private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(2);

    private readonly ManualResetEvent _stop = new(false);
    private readonly AutoResetEvent _ledsChanged = new(false);
    private readonly Thread _reader;
    private readonly Thread _ledWriter;
    private readonly Lock _gate = new();
    private IHidLink? _link;
    private LedState _leds;

    /// <summary>Raised on the reader thread when the device is opened, with its current state.</summary>
    public event Action<DeviceState>? Connected;

    /// <summary>Raised on the reader thread when the device goes away.</summary>
    public event Action? Disconnected;

    /// <summary>Raised on the reader thread for each report, with the Stopwatch timestamp of its arrival.</summary>
    public event Action<DeviceState, long>? StateReceived;

    public bool IsConnected { get; private set; }

    /// <summary>True when the device is plugged in but the system does not let this user open it.</summary>
    public bool AccessDenied { get; private set; }

    public StrategicCommander()
    {
        _reader = new Thread(ReadLoop) { IsBackground = true, Name = "Device input", Priority = ThreadPriority.Highest };
        _ledWriter = new Thread(LedLoop) { IsBackground = true, Name = "Device lights" };
    }

    public void Start()
    {
        _reader.Start();
        _ledWriter.Start();
    }

    /// <summary>Queues a light update and returns immediately. Only the latest state is sent.</summary>
    public void SetLeds(LedState leds)
    {
        lock (_gate)
        {
            if (_leds == leds) return;
            _leds = leds;
        }
        _ledsChanged.Set();
    }

    public void Dispose()
    {
        _stop.Set();
        if (_reader.IsAlive)
        {
            // Repeated because the thread may be just about to start a read when the first cancel is issued.
            do
            {
                lock (_gate)
                {
                    _link?.CancelRead();
                }
            } while (!_reader.Join(20));
        }
        if (_ledWriter.IsAlive) _ledWriter.Join();
    }

    private void ReadLoop()
    {
        var buffer = new byte[DeviceState.ReportLength];
        do
        {
            if (!TryOpen(out var initial)) continue;
            IsConnected = true;
            Connected?.Invoke(initial);
            _ledsChanged.Set();

            while (!_stop.WaitOne(0) && _link!.Read(buffer, out int read))
            {
                long arrived = Stopwatch.GetTimestamp();
                if (DeviceState.TryParse(buffer.AsSpan(0, read), out var state)) StateReceived?.Invoke(state, arrived);
            }

            IsConnected = false;
            Disconnected?.Invoke();
            Close();
        } while (!_stop.WaitOne(RetryInterval));
    }

    private void LedLoop()
    {
        WaitHandle[] signals = [_stop, _ledsChanged];
        while (WaitHandle.WaitAny(signals) == 1) WriteLeds(null);
    }

    private void WriteLeds(LedState? value)
    {
        IHidLink? link;
        LedState leds;
        lock (_gate)
        {
            link = _link;
            leds = value ?? _leds;
        }
        if (link is null) return;
        try
        {
            // Outside the lock, because the input thread takes it in SetLeds.
            var report = leds.ToFeatureReport();
            if (!link.SetFeature(report, out int error)) Trace.WriteLine($"Setting lights failed: {error}");
        }
        catch (ObjectDisposedException)
        {
            // Unplugged in between. The lights are sent again on reconnection.
        }
    }

    private bool TryOpen(out DeviceState initial)
    {
        initial = DeviceState.Idle;
        var result = OperatingSystem.IsWindows() ? WindowsHidLink.TryOpen(out var link) : HidrawLink.TryOpen(out link);
        AccessDenied = result == HidOpenResult.Denied;
        if (link is null) return false;

        // The device only reports changes, so ask for the switch position it is in now.
        var report = new byte[DeviceState.ReportLength];
        report[0] = DeviceState.ReportId;
        if (link.GetInput(report)) DeviceState.TryParse(report, out initial);

        lock (_gate) _link = link;
        return true;
    }

    private void Close()
    {
        if (_stop.WaitOne(0)) WriteLeds(default(LedState));
        lock (_gate)
        {
            _link?.Dispose();
            _link = null;
        }
    }
}
