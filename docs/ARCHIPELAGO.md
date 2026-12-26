# Wobbly Life — Archipelago Randomizer Specification (M2.1)

Target Archipelago version: **0.6.8+**
Game name in Archipelago: **`Wobbly Life`**
World package: `apworld/wobbly_life/` (`wobbly_life.apworld`)
Base ID block: **`1211020000`** (derived from Steam App ID `1211020`; reserved range `1211020000`–`1211029999`).

---

## 1. Design Goals

- **Approachable defaults, deep optionality:** Default settings produce a brisk, winnable ~90–140 location multiworld seed on Wobbly Island; players can opt into full 171-present hunts, all 67 museum artifacts, all 58 job dispensors, mansions, fishing, and the full **Space** update.
- **100% grounded in `data/world_catalog.json`:** Every location and unlock item maps deterministically to a verified Unity GUID (`Present`, `MuseumArtifact`, `JobDispensorBehaviour`, `WorldMission`, `BuyableHouse`, `PlayerVehicle`, `ClothingPiece`, `PetAssetReference`).
- **No softlocks & no vanilla auto-complete bugs:** Early-received rewards never auto-complete quests or museum collections (enforced by Harmony patches on `WorldMission.CheckMissionCompleteBasedUponRewards` and `WorldMissionMuseum.HasAPlayerRecievedAllTheRewardsForThisMission`).

---

## 2. ID Space Allocation

| Block | Offset Range | Contents |
| --- | --- | --- |
| Items — Progression | `+0` .. `+99` | Space License, Traversal Outfits (`ClothingCustom`), Vehicle Licenses |
| Items — Useful | `+100` .. `+299` | House Deeds, Curated Pets, Curated Vehicles, Large/Mega Cash & Space Credit Bundles |
| Items — Filler | `+300` .. `+399` | Cash Bundles, Space Credits, Random Outfit Unlock |
| Items — Traps | `+400` .. `+449` | Ragdoll Trap, Tiny Wobbly Trap, Gravity Flip Trap, Tax Audit Trap |
| Locations — Presents (Wobbly Island) | `+1000` .. `+1199` | Individual Wobbly Island Presents (`#001`–`#120`) + Present Milestones |
| Locations — Presents (Space) | `+1200` .. `+1299` | Individual Space Presents (`#001`–`#051`) + Space Present Milestones |
| Locations — Museum Collections | `+1300` .. `+1349` | 13 Wobbly Island + 3 Space Museum Collections |
| Locations — Museum Artifacts | `+1350` .. `+1499` | 55 Wobbly Island + 12 Space Museum Artifacts |
| Locations — Jobs | `+1500` .. `+1699` | Unique Job First-Completions & Individual Job Dispensors (48 Wobbly Island + 10 Space) |
| Locations — Missions & Secrets | `+1700` .. `+1899` | Playable Wobbly Island & Space `WorldMission`s |
| Locations — Houses | `+1900` .. `+1999` | 23 Wobbly Island + 10 Space `BuyableHouse` checks |
| Locations — Fishing Areas | `+2000` .. `+2099` | 18 Fishing Book areas (Wobbly Island + Space) |

---

## 3. Regions & Access Rules

```text
Menu
 └── Wobbly Island (Start — open sandbox, basic jobs, early presents, early quests)
      ├── Wobbly Island - Aerial & Heights
      │     Requires: any of (Jetpack, Propeller Hat, Parachute, Cloud Pack, Helicopter License, Plane License)
      ├── Wobbly Island - Underground & Secrets
      │     Requires: Headlamp (Light Hat) OR Jetpack OR Propeller Hat
      ├── Wobbly Island - Real Estate
      │     Requires: Wobbly Island (affordable houses <= $2,000); Mansions ($8,000+) require any Aerial or Job Income Access
      └── Space (only when include_space = true)
            Requires: Space License
            ├── Space - Station & Jobs (from Space)
            └── Space - Deep Space & Void
                  Requires: Spaceship License AND (Robot Flight Suit OR Alien Gravity Suit)
```

### Logic Notes
- **Wobbly Island** is an open sandbox: sphere-0 checks include basic jobs (Pizza, Burger, Garbage, Farming, Taxi, Delivery, Mining, etc.), ground-level presents, early side quests, and affordable houses.
- **Space** is cleanly gated behind **`Space License`**, which the BepInEx mod enforces in `AllWobblySceneRequirements.IsAllRequirementsMetForScene(LoadScene.Space)`.
- **Goal Completion Events:** Each configurable goal uses a logical event (`Goal: Present Hunt`, `Goal: Museum Curator`, `Goal: Job Master`, `Goal: Mansion Owner`, `Goal: Void Boss`, `Goal: All-Rounder`) whose access rule guarantees the required progression items (e.g., `Space License` + Deep Space traversal for `void_boss`) are reachable before completion.

---

## 4. Location Pools

