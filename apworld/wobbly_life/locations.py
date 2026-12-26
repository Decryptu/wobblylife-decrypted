"""Location definitions built deterministically from data/world_catalog.json."""

from __future__ import annotations

import re
from dataclasses import dataclass
from typing import TYPE_CHECKING

from BaseClasses import Location

from .catalog import BASE_ID, load_catalog

if TYPE_CHECKING:
    from .options import WobblyLifeOptions


class WobblyLifeLocation(Location):
    game: str = "Wobbly Life"


@dataclass(frozen=True)
class LocationSpec:
    code: int
    name: str
    region: str
    kind: str
    world: str
    guid: str
    meta: str = ""
    pos: tuple[float, float, float] | None = None


# Internal / bookkeeping WorldMissions excluded from the playable quest pool.
EXCLUDED_MISSION_NAMES: frozenset[str] = frozenset(
    {
        "WorldMission_WobblyIsland_AncientTrials_Completed",
        "WorldMission_WobblyIsland_CollectAllPresents",
        "WorldMission_WobblyIsland_FirstClothes",
        "WorldMission_WobblyIsland_FirstHouse",
        "WorldMission_WobblyIsland_FirstJob",
        "WorldMission_WobblyIsland_Fishing",
        "WorldMission_WobblyIsland_Intro",
        "WorldMission_WobblyIsland_Museum",
        "WorldMission_WobblyIsland_MuseumComplete",
        "WorldMission_WobblyIsland_MuseumIntro",
        "WorldMission_WobblyIsland_Tutorial_01",
        "WorldMission_WobblyIsland_Wizard",
        "WorldMission_Space_CollectAllPresents",
        "WorldMission_Space_Museum",
        "WorldMission_Space_MuseumComplete",
        "WorldMission_Space_MuseumIntro",
        "WorldMission_Space_Wizard",
    }
)

# Missions requiring aerial/heights or underground traversal in logic.
AERIAL_MISSIONS: frozenset[str] = frozenset(
    {
        "WorldMission_WobblyIsland_BuildUFO",
        "WorldMission_WobblyIsland_Observatory",
        "WorldMission_WobblyIsland_RocketOutfit",
        "WorldMission_WobblyIsland_UFOEgg",
        "WorldMission_WobblyIsland_WeatherStation",
    }
)

UNDERGROUND_MISSIONS: frozenset[str] = frozenset(
    {
        "WorldMission_WobblyIsland_AncientTrials",
        "WorldMission_WobblyIsland_HauntedCave",
        "WorldMission_WobblyIsland_JellyManBasement",
        "WorldMission_WobblyIsland_LittleLouieCave",
        "WorldMission_WobblyIsland_Sewer",
    }
)

SPACE_DEEP_MISSIONS: frozenset[str] = frozenset(
    {
        "WorldMission_Space_BigAsteroidWorm",
        "WorldMission_Space_CubeSecret",
        "WorldMission_Space_LostSpaceStation",
        "WorldMission_Space_MiningBoss",
        "WorldMission_Space_RobotFactory",
        "WorldMission_Space_SpaceBugNest",
    }
)

WOBBLY_PRESENT_MILESTONES: tuple[tuple[int, str], ...] = (
    (12, "Wobbly Island Presents Milestone (10% / 12)"),
    (30, "Wobbly Island Presents Milestone (25% / 30)"),
    (60, "Wobbly Island Presents Milestone (50% / 60)"),
    (90, "Wobbly Island Presents Milestone (75% / 90)"),
    (108, "Wobbly Island Presents Milestone (90% / 108)"),
    (120, "Wobbly Island Presents Milestone (100% / 120)"),
)

SPACE_PRESENT_MILESTONES: tuple[tuple[int, str], ...] = (
    (10, "Space Presents Milestone (20% / 10)"),
    (25, "Space Presents Milestone (50% / 25)"),
    (38, "Space Presents Milestone (75% / 38)"),
    (51, "Space Presents Milestone (100% / 51)"),
)

