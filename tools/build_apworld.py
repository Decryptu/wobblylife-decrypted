#!/usr/bin/env python3
"""Package apworld/wobbly_life/ + data/world_catalog.json into dist/wobbly_life.apworld."""

from __future__ import annotations

import argparse
from fnmatch import fnmatchcase
from pathlib import Path
from zipfile import ZIP_DEFLATED, ZipFile

REPO_ROOT = Path(__file__).resolve().parent.parent
SOURCE_DIR = REPO_ROOT / "apworld" / "wobbly_life"
CATALOG_PATH = REPO_ROOT / "data" / "world_catalog.json"
DEFAULT_OUTPUT = REPO_ROOT / "dist" / "wobbly_life.apworld"


def load_ignore_patterns(source_dir: Path) -> list[str]:
    apignore = source_dir / ".apignore"
    if not apignore.is_file():
        return []
    patterns: list[str] = []
    for line in apignore.read_text(encoding="utf-8").splitlines():
        cleaned = line.strip().lstrip("/")
        if cleaned and not cleaned.startswith("#"):
            patterns.append(cleaned)
    return patterns


def is_ignored(rel_posix: str, patterns: list[str]) -> bool:
    if rel_posix == ".apignore":
        return True
    parts = rel_posix.split("/")
    for pattern in patterns:
        if pattern.endswith("/"):
            dir_name = pattern.rstrip("/")
            if dir_name in parts[:-1] or rel_posix.startswith(pattern):
                return True
        elif fnmatchcase(rel_posix, pattern) or any(fnmatchcase(part, pattern) for part in parts):
            return True
    return False


def build_apworld(output: Path) -> Path:
    if not SOURCE_DIR.is_dir():
        raise FileNotFoundError(f"Missing world package directory: {SOURCE_DIR}")
    if not CATALOG_PATH.is_file():
        raise FileNotFoundError(f"Missing world catalog: {CATALOG_PATH}. Run tools/extract_catalog.py first.")

    patterns = load_ignore_patterns(SOURCE_DIR)
    files = sorted(p for p in SOURCE_DIR.rglob("*") if p.is_file())

    output.parent.mkdir(parents=True, exist_ok=True)
    with ZipFile(output, "w", ZIP_DEFLATED) as archive:
        for path in files:
            rel_posix = path.relative_to(SOURCE_DIR).as_posix()
            if is_ignored(rel_posix, patterns):
                continue
            archive.write(path, f"wobbly_life/{rel_posix}")
        archive.write(CATALOG_PATH, "wobbly_life/catalog_data.json")
    return output


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, default=DEFAULT_OUTPUT)
    args = parser.parse_args()
    built = build_apworld(args.output)
    print(f"Built {built}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
