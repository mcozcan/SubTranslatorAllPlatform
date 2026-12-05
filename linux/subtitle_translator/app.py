"""The translation loop (worker thread), the Tk main loop and start-up."""
import os
import queue
import sys
import threading
import time

from . import APP_NAME, capture, i18n, languages, ocr
from .i18n import S
from .settings import Settings
from .translation import Translator


class Engine(threading.Thread):
    """Find the window, copy the subtitle region, read it, translate it. Talks to the UI only through app.post()."""

    def __init__(self, app):
        super().__init__(daemon=True)
        self.app, self.s = app, app.settings
        self.translator = Translator(self.s)
        self.enabled, self.paused = True, False
        self.stop_flag = threading.Event()
        self.generation = 0
        self.stable_candidate, self.stable_count = "", 0
        self.shown_source, self.shown_translation = "", ""
        self.last_seen = 0.0
        self.target = None
        self.tesseract = ocr.find_tesseract()
        self.installed = ocr.installed_languages(self.tesseract) if self.tesseract else []

    @property
    def kind(self):
        return capture.session_kind(self.s.CaptureBackend)

    def reset(self):
        """Language pair or service changed: forget what is shown and re-translate the next stable line."""
        self.generation += 1
        self.shown_source = self.shown_translation = ""
        self.stable_candidate, self.stable_count = "", 0
        self.translator.set_languages(self.s.SourceLanguage, self.s.TargetLanguage)
        self.translator.service_changed()
        self.app.post(("hide",))

    def emit(self, state, ocr_text="", translation=""):
        t = self.target
        self.app.post(("status", {
            "state": state, "ocr": ocr_text, "translation": translation,
            "target": f"{t.name or t.process or 'window'} · {t.w}×{t.h}" if t else "",
            "error": self.translator.last_error,
        }))

    def run(self):
        while not self.stop_flag.is_set():
            try:
                self.tick()
            except Exception as e:  # keep running; show the reason
                self.app.post(("status", {"state": "error", "ocr": "", "translation": "", "target": "", "error": str(e)}))
            self.stop_flag.wait(max(0.1, self.s.IntervalMs / 1000.0))

    def tick(self):
        s = self.s
        if not self.enabled:
            self.emit("off")
            return
        if self.paused:
            self.emit("paused")
            return
        if self.tesseract is None:
            self.emit("notesseract")
            return
        lang = languages.tesseract_lang(s.SourceLanguage, self.installed)
        if lang is None:
            self.emit("noocr")
            return
        kind = self.kind
        missing = capture.missing_tools(kind)
        if missing:
            self.emit("missingtool", translation=", ".join(missing))
            return
        win = capture.find_target(s.WindowProcess, kind)
        self.target = win
        if win is None:
            self.app.post(("hide",))
            self.emit("notarget")
            return
        rect = capture.region_rect(win, s.RegionLeft, s.RegionTop, s.RegionWidth, s.RegionHeight)
        over = s.OverlayPosition == "Over" and bool(self.shown_translation)
        if over:
            self.app.capture_hidden(True, wait=True)
        try:
            img = capture.grab(rect, kind)
        finally:
            if over:
                self.app.capture_hidden(False)
        if img is None:
            self.emit("notarget")
            return
        text = ocr.read(img, s.TextBrightness, lang, self.tesseract).text

        if len(text) < 3:
            if time.monotonic() - self.last_seen > 0.7:
                self.app.post(("hide",))
            self.stable_candidate, self.stable_count = "", 0
            self.emit("notext")
            return
        self.last_seen = time.monotonic()
        # Our own box read back by mistake: it is the line that is already shown.
        if self.shown_translation and ocr.similar(text, self.shown_translation):
            self.emit("translated", self.shown_source, self.shown_translation)
            return
        if ocr.similar(text, self.stable_candidate):
            self.stable_count += 1
        else:
            self.stable_candidate, self.stable_count = text, 1
        if ocr.similar(text, self.shown_source):
            self.app.post(("show", self.shown_translation, rect))
            self.emit("translated", text, self.shown_translation)
            return
        if self.stable_count < 2:
            self.emit("reading", text)
            return
        gen = self.generation
        translated = self.translator.translate(text)
        if gen != self.generation:
            return
        if not translated:
            self.emit("failed", text)
            return
        self.shown_source, self.shown_translation = text, translated
        self.app.post(("show", translated, rect))
        self.emit("translated", text, translated)


