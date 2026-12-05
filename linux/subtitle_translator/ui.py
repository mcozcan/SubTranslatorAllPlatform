"""The settings window (Tkinter / ttk). Every change applies immediately and is saved."""
import re
import threading
import tkinter as tk
import webbrowser
from tkinter import colorchooser, messagebox, ttk

from . import AUTHOR_NAME, AUTHOR_URL, REPO_URL, __version__, capture, i18n, languages
from . import translation as tr
from .i18n import S


def service_name(sid: str) -> str:
    return {
        tr.DEEPL: "DeepL",
        tr.DEEPSEEK: "DeepSeek (AI)",
        tr.OLLAMA: S("Ollama (local AI)", "Ollama (yerel yapay zekâ)"),
        tr.OPENAI: S("OpenAI-compatible AI", "OpenAI uyumlu yapay zekâ"),
    }.get(sid, S("Google Translate (free)", "Google Çeviri (ücretsiz)"))


def service_hint(sid: str) -> str:
    return {
        tr.DEEPL: S("Free and Pro keys both work (deepl.com/pro-api). The free plan allows 500,000 characters a month.",
                    "Ücretsiz ve Pro anahtarlar çalışır (deepl.com/pro-api). Ücretsiz plan ayda 500.000 karaktere izin verir."),
        tr.DEEPSEEK: S("AI translation with DeepSeek. Get a key at platform.deepseek.com. Model: deepseek-chat.",
                       "DeepSeek ile yapay zekâ çevirisi. Anahtarı platform.deepseek.com adresinden alın. Model: deepseek-chat."),
        tr.OLLAMA: S("Runs on your own computer, free and offline. Install Ollama, then for example: ollama pull qwen2.5:7b",
                     "Kendi bilgisayarınızda, ücretsiz ve çevrimdışı çalışır. Ollama'yı kurun, sonra örneğin: ollama pull qwen2.5:7b"),
        tr.OPENAI: S("Works with OpenAI, OpenRouter, Groq, LM Studio and any server with an OpenAI-style API.",
                     "OpenAI, OpenRouter, Groq, LM Studio ve OpenAI tarzı API sunan her sunucuyla çalışır."),
    }.get(sid, S("No account or key needed. Fast, but the quality is plain machine translation.",
                 "Hesap ya da anahtar gerekmez. Hızlıdır ama kalite sade makine çevirisi düzeyindedir."))


def service_fields(sid: str):
    """(caption, secret, settings attribute) rows for a service."""
    if sid == tr.DEEPL:
        return [(S("DeepL API key", "DeepL API anahtarı"), True, "DeepLKey")]
    if sid == tr.DEEPSEEK:
        return [(S("DeepSeek API key", "DeepSeek API anahtarı"), True, "DeepSeekKey"), (S("Model", "Model"), False, "DeepSeekModel")]
    if sid == tr.OLLAMA:
        return [(S("Ollama address", "Ollama adresi"), False, "OllamaUrl")]
    if sid == tr.OPENAI:
        return [(S("Server address", "Sunucu adresi"), False, "AiUrl"),
                (S("API key (optional for local servers)", "API anahtarı (yerel sunucularda gerekmez)"), True, "AiKey"),
                (S("Model", "Model"), False, "AiModel")]
    return []


def status_text(state: str) -> str:
    return {
        "off": S("Translation is off", "Çeviri kapalı"),
        "paused": S("Paused while the region is being picked", "Alan seçilirken duraklatıldı"),
        "notarget": S("No window to read yet. Click your player or game once.", "Henüz okunacak pencere yok. Oynatıcınıza ya da oyununuza bir kez tıklayın."),
        "noocr": S("Tesseract has no language data for the source language", "Tesseract'ta kaynak dil için veri yok"),
        "notesseract": S("tesseract is not installed (sudo apt install tesseract-ocr)", "tesseract kurulu değil (sudo apt install tesseract-ocr)"),
        "missingtool": S("A needed tool is missing", "Gerekli bir araç eksik"),
        "notext": S("Watching", "İzleniyor"),
        "reading": S("Reading…", "Okunuyor…"),
        "translated": S("Translated", "Çevrildi"),
        "failed": S("Translation failed", "Çeviri başarısız"),
        "error": S("Error", "Hata"),
    }.get(state, state)


