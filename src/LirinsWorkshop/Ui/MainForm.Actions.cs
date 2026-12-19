using System.Diagnostics;
using LirinsWorkshop.Core.Catalog;
using LirinsWorkshop.Core.Games;
using LirinsWorkshop.Core.Install;
using LirinsWorkshop.Core.Localization;
using LirinsWorkshop.Core.Mods;
using LirinsWorkshop.Core.Updates;
using LirinsWorkshop.Core.Util;

namespace LirinsWorkshop.Ui;

public sealed partial class MainForm
{
    /// <summary>Enter in the list and the main button: install, update or reinstall.</summary>
    private async Task MainActionAsync()
    {
        var e = Selected;
        if (e is null || _modalDepth > 0) return;
        if (e.Recipe is null)
        {
            SetStatus(e.Index.RecipeTooNew ? L.T("MsgNeedsAppUpdate", e.Name) : L.T("MsgManualOnly", e.Name), speak: true);
            return;
        }
        if (e.Game is null)
        {
            SetStatus(L.T("MsgGameNotInstalled", e.GameName), speak: true);
            return;
        }
        if (e.Game.State == GameInstallState.Updating)
        {
            SetStatus(L.T("ErrGameUpdating", e.GameName), speak: true);
            return;
        }
        if (e.Status == ModStatus.GameVersionUnsupported)
        {
            SetStatus(L.T("ErrGameVersionUnsupported", e.Name, e.GameName), speak: true);
            return;
        }
        await InstallAsync(e);
    }

    private async Task<OperationResult?> InstallAsync(ModEntry e, bool showResult = true)
    {
        if (InstallService.Busy) { SetStatus(L.T("ErrBusy"), speak: true); return null; }
        if (ModCatalog.NeedsStoreChoice(e, _s.Settings))
        {
            var chosen = await ModalAsync(() => ChooseStoreAsync(e));
            if (chosen is null) return null;
            e.Game = chosen;
        }
        var title = L.T(e.Installed.Installed ? "TitleUpdating" : "TitleInstalling", e.Name);
        var result = await RunWithProgressAsync(title, (ui, ct) => _s.Installer.InstallAsync(e, _index, ui, ct));
        await AfterOperationAsync(e, result, showResult, isInstall: true);
        return result;
    }

    private async Task<OperationResult> RunWithProgressAsync(string title, Func<IInstallUi, CancellationToken, Task<OperationResult>> work)
    {
        return await ModalAsync(async () =>
        {
            using var pf = new ProgressForm(title, _s.Announcer) { QuestionOwner = null };
            OperationResult? result = null;
            pf.Shown += async (_, _) =>
            {
                try { result = await work(pf, pf.Token); }
                catch (Exception ex)
                {
                    Log.Error("Operation failed", ex);
                    result = OperationResult.Fail(L.T("ErrInstallGeneric", title));
                }
                finally { pf.Finish(); }
            };
            await ShowModalAsync(pf, this);
            return result ?? OperationResult.Fail(L.T("ErrInstallGeneric", title));
        });
    }

    private async Task AfterOperationAsync(ModEntry e, OperationResult result, bool showResult, bool isInstall)
    {
        SetStatus(result.Message, speak: false, error: !result.Success && !result.Cancelled);
        await RefreshEntryAsync(e.Id);
        if (!showResult) return;
        if (result.Success && isInstall)
        {
            var fresh = _entries.FirstOrDefault(x => x.Id == e.Id) ?? e;
            using var rf = new ResultForm(fresh, result, _s, manualPath: ManualTarget(fresh, result.Readme));
            await ModalAsync(() => ShowModalAsync(rf, this));
        }
        else if (result.Success || result.Cancelled)
        {
            var text = result.Notes.Count > 0 ? result.Message + Environment.NewLine + string.Join(Environment.NewLine, result.Notes) : result.Message;
            await ModalAsync(async () => { await Dialogs.InfoAsync(this, L.T("AppName"), text); return true; });
        }
        else
        {
            await ModalAsync(async () => { await Dialogs.ErrorAsync(this, L.T("TitleProblem"), result.Message); return true; });
        }
        FocusMod(e.Id);
    }

