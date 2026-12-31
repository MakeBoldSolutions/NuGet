"""Validate the actual suite artifacts before any publication; uses only Python's standard library."""
from pathlib import Path
from xml.etree import ElementTree as ET
import argparse
import hashlib
import json
import re
import struct
import zipfile
from package_branding import APPROVED_ICON_SHA256, BLOCK, branding_block, metadata_description

ROOT = Path(__file__).resolve().parent.parent
REPOSITORY = "https://github.com/MakeBoldSolutions/NuGet"
BRAND_ICON = "make-bold-solutions.png"
BRAND_IMAGE_URL = f"https://raw.githubusercontent.com/MakeBoldSolutions/NuGet/main/docs/branding/{BRAND_ICON}"
BRAND_CREDIT = "Developed by [Mark Hazleton](https://markhazleton.com) and [Make Bold Solutions](https://makeboldsolutions.com)."
BRAND_COPYRIGHT = "Copyright © 2026 Mark Hazleton and Make Bold Solutions"


def license_text(data: bytes) -> str:
    # Git checkouts can use different text line endings; compare the original license text.
    return data.decode("utf-8-sig").replace("\r\n", "\n")


def verify(directory: Path) -> dict:
    version = ET.parse(ROOT / "eng/Version.props").findtext(".//SuiteVersion")
    catalog = json.loads((ROOT / "eng/packages.json").read_text())
    packages = catalog["packages"]
    ids = {package["id"] for package in packages}
    brand_icon = (ROOT / "docs/branding" / BRAND_ICON).read_bytes()
    assert hashlib.sha256(brand_icon).hexdigest() == APPROVED_ICON_SHA256, "The approved Make Bold Solutions logo changed."
    assert brand_icon.startswith(b"\x89PNG\r\n\x1a\n"), "The shared brand icon must be a PNG."
    assert struct.unpack(">II", brand_icon[16:24]) == (128, 128), "Use the approved 128 x 128 brand icon."
    assert len(brand_icon) < 1024 * 1024, "NuGet icons must be smaller than 1 MB."
    assert len(ids) == len(packages) == 12, "The catalog must contain exactly twelve unique package IDs."
    for name in ["package.json", "package-lock.json"]:
        data = json.loads((ROOT / "ui/ApiTestSpark" / name).read_text())
        assert data["version"] == version, f"{name} is not synchronized with SuiteVersion."
        if "packages" in data:
            assert data["packages"][""]["version"] == version, "npm root lock entry is stale."
    expected = {f"{package['id']}.{version}{extension}" for package in packages for extension in [".nupkg", ".snupkg"]}
    actual = {path.name for path in directory.iterdir() if path.suffix in [".nupkg", ".snupkg"]}
    assert actual == expected, f"Artifact set mismatch. Missing: {sorted(expected-actual)}; unexpected: {sorted(actual-expected)}"
    entries = []
    for package in packages:
        path = directory / f"{package['id']}.{version}.nupkg"
        with zipfile.ZipFile(path) as archive:
            names = archive.namelist()
            nuspecs = [name for name in names if name.endswith(".nuspec")]
            assert len(nuspecs) == 1, path.name
            metadata = ET.fromstring(archive.read(nuspecs[0])).find("{*}metadata")
            assert metadata is not None
            assert metadata.findtext("{*}id") == package["id"], path.name
            assert metadata.findtext("{*}version") == version, path.name
            repository = metadata.find("{*}repository")
            assert repository is not None and repository.get("url").rstrip("/") == REPOSITORY, path.name
            assert repository.get("commit"), f"{path.name} must record its source commit."
            authors = {value.strip() for value in re.split(r"[,;]", metadata.findtext("{*}authors", ""))}
            assert authors == {"Mark Hazleton", "Make Bold Solutions"}, f"Incorrect author credits in {path.name}."
            assert metadata.findtext("{*}copyright") == BRAND_COPYRIGHT, path.name
            assert metadata.findtext("{*}releaseNotes", "").startswith(f"{version}: Coordinated Make Bold Solutions package suite."), path.name
            assert metadata.findtext("{*}description") == metadata_description(package), f"Description differs from the shared catalog in {path.name}."
            source_url = f"{REPOSITORY}/tree/main/src/{package['id']}"
            assert metadata.findtext("{*}projectUrl") == source_url, path.name
            assert {"make-bold-solutions", "mark-hazleton"} <= set(metadata.findtext("{*}tags", "").split()), path.name
            license_entry = metadata.find("{*}license")
            assert license_entry is not None and license_entry.text == "MIT", path.name
            assert "LICENSE.txt" in names, f"The original source license is missing from {path.name}."
            license_body = license_text(archive.read("LICENSE.txt"))
            assert license_body == license_text((ROOT / Path(package["project"]).parent / "LICENSE.txt").read_bytes()), path.name
            assert license_body in [license_text(path.read_bytes()) for path in (ROOT / "LICENSES").glob("*-LICENSE")], path.name
            readme = metadata.findtext("{*}readme")
            assert readme and readme in names and len(archive.read(readme)) > 100, f"Missing readme in {path.name}."
            readme_body = license_text(archive.read(readme))
            assert readme_body.startswith(f"# {package['id']}\n"), path.name
            assert readme_body.count("<!-- package-branding:start -->") == 1, path.name
            assert readme_body.count("<!-- package-branding:end -->") == 1, path.name
            assert BLOCK.search(readme_body).group() == branding_block(package, version), f"README branding or catalog destinations differ in {path.name}."
            source_readme = ROOT / Path(package["project"]).parent / readme
            assert readme_body == license_text(source_readme.read_bytes()), f"Packed README is stale: {path.name}."
            assert BRAND_CREDIT in readme_body and BRAND_IMAGE_URL in readme_body, path.name
            assert f"Release: **{version}**." in readme_body, path.name
            assert source_url in readme_body, path.name
            assert "[DemoSite by MakeBoldSpark](https://demo.makeboldspark.com" in readme_body, path.name
            assert f"{REPOSITORY}/blob/main/src/{package['id']}/LICENSE.txt" in readme_body, path.name
            assert sum(line.startswith("```") for line in readme_body.splitlines()) % 2 == 0, f"Unclosed code fence in {path.name}."
            assert not re.search(r"https://(?:bootswatch|apitest|async|httpclientdecorator|httpclientutility|slurper|tasklistprocessor)\.makeboldspark\.com", readme_body), path.name
            assert not re.search(r"https://(?:github\.com|img\.shields\.io/github/(?:license|stars))/markhazleton/", readme_body, re.I), path.name
            for image_url in re.findall(r"!\[[^\]]*\]\(([^)]+)\)", readme_body):
                assert image_url.startswith(("https://raw.githubusercontent.com/", "https://img.shields.io/", f"{REPOSITORY}/actions/workflows/")), f"Unsupported NuGet README image: {image_url}"
            icon = metadata.findtext("{*}icon")
            assert icon == BRAND_ICON and icon in names, f"The shared Make Bold Solutions icon is required in {path.name}."
            assert archive.read(icon) == brand_icon, f"Wrong brand icon in {path.name}."
            frameworks = {name.split("/")[1] for name in names if name.startswith("lib/") and name.endswith(".dll")}
            assert frameworks == set(package["frameworks"]), (path.name, frameworks)
            for framework in frameworks:
                assert f"lib/{framework}/{package['id']}.dll" in names, (path.name, framework)
                assert f"lib/{framework}/{package['id']}.xml" in names, (path.name, framework)
            dependencies = []
            for dependency in metadata.findall(".//{*}dependency"):
                if dependency.get("id") in ids:
                    requirement = dependency.get("version")
                    assert requirement in [version, f"[{version}]", f"[{version}, )"], (path.name, dependency.attrib)
                    dependencies.append(dict(dependency.attrib))
            if package["id"] in {"WebSpark.HttpClientUtility.Crawler", "WebSpark.HttpClientUtility.OpenTelemetry", "WebSpark.HttpClientUtility.Testing", "WebSpark.Bootswatch"}:
                assert any(item["id"] == "WebSpark.HttpClientUtility" for item in dependencies), path.name
            if package["id"] == "WebSpark.Bootswatch":
                assert any(name.startswith("staticwebassets/") and name.endswith(".js") for name in names), "Theme scripts were not packaged."
                assert archive.read("staticwebassets/favicon.ico") == (ROOT / "docs/branding/make-bold-solutions.ico").read_bytes(), "Wrong Bootswatch favicon."
                assert archive.read("staticwebassets/images/make-bold-solutions.png") == brand_icon, "Wrong Bootswatch layout logo."
                for name in ["contentFiles/any/any/BootswatchLayout.cshtml"]:
                    layout = license_text(archive.read(name))
                    assert "Mark Hazleton" in layout and "Make Bold Solutions" in layout, f"Missing layout credits: {name}"
                    assert "https://nuget.makeboldspark.com/packages/bootswatch/" in layout, name
                    assert "WebSpark.Bootswatch.Demo" not in layout and "v1.20.0" not in layout, name
                themes = json.loads((ROOT / "src/WebSpark.Bootswatch/Themes/catalog.json").read_text(encoding="utf-8"))
                source = ROOT / "src/WebSpark.Bootswatch/wwwroot/themes"
                expected_files = {f"staticwebassets/themes/{path.relative_to(source).as_posix()}": path for path in source.rglob("*") if path.is_file()}
                assert all(f"staticwebassets/themes/{theme['slug']}/bootstrap.min.css" in expected_files for theme in themes), "A catalog theme has no stylesheet."
                assert all(f"staticwebassets/themes/{theme['slug']}/spk.min.css" in expected_files for theme in themes), "A catalog theme has no spk- stylesheet."
                assert "staticwebassets/themes/spk-contract.json" in expected_files, "The spk- contract is missing."
                assert {name for name in names if "/themes/" in name} == set(expected_files), "Bundled theme files are missing, unexpected or packed twice."
                assert all(archive.read(name) == path.read_bytes() for name, path in expected_files.items()), "Packed themes differ from their source."
                assert archive.getinfo("lib/net10.0/WebSpark.Bootswatch.dll").file_size < 512 * 1024, "Themes must not be embedded in the assembly."
                notices = archive.read("NOTICE.txt").decode("utf-8-sig")
                assert "Mark Hazleton and Make Bold Solutions" in notices and "Thomas Park" in notices and "The Bootstrap Authors" in notices, "Missing original or current attribution."
            if package["id"] == "WebSpark.TailwindThemes":
                themes = json.loads((ROOT / "src/WebSpark.TailwindThemes/Themes/catalog.json").read_text(encoding="utf-8"))
                source = ROOT / "src/WebSpark.TailwindThemes/wwwroot/themes"
                expected_files = {f"staticwebassets/themes/{path.relative_to(source).as_posix()}": path for path in source.rglob("*") if path.is_file()}
                assert themes and all(f"staticwebassets/themes/{theme['slug']}/spk.min.css" in expected_files for theme in themes), "A Tailwind theme has no stylesheet."
                assert {name for name in names if "/themes/" in name} == set(expected_files), "Tailwind theme files are missing, unexpected or packed twice."
                assert all(archive.read(name) == path.read_bytes() for name, path in expected_files.items()), "Packed Tailwind themes differ from their source."
                assert expected_files["staticwebassets/themes/spk-contract.json"].read_bytes() == (ROOT / "src/WebSpark.Bootswatch/wwwroot/themes/spk-contract.json").read_bytes(), "The two theme packages must ship the same contract."
                assert "Tailwind Labs" in archive.read("NOTICE.txt").decode("utf-8-sig"), "Missing Tailwind CSS attribution."
            if package["id"] == "WebSpark.HttpClientUtility":
                assert "documentation/ErrorHandlingStrategy.md" in names, f"HTTP documentation path is incorrect: {[name for name in names if name.endswith('.md')]}"
                assert BRAND_CREDIT in license_text(archive.read("documentation/ErrorHandlingStrategy.md")), "Packed HTTP documentation must carry author credits."
            assert not any(".archive/" in name or "appsettings" in name.lower() or "/Data/" in name for name in names), path.name
        symbols = directory / f"{package['id']}.{version}.snupkg"
        with zipfile.ZipFile(symbols) as archive:
            assert any(name.endswith(".pdb") for name in archive.namelist()), symbols.name
        entries.append({"id": package["id"], "version": version, "file": path.name,
                        "sha256": hashlib.sha256(path.read_bytes()).hexdigest(),
                        "symbols": symbols.name, "symbols_sha256": hashlib.sha256(symbols.read_bytes()).hexdigest(),
                        "frameworks": package["frameworks"], "suite_dependencies": dependencies,
                        "commit": repository.get("commit")})
    assert len({entry["commit"] for entry in entries}) == 1, "All packages must come from the same source commit."
    return {"repository": REPOSITORY, "version": version, "packages": entries}


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    parser.add_argument("--verify-manifest", action="store_true", help="Require the existing manifest and reject any artifact/content mismatch.")
    args = parser.parse_args()
    result = verify(args.directory.resolve())
    manifest = args.directory / "release-manifest.json"
    if args.verify_manifest:
        assert manifest.is_file(), "The verified CI release manifest is required."
        assert json.loads(manifest.read_text()) == result, "Artifacts differ from the verified release manifest."
    else:
        manifest.write_text(json.dumps(result, indent=2) + "\n")
    print(f"Verified {len(result['packages'])} packages and symbols at version {result['version']}.")
