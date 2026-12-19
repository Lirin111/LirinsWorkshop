using LirinsWorkshop.Core.Install;
using LirinsWorkshop.Core.Localization;
using LirinsWorkshop.Core.Mods;

namespace LirinsWorkshop.Ui;

/// <summary>After an installation: what happened, notes, and Play, Open manual, Close.</summary>
public sealed class ResultForm : BaseForm
{
    public ResultForm(ModEntry entry, OperationResult result, AppServices s, string manualPath)
    {
        Name = "ResultForm";
        Text = entry.Name;
        FormBorderStyle = FormBorderStyle.Sizable;
        MinimizeBox = false;
        ShowInTaskbar = false;
        Size = new Size(620, 360);
        MinimumSize = new Size(420, 260);
        if (!TestMode) StartPosition = FormStartPosition.CenterParent;
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(10) };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var lbl = MakeLabel("ResultLabel");
        lbl.Text = L.T("LblResult");
        var text = string.Join(Environment.NewLine, new[] { result.Message }.Concat(result.Notes));
        var box = new TextBox
        {
            Name = "ResultText", ReadOnly = true, Multiline = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill,
            Text = text, AccessibleName = MainForm.Clean(L.T("LblResult")), TabIndex = 1,
        };
        lbl.TabIndex = 0;
        var flow = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, TabIndex = 2 };
        var play = MakeButton("PlayButton"); play.Text = L.T("BtnPlay");
        var manual = MakeButton("ManualButton"); manual.Text = L.T("BtnOpenManual");
        var close = MakeButton("CloseButton"); close.Text = L.T("BtnClose");
        play.Visible = entry.GameReady && entry.Recipe?.Playable == true;
        play.Click += (_, _) => { GameLauncher.Play(entry); Close(); };
        manual.Click += (_, _) => GameLauncher.OpenUrl(manualPath);
        close.Click += (_, _) => Close();
        play.TabIndex = 0; manual.TabIndex = 1; close.TabIndex = 2;
        flow.Controls.AddRange([play, manual, close]);
        layout.Controls.Add(lbl);
        layout.Controls.Add(box);
        layout.Controls.Add(flow);
        Controls.Add(layout);
        AcceptButton = close;
        CancelButton = close;
        // Focus starts on the text so the screen reader reads the result first.
        Shown += (_, _) => { FocusControl(box); box.SelectionStart = 0; box.SelectionLength = 0; };
    }
}

/// <summary>Pick one of several options (for example which copy of a game to install to).</summary>
public sealed class ChoiceForm : BaseForm
{
    private readonly ListBox _list;
    public int ChosenIndex => _list.SelectedIndex;

    public ChoiceForm(string title, string question, IReadOnlyList<string> options)
    {
        Name = "ChoiceForm";
        Text = title;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = false; MaximizeBox = false; ShowInTaskbar = false;
        AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(12);
        if (!TestMode) StartPosition = FormStartPosition.CenterParent;
        var layout = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Dock = DockStyle.Fill };
        var lbl = MakeLabel("QuestionLabel");
        lbl.Text = question;
        lbl.MaximumSize = new Size(560, 0);
        _list = new ListBox { Name = "Options", Width = 560, Height = 120, IntegralHeight = false, AccessibleName = question, TabIndex = 1 };
        foreach (var o in options) _list.Items.Add(o);
        if (_list.Items.Count > 0) _list.SelectedIndex = 0;
        var flow = new FlowLayoutPanel { AutoSize = true, Anchor = AnchorStyles.Right, TabIndex = 2 };
        var ok = MakeButton("OkButton"); ok.Text = L.T("BtnOK"); ok.DialogResult = DialogResult.OK;
        var cancel = MakeButton("CancelButton"); cancel.Text = L.T("BtnCancel"); cancel.DialogResult = DialogResult.Cancel;
        flow.Controls.AddRange([ok, cancel]);
        ok.Click += (_, _) => { DialogResult = DialogResult.OK; Close(); };
        cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        layout.Controls.Add(lbl); layout.Controls.Add(_list); layout.Controls.Add(flow);
        Controls.Add(layout);
        AcceptButton = ok; CancelButton = cancel;
        Shown += (_, _) => FocusControl(_list);
    }
}

