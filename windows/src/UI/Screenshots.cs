using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

namespace GameSubtitleTranslator;

// --render-screenshots <folder>: renders the main window and the region picker into PNG files for the
// README. Nothing is shown on screen (no Show(), no tray icon), nothing is captured from the screen,
// no OCR or network call is made and no settings or log file is written. The data is a made-up scene.
static class Screenshots
{
    const string Ocr = "Meet me at the old train station at midnight.";

    public static int Render(string folder)
    {
        Log.Disabled = true;
        try
        {
            Directory.CreateDirectory(folder);
            MainShot(Path.Combine(folder, "main-window-dark-en.png"), "en", "Dark", "de", "Triff mich um Mitternacht am alten Bahnhof.");
            MainShot(Path.Combine(folder, "main-window-dark-tr.png"), "tr", "Dark", "tr", "Gece yarısı eski tren istasyonunda buluşalım.");
            MainShot(Path.Combine(folder, "main-window-light-en.png"), "en", "Light", "de", "Triff mich um Mitternacht am alten Bahnhof.");
            PickerShot(Path.Combine(folder, "region-picker-en.png"), "en");
            // Only for checking how the update banner looks (a made-up version; not for the README).
            Updater.SimulateAvailable(new ReleaseInfo("v9.9.9", "v9.9.9", "Example release notes.", "", false, false,
                [new ReleaseAsset("GameSubtitleTranslator-v9.9.9-win-x64.zip", "https://example.invalid/x.zip", 1, null)]));
            MainShot(Path.Combine(folder, "_check-update-banner.png"), "en", "Dark", "de", "Triff mich um Mitternacht am alten Bahnhof.");
            return 0;
        }
        catch (Exception e)
        {
            try { File.WriteAllText(Path.Combine(folder, "render-error.txt"), e.ToString()); } catch { }
            return 1;
        }
    }

    static Settings NewSettings(string ui, string theme, string target)
    {
        var s = new Settings { MemoryOnly = true, UiLanguage = ui, Theme = theme, TargetLanguage = target, SourceLanguage = "auto", WelcomeShown = true };
        s.FavoriteTargets = ["tr", "en", "de"];
        L.Init(s);
        Theme.Apply(theme);
        return s;
    }

    static void MainShot(string path, string ui, string theme, string target, string translation)
    {
        var s = NewSettings(ui, theme, target);
        using var overlay = new Overlay(s);
        using var window = new MainWindow(overlay, s);
        window.PrepareSnapshot();
        using var scene = Scene(1920, 1080);
        var region = new Rectangle((int)(1920 * s.RegionLeft), (int)(1080 * s.RegionTop), (int)(1920 * s.RegionWidth), (int)(1080 * s.RegionHeight));
        var crop = scene.Clone(region, PixelFormat.Format32bppArgb);
        window.ShowSampleFrame(new PreviewFrame(PreviewState.Text, crop, Ocr, translation, "Game · 1920×1080"));
        window.PrepareSnapshot();
        using var bmp = window.Snapshot();
        bmp.Save(path, ImageFormat.Png);
    }

    static void PickerShot(string path, string ui)
    {
        var s = NewSettings(ui, "Dark", "de");
        float scale = Theme.ScaleFor(96);
        using var probe = new Form();
        int dpi = probe.DeviceDpi;
        int w = (int)(1280 * dpi / 96f * scale), h = (int)(720 * dpi / 96f * scale);
        using var scene = Scene(w, h);
        using var picker = new RegionPicker(scene, new Rectangle(0, 0, w, h), s.RegionLeft, s.RegionTop, s.RegionWidth, s.RegionHeight);
        using var bmp = picker.Snapshot();
        bmp.Save(path, ImageFormat.Png);
    }

    // A made-up game scene: sky, hills, a small HUD and a white outlined subtitle line.
    static Bitmap Scene(int w, int h)
    {
        var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var sky = new LinearGradientBrush(new Rectangle(0, 0, w, h), Color.FromArgb(58, 92, 140), Color.FromArgb(214, 150, 96), 90f))
            g.FillRectangle(sky, 0, 0, w, h);
        using (var sun = new SolidBrush(Color.FromArgb(120, 255, 230, 170)))
            g.FillEllipse(sun, w * 0.68f, h * 0.18f, h * 0.16f, h * 0.16f);
        void Hill(float y0, float y1, float y2, Color c)
        {
            using var path = new GraphicsPath();
            path.AddBezier(0, h * y0, w * 0.35f, h * y1, w * 0.65f, h * y2, w, h * (y0 + 0.04f));
            path.AddLine(w, h * (y0 + 0.04f), w, h);
            path.AddLine(w, h, 0, h);
            path.CloseFigure();
            using var b = new SolidBrush(c);
            g.FillPath(b, path);
        }
        Hill(0.55f, 0.42f, 0.62f, Color.FromArgb(70, 96, 82));
        Hill(0.66f, 0.58f, 0.74f, Color.FromArgb(44, 64, 52));
        Hill(0.78f, 0.72f, 0.86f, Color.FromArgb(28, 40, 34));
        // HUD: a minimap circle and a small health bar.
        using (var hud = new SolidBrush(Color.FromArgb(150, 10, 14, 20)))
            g.FillEllipse(hud, w * 0.025f, h * 0.70f, h * 0.24f, h * 0.24f);
        using (var bar = new SolidBrush(Color.FromArgb(200, 90, 200, 120)))
            g.FillRectangle(bar, w * 0.025f, h * 0.955f, h * 0.18f, h * 0.012f);
        // Subtitle.
        g.TextRenderingHint = TextRenderingHint.AntiAlias;
        using var font = new Font("Arial", h * 0.034f, FontStyle.Bold, GraphicsUnit.Pixel);
        using var path2 = new GraphicsPath();
        using var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        path2.AddString(Ocr, font.FontFamily, (int)FontStyle.Bold, font.Size, new RectangleF(0, h * 0.82f, w, h * 0.08f), fmt);
        using (var pen = new Pen(Color.Black, Math.Max(2f, h * 0.004f)) { LineJoin = LineJoin.Round })
            g.DrawPath(pen, path2);
        g.FillPath(Brushes.White, path2);
        return bmp;
    }
}
