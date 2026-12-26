#!/usr/bin/env python3
"""Verify wobbly_life.apworld against Archipelago 0.6.8+ generation."""

from __future__ import annotations

import argparse
import logging
import os
import shutil
import sys
import tempfile
import types
import zipfile
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parent.parent
DEFAULT_AP_DIR = Path(os.environ.get("ARCHIPELAGO_DIR", r"C:\ProgramData\Archipelago"))
DEFAULT_APWORLD = REPO_ROOT / "dist" / "wobbly_life.apworld"


def check_archive(apworld_path: Path) -> None:
    assert apworld_path.is_file(), f"Missing {apworld_path}. Run tools/build_apworld.py first."
    with zipfile.ZipFile(apworld_path) as zf:
        assert zf.testzip() is None, f"Corrupt zip entries in {apworld_path}"
        names = set(zf.namelist())
        for required in (
            "wobbly_life/__init__.py",
            "wobbly_life/archipelago.json",
            "wobbly_life/catalog.py",
            "wobbly_life/catalog_data.json",
            "wobbly_life/items.py",
            "wobbly_life/locations.py",
            "wobbly_life/options.py",
            "wobbly_life/regions.py",
            "wobbly_life/docs/setup_en.md",
        ):
            assert required in names, f"Missing {required} in {apworld_path}"
    print(f"PASS archive ({apworld_path.name}, {len(names)} files)")


CASES: list[tuple[str, dict[str, str]]] = [
    (
        "solo_default",
        {
            "Wobbly.yaml": (
                "name: Wobbly\n"
                "game: Wobbly Life\n"
                "Wobbly Life:\n"
                "  goal: present_hunt\n"
                "  include_space: false\n"
            )
        },
    ),
    (
        "solo_full_space_void_boss",
        {
            "SpaceWobbly.yaml": (
                "name: SpaceWobbly\n"
                "game: Wobbly Life\n"
                "Wobbly Life:\n"
                "  goal: void_boss\n"
                "  include_space: true\n"
                "  presents_mode: all\n"
                "  museum_mode: artifacts_and_collections\n"
                "  jobs_mode: all_dispensors\n"
                "  include_missions: true\n"
                "  houses_mode: all\n"
                "  include_fishing: true\n"
                "  trap_percentage: 15\n"
            )
        },
    ),
    (
        "solo_museum_curator",
        {
            "Curator.yaml": (
                "name: Curator\n"
                "game: Wobbly Life\n"
                "Wobbly Life:\n"
                "  goal: museum_curator\n"
                "  museum_mode: collections_only\n"
                "  death_link: true\n"
                "  death_link_mode: knockout\n"
            )
        },
    ),
    (
        "solo_mansion_owner",
        {
            "Tycoon.yaml": (
                "name: Tycoon\n"
                "game: Wobbly Life\n"
                "Wobbly Life:\n"
                "  goal: mansion_owner\n"
                "  houses_mode: all\n"
            )
        },
    ),
    (
        "solo_empty_pool_guard",
        {
            "Minimal.yaml": (
                "name: Minimal\n"
                "game: Wobbly Life\n"
                "Wobbly Life:\n"
                "  goal: job_master\n"
                "  presents_mode: off\n"
                "  museum_mode: off\n"
                "  jobs_mode: off\n"
                "  include_missions: false\n"
                "  houses_mode: off\n"
                "  include_fishing: false\n"
            )
        },
    ),
    (
        "multiworld_2p",
        {
            "IslandPlayer.yaml": (
                "name: IslandPlayer\n"
                "game: Wobbly Life\n"
                "Wobbly Life:\n"
                "  goal: present_hunt\n"
                "  include_space: false\n"
            ),
            "SpacePlayer.yaml": (
                "name: SpacePlayer\n"
                "game: Wobbly Life\n"
                "Wobbly Life:\n"
                "  goal: void_boss\n"
                "  include_space: true\n"
                "  presents_mode: milestones\n"
                "  museum_mode: collections_only\n"
            ),
        },
    ),
]


