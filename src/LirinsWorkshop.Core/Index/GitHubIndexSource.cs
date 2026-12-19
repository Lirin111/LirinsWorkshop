using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using LirinsWorkshop.Core.Catalog;
using LirinsWorkshop.Core.Util;
using LirinsWorkshop.Core.Versioning;

namespace LirinsWorkshop.Core.Index;

public sealed class RateLimitException(DateTimeOffset? reset) : Exception("GitHub API rate limit reached")
{
    public DateTimeOffset? Reset { get; } = reset;
}

/// <summary>
/// Builds index.json from GitHub (repositories, releases, workshop.json), the catalog, Thunderstore and MelonLoader releases.
/// Used by tools/IndexBuilder every hour, and by the app when the published index cannot be reached.
/// </summary>
public sealed class GitHubIndexSource
{
    private readonly HttpClient _http;
    private readonly string _owner;
    private readonly string? _token;
    public bool ComputeThunderstoreHashes { get; set; } = true;
    /// <summary>Download and hash release files that GitHub has no digest for (index builder only).</summary>
    public bool ComputeMissingDigests { get; set; }
    public int? RateRemaining { get; private set; }
    public DateTimeOffset? RateReset { get; private set; }
    public List<string> Warnings { get; } = [];
    public string AppRepoName { get; set; } = "LirinsWorkshop";

    public GitHubIndexSource(HttpClient http, string owner, string? token)
    {
        _http = http;
        _owner = owner;
        _token = token;
    }

