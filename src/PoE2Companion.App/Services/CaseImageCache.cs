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
    private const int MaxMemoryImages = 384;
    private static readonly ConcurrentDictionary<string, ImageSource?> MemoryCache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly ConcurrentDictionary<string, Lazy<Task<ImageSource?>>> InFlightImageLoads = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Queue<string> MemoryCacheOrder = new();
    private static readonly object MemoryCacheLock = new();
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
        if (string.Equals(e.OldValue as string, url, StringComparison.OrdinalIgnoreCase) && img.Source is not null)
            return;
        if (string.IsNullOrWhiteSpace(url))
        {
            img.Source = null;
            return;
        }

        // Fast path: memory cache or bundled pack resource; remote disk work stays asynchronous.
        var immediate = TryGetImmediate(url);
        if (immediate is not null)
        {
            img.Source = immediate;
            return;
        }

        img.Source = null;
        _ = LoadAndAssignAsync(img, url);
    }

    public static void PrewarmUrls(IEnumerable<string?> urls)
    {
        var list = urls
            .Where(u => !string.IsNullOrWhiteSpace(u) && !MemoryCache.ContainsKey(u!))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(64)
            .ToList();
        if (list.Count == 0) return;

        _ = Task.Run(async () =>
        {
            foreach (var u in list)
            {
                try { await LoadImageSourceAsync(u!).ConfigureAwait(false); } catch { }
            }
        });
    }

    private static async Task LoadAndAssignAsync(Image img, string url)
    {
        var source = await LoadImageSourceAsync(url);
        if (source is null || img.Dispatcher is not { } dispatcher) return;
        await dispatcher.InvokeAsync(() =>
        {
            if (string.Equals(GetAsyncSource(img), url, StringComparison.OrdinalIgnoreCase))
                img.Source = source;
        });
    }

    public static ImageSource? TryGetOrRequest(string? url, Action? onLoaded = null)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;
        var immediate = TryGetImmediate(url);
        if (immediate is not null) return immediate;

        if (onLoaded is not null)
        {
            _ = Task.Run(async () =>
            {
                var loaded = await LoadImageSourceAsync(url).ConfigureAwait(false);
                if (loaded is not null)
                    Application.Current?.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, onLoaded);
            });
        }
        return null;
    }

    private static Task<ImageSource?> LoadImageSourceAsync(string url)
    {
        if (MemoryCache.TryGetValue(url, out var cached)) return Task.FromResult(cached);
        return InFlightImageLoads.GetOrAdd(url, key => new Lazy<Task<ImageSource?>>(
            () => LoadImageSourceCoreAsync(key), LazyThreadSafetyMode.ExecutionAndPublication)).Value;
    }

    private static async Task<ImageSource?> LoadImageSourceCoreAsync(string url)
    {
        try
        {
            if (MemoryCache.TryGetValue(url, out var cached)) return cached;
            var bytes = await DownloadWithDiskCacheAsync(url);
            if (bytes is null || bytes.Length < 64) return null;
            var bitmap = DecodeFrozenFromBytes(bytes);
            return bitmap is null ? null : CacheImage(url, bitmap);
        }
        finally
        {
            InFlightImageLoads.TryRemove(url, out _);
        }
    }

    private static ImageSource CacheImage(string key, ImageSource image)
    {
        if (!MemoryCache.TryAdd(key, image))
        {
            MemoryCache[key] = image;
            return image;
        }

        lock (MemoryCacheLock)
        {
            MemoryCacheOrder.Enqueue(key);
            while (MemoryCache.Count > MaxMemoryImages && MemoryCacheOrder.Count > 0)
                MemoryCache.TryRemove(MemoryCacheOrder.Dequeue(), out _);
        }
        return image;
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

        if (!uriString.StartsWith("pack://", StringComparison.OrdinalIgnoreCase))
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
            if (bmp.CanFreeze) bmp.Freeze();
            return CacheImage(uriString, bmp);
        }
        catch
        {
            return null;
        }
    }
    public static ImageSource? Get(string? uriString)
    {
        if (string.IsNullOrWhiteSpace(uriString)) return null;
        var immediate = TryGetImmediate(uriString);
        if (immediate is not null) return immediate;
        _ = LoadImageSourceAsync(uriString);
        return null;
    }
}
