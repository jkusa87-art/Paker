using Paker.Core;
using Paker.Core.Assistant;

namespace Paker;

/// <summary>Text-first local assistant; dispatch only after native user interaction.
/// No file paths, passwords, external services or raw command lines are sent to the controller.</summary>
internal sealed class AssistantForm : Form
{
    private readonly AssistantController _controller;
    private readonly Func<bool> _hasArchive;
    private readonly AssistantWords _words = AssistantWords.For(L.Language);
    private readonly TextBox _input = new() { Dock = DockStyle.Fill, MaxLength = 256 };
    private readonly TextBox _answer = new() { Dock = DockStyle.Fill, ReadOnly = true, Multiline = true, ScrollBars = ScrollBars.Vertical };
    public string? RequestedAction { get; private set; }

    public AssistantForm(AssistantController controller, Func<bool> hasArchive)
    {
        _controller = controller; _hasArchive = hasArchive;
        Text = _words.Title; Icon = Ui.AppIcon; StartPosition = FormStartPosition.CenterParent;
        AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(480, 340); MinimumSize = new Size(360, 300);
        ShowInTaskbar = false; Font = new Font("Segoe UI", 9);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 7 };
        for (int i = 0; i < 4; i++) layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var mode = new ComboBox { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = _words.Title };
        mode.Items.AddRange(new object[] { _words.Advisor, _words.Guide, _words.Executor }); mode.SelectedIndex = 0;
        var examples = new ComboBox { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = _words.Command };
        examples.Items.AddRange(ArchiveAssistant.Examples(L.Language).Cast<object>().ToArray());
        var run = new Button { Text = _words.Run, AutoSize = true, MinimumSize = new Size(100, 34) };
        var close = new Button { Text = L.T("Zamknij"), AutoSize = true, DialogResult = DialogResult.Cancel, MinimumSize = new Size(100, 34) };
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
        buttons.Controls.Add(close); buttons.Controls.Add(run);
        layout.Controls.Add(new Label { Text = _words.Offline, AutoSize = true }, 0, 0);
        layout.Controls.Add(mode, 0, 1);
        layout.Controls.Add(new Label { Text = _words.Command, AutoSize = true }, 0, 2);
        layout.Controls.Add(_input, 0, 3);
        layout.Controls.Add(_answer, 0, 4);
        layout.Controls.Add(examples, 0, 5);
        layout.Controls.Add(buttons, 0, 6);
        Controls.Add(layout);
        _input.AccessibleName = _words.Command; _answer.AccessibleName = _words.Title;
        _answer.Text = string.Join(Environment.NewLine, ArchiveAssistant.Examples(L.Language));
        examples.SelectedIndexChanged += (_, _) => { if (examples.SelectedItem is string s) _input.Text = s; _input.Focus(); };
        mode.SelectedIndexChanged += (_, _) => { _controller.SetMode((AssistantMode)mode.SelectedIndex); _answer.Clear(); };
        _input.TextChanged += (_, _) => _controller.Cancel();
        run.Click += (_, _) => RunCommand();
        FormClosed += (_, _) => _controller.Cancel();
        AcceptButton = run; CancelButton = close;
        Theme.Hook(this);
    }

    private void RunCommand()
    {
        var decision = _controller.Prepare(_input.Text, L.Language);
        if (decision.Plan is not { } plan) { _answer.Text = _words.Unknown; return; }
        bool confirmed = false;
        if (decision.Status == AssistantStatus.NeedsConfirmation)
        {
            confirmed = MessageBox.Show(this, _words.Confirm, _words.Title, MessageBoxButtons.YesNo,
                MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
            if (!confirmed) { _controller.Cancel(); return; }
        }
        var result = _controller.Consume(plan.Id, confirmed);
        if (result.Status != AssistantStatus.Accepted) { _answer.Text = _words.Unknown; return; }
        switch (result.ActionId)
        {
            case "archive.help":
                _answer.Text = string.Join(Environment.NewLine, ArchiveAssistant.Examples(L.Language)); break;
            case "archive.guide.open":
                _answer.Text = L.T("Otwórz archiwum…"); break;
            case "archive.guide.test":
                _answer.Text = !_hasArchive() ? L.T("Otwórz archiwum…") : L.T("Testuj archiwum"); break;
            case "archive.guide.extract":
                _answer.Text = !_hasArchive() ? L.T("Otwórz archiwum…") : L.T("Wypakuj do…") + " → " + L.T("Wypakuj"); break;
            case "archive.open": case "archive.test": case "archive.extract":
                RequestedAction = result.ActionId; DialogResult = DialogResult.OK; Close(); break;
            default: _answer.Text = _words.Unknown; break;
        }
    }
}
