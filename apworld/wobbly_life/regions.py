"""Region graph, access rules, and goal events for Wobbly Life."""

from __future__ import annotations

from typing import TYPE_CHECKING

from BaseClasses import CollectionState, ItemClassification, Region
from worlds.generic.Rules import set_rule

from .items import (
    AERIAL_ACCESS_ITEMS,
    SPACE_DEEP_ACCESS_ITEMS,
    UNDERGROUND_ACCESS_ITEMS,
    WobblyLifeItem,
)
from .locations import LocationSpec, WobblyLifeLocation

if TYPE_CHECKING:
    from . import WobblyLifeWorld


def _has_aerial(state: CollectionState, player: int) -> bool:
    return state.has_any(AERIAL_ACCESS_ITEMS, player)


def _has_underground(state: CollectionState, player: int) -> bool:
    return state.has_any(UNDERGROUND_ACCESS_ITEMS, player)


def _has_deep_space(state: CollectionState, player: int) -> bool:
    return (
        state.has("Space License", player)
        and state.has("Spaceship License", player)
        and state.has_any(SPACE_DEEP_ACCESS_ITEMS, player)
    )


def create_regions_and_rules(world: WobblyLifeWorld, active_locations: list[LocationSpec]) -> None:
    player = world.player
    mw = world.multiworld
    include_space = bool(world.options.include_space.value)

    region_names = [
        "Menu",
        "Wobbly Island",
        "Wobbly Island - Aerial & Heights",
        "Wobbly Island - Underground & Secrets",
        "Wobbly Island - Real Estate",
    ]
    if include_space:
        region_names.extend(
            [
                "Space",
                "Space - Station & Jobs",
                "Space - Deep Space & Void",
            ]
        )

    regions: dict[str, Region] = {name: Region(name, player, mw) for name in region_names}
    mw.regions.extend(regions.values())

    # Connections & access rules
    regions["Menu"].connect(regions["Wobbly Island"])
    regions["Wobbly Island"].connect(
        regions["Wobbly Island - Aerial & Heights"],
        rule=lambda state: _has_aerial(state, player),
    )
    regions["Wobbly Island"].connect(
        regions["Wobbly Island - Underground & Secrets"],
        rule=lambda state: _has_underground(state, player),
    )
    regions["Wobbly Island"].connect(
        regions["Wobbly Island - Real Estate"],
        rule=lambda state: _has_aerial(state, player) or state.has("Speedboat License", player),
    )

    if include_space:
        regions["Wobbly Island"].connect(
            regions["Space"],
            rule=lambda state: state.has("Space License", player),
        )
        regions["Space"].connect(regions["Space - Station & Jobs"])
        regions["Space"].connect(
            regions["Space - Deep Space & Void"],
            rule=lambda state: _has_deep_space(state, player),
        )

    # Populate active locations
    for spec in active_locations:
        target_region = regions.get(spec.region, regions["Wobbly Island"])
        target_region.locations.append(WobblyLifeLocation(player, spec.name, spec.code, target_region))

    # Victory event & completion condition
    goal_val = int(world.options.goal.value)
    if goal_val == 4 and include_space:
        # void_boss
        goal_region = regions["Space - Deep Space & Void"]
        goal_event_name = "Goal: Defeat Space Void Plant Boss"
    elif goal_val == 3:
        # mansion_owner
        goal_region = regions["Wobbly Island - Real Estate"]
        goal_event_name = "Goal: Own a Mansion"
    elif goal_val == 5 and include_space:
        # all_rounder (+Space)
        goal_region = regions["Space - Deep Space & Void"]
        goal_event_name = "Goal: Wobbly All-Rounder"
    else:
        goal_region = regions["Wobbly Island - Aerial & Heights"]
        goal_event_name = "Goal: Wobbly Island Victory"

    victory_loc = WobblyLifeLocation(player, goal_event_name, None, goal_region)
    victory_loc.place_locked_item(
        WobblyLifeItem("Victory", ItemClassification.progression, None, player)
    )
    goal_region.locations.append(victory_loc)

    if goal_val == 5:
        # All-rounder requires both Aerial & Underground (plus Deep Space when Space enabled)
        set_rule(
            victory_loc,
            lambda state: _has_aerial(state, player)
            and _has_underground(state, player)
            and (not include_space or _has_deep_space(state, player)),
        )
    elif goal_val in (0, 1):
        # Present hunt / Museum curator: require underground access too for deeper hunts
        set_rule(
            victory_loc,
            lambda state: _has_aerial(state, player) and _has_underground(state, player),
        )

    mw.completion_condition[player] = lambda state: state.has("Victory", player)
