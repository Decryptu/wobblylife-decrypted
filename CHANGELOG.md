# Changelog

All notable changes to **Wobbly Life Decrypted** are documented here.

## v1.3.0

- **Interactive Topographic Live Web Map (`site/map.html`, `site/map.js`, `site/tracker.js`):**
  - Added `tools/extract_map_geometry.py` to stitch Wobbly Island's 36 Unity `TerrainData` heightmap tiles and Space Sector's terrain/station footprints into a compact numeric grid (`site/data/map.json`, 103 KiB — zero raw textures, models, or game prose).
  - Built a browser-side hillshaded & contoured topographic `<canvas>` map with pan/zoom/pinch, `sqrt(zoom)` pin scaling, category/progress/search filters, hover tooltips, click-to-inspect details, and an off-map checks list (milestones, museum, quests, fishing, secrets, shops, interiors).
  - Added read-only Archipelago WebSocket tracking (`tags: ["Tracker"]`, `slot_data: true`) with `wss://` → `ws://` fallback, backoff reconnect, `archipelago://slot:pass@host:port` URI paste auto-fill, `LocationScouts` item/owner display, 60s newly-found pulse highlights, `Spoiler.txt` upload, offline manual tracking, and **live player position tracking** via AP DataStorage (`wobblylife_pos_{team}_{slot}`).
  - Upgraded PopTracker's map generator (`tools/build_tracker.py`) to render `wobbly_island.png` and `space.png` from the same real terrain heightmap and projection.
- **In-Game Notification & Player Username Overhaul (`ApMessageFormatter.cs`, `ApSessionManager.cs`, `ItemGrantService.cs`):**
  - Sending a check for another player now displays a classification-colored `"Sent {Item} to {ReceiverAlias}!"` toast (without double-toasting self-found checks).
  - Receiving items now distinguishes `"Found {Item}!"` (self), `"Received {Item} from {SenderAlias}"` (other player), and `"Received {Item} (Server)"` (server/slot 0).
  - Added bulk reconnect arrival batching (>3 offline items summarized in one toast), rich-text tag sanitization for player aliases, Hint/Chat/ServerChat/Goal toasts, dynamic toast durations, smooth fade-in/fade-out, throttled FMOD sound cues, and a `NotificationLevel` setting (`All` / `ItemsAndHints` / `Off`).
- **Hints Tab, Live Position Sync & Overlay QoL (`ArchipelagoOverlay.cs`):**
  - Added a dedicated **Hints** tab powered by `session.Hints.TrackHints` showing live `Hint Points / Hint Cost` and classification-colored **For Me**, **For Others**, and **Found** sections.
  - Added live player position publishing to AP DataStorage (`PublishLiveMapPosition`, toggleable in Assist & UI).
  - Added `archipelago://` / `host:port` paste auto-fill, `Enter`-to-connect, `Escape`-to-close, `Up`/`Down` chat command history, chat filter chips (`All` / `Mine` / `Chat`), and an unread chat badge.
- **Reliability & Performance Fixes:**
  - Added session-generation callback guards (`_sessionGen`), offline check queuing on transient disconnects, persisted `GoalSent` in `ap_state.json`, a 5-second inbound DeathLink debounce, and cached TMP strings for Toasts/Compass/3D Waypoint to eliminate per-frame mesh rebuilds.

## v1.2.0

- **Native Wobbly Life In-Game UI/UX Rework (`uGUI` + `TextMeshPro`):**
  - Replaced the legacy Unity IMGUI (`OnGUI`) overlay with a native uGUI + TextMeshPro interface (`WobblyTheme.cs`, `WobblyUiBehaviors.cs`, `ArchipelagoOverlay.cs`) styled directly after *Wobbly Life*'s golden-amber Pause and Options menus (procedural 9-sliced rounded cartoon panels, recessed amber wells, beveled buttons with dark outlines and `#FAF089` hover halos, capsule goal progress bar, and golden-rimmed HUD pills).
  - Dynamically discovers and uses *Wobbly Life*'s loaded `TMP_FontAsset` at runtime with a dedicated cloned outlined material for crisp headers, plus native FMOD UI audio (`UI_ButtonClick` / `UI_ButtonHover`).
  - Added responsive `CanvasScaler` scaling (85% / 100% / 115% / 130% UI scale presets), draggable header bar with close button, Check Tracker category filter chips (`All`, `Presents`, `Jobs`, `Museum`, `Houses`, `Quests`, `Space`), quick `!hint` button, and native `PlayerControllerInputManager` cursor/camera/typing input integration.
