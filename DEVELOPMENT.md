# Development

Everything a contributor needs to inspect *Wobbly Life*, build the BepInEx mod, and develop the Archipelago world. Tracked milestones live in [ROADMAP.md](ROADMAP.md).

## Repository layout

| Path | Contents |
| --- | --- |
| `apworld/` | Archipelago `0.6.8+` world package (`apworld/wobbly_life/`) |
| `data/` | Structured world catalog (`world_catalog.json`) extracted from game assemblies/scenes (IDs/metadata only) |
| `docs/` | Game internals (`GAME_INTERNALS.md`), Archipelago design (`ARCHIPELAGO.md`), and subsystem notes |
| `mod/` | BepInEx 5 x64 C# client plugin (Harmony patches, Archipelago client, in-game UI) |
| `tracker/` | PopTracker auto-tracking pack sources |
| `site/` | GitHub Pages player hub (setup checklist, YAML generator) |
| `assets/` | Project art/emblem (never raw game assets) |
| `tests/` | Automated unit tests |
| `tools/` | Helper scripts: `decompile.ps1`, `check_public_metadata.py` (plus future catalog/apworld build scripts) |
| `.githooks/` | Publication metadata hooks (`commit-msg`, `pre-push`) |
| `local/` | Gitignored: decompiled game C# (`local/decompiled/`), save backups (`local/saves/`), research dumps |

## Verified game internals (Steam Windows build)

- **Steam App ID:** `1211020`
- **Build:** `STANDALONEWINDOWS64_1.2.0.0-e212af2372d`
- **Default install path (this machine):** `D:\SteamLibrary\steamapps\common\Wobbly Life`
- **Runtime:** Unity 64-bit Windows (`Wobbly Life.exe`), `MonoBleedingEdge` (Mono, **not** IL2CPP).
- **Mod loader:** **BepInEx 5 x64** (`BepInEx/`, `winhttp.dll`, `doorstop_config.ini` already present in the install directory).
- **Key managed assemblies** (`Wobbly Life_Data\Managed\`):
  - `Game.dll` — primary game logic
  - `Assembly-CSharp.dll` — additional game scripts
  - `ModWobblyLife.dll` — built-in modding support assembly
  - `HawkNetworking.dll` / `HawkNetworkingPlugins.dll` — networking layer
  - `Sandbox.dll`, `HideAndSeek.dll`, `ArcadeMachine.dll`, `ArcadeMachine-Plumbers.dll`, `ArcadeMachine-SuperShopping.dll`

## First-time setup

1. **Install the Git hooks** once after cloning:
   ```sh
   git config core.hooksPath .githooks
   ```
2. **Decompile game assemblies locally** (requires `ilspycmd`, defaulting to `C:\Users\gurva\Documents\GitHub\spamgg\tools\local\ilspycmd.exe`; override via `ILSPYCMD_PATH` and `WOBBLY_GAME_DIR` if needed):
   ```powershell
   pwsh tools/decompile.ps1 -Assembly Game.dll
   pwsh tools/decompile.ps1 -Assembly Assembly-CSharp.dll
   pwsh tools/decompile.ps1 -Assembly ModWobblyLife.dll
   ```
   Or inspect types on demand without full decompilation:
   ```powershell
   pwsh tools/decompile.ps1 -Assembly Game.dll -ListTypes -Filter Present
   pwsh tools/decompile.ps1 -Assembly Game.dll -Type SomeTypeName
   ```

## Publication rules and hooks

All public branch names, commit messages, author/committer identities, PR titles/bodies, releases, and tracked files must keep human attribution only. Before publishing text (PR titles, release notes, etc.), verify with:

```sh
python tools/check_public_metadata.py --text "Your title or body"
```

Keep local workspace instruction files (`AGENTS.md`, `CLAUDE.md`, `.claude/`) untracked.

## Never commit game IP

Never commit retail game assemblies (`*.dll`), decompiled source (`local/decompiled/`), raw Unity asset bundles (`*.assets`, `*.unity3d`, `*.bundle`), or personal saves (`local/saves/`). Only structured metadata/IDs (`data/`) and our own mod/apworld/tool source belong in Git.
