using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using LirinsWorkshop.Core.Index;
using LirinsWorkshop.Core.Settings;
using LirinsWorkshop.Core.Testing;
using LirinsWorkshop.Core.Updates;
using Xunit;

namespace LirinsWorkshop.Core.Tests;

public class IndexTests
{
    private static IndexClient Client(TestEnv env, out FakeWebHandler web)
    {
        web = env.Web;
        var http = AllowListHandler.CreateClient(env.Web);
        return new IndexClient(env.AppPaths, http, () => File.ReadAllText(Path.Combine(env.Root, "builtin-index.json")));
    }

    [Fact]
    public async Task PublishedIndexIsUsedAndCachedWithETag()
    {
        using var env = new TestEnv();
        var c = Client(env, out var web);
        var r = await c.RefreshAsync(env.State, default);
        Assert.Equal(IndexOrigin.Published, r.Origin);
        Assert.True(r.Changed);
        Assert.True(File.Exists(env.AppPaths.CachedIndex));
        var r2 = await c.RefreshAsync(env.State, default);
        Assert.Equal(IndexOrigin.Published, r2.Origin);
        Assert.False(r2.Changed); // 304 thanks to the ETag
        Assert.All(web.Requests, u => Assert.StartsWith("https://", u));
    }

    [Fact]
    public async Task NoInternet_FirstStartUsesBuiltInCopy_LaterTheSavedCopy()
    {
        using var env = new TestEnv();
        env.Web.Offline = true;
        var c = Client(env, out _);
        var r = await c.RefreshAsync(env.State, default);
        Assert.Equal(IndexOrigin.BuiltIn, r.Origin);
        Assert.NotEmpty(r.Index.Mods);

        env.Web.Offline = false;
        await c.RefreshAsync(new AppState(), default); // saves a copy
        env.Web.Offline = true;
        var r3 = await c.RefreshAsync(new AppState(), default);
        Assert.Equal(IndexOrigin.Cached, r3.Origin);
    }

    [Fact]
    public async Task BrokenIndexIsNotUsed()
    {
        using var env = new TestEnv();
        File.WriteAllText(env.Sample.IndexFile, "{ this is not json");
        var c = Client(env, out _);
        var r = await c.RefreshAsync(env.State, default);
        Assert.NotEqual(IndexOrigin.Published, r.Origin);
        Assert.NotEmpty(r.Index.Mods);
        Assert.Contains("broken", r.Problem);
    }

    [Fact]
    public async Task OldIndexFallsBackToGitHubApiAndRespectsRateLimit()
    {
        using var env = new TestEnv();
        var node = JsonNode.Parse(File.ReadAllText(env.Sample.IndexFile))!;
        node["generated"] = DateTimeOffset.UtcNow.AddDays(-3).ToString("o");
        File.WriteAllText(env.Sample.IndexFile, node.ToJsonString());
        // The API answers "rate limit reached".
        env.Web.Override = req =>
        {
            if (req.RequestUri!.Host != "api.github.com") return null;
            var resp = new HttpResponseMessage(HttpStatusCode.Forbidden) { Content = new StringContent("{\"message\":\"API rate limit exceeded\"}") };
            resp.Headers.Add("X-RateLimit-Remaining", "0");
            resp.Headers.Add("X-RateLimit-Reset", DateTimeOffset.UtcNow.AddMinutes(40).ToUnixTimeSeconds().ToString());
            return resp;
        };
        var c = Client(env, out var web);
        var r = await c.RefreshAsync(env.State, default);
        Assert.Equal(IndexOrigin.Cached, r.Origin); // the old index was saved and is still used
        Assert.NotNull(env.State.ApiRateLimitResetUtc);
        int apiCalls = web.Requests.Count(u => u.Contains("api.github.com"));
        Assert.Equal(1, apiCalls);

        // Until the reset time the API is not asked again.
        await c.RefreshAsync(env.State, default);
        Assert.Equal(apiCalls, web.Requests.Count(u => u.Contains("api.github.com")));
    }

