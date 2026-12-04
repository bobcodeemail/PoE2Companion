using System.Text.Json;
using PoE2Companion.Core.Models;

namespace PoE2Companion.Core.Services;

/// <summary>
/// 100% local speedrun & campaign split timer with PB comparison and JSON import/export.
/// </summary>
public sealed class SpeedrunTimerService
{
    private readonly List<SpeedrunSplit> _splits = [];
    private readonly Dictionary<string, TimeSpan> _personalBests = new(StringComparer.OrdinalIgnoreCase);

    private DateTimeOffset? _startedAt;
    private TimeSpan _accumulatedBeforePause = TimeSpan.Zero;
    private bool _isRunning;
    private bool _isPaused;

    public bool IsRunning => _isRunning;
    public bool IsPaused => _isPaused;
    public IReadOnlyList<SpeedrunSplit> Splits => _splits;

    public TimeSpan Elapsed
    {
        get
        {
            if (!_isRunning)
                return _accumulatedBeforePause;
            if (_isPaused || _startedAt is null)
                return _accumulatedBeforePause;
            return _accumulatedBeforePause + (DateTimeOffset.UtcNow - _startedAt.Value);
        }
    }

    public void LoadPersonalBests(IReadOnlyDictionary<string, TimeSpan> pbs)
    {
        _personalBests.Clear();
        foreach (var kv in pbs)
            _personalBests[kv.Key] = kv.Value;
    }

    public IReadOnlyDictionary<string, TimeSpan> GetPersonalBests() =>
        new Dictionary<string, TimeSpan>(_personalBests, StringComparer.OrdinalIgnoreCase);

    public void Start(DateTimeOffset? nowUtc = null)
    {
        _splits.Clear();
        _accumulatedBeforePause = TimeSpan.Zero;
        _startedAt = nowUtc ?? DateTimeOffset.UtcNow;
        _isRunning = true;
        _isPaused = false;
    }

    public void Pause(DateTimeOffset? nowUtc = null)
    {
        if (!_isRunning || _isPaused || _startedAt is null)
            return;
        _accumulatedBeforePause += (nowUtc ?? DateTimeOffset.UtcNow) - _startedAt.Value;
        _startedAt = null;
        _isPaused = true;
    }

    public void Resume(DateTimeOffset? nowUtc = null)
    {
        if (!_isRunning || !_isPaused)
            return;
        _startedAt = nowUtc ?? DateTimeOffset.UtcNow;
        _isPaused = false;
    }

    public void Reset()
    {
        _splits.Clear();
        _accumulatedBeforePause = TimeSpan.Zero;
        _startedAt = null;
        _isRunning = false;
        _isPaused = false;
    }

    public SpeedrunSplit? RecordZoneSplit(string zoneName, TimeSpan? explicitElapsed = null)
    {
        if (!_isRunning || string.IsNullOrWhiteSpace(zoneName))
            return null;

        // Avoid duplicate consecutive splits for the same zone
        if (_splits.Count > 0 && _splits[^1].ZoneName.Equals(zoneName, StringComparison.OrdinalIgnoreCase))
            return null;

        var splitTime = explicitElapsed ?? Elapsed;
        TimeSpan? pb = _personalBests.TryGetValue(zoneName, out var best) ? best : null;

        if (pb is null || splitTime < pb.Value)
            _personalBests[zoneName] = splitTime;

        var split = new SpeedrunSplit(zoneName, splitTime, pb);
        _splits.Add(split);
        return split;
    }

    public string ExportSplitsJson() =>
        JsonSerializer.Serialize(new
        {
            exportedAtUtc = DateTimeOffset.UtcNow,
            elapsedSeconds = Elapsed.TotalSeconds,
            splits = _splits.Select(s => new
            {
                zone = s.ZoneName,
                seconds = s.SplitTime.TotalSeconds,
                personalBestSeconds = s.PersonalBestTime?.TotalSeconds
            })
        }, new JsonSerializerOptions { WriteIndented = true });
}
