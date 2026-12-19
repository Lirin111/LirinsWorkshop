using LirinsWorkshop.Core.Catalog;
using LirinsWorkshop.Core.Games;
using LirinsWorkshop.Core.Index;
using LirinsWorkshop.Core.Localization;
using LirinsWorkshop.Core.Mods;
using LirinsWorkshop.Core.Platform;
using LirinsWorkshop.Core.Settings;
using LirinsWorkshop.Core.Util;
using LirinsWorkshop.Core.Versioning;

namespace LirinsWorkshop.Core.Install;

public sealed class OperationResult
{
    public bool Success { get; set; }
    public bool Cancelled { get; set; }
    /// <summary>Plain-words result for the user (already localized).</summary>
    public string Message { get; set; } = "";
    public List<string> Notes { get; set; } = [];
    /// <summary>Path or address of the manual.</summary>
    public string? Readme { get; set; }

    public static OperationResult Fail(string message) => new() { Success = false, Message = message };
    public static OperationResult Cancel(string message) => new() { Success = false, Cancelled = true, Message = message };
}

/// <summary>Installs, updates and uninstalls mods. One operation at a time.</summary>
public sealed partial class InstallService
{
    private readonly AppPaths _paths;
    private readonly ISystemEnvironment _env;
    private readonly Downloader _downloader;
    private readonly ReceiptStore _receipts;
    private readonly ModDetector _detector;
    private readonly IProcessRunner _processes;
    private readonly IPlanRunner _plans;
    private readonly string _redistDir;
    private readonly Func<AppSettings> _settings;

    public InstallService(AppPaths paths, ISystemEnvironment env, Downloader downloader, ReceiptStore receipts,
        IProcessRunner processes, IPlanRunner plans, string redistDir, Func<AppSettings> settings)
    {
        _paths = paths;
        _env = env;
        _downloader = downloader;
        _receipts = receipts;
        _detector = new ModDetector(env);
        _processes = processes;
        _plans = plans;
        _redistDir = redistDir;
        _settings = settings;
    }

    private static readonly SemaphoreSlim OneAtATime = new(1, 1);
    public static bool Busy => OneAtATime.CurrentCount == 0;

    // =====================================================================
    // Install and update
    // =====================================================================

