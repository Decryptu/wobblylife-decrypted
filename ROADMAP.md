# Roadmap

Ordered milestones, current status, and standing scope decisions for **Wobbly Life Decrypted**. Keep this file updated as milestones complete so any contributor immediately knows the next task.

## Goal

A complete, approachable Archipelago multiworld randomizer for **Wobbly Life**: a playable `wobbly_life.apworld`, a BepInEx 5 x64 C# client mod with in-game Archipelago UI/chat/hints and DeathLink/QoL options, optional PopTracker auto-tracking, and a self-hosted GitHub Pages player hub.

## Current Status

- **Completed:**
  - **M0 — Repository scaffold & decompile tooling:** repo layout mirroring `thelonging-decrypted` / `hkss-decrypted`, `.githooks/` + `tools/check_public_metadata.py`, and `tools/decompile.ps1` wired to `ilspycmd` for `Wobbly Life_Data\Managed\`.
  - **M1 — Game internals audit, save isolation & world catalog:**
    - **M1.1:** decompiled `Game.dll`, `Space.dll`, `Assembly-CSharp.dll`, and `ModWobblyLife.dll` into `local/decompiled/` and documented internals & Harmony hook targets in `docs/GAME_INTERNALS.md`.
    - **M1.2:** verified live Windows save paths and designed sibling-directory save isolation via `ComputerSaveGameManager.GetUserPath()` + `ap_state.json` sidecar in `docs/SAVE_ISOLATION.md`.
    - **M1.3:** built `tools/extract_catalog.py` to extract 171 presents, 16 museum collections (67 artifacts), 18 fish areas, 58 job dispensors, 94 missions, 33 houses, 117 vehicles, 671 clothing pieces, and 34 pets into `data/world_catalog.json`, verified by `tests/test_catalog.py`.
  - **M2 — Archipelago World Design & `wobbly_life.apworld`:**
    - **M2.1:** wrote `docs/ARCHIPELAGO.md` defining the ID space (`1211020000+`), regions, access rules, location/item pools, 6 configurable goals, Space/DeathLink options, and `slot_data` contract.
    - **M2.2:** implemented `apworld/wobbly_life/` for Archipelago `0.6.8+`, YAML presets (`apworld/presets/`), `tools/build_apworld.py`, and `tools/test_apworld.py` (6/6 solo & 2-player multiworld generation tests passing).
  - **M3 — BepInEx 5 x64 C# Mod (`mod/`):**
    - **M3.1–M3.3:** scaffolded `mod/WobblyLifeDecrypted.csproj` (`netstandard2.1`, BepInEx 5 x64, Harmony, `Archipelago.MultiClient.Net` `6.7.1`), isolated save handling (`ApSaveContext`), AP client & IMGUI overlay (`F7`), Harmony hooks for checks/gates/DeathLink/auto-complete guards, concrete House Deed/Pet/Clothing GUID grants, and `tests/test_id_space.py`.
    - **M3.4:** documented single-player (`OfflineMode`), split-screen, and online `HawkNetworking` co-op behavior in `docs/MULTIPLAYER.md` and added `tools/deploy_mod.ps1`.
  - **M4.1 — Quality of Life & DeathLink:** added fast-travel warps (bus stop / owned house / island start), filterable Check Tracker tab, `ClothingCustom` traversal ability gating, DeathLink (`respawn` / `knockout`), EnergyLink cash pool, optional vehicle category gating, Nearest/Pinned Compass HUD, 3D In-World Waypoint Marker, and isolated rolling save backups.
  - **M4.2 — End-to-end live playtest:** verified live in *Wobbly Life* on Archipelago `0.6.8` (isolated save creation, starting cash, Wardrobe & cash item grants, present & job check firing, Compass & 3D Waypoint accuracy, QoL warps, and EnergyLink deposit/withdraw).
  - **M5 — Tracker, Player Hub & Releases:**
    - **M5.1:** created PopTracker visual Map & Items auto-tracking pack (`tracker/` + `tools/build_tracker.py` with original generated badge icons and 231 plotted map pins) verified by `tests/test_tracker.py`.
    - **M5.2:** created GitHub Pages player hub (`site/`) with persistent setup checklist, interactive YAML generator, and interactive topographic Live Map (`site/map.html`, `site/map.js`, `site/tracker.js`, `tools/extract_map_geometry.py` -> `site/data/map.json`) with read-only AP WebSocket tracking, `slot_data` seed filtering, `LocationScouts` item display, Spoiler.txt support, and live player position sync.
    - **M5.3:** added `tools/build_release.py`, C# xUnit tests (`tests/ModTests/`), and GitHub Actions workflows (`.github/workflows/ci.yml`, `.github/workflows/pages.yml`, `.github/workflows/release.yml`).
    - **M5.4 — Parity & QoL polish:** upgraded in-game notifications (distinct `"Found {Item}!"`, `"Received {Item} from {Player}"`, and `"Sent {Item} to {Player}!"` toasts with player aliases, rich-text sanitization, bulk reconnect batching, hint/chat/goal toasts, verbosity & sound cues), added dedicated **Hints** tab, chat filters (`All`/`Mine`/`Chat`), unread badge, `archipelago://` URI paste auto-fill, Escape-to-close & Enter-to-connect, live player position publishing to AP DataStorage, offline check queuing, persisted `GoalSent`, session-generation callback guards, 5s inbound DeathLink debounce, and per-frame TMP mesh caching.
