using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using LirinsWorkshop.Core.Util;

namespace LirinsWorkshop.Core.Install;

public sealed class DownloadException(string message, string kind) : Exception(message)
{
    /// <summary>network, notallowed, size, hash, diskfull, cancelled.</summary>
    public string Kind { get; } = kind;
}

public sealed record DownloadProgress(long Received, long Total);

/// <summary>
/// Downloads over HTTPS only, and only from Lirin111's repositories, LavaGang/MelonLoader and Thunderstore,
/// including the GitHub and Thunderstore file hosts they redirect to. Resumes and tries up to 3 times.
/// </summary>
public sealed class Downloader
{
    private readonly HttpClient _http;
    public string Owner { get; }

    public Downloader(HttpMessageHandler? handler = null, string owner = "Lirin111")
    {
        Owner = owner;
        var h = handler ?? new SocketsHttpHandler { AllowAutoRedirect = false, AutomaticDecompression = DecompressionMethods.None, ConnectTimeout = TimeSpan.FromSeconds(15) };
        if (h is SocketsHttpHandler s) s.AllowAutoRedirect = false;
        _http = new HttpClient(h, disposeHandler: handler is null) { Timeout = Timeout.InfiniteTimeSpan };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("LirinsWorkshop/" + AppInfo.Version);
    }

    private static readonly string[] CdnHosts =
    [
        "objects.githubusercontent.com", "release-assets.githubusercontent.com", "github-releases.githubusercontent.com",
        "codeload.github.com", "raw.githubusercontent.com",
        "gcdn.thunderstore.io", "ccdn.thunderstore.io", "thunderstore.io",
    ];

    /// <summary>Is this a place a download may start from?</summary>
    public bool IsAllowedOrigin(Uri u)
    {
        if (u.Scheme != Uri.UriSchemeHttps) return false;
        var host = u.Host.ToLowerInvariant();
        var path = u.AbsolutePath;
        if (host == "github.com")
            return path.StartsWith($"/{Owner}/", StringComparison.OrdinalIgnoreCase)
                || path.StartsWith("/LavaGang/MelonLoader/", StringComparison.OrdinalIgnoreCase);
        if (host == "api.github.com")
            return path.StartsWith($"/repos/{Owner}/", StringComparison.OrdinalIgnoreCase)
                || path.StartsWith($"/users/{Owner}/", StringComparison.OrdinalIgnoreCase)
                || path.StartsWith("/repos/LavaGang/MelonLoader/", StringComparison.OrdinalIgnoreCase);
        if (host == "raw.githubusercontent.com") return path.StartsWith($"/{Owner}/", StringComparison.OrdinalIgnoreCase);
        if (host == "thunderstore.io" || host.EndsWith(".thunderstore.io")) return true;
        return false;
    }

    /// <summary>Is this a host a download may be redirected to?</summary>
    public bool IsAllowedRedirect(Uri u)
    {
        if (u.Scheme != Uri.UriSchemeHttps) return false;
        if (IsAllowedOrigin(u)) return true;
        var host = u.Host.ToLowerInvariant();
        return CdnHosts.Contains(host) || host.EndsWith(".thunderstore.io");
    }

