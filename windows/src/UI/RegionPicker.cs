using System.Drawing.Drawing2D;

namespace GameSubtitleTranslator;

// Full-window overlay over the target window: shows a frozen, dimmed snapshot of it and lets the
// user draw / move / resize the subtitle rectangle. Enter or "Save" confirms, Esc cancels.
sealed class RegionPicker : Form
{
    readonly Bitmap snapshot;
    RectangleF sel; // in client pixels
    enum Drag { None, New, Move, N, S, E, W, NE, NW, SE, SW }
    Drag drag;
    PointF dragStart;
    RectangleF dragOrigin;
    Rectangle saveRect, cancelRect, barRect;
    int hoverButton; // 1 = save, 2 = cancel

    public double RLeft, RTop, RWidth, RHeight;

    float Sc => Theme.ScaleFor(DeviceDpi);
    int Px(float v) => (int)Math.Round(v * Sc);

    public RegionPicker(Bitmap snapshot, Rectangle bounds, double left, double top, double width, double height)
    {
        this.snapshot = snapshot;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        KeyPreview = true;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Color.Black;
        DoubleBuffered = true;
        Bounds = bounds;
        Text = L.S("Pick the subtitle region", "Altyazı alanını seçin");
        sel = new RectangleF((float)(left * bounds.Width), (float)(top * bounds.Height), (float)(width * bounds.Width), (float)(height * bounds.Height));
        Shown += (_, _) => { Activate(); Native.SetForegroundWindow(Handle); };
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        // The form was positioned in physical pixels; make sure it covers the window exactly.
        SetBounds(Bounds.X, Bounds.Y, Bounds.Width, Bounds.Height);
    }

