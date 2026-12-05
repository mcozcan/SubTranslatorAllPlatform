namespace GameSubtitleTranslator;

// The "Translation service" card (Google, DeepL, DeepSeek, Ollama, any OpenAI-compatible AI) and the
// "Updates" card. Part of the main window; every change applies immediately and is saved.
sealed partial class MainWindow
{
    Card serviceCard = null!, updatesCard = null!;
    DropDown serviceDd = null!, ollamaModelDd = null!;
    readonly Caption[] fieldCaps = new Caption[3];
    readonly InputBox[] fields = new InputBox[3];
    Caption serviceHint = null!, serviceResult = null!;
    FlatButton serviceTestBtn = null!, ollamaRefreshBtn = null!;
    ToggleSwitch autoInstall = null!;
    Caption autoInstallCap = null!;
    List<string> ollamaModels = [];
    bool syncingService;

    static string ServiceName(string id) => id switch
    {
        TranslationServices.DeepL => "DeepL",
        TranslationServices.DeepSeek => "DeepSeek (AI)",
        TranslationServices.Ollama => L.S("Ollama (local AI)", "Ollama (yerel yapay zekâ)"),
        TranslationServices.OpenAi => L.S("OpenAI-compatible AI", "OpenAI uyumlu yapay zekâ"),
        _ => L.S("Google Translate (free)", "Google Çeviri (ücretsiz)"),
    };

    // What field 1..3 hold for the current service: caption, secret?, getter and setter.
    (string Caption, bool Secret, Func<string> Get, Action<string> Set)[] Fields() => settings.TranslationService switch
    {
        TranslationServices.DeepL =>
        [
            (L.S("DeepL API key", "DeepL API anahtarı"), true, () => settings.DeepLKey, v => settings.DeepLKey = v.Trim()),
        ],
        TranslationServices.DeepSeek =>
        [
            (L.S("DeepSeek API key", "DeepSeek API anahtarı"), true, () => settings.DeepSeekKey, v => settings.DeepSeekKey = v.Trim()),
            (L.S("Model", "Model"), false, () => settings.DeepSeekModel, v => settings.DeepSeekModel = v.Trim()),
        ],
        TranslationServices.Ollama =>
        [
            (L.S("Ollama address", "Ollama adresi"), false, () => settings.OllamaUrl, v => settings.OllamaUrl = v.Trim()),
        ],
        TranslationServices.OpenAi =>
        [
            (L.S("Server address", "Sunucu adresi"), false, () => settings.AiUrl, v => settings.AiUrl = v.Trim()),
            (L.S("API key (optional for local servers)", "API anahtarı (yerel sunucularda gerekmez)"), true, () => settings.AiKey, v => settings.AiKey = v.Trim()),
            (L.S("Model", "Model"), false, () => settings.AiModel, v => settings.AiModel = v.Trim()),
        ],
        _ => [],
    };

    void BuildService()
    {
        serviceCard = NewCard(L.S("Translation service", "Çeviri servisi"), Theme.Glyph.Translate);
        serviceDd = Add(serviceCard, new DropDown());
        serviceDd.Items = () => TranslationServices.All.Select(id =>
            new DropDown.Entry(ServiceName(id), id, id == settings.TranslationService));
        serviceDd.Picked += tag =>
        {
            settings.TranslationService = TranslationServices.Normalize(tag as string);
            ServiceSettingsChanged();
            SyncService();
            LayoutAll();
            if (settings.TranslationService == TranslationServices.Ollama) _ = LoadOllamaModelsAsync();
        };
        for (int i = 0; i < 3; i++)
        {
            int index = i;
            fieldCaps[i] = Add(serviceCard, new Caption { TextSize = 13 });
            fields[i] = Add(serviceCard, new InputBox());
            fields[i].Box.TextChanged += (_, _) =>
            {
                if (syncingService) return;
                var def = Fields();
                if (index >= def.Length) return;
                def[index].Set(fields[index].Box.Text);
                ServiceSettingsChanged();
            };
        }
        ollamaModelDd = Add(serviceCard, new DropDown());
        ollamaModelDd.Items = () => ollamaModels.Count == 0
            ? [new DropDown.Entry(L.S("No models found — is Ollama running?", "Model bulunamadı — Ollama çalışıyor mu?"), null, Enabled: false)]
            : ollamaModels.Select(m => new DropDown.Entry(m, m, m.Equals(settings.OllamaModel, StringComparison.OrdinalIgnoreCase)));
        ollamaModelDd.Picked += tag =>
        {
            settings.OllamaModel = tag as string ?? "";
            ServiceSettingsChanged();
            SyncService();
        };
        ollamaRefreshBtn = Add(serviceCard, new FlatButton { Glyph = Theme.Glyph.Refresh });
        tips.SetToolTip(ollamaRefreshBtn, L.S("Look for installed Ollama models", "Kurulu Ollama modellerini ara"));
        ollamaRefreshBtn.Click += async (_, _) => await LoadOllamaModelsAsync();
        serviceHint = Add(serviceCard, new Caption { Wrap = true, TextSize = 12.5f });
        serviceTestBtn = Add(serviceCard, new FlatButton { Glyph = Theme.Glyph.Test, Text = L.S("Test the service", "Servisi dene") });
        serviceTestBtn.Click += async (_, _) => await TestServiceAsync();
        serviceResult = Add(serviceCard, new Caption { Wrap = true, TextSize = 12.5f });
    }

