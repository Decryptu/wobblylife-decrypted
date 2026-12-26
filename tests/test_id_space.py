"""Verify that mod/Core/IdSpace.cs mirrors BASE_ID and item offsets in apworld/wobbly_life/items.py."""

from __future__ import annotations

import pathlib
import re
import unittest

REPO_ROOT = pathlib.Path(__file__).resolve().parent.parent


class IdSpaceMirrorTests(unittest.TestCase):
    def test_base_id_and_item_offsets_match(self) -> None:
        cs_text = (REPO_ROOT / "mod" / "Core" / "IdSpace.cs").read_text(encoding="utf-8")
        py_catalog = (REPO_ROOT / "apworld" / "wobbly_life" / "catalog.py").read_text(encoding="utf-8")
        py_items = (REPO_ROOT / "apworld" / "wobbly_life" / "items.py").read_text(encoding="utf-8")

        cs_base = re.search(r"public const long BaseId = ([0-9_]+)L;", cs_text)
        py_base = re.search(r"BASE_ID = ([0-9_]+)", py_catalog)
        self.assertIsNotNone(cs_base)
        self.assertIsNotNone(py_base)
        self.assertEqual(
            int(cs_base.group(1).replace("_", "")),
            int(py_base.group(1).replace("_", "")),
        )

        cs_offsets = {int(m) for m in re.findall(r"BaseId \+ (\d+);", cs_text)}
        py_offsets = {int(m) for m in re.findall(r"ItemSpec\(BASE_ID \+ (\d+),", py_items)}
        self.assertEqual(cs_offsets, py_offsets)


if __name__ == "__main__":
    unittest.main()
