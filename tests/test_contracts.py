"""Cross-layer contract tests verifying consistency across catalog, apworld, mod, tracker, and site."""

from __future__ import annotations

import json
import pathlib
import re
import tempfile
import unittest
import zipfile

REPO_ROOT = pathlib.Path(__file__).resolve().parent.parent


class CrossLayerContractTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls) -> None:
        cls.catalog = json.loads((REPO_ROOT / "data" / "world_catalog.json").read_text(encoding="utf-8"))
        cls.grant_cs = (REPO_ROOT / "mod" / "Core" / "ItemGrantService.cs").read_text(encoding="utf-8")

    def test_all_mod_grant_guids_exist_in_catalog(self) -> None:
        all_catalog_guids = (
            {h["guid"] for h in self.catalog["houses"]}
            | {p["guid"] for p in self.catalog["pets"]}
            | {v["guid"] for v in self.catalog["vehicles"]}
            | {c["guid"] for c in self.catalog["clothing"]}
        )

        cs_guids = re.findall(r'new Guid\("([0-9a-fA-F-]+)"\)', self.grant_cs)
        self.assertGreaterEqual(len(cs_guids), 30)
        for guid in cs_guids:
            self.assertIn(
                guid.lower(),
                all_catalog_guids,
                f"GUID {guid} in ItemGrantService.cs not found in data/world_catalog.json",
            )

    def test_site_yaml_options_exist_in_apworld(self) -> None:
        app_js = (REPO_ROOT / "site" / "app.js").read_text(encoding="utf-8")
        options_py = (REPO_ROOT / "apworld" / "wobbly_life" / "options.py").read_text(encoding="utf-8")

        emitted_keys = re.findall(r"`  ([a-z_]+): \$\{", app_js)
        self.assertGreaterEqual(len(emitted_keys), 10)
        for key in emitted_keys:
            self.assertRegex(
                options_py,
                rf"(?m)^\s+{re.escape(key)}:",
                f"Option '{key}' emitted by site/app.js is missing from WobblyLifeOptions",
            )

    def test_tracker_item_ids_match_apworld(self) -> None:
        lua = (REPO_ROOT / "tracker" / "scripts" / "autotracking" / "item_mapping.lua").read_text(encoding="utf-8")
        py_items = (REPO_ROOT / "apworld" / "wobbly_life" / "items.py").read_text(encoding="utf-8")

        lua_offsets = {int(m) for m in re.findall(r"\[BASE_ID \+ (\d+)\]", lua)}
        py_offsets = {int(m) for m in re.findall(r"ItemSpec\(BASE_ID \+ (\d+),", py_items)}
        self.assertTrue(lua_offsets, "No item offsets found in item_mapping.lua")
        self.assertTrue(lua_offsets.issubset(py_offsets), f"Unknown tracker offsets: {lua_offsets - py_offsets}")

    def test_tracker_zip_build_integrity(self) -> None:
        import sys
        sys.path.insert(0, str(REPO_ROOT / "tools"))
        from build_tracker import build_tracker

        with tempfile.TemporaryDirectory() as td:
            out = pathlib.Path(td) / "tracker.zip"
            build_tracker(out)
            with zipfile.ZipFile(out) as zf:
                self.assertIsNone(zf.testzip())
                names = set(zf.namelist())
                for req in (
                    "manifest.json",
                    "items/items.json",
                    "maps/maps.json",
                    "locations/locations.json",
                    "scripts/init.lua",
                    "scripts/logic.lua",
                    "scripts/autotracking/archipelago.lua",
                    "scripts/autotracking/item_mapping.lua",
                    "scripts/autotracking/location_mapping.lua",
                    "images/maps/wobbly_island.png",
                    "images/maps/space.png",
                    "images/items/space_license.png",
                    "images/items/jetpack.png",
                ):
                    self.assertIn(req, names, f"Missing {req} in built tracker zip")
                locs = json.loads(zf.read("locations/locations.json").decode("utf-8"))
                self.assertGreaterEqual(len(locs), 6)
                mapped_pins = sum(
                    1
                    for region in locs
                    for child in region.get("children", [])
                    if child.get("map_locations")
                )
                self.assertGreaterEqual(mapped_pins, 200)


if __name__ == "__main__":
    unittest.main()
