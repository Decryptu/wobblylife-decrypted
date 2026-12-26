#!/usr/bin/env python3
"""Package the PopTracker auto-tracking pack with original generated badge icons."""

from __future__ import annotations

import argparse
import io
from pathlib import Path
from zipfile import ZIP_DEFLATED, ZipFile

from PIL import Image, ImageDraw

REPO_ROOT = Path(__file__).resolve().parent.parent
TRACKER_DIR = REPO_ROOT / "tracker"
DEFAULT_OUTPUT = REPO_ROOT / "dist" / "wobbly_life_tracker.zip"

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


def render_badge_png(bg: tuple[int, int, int], label: str) -> bytes:
    img = Image.new("RGBA", (32, 32), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)
    draw.rounded_rectangle((2, 2, 29, 29), radius=6, fill=bg + (255,), outline=(255, 255, 255, 220), width=2)
    draw.text((8, 10), label, fill=(255, 255, 255, 255))
    buf = io.BytesIO()
    img.save(buf, format="PNG")
    return buf.getvalue()


def build_tracker(output: Path) -> Path:
    output.parent.mkdir(parents=True, exist_ok=True)
    with ZipFile(output, "w", ZIP_DEFLATED) as archive:
        for path in sorted(p for p in TRACKER_DIR.rglob("*") if p.is_file()):
            rel = path.relative_to(TRACKER_DIR).as_posix()
            archive.write(path, rel)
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
