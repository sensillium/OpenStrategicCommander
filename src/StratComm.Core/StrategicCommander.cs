using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace StratComm.Core;

/// <summary>
/// Connection to a Strategic Commander through the HID driver built into Windows.
/// Reports are delivered on a dedicated high-priority thread; lights are written from another thread,
/// so a slow light update can never hold up input.
/// </summary>
public sealed class StrategicCommander : IDisposable
{
    private const string HardwareId = "vid_045e&pid_0033";
    private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(2);

    private readonly ManualResetEvent _stop = new(false);
    private readonly AutoResetEvent _ledsChanged = new(false);
    private readonly Thread _reader;
    private readonly Thread _ledWriter;
    private readonly Lock _gate = new();
    private SafeFileHandle? _readHandle;
    private SafeFileHandle? _featureHandle;
    private LedState _leds;

    /// <summary>Raised on the reader thread when the device is opened, with its current state.</summary>
    public event Action<DeviceState>? Connected;

    /// <summary>Raised on the reader thread when the device goes away.</summary>
    public event Action? Disconnected;

    /// <summary>Raised on the reader thread for each report, with the Stopwatch timestamp of its arrival.</summary>
    public event Action<DeviceState, long>? StateReceived;

    public bool IsConnected { get; private set; }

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
                    if (_readHandle is { IsClosed: false }) Native.CancelIoEx(_readHandle, IntPtr.Zero);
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

            while (!_stop.WaitOne(0) && Native.ReadFile(_readHandle!, buffer, buffer.Length, out int read, IntPtr.Zero))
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
        SafeFileHandle? handle;
        LedState leds;
        lock (_gate)
        {
            handle = _featureHandle;
            leds = value ?? _leds;
        }
        if (handle is null) return;
        try
        {
            // Outside the lock, because the input thread takes it in SetLeds.
            var report = leds.ToFeatureReport();
            if (!Native.HidD_SetFeature(handle, report, report.Length))
                Trace.WriteLine($"Setting lights failed: {Marshal.GetLastPInvokeError()}");
        }
        catch (ObjectDisposedException)
        {
            // Unplugged in between. The lights are sent again on reconnection.
        }
    }

    private bool TryOpen(out DeviceState initial)
    {
        initial = DeviceState.Idle;
        if (FindDevicePath() is not { } path) return false;

        // Two handles: Windows serialises calls on one synchronous handle, so a light update
        // on the reading handle would wait until the next input report arrived.
        var read = Native.CreateFile(path, Native.GenericRead, Native.ShareReadWrite, IntPtr.Zero, Native.OpenExisting, 0, IntPtr.Zero);
        var feature = Native.CreateFile(path, Native.GenericRead | Native.GenericWrite, Native.ShareReadWrite, IntPtr.Zero, Native.OpenExisting, 0, IntPtr.Zero);
        if (read.IsInvalid || feature.IsInvalid)
        {
            read.Dispose();
            feature.Dispose();
            return false;
        }

        // The device only reports changes, so ask for the switch position it is in now.
        var report = new byte[DeviceState.ReportLength];
        report[0] = DeviceState.ReportId;
        if (Native.HidD_GetInputReport(feature, report, report.Length)) DeviceState.TryParse(report, out initial);

        lock (_gate)
        {
            _readHandle = read;
            _featureHandle = feature;
        }
        return true;
    }

    private void Close()
    {
        if (_stop.WaitOne(0)) WriteLeds(default(LedState));
        lock (_gate)
        {
            _readHandle?.Dispose();
            _featureHandle?.Dispose();
            _readHandle = null;
            _featureHandle = null;
        }
    }

    private static string? FindDevicePath()
    {
        Native.HidD_GetHidGuid(out var hid);
        var set = Native.SetupDiGetClassDevs(ref hid, IntPtr.Zero, IntPtr.Zero, Native.DigcfPresent | Native.DigcfDeviceInterface);
        if (set == new IntPtr(-1)) return null;
        try
        {
            var item = new Native.DeviceInterfaceData { Size = Marshal.SizeOf<Native.DeviceInterfaceData>() };
            for (int i = 0; Native.SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref hid, i, ref item); i++)
            {
                Native.SetupDiGetDeviceInterfaceDetail(set, ref item, IntPtr.Zero, 0, out int size, IntPtr.Zero);
                if (size <= 0) continue;
                var detail = Marshal.AllocHGlobal(size);
                try
                {
                    Marshal.WriteInt32(detail, 8); // sizeof(SP_DEVICE_INTERFACE_DETAIL_DATA_W) on x64
                    if (!Native.SetupDiGetDeviceInterfaceDetail(set, ref item, detail, size, out _, IntPtr.Zero)) continue;
                    var path = Marshal.PtrToStringUni(detail + 4);
                    if (path?.Contains(HardwareId, StringComparison.OrdinalIgnoreCase) == true) return path;
                }
                finally
                {
                    Marshal.FreeHGlobal(detail);
                }
            }
            return null;
        }
        finally
        {
            Native.SetupDiDestroyDeviceInfoList(set);
        }
    }
}
