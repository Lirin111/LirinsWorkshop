using LirinsWorkshop.Core.Install;
using LirinsWorkshop.Core.Localization;
using LirinsWorkshop.Speech;

namespace LirinsWorkshop.Ui;

/// <summary>
/// Progress of an installation: title with the mod name, a read-only field with the current step, a standard
/// progress bar and a Cancel button that has focus. Each step is spoken once; download progress every 25 percent.
/// </summary>
public sealed class ProgressForm : BaseForm, IInstallUi
{
    private readonly Announcer _announcer;
    private readonly Label _stepLabel;
    private readonly TextBox _step;
    private readonly ProgressBar _bar;
    private readonly Button _cancel;
    private readonly CancellationTokenSource _cts = new();
    private int _lastQuarter = -1;
    private bool _canCancel = true;
    private bool _finished;

    public CancellationToken Token => _cts.Token;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Func<Form?>? QuestionOwner { get; set; }

    public ProgressForm(string title, Announcer announcer)
    {
        _announcer = announcer;
        Name = "ProgressForm";
        Text = title;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        StartPosition = TestMode ? FormStartPosition.Manual : FormStartPosition.CenterParent;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(12);

        var layout = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Dock = DockStyle.Fill };
        _stepLabel = MakeLabel("StepLabel");
        _stepLabel.Text = L.T("LblCurrentStep");
        _step = new TextBox
        {
            Name = "StepText", ReadOnly = true, Multiline = true, Width = 520, Height = 60, TabIndex = 1,
            AccessibleName = L.T("LblCurrentStep").Replace("&", "").TrimEnd(':', ' '),
            ScrollBars = ScrollBars.Vertical,
        };
        _bar = new ProgressBar
        {
            Name = "Progress", Width = 520, Height = 22, Minimum = 0, Maximum = 100, TabIndex = 2,
            Style = ProgressBarStyle.Continuous, AccessibleName = L.T("AccProgress"),
        };
        _cancel = MakeButton("CancelButton");
        _cancel.Text = L.T("BtnCancel");
        _cancel.TabIndex = 0;
        _cancel.Anchor = AnchorStyles.Right;
        _cancel.Click += (_, _) => RequestCancel();
        CancelButton = _cancel;
        _stepLabel.TabIndex = 0;
        layout.Controls.Add(_stepLabel);
        layout.Controls.Add(_step);
        layout.Controls.Add(_bar);
        layout.Controls.Add(_cancel);
        Controls.Add(layout);
        Shown += (_, _) => FocusControl(_cancel);
        FormClosing += (_, e) =>
        {
            if (!_finished) { e.Cancel = true; RequestCancel(); }
        };
    }

    private void RequestCancel()
    {
        if (!_canCancel || _cts.IsCancellationRequested) return;
        _cts.Cancel();
        Step(L.T("StepCancelling"));
    }

    /// <summary>Closes the window when the work is done.</summary>
    public void Finish()
    {
        void Do()
        {
            _finished = true;
            DialogResult = DialogResult.OK;
            Close();
        }
        if (InvokeRequired) BeginInvoke(Do); else Do();
    }

    private void OnUi(Action a)
    {
        if (IsDisposed) return;
        if (InvokeRequired) BeginInvoke(a); else a();
    }

    public void Step(string text)
    {
        OnUi(() =>
        {
            if (_step.Text == text) return;
            _step.Text = text;
            _bar.Style = ProgressBarStyle.Continuous;
            _bar.Value = 0;
            _lastQuarter = -1;
        });
        _announcer.Say(text);
    }

    public void Progress(double fraction)
    {
        int pct = (int)Math.Clamp(fraction * 100, 0, 100);
        OnUi(() => { if (_bar.Value != pct) _bar.Value = pct; });
        int quarter = pct / 25;
        if (quarter > _lastQuarter && quarter > 0)
        {
            _lastQuarter = quarter;
            _announcer.Say(L.T("SpokenPercent", quarter * 25));
        }
        else if (_lastQuarter < 0) _lastQuarter = 0;
    }

    public void SetCancelable(bool canCancel)
    {
        _canCancel = canCancel;
        OnUi(() =>
        {
            // The button stays focusable; it just does nothing while files are being copied.
            _cancel.AccessibleDescription = canCancel ? null : L.T("AccCancelNotPossible");
        });
    }

    private Task<T> OnUiAsync<T>(Func<Task<T>> f)
    {
        var tcs = new TaskCompletionSource<T>();
        OnUi(async () =>
        {
            try { tcs.SetResult(await f()); }
            catch (Exception e) { tcs.SetException(e); }
        });
        return tcs.Task;
    }

    private Form DialogOwner => QuestionOwner?.Invoke() ?? this;

    public Task<bool> AskRetryAsync(string message) =>
        OnUiAsync(() => Dialogs.RetryCancelAsync(DialogOwner, Text, message));

    public Task<bool> AskYesNoAsync(string message, bool defaultYes) =>
        OnUiAsync(() => Dialogs.YesNoAsync(DialogOwner, Text, message, defaultYes));

    public Task<int> AskButtonsAsync(string message, IReadOnlyList<string> buttons, int defaultIndex, int cancelIndex) =>
        OnUiAsync(() => Dialogs.AskAsync(DialogOwner, Text, message, buttons, defaultIndex, cancelIndex));

    public Task InformAsync(string message) =>
        OnUiAsync(async () => { await Dialogs.InfoAsync(DialogOwner, Text, message); return true; });

    public void RestoreAfterExternalProgram()
    {
        // The user finished a setup program they were working in; bring this window back so they can continue.
        if (TestMode) return;
        OnUi(() =>
        {
            if (Owner is { } o) { if (o.WindowState == FormWindowState.Minimized) o.WindowState = FormWindowState.Normal; o.Activate(); }
            Activate();
        });
    }

    public void OpenUrl(string url) => GameLauncher.OpenUrl(url);

    protected override void Dispose(bool disposing)
    {
        if (disposing) _cts.Dispose();
        base.Dispose(disposing);
    }
}
