using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using Microsoft.Win32;

namespace GameSubtitleTranslator;

// Interface language (English / Türkçe). Every visible string goes through S(english, turkish).
static class L
{
    public static bool Tr { get; private set; }
    public static string S(string en, string tr) => Tr ? tr : en;

    public static void Init(Settings s) => Tr = s.UiLanguage switch
    {
        "tr" => true,
        "en" => false,
        _ => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "tr",
    };
}

// Colours, fonts and drawing helpers shared by the settings window and its controls.
static class Theme
{
    public static bool Dark { get; private set; } = true;
    public static Color Bg, Header, Card, CardBorder, Input, InputHover, InputBorder, Raised, Text, TextDim, TextFaint,
        Accent, AccentHover, AccentPressed, OnAccent, AccentSoft, Good, Warn, Bad, Menu;

    public static readonly string UiFamily, UiFamilySemibold, IconFamily, MonoFamily;

    // Optional extra scale factor (GST_UI_SCALE=1.5) to check the layout at other DPI settings.
    static readonly float ExtraScale = 1f;

    static Theme()
    {
        var names = new HashSet<string>(new InstalledFontCollection().Families.Select(f => f.Name), StringComparer.OrdinalIgnoreCase);
        bool variable = names.Contains("Segoe UI Variable Text") && names.Contains("Segoe UI Variable Text Semibold");
        UiFamily = variable ? "Segoe UI Variable Text" : "Segoe UI";
        UiFamilySemibold = variable ? "Segoe UI Variable Text Semibold" : "Segoe UI Semibold";
        IconFamily = names.Contains("Segoe Fluent Icons") ? "Segoe Fluent Icons" : "Segoe MDL2 Assets";
        MonoFamily = names.Contains("Cascadia Mono") ? "Cascadia Mono" : "Consolas";
        if (float.TryParse(Environment.GetEnvironmentVariable("GST_UI_SCALE"), NumberStyles.Float, CultureInfo.InvariantCulture, out var f) && f is >= 0.5f and <= 4f)
            ExtraScale = f;
        Apply("Dark");
    }

    public static float ScaleFor(int dpi) => dpi / 96f * ExtraScale;

    public static float SystemScale()
    {
        using var g = Graphics.FromHwnd(IntPtr.Zero);
        return g.DpiX / 96f * ExtraScale;
    }

    public static bool SystemUsesLight()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int v && v == 1;
        }
        catch { return false; }
    }

    public static void Apply(string mode)
    {
        Dark = mode switch
        {
            "Light" => false,
            "System" => !SystemUsesLight(),
            _ => true,
        };
        if (Dark)
        {
            Bg = C(0x111216); Header = C(0x17181D); Card = C(0x1C1D23); CardBorder = C(0x2A2C34);
            Input = C(0x26272F); InputHover = C(0x2F3039); InputBorder = C(0x363843); Raised = C(0x3A3C48);
            Text = C(0xECEDF2); TextDim = C(0xA2A4B1); TextFaint = C(0x6C6F7C);
            Accent = C(0x7B8CFF); AccentHover = C(0x8E9DFF); AccentPressed = C(0x6676E8); OnAccent = C(0x0E1030);
            AccentSoft = Color.FromArgb(46, 50, 84);
            Good = C(0x41D18F); Warn = C(0xF2B84B); Bad = C(0xFF6B6B); Menu = C(0x22232A);
        }
        else
        {
            Bg = C(0xF2F3F7); Header = C(0xFBFBFD); Card = C(0xFFFFFF); CardBorder = C(0xE1E3EA);
            Input = C(0xF1F2F6); InputHover = C(0xE7E9EF); InputBorder = C(0xD9DCE4); Raised = C(0xFFFFFF);
            Text = C(0x1A1B22); TextDim = C(0x5F6270); TextFaint = C(0x9A9DA9);
            Accent = C(0x4257F5); AccentHover = C(0x5468FF); AccentPressed = C(0x3546D6); OnAccent = C(0xFFFFFF);
            AccentSoft = C(0xE6E9FF);
            Good = C(0x16A866); Warn = C(0xC98A0B); Bad = C(0xD93C3C); Menu = C(0xFFFFFF);
        }
        foreach (var f in fonts.Values) f.Dispose();
        fonts.Clear();
    }

    static Color C(int rgb) => Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);

    static readonly Dictionary<(string, int), Font> fonts = new();

    static Font Get(string family, float px)
    {
        int key = (int)Math.Round(px * 4);
        if (!fonts.TryGetValue((family, key), out var f))
        {
            f = new Font(family, key / 4f, FontStyle.Regular, GraphicsUnit.Pixel);
            fonts[(family, key)] = f;
        }
        return f;
    }

    public static Font F(float px, bool semibold = false) => Get(semibold ? UiFamilySemibold : UiFamily, px);
    public static Font IconFont(float px) => Get(IconFamily, px);
    public static Font Mono(float px) => Get(MonoFamily, px);

    public static GraphicsPath Round(RectangleF r, float radius) => OverlayRenderer.RoundRect(r, radius);

    public static Color Mix(Color a, Color b, float t)
    {
        t = Math.Clamp(t, 0, 1);
        return Color.FromArgb(255, (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
    }

    // Glyphs of the Segoe Fluent Icons / MDL2 Assets font.
    public static class Glyph
    {
        public const string Download = "", Sync = "";
        public const string Translate = "", Globe = "", Window = "", Region = "", Eye = "",
            Palette = "", Brightness = "", Keyboard = "", Refresh = "", Open = "",
            Test = "", Add = "", Close = "", Check = "", ChevronDown = "", Star = "",
            Undo = "", History = "", Info = "", Timer = "", Swap = "", Moon = "",
            Sun = "", Crop = "", Code = "";
    }
}

// The app icon (a "translate" glyph on an accent tile), drawn at runtime.
static class AppIcon
{
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);

    public static Bitmap Bitmap(int size)
    {
        var bmp = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.Clear(Color.Transparent);
        using (var path = Theme.Round(new RectangleF(0, 0, size, size), size * 0.24f))
        using (var brush = new LinearGradientBrush(new Rectangle(0, 0, size, size), Color.FromArgb(124, 142, 255), Color.FromArgb(88, 96, 232), 45f))
            g.FillPath(brush, path);
        using var font = new Font(Theme.IconFamily, size * 0.62f, FontStyle.Regular, GraphicsUnit.Pixel);
        using var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(Theme.Glyph.Translate, font, Brushes.White, new RectangleF(0, size * 0.04f, size, size), fmt);
        return bmp;
    }

    public static Icon Create(int size)
    {
        using var bmp = Bitmap(size);
        var h = bmp.GetHicon();
        try { return (Icon)System.Drawing.Icon.FromHandle(h).Clone(); }
        finally { DestroyIcon(h); }
    }
}

