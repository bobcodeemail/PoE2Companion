using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Media;

namespace PoE2Companion.App.Services;

/// <summary>
/// Streams &amp; locally pre-caches a rotation of Kevin MacLeod's 8 iconic royalty-free tracks
/// (including Suave Standpipe) so playback starts instantaneously on click.
/// </summary>
public sealed class KevinMacLeodMusicService : IDisposable
{
    public sealed record TrackInfo(string Title, string FileName, string Url);

    public static IReadOnlyList<TrackInfo> BuiltInPlaylist { get; } =
    [
        new("Monkeys Spinning Monkeys", "monkeys_spinning_monkeys.mp3", "https://incompetech.com/music/royalty-free/mp3-royaltyfree/Monkeys%20Spinning%20Monkeys.mp3"),
        new("Sneaky Snitch", "sneaky_snitch.mp3", "https://incompetech.com/music/royalty-free/mp3-royaltyfree/Sneaky%20Snitch.mp3"),
        new("Suave Standpipe", "suave_standpipe.mp3", "https://incompetech.com/music/royalty-free/mp3-royaltyfree/Suave%20Standpipe.mp3"),
        new("Bossa Antigua (Chill Lo-Fi)", "bossa_antigua.mp3", "https://incompetech.com/music/royalty-free/mp3-royaltyfree/Bossa%20Antigua.mp3"),
        new("Airport Lounge (Smooth Jazz)", "airport_lounge.mp3", "https://incompetech.com/music/royalty-free/mp3-royaltyfree/Airport%20Lounge.mp3"),
        new("Lobby Time (Chill Beats)", "lobby_time.mp3", "https://incompetech.com/music/royalty-free/mp3-royaltyfree/Lobby%20Time.mp3"),
        new("Cool Vibes (Midnight Lo-Fi)", "cool_vibes.mp3", "https://incompetech.com/music/royalty-free/mp3-royaltyfree/Cool%20Vibes.mp3"),
        new("Local Forecast - Elevator", "local_forecast_elevator.mp3", "https://incompetech.com/music/royalty-free/mp3-royaltyfree/Local%20Forecast%20-%20Elevator.mp3"),
        new("Fluffing a Duck", "fluffing_a_duck.mp3", "https://incompetech.com/music/royalty-free/mp3-royaltyfree/Fluffing%20a%20Duck.mp3"),
        new("Scheming Weasel (Faster)", "scheming_weasel_faster.mp3", "https://incompetech.com/music/royalty-free/mp3-royaltyfree/Scheming%20Weasel%20faster.mp3"),
        new("Carefree", "carefree.mp3", "https://incompetech.com/music/royalty-free/mp3-royaltyfree/Carefree.mp3"),
        new("Investigations", "investigations.mp3", "https://incompetech.com/music/royalty-free/mp3-royaltyfree/Investigations.mp3"),
        new("Pixel Peeker Polka (Faster)", "pixel_peeker_polka_faster.mp3", "https://incompetech.com/music/royalty-free/mp3-royaltyfree/Pixel%20Peeker%20Polka%20-%20faster.mp3")
    ];

    public static List<TrackInfo> Playlist { get; } = LoadPlaylistWithCustomTracks();

