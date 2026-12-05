"""Translation services: Google (free), DeepL, DeepSeek, Ollama and OpenAI-compatible AI.
Pure helpers (request bodies, response parsing) plus the Translator class. Standard library only."""
import json
import re
import socket
import threading
import urllib.error
import urllib.parse
import urllib.request

from . import __version__, languages
from .i18n import S

GOOGLE, DEEPL, DEEPSEEK, OLLAMA, OPENAI = "google", "deepl", "deepseek", "ollama", "openai"
ALL = (GOOGLE, DEEPL, DEEPSEEK, OLLAMA, OPENAI)

DEFAULT_DEEPSEEK_MODEL = "deepseek-chat"
DEFAULT_OLLAMA_URL = "http://localhost:11434"
DEFAULT_AI_URL = "https://api.openai.com/v1"
DEFAULT_AI_MODEL = "gpt-4o-mini"


def normalize_service(sid) -> str:
    s = (sid or "").strip().lower() if isinstance(sid, str) else ""
    return s if s in ALL else GOOGLE


def is_llm(sid: str) -> bool:
    return sid in (DEEPSEEK, OLLAMA, OPENAI)


# ---------------------------------------------------------------- DeepL

_DEEPL_TARGET = {"en": "EN-US", "pt": "PT-BR", "zh": "ZH-HANS", "zh-cn": "ZH-HANS", "zh-tw": "ZH-HANT", "iw": "HE"}


def deepl_target(code: str) -> str:
    c = (code or "").strip().lower()
    return _DEEPL_TARGET.get(c, c.upper())


def deepl_source(code: str):
    if languages.is_auto(code):
        return None
    c = code.strip().lower()
    if c == "iw":
        return "HE"
    return (c.split("-")[0]).upper()


def deepl_endpoint(key: str) -> str:
    if key.strip().lower().endswith(":fx"):
        return "https://api-free.deepl.com/v2/translate"
    return "https://api.deepl.com/v2/translate"


def deepl_body(text: str, source: str, target: str) -> str:
    o = {"text": [text], "target_lang": deepl_target(target)}
    src = deepl_source(source)
    if src:
        o["source_lang"] = src
    return json.dumps(o, ensure_ascii=False)


def parse_deepl(raw: str):
    try:
        root = json.loads(raw)
        parts = [t.get("text", "") for t in root.get("translations", []) if isinstance(t, dict)]
        r = "".join(p for p in parts if isinstance(p, str)).strip()
        return r or None
    except (ValueError, AttributeError):
        return None


# ---------------------------------------------------------------- AI (OpenAI-compatible chat)

def system_prompt(source: str, target: str) -> str:
    src = "the language it is written in" if languages.is_auto(source) else languages.english_name(source)
    tgt = languages.english_name(target)
    return (f"You translate video and game subtitles from {src} into {tgt}. "
            "The text was read from the screen with OCR and may contain small recognition errors; fix them silently. "
            "Keep the meaning, tone and names. Reply with the translation only: no quotes, notes, explanations or alternatives. "
            f"If the text is already in {tgt}, reply with it unchanged.")


def chat_endpoint(base_url: str, add_v1: bool) -> str:
    b = base_url.strip().rstrip("/")
    if b.lower().endswith("/chat/completions"):
        return b
    if add_v1 and not b.lower().endswith("/v1"):
        b += "/v1"
    return b + "/chat/completions"


def chat_body(model: str, source: str, target: str, text: str) -> str:
    return json.dumps({
        "model": model, "temperature": 0.2, "stream": False,
        "messages": [{"role": "system", "content": system_prompt(source, target)},
                     {"role": "user", "content": text}],
    }, ensure_ascii=False)


_THINK = re.compile(r"<think>.*?</think>", re.S | re.I)


def clean_ai_text(s):
    if s is None:
        return None
    s = _THINK.sub("", s)
    i = s.lower().find("<think>")
    if i >= 0:
        s = s[:i]
    s = s.strip()
    if len(s) >= 2 and ((s[0] == '"' and s[-1] == '"') or (s[0] == "“" and s[-1] == "”")):
        s = s[1:-1].strip()
    return s or None


def parse_chat(raw: str):
    try:
        root = json.loads(raw)
        c = root["choices"][0]["message"]["content"]
        return clean_ai_text(c) if isinstance(c, str) else None
    except (ValueError, KeyError, IndexError, TypeError):
        return None


def parse_ollama_models(raw: str):
    try:
        return [m["name"] for m in json.loads(raw).get("models", [])
                if isinstance(m, dict) and isinstance(m.get("name"), str) and m["name"]]
    except (ValueError, AttributeError):
        return []


