using System.Text.RegularExpressions;
using LirinsWorkshop.Core.Index;
using LirinsWorkshop.Core.Util;

namespace LirinsWorkshop.Core.Catalog;

public static partial class ReleaseSelector
{
    [GeneratedRegex(@"source|src|symbols|pdb", RegexOptions.IgnoreCase)]
    private static partial Regex ForbiddenRegex();

    /// <summary>True for files that must never be downloaded: source code, symbols, pdb.</summary>
    public static bool IsForbiddenAsset(string name) => ForbiddenRegex().IsMatch(name);

    /// <summary>
    /// The newest usable release: the highest version number (not the newest date), skipping
    /// prereleases unless test versions are on, and skipping releases without a usable file.
    /// </summary>
    public static IndexRelease? Newest(IndexMod mod, bool includeTestVersions)
    {
        var recipe = mod.GetRecipe();
        return mod.Releases
            .Where(r => includeTestVersions || !r.Prerelease)
            .Where(r => r.Version is not null)
            .Where(r => recipe?.Source == "thunderstore" || PickAsset(r, recipe?.Asset) is not null)
            .OrderByDescending(r => r.Version!)
            .ThenByDescending(r => r.Date ?? DateTimeOffset.MinValue)
            .FirstOrDefault();
    }

    public static IndexAsset? PickAsset(IndexRelease release, AssetRule? rule)
    {
        var candidates = release.Assets.Where(a => !IsForbiddenAsset(a.Name)).ToList();
        if (rule is not null)
            candidates = candidates.Where(a => !rule.Exclude.Any(p => Wildcard.IsMatch(p, a.Name))).ToList();
        var include = rule?.Include is { Count: > 0 } inc ? inc : ["*.zip", "*.exe"];
        foreach (var pattern in include)
        {
            var hit = candidates.FirstOrDefault(a => Wildcard.IsMatch(pattern, a.Name));
            if (hit is not null) return hit;
        }
        return null;
    }
}
