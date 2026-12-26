"""Validation tests for the PopTracker auto-tracking pack."""

from __future__ import annotations

import json
import pathlib
import re
import unittest

REPO_ROOT = pathlib.Path(__file__).resolve().parent.parent
TRACKER_DIR = REPO_ROOT / "tracker"


class TrackerPackTests(unittest.TestCase):
    def test_tracker_json_files_valid(self) -> None:
        manifest = json.loads((TRACKER_DIR / "manifest.json").read_text(encoding="utf-8"))
        self.assertEqual(manifest["game_name"], "Wobbly Life")
        self.assertIn("standard", manifest["variants"])

        items = json.loads((TRACKER_DIR / "items" / "items.json").read_text(encoding="utf-8"))
        self.assertGreaterEqual(len(items), 19)

        for layout_name in ("items.json", "tracker.json"):
            data = json.loads((TRACKER_DIR / "layouts" / layout_name).read_text(encoding="utf-8"))
            self.assertIsInstance(data, dict)

    def test_item_mapping_codes_exist_in_items_json(self) -> None:
        items = json.loads((TRACKER_DIR / "items" / "items.json").read_text(encoding="utf-8"))
        defined_codes = {item["codes"] for item in items}

        lua = (TRACKER_DIR / "scripts" / "autotracking" / "item_mapping.lua").read_text(encoding="utf-8")
        mapped_codes = set(re.findall(r'\{\s*"([^"]+)"\s*,\s*"toggle"\s*\}', lua))
        self.assertEqual(defined_codes, mapped_codes)


if __name__ == "__main__":
    unittest.main()
