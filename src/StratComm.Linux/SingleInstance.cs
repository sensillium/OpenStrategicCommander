using System.Net.Sockets;

namespace StratComm.App;

/// <summary>Keeps the app to one copy per user. Starting it again asks the first copy to open its window.</summary>
internal sealed class SingleInstance : IDisposable
{
    private readonly FileStream _lock;
    private readonly Socket _listener;
    private readonly string _socketPath;

    /// <summary>Raised on a background thread when the app is started again.</summary>
    public event Action? Asked;

    private SingleInstance(FileStream @lock, Socket listener, string socketPath)
    {
        (_lock, _listener, _socketPath) = (@lock, listener, socketPath);
        _ = Listen();
    }

    /// <summary>Returns null if another copy is running, after telling it.</summary>
    public static SingleInstance? TryStart()
    {
        // Private to the user and emptied at sign-out. The settings folder stands in where there is none.
        var folder = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR") is { Length: > 0 } runtime ? runtime : Settings.Folder;
        Directory.CreateDirectory(folder);
        var socketPath = Path.Combine(folder, "strategic-commander.sock");

        FileStream held;
        try
        {
            // The system drops this lock however the app ends, so a crash cannot leave it behind.
            held = new FileStream(Path.Combine(folder, "strategic-commander.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException)
        {
            try
            {
                using var other = NewSocket();
                other.Connect(new UnixDomainSocketEndPoint(socketPath));
            }
            catch (SocketException)
            {
                Console.Error.WriteLine("Strategic Commander is already running but did not answer.");
            }
            return null;
        }

        File.Delete(socketPath);
        var listener = NewSocket();
        listener.Bind(new UnixDomainSocketEndPoint(socketPath));
        listener.Listen();
        return new SingleInstance(held, listener, socketPath);
    }

    private static Socket NewSocket() => new(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);

    private async Task Listen()
    {
        try
        {
            while (true)
            {
                using var caller = await _listener.AcceptAsync().ConfigureAwait(false);
                Asked?.Invoke();
            }
        }
        catch (Exception ex) when (ex is SocketException or ObjectDisposedException)
        {
            // Closing down.
        }
    }

    public void Dispose()
    {
        _listener.Dispose();
        File.Delete(_socketPath);
        _lock.Dispose();
    }
}
