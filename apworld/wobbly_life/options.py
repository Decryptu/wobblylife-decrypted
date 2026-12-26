"""Archipelago YAML options for Wobbly Life."""

from __future__ import annotations

from dataclasses import dataclass

from Options import (
    Choice,
    DeathLink,
    DefaultOnToggle,
    OptionGroup,
    PerGameCommonOptions,
    Range,
    Toggle,
)


class Goal(Choice):
    """Victory condition required to complete your Wobbly Life seed."""

    display_name = "Goal"
    option_present_hunt = 0
    option_museum_curator = 1
    option_job_master = 2
    option_mansion_owner = 3
    option_void_boss = 4
    option_all_rounder = 5
    default = 0


class IncludeSpace(Toggle):
    """Include the Space update world, Space License progression item, and Space checks."""

    display_name = "Include Space Content"
    default = False


class PresentsMode(Choice):
    """How hidden presents are included as Archipelago location checks.

    - off: No present checks.
    - milestones: Percentage milestone checks (10%, 25%, 50%, 75%, 90%, 100%).
    - all: Every individual hidden present (120 on Wobbly Island, +51 in Space).
    """

    display_name = "Present Checks"
    option_off = 0
    option_milestones = 1
    option_all = 2
    default = 1


class MuseumMode(Choice):
    """How museum exhibits are included as location checks."""

    display_name = "Museum Checks"
    option_off = 0
    option_collections_only = 1
    option_artifacts_and_collections = 2
    default = 1


class JobsMode(Choice):
    """How job first-completions are included as location checks."""

    display_name = "Job Checks"
    option_off = 0
    option_unique_jobs = 1
    option_all_dispensors = 2
    default = 1


class IncludeMissions(DefaultOnToggle):
    """Include playable quests and secret WorldMissions as location checks."""

    display_name = "Include Quests & Secret Missions"


class HousesMode(Choice):
    """How buyable houses are included as location checks."""

    display_name = "House Purchase Checks"
    option_off = 0
    option_affordable = 1
    option_all = 2
    default = 1


class IncludeFishing(Toggle):
    """Include fishing book area discovery checks."""

    display_name = "Include Fishing Areas"
    default = False


class IncludeSecrets(DefaultOnToggle):
    """Include sandbox counter secret milestones (Snowmen, Toxic Waste Barrels, Candy Canes)."""

    display_name = "Include Counter Secrets"


class IncludeShops(DefaultOnToggle):
    """Include shop purchase milestones (First Clothes, First Vehicle, First Pet, Astronaut License)."""

    display_name = "Include Shop Milestones"


class PresentGoalCount(Range):
    """Number of presents required for Present Hunt / All-Rounder goals (clamped to active world)."""

    display_name = "Present Goal Count"
    range_start = 10
    range_end = 171
    default = 40


class MuseumGoalCollections(Range):
    """Number of museum collections required for Museum Curator / All-Rounder goals."""

    display_name = "Museum Collections Goal"
    range_start = 1
    range_end = 16
    default = 6


class JobGoalCount(Range):
    """Number of unique jobs required for Job Master / All-Rounder goals."""

    display_name = "Unique Jobs Goal"
    range_start = 5
    range_end = 36
    default = 15


class StartingCash(Range):
    """Bonus starting cash granted when creating the Archipelago save."""

    display_name = "Starting Cash"
    range_start = 0
    range_end = 2000
    default = 200


class TrapPercentage(Range):
    """Percentage of filler items converted into traps."""

    display_name = "Trap Percentage"
    range_start = 0
    range_end = 30
    default = 0


class DeathLinkMode(Choice):
    """How received DeathLinks affect your Wobbly when DeathLink is enabled."""

    display_name = "DeathLink Mode"
    option_respawn = 0
    option_knockout = 1
    default = 0


class GateVehicles(Toggle):
    """Gate specialized Telephone Box vehicle categories (helicopters, planes, boats, UFOs, spaceships, rovers) until their Archipelago license is received."""

    display_name = "Gate Vehicle Categories"
    default = False


class EnergyLink(Toggle):
    """Enable Archipelago EnergyLink to deposit/withdraw Wobbly Cash into the shared multiworld energy pool ($1 = 100 MJ)."""

    display_name = "EnergyLink (Cash Pool)"
    default = False


@dataclass
class WobblyLifeOptions(PerGameCommonOptions):
    goal: Goal
    include_space: IncludeSpace
    presents_mode: PresentsMode
    museum_mode: MuseumMode
    jobs_mode: JobsMode
    include_missions: IncludeMissions
    houses_mode: HousesMode
    include_fishing: IncludeFishing
    include_secrets: IncludeSecrets
    include_shops: IncludeShops
    present_goal_count: PresentGoalCount
    museum_goal_collections: MuseumGoalCollections
    job_goal_count: JobGoalCount
    starting_cash: StartingCash
    trap_percentage: TrapPercentage
    gate_vehicles: GateVehicles
    energy_link: EnergyLink
    death_link: DeathLink
    death_link_mode: DeathLinkMode


OPTION_GROUPS: list[OptionGroup] = [
    OptionGroup(
        "Goal & Scope",
        [
            Goal,
            IncludeSpace,
            PresentGoalCount,
            MuseumGoalCollections,
            JobGoalCount,
        ],
    ),
    OptionGroup(
        "Location Pools",
        [
            PresentsMode,
            MuseumMode,
            JobsMode,
            IncludeMissions,
            HousesMode,
            IncludeFishing,
            IncludeSecrets,
            IncludeShops,
        ],
    ),
    OptionGroup(
        "Quality of Life & Traps",
        [
            StartingCash,
            TrapPercentage,
            GateVehicles,
            EnergyLink,
            DeathLink,
            DeathLinkMode,
        ],
    ),
]
