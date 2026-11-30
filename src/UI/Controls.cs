using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace GameSubtitleTranslator;

// Small owner-drawn controls for the settings window. They take their colours from Theme and
// scale every size with the DPI of the monitor they are on.
abstract class UiControl : Control
{
    protected bool Hover, Pressed;

    protected UiControl()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Theme.Card;
        ForeColor = Theme.Text;
    }

    protected float Sc => Theme.ScaleFor(DeviceDpi);
    protected int Px(float v) => (int)Math.Round(v * Sc);

    protected override void OnMouseEnter(EventArgs e) { Hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { Hover = false; Pressed = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { Pressed = true; Invalidate(); } base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { Pressed = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

    protected Graphics Begin(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        return g;
    }

    protected void FocusRing(Graphics g, RectangleF r, float radius)
    {
        if (!Focused || !ShowFocusCues) return;
        using var pen = new Pen(Theme.Accent, Math.Max(1.5f, 2 * Sc));
        r.Inflate(-1, -1);
        using var path = Theme.Round(r, radius);
        g.DrawPath(pen, path);
    }

    protected static void Fill(Graphics g, RectangleF r, float radius, Color c)
    {
        using var path = Theme.Round(r, radius);
        using var b = new SolidBrush(c);
        g.FillPath(b, path);
    }

    protected static void Stroke(Graphics g, RectangleF r, float radius, Color c, float width = 1)
    {
        using var path = Theme.Round(r, radius);
        using var pen = new Pen(c, width);
        g.DrawPath(pen, path);
    }

    protected static void DrawText(Graphics g, string text, Font font, Rectangle r, Color c, TextFormatFlags flags) =>
        TextRenderer.DrawText(g, text, font, r, c, flags | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

    protected static Size Measure(Graphics g, string text, Font font) =>
        TextRenderer.MeasureText(g, text, font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
}

// A rounded panel with an icon and a title, used to group settings.
sealed class Card : Panel
{
    public string Title = "", Glyph = "";
    public Card()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Bg;
    }
    float Sc => Theme.ScaleFor(DeviceDpi);
    public int Pad => (int)Math.Round(18 * Sc);
    public int ContentTop => (int)Math.Round(56 * Sc);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.Bg);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        using (var path = Theme.Round(r, 10 * Sc))
        {
            using var b = new SolidBrush(Theme.Card);
            g.FillPath(b, path);
            using var pen = new Pen(Theme.CardBorder);
            g.DrawPath(pen, path);
        }
        int x = Pad;
        int top = (int)(17 * Sc), lineH = (int)(24 * Sc);
        if (Glyph.Length > 0)
        {
            var tile = new RectangleF(x, top - 2 * Sc, 28 * Sc, 28 * Sc);
            using (var path = Theme.Round(tile, 7 * Sc))
            using (var b = new SolidBrush(Theme.AccentSoft))
                g.FillPath(b, path);
            TextRenderer.DrawText(g, Glyph, Theme.IconFont(15 * Sc), Rectangle.Round(tile), Theme.Accent,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            x += (int)(38 * Sc);
        }
        TextRenderer.DrawText(g, Title, Theme.F(15.5f * Sc, true), new Rectangle(x, top - (int)(0 * Sc), Width - x - Pad, lineH), Theme.Text,
            TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }
}

sealed class FlatButton : UiControl
{
    public enum Kinds { Primary, Secondary, Subtle }
    public Kinds Kind = Kinds.Secondary;
    public string Glyph = "";

    public FlatButton()
    {
        TabStop = true;
        Cursor = Cursors.Hand;
    }

    public void PerformClick() => OnClick(EventArgs.Empty);

    public int PreferredWidth()
    {
        using var g = CreateGraphics();
        int w = Text.Length > 0 ? Measure(g, Text, Theme.F(13.5f * Sc, Kind == Kinds.Primary)).Width : 0;
        if (Glyph.Length > 0) w += Px(16) + (Text.Length > 0 ? Px(8) : 0);
        return w + (Text.Length > 0 ? Px(32) : Px(20));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        float radius = 6 * Sc;
        Color fill, fore, border = Color.Empty;
        switch (Kind)
        {
            case Kinds.Primary:
                fill = Pressed ? Theme.AccentPressed : Hover ? Theme.AccentHover : Theme.Accent;
                fore = Theme.OnAccent;
                break;
            case Kinds.Subtle:
                fill = Pressed ? Theme.Input : Hover ? Theme.InputHover : BackColor;
                fore = Hover ? Theme.Text : Theme.TextDim;
                break;
            default:
                fill = Pressed ? Theme.Input : Hover ? Theme.InputHover : Theme.Input;
                fore = Theme.Text;
                border = Theme.InputBorder;
                break;
        }
        if (!Enabled) { fill = Theme.Input; fore = Theme.TextFaint; border = Color.Empty; }
        Fill(g, r, radius, fill);
        if (!border.IsEmpty) Stroke(g, r, radius, border);
        var font = Theme.F(13.5f * Sc, Kind == Kinds.Primary);
        int tw = Text.Length > 0 ? Measure(g, Text, font).Width : 0;
        int iw = Glyph.Length > 0 ? Px(16) : 0, gap = iw > 0 && tw > 0 ? Px(8) : 0;
        int x = (Width - (iw + gap + tw)) / 2;
        if (iw > 0)
            DrawText(g, Glyph, Theme.IconFont(14 * Sc), new Rectangle(x, 0, iw, Height), fore, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        if (tw > 0)
            DrawText(g, Text, font, new Rectangle(x + iw + gap, 0, tw + 2, Height), fore, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
        FocusRing(g, r, radius);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Enter or Keys.Space) { OnClick(EventArgs.Empty); e.Handled = true; }
        base.OnKeyDown(e);
    }
}

sealed class ToggleSwitch : UiControl
{
    bool on;
    float pos;
    readonly System.Windows.Forms.Timer anim = new() { Interval = 15 };
    public event EventHandler? CheckedChanged;

    public ToggleSwitch()
    {
        TabStop = true;
        Cursor = Cursors.Hand;
        anim.Tick += (_, _) =>
        {
            float target = on ? 1 : 0;
            pos += Math.Sign(target - pos) * 0.2f;
            if (Math.Abs(pos - target) < 0.2f) { pos = target; anim.Stop(); }
            Invalidate();
        };
    }

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool Checked
    {
        get => on;
        set
        {
            if (on == value) return;
            on = value;
            anim.Start();
            CheckedChanged?.Invoke(this, EventArgs.Empty);
            Invalidate();
        }
    }

    public void SetSilently(bool value)
    {
        if (on == value) return;
        on = value;
        // No animation while the window is not on screen (first build, screenshots).
        if (!Visible) pos = on ? 1 : 0;
        else anim.Start();
        Invalidate();
    }

    protected override void OnClick(EventArgs e) { Checked = !Checked; base.OnClick(e); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Space) { Checked = !Checked; e.Handled = true; }
        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        float w = 44 * Sc, h = 22 * Sc;
        var r = new RectangleF(0.5f + (Width - w) / 2f, (Height - h) / 2f, w - 1, h);
        float t = pos;
        var trackOff = Theme.Input;
        var track = Theme.Mix(trackOff, Hover ? Theme.AccentHover : Theme.Accent, t);
        Fill(g, r, h / 2, track);
        if (t < 1) Stroke(g, r, h / 2, Color.FromArgb((int)(255 * (1 - t)), Theme.TextFaint), Math.Max(1, Sc));
        float d = (Hover ? 14 : 12) * Sc;
        if (Pressed) d = 15 * Sc;
        float cx = r.X + h / 2 + (r.Width - h) * t, cy = r.Y + h / 2;
        using (var b = new SolidBrush(Theme.Mix(Theme.TextDim, Theme.OnAccent, t)))
            g.FillEllipse(b, cx - d / 2, cy - d / 2, d, d);
        FocusRing(g, RectangleF.Inflate(r, 3 * Sc, 3 * Sc), h / 2 + 3 * Sc);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) anim.Dispose();
        base.Dispose(disposing);
    }
}

// Slider with its caption and current value drawn above the track.
sealed class Slider : UiControl
{
    public string Caption = "";
    public Func<int, string> Format = v => v.ToString();
    public int Minimum = 0, Maximum = 100, Step = 1;
    int value;
    bool dragging;
    public event EventHandler? ValueChanged;
    // Raised when the user releases the mouse / key (good moment to save).
    public event EventHandler? Committed;

    public Slider()
    {
        TabStop = true;
        Cursor = Cursors.Hand;
    }

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public int Value
    {
        get => value;
        set
        {
            int v = Snap(value);
            if (v == this.value) return;
            this.value = v;
            Invalidate();
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public void SetSilently(int v) { value = Snap(v); Invalidate(); }

    int Snap(int v)
    {
        v = Math.Clamp(v, Minimum, Maximum);
        if (Step > 1) v = Minimum + (int)Math.Round((v - Minimum) / (double)Step) * Step;
        return Math.Clamp(v, Minimum, Maximum);
    }

    float TrackLeft => 10 * Sc;
    float TrackRight => Width - 10 * Sc;
    float TrackY => Px(22) + (Height - Px(22)) / 2f;

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        var cap = Theme.F(13.5f * Sc);
        var valFont = Theme.F(13.5f * Sc, true);
        string val = Format(value);
        int vw = Measure(g, val, valFont).Width;
        DrawText(g, Caption, cap, new Rectangle(0, 0, Width - vw - Px(8), Px(20)), Enabled ? Theme.Text : Theme.TextFaint,
            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        DrawText(g, val, valFont, new Rectangle(Width - vw - 1, 0, vw + 1, Px(20)), Theme.TextDim, TextFormatFlags.VerticalCenter | TextFormatFlags.Right);

        float y = TrackY, th = 4 * Sc;
        float frac = Maximum > Minimum ? (value - Minimum) / (float)(Maximum - Minimum) : 0;
        float x = TrackLeft + (TrackRight - TrackLeft) * frac;
        Fill(g, new RectangleF(TrackLeft, y - th / 2, TrackRight - TrackLeft, th), th / 2, Theme.Input);
        Fill(g, new RectangleF(TrackLeft, y - th / 2, Math.Max(th, x - TrackLeft), th), th / 2, Enabled ? Theme.Accent : Theme.TextFaint);
        float outer = 20 * Sc;
        using (var b = new SolidBrush(Theme.Dark ? Theme.Raised : Color.White))
            g.FillEllipse(b, x - outer / 2, y - outer / 2, outer, outer);
        using (var pen = new Pen(Theme.InputBorder, Math.Max(1, Sc)))
            g.DrawEllipse(pen, x - outer / 2, y - outer / 2, outer, outer);
        float inner = (dragging ? 9 : Hover ? 13 : 11) * Sc;
        using (var b = new SolidBrush(Enabled ? (Hover || dragging ? Theme.AccentHover : Theme.Accent) : Theme.TextFaint))
            g.FillEllipse(b, x - inner / 2, y - inner / 2, inner, inner);
        if (Focused && ShowFocusCues)
        {
            using var pen = new Pen(Theme.Accent, 2 * Sc);
            g.DrawEllipse(pen, x - outer / 2 - 3 * Sc, y - outer / 2 - 3 * Sc, outer + 6 * Sc, outer + 6 * Sc);
        }
    }

    void SetFromX(int x)
    {
        float frac = (x - TrackLeft) / Math.Max(1, TrackRight - TrackLeft);
        Value = Minimum + (int)Math.Round(Math.Clamp(frac, 0, 1) * (Maximum - Minimum));
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        Focus();
        dragging = true;
        SetFromX(e.X);
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (dragging) SetFromX(e.X);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (!dragging) return;
        dragging = false;
        Invalidate();
        Committed?.Invoke(this, EventArgs.Empty);
    }

    protected override bool IsInputKey(Keys keyData) =>
        keyData is Keys.Left or Keys.Right or Keys.Up or Keys.Down || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        int big = Math.Max(Step, (Maximum - Minimum) / 10);
        int? next = e.KeyCode switch
        {
            Keys.Left or Keys.Down => value - Step,
            Keys.Right or Keys.Up => value + Step,
            Keys.PageDown => value - big,
            Keys.PageUp => value + big,
            Keys.Home => Minimum,
            Keys.End => Maximum,
            _ => null,
        };
        if (next is int n) { Value = n; Committed?.Invoke(this, EventArgs.Empty); e.Handled = true; }
        base.OnKeyDown(e);
    }
}

// A row of mutually exclusive options ("pill" style).
sealed class Segmented : UiControl
{
    public string[] Items = [];
    int selected;
    int hoverIndex = -1;
    public event EventHandler? SelectedIndexChanged;

    public Segmented()
    {
        TabStop = true;
        Cursor = Cursors.Hand;
    }

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public int SelectedIndex
    {
        get => selected;
        set
        {
            if (value == selected || value < 0 || value >= Items.Length) return;
            selected = value;
            Invalidate();
            SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public void SetSilently(int i) { selected = Math.Clamp(i, 0, Math.Max(0, Items.Length - 1)); Invalidate(); }

    int IndexAt(int x) => Items.Length == 0 ? -1 : Math.Clamp(x * Items.Length / Math.Max(1, Width), 0, Items.Length - 1);

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int i = IndexAt(e.X);
        if (i != hoverIndex) { hoverIndex = i; Invalidate(); }
    }

    protected override void OnMouseLeave(EventArgs e) { hoverIndex = -1; base.OnMouseLeave(e); }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button == MouseButtons.Left) SelectedIndex = IndexAt(e.X);
    }

    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Left or Keys.Right || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Left) { SelectedIndex = Math.Max(0, selected - 1); e.Handled = true; }
        if (e.KeyCode == Keys.Right) { SelectedIndex = Math.Min(Items.Length - 1, selected + 1); e.Handled = true; }
        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        float radius = 7 * Sc;
        Fill(g, r, radius, Theme.Input);
        Stroke(g, r, radius, Theme.InputBorder);
        if (Items.Length == 0) return;
        float w = (Width - 2 * 3 * Sc) / Items.Length;
        for (int i = 0; i < Items.Length; i++)
        {
            var seg = new RectangleF(3 * Sc + i * w, 3 * Sc, w, Height - 6 * Sc);
            bool sel = i == selected;
            if (sel)
            {
                Fill(g, seg, radius - 2 * Sc, Theme.Dark ? Theme.Raised : Color.White);
                if (!Theme.Dark) Stroke(g, seg, radius - 2 * Sc, Theme.InputBorder);
            }
            var color = sel ? Theme.Text : i == hoverIndex ? Theme.Text : Theme.TextDim;
            DrawText(g, Items[i], Theme.F(13 * Sc, sel), Rectangle.Round(seg), color,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
        FocusRing(g, r, radius);
    }
}

// Looks like a combo box; opens a themed menu with the entries supplied by Items.
sealed class DropDown : UiControl
{
    public sealed record Entry(string Text, object? Tag, bool Checked = false, string Detail = "", bool Separator = false, bool Enabled = true);
    public string Glyph = "", Detail = "";
    public Func<IEnumerable<Entry>>? Items;
    public event Action<object?>? Picked;
    ContextMenuStrip? open;

    public DropDown()
    {
        TabStop = true;
        Cursor = Cursors.Hand;
    }

    protected override void OnClick(EventArgs e) { base.OnClick(e); ShowMenu(); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Enter or Keys.Space or Keys.F4 || e.KeyCode == Keys.Down && e.Alt) { ShowMenu(); e.Handled = true; }
        base.OnKeyDown(e);
    }

    void ShowMenu()
    {
        if (Items == null || !Enabled) return;
        open?.Dispose();
        var menu = ThemedMenu.Create(Sc);
        foreach (var entry in Items())
        {
            if (entry.Separator) { menu.Items.Add(new ToolStripSeparator()); continue; }
            var item = new ToolStripMenuItem(entry.Text) { Checked = entry.Checked, Enabled = entry.Enabled, ShortcutKeyDisplayString = entry.Detail };
            var tag = entry.Tag;
            item.Click += (_, _) => BeginInvoke(() => Picked?.Invoke(tag));
            menu.Items.Add(item);
        }
        menu.MinimumSize = new Size(Width, 0);
        var screen = Screen.FromControl(this).WorkingArea;
        menu.MaximumSize = new Size(Math.Max(Width, Px(420)), Math.Min(screen.Height - Px(40), Px(520)));
        open = menu;
        menu.Closed += (_, _) => Invalidate();
        menu.Show(this, new Point(0, Height + Px(4)));
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        float radius = 6 * Sc;
        bool isOpen = open is { Visible: true };
        Fill(g, r, radius, Hover || isOpen ? Theme.InputHover : Theme.Input);
        Stroke(g, r, radius, Theme.InputBorder);
        int x = Px(12);
        var fore = Enabled ? Theme.Text : Theme.TextFaint;
        if (Glyph.Length > 0)
        {
            DrawText(g, Glyph, Theme.IconFont(14 * Sc), new Rectangle(x, 0, Px(16), Height), Theme.TextDim, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            x += Px(26);
        }
        int chevron = Px(30);
        var font = Theme.F(14 * Sc);
        int detailW = 0;
        if (Detail.Length > 0)
        {
            var df = Theme.F(12.5f * Sc);
            detailW = Math.Min(Measure(g, Detail, df).Width, (Width - x - chevron) / 2);
            DrawText(g, Detail, df, new Rectangle(Width - chevron - detailW, 0, detailW, Height), Theme.TextFaint,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.EndEllipsis);
            detailW += Px(10);
        }
        DrawText(g, Text, font, new Rectangle(x, 0, Width - x - chevron - detailW, Height), fore, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        DrawText(g, Theme.Glyph.ChevronDown, Theme.IconFont(11 * Sc), new Rectangle(Width - chevron, 0, chevron - Px(8), Height), Theme.TextDim,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        if (isOpen)
        {
            using var pen = new Pen(Theme.Accent, 2 * Sc);
            g.DrawLine(pen, radius, Height - 1.5f * Sc, Width - radius, Height - 1.5f * Sc);
        }
        FocusRing(g, r, radius);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) open?.Dispose();
        base.Dispose(disposing);
    }
}

// Favourite target languages as removable chips, followed by an "Add" chip.
sealed class Chips : UiControl
{
    public List<string> Codes = new();
    public string AddText = "+ Add";
    public event Action<string>? Removed;
    public event Action<Rectangle>? AddClicked;
    readonly List<(Rectangle Chip, Rectangle X, string Code)> hits = new();
    Rectangle addRect;
    Point mouse = new(-1, -1);

    public Chips() { Cursor = Cursors.Default; }

    static string Label(string code) => $"{Languages.NameOf(code)}";

    // Lays the chips out for the given width and returns the height they need.
    public int Arrange(int width)
    {
        hits.Clear();
        using var g = CreateGraphics();
        var font = Theme.F(13 * Sc);
        int h = Px(30), gap = Px(8), x = 0, y = 0;
        foreach (var code in Codes)
        {
            int tw = Measure(g, Label(code), font).Width + Measure(g, code, Theme.F(11.5f * Sc)).Width + Px(8);
            int w = Px(12) + tw + Px(8) + Px(18) + Px(6);
            if (x > 0 && x + w > width) { x = 0; y += h + gap; }
            var chip = new Rectangle(x, y, w, h);
            hits.Add((chip, new Rectangle(chip.Right - Px(26), y + (h - Px(20)) / 2, Px(20), Px(20)), code));
            x += w + gap;
        }
        int aw = Measure(g, AddText, font).Width + Px(24);
        if (x > 0 && x + aw > width) { x = 0; y += h + gap; }
        addRect = new Rectangle(x, y, aw, h);
        return y + h + 1;
    }

    protected override void OnResize(EventArgs e) { base.OnResize(e); Arrange(Width); }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        mouse = e.Location;
        bool hand = addRect.Contains(e.Location) || hits.Any(h => h.X.Contains(e.Location));
        Cursor = hand ? Cursors.Hand : Cursors.Default;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e) { mouse = new Point(-1, -1); base.OnMouseLeave(e); }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button != MouseButtons.Left) return;
        if (addRect.Contains(e.Location)) { AddClicked?.Invoke(addRect); return; }
        foreach (var h in hits)
            if (h.X.Contains(e.Location)) { Removed?.Invoke(h.Code); return; }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        var font = Theme.F(13 * Sc);
        var codeFont = Theme.F(11.5f * Sc);
        foreach (var (chip, x, code) in hits)
        {
            var r = new RectangleF(chip.X + 0.5f, chip.Y + 0.5f, chip.Width - 1, chip.Height - 1);
            Fill(g, r, chip.Height / 2f, Theme.Input);
            Stroke(g, r, chip.Height / 2f, Theme.InputBorder);
            var label = Label(code);
            int lw = Measure(g, label, font).Width;
            DrawText(g, label, font, new Rectangle(chip.X + Px(12), chip.Y, lw + 1, chip.Height), Theme.Text, TextFormatFlags.VerticalCenter);
            DrawText(g, code, codeFont, new Rectangle(chip.X + Px(12) + lw + Px(6), chip.Y, x.X - (chip.X + Px(12) + lw + Px(6)), chip.Height), Theme.TextFaint, TextFormatFlags.VerticalCenter);
            bool hx = x.Contains(mouse);
            if (hx)
            {
                using var hb = new SolidBrush(Theme.InputHover);
                g.FillEllipse(hb, x);
            }
            DrawText(g, Theme.Glyph.Close, Theme.IconFont(9 * Sc), x, hx ? Theme.Text : Theme.TextDim, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
        {
            var r = new RectangleF(addRect.X + 0.5f, addRect.Y + 0.5f, addRect.Width - 1, addRect.Height - 1);
            bool h = addRect.Contains(mouse);
            if (h) Fill(g, r, addRect.Height / 2f, Theme.AccentSoft);
            using var path = Theme.Round(r, addRect.Height / 2f);
            using var pen = new Pen(Theme.Accent, Math.Max(1, Sc)) { DashStyle = h ? DashStyle.Solid : DashStyle.Dash };
            g.DrawPath(pen, path);
            DrawText(g, AddText, font, addRect, Theme.Accent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }
}

// Read-only list of the global hotkeys, drawn as key caps.
sealed class HotkeyList : UiControl
{
    public (string[] Keys, string Text)[] Rows = [];
    public int RowHeight => Px(36);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        var keyFont = Theme.F(12 * Sc, true);
        var textFont = Theme.F(13.5f * Sc);
        int y = 0;
        foreach (var (keys, text) in Rows)
        {
            int x = 0;
            foreach (var k in keys)
            {
                int w = Math.Max(Px(26), Measure(g, k, keyFont).Width + Px(14));
                var r = new RectangleF(x + 0.5f, y + Px(5) + 0.5f, w - 1, Px(26) - 1);
                Fill(g, r, 5 * Sc, Theme.Input);
                Stroke(g, r, 5 * Sc, Theme.InputBorder);
                using (var pen = new Pen(Theme.InputBorder, 2 * Sc))
                    g.DrawLine(pen, r.X + 4 * Sc, r.Bottom - 0.5f, r.Right - 4 * Sc, r.Bottom - 0.5f);
                DrawText(g, k, keyFont, Rectangle.Round(r), Theme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                x += w + Px(4);
            }
            int tx = Math.Max(x + Px(10), Px(132));
            DrawText(g, text, textFont, new Rectangle(tx, y, Width - tx, RowHeight), Theme.TextDim, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            y += RowHeight;
        }
    }
}

// Shows an image scaled to fit, with rounded corners, or a placeholder text.
sealed class PreviewBox : UiControl
{
    Bitmap? image;
    public string Placeholder = "";
    public bool Live;

    public void SetImage(Bitmap? bmp)
    {
        var old = image;
        image = bmp;
        old?.Dispose();
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        float radius = 8 * Sc;
        // Checkerboard-like dark backdrop so letterboxing is visible but calm.
        Fill(g, r, radius, Theme.Dark ? Color.FromArgb(12, 13, 16) : Color.FromArgb(232, 234, 240));
        if (image != null && image.Width > 0 && image.Height > 0)
        {
            float s = Math.Min((Width - 2) / (float)image.Width, (Height - 2) / (float)image.Height);
            float w = image.Width * s, h = image.Height * s;
            var dst = new RectangleF((Width - w) / 2, (Height - h) / 2, w, h);
            using var path = Theme.Round(dst, Math.Min(radius, Math.Min(w, h) / 2));
            var state = g.Save();
            g.SetClip(path);
            g.InterpolationMode = InterpolationMode.HighQualityBilinear;
            g.DrawImage(image, dst);
            g.Restore(state);
        }
        else if (Placeholder.Length > 0)
        {
            DrawText(g, Placeholder, Theme.F(13 * Sc), Rectangle.Inflate(Rectangle.Round(r), -Px(16), -Px(8)), Theme.TextFaint,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
        }
        Stroke(g, r, radius, Theme.CardBorder);
        if (Live && image != null)
        {
            var font = Theme.F(11 * Sc, true);
            string t = "LIVE";
            int tw = Measure(g, t, font).Width;
            var pill = new RectangleF(Px(8), Px(8), tw + Px(22), Px(20));
            Fill(g, pill, pill.Height / 2, Color.FromArgb(200, 0, 0, 0));
            using (var b = new SolidBrush(Theme.Good)) g.FillEllipse(b, pill.X + Px(7), pill.Y + pill.Height / 2 - 3 * Sc, 6 * Sc, 6 * Sc);
            DrawText(g, t, font, new Rectangle((int)pill.X + Px(16), (int)pill.Y, tw + 2, (int)pill.Height), Color.White, TextFormatFlags.VerticalCenter);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { image?.Dispose(); image = null; }
        base.Dispose(disposing);
    }
}

// A small caption with a block of (wrapping) text under it.
sealed class TextBlock : UiControl
{
    public string Caption = "";
    public bool Emphasis;
    public string Empty = "—";

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        DrawText(g, Caption.ToUpperInvariant(), Theme.F(11 * Sc, true), new Rectangle(0, 0, Width, Px(16)), Theme.TextFaint, TextFormatFlags.VerticalCenter);
        bool empty = string.IsNullOrWhiteSpace(Text);
        var font = Theme.F((Emphasis ? 15 : 14) * Sc, Emphasis && !empty);
        DrawText(g, empty ? Empty : Text, font, new Rectangle(0, Px(20), Width, Height - Px(20)),
            empty ? Theme.TextFaint : Emphasis ? Theme.Text : Theme.TextDim,
            TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.TextBoxControl);
    }
}

// Plain text label drawn in the theme (wrapping optional).
sealed class Caption : UiControl
{
    public bool Dim = true, Wrap, Bold;
    public float TextSize = 13;
    public Color? Color;
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        var flags = Wrap ? TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl : TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine;
        DrawText(g, Text, Theme.F(TextSize * Sc, Bold), ClientRectangle, Color ?? (Dim ? Theme.TextDim : Theme.Text), flags);
    }
}

// Miniature window showing where the subtitle region is.
sealed class RegionDiagram : UiControl
{
    public double L, T, W, H;
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        float aspect = 16f / 9f;
        float h = Height - 1, w = h * aspect;
        if (w > Width - 1) { w = Width - 1; h = w / aspect; }
        var screen = new RectangleF((Width - w) / 2, (Height - h) / 2, w, h);
        Fill(g, screen, 6 * Sc, Theme.Dark ? Color.FromArgb(14, 15, 19) : Color.FromArgb(228, 231, 238));
        // A calm "scene" hint: horizon and two soft hills.
        using (var path = new GraphicsPath())
        {
            path.AddBezier(screen.X, screen.Y + h * 0.62f, screen.X + w * 0.3f, screen.Y + h * 0.45f, screen.X + w * 0.55f, screen.Y + h * 0.7f, screen.Right, screen.Y + h * 0.55f);
            path.AddLine(screen.Right, screen.Y + h * 0.55f, screen.Right, screen.Bottom);
            path.AddLine(screen.Right, screen.Bottom, screen.X, screen.Bottom);
            path.CloseFigure();
            var state = g.Save();
            using var clip = Theme.Round(screen, 6 * Sc);
            g.SetClip(clip);
            using var b = new SolidBrush(Theme.Dark ? Color.FromArgb(24, 26, 33) : Color.FromArgb(214, 218, 228));
            g.FillPath(b, path);
            g.Restore(state);
        }
        Stroke(g, screen, 6 * Sc, Theme.InputBorder);
        var reg = new RectangleF(screen.X + (float)(L * w), screen.Y + (float)(T * h), (float)(W * w), (float)(H * h));
        using (var b = new SolidBrush(Color.FromArgb(70, Theme.Accent))) g.FillRectangle(b, reg);
        using (var pen = new Pen(Theme.Accent, 1.5f * Sc)) g.DrawRectangle(pen, reg.X, reg.Y, reg.Width, reg.Height);
        // Two "subtitle lines" inside the region.
        float lw = reg.Width * 0.6f, lh = Math.Max(2, 3 * Sc);
        using (var b = new SolidBrush(Color.FromArgb(220, Theme.Dark ? Color.White : Color.FromArgb(40, 44, 60))))
        {
            g.FillRectangle(b, reg.X + (reg.Width - lw) / 2, reg.Y + reg.Height * 0.38f - lh / 2, lw, lh);
            g.FillRectangle(b, reg.X + (reg.Width - lw * 0.7f) / 2, reg.Y + reg.Height * 0.64f - lh / 2, lw * 0.7f, lh);
        }
    }
}

// Preset colours for the translation box plus a "custom" swatch.
sealed class ColorSwatches : UiControl
{
    public static readonly Color[] Presets =
    [
        Color.FromArgb(0, 0, 0), Color.FromArgb(28, 30, 38), Color.FromArgb(18, 32, 64), Color.FromArgb(14, 52, 44),
        Color.FromArgb(56, 22, 64), Color.FromArgb(72, 24, 24), Color.FromArgb(90, 90, 96),
    ];
    public Color Value = Color.Black;
    public event Action<Color>? Picked;
    public event Action? CustomClicked;
    int hover = -1;

    public ColorSwatches() { Cursor = Cursors.Hand; }

    Rectangle SwatchRect(int i)
    {
        int d = Px(26), gap = Px(8);
        return new Rectangle(i * (d + gap) + Px(3), (Height - d) / 2, d, d);
    }

    int HitTest(Point p)
    {
        for (int i = 0; i <= Presets.Length; i++)
            if (Rectangle.Inflate(SwatchRect(i), Px(3), Px(3)).Contains(p)) return i;
        return -1;
    }

    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); int h = HitTest(e.Location); if (h != hover) { hover = h; Invalidate(); } }
    protected override void OnMouseLeave(EventArgs e) { hover = -1; base.OnMouseLeave(e); }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        int i = HitTest(e.Location);
        if (i < 0) return;
        if (i == Presets.Length) CustomClicked?.Invoke();
        else Picked?.Invoke(Presets[i]);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        bool custom = !Presets.Any(p => p.ToArgb() == Value.ToArgb());
        for (int i = 0; i <= Presets.Length; i++)
        {
            var r = SwatchRect(i);
            bool isCustom = i == Presets.Length;
            var c = isCustom ? (custom ? Value : Theme.Input) : Presets[i];
            bool sel = isCustom ? custom : Presets[i].ToArgb() == Value.ToArgb();
            using (var b = new SolidBrush(c)) g.FillEllipse(b, r);
            using (var pen = new Pen(Theme.InputBorder, Math.Max(1, Sc))) g.DrawEllipse(pen, r);
            if (isCustom && !custom)
                DrawText(g, Theme.Glyph.Add, Theme.IconFont(11 * Sc), r, Theme.TextDim, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            if (sel || i == hover)
            {
                var ring = RectangleF.Inflate(r, 3 * Sc, 3 * Sc);
                using var pen = new Pen(sel ? Theme.Accent : Theme.TextFaint, 2 * Sc);
                g.DrawEllipse(pen, ring);
            }
        }
    }
}

// Sample of the translation box on a stand-in game scene, using the current settings.
sealed class OverlaySample : UiControl
{
    public Settings? Settings;
    public string Sample = "";

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        float radius = 8 * Sc;
        using (var path = Theme.Round(r, radius))
        {
            using var sky = new LinearGradientBrush(new RectangleF(0, 0, Width, Height), Color.FromArgb(96, 132, 170), Color.FromArgb(210, 168, 120), 90f);
            g.FillPath(sky, path);
            var state = g.Save();
            g.SetClip(path);
            using (var hill = new GraphicsPath())
            {
                hill.AddBezier(0, Height * 0.65f, Width * 0.3f, Height * 0.4f, Width * 0.6f, Height * 0.85f, Width, Height * 0.55f);
                hill.AddLine(Width, Height * 0.55f, Width, Height);
                hill.AddLine(Width, Height, 0, Height);
                hill.CloseFigure();
                using var b = new SolidBrush(Color.FromArgb(58, 78, 62));
                g.FillPath(b, hill);
            }
            if (Settings != null && Sample.Length > 0)
            {
                // Real size if it fits, otherwise scaled down so the box stays on one line and inside the card.
                // Rendered without a wrap width, then shrunk by the ratio that makes it fit.
                float dpi = DeviceDpi * Theme.ScaleFor(96);
                int availW = Width - Px(24), availH = Height - Px(16);
                Bitmap? bmp = null;
                for (int i = 0; i < 5; i++)
                {
                    bmp?.Dispose();
                    bmp = OverlayRenderer.Render(Settings, Sample, 100000, dpi);
                    if (bmp.Width <= availW && bmp.Height <= availH) break;
                    float ratio = Math.Min(availW / (float)bmp.Width, availH / (float)bmp.Height);
                    dpi *= Math.Clamp(ratio * 0.97f, 0.2f, 0.97f);
                }
                if (bmp != null)
                {
                    var ia = new System.Drawing.Imaging.ImageAttributes();
                    var cm = new System.Drawing.Imaging.ColorMatrix { Matrix33 = (float)Math.Clamp(Settings.OverlayOpacity, 0.2, 1) };
                    ia.SetColorMatrix(cm);
                    int x = (Width - bmp.Width) / 2;
                    int y = Settings.OverlayPosition == "Above" ? Px(8) : Height - bmp.Height - Px(10);
                    g.DrawImage(bmp, new Rectangle(x, y, bmp.Width, bmp.Height), 0, 0, bmp.Width, bmp.Height, GraphicsUnit.Pixel, ia);
                    ia.Dispose();
                    bmp.Dispose();
                }
            }
            g.Restore(state);
        }
        Stroke(g, r, radius, Theme.CardBorder);
    }
}

// The bar at the top of the window: app tile, title, status line; child controls sit on the right.
sealed class HeaderBar : Panel
{
    public string Title = "", Status = "";
    public Color StatusColor = Color.Gray;

    public HeaderBar()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Header;
    }

    float Sc => Theme.ScaleFor(DeviceDpi);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.Header);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        int pad = (int)(24 * Sc), tile = (int)(40 * Sc);
        int ty = (Height - tile) / 2;
        using (var icon = AppIcon.Bitmap(tile)) g.DrawImage(icon, pad, ty, tile, tile);
        int x = pad + tile + (int)(14 * Sc);
        TextRenderer.DrawText(g, Title, Theme.F(18 * Sc, true), new Rectangle(x, ty - (int)(3 * Sc), Width / 2, (int)(26 * Sc)), Theme.Text,
            TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        float dot = 8 * Sc;
        int sy = ty + (int)(24 * Sc);
        using (var b = new SolidBrush(StatusColor)) g.FillEllipse(b, x, sy + (18 * Sc - dot) / 2, dot, dot);
        TextRenderer.DrawText(g, Status, Theme.F(13 * Sc), new Rectangle(x + (int)(14 * Sc), sy, Width / 2, (int)(18 * Sc)), Theme.TextDim,
            TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        using var pen = new Pen(Theme.CardBorder);
        g.DrawLine(pen, 0, Height - 1, Width, Height - 1);
    }
}

