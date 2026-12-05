"""Language codes (Google Translate style) and their Tesseract / English names."""
import re

COMMON = [
    ("tr", "Türkçe"), ("en", "English"), ("de", "Deutsch"), ("fr", "Français"), ("es", "Español"),
    ("it", "Italiano"), ("pt", "Português"), ("ru", "Русский"), ("ar", "العربية"), ("ja", "日本語"),
    ("ko", "한국어"), ("zh-CN", "中文 (简体)"), ("pl", "Polski"), ("nl", "Nederlands"), ("uk", "Українська"),
    ("az", "Azərbaycanca"), ("el", "Ελληνικά"), ("hi", "हिन्दी"), ("id", "Bahasa Indonesia"), ("vi", "Tiếng Việt"),
]

_TESSERACT = {
    "en": "eng", "tr": "tur", "de": "deu", "fr": "fra", "es": "spa", "it": "ita", "pt": "por", "ru": "rus",
    "uk": "ukr", "ar": "ara", "ja": "jpn", "ko": "kor", "zh-cn": "chi_sim", "zh": "chi_sim", "zh-tw": "chi_tra",
    "pl": "pol", "nl": "nld", "az": "aze", "el": "ell", "hi": "hin", "id": "ind", "vi": "vie", "sv": "swe",
    "fi": "fin", "da": "dan", "no": "nor", "cs": "ces", "hu": "hun", "ro": "ron", "bg": "bul", "he": "heb",
    "iw": "heb", "th": "tha", "fa": "fas", "sk": "slk", "hr": "hrv", "sr": "srp", "ca": "cat", "lt": "lit",
    "lv": "lav", "et": "est", "sl": "slv",
}

_ENGLISH = {
    "tr": "Turkish", "en": "English", "de": "German", "fr": "French", "es": "Spanish", "it": "Italian",
    "pt": "Portuguese", "ru": "Russian", "ar": "Arabic", "ja": "Japanese", "ko": "Korean",
    "zh-cn": "Chinese (Simplified)", "zh": "Chinese (Simplified)", "zh-tw": "Chinese (Traditional)",
    "pl": "Polish", "nl": "Dutch", "uk": "Ukrainian", "az": "Azerbaijani", "el": "Greek", "hi": "Hindi",
    "id": "Indonesian", "vi": "Vietnamese", "sv": "Swedish", "fi": "Finnish", "da": "Danish", "no": "Norwegian",
    "cs": "Czech", "hu": "Hungarian", "ro": "Romanian", "bg": "Bulgarian", "he": "Hebrew", "iw": "Hebrew",
    "th": "Thai", "fa": "Persian", "sk": "Slovak", "hr": "Croatian", "sr": "Serbian", "ca": "Catalan",
    "jw": "Javanese",
}


def is_auto(code) -> bool:
    return code is None or str(code).strip() == "" or str(code).strip().lower() == "auto"


def is_valid(code: str) -> bool:
    return re.fullmatch(r"[A-Za-z]{2,3}(-[A-Za-z0-9]{2,4})?", (code or "").strip()) is not None


def name(code: str, auto_text: str = "Auto-detect") -> str:
    if is_auto(code):
        return auto_text
    for c, n in COMMON:
        if c.lower() == code.lower():
            return n
    return code


def short(code: str) -> str:
    return "Auto" if is_auto(code) else code.upper()


def pair(source: str, target: str) -> str:
    return f"{short(source)} → {short(target)}"


def english_name(code: str) -> str:
    return _ENGLISH.get((code or "").strip().lower(), (code or "").strip())


def tesseract_code(code: str):
    """Tesseract language for a Google code, or None when unknown."""
    return _TESSERACT.get((code or "").strip().lower())


def tesseract_lang(code: str, installed):
    """The -l argument for tesseract. Auto: every installed language (English first, at most 4).
    None when the wanted language is not installed (and some are)."""
    langs = [l for l in installed if l != "osd"]
    if is_auto(code):
        if not langs:
            return "eng"
        langs.sort(key=lambda l: (l != "eng", l))
        return "+".join(langs[:4])
    t = tesseract_code(code) or code.strip()
    if langs and t not in langs:
        return None
    return t
