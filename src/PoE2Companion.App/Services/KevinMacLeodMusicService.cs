using System.Windows.Media;

namespace PoE2Companion.App.Services;

/// <summary>
/// Streams a rotation of Kevin MacLeod's 7 most iconic royalty-free tracks (CC BY 3.0 / Incompetech)
/// with automatic track cycling, skip controls, and master volume synchronization.
/// </summary>
public sealed class KevinMacLeodMusicService : IDisposable
{
    public sealed record TrackInfo(string Title, string Url);

    public static IReadOnlyList<TrackInfo> Playlist { get; } =
    [
        new("Monkeys Spinning Monkeys", "https://incompetech.com/music/royalty-free/mp3-royaltyfree/Monkeys%20Spinning%20Monkeys.mp3"),
        new("Sneaky Snitch", "https://incompetech.com/music/royalty-free/mp3-royaltyfree/Sneaky%20Snitch.mp3"),
        new("Fluffing a Duck", "https://incompetech.com/music/royalty-free/mp3-royaltyfree/Fluffing%20a%20Duck.mp3"),
        new("Scheming Weasel (Faster)", "https://incompetech.com/music/royalty-free/mp3-royaltyfree/Scheming%20Weasel%20faster.mp3"),
        new("Carefree", "https://incompetech.com/music/royalty-free/mp3-royaltyfree/Carefree.mp3"),
        new("Investigations", "https://incompetech.com/music/royalty-free/mp3-royaltyfree/Investigations.mp3"),
        new("Pixel Peeker Polka (Faster)", "https://incompetech.com/music/royalty-free/mp3-royaltyfree/Pixel%20Peeker%20Polka%20-%20faster.mp3")
    ];

    private readonly MediaPlayer _player = new();
    private int _currentIndex;
    private bool _isPlaying;
    private double _volume = 0.35;
    private int _consecutiveFailures;

    public event EventHandler<string>? TrackChanged;

    public bool IsPlaying => _isPlaying;
    public string CurrentTrackTitle => Playlist[_currentIndex].Title;

    public double Volume
    {
        get => _volume;
        set
        {
            _volume = Math.Clamp(value, 0.0, 1.0);
            _player.Volume = _volume * 0.45; // Keep background music pleasant beneath SFX
        }
    }

    public KevinMacLeodMusicService()
    {
        _player.Volume = _volume * 0.45;
        _player.MediaEnded += (_, _) =>
        {
            _consecutiveFailures = 0;
            if (_isPlaying)
                NextTrack();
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
    }

    public void Toggle()
    {
        if (_isPlaying) Stop();
        else PlayCurrent();
    }

    public void PlayCurrent()
    {
        try
        {
            _isPlaying = true;
            var track = Playlist[_currentIndex];
            _player.Open(new Uri(track.Url, UriKind.Absolute));
            _player.Volume = _volume * 0.45;
            _player.Play();
            TrackChanged?.Invoke(this, track.Title);
        }
        catch
        {
            _isPlaying = false;
        }
    }

    public void Stop()
    {
        _isPlaying = false;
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
        try { _player.Close(); } catch { }
    }
}
