"""Validate the extracted web map data (site/data/map.json) and terrain grids."""

from __future__ import annotations

import base64
import json
import unittest
import zlib
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parent.parent
MAP_JSON = REPO_ROOT / "site" / "data" / "map.json"


class MapDataTests(unittest.TestCase):
    def test_map_json_exists_and_validates_worlds(self) -> None:
        self.assertTrue(MAP_JSON.is_file(), f"Missing {MAP_JSON}")
        data = json.loads(MAP_JSON.read_text(encoding="utf-8"))
        self.assertEqual(data["schema_version"], 1)
        worlds = {w["key"]: w for w in data["worlds"]}
        self.assertEqual(set(worlds.keys()), {"wobbly_island", "space"})

        for key, world in worlds.items():
            w = int(world["w"])
            h = int(world["h"])
            self.assertGreaterEqual(w, 100)
            self.assertGreaterEqual(h, 100)
            raw = zlib.decompress(base64.b64decode(world["grid"]))
            self.assertEqual(len(raw), w * h, f"{key}: expected {w * h} bytes, got {len(raw)}")
            nonzero = sum(1 for b in raw if b > 0)
            self.assertGreater(nonzero, (w * h) * 0.05, f"{key}: terrain grid unexpectedly empty")
            self.assertGreater(len(world["locations"]), 50)

        self.assertGreater(len(data["unplaced"]), 100)


if __name__ == "__main__":
    unittest.main()
