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
BLOCK = re.compile(r"<!-- package-branding:start -->.*?<!-- package-branding:end -->", re.S)


def branding_block(package: dict, version: str) -> str:
    package_id, slug = package["id"], package["docsSlug"]
    return f"""<!-- package-branding:start -->
[![Make Bold Solutions](https://raw.githubusercontent.com/MakeBoldSolutions/NuGet/main/docs/branding/make-bold-solutions.png)](https://makeboldsolutions.com)

Developed by [Mark Hazleton](https://markhazleton.com) and [Make Bold Solutions](https://makeboldsolutions.com).

[![NuGet](https://img.shields.io/nuget/v/{package_id}.svg)](https://www.nuget.org/packages/{package_id}/)
[![MIT license](https://img.shields.io/badge/License-MIT-green.svg)]({REPOSITORY}/blob/main/src/{package_id}/LICENSE.txt)
[![Build]({REPOSITORY}/actions/workflows/ci.yml/badge.svg)]({REPOSITORY}/actions/workflows/ci.yml)

[Documentation]({DOCUMENTATION}/packages/{slug}/) | [API reference]({DOCUMENTATION}/api/{slug}/) | [DemoSite by MakeBoldSpark]({DEMO}{package['demoPath']})

[Source]({REPOSITORY}/tree/main/src/{package_id}) | [Issues]({REPOSITORY}/issues) | [Make Bold Solutions NuGet suite]({REPOSITORY})

Release: **{version}**. Install only the packages your application needs.
<!-- package-branding:end -->"""


def sync(check: bool = False) -> None:
    version = ET.parse(ROOT / "eng/Version.props").findtext(".//SuiteVersion")
    packages = json.loads((ROOT / "eng/packages.json").read_text())["packages"]
    for package in packages:
        for path in (ROOT / Path(package["project"]).parent).glob("README*.md"):
            text = path.read_text(encoding="utf-8-sig")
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