    void BuildUpdates()
    {
        updatesCard = NewCard(L.S("Updates", "Güncellemeler"), Theme.Glyph.Download);
        autoInstall = Add(updatesCard, new ToggleSwitch());
        autoInstallCap = Add(updatesCard, new Caption { Dim = false, TextSize = 13.5f, Wrap = true,
            Text = L.S("Install new versions automatically when the program starts", "Yeni sürümleri program açılırken kendiliğinden kur") });
        autoInstall.CheckedChanged += (_, _) =>
        {
            settings.AutoInstallUpdates = autoInstall.Checked;
            settings.CheckForUpdates = true;
            QueueSave();
        };
        tips.SetToolTip(autoInstall, L.S("Settings and logs are kept. Later checks (every 6 hours) only show the Update button.",
                                         "Ayarlar ve kayıtlar korunur. Sonraki denetimler (6 saatte bir) yalnızca Güncelle düğmesini gösterir."));
    }

    void ServiceSettingsChanged()
    {
        overlay.ServiceChanged();
        serviceResult.Text = "";
        serviceResult.Invalidate();
        QueueSave();
    }

    void SyncService()
    {
        if (serviceCard == null) return;
        syncingService = true;
        try
        {
            serviceDd.Text = ServiceName(settings.TranslationService);
            serviceDd.Invalidate();
            var def = Fields();
            for (int i = 0; i < 3; i++)
            {
                bool used = i < def.Length;
                fieldCaps[i].Visible = fields[i].Visible = used;
                if (!used) continue;
                fieldCaps[i].Text = def[i].Caption;
                fields[i].Box.UseSystemPasswordChar = def[i].Secret;
                if (fields[i].Box.Text != def[i].Get()) fields[i].Box.Text = def[i].Get();
                fieldCaps[i].Invalidate();
            }
            bool ollama = settings.TranslationService == TranslationServices.Ollama;
            ollamaModelDd.Visible = ollamaRefreshBtn.Visible = ollama;
            ollamaModelDd.Text = settings.OllamaModel.Length > 0 ? settings.OllamaModel : L.S("Choose a model", "Model seçin");
            ollamaModelDd.Invalidate();
            serviceTestBtn.Visible = settings.TranslationService != TranslationServices.Google;
            serviceHint.Text = settings.TranslationService switch
            {
                TranslationServices.DeepL => L.S("Free and Pro keys both work (get one at deepl.com/pro-api). The free plan allows 500,000 characters a month.",
                                                 "Ücretsiz ve Pro anahtarlar çalışır (deepl.com/pro-api). Ücretsiz plan ayda 500.000 karaktere izin verir."),
                TranslationServices.DeepSeek => L.S("AI translation with DeepSeek. Get a key at platform.deepseek.com. Model: deepseek-chat.",
                                                    "DeepSeek ile yapay zekâ çevirisi. Anahtarı platform.deepseek.com adresinden alın. Model: deepseek-chat."),
                TranslationServices.Ollama => L.S("Runs on your own computer, free and offline. Install Ollama, then for example: ollama pull qwen2.5:7b",
                                                  "Kendi bilgisayarınızda, ücretsiz ve çevrimdışı çalışır. Ollama'yı kurun, sonra örneğin: ollama pull qwen2.5:7b"),
                TranslationServices.OpenAi => L.S("Works with OpenAI, OpenRouter, Groq, LM Studio and any server with an OpenAI-style API.",
                                                  "OpenAI, OpenRouter, Groq, LM Studio ve OpenAI tarzı API sunan her sunucuyla çalışır."),
                _ => L.S("No account or key needed. Fast, but the quality is plain machine translation.",
                         "Hesap ya da anahtar gerekmez. Hızlıdır ama kalite sade makine çevirisi düzeyindedir."),
            };
            serviceHint.Invalidate();
            autoInstall.SetSilently(settings.AutoInstallUpdates);
        }
        finally { syncingService = false; }
    }

