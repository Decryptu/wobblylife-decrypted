"""Sanity and schema validation tests for data/world_catalog.json."""

from __future__ import annotations

import json
import pathlib
import unittest
import uuid

REPO_ROOT = pathlib.Path(__file__).resolve().parent.parent
CATALOG_PATH = REPO_ROOT / "data" / "world_catalog.json"


def is_valid_guid(value: str) -> bool:
    try:
        parsed = uuid.UUID(value)
    except (ValueError, TypeError):
        return False
    return str(parsed) == value.lower()


class WorldCatalogTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls) -> None:
        cls.catalog = json.loads(CATALOG_PATH.read_text(encoding="utf-8"))

    def test_top_level_schema(self) -> None:
        self.assertEqual(self.catalog["schema_version"], 1)
        self.assertTrue(self.catalog["game_build"])
        for key in (
            "counts",
            "presents",
            "museum_collections",
            "fish_areas",
            "jobs",
            "missions",
            "houses",
            "vehicles",
            "clothing",
            "pets",
            "default_clothing_asset_guids",
        ):
            self.assertIn(key, self.catalog)

    def test_counts_match_entries(self) -> None:
        counts = self.catalog["counts"]
        self.assertEqual(counts["presents_total"], len(self.catalog["presents"]))
        self.assertEqual(
            counts["presents_wobbly_island"],
            sum(1 for p in self.catalog["presents"] if p["world"] == "wobbly_island"),
        )
        self.assertEqual(
            counts["presents_space"],
            sum(1 for p in self.catalog["presents"] if p["world"] == "space"),
        )
        self.assertEqual(counts["museum_collections"], len(self.catalog["museum_collections"]))
        self.assertEqual(
            counts["museum_artifacts"],
            sum(len(c["artifact_guids"]) for c in self.catalog["museum_collections"]),
        )
        self.assertEqual(counts["fish_areas"], len(self.catalog["fish_areas"]))
        self.assertEqual(counts["jobs"], len(self.catalog["jobs"]))
        self.assertEqual(counts["missions"], len(self.catalog["missions"]))
        self.assertEqual(counts["houses"], len(self.catalog["houses"]))
        self.assertEqual(counts["vehicles"], len(self.catalog["vehicles"]))
        self.assertEqual(counts["clothing"], len(self.catalog["clothing"]))
        self.assertEqual(counts["pets"], len(self.catalog["pets"]))

    def test_non_empty_expected_minimums(self) -> None:
        counts = self.catalog["counts"]
        self.assertGreaterEqual(counts["presents_wobbly_island"], 100)
        self.assertGreaterEqual(counts["presents_space"], 40)
        self.assertGreaterEqual(counts["museum_collections"], 15)
        self.assertGreaterEqual(counts["museum_artifacts"], 60)
        self.assertGreaterEqual(counts["jobs"], 50)
        self.assertGreaterEqual(counts["missions"], 80)
        self.assertGreaterEqual(counts["houses"], 30)
        self.assertGreaterEqual(counts["vehicles"], 100)
        self.assertGreaterEqual(counts["clothing"], 600)
        self.assertGreaterEqual(counts["pets"], 30)

    def test_unique_valid_guids_per_category(self) -> None:
        for category in ("presents", "jobs", "missions", "houses", "vehicles", "clothing", "pets"):
            entries = self.catalog[category]
            guids = [e["guid"] for e in entries]
            self.assertEqual(len(guids), len(set(guids)), f"Duplicate GUIDs in {category}")
            for guid in guids:
                self.assertTrue(is_valid_guid(guid), f"Invalid GUID {guid!r} in {category}")

        artifact_guids = [
            g for col in self.catalog["museum_collections"] for g in col["artifact_guids"]
        ]
        self.assertEqual(len(artifact_guids), len(set(artifact_guids)), "Duplicate museum artifact GUIDs")
        for guid in artifact_guids:
            self.assertTrue(is_valid_guid(guid), f"Invalid museum artifact GUID {guid!r}")

    def test_valid_worlds_and_house_costs(self) -> None:
        valid_worlds = {"wobbly_island", "space"}
        for category in ("presents", "museum_collections", "fish_areas", "jobs", "missions", "houses", "vehicles", "pets"):
            for entry in self.catalog[category]:
                self.assertIn(entry["world"], valid_worlds, f"Unexpected world in {category}: {entry}")

        for house in self.catalog["houses"]:
            self.assertGreater(house["cost"], 0, f"House cost should be positive: {house}")


if __name__ == "__main__":
    unittest.main()
