#!/usr/bin/env python3
"""Extract top-down heightmap grids and Archipelago location coordinates for the web map & PopTracker.

Reads Unity TerrainData heightmaps (Wobbly Island) and structure footprints (Space)
from the local Steam install's Addressables bundles via UnityPy, and writes
site/data/map.json containing only numeric height grids (zlib + base64 uint8) and
Archipelago location metadata — never raw textures, meshes, or game prose.

Usage:
    python tools/extract_map_geometry.py
    python tools/extract_map_geometry.py --game-dir "D:\\SteamLibrary\\steamapps\\common\\Wobbly Life"
"""

from __future__ import annotations

import argparse
import base64
import importlib.util
import json
import math
import os
import pathlib
import sys
import types
import zlib
from typing import Any

import numpy as np
import UnityPy

REPO_ROOT = pathlib.Path(__file__).resolve().parent.parent
sys.path.insert(0, str(REPO_ROOT / "tools"))
from extract_catalog import DEFAULT_GAME_DIR, decode_addressables_catalog  # noqa: E402

DEFAULT_OUT = REPO_ROOT / "site" / "data" / "map.json"
GRID_SIZE = 280  # cells along the longest axis
WOBBLY_SEA_LEVEL = 12.0  # Unity Y water surface height on Wobbly Island


def _load_location_specs():
    pkg_name = "_wobbly_map_pkg"
    pkg = types.ModuleType(pkg_name)
    pkg.__path__ = [str(REPO_ROOT / "apworld" / "wobbly_life")]
    sys.modules[pkg_name] = pkg

    if "BaseClasses" not in sys.modules:
        bc = types.ModuleType("BaseClasses")
        bc.Location = object
        sys.modules["BaseClasses"] = bc

    cat_spec = importlib.util.spec_from_file_location(
        f"{pkg_name}.catalog", REPO_ROOT / "apworld" / "wobbly_life" / "catalog.py"
    )
    assert cat_spec is not None and cat_spec.loader is not None
    cat_mod = importlib.util.module_from_spec(cat_spec)
    sys.modules[f"{pkg_name}.catalog"] = cat_mod
    cat_spec.loader.exec_module(cat_mod)

    loc_spec = importlib.util.spec_from_file_location(
        f"{pkg_name}.locations", REPO_ROOT / "apworld" / "wobbly_life" / "locations.py"
    )
    assert loc_spec is not None and loc_spec.loader is not None
    loc_mod = importlib.util.module_from_spec(loc_spec)
    sys.modules[f"{pkg_name}.locations"] = loc_mod
    loc_spec.loader.exec_module(loc_mod)
    return loc_mod.ALL_LOCATION_SPECS


def _build_transform_maps(env) -> tuple[dict[tuple[str, int], tuple[tuple[float, float, float], int]], dict[tuple[str, int], int]]:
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
    return tr_by_id, tr_by_go


def _world_pos(tr_by_id, tr_by_go, sf: str, go_id: int) -> tuple[float, float, float] | None:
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
    return (x, y, z)


def _extract_terrain_tiles(
    scene_bundle: pathlib.Path,
    bundles_dir: pathlib.Path,
    key_to_bundle: dict[str, str],
) -> list[dict[str, Any]]:
    """Extract all Unity TerrainData tiles referenced by bakedTerrainLODs controllers."""
    env = UnityPy.load(str(scene_bundle))
    tr_by_id, tr_by_go = _build_transform_maps(env)

    tiles: list[dict[str, Any]] = []
    seen_guids: set[str] = set()

    for obj in env.objects:
        if obj.type.name != "MonoBehaviour":
            continue
        tree = obj.read_typetree()
        if "bakedTerrainLODs" not in tree or "terrainPrefab" not in tree:
            continue
        guid = (tree.get("terrainPrefab", {}).get("m_AssetGUID") or "").strip().lower()
        if not guid or guid in seen_guids:
            continue
        bname = key_to_bundle.get(guid)
        if not bname:
            continue
        bpath = bundles_dir / bname
        if not bpath.is_file():
            continue

        go_id = tree.get("m_GameObject", {}).get("m_PathID", 0)
        pos = _world_pos(tr_by_id, tr_by_go, obj.assets_file.name, go_id)
        if pos is None:
            continue

        seen_guids.add(guid)
        tenv = UnityPy.load(str(bpath))
        for tobj in tenv.objects:
            if tobj.type.name != "TerrainData":
                continue
            td = tobj.read_typetree()
            hm = td.get("m_Heightmap", {})
            res = int(hm.get("m_Resolution", 0))
            heights_raw = hm.get("m_Heights", [])
            scale = hm.get("m_Scale", {})
            if res <= 1 or len(heights_raw) != res * res:
                continue
            sx = float(scale.get("x", 1.0)) * (res - 1)
            sy = float(scale.get("y", 600.0))
            sz = float(scale.get("z", 1.0)) * (res - 1)
            arr = np.asarray(heights_raw, dtype=np.float32).reshape((res, res))
            # Unity TerrainData stores normalized heights as signed-ish 15-bit [0..32766] (or 16-bit [0..65535])
            max_raw = float(arr.max()) if arr.size else 1.0
            denom = 32766.0 if max_raw <= 32767.0 else 65535.0
            world_h = pos[1] + (arr / denom) * sy
            tiles.append(
                {
                    "origin_x": pos[0],
                    "origin_z": pos[2],
                    "size_x": sx,
                    "size_z": sz,
                    "res": res,
                    "heights": world_h,  # shape (res, res) indexed [z_idx, x_idx]
                }
            )
            break

    return tiles


