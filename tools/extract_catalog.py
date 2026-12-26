#!/usr/bin/env python3
"""Extract structured Wobbly Life IDs and metadata into data/world_catalog.json.

Reads directly from the local Steam install's Addressables catalog and Unity
asset bundles via UnityPy. Emits only structured technical metadata (GUIDs,
object names, costs, categories, and counts) — never raw game assets,
localization prose, or decompiled source.

Usage:
    python tools/extract_catalog.py
    python tools/extract_catalog.py --game-dir "D:\\SteamLibrary\\steamapps\\common\\Wobbly Life"
"""

from __future__ import annotations

import argparse
import base64
import concurrent.futures
import json
import os
import pathlib
import struct
import sys
from typing import Any

import UnityPy

DEFAULT_GAME_DIR = r"D:\SteamLibrary\steamapps\common\Wobbly Life"

SELECTION_TYPE_NAMES = {
    0: "None",
    1: "Hat",
    2: "Top",
    3: "Bottom",
    4: "Outfit",
}

MISSION_CATEGORY_NAMES = {
    0: "None",
    1: "Main",
    2: "Side",
    3: "Secret",
}


def decode_addressables_catalog(catalog_path: pathlib.Path) -> tuple[dict[str, str], dict[str, str]]:
    """Return (primary_key -> bundle_filename, internal_id -> bundle_filename)."""
    cat = json.loads(catalog_path.read_text(encoding="utf-8"))
    ids = cat["m_InternalIds"]
    prefixes = cat.get("m_InternalIdPrefixes", [])

    def expand(raw: str) -> str:
        if "#" in raw and raw[0].isdigit():
            idx_str, rest = raw.split("#", 1)
            return prefixes[int(idx_str)] + rest
        return raw

    expanded = [expand(x) for x in ids]

    ed = base64.b64decode(cat["m_EntryDataString"])
    entry_count = struct.unpack_from("<i", ed, 0)[0]
    entries = [struct.unpack_from("<7i", ed, 4 + i * 28) for i in range(entry_count)]

    bd = base64.b64decode(cat["m_BucketDataString"])
    bucket_count = struct.unpack_from("<i", bd, 0)[0]
    off = 4
    buckets: list[tuple[int, tuple[int, ...]]] = []
    for _ in range(bucket_count):
        doff, count = struct.unpack_from("<ii", bd, off)
        off += 8
        bentries = struct.unpack_from(f"<{count}i", bd, off)
        off += 4 * count
        buckets.append((doff, bentries))

    kd = base64.b64decode(cat["m_KeyDataString"])

    def read_key(doff: int) -> Any:
        ktype = kd[doff]
        if ktype == 0:
            length = struct.unpack_from("<i", kd, doff + 1)[0]
            return kd[doff + 5 : doff + 5 + length].decode("ascii", errors="replace")
        if ktype == 1:
            length = struct.unpack_from("<i", kd, doff + 1)[0]
            return kd[doff + 5 : doff + 5 + length].decode("utf-16-le", errors="replace")
        return None

    internal_to_bundle: dict[str, str] = {}
    for internal_idx, _prov, dep_idx, _dh, _di, _pk, _rt in entries:
        aid = expanded[internal_idx]
        if 0 <= dep_idx < len(buckets):
            for dep_entry in buckets[dep_idx][1]:
                bid = expanded[entries[dep_entry][0]]
                if bid.endswith(".bundle"):
                    internal_to_bundle[aid] = pathlib.Path(bid).name
                    break

    key_to_bundle: dict[str, str] = {}
    for doff, bentries in buckets:
        key = read_key(doff)
        if not isinstance(key, str):
            continue
        for ei in bentries:
            _internal_idx, _prov, dep_idx, _dh, _di, _pk, _rt = entries[ei]
            if 0 <= dep_idx < len(buckets):
                for dep_entry in buckets[dep_idx][1]:
                    bid = expanded[entries[dep_entry][0]]
                    if bid.endswith(".bundle"):
                        key_to_bundle[key] = pathlib.Path(bid).name
                        break

    return key_to_bundle, internal_to_bundle