    async Task LoadOllamaModelsAsync()
    {
        var found = await Translator.OllamaModelsAsync(settings.OllamaUrl);
        if (IsDisposed) return;
        ollamaModels = found;
        if (settings.OllamaModel.Length == 0 && found.Count > 0)
        {
            settings.OllamaModel = found[0];
            ServiceSettingsChanged();
        }
        SyncService();
    }

    async Task TestServiceAsync()
    {
        serviceTestBtn.Enabled = false;
        serviceResult.Color = null;
        serviceResult.Text = L.S("Testing…", "Deneniyor…");
        serviceResult.Invalidate();
        try
        {
            var probe = new Translator(settings);
            probe.SetLanguages("en", Languages.IsAuto(settings.TargetLanguage) || settings.TargetLanguage.Equals("en", StringComparison.OrdinalIgnoreCase) ? "tr" : settings.TargetLanguage);
            var result = await probe.TranslateAsync("Meet me at the old train station at midnight.");
            if (IsDisposed) return;
            if (!string.IsNullOrWhiteSpace(result)) { serviceResult.Color = Theme.Good; serviceResult.Text = "✓ " + result; }
            else { serviceResult.Color = Theme.Bad; serviceResult.Text = probe.LastError.Length > 0 ? probe.LastError : L.S("No translation came back.", "Çeviri gelmedi."); }
        }
        finally
        {
            if (!IsDisposed) { serviceTestBtn.Enabled = true; serviceResult.Invalidate(); LayoutAll(); }
        }
    }

    int LayoutService(int w)
    {
        var c = serviceCard;
        int p = c.Pad, y = c.ContentTop, iw = w - 2 * p;
        serviceDd.SetBounds(p, y, iw, S(38)); y += S(38) + S(14);
        var def = Fields();
        for (int i = 0; i < 3; i++)
        {
            if (i >= def.Length) continue;
            // For Ollama the second row is the model picker, drawn below the address field.
            fieldCaps[i].SetBounds(p, y, iw, S(18)); y += S(24);
            fields[i].SetBounds(p, y, iw, S(36)); y += S(36) + S(12);
        }
        if (settings.TranslationService == TranslationServices.Ollama)
        {
            ollamaModelDd.SetBounds(p, y, iw - S(46), S(38));
            ollamaRefreshBtn.SetBounds(p + iw - S(38), y, S(38), S(38));
            y += S(38) + S(12);
        }
        serviceHint.SetBounds(p, y, iw, S(54)); y += S(54) + S(6);
        if (serviceTestBtn.Visible)
        {
            serviceTestBtn.SetBounds(p, y, iw, S(38)); y += S(38) + S(8);
            serviceResult.SetBounds(p, y, iw, S(40)); y += S(40);
        }
        return y + S(14);
    }

    int LayoutUpdates(int w)
    {
        var c = updatesCard;
        int p = c.Pad, y = c.ContentTop, iw = w - 2 * p;
        autoInstall.SetBounds(p - S(2), y, S(48), S(28));
        autoInstallCap.SetBounds(p + S(56), y - S(2), iw - S(56), S(40));
        y += S(40);
        return y + S(14);
    }
}