COUNTER_SECRET_MILESTONES: tuple[tuple[str, int, str, str], ...] = (
    ("SnowmanDestroyed", 10, "Secret: Destroy 10 Snowmen", "Wobbly Island"),
    ("ToxicWasteBarrelsFed", 25, "Secret: Feed 25 Toxic Waste Barrels", "Wobbly Island"),
    ("ToxicWasteBarrelsFed", 50, "Secret: Feed 50 Toxic Waste Barrels", "Wobbly Island - Underground & Secrets"),
    ("CandyCanes", 10, "Secret: Collect 10 Candy Canes", "Wobbly Island"),
)

SHOP_MILESTONES: tuple[tuple[str, str, str], ...] = (
    ("shop:clothes", "Shop Milestone: Buy Clothing at a Clothes Shop", "Wobbly Island"),
    ("shop:vehicle", "Shop Milestone: Buy a Vehicle at a Vehicle Shop", "Wobbly Island"),
    ("shop:pet", "Shop Milestone: Adopt a Pet at the Pet Shop", "Wobbly Island"),
    ("shop:astronaut_license", "Shop Milestone: Buy Astronaut Training License", "Wobbly Island"),
)


def _humanize_name(raw: str) -> str:
    text = raw
    for prefix in (
        "WorldMission_WobblyIsland_",
        "WorldMission_Space_",
        "Space_",
    ):
        if text.startswith(prefix):
            text = text[len(prefix) :]
    for suffix in (
        "_FishAreaScriptableObject",
        "JobDispensor",
        "_JobDispensor",
        "_Collection",
    ):
        if text.endswith(suffix):
            text = text[: -len(suffix)]
    text = text.replace("_", " ")
    text = re.sub(r"(?<=[a-z0-9])(?=[A-Z])", " ", text)
    text = re.sub(r"\s+", " ", text).strip()
    return text or raw


def _job_family_key(job_name: str) -> str:
    """Group multiple dispensors of the same job type (e.g., FarmHarvesting_Farm01/02)."""
    base = re.sub(r"(_?JobDispensor.*$)", "", job_name)
    if base.startswith("RaceJobDispensor") or "Race" in job_name:
        parts = job_name.replace("JobDispensor", "").strip("_").split("_")
        return "_".join(parts[:3])
    if "Dispensor" in job_name:
        head = job_name.split("JobDispensor")[0].rstrip("_")
        return head or job_name
    return base or job_name


