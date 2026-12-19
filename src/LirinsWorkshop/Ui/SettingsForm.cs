using LirinsWorkshop.Core.Localization;

namespace LirinsWorkshop.Ui;

/// <summary>
/// Settings: language, check at start, speak status messages, include test versions, delete downloads after
/// installation, chosen game folders with Remove, open log folder. OK and Cancel.
/// </summary>
public sealed class SettingsForm : BaseForm
{
    private readonly AppServices _s;
    private readonly ComboBox _lang = new() { Name = "LanguageCombo", DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
    private readonly CheckBox _checkStart = new() { Name = "CheckAtStart", AutoSize = true };
    private readonly CheckBox _speak = new() { Name = "SpeakStatus", AutoSize = true };
    private readonly CheckBox _test = new() { Name = "TestVersions", AutoSize = true };
    private readonly CheckBox _deleteDl = new() { Name = "DeleteDownloads", AutoSize = true };
    private readonly ListBox _folders = new() { Name = "FolderList", Width = 560, Height = 110, IntegralHeight = false };
    private readonly Button _remove = MakeButton("RemoveFolderButton");
    private readonly Button _logs = MakeButton("OpenLogsButton");
    private readonly Dictionary<string, string> _chosen;
    private readonly string[] _langCodes = ["", "en", "pl", "fr", "zh-Hant"];
    public bool FoldersChanged { get; private set; }

    private readonly Func<string, string> _modName;

    public SettingsForm(AppServices s, Func<string, string> modName)
    {
        _s = s;
        _modName = modName;
        _chosen = new Dictionary<string, string>(s.Settings.ChosenFolders, StringComparer.OrdinalIgnoreCase);
        Name = "SettingsForm";
        Text = L.T("TitleSettings");
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = false; MaximizeBox = false; ShowInTaskbar = false;
        AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(12);
        if (!TestMode) StartPosition = FormStartPosition.CenterParent;

        var layout = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Dock = DockStyle.Fill };
        var lblLang = MakeLabel("LanguageLabel"); lblLang.Text = L.T("LblLanguage");
        _lang.AccessibleName = MainForm.Clean(lblLang.Text);
        _lang.Items.AddRange([L.T("LangWindows"), "English", "Polski", "Français", "繁體中文"]);
        _lang.SelectedIndex = Math.Max(0, Array.IndexOf(_langCodes, s.Settings.Language ?? ""));
        _checkStart.Text = L.T("ChkCheckAtStart"); _checkStart.Checked = s.Settings.CheckAtStart;
        _speak.Text = L.T("ChkSpeakStatus"); _speak.Checked = s.Settings.SpeakStatus;
        _test.Text = L.T("ChkTestVersions"); _test.Checked = s.Settings.IncludeTestVersions;
        _deleteDl.Text = L.T("ChkDeleteDownloads"); _deleteDl.Checked = s.Settings.DeleteDownloadsAfterInstall;
        var lblFolders = MakeLabel("FoldersLabel"); lblFolders.Text = L.T("LblChosenFolders");
        _folders.AccessibleName = MainForm.Clean(lblFolders.Text);
        _remove.Text = L.T("BtnRemoveFolder");
        _logs.Text = L.T("BtnOpenLogFolder");
        FillFolders();
        _remove.Click += (_, _) =>
        {
            if (_folders.SelectedItem is FolderItem fi)
            {
                int idx = _folders.SelectedIndex;
                _chosen.Remove(fi.ModId);
                FoldersChanged = true;
                FillFolders();
                if (_folders.Items.Count > 0) _folders.SelectedIndex = Math.Min(idx, _folders.Items.Count - 1);
                FocusControl((_folders.Items.Count > 0 ? (Control)_folders : _logs));
            }
        };
        _logs.Click += (_, _) => GameLauncher.OpenFolder(s.Paths.Logs);

        var ok = MakeButton("OkButton"); ok.Text = L.T("BtnOK");
        var cancel = MakeButton("CancelButton"); cancel.Text = L.T("BtnCancel");
        ok.Click += (_, _) => { Save(); DialogResult = DialogResult.OK; Close(); };
        cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        var okFlow = new FlowLayoutPanel { AutoSize = true, Anchor = AnchorStyles.Right };
        okFlow.Controls.AddRange([ok, cancel]);
        var folderButtons = new FlowLayoutPanel { AutoSize = true };
        folderButtons.Controls.AddRange([_remove, _logs]);

        Control[] order = [lblLang, _lang, _checkStart, _speak, _test, _deleteDl, lblFolders, _folders, folderButtons, okFlow];
        for (int i = 0; i < order.Length; i++) { order[i].TabIndex = i; layout.Controls.Add(order[i]); }
        _remove.TabIndex = 0; _logs.TabIndex = 1; ok.TabIndex = 0; cancel.TabIndex = 1;
        Controls.Add(layout);
        AcceptButton = ok;
        CancelButton = cancel;
        Shown += (_, _) => FocusControl(_lang);
    }

    private sealed record FolderItem(string ModId, string Text)
    {
        public override string ToString() => Text;
    }

    private void FillFolders()
    {
        _folders.Items.Clear();
        foreach (var (id, folder) in _chosen.OrderBy(k => k.Key))
        {
            var name = _modName(id);
            _folders.Items.Add(new FolderItem(id, $"{name}: {folder}"));
        }
        if (_folders.Items.Count == 0) _folders.Items.Add(new FolderItem("", L.T("NoChosenFolders")));
        _remove.Enabled = _chosen.Count > 0;
    }

    private void Save()
    {
        var st = _s.Settings;
        var newLang = _langCodes[Math.Max(0, _lang.SelectedIndex)];
        st.Language = newLang.Length == 0 ? null : newLang;
        st.CheckAtStart = _checkStart.Checked;
        st.SpeakStatus = _speak.Checked;
        st.IncludeTestVersions = _test.Checked;
        st.DeleteDownloadsAfterInstall = _deleteDl.Checked;
        foreach (var id in st.ChosenFolders.Keys.ToList())
            if (!_chosen.ContainsKey(id)) { st.ChosenFolders.Remove(id); st.PreferredInstall.Remove(id); }
        _s.SaveSettings();
        L.SetLanguage(L.ResolveLanguage(st.Language));
    }
}
