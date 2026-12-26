"""Item definitions for Wobbly Life Archipelago."""

from __future__ import annotations

from dataclasses import dataclass

from BaseClasses import Item, ItemClassification

from .catalog import BASE_ID


class WobblyLifeItem(Item):
    game: str = "Wobbly Life"


@dataclass(frozen=True)
class ItemSpec:
    code: int
    name: str
    classification: ItemClassification
    category: str
    space_only: bool = False
    count: int = 1


PROGRESSION_ITEMS: tuple[ItemSpec, ...] = (
    # World access
    ItemSpec(BASE_ID + 1, "Space License", ItemClassification.progression, "world_access", space_only=True),
    # Base traversal outfits (ClothingCustom)
    ItemSpec(BASE_ID + 10, "Jetpack", ItemClassification.progression, "traversal_outfit"),
    ItemSpec(BASE_ID + 11, "Propeller Hat", ItemClassification.progression, "traversal_outfit"),
    ItemSpec(BASE_ID + 12, "Parachute", ItemClassification.progression, "traversal_outfit"),
    ItemSpec(BASE_ID + 13, "Moon Boots", ItemClassification.progression, "traversal_outfit"),
    ItemSpec(BASE_ID + 14, "Cloud Pack", ItemClassification.progression, "traversal_outfit"),
    ItemSpec(BASE_ID + 15, "Headlamp", ItemClassification.progression, "traversal_outfit"),
    ItemSpec(BASE_ID + 16, "Wizard Magic Cape", ItemClassification.progression, "traversal_outfit"),
    ItemSpec(BASE_ID + 17, "Ancient Trial Hat", ItemClassification.progression, "traversal_outfit"),
    ItemSpec(BASE_ID + 18, "Weather Data Hat", ItemClassification.progression, "traversal_outfit"),
    # Space traversal outfits
    ItemSpec(BASE_ID + 20, "Robot Flight Suit", ItemClassification.progression, "traversal_outfit", space_only=True),
    ItemSpec(BASE_ID + 21, "Alien Gravity Suit", ItemClassification.progression, "traversal_outfit", space_only=True),
    ItemSpec(BASE_ID + 22, "Mining Drill Suit", ItemClassification.progression, "traversal_outfit", space_only=True),
    # Vehicle licenses
    ItemSpec(BASE_ID + 30, "Helicopter License", ItemClassification.progression, "vehicle_license"),
    ItemSpec(BASE_ID + 31, "Plane License", ItemClassification.progression, "vehicle_license"),
    ItemSpec(BASE_ID + 32, "Speedboat License", ItemClassification.progression, "vehicle_license"),
    ItemSpec(BASE_ID + 33, "UFO License", ItemClassification.progression, "vehicle_license"),
    ItemSpec(BASE_ID + 34, "Spaceship License", ItemClassification.progression, "vehicle_license", space_only=True),
    ItemSpec(BASE_ID + 35, "Asteroid Rover License", ItemClassification.progression, "vehicle_license", space_only=True),
)