def error_message(body: str) -> str:
    try:
        r = json.loads(body)
        e = r.get("error")
        if isinstance(e, str):
            return e
        if isinstance(e, dict) and isinstance(e.get("message"), str):
            return e["message"]
        if isinstance(r.get("message"), str):
            return r["message"]
    except (ValueError, AttributeError):
        pass
    return body[:160]


# ---------------------------------------------------------------- Google (free endpoints)

def parse_google(raw: str):
    """Returns (text, detected_language). Known shapes:
    clients5 fixed source ["text", ...]; sl=auto [["text","lang"], ...];
    older {"sentences":[{"trans":..}],"src":..}; gtx [[["text","src",..],..], null, "lang", ..]"""
    try:
        root = json.loads(raw)
    except ValueError:
        return "", None
    sb, detected = [], None
    if isinstance(root, dict):
        for s in root.get("sentences") or []:
            if isinstance(s, dict) and isinstance(s.get("trans"), str):
                sb.append(s["trans"])
        src = root.get("src")
        return "".join(sb).strip(), src if isinstance(src, str) else None
    if not isinstance(root, list) or not root:
        return "", None
    first = root[0]
    if isinstance(first, str):
        sb.extend(e for e in root if isinstance(e, str))
    elif isinstance(first, list) and first and isinstance(first[0], str):
        for e in root:
            if isinstance(e, list) and e and isinstance(e[0], str):
                sb.append(e[0])
                if detected is None and len(e) > 1 and isinstance(e[1], str):
                    detected = e[1]
    elif isinstance(first, list):
        for part in first:
            if isinstance(part, list) and part and isinstance(part[0], str):
                sb.append(part[0])
        if len(root) > 2 and isinstance(root[2], str):
            detected = root[2]
    return "".join(sb).strip(), detected


def google_urls(text: str, source: str, target: str):
    q = urllib.parse.quote(text, safe="")
    sl = urllib.parse.quote("auto" if languages.is_auto(source) else source.strip(), safe="")
    tl = urllib.parse.quote(target.strip(), safe="")
    return [
        f"https://clients5.google.com/translate_a/t?client=dict-chrome-ex&sl={sl}&tl={tl}&q={q}",
        f"https://translate.googleapis.com/translate_a/single?client=gtx&sl={sl}&tl={tl}&dt=t&q={q}",
    ]


# ---------------------------------------------------------------- HTTP + Translator

class ServiceError(Exception):
    pass


UA = "Mozilla/5.0 (X11; Linux x86_64) SubtitleTranslator/" + __version__


def http(url, body=None, headers=None, timeout=6.0):
    """Returns (status, text). HTTP error statuses are returned, network errors raise."""
    data = body.encode("utf-8") if isinstance(body, str) else body
    h = {"User-Agent": UA}
    h.update(headers or {})
    req = urllib.request.Request(url, data=data, headers=h, method="POST" if data is not None else "GET")
    try:
        with urllib.request.urlopen(req, timeout=timeout) as r:
            return r.status, r.read().decode("utf-8", "replace")
    except urllib.error.HTTPError as e:
        try:
            b = e.read().decode("utf-8", "replace")
        except Exception:
            b = ""
        return e.code, b


def ollama_models(base_url: str):
    try:
        status, body = http(base_url.strip().rstrip("/") + "/api/tags", timeout=4)
        return parse_ollama_models(body) if status == 200 else []
    except Exception:
        return []


