using System.Collections.Concurrent;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PoE2Companion.App.Services;

/// <summary>
/// Shared, UI-thread-safe ImageSource cache for all Minigame &amp; Case Simulator artwork.
/// Prevents WPF from creating duplicate BitmapImage decoders or cross-thread Freezable crashes.
/// </summary>
public static class CaseImageCache
{
    private static readonly ConcurrentDictionary<string, ImageSource?> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static ImageSource? Get(string? uriString)
    {
        if (string.IsNullOrWhiteSpace(uriString))
            return null;

        if (Cache.TryGetValue(uriString, out var cached))
            return cached;

        // Never instantiate unfrozen WPF BitmapImages on a background thread (causes cross-thread crash!)
        var disp = Application.Current?.Dispatcher;
        if (disp is not null && !disp.CheckAccess())
            return null;

        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.UriSource = new Uri(uriString, UriKind.Absolute);
            bmp.DecodePixelWidth = 140;
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            bmp.EndInit();

            if (!bmp.IsDownloading && bmp.CanFreeze)
                bmp.Freeze();
            else
                bmp.DownloadCompleted += (_, _) =>
                {
                    if (bmp.CanFreeze) bmp.Freeze();
                };

            Cache[uriString] = bmp;
            return bmp;
        }
        catch
        {
            Cache[uriString] = null;
            return null;
        }
    }
}