| Pool | Option | Values | Count (Base / +Space) |
| --- | --- | --- | --- |
| **Presents** | `presents_mode` | `off`, `milestones` *(default)*, `all` | `milestones`: 6 / 10 • `all`: 120 / 171 |
| **Museum** | `museum_mode` | `off`, `collections_only` *(default)*, `artifacts_and_collections` | `collections_only`: 13 / 16 • `artifacts_and_collections`: 68 / 83 |
| **Jobs** | `jobs_mode` | `off`, `unique_jobs` *(default)*, `all_dispensors` | `unique_jobs`: 27 / 36 • `all_dispensors`: 48 / 58 |
| **Missions / Quests** | `include_missions` | `false`, `true` *(default)* | 44 / 75 (excludes internal bookkeeping missions) |
| **Houses** | `houses_mode` | `off`, `affordable` *(default)*, `all` | `affordable`: 16 / 25 • `all`: 23 / 33 |
| **Fishing Areas** | `include_fishing` | `false` *(default)*, `true` | 13 / 18 |

---

## 5. Item Pools

### Progression
- **World Access:** `Space License` (added when `include_space = true`)
- **Traversal Outfits (`ClothingCustom`):**
  - Base: `Jetpack`, `Propeller Hat`, `Parachute`, `Moon Boots`, `Cloud Pack`, `Headlamp`, `Wizard Magic Cape`, `Ancient Trial Hat`, `Weather Data Hat`
  - Space (when `include_space = true`): `Robot Flight Suit`, `Alien Gravity Suit`, `Mining Drill Suit`
- **Vehicle Licenses:**
  - Base: `Helicopter License`, `Plane License`, `Speedboat License`, `UFO License`
  - Space (when `include_space = true`): `Spaceship License`, `Asteroid Rover License`

### Useful
- **House Deeds** (selected starter/mid-tier houses + a Mansion Deed)
- **Pet Unlocks** (`Pet: Ghost`, `Pet: Frog`, `Pet: Dino`, `Pet: Bee`, `Pet: Ninja`, `Pet: Toxic Waste Monster`, plus Space pets `Pet: Robot Butler`, `Pet: Copter Bot`, `Pet: Void Crystal`)
- **Cash / Credit Boosts:** `Cash Bundle ($500)`, `Mega Cash Bundle ($1,000)`, `Space Credits ($500)`

### Filler & Traps
- **Filler:** `Cash Bundle ($100)`, `Cash Bundle ($250)`, `Random Outfit Piece`, `Random Vehicle Unlock`, `Space Credits ($200)` (when Space enabled).
- **Traps** (weighted by `trap_percentage`, default `0%`): `Ragdoll Trap`, `Tiny Wobbly Trap`, `Gravity Flip Trap`, `Tax Audit Trap`.

---

## 6. Goals & YAML Options

| Option | Type | Default | Description |
| --- | --- | --- | --- |
| `goal` | Choice | `present_hunt` | `present_hunt`, `museum_curator`, `job_master`, `mansion_owner`, `void_boss`, `all_rounder` |
| `include_space` | Toggle | `false` | Enable Space region, Space License, Space presents, jobs, museum, missions, and houses |
| `presents_mode` | Choice | `milestones` | `off`, `milestones` (percentage thresholds), or `all` (every individual present) |
| `museum_mode` | Choice | `collections_only` | `off`, `collections_only`, or `artifacts_and_collections` |
| `jobs_mode` | Choice | `unique_jobs` | `off`, `unique_jobs` (one per job type), or `all_dispensors` (every job kiosk) |
| `include_missions` | DefaultOnToggle | `true` | Include playable quests and secret missions as checks |
| `houses_mode` | Choice | `affordable` | `off`, `affordable` (<= $2,000), or `all` (includes mansions) |
| `include_fishing` | Toggle | `false` | Include fishing area book checks |
| `present_goal_count` | Range (`10..171`) | `40` | Presents required for `present_hunt` / `all_rounder` (clamped to active world count) |
| `museum_goal_collections` | Range (`1..16`) | `6` | Museum collections required for `museum_curator` / `all_rounder` (clamped to active world count) |
| `job_goal_count` | Range (`5..36`) | `15` | Unique jobs required for `job_master` / `all_rounder` (clamped to active world count) |
| `starting_cash` | Range (`0..2000`) | `200` | Bonus starting cash granted when creating the AP save |
| `trap_percentage` | Range (`0..30`) | `0` | Percentage of filler items converted into traps |
| `death_link` | DeathLink | `false` | Sync player deaths across DeathLink-enabled multiworld players |
| `death_link_mode` | Choice | `respawn` | `respawn` (`PlayerCharacter.Kill`) or `knockout` (`RagdollController.Knockout`) |

---

## 7. `slot_data` Contract (Consumed by BepInEx Mod)

`fill_slot_data()` exports a compact, versioned JSON payload for `mod/`:
- `schema_version`: `1`
- `goal`: string name of selected goal
- `include_space`: bool
- `presents_mode`, `museum_mode`, `jobs_mode`, `include_missions`, `houses_mode`, `include_fishing`
- `present_goal_count`, `museum_goal_collections`, `job_goal_count` (clamped to valid range for the seed)
- `starting_cash`: int
- `death_link`: bool, `death_link_mode`: string
- `location_guid_map`: `{str(ap_location_id): {"kind": ..., "guid": ..., "name": ..., "world": ...}}` (only for active locations in this seed, so the C# mod needs zero hardcoded location tables!)
