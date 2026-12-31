"""Keep every NuGet README's public identity and destinations in sync with the catalog."""
from pathlib import Path
import argparse
import json
import re
from xml.etree import ElementTree as ET

ROOT = Path(__file__).resolve().parent.parent
REPOSITORY = "https://github.com/MakeBoldSolutions/NuGet"
DOCUMENTATION = "https://nuget.makeboldspark.com"
DEMO = "https://demo.makeboldspark.com"
APPROVED_ICON_SHA256 = "0136c1e7e85e0f16d65f6401a1314a63d3856e459aa8c45f21f708970ad1820c"
BRAND_IMAGE_URL = "https://raw.githubusercontent.com/MakeBoldSolutions/NuGet/main/docs/branding/make-bold-solutions.png"
BLOCK = re.compile(r"<!-- package-branding:start -->.*?<!-- package-branding:end -->", re.S)


def metadata_description(package: dict) -> str:
    return f"{package['description']} Part of MakeBoldSpark. Developed by Mark Hazleton and Make Bold Solutions."


def description_props(packages: list[dict]) -> str:
    root = ET.Element("Project")
    root.append(ET.Comment(" Generated from eng/packages.json by eng/package_branding.py. "))
    for package in packages:
        group = ET.SubElement(root, "PropertyGroup", {"Condition": f"'$(PackageId)' == '{package['id']}'"})
        ET.SubElement(group, "Description").text = metadata_description(package)
        ET.SubElement(group, "Summary").text = package["description"]
    ET.indent(root, space="  ")
    return ET.tostring(root, encoding="unicode") + "\n"


def branding_block(package: dict, version: str) -> str:
    package_id, slug = package["id"], package["docsSlug"]
    return f"""<!-- package-branding:start -->
[![Make Bold Solutions]({BRAND_IMAGE_URL})](https://makeboldsolutions.com)

{package['description']}

Part of **MakeBoldSpark**. Developed by [Mark Hazleton](https://markhazleton.com) and [Make Bold Solutions](https://makeboldsolutions.com).

[![NuGet](https://img.shields.io/nuget/v/{package_id}.svg)](https://www.nuget.org/packages/{package_id}/)
[![MIT license](https://img.shields.io/badge/License-MIT-green.svg)]({REPOSITORY}/blob/main/src/{package_id}/LICENSE.txt)
[![Build]({REPOSITORY}/actions/workflows/ci.yml/badge.svg)]({REPOSITORY}/actions/workflows/ci.yml)

[Documentation]({DOCUMENTATION}/packages/{slug}/) | [API reference]({DOCUMENTATION}/api/{slug}/) | [DemoSite by MakeBoldSpark]({DEMO}{package['demoPath']})

[Source]({REPOSITORY}/tree/main/src/{package_id}) | [Issues]({REPOSITORY}/issues) | [MakeBoldSpark package suite]({REPOSITORY})

Release: **{version}**. Install only the packages your application needs.
<!-- package-branding:end -->"""


def sync(check: bool = False) -> None:
    version = ET.parse(ROOT / "eng/Version.props").findtext(".//SuiteVersion")
    packages = json.loads((ROOT / "eng/packages.json").read_text())["packages"]
    props_path = ROOT / "eng/PackageDescriptions.props"
    props = description_props(packages)
    if check:
        assert props_path.read_text(encoding="utf-8") == props, "Package descriptions drifted; run python eng/package_branding.py."
    else:
        props_path.write_text(props, encoding="utf-8")
    for package in packages:
        assert 30 <= len(package["description"]) <= 150, f"Use a concise summary for {package['id']}."
        assert package["description"].endswith("."), f"Use a complete summary sentence for {package['id']}."
        project = ROOT / package["project"]
        assert not ET.parse(project).findall(".//Description"), f"Keep package descriptions in eng/packages.json, not {project}."
        assert not ET.parse(project).findall(".//Summary"), f"Keep package summaries in eng/packages.json, not {project}."
        title = ET.parse(project).findtext(".//Title") or ""
        assert title.startswith(f"{package['id']} - "), f"Start the title with '{package['id']} - ' in {project}."
        for path in (ROOT / Path(package["project"]).parent).glob("README*.md"):
            text = path.read_text(encoding="utf-8-sig")
            for heading in ["## Install", "## License"]:
                assert heading in text.splitlines(), f"Add a '{heading}' section to {path}."
            assert len(BLOCK.findall(text)) == 1, f"Expected one branding block: {path}"
            block = branding_block(package, version)
            if check:
                assert BLOCK.search(text).group() == block, f"Branding drift in {path}; run python eng/package_branding.py."
            else:
                text = BLOCK.sub(lambda _: block, text)
                text = re.sub(r"(<!-- package-branding:end -->)\n+\[Documentation\]\([^\n]+\)\s*\n", r"\1\n\n", text, count=1)
                path.write_text(text, encoding="utf-8")
    print(f"{'Verified' if check else 'Synchronized'} branding for all {len(packages)} package READMEs.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true")
    sync(parser.parse_args().check)