def _build_all_locations() -> list[LocationSpec]:
    cat = load_catalog()
    specs: list[LocationSpec] = []

    # 1. Presents (Wobbly Island: +1000..+1199, Space: +1200..+1299)
    wi_presents = [p for p in cat["presents"] if p["world"] == "wobbly_island"]
    sp_presents = [p for p in cat["presents"] if p["world"] == "space"]

    for i, p in enumerate(wi_presents):
        idx = int(p["index"])
        raw_pos = p.get("pos")
        pos_tuple = (float(raw_pos[0]), float(raw_pos[1]), float(raw_pos[2])) if raw_pos and len(raw_pos) == 3 else None
        # Classify by real 3D altitude when available, falling back to index brackets for interior presents.
        if pos_tuple is not None:
            if pos_tuple[1] >= 120.0:
                region = "Wobbly Island - Aerial & Heights"
            elif pos_tuple[1] <= -15.0:
                region = "Wobbly Island - Underground & Secrets"
            else:
                region = "Wobbly Island"
        elif idx > 95:
            region = "Wobbly Island - Aerial & Heights"
        elif idx > 80:
            region = "Wobbly Island - Underground & Secrets"
        else:
            region = "Wobbly Island"
        specs.append(
            LocationSpec(
                code=BASE_ID + 1000 + i,
                name=f"Wobbly Island Present #{idx:03d}",
                region=region,
                kind="present",
                world="wobbly_island",
                guid=p["guid"],
                pos=pos_tuple,
            )
        )

    for i, (threshold, label) in enumerate(WOBBLY_PRESENT_MILESTONES):
        region = "Wobbly Island - Aerial & Heights" if threshold >= 90 else "Wobbly Island"
        specs.append(
            LocationSpec(
                code=BASE_ID + 1150 + i,
                name=label,
                region=region,
                kind="present_milestone",
                world="wobbly_island",
                guid=f"milestone:wobbly_island:{threshold}",
                meta=str(threshold),
            )
        )

    for i, p in enumerate(sp_presents):
        idx = int(p["index"])
        raw_pos = p.get("pos")
        pos_tuple = (float(raw_pos[0]), float(raw_pos[1]), float(raw_pos[2])) if raw_pos and len(raw_pos) == 3 else None
        region = "Space - Deep Space & Void" if idx > 35 else "Space - Station & Jobs"
        specs.append(
            LocationSpec(
                code=BASE_ID + 1200 + i,
                name=f"Space Present #{idx:03d}",
                region=region,
                kind="present",
                world="space",
                guid=p["guid"],
                pos=pos_tuple,
            )
        )

    for i, (threshold, label) in enumerate(SPACE_PRESENT_MILESTONES):
        region = "Space - Deep Space & Void" if threshold >= 38 else "Space - Station & Jobs"
        specs.append(
            LocationSpec(
                code=BASE_ID + 1270 + i,
                name=label,
                region=region,
                kind="present_milestone",
                world="space",
                guid=f"milestone:space:{threshold}",
                meta=str(threshold),
            )
        )

    # 2. Museum Collections (+1300..+1349) and Artifacts (+1350..+1499)
    artifact_offset = 0
    for c_idx, col in enumerate(cat["museum_collections"]):
        world = col["world"]
        pretty = _humanize_name(col["name"])
        prefix = "Space Museum" if world == "space" else "Museum"
        if world == "space":
            region = "Space - Deep Space & Void" if "Mystery" in col["name"] else "Space - Station & Jobs"
        elif any(k in col["name"] for k in ("Sewer", "Cave", "Ice")):
            region = "Wobbly Island - Underground & Secrets"
        else:
            region = "Wobbly Island"

        specs.append(
            LocationSpec(
                code=BASE_ID + 1300 + c_idx,
                name=f"{prefix} Collection: {pretty}",
                region=region,
                kind="museum_collection",
                world=world,
                guid=f"collection:{world}:{col['name']}",
                meta=col["name"],
            )
        )

        for a_idx, aguid in enumerate(col["artifact_guids"], start=1):
            specs.append(
                LocationSpec(
                    code=BASE_ID + 1350 + artifact_offset,
                    name=f"{prefix} Artifact: {pretty} #{a_idx}",
                    region=region,
                    kind="museum_artifact",
                    world=world,
                    guid=aguid,
                    meta=col["name"],
                )
            )
            artifact_offset += 1

    # 3. Jobs (+1500..+1699)
    seen_families: set[tuple[str, str]] = set()
    used_job_names: set[str] = set()
    for j_idx, job in enumerate(cat["jobs"]):
        world = job["world"]
        family = _job_family_key(job["name"])
        is_primary = (world, family) not in seen_families
        seen_families.add((world, family))

        pretty = _humanize_name(job["name"])
        prefix = "Space Job" if world == "space" else "Job"
        loc_name = f"{prefix}: {pretty}"
        if loc_name in used_job_names:
            loc_name = f"{loc_name} ({job['guid'][:6]})"
        used_job_names.add(loc_name)

        if world == "space":
            region = (
                "Space - Deep Space & Void"
                if any(k in job["name"] for k in ("Asteroid", "Mining", "Rescue", "Racing"))
                else "Space - Station & Jobs"
            )
        else:
            region = (
                "Wobbly Island - Aerial & Heights"
                if any(k in job["name"] for k in ("AirRescue", "RaceJobDispensor_Air"))
                else "Wobbly Island"
            )

        raw_pos = job.get("pos")
        pos_tuple = (float(raw_pos[0]), float(raw_pos[1]), float(raw_pos[2])) if raw_pos and len(raw_pos) == 3 else None

        specs.append(
            LocationSpec(
                code=BASE_ID + 1500 + j_idx,
                name=loc_name,
                region=region,
                kind="job_primary" if is_primary else "job_extra",
                world=world,
                guid=job["guid"],
                meta=job["name"],
                pos=pos_tuple,
            )
        )

    # 4. Playable Missions & Secrets (+1700..+1899)
    m_offset = 0
    used_mission_names: set[str] = set()
    for mission in cat["missions"]:
        if mission["name"] in EXCLUDED_MISSION_NAMES:
            continue
        world = mission["world"]
        pretty = _humanize_name(mission["name"])
        prefix = "Space Quest" if world == "space" else "Quest"
        loc_name = f"{prefix}: {pretty}"
        if loc_name in used_mission_names:
            loc_name = f"{loc_name} ({mission['guid'][:6]})"
        used_mission_names.add(loc_name)

        if world == "space":
            region = (
                "Space - Deep Space & Void"
                if mission["name"] in SPACE_DEEP_MISSIONS
                else "Space - Station & Jobs"
            )
        elif mission["name"] in AERIAL_MISSIONS:
            region = "Wobbly Island - Aerial & Heights"
        elif mission["name"] in UNDERGROUND_MISSIONS:
            region = "Wobbly Island - Underground & Secrets"
        else:
            region = "Wobbly Island"

        specs.append(
            LocationSpec(
                code=BASE_ID + 1700 + m_offset,
                name=loc_name,
                region=region,
                kind="mission",
                world=world,
                guid=mission["guid"],
                meta=mission["name"],
            )
        )
        m_offset += 1

    # 5. Houses (+1900..+1999)
    used_house_names: set[str] = set()
    for h_idx, house in enumerate(cat["houses"]):
        world = house["world"]
        cost = int(house["cost"])
        pretty = _humanize_name(house["name"])
        prefix = "Space House" if world == "space" else "House"
        loc_name = f"{prefix}: {pretty} (${cost})"
        if loc_name in used_house_names:
            loc_name = f"{prefix}: {pretty} #{h_idx + 1} (${cost})"
        used_house_names.add(loc_name)

        if world == "space":
            region = "Space - Deep Space & Void" if cost > 2000 else "Space - Station & Jobs"
        else:
            region = "Wobbly Island - Real Estate" if cost > 2000 else "Wobbly Island"

        raw_pos = house.get("pos")
        pos_tuple = (float(raw_pos[0]), float(raw_pos[1]), float(raw_pos[2])) if raw_pos and len(raw_pos) == 3 else None

        specs.append(
            LocationSpec(
                code=BASE_ID + 1900 + h_idx,
                name=loc_name,
                region=region,
                kind="house_affordable" if cost <= 2000 else "house_luxury",
                world=world,
                guid=house["guid"],
                meta=str(cost),
                pos=pos_tuple,
            )
        )

    # 6. Fishing Areas (+2000..+2099)
    used_fish_names: set[str] = set()
    for f_idx, farea in enumerate(cat["fish_areas"]):
        world = farea["world"]
        pretty = _humanize_name(farea["name"])
        prefix = "Space Fishing" if world == "space" else "Fishing Area"
        loc_name = f"{prefix}: {pretty}"
        if loc_name in used_fish_names:
            loc_name = f"{loc_name} ({farea['unique_id']})"
        used_fish_names.add(loc_name)

        region = "Space - Station & Jobs" if world == "space" else "Wobbly Island"
        specs.append(
            LocationSpec(
                code=BASE_ID + 2000 + f_idx,
                name=loc_name,
                region=region,
                kind="fishing_area",
                world=world,
                guid=f"fish_area:{farea['unique_id']}",
                meta=farea["name"],
            )
        )

    # 7. Sandbox Counter Secret Milestones (+2100..+2149)
    for s_idx, (stat_name, threshold, label, region) in enumerate(COUNTER_SECRET_MILESTONES):
        specs.append(
            LocationSpec(
                code=BASE_ID + 2100 + s_idx,
                name=label,
                region=region,
                kind="counter_secret",
                world="wobbly_island",
                guid=f"stat:{stat_name}:{threshold}",
                meta=stat_name,
            )
        )

    # 8. Shop Purchase Milestones (+2150..+2199)
    for sh_idx, (shop_key, label, region) in enumerate(SHOP_MILESTONES):
        specs.append(
            LocationSpec(
                code=BASE_ID + 2150 + sh_idx,
                name=label,
                region=region,
                kind="shop_milestone",
                world="wobbly_island",
                guid=shop_key,
                meta=shop_key,
            )
        )

    return specs