    private async Task<HttpResponseMessage> ApiGetAsync(string url, CancellationToken ct)
    {
        if (RateRemaining is 0 && RateReset > DateTimeOffset.UtcNow) throw new RateLimitException(RateReset);
        var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.UserAgent.ParseAdd("LirinsWorkshop-Index/" + Install.AppInfo.Version);
        req.Headers.Accept.ParseAdd("application/vnd.github+json");
        req.Headers.TryAddWithoutValidation("X-GitHub-Api-Version", "2022-11-28");
        if (_token is not null) req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _token);
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(30));
        var resp = await _http.SendAsync(req, cts.Token).ConfigureAwait(false);
        if (resp.Headers.TryGetValues("X-RateLimit-Remaining", out var rem) && int.TryParse(rem.FirstOrDefault(), out var r)) RateRemaining = r;
        if (resp.Headers.TryGetValues("X-RateLimit-Reset", out var rs) && long.TryParse(rs.FirstOrDefault(), out var epoch))
            RateReset = DateTimeOffset.FromUnixTimeSeconds(epoch);
        if ((resp.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests) && RateRemaining is 0)
        {
            resp.Dispose();
            throw new RateLimitException(RateReset);
        }
        return resp;
    }

    private async Task<List<JsonElement>> ApiGetPagedAsync(string url, CancellationToken ct)
    {
        var all = new List<JsonElement>();
        string? next = url;
        int guard = 0;
        while (next is not null && guard++ < 20)
        {
            using var resp = await ApiGetAsync(next, ct).ConfigureAwait(false);
            resp.EnsureSuccessStatusCode();
            var text = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            using var doc = JsonDocument.Parse(text);
            foreach (var e in doc.RootElement.EnumerateArray()) all.Add(e.Clone());
            next = NextLink(resp);
        }
        return all;
    }

    private static string? NextLink(HttpResponseMessage resp)
    {
        if (!resp.Headers.TryGetValues("Link", out var links)) return null;
        foreach (var part in string.Join(",", links).Split(','))
        {
            var p = part.Trim();
            if (!p.EndsWith("rel=\"next\"")) continue;
            int a = p.IndexOf('<'), b = p.IndexOf('>');
            if (a >= 0 && b > a) return p[(a + 1)..b];
        }
        return null;
    }

    /// <summary>Number of API requests a full build needs, to check against the rate limit first.</summary>
    public static int EstimateRequests(int repoCount, int loaderCount) => 1 + repoCount + loaderCount + 1;

    public async Task<IndexFile> BuildAsync(CatalogFile catalog, IndexFile? previous, CancellationToken ct)
    {
        Warnings.Clear();
        var index = new IndexFile { Generated = DateTimeOffset.UtcNow, Owner = _owner, Origin = "index" };

        var repos = await ApiGetPagedAsync($"https://api.github.com/users/{_owner}/repos?per_page=100&type=owner&sort=full_name", ct).ConfigureAwait(false);
        if (repos.Count == 0) throw new InvalidOperationException("GitHub returned no repositories; refusing to build an empty index.");

        // Recipes from the catalog, by repository name.
        var catalogByRepo = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
        foreach (var m in catalog.Mods)
            if (CatalogFile.RecipeRepo(m) is { } repo) catalogByRepo[repo] = m;

        var hidden = new HashSet<string>(catalog.Hidden, StringComparer.OrdinalIgnoreCase) { AppRepoName };
        var perRepo = new List<RepoData>();
        foreach (var repo in repos)
        {
            ct.ThrowIfCancellationRequested();
            var name = repo.GetProperty("name").GetString()!;
            if (string.Equals(name, AppRepoName, StringComparison.OrdinalIgnoreCase)) continue;
            var data = new RepoData
            {
                Name = name,
                Description = repo.TryGetProperty("description", out var d) && d.ValueKind == JsonValueKind.String ? d.GetString() : null,
                HtmlUrl = repo.GetProperty("html_url").GetString()!,
                DefaultBranch = repo.TryGetProperty("default_branch", out var br) ? br.GetString() ?? "main" : "main",
                Fork = repo.TryGetProperty("fork", out var f) && f.GetBoolean(),
                Size = repo.TryGetProperty("size", out var sz) ? sz.GetInt64() : 0,
                Archived = repo.TryGetProperty("archived", out var ar) && ar.GetBoolean(),
            };
            try
            {
                data.Releases = await GetReleasesAsync(name, ct).ConfigureAwait(false);
                data.Workshop = await GetWorkshopJsonAsync(name, data.DefaultBranch, ct).ConfigureAwait(false);
                data.Ok = true;
            }
            catch (RateLimitException) { throw; }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException)
            {
                Warnings.Add($"{name}: {e.Message}; previous data kept");
                data.Ok = false;
            }
            perRepo.Add(data);
        }

        // Build mods: one per recipe; repositories listed as extra repos join their main mod.
        var extraOf = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var r in perRepo)
        {
            var recipe = r.Workshop ?? (catalogByRepo.TryGetValue(r.Name, out var c) ? c : (JsonElement?)null);
            if (recipe is { } rec) foreach (var x in CatalogFile.RecipeExtraRepos(rec)) extraOf[x] = r.Name;
        }
        // Catalog recipes whose main repository is listed under another name are matched by extra repos too.
        foreach (var (repoName, rec) in catalogByRepo)
            foreach (var x in CatalogFile.RecipeExtraRepos(rec)) extraOf.TryAdd(x, repoName);

        foreach (var r in perRepo)
        {
            if (extraOf.ContainsKey(r.Name) && !string.Equals(extraOf[r.Name], r.Name, StringComparison.OrdinalIgnoreCase)
                && perRepo.Any(p => string.Equals(p.Name, extraOf[r.Name], StringComparison.OrdinalIgnoreCase))) continue;
            var prev = previous?.Mods.FirstOrDefault(m => m.Repos.Contains(r.Name, StringComparer.OrdinalIgnoreCase));
            if (!r.Ok && prev is not null) { index.Mods.Add(prev); continue; }

            JsonElement? recipe = r.Workshop;
            string source = "workshop.json";
            if (recipe is null && catalogByRepo.TryGetValue(r.Name, out var cr)) { recipe = cr; source = "catalog"; }
            if (recipe is null)
            {
                var viaExtra = catalogByRepo.Values.FirstOrDefault(v => CatalogFile.RecipeExtraRepos(v).Contains(r.Name, StringComparer.OrdinalIgnoreCase));
                if (viaExtra.ValueKind == JsonValueKind.Object) { recipe = viaExtra; source = "catalog"; }
            }
            if (recipe is null) source = "none";

            var mod = new IndexMod
            {
                Id = recipe is { } rr && rr.TryGetProperty("id", out var idp) && idp.GetString() is { Length: > 0 } id ? id : r.Name.ToLowerInvariant(),
                Repo = r.Name,
                Repos = [r.Name],
                Name = recipe is { } rn && rn.TryGetProperty("name", out var np) && np.GetString() is { Length: > 0 } nm ? nm : r.Name,
                RepoDescription = r.Description,
                HtmlUrl = r.HtmlUrl,
                DefaultBranch = r.DefaultBranch,
                RecipeSource = source,
                Recipe = recipe,
                Releases = r.Releases,
            };
            foreach (var x in recipe is { } re ? CatalogFile.RecipeExtraRepos(re) : [])
                if (!mod.Repos.Contains(x, StringComparer.OrdinalIgnoreCase)) mod.Repos.Add(x);

            bool noReleases = r.Releases.Count == 0;
            mod.Hidden = hidden.Contains(r.Name)
                || (recipe is null && noReleases && (r.Size == 0 || r.Fork))
                || (recipe is { } hr && hr.TryGetProperty("hidden", out var hp) && hp.ValueKind == JsonValueKind.True);
            index.Mods.Add(mod);
        }

        // Thunderstore mods
        foreach (var mod in index.Mods)
        {
            var rec = mod.GetRecipe();
            if (rec?.Source != "thunderstore" || rec.Install.Thunderstore is not { } ts) continue;
            try { await FillThunderstoreAsync(mod, ts, previous, ct).ConfigureAwait(false); }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException)
            {
                Warnings.Add($"Thunderstore {ts.Namespace}-{ts.Name}: {e.Message}; previous data kept");
                var prev = previous?.FindMod(mod.Id);
                if (prev is not null) { mod.Releases = prev.Releases; mod.ThunderstorePackages = prev.ThunderstorePackages; }
            }
        }

        // MelonLoader releases needed by recipes
        var loaderVersions = index.Mods.Select(m => m.GetRecipe()?.Loader).Where(l => l is { Included: false })
            .Select(l => l!.Version).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        foreach (var v in loaderVersions)
        {
            var prev = previous?.FindLoader("MelonLoader", v);
            if (prev is not null && prev.Assets.All(a => a.Sha256 is not null)) { index.Loaders.Add(prev); continue; }
            try
            {
                using var resp = await ApiGetAsync($"https://api.github.com/repos/LavaGang/MelonLoader/releases/tags/v{v}", ct).ConfigureAwait(false);
                resp.EnsureSuccessStatusCode();
                using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false));
                var lr = ParseRelease(doc.RootElement);
                index.Loaders.Add(new LoaderRelease { Name = "MelonLoader", Version = v, Tag = lr.Tag,
                    Assets = lr.Assets.Where(a => a.Name is "MelonLoader.x86.zip" or "MelonLoader.x64.zip").ToList() });
            }
            catch (RateLimitException) { throw; }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException)
            {
                Warnings.Add($"MelonLoader {v}: {e.Message}");
                if (prev is not null) index.Loaders.Add(prev);
            }
        }

        // Files published before GitHub added digests: compute sha256 once (remembered in the next index).
        if (ComputeMissingDigests)
        {
            var known = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (previous is not null)
                foreach (var a in previous.Mods.SelectMany(m => m.Releases).SelectMany(r => r.Assets).Concat(previous.Loaders.SelectMany(l => l.Assets)))
                    if (a.Sha256 is not null) known[a.Url + "|" + a.Size] = a.Sha256;
            var missing = index.Mods.Where(m => m.GetRecipe()?.Source != "thunderstore").SelectMany(m => m.Releases.Take(5)).SelectMany(r => r.Assets)
                .Concat(index.Loaders.SelectMany(l => l.Assets))
                .Where(a => a.Sha256 is null && !ReleaseSelector.IsForbiddenAsset(a.Name) && a.Size < 300_000_000).ToList();
            foreach (var a in missing)
            {
                if (known.TryGetValue(a.Url + "|" + a.Size, out var h)) { a.Sha256 = h; continue; }
                try { a.Sha256 = await HashUrlAsync(a.Url, ct).ConfigureAwait(false); }
                catch (Exception e) when (e is HttpRequestException or TaskCanceledException or IOException) { Warnings.Add($"hash of {a.Name}: {e.Message}"); }
            }
        }

        // The app's own releases
        try { index.App.Releases = await GetReleasesAsync(AppRepoName, ct).ConfigureAwait(false); }
        catch (HttpRequestException e) when (e.StatusCode == HttpStatusCode.NotFound) { index.App.Releases = []; }
        catch (RateLimitException) { throw; }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException)
        {
            Warnings.Add("App releases: " + e.Message);
            if (previous is not null) index.App = previous.App;
        }
        index.App.Repo = $"{_owner}/{AppRepoName}";
        index.Warnings = Warnings.ToList();

        // Never publish a much shorter index because of an error.
        if (previous is not null)
        {
            int before = previous.Mods.Count(m => !m.Hidden), after = index.Mods.Count(m => !m.Hidden);
            if (after == 0 || after < before * 0.75)
                throw new InvalidOperationException($"The new index has {after} mods, the previous one {before}; refusing to replace it.");
        }
        return index;
    }

    private async Task<List<IndexRelease>> GetReleasesAsync(string repo, CancellationToken ct)
    {
        var list = await ApiGetPagedAsync($"https://api.github.com/repos/{_owner}/{repo}/releases?per_page=100", ct).ConfigureAwait(false);
        return list.Where(r => !(r.TryGetProperty("draft", out var d) && d.GetBoolean()))
                   .Select(ParseRelease)
                   .OrderByDescending(r => r.Version ?? ModVersion.Parse("0"))
                   .Take(30) // enough history for version detection, keeps the index small
                   .ToList();
    }

    internal static IndexRelease ParseRelease(JsonElement r)
    {
        var rel = new IndexRelease
        {
            Tag = r.GetProperty("tag_name").GetString() ?? "",
            Name = r.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() : null,
            Date = r.TryGetProperty("published_at", out var p) && p.ValueKind == JsonValueKind.String && DateTimeOffset.TryParse(p.GetString(), out var dt) ? dt : null,
            Prerelease = r.TryGetProperty("prerelease", out var pr) && pr.GetBoolean(),
            Notes = r.TryGetProperty("body", out var b) && b.ValueKind == JsonValueKind.String ? Truncate(b.GetString(), 4000) : null,
        };
        if (r.TryGetProperty("assets", out var assets))
            foreach (var a in assets.EnumerateArray())
                rel.Assets.Add(new IndexAsset
                {
                    Name = a.GetProperty("name").GetString() ?? "",
                    Size = a.GetProperty("size").GetInt64(),
                    Url = a.GetProperty("browser_download_url").GetString() ?? "",
                    Sha256 = a.TryGetProperty("digest", out var dg) && dg.ValueKind == JsonValueKind.String ? FileUtil.NormalizeSha256(dg.GetString()) : null,
                });
        return rel;
    }

    private static string? Truncate(string? s, int max) => s is null || s.Length <= max ? s : s[..max] + "…";

    private async Task<JsonElement?> GetWorkshopJsonAsync(string repo, string branch, CancellationToken ct)
    {
        // raw.githubusercontent.com does not count against the API rate limit.
        var url = $"https://raw.githubusercontent.com/{_owner}/{repo}/{Uri.EscapeDataString(branch)}/workshop.json";
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(20));
        using var resp = await _http.GetAsync(url, cts.Token).ConfigureAwait(false);
        if (resp.StatusCode == HttpStatusCode.NotFound) return null;
        resp.EnsureSuccessStatusCode();
        var text = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        try
        {
            using var doc = JsonDocument.Parse(text, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
            if (doc.RootElement.ValueKind != JsonValueKind.Object) { Warnings.Add($"{repo}: workshop.json is not an object"); return null; }
            return doc.RootElement.Clone();
        }
        catch (JsonException e)
        {
            Warnings.Add($"{repo}: workshop.json is not valid JSON ({e.Message})");
            return null;
        }
    }

    // ------------------------------- Thunderstore -------------------------------

    private readonly Dictionary<string, List<JsonElement>> _tsCommunityCache = new();

    private async Task<List<JsonElement>> GetCommunityPackagesAsync(string community, CancellationToken ct)
    {
        if (_tsCommunityCache.TryGetValue(community, out var cached)) return cached;
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(60));
        using var resp = await _http.GetAsync($"https://thunderstore.io/c/{Uri.EscapeDataString(community)}/api/v1/package/", cts.Token).ConfigureAwait(false);
        resp.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false));
        var list = doc.RootElement.EnumerateArray().Select(e => e.Clone()).ToList();
        _tsCommunityCache[community] = list;
        return list;
    }

    private async Task FillThunderstoreAsync(IndexMod mod, ThunderstoreSpec ts, IndexFile? previous, CancellationToken ct)
    {
        var packages = await GetCommunityPackagesAsync(ts.Community, ct).ConfigureAwait(false);
        var byFullName = packages.ToDictionary(p => p.GetProperty("full_name").GetString()!, StringComparer.OrdinalIgnoreCase);
        var mainName = $"{ts.Namespace}-{ts.Name}";
        if (!byFullName.TryGetValue(mainName, out var main)) throw new InvalidOperationException("Package not found: " + mainName);

        var prevPkgs = previous?.Mods.SelectMany(m => m.ThunderstorePackages).GroupBy(p => p.FullName + "-" + p.Version)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase) ?? new();

        // Releases = versions of the main package.
        mod.Releases = main.GetProperty("versions").EnumerateArray().Select(v => new IndexRelease
        {
            Tag = v.GetProperty("version_number").GetString()!,
            Name = $"{mainName} {v.GetProperty("version_number").GetString()}",
            Date = DateTimeOffset.TryParse(v.GetProperty("date_created").GetString(), out var d) ? d : null,
            Assets = [new IndexAsset { Name = $"{mainName}-{v.GetProperty("version_number").GetString()}.zip", Url = v.GetProperty("download_url").GetString()!, Size = v.GetProperty("file_size").GetInt64() }],
        }).OrderByDescending(r => r.Version).Take(10).ToList();

        // Resolve dependencies recursively, latest version of each (as r2modman does).
        var resolved = new List<ThunderstorePackage>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        async Task Visit(string fullName)
        {
            if (!seen.Add(fullName)) return;
            if (!byFullName.TryGetValue(fullName, out var pkg)) throw new InvalidOperationException("Dependency not found: " + fullName);
            var latest = pkg.GetProperty("versions").EnumerateArray().First();
            var deps = latest.GetProperty("dependencies").EnumerateArray().Select(x => x.GetString()!).ToList();
            foreach (var dep in deps)
            {
                var cut = dep.LastIndexOf('-');
                if (cut > 0) await Visit(dep[..cut]).ConfigureAwait(false);
            }
            var version = latest.GetProperty("version_number").GetString()!;
            var entry = new ThunderstorePackage
            {
                FullName = pkg.GetProperty("full_name").GetString()!,
                Version = version,
                DownloadUrl = latest.GetProperty("download_url").GetString()!,
                Size = latest.GetProperty("file_size").GetInt64(),
                Date = DateTimeOffset.TryParse(latest.GetProperty("date_created").GetString(), out var dc) ? dc : null,
                Dependencies = deps,
                PackageUrl = pkg.TryGetProperty("package_url", out var pu) ? pu.GetString() : null,
            };
            if (prevPkgs.TryGetValue(entry.FullName + "-" + version, out var p) && p.Sha256 is not null) entry.Sha256 = p.Sha256;
            else if (ComputeThunderstoreHashes) entry.Sha256 = await HashUrlAsync(entry.DownloadUrl, ct).ConfigureAwait(false);
            resolved.Add(entry); // dependencies first, main package last
        }
        await Visit(mainName).ConfigureAwait(false);
        mod.ThunderstorePackages = resolved;
    }

    private async Task<string> HashUrlAsync(string url, CancellationToken ct)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromMinutes(2));
        await using var s = await _http.GetStreamAsync(url, cts.Token).ConfigureAwait(false);
        return Convert.ToHexStringLower(await SHA256.HashDataAsync(s, cts.Token).ConfigureAwait(false));
    }

    private sealed class RepoData
    {
        public string Name = "";
        public string? Description;
        public string HtmlUrl = "";
        public string DefaultBranch = "main";
        public bool Fork;
        public long Size;
        public bool Archived;
        public bool Ok;
        public List<IndexRelease> Releases = [];
        public JsonElement? Workshop;
    }
}