    private void FocusMod(string id)
    {
        if (_items.TryGetValue(id, out var it) && it.ListView is not null)
        {
            it.Selected = true;
            it.Focused = true;
            it.EnsureVisible();
        }
        FocusControl(_list);
    }

    /// <summary>Detects one mod again and updates its row.</summary>
    private async Task RefreshEntryAsync(string id)
    {
        var im = _index.FindMod(id);
        if (im is null) return;
        var settings = _s.Settings;
        var state = _s.State;
        var fresh = await Task.Run(() => _s.Catalog.BuildOne(im, settings, state));
        int i = _entries.FindIndex(x => x.Id == id);
        if (i >= 0) _entries[i] = fresh; else _entries.Add(fresh);
        if (_items.TryGetValue(id, out var it)) { it.Tag = fresh; UpdateItem(it, fresh); }
        RefreshListContents(resort: false);
        SaveSnapshot();
    }

    private async Task<GameCandidate?> ChooseStoreAsync(ModEntry e)
    {
        var ready = e.Games.Where(g => g.State == GameInstallState.Ready).ToList();
        var options = ready.Select(g => $"{StoreName(g.Store)}: {g.Path}").ToList();
        using var f = new ChoiceForm(L.T("TitleChooseCopy"), L.T("AskWhichCopy", e.GameName), options);
        var r = await ShowModalAsync(f, this);
        if (r != DialogResult.OK || f.ChosenIndex < 0) return null;
        var g = ready[f.ChosenIndex];
        _s.Settings.PreferredInstall[e.Id] = g.Path;
        _s.SaveSettings();
        return g;
    }

    private void Play()
    {
        var e = Selected;
        if (e is null) return;
        if (GameLauncher.Play(e)) SetStatus(L.T("MsgStartingGame", e.GameName), speak: false);
        else SetStatus(L.T("ErrCannotStartGame", e.GameName), speak: true, error: true);
    }