USEFUL_ITEMS: tuple[ItemSpec, ...] = (
    # House deeds
    ItemSpec(BASE_ID + 100, "House Deed: Cozy Apartment", ItemClassification.useful, "house_deed"),
    ItemSpec(BASE_ID + 101, "House Deed: Mountain Cabin", ItemClassification.useful, "house_deed"),
    ItemSpec(BASE_ID + 102, "House Deed: Beach House", ItemClassification.useful, "house_deed"),
    ItemSpec(BASE_ID + 103, "House Deed: Island Mansion", ItemClassification.useful, "house_deed"),
    ItemSpec(BASE_ID + 104, "House Deed: Space Hotel Suite", ItemClassification.useful, "house_deed", space_only=True),
    ItemSpec(BASE_ID + 105, "House Deed: Space Mansion", ItemClassification.useful, "house_deed", space_only=True),
    # Curated pets
    ItemSpec(BASE_ID + 120, "Pet: Ghost", ItemClassification.useful, "pet"),
    ItemSpec(BASE_ID + 121, "Pet: Frog", ItemClassification.useful, "pet"),
    ItemSpec(BASE_ID + 122, "Pet: Dino", ItemClassification.useful, "pet"),
    ItemSpec(BASE_ID + 123, "Pet: Bee", ItemClassification.useful, "pet"),
    ItemSpec(BASE_ID + 124, "Pet: Ninja", ItemClassification.useful, "pet"),
    ItemSpec(BASE_ID + 125, "Pet: Toxic Waste Monster", ItemClassification.useful, "pet"),
    ItemSpec(BASE_ID + 126, "Pet: Robot Butler", ItemClassification.useful, "pet", space_only=True),
    ItemSpec(BASE_ID + 127, "Pet: Copter Bot", ItemClassification.useful, "pet", space_only=True),
    ItemSpec(BASE_ID + 128, "Pet: Void Crystal", ItemClassification.useful, "pet", space_only=True),
    # Economy boosts
    ItemSpec(BASE_ID + 150, "Cash Bundle ($500)", ItemClassification.useful, "currency", count=3),
    ItemSpec(BASE_ID + 151, "Mega Cash Bundle ($1,000)", ItemClassification.useful, "currency", count=2),
    ItemSpec(BASE_ID + 152, "Space Credits ($500)", ItemClassification.useful, "currency", space_only=True, count=2),
)

FILLER_ITEMS: tuple[ItemSpec, ...] = (
    ItemSpec(BASE_ID + 300, "Cash Bundle ($100)", ItemClassification.filler, "filler"),
    ItemSpec(BASE_ID + 301, "Cash Bundle ($250)", ItemClassification.filler, "filler"),
    ItemSpec(BASE_ID + 302, "Random Outfit Piece", ItemClassification.filler, "filler"),
    ItemSpec(BASE_ID + 303, "Random Vehicle Unlock", ItemClassification.filler, "filler"),
    ItemSpec(BASE_ID + 304, "Space Credits ($200)", ItemClassification.filler, "filler", space_only=True),
)

TRAP_ITEMS: tuple[ItemSpec, ...] = (
    ItemSpec(BASE_ID + 400, "Ragdoll Trap", ItemClassification.trap, "trap"),
    ItemSpec(BASE_ID + 401, "Tiny Wobbly Trap", ItemClassification.trap, "trap"),
    ItemSpec(BASE_ID + 402, "Gravity Flip Trap", ItemClassification.trap, "trap"),
    ItemSpec(BASE_ID + 403, "Tax Audit Trap", ItemClassification.trap, "trap"),
)

ALL_ITEM_SPECS: tuple[ItemSpec, ...] = (
    PROGRESSION_ITEMS + USEFUL_ITEMS + FILLER_ITEMS + TRAP_ITEMS
)

ITEM_TABLE: dict[str, ItemSpec] = {spec.name: spec for spec in ALL_ITEM_SPECS}
ITEM_NAME_TO_ID: dict[str, int] = {spec.name: spec.code for spec in ALL_ITEM_SPECS}

ITEM_NAME_GROUPS: dict[str, set[str]] = {
    "Traversal": {spec.name for spec in PROGRESSION_ITEMS if spec.category == "traversal_outfit"},
    "Vehicles": {spec.name for spec in PROGRESSION_ITEMS if spec.category == "vehicle_license"},
    "House Deeds": {spec.name for spec in USEFUL_ITEMS if spec.category == "house_deed"},
    "Pets": {spec.name for spec in USEFUL_ITEMS if spec.category == "pet"},
    "Traps": {spec.name for spec in TRAP_ITEMS},
}

AERIAL_ACCESS_ITEMS: tuple[str, ...] = (
    "Jetpack",
    "Propeller Hat",
    "Parachute",
    "Cloud Pack",
    "Helicopter License",
    "Plane License",
)

UNDERGROUND_ACCESS_ITEMS: tuple[str, ...] = (
    "Headlamp",
    "Jetpack",
    "Propeller Hat",
)

SPACE_DEEP_ACCESS_ITEMS: tuple[str, ...] = (
    "Robot Flight Suit",
    "Alien Gravity Suit",
)