    [Fact]
    public async Task NewRepositoryWithWorkshopJsonAppearsWithoutAppUpdate()
    {
        // The app asks the API directly (published index unreachable): a brand new repository with a
        // workshop.json must appear as a fully installable mod; an empty repository stays hidden.
        using var env = new TestEnv();
        File.Delete(env.Sample.IndexFile);
        var api = Path.Combine(env.Sample.Web, "api.github.com");
        void W(string rel, string text) { var p = Path.Combine(api, rel); Directory.CreateDirectory(Path.GetDirectoryName(p)!); File.WriteAllText(p, text, Encoding.UTF8); }
        W(@"users\Lirin111\repos__per_page-100_type-owner_sort-full_name", """
            [ { "name": "BrandNewAccess", "description": "A new mod", "html_url": "https://github.com/Lirin111/BrandNewAccess", "default_branch": "main", "fork": false, "size": 10 },
              { "name": "EmptyThing", "description": null, "html_url": "https://github.com/Lirin111/EmptyThing", "default_branch": "main", "fork": false, "size": 0 } ]
            """);
        W(@"repos\Lirin111\BrandNewAccess\releases__per_page-100", """
            [ { "tag_name": "v0.9", "name": "0.9", "draft": false, "prerelease": false, "published_at": "2026-12-18T10:00:00Z", "body": "First",
                "assets": [ { "name": "BrandNew-0.9.zip", "size": 1234, "browser_download_url": "https://github.com/Lirin111/BrandNewAccess/releases/download/v0.9/BrandNew-0.9.zip", "digest": "sha256:aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa" } ] },
              { "tag_name": "v1.0", "draft": true, "prerelease": false, "assets": [] } ]
            """);
        W(@"repos\Lirin111\EmptyThing\releases__per_page-100", "[]");
        W(@"repos\Lirin111\LirinsWorkshop\releases__per_page-100", "[]");
        var raw = Path.Combine(env.Sample.Web, "raw.githubusercontent.com", "Lirin111", "BrandNewAccess", "main", "workshop.json");
        Directory.CreateDirectory(Path.GetDirectoryName(raw)!);
        File.WriteAllText(raw, """
            { "schemaVersion": 1, "id": "brand-new-access", "name": "Brand New Access", "gameName": "Brand New Game", "repo": "BrandNewAccess",
              "description": { "en": "New." }, "stores": { "steam": ["777"] }, "gameCheck": { "anyOf": [["New.exe"]] },
              "install": { "type": "extract" }, "installedCheck": { "files": ["Mods/New.dll"] } }
            """);
        var catalog = Path.Combine(env.Sample.Web, "raw.githubusercontent.com", "Lirin111", "LirinsWorkshop", "main", "catalog", "mods.json");
        Directory.CreateDirectory(Path.GetDirectoryName(catalog)!);
        File.WriteAllText(catalog, """{ "schemaVersion": 1, "hidden": [], "mods": [] }""");

        var c = Client(env, out _);
        // No previous index: the built-in copy has 8 mods, the API has 1 visible, so the shrink guard must be bypassed
        // only when nothing was saved. Use a fresh state and no saved copy.
        var src = new GitHubIndexSource(AllowListHandler.CreateClient(env.Web), "Lirin111", null) { ComputeThunderstoreHashes = false };
        var idx = await src.BuildAsync(CatalogFile.Parse(File.ReadAllText(catalog)), null, default);
        var mod = idx.FindMod("brand-new-access")!;
        Assert.Equal("workshop.json", mod.RecipeSource);
        Assert.NotNull(mod.GetRecipe());
        Assert.Single(mod.Releases); // the draft is skipped
        Assert.True(idx.Mods.Single(m => m.Repo == "EmptyThing").Hidden);
        Assert.Single(Mods.ModCatalog.VisibleMods(idx));

        // The shrink guard: with the 8-mod index as previous, a 1-mod result is refused.
        await Assert.ThrowsAsync<InvalidOperationException>(() => src.BuildAsync(new CatalogFile(), env.Index, default));
        _ = c;
    }

    [Fact]
    public async Task OneFailingRepositoryKeepsItsPreviousData()
    {
        using var env = new TestEnv();
        var api = Path.Combine(env.Sample.Web, "api.github.com");
        Directory.CreateDirectory(Path.Combine(api, "users", "Lirin111"));
        File.WriteAllText(Path.Combine(api, "users", "Lirin111", "repos__per_page-100_type-owner_sort-full_name"), """
            [ { "name": "ExampleAccess", "html_url": "https://github.com/Lirin111/ExampleAccess", "default_branch": "main", "size": 5 } ]
            """);
        env.Web.Override = req => req.RequestUri!.AbsolutePath.Contains("/repos/Lirin111/ExampleAccess/releases")
            ? new HttpResponseMessage(HttpStatusCode.InternalServerError) : null;
        var prev = new IndexFile { Mods = [env.Index.FindMod("example-access")!] };
        var src = new GitHubIndexSource(AllowListHandler.CreateClient(env.Web), "Lirin111", null);
        var idx = await src.BuildAsync(new CatalogFile(), prev, default);
        Assert.Equal(2, idx.FindMod("example-access")!.Releases.Count);
        Assert.Contains(src.Warnings, w => w.Contains("ExampleAccess"));
    }

    [Fact]
    public void NewModsAreMarkedOnlyAfterTheFirstStart()
    {
        using var env = new TestEnv();
        var state = new AppState();
        Assert.Empty(StartupSummary.TrackNewMods(env.Index, state)); // first start: nothing is new
        Assert.Empty(state.NewModIds);
        var bigger = IndexClient.TryParse(File.ReadAllText(env.Sample.IndexFile))!;
        bigger.Mods.Add(new IndexMod { Id = "fresh-mod", Repo = "FreshMod", Name = "Fresh Mod" });
        var fresh = StartupSummary.TrackNewMods(bigger, state);
        Assert.Equal(["fresh-mod"], fresh);
        Assert.Contains("fresh-mod", state.NewModIds);
        Assert.Empty(StartupSummary.TrackNewMods(bigger, state)); // known now, still marked until selected
        Assert.Contains("fresh-mod", state.NewModIds);
    }

