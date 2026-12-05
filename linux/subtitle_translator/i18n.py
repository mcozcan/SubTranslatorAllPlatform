"""English / Turkish interface strings: S("English", "Türkçe")."""
import os

_tr = False


def init(code: str = "") -> None:
    global _tr
    code = (code or "").strip().lower()
    if code in ("tr", "en"):
        _tr = code == "tr"
    else:
        lang = (os.environ.get("LC_ALL") or os.environ.get("LC_MESSAGES") or os.environ.get("LANG") or "").lower()
        _tr = lang.startswith("tr")


def is_tr() -> bool:
    return _tr


def S(en: str, tr: str) -> str:
    return tr if _tr else en