def _extract_space_structures(scene_bundle: pathlib.Path) -> list[tuple[float, float, float, float]]:
    """Extract (x, z, radius, y) footprints of major Space objects so Space Sector has real landmarks."""
    env = UnityPy.load(str(scene_bundle))
    tr_by_id, tr_by_go = _build_transform_maps(env)
    mesh_radii: dict[tuple[str, int], float] = {}
    for obj in env.objects:
        if obj.type.name == "Mesh":
            try:
                m = obj.read()
                ext = m.m_LocalAABB.m_Extent
                r = math.hypot(float(ext.x), float(ext.z))
                if r >= 8.0:
                    mesh_radii[(obj.assets_file.name, obj.path_id)] = min(r, 220.0)
            except Exception:
                continue

    footprints: list[tuple[float, float, float, float]] = []
    for obj in env.objects:
        if obj.type.name != "MeshFilter":
            continue
        t = obj.read_typetree()
        mref = t.get("m_Mesh", {})
        if mref.get("m_FileID", 0) != 0:
            continue
        r = mesh_radii.get((obj.assets_file.name, mref.get("m_PathID", 0)))
        if not r:
            continue
        go_id = t.get("m_GameObject", {}).get("m_PathID", 0)
        pos = _world_pos(tr_by_id, tr_by_go, obj.assets_file.name, go_id)
        if pos is None:
            continue
        if abs(pos[0]) > 2200 or abs(pos[2]) > 2200:
            continue
        footprints.append((pos[0], pos[2], r, pos[1]))
    return footprints


def _rasterize_wobbly_island(
    tiles: list[dict[str, Any]],
    locs: list[dict[str, Any]],
) -> dict[str, Any]:
    """Stitch all Wobbly Island TerrainData tiles onto a single top-down uint8 elevation grid."""
    xs = [loc["x"] for loc in locs]
    zs = [loc["z"] for loc in locs]
    for t in tiles:
        # Only include tile bounds where land rises above sea level
        land = t["heights"] > (WOBBLY_SEA_LEVEL - 1.0)
        if np.any(land):
            zi, xi = np.nonzero(land)
            res = t["res"]
            xs.append(t["origin_x"] + (float(xi.min()) / (res - 1)) * t["size_x"])
            xs.append(t["origin_x"] + (float(xi.max()) / (res - 1)) * t["size_x"])
            zs.append(t["origin_z"] + (float(zi.min()) / (res - 1)) * t["size_z"])
            zs.append(t["origin_z"] + (float(zi.max()) / (res - 1)) * t["size_z"])

    min_x, max_x = min(xs), max(xs)
    min_z, max_z = min(zs), max(zs)
    pad_x = (max_x - min_x) * 0.05
    pad_z = (max_z - min_z) * 0.05
    min_x -= pad_x
    max_x += pad_x
    min_z -= pad_z
    max_z += pad_z

    span_x = max_x - min_x
    span_z = max_z - min_z
    cell = max(span_x, span_z) / GRID_SIZE
    w = int(math.ceil(span_x / cell))
    h = int(math.ceil(span_z / cell))

    grid = np.full((h, w), -1e6, dtype=np.float32)

    # Sample every terrain tile into the global grid
    gx = min_x + (np.arange(w, dtype=np.float32) + 0.5) * cell
    gz = min_z + (np.arange(h, dtype=np.float32) + 0.5) * cell

    for t in tiles:
        ox, oz = t["origin_x"], t["origin_z"]
        sx, sz = t["size_x"], t["size_z"]
        res = t["res"]
        ix_mask = (gx >= ox) & (gx <= ox + sx)
        iz_mask = (gz >= oz) & (gz <= oz + sz)
        if not np.any(ix_mask) or not np.any(iz_mask):
            continue
        ixs = np.nonzero(ix_mask)[0]
        izs = np.nonzero(iz_mask)[0]
        u = np.clip(((gx[ixs] - ox) / sx) * (res - 1), 0, res - 1).astype(np.int32)
        v = np.clip(((gz[izs] - oz) / sz) * (res - 1), 0, res - 1).astype(np.int32)
        sampled = t["heights"][np.ix_(v, u)]
        sub = grid[np.ix_(izs, ixs)]
        grid[np.ix_(izs, ixs)] = np.maximum(sub, sampled)

    # Determine actual sea level from terrain height distribution if needed
    valid = grid > -1e5
    land_mask = valid & (grid > WOBBLY_SEA_LEVEL)
    land_ys = grid[land_mask]
    y0 = WOBBLY_SEA_LEVEL
    y1 = float(np.percentile(land_ys, 99.5)) if land_ys.size else 200.0

    q = np.zeros((h, w), dtype=np.uint8)
    if land_ys.size:
        norm = np.clip((grid[land_mask] - y0) / max(y1 - y0, 1.0), 0.0, 1.0)
        q[land_mask] = np.clip(1 + norm * 254.0, 1, 255).astype(np.uint8)

    return {
        "key": "wobbly_island",
        "name": "Wobbly Island",
        "theme": "island",
        "origin": [round(float(min_x), 2), round(float(min_z), 2), round(float(cell), 3)],
        "w": w,
        "h": h,
        "heights": [round(float(y0), 1), round(float(y1), 1)],
        "grid": base64.b64encode(zlib.compress(q.tobytes(), 9)).decode("ascii"),
        "locations": locs,
    }


