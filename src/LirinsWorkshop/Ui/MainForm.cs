using System.Text;
using LirinsWorkshop.Core.Catalog;
using LirinsWorkshop.Core.Games;
using LirinsWorkshop.Core.Index;
using LirinsWorkshop.Core.Install;
using LirinsWorkshop.Core.Localization;
using LirinsWorkshop.Core.Mods;
using LirinsWorkshop.Core.Updates;
using LirinsWorkshop.Core.Util;

namespace LirinsWorkshop.Ui;

public enum ModFilter { All, InstalledGames, InstalledMods, Updates, New, GamesNotInstalled }

/// <summary>The one window: filter, search, mod list, details, actions and status line.</summary>
public sealed partial class MainForm : BaseForm
{
    private readonly AppServices _s;
    private IndexFile _index;
    private IndexOrigin _origin;
    private List<ModEntry> _entries = [];
    private readonly Dictionary<string, ListViewItem> _items = new(StringComparer.OrdinalIgnoreCase);
    private ListViewItem? _emptyItem;
    private string? _lastSelectedNewId;
    private bool _checking;
    private int _modalDepth;
    private readonly Queue<Func<Task>> _dialogQueue = new();
    private readonly System.Windows.Forms.Timer _searchTimer = new() { Interval = 800 };
    private readonly System.Windows.Forms.Timer _dialogTimer = new() { Interval = 1000 };

