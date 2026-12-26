# Wobbly Life Decrypted — Setup Guide

## Requirements

- *Wobbly Life* (Steam Windows 64-bit, Unity Mono)
- BepInEx 5 x64 installed in your *Wobbly Life* directory
- Archipelago `0.6.8` or newer
- `wobbly_life.apworld` and the `WobblyLifeDecrypted` BepInEx plugin

## Installing the World

1. Copy `wobbly_life.apworld` into your Archipelago `custom_worlds/` folder.
2. Generate a player YAML (or start from one of the included presets in `apworld/presets/`).
3. Generate and host your multiworld seed as usual.

## Save Safety

Archipelago runs use a dedicated per-seed save directory (`<SteamId>_Archipelago/<slotKey>/`) and never overwrite or rotate your vanilla *Wobbly Life* saves or backups.
