import json
import unittest

from subtitle_translator import updater as u


def release(tag="v2.1.0", draft=False, pre=False, assets=None):
    if assets is None:
        assets = [{"name": "SubtitleTranslator-2.1.0-linux-x86_64.AppImage", "browser_download_url": "https://x/a.AppImage",
                   "size": 100, "digest": "sha256:" + "ab" * 32}]
    return u.parse_release(json.dumps({"tag_name": tag, "name": tag, "body": "notes", "html_url": "https://x/r",
                                       "draft": draft, "prerelease": pre, "assets": assets}))


class Versions(unittest.TestCase):
    def test_parse(self):
        self.assertEqual(u.parse_version("v1.2.3"), (1, 2, 3))
        self.assertEqual(u.parse_version("1.2"), (1, 2, 0))
        self.assertEqual(u.parse_version("V2.0.0-beta"), (2, 0, 0))
        self.assertIsNone(u.parse_version("latest"))
        self.assertIsNone(u.parse_version(""))

    def test_suffix(self):
        self.assertTrue(u.has_suffix("1.2.0-beta"))
        self.assertTrue(u.has_suffix("1.2.0+abc"))
        self.assertFalse(u.has_suffix("v1.2.0"))

    def test_compare(self):
        self.assertTrue(u.is_newer("v2.0.1", "2.0.0"))
        self.assertTrue(u.is_newer("v10.0.0", "9.9.9"))
        self.assertFalse(u.is_newer("v2.0.0", "2.0.0"))
        self.assertFalse(u.is_newer("v1.9.9", "2.0.0"))
        self.assertFalse(u.is_newer("garbage", "2.0.0"))


class Releases(unittest.TestCase):
    def test_update_offered(self):
        self.assertTrue(u.is_update(release(), "2.0.0"))

    def test_draft_prerelease_and_suffix_are_not_offered(self):
        self.assertFalse(u.is_update(release(draft=True), "2.0.0"))
        self.assertFalse(u.is_update(release(pre=True), "2.0.0"))
        self.assertFalse(u.is_update(release(tag="v2.1.0-rc1"), "2.0.0"))

    def test_same_version_is_not_an_update(self):
        self.assertFalse(u.is_update(release(tag="v2.0.0"), "2.0.0"))

    def test_asset_selection(self):
        r = release(assets=[
            {"name": "SubtitleTranslator-2.1.0-win-x64.zip", "browser_download_url": "w"},
            {"name": "SubtitleTranslator-2.1.0.dmg", "browser_download_url": "m"},
            {"name": "SubtitleTranslator-2.1.0-linux-x86_64.AppImage", "browser_download_url": "l"},
            {"name": "SubtitleTranslator-2.1.0-linux.tar.gz", "browser_download_url": "t"},
        ])
        self.assertEqual(u.select_asset(r.assets).url, "l")
        self.assertEqual(u.select_asset(r.assets, u.TARBALL_RE).url, "t")

    def test_no_linux_asset(self):
        r = release(assets=[{"name": "SubtitleTranslator-2.1.0-win-x64.zip", "browser_download_url": "w"}])
        self.assertIsNone(u.select_asset(r.assets))

    def test_digest(self):
        self.assertEqual(u.sha256_from_digest("sha256:" + "AB" * 32), "ab" * 32)
        self.assertIsNone(u.sha256_from_digest(None))
        self.assertIsNone(u.sha256_from_digest("md5:abc"))
        self.assertIsNone(u.sha256_from_digest("sha256:zz"))

    def test_bad_json(self):
        self.assertIsNone(u.parse_release("nope"))
        self.assertIsNone(u.parse_release("[]"))
        self.assertIsNone(u.parse_release("{}"))

    def test_version_text(self):
        self.assertEqual(release("v2.1").version_text, "2.1.0")


class Repo(unittest.TestCase):
    def test_constants_follow_repo(self):
        import subtitle_translator as pkg
        self.assertTrue(pkg.LATEST_RELEASE_API.endswith("/repos/" + pkg.REPO + "/releases/latest"))
        self.assertEqual(pkg.REPO_URL, "https://github.com/" + pkg.REPO)


if __name__ == "__main__":
    unittest.main()
