using System.Reflection;

namespace GameSubtitleTranslator;

// The main window: languages, target window, subtitle region, live preview and overlay tuning.
// Every change applies immediately and is saved to settings.json. Closing it hides it to the tray.
sealed partial class MainWindow : Form
{
    public const string RepoUrl = "https://github.com/mcozcan/SubTranslatorAllPlatform";

    readonly Overlay overlay;
    readonly Settings settings;
    readonly System.Windows.Forms.Timer saveTimer = new() { Interval = 400 };
    readonly ToolTip tips = new();
    float sc = 1;
    int S(float v) => (int)Math.Round(v * sc);

    HeaderBar header = null!;
    Panel body = null!, footer = null!;
    ToggleSwitch master = null!;
    Caption masterLabel = null!;
    Pill pairPill = null!;
    Segmented uiLang = null!;
    FlatButton themeBtn = null!;

    Card langCard = null!, targetCard = null!, hotkeyCard = null!, previewCard = null!, regionCard = null!, lookCard = null!, readCard = null!;
    Caption fromCap = null!, toCap = null!, favCap = null!, targetHint = null!;
    DropDown sourceDd = null!, targetDd = null!, windowDd = null!;
    FlatButton refreshBtn = null!;
    Chips chips = null!;
    HotkeyList hotkeys = null!;

    Segmented previewMode = null!;
    PreviewBox previewBox = null!;
    TextBlock ocrBlock = null!, trBlock = null!;
    Caption previewStatus = null!;
    Slider brightness = null!;

    RegionDiagram diagram = null!;
    TextBlock[] ratioBlocks = [];
    ToggleSwitch frameToggle = null!;
    Caption frameCap = null!;
    FlatButton pickBtn = null!, regionResetBtn = null!;

    OverlaySample sample = null!;
    Slider fontSize = null!, opacity = null!, boxOpacity = null!, interval = null!;
    Caption colorCap = null!, posCap = null!, readHint = null!;
    ColorSwatches swatches = null!;
    Segmented position = null!;
    FlatButton resetBtn = null!;

    Caption version = null!, madeBy = null!;
    Link repo = null!, author = null!;
    FlatButton logBtn = null!, fileBtn = null!, testBtn = null!, updateCheckBtn = null!;

    UpdateBanner banner = null!;
    Caption bannerText = null!;
    FlatButton bannerNotes = null!, bannerUpdate = null!, bannerClose = null!;
    bool bannerShown, bannerDismissed;

    public MainWindow(Overlay overlay, Settings settings)
    {
        this.overlay = overlay;
        this.settings = settings;
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = true;
        Icon = AppIcon.Create(32);
        Text = Tray.AppName;
        KeyPreview = true;
        saveTimer.Tick += (_, _) => { saveTimer.Stop(); settings.Save(); };
        overlay.StateChanged += OnOverlayStateChanged;
        overlay.Preview += OnPreview;
        Updater.Changed += OnUpdaterChanged;
        Build();
        SizeAndCenter();
    }

    static string VersionText()
    {
        var v = Assembly.GetExecutingAssembly().GetName().Version;
        return v == null ? "" : $"{v.Major}.{v.Minor}.{v.Build}";
    }

    public void ShowAndActivate()
    {
        if (!Visible) Show();
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Activate();
        BringToFront();
        UpdatePreviewWanted();
    }

