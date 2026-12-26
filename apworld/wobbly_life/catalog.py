"""Load the Wobbly Life world catalog from the packaged apworld or repo data/."""

from __future__ import annotations

import json
import pkgutil
from functools import lru_cache
from pathlib import Path
from typing import Any

BASE_ID = 1_211_020_000


@lru_cache(maxsize=1)
def load_catalog() -> dict[str, Any]:
    raw = None
    try:
        raw = pkgutil.get_data(__package__ or "wobbly_life", "catalog_data.json")
    except (ValueError, FileNotFoundError, ModuleNotFoundError):
        raw = None
    if raw is not None:
        return json.loads(raw.decode("utf-8"))

    repo_catalog = Path(__file__).resolve().parents[2] / "data" / "world_catalog.json"
    if repo_catalog.is_file():
        return json.loads(repo_catalog.read_text(encoding="utf-8"))

    raise FileNotFoundError(
        "Could not locate catalog_data.json inside wobbly_life.apworld or data/world_catalog.json in repository."
    )