def build_job_family_aliases(active_locations: list[LocationSpec]) -> dict[str, int]:
    """Map secondary job dispensor GUIDs to their primary location ID when jobs_mode is unique_jobs."""
    cat = load_catalog()
    primary_by_family: dict[tuple[str, str], int] = {}
    for spec in active_locations:
        if spec.kind == "job_primary":
            family = _job_family_key(spec.meta)
            primary_by_family[(spec.world, family)] = spec.code

    active_guids = {spec.guid.lower() for spec in active_locations}
    aliases: dict[str, int] = {}
    for job in cat["jobs"]:
        guid = job["guid"].lower()
        if guid in active_guids:
            continue
        family = _job_family_key(job["name"])
        primary_id = primary_by_family.get((job["world"], family))
        if primary_id is not None:
            aliases[guid] = primary_id
    return aliases


ALL_LOCATION_SPECS: tuple[LocationSpec, ...] = tuple(_build_all_locations())
LOCATION_TABLE: dict[str, LocationSpec] = {spec.name: spec for spec in ALL_LOCATION_SPECS}
LOCATION_NAME_TO_ID: dict[str, int] = {spec.name: spec.code for spec in ALL_LOCATION_SPECS}

LOCATION_NAME_GROUPS: dict[str, set[str]] = {
    "Presents": {s.name for s in ALL_LOCATION_SPECS if s.kind in ("present", "present_milestone")},
    "Museum": {s.name for s in ALL_LOCATION_SPECS if s.kind in ("museum_collection", "museum_artifact")},
    "Jobs": {s.name for s in ALL_LOCATION_SPECS if s.kind in ("job_primary", "job_extra")},
    "Quests": {s.name for s in ALL_LOCATION_SPECS if s.kind == "mission"},
    "Houses": {s.name for s in ALL_LOCATION_SPECS if s.kind in ("house_affordable", "house_luxury")},
    "Fishing": {s.name for s in ALL_LOCATION_SPECS if s.kind == "fishing_area"},
    "Secrets": {s.name for s in ALL_LOCATION_SPECS if s.kind == "counter_secret"},
    "Shops": {s.name for s in ALL_LOCATION_SPECS if s.kind == "shop_milestone"},
    "Space": {s.name for s in ALL_LOCATION_SPECS if s.world == "space"},
}


