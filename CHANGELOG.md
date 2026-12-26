# Changelog

All notable changes to **Wobbly Life Decrypted** are documented here.

## v0.5.0

- **Universal Tracker (UT) Support:** Added `ut_can_gen_without_yaml = True`, `interpret_slot_data`, and `re_gen_passthrough` option hydration in `apworld/wobbly_life/`, verified by an automated UT passthrough test in `tools/test_apworld.py`.
- **Shop Milestone Checks:** Added `include_shops` option (`First Clothes`, `First Vehicle`, `First Pet`, `Astronaut Training License`) with Harmony hooks on `ClothesShop.Buy`, `VehicleShop.Buy`, `PetShop.PurchasePet`, and `SpaceCenterAstronautTrainingLicenseShop.Purchase`.
- **3D In-World Waypoint Marker:** Projected screen-space waypoint beacon (`♦ <Check Name> (<dist>m)`) pointing directly to the pinned or nearest unchecked check in 3D space (toggleable in the QoL tab).

## v0.4.0

- **Counter Secret Checks:** Added `include_secrets` option (Snowmen x10, Toxic Waste Barrels x25/x50, Candy Canes x10) and `PlayerControllerUnlocker.SetWobblyStat` Harmony hook.
- **3D Altitude Present Logic:** Wobbly Island presents with extracted 3D coordinates are now assigned to `Aerial & Heights` (`y >= 120`) or `Underground & Secrets` (`y <= -15`) using real geometry.
- **Pinned Compass Tracking:** Added `Track` / `Clear Pin` buttons in the Check Tracker tab to lock the top-center Compass HUD onto any specific check.
- **Auto-Reconnect:** `ApSessionManager` automatically retries transient socket drops (exponential backoff up to 5 attempts) without disrupting the isolated AP save context.
- **Release Automation:** Added `.github/workflows/release.yml` for tag-triggered GitHub Releases.

## v0.3.0

- **Full-World 3D Coordinates:** Extracted 3D `[x, y, z]` positions for 140/171 presents (51/51 Space + 89/120 Wobbly Island), 58 jobs, and 33 houses (231 static pins total).
- **PopTracker Visual Map Tracker:** Upgraded `tracker/` to a full Map & Items Tracker with tabbed Wobbly Island and Space coordinate maps and 231 plotted `map_locations` pins.
- **In-Game Overlay Upgrades:** Added visual Goal Progress Bar, distance-sorted Check Tracker (`[142m NE]`), and one-click `Hint` buttons.
- **2-Player Live MultiServer E2E Test:** Verified cross-player item transfer, DeathLink `Bounce` relay, native `LocationScouts` hints, and `CLIENT_GOAL` against a live local Archipelago `0.6.8` MultiServer.

## v0.2.0

- **Nearest-Check Compass HUD:** Added `CheckCompassService` and top-center distance/cardinal/elevation HUD banner.
- **Real Trap Physics & Checks:** Implemented Tiny Wobbly scale trap, Gravity Flip low-gravity trap, Fishing Book area checks, and Present reward suppression.
- **Live MultiServer E2E Test & Player Hub Catalog Reference.**

## v0.1.0

- Initial release: game internals audit (`Game.dll`, `Space.dll`, `HawkNetworking`), isolated Archipelago save architecture, `world_catalog.json` extractor, `wobbly_life.apworld` (Archipelago `0.6.8+`), BepInEx 5 x64 C# client plugin, PopTracker pack, GitHub Pages player hub, and CI workflows.
