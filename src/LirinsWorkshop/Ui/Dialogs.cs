using LirinsWorkshop.Core.Localization;
using LirinsWorkshop.Core.Util;

namespace LirinsWorkshop.Ui;

/// <summary>Standard questions and messages. Native task dialogs normally; QuestionForm in test mode.</summary>
public static class Dialogs
{
    /// <summary>Test mode: every dialog text is also written here, so tests can check it.</summary>
    public static string? DialogLogFile { get; set; }

    public static async Task<int> AskAsync(Form? owner, string title, string text, IReadOnlyList<string> buttons, int defaultIndex, int cancelIndex, bool warning = false)
    {
        Log.Info($"Dialog '{title}': {text} [{string.Join(" | ", buttons)}]");
        if (DialogLogFile is not null) File.AppendAllText(DialogLogFile, $"{title}: {text}{Environment.NewLine}");
        if (BaseForm.TestMode)
        {
            // Test mode always uses the simple form, so tests can read and answer it.
            using var q = new QuestionForm(title, text, buttons, defaultIndex, cancelIndex);
            await BaseForm.ShowModalAsync(q, owner);
            return q.Chosen < 0 ? cancelIndex : q.Chosen;
        }
        var page = new TaskDialogPage
        {
            Caption = title,
            Text = text,
            AllowCancel = cancelIndex >= 0,
            Icon = warning ? TaskDialogIcon.Warning : TaskDialogIcon.None,
            SizeToContent = true,
        };
        var list = new List<TaskDialogButton>();
        foreach (var b in buttons)
        {
            var btn = new TaskDialogButton(b);
            list.Add(btn);
            page.Buttons.Add(btn);
        }
        if (defaultIndex >= 0 && defaultIndex < list.Count) page.DefaultButton = list[defaultIndex];
        var result = owner is not null && owner.IsHandleCreated ? TaskDialog.ShowDialog(owner, page) : TaskDialog.ShowDialog(page);
        int idx = list.IndexOf(result as TaskDialogButton ?? TaskDialogButton.Cancel);
        return idx < 0 ? cancelIndex : idx;
    }

    public static async Task<bool> YesNoAsync(Form? owner, string title, string text, bool defaultYes)
    {
        int r = await AskAsync(owner, title, text, [L.T("BtnYes"), L.T("BtnNo")], defaultYes ? 0 : 1, 1);
        return r == 0;
    }

    public static async Task<bool> RetryCancelAsync(Form? owner, string title, string text)
    {
        int r = await AskAsync(owner, title, text, [L.T("BtnTryAgain"), L.T("BtnCancel")], 0, 1, warning: true);
        return r == 0;
    }

    public static Task InfoAsync(Form? owner, string title, string text) =>
        AskAsync(owner, title, text, [L.T("BtnOK")], 0, 0);

    public static Task ErrorAsync(Form? owner, string title, string text) =>
        AskAsync(owner, title, text, [L.T("BtnOK")], 0, 0, warning: true);
}
