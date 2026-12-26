"""Wobbly Life Archipelago World (0.6.8+)."""

from __future__ import annotations

from typing import Any, ClassVar

from BaseClasses import Tutorial
from worlds.AutoWorld import WebWorld, World

from .items import (
    FILLER_ITEMS,
    ITEM_NAME_GROUPS,
    ITEM_NAME_TO_ID,
    ITEM_TABLE,
    PROGRESSION_ITEMS,
    TRAP_ITEMS,
    USEFUL_ITEMS,
    WobblyLifeItem,
)
from .locations import (
    LOCATION_NAME_GROUPS,
    LOCATION_NAME_TO_ID,
    LocationSpec,
    build_job_family_aliases,
    get_active_locations,
)
from .options import OPTION_GROUPS, WobblyLifeOptions
from .regions import create_regions_and_rules


class WobblyLifeWeb(WebWorld):
    theme = "grassFlowers"
    option_groups = OPTION_GROUPS
    tutorials = [
        Tutorial(
            "Multiworld Setup Guide",
            "A guide to setting up Wobbly Life Decrypted for Archipelago multiworld play.",
            "English",
            "setup_en.md",
            "setup/en",
            ["Decrypt"],
        )
    ]


class WobblyLifeWorld(World):
    """Wobbly Life is a lively open-world physics sandbox packed with jobs, presents,
    museum collections, quests, vehicles, houses, and an optional Space adventure.
    """

    game: ClassVar[str] = "Wobbly Life"
    web: ClassVar[WebWorld] = WobblyLifeWeb()
    options_dataclass = WobblyLifeOptions
    options: WobblyLifeOptions

    # Universal Tracker (UT) YAML-less regeneration support
    ut_can_gen_without_yaml: ClassVar[bool] = True

    item_name_to_id: ClassVar[dict[str, int]] = ITEM_NAME_TO_ID
    location_name_to_id: ClassVar[dict[str, int]] = LOCATION_NAME_TO_ID
    item_name_groups: ClassVar[dict[str, set[str]]] = ITEM_NAME_GROUPS
    location_name_groups: ClassVar[dict[str, set[str]]] = LOCATION_NAME_GROUPS

    _active_locations: list[LocationSpec]

    @staticmethod
    def interpret_slot_data(slot_data: dict[str, Any]) -> dict[str, Any]:
        """Universal Tracker hook: return slot_data directly for re_gen_passthrough."""
        return slot_data

    def _apply_ut_passthrough(self) -> None:
        passthrough = getattr(self.multiworld, "re_gen_passthrough", None)
        if not isinstance(passthrough, dict) or self.game not in passthrough:
            return
        sd = passthrough[self.game]
        if not isinstance(sd, dict):
            return

        choice_options = {
            "goal": self.options.goal,
            "presents_mode": self.options.presents_mode,
            "museum_mode": self.options.museum_mode,
            "jobs_mode": self.options.jobs_mode,
            "houses_mode": self.options.houses_mode,
            "death_link_mode": self.options.death_link_mode,
        }
        for key, opt in choice_options.items():
            if key in sd and isinstance(sd[key], str):
                mapped = opt.name_lookup
                for val, name in mapped.items():
                    if name == sd[key]:
                        opt.value = val
                        break

        bool_options = {
            "include_space": self.options.include_space,
            "include_missions": self.options.include_missions,
            "include_fishing": self.options.include_fishing,
            "include_secrets": self.options.include_secrets,
            "include_shops": self.options.include_shops,
            "gate_vehicles": self.options.gate_vehicles,
            "energy_link": self.options.energy_link,
            "death_link": self.options.death_link,
        }
        for key, opt in bool_options.items():
            if key in sd:
                opt.value = int(bool(sd[key]))

    def generate_early(self) -> None:
        self._apply_ut_passthrough()

        # Void Boss goal requires Space content.
        if int(self.options.goal.value) == 4 and not bool(self.options.include_space.value):
            self.options.include_space.value = 1

        self._active_locations = get_active_locations(self.options)

        # Ensure enough locations exist for all progression items even if a user disabled every pool.
        min_needed = self._progression_item_count() + 6
        if len(self._active_locations) < min_needed:
            if int(self.options.presents_mode.value) == 0:
                self.options.presents_mode.value = 1
            if int(self.options.jobs_mode.value) == 0:
                self.options.jobs_mode.value = 1
            if not bool(self.options.include_missions.value):
                self.options.include_missions.value = 1
            self._active_locations = get_active_locations(self.options)

    def _progression_item_count(self) -> int:
        include_space = bool(self.options.include_space.value)
        return sum(spec.count for spec in PROGRESSION_ITEMS if include_space or not spec.space_only)

    def create_item(self, name: str) -> WobblyLifeItem:
        spec = ITEM_TABLE[name]
        return WobblyLifeItem(spec.name, spec.classification, spec.code, self.player)

    def get_filler_item_name(self) -> str:
        include_space = bool(self.options.include_space.value)
        pool = [spec.name for spec in FILLER_ITEMS if include_space or not spec.space_only]
        return self.random.choice(pool)

    def create_regions(self) -> None:
        create_regions_and_rules(self, self._active_locations)

    def create_items(self) -> None:
        include_space = bool(self.options.include_space.value)
        total_locations = len(self._active_locations)
        pool: list[WobblyLifeItem] = []

        # 1. All progression items
        for spec in PROGRESSION_ITEMS:
            if spec.space_only and not include_space:
                continue
            for _ in range(spec.count):
                pool.append(self.create_item(spec.name))

        # 2. Useful items (only as many as fit in remaining slots)
        useful_candidates: list[str] = []
        for spec in USEFUL_ITEMS:
            if spec.space_only and not include_space:
                continue
            useful_candidates.extend([spec.name] * spec.count)
        self.random.shuffle(useful_candidates)

        for name in useful_candidates:
            if len(pool) >= total_locations:
                break
            pool.append(self.create_item(name))

        # 3. Fill remaining slots with filler & traps
        remaining = max(0, total_locations - len(pool))
        trap_pct = int(self.options.trap_percentage.value)
        trap_count = (remaining * trap_pct) // 100
        filler_count = remaining - trap_count

        trap_names = [spec.name for spec in TRAP_ITEMS]
        for _ in range(trap_count):
            pool.append(self.create_item(self.random.choice(trap_names)))
        for _ in range(filler_count):
            pool.append(self.create_item(self.get_filler_item_name()))

        self.multiworld.itempool.extend(pool)

    def fill_slot_data(self) -> dict[str, Any]:
        include_space = bool(self.options.include_space.value)
        max_presents = 171 if include_space else 120
        max_collections = 16 if include_space else 13
        max_jobs = 36 if include_space else 27

        return {
            "schema_version": 1,
            "goal": self.options.goal.current_key,
            "include_space": include_space,
            "presents_mode": self.options.presents_mode.current_key,
            "museum_mode": self.options.museum_mode.current_key,
            "jobs_mode": self.options.jobs_mode.current_key,
            "include_missions": bool(self.options.include_missions.value),
            "houses_mode": self.options.houses_mode.current_key,
            "include_fishing": bool(self.options.include_fishing.value),
            "include_secrets": bool(self.options.include_secrets.value),
            "include_shops": bool(self.options.include_shops.value),
            "present_goal_count": min(int(self.options.present_goal_count.value), max_presents),
            "museum_goal_collections": min(int(self.options.museum_goal_collections.value), max_collections),
            "job_goal_count": min(int(self.options.job_goal_count.value), max_jobs),
            "starting_cash": int(self.options.starting_cash.value),
            "gate_vehicles": bool(self.options.gate_vehicles.value),
            "energy_link": bool(self.options.energy_link.value),
            "death_link": bool(self.options.death_link.value),
            "death_link_mode": self.options.death_link_mode.current_key,
            "job_alias_map": build_job_family_aliases(self._active_locations),
            "location_guid_map": {
                str(spec.code): {
                    "kind": spec.kind,
                    "guid": spec.guid,
                    "name": spec.name,
                    "world": spec.world,
                    "meta": spec.meta,
                    **({"pos": list(spec.pos)} if spec.pos is not None else {}),
                }
                for spec in self._active_locations
            },
        }