    // Controls, in tab order.
    private readonly Label _lblShow = MakeLabel("ShowLabel");
    private readonly ComboBox _cboShow = new() { Name = "ShowCombo", DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
    private readonly Label _lblSearch = MakeLabel("SearchLabel");
    private readonly TextBox _txtSearch = new() { Name = "SearchBox", Width = 260 };
    private readonly Label _lblMods = MakeLabel("ModsLabel");
    private readonly ListView _list = new NativeListView()
    {
        Name = "ModList", View = View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false,
        CheckBoxes = false, ShowGroups = false, OwnerDraw = false, Dock = DockStyle.Fill, LabelEdit = false,
        HeaderStyle = ColumnHeaderStyle.Nonclickable,
    };
    private readonly Label _lblDetails = MakeLabel("DetailsLabel");
    private readonly TextBox _txtDetails = new()
    {
        Name = "DetailsBox", ReadOnly = true, Multiline = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, WordWrap = true,
    };
    private readonly Button _btnMain = MakeButton("MainButton");
    private readonly Button _btnDownload = MakeButton("DownloadButton");
    private readonly Button _btnPlay = MakeButton("PlayButton");
    private readonly Button _btnManual = MakeButton("ManualButton");
    private readonly Button _btnUninstall = MakeButton("UninstallButton");
    private readonly Button _btnFolder = MakeButton("ChooseFolderButton");
    private readonly Button _btnStore = MakeButton("StorePageButton");
    private readonly Button _btnModPage = MakeButton("ModPageButton");
    private readonly Button _btnUpdateAll = MakeButton("UpdateAllButton");
    private readonly Button _btnCheck = MakeButton("CheckButton");
    private readonly Button _btnSettings = MakeButton("SettingsButton");
    private readonly Button _btnHelp = MakeButton("HelpButton");
    private readonly Label _lblStatus = MakeLabel("StatusLabel");
    private readonly TextBox _txtStatus = new() { Name = "StatusBox", ReadOnly = true, Dock = DockStyle.Fill };

    public MainForm(AppServices services, IndexFile index, IndexOrigin origin)
    {
        _s = services;
        _index = index;
        _origin = origin;
        Name = "MainForm";
        MinimumSize = new Size(640, 480);
        Size = new Size(980, 720);
        if (!TestMode) StartPosition = FormStartPosition.CenterScreen;
        BuildLayout();
        ApplyTexts();
        _s.Announcer.SetNotificationSource(_txtStatus);
        WireEvents();
        // The list is the control that gets focus whenever the window is activated, from the very start.
        ActiveControl = _list;
    }

    // ------------------------------------------------------------------ layout

    private void BuildLayout()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 7, Padding = new Padding(8) };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 60));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 40));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var top = new FlowLayoutPanel { AutoSize = true, WrapContents = true, Dock = DockStyle.Fill };
        top.Controls.AddRange([_lblShow, _cboShow, _lblSearch, _txtSearch]);
        root.Controls.Add(top);
        root.Controls.Add(_lblMods);
        root.Controls.Add(_list);
        root.Controls.Add(_lblDetails);
        root.Controls.Add(_txtDetails);
        var buttons = new FlowLayoutPanel { AutoSize = true, WrapContents = true, Dock = DockStyle.Fill };
        buttons.Controls.AddRange([_btnMain, _btnDownload, _btnPlay, _btnManual, _btnUninstall, _btnFolder, _btnStore, _btnModPage,
                                   _btnUpdateAll, _btnCheck, _btnSettings, _btnHelp]);
        root.Controls.Add(buttons);
        var status = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Dock = DockStyle.Fill };
        status.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        status.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        status.Controls.Add(_lblStatus, 0, 0);
        status.Controls.Add(_txtStatus, 1, 0);
        root.Controls.Add(status);
        Controls.Add(root);

        // Tab order exactly as the specification lists it. Labels come right before their fields.
        int t = 0;
        foreach (Control c in new Control[] { top, _lblMods, _list, _lblDetails, _txtDetails, buttons, status }) c.TabIndex = t++;
        _lblShow.TabIndex = 0; _cboShow.TabIndex = 1; _lblSearch.TabIndex = 2; _txtSearch.TabIndex = 3;
        int b = 0;
        foreach (var btn in new[] { _btnMain, _btnDownload, _btnPlay, _btnManual, _btnUninstall, _btnFolder, _btnStore, _btnModPage, _btnUpdateAll, _btnCheck, _btnSettings, _btnHelp })
            btn.TabIndex = b++;
        _lblStatus.TabIndex = 0; _txtStatus.TabIndex = 1;
        _lblStatus.Margin = new Padding(3, 6, 3, 3);

        _list.Columns.Add(new ColumnHeader { Name = "ColMod", Width = 300 });
        _list.Columns.Add(new ColumnHeader { Name = "ColStatus", Width = 230 });
        _list.Columns.Add(new ColumnHeader { Name = "ColInstalled", Width = 120 });
        _list.Columns.Add(new ColumnHeader { Name = "ColNewest", Width = 120 });
        _list.Columns.Add(new ColumnHeader { Name = "ColGame", Width = 300 });
        _list.ListViewItemSorter = new EntrySorter();
    }

    /// <summary>Sets every visible text from the current language (also used after changing the language).</summary>
    public void ApplyTexts()
    {
        Text = L.T("AppTitle", AppServices.Version);
        _lblShow.Text = L.T("LblShow");
        _lblSearch.Text = L.T("LblSearch");
        _lblMods.Text = L.T("LblMods");
        _lblDetails.Text = L.T("LblDetails");
        _lblStatus.Text = L.T("LblStatus");
        // Names for the fields come from their labels; set them explicitly so every screen reader finds them.
        _cboShow.AccessibleName = Clean(_lblShow.Text);
        _txtSearch.AccessibleName = Clean(_lblSearch.Text);
        _list.AccessibleName = Clean(_lblMods.Text);
        _txtDetails.AccessibleName = Clean(_lblDetails.Text);
        _txtStatus.AccessibleName = Clean(_lblStatus.Text);
        int sel = _cboShow.SelectedIndex;
        _cboShow.Items.Clear();
        _cboShow.Items.AddRange([L.T("FilterAll"), L.T("FilterInstalledGames"), L.T("FilterInstalledMods"), L.T("FilterUpdates"), L.T("FilterNew"), L.T("FilterGamesNotInstalled")]);
        _cboShow.SelectedIndex = sel < 0 ? 0 : sel;
        _list.Columns[0].Text = L.T("ColMod");
        _list.Columns[1].Text = L.T("ColStatus");
        _list.Columns[2].Text = L.T("ColInstalledVersion");
        _list.Columns[3].Text = L.T("ColNewestVersion");
        _list.Columns[4].Text = L.T("ColGame");
        _btnDownload.Text = L.T("BtnDownload");
        _btnPlay.Text = L.T("BtnPlay");
        _btnManual.Text = L.T("BtnOpenManual");
        _btnUninstall.Text = L.T("BtnUninstall");
        _btnFolder.Text = L.T("BtnChooseFolder");
        _btnStore.Text = L.T("BtnStorePage");
        _btnModPage.Text = L.T("BtnModPage");
        _btnCheck.Text = L.T("BtnCheckUpdates");
        _btnSettings.Text = L.T("BtnSettings");
        _btnHelp.Text = L.T("BtnHelp");
        if (_emptyItem is not null) _emptyItem.Text = L.T("ListEmpty");
        foreach (var e in _entries) if (_items.TryGetValue(e.Id, out var it)) UpdateItem(it, e);
        UpdateButtons();
    }

    /// <summary>Label text without the Alt letter marks and the colon: "&Show:" and "顯示(&S)：" become "Show" and "顯示".</summary>
    internal static string Clean(string label) =>
        System.Text.RegularExpressions.Regex.Replace(label, @"\(&.\)", "").Replace("&", "").Trim().TrimEnd(':', '：').Trim();

    // ------------------------------------------------------------------ events

    private void WireEvents()
    {
        Load += (_, _) => PopulateBeforeShowing();
        Shown += async (_, _) => await OnFirstShownAsync();
        _cboShow.SelectedIndexChanged += (_, _) => { if (_entries.Count > 0) RefreshListContents(resort: true); };
        _txtSearch.TextChanged += (_, _) =>
        {
            RefreshListContents(resort: true);
            _searchTimer.Stop();
            _searchTimer.Start();
        };
        _searchTimer.Tick += (_, _) =>
        {
            _searchTimer.Stop();
            int n = _list.Items.Cast<ListViewItem>().Count(i => i.Tag is ModEntry);
            var msg = L.Plural("SearchResults", n);
            SetStatus(msg, speak: true);
        };
        _list.SelectedIndexChanged += (_, _) => OnSelectionChanged();
        _list.KeyDown += ListKeyDown;
        _list.MouseUp += (_, e) => { if (e.Button == MouseButtons.Right) ShowContextMenu(); };
        _list.ItemActivate += async (_, _) => await MainActionAsync();
        KeyDown += FormKeyDown;

        _btnMain.Click += async (_, _) => await MainActionAsync();
        _btnDownload.Click += (_, _) => { if (Selected is { } e) OpenLink(ReleasesPage(e)); };
        _btnPlay.Click += (_, _) => Play();
        _btnManual.Click += (_, _) => OpenManual();
        _btnUninstall.Click += async (_, _) => await UninstallAsync();
        _btnFolder.Click += async (_, _) => await ChooseFolderAsync();
        _btnStore.Click += (_, _) => { if (Selected?.Recipe is { } r && GameLauncher.StorePageUrl(r) is { } u) OpenLink(u); };
        _btnModPage.Click += (_, _) => { if (Selected is { } e) OpenLink(e.Index.HtmlUrl); };
        _btnUpdateAll.Click += async (_, _) => await UpdateAllAsync();
        _btnCheck.Click += async (_, _) => await RunChecksAsync(userRequested: true);
        _btnSettings.Click += async (_, _) => await ShowSettingsAsync();
        _btnHelp.Click += async (_, _) => await ShowHelpAsync();

        _dialogTimer.Tick += async (_, _) => await TryRunQueuedDialogsAsync();
        _dialogTimer.Start();
        FormClosed += (_, _) => { _dialogTimer.Stop(); SaveSnapshot(); };
    }

    private async void FormKeyDown(object? sender, KeyEventArgs e)
    {
        if (_modalDepth > 0) return;
        switch (e.KeyData)
        {
            case Keys.F5:
                e.Handled = e.SuppressKeyPress = true;
                await RunChecksAsync(userRequested: true);
                break;
            case Keys.Control | Keys.F:
                e.Handled = e.SuppressKeyPress = true;
                FocusControl(_txtSearch);
                _txtSearch.SelectAll();
                break;
            case Keys.Control | Keys.U:
                e.Handled = e.SuppressKeyPress = true;
                await UpdateAllAsync();
                break;
            case Keys.Control | Keys.L:
                e.Handled = e.SuppressKeyPress = true;
                FocusControl(_list);
                break;
            case Keys.Control | Keys.Oemcomma:
                e.Handled = e.SuppressKeyPress = true;
                await ShowSettingsAsync();
                break;
            case Keys.F1:
                e.Handled = e.SuppressKeyPress = true;
                await ShowHelpAsync();
                break;
            case Keys.Escape:
                if (_txtSearch.Text.Length > 0)
                {
                    e.Handled = e.SuppressKeyPress = true;
                    _txtSearch.Clear();
                }
                break;
        }
    }

    private async void ListKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter && e.Modifiers == Keys.None)
        {
            e.Handled = e.SuppressKeyPress = true;
            await MainActionAsync();
        }
        else if (e.KeyCode == Keys.Delete && e.Modifiers == Keys.None)
        {
            e.Handled = e.SuppressKeyPress = true;
            await UninstallAsync();
        }
        else if (e.KeyCode == Keys.Apps || (e.KeyCode == Keys.F10 && e.Modifiers == Keys.Shift))
        {
            e.Handled = e.SuppressKeyPress = true;
            ShowContextMenu();
        }
    }

    // ------------------------------------------------------------------ start and checks

    /// <summary>
    /// Fills the list before the window appears, so that focus arrives on an already selected row and screen readers
    /// read it once. On the very first start (nothing saved yet) games are detected first, for at most 3 seconds.
    /// </summary>
    private void PopulateBeforeShowing()
    {
        var restored = LoadSnapshot();
        _entries = ModCatalog.VisibleMods(_index).Select(m => new ModEntry { Index = m, Recipe = m.GetRecipe(), Newest = ReleaseSelector.Newest(m, _s.Settings.IncludeTestVersions) }).ToList();
        foreach (var e in _entries) e.IsNew = _s.State.NewModIds.Contains(e.Id, StringComparer.OrdinalIgnoreCase);
        if (restored is null)
        {
            var settings = _s.Settings;
            var state = _s.State;
            var detect = Task.Run(() => _s.Catalog.Build(_index, settings, state));
            if (detect.Wait(3000) && detect.IsCompletedSuccessfully) _entries = detect.Result;
            else
            {
                restored = new Dictionary<string, SnapshotRow>(StringComparer.OrdinalIgnoreCase);
                foreach (var m in _entries) restored[m.Id] = new SnapshotRow { Status = L.T("StatusCheckingItem"), Installed = "" };
            }
        }
        RefreshListContents(resort: true, snapshot: restored);
        if (_list.Items.Count > 0) { _list.Items[0].Selected = true; _list.Items[0].Focused = true; }
    }

    private async Task OnFirstShownAsync()
    {
        // The list is already the active control with its first row selected; focusing it again would make
        // screen readers read the row twice.
        if (!_list.Focused) FocusControl(_list);
        HandlePendingSelfUpdate();
        await RunChecksAsync(userRequested: false);
    }

    /// <summary>F5, Check for updates, and the start: detection, index check, one summary message.</summary>
    private async Task RunChecksAsync(bool userRequested)
    {
        if (_checking) return;
        _checking = true;
        _btnCheck.Enabled = true;
        try
        {
            SetStatus(L.T("StatusChecking"), speak: false);
            var settings = _s.Settings;
            var state = _s.State;
            var entries = await Task.Run(() => _s.Catalog.Build(_index, settings, state));
            ApplyEntries(entries, resort: userRequested);

            List<string> fresh = [];
            if (userRequested || settings.CheckAtStart)
            {
                IndexLoadResult? res = null;
                try { res = await Task.Run(() => _s.IndexClient.RefreshAsync(state, CancellationToken.None)); }
                catch (Exception e) { Log.Error("Index refresh failed", e); }
                if (res is not null)
                {
                    _origin = res.Origin;
                    if (res.Changed || !ReferenceEquals(res.Index, _index))
                    {
                        _index = res.Index;
                        entries = await Task.Run(() => _s.Catalog.Build(_index, settings, state));
                        ApplyEntries(entries, resort: userRequested);
                    }
                }
                fresh = StartupSummary.TrackNewMods(_index, state);
                foreach (var e in _entries)
                {
                    bool isNew = state.NewModIds.Contains(e.Id, StringComparer.OrdinalIgnoreCase);
                    if (e.IsNew != isNew) { e.IsNew = isNew; if (_items.TryGetValue(e.Id, out var it)) UpdateItem(it, e); }
                }
                _s.SaveState();
                var summary = StartupSummary.Build(_entries, fresh, _origin, _index.Generated);
                SetStatus(summary, speak: true);
                QueueAppUpdateCheck(userRequested);
            }
            else SetStatus(L.T("StatusReady"), speak: false);
            UpdateButtons();
            SaveSnapshot();
        }
        finally { _checking = false; }
    }

    private void HandlePendingSelfUpdate()
    {
        var outcome = AppUpdater.CheckPending(_s.State, AppServices.Version);
        var lastRun = _s.State.LastRunVersion;
        _s.State.LastRunVersion = AppServices.Version;
        _s.SaveState();
        switch (outcome)
        {
            case StartupUpdateOutcome.Updated:
                SetStatus(L.T("MsgUpdatedTo", AppServices.Version), speak: true);
                break;
            case StartupUpdateOutcome.Failed:
                SetStatus(L.T("MsgSelfUpdateFailed", _s.State.PendingUpdate?.ToVersion ?? "", AppServices.Version), speak: true, error: true);
                break;
            case StartupUpdateOutcome.FailedTwice:
                var to = _s.State.PendingUpdate?.ToVersion ?? "";
                _dialogQueue.Enqueue(async () =>
                {
                    if (await Dialogs.YesNoAsync(this, L.T("TitleAppUpdate"), L.T("AskSelfUpdateFailedTwice", to), defaultYes: true))
                        OpenLink(AppUpdater.ReleasesPage);
                    _s.State.PendingUpdate = null;
                    _s.SaveState();
                });
                break;
            default:
                if (lastRun is not null && lastRun != AppServices.Version && ModVersionNewer(AppServices.Version, lastRun))
                    SetStatus(L.T("MsgUpdatedTo", AppServices.Version), speak: true);
                break;
        }
    }

    private static bool ModVersionNewer(string a, string b) =>
        Core.Versioning.ModVersion.ParseOrNull(a) is { } va && Core.Versioning.ModVersion.ParseOrNull(b) is { } vb && va > vb;

    // ------------------------------------------------------------------ list

    private void ApplyEntries(List<ModEntry> fresh, bool resort)
    {
        var selectedId = Selected?.Id;
        _entries = fresh;
        RefreshListContents(resort);
        if (selectedId is not null && _items.TryGetValue(selectedId, out var it) && it.ListView is not null && !it.Selected)
        {
            it.Selected = true;
            it.Focused = true;
        }
        UpdateButtons();
        UpdateDetails();
    }

    private ModFilter CurrentFilter => (ModFilter)Math.Max(0, _cboShow.SelectedIndex);

    internal static bool Matches(ModEntry e, ModFilter f, string search)
    {
        bool ok = f switch
        {
            ModFilter.InstalledGames => e.Game is not null,
            ModFilter.InstalledMods => e.Installed.Installed,
            ModFilter.Updates => e.UpdateAvailable,
            ModFilter.New => e.IsNew,
            ModFilter.GamesNotInstalled => e.Game is null,
            _ => true,
        };
        if (!ok) return false;
        if (string.IsNullOrWhiteSpace(search)) return true;
        var s = search.Trim();
        return e.Name.Contains(s, StringComparison.CurrentCultureIgnoreCase)
            || e.GameName.Contains(s, StringComparison.CurrentCultureIgnoreCase)
            || (e.Description?.Contains(s, StringComparison.CurrentCultureIgnoreCase) ?? false);
    }

    /// <summary>
    /// Brings the list in line with the entries and filter. Existing items are updated cell by cell; the list is never
    /// rebuilt. Sorting happens only when asked (start, F5, filter or search change) and never while the list has focus
    /// unless asked by the user.
    /// </summary>
    private void RefreshListContents(bool resort, Dictionary<string, SnapshotRow>? snapshot = null)
    {
        _list.BeginUpdate();
        try
        {
            var visible = _entries.Where(e => Matches(e, CurrentFilter, _txtSearch.Text)).ToList();
            var visibleIds = new HashSet<string>(visible.Select(v => v.Id), StringComparer.OrdinalIgnoreCase);
            foreach (var it in _list.Items.Cast<ListViewItem>().ToList())
                if (it.Tag is ModEntry me && !visibleIds.Contains(me.Id)) _list.Items.Remove(it);
            foreach (var e in visible)
            {
                if (!_items.TryGetValue(e.Id, out var it))
                {
                    it = new ListViewItem(["", "", "", "", ""]) { Name = e.Id };
                    _items[e.Id] = it;
                }
                it.Tag = e;
                if (snapshot is not null && snapshot.TryGetValue(e.Id, out var row)) UpdateItem(it, e, row); else UpdateItem(it, e);
                if (it.ListView is null) _list.Items.Add(it);
            }
            if (visible.Count == 0)
            {
                _emptyItem ??= new ListViewItem([L.T("ListEmpty"), "", "", "", ""]) { Name = "EmptyItem" };
                _emptyItem.Text = L.T("ListEmpty");
                for (int c = 1; c < _emptyItem.SubItems.Count; c++) _emptyItem.SubItems[c].Text = L.T("CellNone");
                if (_emptyItem.ListView is null) _list.Items.Add(_emptyItem);
            }
            else if (_emptyItem?.ListView is not null) _list.Items.Remove(_emptyItem);
            if (resort) _list.Sort();
            if (_list.SelectedItems.Count == 0 && _list.Items.Count > 0 && _list.Focused)
            {
                _list.Items[0].Selected = true;
                _list.Items[0].Focused = true;
            }
        }
        finally { _list.EndUpdate(); }
        UpdateButtons();
        UpdateDetails();
    }

    /// <summary>Changes only the cells whose text changed, so screen readers do not read the row again.</summary>
    private static void UpdateItem(ListViewItem it, ModEntry e, SnapshotRow? row = null)
    {
        SetCell(it, 0, e.Name);
        SetCell(it, 1, row?.Status ?? e.StatusText);
        SetCell(it, 2, row?.Installed ?? e.InstalledVersionText);
        SetCell(it, 3, e.NewestVersionText);
        SetCell(it, 4, e.GameName);
    }

    private static void SetCell(ListViewItem it, int col, string text)
    {
        // An empty cell has no accessible name; screen readers and Axe need a word.
        if (string.IsNullOrWhiteSpace(text)) text = L.T("CellNone");
        if (col == 0) { if (it.Text != text) it.Text = text; return; }
        if (it.SubItems[col].Text != text) it.SubItems[col].Text = text;
    }

    private sealed class EntrySorter : System.Collections.IComparer
    {
        public int Compare(object? x, object? y)
        {
            var a = (x as ListViewItem)?.Tag as ModEntry;
            var b = (y as ListViewItem)?.Tag as ModEntry;
            if (a is null || b is null) return a is null ? (b is null ? 0 : 1) : -1;
            int g = a.SortGroup.CompareTo(b.SortGroup);
            return g != 0 ? g : string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase);
        }
    }

    internal ModEntry? Selected => _list.SelectedItems.Count > 0 ? _list.SelectedItems[0].Tag as ModEntry : null;

    private void OnSelectionChanged()
    {
        var e = Selected;
        // "new" stays until the mod has been selected once; the cell changes when the selection moves on.
        if (_lastSelectedNewId is not null && _lastSelectedNewId != e?.Id)
        {
            var prev = _entries.FirstOrDefault(x => string.Equals(x.Id, _lastSelectedNewId, StringComparison.OrdinalIgnoreCase));
            if (prev is not null && prev.IsNew)
            {
                prev.IsNew = false;
                _s.State.NewModIds.RemoveAll(id => string.Equals(id, prev.Id, StringComparison.OrdinalIgnoreCase));
                _s.SaveState();
                if (_items.TryGetValue(prev.Id, out var it)) UpdateItem(it, prev);
            }
            _lastSelectedNewId = null;
        }
        if (e is not null && e.IsNew) _lastSelectedNewId = e.Id;
        UpdateButtons();
        UpdateDetails();
    }

    // ------------------------------------------------------------------ buttons and details

    private void UpdateButtons()
    {
        var e = Selected;
        bool focusWasOnHiddenButton = false;
        void Show(Button b, bool visible)
        {
            if (!visible && b.Focused) focusWasOnHiddenButton = true;
            if (b.Visible != visible) b.Visible = visible;
        }

        string? mainText = null;
        if (e is { Recipe: not null, GameReady: true } && e.Status is not (ModStatus.GameVersionUnsupported or ModStatus.NeedsAppUpdate))
        {
            if (!e.Installed.Installed) mainText = L.T("BtnInstall", e.Name);
            else if (e.UpdateAvailable && e.NewestVersion is not null) mainText = L.T("BtnUpdateTo", e.Name, e.NewestVersion.Display);
            else mainText = L.T("BtnReinstall", e.Name);
        }
        if (mainText is not null && _btnMain.Text != mainText) _btnMain.Text = mainText;
        Show(_btnMain, mainText is not null);
        Show(_btnDownload, e is not null && e.Recipe is null);
        Show(_btnPlay, e is { GameReady: true, Recipe.Playable: true });
        Show(_btnManual, e is not null);
        Show(_btnUninstall, e is not null && _s.Installer.CanUninstall(e));
        Show(_btnFolder, e?.Recipe is not null);
        Show(_btnStore, e?.Recipe is not null && e.Game is null && GameLauncher.StorePageUrl(e.Recipe) is not null);
        Show(_btnModPage, e is not null);
        int updates = _entries.Count(x => x.UpdateAvailable);
        var allText = L.Plural("BtnUpdateAll", updates);
        if (_btnUpdateAll.Text != allText) _btnUpdateAll.Text = allText;
        Show(_btnUpdateAll, updates > 0);
        if (focusWasOnHiddenButton) FocusControl(_list);
    }

    private void UpdateDetails()
    {
        var text = Selected is { } e ? DetailsText(e) : "";
        if (_txtDetails.Text != text) _txtDetails.Text = text;
    }

    internal string DetailsText(ModEntry e)
    {
        var sb = new StringBuilder();
        void Line(string s) => sb.AppendLine(s);
        Line(e.Name);
        if (!string.IsNullOrWhiteSpace(e.Description)) Line(e.Description!);
        Line(L.T("DetStatus", e.StatusText));
        if (e.Recipe is null)
        {
            Line(e.Index.RecipeTooNew ? L.T("DetNeedsAppUpdate") : L.T("DetManual"));
        }
        else
        {
            Line(L.T("DetGame", e.GameName));
            if (e.Game is not null)
            {
                Line(L.T("DetStore", StoreName(e.Game.Store)));
                Line(L.T("DetGameFolder", e.Game.Path));
                if (e.Games.Count > 1) Line(L.T("DetAlsoFound", string.Join(", ", e.Games.Where(g => g != e.Game).Select(g => StoreName(g.Store) + ": " + g.Path))));
            }
            else Line(L.T("DetGameFolderNotFound"));
            if (e.Installed.Installed) Line(L.T("DetInstalledVersion", e.InstalledVersionText));
            else Line(L.T("DetNotInstalled"));
            if (e.Inactive) Line(L.T("DetInactive"));
            if (e.GameVersionUnsupported) Line(L.T("DetGameVersionUnsupported"));
            if (e.Recipe.Install.Type == InstallTypes.Setup && e.Recipe.Install.Setup?.SilentArgs is null) Line(L.T("DetOwnSetupWindow"));
            if (e.Recipe.Loader is { } ld) Line(L.T(ld.Included ? "DetLoaderIncluded" : "DetLoader", ld.Name, ld.Version));
        }
        if (e.Newest is { } n)
        {
            Line(L.T("DetNewestVersion", n.Version?.Display ?? n.Tag, L.FormatDate(n.Date)));
            var asset = ReleaseSelector.PickAsset(n, e.Recipe?.Asset);
            long size = e.Recipe?.Source == "thunderstore" ? e.Index.ThunderstorePackages.Sum(p => p.Size) : asset?.Size ?? 0;
            if (size > 0) Line(L.T("DetSize", L.FormatSize(size)));
            if (!string.IsNullOrWhiteSpace(n.Notes))
            {
                Line(L.T("DetChanges"));
                foreach (var l in n.Notes.Replace("\r", "").Split('\n')) Line(l.TrimEnd());
            }
        }
        else if (e.Recipe is not null) Line(L.T("DetNoRelease"));
        if (L.Pick(e.Recipe?.Notes) is { } notes) Line(L.T("DetNotes", notes));
        return sb.ToString().TrimEnd();
    }

    internal static string StoreName(StoreKind k) => k switch
    {
        StoreKind.Steam => "Steam",
        StoreKind.Gog => "GOG",
        StoreKind.Epic => "Epic Games",
        _ => L.T("StoreFolder"),
    };

    // ------------------------------------------------------------------ status line

    /// <summary>Shows a message in the status line and the log; speaks it only when asked (background results).</summary>
    public void SetStatus(string text, bool speak, bool error = false)
    {
        if (InvokeRequired) { BeginInvoke(() => SetStatus(text, speak, error)); return; }
        _txtStatus.Text = text;
        if (error) Log.Warn("Status: " + text); else Log.Info("Status: " + text);
        if (speak) _s.Announcer.Say(text, error);
    }

    private void OpenLink(string url)
    {
        if (!GameLauncher.OpenUrl(url)) SetStatus(L.T("ErrOpenLink"), speak: true, error: true);
    }

    private static string ReleasesPage(ModEntry e) => e.Index.HtmlUrl.TrimEnd('/') + "/releases/latest";

    // ------------------------------------------------------------------ dialogs queue

    /// <summary>Dialogs that appear by themselves wait until no other dialog is open and nothing is being installed.</summary>
    private async Task TryRunQueuedDialogsAsync()
    {
        if (_dialogQueue.Count == 0 || _modalDepth > 0 || InstallService.Busy || _checking) return;
        if (OwnedForms.Any(f => f.Visible)) return;
        var next = _dialogQueue.Dequeue();
        _modalDepth++;
        try { await next(); }
        finally { _modalDepth--; }
    }

    private async Task<T> ModalAsync<T>(Func<Task<T>> f)
    {
        _modalDepth++;
        try { return await f(); }
        finally { _modalDepth--; }
    }

    // ------------------------------------------------------------------ snapshot for instant start

    internal sealed class SnapshotRow
    {
        public string Status { get; set; } = "";
        public string Installed { get; set; } = "";
    }

    private string SnapshotFile => Path.Combine(_s.Paths.Cache, "list-" + L.Culture.Name + ".json");

    private void SaveSnapshot()
    {
        try
        {
            var d = _entries.ToDictionary(e => e.Id, e => new SnapshotRow { Status = e.StatusText, Installed = e.InstalledVersionText });
            Json.WriteFileAtomic(SnapshotFile, d);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    private Dictionary<string, SnapshotRow>? LoadSnapshot()
    {
        try { return Json.ReadFile<Dictionary<string, SnapshotRow>>(SnapshotFile); }
        catch (Exception e) when (e is IOException or System.Text.Json.JsonException) { return null; }
    }
}
