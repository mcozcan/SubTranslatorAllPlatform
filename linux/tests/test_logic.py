import unittest

from subtitle_translator import capture, languages, ocr
from subtitle_translator.settings import Settings


class Languages(unittest.TestCase):
    def test_validity(self):
        for ok in ("tr", "de", "zh-CN", "haw", "mni-Mtei"):
            self.assertTrue(languages.is_valid(ok), ok)
        for bad in ("", "t", "turkish", "tr_TR", "1234"):
            self.assertFalse(languages.is_valid(bad), bad)

    def test_auto(self):
        self.assertTrue(languages.is_auto("auto"))
        self.assertTrue(languages.is_auto(""))
        self.assertFalse(languages.is_auto("tr"))

    def test_pair(self):
        self.assertEqual(languages.pair("auto", "tr"), "Auto → TR")

    def test_tesseract_mapping(self):
        installed = ["eng", "osd", "tur"]
        self.assertEqual(languages.tesseract_lang("en", installed), "eng")
        self.assertEqual(languages.tesseract_lang("tr", installed), "tur")
        self.assertIsNone(languages.tesseract_lang("de", installed))
        self.assertEqual(languages.tesseract_lang("zh-CN", ["chi_sim"]), "chi_sim")

    def test_tesseract_auto_uses_installed_english_first(self):
        self.assertEqual(languages.tesseract_lang("auto", ["deu", "eng", "osd", "tur"]), "eng+deu+tur")
        self.assertEqual(languages.tesseract_lang("auto", []), "eng")

    def test_english_names(self):
        self.assertEqual(languages.english_name("tr"), "Turkish")
        self.assertEqual(languages.english_name("zh-CN"), "Chinese (Simplified)")
        self.assertEqual(languages.english_name("xx"), "xx")


class Similar(unittest.TestCase):
    def test_equal_and_empty(self):
        self.assertTrue(ocr.similar("hello there", "hello there"))
        self.assertFalse(ocr.similar("", "hello"))

    def test_few_misread_characters(self):
        self.assertTrue(ocr.similar("Meet me at the old train station", "Meet me at the oId train statlon"))

    def test_different_lines(self):
        self.assertFalse(ocr.similar("Meet me at midnight", "I will see you tomorrow"))

    def test_length_gap(self):
        self.assertFalse(ocr.similar("a" * 5, "a" * 60))


class CleanText(unittest.TestCase):
    def test_joins_lines(self):
        self.assertEqual(ocr.clean_text("Hello\n  there \n"), "Hello there")

    def test_noise_is_dropped(self):
        self.assertEqual(ocr.clean_text("~~ -- ||"), "")
        self.assertEqual(ocr.clean_text(""), "")


class Binarise(unittest.TestCase):
    def test_white_text_on_dark(self):
        try:
            from PIL import Image
        except ImportError:
            self.skipTest("Pillow is not installed")
        img = Image.new("RGB", (10, 10), (20, 20, 20))
        for x in range(10):          # one bright row = 10 % of the pixels
            img.putpixel((x, 4), (255, 255, 255))
        mask, fraction = ocr.binarise(img, 200)
        self.assertAlmostEqual(fraction, 0.1, places=3)
        self.assertEqual(mask.getpixel((3, 4)), 0)       # text is black
        self.assertEqual(mask.getpixel((3, 0)), 255)     # the rest is white

    def test_all_three_channels_must_be_bright(self):
        try:
            from PIL import Image
        except ImportError:
            self.skipTest("Pillow is not installed")
        img = Image.new("RGB", (4, 4), (255, 255, 100))   # yellow-ish: blue below the threshold
        _mask, fraction = ocr.binarise(img, 200)
        self.assertEqual(fraction, 0.0)


class Capture(unittest.TestCase):
    def test_parse_geometry(self):
        g = capture.parse_geometry("WINDOW=62914563\nX=100\nY=50\nWIDTH=1280\nHEIGHT=720\nSCREEN=0\n")
        self.assertEqual((g["WINDOW"], g["X"], g["Y"], g["WIDTH"], g["HEIGHT"]), (62914563, 100, 50, 1280, 720))
        self.assertIsNone(capture.parse_geometry("garbage"))

    def test_negative_position(self):
        self.assertEqual(capture.parse_geometry("WINDOW=1\nX=-8\nY=-8\nWIDTH=10\nHEIGHT=10")["X"], -8)

    def test_region_rect(self):
        win = capture.Window(1, "w", "p", 1, 100, 50, 1000, 500)
        self.assertEqual(capture.region_rect(win, 0.1, 0.5, 0.5, 0.2), (200, 300, 500, 100))

    def test_backend_override(self):
        self.assertEqual(capture.session_kind("grim"), "grim")
        self.assertEqual(capture.session_kind("x11"), "x11")


class SettingsTests(unittest.TestCase):
    def test_normalize_clamps(self):
        s = Settings(memory_only=True)
        s.apply({"RegionLeft": 5, "RegionWidth": 9, "TextBrightness": 999, "IntervalMs": 10,
                 "FontSize": 1, "OverlayOpacity": 0, "BoxColor": "red", "OverlayPosition": "over"})
        self.assertLessEqual(s.RegionLeft + s.RegionWidth, 1.0 + 1e-9)
        self.assertEqual(s.TextBrightness, 255)
        self.assertEqual(s.IntervalMs, 100)
        self.assertEqual(s.FontSize, 6)
        self.assertEqual(s.OverlayOpacity, 0.2)
        self.assertEqual(s.BoxColor, "#000000")
        self.assertEqual(s.OverlayPosition, "Over")

    def test_unknown_service_falls_back(self):
        s = Settings(memory_only=True)
        s.apply({"TranslationService": "nope", "OllamaUrl": "  "})
        self.assertEqual(s.TranslationService, "google")
        self.assertEqual(s.OllamaUrl, "http://localhost:11434")

    def test_roundtrip(self):
        import os
        import tempfile
        with tempfile.TemporaryDirectory() as d:
            path = os.path.join(d, "sub", "settings.json")
            s = Settings(path)
            s.TargetLanguage = "de"
            s.DeepLKey = "k:fx"
            s.save()
            again = Settings.load(path)
            self.assertEqual((again.TargetLanguage, again.DeepLKey), ("de", "k:fx"))

    def test_broken_file_is_not_overwritten(self):
        import os
        import tempfile
        with tempfile.TemporaryDirectory() as d:
            path = os.path.join(d, "settings.json")
            with open(path, "w") as f:
                f.write("{ not json")
            s = Settings.load(path)
            self.assertTrue(s.read_only)
            s.save()
            with open(path) as f:
                self.assertEqual(f.read(), "{ not json")


if __name__ == "__main__":
    unittest.main()
