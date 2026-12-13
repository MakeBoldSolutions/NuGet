"""Update the authoritative suite version and the embedded SPA's required npm metadata together."""
from pathlib import Path
from xml.etree import ElementTree as ET
import argparse
import json
import re

root = Path(__file__).resolve().parent.parent
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("version")
args = parser.parse_args()
if not re.fullmatch(r"\d+\.\d+\.\d+(?:-[0-9A-Za-z]+(?:[.-][0-9A-Za-z]+)*)?", args.version):
    parser.error("Use a SemVer version such as 5.0.0 or 5.0.1-rc.1.")
version_file = root / "eng/Version.props"
tree = ET.parse(version_file)
tree.find(".//SuiteVersion").text = args.version
ET.indent(tree, space="  ")
tree.write(version_file, encoding="utf-8")
for name in ["package.json", "package-lock.json"]:
    path = root / "ui/ApiTestSpark" / name
    data = json.loads(path.read_text())
    data["version"] = args.version
    if "packages" in data:
        data["packages"][""]["version"] = args.version
    path.write_text(json.dumps(data, indent=2) + "\n")
print(f"Suite and embedded SPA versions are now {args.version}.")