def get_active_locations(options: WobblyLifeOptions) -> list[LocationSpec]:
    """Filter ALL_LOCATION_SPECS according to the player's YAML options."""
    include_space = bool(options.include_space.value)
    presents_mode = int(options.presents_mode.value)
    museum_mode = int(options.museum_mode.value)
    jobs_mode = int(options.jobs_mode.value)
    include_missions = bool(options.include_missions.value)
    houses_mode = int(options.houses_mode.value)
    include_fishing = bool(options.include_fishing.value)
    include_secrets = bool(options.include_secrets.value)
    include_shops = bool(options.include_shops.value)

    active: list[LocationSpec] = []
    for spec in ALL_LOCATION_SPECS:
        if spec.world == "space" and not include_space:
            continue
        if spec.kind == "present":
            if presents_mode == 2:
                active.append(spec)
        elif spec.kind == "present_milestone":
            if presents_mode == 1:
                active.append(spec)
        elif spec.kind == "museum_collection":
            if museum_mode in (1, 2):
                active.append(spec)
        elif spec.kind == "museum_artifact":
            if museum_mode == 2:
                active.append(spec)
        elif spec.kind == "job_primary":
            if jobs_mode in (1, 2):
                active.append(spec)
        elif spec.kind == "job_extra":
            if jobs_mode == 2:
                active.append(spec)
        elif spec.kind == "mission":
            if include_missions:
                active.append(spec)
        elif spec.kind == "house_affordable":
            if houses_mode in (1, 2):
                active.append(spec)
        elif spec.kind == "house_luxury":
            if houses_mode == 2:
                active.append(spec)
        elif spec.kind == "fishing_area":
            if include_fishing:
                active.append(spec)
        elif spec.kind == "counter_secret":
            if include_secrets:
                active.append(spec)
        elif spec.kind == "shop_milestone":
            if include_shops:
                active.append(spec)
    return active
