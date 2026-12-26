#!/usr/bin/env python3
"""Package the PopTracker Map & Items auto-tracking pack with generated icons, maps, and AP mappings."""

from __future__ import annotations

import argparse
import importlib.util
import io
import json
import sys
import types
from pathlib import Path
from zipfile import ZIP_DEFLATED, ZipFile

from PIL import Image, ImageDraw

REPO_ROOT = Path(__file__).resolve().parent.parent
TRACKER_DIR = REPO_ROOT / "tracker"
DEFAULT_OUTPUT = REPO_ROOT / "dist" / "wobbly_life_tracker.zip"

MAP_SIZE = 768
MAP_PADDING = 48

# Original geometric badge icons (code -> (bg_rgb, label))
ICON_SPECS: dict[str, tuple[tuple[int, int, int], str]] = {
    "space_license": ((66, 99, 235), "SP"),
    "jetpack": ((230, 81, 0), "JP"),
    "propeller_hat": ((0, 151, 167), "PR"),
    "parachute": ((56, 142, 60), "PA"),
    "moon_boots": ((123, 31, 162), "MB"),
    "cloud_pack": ((92, 107, 192), "CP"),
    "headlamp": ((249, 168, 37), "HL"),
    "wizard_cape": ((106, 27, 154), "WZ"),
    "trial_hat": ((141, 110, 99), "AT"),
    "weather_hat": ((2, 136, 209), "WD"),
    "robot_flight": ((69, 90, 100), "RF"),
    "alien_gravity": ((0, 137, 123), "AG"),
    "mining_drill": ((191, 54, 12), "MD"),
    "helicopter": ((46, 125, 50), "HE"),
    "plane": ((21, 101, 192), "PL"),
    "speedboat": ((0, 131, 143), "SB"),
    "ufo": ((142, 36, 170), "UF"),
    "spaceship": ((40, 53, 147), "SS"),
    "rover": ((109, 76, 65), "RV"),
}

REGION_RULES: dict[str, list[str]] = {
    "Wobbly Island": [],
    "Wobbly Island - Aerial & Heights": ["$has_aerial"],
    "Wobbly Island - Underground & Secrets": ["$has_underground"],
    "Wobbly Island - Real Estate": ["$has_real_estate"],
    "Space - Station & Jobs": ["$has_space"],
    "Space - Deep Space & Void": ["$has_deep_space"],
}


def render_badge_png(bg: tuple[int, int, int], label: str) -> bytes:
    img = Image.new("RGBA", (32, 32), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)
    draw.rounded_rectangle((2, 2, 29, 29), radius=6, fill=bg + (255,), outline=(255, 255, 255, 220), width=2)
    draw.text((8, 10), label, fill=(255, 255, 255, 255))
    buf = io.BytesIO()
    img.save(buf, format="PNG")
    return buf.getvalue()


def render_world_map_png(title: str, bg: tuple[int, int, int], grid_col: tuple[int, int, int]) -> bytes:
    """Render an original clean stylized coordinate map background for PopTracker."""
    img = Image.new("RGBA", (MAP_SIZE, MAP_SIZE), bg + (255,))
    draw = ImageDraw.Draw(img)

    step = (MAP_SIZE - 2 * MAP_PADDING) // 8
    for i in range(9):
        coord = MAP_PADDING + i * step
        draw.line((coord, MAP_PADDING, coord, MAP_SIZE - MAP_PADDING), fill=grid_col + (180,), width=1)
        draw.line((MAP_PADDING, coord, MAP_SIZE - MAP_PADDING, coord), fill=grid_col + (180,), width=1)

    draw.rectangle(
        (MAP_PADDING, MAP_PADDING, MAP_SIZE - MAP_PADDING, MAP_SIZE - MAP_PADDING),
        outline=(180, 200, 230, 220),
        width=2,
    )
    draw.text((MAP_PADDING, 16), f"{title} — Coordinate Overview (N ↑)", fill=(230, 238, 250, 255))
    draw.text((MAP_SIZE - 34, 16), "N", fill=(160, 210, 255, 255))

    buf = io.BytesIO()
    img.save(buf, format="PNG")
    return buf.getvalue()


