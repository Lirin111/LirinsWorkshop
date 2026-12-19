using LirinsWorkshop.Core.Catalog;
using LirinsWorkshop.Core.Index;
using LirinsWorkshop.Core.Localization;
using LirinsWorkshop.Core.Mods;
using LirinsWorkshop.Core.Util;
using LirinsWorkshop.Core.Versioning;

namespace LirinsWorkshop.Core.Install;

public sealed partial class InstallService
{
    /// <summary>Replaces {gameDir} (no trailing backslash, no quotes added), {logFile} and {lang}.</summary>
    internal static string ExpandArgs(string? template, string gameDir, string logFile, Dictionary<string, string>? languageMap = null)
    {
        var lang = L.Culture.Name.StartsWith("zh") ? "zh-Hant" : L.Culture.TwoLetterISOLanguageName;
        string code = "en";
        if (languageMap is not null && (languageMap.TryGetValue(lang, out var c) || languageMap.TryGetValue("en", out c))) code = c;
        return (template ?? "").Replace("{gameDir}", gameDir.TrimEnd('\\', '/')).Replace("{logFile}", logFile).Replace("{lang}", code);
    }

    private async Task<OperationResult> InstallSetupAsync(ModEntry entry, Recipe recipe, IndexRelease release, string gameDir,
        IInstallUi ui, string tempDir, CancellationToken ct)
    {
        var spec = recipe.Install.Setup!;
        var asset = ReleaseSelector.PickAsset(release, recipe.Asset) ?? throw new InvalidOperationException("No asset");
        if (!HasSpace(_paths.Root, asset.Size * 3)) return OperationResult.Fail(L.T("ErrDiskFullApp"));

        var downloaded = await DownloadAssetAsync(entry, release, asset, ui, ct).ConfigureAwait(false);
        var (setupPath, readme) = await PrepareSetupAsync(entry, recipe, release, downloaded, tempDir, ui, ct).ConfigureAwait(false);
        if (setupPath is null) return OperationResult.Fail(L.T("ErrPackageLayout", entry.Name));

        // A stale backup that the setup would copy over a newer game file is moved into the app's backups first.
        if (entry.Installed.Installed && entry.Inactive && spec.MoveAsideWhenInactive.Count > 0)
        {
            var plan = NewPlan(gameDir, entry.Id);
            foreach (var f in spec.MoveAsideWhenInactive)
                if (FileUtil.CombineInside(gameDir, f) is { } p && File.Exists(p))
                    plan.Ops.Add(new PlanOp { Kind = PlanOpKind.Delete, Target = f });
            if (plan.Ops.Count > 0)
            {
                Log.Info("Moving stale backups aside before running the setup: " + string.Join(", ", plan.Ops.Select(o => o.Target)));
                var r = await RunPlanAsync(plan, !FileUtil.CanWriteTo(gameDir), ct).ConfigureAwait(false);
                if (!r.Success) return TransactionFailure(entry, r);
            }
        }

        bool silent = spec.SilentArgs is not null;
        var logFile = Path.Combine(_paths.Logs, $"setup-{Sanitize(entry.Id)}-{DateTime.Now:yyyyMMdd-HHmmss}.log");
        int? code;
        ui.SetCancelable(false);
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromMinutes(Math.Max(1, spec.TimeoutMinutes)));
            if (silent)
            {
                ui.Step(L.T("StepRunningSetup", entry.Name));
                var args = ExpandArgs(spec.SilentArgs, gameDir, logFile, spec.LanguageMap);
                Log.Info($"Running {setupPath} {args}");
                code = await _processes.RunAsync(setupPath, args, Path.GetDirectoryName(setupPath)!, spec.NeedsAdmin, timeout.Token).ConfigureAwait(false);
            }
            else
            {
                await ui.InformAsync(L.T("InfoSetupWillOpen")).ConfigureAwait(false);
                ui.Step(L.T("StepWaitingForSetup", entry.Name));
                Log.Info($"Running interactive setup {setupPath}");
                code = await _processes.RunAsync(setupPath, "", Path.GetDirectoryName(setupPath)!, spec.NeedsAdmin, CancellationToken.None).ConfigureAwait(false);
                ui.RestoreAfterExternalProgram();
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            Log.Error("Setup did not finish in time");
            return OperationResult.Fail(L.T("ErrSetupTimeout", entry.Name));
        }
        finally { ui.SetCancelable(true); }

        if (code is null) return OperationResult.Fail(L.T("ErrAdminRefused"));
        Log.Info($"Setup exit code {code}");

        ui.Step(L.T("StepVerifying"));
        var info = _detector.Detect(recipe, gameDir, null);
        bool versionOk = info.Version is null || info.Version.Equals(release.Version);
        bool active = !info.Installed || ModDetector.IsActive(recipe, gameDir);
        if (silent && !spec.SuccessExitCodes.Contains(code.Value))
        {
            Log.Error($"Setup reported failure (exit code {code})");
            return OperationResult.Fail(L.T("ErrSetupFailed", entry.Name, code.Value));
        }
        if (!info.Installed || !active)
        {
            return silent ? OperationResult.Fail(L.T("ErrSetupNoResult", entry.Name))
                          : OperationResult.Fail(L.T("ErrSetupNotCompleted", entry.Name));
        }
        if (!versionOk) Log.Warn($"Setup finished but the detected version is {info.Version}, expected {release.Version}");

