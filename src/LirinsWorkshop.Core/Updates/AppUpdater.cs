using LirinsWorkshop.Core.Index;
using LirinsWorkshop.Core.Install;
using LirinsWorkshop.Core.Settings;
using LirinsWorkshop.Core.Util;
using LirinsWorkshop.Core.Versioning;

namespace LirinsWorkshop.Core.Updates;

public enum StartupUpdateOutcome { None, Updated, Failed, FailedTwice }

/// <summary>Self-update: finds a newer Lirin's Workshop, downloads and checks its setup, and starts it.</summary>
public sealed class AppUpdater
{
    public const string SetupAssetName = "LirinsWorkshopSetup.exe";
    public const string RestartArgument = "/RESTARTAPP";
    public const string ReleasesPage = "https://github.com/Lirin111/LirinsWorkshop/releases/latest";

    private readonly AppPaths _paths;
    private readonly Downloader _downloader;

    public AppUpdater(AppPaths paths, Downloader downloader)
    {
        _paths = paths;
        _downloader = downloader;
    }

    /// <summary>The newest app release that is newer than this one and not skipped by the user.</summary>
    public static IndexRelease? FindUpdate(IndexFile index, string currentVersion, bool includeTestVersions, string? skipped)
    {
        var cur = ModVersion.ParseOrNull(currentVersion);
        if (cur is null) return null;
        var best = index.App.Releases
            .Where(r => includeTestVersions || !r.Prerelease)
            .Where(r => r.Version is not null && r.Assets.Any(a => a.Name == SetupAssetName))
            .OrderByDescending(r => r.Version)
            .FirstOrDefault();
        if (best is null || best.Version! <= cur) return null;
        if (skipped is not null && ModVersion.ParseOrNull(skipped)?.Equals(best.Version) == true) return null;
        return best;
    }

    /// <summary>
    /// Called at start. Tells whether the previous start launched an update and how it went.
    /// After two failures the user is offered the download page instead.
    /// </summary>
    public static StartupUpdateOutcome CheckPending(AppState state, string currentVersion)
    {
        var p = state.PendingUpdate;
        if (p is null || !p.InProgress) return StartupUpdateOutcome.None;
        p.InProgress = false;
        var cur = ModVersion.ParseOrNull(currentVersion);
        var target = ModVersion.ParseOrNull(p.ToVersion);
        if (cur is not null && target is not null && cur >= target)
        {
            state.PendingUpdate = null;
            return StartupUpdateOutcome.Updated;
        }
        p.Failures++;
        Log.Warn($"Self-update to {p.ToVersion} did not complete (attempt {p.Failures})");
        if (p.Failures >= 2) return StartupUpdateOutcome.FailedTwice;
        return StartupUpdateOutcome.Failed;
    }

    /// <summary>Downloads the setup and checks size and sha256. Returns the file path.</summary>
    public async Task<string> DownloadAsync(IndexRelease release, IProgress<DownloadProgress>? progress, CancellationToken ct)
    {
        var asset = release.Assets.First(a => a.Name == SetupAssetName);
        if (asset.Sha256 is null) throw new DownloadException("The update has no published sha256.", "hash");
        var file = Path.Combine(_paths.Downloads, "app", release.Tag, SetupAssetName);
        await _downloader.DownloadFileAsync(asset.Url, file, asset.Size, asset.Sha256, progress, ct).ConfigureAwait(false);
        return file;
    }

    /// <summary>Arguments for the silent setup that replaces the app and starts it again.</summary>
    public static string SetupArguments(string logFile) =>
        $"/SILENT /SUPPRESSMSGBOXES /NORESTART /NOCANCEL {RestartArgument} \"/LOG={logFile}\"";

    public static void MarkPending(AppState state, string fromVersion, string toVersion)
    {
        int failures = state.PendingUpdate is { } p && p.ToVersion == toVersion ? p.Failures : 0;
        state.PendingUpdate = new PendingAppUpdate { FromVersion = fromVersion, ToVersion = toVersion, Failures = failures, Started = DateTimeOffset.UtcNow, InProgress = true };
    }
}
