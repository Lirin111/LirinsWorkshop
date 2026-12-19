using System.Text.Json;
using System.Text.Json.Nodes;
using Json.Schema;
using LirinsWorkshop.Core.Catalog;
using LirinsWorkshop.Core.Index;
using Xunit;

namespace LirinsWorkshop.Core.Tests;

/// <summary>Recipes, release and file selection, against the real published data of 19 December 2026.</summary>
public class CatalogTests
{
    private static string Base => AppContext.BaseDirectory;
    private static IndexFile RealIndex => IndexClient.TryParse(File.ReadAllText(Path.Combine(Base, "TestData", "real-index.json")))!;
    private static CatalogFile Catalog => CatalogFile.Parse(File.ReadAllText(Path.Combine(Base, "catalog", "mods.json")));

    [Fact]
    public void AllCatalogRecipesAreValid()
    {
        var problems = new List<string>();
        foreach (var m in Catalog.Mods)
        {
            var r = Core.Util.Json.Deserialize<Recipe>(m)!;
            problems.AddRange(RecipeValidator.Validate(r).Select(p => r.Id + ": " + p));
        }
        Assert.Empty(problems);
        Assert.Equal(18, Catalog.Mods.Count);
    }

    [Fact]
    public void AllCatalogRecipesMatchTheJsonSchema()
    {
        var schema = JsonSchema.FromText(File.ReadAllText(Path.Combine(Base, "catalog", "workshop.schema.json")));
        foreach (var m in Catalog.Mods)
        {
            var result = schema.Evaluate(m, new EvaluationOptions { OutputFormat = OutputFormat.List });
            var errors = (result.Details ?? []).Where(d => d.Errors is { Count: > 0 })
                .SelectMany(d => d.Errors!.Select(e => d.InstanceLocation + " " + e.Value));
            Assert.True(result.IsValid, m.GetProperty("id").GetString() + ": " + string.Join("; ", errors));
        }
    }