public enum UpdateChoice { Later, UpdateNow, Skip }

/// <summary>"Lirin's Workshop 1.2.0 is available. You have 1.1.0." with the changes and Update now, Later, Skip this version.</summary>
public sealed class UpdateForm : BaseForm
{
    public UpdateChoice Choice { get; private set; } = UpdateChoice.Later;

    public UpdateForm(string newVersion, string currentVersion, string notes)
    {
        Name = "UpdateForm";
        Text = L.T("TitleAppUpdate");
        MinimizeBox = false; ShowInTaskbar = true;
        Size = new Size(640, 420);
        MinimumSize = new Size(420, 300);
        if (!TestMode) StartPosition = FormStartPosition.CenterParent;
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(10) };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var msg = new Label { Name = "Message", AutoSize = true, MaximumSize = new Size(600, 0), Text = L.T("MsgAppUpdateAvailable", newVersion, currentVersion), UseMnemonic = false };
        var lbl = MakeLabel("ChangesLabel"); lbl.Text = L.T("LblChanges");
        var box = new TextBox
        {
            Name = "ChangesBox", ReadOnly = true, Multiline = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill,
            // The first line repeats the message, so a screen reader reads it as soon as the dialog opens.
            Text = L.T("MsgAppUpdateAvailable", newVersion, currentVersion) + Environment.NewLine + Environment.NewLine
                   + notes.Replace("\r\n", "\n").Replace("\n", Environment.NewLine),
            AccessibleName = MainForm.Clean(L.T("LblChanges")),
        };
        var flow = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
        var now = MakeButton("UpdateNowButton"); now.Text = L.T("BtnUpdateNow");
        var later = MakeButton("LaterButton"); later.Text = L.T("BtnLater");
        var skip = MakeButton("SkipButton"); skip.Text = L.T("BtnSkipVersion");
        now.Click += (_, _) => { Choice = UpdateChoice.UpdateNow; DialogResult = DialogResult.OK; Close(); };
        later.Click += (_, _) => { Choice = UpdateChoice.Later; DialogResult = DialogResult.Cancel; Close(); };
        skip.Click += (_, _) => { Choice = UpdateChoice.Skip; DialogResult = DialogResult.OK; Close(); };
        flow.Controls.AddRange([now, later, skip]);
        msg.TabIndex = 0; lbl.TabIndex = 1; box.TabIndex = 2; flow.TabIndex = 3;
        now.TabIndex = 0; later.TabIndex = 1; skip.TabIndex = 2;
        layout.Controls.Add(msg); layout.Controls.Add(lbl); layout.Controls.Add(box); layout.Controls.Add(flow);
        Controls.Add(layout);
        AcceptButton = now;
        CancelButton = later;
        AccessibleDescription = msg.Text;
        Shown += (_, _) => { FocusControl(box); box.SelectionStart = 0; box.SelectionLength = 0; };
    }
}

/// <summary>Help: a read-only text with all keys, how to install, common problems and the contact address.</summary>
public sealed class HelpForm : BaseForm
{
    public HelpForm()
    {
        Name = "HelpForm";
        Text = L.T("TitleHelp");
        Size = new Size(760, 560);
        MinimumSize = new Size(420, 300);
        if (!TestMode) StartPosition = FormStartPosition.CenterParent;
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(10) };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var lbl = MakeLabel("HelpLabel"); lbl.Text = L.T("LblHelpText");
        var box = new TextBox
        {
            Name = "HelpText", ReadOnly = true, Multiline = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, WordWrap = true,
            Text = L.T("HelpText", AppServices.Version).Replace("\r\n", "\n").Replace("\n", Environment.NewLine),
            AccessibleName = MainForm.Clean(L.T("LblHelpText")),
        };
        var close = MakeButton("CloseButton"); close.Text = L.T("BtnClose"); close.Anchor = AnchorStyles.Right;
        close.Click += (_, _) => Close();
        lbl.TabIndex = 0; box.TabIndex = 1; close.TabIndex = 2;
        layout.Controls.Add(lbl); layout.Controls.Add(box); layout.Controls.Add(close);
        Controls.Add(layout);
        CancelButton = close;
        Shown += (_, _) => { FocusControl(box); box.SelectionStart = 0; box.SelectionLength = 0; };
    }
}
