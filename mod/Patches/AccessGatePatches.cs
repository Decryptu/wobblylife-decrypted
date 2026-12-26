using System;
using System.Collections.Generic;
using HarmonyLib;
using WobblyLifeDecrypted.Core;

namespace WobblyLifeDecrypted.Patches
{
    /// <summary>
    /// Enforces Archipelago progression gates (Space License, traversal ClothingCustom abilities, and optional vehicle categories).
    /// </summary>
    internal static class AccessGatePatches
    {
        private static readonly Dictionary<string, string> GatedClothingAbilities =
            new Dictionary<string, string>
            {
                ["ClothingJetpack"] = "Jetpack",
                ["ClothingPropellaHat"] = "Propeller Hat",
                ["ClothingParachute"] = "Parachute",
                ["ClothingMoonBoots"] = "Moon Boots",
                ["ClothingCloudPack"] = "Cloud Pack",
                ["ClothingLightHat"] = "Headlamp",
                ["ClothingWizardMagicCape"] = "Wizard Magic Cape",
                ["ClothingAncientTrialHat"] = "Ancient Trial Hat",
                ["ClothingWeatherDataHat"] = "Weather Data Hat",
                ["SpaceClothingRobotFlight"] = "Robot Flight Suit",
                ["SpaceClothingAlienGravitySuit"] = "Alien Gravity Suit",
                ["SpaceClothingMiningBossDrill"] = "Mining Drill Suit",
            };

        private static readonly Dictionary<Guid, string> GatedVehicleGuids =
            new Dictionary<Guid, string>
            {
                [new Guid("ae817284-a7c1-4bb2-a9c3-f11c06cfee7c")] = "Helicopter License",
                [new Guid("b8fd9c41-e921-45b1-9948-75c344f5c322")] = "Plane License",
                [new Guid("3cdb94f4-3103-4195-9371-515f8754ec72")] = "Speedboat License",
                [new Guid("f0f17d03-ac72-47df-9b05-4cc5536d9438")] = "UFO License",
                [new Guid("0530d82c-0b9e-41c2-859f-d7313cafbb3d")] = "Spaceship License",
                [new Guid("f8a06400-f73a-4479-892f-ae767cb1eba9")] = "Asteroid Rover License",
            };

        private static string GetRequiredVehicleLicense(VehicleAssetReference vehicleRef)
        {
            if (vehicleRef == null)
            {
                return null;
            }

            if (GatedVehicleGuids.TryGetValue(vehicleRef.vehicleGuid, out string exactLicense))
            {
                return exactLicense;
            }

            return null;
        }

        [HarmonyPatch(typeof(AllWobblySceneRequirements), nameof(AllWobblySceneRequirements.IsAllRequirementsMetForScene))]
        private static class SpaceLicenseGatePatch
        {
            private static void Postfix(LoadScene loadScene, ref WobblySceneTransitionReason __result)
            {
                if (!ApSaveContext.IsActive || Plugin.Instance?.Session?.IsConnected != true)
                {
                    return;
                }

                if (loadScene != LoadScene.Space || __result == null)
                {
                    return;
                }

                if (!Plugin.Instance.Session.SlotConfig.IncludeSpace)
                {
                    return;
                }

                __result.result = ApSaveContext.State.HasSpaceLicense
                    ? WobblySceneTransitionResultType.Accepted
                    : WobblySceneTransitionResultType.Declined;
            }
        }

        [HarmonyPatch(typeof(ClothingCustom), nameof(ClothingCustom.IsAllowedCustom))]
        private static class ClothingAbilityGatePatch
        {
            private static void Postfix(ClothingCustom __instance, ref bool __result)
            {
                if (!__result || __instance == null || !ApSaveContext.IsActive || Plugin.Instance?.Session?.IsConnected != true)
                {
                    return;
                }

                string typeName = __instance.GetType().Name;
                if (GatedClothingAbilities.TryGetValue(typeName, out string requiredAbility)
                    && !ApSaveContext.State.UnlockedAbilities.Contains(requiredAbility))
                {
                    __result = false;
                }
            }
        }

        [HarmonyPatch(typeof(TelephoneBox), nameof(TelephoneBox.GetUnlockedVehicles))]
        private static class TelephoneBoxVehicleGatePatch
        {
            private static void Postfix(ref List<VehicleAssetReference> __result)
            {
                if (__result == null || __result.Count == 0 || !ApSaveContext.IsActive)
                {
                    return;
                }

                var session = Plugin.Instance?.Session;
                if (session == null || !session.IsConnected || !session.SlotConfig.GateVehicles)
                {
                    return;
                }

                __result.RemoveAll(v =>
                {
                    string req = GetRequiredVehicleLicense(v);
                    return req != null && !ApSaveContext.State.UnlockedVehicleLicenses.Contains(req);
                });
            }
        }
    }
}
