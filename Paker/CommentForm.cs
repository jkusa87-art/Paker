using Paker.Core;

namespace Paker;

/// <summary>Okno „Opis archiwum” – podgląd i edycja komentarza zapisanego w pliku ZIP.</summary>
internal sealed class CommentForm : Form
{
    private readonly TextBox _text;
    public string? CommentText => _text.Text.Trim().Length == 0 ? null : _text.Text.Trim();

    public CommentForm(string archiveName, string? current)
    {
        Text = L.T("Opis archiwum") + " – " + archiveName;
        Icon = Ui.AppIcon;
        FormBorderStyle = FormBorderStyle.Sizable;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 9f);
        ClientSize = new Size(520, 330);
        MinimumSize = new Size(380, 260);
        ShowInTaskbar = false;

        var info = new Label
        {
            Text = L.T("Tekst zapisany w pliku ZIP – zobaczą go też inne programy, np. 7-Zip i WinRAR. Zostaw puste, aby usunąć opis."),
            Dock = DockStyle.Top, Height = 40, Padding = new Padding(12, 10, 12, 0), ForeColor = Color.DimGray
        };
        _text = new TextBox
        {
            Multiline = true, AcceptsReturn = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill,
            Text = (current ?? "").Replace("\r\n", "\n").Replace("\n", "\r\n"), MaxLength = 20000
        };
        var textHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12, 6, 12, 6) };
        textHost.Controls.Add(_text);

        var ok = new Button { Text = L.T("Zapisz"), DialogResult = DialogResult.OK, Size = new Size(96, 30) };
        var cancel = new Button { Text = L.T("Anuluj"), DialogResult = DialogResult.Cancel, Size = new Size(96, 30) };
        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom, Height = 46, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(12, 6, 12, 6)
        };
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(ok);

        Controls.Add(textHost);
        Controls.Add(buttons);
        Controls.Add(info);
        AcceptButton = null; CancelButton = cancel;
        Theme.Hook(this);
        Shown += (_, _) => { _text.Focus(); _text.SelectionStart = _text.TextLength; };
    }
}
