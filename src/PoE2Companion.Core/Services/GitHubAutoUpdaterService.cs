using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text.Json;
using PoE2Companion.Core.Models;

namespace PoE2Companion.Core.Services;

/// <summary>
/// Checks GitHub Releases on your repository (public or private) for newer portable builds,
/// downloads the updated PoE2Companion.exe via explicit redirect handling with live progress,
/// verifies its Windows PE header, and atomically replaces &amp; relaunches the executable.
/// </summary>
public sealed class GitHubAutoUpdaterService
{
    private readonly HttpClient _http;
    private readonly HttpClient _noRedirectHttp;
    private readonly string _updatesDir;

    public GitHubAutoUpdaterService(HttpClient? httpClient = null, string? updatesDirectory = null)
    {
        _http = httpClient ?? new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        if (!_http.DefaultRequestHeaders.UserAgent.Any())
            _http.DefaultRequestHeaders.UserAgent.ParseAdd("PoE2Companion-Updater/1.0");

        _noRedirectHttp = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            Timeout = TimeSpan.FromSeconds(30)
        };
        _noRedirectHttp.DefaultRequestHeaders.UserAgent.ParseAdd("PoE2Companion-Updater/1.0");

        _updatesDir = string.IsNullOrWhiteSpace(updatesDirectory)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PoE2Companion", "updates")
            : updatesDirectory;
    }

    public static string GetCurrentAppVersion(Assembly? entryAssembly = null)
    {
        var asm = entryAssembly ?? Assembly.GetEntryAssembly() ?? Assembly.GetExecutingAssembly();
        var infoVer = asm.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (!string.IsNullOrWhiteSpace(infoVer))
        {
            var plusIdx = infoVer.IndexOf('+');
            return plusIdx > 0 ? infoVer[..plusIdx] : infoVer;
        }

        var v = asm.GetName().Version;
        return v is not null ? $"{v.Major}.{v.Minor}.{Math.Max(0, v.Build)}" : "1.0.0";
    }

    public static bool IsNewerVersion(string currentVersion, string latestTagOrVersion)
    {
        var cur = TryParseCleanVersion(currentVersion);
        var lat = TryParseCleanVersion(latestTagOrVersion);

        if (cur is not null && lat is not null)
            return lat > cur;

        return !string.Equals(
            NormalizeVersionString(currentVersion),
            NormalizeVersionString(latestTagOrVersion),
            StringComparison.OrdinalIgnoreCase);
    }

    public static Version? TryParseCleanVersion(string? raw)
    {
        var clean = NormalizeVersionString(raw);
        if (string.IsNullOrWhiteSpace(clean))
            return null;

        var parts = clean.Split('.', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 1 && int.TryParse(parts[0], out var major))
            return new Version(major, 0, 0, 0);

        return Version.TryParse(clean, out var parsed)
            ? new Version(
                Math.Max(0, parsed.Major),
                Math.Max(0, parsed.Minor),
                Math.Max(0, parsed.Build),
                Math.Max(0, parsed.Revision))
            : null;
    }

    public static string NormalizeVersionString(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return string.Empty;

        var s = raw.Trim();
        if (s.StartsWith("v", StringComparison.OrdinalIgnoreCase))
            s = s[1..];

        int cut = s.IndexOfAny(['-', '+']);
        if (cut > 0)
            s = s[..cut];

        return s.Trim();
    }

    public async Task<UpdateCheckResult> CheckForUpdatesAsync(
        string gitHubRepo,
        string? configuredToken = null,
        string? currentVersionOverride = null,
        CancellationToken ct = default)
    {
        var currentVer = string.IsNullOrWhiteSpace(currentVersionOverride)
            ? GetCurrentAppVersion()
            : currentVersionOverride;

        var repo = string.IsNullOrWhiteSpace(gitHubRepo) ? "bobcodeemail/PoE2Companion" : gitHubRepo.Trim().Trim('/');
        var token = ResolveAuthToken(configuredToken);

        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{repo}/releases/latest");
            req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            req.Headers.Add("X-GitHub-Api-Version", "2022-11-28");
            if (!string.IsNullOrWhiteSpace(token))
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            using var resp = await _http.SendAsync(req, ct);

            if (resp.StatusCode == HttpStatusCode.NotFound)
            {
                var hint = string.IsNullOrWhiteSpace(token)
                    ? $"No release found for '{repo}' (for private repos, sign into `gh` CLI or enter a read-only GitHub Token in Settings)."
                    : $"No GitHub Release published yet for '{repo}'. Push to main to trigger the GitHub Actions release build.";
                return new UpdateCheckResult(currentVer, false, null, hint);
            }

            if (resp.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                return new UpdateCheckResult(currentVer, false, null,
                    "GitHub auth rejected (check your GitHub Token or `gh auth status`).",
                    $"HTTP {(int)resp.StatusCode}");
            }

            if (!resp.IsSuccessStatusCode)
            {
                return new UpdateCheckResult(currentVer, false, null,
                    $"Update check returned HTTP {(int)resp.StatusCode}.",
                    $"HTTP {(int)resp.StatusCode}");
            }

            var json = await resp.Content.ReadAsStringAsync(ct);
            var release = ParseLatestReleaseJson(json);
            if (release is null)
                return new UpdateCheckResult(currentVer, false, null, "Could not parse latest GitHub release.");

            bool newer = IsNewerVersion(currentVer, release.TagName);
            var msg = newer
                ? $"Update available: {release.TagName} (you have v{currentVer})"
                : $"Up to date (v{currentVer} · latest {release.TagName})";

            return new UpdateCheckResult(currentVer, newer, release, msg);
        }
        catch (Exception ex)
        {
            return new UpdateCheckResult(currentVer, false, null, $"Update check failed: {ex.Message}", ex.Message);
        }
    }

    public static GitHubReleaseInfo? ParseLatestReleaseJson(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var tag = root.TryGetProperty("tag_name", out var tEl) ? tEl.GetString() : null;
        if (string.IsNullOrWhiteSpace(tag))
            return null;

        var name = root.TryGetProperty("name", out var nEl) ? nEl.GetString() ?? tag : tag;
        var htmlUrl = root.TryGetProperty("html_url", out var uEl) ? uEl.GetString() ?? string.Empty : string.Empty;
        var body = root.TryGetProperty("body", out var bEl) ? bEl.GetString() ?? string.Empty : string.Empty;
        var published = root.TryGetProperty("published_at", out var pEl) && DateTimeOffset.TryParse(pEl.GetString(), out var dt)
            ? dt
            : DateTimeOffset.UtcNow;

        string? assetName = null;
        string? assetApiUrl = null;
        string? assetBrowserUrl = null;
        long assetSize = 0;

        if (root.TryGetProperty("assets", out var assetsEl) && assetsEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var asset in assetsEl.EnumerateArray())
            {
                var aName = asset.TryGetProperty("name", out var anEl) ? anEl.GetString() : null;
                if (string.IsNullOrWhiteSpace(aName) || !aName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                    continue;

                assetName = aName;
                assetApiUrl = asset.TryGetProperty("url", out var apiEl) ? apiEl.GetString() : null;
                assetBrowserUrl = asset.TryGetProperty("browser_download_url", out var dlEl) ? dlEl.GetString() : null;
                assetSize = asset.TryGetProperty("size", out var szEl) && szEl.ValueKind == JsonValueKind.Number ? szEl.GetInt64() : 0;
                break;
            }
        }

        return new GitHubReleaseInfo(tag, name, htmlUrl, assetName, assetApiUrl, assetBrowserUrl, assetSize, body, published);
    }

    /// <summary>
    /// Fetches the release immediately preceding the current version (or the 2nd latest release with a .exe asset)
    /// so the user can 1-click rollback to the previous patch if an update breaks something.
    /// </summary>
    public async Task<GitHubReleaseInfo?> GetPreviousReleaseAsync(
        string gitHubRepo,
        string? configuredToken = null,
        string? currentVersionOverride = null,
        CancellationToken ct = default)
    {
        var currentVer = string.IsNullOrWhiteSpace(currentVersionOverride)
            ? GetCurrentAppVersion()
            : currentVersionOverride;
        var parsedCurrent = TryParseCleanVersion(currentVer);
        var repo = string.IsNullOrWhiteSpace(gitHubRepo) ? "bobcodeemail/PoE2Companion" : gitHubRepo.Trim().Trim('/');
        var token = ResolveAuthToken(configuredToken);

        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{repo}/releases?per_page=10");
            req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            req.Headers.Add("X-GitHub-Api-Version", "2022-11-28");
            if (!string.IsNullOrWhiteSpace(token))
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            using var resp = await _http.SendAsync(req, ct);
            if (!resp.IsSuccessStatusCode)
                return null;

            var json = await resp.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
                return null;

            var releases = new List<GitHubReleaseInfo>();
            foreach (var el in doc.RootElement.EnumerateArray())
            {
                var info = ParseLatestReleaseJson(el.GetRawText());
                if (info is not null && (!string.IsNullOrWhiteSpace(info.AssetApiUrl) || !string.IsNullOrWhiteSpace(info.AssetBrowserDownloadUrl)))
                    releases.Add(info);
            }

            // Pick the newest release strictly older than currentVersion
            if (parsedCurrent is not null)
            {
                var older = releases.FirstOrDefault(r =>
                {
                    var rv = TryParseCleanVersion(r.TagName);
                    return rv is not null && rv < parsedCurrent;
                });
                if (older is not null)
                    return older;
            }

            // Fallback: 2nd release in the list
            return releases.Count >= 2 ? releases[1] : null;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Downloads the release's portable PoE2Companion.exe (handling private-repo GitHub API 302 signed URLs cleanly)
    /// and verifies it is a valid Windows PE executable.
    /// </summary>
    public async Task<string> DownloadReleaseExecutableAsync(
        GitHubReleaseInfo release,
        string? configuredToken = null,
        IProgress<double>? progress = null,
        CancellationToken ct = default)
    {
        var initialUrl = !string.IsNullOrWhiteSpace(release.AssetApiUrl)
            ? release.AssetApiUrl
            : release.AssetBrowserDownloadUrl;

        if (string.IsNullOrWhiteSpace(initialUrl))
            throw new InvalidOperationException($"Release {release.TagName} does not contain a PoE2Companion.exe asset.");

        Directory.CreateDirectory(_updatesDir);
        var stagingPath = Path.Combine(_updatesDir, $"PoE2Companion_{NormalizeVersionString(release.TagName)}.new.exe");
        var token = ResolveAuthToken(configuredToken);

        string finalDownloadUrl = initialUrl;
        bool attachAuthToFinal = true;

        // Resolve GitHub API asset redirect explicitly so signed object-storage URLs receive clean headers
        if (!string.IsNullOrWhiteSpace(release.AssetApiUrl))
        {
            using var probeReq = new HttpRequestMessage(HttpMethod.Get, release.AssetApiUrl);
            probeReq.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/octet-stream"));
            probeReq.Headers.Add("X-GitHub-Api-Version", "2022-11-28");
            if (!string.IsNullOrWhiteSpace(token))
                probeReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            using var probeResp = await _noRedirectHttp.SendAsync(probeReq, HttpCompletionOption.ResponseHeadersRead, ct);
            if (probeResp.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.Found or HttpStatusCode.MovedPermanently or HttpStatusCode.TemporaryRedirect
                && probeResp.Headers.Location is { } redirectUri)
            {
                finalDownloadUrl = redirectUri.IsAbsoluteUri
                    ? redirectUri.AbsoluteUri
                    : new Uri(new Uri(release.AssetApiUrl), redirectUri).AbsoluteUri;
                attachAuthToFinal = false; // Signed S3/GitHub Objects URL must NOT have Bearer auth
            }
            else if (!probeResp.IsSuccessStatusCode)
            {
                throw new HttpRequestException($"GitHub asset request failed with HTTP {(int)probeResp.StatusCode}.");
            }
        }

        using var dlReq = new HttpRequestMessage(HttpMethod.Get, finalDownloadUrl);
        if (attachAuthToFinal)
        {
            dlReq.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/octet-stream"));
            if (!string.IsNullOrWhiteSpace(token))
                dlReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        using var resp = await _http.SendAsync(dlReq, HttpCompletionOption.ResponseHeadersRead, ct);
        resp.EnsureSuccessStatusCode();

        long totalBytes = resp.Content.Headers.ContentLength ?? release.AssetSizeBytes;
        await using (var remoteStream = await resp.Content.ReadAsStreamAsync(ct))
        await using (var fileStream = new FileStream(stagingPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
        {
            var buffer = new byte[81920];
            long received = 0;
            int read;
            while ((read = await remoteStream.ReadAsync(buffer, ct)) > 0)
            {
                await fileStream.WriteAsync(buffer.AsMemory(0, read), ct);
                received += read;
                if (totalBytes > 0)
                    progress?.Report(Math.Clamp((double)received / totalBytes, 0, 1));
            }
        }

        // Validate Windows PE header ('MZ') and sane file size
        var info = new FileInfo(stagingPath);
        if (!info.Exists || info.Length < 1024 * 1024)
            throw new InvalidOperationException("Downloaded update file was unexpectedly small or incomplete.");

        var header = new byte[2];
        await using (var check = File.OpenRead(stagingPath))
        {
            _ = await check.ReadAsync(header, ct);
        }
        if (header[0] != 'M' || header[1] != 'Z')
            throw new InvalidOperationException("Downloaded file is not a valid Windows executable (missing PE header).");

        progress?.Report(1.0);
        return stagingPath;
    }

    public static string ResolveInstallTargetPath(out bool isInPlacePortableReplace)
    {
        var currentExe = Environment.ProcessPath;
        bool isDevOrDotnet = string.IsNullOrWhiteSpace(currentExe)
            || !File.Exists(currentExe)
            || Path.GetFileName(currentExe).Equals("dotnet.exe", StringComparison.OrdinalIgnoreCase)
            || currentExe.Contains(@"\bin\Debug\", StringComparison.OrdinalIgnoreCase)
            || currentExe.Contains(@"\bin\Release\", StringComparison.OrdinalIgnoreCase);

        if (!isDevOrDotnet && currentExe is not null)
        {
            isInPlacePortableReplace = true;
            return currentExe;
        }

        // If launched from dev/dotnet run, install & switch to the portable EXE in %LocalAppData%\PoE2Companion\PoE2Companion.exe
        isInPlacePortableReplace = false;
        var installDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PoE2Companion");
        Directory.CreateDirectory(installDir);
        return Path.Combine(installDir, "PoE2Companion.exe");
    }

    public static string BuildWindowsSwapScript(int currentPid, string targetExePath, string downloadedExePath)
    {
        var backupPath = targetExePath + ".bak";
        return $"""
            @echo off
            setlocal enabledelayedexpansion
            set "PID={currentPid}"
            set "TARGET={targetExePath}"
            set "BACKUP={backupPath}"
            set "NEWEXE={downloadedExePath}"

            :waitloop
            tasklist /FI "PID eq %PID%" 2>NUL | find /I "%PID%" >NUL
            if not errorlevel 1 (
                timeout /t 1 /nobreak >NUL
                goto waitloop
            )

            timeout /t 1 /nobreak >NUL
            if exist "%BACKUP%" del /F /Q "%BACKUP%" >NUL 2>&1
            if exist "%TARGET%" copy /Y "%TARGET%" "%BACKUP%" >NUL 2>&1

            set /a TRIES=0
            :copyloop
            set /a TRIES+=1
            copy /Y "%NEWEXE%" "%TARGET%" >NUL 2>&1
            if errorlevel 1 (
                if !TRIES! LSS 15 (
                    timeout /t 1 /nobreak >NUL
                    goto copyloop
                )
                if exist "%BACKUP%" copy /Y "%BACKUP%" "%TARGET%" >NUL 2>&1
                exit /b 1
            )

            del /F /Q "%NEWEXE%" >NUL 2>&1
            del /F /Q "%BACKUP%" >NUL 2>&1
            start "" "%TARGET%"
            del /F /Q "%~f0" >NUL 2>&1
            """;
    }

    /// <summary>
    /// Writes and launches the background swap &amp; restart script (works in-place across any drive for portable EXE,
    /// or installs to %LocalAppData%\PoE2Companion\PoE2Companion.exe when launched via dotnet run).
    /// Caller should immediately shut down the app when this returns true.
    /// </summary>
    public bool LaunchSelfUpdateAndRestart(string downloadedExePath, out string message)
    {
        var targetExe = ResolveInstallTargetPath(out bool inPlace);

        Directory.CreateDirectory(_updatesDir);
        var scriptPath = Path.Combine(_updatesDir, "apply_update.cmd");
        var script = BuildWindowsSwapScript(Environment.ProcessId, targetExe, downloadedExePath);
        File.WriteAllText(scriptPath, script);

        Process.Start(new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = $"/C \"\"{scriptPath}\"\"",
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden
        });

        message = inPlace
            ? $"Applying update to {targetExe} and restarting..."
            : $"Installing portable update to {targetExe} and launching...";
        return true;
    }

    private static string? ResolveAuthToken(string? configuredToken)
    {
        if (!string.IsNullOrWhiteSpace(configuredToken))
            return configuredToken.Trim();

        // Fallback: use local GitHub CLI token if signed in via `gh auth login`
        try
        {
            string ghPath = @"C:\Program Files\GitHub CLI\gh.exe";
            if (!File.Exists(ghPath))
                ghPath = "gh";

            using var proc = Process.Start(new ProcessStartInfo
            {
                FileName = ghPath,
                Arguments = "auth token",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            });

            if (proc is null)
                return null;

            var output = proc.StandardOutput.ReadToEnd().Trim();
            proc.WaitForExit(2000);
            return proc.ExitCode == 0 && !string.IsNullOrWhiteSpace(output) ? output : null;
        }
        catch
        {
            return null;
        }
    }
}
