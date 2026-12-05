"""Finding the window to read and copying a region of the screen.
X11: xdotool (windows) + mss (pixels). Wayland: grim (pixels of the whole screen, no window list)."""
import io
import os
import re
import shutil
import subprocess
import threading
from collections import namedtuple

Window = namedtuple("Window", "id name process pid x y w h")

_screen = (1920, 1080)
_last_front = None
_list_cache = (0.0, [])


def set_screen_size(w: int, h: int):
    global _screen
    _screen = (max(1, int(w)), max(1, int(h)))


def session_kind(setting: str = "auto") -> str:
    """"x11" or "grim"."""
    if setting in ("x11", "grim"):
        return setting
    if os.environ.get("XDG_SESSION_TYPE", "").lower() == "wayland" or \
            (os.environ.get("WAYLAND_DISPLAY") and not os.environ.get("DISPLAY")):
        return "grim"
    return "x11"


def missing_tools(kind: str):
    need = ["grim"] if kind == "grim" else ["xdotool"]
    return [t for t in need if shutil.which(t) is None]


def _run(cmd, timeout=2.0, binary=False):
    try:
        r = subprocess.run(cmd, capture_output=True, timeout=timeout)
    except (OSError, subprocess.SubprocessError):
        return None
    if r.returncode != 0:
        return None
    return r.stdout if binary else r.stdout.decode("utf-8", "replace")


def parse_geometry(text: str):
    """Output of `xdotool getwindowgeometry --shell` -> dict with WINDOW, X, Y, WIDTH, HEIGHT (ints)."""
    d = {}
    for line in (text or "").splitlines():
        k, _, v = line.partition("=")
        if v.strip().lstrip("-").isdigit():
            d[k.strip().upper()] = int(v.strip())
    return d if all(k in d for k in ("WINDOW", "X", "Y", "WIDTH", "HEIGHT")) else None


def _process_name(pid: int) -> str:
    try:
        with open(f"/proc/{pid}/comm", "r", encoding="utf-8", errors="replace") as f:
            return f.read().strip()
    except OSError:
        return ""


def window_info(wid):
    out = _run(["xdotool", "getwindowgeometry", "--shell", str(wid)])
    g = parse_geometry(out)
    if not g:
        return None
    name = (_run(["xdotool", "getwindowname", str(wid)]) or "").strip()
    pid_text = (_run(["xdotool", "getwindowpid", str(wid)]) or "").strip()
    pid = int(pid_text) if pid_text.isdigit() else 0
    return Window(g["WINDOW"], name, _process_name(pid) if pid else "", pid, g["X"], g["Y"], g["WIDTH"], g["HEIGHT"])


def active_window():
    out = (_run(["xdotool", "getactivewindow"]) or "").strip()
    return window_info(out) if out.isdigit() else None


def list_windows(max_windows=120):
    """Visible windows of other programs that are big enough to hold a video or game."""
    import time
    global _list_cache
    now = time.monotonic()
    if now - _list_cache[0] < 1.0:
        return _list_cache[1]
    out = _run(["xdotool", "search", "--onlyvisible", "--name", "."], timeout=4) or ""
    result = []
    for wid in out.split()[:400]:
        w = window_info(wid)
        if w and w.w > 200 and w.h > 150 and w.pid != os.getpid():
            result.append(w)
            if len(result) >= max_windows:
                break
    _list_cache = (now, result)
    return result


def find_target(process: str, kind: str):
    """The window to read: the foreground one (or the last foreground one while this program is in front),
    or the largest window of a program whose name starts with `process`. On Wayland: the whole screen."""
    global _last_front
    if kind == "grim":
        return Window(0, "screen", "", 0, 0, 0, _screen[0], _screen[1])
    process = (process or "").strip().lower()
    if process:
        matches = [w for w in list_windows() if w.process.lower().startswith(process)]
        return max(matches, key=lambda w: w.w * w.h) if matches else None
    w = active_window()
    if w is not None and w.pid != os.getpid() and w.w > 100 and w.h > 60:
        _last_front = w
        return w
    if _last_front is not None:
        refreshed = window_info(_last_front.id)
        if refreshed:
            _last_front = refreshed
            return refreshed
    return None


def region_rect(win, left, top, width, height):
    """Region fractions of a window -> (x, y, w, h) in screen pixels."""
    return (int(win.x + win.w * left), int(win.y + win.h * top),
            max(1, int(win.w * width)), max(1, int(win.h * height)))


_local = threading.local()


def grab(rect, kind: str):
    """A PIL image of the screen rectangle (x, y, w, h), or None."""
    from PIL import Image
    x, y, w, h = (int(v) for v in rect)
    w, h = max(1, w), max(1, h)
    if kind == "grim":
        out = _run(["grim", "-g", f"{x},{y} {w}x{h}", "-"], timeout=5, binary=True)
        return Image.open(io.BytesIO(out)).convert("RGB") if out else None
    import mss
    sct = getattr(_local, "sct", None)
    if sct is None:
        sct = _local.sct = mss.mss()
    shot = sct.grab({"left": x, "top": y, "width": w, "height": h})
    return Image.frombytes("RGB", shot.size, shot.bgra, "raw", "BGRX")
