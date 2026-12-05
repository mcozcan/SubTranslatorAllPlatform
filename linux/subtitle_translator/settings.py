"""settings.json in ~/.config/subtitle-translator (field names follow the Windows version)."""
import json
import os
import tempfile

from . import translation as tr

DEFAULTS = {
    "RegionLeft": 0.12, "RegionTop": 0.76, "RegionWidth": 0.76, "RegionHeight": 0.20,
    "TextBrightness": 200, "IntervalMs": 250,
    "FontSize": 24, "OverlayOpacity": 1.0, "BoxColor": "#000000", "BoxOpacity": 0.80,
    "OverlayPosition": "Above",          # "Over" hides/shows the box around every capture (see README)
    "WindowProcess": "",
    "SourceLanguage": "auto", "TargetLanguage": "tr", "FavoriteTargets": ["tr", "en", "de"],
    "UiLanguage": "",
    "CaptureBackend": "auto",            # "auto", "x11" (mss) or "grim" (Wayland)
    "CheckForUpdates": True, "AutoInstallUpdates": True, "LastUpdateCheck": "",
    "TranslationService": tr.GOOGLE,
    "DeepLKey": "", "DeepSeekKey": "", "DeepSeekModel": tr.DEFAULT_DEEPSEEK_MODEL,
    "OllamaUrl": tr.DEFAULT_OLLAMA_URL, "OllamaModel": "",
    "AiUrl": tr.DEFAULT_AI_URL, "AiKey": "", "AiModel": tr.DEFAULT_AI_MODEL,
}


def config_dir() -> str:
    base = os.environ.get("XDG_CONFIG_HOME") or os.path.join(os.path.expanduser("~"), ".config")
    return os.path.join(base, "subtitle-translator")


def settings_path() -> str:
    return os.path.join(config_dir(), "settings.json")


class Settings:
    def __init__(self, path=None, memory_only=False):
        self.path = path or settings_path()
        self.memory_only = memory_only
        self.read_only = False       # settings.json exists but is broken: never overwrite it
        for k, v in DEFAULTS.items():
            setattr(self, k, list(v) if isinstance(v, list) else v)

    @classmethod
    def load(cls, path=None):
        s = cls(path)
        try:
            if os.path.exists(s.path):
                with open(s.path, "r", encoding="utf-8") as f:
                    data = json.load(f)
                if not isinstance(data, dict):
                    raise ValueError("not an object")
                s.apply(data)
            else:
                s.normalize()
                s.save()
        except (OSError, ValueError):
            s.read_only = True
        return s

    def apply(self, data: dict):
        for k, default in DEFAULTS.items():
            if k not in data:
                continue
            v = data[k]
            if isinstance(default, bool):
                setattr(self, k, bool(v))
            elif isinstance(default, (int, float)) and not isinstance(default, bool):
                try:
                    setattr(self, k, type(default)(v) if isinstance(default, int) else float(v))
                except (TypeError, ValueError):
                    pass
            elif isinstance(default, list):
                if isinstance(v, list):
                    setattr(self, k, [str(x) for x in v])
            elif isinstance(v, str):
                setattr(self, k, v)
        self.normalize()

    def normalize(self):
        def clamp(v, lo, hi):
            try:
                v = float(v)
            except (TypeError, ValueError):
                return lo
            return lo if v != v else max(lo, min(hi, v))
        self.RegionLeft = clamp(self.RegionLeft, 0, 0.99)
        self.RegionTop = clamp(self.RegionTop, 0, 0.99)
        self.RegionWidth = clamp(self.RegionWidth, 0.01, 1 - self.RegionLeft)
        self.RegionHeight = clamp(self.RegionHeight, 0.01, 1 - self.RegionTop)
        self.TextBrightness = int(clamp(self.TextBrightness, 0, 255))
        self.IntervalMs = int(max(100, clamp(self.IntervalMs, 100, 60000)))
        self.FontSize = int(clamp(self.FontSize, 6, 96))
        self.OverlayOpacity = clamp(self.OverlayOpacity, 0.2, 1)
        self.BoxOpacity = clamp(self.BoxOpacity, 0, 1)
        if not (isinstance(self.BoxColor, str) and len(self.BoxColor) == 7 and self.BoxColor.startswith("#")):
            self.BoxColor = "#000000"
        self.OverlayPosition = "Over" if str(self.OverlayPosition).lower() == "over" else "Above"
        self.WindowProcess = (self.WindowProcess or "").strip()
        self.SourceLanguage = (self.SourceLanguage or "").strip() or "auto"
        self.TargetLanguage = (self.TargetLanguage or "").strip() or "tr"
        self.TranslationService = tr.normalize_service(self.TranslationService)
        for k in ("DeepLKey", "DeepSeekKey", "OllamaModel", "AiKey"):
            setattr(self, k, (getattr(self, k) or "").strip())
        for k, d in (("DeepSeekModel", tr.DEFAULT_DEEPSEEK_MODEL), ("OllamaUrl", tr.DEFAULT_OLLAMA_URL),
                     ("AiUrl", tr.DEFAULT_AI_URL), ("AiModel", tr.DEFAULT_AI_MODEL)):
            setattr(self, k, (getattr(self, k) or "").strip() or d)

    def to_dict(self) -> dict:
        return {k: getattr(self, k) for k in DEFAULTS}

    def save(self):
        if self.memory_only or self.read_only:
            return
        try:
            os.makedirs(os.path.dirname(self.path), exist_ok=True)
            fd, tmp = tempfile.mkstemp(dir=os.path.dirname(self.path), suffix=".tmp")
            with os.fdopen(fd, "w", encoding="utf-8") as f:
                json.dump(self.to_dict(), f, indent=2, ensure_ascii=False)
            os.chmod(tmp, 0o600)     # may hold API keys
            os.replace(tmp, self.path)
        except OSError:
            pass