    void SizeAndCenter()
    {
        var area = Screen.FromPoint(Cursor.Position).WorkingArea;
        int wantH = header.Height + footer.Height + ContentHeight() + S(40);
        var client = new Size(Math.Min(S(1200), area.Width - S(40)), wantH);
        ClientSize = client;
        if (Height > area.Height) Height = area.Height;
        MinimumSize = new Size(Math.Min(Width, S(900)), Math.Min(Height, S(520)));
        Location = new Point(area.X + (area.Width - Width) / 2, area.Y + Math.Max(0, (area.Height - Height) / 2));
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Native.EnableDarkTitleBar(Handle, Theme.Dark, Theme.Header);
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        Build();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
        }
        if (saveTimer.Enabled) { saveTimer.Stop(); settings.Save(); }
        base.OnFormClosing(e);
    }

    protected override void OnVisibleChanged(EventArgs e) { base.OnVisibleChanged(e); UpdatePreviewWanted(); }
    protected override void OnResize(EventArgs e) { base.OnResize(e); UpdatePreviewWanted(); }

    void UpdatePreviewWanted()
    {
        bool want = Visible && WindowState != FormWindowState.Minimized;
        overlay.PreviewWanted = want;
        if (!want && previewBox != null) previewBox.SetImage(null);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            overlay.StateChanged -= OnOverlayStateChanged;
            overlay.Preview -= OnPreview;
            Updater.Changed -= OnUpdaterChanged;
            overlay.PreviewWanted = false;
            saveTimer.Dispose();
            tips.Dispose();
            Icon?.Dispose();
        }
        base.Dispose(disposing);
    }

    void QueueSave() { saveTimer.Stop(); saveTimer.Start(); }

    // ---------------------------------------------------------------- building

    T Add<T>(Control parent, T c) where T : Control
    {
        c.BackColor = parent is Card ? Theme.Card : parent.BackColor;
        parent.Controls.Add(c);
        return c;
    }

    void Build()
    {
        sc = Theme.ScaleFor(DeviceDpi);
        SuspendLayout();
        var old = Controls.Cast<Control>().ToList();
        Controls.Clear();
        foreach (var c in old) c.Dispose();
        tips.RemoveAll();
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        if (IsHandleCreated) Native.EnableDarkTitleBar(Handle, Theme.Dark, Theme.Header);

        body = new BufferedPanel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Bg };
        header = new HeaderBar { Dock = DockStyle.Top, Height = S(78), Title = Tray.AppName };
        footer = new FooterBar { Dock = DockStyle.Bottom, Height = S(60), PaintExtra = PaintFooterDots };
        banner = new UpdateBanner { Dock = DockStyle.Top, Height = S(54), Visible = false };
        bannerShown = false;
        // Docking runs from the last control to the first: footer, header, banner (below the header), body.
        Controls.Add(body);
        Controls.Add(banner);
        Controls.Add(header);
        Controls.Add(footer);
        body.HandleCreated += (_, _) => { if (Theme.Dark) Native.SetWindowTheme(body.Handle, "DarkMode_Explorer", null); };

        BuildHeader();
        BuildLanguages();
        BuildService();
        BuildUpdates();
        BuildTarget();
        BuildHotkeys();
        BuildPreview();
        BuildRegion();
        BuildLook();
        BuildReading();
        BuildFooter();
        BuildBanner();

        body.Resize += (_, _) => LayoutAll();
        header.Resize += (_, _) => LayoutHeader();
        footer.Resize += (_, _) => LayoutFooter();
        banner.Resize += (_, _) => LayoutBanner();
        ResumeLayout(true);
        SyncAll();
        LayoutAll();
        LayoutHeader();
        LayoutFooter();
        SyncUpdate();
    }

    void BuildHeader()
    {
        uiLang = Add(header, new Segmented { Items = ["English", "Türkçe"] });
        uiLang.SetSilently(L.Tr ? 1 : 0);
        uiLang.SelectedIndexChanged += (_, _) =>
        {
            settings.UiLanguage = uiLang.SelectedIndex == 1 ? "tr" : "en";
            settings.Save();
            L.Init(settings);
            BeginInvoke(() => { Build(); Program.BuildTrayMenu(); });
        };
        tips.SetToolTip(uiLang, L.S("Interface language", "Arayüz dili"));

        themeBtn = Add(header, new FlatButton { Kind = FlatButton.Kinds.Subtle, Glyph = settings.Theme switch { "Light" => Theme.Glyph.Sun, "System" => Theme.Glyph.Window, _ => Theme.Glyph.Moon } });
        themeBtn.BackColor = Theme.Header;
        tips.SetToolTip(themeBtn, L.S("Theme: ", "Tema: ") + ThemeName(settings.Theme) + L.S(" (click to change)", " (değiştirmek için tıklayın)"));
        themeBtn.Click += (_, _) =>
        {
            settings.Theme = settings.Theme switch { "Dark" => "Light", "Light" => "System", _ => "Dark" };
            settings.Save();
            Theme.Apply(settings.Theme);
            BeginInvoke(() => { Build(); Program.BuildTrayMenu(); });
        };

        pairPill = Add(header, new Pill { Glyph = Theme.Glyph.Translate });
        pairPill.BackColor = Theme.Header;
        tips.SetToolTip(pairPill, L.S("Source → target language", "Kaynak → hedef dil"));
        masterLabel = Add(header, new Caption { Dim = false, Bold = true, TextSize = 14 });
        masterLabel.BackColor = Theme.Header;
        master = Add(header, new ToggleSwitch());
        master.BackColor = Theme.Header;
        tips.SetToolTip(master, L.S("Translation on / off (Ctrl+Alt+T)", "Çeviri aç / kapa (Ctrl+Alt+T)"));
        master.CheckedChanged += (_, _) => overlay.SetEnabled(master.Checked, notify: false);
        uiLang.BackColor = Theme.Header;
    }

    static string ThemeName(string t) => t switch
    {
        "Light" => L.S("light", "açık"),
        "System" => L.S("follow Windows", "Windows'a uy"),
        _ => L.S("dark", "koyu"),
    };

    Card NewCard(string title, string glyph)
    {
        var card = new Card { Title = title, Glyph = glyph };
        body.Controls.Add(card);
        return card;
    }

    void BuildLanguages()
    {
        langCard = NewCard(L.S("Languages", "Diller"), Theme.Glyph.Globe);
        fromCap = Add(langCard, new Caption { Text = L.S("Translate from", "Kaynak dil (altyazının dili)") });
        sourceDd = Add(langCard, new DropDown());
        sourceDd.Items = () => LanguageEntries(source: true);
        sourceDd.Picked += tag => PickLanguage(tag, source: true);
        toCap = Add(langCard, new Caption { Text = L.S("Translate to", "Hedef dil (çeviri dili)") });
        targetDd = Add(langCard, new DropDown());
        targetDd.Items = () => LanguageEntries(source: false);
        targetDd.Picked += tag => PickLanguage(tag, source: false);
        favCap = Add(langCard, new Caption { Text = L.S("Favourites · Ctrl+Alt+L switches between them", "Favoriler · Ctrl+Alt+L aralarında geçiş yapar") });
        chips = Add(langCard, new Chips { AddText = L.S("+ Add", "+ Ekle") });
        chips.Removed += code =>
        {
            settings.FavoriteTargets = settings.FavoriteTargets.Where(c => !c.Equals(code, StringComparison.OrdinalIgnoreCase)).ToArray();
            QueueSave();
            SyncLanguages();
            LayoutAll();
        };
        chips.AddClicked += rect => ShowAddFavourite(rect);
    }

    IEnumerable<DropDown.Entry> LanguageEntries(bool source)
    {
        var current = source ? settings.SourceLanguage : settings.TargetLanguage;
        bool known = false;
        if (source)
        {
            known |= Languages.IsAuto(current);
            yield return new DropDown.Entry(L.S("Auto-detect", "Otomatik algıla"), "auto", Languages.IsAuto(current));
            yield return new DropDown.Entry("", null, Separator: true);
        }
        foreach (var (code, name) in Languages.Common)
        {
            bool on = code.Equals(current, StringComparison.OrdinalIgnoreCase);
            known |= on;
            yield return new DropDown.Entry(name, code, on, code);
        }
        yield return new DropDown.Entry("", null, Separator: true);
        if (!known) yield return new DropDown.Entry(current, current, true, current);
        yield return new DropDown.Entry(L.S("Other code…", "Başka bir kod…"), null);
    }

    void PickLanguage(object? tag, bool source)
    {
        string? code = tag as string;
        if (code == null)
        {
            var current = source ? settings.SourceLanguage : settings.TargetLanguage;
            code = CodePrompt.Ask(source ? L.S("Source language", "Kaynak dil") : L.S("Target language", "Hedef dil"), Languages.IsAuto(current) ? "" : current);
            if (code == null) return;
        }
        if (source) overlay.SetSource(code, notify: false); else overlay.SetTarget(code, notify: false);
    }

    void ShowAddFavourite(Rectangle chipRect)
    {
        var menu = ThemedMenu.Create(sc);
        foreach (var (code, name) in Languages.Common)
        {
            if (settings.FavoriteTargets.Contains(code, StringComparer.OrdinalIgnoreCase)) continue;
            var c = code;
            menu.Items.Add(new ToolStripMenuItem(name, null, (_, _) => BeginInvoke(() => AddFavourite(c))) { ShortcutKeyDisplayString = code });
        }
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem(L.S("Other code…", "Başka bir kod…"), null, (_, _) => BeginInvoke(() =>
        {
            var c = CodePrompt.Ask(L.S("Add a favourite", "Favori ekle"), "");
            if (c != null) AddFavourite(c);
        })));
        var screen = Screen.FromControl(chips).WorkingArea;
        menu.MaximumSize = new Size(S(360), Math.Min(screen.Height - S(40), S(520)));
        menu.Closed += (_, _) => BeginInvoke(menu.Dispose);
        menu.Show(chips, new Point(chipRect.Left, chipRect.Bottom + S(4)));
    }

    void AddFavourite(string code)
    {
        if (!settings.FavoriteTargets.Contains(code, StringComparer.OrdinalIgnoreCase))
            settings.FavoriteTargets = [.. settings.FavoriteTargets, code];
        QueueSave();
        SyncLanguages();
        LayoutAll();
    }

    void BuildTarget()
    {
        targetCard = NewCard(L.S("Target window", "Hedef pencere"), Theme.Glyph.Window);
        windowDd = Add(targetCard, new DropDown { Glyph = Theme.Glyph.Window });
        windowDd.Items = WindowEntries;
        windowDd.Picked += tag =>
        {
            settings.WindowProcess = tag as string ?? "";
            QueueSave();
            SyncTarget();
            SyncHeader();
        };
        refreshBtn = Add(targetCard, new FlatButton { Glyph = Theme.Glyph.Refresh });
        tips.SetToolTip(refreshBtn, L.S("Refresh the list of open windows", "Açık pencere listesini yenile"));
        refreshBtn.Click += (_, _) => SyncTarget();
        targetHint = Add(targetCard, new Caption { Wrap = true, TextSize = 12.5f });
    }

    IEnumerable<DropDown.Entry> WindowEntries()
    {
        bool follow = string.IsNullOrWhiteSpace(settings.WindowProcess);
        yield return new DropDown.Entry(L.S("Follow the foreground window", "Öndeki pencereyi izle"), "", follow);
        yield return new DropDown.Entry("", null, Separator: true);
        bool found = false;
        foreach (var group in Native.OpenWindows().GroupBy(w => w.Process, StringComparer.OrdinalIgnoreCase).OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase))
        {
            var w = group.First();
            bool on = !follow && w.Process.Equals(settings.WindowProcess, StringComparison.OrdinalIgnoreCase);
            found |= on;
            yield return new DropDown.Entry(Shorten(w.Title, 48), w.Process, on, w.Process + ".exe");
        }
        if (!follow && !found)
            yield return new DropDown.Entry(settings.WindowProcess, settings.WindowProcess, true, L.S("not running", "çalışmıyor"));
    }

    static string Shorten(string s, int max) => s.Length <= max ? s : s[..(max - 1)] + "…";

    void BuildHotkeys()
    {
        hotkeyCard = NewCard(L.S("Hotkeys", "Kısayollar"), Theme.Glyph.Keyboard);
        hotkeys = Add(hotkeyCard, new HotkeyList
        {
            Rows =
            [
                (["Ctrl", "Alt", "T"], L.S("Translation on / off", "Çeviriyi aç / kapat")),
                (["Ctrl", "Alt", "R"], L.S("Show the capture region", "Okunan alanı göster")),
                (["Ctrl", "Alt", "L"], L.S("Next favourite language", "Sıradaki favori dil")),
            ],
        });
    }

    void BuildPreview()
    {
        previewCard = NewCard(L.S("Live preview", "Canlı önizleme"), Theme.Glyph.Eye);
        previewMode = Add(previewCard, new Segmented { Items = [L.S("Capture", "Görüntü"), L.S("OCR view", "OCR görünümü")] });
        previewMode.SetSilently(overlay.PreviewMask ? 1 : 0);
        previewMode.SelectedIndexChanged += (_, _) => overlay.PreviewMask = previewMode.SelectedIndex == 1;
        tips.SetToolTip(previewMode, L.S("OCR view shows the black-and-white image that is passed to text recognition.",
                                         "OCR görünümü, metin tanımaya verilen siyah-beyaz görüntüyü gösterir."));
        previewBox = Add(previewCard, new PreviewBox { Live = true, Placeholder = L.S("Waiting for the first capture…", "İlk görüntü bekleniyor…") });
        ocrBlock = Add(previewCard, new TextBlock { Caption = L.S("Read (OCR)", "Okunan (OCR)") });
        trBlock = Add(previewCard, new TextBlock { Caption = L.S("Translation", "Çeviri"), Emphasis = true });
        previewStatus = Add(previewCard, new Caption { TextSize = 12.5f });
        brightness = Add(previewCard, new Slider
        {
            Caption = L.S("Text brightness threshold", "Yazı parlaklık eşiği"),
            Minimum = 60, Maximum = 255, Step = 1,
        });
        tips.SetToolTip(brightness, L.S("Pixels brighter than this (in R, G and B) count as text. Lower it for grey or yellow subtitles.",
                                        "R, G ve B'si bu değerden parlak pikseller yazı sayılır. Gri veya sarı altyazılar için düşürün."));
        brightness.ValueChanged += (_, _) => { settings.TextBrightness = brightness.Value; QueueSave(); };
    }

    void BuildRegion()
    {
        regionCard = NewCard(L.S("Subtitle region", "Altyazı alanı"), Theme.Glyph.Region);
        diagram = Add(regionCard, new RegionDiagram());
        ratioBlocks =
        [
            Add(regionCard, new TextBlock { Caption = L.S("Left", "Sol"), Emphasis = true }),
            Add(regionCard, new TextBlock { Caption = L.S("Top", "Üst"), Emphasis = true }),
            Add(regionCard, new TextBlock { Caption = L.S("Width", "Genişlik"), Emphasis = true }),
            Add(regionCard, new TextBlock { Caption = L.S("Height", "Yükseklik"), Emphasis = true }),
        ];
        frameToggle = Add(regionCard, new ToggleSwitch());
        frameToggle.CheckedChanged += (_, _) => overlay.SetRegionFrame(frameToggle.Checked, notify: false);
        frameCap = Add(regionCard, new Caption { Text = L.S("Show the red frame on screen (Ctrl+Alt+R)", "Ekranda kırmızı çerçeveyi göster (Ctrl+Alt+R)"), Dim = false });
        pickBtn = Add(regionCard, new FlatButton { Kind = FlatButton.Kinds.Primary, Glyph = Theme.Glyph.Crop, Text = L.S("Pick region", "Alanı seç") });
        tips.SetToolTip(pickBtn, L.S("Draw the subtitle area directly on the game window.", "Altyazı alanını doğrudan oyun penceresinin üstünde çizin."));
        pickBtn.Click += async (_, _) => await PickRegionAsync();
        regionResetBtn = Add(regionCard, new FlatButton { Glyph = Theme.Glyph.Undo, Text = L.S("Default", "Varsayılan") });
        regionResetBtn.Click += (_, _) =>
        {
            var d = new Settings();
            (settings.RegionLeft, settings.RegionTop, settings.RegionWidth, settings.RegionHeight) = (d.RegionLeft, d.RegionTop, d.RegionWidth, d.RegionHeight);
            QueueSave();
            overlay.ApplyTuning();
            SyncRegion();
        };
    }

    void BuildLook()
    {
        lookCard = NewCard(L.S("Translation box", "Çeviri kutusu"), Theme.Glyph.Palette);
        sample = Add(lookCard, new OverlaySample { Settings = settings, Sample = L.S("Meet me at the station.", "İstasyonda buluşalım.") });
        fontSize = Add(lookCard, new Slider { Caption = L.S("Font size", "Yazı boyutu"), Minimum = 10, Maximum = 60, Format = v => $"{v} pt" });
        fontSize.ValueChanged += (_, _) => { settings.FontSize = fontSize.Value; LookChanged(); };
        opacity = Add(lookCard, new Slider { Caption = L.S("Overlay opacity", "Kutunun opaklığı"), Minimum = 20, Maximum = 100, Format = v => $"{v}%" });
        opacity.ValueChanged += (_, _) => { settings.OverlayOpacity = opacity.Value / 100.0; LookChanged(); };
        colorCap = Add(lookCard, new Caption { Text = L.S("Background colour", "Arka plan rengi") , Dim = false, TextSize = 13.5f });
        swatches = Add(lookCard, new ColorSwatches());
        swatches.Picked += c => SetBoxColor(c);
        swatches.CustomClicked += () =>
        {
            using var dlg = new ColorDialog { Color = settings.BoxColorValue(), FullOpen = true, AnyColor = true };
            if (dlg.ShowDialog(this) == DialogResult.OK) SetBoxColor(dlg.Color);
        };
        tips.SetToolTip(swatches, L.S("Background colour of the translation box", "Çeviri kutusunun arka plan rengi"));
        boxOpacity = Add(lookCard, new Slider { Caption = L.S("Background opacity", "Arka plan opaklığı"), Minimum = 0, Maximum = 100, Format = v => $"{v}%" });
        boxOpacity.ValueChanged += (_, _) => { settings.BoxOpacity = boxOpacity.Value / 100.0; LookChanged(); };
        posCap = Add(lookCard, new Caption { Text = L.S("Position", "Konum"), Dim = false, TextSize = 13.5f });
        position = Add(lookCard, new Segmented { Items = [L.S("Over the subtitle", "Altyazının üstüne"), L.S("Above the subtitle", "Altyazının yukarısına")] });
        position.SelectedIndexChanged += (_, _) => { settings.OverlayPosition = position.SelectedIndex == 1 ? "Above" : "Over"; LookChanged(); };
    }

    void SetBoxColor(Color c)
    {
        settings.BoxColor = $"#{c.R:X2}{c.G:X2}{c.B:X2}";
        swatches.Value = Color.FromArgb(255, c);
        swatches.Invalidate();
        LookChanged();
    }

    void LookChanged()
    {
        sample.Invalidate();
        overlay.ApplyTuning();
        QueueSave();
    }

    void BuildReading()
    {
        readCard = NewCard(L.S("Reading speed", "Okuma hızı"), Theme.Glyph.Timer);
        interval = Add(readCard, new Slider { Caption = L.S("Read interval", "Okuma aralığı"), Minimum = 100, Maximum = 2000, Step = 50, Format = v => $"{v} ms" });
        interval.ValueChanged += (_, _) => { settings.IntervalMs = interval.Value; overlay.ApplyTuning(); QueueSave(); };
        readHint = Add(readCard, new Caption { Wrap = true, TextSize = 12.5f, Text = L.S("Lower reacts faster; higher uses less CPU and waits longer for a line to settle.",
                                                                                      "Düşük değer daha hızlı tepki verir; yüksek değer daha az işlemci kullanır ve satırın oturmasını bekler.") });
        resetBtn = Add(readCard, new FlatButton { Glyph = Theme.Glyph.Undo, Text = L.S("Reset tuning to defaults", "Ayarları varsayılana döndür") });
        tips.SetToolTip(resetBtn, L.S("Brightness, interval, font size, opacity, colour and position", "Parlaklık, aralık, yazı boyutu, opaklık, renk ve konum"));
        resetBtn.Click += (_, _) =>
        {
            settings.ResetTuning();
            QueueSave();
            overlay.ApplyTuning();
            SyncTuning();
        };
    }

    void BuildFooter()
    {
        version = Add(footer, new Caption { Text = L.S("Version ", "Sürüm ") + VersionText(), TextSize = 13 });
        // Credit: "Made by mcozcan.com" / "mcozcan.com tarafından yapılmıştır"; the domain is a link.
        author = Add(footer, new Link { Text = "mcozcan.com", Url = Tray.AuthorUrl });
        tips.SetToolTip(author, Tray.AuthorUrl);
        madeBy = Add(footer, new Caption { Text = L.S("Made by", "tarafından yapılmıştır"), TextSize = 13 });
        repo = Add(footer, new Link { Text = "GitHub", Url = RepoUrl });
        tips.SetToolTip(repo, RepoUrl);
        updateCheckBtn = Add(footer, new FlatButton { Kind = FlatButton.Kinds.Subtle, Glyph = Theme.Glyph.Sync, Text = L.S("Check for updates", "Güncellemeleri denetle") });
        tips.SetToolTip(updateCheckBtn, L.S("Look for a new version on GitHub", "GitHub'da yeni sürüm olup olmadığına bak"));
        updateCheckBtn.Click += async (_, _) => await CheckForUpdatesAsync();
        logBtn = Add(footer, new FlatButton { Kind = FlatButton.Kinds.Subtle, Glyph = Theme.Glyph.History, Text = L.S("Log", "Kayıt") });
        tips.SetToolTip(logBtn, L.S("Open translator-log.txt", "translator-log.txt dosyasını aç"));
        logBtn.Click += (_, _) => Program.OpenFile(Log.FilePath);
        fileBtn = Add(footer, new FlatButton { Kind = FlatButton.Kinds.Subtle, Glyph = Theme.Glyph.Code, Text = "settings.json" });
        tips.SetToolTip(fileBtn, L.S("Open settings.json in your text editor", "settings.json dosyasını metin düzenleyicide aç"));
        fileBtn.Click += (_, _) => { if (saveTimer.Enabled) { saveTimer.Stop(); settings.Save(); } Program.OpenFile(Settings.PathOf()); };
        testBtn = Add(footer, new FlatButton { Glyph = Theme.Glyph.Test, Text = L.S("Run self-test", "Kendi kendine test") });
        testBtn.Click += async (_, _) => await RunSelfTestAsync();
    }

    // ---------------------------------------------------------------- layout

    int ColumnWidth => S(376);
    int Gap => S(16);

    int ContentHeight()
    {
        int w = ColumnWidth;
        int c0 = LayoutLanguages(w) + LayoutService(w) + LayoutTarget(w) + 2 * Gap;
        int c1 = LayoutPreview(w) + LayoutRegion(w) + LayoutHotkeys(w) + 2 * Gap;
        int c2 = LayoutLook(w) + LayoutReading(w) + LayoutUpdates(w) + 2 * Gap;
        return Math.Max(c0, Math.Max(c1, c2));
    }

    void LayoutAll()
    {
        if (body == null) return;
        int pad = S(20), w = ColumnWidth, gap = Gap;
        int total = 3 * w + 2 * gap;
        int x0 = Math.Max(pad, (body.ClientSize.Width - total) / 2);
        int top = pad + body.AutoScrollPosition.Y;
        int left = x0 + body.AutoScrollPosition.X;
        void Column(int col, params (Card Card, Func<int, int> Layout)[] cards)
        {
            int y = top;
            foreach (var (card, layout) in cards)
            {
                int h = layout(w);
                card.SetBounds(left + col * (w + gap), y, w, h);
                y += h + gap;
            }
        }
        body.SuspendLayout();
        Column(0, (langCard, LayoutLanguages), (serviceCard, LayoutService), (targetCard, LayoutTarget));
        Column(1, (previewCard, LayoutPreview), (regionCard, LayoutRegion), (hotkeyCard, LayoutHotkeys));
        Column(2, (lookCard, LayoutLook), (readCard, LayoutReading), (updatesCard, LayoutUpdates));
        body.AutoScrollMargin = new Size(0, pad);
        body.ResumeLayout();
        foreach (Control c in body.Controls) c.Invalidate(true);
    }

    int LayoutLanguages(int w)
    {
        var c = langCard;
        int p = c.Pad, y = c.ContentTop, iw = w - 2 * p;
        fromCap.SetBounds(p, y, iw, S(18)); y += S(24);
        sourceDd.SetBounds(p, y, iw, S(38)); y += S(38) + S(16);
        toCap.SetBounds(p, y, iw, S(18)); y += S(24);
        targetDd.SetBounds(p, y, iw, S(38)); y += S(38) + S(20);
        favCap.SetBounds(p, y, iw, S(18)); y += S(26);
        int ch = chips.Arrange(iw);
        chips.SetBounds(p, y, iw, ch); y += ch;
        return y + S(20);
    }

    int LayoutTarget(int w)
    {
        var c = targetCard;
        int p = c.Pad, y = c.ContentTop, iw = w - 2 * p;
        windowDd.SetBounds(p, y, iw - S(46), S(38));
        refreshBtn.SetBounds(p + iw - S(38), y, S(38), S(38));
        y += S(38) + S(12);
        targetHint.SetBounds(p, y, iw, S(36)); y += S(36);
        return y + S(16);
    }

    int LayoutHotkeys(int w)
    {
        var c = hotkeyCard;
        int p = c.Pad, y = c.ContentTop - S(6), iw = w - 2 * p;
        hotkeys.SetBounds(p, y, iw, 3 * hotkeys.RowHeight); y += 3 * hotkeys.RowHeight;
        return y + S(14);
    }

    int LayoutPreview(int w)
    {
        var c = previewCard;
        int p = c.Pad, y = c.ContentTop, iw = w - 2 * p;
        previewMode.SetBounds(w - p - S(186), S(14), S(186), S(32));
        previewBox.SetBounds(p, y, iw, S(100)); y += S(100) + S(14);
        ocrBlock.SetBounds(p, y, iw, S(60)); y += S(60) + S(6);
        trBlock.SetBounds(p, y, iw, S(66)); y += S(66) + S(4);
        previewStatus.SetBounds(p, y, iw, S(20)); y += S(20) + S(14);
        brightness.SetBounds(p, y, iw, S(50)); y += S(50);
        return y + S(14);
    }

    int LayoutRegion(int w)
    {
        var c = regionCard;
        int p = c.Pad, y = c.ContentTop, iw = w - 2 * p;
        int dw = S(150), dh = S(96);
        diagram.SetBounds(p, y, dw, dh);
        int bx = p + dw + S(18), bw = (iw - dw - S(18)) / 2;
        for (int i = 0; i < 4; i++)
            ratioBlocks[i].SetBounds(bx + (i % 2) * bw, y + (i / 2) * S(50) + S(2), bw - S(4), S(46));
        y += dh + S(16);
        frameToggle.SetBounds(p - S(2), y, S(48), S(28));
        frameCap.SetBounds(p + S(54), y, iw - S(54), S(28));
        y += S(28) + S(16);
        int rw = Math.Max(regionResetBtn.PreferredWidth(), S(110));
        pickBtn.SetBounds(p, y, iw - rw - S(10), S(38));
        regionResetBtn.SetBounds(p + iw - rw, y, rw, S(38));
        y += S(38);
        return y + S(18);
    }

    int LayoutLook(int w)
    {
        var c = lookCard;
        int p = c.Pad, y = c.ContentTop, iw = w - 2 * p;
        sample.SetBounds(p, y, iw, S(92)); y += S(92) + S(16);
        fontSize.SetBounds(p, y, iw, S(50)); y += S(50) + S(8);
        opacity.SetBounds(p, y, iw, S(50)); y += S(50) + S(10);
        colorCap.SetBounds(p, y, iw, S(20)); y += S(24);
        swatches.SetBounds(p - S(2), y, iw + S(2), S(36)); y += S(36) + S(10);
        boxOpacity.SetBounds(p, y, iw, S(50)); y += S(50) + S(10);
        posCap.SetBounds(p, y, iw, S(20)); y += S(26);
        position.SetBounds(p, y, iw, S(36)); y += S(36);
        return y + S(18);
    }

    int LayoutReading(int w)
    {
        var c = readCard;
        int p = c.Pad, y = c.ContentTop, iw = w - 2 * p;
        interval.SetBounds(p, y, iw, S(50)); y += S(50) + S(4);
        readHint.SetBounds(p, y, iw, S(36)); y += S(36) + S(12);
        resetBtn.SetBounds(p, y, iw, S(38)); y += S(38);
        return y + S(18);
    }

    void LayoutHeader()
    {
        if (header == null) return;
        int h = header.Height, right = header.Width - S(24);
        master.SetBounds(right - S(48), (h - S(30)) / 2, S(48), S(30));
        right -= S(48) + S(10);
        int lw = TextRenderer.MeasureText(masterLabel.Text, Theme.F(14 * sc, true)).Width + S(4);
        masterLabel.SetBounds(right - lw, (h - S(24)) / 2, lw, S(24));
        right -= lw + S(20);
        int pw = pairPill.PreferredWidth();
        pairPill.SetBounds(right - pw, (h - S(32)) / 2, pw, S(32));
        right -= pw + S(24);
        themeBtn.SetBounds(right - S(36), (h - S(36)) / 2, S(36), S(36));
        right -= S(36) + S(8);
        uiLang.SetBounds(right - S(168), (h - S(34)) / 2, S(168), S(34));
    }

    void LayoutFooter()
    {
        if (footer == null) return;
        int h = footer.Height, x = S(24), ty = (h - S(22)) / 2;
        var font = Theme.F(13 * sc);
        int right = footer.Width - S(24);
        foreach (var b in new[] { testBtn, fileBtn, logBtn, updateCheckBtn })
        {
            int bw = b.PreferredWidth();
            b.SetBounds(right - bw, (h - S(36)) / 2, bw, S(36));
            right -= bw + S(8);
        }
        int vw = TextRenderer.MeasureText(version.Text, font).Width + S(4);
        version.SetBounds(x, ty, vw, S(22));
        x += vw + S(8);
        var dot = TextRenderer.MeasureText("·", font).Width;
        x += dot + S(8);
        // The credit is always shown; English: "Made by mcozcan.com", Turkish: "mcozcan.com tarafından yapılmıştır".
        int aw = author.PreferredWidth(), mw = TextRenderer.MeasureText(madeBy.Text, font).Width + S(4);
        if (L.Tr)
        {
            author.SetBounds(x, ty, aw, S(22)); x += aw + S(4);
            madeBy.SetBounds(x, ty, mw, S(22)); x += mw;
        }
        else
        {
            madeBy.SetBounds(x, ty, mw, S(22)); x += mw;
            author.SetBounds(x, ty, aw, S(22)); x += aw;
        }
        x += S(8) + dot + S(8);
        int rw = repo.PreferredWidth();
        // The GitHub link is dropped first when the window is too narrow.
        if (x + rw <= right - S(12)) repo.SetBounds(x, ty, rw, S(22));
        else repo.SetBounds(0, 0, 0, 0);
        footer.Invalidate();
    }

    // Draws the "·" separators between version, credit and GitHub link.
    void PaintFooterDots(Graphics g)
    {
        if (version == null) return;
        var font = Theme.F(13 * sc);
        int dot = TextRenderer.MeasureText("·", font).Width;
        void Dot(int x) => TextRenderer.DrawText(g, "·", font, new Rectangle(x, version.Top, dot + 2, version.Height), Theme.TextFaint,
            TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        Dot(version.Right + S(8));
        if (repo.Width > 0) Dot(repo.Left - S(8) - dot);
    }

    // ---------------------------------------------------------------- updates

    void BuildBanner()
    {
        banner.BackColor = Theme.AccentSoft;
        bannerText = Add(banner, new Caption { Dim = false, Bold = true, TextSize = 13.5f });
        bannerNotes = Add(banner, new FlatButton { Kind = FlatButton.Kinds.Subtle, Text = L.S("What's new", "Yenilikler") });
        bannerNotes.Click += (_, _) => ShowReleaseNotes();
        bannerUpdate = Add(banner, new FlatButton { Kind = FlatButton.Kinds.Primary, Glyph = Theme.Glyph.Download, Text = L.S("Update", "Güncelle") });
        tips.SetToolTip(bannerUpdate, L.S("Download, verify and install the new version, then restart (settings are kept)",
                                          "Yeni sürümü indir, doğrula, kur ve yeniden başlat (ayarlar korunur)"));
        bannerUpdate.Click += async (_, _) => await Updater.UpdateAsync(this);
        bannerClose = Add(banner, new FlatButton { Kind = FlatButton.Kinds.Subtle, Glyph = Theme.Glyph.Close });
        tips.SetToolTip(bannerClose, L.S("Hide until the next start (the tray menu still offers the update)", "Bir sonraki açılışa kadar gizle (güncelleme tepsi menüsünde kalır)"));
        bannerClose.Click += (_, _) => { bannerDismissed = true; SyncUpdate(); };
    }

    void LayoutBanner()
    {
        if (banner == null || bannerText == null) return;
        int h = banner.Height, right = banner.Width - S(24);
        bannerClose.SetBounds(right - S(36), (h - S(36)) / 2, S(36), S(36));
        right -= S(36) + S(8);
        int uw = bannerUpdate.PreferredWidth();
        bannerUpdate.SetBounds(right - uw, (h - S(36)) / 2, uw, S(36));
        right -= uw + S(8);
        int nw = bannerNotes.PreferredWidth();
        bannerNotes.SetBounds(right - nw, (h - S(36)) / 2, nw, S(36));
        right -= nw + S(12);
        int x = S(24) + S(28) + S(12);
        bannerText.SetBounds(x, (h - S(24)) / 2, Math.Max(0, right - x), S(24));
        banner.Invalidate();
    }

    void OnUpdaterChanged()
    {
        if (IsDisposed || !IsHandleCreated) return;
        if (InvokeRequired) { BeginInvoke(SyncUpdate); return; }
        SyncUpdate();
    }

    void SyncUpdate()
    {
        if (banner == null || bannerText == null) return;
        var state = Updater.State;
        var r = Updater.Available;
        bool show = r != null && !bannerDismissed && state is not Updater.Phase.Idle;
        show |= state is Updater.Phase.Downloading or Updater.Phase.Installing or Updater.Phase.Error;
        if (r != null)
        {
            string v = r.VersionText;
            bannerText.Color = null;
            bannerText.Text = state switch
            {
                Updater.Phase.Downloading => L.S($"Downloading version {v}…  {Updater.Progress}%", $"Sürüm {v} indiriliyor…  %{Updater.Progress}"),
                Updater.Phase.Installing => L.S("Verifying and installing… the program restarts in a moment.", "Doğrulanıyor ve kuruluyor… program birazdan yeniden başlayacak."),
                _ when Updater.Error.Length > 0 => Updater.Error,
                _ => L.S($"Version {v} is available — you have {Updater.CurrentText}.", $"Sürüm {v} yayınlandı — sizdeki sürüm {Updater.CurrentText}."),
            };
            if (Updater.Error.Length > 0 && state is not (Updater.Phase.Downloading or Updater.Phase.Installing)) bannerText.Color = Theme.Warn;
            bool busy = state is Updater.Phase.Downloading or Updater.Phase.Installing;
            bannerUpdate.Enabled = !busy;
            bannerUpdate.Text = state == Updater.Phase.Error ? L.S("Try again", "Yeniden dene") : L.S("Update", "Güncelle");
            bannerClose.Enabled = !busy;
        }
        else show = false;
        if (show != bannerShown)
        {
            bannerShown = show;
            banner.Visible = show;
        }
        bool checking = state == Updater.Phase.Checking;
        updateCheckBtn.Enabled = !checking && state is not (Updater.Phase.Downloading or Updater.Phase.Installing);
        updateCheckBtn.Text = checking ? L.S("Checking…", "Denetleniyor…") : L.S("Check for updates", "Güncellemeleri denetle");
        LayoutFooter();
        LayoutBanner();
        bannerText.Invalidate();
        bannerUpdate.Invalidate();
    }

    async Task CheckForUpdatesAsync()
    {
        bannerDismissed = false;
        var outcome = await Updater.CheckAsync();
        if (IsDisposed) return;
        string title = L.S("Updates", "Güncellemeler");
        if (outcome == Updater.CheckOutcome.UpToDate)
            InfoDialog.Show(this, title, L.S($"You have the latest version ({Updater.CurrentText}).", $"En son sürümü kullanıyorsunuz ({Updater.CurrentText})."));
        else if (outcome == Updater.CheckOutcome.Failed)
            InfoDialog.Show(this, title, L.S("Could not reach GitHub. Check your internet connection and try again.",
                                             "GitHub'a ulaşılamadı. İnternet bağlantınızı kontrol edip yeniden deneyin."));
        SyncUpdate();
    }

    void ShowReleaseNotes()
    {
        if (Updater.Available is not { } r) return;
        var notes = string.IsNullOrWhiteSpace(r.Notes) ? L.S("(no release notes)", "(sürüm notu yok)") : r.Notes.Trim();
        if (r.HtmlUrl.Length > 0) notes += "\n\n" + r.HtmlUrl;
        ReportDialog.Show(this, L.S("What's new", "Yenilikler"),
            L.S($"Version {r.VersionText} (you have {Updater.CurrentText})", $"Sürüm {r.VersionText} (sizdeki {Updater.CurrentText})"), Theme.Accent, notes);
    }

    // ---------------------------------------------------------------- state

    void OnOverlayStateChanged()
    {
        if (IsDisposed) return;
        SyncHeader();
        SyncLanguages();
        frameToggle.SetSilently(overlay.FrameShown);
    }

    void SyncAll()
    {
        SyncHeader();
        SyncLanguages();
        SyncTarget();
        SyncService();
        SyncRegion();
        SyncTuning();
        frameToggle.SetSilently(overlay.FrameShown);
        if (settings.IsReadOnly)
            previewStatus.Text = L.S("settings.json has an error: changes are not saved.", "settings.json hatalı: değişiklikler kaydedilmiyor.");
    }

    void SyncHeader()
    {
        bool on = overlay.IsOn;
        master.SetSilently(on);
        masterLabel.Text = on ? L.S("On", "Açık") : L.S("Off", "Kapalı");
        pairPill.Text = overlay.LanguagePair;
        string target = string.IsNullOrWhiteSpace(settings.WindowProcess)
            ? L.S("following the foreground window", "öndeki pencere izleniyor")
            : L.S($"watching {settings.WindowProcess}.exe", $"{settings.WindowProcess}.exe izleniyor");
        header.Status = settings.IsReadOnly
            ? L.S("settings.json could not be read – changes are not saved", "settings.json okunamadı – değişiklikler kaydedilmiyor")
            : on ? L.S($"Translating {overlay.LanguagePair} · {target}", $"Çeviri {overlay.LanguagePair} · {target}")
                 : L.S("Paused – turn it on with the switch or Ctrl+Alt+T", "Duraklatıldı – anahtarla ya da Ctrl+Alt+T ile açın");
        header.StatusColor = settings.IsReadOnly ? Theme.Warn : on ? Theme.Good : Theme.TextFaint;
        header.Invalidate();
        LayoutHeader();
    }

    void SyncLanguages()
    {
        var s = settings.SourceLanguage;
        sourceDd.Text = Languages.IsAuto(s) ? L.S("Auto-detect", "Otomatik algıla") : Languages.NameOf(s);
        sourceDd.Detail = Languages.IsAuto(s) ? "auto" : s;
        targetDd.Text = Languages.NameOf(settings.TargetLanguage);
        targetDd.Detail = settings.TargetLanguage;
        sourceDd.Invalidate();
        targetDd.Invalidate();
        chips.Codes = settings.FavoriteTargets.ToList();
        chips.Arrange(chips.Width);
        chips.Invalidate();
    }

    void SyncTarget()
    {
        if (string.IsNullOrWhiteSpace(settings.WindowProcess))
        {
            windowDd.Text = L.S("Follow the foreground window", "Öndeki pencereyi izle");
            windowDd.Detail = "";
            targetHint.Text = L.S("Reads whichever window is active. While this window is in front, the last active window is used.",
                                  "Hangi pencere etkinse onu okur. Bu pencere öndeyken en son etkin olan pencere kullanılır.");
        }
        else
        {
            var win = Native.OpenWindows().FirstOrDefault(w => w.Process.Equals(settings.WindowProcess, StringComparison.OrdinalIgnoreCase));
            windowDd.Text = win.Handle != IntPtr.Zero ? Shorten(win.Title, 48) : settings.WindowProcess;
            windowDd.Detail = settings.WindowProcess + ".exe";
            targetHint.Text = win.Handle != IntPtr.Zero
                ? L.S("Always reads this program's window, even when it is in the background.", "Bu programın penceresini, arka planda olsa bile her zaman okur.")
                : L.S("This program is not running right now. It is picked up as soon as it starts.", "Bu program şu an çalışmıyor. Başladığı anda kullanılır.");
        }
        windowDd.Invalidate();
        targetHint.Invalidate();
    }

    void SyncRegion()
    {
        diagram.L = settings.RegionLeft; diagram.T = settings.RegionTop; diagram.W = settings.RegionWidth; diagram.H = settings.RegionHeight;
        diagram.Invalidate();
        double[] v = [settings.RegionLeft, settings.RegionTop, settings.RegionWidth, settings.RegionHeight];
        for (int i = 0; i < 4; i++) { ratioBlocks[i].Text = $"{v[i] * 100:0.#}%"; ratioBlocks[i].Invalidate(); }
    }

    void SyncTuning()
    {
        brightness.SetSilently(settings.TextBrightness);
        fontSize.SetSilently((int)Math.Round(settings.FontSize));
        opacity.SetSilently((int)Math.Round(settings.OverlayOpacity * 100));
        boxOpacity.SetSilently((int)Math.Round(settings.BoxOpacity * 100));
        interval.SetSilently(settings.IntervalMs);
        swatches.Value = settings.BoxColorValue();
        swatches.Invalidate();
        position.SetSilently(settings.OverlayPosition == "Above" ? 1 : 0);
        sample.Invalidate();
    }

    void OnPreview(PreviewFrame f)
    {
        if (IsDisposed || !Visible)
        {
            f.Image?.Dispose();
            return;
        }
        ApplyPreview(f);
    }

    void ApplyPreview(PreviewFrame f)
    {
        bool showImage = f.State is PreviewState.NoText or PreviewState.Reading or PreviewState.Text or PreviewState.Failed;
        if (showImage && f.Image != null) previewBox.SetImage(f.Image);
        else
        {
            f.Image?.Dispose();
            if (!showImage) previewBox.SetImage(null);
        }
        previewBox.Placeholder = f.State switch
        {
            PreviewState.Off => L.S("Translation is off. Turn it on with the switch at the top or Ctrl+Alt+T.", "Çeviri kapalı. Üstteki anahtarla ya da Ctrl+Alt+T ile açın."),
            PreviewState.Paused => L.S("Paused while the region is being picked.", "Alan seçilirken duraklatıldı."),
            PreviewState.NoOcr => L.S("No Windows OCR language is installed for the source language.", "Kaynak dil için yüklü bir Windows OCR dili yok."),
            _ => string.IsNullOrWhiteSpace(settings.WindowProcess)
                ? L.S("No window to read yet. Click your game window once, then come back here.", "Henüz okunacak pencere yok. Oyun pencerenize bir kez tıklayıp buraya dönün.")
                : L.S($"Waiting for {settings.WindowProcess}.exe…", $"{settings.WindowProcess}.exe bekleniyor…"),
        };
        previewBox.Invalidate();
        if (f.State != PreviewState.Reading || f.Ocr.Length > 0) ocrBlock.Text = f.State is PreviewState.NoText ? "" : f.Ocr;
        ocrBlock.Empty = f.State == PreviewState.NoText ? L.S("No subtitle text in the region", "Alanda altyazı yazısı yok") : "—";
        trBlock.Text = f.State is PreviewState.Text ? f.Translation : f.State is PreviewState.Failed ? overlay.TranslationError : f.State is PreviewState.Reading ? trBlock.Text : "";
        ocrBlock.Invalidate();
        trBlock.Invalidate();
        string state = f.State switch
        {
            PreviewState.Text => L.S("Translated", "Çevrildi"),
            PreviewState.Reading => L.S("Reading…", "Okunuyor…"),
            PreviewState.NoText => L.S("Watching", "İzleniyor"),
            PreviewState.Off => L.S("Off", "Kapalı"),
            PreviewState.Paused => L.S("Paused", "Duraklatıldı"),
            PreviewState.NoOcr => L.S("No OCR language", "OCR dili yok"),
            PreviewState.Failed => L.S("Translation failed", "Çeviri başarısız"),
            _ => L.S("No target window", "Hedef pencere yok"),
        };
        previewStatus.Text = f.Target.Length > 0 ? $"{state} · {f.Target}" : state;
        previewStatus.Color = f.State is PreviewState.Text ? Theme.Good : f.State is PreviewState.NoOcr ? Theme.Warn : f.State is PreviewState.Failed ? Theme.Bad : null;
        previewStatus.Invalidate();
    }

    // ---------------------------------------------------------------- actions

    async Task PickRegionAsync()
    {
        var (handle, rect) = overlay.CurrentTarget();
        if (handle == IntPtr.Zero || rect.IsEmpty)
        {
            InfoDialog.Show(this, L.S("Pick region", "Alanı seç"), string.IsNullOrWhiteSpace(settings.WindowProcess)
                ? L.S("There is no game window to draw on yet. Switch to your game (windowed or borderless) once, then press \"Pick region\" again.",
                      "Henüz üzerine çizilecek bir oyun penceresi yok. Oyununuza (pencereli ya da kenarlıksız) bir kez geçin, sonra \"Alanı seç\"e yeniden basın.")
                : L.S($"The window of {settings.WindowProcess}.exe was not found (or it is minimised).", $"{settings.WindowProcess}.exe penceresi bulunamadı (ya da simge durumunda)."));
            return;
        }
        overlay.Paused = true;
        overlay.HideAll();
        Hide();
        Bitmap? shot = null;
        try
        {
            Native.SetForegroundWindow(handle);
            await Task.Delay(450);
            rect = Native.ClientRectOnScreen(handle);
            if (rect.IsEmpty) return;
            shot = new Bitmap(rect.Width, rect.Height);
            using (var g = Graphics.FromImage(shot)) g.CopyFromScreen(rect.Location, Point.Empty, rect.Size);
            using var picker = new RegionPicker(shot, rect, settings.RegionLeft, settings.RegionTop, settings.RegionWidth, settings.RegionHeight);
            if (picker.ShowDialog() == DialogResult.OK)
            {
                settings.RegionLeft = picker.RLeft;
                settings.RegionTop = picker.RTop;
                settings.RegionWidth = picker.RWidth;
                settings.RegionHeight = picker.RHeight;
                settings.Normalize();
                settings.Save();
                Log.Write($"region set: {settings.RegionLeft:0.####} {settings.RegionTop:0.####} {settings.RegionWidth:0.####} {settings.RegionHeight:0.####}");
            }
        }
        catch (Exception e) { Log.Write($"region picker error: {e.Message}"); }
        finally
        {
            shot?.Dispose();
            overlay.Paused = false;
            overlay.ApplyTuning();
            SyncRegion();
            ShowAndActivate();
        }
    }

    async Task RunSelfTestAsync()
    {
        testBtn.Enabled = false;
        var oldText = testBtn.Text;
        testBtn.Text = L.S("Testing…", "Test ediliyor…");
        LayoutFooter();
        try
        {
            var (report, ok) = await Task.Run(() => SelfTest.Run(settings));
            ReportDialog.Show(this, L.S("Self-test", "Kendi kendine test"),
                ok ? L.S("All samples were read and translated.", "Tüm örnekler okundu ve çevrildi.")
                   : L.S("Some samples failed – see the details below.", "Bazı örnekler başarısız – ayrıntılar aşağıda."),
                ok ? Theme.Good : Theme.Warn, report);
        }
        catch (Exception e)
        {
            ReportDialog.Show(this, L.S("Self-test", "Kendi kendine test"), L.S("The self-test could not run.", "Test çalıştırılamadı."), Theme.Bad, e.Message);
        }
        finally
        {
            testBtn.Text = oldText;
            testBtn.Enabled = true;
            LayoutFooter();
        }
    }

    // Panels with double buffering (less flicker while scrolling / resizing).
    sealed class BufferedPanel : Panel
    {
        public BufferedPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        }
    }

    sealed class FooterBar : Panel
    {
        public Action<Graphics>? PaintExtra;
        public FooterBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Header;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Theme.Header);
            using var pen = new Pen(Theme.CardBorder);
            e.Graphics.DrawLine(pen, 0, 0, Width, 0);
            PaintExtra?.Invoke(e.Graphics);
        }
    }

    // Strip under the header that offers an available update.
    sealed class UpdateBanner : Panel
    {
        public UpdateBanner()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.AccentSoft;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.AccentSoft);
            float sc = Theme.ScaleFor(DeviceDpi);
            int pad = (int)Math.Round(24 * sc), tile = (int)Math.Round(28 * sc);
            var r = new Rectangle(pad, (Height - tile) / 2, tile, tile);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (var path = Theme.Round(r, 7 * sc))
            using (var b = new SolidBrush(Theme.Accent))
                g.FillPath(b, path);
            TextRenderer.DrawText(g, Theme.Glyph.Download, Theme.IconFont(14 * sc), r, Theme.OnAccent,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            using var pen = new Pen(Theme.CardBorder);
            g.DrawLine(pen, 0, Height - 1, Width, Height - 1);
        }
    }

    // ---------------------------------------------------------------- screenshots (--render-screenshots)

    // Lays the window out at its full content size. The window is never shown.
    public void PrepareSnapshot()
    {
        ClientSize = new Size(S(1200), header.Height + (bannerShown ? banner.Height : 0) + footer.Height + ContentHeight() + S(40));
        PerformLayout();
        LayoutAll();
        LayoutHeader();
        LayoutFooter();
        LayoutBanner();
    }

    // Feeds a preview frame directly (the live preview normally only updates while visible).
    public void ShowSampleFrame(PreviewFrame f) => ApplyPreview(f);

    // Paints the client area into a bitmap by calling each control's own paint code. This does not
    // need a visible window (DrawToBitmap / WM_PRINT skips the children of a hidden window).
    public Bitmap Snapshot()
    {
        int pad = S(20);
        int contentBottom = body.Controls.Cast<Control>().Select(c => c.Bottom).DefaultIfEmpty(0).Max() + pad;
        int bodyH = Math.Max(body.ClientSize.Height, contentBottom);
        int top = header.Height + (bannerShown ? banner.Height : 0);
        var bmp = new Bitmap(ClientSize.Width, top + bodyH + footer.Height, System.Drawing.Imaging.PixelFormat.Format32bppRgb);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Theme.Bg);
        PaintInto(g, header, Point.Empty, new Size(ClientSize.Width, header.Height));
        if (bannerShown) PaintInto(g, banner, new Point(0, header.Height), new Size(ClientSize.Width, banner.Height));
        PaintInto(g, body, new Point(0, top), new Size(ClientSize.Width, bodyH));
        PaintInto(g, footer, new Point(0, top + bodyH), new Size(ClientSize.Width, footer.Height));
        return bmp;
    }

    void PaintInto(Graphics target, Control c, Point at, Size? size = null)
    {
        var sz = size ?? c.Size;
        if (sz.Width <= 0 || sz.Height <= 0) return;
        if (c == banner && !bannerShown) return;
        using var bmp = new Bitmap(sz.Width, sz.Height, System.Drawing.Imaging.PixelFormat.Format32bppRgb);
        using (var g = Graphics.FromImage(bmp))
        {
            var r = new Rectangle(Point.Empty, sz);
            // Greyscale anti-aliasing: ClearType colour fringes look wrong in a PNG that is scaled.
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.Clear(c.BackColor.A == 255 ? c.BackColor : Theme.Bg);
            using (var pe = new PaintEventArgs(g, r)) InvokePaintBackground(c, pe);
            using (var pe = new PaintEventArgs(g, r)) InvokePaint(c, pe);
            for (int i = c.Controls.Count - 1; i >= 0; i--)
            {
                var child = c.Controls[i];
                PaintInto(g, child, child.Location);
            }
        }
        target.DrawImage(bmp, new Rectangle(at, sz), new Rectangle(Point.Empty, sz), GraphicsUnit.Pixel);
    }
}
