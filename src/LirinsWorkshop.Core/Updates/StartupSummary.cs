using LirinsWorkshop.Core.Index;
using LirinsWorkshop.Core.Localization;
using LirinsWorkshop.Core.Mods;
using LirinsWorkshop.Core.Settings;

namespace LirinsWorkshop.Core.Updates;

public static class StartupSummary
{
    /// <summary>
    /// Compares the mod ids with those seen before and marks new ones. On the very first start nothing is new.
    /// Returns the ids that became new now.
    /// </summary>
    public static List<string> TrackNewMods(IndexFile index, AppState state)
    {
        var ids = ModCatalog.VisibleMods(index).Select(m => m.Id).ToList();
        if (state.KnownModIds is null)
        {
            state.KnownModIds = ids;
            return [];
        }
        var known = new HashSet<string>(state.KnownModIds, StringComparer.OrdinalIgnoreCase);
        var fresh = ids.Where(id => !known.Contains(id)).ToList();
        foreach (var id in fresh)
            if (!state.NewModIds.Contains(id, StringComparer.OrdinalIgnoreCase)) state.NewModIds.Add(id);
        state.KnownModIds = state.KnownModIds.Concat(fresh).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        // Mods that disappeared are no longer new.
        state.NewModIds.RemoveAll(id => !ids.Contains(id, StringComparer.OrdinalIgnoreCase));
        return fresh;
    }

    /// <summary>One sentence: "2 mod updates, 1 new mod: Example Access." or "Everything is up to date."</summary>
    public static string Build(IReadOnlyList<ModEntry> entries, IReadOnlyList<string> newIds, IndexOrigin origin, DateTimeOffset generated)
    {
        var parts = new List<string>();
        int updates = entries.Count(e => e.UpdateAvailable);
        if (updates > 0) parts.Add(L.Plural("SummaryUpdates", updates));
        var newNames = entries.Where(e => newIds.Contains(e.Id, StringComparer.OrdinalIgnoreCase)).Select(e => e.Name).ToList();
        if (newNames.Count > 0) parts.Add(L.Plural("SummaryNewMods", newNames.Count, string.Join(", ", newNames)));
        var text = parts.Count == 0 ? L.T("SummaryUpToDate") : L.T("SummarySentence", string.Join(L.T("ListSeparator"), parts));
        if (origin is IndexOrigin.Cached or IndexOrigin.BuiltIn)
            text += " " + L.T("SummaryOffline", L.FormatDate(generated));
        return text;
    }
}
