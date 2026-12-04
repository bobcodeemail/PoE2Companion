using System.IO;
using System.Text;

namespace PoE2Companion.Windows;

public sealed record GameWindowState(
    bool IsGameRunningAndFocused,
    IntPtr WindowHandle,
    string? ExecutablePath,
    int Left,
    int Top,
    int Width,
    int Height);

/// <summary>
/// Tracks Path of Exile 2 foreground window state and bounds using Win32 window/process-path queries.
/// Performs zero process memory access.
/// </summary>
public sealed class GameWindowTracker : IDisposable
{
    private static readonly HashSet<string> PoE2ProcessNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "PathOfExile.exe",
        "PathOfExileSteam.exe",
        "PathOfExile_x64.exe",
        "PathOfExile_x64Steam.exe",
        "PathOfExile2.exe",
        "PathOfExile2_x64.exe",
        "PathOfExile2Steam.exe"
    };

    private Timer? _timer;
    private GameWindowState _lastState = new(false, IntPtr.Zero, null, 0, 0, 0, 0);

    public event EventHandler<GameWindowState>? StateChanged;

    public GameWindowState CurrentState => _lastState;
    public IntPtr LastKnownGameWindowHandle { get; private set; } = IntPtr.Zero;
    public (int Left, int Top, int Width, int Height)? LastKnownGameBounds { get; private set; }

    public void Start()
    {
        _timer ??= new Timer(_ => Poll(), null, TimeSpan.Zero, TimeSpan.FromMilliseconds(250));
    }

    public void Stop()
    {
        _timer?.Dispose();
        _timer = null;
    }

    private void Poll()
    {
        var hwnd = NativeMethods.GetForegroundWindow();
        if (hwnd == IntPtr.Zero)
        {
            UpdateState(new GameWindowState(false, IntPtr.Zero, null, 0, 0, 0, 0));
            return;
        }

        _ = NativeMethods.GetWindowThreadProcessId(hwnd, out var pid);
        var exePath = TryGetProcessPath(pid);
        var exeName = exePath is not null ? Path.GetFileName(exePath) : null;
        var isPoE = exeName is not null && PoE2ProcessNames.Contains(exeName);

        if (isPoE && NativeMethods.GetWindowRect(hwnd, out var rect))
        {
            LastKnownGameWindowHandle = hwnd;
            LastKnownGameBounds = (rect.Left, rect.Top, rect.Width, rect.Height);
            UpdateState(new GameWindowState(true, hwnd, exePath, rect.Left, rect.Top, rect.Width, rect.Height));
        }
        else
        {
            UpdateState(new GameWindowState(false, hwnd, exePath, 0, 0, 0, 0));
        }
    }

    private void UpdateState(GameWindowState next)
    {
        if (next == _lastState)
            return;
        _lastState = next;
        StateChanged?.Invoke(this, next);
    }

    private static string? TryGetProcessPath(uint pid)
    {
        if (pid == 0)
            return null;

        var handle = NativeMethods.OpenProcess(NativeMethods.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (handle == IntPtr.Zero)
            return null;

        try
        {
            var sb = new StringBuilder(1024);
            uint size = (uint)sb.Capacity;
            return NativeMethods.QueryFullProcessImageName(handle, 0, sb, ref size)
                ? sb.ToString()
                : null;
        }
        finally
        {
            NativeMethods.CloseHandle(handle);
        }
    }

    public void Dispose() => Stop();
}
