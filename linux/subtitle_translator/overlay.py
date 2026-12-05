"""The translation box: a borderless, always-on-top Tk window. Must only be used from the Tk thread."""
import tkinter as tk
import tkinter.font as tkfont


class Overlay:
    def __init__(self, root, settings):
        self.root, self.s = root, settings
        self.win = tk.Toplevel(root)
        self.win.withdraw()
        self.win.overrideredirect(True)
        self._attr("-topmost", True)
        self.label = tk.Label(self.win, text="", justify="center", padx=14, pady=8, fg="#ffffff")
        self.label.pack()
        self.visible = False
        self.text, self.rect = "", None
        self._through = False

    def _attr(self, name, value):
        try:
            self.win.attributes(name, value)
        except tk.TclError:
            pass

    def show(self, text, rect):
        self.text, self.rect = text, rect
        self.visible = True
        self._place()

    def refresh(self):
        """Look settings changed."""
        if self.visible:
            self._place()

    def hide(self):
        self.visible = False
        self.win.withdraw()

    def set_capture_hidden(self, hidden: bool):
        """Hides the box for a moment so it is not part of the screen copy ("Over" position)."""
        if not self.visible:
            return
        if hidden:
            self.win.withdraw()
        else:
            self.win.deiconify()
            self.win.lift()

    def _place(self):
        s = self.s
        x, y, w, h = self.rect
        sw, sh = self.root.winfo_screenwidth(), self.root.winfo_screenheight()
        wrap = max(300, min(int(w * 0.95), int(sw * 0.9)))
        self.label.configure(text=self.text, bg=s.BoxColor, wraplength=wrap,
                             font=tkfont.Font(family="Sans", size=-int(s.FontSize * 1.33), weight="bold"))
        self.win.configure(bg=s.BoxColor)
        self.win.update_idletasks()
        bw, bh = self.win.winfo_reqwidth(), self.win.winfo_reqheight()
        bx = x + (w - bw) // 2
        by = y - bh - 6 if s.OverlayPosition == "Above" else y + h // 2 - bh // 2
        bx = max(0, min(bx, sw - bw))
        by = max(0, min(by, sh - bh))
        self.win.geometry(f"+{bx}+{by}")
        # Tk has one transparency for box and text together (needs a compositing window manager).
        self._attr("-alpha", max(0.35, min(1.0, s.OverlayOpacity * (0.4 + 0.6 * s.BoxOpacity))))
        self.win.deiconify()
        self.win.lift()
        self._attr("-topmost", True)
        if not self._through:
            self._through = True
            self._click_through()

    def _click_through(self):
        """X11 only, optional: an empty input shape lets mouse clicks pass through the box (python-xlib)."""
        try:
            from Xlib import X, display
            from Xlib.ext import shape
            self.win.update_idletasks()
            d = display.Display()
            w = d.create_resource_object("window", self.win.winfo_id())
            w.shape_rectangles(shape.SO.Set, shape.SK.Input, X.Unsorted, 0, 0, [])
            d.sync()
            d.close()
        except Exception:
            pass

    def destroy(self):
        try:
            self.win.destroy()
        except tk.TclError:
            pass
