using LirinsWorkshop.Core.Catalog;
using LirinsWorkshop.Core.Localization;
using LirinsWorkshop.Core.Mods;
using LirinsWorkshop.Core.Util;

namespace LirinsWorkshop.Core.Install;

public sealed partial class InstallService
{
    /// <summary>True when Uninstall can be offered for this mod.</summary>
    public bool CanUninstall(ModEntry e)
    {
        if (e.Recipe is null || e.Game is null || !e.Installed.Installed) return false;
        if (e.Recipe.Install.Type == InstallTypes.Setup) return true;
        var r = _receipts.Get(e.Id);
        if (r is not null && ModCatalog.SamePath(r.GameDir, e.Game.Path)) return true;
        return e.Recipe.InstalledCheck.ExactFiles.Count > 0;
    }

    public async Task<OperationResult> UninstallAsync(ModEntry entry, IInstallUi ui, CancellationToken ct)
    {
        if (!await OneAtATime.WaitAsync(0, ct).ConfigureAwait(false)) return OperationResult.Fail(L.T("ErrBusy"));
        try
        {
            var recipe = entry.Recipe ?? throw new InvalidOperationException("No recipe");
            var gameDir = entry.Game?.Path;
            if (gameDir is null) return OperationResult.Fail(L.T("ErrGameNotFound", entry.GameName));
            Log.Info($"Uninstall {entry.Id} from {gameDir}");

            ui.Step(L.T("StepCheckGameClosed"));
            if (!await EnsureGameClosedAsync(recipe, entry.GameName, ui).ConfigureAwait(false))
                return OperationResult.Cancel(L.T("ResultUninstallCancelled", entry.Name));

            var receipt = _receipts.Get(entry.Id);
            if (receipt is not null && !ModCatalog.SamePath(receipt.GameDir, gameDir)) receipt = null;

            if (recipe.Install.Type == InstallTypes.Setup)
                return await UninstallSetupAsync(entry, recipe, gameDir, receipt, ui, ct).ConfigureAwait(false);

            var plan = NewPlan(gameDir, entry.Id + "-uninstall");
            var kept = new List<string>();
            var receiptFiles = receipt?.Files ?? [];
            if (receipt is not null && recipe.Install.Thunderstore is { } tsKeep && ForeignThunderstorePlugins(recipe, receipt, gameDir))
            {
                // Other plugins still need the loader and its setting file: leave those in place.
                var baseRel = (recipe.Install.TargetFolder ?? "").Trim('/');
                string U(string rel) => baseRel.Length == 0 ? rel : baseRel + "/" + rel;
                var shared = tsKeep.LoaderPackages.SelectMany(l => l.Files).Select(f => U(f.To))
                    .Concat(tsKeep.WriteFiles.Select(w => U(w.Path))).Concat(tsKeep.AppFiles.Select(a => U(a.To)))
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
                receiptFiles = receiptFiles.Where(f => !shared.Contains(f.Path)).ToList();
                Log.Info("Other plugins remain; the loader files are kept: " + string.Join(", ", shared));
            }
            if (receipt is not null) AddReceiptRemovalOps(receiptFiles, receipt.CreatedDirs, gameDir, plan, kept, "mod");
            else if (recipe.InstalledCheck.ExactFiles.Count > 0)
            {
                foreach (var f in recipe.InstalledCheck.ExactFiles)
                    if (FileUtil.CombineInside(gameDir, f) is { } p && File.Exists(p))
                        plan.Ops.Add(new PlanOp { Kind = PlanOpKind.Delete, Target = f });
            }
            else return OperationResult.Fail(L.T("ErrCannotUninstallManual", entry.Name));

            // Loader: only when this app installed it and nothing else uses it.
            LoaderReceipt? removeLoader = null, keepLoader = null;
            if (receipt?.LoaderName is not null && _receipts.GetLoader(gameDir) is { } lr)
            {
                lr.UsedBy.RemoveAll(u => string.Equals(u, entry.Id, StringComparison.OrdinalIgnoreCase));
                var ownFiles = receipt.Files.Select(f => f.Path).Concat(lr.Files.Select(f => f.Path));
                bool othersUseIt = lr.UsedBy.Count > 0 || MelonLoaderService.ForeignModFiles(gameDir, ownFiles).Count > 0;
                if (lr.InstalledByApp && !othersUseIt)
                {
                    removeLoader = lr;
                    // The whole MelonLoader folder goes, including what it generated at runtime.
                    plan.Ops.Add(new PlanOp { Kind = PlanOpKind.RemoveTree, Target = "MelonLoader", Tag = "loader" });
                    foreach (var gen in new[] { "UserData/MelonPreferences.cfg", "UserData/Loader.cfg" })
                        if (FileUtil.CombineInside(gameDir, gen) is { } p && File.Exists(p))
                            plan.Ops.Add(new PlanOp { Kind = PlanOpKind.Delete, Target = gen, Tag = "loader" });
                    plan.Ops.Add(new PlanOp { Kind = PlanOpKind.RemoveTree, Target = "UserData/MelonStartScreen", Tag = "loader" });
                    AddReceiptRemovalOps(lr.Files.Where(f => !f.Path.StartsWith("MelonLoader/", StringComparison.OrdinalIgnoreCase)).ToList(),
                        lr.CreatedDirs, gameDir, plan, kept, "loader");
                    if (lr.ReplacedTreeBackup is { } tree && Directory.Exists(tree))
                    {
                        plan.AllowedSourceRoots.Add(tree);
                        foreach (var f in Directory.EnumerateFiles(tree, "*", SearchOption.AllDirectories))
                            plan.Ops.Add(new PlanOp { Kind = PlanOpKind.Write, Source = f, Target = "MelonLoader/" + FileUtil.RelativeTo(tree, f), Tag = "loader" });
                    }
                }
                else keepLoader = lr;
            }

            // Thunderstore loaders create folders at runtime; remove them when no other plugins remain.
            if (recipe.Install.Thunderstore is { } ts && receipt is not null)
            {
                var baseRel = (recipe.Install.TargetFolder ?? "").Trim('/');
                if (!ForeignThunderstorePlugins(recipe, receipt, gameDir))
                    foreach (var g in ts.GeneratedFolders)
                    {
                        int k = plan.Ops.FindIndex(o => o.Kind == PlanOpKind.RemoveDirIfEmpty);
                        plan.Ops.Insert(k >= 0 ? k : plan.Ops.Count,
                            new PlanOp { Kind = PlanOpKind.RemoveTree, Target = baseRel.Length == 0 ? g : baseRel + "/" + g });
                    }
            }

            ui.Step(L.T("StepRemoving"));
            ui.SetCancelable(false);
            var result = await RunPlanAsync(plan, !FileUtil.CanWriteTo(gameDir), ct).ConfigureAwait(false);
            ui.SetCancelable(true);
            if (!result.Success)
                return result.ErrorKind == "access" ? OperationResult.Fail(L.T("ErrNoWriteAccess", entry.GameName))
                                                    : OperationResult.Fail(L.T("ErrUninstallFailed", entry.Name, entry.GameName));

            _receipts.Delete(entry.Id);
            if (removeLoader is not null) _receipts.DeleteLoader(gameDir);
            else if (keepLoader is not null) _receipts.SaveLoader(keepLoader);
            FileUtil.TryDeleteDirectory(plan.BackupDir);
            var res = new OperationResult { Success = true, Message = L.T("ResultUninstalled", entry.Name, entry.GameName) };
            if (kept.Count > 0)
            {
                Log.Info("Kept changed files: " + string.Join(", ", kept));
                res.Notes.Add(L.Plural("NoteKeptChangedFiles", kept.Count));
            }
            return res;
        }
        catch (OperationCanceledException) { return OperationResult.Cancel(L.T("ResultUninstallCancelled", entry.Name)); }
        catch (Exception e)
        {
            Log.Error("Uninstall failed", e);
            return OperationResult.Fail(L.T("ErrUninstallFailed", entry.Name, entry.GameName));
        }
        finally { OneAtATime.Release(); }
    }