def extract_persistent_registries(bundle_path: pathlib.Path) -> dict[str, Any]:
    """Extract clothing, vehicles, pets, and default clothing from PersistentCore bundle."""
    env = UnityPy.load(str(bundle_path))
    clothing: list[dict[str, Any]] = []
    vehicles: list[dict[str, Any]] = []
    pets: list[dict[str, Any]] = []
    default_clothing_guids: list[str] = []

    for obj in env.objects:
        if obj.type.name != "MonoBehaviour":
            continue
        tree = obj.read_typetree()
        name = tree.get("m_Name", "")

        if name == "AllClothingAssetReferences" and "clothings" in tree:
            for item in tree["clothings"]:
                guid = (item.get("clothingGuidStr") or "").strip().lower()
                if not guid:
                    continue
                sel = int(item.get("selectionType", 0))
                prefab_ref = item.get("clothingPrefab", {}).get("reference", {})
                asset_guid = (prefab_ref.get("m_AssetGUID") or "").strip().lower()
                clothing.append(
                    {
                        "guid": guid,
                        "asset_guid": asset_guid,
                        "selection_type": SELECTION_TYPE_NAMES.get(sel, str(sel)),
                    }
                )

        elif name == "AllVehiclesAssetReferences" and "vehicleAssetReferences" in tree:
            root = tree.get("bakePathRoot", "")
            world = "space" if "Space" in root else "wobbly_island"
            seen_vehicle_guids = {v["guid"] for v in vehicles}
            for item in tree["vehicleAssetReferences"]:
                guid = (item.get("guidStr") or "").strip().lower()
                if not guid or guid in seen_vehicle_guids:
                    continue
                seen_vehicle_guids.add(guid)
                asset_guid = (item.get("prefab", {}).get("m_AssetGUID") or "").strip().lower()
                vehicles.append(
                    {
                        "guid": guid,
                        "asset_guid": asset_guid,
                        "world": world,
                    }
                )

        elif name == "AllPets" and "petReferences" in tree:
            root = tree.get("bakePathRoot", "")
            world = "space" if "Space" in root else "wobbly_island"
            for item in tree["petReferences"]:
                guid = (item.get("guidStr") or "").strip().lower()
                if not guid:
                    continue
                asset_guid = (item.get("prefab", {}).get("m_AssetGUID") or "").strip().lower()
                pets.append(
                    {
                        "guid": guid,
                        "name": (item.get("petName") or "").strip(),
                        "asset_guid": asset_guid,
                        "world": world,
                    }
                )

        elif name == "DefaultClothes":
            for field in (
                "clothingHatsRefs",
                "clothingTopsRefs",
                "clothingBottomsRefs",
                "clothingOutfitsRefs",
            ):
                for entry in tree.get(field, []):
                    ag = (entry.get("m_AssetGUID") or "").strip().lower()
                    if ag:
                        default_clothing_guids.append(ag)

    clothing.sort(key=lambda x: (x["selection_type"], x["guid"]))
    vehicles.sort(key=lambda x: (x["world"], x["guid"]))
    pets.sort(key=lambda x: (x["world"], x["name"], x["guid"]))
    default_clothing_guids.sort()

    return {
        "clothing": clothing,
        "vehicles": vehicles,
        "pets": pets,
        "default_clothing_asset_guids": default_clothing_guids,
    }