    [Fact]
    public void RecipeIdsAndReposAreUnique()
    {
        var recipes = Catalog.Mods.Select(m => Core.Util.Json.Deserialize<Recipe>(m)!).ToList();
        Assert.Equal(recipes.Count, recipes.Select(r => r.Id).Distinct().Count());
        Assert.Equal(recipes.Count, recipes.Select(r => r.Repo).Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }


    [Theory]
    [InlineData("a-space-for-the-unbound-accessibility", "v1.2.0", "AsftuAccessibilityMod-v1.1.0.zip")] // date trap and wrong file name
    [InlineData("broken-sword-reforged-access", "v1.1.0", "BrokenSwordReforgedAccess-1.1.0.zip")]
    [InlineData("gibbous-access", "v1.0.2", "GibbousAccess-1.0.2.zip")]
    [InlineData("monkey-island-access", "v1.0.1", "MonkeyIslandAccess-1.0.1.zip")]
    [InlineData("overclocked-access", "v1.0", "OverclockedAccess-1.0.zip")]
    [InlineData("the-longest-journey-access", "v1.2.2", "TLJAccess-v1.2.2.zip")] // never the source zip
    [InlineData("witcher-access", "v1.0.3", "WitcherAccess_1.0.3.zip")]
    [InlineData("jitsu-squad-accessibility", "v1.0", "JitsuSquad_Accessibility_Installer.zip")]
    [InlineData("marvel-cosmic-invasion-accessibility", "v1.0.0", "MCIAccessibilityInstaller.exe")]
    [InlineData("tmnt-shredders-revenge-accessibility", "v1.0.0", "TMNTAccessibilityInstaller.exe")]
    [InlineData("the-drifter-accessibility", "1.0.2", "TheDrifterAccessibility-v1.0.2.zip")]
    [InlineData("vampire-crawlers-accessibility", "1.2", "VC_Access.1.2.zip")]
    [InlineData("hand-of-fate-accessibility", "v1.0", "HandOfFateAccessibility-v1.0.zip")]
    [InlineData("hand-of-fate-2-accessibility", "1.4.0", "HandOfFate2_Accessibility_Mod_v1.4.0.zip")] // older tag v1.2.0 must lose
    [InlineData("silence-access", "1.1", "SilenceAccessibilityMod_v1.1.zip")]
    [InlineData("loco-motive-accessibility", "1.4.1", "Loco.Motive.v.1.4.1.zip")] // V1.3.2 and empty releases
    [InlineData("slots-and-daggers-access", "v1.0.0", "SlotsAndDaggers-Accessibility-v1.0.0.zip")]
    public void NewestReleaseAndFileForEveryCurrentMod(string id, string tag, string asset)
    {
        var mod = RealIndex.FindMod(id)!;
        var newest = ReleaseSelector.Newest(mod, includeTestVersions: false)!;
        Assert.Equal(tag, newest.Tag);
        Assert.Equal(asset, ReleaseSelector.PickAsset(newest, mod.GetRecipe()!.Asset)!.Name);
    }

    [Fact]
    public void SourceZipIsNeverPickedEvenWithoutRecipe()
    {
        var tlj = RealIndex.FindMod("the-longest-journey-access")!;
        var rel = tlj.Releases.First(r => r.Tag == "v1.2.2");
        Assert.Equal("TLJAccess-v1.2.2.zip", ReleaseSelector.PickAsset(rel, null)!.Name);
        foreach (var name in new[] { "x-source.zip", "src.zip", "Mod.pdb", "symbols.zip", "MOD-SRC.ZIP" })
            Assert.True(ReleaseSelector.IsForbiddenAsset(name), name);
    }

    [Fact]
    public void HadesIsOneModWithBothReposAndResolvedPackages()
    {
        var h = RealIndex.FindMod("hades2-blind-accessibility")!;
        Assert.Contains("Hades2TolkCompatability", h.Repos);
        Assert.DoesNotContain(RealIndex.Mods, m => m.Repo == "Hades2TolkCompatability");
        Assert.Equal("Lirin-Blind_Accessibility", h.ThunderstorePackages.Last().FullName);
        Assert.Contains(h.ThunderstorePackages, p => p.FullName == "Hell2Modding-Hell2Modding");
        Assert.All(h.ThunderstorePackages, p => Assert.NotNull(p.Sha256));
        Assert.Equal("1.0.7", ReleaseSelector.Newest(h, false)!.Tag);
    }

    [Fact]
    public void EmptyRepositoryIsHidden()
    {
        var idx = RealIndex;
        Assert.True(idx.Mods.Single(m => m.Repo == "Vampire-Crawlers-Accessibility-").Hidden);
        Assert.DoesNotContain(idx.Mods, m => m.Repo == "LirinsWorkshop");
        Assert.Equal(18, Mods.ModCatalog.VisibleMods(idx).Count());
    }

    [Fact]
    public void PrereleasesAreSkippedUnlessTestVersionsAreOn()
    {
        var mod = new IndexMod
        {
            Id = "x", Repo = "x",
            Releases =
            [
                new IndexRelease { Tag = "v2.0-beta", Prerelease = true, Assets = [new IndexAsset { Name = "x.zip", Size = 1, Url = "https://github.com/Lirin111/x/a.zip" }] },
                new IndexRelease { Tag = "v1.5", Assets = [new IndexAsset { Name = "x.zip", Size = 1, Url = "https://github.com/Lirin111/x/b.zip" }] },
            ],
        };
        Assert.Equal("v1.5", ReleaseSelector.Newest(mod, false)!.Tag);
        Assert.Equal("v2.0-beta", ReleaseSelector.Newest(mod, true)!.Tag);
    }

    [Fact]
    public void RecipeWithNewerSchemaIsReportedAsTooNew()
    {
        var mod = new IndexMod { Id = "f", Repo = "f", Recipe = JsonDocument.Parse("""{ "schemaVersion": 99, "id": "f" }""").RootElement };
        Assert.True(mod.RecipeTooNew);
        Assert.Null(mod.GetRecipe());
        var entry = new Mods.ModEntry { Index = mod };
        Assert.Equal(Mods.ModStatus.NeedsAppUpdate, entry.Status);
    }

    [Fact]
    public void FilesMappingWithTopFolderAndWildcards()
    {
        var recipe = Core.Util.Json.Deserialize<Recipe>(Catalog.Mods.First(m => m.GetProperty("id").GetString() == "hand-of-fate-2-accessibility"))!;
        // The 1.3.0 package had everything inside one top folder; 1.4.0 did not. Both must map the same way.
        var withTop = new List<string> { "HandOfFate2_Accessibility_Mod_v1.3.0/Mods/HandOfFate2_AccessibilityMod.dll", "HandOfFate2_Accessibility_Mod_v1.3.0/Tolk.dll", "HandOfFate2_Accessibility_Mod_v1.3.0/SAAPI32.dll" };
        var flat = new List<string> { "Mods/HandOfFate2_AccessibilityMod.dll", "Tolk.dll", "SAAPI32.dll" };
        var a = Install.InstallService.MapPackageFiles(recipe, @"C:\pkg", withTop).Select(x => x.target).OrderBy(x => x).ToList();
        var b = Install.InstallService.MapPackageFiles(recipe, @"C:\pkg", flat).Select(x => x.target).OrderBy(x => x).ToList();
        Assert.Equal(["Mods/HandOfFate2_AccessibilityMod.dll", "SAAPI32.dll", "Tolk.dll"], a);
        Assert.Equal(a, b);
    }

    [Fact]
    public void PackageWithOnlyAModsFolderIsNotStripped()
    {
        var recipe = new Recipe { Install = new InstallSpec { Type = InstallTypes.Extract, StripTopFolder = true } };
        var t = Install.InstallService.MapPackageFiles(recipe, @"C:\pkg", ["Mods/a.dll", "Mods/b.dll"]).Select(x => x.target).ToList();
        Assert.Equal(["Mods/a.dll", "Mods/b.dll"], t);
    }
}