    private static List<TrackInfo> LoadPlaylistWithCustomTracks()
    {
        var list = new List<TrackInfo>();
        try
        {
            var customDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "PoE2Companion", "CustomMusic");
            Directory.CreateDirectory(customDir);
            foreach (var file in Directory.GetFiles(customDir, "*.*")
                         .Where(f => f.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".wav", StringComparison.OrdinalIgnoreCase))
                         .OrderBy(f => f))
            {
                list.Add(new TrackInfo($"♪ {Path.GetFileNameWithoutExtension(file)}", file, file));
            }
        }
        catch { }

        list.AddRange(BuiltInPlaylist);
        return list;
    }

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(25) };

    private readonly MediaPlayer _player = new();
    private readonly string _cacheDir;
    private CancellationTokenSource? _loadCts;
    private int _currentIndex;
    private bool _isPlaying;
    private double _volume = 0.55;
    private int _consecutiveFailures;

    public event EventHandler<string>? TrackChanged;

    public bool IsPlaying => _isPlaying;
    public bool IsLoopingCurrentTrack { get; set; }
    public int CurrentTrackIndex => _currentIndex;
    public string CurrentTrackTitle => Playlist[_currentIndex].Title;

    public void SelectTrack(int index, bool autoPlayIfPlaying = true)
    {
        if (index < 0 || index >= Playlist.Count)
            return;
        _currentIndex = index;
        _consecutiveFailures = 0;
        if (_isPlaying || autoPlayIfPlaying)
            PlayCurrent();
        else
            TrackChanged?.Invoke(this, Playlist[_currentIndex].Title);
    }

    public double Volume
    {
        get => _volume;
        set
        {
            _volume = Math.Clamp(value, 0.0, 1.0);
            _player.Volume = _volume * 0.55;
        }
    }

    public KevinMacLeodMusicService()
    {
        _cacheDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PoE2Companion", "MusicCache");
        Directory.CreateDirectory(_cacheDir);

        _player.Volume = _volume * 0.55;
        _player.MediaEnded += (_, _) =>
        {
            _consecutiveFailures = 0;
            if (!_isPlaying) return;
            if (IsLoopingCurrentTrack)
            {
                _player.Position = TimeSpan.Zero;
                _player.Play();
            }
            else
            {
                NextTrack();
            }
        };
        _player.MediaOpened += (_, _) => _consecutiveFailures = 0;
        _player.MediaFailed += (_, _) =>
        {
            if (!_isPlaying) return;
            _consecutiveFailures++;
            if (_consecutiveFailures < Playlist.Count)
                NextTrack();
            else
                Stop();
        };

        // Pre-warm the first two tracks silently in the background so clicking Play starts INSTANTLY!
        _ = PreCacheTrackAsync(Playlist[0]);
        _ = PreCacheTrackAsync(Playlist[1]);
    }

    private async Task PreCacheTrackAsync(TrackInfo track)
    {
        try
        {
            if (Path.IsPathRooted(track.Url) && File.Exists(track.Url))
                return;

            var localPath = Path.Combine(_cacheDir, track.FileName);
            if (File.Exists(localPath) && new FileInfo(localPath).Length > 100_000)
                return;

            var bytes = await Http.GetByteArrayAsync(track.Url);
            var tmp = localPath + ".pre.tmp";
            await File.WriteAllBytesAsync(tmp, bytes);
            if (!File.Exists(localPath))
                File.Move(tmp, localPath, overwrite: true);
            else
                try { File.Delete(tmp); } catch { }
        }
        catch { }
    }

    public void Toggle()
    {
        if (_isPlaying) Stop();
        else PlayCurrent();
    }

    public void PlayCurrent()
    {
        _isPlaying = true;
        _loadCts?.Cancel();
        _loadCts?.Dispose();
        var cts = new CancellationTokenSource();
        _loadCts = cts;

        var track = Playlist[_currentIndex];

        // Pre-cache the NEXT track in the rotation while this one plays so skips are instant too!
        var nextTrack = Playlist[(_currentIndex + 1) % Playlist.Count];
        _ = PreCacheTrackAsync(nextTrack);

        if (Path.IsPathRooted(track.Url) && File.Exists(track.Url))
        {
            PlayLocalFile(track.Url, track.Title);
            return;
        }

        var localPath = Path.Combine(_cacheDir, track.FileName);
        if (File.Exists(localPath) && new FileInfo(localPath).Length > 100_000)
        {
            PlayLocalFile(localPath, track.Title);
            return;
        }

        TrackChanged?.Invoke(this, $"Loading {track.Title}...");
        _ = DownloadAndPlayAsync(track, localPath, cts.Token);
    }

    private async Task DownloadAndPlayAsync(TrackInfo track, string localPath, CancellationToken ct)
    {
        try
        {
            var bytes = await Http.GetByteArrayAsync(track.Url, ct);
            if (ct.IsCancellationRequested || !_isPlaying) return;

            var tmp = localPath + ".tmp";
            await File.WriteAllBytesAsync(tmp, bytes, ct);
            File.Move(tmp, localPath, overwrite: true);

            if (ct.IsCancellationRequested || !_isPlaying) return;
            Application.Current?.Dispatcher.Invoke(() =>
            {
                if (_isPlaying && !ct.IsCancellationRequested)
                    PlayLocalFile(localPath, track.Title);
            });
        }
        catch
        {
            if (ct.IsCancellationRequested || !_isPlaying) return;
            _consecutiveFailures++;
            Application.Current?.Dispatcher.Invoke(() =>
            {
                if (_isPlaying && _consecutiveFailures < Playlist.Count)
                    NextTrack();
                else
                    Stop();
            });
        }
    }

    private void PlayLocalFile(string localPath, string title)
    {
        try
        {
            _player.Stop();
            _player.Open(new Uri(localPath, UriKind.Absolute));
            _player.Volume = _volume * 0.55;
            _player.Play();
            TrackChanged?.Invoke(this, title);
        }
        catch
        {
            _isPlaying = false;
        }
    }

    public void Stop()
    {
        _isPlaying = false;
        _loadCts?.Cancel();
        try { _player.Stop(); } catch { }
    }

    public void NextTrack()
    {
        _currentIndex = (_currentIndex + 1) % Playlist.Count;
        if (_isPlaying) PlayCurrent();
        else TrackChanged?.Invoke(this, Playlist[_currentIndex].Title);
    }

    public void PrevTrack()
    {
        _currentIndex = (_currentIndex - 1 + Playlist.Count) % Playlist.Count;
        if (_isPlaying) PlayCurrent();
        else TrackChanged?.Invoke(this, Playlist[_currentIndex].Title);
    }

    public void Dispose()
    {
        Stop();
        _loadCts?.Dispose();
        try { _player.Close(); } catch { }
    }
}
