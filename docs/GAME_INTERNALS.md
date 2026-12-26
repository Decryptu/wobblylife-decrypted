# Wobbly Life — Game Internals Audit

Verified against Steam Windows 64-bit build `STANDALONEWINDOWS64_1.2.0.0-e212af2372d` (App ID `1211020`, Unity Mono `MonoBleedingEdge`, BepInEx 5 x64).

---

## 1. Assembly Map

All managed assemblies live in `Wobbly Life_Data\Managed\`.

| Assembly | Files | Role | Relevant to Mod? |
| --- | ---: | --- | --- |
| `Game.dll` | 2,453 | Core Wobbly Life game logic (saves, player, jobs, presents, museum, quests, shops, houses, vehicles, clothing, Space Center, `HawkNetworking` integration). Global namespace. | **Primary target** |
| `Space.dll` | 380 | Space scene gameplay: Space Credits (`SpacePlayerControllerEmployment` / `SaveSpacePlayer`), Space jobs, spaceships (`PlayerSpaceShip`), Space outfits, Void Plant Boss, Space Museum/shops. | **Required for Space support** |
| `HawkNetworking.dll` | — | Custom networking layer (`HawkNetworkManager`, `HawkNetworkBehaviour`, `HawkNetworkObject`, `HawkNetReader`/`Writer`, RPCs). | **Reference dependency** |
| `ModWobblyLife.dll` | 134 | Steam Workshop custom-map/gamemode/clothing SDK (`UMod-Interface.dll` wrapper). Does **not** expose saves, jobs, missions, presents, museum, shops, or money. | No (Workshop only) |
| `Assembly-CSharp.dll` | 240 | Third-party Unity Asset Store / demo scripts (`AmplifyImpostors`, `EasyDecal`, `NatureRenderer`, `UI.Extensions`, etc.) and unused test stubs. Zero Wobbly Life game logic. | No |

---

## 2. Save, Profile & Slot System

### 2.1 Core Classes
- `ISaveGame` — interface implemented by all save payloads (`Default()`, `PreSave()`, `PostLoad()`, `IsValid()`).
- `SaveGameManager : MonoBehaviour` — abstract singleton (`SaveGameManager.Instance` resolves to `ComputerSaveGameManager`).
  - Constants: `Max_Save_Slots = 5`, `SaveIntervalSeconds = 300f`, `FILE_TYPE = ".sav"`, `SETTINGS_PATH = "/Settings/"`, `SAVE_PATH = "/GameSaves/"`.
  - Events: `onApplySettings`, `onPreSave`, `onPostSave`, `onLastSelectedPlayerPersistentDataLoaded`.
  - Path resolution:
    - `GetPersistentSavePath()` -> `Application.persistentDataPath + "/Save/"`
    - `ComputerSaveGameManager.GetUserPath()` -> `"/" + Convert.ToString(SteamClient.SteamId) + "/"` (fallback `"/DEVELOPER/"` when `!SteamClient.IsValid`; note `LoadAll()` and `SaveAll()` abort if `!SteamClient.IsValid`).
    - `GetFullSavePath()` -> `GetPersistentSavePath() + GetUserPath()`
  - Automatic backups: `ComputerSaveGameManager.OnSaveAll()` zips the user save directory on a background task to `<FullSavePath>_Backups/Save_dd-MM-yyyy_<secondsSinceMidnight>.zip` (retains up to 20 zips).
  - Writes are semi-atomic: writes `<name>_Temp.sav`, copies with overwrite to `<name>.sav`, then deletes `_Temp.sav`.

### 2.2 Disk Layout & Serialization Format
Root directory: `<Application.persistentDataPath>/Save/<SteamId>/`

`ComputerSaveGameManager.Save<T>(file, fileName, path, bool bFriendly)` uses two formats, both with the `.sav` extension:
- **`bFriendly = true` (Plaintext JSON):** `UnityEngine.JsonUtility.ToJson(..., prettyPrint: true)`.
- **`bFriendly = false` (Unencrypted .NET Binary):** `System.Runtime.Serialization.Formatters.Binary.BinaryFormatter`.

| Scope | Relative Path | Class | Format | Contents |
| --- | --- | --- | --- | --- |
| Global (user) | `/Settings/Options.sav` | `SaveOptionsData` | JSON | Audio/language/gameplay options |
| Global (user) | `/Settings/Graphics.sav` | `SaveGraphicsData` | JSON | Resolution/quality settings |
| Global (user) | `/Settings/Mapping.sav` | `SaveWobblyRewiredUserDataStore` | JSON | Controller/key bindings |
| Global (user) | `/GameSaves/SaveInfo.sav` | `SaveInfoData` | JSON | `lastLoadedSlot` (`1..5`), `bModSafetyTip`, `merchVersion` |
| Per-slot (`1..5`) | `/GameSaves/SaveSlot_<N>/SlotInfo.sav` | `SaveSlotInfoData` | Binary | `lastSelectedPlayerSlot` (`0..3`), `dateTime`, thumbnail `smallImageData` |
| Per-slot (`1..5`) | `/GameSaves/SaveSlot_<N>/MissionData.sav` | `SaveMissionData` | Binary | `List<Guid> missions_Completed`, `List<SaveActiveMissionData> missions_Data` (`Guid` -> JSON) |
| Per-slot (`1..5`) | `/GameSaves/SaveSlot_<N>/WorldData.sav` | `SaveWorldData` | Binary | `LoadScene lastLoadedScene`, per-scene `timeOfDay` & `weatherIndex` |
| Per-player (`1..4`) | `/GameSaves/SaveSlot_<N>/PlayerData_<P>.sav` | `SavePlayerPersistentData` | Binary | Clothes, wardrobe, vehicles, houses, money, presents, stats, pets, `ExternalData` |
| Per-player (`1..4`) | `/GameSaves/SaveSlot_<N>/PlayerSettingsData_<P>.sav` | `SavePlayerSettingsData` | Binary | Camera sensitivity, FOV, invert Y, minimap lock, HUD visibility |

### 2.3 `SavePlayerPersistentData` Structure
- `CurrentClothes` (`PlayerClothesData`) — equipped hat/top/bottom/outfit + primary colors.
- `WardrobeData` (`PlayerWardrobeData`) — `WardrobeHats`, `WardrobeTops`, `WardrobeBottoms`, `WardrobeOutfits` (`ClothingPieceData` with `Guid clothingPrefabGUID` + color).
- `VehiclesData` (`PlayerVehiclesData`) — `List<VehicleData>` (`Guid VehicleID`, `VehicleCustomizeDataBase CustomizeData`).
- `HousesData` (`PlayerHousesData`) — `HawkMessageList<PlayerWorldHousesData> worldHouses` (keyed by `scene.name` -> `List<Guid> housesGUID`).
- `MiscData` (`PlayerMiscData`) — `int money`, `List<Guid> presentsUnlocked`, `ushort stat_snowmanDestroyed`, `ushort stat_toxicWasteBarrelsFed`, `ushort stat_candycanes`.
- `PetData` (`PlayerPetData`) — `List<Guid> unlockedPets`, `PetData[3] petDatas`, `sbyte selectedPetIndex`.
- `ExternalData` (`PlayerExternalData`) — generic `Guid -> JSON string` dictionary (`GetData<T>(Guid/string)`). Used for `PlayerWizardData` and Space data (`SaveSpacePlayer`, GUID `6b31dacc-6295-467a-a1df-4b3ccff9537f`).

### 2.4 Save Isolation Strategy Preview (for M1.2)
Because `Settings/` and `GameSaves/` are both routed through `ComputerSaveGameManager.Save<T>` / `Load<T>` (and `SaveGameManager.SAVE_PATH`), redirecting `/GameSaves/` to a dedicated Archipelago seed/slot subdirectory (while keeping `/Settings/` untouched) isolates AP saves cleanly from vanilla slots without losing the player's graphics or control bindings.

---

## 3. Core Lifecycle, Money, Teleport & Death

### 3.1 Game Loop & Detecting Active Gameplay
- `GameInstance : UnitySingleton<GameInstance>`
  - `LoadScene` enum: `Invaild = -1`, `MainMenu = 0`, `WobblyIsland = 1`, `Space = 10`, `Arcade_Lobby = 100`.
  - Events: `onSceneLoaded`, `onPreSceneLoaded`, `onAssignedPlayerCharacter`, `onUnassignedPlayerCharacter`, `onAssignedPlayerController`, `onUnassignedPlayerController`.
  - Accessors: `GetActiveLoadScene()`, `GetGamemode()`, `GetPlayerControllers()`, `GetLocalPlayerControllers()`, `GetFirstLocalPlayerController()`.
- `FreemodeGamemode : BaseGamemode` — waits for `PersistentContentManager.AwaitLoad`, `playerController.HasRecievedSave()`, `HawkSceneManager.HasFinishedAllSceneAsyncLoading()`, and `WorldManager.HasLoadedExtraScenes()`, then calls `SpawnPlayerCharacter(playerController)`.
- **Reliable "gameplay ready" signal:** `GameInstance.GetActiveLoadScene()` is `WobblyIsland` or `Space`, `SaveGameManager.Instance.HasLoadedActiveSlot()` is true, `!UILoadingCanvas.Instance.IsShowingLoading()`, and `GameInstance.Instance.GetFirstLocalPlayerController()?.GetPlayerCharacter() != null` (pair with `UILoadingCanvas.onLoadingScreenHide` and `FreemodeGamemode.OnSpawnedPlayerCharacter`).

### 3.2 Money & Bank
- **Wobbly Island cash:** stored in `SavePlayerPersistentData.MiscData.money` (`int`).
- **Space Credits:** `SpacePlayerControllerEmployment : PlayerControllerEmployment` (in `Space.dll`) overrides `OnUpdateMoney` and `GetLocalMoney` to read/write `SaveSpacePlayer.money` inside `ExternalData["6b31dacc-6295-467a-a1df-4b3ccff9537f"]`.
- **Single currency chokepoint:** `PlayerControllerEmployment.UpdateMoney(int amount)` -> `OnUpdateMoney(int amount, LocalMoneyChanged callback)`. If `IsServer() && !IsOwner()`, sends `RPC_CLIENT_UPDATE_MONEY` to owner. Unlocks bank balance achievements (`HAVE_1000/5000/10000_IN_THE_BANK`, `SPACE_HAVE_5000_IN_THE_BANK`).
- **Physical cash-in:** `Bank.OnMoneyBagDeposit(MoneyBag)` (server-only) checks `MoneyType` flags (`MoneyBag = 1`, `Artifact = 2`, `Treasure = 4`, `Fish = 8`), calls `UpdateMoney(moneyBag.GetMoney())`, destroys the bag, and sends `RPC_CLIENT_MONEY_DEPOSITED`.
- **Reward dispatch:** `RewardManager.ServerReward(PlayerController, RewardType, params object[])` handles `Money`, `MoneyBag`, `Clothes`, `Vehicle`, `Pet`.

### 3.3 Teleporting & Chunk Streaming
- **Short-range (loaded chunk):** `PlayerController.SetPosition(Vector3)` / `PlayerCharacter.SetPlayerPositionAndRotation(Vector3, Quaternion, bool bResetVelocity = true)` -> updates `hipRigidbody.position`, resets velocity, calls `Physics.SyncTransforms()`, and syncs rotation via `RPC_CLIENT_SET_ROTATION`.
- **Long-range (cross-chunk, 100u chunks via `WorldManager`):** attach a temporary `WorldKeepChunkLoadedLock` at target position, wait for `WorldManager.Instance.IsSceneChunkLoaded(WorldToChunkSpace(pos))` and `WobblyTerrainManager.Instance.HasFinishedLoadingTerrain()`, then call `BaseGamemode.SpawnPlayerCharacter(...)`.
- **Built-in respawn warps:** `PlayerController.ClientRequestRespawn(int option)` (`-1` nearest bus stop, `-2` last owned house, `-3` default spawn).

### 3.4 Death & Knockout (DeathLink)
- **Full death + respawn:** `PlayerCharacter.Kill(float timeInSeconds = 0f)` (server-only). Ragdolls and locks ragdoll state, broadcasts `RPC_CLIENT_DEAD` (`AllBuffered`, sets `bDead = true`, fires `PlayerCharacter.onPlayerCharacterKilled`), destroys the character `HawkNetworkObject`, triggering `PlayerController.OnServerPlayerDied` -> `FreemodeGamemode.OnServerPlayerDied` -> `ClientRequestRespawn()`.
- **Soft knockout (optional lighter DeathLink):** `RagdollController.Knockout()` (server-only, >= 2s knockout stars + `RPC_CLIENT_ON_KNOCKOUT`, fires `onServerKnockout`).

---

## 4. Progression, Collectibles & Quests

### 4.1 Hidden Presents
- **ID:** `Present` (`HawkNetworkBehaviour`) requires `GUIDComponent` (`System.Guid`).
- **Scene registry:** `PresentManager` (`UnitySingleton<PresentManager>`) holds scene-serialized `allPresentsCount` and `List<string> presentsGUIDs` (both Wobbly Island and Space use their own scene `PresentManager`).
- **Flow:** Server `Present.OnTriggerEnter` -> `UnlockPresent_Internal(PlayerController, bAlreadyUnlocked)` -> `UnlockPresent_Rewards` (per-present `RewardData[]`) -> `RPC_CLIENT_PRESENT_UNLOCKED` -> client `PlayerControllerUnlocker.UnlockPresent(Present)` -> writes to `PlayerMiscData.presentsUnlocked`.
- **Milestones:** `PlayerControllerUnlocker.OnPresentUnlockedChanged()` computes percentage against the active scene's `PresentManager` and calls `PresentRewardDataScriptableObject.CheckUnlock(float pct, PlayerController)` -> `IRewardLocal.RewardLocal(controller)` + 100% achievement (`COLLECT_ALL_PRESENTS_ON_WOBBLY_ISLAND` / `COLLECT_ALL_PRESENTS_IN_SPACE`) + `WorldMissionWobblyIslandWizardCollectAllPresents`.

### 4.2 Museum Artifacts, Collections & Fishing Book
- **Museum Artifacts:** `MuseumArtifact` (requires `GUIDComponent`, also has `MoneyBag` with `MoneyType.Artifact`).
  - **Save:** `WorldMissionMuseum` stores `MissionMuseumData.foundArtifacts` (`List<string>` GUIDs) inside `SaveMissionData.missions_Data`.
  - **Turn-in:** `ServerMuseumArtifactDeposit.OnDepositTriggerEnter` -> `RPC_CLIENT_CHECK` to nearby players -> `MuseumArtifact.SetFound(true)` -> `WorldMissionMuseum.SetFound(Transform, bool, Guid)` -> `RPC_SERVER_CONFIRM` (destroys artifact) -> `MissionMuseumCollectionData.DoUnlockCheck(...)` -> grants collection `RewardData[]` via `IRewardLocal.RewardLocal`. Completing all collections fires `WorldMissionMuseum.onMuseumCompleted` -> `CompleteMission()`.
- **Fishing Book:** `WorldMissionFishing` stores `MissionFishingData.caughtDatas` (`assetid` from `FishCatchableScriptableObject.GetAssetid()` + `caughtCount`) inside `SaveMissionData.missions_Data`. Recorded via `IncrementCaughtCount(string assetid, PlayerController)`. Completing all fish calls `CheckCollectedAllFishes()` -> `allFishesRewards` + `COLLECT_ALL_FISH_ON_WOBBLY_ISLAND`.

### 4.3 Jobs & Arcade
- **Job Architecture:** `JobDispensorBehaviour` (requires `GUIDComponent`, tracked by `JobDispensorManager`) spawns a networked `JobMission` prefab.
  - ~28 Wobbly Island job classes in `Game.dll` (`DeliveryJobMission`, `BurgerJobMission`, `FireFighterJobMission`, `MinerJobMission`, `FishingJobMission`, `Farm*`, `Construction*`, `TaxiJobMission`, `RaceJobMission`, `GarbageJobMission`, `IceCreamJobMission`, `ArtStudioJobMission`, `DiscoJobMission`, `PowerPlantJobMission`, `QuizMasterJobMission`, `ScienceMachineJobMission`, `TreasureJobMission`, `WeatherResearchJobMission`, `WoodCutterJobMission`, `NewsRoundJobMission`, `HospitalDelivery*`, `PizzaDeliveryJobMission`, `UFOPizzaDeliveryJobMission`, `JellyDeliveryJobMission`, etc.).
  - 8 Space job classes in `Space.dll` (`AsteroidDefenceJobMission`, `AsteroidMiningJobMission`, `ShipCourierJobMission`, `SpaceDinerJobMission`, `SpaceMechanicJobMission`, `SpaceRescueJobMission`, `SpaceShipRaceJobMission`, `SuitcaseDeliveryJobMission`).
- **Completion:** Server `JobMission.ServerJobCompleted()` -> `ServerJobCompleted(PlayerController)` -> `rewardsOnComplete` + `RewardManager.ServerReward(..., RewardType.MoneyBag, ...)` -> `RPC_CLIENT_JOB_COMPLETED` -> `OnClientJobCompleted(PlayerController)`.
- **Persistence:** Vanilla does **not** persist per-job completion counts in save data (jobs are infinitely repeatable). Exceptions: `WorldMissionFirstJob`, `WorldMissionJobMission`, and `JobMissionAchievement` (~25 job `WobblyAchievement`s). The AP mod should track first-job completions in its own state / AP server checked locations.
- **Arcade (`ArcadeMode`, `ArcadeInstance`):** Separate multiplayer minigame lobby mode with no campaign save progression.

### 4.4 Quests, Secrets, Stats & Achievements
- **World Missions (`WorldMissionManager` + `WorldMission`):**
  - Identified by `GUIDComponent.GetGuid()`.
  - Saved in `SaveMissionData.missions_Completed` (`List<Guid>`) and `SaveMissionData.missions_Data` (`Guid` -> JSON `WorldMissionSaveData`).
  - Older quests use dedicated `WorldMission*` subclasses (`AncientTrials`, `BuildUFO`, `FindScientists`, `JellyManBasement`, `Observatory`, `UFOEgg`, `UnspeakablePet`, `FishingSuperYacht`, `MuseumIntro`, `WizardCollectAllPresents`, etc.).
  - Newer quests/secrets (Detective, Dream, Sewer, Lab, Weather Machine, Space series) use data-driven `WorldMissionCommon` with `WorldMissionCommonData` (`guid -> int` variables mutated via `SetVariable` / `IncrementValue`).
- **Counter Secrets (`WobblyPlayerStat` in `PlayerMiscData`):**
  - `SnowmanDestroyed` (every 10 -> `StaticRewardData.GetSnowmanCounterRewardData()`).
  - `ToxicWasteBarrelsFed` (25 & 50 milestones -> achievements + pet).
  - `CandyCanes` (every 10 -> `StaticRewardData.GetCandyCanesCounterRewardData()`).
- **Unified Reward Chokepoint:** All non-shop unlocks (quests, secrets, presents, museum, fishing, counters, standalone interactables) use `ScriptableObject` `RewardData` assets with persistent `Guid GetAssetid()`:
  - `RewardClothesData.RewardLocal(PlayerController)` -> `PlayerControllerUnlocker.UnlockClothing`
  - `RewardVehicleData.RewardLocal(PlayerController)` -> `PlayerControllerUnlocker.UnlockVehicle`
  - `RewardPetData.RewardLocal(PlayerController)` -> `PlayerControllerUnlocker.UnlockPet`
- **Achievements:** `WobblyAchievement` enum (68 entries) via `AchievementManager.UnlockAchievement(WobblyAchievement, PlayerController)`.

> **Critical Randomizer Gotcha — Auto-Completion From Owned Rewards:**
> Both `WorldMission.CheckMissionCompleteBasedUponRewards()` and `WorldMissionMuseum.HasAPlayerRecievedAllTheRewardsForThisMission()` check whether the local player already owns all `IRewardLocal` items granted by that mission or museum collection. If a randomizer grants a vanilla reward item early, **vanilla code will automatically mark the mission or every artifact in that museum collection as completed!** Both methods **must** be patched to return `false` / no-op during Archipelago play.

---

## 5. Unlocks, Special Outfits & Space Content

### 5.1 Houses, Furniture & Pets
- **Houses (`BuyableHouse`, requires `GUIDComponent`):**
  - Stored per-scene in `PlayerHousesData.worldHouses` (`scene.name` -> `List<Guid>`).
  - `BuyHouseSign` -> `RPC_SERVER_PLAYER_BUY` -> `BuyableHouse.Buy(PlayerController)` -> `UpdateMoney(-houseCost)` + `PlayerControllerUnlocker.UnlockHouse(Scene, Guid)`.
  - `BuyableHouse` locks/unlocks child `BuyableHouseLock` doors (`AutomaticDoorHouse`, `BuyableHouseActionInteractEnterExitLock`) based on `owners.Count > 0`.
  - Note: `PlayerControllerUnlocker.MAX_HOUSES_PER_SCENE = 1` (vanilla expects 1 owned house per scene, though `houses.Count <= 1` allows 2); if AP grants multiple house deeds in one scene, bypass or expand that limit.
- **Furniture (`PropShop`):** Spawns temporary networked `DynamicObject`s; not persisted in save data.
- **Pets (`PetManager` / `PlayerControllerPet`):** Unlocked via `PlayerControllerUnlocker.UnlockPet(AssetReference)` -> `PlayerPetData.unlockedPets`, adopted at `PetShop` into 3 slots (`petDatas[0..2]`).

### 5.2 Vehicles
- **ID & Registry:** `PlayerVehicle` prefabs have `GUIDComponent`; registered in `AllVehiclesAssetReferences` -> `VehicleManager.GetVehicleReference(Guid)`.
- **Unlock:** `VehicleShop.Buy` or `RewardVehicleData.RewardLocal` -> `PlayerControllerUnlocker.UnlockVehicle(VehicleAssetReference)` -> `PlayerVehiclesData.Vehicles` (`VehicleData { Guid VehicleID, CustomizeData }`).
- **Spawning:** `TelephoneBox.GetUnlockedVehicles(PlayerController)` filters unlocked vehicles against the booth's `VehiclesScriptableObject` category (land, boat, helicopter, plane, UFO, yacht, etc.) and spawns via `RPC_SERVER_SPAWN_VEHICLE`.

### 5.3 Outfits & Traversal Abilities (`ClothingCustom`)
- **ID & Registry:** `ClothingPiece` (`ClothingHat`, `ClothingTop`, `ClothingBottom`, `ClothingOutfit`) has `GUIDComponent`; registered in `AllClothingAssetReferences` -> `ClothingManager.GetClothingReference(Guid)`.
- **Unlock & Equip:** `ClothesShop.Buy` or `RewardClothesData.RewardLocal` -> `PlayerControllerUnlocker.UnlockClothing(...)` -> `WardrobeData`. Equipped via `Wardrobe.Apply()` -> `PlayerController.ClientUpdateClothes`.
- **Area Gates:** `OnlyCharactersWithCertainClothesArea`, `AutomaticDoorWobblyClothesDetection`, `DressAsClownUpstairsArea` call `ClothingManager.IsWearing(CharacterCustomize, ClothingScriptableObject)`.
- **No Persistent Tool Inventory:** `HandTool` (`Pickaxe`, `Hatchet`, `Hammer`, `Chisel`, `Wrench`) are world-spawned grabbable `DynamicObject`s. Traversal/ability progression comes from **`ClothingCustom`** outfit components (gated by `ClothingCustom.IsAllowedCustom()`):
  - **Wobbly Island (`Game.dll`):** `ClothingJetpack`, `ClothingPropellaHat`, `ClothingParachute`, `ClothingMoonBoots` (double jump), `ClothingCloudPack` (cloud platform double jump), `ClothingRocket`, `ClothingJumpingFrog`, `ClothingWizardMagicCape` (magic teleport door), `ClothingPresentWizard` (frog spawner), `ClothingAncientTrialHat` (puzzle beam), `ClothingWeatherDataHat` (weather scanner), `ClothingIceBlockShoes`, `ClothingBananaBackpack`, `ClothingLightHat` (headlamp).
  - **Space (`Space.dll`):** `SpaceClothingRobotFlight`, `SpaceClothingAlienGravitySuit`, `SpaceClothingBlackHole`, `SpaceClothingMiningBossDrill`, `SpaceClothingDetectiveConcealment`, `SpaceClothingCactus`, `SpaceClothingHibachi`, `SpaceClothingRabbitHelmet`, `SpaceClothingRescue`, `SpaceClothingBobbleheads`.

### 5.4 Space Update Content
- **Scene:** `LoadScene.Space = 10` (`"Space/Scenes/Space"`).
- **Access Gate:** `WobblySceneTransition.ClientRequestTransition` checks `AllWobblySceneRequirements.IsAllRequirementsMetForScene(LoadScene.Space, ...)` -> `WobblySceneMissionRequirement` checks `SaveMissionData.IsCompleted(Guid)` (Astronaut Training mission after `SpaceCenterAstronautTrainingLicenseShop`, cost 1000). Also enforced by `GameInstanceSceneRequirementCheck` and `SaveWorldData.PostLoad()`.
- **Space Persistence:**
  - Currency: `SaveSpacePlayer.money` in `ExternalData["6b31dacc-6295-467a-a1df-4b3ccff9537f"]`.
  - Space Helmet: `SaveSpacePlayer.currentHelmetGuid` / `currentHelmetColor` (bought via `SpaceHelmetShop`).
  - Presents, Houses, Vehicles/Ships (`PlayerSpaceShip`), Outfits, Museum (`SpaceMuseum*`), and Missions (`SaveMissionData`) reuse the shared `Game.dll` GUID-based persistence systems.
- **Boss / Major Goal:** `SpaceVoidPlantBoss` (`WobblyAchievement.SPACE_BEAT_VOID_BOSS`), Space Museum (`COMPLETE_MUSEUM_SPACE`), Space Presents (`COLLECT_ALL_PRESENTS_IN_SPACE`), and Space quest series (`COMPLETE_CAPTAIN_SERIES`, `COMPLETE_GARDEN_SERIES`, `COMPLETE_DETECTIVE_SERIES`, `COMPLETE_MISSION_ROBOTFACTORY`).

---

## 6. Networking & Host Authority (`HawkNetworking`)

### 6.1 Modes
- **Single-Player (`OfflineMode`):** `WobblyNetworkManager.OfflineMode(loadScene)` -> `ServerType.Offline`. Local machine is both Host and Owner: `IsServer() == true`, `IsOwner() == true`, `IsLocal() == true`, `Physics.autoSimulation == true`.
- **Online Multiplayer (`SteamP2PNetworkManager`):** Host has `IsServer() == true` and runs all physics; clients have `IsServer() == false` and `Physics.autoSimulation == false`.
- **Split-Screen Co-op (`LocalPlayerManager`):** Up to 4 local `PlayerController`s (`localPlayerid` `0..3`) share one `HawkConnection` (`networkObject.GetOwner()`). Always filter by `playerController.IsLocal()` or target primary `GetPlayerControllerByLocalID(0)` rather than assuming a single controller.

### 6.2 Authority Matrix

| System | Authority | Network Sync Notes |
| --- | --- | --- |
| `SavePlayerPersistentData` | Client-local | `Serialize` only sends `CurrentClothes`, `HousesData`, and `MiscData.money` to host. Wardrobe, Vehicles, Pets, Presents, Stats, and `ExternalData` stay client-local. |
| `SaveMissionData` / `WorldMission` | Client-local | `WorldMissionManager` is a local `MonoBehaviour`; each peer loads/saves its own `MissionData.sav`. |
| Money (Earn / Bank / Rewards) | Server | `Bank` and `RewardManager.ServerReward` run on server; `UpdateMoney` sends `RPC_CLIENT_UPDATE_MONEY` to owner. |
| Money (Shop Spend) | Mixed | `BuyableHouse.Buy` is server-authoritative; `ClothesShop.Buy` and `VehicleShop.Buy` deduct money directly on the owning client. |
| Presents | Hybrid | Server detects trigger & grants rewards -> `RPC_CLIENT_PRESENT_UNLOCKED` -> client persists in `presentsUnlocked`. |
| Museum Artifacts | Hybrid | Server detects deposit -> `RPC_CLIENT_CHECK` -> client records in local `SaveMissionData` -> `RPC_SERVER_CONFIRM` destroys artifact. |
| Jobs | Server | `JobMission` runs entirely on server (`ServerJobCompleted` -> `RPC_CLIENT_JOB_COMPLETED`). |
| Houses | Server + Sync | `BuyableHouse.Buy/Sell` on server; `PlayerControllerUnlocker` syncs bidirectionally via RPCs. |
| Vehicles / Outfits / Pets | Client-local | Unlocks (`UnlockVehicle`, `UnlockClothing`, `UnlockPet`) require `IsOwner()`. Server rewards dispatch via `RPC_CLIENT_REWARD_LOCAL`. |
| Space Scene Transition | Server consensus | Host verifies `AllWobblySceneRequirements` + vote from every peer before calling `GameInstance.Load(LoadScene.Space)`. |

### 6.3 Implications for Archipelago Mod
1. **Single-player (`OfflineMode`) is straightforward:** Host and client hooks both execute on the same machine.
2. **Co-op / Multiplayer (M3.4):**
   - Check detection should hook client-local state where state is local (`WorldMission`, `PlayerControllerUnlocker`, `ClothesShop`/`VehicleShop`) and server/client-notified hooks for jobs (`JobMission.OnClientJobCompleted`).
   - Item grants for Clothes/Vehicles/Pets must execute on the owning client (`IsOwner()`), while Money and Houses can be applied via `UpdateMoney` / `UnlockHouse` on host (or locally in OfflineMode).
   - Space travel gating (`AllWobblySceneRequirements`) must be evaluated on every connected peer in co-op, because the host requires all peers to confirm requirements.

---

## 7. Harmony Hook Target Summary

| Category | Target Method(s) | Purpose |
| --- | --- | --- |
| **Save Isolation** | `ComputerSaveGameManager.Save<T>`, `Load<T>`, `GetUserPath` / `SAVE_PATH` | Isolate AP saves from vanilla `/GameSaves/` while sharing `/Settings/` |
| **Auto-Complete Guard** | `WorldMission.CheckMissionCompleteBasedUponRewards()`, `WorldMissionMuseum.HasAPlayerRecievedAllTheRewardsForThisMission()` | **Mandatory:** prevent early AP items from auto-completing quests or museum collections |
| **Reward Chokepoint** | `RewardClothesData.RewardLocal`, `RewardVehicleData.RewardLocal`, `RewardPetData.RewardLocal`, `RewardManager.ServerReward` | Intercept/suppress vanilla non-shop rewards (keyed by `RewardData.GetAssetid()`) |
| **Presents** | `PlayerControllerUnlocker.UnlockPresent(Guid)`, `Present.UnlockPresent_Rewards`, `PresentRewardDataScriptableObject.CheckUnlock` | Detect present checks; suppress per-present & milestone rewards |
| **Museum & Fishing** | `WorldMissionMuseum.SetFound(Transform, bool, Guid)`, `MissionMuseumCollectionData.DoUnlockCheck`, `WorldMissionFishing.IncrementCaughtCount` | Detect artifact/collection/fish checks |
| **Jobs** | `JobMission.OnClientJobCompleted(PlayerController)`, `JobMission.ServerJobCompleted(PlayerController)` | Detect job completions; optionally adjust/suppress payouts |
| **Quests & Stats** | `WorldMission.CompleteMission(bool)`, `WorldMissionCommon.SetVariable`, `PlayerControllerUnlocker.SetWobblyStat`, `AchievementManager.UnlockAchievement` | Detect mission completions, sub-steps, counter secrets, achievements |
| **Shops** | `ClothesShop.Buy`, `VehicleShop.Buy`, `BuyableHouse.Buy`, `PetShop.PurchasePet`, `SpaceCenterAstronautTrainingLicenseShop.Purchase` | Convert shop purchases into checks or gate purchases |
| **Access Gates** | `AllWobblySceneRequirements.IsAllRequirementsMetForScene`, `ClothingCustom.IsAllowedCustom`, `TelephoneBox.GetUnlockedVehicles`, `BuyableHouse.IsHouseOwner` | Gate Space travel, traversal outfit abilities, vehicle spawns, and houses behind AP items |
| **Currency** | `PlayerControllerEmployment.OnUpdateMoney` (and `SpacePlayerControllerEmployment.OnUpdateMoney`) | Grant/track Wobbly Island cash and Space Credits |
| **Lifecycle & DeathLink** | `UILoadingCanvas.OnLoadingScreenHide`, `FreemodeGamemode.OnSpawnedPlayerCharacter`, `PlayerCharacter.Kill`, `RagdollController.Knockout` | Detect gameplay ready; send/receive DeathLink |