- **Optional / Off-by-Default Assist Helpers (`[Assist]`):**
  - Made all real-time GPS and radar helpers strictly optional and **OFF by default** (persisted in BepInEx config and toggleable in the new **Assist & UI** tab):
    - `ShowCompassHud` (default `false`): top-center nearest/pinned check GPS banner.
    - `ShowWorldWaypoint` (default `false`): floating 3D in-world waypoint diamond marker.
    - `ShowTrackerDistances` (default `false`): live distance/direction radar and distance sorting in the Checks tab (defaults to A–Z with category badges and no GPS coordinates).
  - Short-circuits `CheckCompassService` scanning when both Compass HUD and 3D Waypoint are disabled.
- **Player Hub Redesign:** Rebuilt the GitHub Pages Player Hub to match *Wobbly Life*'s golden-amber menu UI with interactive setup checklist and YAML generator.

## v1.1.0

- **Multi-Item Packet & Replay Fix (`ApSessionManager`):** Replaced `helper.Index - 1` + duplicate `ReplayServerItems()` with a sequential per-session item cursor (`DrainReceivedItems`), ensuring multi-item batches and live consumable/trap/filler deliveries are never dropped or duplicated.
- **Auto-Reconnect Reliability:** Fixed auto-reconnect resetting retry count on attempt 1 failure (now properly retries up to 5 times with backoff) and avoided reloading the active isolated save when reconnecting to the same slot.
- **Mansion Owner Goal & House Deed Fix:** Added verified mansion GUID tracking independent of `houses_mode` so `mansion_owner` is always completable when buying any mansion, and prevented Archipelago-granted House Deeds from double-firing house purchase checks.
- **Job Family Aliasing (`jobs_mode: unique_jobs`):** Added `job_alias_map` to `slot_data` so completing any secondary kiosk of a job family fires its primary unique job check and counts accurately toward `job_master`.
- **Per-World Present Milestones:** Tracked Wobbly Island and Space presents separately in `ap_state.json` so Wobbly Island presents cannot prematurely trigger Space present milestones.
- **EnergyLink & Filler Polish:** Added immediate local balance deduction on EnergyLink withdraw, unified cash balance checks via `GetLocalMoney()`, and filtered `Random Outfit Piece` to unowned outfits (with `$200` cash fallback).
- **PopTracker Auto-Tracking Fix:** Corrected generated `location_mapping.lua` paths to `@Region/Location/Section` so PopTracker updates `AvailableChestCount` reliably on location checks.
- **Overlay & Player Hub Improvements:** Cached the Check Tracker list (0.5s refresh) to eliminate per-frame IMGUI LINQ/GC overhead, added dedicated `all_rounder` goal progress display, added Enter-to-send in chat, updated the Player Hub hotkey hint (`F8`), added `museum_goal_collections` and `job_goal_count` YAML controls, and synced version numbers across all packages.

## v1.0.0

- **Live In-Game Playtest Verified (`M4.2`):** Verified end-to-end inside *Wobbly Life* on Archipelago `0.6.8` (isolated saves, starting cash, Wardrobe & cash item grants, present & job check firing, Nearest-Check Compass, 3D In-World Waypoint, QoL warps, and EnergyLink deposit/withdraw).
- **Live-Playtest Runtime Fixes:**
  - Disambiguated `MissionMuseumCollectionData.Unlock(MissionMuseumData)` Harmony patch target and added per-class resilient Harmony patch loading in `Plugin.cs`.
  - Moved the runtime & overlay onto a dedicated `DontDestroyOnLoad` + `HideFlags.HideAndDontSave` GameObject so Unity never destroys the plugin on scene loads when `BepInEx.cfg` has default `HideManagerGameObject = false`.
  - Changed the default overlay toggle hotkey from `F7` to `F8` to avoid colliding with UnityExplorer.
  - Switched Compass HUD and Check Tracker distance calculations to `PlayerCharacter.GetPlayerPosition()` and ignored `[0, 0, 0]` interior placeholder coordinates so 3D waypoints point accurately to real world checks.

## v0.6.0

- **Complete Traversal Outfit Wardrobe Unlocks:** Extracted and wired the final 2 verified Unity Wardrobe GUIDs (`Shirt_Alien` for Jetpack and `Hat_Data` for Weather Data Hat), completing 12/12 traversal outfit auto-unlocks in `ItemGrantService.cs`.
- **Vehicle Category Gating (`gate_vehicles`):** Added optional YAML toggle and `TelephoneBox.GetUnlockedVehicles` Harmony patch to gate helicopters, planes, boats, UFOs, spaceships, and asteroid rovers until their Archipelago license is received.
- **EnergyLink Cash Pool (`energy_link`):** Added optional Archipelago EnergyLink DataStorage integration (`$1 = 100 MJ`) with Deposit/Withdraw buttons in the in-game QoL tab.
- **Player Hub Sync:** Added `gate_vehicles` and `energy_link` toggles and updated presets in `site/index.html` and `site/app.js`.
- **C# Core Unit Tests in CI:** Added `tests/ModTests/` (xUnit on `net8.0`) testing `IdSpace`, `SlotKeyUtility`, and `ApSlotConfig`, wired into `.github/workflows/ci.yml`.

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
