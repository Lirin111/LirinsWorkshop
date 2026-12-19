using LirinsWorkshop.Core.Catalog;
using LirinsWorkshop.Core.Games;
using LirinsWorkshop.Core.Index;
using LirinsWorkshop.Core.Localization;
using LirinsWorkshop.Core.Versioning;

namespace LirinsWorkshop.Core.Mods;

public enum ModStatus
{
    UpdateAvailable,
    Installed,
    InstalledVersionUnknown,
    /// <summary>Mod files are there, but a game update switched the mod off.</summary>
    Inactive,
    NotInstalledGameFound,
    GameUpdating,
    GameNotFound,
    GameVersionUnsupported,
    ManualInstallation,
    NeedsAppUpdate,
    /// <summary>The game copy can only be modded with another tool (for example Xbox Game Pass).</summary>
    OtherTool,
}

/// <summary>Everything the interface shows about one mod.</summary>
public sealed class ModEntry
{
    public required IndexMod Index { get; init; }
    public Recipe? Recipe { get; init; }
    public string Id => Index.Id;
    public string Name => Recipe?.Name ?? Index.Name;
    public string GameName => Recipe?.GameName ?? "";
    public string? Description => L.Pick(Recipe?.Description) ?? Index.RepoDescription;

    public List<GameCandidate> Games { get; set; } = [];
    /// <summary>The game folder used for this mod (user choice when several were found).</summary>
    public GameCandidate? Game { get; set; }
    public InstalledInfo Installed { get; set; } = InstalledInfo.NotInstalled;
    public bool Inactive { get; set; }
    public bool GameVersionUnsupported { get; set; }
    public IndexRelease? Newest { get; set; }
    public ModVersion? NewestVersion => Newest?.Version;
    /// <summary>For Thunderstore mods: installed dependency set differs from the index.</summary>
    public bool DependenciesChanged { get; set; }
    public bool IsNew { get; set; }

    public bool HasRecipe => Recipe is not null;
    public bool GameReady => Game is not null && Game.State == GameInstallState.Ready;

    public bool UpdateAvailable =>
        Installed.Installed && Newest is not null &&
        (Installed.Version is null || (NewestVersion is not null && NewestVersion > Installed.Version) || DependenciesChanged);

    public ModStatus Status
    {
        get
        {
            if (Recipe is null) return Index.RecipeTooNew ? ModStatus.NeedsAppUpdate : ModStatus.ManualInstallation;
            if (Game is null) return ModStatus.GameNotFound;
            if (Game.State == GameInstallState.Updating) return ModStatus.GameUpdating;
            if (Installed.Installed)
            {
                if (Inactive) return ModStatus.Inactive;
                if (Installed.Version is null) return ModStatus.InstalledVersionUnknown;
                return UpdateAvailable ? ModStatus.UpdateAvailable : ModStatus.Installed;
            }
            if (GameVersionUnsupported) return ModStatus.GameVersionUnsupported;
            return ModStatus.NotInstalledGameFound;
        }
    }

    /// <summary>The status in words; never only a colour.</summary>
    public string StatusText
    {
        get
        {
            var s = Status switch
            {
                ModStatus.UpdateAvailable => L.T("StatusUpdateAvailable"),
                ModStatus.Installed => L.T("StatusInstalled"),
                ModStatus.InstalledVersionUnknown => L.T("StatusInstalledVersionUnknown"),
                ModStatus.Inactive => L.T("StatusInactive"),
                ModStatus.NotInstalledGameFound => L.T("StatusNotInstalledGameFound"),
                ModStatus.GameUpdating => L.T("StatusGameUpdating"),
                ModStatus.GameNotFound => L.T("StatusGameNotFound"),
                ModStatus.GameVersionUnsupported => L.T("StatusGameVersionUnsupported"),
                ModStatus.ManualInstallation => L.T("StatusManualInstallation"),
                ModStatus.NeedsAppUpdate => L.T("StatusNeedsAppUpdate"),
                ModStatus.OtherTool => L.T("StatusOtherTool"),
                _ => "",
            };
            return IsNew ? L.T("StatusNewPrefix", s) : s;
        }
    }

    public string InstalledVersionText =>
        !Installed.Installed ? "" : Installed.Version?.Display ?? L.T("VersionUnknown");

    public string NewestVersionText => NewestVersion?.Display ?? "";

    /// <summary>Sort: updates first, then new, then mods with an installed game, then the rest by name.</summary>
    public int SortGroup => UpdateAvailable ? 0 : IsNew ? 1 : Game is not null ? 2 : 3;
}
