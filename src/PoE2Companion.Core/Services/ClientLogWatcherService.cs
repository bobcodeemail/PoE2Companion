using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using PoE2Companion.Core.Models;

namespace PoE2Companion.Core.Services;

/// <summary>
/// Offset-tracked tail watcher for Path of Exile 2's Client.txt log file.
/// Parses zone entry and scene transitions completely locally.
/// </summary>
public sealed partial class ClientLogWatcherService : IDisposable
{
    [GeneratedRegex(@"^(?<ts>\d{4}/\d{2}/\d{2}\s+\d{2}:\d{2}:\d{2}).*?Generating level\s+(?<level>\d+)\s+area\s+""(?<area>[^""]+)""\s+with seed", RegexOptions.Compiled)]
    private static partial Regex GeneratingAreaRegex();

    [GeneratedRegex(@"^(?<ts>\d{4}/\d{2}/\d{2}\s+\d{2}:\d{2}:\d{2}).*?\[SCENE\]\s+Set Source\s+\[(?<area>.+?)\]", RegexOptions.Compiled)]
    private static partial Regex SceneSourceRegex();

    [GeneratedRegex(@"^(?<ts>\d{4}/\d{2}/\d{2}\s+\d{2}:\d{2}:\d{2}).*?You have entered (?<area>.+?)\.$", RegexOptions.Compiled)]
    private static partial Regex EnteredAreaRegex();

    private readonly Lock _sync = new();
    private Timer? _pollTimer;
    private string? _logPath;
    private long _lastOffset;
    private bool _disposed;

    public event EventHandler<ZoneChangeEvent>? ZoneChanged;

    public string? CurrentLogPath => _logPath;

    public static ZoneChangeEvent? TryParseLine(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
            return null;

        var genMatch = GeneratingAreaRegex().Match(line);
        if (genMatch.Success)
        {
            var ts = ParseTimestamp(genMatch.Groups["ts"].Value);
            int? level = int.TryParse(genMatch.Groups["level"].Value, out var l) ? l : null;
            return new ZoneChangeEvent(ts, genMatch.Groups["area"].Value, level, line);
        }

        var enteredMatch = EnteredAreaRegex().Match(line);
        if (enteredMatch.Success)
        {
            var ts = ParseTimestamp(enteredMatch.Groups["ts"].Value);
            return new ZoneChangeEvent(ts, enteredMatch.Groups["area"].Value.Trim(), null, line);
        }

        var sceneMatch = SceneSourceRegex().Match(line);
        if (sceneMatch.Success)
        {
            var ts = ParseTimestamp(sceneMatch.Groups["ts"].Value);
            return new ZoneChangeEvent(ts, sceneMatch.Groups["area"].Value.Trim(), null, line);
        }

        return null;
    }

    public static string? TryDetectDefaultClientLogPath()
    {
        var candidates = new[]
        {
            @"C:\Program Files (x86)\Grinding Gear Games\Path of Exile 2\logs\Client.txt",
            @"C:\Program Files (x86)\Steam\steamapps\common\Path of Exile 2\logs\Client.txt",
            @"D:\SteamLibrary\steamapps\common\Path of Exile 2\logs\Client.txt",
            @"E:\SteamLibrary\steamapps\common\Path of Exile 2\logs\Client.txt",
            @"D:\Games\Path of Exile 2\logs\Client.txt",
            @"E:\Games\Path of Exile 2\logs\Client.txt"
        };

        return candidates.FirstOrDefault(File.Exists);
    }

    public void Start(string logPath, bool seekToEnd = true)
    {
        lock (_sync)
        {
            StopInternal();
            _logPath = logPath;
            _lastOffset = seekToEnd && File.Exists(logPath)
                ? new FileInfo(logPath).Length
                : 0;

            _pollTimer = new Timer(_ => PollFile(), null, TimeSpan.FromMilliseconds(250), TimeSpan.FromMilliseconds(400));
        }
    }

    public void Stop()
    {
        lock (_sync)
        {
            StopInternal();
        }
    }

    private void StopInternal()
    {
        _pollTimer?.Dispose();
        _pollTimer = null;
    }

    private void PollFile()
    {
        string? path;
        long offset;
        lock (_sync)
        {
            path = _logPath;
            offset = _lastOffset;
        }

        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return;

        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (fs.Length < offset)
                offset = 0; // log rotated/truncated

            if (fs.Length == offset)
                return;

            fs.Seek(offset, SeekOrigin.Begin);
            using var reader = new StreamReader(fs, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);

            var events = new List<ZoneChangeEvent>();
            while (reader.ReadLine() is { } line)
            {
                if (TryParseLine(line) is { } evt)
                    events.Add(evt);
            }

            lock (_sync)
            {
                _lastOffset = fs.Position;
            }

            foreach (var evt in events)
                ZoneChanged?.Invoke(this, evt);
        }
        catch
        {
            // Ignore transient file-lock errors while game writes to Client.txt
        }
    }

    private static DateTimeOffset ParseTimestamp(string raw)
    {
        if (DateTime.TryParseExact(raw, "yyyy/MM/dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var dt))
            return new DateTimeOffset(dt);
        return DateTimeOffset.Now;
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        Stop();
    }
}
