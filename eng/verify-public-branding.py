"""Verify the branding that NuGet.org actually serves against immutable release artifacts."""
from concurrent.futures import ThreadPoolExecutor
from datetime import datetime, timezone
from html.parser import HTMLParser
from pathlib import Path
from urllib.error import HTTPError, URLError
from urllib.parse import urlencode
from urllib.request import Request, urlopen
from xml.etree import ElementTree as ET
import argparse
import hashlib
import json
import time
import zipfile
from package_branding import APPROVED_ICON_SHA256, BRAND_IMAGE_URL

PROFILE = "https://www.nuget.org/profiles/markhazleton"


class PackagePage(HTMLParser):
    def __init__(self, text: str):
        super().__init__(convert_charrefs=True)
        self.meta, self.icons, self.logos, self.text = {}, set(), set(), []
        self.feed(text)

    def handle_starttag(self, tag, attrs):
        attrs = dict(attrs)
        if tag == "meta":
            self.meta[attrs.get("property", attrs.get("name"))] = attrs.get("content", "")
        if tag == "img" and "package-icon" in attrs.get("class", "").split():
            self.icons.add(attrs.get("src"))
        if tag == "img" and attrs.get("alt") == "Make Bold Solutions":
            self.logos.add(attrs.get("src"))

    def handle_data(self, data):
        self.text.append(data)


def get(url: str) -> tuple[bytes, str]:
    request = Request(url, headers={"User-Agent": "MakeBoldSolutions-PublicBranding/1.0", "Cache-Control": "no-cache"})
    with urlopen(request, timeout=30) as response:
        return response.read(), response.headers.get("Content-Type", "")


def normalize(text: str) -> str:
    return " ".join(text.split())


def expected_packages(directory: Path) -> list[dict]:
    manifest = json.loads((directory / "release-manifest.json").read_text(encoding="utf-8"))
    expected = []
    for package in manifest["packages"]:
        with zipfile.ZipFile(directory / package["file"]) as archive:
            metadata = ET.fromstring(archive.read(f"{package['id']}.nuspec")).find("{*}metadata")
            icon = archive.read(metadata.findtext("{*}icon"))
            assert hashlib.sha256(icon).hexdigest() == APPROVED_ICON_SHA256, f"Unapproved artifact icon: {package['id']}"
            readme = archive.read(metadata.findtext("{*}readme")).decode("utf-8-sig")
            assert BRAND_IMAGE_URL in readme, f"Artifact README has no shared logo: {package['id']}"
            expected.append({"id": package["id"], "version": package["version"],
                             "description": metadata.findtext("{*}description"), "iconSha256": APPROVED_ICON_SHA256})
    assert len(expected) == len({package["id"] for package in expected}) == 12, "Verify the complete twelve-package suite."
    assert {package["version"] for package in expected} == {manifest["version"]}, "Release versions differ."
    return expected


def check(package: dict, profile: PackagePage, search_url: str) -> dict:
    package_id, version = package["id"], package["version"]
    icon_url = f"https://api.nuget.org/v3-flatcontainer/{package_id.lower()}/{version.lower()}/icon"
    assert icon_url in profile.icons, "The profile has not refreshed to the intended version/icon."
    page_url = f"https://www.nuget.org/packages/{package_id}/{version}"
    page = PackagePage(get(page_url)[0].decode("utf-8-sig"))
    assert page.meta.get("og:title") == f"{package_id} {version}", "The version page has not refreshed."
    assert normalize(page.meta.get("og:description", "")) == normalize(package["description"]), "Published description differs from the artifact."
    assert icon_url in page.icons, "The version page has no intended package icon."
    assert BRAND_IMAGE_URL in page.logos, "The rendered README has no approved logo."
    assert "Developed by Mark Hazleton and Make Bold Solutions." in normalize("".join(page.text)), "Rendered author/company credit is missing."
    icon, content_type = get(icon_url)
    assert hashlib.sha256(icon).hexdigest() == package["iconSha256"], "The live package icon differs from the approved logo."
    query = urlencode({"q": f"packageid:{package_id}", "prerelease": "true", "take": 5})
    search = json.loads(get(f"{search_url}?{query}")[0])
    match = next((item for item in search["data"] if item["id"] == package_id), None)
    assert match and match["version"] == version, "NuGet Package Manager search has not refreshed."
    assert normalize(match["description"]) == normalize(package["description"]), "Search description differs from the artifact."
    assert match.get("iconUrl") == icon_url, "Search uses an unexpected package icon."
    return {"package": package_id, "version": version, "page": page_url, "iconUrl": icon_url,
            "iconSha256": package["iconSha256"], "iconContentType": content_type,
            "readmeLogoUrl": BRAND_IMAGE_URL, "description": package["description"], "verified": True}


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path, help="Original release artifacts with release-manifest.json")
    parser.add_argument("--wait-seconds", type=int, default=0, help="Allow NuGet metadata and icon propagation before failing")
    parser.add_argument("--output", type=Path)
    args = parser.parse_args()
    pending = expected_packages(args.directory)
    logo, _ = get(BRAND_IMAGE_URL)
    assert hashlib.sha256(logo).hexdigest() == APPROVED_ICON_SHA256, "The public README logo differs from the approved asset."
    services = json.loads(get("https://api.nuget.org/v3/index.json")[0])
    search_url = next(item["@id"] for item in services["resources"] if item["@type"].startswith("SearchQueryService"))
    deadline = time.monotonic() + max(0, args.wait_seconds)
    results, failures = [], {}
    while pending:
        profile = PackagePage(get(PROFILE)[0].decode("utf-8-sig"))

        def attempt(package: dict) -> tuple[dict, dict | None, str | None]:
            try:
                return package, check(package, profile, search_url), None
            except (AssertionError, HTTPError, URLError, TimeoutError, ValueError) as error:
                return package, None, str(error)

        with ThreadPoolExecutor(max_workers=4) as executor:
            checked = list(executor.map(attempt, pending))
        pending, failures = [], {}
        for package, result, error in checked:
            if result:
                results.append(result)
                print(f"Verified public branding: {package['id']} {package['version']}", flush=True)
            else:
                pending.append(package)
                failures[package["id"]] = error
                print(f"Pending public branding: {package['id']}: {error}", flush=True)
        if not pending or time.monotonic() >= deadline:
            break
        time.sleep(min(15, max(0, deadline - time.monotonic())))
    report = {"checkedAtUtc": datetime.now(timezone.utc).isoformat(), "profile": PROFILE,
              "approvedIconSha256": APPROVED_ICON_SHA256, "packages": sorted(results, key=lambda item: item["package"]), "failures": failures}
    if args.output:
        args.output.parent.mkdir(parents=True, exist_ok=True)
        args.output.write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")
    if failures:
        print("Public branding verification is incomplete. Preserve the original artifacts and retry after NuGet propagation.")
        return 1
    print("All twelve NuGet profile icons, package icons, README logos, credits and search descriptions match the release.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