        var version = release.Version!;
        _receipts.Save(new Receipt
        {
            ModId = entry.Id, ModName = entry.Name, Version = (info.Version ?? version).Display, Tag = release.Tag,
            GameDir = gameDir, Store = entry.Game!.Store.ToString(), InstallType = InstallTypes.Setup, InstalledAt = DateTimeOffset.Now,
            Setup = new SetupReceipt { SetupPath = setupPath, Silent = silent },
        });
        if (_settings().DeleteDownloadsAfterInstall) FileUtil.TryDeleteFile(downloaded);

        var notes = new List<string>();
        var note = L.Pick(recipe.Notes);
        if (!string.IsNullOrWhiteSpace(note)) notes.Add(note);
        return new OperationResult
        {
            Success = true,
            Message = L.T(entry.Installed.Installed ? "ResultUpdated" : "ResultInstalled", entry.Name, (info.Version ?? version).Display),
            Notes = notes,
            Readme = readme,
        };
    }

    /// <summary>Unpacks the release when needed and keeps the setup program in the app's setups folder (needed for uninstalling).</summary>
    private async Task<(string? setup, string? readme)> PrepareSetupAsync(ModEntry entry, Recipe recipe, IndexRelease release, string downloaded,
        string tempDir, IInstallUi ui, CancellationToken ct)
    {
        var spec = recipe.Install.Setup!;
        var keepDir = Path.Combine(_paths.Setups, Sanitize(entry.Id), Sanitize(release.Tag));
        FileUtil.TryDeleteDirectory(keepDir);
        Directory.CreateDirectory(keepDir);
        string? readme = null;
        string? setupSource;
        if (downloaded.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            ui.Step(L.T("StepUnpacking"));
            var pkg = Path.Combine(tempDir, "package");
            var files = await Task.Run(() => SafeZip.Extract(downloaded, pkg, ct), ct).ConfigureAwait(false);
            var want = spec.Path;
            var hit = string.IsNullOrEmpty(want)
                ? files.FirstOrDefault(f => f.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                : files.FirstOrDefault(f => string.Equals(f, want, StringComparison.OrdinalIgnoreCase));
            if (hit is null) return (null, null);
            setupSource = Path.Combine(pkg, FileUtil.SafeRelative(hit)!);
            readme = KeepReadme(entry, recipe, pkg, files);
        }
        else
        {
            setupSource = downloaded;
            if (recipe.Readme?.StartsWith("https://", StringComparison.OrdinalIgnoreCase) == true) readme = recipe.Readme;
        }
        var kept = Path.Combine(keepDir, Path.GetFileName(setupSource));
        File.Copy(setupSource, kept, true);
        // Older kept versions are not needed any more.
        foreach (var d in Directory.EnumerateDirectories(Path.GetDirectoryName(keepDir)!))
            if (!string.Equals(Path.GetFullPath(d), Path.GetFullPath(keepDir), StringComparison.OrdinalIgnoreCase)) FileUtil.TryDeleteDirectory(d);
        return (kept, readme);
    }

    private async Task<OperationResult> UninstallSetupAsync(ModEntry entry, Recipe recipe, string gameDir, Receipt? receipt, IInstallUi ui, CancellationToken ct)
    {
        var spec = recipe.Install.Setup!;
        var u = spec.Uninstall;
        var instructions = L.Pick(u.Instructions);

        if (u.OnlyIfHashes.Count > 0 && !ModDetector.HashesMatch(u.OnlyIfHashes, gameDir))
        {
            Log.Info("Uninstall preconditions do not match (the game was probably updated); showing instructions");
            var msg = instructions ?? L.T("InfoVerifyGameFiles", entry.GameName);
            await ui.InformAsync(msg).ConfigureAwait(false);
            return new OperationResult { Success = false, Message = msg };
        }

        string? file = null;
        string args = ExpandArgs(u.Args, gameDir, Path.Combine(_paths.Logs, $"uninstall-{Sanitize(entry.Id)}.log"), spec.LanguageMap);
        switch (u.Method)
        {
            case UninstallMethods.Manual:
            {
                var msg = instructions ?? L.T("InfoVerifyGameFiles", entry.GameName);
                await ui.InformAsync(msg).ConfigureAwait(false);
                return new OperationResult { Success = false, Message = msg };
            }
            case UninstallMethods.SetupArgs:
                file = receipt?.Setup?.SetupPath is { } sp && File.Exists(sp) ? sp : await FetchSetupForUninstallAsync(entry, recipe, ui, ct).ConfigureAwait(false);
                break;
            case UninstallMethods.Registry:
            {
                // With own arguments, start from the plain UninstallString; otherwise prefer the quiet one.
                var key = u.RegistryKey ?? recipe.InstalledCheck.RegistryKey ?? "";
                var cmd = string.IsNullOrWhiteSpace(args)
                    ? _detector.UninstallValue(key, "QuietUninstallString") ?? _detector.UninstallValue(key, "UninstallString")
                    : _detector.UninstallValue(key, "UninstallString");
                if (cmd is not null)
                {
                    var (f, a) = SplitCommandLine(cmd);
                    file = f;
                    args = (a + " " + args).Trim();
                }
                break;
            }
            case UninstallMethods.Command:
                // Path relative to the game folder, for example WitcherAccess_uninstall/unins000.exe
                file = u.Path is null ? null : FileUtil.CombineInside(gameDir, u.Path);
                break;
        }
        if (file is null || !File.Exists(file))
        {
            Log.Error("Uninstaller not found for " + entry.Id);
            return OperationResult.Fail(L.T("ErrUninstallerMissing", entry.Name));
        }

        bool interactive = spec.SilentArgs is null || string.IsNullOrWhiteSpace(args);
        int? code;
        ui.SetCancelable(false);
        try
        {
            if (interactive)
            {
                var hint = L.Pick(u.Hint);
                await ui.InformAsync(hint is null ? L.T("InfoUninstallerWillOpen") : L.T("InfoUninstallerWillOpen") + " " + hint).ConfigureAwait(false);
                ui.Step(L.T("StepWaitingForSetup", entry.Name));
                code = await _processes.RunAsync(file, args, Path.GetDirectoryName(file)!, spec.NeedsAdmin, CancellationToken.None).ConfigureAwait(false);
                ui.RestoreAfterExternalProgram();
            }
            else
            {
                ui.Step(L.T("StepRunningUninstaller", entry.Name));
                Log.Info($"Running {file} {args}");
                code = await _processes.RunAsync(file, args, Path.GetDirectoryName(file)!, spec.NeedsAdmin, ct).ConfigureAwait(false);
            }
        }
        finally { ui.SetCancelable(true); }
        if (code is null) return OperationResult.Fail(L.T("ErrAdminRefused"));
        Log.Info($"Uninstaller exit code {code}");

        var info = _detector.Detect(recipe, gameDir, null);
        if (info.Installed)
        {
            if (!interactive && !u.SuccessExitCodes.Contains(code.Value)) return OperationResult.Fail(L.T("ErrUninstallFailed", entry.Name, entry.GameName));
            return OperationResult.Fail(interactive ? L.T("ErrUninstallNotCompleted", entry.Name) : L.T("ErrUninstallFailed", entry.Name, entry.GameName));
        }
        _receipts.Delete(entry.Id);
        FileUtil.TryDeleteDirectory(Path.Combine(_paths.Setups, Sanitize(entry.Id)));
        return new OperationResult { Success = true, Message = L.T("ResultUninstalled", entry.Name, entry.GameName) };
    }

    /// <summary>Downloads the setup again (the installed version if possible) when no kept copy exists, for example after a manual installation.</summary>
    private async Task<string?> FetchSetupForUninstallAsync(ModEntry entry, Recipe recipe, IInstallUi ui, CancellationToken ct)
    {
        var release = entry.Index.Releases.FirstOrDefault(r => r.Version is not null && entry.Installed.Version is not null && r.Version.Equals(entry.Installed.Version))
                      ?? entry.Newest;
        if (release is null) return null;
        var asset = ReleaseSelector.PickAsset(release, recipe.Asset);
        if (asset is null) return null;
        var tempDir = Path.Combine(_paths.Temp, Guid.NewGuid().ToString("N"));
        try
        {
            var downloaded = await DownloadAssetAsync(entry, release, asset, ui, ct).ConfigureAwait(false);
            var (setup, _) = await PrepareSetupAsync(entry, recipe, release, downloaded, tempDir, ui, ct).ConfigureAwait(false);
            return setup;
        }
        finally { FileUtil.TryDeleteDirectory(tempDir); }
    }

    /// <summary>Splits an UninstallString into program and arguments; handles quoted and unquoted paths with spaces.</summary>
    internal static (string file, string args) SplitCommandLine(string cmd)
    {
        cmd = cmd.Trim();
        if (cmd.StartsWith('"'))
        {
            int end = cmd.IndexOf('"', 1);
            if (end > 0) return (cmd[1..end], cmd[(end + 1)..].Trim());
        }
        // Unquoted: find the shortest prefix ending in .exe that exists, else split at the first space.
        int idx = 0;
        while ((idx = cmd.IndexOf(".exe", idx, StringComparison.OrdinalIgnoreCase)) >= 0)
        {
            var candidate = cmd[..(idx + 4)];
            if (File.Exists(candidate) || !candidate.Contains('\\')) return (candidate, cmd[(idx + 4)..].Trim());
            idx += 4;
        }
        var sp = cmd.IndexOf(' ');
        return sp < 0 ? (cmd, "") : (cmd[..sp], cmd[(sp + 1)..].Trim());
    }
}
