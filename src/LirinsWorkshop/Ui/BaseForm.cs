namespace LirinsWorkshop.Ui;

/// <summary>
/// Common look for all windows: the system message font (follows Windows text size), system colours only
/// (works in high contrast), and in test mode windows open off screen without taking focus.
/// </summary>
public class BaseForm : Form
{
    /// <summary>Set once at start when the app runs with --test-mode.</summary>
    public static bool TestMode { get; set; }

    /// <summary>
    /// Test mode on a build machine (environment variable LW_TEST_INTERACTIVE=1): windows are on screen and may take focus,
    /// so that real keyboard tests can run. Never used on a user's PC.
    /// </summary>
    public static bool Interactive { get; set; }

    /// <summary>Test mode where windows stay off screen and never take focus.</summary>
    public static bool Silent => TestMode && !Interactive;

    public BaseForm()
    {
        AutoScaleMode = AutoScaleMode.Font;
        Font = SystemFonts.MessageBoxFont ?? SystemFonts.DefaultFont;
        ShowIcon = true;
        Icon = AppIcon;
        KeyPreview = true;
        if (Silent)
        {
            StartPosition = FormStartPosition.Manual;
            var vs = SystemInformation.VirtualScreen;
            Location = new Point(vs.Right + 200, vs.Top + 200);
        }
    }

    private static Icon? _icon;
    public static Icon? AppIcon
    {
        get
        {
            if (_icon is null)
            {
                try { _icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }
            }
            return _icon;
        }
    }

    protected override bool ShowWithoutActivation => Silent;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            if (Silent) cp.ExStyle |= 0x08000000; // WS_EX_NOACTIVATE: never take focus from Lirin's programs during tests
            return cp;
        }
    }

    /// <summary>
    /// Shows a dialog modally. In test mode it is shown without activation and off screen, with the owner disabled,
    /// and the task completes when the dialog closes.
    /// </summary>
    public static Task<DialogResult> ShowModalAsync(Form dialog, Form? owner)
    {
        if (!Silent) return Task.FromResult(owner is null ? dialog.ShowDialog() : dialog.ShowDialog(owner));
        var tcs = new TaskCompletionSource<DialogResult>();
        if (owner is not null) owner.Enabled = false;
        dialog.FormClosed += (_, _) =>
        {
            if (owner is not null) owner.Enabled = true;
            tcs.TrySetResult(dialog.DialogResult);
        };
        if (owner is not null) dialog.Show(owner); else dialog.Show();
        return tcs.Task;
    }

    /// <summary>Test mode: the control that would have focus is written here, because test windows never take real focus.</summary>
    public static string? FocusLogFile { get; set; }

    /// <summary>Moves focus to a control. In test mode it only records the control, so Lirin's own focus is never touched.</summary>
    public void FocusControl(Control? c)
    {
        if (c is null) return;
        if (FocusLogFile is not null) File.AppendAllText(FocusLogFile, $"{Name}: {c.Name}{Environment.NewLine}");
        if (Silent) return;
        if (c.CanFocus) c.Focus();
    }

    /// <summary>Makes a button size itself to its text, for large fonts and long translations.</summary>
    public static Button MakeButton(string name)
    {
        return new Button
        {
            Name = name,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            UseVisualStyleBackColor = true,
            Padding = new Padding(6, 2, 6, 2),
            Margin = new Padding(3),
        };
    }

    public static Label MakeLabel(string name) => new()
    {
        Name = name,
        AutoSize = true,
        UseMnemonic = true,
        Margin = new Padding(3, 8, 3, 3),
    };
}
