namespace LirinsWorkshop.Ui;

/// <summary>
/// A simple question window used in test mode instead of the native task dialog (which cannot be kept off screen).
/// Same content: title, message, buttons, default button and cancel button.
/// </summary>
public sealed class QuestionForm : BaseForm
{
    public int Chosen { get; private set; } = -1;

    public QuestionForm(string title, string message, IReadOnlyList<string> buttons, int defaultIndex, int cancelIndex)
    {
        Name = "QuestionForm";
        Text = title;
        AccessibleRole = AccessibleRole.Dialog;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = false;
        MaximizeBox = false;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(12);

        var layout = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Dock = DockStyle.Fill };
        var msg = new Label { Name = "Message", Text = message, AutoSize = true, MaximumSize = new Size(560, 0), UseMnemonic = false, Margin = new Padding(3, 3, 3, 12) };
        layout.Controls.Add(msg);
        var flow = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = true, Anchor = AnchorStyles.Right };
        for (int i = 0; i < buttons.Count; i++)
        {
            var b = MakeButton("Button" + i);
            b.Text = buttons[i];
            int index = i;
            b.Click += (_, _) => { Chosen = index; DialogResult = DialogResult.OK; Close(); };
            flow.Controls.Add(b);
            if (i == defaultIndex) AcceptButton = b;
            if (i == cancelIndex) CancelButton = b;
            b.TabIndex = i;
        }
        layout.Controls.Add(flow);
        Controls.Add(layout);
        AccessibleDescription = message;
        Shown += (_, _) => (AcceptButton as Control)?.Select();
    }
}
