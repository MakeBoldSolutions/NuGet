"""Validate the actual suite artifacts before any publication; uses only Python's standard library."""
from pathlib import Path
from xml.etree import ElementTree as ET
import argparse
import hashlib
import json
import zipfile

ROOT = Path(__file__).resolve().parent.parent
REPOSITORY = "https://github.com/MakeBoldSolutions/NuGet"


def license_text(data: bytes) -> str:
    # Git checkouts can use different text line endings; compare the original license text.
    return data.decode("utf-8-sig").replace("\r\n", "\n")


def verify(directory: Path) -> dict:
    version = ET.parse(ROOT / "eng/Version.props").findtext(".//SuiteVersion")
    catalog = json.loads((ROOT / "eng/packages.json").read_text())
    packages = catalog["packages"]
    ids = {package["id"] for package in packages}
    assert len(ids) == len(packages) == 7, "The catalog must contain exactly seven unique package IDs."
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
            assert "MakeBoldSolutions" in metadata.findtext("{*}authors", ""), path.name
            license_entry = metadata.find("{*}license")
            assert license_entry is not None and license_entry.text == "MIT", path.name
            assert "LICENSE.txt" in names, f"The original source license is missing from {path.name}."
            license_body = license_text(archive.read("LICENSE.txt"))
            assert license_body == license_text((ROOT / Path(package["project"]).parent / "LICENSE.txt").read_bytes()), path.name
            assert license_body in [license_text(path.read_bytes()) for path in (ROOT / "LICENSES").glob("*-LICENSE")], path.name
            readme = metadata.findtext("{*}readme")
            assert readme and readme in names and len(archive.read(readme)) > 100, f"Missing readme in {path.name}."
            icon = metadata.findtext("{*}icon")
            if icon:
                assert icon in names and archive.read(icon), f"Missing icon in {path.name}."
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
