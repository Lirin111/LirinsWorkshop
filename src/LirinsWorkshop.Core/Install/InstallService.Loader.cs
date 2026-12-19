using LirinsWorkshop.Core.Catalog;
using LirinsWorkshop.Core.Index;
using LirinsWorkshop.Core.Localization;
using LirinsWorkshop.Core.Mods;
using LirinsWorkshop.Core.Util;

namespace LirinsWorkshop.Core.Install;

internal sealed class LoaderPlanResult
{
    public bool Cancelled { get; set; }
    public string? Error { get; set; }
    /// <summary>The loader was installed or replaced now (show the first-start note).</summary>
    public bool LoaderTouched { get; set; }
    /// <summary>The loader was downloaded separately and planned with tag "loader".</summary>
    public bool Separate { get; set; }
    public string? LoaderName { get; set; }
    public string? LoaderVersion { get; set; }
    public string? Architecture { get; set; }
}

public sealed partial class InstallService
{
    private async Task<LoaderPlanResult> PlanLoaderAsync(ModEntry entry, Recipe recipe, IndexFile index, string gameDir, string pkgDir,
        IEnumerable<string> modTargets, FilePlan plan, string tempDir, IInstallUi ui, CancellationToken ct)
    {
        var res = new LoaderPlanResult();
        var spec = recipe.Loader;
        if (spec is null) return res;
        res.LoaderName = spec.Name;
        res.LoaderVersion = spec.Version;

        var existing = MelonLoaderService.Inspect(gameDir);
        var ownFiles = modTargets.Concat(_receipts.Get(entry.Id)?.Files.Select(f => f.Path) ?? []).ToList();

        if (spec.Included)
        {
            var pkgLoader = Path.Combine(pkgDir, FileUtil.SafeRelative(recipe.Install.TargetFolder ?? ".") ?? "");
            var pkgVersion = MelonLoaderService.Inspect(pkgLoader).Version ?? spec.Version;
            res.LoaderVersion = pkgVersion;
            if (existing.Present && existing.Version is not null && !MelonLoaderService.SameVersion(existing.Version, pkgVersion))
            {
                if (!await ConfirmReplaceLoaderAsync(gameDir, existing.Version, pkgVersion, ownFiles, entry, ui).ConfigureAwait(false))
                    return new LoaderPlanResult { Cancelled = true };
            }
            res.LoaderTouched = !existing.Present || !MelonLoaderService.SameVersion(existing.Version, pkgVersion);
            if (!await CheckRuntimeAsync(gameDir, pkgVersion, ui).ConfigureAwait(false)) return new LoaderPlanResult { Cancelled = true };
            return res;
        }

        var arch = MelonLoaderService.ResolveArchitecture(spec.Architecture, gameDir, recipe.GameExe);
        if (arch is null) return new LoaderPlanResult { Error = L.T("ErrLoaderArch", entry.GameName) };
        res.Architecture = arch;

        if (existing.Present && MelonLoaderService.SameVersion(existing.Version, spec.Version)
            && (existing.Architecture is null || existing.Architecture == arch))
        {
            Log.Info($"MelonLoader {existing.Version} is already in {gameDir}; left as it is");
            return res;
        }
        if (existing.Present)
        {
            if (!await ConfirmReplaceLoaderAsync(gameDir, existing.Version ?? "?", spec.Version, ownFiles, entry, ui).ConfigureAwait(false))
                return new LoaderPlanResult { Cancelled = true };
            // Different version: the old MelonLoader folder is moved to the backup and put back on uninstall.
            plan.Ops.Insert(0, new PlanOp { Kind = PlanOpKind.RemoveTree, Target = "MelonLoader", Tag = "loader" });
        }

        var rel = index.FindLoader("MelonLoader", spec.Version);
        var asset = rel?.Assets.FirstOrDefault(a => string.Equals(a.Name, MelonLoaderService.AssetName(arch), StringComparison.OrdinalIgnoreCase));
        if (asset is null) return new LoaderPlanResult { Error = L.T("ErrLoaderMissing", spec.Version) };

        ui.Step(L.T("StepDownloadingLoader", spec.Version, arch));
        var file = Path.Combine(_paths.Downloads, "MelonLoader", spec.Version, asset.Name);
        var progress = new Progress<DownloadProgress>(p => ui.Progress(p.Total > 0 ? (double)p.Received / p.Total : 0));
        await _downloader.DownloadFileAsync(asset.Url, file, asset.Size, asset.Sha256, progress, ct).ConfigureAwait(false);

        var loaderDir = Path.Combine(tempDir, "loader");
        var files = await Task.Run(() => SafeZip.Extract(file, loaderDir, ct), ct).ConfigureAwait(false);
        int insertAt = plan.Ops.Count(o => o.Kind == PlanOpKind.RemoveTree);
        foreach (var f in files)
        {
            var src = Path.Combine(loaderDir, FileUtil.SafeRelative(f)!);
            plan.Ops.Insert(insertAt++, new PlanOp { Kind = PlanOpKind.Write, Source = src, Target = f, Sha256 = FileUtil.Sha256File(src), Tag = "loader" });
        }
        foreach (var d in new[] { "Mods", "Plugins", "UserData", "UserLibs" })
            plan.Ops.Insert(insertAt++, new PlanOp { Kind = PlanOpKind.CreateDir, Target = d, Tag = "loader" });

        if (!await CheckRuntimeAsync(gameDir, spec.Version, ui).ConfigureAwait(false)) return new LoaderPlanResult { Cancelled = true };
        res.LoaderTouched = true;
        res.Separate = true;
        return res;
    }