def code_of(text: str) -> str:
    """"Türkçe (tr)" -> "tr"; "Auto-detect (auto)" -> "auto"; a bare code stays as it is."""
    m = re.search(r"\(([^()]+)\)\s*$", text.strip())
    return m.group(1).strip() if m else text.strip()


class SettingsWindow:
    def __init__(self, app):
        self.app, self.root, self.s = app, app.root, app.settings
        self.ollama_models = []
        style = ttk.Style()
        try:
            style.theme_use("clam")
        except tk.TclError:
            pass
        self.build()

    # ------------------------------------------------------------ helpers
    def link(self, parent, text, url):
        lb = tk.Label(parent, text=text, fg="#2f6fdf", cursor="hand2", font=("TkDefaultFont", 10, "underline"))
        lb.bind("<Button-1>", lambda _e: webbrowser.open(url))
        return lb

    def card(self, parent, title):
        f = ttk.LabelFrame(parent, text=title, padding=10)
        f.pack(fill="x", pady=(0, 10))
        return f

    def label(self, parent, text, wrap=0, dim=False):
        lb = ttk.Label(parent, text=text, wraplength=wrap or 0, justify="left")
        if dim:
            lb.configure(foreground="#777777")
        lb.pack(anchor="w", pady=(6, 0), fill="x")
        return lb

    def slider(self, parent, caption, lo, hi, value, on_change, fmt, step=1):
        fr = ttk.Frame(parent)
        fr.pack(fill="x", pady=(6, 0))
        top = ttk.Frame(fr)
        top.pack(fill="x")
        ttk.Label(top, text=caption).pack(side="left")
        val = ttk.Label(top, text=fmt(value))
        val.pack(side="right")

        def cmd(v):
            x = int(round(float(v) / step) * step)
            val.config(text=fmt(x))
            on_change(x)
        sc = ttk.Scale(fr, from_=lo, to=hi, value=value, command=cmd)
        sc.pack(fill="x")
        return sc

    # ------------------------------------------------------------ build
    def build(self):
        for child in self.root.winfo_children():
            if isinstance(child, tk.Toplevel):
                continue          # keep the translation box
            child.destroy()
        self.root.configure(padx=12, pady=10)
        self.header()
        self.banner = ttk.Frame(self.root, padding=8)
        self.banner_text = ttk.Label(self.banner)
        self.banner_text.pack(side="left", fill="x", expand=True)
        self.banner_btn = ttk.Button(self.banner, command=self.app.install_update)
        self.banner_btn.pack(side="right")
        self.body = ttk.Frame(self.root)
        self.body.pack(fill="both", expand=True, pady=(8, 0))
        cols = []
        for i in range(3):
            c = ttk.Frame(self.body)
            c.grid(row=0, column=i, sticky="nsew", padx=6)
            self.body.columnconfigure(i, weight=1, uniform="col")
            cols.append(c)
        self.languages_card(cols[0])
        self.service_card(cols[0])
        self.target_card(cols[0])
        self.preview_card(cols[1])
        self.region_card(cols[1])
        self.look_card(cols[2])
        self.reading_card(cols[2])
        self.updates_card(cols[2])
        self.footer()
        self.refresh_header()
        self.refresh_update()
        self.root.minsize(980, 640)

    def header(self):
        h = ttk.Frame(self.root)
        h.pack(fill="x")
        ttk.Label(h, text=S("SubTranslator", "SubTranslator"), font=("TkDefaultFont", 15, "bold")).pack(side="left")
        self.on_var = tk.BooleanVar(value=self.app.engine.enabled)
        ttk.Checkbutton(h, text=S("On", "Açık"), variable=self.on_var, command=lambda: self.app.set_enabled(self.on_var.get())).pack(side="right")
        self.ui_lang = ttk.Combobox(h, state="readonly", width=9, values=["English", "Türkçe"])
        self.ui_lang.set("Türkçe" if i18n.is_tr() else "English")
        self.ui_lang.pack(side="right", padx=10)
        self.ui_lang.bind("<<ComboboxSelected>>", self.on_ui_language)
        self.pair_label = ttk.Label(h, font=("TkDefaultFont", 11, "bold"))
        self.pair_label.pack(side="right", padx=10)
        self.header_status = ttk.Label(self.root, foreground="#777777")
        self.header_status.pack(anchor="w")

    def on_ui_language(self, _e):
        self.s.UiLanguage = "tr" if self.ui_lang.get() == "Türkçe" else "en"
        self.s.save()
        i18n.init(self.s.UiLanguage)
        self.root.after(0, self.build)

    def refresh_header(self):
        if not hasattr(self, "pair_label"):
            return
        pair = languages.pair(self.s.SourceLanguage, self.s.TargetLanguage)
        self.pair_label.config(text=pair)
        self.on_var.set(self.app.engine.enabled)
        if self.s.read_only:
            msg = S("settings.json could not be read – changes are not saved", "settings.json okunamadı – değişiklikler kaydedilmiyor")
        elif self.app.engine.enabled:
            where = (S("following the foreground window", "öndeki pencere izleniyor") if not self.s.WindowProcess
                     else S(f"watching {self.s.WindowProcess}", f"{self.s.WindowProcess} izleniyor"))
            msg = S(f"Translating {pair} · {where}", f"Çeviri {pair} · {where}")
        else:
            msg = S("Paused – turn it on with the switch or Ctrl+Alt+T", "Duraklatıldı – anahtarla ya da Ctrl+Alt+T ile açın")
        self.header_status.config(text=msg)

    # ------------------------------------------------------------ languages
    def lang_values(self, source):
        vals = [f"{n} ({c})" for c, n in languages.COMMON]
        return ([S("Auto-detect", "Otomatik algıla") + " (auto)"] + vals) if source else vals

    def lang_display(self, code):
        if languages.is_auto(code):
            return S("Auto-detect", "Otomatik algıla") + " (auto)"
        return f"{languages.name(code)} ({code})"

    def languages_card(self, parent):
        c = self.card(parent, S("Languages", "Diller"))
        self.label(c, S("Translate from", "Kaynak dil (altyazının dili)"))
        self.src = ttk.Combobox(c, values=self.lang_values(True))
        self.src.set(self.lang_display(self.s.SourceLanguage))
        self.src.pack(fill="x")
        self.label(c, S("Translate to", "Hedef dil (çeviri dili)"))
        self.dst = ttk.Combobox(c, values=self.lang_values(False))
        self.dst.set(self.lang_display(self.s.TargetLanguage))
        self.dst.pack(fill="x")
        for cb in (self.src, self.dst):
            cb.bind("<<ComboboxSelected>>", self.apply_languages)
            cb.bind("<Return>", self.apply_languages)
            cb.bind("<FocusOut>", self.apply_languages)
        self.label(c, S("Favourites (Ctrl+Alt+L switches between them)", "Favoriler (Ctrl+Alt+L aralarında geçiş yapar)"))
        self.fav = ttk.Entry(c)
        self.fav.insert(0, ", ".join(self.s.FavoriteTargets))
        self.fav.pack(fill="x")
        self.fav.bind("<FocusOut>", self.apply_favourites)
        self.fav.bind("<Return>", self.apply_favourites)
        self.label(c, S("Language codes separated by commas, for example: tr, en, de",
                        "Virgülle ayrılmış dil kodları, örneğin: tr, en, de"), wrap=300, dim=True)

    def apply_languages(self, _e=None):
        src, dst = code_of(self.src.get()), code_of(self.dst.get())
        if not (languages.is_auto(src) or languages.is_valid(src)):
            src = self.s.SourceLanguage
        if not languages.is_valid(dst):
            dst = self.s.TargetLanguage
        self.src.set(self.lang_display(src))
        self.dst.set(self.lang_display(dst))
        if (src.lower(), dst.lower()) != (self.s.SourceLanguage.lower(), self.s.TargetLanguage.lower()):
            self.app.set_languages(src, dst)

    def apply_favourites(self, _e=None):
        self.s.FavoriteTargets = [c for c in re.split(r"[,\s]+", self.fav.get()) if languages.is_valid(c)]
        self.app.save_soon()

    # ------------------------------------------------------------ service
    def service_card(self, parent):
        c = self.card(parent, S("Translation service", "Çeviri servisi"))
        self.service_dd = ttk.Combobox(c, state="readonly", values=[service_name(i) for i in tr.ALL])
        self.service_dd.set(service_name(self.s.TranslationService))
        self.service_dd.pack(fill="x")
        self.service_dd.bind("<<ComboboxSelected>>", self.on_service)
        self.fields_frame = ttk.Frame(c)
        self.fields_frame.pack(fill="x")
        self.hint = self.label(c, "", wrap=300, dim=True)
        self.test_btn = ttk.Button(c, text=S("Test the service", "Servisi dene"), command=self.test_service)
        self.test_result = ttk.Label(c, wraplength=300, justify="left")
        self.render_fields()

    def on_service(self, _e):
        idx = self.service_dd.current()
        if idx >= 0:
            self.s.TranslationService = tr.ALL[idx]
            self.app.service_changed()
            self.render_fields()
            if self.s.TranslationService == tr.OLLAMA:
                self.load_ollama_models()

    def render_fields(self):
        for w in self.fields_frame.winfo_children():
            w.destroy()
        self.ollama_dd = None
        sid = self.s.TranslationService
        for caption, secret, attr in service_fields(sid):
            ttk.Label(self.fields_frame, text=caption).pack(anchor="w", pady=(6, 0))
            e = ttk.Entry(self.fields_frame, show="•" if secret else "")
            e.insert(0, getattr(self.s, attr))
            e.pack(fill="x")
            e.bind("<KeyRelease>", lambda _ev, a=attr, ent=e: self.set_field(a, ent.get()))
        if sid == tr.OLLAMA:
            ttk.Label(self.fields_frame, text=S("Model", "Model")).pack(anchor="w", pady=(6, 0))
            row = ttk.Frame(self.fields_frame)
            row.pack(fill="x")
            self.ollama_dd = ttk.Combobox(row, values=self.ollama_models)
            self.ollama_dd.set(self.s.OllamaModel)
            self.ollama_dd.pack(side="left", fill="x", expand=True)
            self.ollama_dd.bind("<<ComboboxSelected>>", lambda _e: self.set_field("OllamaModel", self.ollama_dd.get()))
            self.ollama_dd.bind("<KeyRelease>", lambda _e: self.set_field("OllamaModel", self.ollama_dd.get()))
            ttk.Button(row, text="⟳", width=3, command=self.load_ollama_models).pack(side="left", padx=(4, 0))
        self.hint.config(text=service_hint(sid))
        self.test_result.config(text="")
        self.test_btn.pack_forget()
        self.test_result.pack_forget()
        if sid != tr.GOOGLE:
            self.test_btn.pack(fill="x", pady=(8, 0))
            self.test_result.pack(fill="x", pady=(4, 0))

    def set_field(self, attr, value):
        setattr(self.s, attr, value.strip())
        self.app.service_changed()

    def load_ollama_models(self):
        url = self.s.OllamaUrl

        def work():
            found = tr.ollama_models(url)
            self.app.call(lambda: self.got_ollama_models(found))
        threading.Thread(target=work, daemon=True).start()

    def got_ollama_models(self, found):
        self.ollama_models = found
        dd = self.ollama_dd
        if dd is None or self.s.TranslationService != tr.OLLAMA:
            return
        try:
            dd.configure(values=found)
            if not self.s.OllamaModel and found:
                self.s.OllamaModel = found[0]
                dd.set(found[0])
                self.app.service_changed()
            if not found:
                self.test_result.config(text=S("No models found — is Ollama running?", "Model bulunamadı — Ollama çalışıyor mu?"),
                                        foreground="#c0392b")
        except tk.TclError:
            pass

    def test_service(self):
        self.test_btn.state(["disabled"])
        self.test_result.config(text=S("Testing…", "Deneniyor…"), foreground="#777777")
        target = "tr" if languages.is_auto(self.s.TargetLanguage) or self.s.TargetLanguage.lower() == "en" else self.s.TargetLanguage

        def work():
            probe = tr.Translator(self.s)
            probe.set_languages("en", target)
            out = probe.translate("Meet me at the old train station at midnight.")
            err = probe.last_error or S("No translation came back.", "Çeviri gelmedi.")
            self.app.call(lambda: self.test_done(out, err))
        threading.Thread(target=work, daemon=True).start()

    def test_done(self, out, err):
        try:
            self.test_btn.state(["!disabled"])
            self.test_result.config(text=("✓ " + out) if out else err, foreground="#27a05a" if out else "#c0392b")
        except tk.TclError:
            pass

    # ------------------------------------------------------------ target window
    def target_card(self, parent):
        c = self.card(parent, S("Target window", "Hedef pencere"))
        row = ttk.Frame(c)
        row.pack(fill="x")
        self.win_dd = ttk.Combobox(row, state="readonly")
        self.win_dd.pack(side="left", fill="x", expand=True)
        ttk.Button(row, text="⟳", width=3, command=self.refresh_windows).pack(side="left", padx=(4, 0))
        self.win_dd.bind("<<ComboboxSelected>>", self.pick_window)
        self.win_follow = S("Follow the foreground window", "Öndeki pencereyi izle")
        self.refresh_windows()
        self.label(c, S("Wayland (grim) reads the whole screen; a program name only works on X11.",
                        "Wayland'da (grim) tüm ekran okunur; program adı yalnızca X11'de çalışır."), wrap=300, dim=True)

    def refresh_windows(self):
        names = []
        if capture.session_kind(self.s.CaptureBackend) == "x11" and not capture.missing_tools("x11"):
            names = sorted({w.process for w in capture.list_windows() if w.process})
        values = [self.win_follow] + names
        if self.s.WindowProcess and self.s.WindowProcess not in names:
            values.append(self.s.WindowProcess)
        self.win_dd.configure(values=values)
        self.win_dd.set(self.s.WindowProcess or self.win_follow)

    def pick_window(self, _e):
        v = self.win_dd.get()
        self.s.WindowProcess = "" if v == self.win_follow else v
        self.app.service_changed()
        self.refresh_header()

    # ------------------------------------------------------------ preview
    def preview_card(self, parent):
        c = self.card(parent, S("Live preview", "Canlı önizleme"))
        ttk.Label(c, text=S("READ (OCR)", "OKUNAN (OCR)"), foreground="#777777").pack(anchor="w")
        self.ocr_label = ttk.Label(c, text="—", wraplength=300, justify="left", font=("TkDefaultFont", 11))
        self.ocr_label.pack(anchor="w", fill="x", pady=(0, 8))
        ttk.Label(c, text=S("TRANSLATION", "ÇEVİRİ"), foreground="#777777").pack(anchor="w")
        self.tr_label = ttk.Label(c, text="—", wraplength=300, justify="left", font=("TkDefaultFont", 11, "bold"))
        self.tr_label.pack(anchor="w", fill="x", pady=(0, 8))
        self.status_label = ttk.Label(c, text="", wraplength=300, justify="left")
        self.status_label.pack(anchor="w", fill="x")
        self.slider(c, S("Text brightness threshold", "Metin parlaklık eşiği"), 0, 255, self.s.TextBrightness,
                    lambda v: self.set_value("TextBrightness", v), lambda v: str(v))

    def update_status(self, d):
        if not hasattr(self, "status_label"):
            return
        state = d["state"]
        self.ocr_label.config(text=d["ocr"] or "—")
        if state == "failed":
            self.tr_label.config(text=d["error"] or "—")
        elif state == "translated":
            self.tr_label.config(text=d["translation"] or "—")
        elif state != "reading":
            self.tr_label.config(text="—")
        text = status_text(state)
        if state == "missingtool":
            text += ": " + d["translation"]
        if state == "error" and d["error"]:
            text += ": " + d["error"]
        if d["target"]:
            text += " · " + d["target"]
        color = {"translated": "#27a05a", "failed": "#c0392b", "error": "#c0392b", "noocr": "#d68910",
                 "notesseract": "#d68910", "missingtool": "#d68910"}.get(state, "#333333")
        self.status_label.config(text=text, foreground=color)

    # ------------------------------------------------------------ region
    def region_card(self, parent):
        c = self.card(parent, S("Subtitle region", "Altyazı alanı"))
        grid = ttk.Frame(c)
        grid.pack(fill="x")
        self.region_vars = {}
        items = (("RegionLeft", S("Left %", "Sol %")), ("RegionTop", S("Top %", "Üst %")),
                 ("RegionWidth", S("Width %", "Genişlik %")), ("RegionHeight", S("Height %", "Yükseklik %")))
        for i, (attr, cap) in enumerate(items):
            ttk.Label(grid, text=cap).grid(row=i // 2 * 2, column=i % 2, sticky="w", padx=4)
            var = tk.StringVar(value=f"{getattr(self.s, attr) * 100:.0f}")
            sp = ttk.Spinbox(grid, from_=0, to=100, width=6, textvariable=var, command=self.apply_region)
            sp.grid(row=i // 2 * 2 + 1, column=i % 2, sticky="w", padx=4, pady=(0, 6))
            sp.bind("<FocusOut>", self.apply_region)
            sp.bind("<Return>", self.apply_region)
            self.region_vars[attr] = var
        btns = ttk.Frame(c)
        btns.pack(fill="x", pady=(4, 0))
        ttk.Button(btns, text=S("Pick region", "Alanı seç"), command=self.pick_region).pack(side="left", fill="x", expand=True)
        ttk.Button(btns, text=S("Default", "Varsayılan"), command=self.reset_region).pack(side="left", padx=(6, 0))

    def apply_region(self, _e=None):
        try:
            v = {k: float(var.get()) / 100.0 for k, var in self.region_vars.items()}
        except ValueError:
            self.sync_region()
            return
        for k, val in v.items():
            setattr(self.s, k, val)
        self.s.normalize()
        self.sync_region()
        self.app.save_soon()

    def sync_region(self):
        for k, var in self.region_vars.items():
            var.set(f"{getattr(self.s, k) * 100:.0f}")

    def reset_region(self):
        self.s.RegionLeft, self.s.RegionTop, self.s.RegionWidth, self.s.RegionHeight = 0.12, 0.76, 0.76, 0.20
        self.sync_region()
        self.app.save_soon()

    def pick_region(self):
        """Draw the subtitle area on a frozen image of the target window."""
        win = self.app.engine.target
        title = S("Pick region", "Alanı seç")
        if win is None:
            messagebox.showinfo(title, S("There is no window to draw on yet. Switch to your player or game once, then try again.",
                                         "Henüz üzerine çizilecek bir pencere yok. Oynatıcınıza ya da oyununuza bir kez geçip yeniden deneyin."),
                                parent=self.root)
            return
        try:
            from PIL import ImageTk
        except ImportError:
            messagebox.showinfo(title, S("Install python3-pil.imagetk to use this.", "Bunun için python3-pil.imagetk kurun."), parent=self.root)
            return
        self.app.engine.paused = True
        self.app.overlay.hide()
        self.root.withdraw()

        def shoot():
            try:
                img = capture.grab((win.x, win.y, win.w, win.h), self.app.engine.kind)
            except Exception:
                img = None
            if img is None:
                self.root.deiconify()
                self.app.engine.paused = False
                return
            self.draw_picker(win, img, ImageTk)
        self.root.after(450, shoot)

    def draw_picker(self, win, img, ImageTk):
        top = tk.Toplevel(self.root)
        top.overrideredirect(True)
        top.geometry(f"{win.w}x{win.h}+{win.x}+{win.y}")
        top.attributes("-topmost", True)
        photo = ImageTk.PhotoImage(img)
        cv = tk.Canvas(top, width=win.w, height=win.h, highlightthickness=0, cursor="crosshair")
        cv.pack()
        cv.create_image(0, 0, image=photo, anchor="nw")
        cv.photo = photo
        s = self.s
        cv.create_text(win.w // 2, 24, fill="#ffff66", font=("TkDefaultFont", 14, "bold"),
                       text=S("Drag a rectangle around the subtitles · Esc cancels", "Altyazıların etrafına bir dikdörtgen çizin · Esc iptal"))
        cv.create_rectangle(win.w * s.RegionLeft, win.h * s.RegionTop, win.w * (s.RegionLeft + s.RegionWidth),
                            win.h * (s.RegionTop + s.RegionHeight), outline="#ff4444", width=2, dash=(4, 3))
        state = {"x0": 0, "y0": 0, "rect": None}

        def close():
            top.destroy()
            self.root.deiconify()
            self.app.engine.paused = False

        def down(e):
            state["x0"], state["y0"] = e.x, e.y
            if state["rect"]:
                cv.delete(state["rect"])
            state["rect"] = cv.create_rectangle(e.x, e.y, e.x, e.y, outline="#ff4444", width=2)

        def move(e):
            if state["rect"]:
                cv.coords(state["rect"], state["x0"], state["y0"], e.x, e.y)

        def up(e):
            x0, x1 = sorted((state["x0"], e.x))
            y0, y1 = sorted((state["y0"], e.y))
            if x1 - x0 > 8 and y1 - y0 > 8:
                s.RegionLeft, s.RegionTop = x0 / win.w, y0 / win.h
                s.RegionWidth, s.RegionHeight = (x1 - x0) / win.w, (y1 - y0) / win.h
                s.normalize()
                self.sync_region()
                self.app.save_soon()
            close()
        cv.bind("<ButtonPress-1>", down)
        cv.bind("<B1-Motion>", move)
        cv.bind("<ButtonRelease-1>", up)
        top.bind("<Escape>", lambda _e: close())
        top.focus_force()

    # ------------------------------------------------------------ look / reading / updates
    def set_value(self, attr, value):
        setattr(self.s, attr, value)
        self.app.save_soon()
        self.app.overlay.refresh()

    def look_card(self, parent):
        c = self.card(parent, S("Translation box", "Çeviri kutusu"))
        self.slider(c, S("Font size", "Yazı boyutu"), 10, 60, self.s.FontSize, lambda v: self.set_value("FontSize", v), lambda v: f"{v} pt")
        self.slider(c, S("Overlay opacity", "Kutunun opaklığı"), 20, 100, round(self.s.OverlayOpacity * 100),
                    lambda v: self.set_value("OverlayOpacity", v / 100.0), lambda v: f"{v}%")
        self.slider(c, S("Background opacity", "Arka plan opaklığı"), 0, 100, round(self.s.BoxOpacity * 100),
                    lambda v: self.set_value("BoxOpacity", v / 100.0), lambda v: f"{v}%")
        row = ttk.Frame(c)
        row.pack(fill="x", pady=(8, 0))
        ttk.Label(row, text=S("Background colour", "Arka plan rengi")).pack(side="left")
        self.swatch = tk.Button(row, width=4, bg=self.s.BoxColor, activebackground=self.s.BoxColor, command=self.pick_colour)
        self.swatch.pack(side="right")
        self.label(c, S("Position", "Konum"))
        self.pos_var = tk.StringVar(value=self.s.OverlayPosition)
        for value, text in (("Above", S("Above the subtitle (recommended)", "Altyazının yukarısına (önerilen)")),
                            ("Over", S("Over the subtitle", "Altyazının üstüne"))):
            ttk.Radiobutton(c, text=text, value=value, variable=self.pos_var,
                            command=lambda: self.set_value("OverlayPosition", self.pos_var.get())).pack(anchor="w")

    def pick_colour(self):
        _rgb, hexcol = colorchooser.askcolor(color=self.s.BoxColor, parent=self.root)
        if hexcol:
            self.s.BoxColor = hexcol.lower()
            self.swatch.configure(bg=hexcol, activebackground=hexcol)
            self.app.save_soon()
            self.app.overlay.refresh()

    def reading_card(self, parent):
        c = self.card(parent, S("Reading speed", "Okuma hızı"))
        self.slider(c, S("Read interval", "Okuma aralığı"), 100, 2000, self.s.IntervalMs,
                    lambda v: self.set_value("IntervalMs", max(100, v)), lambda v: f"{v} ms", step=50)
        self.label(c, S("Lower reacts faster; higher uses less CPU and waits longer for a line to settle.",
                        "Düşük değer daha hızlı tepki verir; yüksek değer daha az işlemci kullanır ve satırın oturmasını bekler."),
                   wrap=300, dim=True)

    def updates_card(self, parent):
        c = self.card(parent, S("Updates", "Güncellemeler"))
        self.auto_var = tk.BooleanVar(value=self.s.AutoInstallUpdates)
        ttk.Checkbutton(c, text=S("Install new versions automatically when the program starts",
                                  "Yeni sürümleri program açılırken kendiliğinden kur"),
                        variable=self.auto_var, command=self.toggle_auto).pack(anchor="w")
        self.label(c, S("Works for the AppImage; other installs show an Update button that opens the release page.",
                        "AppImage için çalışır; diğer kurulumlarda sürüm sayfasını açan bir Güncelle düğmesi görünür."),
                   wrap=300, dim=True)

    def toggle_auto(self):
        self.s.AutoInstallUpdates = self.auto_var.get()
        if self.s.AutoInstallUpdates:
            self.s.CheckForUpdates = True
        self.app.save_soon()

    # ------------------------------------------------------------ footer + updates
    def footer(self):
        f = ttk.Frame(self.root)
        f.pack(fill="x", side="bottom", pady=(10, 0))
        ttk.Label(f, text=S("Version ", "Sürüm ") + __version__).pack(side="left")
        ttk.Label(f, text="  ·  ").pack(side="left")
        if i18n.is_tr():
            self.link(f, AUTHOR_NAME, AUTHOR_URL).pack(side="left")
            ttk.Label(f, text=" tarafından yapılmıştır").pack(side="left")
        else:
            ttk.Label(f, text="Made by ").pack(side="left")
            self.link(f, AUTHOR_NAME, AUTHOR_URL).pack(side="left")
        ttk.Label(f, text="  ·  ").pack(side="left")
        self.link(f, "GitHub", REPO_URL).pack(side="left")
        self.check_btn = ttk.Button(f, text=S("Check for updates", "Güncellemeleri denetle"), command=self.check_clicked)
        self.check_btn.pack(side="right")

    def check_clicked(self):
        self.check_btn.state(["disabled"])
        self.app.check_updates_user()

    def show_check_result(self, outcome):
        try:
            self.check_btn.state(["!disabled"])
        except tk.TclError:
            return
        title = S("Updates", "Güncellemeler")
        if outcome == "uptodate":
            messagebox.showinfo(title, S(f"You have the latest version ({__version__}).",
                                         f"En son sürümü kullanıyorsunuz ({__version__})."), parent=self.root)
        elif outcome == "failed":
            messagebox.showinfo(title, S("Could not reach GitHub. Check your internet connection and try again.",
                                         "GitHub'a ulaşılamadı. İnternet bağlantınızı kontrol edip yeniden deneyin."), parent=self.root)
        self.refresh_update()

    def refresh_update(self):
        if not hasattr(self, "banner"):
            return
        from .updater import can_install
        u = self.app.updater
        r = u.available
        if r is not None and u.state in ("available", "downloading", "installing", "error"):
            v = r.version_text
            text = {
                "downloading": S(f"Downloading version {v}…  {u.progress}%", f"Sürüm {v} indiriliyor…  %{u.progress}"),
                "installing": S("Verifying and installing… the program restarts in a moment.",
                                "Doğrulanıyor ve kuruluyor… program birazdan yeniden başlayacak."),
                "error": u.error,
            }.get(u.state, S(f"Version {v} is available — you have {__version__}.", f"Sürüm {v} yayınlandı — sizdeki sürüm {__version__}."))
            self.banner_text.config(text=text)
            busy = u.state in ("downloading", "installing")
            self.banner_btn.config(text=S("Update", "Güncelle") if can_install() else S("Open release page", "Sürüm sayfasını aç"),
                                   state="disabled" if busy else "normal")
            if not self.banner.winfo_ismapped():
                self.banner.pack(fill="x", before=self.body)
        else:
            self.banner.pack_forget()