- **Status:** **v1.3.0 released** — all planned milestones M0–M5 complete, including native Wobbly Life uGUI/TextMeshPro overlay, live topographic web map, and full multiworld notification/Hints parity.

---

## Milestones

### M1 — Game Internals Audit & World Catalog
- [x] **M1.1** Decompile `Game.dll`, `Assembly-CSharp.dll`, and `ModWobblyLife.dll` (plus `Space.dll` discovered during audit) locally into `local/decompiled/` and document core managers (save/profile system, money/bank/Space Credits, job completion, presents, museum artifacts, fishing, quests/secrets, houses, vehicles, clothing/traversal abilities, player spawning/teleporting/DeathLink, and multiplayer/host authority via `HawkNetworking.dll`) in `docs/GAME_INTERNALS.md`.
- [x] **M1.2** Determine how saves are stored locally (format, paths, slot isolation) and design isolated Archipelago slot saves so vanilla saves are never touched (`docs/SAVE_ISOLATION.md`).
- [x] **M1.3** Build a repeatable catalog extractor (`tools/extract_catalog.py`) to dump structured IDs/metadata (presents, museum artifacts, fish areas, jobs, missions, houses, vehicles, outfits, pets) into `data/world_catalog.json` (no raw game assets or copyrighted strings), with validation tests in `tests/test_catalog.py`.

### M2 — Archipelago World Design & `wobbly_life.apworld`
- [x] **M2.1** Design the Archipelago randomizer spec (`docs/ARCHIPELAGO.md`):
  - **Locations:** hidden presents, museum artifacts/collections, job first-completions, secret missions/quests, shop/house milestones, fishing areas, Space content (optional toggle).
  - **Items:** Space License, traversal outfits (`ClothingCustom`), vehicle licenses, house deeds, pets, cash/Space Credit bundles, outfit/vehicle unlocks, optional traps.
  - **Goals:** configurable (`present_hunt`, `museum_curator`, `job_master`, `mansion_owner`, `void_boss`, `all_rounder`).
- [x] **M2.2** Implement `apworld/wobbly_life/` targeting Archipelago `0.6.8+` with options, regions, access rules, YAML presets (`apworld/presets/`), and automated generation tests (`tools/build_apworld.py`, `tools/test_apworld.py`).

### M3 — BepInEx 5 x64 C# Mod (`mod/`)
- [x] **M3.1** Scaffold `mod/WobblyLifeDecrypted.csproj` targeting BepInEx 5 x64 (`netstandard2.1` matching the game's `MonoBleedingEdge` runtime) with Harmony and `Archipelago.MultiClient.Net` `6.7.1`.
- [x] **M3.2** Implement isolated Archipelago save handling (`ApSaveContext`), in-game connection panel (host/port/slot/password, `F7`), room chat, `!hint`, and classification-colored item/check notifications (`ArchipelagoOverlay`).
- [x] **M3.3** Implement Harmony hooks for location checks (presents/milestones, museum artifacts/collections, jobs, quests, houses, Void Boss), Space License gating, DeathLink, auto-complete guards, and item grants (`ItemGrantService`).
- [x] **M3.4** Document single-player (`OfflineMode`), split-screen, and online multiplayer/co-op behavior via `HawkNetworking` (`docs/MULTIPLAYER.md`) and add `tools/deploy_mod.ps1`.

### M4 — Quality of Life, DeathLink & Polish
- [x] **M4.1** Add QoL options: fast-travel/respawn warp helper, filterable in-game Check Tracker tab, `ClothingCustom` traversal ability gating, DeathLink (`respawn` / `knockout`), and isolated rolling save backups.
- [x] **M4.2** End-to-end playtest of solo and multiworld seeds on Archipelago `0.6.8+`.

### M5 — Tracker, Player Hub & Releases
- [x] **M5.1** PopTracker auto-tracking pack (`tracker/` + `tools/build_tracker.py`, verified by `tests/test_tracker.py`).
- [x] **M5.2** GitHub Pages player hub (`site/`) with persistent setup checklist and interactive YAML generator.
- [x] **M5.3** Automated release packaging (`tools/build_release.py` -> `dist/` matched `WobblyLifeDecrypted` plugin + `wobbly_life.apworld` + tracker pack) and GitHub Actions CI/Pages workflows (`.github/workflows/`).

---

## Standing Decisions

- **Target build:** Steam Windows 64-bit (`STANDALONEWINDOWS64_1.2.0.0-e212af2372d`, App ID `1211020`), Unity Mono (`MonoBleedingEdge`), **BepInEx 5 x64**.
- **Target Archipelago:** `0.6.8` or newer.
- **No game binaries or decompiled source in Git:** `local/decompiled/`, `local/saves/`, `.dll`s, and raw Unity assets stay gitignored. We never ship recompiled game assemblies—only our BepInEx Harmony plugin and `apworld`.
- **Vanilla save safety:** Archipelago runs must use isolated per-slot saves and never overwrite a player's vanilla Wobbly Life saves.