def extract_scene_bundle(bundle_path: pathlib.Path, world: str) -> dict[str, Any]:
    """Extract presents, museum collections, fish areas, jobs, missions, and houses from a world bundle."""
    env = UnityPy.load(str(bundle_path))

    go_names: dict[tuple[str, int], str] = {}
    go_guids: dict[tuple[str, int], str] = {}
    tr_by_id: dict[tuple[str, int], tuple[tuple[float, float, float], int]] = {}
    tr_by_go: dict[tuple[str, int], int] = {}
    mb_trees: list[tuple[str, dict[str, Any]]] = []

    for obj in env.objects:
        sf = obj.assets_file.name
        if obj.type.name == "GameObject":
            data = obj.read()
            go_names[(sf, obj.path_id)] = data.m_Name
        elif obj.type.name == "Transform":
            tr = obj.read_typetree()
            go_id = tr["m_GameObject"]["m_PathID"]
            lp = tr["m_LocalPosition"]
            father = tr["m_Father"]["m_PathID"]
            tr_by_id[(sf, obj.path_id)] = ((float(lp["x"]), float(lp["y"]), float(lp["z"])), father)
            tr_by_go[(sf, go_id)] = obj.path_id
        elif obj.type.name == "MonoBehaviour":
            tree = obj.read_typetree()
            mb_trees.append((sf, tree))
            if "guidString" in tree and "m_GameObject" in tree:
                gstr = (tree.get("guidString") or "").strip().lower()
                go_id = tree["m_GameObject"].get("m_PathID", 0)
                if gstr and go_id:
                    go_guids[(sf, go_id)] = gstr

    def compute_world_pos(sf: str, go_id: int) -> list[float] | None:
        tid = tr_by_go.get((sf, go_id))
        if not tid:
            return None
        x = y = z = 0.0
        depth = 0
        while tid and (sf, tid) in tr_by_id and depth < 32:
            (lx, ly, lz), father = tr_by_id[(sf, tid)]
            x += lx
            y += ly
            z += lz
            tid = father
            depth += 1
        return [round(x, 1), round(y, 1), round(z, 1)]

    presents: list[dict[str, Any]] = []
    museum_collections: list[dict[str, Any]] = []
    fish_areas: list[dict[str, Any]] = []
    jobs: list[dict[str, Any]] = []
    missions: list[dict[str, Any]] = []
    houses: list[dict[str, Any]] = []

    seen_presents: set[str] = set()
    seen_jobs: set[str] = set()
    seen_missions: set[str] = set()
    seen_houses: set[str] = set()
    seen_fish_areas: set[tuple[str, int]] = set()

    for sf, tree in mb_trees:
        keys = set(tree.keys())
        go_id = tree.get("m_GameObject", {}).get("m_PathID", 0)
        gname = go_names.get((sf, go_id), tree.get("m_Name", ""))
        guid = go_guids.get((sf, go_id), "")

        if "presentsGUIDs" in keys:
            for idx, pguid in enumerate(tree["presentsGUIDs"], start=1):
                g = (pguid or "").strip().lower()
                if g and g not in seen_presents:
                    seen_presents.add(g)
                    presents.append({"index": idx, "guid": g, "world": world})

        elif "requiredArtifacts" in keys:
            artifacts = sorted(
                {(a or "").strip().lower() for a in tree["requiredArtifacts"] if a}
            )
            museum_collections.append(
                {
                    "name": gname,
                    "world": world,
                    "artifact_guids": artifacts,
                }
            )

        elif "fishCatchables" in keys and "uniqueid" in keys:
            uid = int(tree.get("uniqueid", 0))
            fkey = (gname, uid)
            if fkey not in seen_fish_areas:
                seen_fish_areas.add(fkey)
                fish_areas.append(
                    {
                        "name": gname,
                        "world": world,
                        "unique_id": uid,
                        "display_in_book": bool(tree.get("bDisplayInFishingBook", 0)),
                        "fish_count": len(tree.get("fishCatchables", [])),
                    }
                )

        elif "jobMissionPrefabReferences" in keys:
            if guid and guid not in seen_jobs:
                seen_jobs.add(guid)
                entry: dict[str, Any] = {
                    "guid": guid,
                    "name": gname,
                    "world": world,
                    "mission_prefab_count": len(tree.get("jobMissionPrefabReferences", [])),
                }
                pos = compute_world_pos(sf, go_id)
                if pos is not None:
                    entry["pos"] = pos
                jobs.append(entry)

        elif "houseCost" in keys:
            if guid and guid not in seen_houses:
                seen_houses.add(guid)
                entry = {
                    "guid": guid,
                    "name": gname,
                    "world": world,
                    "cost": int(tree.get("houseCost", 0)),
                }
                pos = compute_world_pos(sf, go_id)
                if pos is not None:
                    entry["pos"] = pos
                houses.append(entry)

        elif "missionCategory" in keys and "missionInfo" in keys:
            if guid and guid not in seen_missions:
                seen_missions.add(guid)
                cat_val = int(tree.get("missionCategory", 0))
                missions.append(
                    {
                        "guid": guid,
                        "name": gname,
                        "world": world,
                        "category": MISSION_CATEGORY_NAMES.get(cat_val, str(cat_val)),
                        "is_common": "missionRequirements" in keys,
                    }
                )

    museum_collections.sort(key=lambda x: (x["world"], x["name"]))
    fish_areas.sort(key=lambda x: (x["world"], x["name"], x["unique_id"]))
    jobs.sort(key=lambda x: (x["world"], x["name"], x["guid"]))
    missions.sort(key=lambda x: (x["world"], x["name"], x["guid"]))
    houses.sort(key=lambda x: (x["world"], x["cost"], x["name"], x["guid"]))

    return {
        "presents": presents,
        "museum_collections": museum_collections,
        "fish_areas": fish_areas,
        "jobs": jobs,
        "missions": missions,
        "houses": houses,
    }


