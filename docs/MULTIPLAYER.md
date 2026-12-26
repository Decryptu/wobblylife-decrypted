# Multiplayer & Co-Op Behavior (M3.4)

This document summarizes how **Wobbly Life Decrypted** behaves across *Wobbly Life*'s three `HawkNetworking` session modes (verified from `Game.dll` in M1.1).

## 1. Single-Player (`OfflineMode`) — Primary Supported Mode

- `WobblyNetworkManager.OfflineMode` sets `IsServer() == true`, `IsOwner() == true`, and `IsLocal() == true` simultaneously.
- All progression hooks (presents, museum artifacts/collections, jobs, quests, houses, Void Boss), item grants (cash, Space Credits, deeds, pets, outfits), Space License gating, and DeathLink run locally with full authority.
- **Recommended mode** for solo Archipelago seeds and standard multiworld play (where each player plays in their own Archipelago slot).

## 2. Local Split-Screen Co-Op (`LocalPlayerManager`)

- Multiple local `PlayerController`s (`localPlayerid` `0..3`) share the same machine and isolated AP save directory.
- Hooks filter on `playerController.IsLocal()` so checks completed by any local split-screen player count toward the shared Archipelago slot.
- Item grants (`ItemGrantService`) apply to the primary local player (`GetFirstLocalPlayerController()`), and world-level unlocks (`Space License`, `UnlockedAbilities`, `MissionData`) apply to the shared isolated save.

## 3. Online Multiplayer (`SteamP2PNetworkManager`)

Because *Wobbly Life* splits authority between the host and individual clients:
- **Host-authoritative:** Physics, jobs (`JobMission`), bank deposits (`Bank`), house purchases (`BuyableHouse`), and Space scene transitions (`WobblySceneTransition`).
- **Client-local:** `SaveMissionData` (quests & museum), `WardrobeData`, `VehiclesData`, `PetData`, `presentsUnlocked`, and `AllWobblySceneRequirements`.
- **Co-op limitation:** In online multiplayer, every connected peer must pass `AllWobblySceneRequirements` before the host will transition to `LoadScene.Space`. If two players join the same online lobby for shared-slot co-op, both players should install the mod and connect to the same Archipelago slot (or play separate slots in their own `OfflineMode` worlds).