    bool Commit()
    {
        var s = Normalized(sel);
        if (s.Width < 8 || s.Height < 8) return false;
        RLeft = Math.Round(s.X / ClientSize.Width, 4);
        RTop = Math.Round(s.Y / ClientSize.Height, 4);
        RWidth = Math.Round(s.Width / ClientSize.Width, 4);
        RHeight = Math.Round(s.Height / ClientSize.Height, 4);
        DialogResult = DialogResult.OK;
        Close();
        return true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); }
        else if (e.KeyCode == Keys.Enter) Commit();
        else
        {
            // Arrow keys nudge the rectangle (Shift = resize).
            float step = e.Control ? 10 : 1;
            float dx = e.KeyCode == Keys.Left ? -step : e.KeyCode == Keys.Right ? step : 0;
            float dy = e.KeyCode == Keys.Up ? -step : e.KeyCode == Keys.Down ? step : 0;
            if (dx != 0 || dy != 0)
            {
                sel = e.Shift ? new RectangleF(sel.X, sel.Y, Math.Max(8, sel.Width + dx), Math.Max(8, sel.Height + dy))
                              : new RectangleF(sel.X + dx, sel.Y + dy, sel.Width, sel.Height);
                sel = Clamp(sel);
                Invalidate();
                e.Handled = true;
            }
        }
        base.OnKeyDown(e);
    }

    static RectangleF Normalized(RectangleF r) => RectangleF.FromLTRB(Math.Min(r.Left, r.Right), Math.Min(r.Top, r.Bottom), Math.Max(r.Left, r.Right), Math.Max(r.Top, r.Bottom));

    RectangleF Clamp(RectangleF r)
    {
        r = Normalized(r);
        float w = Math.Min(r.Width, ClientSize.Width), h = Math.Min(r.Height, ClientSize.Height);
        float x = Math.Clamp(r.X, 0, ClientSize.Width - w), y = Math.Clamp(r.Y, 0, ClientSize.Height - h);
        return new RectangleF(x, y, w, h);
    }

    IEnumerable<(Drag Kind, RectangleF Box)> Handles()
    {
        var s = Normalized(sel);
        float h = Px(12);
        float mx = s.X + s.Width / 2, my = s.Y + s.Height / 2;
        RectangleF At(float x, float y) => new(x - h / 2, y - h / 2, h, h);
        yield return (Drag.NW, At(s.Left, s.Top));
        yield return (Drag.N, At(mx, s.Top));
        yield return (Drag.NE, At(s.Right, s.Top));
        yield return (Drag.E, At(s.Right, my));
        yield return (Drag.SE, At(s.Right, s.Bottom));
        yield return (Drag.S, At(mx, s.Bottom));
        yield return (Drag.SW, At(s.Left, s.Bottom));
        yield return (Drag.W, At(s.Left, my));
    }

    Drag HitTest(Point p)
    {
        foreach (var (kind, box) in Handles())
            if (RectangleF.Inflate(box, Px(4), Px(4)).Contains(p)) return kind;
        var s = Normalized(sel);
        float edge = Px(6);
        if (Math.Abs(p.Y - s.Top) < edge && p.X > s.Left && p.X < s.Right) return Drag.N;
        if (Math.Abs(p.Y - s.Bottom) < edge && p.X > s.Left && p.X < s.Right) return Drag.S;
        if (Math.Abs(p.X - s.Left) < edge && p.Y > s.Top && p.Y < s.Bottom) return Drag.W;
        if (Math.Abs(p.X - s.Right) < edge && p.Y > s.Top && p.Y < s.Bottom) return Drag.E;
        if (s.Contains(p)) return Drag.Move;
        return Drag.New;
    }

    static Cursor CursorFor(Drag d) => d switch
    {
        Drag.N or Drag.S => Cursors.SizeNS,
        Drag.E or Drag.W => Cursors.SizeWE,
        Drag.NE or Drag.SW => Cursors.SizeNESW,
        Drag.NW or Drag.SE => Cursors.SizeNWSE,
        Drag.Move => Cursors.SizeAll,
        _ => Cursors.Cross,
    };

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        if (saveRect.Contains(e.Location)) { Commit(); return; }
        if (cancelRect.Contains(e.Location)) { DialogResult = DialogResult.Cancel; Close(); return; }
        if (barRect.Contains(e.Location)) return;
        drag = HitTest(e.Location);
        dragStart = e.Location;
        dragOrigin = Normalized(sel);
        if (drag == Drag.New) sel = new RectangleF(e.X, e.Y, 0, 0);
        Capture = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int hb = saveRect.Contains(e.Location) ? 1 : cancelRect.Contains(e.Location) ? 2 : 0;
        if (hb != hoverButton) { hoverButton = hb; Invalidate(barRect); }
        if (drag == Drag.None)
        {
            Cursor = hb != 0 ? Cursors.Hand : barRect.Contains(e.Location) ? Cursors.Default : CursorFor(HitTest(e.Location));
            return;
        }
        float x = Math.Clamp(e.X, 0, ClientSize.Width), y = Math.Clamp(e.Y, 0, ClientSize.Height);
        float dx = x - dragStart.X, dy = y - dragStart.Y;
        var o = dragOrigin;
        float l = o.Left, t = o.Top, r = o.Right, b = o.Bottom;
        switch (drag)
        {
            case Drag.New: sel = RectangleF.FromLTRB(Math.Min(dragStart.X, x), Math.Min(dragStart.Y, y), Math.Max(dragStart.X, x), Math.Max(dragStart.Y, y)); break;
            case Drag.Move: sel = Clamp(new RectangleF(o.X + dx, o.Y + dy, o.Width, o.Height)); break;
            default:
                if (drag is Drag.N or Drag.NE or Drag.NW) t = Math.Min(b - 8, t + dy);
                if (drag is Drag.S or Drag.SE or Drag.SW) b = Math.Max(t + 8, b + dy);
                if (drag is Drag.W or Drag.NW or Drag.SW) l = Math.Min(r - 8, l + dx);
                if (drag is Drag.E or Drag.NE or Drag.SE) r = Math.Max(l + 8, r + dx);
                sel = Clamp(RectangleF.FromLTRB(l, t, r, b));
                break;
        }
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (drag == Drag.None) return;
        // A plain click (no real rectangle drawn) keeps the previous selection.
        if (drag == Drag.New && (Math.Abs(sel.Width) < 8 || Math.Abs(sel.Height) < 8)) sel = dragOrigin;
        drag = Drag.None;
        Capture = false;
        sel = Clamp(sel);
        Invalidate();
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        if (Normalized(sel).Contains(e.Location)) Commit();
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }

    // Used by --render-screenshots: paints the picker into a bitmap without showing it.
    public Bitmap Snapshot()
    {
        var bmp = new Bitmap(ClientSize.Width, ClientSize.Height, System.Drawing.Imaging.PixelFormat.Format32bppRgb);
        using var g = Graphics.FromImage(bmp);
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        using var e = new PaintEventArgs(g, new Rectangle(Point.Empty, ClientSize));
        OnPaint(e);
        return bmp;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.DrawImage(snapshot, new Rectangle(0, 0, ClientSize.Width, ClientSize.Height));
        var s = Normalized(sel);
        using (var region = new Region(ClientRectangle))
        {
            region.Exclude(s);
            using var dim = new SolidBrush(Color.FromArgb(150, 8, 10, 18));
            g.FillRegion(dim, region);
        }
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var pen = new Pen(Theme.Accent, Math.Max(2, 2 * Sc)))
            g.DrawRectangle(pen, s.X, s.Y, s.Width, s.Height);
        foreach (var (_, box) in Handles())
        {
            using var b = new SolidBrush(Color.White);
            g.FillEllipse(b, box);
            using var pen = new Pen(Theme.Accent, Math.Max(1.5f, 2 * Sc));
            g.DrawEllipse(pen, box);
        }
        // Size / position label.
        if (s.Width > 0 && s.Height > 0)
        {
            var culture = L.Tr ? System.Globalization.CultureInfo.GetCultureInfo("tr-TR") : System.Globalization.CultureInfo.InvariantCulture;
            string info = string.Format(culture, "{0} × {1}   ·   {2:P0}, {3:P0}", (int)s.Width, (int)s.Height, s.X / ClientSize.Width, s.Y / ClientSize.Height);
            var font = Theme.F(12.5f * Sc, true);
            var size = TextRenderer.MeasureText(info, font);
            float ly = s.Y - size.Height - Px(14) < 0 ? s.Bottom + Px(10) : s.Y - size.Height - Px(14);
            var lr = new RectangleF(s.X, ly, size.Width + Px(12), size.Height + Px(6));
            using (var path = Theme.Round(lr, 6 * Sc))
            using (var b = new SolidBrush(Theme.Accent))
                g.FillPath(b, path);
            TextRenderer.DrawText(g, info, font, Rectangle.Round(lr), Theme.OnAccent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
        DrawBar(g);
    }

    void DrawBar(Graphics g)
    {
        string hint = L.S("Drag to draw the subtitle area · drag the handles to resize · Enter = save · Esc = cancel",
                          "Altyazı alanını sürükleyerek çizin · tutamaçlarla boyutlandırın · Enter = kaydet · Esc = iptal");
        string save = L.S("Save", "Kaydet"), cancel = L.S("Cancel", "İptal");
        var font = Theme.F(13.5f * Sc);
        var bfont = Theme.F(13.5f * Sc, true);
        var hs = TextRenderer.MeasureText(hint, font);
        int bw = Math.Max(Px(84), TextRenderer.MeasureText(save, bfont).Width + Px(28));
        int cw = Math.Max(Px(84), TextRenderer.MeasureText(cancel, font).Width + Px(28));
        int h = Px(52), pad = Px(10);
        int w = Px(18) + hs.Width + Px(18) + cw + Px(8) + bw + pad;
        w = Math.Min(w, ClientSize.Width - Px(20));
        int x = (ClientSize.Width - w) / 2, y = Px(16);
        barRect = new Rectangle(x, y, w, h);
        using (var path = Theme.Round(barRect, 12 * Sc))
        {
            using var b = new SolidBrush(Color.FromArgb(240, Theme.Card));
            g.FillPath(b, path);
            using var pen = new Pen(Theme.CardBorder);
            g.DrawPath(pen, path);
        }
        saveRect = new Rectangle(barRect.Right - pad - bw, y + (h - Px(34)) / 2, bw, Px(34));
        cancelRect = new Rectangle(saveRect.Left - Px(8) - cw, saveRect.Top, cw, Px(34));
        TextRenderer.DrawText(g, hint, font, new Rectangle(x + Px(18), y, cancelRect.Left - x - Px(28), h), Theme.Text,
            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        using (var path = Theme.Round(cancelRect, 6 * Sc))
        using (var b = new SolidBrush(hoverButton == 2 ? Theme.InputHover : Theme.Input))
            g.FillPath(b, path);
        TextRenderer.DrawText(g, cancel, font, cancelRect, Theme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        using (var path = Theme.Round(saveRect, 6 * Sc))
        using (var b = new SolidBrush(hoverButton == 1 ? Theme.AccentHover : Theme.Accent))
            g.FillPath(b, path);
        TextRenderer.DrawText(g, save, bfont, saveRect, Theme.OnAccent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }
}