def extract_present_positions(
    bundles_dir: pathlib.Path,
    internal_to_bundle: dict[str, str],
    target_guids: set[str],
) -> dict[str, list[float]]:
    """Scan Wobbly Island & Space scene bundles in parallel for Present 3D positions."""
    scene_bundles: set[str] = set()
    for asset_path, bname in internal_to_bundle.items():
        if (
            asset_path.endswith(".unity")
            and ("WobblyIsland" in asset_path or "/Space/" in asset_path)
            and "Audio" not in asset_path
            and "Navigation" not in asset_path
        ):
            scene_bundles.add(bname)

    def scan_bundle(bname: str) -> dict[str, list[float]]:
        bpath = bundles_dir / bname
        if not bpath.is_file():
            return {}
        try:
            env = UnityPy.load(str(bpath))
        except Exception:
            return {}

        hits: list[tuple[str, int, str]] = []
        for obj in env.objects:
            if obj.type.name != "MonoBehaviour":
                continue
            try:
                tree = obj.read_typetree()
            except Exception:
                continue
            g = (tree.get("guidString") or "").strip().lower()
            if g in target_guids:
                go_id = tree.get("m_GameObject", {}).get("m_PathID", 0)
                if go_id:
                    hits.append((obj.assets_file.name, go_id, g))

        if not hits:
            return {}

        tr_by_id: dict[tuple[str, int], tuple[tuple[float, float, float], int]] = {}
        tr_by_go: dict[tuple[str, int], int] = {}
        for obj in env.objects:
            if obj.type.name == "Transform":
                tr = obj.read_typetree()
                sf = obj.assets_file.name
                go_id = tr["m_GameObject"]["m_PathID"]
                lp = tr["m_LocalPosition"]
                tr_by_id[(sf, obj.path_id)] = (
                    (float(lp["x"]), float(lp["y"]), float(lp["z"])),
                    tr["m_Father"]["m_PathID"],
                )
                tr_by_go[(sf, go_id)] = obj.path_id

        found: dict[str, list[float]] = {}
        for sf, go_id, g in hits:
            tid = tr_by_go.get((sf, go_id))
            if not tid:
                continue
            x = y = z = 0.0
            depth = 0
            while tid and (sf, tid) in tr_by_id and depth < 32:
                (lx, ly, lz), father = tr_by_id[(sf, tid)]
                x += lx
                y += ly
                z += lz
                tid = father
                depth += 1
            found[g] = [round(x, 1), round(y, 1), round(z, 1)]
        return found

    positions: dict[str, list[float]] = {}
    with concurrent.futures.ThreadPoolExecutor(max_workers=8) as pool:
        for res in pool.map(scan_bundle, sorted(scene_bundles)):
            positions.update(res)
    return positions


