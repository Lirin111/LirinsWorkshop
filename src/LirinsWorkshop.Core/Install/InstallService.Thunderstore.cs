using LirinsWorkshop.Core.Catalog;
using LirinsWorkshop.Core.Index;
using LirinsWorkshop.Core.Localization;
using LirinsWorkshop.Core.Mods;
using LirinsWorkshop.Core.Util;

namespace LirinsWorkshop.Core.Install;

public sealed partial class InstallService
{
    private async Task<OperationResult> InstallThunderstoreAsync(ModEntry entry, Recipe recipe, IndexRelease release, string gameDir,
        IInstallUi ui, string tempDir, CancellationToken ct)
    {
        var spec = recipe.Install.Thunderstore!;
        var packages = entry.Index.ThunderstorePackages;
        if (packages.Count == 0) return OperationResult.Fail(L.T("ErrNoRelease", entry.Name));
        var baseRel = (recipe.Install.TargetFolder ?? "").Trim('/');
        string Under(string rel) => baseRel.Length == 0 ? rel : baseRel + "/" + rel;
        var baseDir = baseRel.Length == 0 ? gameDir : FileUtil.CombineInside(gameDir, baseRel)!;
        if (!Directory.Exists(baseDir)) return OperationResult.Fail(L.T("ErrGameNotFound", entry.GameName));

        long total = packages.Sum(p => p.Size);
        if (!HasSpace(_paths.Root, total * 3)) return OperationResult.Fail(L.T("ErrDiskFullApp"));
        if (!HasSpace(gameDir, total * 3)) return OperationResult.Fail(L.T("ErrDiskFullGame", Path.GetPathRoot(gameDir) ?? gameDir));
        bool elevated = !FileUtil.CanWriteTo(baseDir);

        var plan = NewPlan(gameDir, entry.Id);
        plan.AllowedSourceRoots.Add(tempDir);
        int i = 0;
        foreach (var pkg in packages)
        {
            i++;
            ui.Step(L.T("StepDownloadingPackage", pkg.FullName, pkg.Version, i, packages.Count));
            var file = Path.Combine(_paths.Downloads, "thunderstore", Sanitize($"{pkg.FullName}-{pkg.Version}.zip"));
            var progress = new Progress<DownloadProgress>(p => ui.Progress(p.Total > 0 ? (double)p.Received / p.Total : 0));
            await _downloader.DownloadFileAsync(pkg.DownloadUrl, file, pkg.Size, pkg.Sha256, progress, ct).ConfigureAwait(false);

            var dir = Path.Combine(tempDir, "ts", Sanitize(pkg.FullName));
            var files = await Task.Run(() => SafeZip.Extract(file, dir, ct), ct).ConfigureAwait(false);
            var loader = spec.LoaderPackages.FirstOrDefault(l => string.Equals(l.FullName, pkg.FullName, StringComparison.OrdinalIgnoreCase));
            if (loader is not null)
            {
                foreach (var map in loader.Files)
                {
                    var hit = files.FirstOrDefault(f => string.Equals(f, map.From, StringComparison.OrdinalIgnoreCase))
                              ?? throw new PackageLayoutException(pkg.FullName + "/" + map.From);
                    var src = Path.Combine(dir, FileUtil.SafeRelative(hit)!);
                    plan.Ops.Add(new PlanOp { Kind = PlanOpKind.Write, Source = src, Target = Under(map.To), Sha256 = FileUtil.Sha256File(src) });
                }
            }
            else
            {
                var pluginRoot = spec.PluginsFolder.Trim('/') + "/" + pkg.FullName;
                foreach (var f in files)
                {
                    var src = Path.Combine(dir, FileUtil.SafeRelative(f)!);
                    plan.Ops.Add(new PlanOp { Kind = PlanOpKind.Write, Source = src, Target = Under(pluginRoot + "/" + f), Sha256 = FileUtil.Sha256File(src) });
                }
            }
        }

        ui.Step(L.T("StepPreparing"));
        // Screen reader DLLs shipped with Lirin's Workshop; never replace ones that are already there.
        foreach (var map in spec.AppFiles)
        {
            var src = Path.Combine(_redistDir, Path.GetFileName(map.From));
            var target = Under(map.To.TrimEnd('/').Length == 0 ? Path.GetFileName(map.From) : map.To);
            if (!File.Exists(src)) { Log.Warn("Redistributable missing: " + src); continue; }
            if (FileUtil.CombineInside(gameDir, target) is { } full && File.Exists(full)) continue;
            plan.Ops.Add(new PlanOp { Kind = PlanOpKind.Write, Source = src, Target = target, Sha256 = FileUtil.Sha256File(src) });
        }
        foreach (var tf in spec.WriteFiles)
        {
            var src = Path.Combine(tempDir, "write", FileUtil.SafeRelative(tf.Path)!);
            Directory.CreateDirectory(Path.GetDirectoryName(src)!);
            File.WriteAllText(src, tf.Content);
            plan.Ops.Add(new PlanOp { Kind = PlanOpKind.Write, Source = src, Target = Under(tf.Path), Sha256 = FileUtil.Sha256File(src) });
        }
        plan.Ops.RemoveAll(o => o.Kind == PlanOpKind.Write && IsKeptFile(recipe, o.Target, gameDir));

        var oldReceipt = _receipts.Get(entry.Id);
        if (oldReceipt is not null && !ModCatalog.SamePath(oldReceipt.GameDir, gameDir)) oldReceipt = null;
        if (oldReceipt is not null) AddObsoleteFileOps(recipe, oldReceipt, plan, gameDir);

        ui.Step(L.T("StepCopying"));
        ui.SetCancelable(false);
        var result = await RunPlanAsync(plan, elevated, ct).ConfigureAwait(false);
        ui.SetCancelable(true);
        if (!result.Success) return TransactionFailure(entry, result);

        ui.Step(L.T("StepVerifying"));
        foreach (var op in plan.Ops.Where(o => o.Kind == PlanOpKind.Write))
        {
            var p = FileUtil.CombineInside(gameDir, op.Target)!;
            if (!File.Exists(p) || (op.Sha256 is not null && FileUtil.Sha256File(p) != op.Sha256))
            {
                await UndoAsync(result, elevated, ct).ConfigureAwait(false);
                return OperationResult.Fail(L.T("ErrVerifyFailed", entry.Name));
            }
        }

        var version = release.Version!;
        var receipt = BuildReceipt(entry, release, version, entry.Game!, recipe, result, oldReceipt, new LoaderPlanResult());
        receipt.ThunderstorePackages = packages.Select(p => p.FullName + "-" + p.Version).ToList();
        _receipts.Save(receipt);
        CleanBackups(plan.BackupDir, receipt, gameDir);

        var notes = new List<string>();
        var note = L.Pick(recipe.Notes);
        if (!string.IsNullOrWhiteSpace(note)) notes.Add(note);
        return new OperationResult
        {
            Success = true,
            Message = L.T(entry.Installed.Installed ? "ResultUpdated" : "ResultInstalled", entry.Name, version.Display),
            Notes = notes,
            Readme = recipe.Readme?.StartsWith("https://", StringComparison.OrdinalIgnoreCase) == true ? recipe.Readme : null,
        };
    }
}
