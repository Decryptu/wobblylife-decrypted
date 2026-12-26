# Isolated Archipelago Save Design (M1.2)

This document defines how **Wobbly Life Decrypted** isolates Archipelago runs from vanilla *Wobbly Life* saves so a player's vanilla progress and backups are never modified, overwritten, or rotated out.

---

## 1. Verified Vanilla Save Layout (Steam Windows)

Verified against `ComputerSaveGameManager` / `SaveGameManager` in `Game.dll` and the live Windows save directory:

```text
%USERPROFILE%\AppData\LocalLow\RubberBandGames\Wobbly Life\Save\
├── <SteamId>\
│   ├── Settings\
│   │   ├── Options.sav              (JSON, SaveOptionsData)
│   │   ├── Graphics.sav             (JSON, SaveGraphicsData)
│   │   └── Mapping.sav              (JSON, SaveWobblyRewiredUserDataStore)
│   └── GameSaves\
│       ├── SaveInfo.sav             (JSON, SaveInfoData)
│       └── SaveSlot_<1..5>\
│           ├── SlotInfo.sav         (BinaryFormatter, SaveSlotInfoData)
│           ├── MissionData.sav      (BinaryFormatter, SaveMissionData)
│           ├── WorldData.sav        (BinaryFormatter, SaveWorldData)
│           ├── PlayerData_<1..4>.sav        (BinaryFormatter, SavePlayerPersistentData)
│           └── PlayerSettingsData_<1..4>.sav (BinaryFormatter, SavePlayerSettingsData)
└── <SteamId>_Backups\
    └── Save_dd-MM-yyyy_<sec>.zip    (up to 20 rolling zips created by BackupSaves_Threaded)
```

### Why `ComputerSaveGameManager.GetUserPath()` Is the Ideal Isolation Seam
Every file operation in `ComputerSaveGameManager` routes through `GetUserPath()` (via `GetFullSavePath()` = `GetPersistentSavePath() + GetUserPath()`):
- `Load<T>(...)` -> `GetFullSavePath() + path + fileName + ".sav"`
- `Save<T>(...)` -> `GetFullSavePath() + path + fileName + ".sav"`
- `DeleteDirectory(path, ...)` -> `GetPersistentSavePath() + GetUserPath() + path`
- `OnSaveAll()` -> `BackupSaves_Threaded(GetFullSavePath())`, which strips the trailing `/` and writes rolling zips to `<FullSavePath>_Backups/`

Patching `GetUserPath()` avoids patching generic methods (`Load<T>` / `Save<T>`, which Harmony 2 handles poorly on Mono) and automatically isolates **both** active saves and the 20-zip rolling backup folder.

---

## 2. Isolated Archipelago Directory Layout

