using LirinsWorkshop.Core.Util;

namespace LirinsWorkshop.Core.Settings;

/// <summary>Choices the user makes in Settings and dialogs. Saved in settings.json.</summary>
public sealed class AppSettings
{
    /// <summary>Interface language: en, pl, fr, zh-Hant, or null to follow Windows.</summary>
    public string? Language { get; set; }
    public bool CheckAtStart { get; set; } = true;
    public bool SpeakStatus { get; set; } = true;
    public bool IncludeTestVersions { get; set; }
    public bool DeleteDownloadsAfterInstall { get; set; } = true;
    /// <summary>Game folders chosen by the user, by mod id.</summary>
    public Dictionary<string, string> ChosenFolders { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>When a game is found in more than one store: the folder the user chose to install to, by mod id.</summary>
    public Dictionary<string, string> PreferredInstall { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public static AppSettings Load(AppPaths paths)
    {
        try { return Json.ReadFile<AppSettings>(paths.SettingsFile) ?? new AppSettings(); }
        catch (Exception e) when (e is System.Text.Json.JsonException or IOException)
        {
            Log.Warn("Settings file could not be read, defaults are used: " + e.Message);
            return new AppSettings();
        }
    }

    public void Save(AppPaths paths) => Json.WriteFileAtomic(paths.SettingsFile, this);
}

/// <summary>What the app remembers between starts, apart from settings.</summary>
public sealed class AppState
{
    /// <summary>All mod ids seen at the last check. Null before the very first check.</summary>
    public List<string>? KnownModIds { get; set; }
    /// <summary>Mods marked new until the user selects them once.</summary>
    public List<string> NewModIds { get; set; } = [];
    public string? SkippedAppVersion { get; set; }
    public string? LastRunVersion { get; set; }
    public PendingAppUpdate? PendingUpdate { get; set; }
    public DateTimeOffset? LastApiRefresh { get; set; }
    public DateTimeOffset? ApiRateLimitResetUtc { get; set; }

    public static AppState Load(AppPaths paths)
    {
        try { return Json.ReadFile<AppState>(paths.StateFile) ?? new AppState(); }
        catch (Exception e) when (e is System.Text.Json.JsonException or IOException)
        {
            Log.Warn("State file could not be read: " + e.Message);
            return new AppState();
        }
    }

    public void Save(AppPaths paths) => Json.WriteFileAtomic(paths.StateFile, this);
}

public sealed class PendingAppUpdate
{
    public string FromVersion { get; set; } = "";
    public string ToVersion { get; set; } = "";
    public int Failures { get; set; }
    public DateTimeOffset Started { get; set; }
    /// <summary>True from starting the setup until the next start of the app checks the result.</summary>
    public bool InProgress { get; set; }
}
