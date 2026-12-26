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
  - **M3 — BepInEx 5 x64 C# Mod (`mod/`) (M3.1–M3.3):**
    - **M3.1:** scaffolded `mod/WobblyLifeDecrypted.csproj` (`netstandard2.1`, BepInEx 5 x64, Harmony, `Archipelago.MultiClient.Net` `6.7.1`, `Game.dll`, `Space.dll`, `HawkNetworking.dll`) — builds cleanly with 0 warnings / 0 errors.
    - **M3.2:** implemented M1.2 isolated save handling (`ApSaveContext`, `SaveIsolationPatches`), `ApSessionManager` (login, reconnect reconciliation, chat/`!hint`, classification-colored toasts, DeathLink), `ItemGrantService`, and toggleable IMGUI overlay (`F7`).
    - **M3.3:** implemented Harmony hooks for presents/milestones, museum artifacts/collections, jobs, missions, houses, Void Boss goal, Space License gate (`AllWobblySceneRequirements`), DeathLink, and mandatory auto-complete guards (`WorldMission` & `WorldMissionMuseum`), plus `tests/test_id_space.py` verifying Python/C# ID parity.
- **Next up (start here):**
  - **M3.4 / M4 — Live playtest, multiplayer verification & QoL:** deploy `WobblyLifeDecrypted.dll` + dependencies to `BepInEx\plugins\`, playtest solo & co-op behavior against Archipelago `0.6.8+`, and add QoL helpers (outfit/vehicle/pet GUID grants, fast-travel, check tracker).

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
- [ ] **M3.4** Verify multiplayer / co-op behavior (or clearly document single-player vs. host-only sync via `HawkNetworking`).

### M4 — Quality of Life, DeathLink & Polish
- [ ] **M4.1** Add QoL options: fast-travel/teleport helper (optional), check tracker / nearest-unchecked compass or map pins, DeathLink support, and automatic rolling save backups.
- [ ] **M4.2** End-to-end playtest of solo and multiworld seeds on Archipelago `0.6.8+`.

### M5 — Tracker, Player Hub & Releases
- [ ] **M5.1** PopTracker auto-tracking pack (`tracker/`) and Universal Tracker support.
- [ ] **M5.2** GitHub Pages player hub (`site/`) with setup checklist and YAML generator.
- [ ] **M5.3** Automated release packaging (`dist/` — matched `WobblyLifeDecrypted` plugin + `wobbly_life.apworld` + tracker pack) via GitHub Actions.

---

## Standing Decisions

- **Target build:** Steam Windows 64-bit (`STANDALONEWINDOWS64_1.2.0.0-e212af2372d`, App ID `1211020`), Unity Mono (`MonoBleedingEdge`), **BepInEx 5 x64**.
- **Target Archipelago:** `0.6.8` or newer.
- **No game binaries or decompiled source in Git:** `local/decompiled/`, `local/saves/`, `.dll`s, and raw Unity assets stay gitignored. We never ship recompiled game assemblies—only our BepInEx Harmony plugin and `apworld`.
- **Vanilla save safety:** Archipelago runs must use isolated per-slot saves and never overwrite a player's vanilla Wobbly Life saves.