class Translator:
    def __init__(self, settings):
        self.s = settings
        self.source, self.target = "auto", "tr"
        self.cache = {}
        self.lock = threading.Lock()
        self.last_error = ""
        self.set_languages(settings.SourceLanguage, settings.TargetLanguage)

    def set_languages(self, source, target):
        with self.lock:
            self.source = "auto" if languages.is_auto(source) else source.strip()
            self.target = target.strip()
            self.cache.clear()

    def service_changed(self):
        with self.lock:
            self.cache.clear()
            self.last_error = ""

    def _service_key(self) -> str:
        s, sv = self.s, self.s.TranslationService
        if sv == DEEPL:
            return "deepl|" + s.DeepLKey
        if sv == DEEPSEEK:
            return f"deepseek|{s.DeepSeekKey}|{s.DeepSeekModel}"
        if sv == OLLAMA:
            return f"ollama|{s.OllamaUrl}|{s.OllamaModel}"
        if sv == OPENAI:
            return f"openai|{s.AiUrl}|{s.AiKey}|{s.AiModel}"
        return "google"

    def translate(self, text: str):
        """The translation, or None (see last_error)."""
        with self.lock:
            hit = self.cache.get(text)
            pair = (self.source, self.target)
        if hit is not None:
            return hit
        key = self._service_key()
        sv = self.s.TranslationService
        try:
            if sv == DEEPL:
                result = self._deepl(text, *pair)
            elif sv == DEEPSEEK:
                result = self._chat(text, *pair, "https://api.deepseek.com", False, self.s.DeepSeekKey, self.s.DeepSeekModel, "DeepSeek")
            elif sv == OLLAMA:
                result = self._chat(text, *pair, self.s.OllamaUrl, True, "", self.s.OllamaModel, "Ollama")
            elif sv == OPENAI:
                result = self._chat(text, *pair, self.s.AiUrl, False, self.s.AiKey, self.s.AiModel, "AI")
            else:
                result = self._google(text, *pair)
        except ServiceError as e:
            self.last_error = str(e)
            return None
        except (socket.timeout, TimeoutError):
            self.last_error = S("The translation service did not answer in time.", "Çeviri servisi zamanında yanıt vermedi.")
            return None
        except Exception as e:  # network down, bad URL, ...
            self.last_error = str(e)
            return None
        with self.lock:
            # languages or service may have changed while the request was running
            if result is None or pair != (self.source, self.target) or key != self._service_key():
                return None
            self.last_error = ""
            if len(self.cache) > 5000:
                self.cache.clear()
            self.cache[text] = result
        return result

    def _google(self, text, source, target):
        for url in google_urls(text, source, target):
            try:
                status, body = http(url, timeout=6)
            except Exception:
                continue
            if status != 200:
                continue
            result, _ = parse_google(body)
            if result.strip():
                return result
        raise ServiceError(S("Google Translate could not be reached. Check your internet connection.",
                             "Google Çeviri'ye ulaşılamadı. İnternet bağlantınızı kontrol edin."))

    def _deepl(self, text, source, target):
        key = self.s.DeepLKey
        if not key:
            raise ServiceError(S("Enter your DeepL API key.", "DeepL API anahtarınızı girin."))
        status, body = http(deepl_endpoint(key), deepl_body(text, source, target),
                            {"Authorization": "DeepL-Auth-Key " + key, "Content-Type": "application/json"}, timeout=8)
        if status != 200:
            if status in (401, 403):
                raise ServiceError(S("DeepL rejected the API key.", "DeepL API anahtarını kabul etmedi."))
            if status == 456:
                raise ServiceError(S("The DeepL character quota is used up for this month.", "DeepL aylık karakter kotası doldu."))
            raise ServiceError(f"DeepL: HTTP {status} {error_message(body)}")
        r = parse_deepl(body)
        if r is None:
            raise ServiceError(S("DeepL sent an empty answer.", "DeepL boş yanıt verdi."))
        return r

    def _chat(self, text, source, target, base_url, add_v1, key, model, name):
        if name != "Ollama" and not key:
            raise ServiceError(S(f"Enter your {name} API key.", f"{name} API anahtarınızı girin."))
        if not model:
            raise ServiceError(S(f"Choose a {name} model.", f"Bir {name} modeli seçin."))
        headers = {"Content-Type": "application/json"}
        if key:
            headers["Authorization"] = "Bearer " + key
        try:
            status, body = http(chat_endpoint(base_url, add_v1), chat_body(model, source, target, text), headers, timeout=60)
        except urllib.error.URLError as e:
            if name == "Ollama":
                raise ServiceError(S("Ollama is not running. Start Ollama and try again.", "Ollama çalışmıyor. Ollama'yı başlatıp yeniden deneyin."))
            raise ServiceError(str(e.reason))
        if status != 200:
            if status in (401, 403):
                raise ServiceError(S(f"{name} rejected the API key.", f"{name} API anahtarını kabul etmedi."))
            if status == 402:
                raise ServiceError(S(f"{name}: the account has no balance left.", f"{name}: hesapta bakiye kalmadı."))
            if status == 404 and name == "Ollama":
                raise ServiceError(S(f'Ollama has no model named "{model}". Install it with: ollama pull {model}',
                                     f'Ollama\'da "{model}" adlı model yok. Kurmak için: ollama pull {model}'))
            if status == 429:
                raise ServiceError(S(f"{name}: too many requests, slow down or check your plan.",
                                     f"{name}: çok fazla istek; biraz bekleyin ya da planınızı kontrol edin."))
            raise ServiceError(f"{name}: HTTP {status} {error_message(body)}")
        r = parse_chat(body)
        if r is None:
            raise ServiceError(S(f"{name} sent an empty answer.", f"{name} boş yanıt verdi."))
        return r
