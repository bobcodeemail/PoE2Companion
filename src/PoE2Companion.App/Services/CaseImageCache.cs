using System.Collections.Concurrent;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PoE2Companion.App.Services;

/// <summary>
/// Shared, UI-thread-safe, disk-cached ImageSource loader for all Minigame &amp; Case Simulator artwork.
/// Uses modern HttpClient (handling 302 redirects, TLS 1.3, User-Agent, and Wikia PNG format=original)
/// so PoE Wiki, Fortnite Wiki, Valorant, Terraria, OSRS, Pokemon, and Steam icons ALWAYS load cleanly.
/// </summary>
public static class CaseImageCache
{
    private static readonly ConcurrentDictionary<string, ImageSource?> MemoryCache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly ConcurrentDictionary<string, Task<byte[]?>> InFlightDownloads = new(StringComparer.OrdinalIgnoreCase);
    private static readonly HttpClient Http = CreateHttpClient();
    private static readonly string DiskCacheDir = InitCacheDir();

    public static readonly DependencyProperty AsyncSourceProperty =
        DependencyProperty.RegisterAttached(
            "AsyncSource",
            typeof(string),
            typeof(CaseImageCache),
            new PropertyMetadata(null, OnAsyncSourceChanged));

    public static string? GetAsyncSource(DependencyObject obj) => (string?)obj.GetValue(AsyncSourceProperty);
    public static void SetAsyncSource(DependencyObject obj, string? value) => obj.SetValue(AsyncSourceProperty, value);

    private static HttpClient CreateHttpClient()
    {
        var handler = new HttpClientHandler
        {
            AllowAutoRedirect = true,
            AutomaticDecompression = System.Net.DecompressionMethods.All
        };
        var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(15) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) PoE2Companion/1.0");
        client.DefaultRequestHeaders.Accept.ParseAdd("image/png,image/jpeg,image/*;q=0.9,*/*;q=0.8");
        return client;
    }

    private static string InitCacheDir()
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PoE2Companion", "ImageCache");
        try { Directory.CreateDirectory(dir); } catch { }
        return dir;
    }

    private static string NormalizeDownloadUrl(string url)
    {
        if (url.Contains("static.wikia.nocookie.net", StringComparison.OrdinalIgnoreCase) && !url.Contains("format=original", StringComparison.OrdinalIgnoreCase))
            return url.Contains('?') ? $"{url}&format=original" : $"{url}?format=original";
        return url;
    }

    private static string GetDiskPath(string url)
    {
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(url)))[..24];
        return Path.Combine(DiskCacheDir, $"{hash}.img");
    }

    private static BitmapImage? DecodeFrozenFromBytes(byte[] bytes)
    {
        try
        {
            using var ms = new MemoryStream(bytes);
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.StreamSource = ms;
            bmp.DecodePixelWidth = 140;
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            bmp.EndInit();
            if (bmp.CanFreeze) bmp.Freeze();
            return bmp;
        }
        catch
        {
            return null;
        }
    }

    private static void OnAsyncSourceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not Image img) return;
        var url = e.NewValue as string;
        if (string.IsNullOrWhiteSpace(url))
        {
            img.Source = null;
            return;
        }

        // Fast path: already in memory cache or pack:// resource or disk cache
        var immediate = TryGetImmediate(url);
        if (immediate is not null)
        {
            img.Source = immediate;
            return;
        }

        img.Source = null;
        _ = LoadAndAssignAsync(img, url);
    }

    private static async Task LoadAndAssignAsync(Image img, string url)
    {
        var bytes = await DownloadWithDiskCacheAsync(url);
        if (bytes is null || bytes.Length < 64)
            return;

        // Decode & freeze on threadpool (safe with MemoryStream + CacheOption.OnLoad + Freeze!)
        var bmp = DecodeFrozenFromBytes(bytes);
        if (bmp is null)
            return;

        MemoryCache[url] = bmp;

        var disp = img.Dispatcher;
        if (disp is null) return;
        await disp.InvokeAsync(() =>
        {
            if (string.Equals(GetAsyncSource(img), url, StringComparison.OrdinalIgnoreCase))
                img.Source = bmp;
        });
    }

    private static Task<byte[]?> DownloadWithDiskCacheAsync(string url)
    {
        return InFlightDownloads.GetOrAdd(url, static async key =>
        {
            try
            {
                var diskPath = GetDiskPath(key);
                if (File.Exists(diskPath))
                {
                    var cached = await File.ReadAllBytesAsync(diskPath);
                    if (cached.Length > 64)
                        return cached;
                }

                var fetchUrl = NormalizeDownloadUrl(key);
                var bytes = await Http.GetByteArrayAsync(fetchUrl);
                if (bytes.Length > 64)
                {
                    try
                    {
                        var tmp = diskPath + ".tmp";
                        await File.WriteAllBytesAsync(tmp, bytes);
                        File.Move(tmp, diskPath, overwrite: true);
                    }
                    catch { }
                    return bytes;
                }
                return null;
            }
            catch
            {
                return null;
            }
            finally
            {
                InFlightDownloads.TryRemove(key, out _);
            }
        });
    }

    private static ImageSource? TryGetImmediate(string uriString)
    {
        if (MemoryCache.TryGetValue(uriString, out var cached))
            return cached;

        if (uriString.StartsWith("pack://", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.UriSource = new Uri(uriString, UriKind.Absolute);
                bmp.DecodePixelWidth = 140;
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
                bmp.EndInit();
                if (bmp.CanFreeze) bmp.Freeze();
                MemoryCache[uriString] = bmp;
                return bmp;
            }
            catch
            {
                return null;
            }
        }

        // Check local disk cache synchronously if already downloaded
        try
        {
            var diskPath = GetDiskPath(uriString);
            if (File.Exists(diskPath))
            {
                var bytes = File.ReadAllBytes(diskPath);
                if (bytes.Length > 64)
                {
                    var bmp = DecodeFrozenFromBytes(bytes);
                    if (bmp is not null)
                    {
                        MemoryCache[uriString] = bmp;
                        return bmp;
                    }
                }
            }
        }
        catch { }

        return null;
    }

    public static ImageSource? Get(string? uriString)
    {
        if (string.IsNullOrWhiteSpace(uriString))
            return null;

        var immediate = TryGetImmediate(uriString);
        if (immediate is not null)
            return immediate;

        // Kick off background HttpClient download for next time & fallback to direct BitmapImage on UI thread
        _ = DownloadWithDiskCacheAsync(uriString);
        var disp = Application.Current?.Dispatcher;
        if (disp is not null && !disp.CheckAccess())
            return null;

        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.UriSource = new Uri(NormalizeDownloadUrl(uriString), UriKind.Absolute);
            bmp.DecodePixelWidth = 140;
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            bmp.EndInit();
            if (!bmp.IsDownloading && bmp.CanFreeze) bmp.Freeze();
            return bmp;
        }
        catch
        {
            return null;
        }
    }
}
