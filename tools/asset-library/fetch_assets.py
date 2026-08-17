#!/usr/bin/env python3
"""Fetch (or report on) the assets listed in manifest.json.

Most sources in the manifest are portal pages rather than direct downloads, so this
script deliberately does two different things:

  * entries with a direct file URL are downloaded, checksummed and unpacked
  * entries that need a browser (login walls, per-model licence acceptance) are
    reported as manual steps, with the URL and licence printed

That split is intentional. Scraping a portal that gates downloads behind a licence
click would strip exactly the record we need to prove the asset is usable, so those
stay manual on purpose.

Usage:
    python3 fetch_assets.py --list
    python3 fetch_assets.py --category nature
    python3 fetch_assets.py --all --out ../../Assets/FireWing/Content
"""

from __future__ import annotations

import argparse
import hashlib
import json
import shutil
import sys
import tarfile
import urllib.request
import zipfile
from pathlib import Path

MANIFEST = Path(__file__).with_name("manifest.json")

# Licences that permit shipping the asset inside the game and the installer.
REDISTRIBUTABLE = {
    "CC0-1.0",
    "CC-BY-4.0",
    "CC-BY-3.0",
    "MIT",
    "Apache-2.0",
}


def load_manifest() -> dict:
    with MANIFEST.open(encoding="utf-8") as fh:
        return json.load(fh)


def is_direct_download(entry: dict) -> bool:
    """True when the URL points at a file rather than a portal page."""
    url = entry.get("url", "")
    return url.endswith((".zip", ".tar.gz", ".tgz", ".glb", ".gltf", ".fbx", ".png", ".hdr", ".wav"))


def download(url: str, dest: Path) -> Path:
    dest.parent.mkdir(parents=True, exist_ok=True)
    print(f"    downloading {url}")

    # Some CDNs reject the default urllib agent outright.
    request = urllib.request.Request(url, headers={"User-Agent": "FireWing-AssetFetcher/1.0"})
    with urllib.request.urlopen(request, timeout=60) as response, dest.open("wb") as out:
        shutil.copyfileobj(response, out)

    digest = hashlib.sha256(dest.read_bytes()).hexdigest()
    print(f"    saved {dest.name} ({dest.stat().st_size // 1024} KiB, sha256 {digest[:16]}…)")
    return dest


def unpack(archive: Path, target: Path) -> None:
    target.mkdir(parents=True, exist_ok=True)

    if archive.suffix == ".zip":
        with zipfile.ZipFile(archive) as zf:
            _safe_extract_zip(zf, target)
    elif archive.name.endswith((".tar.gz", ".tgz")):
        with tarfile.open(archive) as tf:
            _safe_extract_tar(tf, target)
    else:
        return

    print(f"    unpacked into {target}")


def _safe_extract_zip(zf: zipfile.ZipFile, target: Path) -> None:
    # Guard against archive entries that escape the target directory.
    for member in zf.namelist():
        resolved = (target / member).resolve()
        if not str(resolved).startswith(str(target.resolve())):
            raise RuntimeError(f"Refusing to extract path outside target: {member}")
    zf.extractall(target)


def _safe_extract_tar(tf: tarfile.TarFile, target: Path) -> None:
    for member in tf.getmembers():
        resolved = (target / member.name).resolve()
        if not str(resolved).startswith(str(target.resolve())):
            raise RuntimeError(f"Refusing to extract path outside target: {member.name}")
    tf.extractall(target)


def write_attribution(entries: list[dict], out_dir: Path) -> None:
    """CC-BY requires attribution to travel with the build, so generate it here rather
    than relying on anyone remembering to update a credits file."""
    lines = ["# Third-party asset attribution", ""]
    for entry in sorted(entries, key=lambda e: e.get("source", "")):
        lines.append(f"- **{entry['name']}** — {entry['license']}")
        lines.append(f"  - Source: {entry['source']} ({entry['url']})")
        if entry.get("attribution"):
            lines.append(f"  - Credit: {entry['attribution']}")
        lines.append("")

    path = out_dir / "ATTRIBUTION.md"
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text("\n".join(lines), encoding="utf-8")
    print(f"\nWrote {path}")


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--list", action="store_true", help="print the catalog and exit")
    parser.add_argument("--category", help="restrict to one category")
    parser.add_argument("--all", action="store_true", help="fetch every direct-download entry")
    parser.add_argument("--out", default="../../Assets/FireWing/Content", help="download destination")
    args = parser.parse_args()

    manifest = load_manifest()
    entries = manifest["entries"]

    if args.category:
        entries = [e for e in entries if e.get("category") == args.category]

    if args.list or not args.all:
        print(f"{len(entries)} entries\n")
        for entry in entries:
            flag = "auto" if is_direct_download(entry) else "manual"
            warn = "" if entry["license"] in REDISTRIBUTABLE else "  ⚠ check redistribution rights"
            print(f"  [{flag:6}] {entry['id']:34} {entry['license']:<12} {entry['name']}{warn}")
        if not args.all:
            print("\nRe-run with --all to download the entries marked 'auto'.")
        return 0

    out_dir = (Path(__file__).parent / args.out).resolve()
    manual: list[dict] = []
    failed: list[tuple[str, str]] = []

    for entry in entries:
        print(f"\n{entry['id']}  ({entry['license']})")

        if entry["license"] not in REDISTRIBUTABLE:
            print("    SKIPPED — licence does not clearly permit redistribution.")
            manual.append(entry)
            continue

        if not is_direct_download(entry):
            print(f"    MANUAL — download from {entry['url']}")
            manual.append(entry)
            continue

        target = out_dir / entry["category"] / entry["id"]
        try:
            archive = download(entry["url"], target / Path(entry["url"]).name)
            unpack(archive, target)
        except Exception as exc:  # noqa: BLE001 — one bad entry must not abort the run
            print(f"    FAILED — {exc}")
            failed.append((entry["id"], str(exc)))

    write_attribution([e for e in entries if e["license"] in REDISTRIBUTABLE], out_dir)

    if manual:
        print(f"\n{len(manual)} entr(ies) need a manual download:")
        for entry in manual:
            print(f"  - {entry['id']}: {entry['url']}")

    if failed:
        print(f"\n{len(failed)} download(s) failed:")
        for asset_id, reason in failed:
            print(f"  - {asset_id}: {reason}")
        return 1

    return 0


if __name__ == "__main__":
    sys.exit(main())