def _load_location_specs():
    pkg_name = "_wobbly_tracker_pkg"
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


def _project_to_map(pos: tuple[float, float, float], bounds: tuple[float, float, float, float]) -> tuple[int, int]:
    min_x, max_x, min_z, max_z = bounds
    span_x = max(1.0, max_x - min_x)
    span_z = max(1.0, max_z - min_z)
    nx = (pos[0] - min_x) / span_x
    nz = (pos[2] - min_z) / span_z
    usable = MAP_SIZE - 2 * MAP_PADDING
    px = int(MAP_PADDING + nx * usable)
    py = int(MAP_PADDING + (1.0 - nz) * usable)
    return max(MAP_PADDING, min(MAP_SIZE - MAP_PADDING, px)), max(MAP_PADDING, min(MAP_SIZE - MAP_PADDING, py))


def generate_location_data() -> tuple[str, str]:
    """Generate locations/locations.json (with map_locations) and location_mapping.lua."""
    specs = _load_location_specs()

    # Compute per-world (x, z) bounding boxes for map pin projection
    bounds_by_world: dict[str, tuple[float, float, float, float]] = {}
    for world in ("wobbly_island", "space"):
        pts = [s.pos for s in specs if s.world == world and s.pos is not None]
        if pts:
            xs = [p[0] for p in pts]
            zs = [p[2] for p in pts]
            bounds_by_world[world] = (min(xs), max(xs), min(zs), max(zs))
        else:
            bounds_by_world[world] = (-1500.0, 1500.0, -1500.0, 1500.0)

    by_region: dict[str, list] = {}
    lua_lines = ["LOCATION_MAPPING = {"]
    for spec in specs:
        by_region.setdefault(spec.region, []).append(spec)
        safe_region = spec.region.replace('"', '\\"')
        safe_name = spec.name.replace('"', '\\"')
        lua_lines.append(f'    [{spec.code}] = "@{safe_region}/{safe_name}/{safe_name}",')
    lua_lines.append("}")

    location_tree = []
    for region_name, region_specs in sorted(by_region.items()):
        children = []
        for spec in region_specs:
            child: dict = {
                "name": spec.name,
                "sections": [{"name": spec.name}],
            }
            if spec.pos is not None:
                px, py = _project_to_map(spec.pos, bounds_by_world[spec.world])
                child["map_locations"] = [{"map": spec.world, "x": px, "y": py}]
            children.append(child)

        entry: dict = {
            "name": region_name,
            "children": children,
        }
        rules = REGION_RULES.get(region_name, [])
        if rules:
            entry["access_rules"] = rules
        location_tree.append(entry)

    return json.dumps(location_tree, indent=2) + "\n", "\n".join(lua_lines) + "\n"


def build_tracker(output: Path) -> Path:
    locations_json, location_mapping_lua = generate_location_data()

    output.parent.mkdir(parents=True, exist_ok=True)
    with ZipFile(output, "w", ZIP_DEFLATED) as archive:
        for path in sorted(p for p in TRACKER_DIR.rglob("*") if p.is_file()):
            rel = path.relative_to(TRACKER_DIR).as_posix()
            archive.write(path, rel)
        archive.writestr("locations/locations.json", locations_json)
        archive.writestr("scripts/autotracking/location_mapping.lua", location_mapping_lua)
        archive.writestr(
            "images/maps/wobbly_island.png",
            render_world_map_png("Wobbly Island", (22, 34, 48), (44, 68, 92)),
        )
        archive.writestr(
            "images/maps/space.png",
            render_world_map_png("Space Sector", (14, 16, 32), (48, 52, 96)),
        )
        for icon_name, (bg, label) in sorted(ICON_SPECS.items()):
            archive.writestr(f"images/items/{icon_name}.png", render_badge_png(bg, label))
    return output


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, default=DEFAULT_OUTPUT)
    args = parser.parse_args()
    built = build_tracker(args.output)
    print(f"Built {built}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