def run_generation_suite(ap_dir: Path, apworld_path: Path, seed: int) -> None:
    logging.disable(logging.CRITICAL)
    sys.modules.setdefault("bsdiff4", types.ModuleType("bsdiff4"))
    mu = types.ModuleType("ModuleUpdate")
    mu.update = lambda *a, **k: None
    sys.modules.setdefault("ModuleUpdate", mu)

    lib_dir = ap_dir / "lib"
    lib_zip = lib_dir / "library.zip"
    assert lib_zip.is_file(), f"Archipelago library.zip not found at {lib_zip}"
    sys.path.insert(0, str(lib_zip))
    sys.path.insert(0, str(lib_dir))

    with tempfile.TemporaryDirectory() as settings_td:
        import Utils

        Utils.user_path = lambda *parts: str(Path(settings_td, *parts))
        world_dir = Path(settings_td, "worlds")
        world_dir.mkdir()
        shutil.copyfile(apworld_path, world_dir / "wobbly_life.apworld")

        from BaseClasses import CollectionState
        from Generate import main as gen_main
        from Main import main as run_main

        for label, yamls in CASES:
            prev_cwd = os.getcwd()
            with tempfile.TemporaryDirectory() as td:
                os.chdir(td)
                try:
                    pdir = Path(td) / "players"
                    odir = Path(td) / "out"
                    pdir.mkdir()
                    odir.mkdir()
                    for fname, content in yamls.items():
                        (pdir / fname).write_text(content, encoding="utf-8")
                    args = types.SimpleNamespace(
                        weights_file_path="",
                        sameoptions=False,
                        player_files_path=str(pdir),
                        seed=seed,
                        multi=len(yamls),
                        spoiler=1,
                        outputpath=str(odir),
                        allow_quantity=False,
                        race=False,
                        meta_file_path="",
                        log_level="warning",
                        log_time=False,
                        csv_output=False,
                        plando=None,
                        skip_prog_balancing=False,
                        skip_output=False,
                        spoiler_only=False,
                    )
                    erargs, rolled_seed = gen_main(args)
                    mw = run_main(erargs, rolled_seed)
                finally:
                    os.chdir(prev_cwd)

                archives = list(odir.glob("*.zip"))
                assert len(archives) == 1, (label, archives)
                with zipfile.ZipFile(archives[0]) as seed_zip:
                    assert seed_zip.testzip() is None
                    assert any(name.endswith(".archipelago") for name in seed_zip.namelist()), label

                for p in mw.player_ids:
                    w = mw.worlds[p]
                    sd = w.fill_slot_data()
                    assert sd["schema_version"] == 1
                    assert len(sd["location_guid_map"]) > 0

                    if label == "solo_default":
                        assert sd["include_space"] is False
                        assert all(v["world"] == "wobbly_island" for v in sd["location_guid_map"].values())
                        assert "Space License" not in {
                            l.item.name for l in mw.get_filled_locations() if l.item and l.item.player == p
                        }
                    elif label == "solo_full_space_void_boss":
                        assert sd["include_space"] is True
                        assert sd["goal"] == "void_boss"
                        space_locs = [
                            loc for loc in mw.get_locations(p)
                            if loc.address is not None and loc.name.startswith("Space ")
                        ]
                        assert len(space_locs) > 50, len(space_locs)
                        empty = CollectionState(mw)
                        assert not any(loc.can_reach(empty) for loc in space_locs), "Space must be locked without Space License"
                        with_license = CollectionState(mw)
                        with_license.collect(w.create_item("Space License"), True)
                        assert any(loc.can_reach(with_license) for loc in space_locs), "Space station should unlock with Space License"
                        assert not mw.completion_condition[p](with_license), "Void Boss must require Deep Space items"
                        with_deep = with_license.copy()
                        with_deep.collect(w.create_item("Spaceship License"), True)
                        with_deep.collect(w.create_item("Robot Flight Suit"), True)
                        with_deep.sweep_for_advancements(
                            locations=[l for l in mw.get_locations(p) if l.address is None]
                        )
                        assert mw.completion_condition[p](with_deep), "Void Boss should be reachable with Space License + Spaceship + Robot Flight Suit"
                    elif label == "solo_museum_curator":
                        assert sd["death_link"] is True
                        assert sd["death_link_mode"] == "knockout"

                    if label == "solo_full_space_void_boss":
                        # Verify Universal Tracker (UT) YAML-less regeneration matches active locations 1:1
                        assert getattr(w, "ut_can_gen_without_yaml", False) is True
                        interpreted = w.interpret_slot_data(sd)
                        assert interpreted == sd
                        orig_loc_names = {loc.name for loc in mw.get_locations(p) if loc.address is not None}

                        from BaseClasses import MultiWorld
                        ut_mw = MultiWorld(1)
                        ut_mw.set_seed(seed)
                        ut_mw.game[1] = "Wobbly Life"
                        ut_mw.re_gen_passthrough = {"Wobbly Life": interpreted}
                        ut_world = type(w)(ut_mw, 1)
                        ut_mw.worlds[1] = ut_world
                        ut_world.options = type(w).options_dataclass(
                            **{name: opt.from_any(opt.default) for name, opt in type(w).options_dataclass.type_hints.items()}
                        )
                        ut_world.generate_early()
                        ut_world.create_regions()
                        ut_loc_names = {loc.name for loc in ut_mw.get_locations(1) if loc.address is not None}
                        assert ut_loc_names == orig_loc_names, (
                            f"UT regenerated {len(ut_loc_names)} locs != {len(orig_loc_names)} original locs"
                        )
                        print(f"PASS ut_passthrough_regen (matched {len(ut_loc_names)} locations without YAML)")

                print(
                    f"PASS {label} (players={mw.players}, items={len(mw.get_items())}, locs={len(mw.get_locations())})"
                )


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--ap-dir", type=Path, default=DEFAULT_AP_DIR)
    parser.add_argument("--apworld", type=Path, default=DEFAULT_APWORLD)
    parser.add_argument("--seed", type=int, default=1211020)
    args = parser.parse_args()

    check_archive(args.apworld)
    run_generation_suite(args.ap_dir, args.apworld, args.seed)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