def extract_catalog(game_dir: pathlib.Path) -> dict[str, Any]:
    aa_dir = game_dir / "SharedAssets" / "aa"
    catalog_path = aa_dir / "catalog.json"
    bundles_dir = aa_dir / "StandaloneWindows64"

    if not catalog_path.is_file():
        raise FileNotFoundError(f"Addressables catalog not found: {catalog_path}")

    version_file = game_dir / "version.txt"
    game_build = version_file.read_text(encoding="utf-8").strip() if version_file.is_file() else "unknown"

    key_to_bundle, internal_to_bundle = decode_addressables_catalog(catalog_path)

    persistent_bundle_name = key_to_bundle.get("Game/ScriptableObject/Data/AllClothingAssetReferences.asset")
    wobbly_bundle_name = internal_to_bundle.get("Assets/Content/Game/Scenes/WobblyIsland.unity")
    space_bundle_name = internal_to_bundle.get("Assets/Content/Space/Scenes/Space.unity")

    if not persistent_bundle_name or not wobbly_bundle_name or not space_bundle_name:
        raise RuntimeError(
            f"Could not resolve core bundles from catalog.json: "
            f"persistent={persistent_bundle_name}, wobbly={wobbly_bundle_name}, space={space_bundle_name}"
        )

    registries = extract_persistent_registries(bundles_dir / persistent_bundle_name)
    wobbly = extract_scene_bundle(bundles_dir / wobbly_bundle_name, "wobbly_island")
    space = extract_scene_bundle(bundles_dir / space_bundle_name, "space")

    presents = wobbly["presents"] + space["presents"]
    present_positions = extract_present_positions(
        bundles_dir, internal_to_bundle, {p["guid"] for p in presents}
    )
    for p in presents:
        pos = present_positions.get(p["guid"])
        if pos is not None:
            p["pos"] = pos
    museum_collections = wobbly["museum_collections"] + space["museum_collections"]
    fish_areas = wobbly["fish_areas"] + space["fish_areas"]
    jobs = wobbly["jobs"] + space["jobs"]
    seen_mission_guids: set[str] = set()
    missions: list[dict[str, Any]] = []
    for mission in wobbly["missions"] + space["missions"]:
        if mission["guid"] not in seen_mission_guids:
            seen_mission_guids.add(mission["guid"])
            missions.append(mission)
    houses = wobbly["houses"] + space["houses"]

    museum_artifact_count = sum(len(c["artifact_guids"]) for c in museum_collections)

    return {
        "schema_version": 1,
        "game_build": game_build,
        "counts": {
            "presents_total": len(presents),
            "presents_wobbly_island": len(wobbly["presents"]),
            "presents_space": len(space["presents"]),
            "museum_collections": len(museum_collections),
            "museum_artifacts": museum_artifact_count,
            "fish_areas": len(fish_areas),
            "jobs": len(jobs),
            "missions": len(missions),
            "houses": len(houses),
            "vehicles": len(registries["vehicles"]),
            "clothing": len(registries["clothing"]),
            "pets": len(registries["pets"]),
        },
        "presents": presents,
        "museum_collections": museum_collections,
        "fish_areas": fish_areas,
        "jobs": jobs,
        "missions": missions,
        "houses": houses,
        "vehicles": registries["vehicles"],
        "clothing": registries["clothing"],
        "pets": registries["pets"],
        "default_clothing_asset_guids": registries["default_clothing_asset_guids"],
    }


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description="Extract Wobbly Life world catalog metadata.")
    parser.add_argument(
        "--game-dir",
        default=os.environ.get("WOBBLY_GAME_DIR", DEFAULT_GAME_DIR),
        help="Path to the Wobbly Life install directory.",
    )
    parser.add_argument(
        "--out",
        default=str(pathlib.Path(__file__).resolve().parent.parent / "data" / "world_catalog.json"),
        help="Output JSON path (default: data/world_catalog.json).",
    )
    args = parser.parse_args(argv)

    catalog = extract_catalog(pathlib.Path(args.game_dir))
    out_path = pathlib.Path(args.out)
    out_path.parent.mkdir(parents=True, exist_ok=True)
    out_path.write_text(json.dumps(catalog, indent=2) + "\n", encoding="utf-8")

    print(f"Wrote {out_path}")
    for key, value in catalog["counts"].items():
        print(f"  {key}: {value}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