def _rasterize_space(
    tiles: list[dict[str, Any]],
    footprints: list[tuple[float, float, float, float]],
    locs: list[dict[str, Any]],
) -> dict[str, Any]:
    """Rasterize Space Sector terrain tiles and major station/asteroid footprints."""
    xs = [loc["x"] for loc in locs]
    zs = [loc["z"] for loc in locs]
    min_x, max_x = min(xs), max(xs)
    min_z, max_z = min(zs), max(zs)
    pad_x = max(120.0, (max_x - min_x) * 0.08)
    pad_z = max(120.0, (max_z - min_z) * 0.08)
    min_x -= pad_x
    max_x += pad_x
    min_z -= pad_z
    max_z += pad_z

    span_x = max_x - min_x
    span_z = max_z - min_z
    cell = max(span_x, span_z) / GRID_SIZE
    w = int(math.ceil(span_x / cell))
    h = int(math.ceil(span_z / cell))

    q = np.zeros((h, w), dtype=np.uint8)
    gx = min_x + (np.arange(w, dtype=np.float32) + 0.5) * cell
    gz = min_z + (np.arange(h, dtype=np.float32) + 0.5) * cell

    # 1. Paint Space TerrainData tiles if any fall within bounds
    for t in tiles:
        ox, oz = t["origin_x"], t["origin_z"]
        sx, sz = t["size_x"], t["size_z"]
        res = t["res"]
        ix_mask = (gx >= ox) & (gx <= ox + sx)
        iz_mask = (gz >= oz) & (gz <= oz + sz)
        if not np.any(ix_mask) or not np.any(iz_mask):
            continue
        ixs = np.nonzero(ix_mask)[0]
        izs = np.nonzero(iz_mask)[0]
        u = np.clip(((gx[ixs] - ox) / sx) * (res - 1), 0, res - 1).astype(np.int32)
        v = np.clip(((gz[izs] - oz) / sz) * (res - 1), 0, res - 1).astype(np.int32)
        sampled = t["heights"][np.ix_(v, u)]
        lo = float(np.percentile(sampled, 5))
        hi = float(np.percentile(sampled, 98))
        norm = np.clip((sampled - lo) / max(hi - lo, 1.0), 0.0, 1.0)
        vals = np.clip(40 + norm * 160, 40, 200).astype(np.uint8)
        q[np.ix_(izs, ixs)] = np.maximum(q[np.ix_(izs, ixs)], vals)

    # 2. Paint Space station / asteroid / structure footprints
    yy, xx = np.ogrid[:h, :w]
    for fx, fz, radius, _fy in footprints:
        cx = (fx - min_x) / cell
        cz = (fz - min_z) / cell
        rc = max(1.0, radius / cell)
        if cx + rc < 0 or cx - rc >= w or cz + rc < 0 or cz - rc >= h:
            continue
        x0 = max(0, int(cx - rc - 1))
        x1 = min(w, int(cx + rc + 2))
        z0 = max(0, int(cz - rc - 1))
        z1 = min(h, int(cz + rc + 2))
        dx = np.arange(x0, x1, dtype=np.float32) - cx
        dz = np.arange(z0, z1, dtype=np.float32) - cz
        dist = np.hypot(dx[None, :], dz[:, None])
        mask = dist <= rc
        if np.any(mask):
            falloff = np.clip(1.0 - dist[mask] / max(rc, 1.0), 0.0, 1.0)
            intensity = np.clip(70 + falloff * 185, 70, 255).astype(np.uint8)
            sub = q[z0:z1, x0:x1]
            sub[mask] = np.maximum(sub[mask], intensity)

    return {
        "key": "space",
        "name": "Space Sector",
        "theme": "space",
        "origin": [round(float(min_x), 2), round(float(min_z), 2), round(float(cell), 3)],
        "w": w,
        "h": h,
        "heights": [0, 255],
        "grid": base64.b64encode(zlib.compress(q.tobytes(), 9)).decode("ascii"),
        "locations": locs,
    }


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument(
        "--game-dir",
        type=pathlib.Path,
        default=pathlib.Path(os.environ.get("WOBBLY_GAME_DIR", DEFAULT_GAME_DIR)),
    )
    parser.add_argument("--out", type=pathlib.Path, default=DEFAULT_OUT)
    args = parser.parse_args(argv)

    aa_dir = args.game_dir / "SharedAssets" / "aa"
    catalog_path = aa_dir / "catalog.json"
    bundles_dir = aa_dir / "StandaloneWindows64"
    if not catalog_path.is_file():
        raise FileNotFoundError(f"Addressables catalog not found: {catalog_path}")

    key_to_bundle, internal_to_bundle = decode_addressables_catalog(catalog_path)
    wi_bundle = bundles_dir / internal_to_bundle["Assets/Content/Game/Scenes/WobblyIsland.unity"]
    sp_bundle = bundles_dir / internal_to_bundle["Assets/Content/Space/Scenes/Space.unity"]

    specs = _load_location_specs()
    by_world: dict[str, list[dict[str, Any]]] = {"wobbly_island": [], "space": []}
    unplaced: list[dict[str, Any]] = []

    for spec in specs:
        base = {
            "id": spec.code,
            "name": spec.name,
            "kind": spec.kind,
            "region": spec.region,
            "world": spec.world,
        }
        if spec.pos is not None:
            by_world[spec.world].append(
                {
                    **base,
                    "x": round(spec.pos[0], 1),
                    "y": round(spec.pos[1], 1),
                    "z": round(spec.pos[2], 1),
                }
            )
        else:
            unplaced.append(base)

    for wlist in by_world.values():
        wlist.sort(key=lambda item: (item["kind"], item["name"]))
    unplaced.sort(key=lambda item: (item["world"], item["kind"], item["name"]))

    print("Extracting Wobbly Island TerrainData tiles...")
    wi_tiles = _extract_terrain_tiles(wi_bundle, bundles_dir, key_to_bundle)
    print(f"  loaded {len(wi_tiles)} terrain tiles")
    wi_world = _rasterize_wobbly_island(wi_tiles, by_world["wobbly_island"])

    print("Extracting Space Sector terrain & station footprints...")
    sp_tiles = _extract_terrain_tiles(sp_bundle, bundles_dir, key_to_bundle)
    sp_footprints = _extract_space_structures(sp_bundle)
    print(f"  loaded {len(sp_tiles)} terrain tiles, {len(sp_footprints)} structure footprints")
    sp_world = _rasterize_space(sp_tiles, sp_footprints, by_world["space"])

    payload = {
        "schema_version": 1,
        "worlds": [wi_world, sp_world],
        "unplaced": unplaced,
    }
    args.out.parent.mkdir(parents=True, exist_ok=True)
    args.out.write_text(json.dumps(payload, separators=(",", ":")), encoding="utf-8")
    size_kb = args.out.stat().st_size / 1024.0
    print(
        f"Wrote {args.out} ({size_kb:.1f} KiB) — "
        f"Wobbly Island: {wi_world['w']}x{wi_world['h']} ({len(wi_world['locations'])} pins), "
        f"Space: {sp_world['w']}x{sp_world['h']} ({len(sp_world['locations'])} pins), "
        f"Unplaced: {len(unplaced)}"
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