Each `(seed, slot_name)` pair gets its own sibling root outside `<SteamId>\`:

```text
%USERPROFILE%\AppData\LocalLow\RubberBandGames\Wobbly Life\Save\
└── <SteamId>_Archipelago\
    ├── <slotKey>\
    │   ├── Settings\                (one-time read-only copy from vanilla <SteamId>\Settings\)
    │   ├── GameSaves\
    │   │   ├── SaveInfo.sav
    │   │   └── SaveSlot_1\          (dedicated AP save slot; vanilla slots untouched)
    │   └── ap_state.json            (Archipelago sidecar state)
    └── <slotKey>_Backups\
        └── Save_dd-MM-yyyy_<sec>.zip (game's built-in 20-zip rolling backups for this AP seed)
```

### `slotKey` Derivation
- Compute `slotKey = $"{Sanitize(slotName)}_{ShortSha256(seedName, 8)}"` (lowercase ASCII `[a-z0-9_-]`, max 48 chars).
- Reconnecting to the same multiworld seed + slot resumes the exact same isolated save; starting a new seed creates a fresh isolated directory.

---

## 3. Harmony Patches & Lifecycle Contract

Only **two** non-generic Harmony patches are required on `ComputerSaveGameManager`:

1. **`ComputerSaveGameManager.GetUserPath()` (Postfix)**
   - When `ApSaveContext.IsActive` is `true`, replace `__result` with:
     `"/" + Convert.ToString(SteamClient.SteamId) + "_Archipelago/" + ApSaveContext.SlotKey + "/"`
     (falling back to `"/DEVELOPER_Archipelago/" + ApSaveContext.SlotKey + "/"` if `!SteamClient.IsValid`).
   - When `ApSaveContext.IsActive` is `false`, leave `__result` untouched (normal vanilla behavior).
2. **`ComputerSaveGameManager.ConvertOldSaveSystemToSlotSystem()` (Prefix)**
   - When `ApSaveContext.IsActive` is `true`, return `false` so legacy pre-slot migration never runs inside an AP directory.

### Session Transition Flow
1. **Game launch (Main Menu):** `ApSaveContext.IsActive == false`. Vanilla settings and slot previews load normally.
2. **Connect to Archipelago (from in-game connection panel on Main Menu):**
   - Validate connection & receive `SlotData` (`seed_name`, `slot_name`, options).
   - Compute `SlotKey` and create `<Save>/<SteamId>_Archipelago/<SlotKey>/`.
   - If `<SlotKey>/Settings/` does not exist yet, perform a **read-only copy** of `<SteamId>/Settings/*.sav` so the player's graphics, audio, and keybindings carry over automatically.
   - Set `ApSaveContext.Activate(SlotKey)`.
   - Load `ap_state.json` (or initialize a new one if first time on this seed/slot).
   - Call `SaveGameManager.Instance.LoadAll()` and select Slot 1 (`LoadOrCreateSlot(..., 1)`), then start `LoadScene.WobblyIsland` in `OfflineMode` (or configured scene).
3. **During AP Gameplay:**
   - Every `SaveAll()` (300s autosave, scene transition, manual save, `OnDestroy`) writes exclusively under `<SteamId>_Archipelago/<SlotKey>/` and rolls backups under `<SteamId>_Archipelago/<SlotKey>_Backups/`.
   - Subscribe to `SaveGameManager.onPreSave` to flush `ap_state.json` atomically (`ap_state.json.tmp` -> replace `ap_state.json`) alongside the game's own save.
4. **Disconnect / Return to Main Menu:**
   - Flush `SaveAll()` and `ap_state.json` while `ApSaveContext.IsActive` is still `true`.
   - Set `ApSaveContext.Deactivate()`.
   - Call `SaveGameManager.Instance.LoadAll()` to restore vanilla slot state cleanly in the Main Menu UI.

---

## 4. Archipelago Sidecar Schema (`ap_state.json`)

Vanilla *Wobbly Life* does not persist per-job first-completion flags, AP received-item indices, or custom randomizer gates. These live in `<SlotKey>/ap_state.json`:

```json
{
  "schema_version": 1,
  "seed_name": "<ap_seed>",
  "slot_name": "<player_slot>",
  "last_host": "archipelago.gg",
  "last_port": 38281,
  "last_received_index": 0,
  "checked_location_ids": [],
  "completed_job_types": [],
  "unlocked_gates": {
    "space_license": false,
    "abilities": []
  }
}
```

### Reconciliation Rules on Reconnect
- **Checked locations:** Union local `checked_location_ids` with the AP server's `Locations.AllLocationsChecked`; resend any local checks missed while offline.
- **Received items:** Replay any server items with `index >= last_received_index` idempotently (GUID-based unlocks like clothes/vehicles/houses/pets are naturally idempotent; consumables like cash bundles and traps only fire for strictly new indices `>= last_received_index`).

---

## 5. Safety Invariants

- **Zero writes to `<SteamId>\` or `<SteamId>_Backups\`** while `ApSaveContext.IsActive == true`.
- **Uninstalling the mod** leaves vanilla saves and vanilla backups byte-for-byte intact.
- **Offline / Steam-invalid fallback** uses `DEVELOPER_Archipelago` rather than failing or touching a Steam user's folder.
- **Single active AP slot (`SaveSlot_1`)** per seed directory avoids cross-contamination between slots and keeps backup zips small.
