using System.Collections.Concurrent;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PoE2Companion.App.Services;

/// <summary>
/// Shared, memory-bounded ImageSource cache for all Minigame & Case Simulator artwork.
/// Prevents WPF from creating hundreds of duplicate BitmapImage decoders / HTTP streams
/// across multi-track reels, inventory lists, and upgrader grids.
/// </summary>
public static class CaseImageCache
{
    private static readonly ConcurrentDictionary<string, ImageSource?> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static ImageSource? Get(string? uriString)
    {
        if (string.IsNullOrWhiteSpace(uriString))
            return null;

        return Cache.GetOrAdd(uriString, static key =>
        {
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.UriSource = new Uri(key, UriKind.Absolute);
                bmp.DecodePixelWidth = 140; // Crisp at card/showcase size while keeping RAM tiny (~70 KB/img)
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
                bmp.EndInit();
                // Pack URIs decode synchronously and can be frozen immediately for max GPU/WPF speed
                if (!bmp.IsDownloading && bmp.CanFreeze)
                    bmp.Freeze();
                else
                    bmp.DownloadCompleted += (_, _) =>
                    {
                        if (bmp.CanFreeze) bmp.Freeze();
                    };
                return bmp;
            }
            catch
            {
                return null;
            }
        });
    }
}