class App:
    def __init__(self, root, settings):
        import tkinter  # noqa: F401  (fails early with a clear message when python3-tk is missing)
        from .overlay import Overlay
        from .ui import SettingsWindow
        from .updater import Updater

        self.root, self.settings = root, settings
        self.q = queue.Queue()
        self.stop_event = threading.Event()
        capture.set_screen_size(root.winfo_screenwidth(), root.winfo_screenheight())
        self.overlay = Overlay(root, settings)
        self.engine = Engine(self)
        self.updater = Updater(on_change=lambda: self.post(("update",)),
                               on_restart=lambda path: self.post(("restart", path)))
        self._save_job = None
        self.window = SettingsWindow(self)
        root.protocol("WM_DELETE_WINDOW", self.quit)
        root.after(40, self.pump)

    # -- thread-safe helpers
    def post(self, item):
        self.q.put(item)

    def call(self, fn):
        """Run fn on the Tk thread."""
        self.q.put(("call", fn))

    def capture_hidden(self, hidden: bool, wait: bool = False):
        ev = threading.Event() if wait else None
        self.q.put(("capture_hidden", hidden, ev))
        if ev is not None:
            ev.wait(1.0)
            time.sleep(0.05)   # let the window manager unmap the box

    def pump(self):
        try:
            while True:
                item = self.q.get_nowait()
                kind = item[0]
                if kind == "status":
                    self.window.update_status(item[1])
                elif kind == "show":
                    self.overlay.show(item[1], item[2])
                elif kind == "hide":
                    self.overlay.hide()
                elif kind == "capture_hidden":
                    self.overlay.set_capture_hidden(item[1])
                    if item[2] is not None:
                        item[2].set()
                elif kind == "update":
                    self.window.refresh_update()
                elif kind == "restart":
                    self.restart(item[1])
                elif kind == "call":
                    item[1]()
                elif kind == "toggle":
                    self.toggle()
                elif kind == "next_language":
                    self.next_favourite()
        except queue.Empty:
            pass
        except Exception:
            pass
        if not self.stop_event.is_set():
            self.root.after(40, self.pump)

    # -- actions used by the window
    def save_soon(self):
        if self._save_job:
            self.root.after_cancel(self._save_job)
        self._save_job = self.root.after(400, self._save_now)

    def _save_now(self):
        self._save_job = None
        self.settings.save()

    def set_languages(self, source, target):
        s = self.settings
        s.SourceLanguage = "auto" if languages.is_auto(source) else source.strip()
        s.TargetLanguage = target.strip()
        s.save()
        self.engine.reset()
        self.window.refresh_header()

    def service_changed(self):
        self.engine.reset()
        self.save_soon()

    def set_enabled(self, on: bool):
        self.engine.enabled = on
        if not on:
            self.overlay.hide()
        self.window.refresh_header()

    def toggle(self):
        self.set_enabled(not self.engine.enabled)

    def next_favourite(self):
        favs = [f for f in self.settings.FavoriteTargets if languages.is_valid(f)]
        if not favs:
            return
        cur = self.settings.TargetLanguage
        idx = next((i for i, f in enumerate(favs) if f.lower() == cur.lower()), -1)
        self.set_languages(self.settings.SourceLanguage, favs[(idx + 1) % len(favs)])

    def check_updates_user(self):
        def work():
            outcome = self.updater.check()
            self.call(lambda: self.window.show_check_result(outcome))
        threading.Thread(target=work, daemon=True).start()

    def install_update(self):
        if self.updater.available is None:
            return
        from .updater import can_install, release_page
        if can_install():
            threading.Thread(target=self.updater.install, daemon=True).start()
        else:
            import webbrowser
            webbrowser.open(release_page(self.updater.available))

    def restart(self, path):
        self.settings.save()
        self.shutdown()
        try:
            os.execv(path, [path] + sys.argv[1:])
        except OSError:
            pass

    def start_background(self):
        self.engine.start()
        if self.settings.CheckForUpdates:
            threading.Thread(target=self.updater.auto_loop, args=(self.settings, self.stop_event), daemon=True).start()
        try:
            from pynput import keyboard   # optional: global hotkeys
            self._hotkeys = keyboard.GlobalHotKeys({
                "<ctrl>+<alt>+t": lambda: self.post(("toggle",)),
                "<ctrl>+<alt>+l": lambda: self.post(("next_language",)),
            })
            self._hotkeys.daemon = True
            self._hotkeys.start()
        except Exception:
            self._hotkeys = None

    def shutdown(self):
        self.stop_event.set()
        self.engine.stop_flag.set()
        hk = getattr(self, "_hotkeys", None)
        if hk is not None:
            try:
                hk.stop()
            except Exception:
                pass
        self.settings.save()

    def quit(self):
        self.shutdown()
        self.overlay.destroy()
        self.root.destroy()


def selftest(settings) -> int:
    """Translates one sample line with the configured service (no window, no screen access)."""
    t = Translator(settings)
    t.set_languages("en", settings.TargetLanguage if settings.TargetLanguage != "en" else "tr")
    out = t.translate("Meet me at the old train station at midnight.")
    print(f"service: {settings.TranslationService}")
    print(f"result : {out}" if out else f"failed : {t.last_error}")
    return 0 if out else 1


def main(argv) -> int:
    settings = Settings.load()
    i18n.init(settings.UiLanguage)
    if "--selftest" in argv:
        return selftest(settings)
    if "--version" in argv:
        from . import __version__
        print(__version__)
        return 0
    try:
        import tkinter as tk
    except ImportError:
        print("Tkinter is missing. Install it first, for example: sudo apt install python3-tk", file=sys.stderr)
        return 1
    root = tk.Tk()
    root.title(APP_NAME)
    try:
        root.iconphoto(True, tk.PhotoImage(file=os.path.join(os.path.dirname(__file__), "icon.png")))
    except tk.TclError:
        pass
    app = App(root, settings)
    app.start_background()
    root.mainloop()
    return 0