// Context menus (tray menu, drop-downs) in the current theme.
static class ThemedMenu
{
    public static ContextMenuStrip Create(float scale)
    {
        var menu = new ContextMenuStrip
        {
            Renderer = new MenuRenderer(),
            Font = Theme.F(14 * scale),
            ShowImageMargin = false,
            ShowCheckMargin = true,
            BackColor = Theme.Menu,
            ForeColor = Theme.Text,
            Padding = new Padding(0, (int)(4 * scale), 0, (int)(4 * scale)),
        };
        menu.ItemAdded += (_, e) => Style(e.Item!, scale);
        menu.Opened += (_, _) => Native.RoundCorners(menu.Handle, small: true, Theme.CardBorder);
        return menu;
    }

    static void Style(ToolStripItem item, float scale)
    {
        item.ForeColor = Theme.Text;
        if (item is ToolStripMenuItem mi)
        {
            mi.Padding = new Padding(0, (int)(4 * scale), 0, (int)(4 * scale));
            if (!mi.HasDropDownItems) return;
            mi.DropDown.BackColor = Theme.Menu;
            if (mi.DropDown is ToolStripDropDownMenu dd)
            {
                dd.Renderer = new MenuRenderer();
                dd.ShowImageMargin = false;
                dd.ShowCheckMargin = true;
                dd.Font = Theme.F(14 * scale);
                dd.Padding = new Padding(0, (int)(4 * scale), 0, (int)(4 * scale));
                dd.Opened += (_, _) => Native.RoundCorners(dd.Handle, small: true, Theme.CardBorder);
            }
            foreach (ToolStripItem child in mi.DropDownItems) Style(child, scale);
            mi.DropDown.ItemAdded += (_, e) => Style(e.Item!, scale);
        }
    }

    sealed class MenuRenderer : ToolStripProfessionalRenderer
    {
        public MenuRenderer() : base(new Colors()) => RoundedEdges = false;

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) => e.Graphics.Clear(Theme.Menu);

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using var pen = new Pen(Theme.CardBorder);
            e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        }

        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected || !e.Item.Enabled) return;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = e.Item.Height / 30f;
            var r = new RectangleF(4 * s, 1, e.Item.Width - 8 * s, e.Item.Height - 2);
            using var path = Theme.Round(r, 5 * s);
            using var b = new SolidBrush(Theme.InputHover);
            g.FillPath(b, path);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            bool shortcut = e.Item is ToolStripMenuItem mi && mi.ShortcutKeyDisplayString is { Length: > 0 } sk && e.Text == sk;
            e.TextColor = !e.Item.Enabled ? Theme.TextFaint : shortcut ? Theme.TextFaint : Theme.Text;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            var font = Theme.IconFont(e.Item.Height * 0.45f);
            TextRenderer.DrawText(e.Graphics, Theme.Glyph.Check, font, e.ImageRectangle, Theme.Accent,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            using var pen = new Pen(Theme.CardBorder);
            int y = e.Item.Height / 2;
            e.Graphics.DrawLine(pen, 8, y, e.Item.Width - 8, y);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = Theme.TextDim;
            base.OnRenderArrow(e);
        }
    }

    sealed class Colors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => Theme.Menu;
        public override Color MenuBorder => Theme.CardBorder;
        public override Color MenuItemBorder => Color.Transparent;
        public override Color MenuItemSelected => Theme.InputHover;
        public override Color ImageMarginGradientBegin => Theme.Menu;
        public override Color ImageMarginGradientMiddle => Theme.Menu;
        public override Color ImageMarginGradientEnd => Theme.Menu;
        public override Color SeparatorDark => Theme.CardBorder;
        public override Color SeparatorLight => Theme.CardBorder;
        public override Color CheckBackground => Color.Transparent;
        public override Color CheckSelectedBackground => Color.Transparent;
        public override Color CheckPressedBackground => Color.Transparent;
    }
}
