# Wobbly Life Decrypted

An [Archipelago](https://archipelago.gg) (`0.6.8+`) multiworld randomizer and BepInEx 5 x64 client mod for **Wobbly Life** (Steam Windows, Unity Mono x64).

## Features

- **Archipelago World (`apworld/wobbly_life/`):**
  - Grounded in real Unity GUIDs extracted into `data/world_catalog.json` (171 presents, 16 museum collections / 67 artifacts, 58 job kiosks, 94 playable quests/missions, 33 houses, 117 vehicles, 671 clothing pieces, 34 pets).
  - Configurable goals (`present_hunt`, `museum_curator`, `job_master`, `mansion_owner`, `void_boss`, `all_rounder`), optional **Space** expansion gated behind `Space License`, traversal outfit progression, optional traps, and DeathLink (`respawn` or `knockout`).
- **BepInEx 5 x64 Client Mod (`mod/`):**
  - **Vanilla Save Isolation:** redirects Archipelago runs to `<SteamId>_Archipelago/<slotKey>/` so your vanilla saves and 20-zip rolling backups are never modified ([docs/SAVE_ISOLATION.md](docs/SAVE_ISOLATION.md)).
  - **In-Game Overlay (`F7`):** Connect/Disconnect panel, live room chat & `!hint`, classification-colored toast feed, filterable Check Tracker, and fast-travel recovery warps.
  - **Harmony Hooks:** checks for presents/milestones, museum artifacts/collections, jobs, quests, houses, and Space Void Boss; concrete Wardrobe/Phone Box/House/Pet unlocks; vanilla reward interception and mandatory quest/museum auto-complete guards.
- **PopTracker Pack (`tracker/`):** AP auto-tracking for all progression items and all locations with matching region logic rules.
- **Player Hub (`site/`):** Static setup checklist and interactive YAML generator deployed via GitHub Pages.

## Quickstart (Local Build & Deploy)

```powershell
# Build plugin + wobbly_life.apworld and deploy to your local Wobbly Life & Archipelago folders
pwsh tools/deploy_mod.ps1 -DeployApworld

# Build matched release archives into dist/
python tools/build_release.py --version 0.1.0

# Run unit tests and Archipelago 0.6.8+ multiworld generation tests
python -m unittest discover -s tests -v
python tools/test_apworld.py
```

## Documentation

- [ROADMAP.md](ROADMAP.md) — milestone status (M1–M5 built & verified; ready for M4.2 live playtest)
- [DEVELOPMENT.md](DEVELOPMENT.md) — local setup, decompile tooling, and IP/publication rules
- [docs/GAME_INTERNALS.md](docs/GAME_INTERNALS.md) — audited `Game.dll`, `Space.dll`, and `HawkNetworking` internals
- [docs/SAVE_ISOLATION.md](docs/SAVE_ISOLATION.md) — isolated Archipelago save architecture
- [docs/ARCHIPELAGO.md](docs/ARCHIPELAGO.md) — randomizer ID space, regions, pools, and `slot_data` contract
- [docs/MULTIPLAYER.md](docs/MULTIPLAYER.md) — single-player, split-screen, and online co-op notes

## License

MIT — see [LICENSE](LICENSE). This project is an independent community mod and is not affiliated with or endorsed by RubberBandGames.