    [Fact]
    public void SummarySentence()
    {
        using var env = new TestEnv();
        var entries = env.Catalog.Build(env.Index, env.Settings, env.State);
        Assert.Equal("Everything is up to date.", StartupSummary.Build(entries.Where(e => !e.UpdateAvailable).ToList(), [], IndexOrigin.Published, DateTimeOffset.Now));
        // Example Access installed at 1.0 makes one update; one new mod.
        var e = entries.First(x => x.Id == "example-access");
        e.Installed = new Mods.InstalledInfo(true, Versioning.ModVersion.Parse("1.0"), true);
        var text = StartupSummary.Build(entries, ["melon-mod"], IndexOrigin.Published, DateTimeOffset.Now);
        Assert.Equal("1 mod update, 1 new mod: Melon Mod.", text);
        Localization.L.SetLanguage("pl");
        try
        {
            Assert.Equal("1 aktualizacja moda, 1 nowy mod: Melon Mod.", StartupSummary.Build(entries, ["melon-mod"], IndexOrigin.Published, DateTimeOffset.Now));
        }
        finally { Localization.L.SetLanguage("en"); }
    }

    [Fact]
    public void AppUpdateFindingAndPendingOutcome()
    {
        var idx = new IndexFile
        {
            App = new AppReleases
            {
                Releases =
                [
                    new IndexRelease { Tag = "v1.2.0", Assets = [new IndexAsset { Name = AppUpdater.SetupAssetName, Size = 10, Sha256 = new string('b', 64), Url = "https://github.com/Lirin111/LirinsWorkshop/releases/download/v1.2.0/LirinsWorkshopSetup.exe" }] },
                    new IndexRelease { Tag = "v1.3.0-beta", Prerelease = true, Assets = [new IndexAsset { Name = AppUpdater.SetupAssetName, Size = 10 }] },
                ],
            },
        };
        Assert.Equal("v1.2.0", AppUpdater.FindUpdate(idx, "1.1.0", false, null)!.Tag);
        Assert.Null(AppUpdater.FindUpdate(idx, "1.1.0", false, "1.2.0")); // skipped
        Assert.Null(AppUpdater.FindUpdate(idx, "1.2.0", false, null));
        Assert.Equal("v1.3.0-beta", AppUpdater.FindUpdate(idx, "1.1.0", true, null)!.Tag);

        var state = new AppState();
        AppUpdater.MarkPending(state, "1.1.0", "1.2.0");
        Assert.Equal(StartupUpdateOutcome.Failed, AppUpdater.CheckPending(state, "1.1.0"));
        Assert.Equal(StartupUpdateOutcome.None, AppUpdater.CheckPending(state, "1.1.0")); // counted once per attempt
        AppUpdater.MarkPending(state, "1.1.0", "1.2.0");
        Assert.Equal(StartupUpdateOutcome.FailedTwice, AppUpdater.CheckPending(state, "1.1.0"));
        AppUpdater.MarkPending(state, "1.1.0", "1.2.0");
        Assert.Equal(StartupUpdateOutcome.Updated, AppUpdater.CheckPending(state, "1.2.0"));
        Assert.Null(state.PendingUpdate);
    }

    [Fact]
    public void DownloaderAllowsOnlyLirinLavaGangAndThunderstore()
    {
        var d = new Install.Downloader(new FakeWebHandler(Path.GetTempPath()));
        Assert.True(d.IsAllowedOrigin(new Uri("https://github.com/Lirin111/GibbousAccess/releases/download/v1/x.zip")));
        Assert.True(d.IsAllowedOrigin(new Uri("https://github.com/LavaGang/MelonLoader/releases/download/v0.5.4/MelonLoader.x86.zip")));
        Assert.True(d.IsAllowedOrigin(new Uri("https://thunderstore.io/package/download/Lirin/Blind_Accessibility/1.0.7/")));
        Assert.False(d.IsAllowedOrigin(new Uri("http://github.com/Lirin111/x/a.zip")));
        Assert.False(d.IsAllowedOrigin(new Uri("https://github.com/SomeoneElse/x/releases/download/v1/a.zip")));
        Assert.False(d.IsAllowedOrigin(new Uri("https://example.com/a.zip")));
        Assert.True(d.IsAllowedRedirect(new Uri("https://release-assets.githubusercontent.com/abc")));
        Assert.False(d.IsAllowedRedirect(new Uri("https://evil.example/abc")));
    }

    [Fact]
    public async Task RedirectToForeignHostIsRefused()
    {
        using var env = new TestEnv();
        env.Web.Override = req =>
        {
            if (!req.RequestUri!.AbsolutePath.EndsWith(".zip")) return null;
            var r = new HttpResponseMessage(HttpStatusCode.Found);
            r.Headers.Location = new Uri("https://evil.example/payload.zip");
            return r;
        };
        var res = await env.NewInstaller().InstallAsync(env.Entry("example-access"), env.Index, new FakeUi(), default);
        Assert.False(res.Success);
        Assert.Contains("not one of the allowed places", res.Message);
    }
}