    /// <summary>
    /// Downloads url to targetFile. Checks size and sha256 when known. On a mismatch the file is deleted.
    /// Returns true when the sha256 was checked, false when only the size could be checked (old release without digest).
    /// </summary>
    public async Task<bool> DownloadFileAsync(string url, string targetFile, long expectedSize, string? expectedSha256,
        IProgress<DownloadProgress>? progress, CancellationToken ct)
    {
        var uri = new Uri(url);
        if (!IsAllowedOrigin(uri)) throw new DownloadException("Downloads from this address are not allowed: " + url, "notallowed");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(targetFile))!);
        var sha = FileUtil.NormalizeSha256(expectedSha256);

        // Already downloaded and correct: nothing to do.
        if (File.Exists(targetFile) && (expectedSize <= 0 || new FileInfo(targetFile).Length == expectedSize)
            && sha is not null && FileUtil.Sha256File(targetFile) == sha)
        {
            progress?.Report(new DownloadProgress(expectedSize, expectedSize));
            return true;
        }

        var part = targetFile + ".part";
        Exception? last = null;
        for (int attempt = 1; attempt <= 3; attempt++)
        {
            try
            {
                await DownloadOnceAsync(uri, part, expectedSize, progress, ct).ConfigureAwait(false);
                last = null;
                break;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (DownloadException e) when (e.Kind is "notallowed" or "diskfull" or "size") { FileUtil.TryDeleteFile(part); throw; }
            catch (Exception e) when (e is HttpRequestException or IOException or TaskCanceledException or DownloadException)
            {
                last = e;
                Log.Warn($"Download attempt {attempt} of {url} failed: {e.Message}");
                if (e is IOException io && PlanExecutor.IsDiskFull(io)) { FileUtil.TryDeleteFile(part); throw new DownloadException("The disk is full.", "diskfull"); }
                if (attempt < 3) await Task.Delay(TimeSpan.FromSeconds(2 * attempt), ct).ConfigureAwait(false);
            }
        }
        if (last is not null) throw new DownloadException("The download failed: " + last.Message, "network");

        var len = new FileInfo(part).Length;
        if (expectedSize > 0 && len != expectedSize)
        {
            FileUtil.TryDeleteFile(part);
            throw new DownloadException($"The downloaded file has the wrong size ({len} instead of {expectedSize} bytes).", "size");
        }
        if (sha is not null)
        {
            var actual = FileUtil.Sha256File(part);
            if (actual != sha)
            {
                FileUtil.TryDeleteFile(part);
                throw new DownloadException("The downloaded file is different from the published one (sha256 mismatch).", "hash");
            }
        }
        else Log.Warn($"No sha256 is published for {url}; only the size was checked.");
        File.Move(part, targetFile, overwrite: true);
        return sha is not null;
    }

    private async Task DownloadOnceAsync(Uri uri, string part, long expectedSize, IProgress<DownloadProgress>? progress, CancellationToken ct)
    {
        long existing = File.Exists(part) ? new FileInfo(part).Length : 0;
        if (expectedSize > 0 && existing > expectedSize) { File.Delete(part); existing = 0; }

        using var response = await SendFollowingRedirectsAsync(uri, existing, ct).ConfigureAwait(false);
        bool append = existing > 0 && response.StatusCode == HttpStatusCode.PartialContent;
        if (!append) existing = 0;
        if (response.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable && expectedSize > 0 && File.Exists(part) && new FileInfo(part).Length == expectedSize)
            return;
        response.EnsureSuccessStatusCode();

        long total = expectedSize > 0 ? expectedSize : (response.Content.Headers.ContentLength ?? 0) + existing;
        await using var src = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        await using var dst = new FileStream(part, append ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16, true);
        var buffer = new byte[1 << 16];
        long received = existing;
        progress?.Report(new DownloadProgress(received, total));
        using var idle = CancellationTokenSource.CreateLinkedTokenSource(ct);
        while (true)
        {
            idle.CancelAfter(TimeSpan.FromSeconds(60)); // stalled connection
            int n = await src.ReadAsync(buffer, idle.Token).ConfigureAwait(false);
            if (n == 0) break;
            await dst.WriteAsync(buffer.AsMemory(0, n), ct).ConfigureAwait(false);
            received += n;
            if (expectedSize > 0 && received > expectedSize) throw new DownloadException("The download is larger than expected.", "size");
            progress?.Report(new DownloadProgress(received, total));
        }
    }

    private async Task<HttpResponseMessage> SendFollowingRedirectsAsync(Uri uri, long rangeFrom, CancellationToken ct)
    {
        var current = uri;
        for (int hop = 0; hop < 8; hop++)
        {
            var req = new HttpRequestMessage(HttpMethod.Get, current);
            if (rangeFrom > 0) req.Headers.Range = new RangeHeaderValue(rangeFrom, null);
            req.Headers.Accept.ParseAdd("application/octet-stream");
            using var connect = CancellationTokenSource.CreateLinkedTokenSource(ct);
            connect.CancelAfter(TimeSpan.FromSeconds(30));
            var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, connect.Token).ConfigureAwait(false);
            if ((int)resp.StatusCode is >= 300 and < 400 && resp.Headers.Location is { } loc)
            {
                var next = loc.IsAbsoluteUri ? loc : new Uri(current, loc);
                resp.Dispose();
                if (!IsAllowedRedirect(next)) throw new DownloadException("The download was redirected to a place that is not allowed: " + next.Host, "notallowed");
                current = next;
                continue;
            }
            return resp;
        }
        throw new DownloadException("Too many redirects.", "network");
    }

    /// <summary>Plain GET of a small text resource (API, raw files) with the same address checks.</summary>
    public async Task<HttpResponseMessage> GetAsync(string url, IDictionary<string, string>? headers, TimeSpan timeout, CancellationToken ct)
    {
        var uri = new Uri(url);
        if (!IsAllowedOrigin(uri)) throw new DownloadException("This address is not allowed: " + url, "notallowed");
        var current = uri;
        for (int hop = 0; hop < 5; hop++)
        {
            var req = new HttpRequestMessage(HttpMethod.Get, current);
            if (headers is not null) foreach (var (k, v) in headers) req.Headers.TryAddWithoutValidation(k, v);
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(timeout);
            var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseContentRead, cts.Token).ConfigureAwait(false);
            if ((int)resp.StatusCode is >= 300 and < 400 && resp.StatusCode != HttpStatusCode.NotModified && resp.Headers.Location is { } loc)
            {
                var next = loc.IsAbsoluteUri ? loc : new Uri(current, loc);
                resp.Dispose();
                if (!IsAllowedRedirect(next)) throw new DownloadException("Redirect not allowed: " + next.Host, "notallowed");
                current = next;
                continue;
            }
            return resp;
        }
        throw new DownloadException("Too many redirects.", "network");
    }
}

public static class AppInfo
{
    public static string Version { get; set; } =
        typeof(AppInfo).Assembly.GetName().Version is { } v ? $"{v.Major}.{v.Minor}.{v.Build}" : "1.0.0";
}