    private static async Task<bool> ConfirmReplaceLoaderAsync(string gameDir, string oldVersion, string newVersion, List<string> ownFiles, ModEntry entry, IInstallUi ui)
    {
        var foreign = MelonLoaderService.ForeignModFiles(gameDir, ownFiles);
        if (foreign.Count == 0) return true;
        Log.Info("Other mods use MelonLoader: " + string.Join(", ", foreign));
        return await ui.AskYesNoAsync(L.T("AskReplaceLoader", oldVersion, newVersion, entry.GameName, foreign.Count), defaultYes: false).ConfigureAwait(false);
    }

    private static async Task<bool> CheckRuntimeAsync(string gameDir, string loaderVersion, IInstallUi ui)
    {
        if (!MelonLoaderService.NeedsDotNet6(gameDir, loaderVersion) || MelonLoaderService.IsDotNet6Installed()) return true;
        var choice = await ui.AskButtonsAsync(L.T("AskRuntimeMissing"), [L.T("BtnOpenDownloadPage"), L.T("BtnContinue"), L.T("BtnCancel")], 0, 2).ConfigureAwait(false);
        if (choice == 0) { ui.OpenUrl(MelonLoaderService.DotNet6DownloadPage); return true; }
        return choice == 1;
    }

    private void SaveLoaderReceipt(ModEntry entry, string gameDir, TransactionResult result, LoaderPlanResult loader)
    {
        if (loader.LoaderName is null) return;
        var existing = _receipts.GetLoader(gameDir);
        if (!loader.Separate)
        {
            if (existing is not null && !existing.UsedBy.Contains(entry.Id, StringComparer.OrdinalIgnoreCase))
            {
                existing.UsedBy.Add(entry.Id);
                _receipts.SaveLoader(existing);
            }
            return;
        }
        var lr = new LoaderReceipt
        {
            GameDir = gameDir, Name = loader.LoaderName, Version = loader.LoaderVersion ?? "", Architecture = loader.Architecture ?? "",
            InstalledByApp = true, UsedBy = [entry.Id], InstalledAt = DateTimeOffset.Now,
        };
        foreach (var e in result.Entries.Where(e => e.Tag == "loader"))
        {
            switch (e.Kind)
            {
                case JournalKind.AddedFile:
                    lr.Files.Add(new ReceiptFile { Path = e.Target, Sha256 = e.NewSha256 ?? "", Size = e.Size });
                    break;
                case JournalKind.ReplacedFile:
                    lr.Files.Add(new ReceiptFile { Path = e.Target, Sha256 = e.NewSha256 ?? "", Size = e.Size, Replaced = true, Backup = e.Backup, OriginalSha256 = e.OriginalSha256 });
                    break;
                case JournalKind.CreatedDir:
                    lr.CreatedDirs.Add(e.Target);
                    break;
                case JournalKind.MovedTree:
                    lr.ReplacedTreeBackup = e.Backup;
                    break;
            }
        }
        // A loader installed earlier by the app for another mod keeps its users.
        if (existing is not null) foreach (var u in existing.UsedBy) if (!lr.UsedBy.Contains(u, StringComparer.OrdinalIgnoreCase)) lr.UsedBy.Add(u);
        _receipts.SaveLoader(lr);
    }
}
