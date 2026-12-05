namespace GameSubtitleTranslator;

// Base for the small themed dialogs: dark/light background, title bar in the theme, DPI-scaled layout.
class ThemedDialog : Form
{
    protected float Sc => Theme.ScaleFor(DeviceDpi);
    protected int Px(float v) => (int)Math.Round(v * Sc);

    public ThemedDialog()
    {
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterScreen;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = Theme.Card;
        ForeColor = Theme.Text;
        Font = Theme.F(14);
        Icon = AppIcon.Create(32);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Native.EnableDarkTitleBar(Handle, Theme.Dark, Theme.Card);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) Icon?.Dispose();
        base.Dispose(disposing);
    }
}

// Dialog for entering any Google Translate language code.
sealed class CodePrompt : ThemedDialog
{
    readonly InputBox input = new();
    readonly Caption info = new() { Wrap = true };
    readonly Caption error = new() { Color = Theme.Bad };
    readonly FlatButton ok = new() { Kind = FlatButton.Kinds.Primary };
    readonly FlatButton cancel = new();

    CodePrompt(string title, string current)
    {
        Text = title;
        info.Text = L.S("Google Translate language code, for example: de, fr, pt, sv, fi, th, he, fa, zh-TW.",
                        "Google Çeviri dil kodu, örneğin: de, fr, pt, sv, fi, th, he, fa, zh-TW.");
        input.Box.Text = current;
        ok.Text = L.S("OK", "Tamam");
        cancel.Text = L.S("Cancel", "İptal");
        foreach (var c in new Control[] { info, input, error, ok, cancel }) { c.BackColor = Theme.Card; Controls.Add(c); }
        ok.Click += (_, _) =>
        {
            if (Languages.IsValidCode(input.Box.Text.Trim())) { DialogResult = DialogResult.OK; Close(); }
            else error.Text = L.S("That does not look like a language code.", "Bu bir dil koduna benzemiyor.");
        };
        cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        input.Box.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; ok.PerformClick(); }
            if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; cancel.PerformClick(); }
        };
        DoLayout();
        DpiChanged += (_, _) => DoLayout();
        Shown += (_, _) => { input.Box.Focus(); input.Box.SelectAll(); };
    }

    void DoLayout()
    {
        int pad = Px(20), w = Px(380);
        ClientSize = new Size(w + 2 * pad, Px(212));
        info.SetBounds(pad, pad, w, Px(40));
        input.SetBounds(pad, pad + Px(48), w, Px(36));
        error.SetBounds(pad, pad + Px(88), w, Px(20));
        int bw = Px(100), bh = Px(34);
        cancel.SetBounds(pad + w - bw, ClientSize.Height - pad - bh, bw, bh);
        ok.SetBounds(cancel.Left - Px(8) - bw, cancel.Top, bw, bh);
    }

    public static string? Ask(string title, string current)
    {
        using var form = new CodePrompt(title, current);
        return form.ShowDialog() == DialogResult.OK ? form.input.Box.Text.Trim() : null;
    }
}

// Short message with an OK button.
sealed class InfoDialog : ThemedDialog
{
    readonly Caption text = new() { Wrap = true, Dim = false, TextSize = 14 };
    readonly FlatButton ok = new() { Kind = FlatButton.Kinds.Primary };

    InfoDialog(string title, string message)
    {
        Text = title;
        text.Text = message;
        ok.Text = L.S("OK", "Tamam");
        foreach (var c in new Control[] { text, ok }) { c.BackColor = Theme.Card; Controls.Add(c); }
        ok.Click += (_, _) => Close();
        KeyPreview = true;
        KeyDown += (_, e) => { if (e.KeyCode is Keys.Escape or Keys.Enter) Close(); };
        DoLayout();
        DpiChanged += (_, _) => DoLayout();
        Shown += (_, _) => ok.Focus();
    }

    void DoLayout()
    {
        int pad = Px(22), w = Px(420);
        var size = TextRenderer.MeasureText(text.Text, Theme.F(14 * Sc), new Size(w, 0), TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);
        text.SetBounds(pad, pad, w, size.Height + Px(4));
        ok.SetBounds(pad + w - Px(100), text.Bottom + Px(20), Px(100), Px(34));
        ClientSize = new Size(w + 2 * pad, ok.Bottom + pad);
    }

    public static void Show(IWin32Window? owner, string title, string message)
    {
        using var d = new InfoDialog(title, message);
        if (owner != null) { d.StartPosition = FormStartPosition.CenterParent; d.ShowDialog(owner); }
        else d.ShowDialog();
    }
}

// Shows a block of text (for example the self-test report) with an OK button.
sealed class ReportDialog : ThemedDialog
{
    readonly Caption headline = new() { Dim = false, Bold = true, TextSize = 15 };
    readonly TextBox body = new() { Multiline = true, ReadOnly = true, BorderStyle = BorderStyle.None, ScrollBars = ScrollBars.Vertical, WordWrap = true };
    readonly Panel bodyFrame = new();
    readonly FlatButton ok = new() { Kind = FlatButton.Kinds.Primary };

    ReportDialog(string title, string head, Color headColor, string text)
    {
        Text = title;
        headline.Text = head;
        headline.Color = headColor;
        body.Text = text.Replace("\r\n", "\n").Replace("\n", "\r\n");
        ok.Text = L.S("OK", "Tamam");
        bodyFrame.Controls.Add(body);
        foreach (var c in new Control[] { headline, bodyFrame, ok }) Controls.Add(c);
        ok.Click += (_, _) => Close();
        AcceptButton = null;
        KeyPreview = true;
        KeyDown += (_, e) => { if (e.KeyCode is Keys.Escape or Keys.Enter) Close(); };
        DoLayout();
        DpiChanged += (_, _) => DoLayout();
        Shown += (_, _) => { ok.Focus(); body.SelectionLength = 0; };
    }

    void DoLayout()
    {
        int pad = Px(20), w = Px(640);
        ClientSize = new Size(w + 2 * pad, Px(470));
        headline.BackColor = Theme.Card;
        headline.SetBounds(pad, pad, w, Px(26));
        bodyFrame.BackColor = Theme.Input;
        bodyFrame.SetBounds(pad, pad + Px(38), w, ClientSize.Height - pad * 2 - Px(38) - Px(50));
        bodyFrame.Padding = new Padding(Px(12));
        body.BackColor = Theme.Input;
        body.ForeColor = Theme.Text;
        body.Font = Theme.Mono(13 * Sc);
        body.SetBounds(Px(12), Px(10), bodyFrame.Width - Px(16), bodyFrame.Height - Px(20));
        ok.BackColor = Theme.Card;
        ok.SetBounds(pad + w - Px(110), ClientSize.Height - pad - Px(34), Px(110), Px(34));
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (Theme.Dark) Native.SetWindowTheme(body.Handle, "DarkMode_Explorer", null);
    }

    public static void Show(IWin32Window? owner, string title, string head, Color headColor, string text)
    {
        using var d = new ReportDialog(title, head, headColor, text);
        if (owner != null) { d.StartPosition = FormStartPosition.CenterParent; d.ShowDialog(owner); }
        else d.ShowDialog();
    }
}
