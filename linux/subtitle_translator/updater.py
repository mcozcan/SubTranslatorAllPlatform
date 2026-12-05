"""Update check against GitHub Releases (shared by all platforms) and AppImage self-update.
Version / release / asset helpers are pure."""
import hashlib
import json
import os
import re
import threading
import time
import urllib.request
from dataclasses import dataclass, field
from typing import List, Optional

from . import LATEST_RELEASE_API, RELEASES_PAGE, __version__
from .i18n import S

TAG_RE = re.compile(r"^\s*[vV]?(\d{1,9})\.(\d{1,9})(?:\.(\d{1,9}))?(?:\.(\d{1,9}))?(?P<suffix>[-+][0-9A-Za-z.\-+]*)?\s*$")
APPIMAGE_RE = re.compile(r"^SubtitleTranslator-.+-linux-x86_64\.AppImage$", re.I)
TARBALL_RE = re.compile(r"^SubtitleTranslator-.+-linux\.tar\.gz$", re.I)


@dataclass
class Asset:
    name: str
    url: str
    size: int = 0
    digest: Optional[str] = None


@dataclass
class Release:
    tag: str
    name: str = ""
    notes: str = ""
    html_url: str = ""
    draft: bool = False
    prerelease: bool = False
    assets: List[Asset] = field(default_factory=list)

    @property
    def version_text(self) -> str:
        v = parse_version(self.tag)
        return format_version(v) if v else self.tag


def parse_version(tag):
    """"v1.2.3" / "1.2" -> (1, 2, 3); None when it is not a version."""
    if not tag:
        return None
    m = TAG_RE.match(tag)
    if not m:
        return None
    return tuple(int(m.group(i)) if m.group(i) else 0 for i in (1, 2, 3))


def has_suffix(tag) -> bool:
    m = TAG_RE.match(tag or "")
    return bool(m and m.group("suffix"))


def format_version(v) -> str:
    return ".".join(str(p) for p in v)


def is_newer(tag, current: str) -> bool:
    a, b = parse_version(tag), parse_version(current)
    return a is not None and b is not None and a > b


def is_update(release: Release, current: str = __version__) -> bool:
    return not release.draft and not release.prerelease and not has_suffix(release.tag) and is_newer(release.tag, current)


def select_asset(assets, pattern=APPIMAGE_RE):
    for a in assets:
        if pattern.match(a.name):
            return a
    return None


def sha256_from_digest(digest):
    """"sha256:ABC..." -> "abc..." (None when missing or another algorithm)."""
    if not digest or not digest.lower().startswith("sha256:"):
        return None
    h = digest[7:].strip().lower()
    return h if re.fullmatch(r"[0-9a-f]{64}", h) else None


def parse_release(text: str):
    try:
        r = json.loads(text)
    except ValueError:
        return None
    if not isinstance(r, dict) or not isinstance(r.get("tag_name"), str):
        return None
    assets = []
    for a in r.get("assets") or []:
        if isinstance(a, dict) and isinstance(a.get("name"), str) and isinstance(a.get("browser_download_url"), str):
            assets.append(Asset(a["name"], a["browser_download_url"], int(a.get("size") or 0),
                                a.get("digest") if isinstance(a.get("digest"), str) else None))
    return Release(r["tag_name"], str(r.get("name") or ""), str(r.get("body") or ""), str(r.get("html_url") or ""),
                   bool(r.get("draft")), bool(r.get("prerelease")), assets)


def appimage_path():
    p = os.environ.get("APPIMAGE")
    return p if p and os.path.isfile(p) else None


def can_install() -> bool:
    p = appimage_path()
    return bool(p and os.access(os.path.dirname(p) or ".", os.W_OK) and os.access(p, os.W_OK))


class Updater:
    """States: idle, checking, available, downloading, installing, error. `on_change` and `on_restart` are called
    from worker threads; the app forwards them to the Tk thread."""

    def __init__(self, on_change=lambda: None, on_restart=lambda path: None):
        self.state, self.available, self.progress, self.error = "idle", None, 0, ""
        self.on_change, self.on_restart = on_change, on_restart
        self._busy = threading.Lock()

    def _set(self, state):
        self.state = state
        self.on_change()

    def _get(self, url, timeout):
        req = urllib.request.Request(url, headers={"User-Agent": "SubtitleTranslator/" + __version__,
                                                   "Accept": "application/vnd.github+json"})
        return urllib.request.urlopen(req, timeout=timeout)

    def check(self) -> str:
        """"update", "uptodate" or "failed"."""
        if self.state in ("checking", "downloading", "installing"):
            return "update" if self.available else "failed"
        before = self.state
        self._set("checking")
        try:
            with self._get(LATEST_RELEASE_API, 8) as r:
                release = parse_release(r.read().decode("utf-8", "replace"))
        except Exception:
            self._set("available" if self.available else "idle")
            return "failed"
        if release is None:
            self._set("available" if self.available else "idle")
            return "failed"
        if is_update(release):
            self.available = release
            self._set("available")
            return "update"
        self.available = None
        self._set("idle")
        return "uptodate"

    def install(self):
        """Downloads the AppImage, verifies it and replaces the running file, then asks the app to restart."""
        release = self.available
        target = appimage_path()
        if release is None or target is None or self.state in ("downloading", "installing"):
            return
        asset = select_asset(release.assets)
        if asset is None:
            return self._fail(S("The release has no Linux download.", "Sürümde Linux indirmesi yok."))
        tmp = target + ".update-tmp"
        self.error, self.progress = "", 0
        self._set("downloading")
        try:
            digest = hashlib.sha256()
            done = 0
            with self._get(asset.url, 300) as r, open(tmp, "wb") as out:
                total = int(r.headers.get("Content-Length") or asset.size or 0)
                while True:
                    chunk = r.read(65536)
                    if not chunk:
                        break
                    out.write(chunk)
                    digest.update(chunk)
                    done += len(chunk)
                    pct = min(100, done * 100 // total) if total else 0
                    if pct != self.progress:
                        self.progress = pct
                        self.on_change()
            self._set("installing")
            if asset.size and done != asset.size:
                raise ValueError(S("The download is incomplete.", "İndirme eksik."))
            expected = sha256_from_digest(asset.digest)
            if expected and digest.hexdigest() != expected:
                raise ValueError(S("The download does not match its SHA-256 checksum.", "İndirilen dosya SHA-256 özetiyle eşleşmiyor."))
            os.chmod(tmp, 0o755)
            os.replace(tmp, target)
        except Exception as e:
            try:
                os.remove(tmp)
            except OSError:
                pass
            return self._fail(str(e) if isinstance(e, ValueError) else S(f"The update failed: {e}", f"Güncelleme başarısız: {e}"))
        self.on_restart(target)

    def _fail(self, message):
        self.error = message
        self._set("error")

    def auto_loop(self, settings, stop: threading.Event):
        """Start-up check (8 s after launch), then every 6 hours. Installs by itself only the first time."""
        if stop.wait(8):
            return
        first = True
        while settings.CheckForUpdates and not stop.is_set():
            settings.LastUpdateCheck = time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime())
            settings.save()
            if self.check() == "update" and first and settings.AutoInstallUpdates and can_install():
                self.install()
            first = False
            if stop.wait(6 * 3600):
                return


def release_page(release=None) -> str:
    return (release.html_url if release and release.html_url else RELEASES_PAGE)
