#!/usr/bin/env python3
"""Build matched release artifacts into dist/ (apworld, PopTracker pack, and optional plugin zip)."""

from __future__ import annotations

import argparse
import json
from pathlib import Path
from zipfile import ZIP_DEFLATED, ZipFile

from build_apworld import build_apworld
from build_tracker import build_tracker

REPO_ROOT = Path(__file__).resolve().parent.parent
DIST_DIR = REPO_ROOT / "dist"
MOD_BUILD_DIR = REPO_ROOT / "mod" / "bin" / "Release" / "netstandard2.1"


def build_plugin_zip(output: Path) -> Path | None:
    plugin_dll = MOD_BUILD_DIR / "WobblyLifeDecrypted.dll"
    if not plugin_dll.is_file():
        return None

    output.parent.mkdir(parents=True, exist_ok=True)
    with ZipFile(output, "w", ZIP_DEFLATED) as archive:
        for fname in ("WobblyLifeDecrypted.dll", "Archipelago.MultiClient.Net.dll", "websocket-sharp.dll"):
            src = MOD_BUILD_DIR / fname
            if src.is_file():
                archive.write(src, f"BepInEx/plugins/WobblyLifeDecrypted/{fname}")
    return output


def _default_version() -> str:
    ap_manifest = REPO_ROOT / "apworld" / "wobbly_life" / "archipelago.json"
    if ap_manifest.is_file():
        data = json.loads(ap_manifest.read_text(encoding="utf-8"))
        if isinstance(data.get("world_version"), str) and data["world_version"]:
            return data["world_version"]
    return "1.2.0"


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--version", default=_default_version())
    args = parser.parse_args()

    apworld = build_apworld(DIST_DIR / "wobbly_life.apworld")
    tracker = build_tracker(DIST_DIR / f"wobbly_life_tracker-{args.version}.zip")
    plugin = build_plugin_zip(DIST_DIR / f"WobblyLifeDecrypted-plugin-{args.version}.zip")

    print(f"Release artifacts ready in {DIST_DIR}:")
    print(f"  - {apworld.name}")
    print(f"  - {tracker.name}")
    if plugin:
        print(f"  - {plugin.name}")
    else:
        print("  - (plugin zip skipped: build mod/WobblyLifeDecrypted.csproj in Release mode first)")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
