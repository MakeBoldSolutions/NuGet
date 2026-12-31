"""Exercise the public branding gate at the HTTP/HTML boundary without using the network."""
from pathlib import Path
from unittest.mock import patch
import importlib.util
import json
import sys
import unittest

ENG = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ENG))
spec = importlib.util.spec_from_file_location("public_branding", ENG / "verify-public-branding.py")
branding = importlib.util.module_from_spec(spec)
spec.loader.exec_module(branding)


class PublicBrandingTests(unittest.TestCase):
    def setUp(self):
        self.icon = (ENG.parent / "docs/branding/make-bold-solutions.png").read_bytes()
        self.icon_url = "https://api.nuget.org/v3-flatcontainer/webspark.barcode/5.8.1/icon"
        self.page_url = "https://www.nuget.org/packages/WebSpark.Barcode/5.8.1"
        self.search_url = "https://search.nuget.org/query"
        self.description = "Generate barcodes. Part of MakeBoldSpark. Developed by Mark Hazleton and Make Bold Solutions."
        self.package = {"id": "WebSpark.Barcode", "version": "5.8.1", "description": self.description,
                        "iconSha256": branding.APPROVED_ICON_SHA256}
        self.page = f'''<meta property="og:title" content="WebSpark.Barcode 5.8.1">
<meta property="og:description" content="{self.description}">
<img class="package-icon img-responsive" src="{self.icon_url}">
<p><a href="https://makeboldsolutions.com"><img alt="Make Bold Solutions" src="{branding.BRAND_IMAGE_URL}"></a></p>
<p>Part of <strong>MakeBoldSpark</strong>. Developed by <a href="https://markhazleton.com">Mark Hazleton</a> and <a href="https://makeboldsolutions.com">Make Bold Solutions</a>.</p>'''
        self.profile = branding.PackagePage(f'<img class="package-icon" src="{self.icon_url}">')
        self.search = {"data": [{"id": "WebSpark.Barcode", "version": "5.8.1", "description": self.description, "iconUrl": self.icon_url}]}

    def get(self, url):
        if url == self.icon_url:
            return self.icon, "application/octet-stream"
        if url == self.page_url:
            return self.page.encode(), "text/html"
        if url.startswith(self.search_url + "?"):
            return json.dumps(self.search).encode(), "application/json"
        raise AssertionError(f"Unexpected HTTP request: {url}")

    def check(self):
        with patch.object(branding, "get", side_effect=self.get):
            return branding.check(self.package, self.profile, self.search_url)

    def test_linked_credits_and_valid_png_with_generic_content_type_are_accepted(self):
        self.assertTrue(self.check()["verified"])

    def test_nuget_default_icon_cannot_pass_as_the_company_logo(self):
        self.icon = b"default-package-icon"
        with self.assertRaisesRegex(AssertionError, "live package icon"):
            self.check()

    def test_a_rendered_readme_without_the_logo_is_rejected(self):
        self.page = self.page.replace(branding.BRAND_IMAGE_URL, "https://example.test/unrelated.png")
        with self.assertRaisesRegex(AssertionError, "rendered README"):
            self.check()

    def test_stale_profile_version_is_rejected(self):
        self.profile = branding.PackagePage(f'<img class="package-icon" src="{self.icon_url.replace("5.8.1", "5.8.0")}">')
        with self.assertRaisesRegex(AssertionError, "profile has not refreshed"):
            self.check()

    def test_inconsistent_search_description_is_rejected(self):
        self.search["data"][0]["description"] = "Unrelated marketing copy."
        with self.assertRaisesRegex(AssertionError, "Search description"):
            self.check()


if __name__ == "__main__":
    unittest.main()
