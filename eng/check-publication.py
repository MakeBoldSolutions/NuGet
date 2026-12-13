"""Check immutable NuGet.org versions against the actual release files, allowing repository signatures."""
from concurrent.futures import ThreadPoolExecutor
from io import BytesIO
from pathlib import Path
from urllib.error import HTTPError
from urllib.request import Request, urlopen
import argparse
import hashlib
import json
import time
import zipfile


def contents(data: bytes) -> dict:
    with zipfile.ZipFile(BytesIO(data)) as archive:
        return {name: hashlib.sha256(archive.read(name)).hexdigest() for name in archive.namelist()
                if name != ".signature.p7s" and not name.endswith("/")}


def check(package: dict, directory: Path) -> bool:
    name = package["id"].lower()
    version = package["version"].lower()
    url = f"https://api.nuget.org/v3-flatcontainer/{name}/{version}/{name}.{version}.nupkg"
    try:
        with urlopen(Request(url, headers={"User-Agent": "MakeBoldSolutions-NuGet-Release/1.0"}), timeout=30) as response:
            remote = response.read()
    except HTTPError as error:
        if error.code == 404:
            print(f"Not indexed: {package['id']} {version}")
            return False
        raise
    if contents(remote) != contents((directory / package["file"]).read_bytes()):
        raise RuntimeError(f"NuGet.org already has different contents for {package['id']} {version}. Choose a new suite version.")
    print(f"Verified immutable package: {package['id']} {version}")
    return True


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    parser.add_argument("--require-all", action="store_true")
    parser.add_argument("--wait-seconds", type=int, default=0)
    args = parser.parse_args()
    manifest = json.loads((args.directory / "release-manifest.json").read_text())
    pending = manifest["packages"]
    deadline = time.monotonic() + args.wait_seconds
    while pending:
        with ThreadPoolExecutor(max_workers=4) as executor:
            results = list(executor.map(lambda package: check(package, args.directory), pending))
        pending = [package for package, found in zip(pending, results) if not found]
        if not args.require_all or not pending or time.monotonic() >= deadline:
            break
        time.sleep(min(10, max(0, deadline - time.monotonic())))
    if args.require_all and pending:
        raise SystemExit("Publication indexing is incomplete. Preserve the original artifacts and rerun the failed publishing job after NuGet.org indexing completes.")