    private string ManualTarget(ModEntry e, string? fromInstall = null)
    {
        if (fromInstall is not null) return fromInstall;
        if (_s.Installer.SavedManual(e) is { } saved) return saved;
        if (e.Recipe?.Readme is { } r && r.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return r;
        return e.Index.HtmlUrl.TrimEnd('/') + "#readme";
    }

    private void OpenManual()
    {
        if (Selected is { } e) OpenLink(ManualTarget(e));
    }

    private async Task UninstallAsync()
    {
        var e = Selected;
        if (e is null || _modalDepth > 0) return;
        if (!_s.Installer.CanUninstall(e))
        {
            SetStatus(e.Installed.Installed ? L.T("ErrCannotUninstallManual", e.Name) : L.T("MsgNotInstalled", e.Name), speak: true);
            return;
        }
        if (InstallService.Busy) { SetStatus(L.T("ErrBusy"), speak: true); return; }
        bool yes = await ModalAsync(() => Dialogs.YesNoAsync(this, L.T("TitleUninstall"), L.T("AskUninstall", e.Name, e.GameName), defaultYes: false));
        if (!yes) { FocusMod(e.Id); return; }
        var result = await RunWithProgressAsync(L.T("TitleUninstalling", e.Name), (ui, ct) => _s.Installer.UninstallAsync(e, ui, ct));
        await AfterOperationAsync(e, result, showResult: true, isInstall: false);
    }

    private async Task ChooseFolderAsync()
    {
        var e = Selected;
        if (e?.Recipe is null || _modalDepth > 0) return;
        string? folder = null;
        if (TestMode)
        {
            var hook = Path.Combine(_s.TestDataDir!, "choose-folder.txt");
            folder = File.Exists(hook) ? File.ReadAllText(hook).Trim().Replace("{data}", _s.TestDataDir) : null;
        }
        else
        {
            using var dlg = new FolderBrowserDialog
            {
                Description = L.T("ChooseFolderDescription", e.GameName),
                UseDescriptionForTitle = true,
                ShowNewFolderButton = false,
                InitialDirectory = e.Game?.Path ?? "",
            };
            _modalDepth++;
            try { if (dlg.ShowDialog(this) == DialogResult.OK) folder = dlg.SelectedPath; }
            finally { _modalDepth--; }
        }
        if (string.IsNullOrWhiteSpace(folder)) { FocusMod(e.Id); return; }
        if (!GameLocator.PassesGameCheck(e.Recipe, folder, out var missing))
        {
            await ModalAsync(async () => { await Dialogs.ErrorAsync(this, L.T("TitleChooseFolder"), L.T("ErrFolderNotGame", e.GameName, missing ?? "")); return true; });
            FocusMod(e.Id);
            return;
        }
        _s.Settings.ChosenFolders[e.Id] = folder;
        _s.Settings.PreferredInstall[e.Id] = folder;
        _s.SaveSettings();
        SetStatus(L.T("MsgFolderChosen", e.GameName, folder), speak: true);
        await RefreshEntryAsync(e.Id);
        FocusMod(e.Id);
    }

    private async Task UpdateAllAsync()
    {
        if (_modalDepth > 0 || InstallService.Busy) return;
        var todo = _entries.Where(x => x.UpdateAvailable && x.GameReady).ToList();
        if (todo.Count == 0) { SetStatus(L.T("MsgNoUpdates"), speak: true); return; }
        var ok = new List<string>();
        var failed = new List<string>();
        foreach (var e in todo)
        {
            var r = await InstallAsync(e, showResult: false);
            if (r?.Success == true) ok.Add(e.Name);
            else
            {
                failed.Add(e.Name + ": " + (r?.Message ?? L.T("ResultCancelled", e.Name)));
                if (r?.Cancelled == true)
                {
                    // Cancel stops only the current mod; ask whether to go on with the rest.
                    bool go = await ModalAsync(() => Dialogs.YesNoAsync(this, L.T("TitleUpdateAll"), L.T("AskContinueUpdateAll"), defaultYes: false));
                    if (!go) break;
                }
            }
        }
        var lines = new List<string> { L.Plural("UpdateAllDone", ok.Count) };
        if (ok.Count > 0) lines.Add(string.Join(", ", ok));
        if (failed.Count > 0) { lines.Add(L.Plural("UpdateAllFailed", failed.Count)); lines.AddRange(failed); }
        var summary = string.Join(Environment.NewLine, lines);
        SetStatus(failed.Count > 0 ? lines[0] + " " + L.Plural("UpdateAllFailed", failed.Count) : lines[0], speak: false, error: failed.Count > 0);
        await ModalAsync(async () => { await Dialogs.InfoAsync(this, L.T("TitleUpdateAll"), summary); return true; });
        FocusControl(_list);
    }

    private void ShowContextMenu()
    {
        var e = Selected;
        if (e is null) return;
        var menu = new ContextMenuStrip { Name = "ModMenu" };
        void Add(string text, bool visible, Func<Task> action)
        {
            if (!visible) return;
            var item = new ToolStripMenuItem(text);
            item.Click += async (_, _) => await action();
            menu.Items.Add(item);
        }
        Add(_btnMain.Text, _btnMain.Visible, MainActionAsync);
        Add(_btnDownload.Text, _btnDownload.Visible, () => { _btnDownload.PerformClick(); return Task.CompletedTask; });
        Add(_btnPlay.Text, _btnPlay.Visible, () => { Play(); return Task.CompletedTask; });
        Add(_btnManual.Text, _btnManual.Visible, () => { OpenManual(); return Task.CompletedTask; });
        Add(_btnUninstall.Text, _btnUninstall.Visible, UninstallAsync);
        Add(_btnFolder.Text, _btnFolder.Visible, ChooseFolderAsync);
        Add(_btnStore.Text, _btnStore.Visible, () => { _btnStore.PerformClick(); return Task.CompletedTask; });
        Add(_btnModPage.Text, _btnModPage.Visible, () => { _btnModPage.PerformClick(); return Task.CompletedTask; });
        if (menu.Items.Count == 0) { menu.Dispose(); return; }
        menu.Closed += (_, _) => BeginInvoke(menu.Dispose);
        var it = _list.SelectedItems[0];
        var pt = new Point(it.Bounds.Left + 16, it.Bounds.Bottom);
        menu.Show(_list, pt);
    }

    private async Task ShowSettingsAsync()
    {
        if (_modalDepth > 0) return;
        using var f = new SettingsForm(_s, id => _entries.FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase))?.Name ?? id);
        var oldLang = L.Culture.Name;
        bool oldTest = _s.Settings.IncludeTestVersions;
        var r = await ModalAsync(() => ShowModalAsync(f, this));
        if (r == DialogResult.OK)
        {
            _s.Announcer.Enabled = _s.Settings.SpeakStatus;
            if (L.Culture.Name != oldLang) ApplyTexts();
            SetStatus(L.T("MsgSettingsSaved"), speak: false);
            if (oldTest != _s.Settings.IncludeTestVersions || f.FoldersChanged) await RunChecksAsync(userRequested: true);
        }
        FocusControl(_list);
    }

    private async Task ShowHelpAsync()
    {
        if (_modalDepth > 0) return;
        using var f = new HelpForm();
        await ModalAsync(() => ShowModalAsync(f, this));
    }

    // ------------------------------------------------------------------ self-update

    private void QueueAppUpdateCheck(bool userRequested)
    {
        var rel = AppUpdater.FindUpdate(_index, AppServices.Version, _s.Settings.IncludeTestVersions, userRequested ? null : _s.State.SkippedAppVersion);
        if (rel is null) return;
        if (_dialogQueue.Count > 0) return;
        _dialogQueue.Enqueue(async () =>
        {
            using var f = new UpdateForm(rel.Version!.Display, AppServices.Version, rel.Notes ?? "");
            await ShowModalAsync(f, this);
            switch (f.Choice)
            {
                case UpdateChoice.UpdateNow:
                    await RunSelfUpdateAsync(rel);
                    break;
                case UpdateChoice.Skip:
                    _s.State.SkippedAppVersion = rel.Version.Display;
                    _s.SaveState();
                    SetStatus(L.T("MsgUpdateSkipped", rel.Version.Display), speak: false);
                    break;
                default:
                    SetStatus(L.T("MsgUpdateLater", rel.Version.Display), speak: false);
                    break;
            }
        });
    }

    private async Task RunSelfUpdateAsync(Core.Index.IndexRelease rel)
    {
        if (InstallService.Busy) { SetStatus(L.T("ErrBusy"), speak: true); return; }
        string? setup = null;
        var result = await RunWithProgressAsync(L.T("TitleAppUpdate"), async (ui, ct) =>
        {
            try
            {
                ui.Step(L.T("StepDownloadingApp", rel.Version!.Display));
                setup = await _s.Updater.DownloadAsync(rel, new Progress<DownloadProgress>(p => ui.Progress(p.Total > 0 ? (double)p.Received / p.Total : 0)), ct);
                return new OperationResult { Success = true };
            }
            catch (DownloadException ex)
            {
                Log.Error("Self-update download failed", ex);
                return OperationResult.Fail(ex.Kind is "hash" or "size" ? L.T("ErrAppUpdateCorrupt") : L.T("ErrAppUpdateDownload"));
            }
            catch (OperationCanceledException) { return OperationResult.Cancel(L.T("MsgUpdateLater", rel.Version!.Display)); }
        });
        if (!result.Success || setup is null)
        {
            SetStatus(result.Message, speak: false, error: !result.Cancelled);
            if (!result.Cancelled) await Dialogs.ErrorAsync(this, L.T("TitleAppUpdate"), result.Message);
            return;
        }
        AppUpdater.MarkPending(_s.State, AppServices.Version, rel.Version!.Display);
        _s.SaveState();
        var log = Path.Combine(_s.Paths.Logs, $"self-update-{rel.Version.Display}.log");
        var args = AppUpdater.SetupArguments(log);
        Log.Info($"Starting {setup} {args}");
        if (TestMode)
        {
            GameLauncher.OpenUrl(setup);
            SetStatus(L.T("MsgAppUpdateStarting"), speak: false);
            return;
        }
        try
        {
            _s.SaveSettings();
            Program.ReleaseSingleInstanceMutex();
            Process.Start(new ProcessStartInfo(setup, args) { UseShellExecute = true })?.Dispose();
            Close();
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Log.Error("Could not start the update", ex);
            _s.State.PendingUpdate = null;
            _s.SaveState();
            await Dialogs.ErrorAsync(this, L.T("TitleAppUpdate"), L.T("ErrAppUpdateStart"));
        }
    }
}
