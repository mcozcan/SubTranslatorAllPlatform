"""Reading the subtitle: keep only bright pixels, then run the tesseract command line tool.
Pillow is imported lazily so the pure helpers (similar, clean_text) work without it."""
import io
import os
import re
import shutil
import subprocess

MIN_BRIGHT = 0.0008   # fewer bright pixels: no subtitle
MAX_BRIGHT = 0.55     # more: a bright scene or menu


def similar(a: str, b: str) -> bool:
    """True when two OCR reads are the same line (a few misread characters allowed)."""
    if not a or not b:
        return False
    if a == b:
        return True
    if abs(len(a) - len(b)) > 40:
        return False
    prev = list(range(len(b) + 1))
    for i in range(1, len(a) + 1):
        cur = [i] + [0] * len(b)
        for j in range(1, len(b) + 1):
            cur[j] = min(cur[j - 1] + 1, prev[j] + 1, prev[j - 1] + (0 if a[i - 1] == b[j - 1] else 1))
        prev = cur
    return prev[len(b)] <= max(2, max(len(a), len(b)) // 10)


def clean_text(raw: str) -> str:
    """Joins lines, collapses spaces and drops results that are mostly noise."""
    text = re.sub(r"\s+", " ", raw or "").strip()
    if not text:
        return ""
    letters = sum(1 for c in text if c.isalnum())
    if letters < 2 or letters / len(text) < 0.5:
        return ""
    return text


def find_tesseract():
    return shutil.which("tesseract")


def installed_languages(tesseract=None):
    exe = tesseract or find_tesseract()
    if not exe:
        return []
    try:
        out = subprocess.run([exe, "--list-langs"], capture_output=True, timeout=10, text=True).stdout
    except (OSError, subprocess.SubprocessError):
        return []
    lines = [l.strip() for l in out.splitlines()]
    return [l for l in lines if l and not l.lower().startswith("list of")]


def binarise(img, threshold: int):
    """(black-on-white mask, fraction of bright pixels). A pixel is text when R, G and B are all >= threshold.
    threshold 0 returns the image as grey scale, unchanged."""
    from PIL import ImageChops
    rgb = img.convert("RGB")
    if threshold <= 0:
        return rgb.convert("L"), 1.0
    r, g, b = rgb.split()
    m = ImageChops.darker(ImageChops.darker(r, g), b)
    hist = m.histogram()
    total = sum(hist) or 1
    bright = sum(hist[threshold:])
    mask = m.point([0 if v >= threshold else 255 for v in range(256)])
    return mask, bright / total


class ReadResult:
    def __init__(self, text="", mask=None, fraction=0.0):
        self.text, self.mask, self.fraction = text, mask, fraction


def read(img, threshold: int, lang: str, tesseract=None) -> ReadResult:
    from PIL import Image, ImageOps
    exe = tesseract or find_tesseract()
    mask, fraction = binarise(img, threshold)
    if exe is None or (threshold > 0 and (fraction < MIN_BRIGHT or fraction > MAX_BRIGHT)):
        return ReadResult("", mask, fraction)
    w, h = mask.size
    scale = 3 if h < 80 else 2 if h < 200 else 1
    work = mask
    if scale > 1:
        resample = getattr(getattr(Image, "Resampling", Image), "LANCZOS")
        work = work.resize((w * scale, h * scale), resample)
    work = ImageOps.expand(work, border=12, fill=255)
    buf = io.BytesIO()
    work.save(buf, "PNG")
    env = dict(os.environ, OMP_THREAD_LIMIT="1")
    try:
        out = subprocess.run([exe, "stdin", "stdout", "-l", lang, "--psm", "6"], input=buf.getvalue(),
                             capture_output=True, timeout=15, env=env).stdout.decode("utf-8", "replace")
    except (OSError, subprocess.SubprocessError):
        return ReadResult("", mask, fraction)
    return ReadResult(clean_text(out), mask, fraction)