// Rounded "pill" with a short text (the active language pair).
sealed class Pill : UiControl
{
    public string Glyph = "";
    public int PreferredWidth()
    {
        using var g = CreateGraphics();
        return Measure(g, Text, Theme.F(13.5f * Sc, true)).Width + Px(28) + (Glyph.Length > 0 ? Px(22) : 0);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        Fill(g, r, Height / 2f, Theme.AccentSoft);
        int x = Px(14);
        if (Glyph.Length > 0)
        {
            DrawText(g, Glyph, Theme.IconFont(13 * Sc), new Rectangle(x, 0, Px(16), Height), Theme.Accent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            x += Px(22);
        }
        DrawText(g, Text, Theme.F(13.5f * Sc, true), new Rectangle(x, 0, Width - x - Px(10), Height), Theme.Dark ? Theme.Text : Theme.Accent, TextFormatFlags.VerticalCenter);
    }
}

// Clickable text link.
sealed class Link : UiControl
{
    public string Url = "";
    public Link() { Cursor = Cursors.Hand; TabStop = true; }
    public int PreferredWidth()
    {
        using var g = CreateGraphics();
        return Measure(g, Text, Theme.F(13 * Sc)).Width + 2;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        var font = Theme.F(13 * Sc);
        DrawText(g, Text, font, ClientRectangle, Hover ? Theme.AccentHover : Theme.Accent, TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        if (Hover)
        {
            int w = Measure(g, Text, font).Width;
            using var pen = new Pen(Theme.AccentHover, Math.Max(1, Sc));
            g.DrawLine(pen, 0, Height / 2 + Px(9), w, Height / 2 + Px(9));
        }
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, ClientRectangle);
    }
    protected override void OnClick(EventArgs e) { base.OnClick(e); if (Url.Length > 0) Program.OpenUrl(Url); }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter) { OnClick(EventArgs.Empty); e.Handled = true; }
        base.OnKeyDown(e);
    }
}

// Rounded text box (a borderless TextBox inside a painted frame).
sealed class InputBox : UiControl
{
    public readonly TextBox Box = new() { BorderStyle = BorderStyle.None };
    public InputBox()
    {
        Controls.Add(Box);
        Box.GotFocus += (_, _) => Invalidate();
        Box.LostFocus += (_, _) => Invalidate();
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        Box.Font = Theme.F(14 * Sc);
        Box.BackColor = Theme.Input;
        Box.ForeColor = Theme.Text;
        Box.SetBounds(Px(12), (Height - Box.PreferredHeight) / 2, Width - Px(24), Box.PreferredHeight);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        Fill(g, r, 6 * Sc, Theme.Input);
        Stroke(g, r, 6 * Sc, Theme.InputBorder);
        if (Box.Focused)
        {
            using var pen = new Pen(Theme.Accent, 2 * Sc);
            g.DrawLine(pen, 6 * Sc, Height - 1.5f * Sc, Width - 6 * Sc, Height - 1.5f * Sc);
        }
    }
}
