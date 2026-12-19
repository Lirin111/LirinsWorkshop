using LirinsWorkshop.Core.Catalog;
using LirinsWorkshop.Core.Games;
using LirinsWorkshop.Core.Index;
using LirinsWorkshop.Core.Platform;
using LirinsWorkshop.Core.Settings;
using LirinsWorkshop.Core.Util;

namespace LirinsWorkshop.Core.Mods;

/// <summary>Builds the list of mods with their game and install state. Slow (reads disks): run it in the background.</summary>
public sealed class ModCatalog
{
    private readonly GameLocator _locator;
    private readonly ModDetector _detector;
    private readonly ReceiptStore _receipts;

    public ModCatalog(ISystemEnvironment env, ReceiptStore receipts)
    {
        _locator = new GameLocator(env);
        _detector = new ModDetector(env);
        _receipts = receipts;
    }

    public GameLocator Locator => _locator;
    public ModDetector Detector => _detector;

    public static IEnumerable<IndexMod> VisibleMods(IndexFile index) =>
        index.Mods.Where(m => !m.Hidden && m.GetRecipe()?.Hidden != true);

    public List<ModEntry> Build(IndexFile index, AppSettings settings, AppState state)
    {
        _locator.Refresh();
        var list = new List<ModEntry>();
        foreach (var im in VisibleMods(index))
        {
            try { list.Add(BuildOne(im, settings, state)); }
            catch (Exception e)
            {
                Log.Error("Checking mod " + im.Id + " failed", e);
                list.Add(new ModEntry { Index = im, Recipe = im.GetRecipe(), Newest = ReleaseSelector.Newest(im, settings.IncludeTestVersions) });
            }
        }
        return list;
    }

    public ModEntry BuildOne(IndexMod im, AppSettings settings, AppState state)
    {
        var recipe = im.GetRecipe();
        var entry = new ModEntry
        {
            Index = im,
            Recipe = recipe,
            Newest = ReleaseSelector.Newest(im, settings.IncludeTestVersions),
            IsNew = state.NewModIds.Contains(im.Id, StringComparer.OrdinalIgnoreCase),
        };
        if (recipe is null) return entry;

        settings.ChosenFolders.TryGetValue(im.Id, out var chosen);
        entry.Games = _locator.Locate(recipe, chosen);
        var receipt = _receipts.Get(im.Id);
        entry.Game = ChooseGame(entry.Games, settings, im.Id, receipt);
        if (entry.Game is null) return entry;

        entry.Installed = _detector.Detect(recipe, entry.Game.Path, receipt);
        if (entry.Installed.Installed)
        {
            entry.Inactive = !ModDetector.IsActive(recipe, entry.Game.Path);
            if (recipe.Install.Type == InstallTypes.Thunderstore && receipt is not null && im.ThunderstorePackages.Count > 0)
            {
                var want = im.ThunderstorePackages.Select(p => p.FullName + "-" + p.Version).ToHashSet(StringComparer.OrdinalIgnoreCase);
                entry.DependenciesChanged = !want.SetEquals(receipt.ThunderstorePackages);
            }
        }
        else if (recipe.Install.CompatibleFiles.Count > 0)
        {
            entry.GameVersionUnsupported = !ModDetector.IsGameCompatible(recipe, entry.Game.Path, out _);
        }
        return entry;
    }

    private static GameCandidate? ChooseGame(List<GameCandidate> games, AppSettings settings, string modId, Receipt? receipt)
    {
        if (games.Count == 0) return null;
        if (settings.PreferredInstall.TryGetValue(modId, out var pref))
        {
            var p = games.FirstOrDefault(g => SamePath(g.Path, pref));
            if (p is not null) return p;
        }
        if (receipt is not null)
        {
            var r = games.FirstOrDefault(g => SamePath(g.Path, receipt.GameDir));
            if (r is not null) return r;
        }
        return games.FirstOrDefault(g => g.State == GameInstallState.Ready) ?? games[0];
    }

    /// <summary>True when the game was found in more than one place and the user has not chosen yet.</summary>
    public static bool NeedsStoreChoice(ModEntry e, AppSettings settings) =>
        e.Games.Count(g => g.State == GameInstallState.Ready) > 1 &&
        !(settings.PreferredInstall.TryGetValue(e.Id, out var p) && e.Games.Any(g => SamePath(g.Path, p))) &&
        !e.Installed.HasReceipt;

    public static bool SamePath(string a, string b)
    {
        try { return string.Equals(Path.GetFullPath(a).TrimEnd('\\', '/'), Path.GetFullPath(b).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase); }
        catch (Exception) { return false; }
    }
}
