using System.Collections.Generic;
using HarmonyLib;
using WobblyLifeDecrypted.Core;

namespace WobblyLifeDecrypted.Patches
{
    /// <summary>
    /// Enforces Archipelago progression gates (Space License and traversal ClothingCustom abilities).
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
    }
}
