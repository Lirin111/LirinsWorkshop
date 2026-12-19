using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using LirinsWorkshop.Core.Settings;
using LirinsWorkshop.Core.Util;

namespace LirinsWorkshop.Core.Index;

public enum IndexOrigin
{
    /// <summary>Downloaded now from the published index.</summary>
    Published,
    /// <summary>Asked GitHub directly because the published index was unreachable or old.</summary>
    GitHubApi,
    /// <summary>Saved copy from an earlier start; the network could not be used.</summary>
    Cached,
    /// <summary>Copy built into the app; first start without internet.</summary>
    BuiltIn,
}

public sealed record IndexLoadResult(IndexFile Index, IndexOrigin Origin, bool Changed, string? Problem);

/// <summary>Gets index.json: published copy with ETag, else GitHub API, else the saved or built-in copy.</summary>
public sealed class IndexClient
{
    public const string DefaultIndexUrl = "https://raw.githubusercontent.com/Lirin111/LirinsWorkshop/index/index.json";
    public const string DefaultCatalogUrl = "https://raw.githubusercontent.com/Lirin111/LirinsWorkshop/main/catalog/mods.json";

    private readonly AppPaths _paths;
    private readonly HttpClient _http;
    private readonly Func<string?> _builtIn;
    public string IndexUrl { get; set; } = DefaultIndexUrl;
    public string CatalogUrl { get; set; } = DefaultCatalogUrl;
    public string Owner { get; set; } = "Lirin111";
    public TimeSpan MaxAge { get; set; } = TimeSpan.FromHours(24);

    private sealed class Meta
    {
        public string? ETag { get; set; }
        public DateTimeOffset? LastChecked { get; set; }
    }

    public IndexClient(AppPaths paths, HttpClient http, Func<string?> builtInIndexJson)
    {
        _paths = paths;
        _http = http;
        _builtIn = builtInIndexJson;
    }

    /// <summary>The best index available without the network: saved copy, else built-in copy.</summary>
    public IndexFile? LoadOffline(out IndexOrigin origin)
    {
        var cached = TryParse(TryRead(_paths.CachedIndex));
        if (cached is not null) { origin = IndexOrigin.Cached; return cached; }
        origin = IndexOrigin.BuiltIn;
        return TryParse(_builtIn());
    }

    private static string? TryRead(string path)
    {
        try { return File.Exists(path) ? File.ReadAllText(path) : null; } catch (IOException) { return null; }
    }

    public static IndexFile? TryParse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            var idx = Json.Deserialize<IndexFile>(json);
            if (idx is null || idx.SchemaVersion < 1 || idx.SchemaVersion > IndexFile.CurrentSchemaVersion || idx.Mods.Count == 0) return null;
            return idx;
        }
        catch (JsonException) { return null; }
    }

    public async Task<IndexLoadResult> RefreshAsync(AppState state, CancellationToken ct)
    {
        var offline = LoadOffline(out var offlineOrigin);
        var meta = Json.ReadFile<Meta>(_paths.CachedIndexMeta) ?? new Meta();
        string? problem = null;

        // 1. Published index, with ETag, 10 seconds.
        try
        {
            var req = new HttpRequestMessage(HttpMethod.Get, IndexUrl);
            if (meta.ETag is not null && offlineOrigin == IndexOrigin.Cached) req.Headers.IfNoneMatch.Add(EntityTagHeaderValue.Parse(meta.ETag));
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(10));
            using var resp = await _http.SendAsync(req, cts.Token).ConfigureAwait(false);
            if (resp.StatusCode == HttpStatusCode.NotModified && offline is not null)
            {
                meta.LastChecked = DateTimeOffset.UtcNow;
                Json.WriteFileAtomic(_paths.CachedIndexMeta, meta);
                if (DateTimeOffset.UtcNow - offline.Generated <= MaxAge)
                    return new IndexLoadResult(offline, IndexOrigin.Published, false, null);
                problem = "published index is older than 24 hours";
            }
            else if (resp.IsSuccessStatusCode)
            {
                var text = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                var idx = TryParse(text);
                if (idx is null) problem = "published index is broken or has an unknown format";
                else
                {
                    FileUtil.WriteAllTextAtomic(_paths.CachedIndex, text);
                    Json.WriteFileAtomic(_paths.CachedIndexMeta, new Meta { ETag = resp.Headers.ETag?.ToString(), LastChecked = DateTimeOffset.UtcNow });
                    if (DateTimeOffset.UtcNow - idx.Generated <= MaxAge)
                        return new IndexLoadResult(idx, IndexOrigin.Published, true, null);
                    offline = idx;
                    offlineOrigin = IndexOrigin.Cached;
                    problem = "published index is older than 24 hours";
                }
            }
            else problem = $"published index answered {(int)resp.StatusCode}";
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or IOException)
        {
            problem = "published index unreachable: " + e.Message;
        }
        Log.Warn("Index: " + problem);

        // 2. GitHub API directly, respecting the rate limit.
        if (state.ApiRateLimitResetUtc is { } reset && reset > DateTimeOffset.UtcNow)
            Log.Info("GitHub API rate limit is still active until " + reset);
        else if (state.LastApiRefresh is { } last && DateTimeOffset.UtcNow - last < TimeSpan.FromMinutes(30) && offline is not null)
            Log.Info("GitHub API was asked less than 30 minutes ago; using the saved data");
        else
        {
            try
            {
                var catalog = await GetCatalogAsync(ct).ConfigureAwait(false);
                var source = new GitHubIndexSource(_http, Owner, token: null) { ComputeThunderstoreHashes = false };
                var cachedForMerge = offline;
                var idx = await source.BuildAsync(catalog, cachedForMerge, ct).ConfigureAwait(false);
                idx.Origin = "github-api";
                state.LastApiRefresh = DateTimeOffset.UtcNow;
                state.ApiRateLimitResetUtc = null;
                Json.WriteFileAtomic(_paths.CachedIndex, idx);
                return new IndexLoadResult(idx, IndexOrigin.GitHubApi, true, problem);
            }
            catch (RateLimitException e)
            {
                state.ApiRateLimitResetUtc = e.Reset ?? DateTimeOffset.UtcNow.AddHours(1);
                Log.Warn("GitHub API rate limit reached; reset at " + state.ApiRateLimitResetUtc);
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException or IOException)
            {
                Log.Warn("GitHub API fallback failed: " + e.Message);
            }
        }

        // 3. Saved or built-in copy.
        if (offline is null) throw new InvalidOperationException("No index available at all");
        return new IndexLoadResult(offline, offlineOrigin, false, problem);
    }

    private async Task<CatalogFile> GetCatalogAsync(CancellationToken ct)
    {
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(10));
            var text = await _http.GetStringAsync(CatalogUrl, cts.Token).ConfigureAwait(false);
            return CatalogFile.Parse(text);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException)
        {
            // Rebuild a catalog from the recipes we already know.
            Log.Warn("Catalog not reachable, using known recipes: " + e.Message);
            var known = LoadOffline(out _);
            var cat = new CatalogFile();
            if (known is not null)
                foreach (var m in known.Mods.Where(m => m.RecipeSource == "catalog" && m.Recipe is not null)) cat.Mods.Add(m.Recipe!.Value);
            return cat;
        }
    }
}