    public async Task<OperationResult> InstallAsync(ModEntry entry, IndexFile index, IInstallUi ui, CancellationToken ct)
    {
        if (!await OneAtATime.WaitAsync(0, ct).ConfigureAwait(false))
            return OperationResult.Fail(L.T("ErrBusy"));
        var tempDir = Path.Combine(_paths.Temp, Guid.NewGuid().ToString("N"));
        try
        {
            return await InstallCoreAsync(entry, index, ui, tempDir, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return OperationResult.Cancel(L.T("ResultCancelled", entry.Name));
        }
        catch (DownloadException e)
        {
            Log.Error("Download failed for " + entry.Id, e);
            return OperationResult.Fail(e.Kind switch
            {
                "hash" or "size" => L.T("ErrDownloadCorrupt", entry.Name),
                "diskfull" => L.T("ErrDiskFull"),
                "notallowed" => L.T("ErrDownloadNotAllowed"),
                _ => L.T("ErrDownloadNetwork", entry.Name),
            });
        }
        catch (UnsafeArchiveException e)
        {
            Log.Error("Unsafe package for " + entry.Id, e);
            return OperationResult.Fail(L.T("ErrUnsafePackage", entry.Name));
        }
        catch (PackageLayoutException e)
        {
            Log.Error("Package layout of " + entry.Id + " does not match the recipe", e);
            return OperationResult.Fail(L.T("ErrPackageLayout", entry.Name));
        }
        catch (IOException e) when (PlanExecutor.IsDiskFull(e))
        {
            Log.Error("Disk full", e);
            return OperationResult.Fail(L.T("ErrDiskFull"));
        }
        catch (Exception e)
        {
            Log.Error("Installing " + entry.Id + " failed", e);
            return OperationResult.Fail(L.T("ErrInstallGeneric", entry.Name));
        }
        finally
        {
            FileUtil.TryDeleteDirectory(tempDir);
            OneAtATime.Release();
        }
    }

    private async Task<OperationResult> InstallCoreAsync(ModEntry entry, IndexFile index, IInstallUi ui, string tempDir, CancellationToken ct)
    {
        var recipe = entry.Recipe ?? throw new InvalidOperationException("No recipe");
        var game = entry.Game;
        if (game is null) return OperationResult.Fail(L.T("ErrGameNotFound", entry.GameName));
        if (game.State == GameInstallState.Updating) return OperationResult.Fail(L.T("ErrGameUpdating", entry.GameName));
        var release = entry.Newest;
        if (release is null) return OperationResult.Fail(L.T("ErrNoRelease", entry.Name));
        var gameDir = game.Path;
        var version = release.Version!;
        Log.Info($"Install {entry.Id} {release.Tag} into {gameDir}");

        // 1. Game closed
        ui.Step(L.T("StepCheckGameClosed"));
        if (!await EnsureGameClosedAsync(recipe, entry.GameName, ui).ConfigureAwait(false))
            return OperationResult.Cancel(L.T("ResultCancelled", entry.Name));

        // Game version check for patch mods
        if (recipe.Install.CompatibleFiles.Count > 0 && !ModDetector.IsGameCompatible(recipe, gameDir, out var badFile))
        {
            Log.Warn($"{entry.Id}: game file {badFile} does not match a supported version");
            return OperationResult.Fail(L.T("ErrGameVersionUnsupported", entry.Name, entry.GameName));
        }

        if (recipe.Install.Type == InstallTypes.Setup)
            return await InstallSetupAsync(entry, recipe, release, gameDir, ui, tempDir, ct).ConfigureAwait(false);
        if (recipe.Install.Type == InstallTypes.Thunderstore)
            return await InstallThunderstoreAsync(entry, recipe, release, gameDir, ui, tempDir, ct).ConfigureAwait(false);

        // 2. Space and write access
        var asset = ReleaseSelector.PickAsset(release, recipe.Asset) ?? throw new InvalidOperationException("No asset");
        if (!HasSpace(_paths.Root, asset.Size * 3)) return OperationResult.Fail(L.T("ErrDiskFullApp"));
        if (!HasSpace(gameDir, asset.Size * 3)) return OperationResult.Fail(L.T("ErrDiskFullGame", Path.GetPathRoot(gameDir) ?? gameDir));
        bool elevated = !FileUtil.CanWriteTo(gameDir);
        if (elevated) Log.Info("Game folder is not writable; the elevated helper will copy the files.");

        // 3-4. Download and check
        var zip = await DownloadAssetAsync(entry, release, asset, ui, ct).ConfigureAwait(false);

        // 5. Unpack
        ui.Step(L.T("StepUnpacking"));
        ct.ThrowIfCancellationRequested();
        var pkgDir = Path.Combine(tempDir, "package");
        var files = await Task.Run(() => SafeZip.Extract(zip, pkgDir, ct), ct).ConfigureAwait(false);
        var readme = KeepReadme(entry, recipe, pkgDir, files);

        // Plan the mod files
        var plan = NewPlan(gameDir, entry.Id);
        plan.AllowedSourceRoots.Add(tempDir);
        var mapped = MapPackageFiles(recipe, pkgDir, files);
        var oldReceipt = _receipts.Get(entry.Id);
        if (oldReceipt is not null && !ModCatalog.SamePath(oldReceipt.GameDir, gameDir)) oldReceipt = null;
        foreach (var (src, target) in mapped)
        {
            if (IsKeptFile(recipe, target, gameDir)) continue;
            plan.Ops.Add(new PlanOp { Kind = PlanOpKind.Write, Source = src, Target = target, Sha256 = FileUtil.Sha256File(src) });
        }
        if (plan.Ops.Count == 0) return OperationResult.Fail(L.T("ErrEmptyPackage", entry.Name));
        foreach (var obsolete in recipe.Install.ObsoleteFiles)
            if (FileUtil.CombineInside(gameDir, obsolete) is { } op && File.Exists(op) && !plan.Ops.Any(o => string.Equals(o.Target, obsolete, StringComparison.OrdinalIgnoreCase)))
            {
                Log.Info("Removing a file of an older version: " + obsolete);
                plan.Ops.Add(new PlanOp { Kind = PlanOpKind.Delete, Target = obsolete });
            }

        // 6-7. Loader
        var notes = new List<string>();
        var loaderPlan = await PlanLoaderAsync(entry, recipe, index, gameDir, pkgDir, mapped.Select(m => m.target), plan, tempDir, ui, ct).ConfigureAwait(false);
        if (loaderPlan.Cancelled) return OperationResult.Cancel(L.T("ResultCancelled", entry.Name));
        if (loaderPlan.Error is not null) return OperationResult.Fail(loaderPlan.Error);
        if (loaderPlan.LoaderTouched) notes.Add(L.T("NoteMelonLoaderFirstStart"));

        // Update: remove files that belonged only to the old version and were not changed by the user
        if (oldReceipt is not null) AddObsoleteFileOps(recipe, oldReceipt, plan, gameDir);

        if (!HasSpace(gameDir, plan.BytesToWrite + 10_000_000)) return OperationResult.Fail(L.T("ErrDiskFullGame", Path.GetPathRoot(gameDir) ?? gameDir));

        // Copy, with backups, as one transaction
        ui.Step(L.T("StepCopying"));
        ui.SetCancelable(false);
        var result = await RunPlanAsync(plan, elevated, ct).ConfigureAwait(false);
        ui.SetCancelable(true);
        if (!result.Success) return TransactionFailure(entry, result);

        // 8. Verify
        ui.Step(L.T("StepVerifying"));
        foreach (var op in plan.Ops.Where(o => o.Kind == PlanOpKind.Write))
        {
            var p = FileUtil.CombineInside(gameDir, op.Target)!;
            if (!File.Exists(p) || (op.Sha256 is not null && FileUtil.Sha256File(p) != op.Sha256))
            {
                Log.Error("Verification failed for " + op.Target + "; undoing");
                await UndoAsync(result, elevated, ct).ConfigureAwait(false);
                return OperationResult.Fail(L.T("ErrVerifyFailed", entry.Name));
            }
        }

        // 9. Receipts
        var receipt = BuildReceipt(entry, release, version, game, recipe, result, oldReceipt, loaderPlan);
        _receipts.Save(receipt);
        SaveLoaderReceipt(entry, gameDir, result, loaderPlan);
        CleanBackups(plan.BackupDir, receipt, gameDir);
        if (_settings().DeleteDownloadsAfterInstall) FileUtil.TryDeleteFile(zip);

        // 10. Done
        var note = L.Pick(recipe.Notes);
        if (!string.IsNullOrWhiteSpace(note)) notes.Add(note);
        Log.Info($"Installed {entry.Id} {version.Display}");
        return new OperationResult
        {
            Success = true,
            Message = L.T(entry.Installed.Installed ? "ResultUpdated" : "ResultInstalled", entry.Name, version.Display),
            Notes = notes,
            Readme = readme,
        };
    }

    private FilePlan NewPlan(string gameDir, string modId) => new()
    {
        GameDir = gameDir,
        BackupDir = Path.Combine(_paths.Backups, Sanitize(modId), DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N")[..6]),
        AllowedSourceRoots = [_paths.Root, _redistDir],
    };

    private static string Sanitize(string s) => string.Concat(s.Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' or '.' ? c : '_'));

    private string JournalPath() => Path.Combine(_paths.Journals, Guid.NewGuid().ToString("N") + ".json");

    private Task<TransactionResult> RunPlanAsync(FilePlan plan, bool elevated, CancellationToken ct) =>
        _plans.RunAsync(plan, JournalPath(), elevated, null, ct);

    private async Task UndoAsync(TransactionResult done, bool elevated, CancellationToken ct)
    {
        var journal = new PlanExecutor.Journal { GameDir = done.GameDir, Entries = done.Entries };
        if (!elevated) { PlanExecutor.Rollback(journal); return; }
        // Undo through a reverse plan run by the helper.
        var plan = new FilePlan { GameDir = done.GameDir, BackupDir = Path.Combine(_paths.Backups, "undo-" + Guid.NewGuid().ToString("N")), AllowedSourceRoots = [_paths.Root] };
        foreach (var e in Enumerable.Reverse(done.Entries))
        {
            switch (e.Kind)
            {
                case JournalKind.AddedFile: plan.Ops.Add(new PlanOp { Kind = PlanOpKind.Delete, Target = e.Target }); break;
                case JournalKind.ReplacedFile:
                case JournalKind.DeletedFile: if (e.Backup is not null) plan.Ops.Add(new PlanOp { Kind = PlanOpKind.Write, Target = e.Target, Source = e.Backup }); break;
                case JournalKind.CreatedDir: plan.Ops.Add(new PlanOp { Kind = PlanOpKind.RemoveDirIfEmpty, Target = e.Target }); break;
            }
        }
        await RunPlanAsync(plan, true, ct).ConfigureAwait(false);
    }

    private static OperationResult TransactionFailure(ModEntry entry, TransactionResult r) => r.ErrorKind switch
    {
        "cancelled" => OperationResult.Cancel(L.T("ResultCancelled", entry.Name)),
        "diskfull" => OperationResult.Fail(L.T("ErrDiskFull")),
        "access" => OperationResult.Fail(L.T("ErrNoWriteAccess", entry.GameName)),
        "verify" => OperationResult.Fail(L.T("ErrVerifyFailed", entry.Name)),
        _ => OperationResult.Fail(L.T("ErrCopyFailed", entry.Name)),
    };

    public static bool HasSpace(string anyPathOnDrive, long bytes)
    {
        try
        {
            var root = Path.GetPathRoot(Path.GetFullPath(anyPathOnDrive));
            if (string.IsNullOrEmpty(root)) return true;
            return new DriveInfo(root).AvailableFreeSpace > bytes;
        }
        catch (Exception e) when (e is ArgumentException or IOException or UnauthorizedAccessException) { return true; }
    }

    private async Task<bool> EnsureGameClosedAsync(Recipe recipe, string gameName, IInstallUi ui)
    {
        if (recipe.ProcessNames.Count == 0) return true;
        while (true)
        {
            var running = _env.GetRunningProcessNames();
            var hit = recipe.ProcessNames.FirstOrDefault(p => running.Any(r => string.Equals(r, Path.GetFileNameWithoutExtension(p), StringComparison.OrdinalIgnoreCase)));
            if (hit is null) return true;
            Log.Info($"Game process {hit} is running");
            if (!await ui.AskRetryAsync(L.T("AskGameRunning", gameName)).ConfigureAwait(false)) return false;
        }
    }

    private async Task<string> DownloadAssetAsync(ModEntry entry, IndexRelease release, IndexAsset asset, IInstallUi ui, CancellationToken ct)
    {
        ui.Step(L.T("StepDownloading", asset.Name, L.FormatSize(asset.Size)));
        var file = Path.Combine(_paths.Downloads, Sanitize(entry.Id), Sanitize(release.Tag), asset.Name);
        var progress = new Progress<DownloadProgress>(p => ui.Progress(p.Total > 0 ? (double)p.Received / p.Total : 0));
        bool hashChecked = await _downloader.DownloadFileAsync(asset.Url, file, asset.Size, asset.Sha256, progress, ct).ConfigureAwait(false);
        ui.Step(L.T("StepCheckingDownload"));
        if (!hashChecked) Log.Warn($"{asset.Name}: no sha256 published, size checked only");
        return file;
    }

    /// <summary>Folders that belong inside the game folder; a package's single top folder with one of these names is never stripped.</summary>
    private static readonly HashSet<string> GameSubfolders = new(StringComparer.OrdinalIgnoreCase)
        { "Mods", "MelonLoader", "Plugins", "UserData", "UserLibs", "BepInEx", "Ship", "ReturnOfModding", "A11y", "System", "Data" };

    /// <summary>Package files mapped to targets relative to the game folder.</summary>
    internal static List<(string src, string target)> MapPackageFiles(Recipe recipe, string pkgDir, List<string> files)
    {
        var result = new List<(string, string)>();
        var spec = recipe.Install;
        bool Skipped(string rel) => spec.Skip.Any(p => Wildcard.IsMatch(p, rel));
        string Target(string rel) => string.IsNullOrEmpty(spec.TargetFolder) ? rel : spec.TargetFolder.TrimEnd('/') + "/" + rel;

        // With stripTopFolder, a single top folder around everything is ignored (works for extract and files).
        string prefix = "";
        if (spec.StripTopFolder && SafeZip.SingleTopFolder(files) is { } top && !GameSubfolders.Contains(top)) prefix = top + "/";
        var rels = files.Where(f => f.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && f.Length > prefix.Length)
                        .Select(f => (full: f, rel: f[prefix.Length..])).ToList();
        string Src(string full) => Path.Combine(pkgDir, FileUtil.SafeRelative(full)!);

        if (spec.Type == InstallTypes.Extract)
        {
            foreach (var (full, rel) in rels)
            {
                if (Skipped(rel) || Skipped(full)) continue;
                result.Add((Src(full), Target(rel)));
            }
        }
        else if (spec.Type == InstallTypes.Files)
        {
            foreach (var map in spec.Files)
            {
                var from = map.From.Replace('\\', '/');
                bool toFolder = map.To.Length == 0 || map.To.EndsWith('/');
                var toBase = map.To.Trim('/');
                if (Wildcard.HasWildcard(from))
                {
                    var matches = rels.Where(f => Wildcard.IsMatch(from, f.rel) && !Skipped(f.rel)).ToList();
                    if (matches.Count == 0) throw new PackageLayoutException(map.From);
                    // Fixed folder part before the first wildcard; with ** the structure below it is kept.
                    var fixedPart = from[..from.IndexOfAny(['*', '?'])];
                    fixedPart = fixedPart.Contains('/') ? fixedPart[..(fixedPart.LastIndexOf('/') + 1)] : "";
                    bool keepTree = from.Contains("**");
                    foreach (var m in matches)
                    {
                        var name = keepTree ? m.rel[fixedPart.Length..] : m.rel[(m.rel.LastIndexOf('/') + 1)..];
                        var t = toFolder ? (toBase.Length == 0 ? name : toBase + "/" + name) : toBase;
                        result.Add((Src(m.full), Target(t)));
                    }
                }
                else
                {
                    var hit = rels.FirstOrDefault(f => string.Equals(f.rel, from, StringComparison.OrdinalIgnoreCase));
                    if (hit.full is null) throw new PackageLayoutException(map.From);
                    var name = hit.rel[(hit.rel.LastIndexOf('/') + 1)..];
                    var t = toFolder ? (toBase.Length == 0 ? name : toBase + "/" + name) : toBase;
                    result.Add((Src(hit.full), Target(t)));
                }
            }
        }
        // Later entries win when two map to the same target.
        return result.GroupBy(r => r.Item2, StringComparer.OrdinalIgnoreCase).Select(g => g.Last()).ToList();
    }

    private static bool IsKeptFile(Recipe recipe, string target, string gameDir) =>
        recipe.KeepOnUpdate.Any(p => Wildcard.IsMatch(p, target)) && FileUtil.CombineInside(gameDir, target) is { } full && File.Exists(full);

    private void AddObsoleteFileOps(Recipe recipe, Receipt old, FilePlan plan, string gameDir)
    {
        var writing = new HashSet<string>(plan.Ops.Where(o => o.Kind == PlanOpKind.Write).Select(o => o.Target), StringComparer.OrdinalIgnoreCase);
        foreach (var f in old.Files)
        {
            if (writing.Contains(f.Path)) continue;
            if (recipe.KeepOnUpdate.Any(p => Wildcard.IsMatch(p, f.Path))) continue;
            var full = FileUtil.CombineInside(gameDir, f.Path);
            if (full is null || !File.Exists(full)) continue;
            if (FileUtil.Sha256File(full) != f.Sha256) continue; // changed by the user: keep
            if (f.Replaced && f.Backup is not null && File.Exists(f.Backup))
                plan.Ops.Add(new PlanOp { Kind = PlanOpKind.Write, Target = f.Path, Source = f.Backup, Sha256 = f.OriginalSha256 });
            else
                plan.Ops.Add(new PlanOp { Kind = PlanOpKind.Delete, Target = f.Path });
        }
    }

    private string? KeepReadme(ModEntry entry, Recipe recipe, string pkgDir, List<string> files)
    {
        if (recipe.Readme is null) return null;
        if (recipe.Readme.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return recipe.Readme;
        var hit = files.FirstOrDefault(f => string.Equals(f, recipe.Readme, StringComparison.OrdinalIgnoreCase)
                                          || string.Equals(Path.GetFileName(f), recipe.Readme, StringComparison.OrdinalIgnoreCase));
        if (hit is null) return null;
        var dest = Path.Combine(_paths.Root, "manuals", Sanitize(entry.Id), Path.GetFileName(hit));
        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
        File.Copy(Path.Combine(pkgDir, FileUtil.SafeRelative(hit)!), dest, true);
        return dest;
    }

    /// <summary>The saved manual of a mod, if one was kept at installation.</summary>
    public string? SavedManual(ModEntry entry)
    {
        var dir = Path.Combine(_paths.Root, "manuals", Sanitize(entry.Id));
        if (!Directory.Exists(dir)) return null;
        return Directory.EnumerateFiles(dir).FirstOrDefault();
    }

    private Receipt BuildReceipt(ModEntry entry, IndexRelease release, ModVersion version, GameCandidate game, Recipe recipe,
        TransactionResult result, Receipt? old, LoaderPlanResult loader)
    {
        var r = new Receipt
        {
            ModId = entry.Id, ModName = entry.Name, Version = version.Display, Tag = release.Tag,
            GameDir = game.Path, Store = game.Store.ToString(), InstallType = recipe.Install.Type, InstalledAt = DateTimeOffset.Now,
            LoaderName = loader.LoaderName ?? old?.LoaderName, LoaderVersion = loader.LoaderVersion ?? old?.LoaderVersion,
        };
        var oldByPath = old?.Files.ToDictionary(f => f.Path, StringComparer.OrdinalIgnoreCase) ?? new();
        var handled = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in result.Entries.Where(e => e.Tag == "mod"))
        {
            switch (e.Kind)
            {
                case JournalKind.AddedFile:
                case JournalKind.ReplacedFile:
                {
                    handled.Add(e.Target);
                    var rf = new ReceiptFile { Path = e.Target, Sha256 = e.NewSha256 ?? "", Size = e.Size };
                    if (oldByPath.TryGetValue(e.Target, out var prev))
                    {
                        // Keep the original game file's backup from the first installation.
                        rf.Replaced = prev.Replaced; rf.Backup = prev.Backup; rf.OriginalSha256 = prev.OriginalSha256;
                        // A file restored from its original backup is not the mod's any more.
                        if (prev.Replaced && e.NewSha256 == prev.OriginalSha256) { r.Files.RemoveAll(x => x.Path == e.Target); continue; }
                    }
                    else if (e.Kind == JournalKind.ReplacedFile)
                    {
                        rf.Replaced = true; rf.Backup = e.Backup; rf.OriginalSha256 = e.OriginalSha256;
                    }
                    r.Files.Add(rf);
                    break;
                }
                case JournalKind.DeletedFile:
                    handled.Add(e.Target);
                    break;
                case JournalKind.CreatedDir:
                    r.CreatedDirs.Add(e.Target);
                    break;
            }
        }
        if (old is not null)
        {
            foreach (var f in old.Files) if (!handled.Contains(f.Path)) r.Files.Add(f);
            r.CreatedDirs = old.CreatedDirs.Concat(r.CreatedDirs).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }
        return r;
    }

    /// <summary>Deletes backup files of this transaction that no receipt needs (old mod files kept only for undo).</summary>
    private void CleanBackups(string backupDir, Receipt receipt, string gameDir)
    {
        try
        {
            if (!Directory.Exists(backupDir)) return;
            var needed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in receipt.Files) if (f.Backup is not null) needed.Add(Path.GetFullPath(f.Backup));
            var lr = _receipts.GetLoader(gameDir);
            if (lr is not null) foreach (var f in lr.Files) if (f.Backup is not null) needed.Add(Path.GetFullPath(f.Backup));
            if (lr?.ReplacedTreeBackup is { } tree && Directory.Exists(tree))
                foreach (var f in Directory.EnumerateFiles(tree, "*", SearchOption.AllDirectories)) needed.Add(Path.GetFullPath(f));
            foreach (var file in Directory.EnumerateFiles(backupDir, "*", SearchOption.AllDirectories).ToList())
                if (!needed.Contains(Path.GetFullPath(file))) FileUtil.TryDeleteFile(file);
            foreach (var d in Directory.EnumerateDirectories(backupDir, "*", SearchOption.AllDirectories).OrderByDescending(d => d.Length))
                if (!Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d);
            if (!Directory.EnumerateFileSystemEntries(backupDir).Any()) Directory.Delete(backupDir);
        }
        catch (IOException e) { Log.Warn("Backup clean-up: " + e.Message); }
    }
}

public sealed class PackageLayoutException(string missing) : Exception("The package does not contain " + missing)
{
    public string Missing { get; } = missing;
}