    /// <summary>True when plugin folders that are not this mod's packages exist (generated -GLOBAL folders do not count).</summary>
    private static bool ForeignThunderstorePlugins(Recipe recipe, Receipt receipt, string gameDir)
    {
        var ts = recipe.Install.Thunderstore!;
        var baseRel = (recipe.Install.TargetFolder ?? "").Trim('/');
        var pluginsRel = (baseRel.Length == 0 ? "" : baseRel + "/") + ts.PluginsFolder.Trim('/');
        var ours = receipt.ThunderstorePackages.Select(p => p[..p.LastIndexOf('-')]).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var pluginsDir = FileUtil.CombineInside(gameDir, pluginsRel);
        return pluginsDir is not null && Directory.Exists(pluginsDir) &&
            Directory.EnumerateDirectories(pluginsDir).Select(Path.GetFileName)
                .Any(n => n is not null && !ours.Contains(n) && !n.EndsWith("-GLOBAL", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Removes files from a receipt: unchanged files are deleted or their original is restored;
    /// files changed since (by the user or a game update) are kept and listed in kept.
    /// </summary>
    private static void AddReceiptRemovalOps(List<ReceiptFile> files, List<string> createdDirs, string gameDir, FilePlan plan, List<string> kept, string tag)
    {
        foreach (var f in Enumerable.Reverse(files))
        {
            var full = FileUtil.CombineInside(gameDir, f.Path);
            if (full is null) continue;
            bool exists = File.Exists(full);
            bool unchanged = exists && string.Equals(FileUtil.Sha256File(full), f.Sha256, StringComparison.OrdinalIgnoreCase);
            if (exists && !unchanged)
            {
                // Changed by the user, or replaced by a game update: never put an old backup over it.
                kept.Add(f.Path);
                continue;
            }
            if (f.Replaced && f.Backup is not null && File.Exists(f.Backup))
            {
                plan.AllowedSourceRoots.Add(Path.GetDirectoryName(f.Backup)!);
                plan.Ops.Add(new PlanOp { Kind = PlanOpKind.Write, Source = f.Backup, Target = f.Path, Sha256 = f.OriginalSha256, Tag = tag });
            }
            else if (exists) plan.Ops.Add(new PlanOp { Kind = PlanOpKind.Delete, Target = f.Path, Tag = tag });
        }
        foreach (var d in Enumerable.Reverse(createdDirs))
            plan.Ops.Add(new PlanOp { Kind = PlanOpKind.RemoveDirIfEmpty, Target = d, Tag = tag });
    }
}
