import json
import unittest

from subtitle_translator import translation as t


class ServiceNames(unittest.TestCase):
    def test_unknown_is_google(self):
        self.assertEqual(t.normalize_service("bogus"), "google")
        self.assertEqual(t.normalize_service(None), "google")

    def test_case_insensitive(self):
        self.assertEqual(t.normalize_service(" DeepL "), "deepl")


class DeepL(unittest.TestCase):
    def test_targets(self):
        for code, want in (("en", "EN-US"), ("pt", "PT-BR"), ("tr", "TR"), ("zh-CN", "ZH-HANS"), ("zh-TW", "ZH-HANT")):
            self.assertEqual(t.deepl_target(code), want)

    def test_auto_source_omitted(self):
        self.assertNotIn("source_lang", json.loads(t.deepl_body("hi", "auto", "tr")))

    def test_source_loses_region(self):
        self.assertEqual(t.deepl_source("en-GB"), "EN")

    def test_hosts(self):
        self.assertIn("api-free", t.deepl_endpoint("abc:fx"))
        self.assertNotIn("api-free", t.deepl_endpoint("abc"))

    def test_parse(self):
        self.assertEqual(t.parse_deepl('{"translations":[{"detected_source_language":"EN","text":"Merhaba"}]}'), "Merhaba")
        self.assertIsNone(t.parse_deepl("nope"))


class Chat(unittest.TestCase):
    def test_endpoints(self):
        cases = [
            ("http://localhost:11434", True, "http://localhost:11434/v1/chat/completions"),
            ("http://localhost:11434/v1/", True, "http://localhost:11434/v1/chat/completions"),
            ("https://api.deepseek.com", False, "https://api.deepseek.com/chat/completions"),
            ("https://api.openai.com/v1", False, "https://api.openai.com/v1/chat/completions"),
            ("https://x.test/v1/chat/completions", False, "https://x.test/v1/chat/completions"),
        ]
        for base, v1, want in cases:
            self.assertEqual(t.chat_endpoint(base, v1), want)

    def test_body(self):
        root = json.loads(t.chat_body("m1", "en", "tr", 'Hello "world"'))
        self.assertEqual(root["model"], "m1")
        self.assertEqual(root["messages"][1]["content"], 'Hello "world"')
        self.assertIn("Turkish", root["messages"][0]["content"])

    def test_parse(self):
        self.assertEqual(t.parse_chat('{"choices":[{"message":{"content":"  \\"Merhaba\\" "}}]}'), "Merhaba")
        self.assertIsNone(t.parse_chat('{"choices":[{"message":{"content":""}}]}'))
        self.assertIsNone(t.parse_chat("garbage"))

    def test_reasoning_removed(self):
        self.assertEqual(t.clean_ai_text("<think>hmm\nokay</think>\nSelam"), "Selam")
        self.assertEqual(t.clean_ai_text("Selam<think>unfinished"), "Selam")

    def test_ollama_models(self):
        self.assertEqual(t.parse_ollama_models('{"models":[{"name":"qwen2.5:7b"},{"name":"llama3"}]}'), ["qwen2.5:7b", "llama3"])
        self.assertEqual(t.parse_ollama_models("x"), [])

    def test_error_message(self):
        self.assertEqual(t.error_message('{"error":{"message":"bad key"}}'), "bad key")
        self.assertEqual(t.error_message('{"error":"plain"}'), "plain")
        self.assertEqual(t.error_message('{"message":"m"}'), "m")


class Google(unittest.TestCase):
    def test_clients5_fixed_source(self):
        self.assertEqual(t.parse_google('["Merhaba ","dünya"]'), ("Merhaba dünya", None))

    def test_clients5_auto(self):
        self.assertEqual(t.parse_google('[["Merhaba","en"]]'), ("Merhaba", "en"))

    def test_older_object_form(self):
        self.assertEqual(t.parse_google('{"sentences":[{"trans":"Merhaba "},{"trans":"dünya"}],"src":"en"}'), ("Merhaba dünya", "en"))

    def test_gtx(self):
        self.assertEqual(t.parse_google('[[["Merhaba","Hello",null,null,1]],null,"en"]'), ("Merhaba", "en"))

    def test_garbage(self):
        self.assertEqual(t.parse_google("nope"), ("", None))
        self.assertEqual(t.parse_google("[]"), ("", None))

    def test_urls_escape_text_and_use_auto(self):
        urls = t.google_urls("a b&c", "auto", "tr")
        self.assertEqual(len(urls), 2)
        self.assertIn("q=a%20b%26c", urls[0])
        self.assertIn("sl=auto", urls[0])
        self.assertIn("translate.googleapis.com", urls[1])


class TranslatorState(unittest.TestCase):
    def test_missing_keys_are_reported(self):
        from subtitle_translator.settings import Settings
        s = Settings(memory_only=True)
        s.TranslationService = "deepl"
        tr = t.Translator(s)
        self.assertIsNone(tr.translate("hello"))
        self.assertTrue(tr.last_error)

    def test_ai_without_model_is_reported(self):
        from subtitle_translator.settings import Settings
        s = Settings(memory_only=True)
        s.TranslationService = "ollama"
        tr = t.Translator(s)
        self.assertIsNone(tr.translate("hello"))
        self.assertIn("model", tr.last_error.lower())


if __name__ == "__main__":
    unittest.main()
