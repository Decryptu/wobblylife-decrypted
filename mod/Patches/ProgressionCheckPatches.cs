using System;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using WobblyLifeDecrypted.Core;

namespace WobblyLifeDecrypted.Patches
{
    internal static class ProgressionCheckPatches
    {
        private static readonly int[] WobblyPresentMilestones = { 12, 30, 60, 90, 108, 120 };
        private static readonly int[] SpacePresentMilestones = { 10, 25, 38, 51 };

        // All $10,000+ mansion house GUIDs from data/world_catalog.json (used even when houses_mode != all).
        private static readonly System.Collections.Generic.HashSet<string> MansionHouseGuids =
            new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "45150353-0ad8-4ae5-a4a1-286cbf943eae", // IslandMansion_1 ($10,000)
                "aa2efdb7-6cf7-48a7-a342-91a56cc9ee37", // IslandMansion_2 ($10,000)
                "d7ae7378-472d-4a8a-99d5-67ca23a3c7f4", // CountryManorHouse_1 ($11,000)
                "a7fbdc13-0591-4012-b60c-163c52fb0d31", // Building_SpaceMansion ($10,000)
            };

        private static string GetCurrentWorldKey()
        {
            if (GameInstance.InstanceExists && GameInstance.Instance.GetActiveLoadScene() == LoadScene.Space)
            {
                return "space";
            }
            return "wobbly_island";
        }

        [HarmonyPatch(typeof(PlayerControllerUnlocker), nameof(PlayerControllerUnlocker.UnlockPresent), typeof(Guid))]
        private static class PresentUnlockPatch
        {
            private static void Postfix(Guid presentGUID)
            {
                if (!ApSaveContext.IsActive || Plugin.Instance?.Session?.IsConnected != true)
                {
                    return;
                }

                var session = Plugin.Instance.Session;
                string guidStr = presentGUID.ToString().ToLowerInvariant();
                session.SendLocationCheckByGuid(guidStr);

                // Track per-world present counts so Wobbly Island presents do not prematurely fire Space milestones
                string world = GetCurrentWorldKey();
                var worldSet = world == "space"
                    ? ApSaveContext.State.SpacePresents
                    : ApSaveContext.State.WobblyIslandPresents;
                if (worldSet.Add(guidStr))
                {
                    ApSaveContext.SaveSidecar();
                }

                int worldCollected = worldSet.Count;
                int[] thresholds = world == "space" ? SpacePresentMilestones : WobblyPresentMilestones;
                foreach (int threshold in thresholds)
                {
                    if (worldCollected >= threshold)
                    {
                        session.SendLocationCheckByGuid($"milestone:{world}:{threshold}");
                    }
                }

                session.EvaluateGoalProgress();
            }
        }

        [HarmonyPatch(typeof(WorldMissionMuseum), nameof(WorldMissionMuseum.SetFound), typeof(Transform), typeof(bool), typeof(Guid))]
        private static class MuseumArtifactFoundPatch
        {
            private static void Postfix(bool bFound, Guid guid, bool __result)
            {
                if (!__result || !bFound || !ApSaveContext.IsActive || Plugin.Instance?.Session?.IsConnected != true)
                {
                    return;
                }

                Plugin.Instance.Session.SendLocationCheckByGuid(guid.ToString());
            }
        }

        [HarmonyPatch(typeof(MissionMuseumCollectionData), nameof(MissionMuseumCollectionData.Unlock), typeof(MissionMuseumData))]
        private static class MuseumCollectionUnlockPatch
        {
            private static void Postfix(MissionMuseumCollectionData __instance)
            {
                if (__instance == null || !ApSaveContext.IsActive || Plugin.Instance?.Session?.IsConnected != true)
                {
                    return;
                }

                string world = GetCurrentWorldKey();
                string colName = __instance.gameObject.name;
                string colGuid = $"collection:{world}:{colName}";

                ApSaveContext.State.CompletedMuseumCollections.Add(colGuid);
                ApSaveContext.SaveSidecar();

                Plugin.Instance.Session.SendLocationCheckByGuid(colGuid, colName);
                Plugin.Instance.Session.EvaluateGoalProgress();
            }
        }

        [HarmonyPatch(typeof(JobMission), "OnClientJobCompleted")]
        private static class JobCompletedPatch
        {
            private static void Postfix(JobMission __instance, PlayerController playerController)
            {
                if (__instance == null || playerController == null || !playerController.IsLocal())
                {
                    return;
                }
                if (!ApSaveContext.IsActive || Plugin.Instance?.Session?.IsConnected != true)
                {
                    return;
                }

                var dispensor = __instance.GetJobDispensor();
                if (dispensor == null)
                {
                    return;
                }

                string dispensorGuid = dispensor.GetGUID().ToString().ToLowerInvariant();
                var session = Plugin.Instance.Session;
                // Record the canonical primary job GUID when aliased so unique job counts stay accurate
                string canonicalKey = session.SlotConfig.LocationsByGuid.TryGetValue(dispensorGuid, out var jobEntry)
                    ? jobEntry.Guid
                    : dispensorGuid;
                ApSaveContext.State.CompletedJobGuids.Add(canonicalKey);
                ApSaveContext.SaveSidecar();

                session.SendLocationCheckByGuid(dispensorGuid);
                session.EvaluateGoalProgress();
            }
        }

        [HarmonyPatch(typeof(WorldMission), nameof(WorldMission.CompleteMission))]
        private static class MissionCompletedPatch
        {
            private static void Postfix(WorldMission __instance, bool bPreviousCompleted)
            {
                if (bPreviousCompleted || __instance == null || !ApSaveContext.IsActive || Plugin.Instance?.Session?.IsConnected != true)
                {
                    return;
                }

                string guid = __instance.GetGuid().ToString();
                Plugin.Instance.Session.SendLocationCheckByGuid(guid);
            }
        }

        [HarmonyPatch(typeof(PlayerControllerUnlocker), nameof(PlayerControllerUnlocker.UnlockHouse), typeof(Scene), typeof(Guid))]
        private static class HouseUnlockedPatch
        {
            private static void Postfix(Guid houseGUID, bool __result)
            {
                if (!__result || !ApSaveContext.IsActive || Plugin.Instance?.Session?.IsConnected != true)
                {
                    return;
                }

                var session = Plugin.Instance.Session;
                string guidStr = houseGUID.ToString().ToLowerInvariant();
                if (!ItemGrantService.IsGrantingApItem)
                {
                    session.SendLocationCheckByGuid(guidStr);
                }

                bool isMansion = MansionHouseGuids.Contains(guidStr)
                    || (session.SlotConfig.LocationsByGuid.TryGetValue(guidStr, out var entry)
                        && int.TryParse(entry.Meta, out var cost)
                        && cost >= 10000);
                if (isMansion)
                {
                    ApSaveContext.State.OwnsMansion = true;
                    ApSaveContext.SaveSidecar();
                    session.EvaluateGoalProgress();
                }
            }
        }

        [HarmonyPatch(typeof(AchievementManager), nameof(AchievementManager.UnlockAchievement))]
        private static class AchievementUnlockPatch
        {
            private static void Postfix(WobblyAchievement achievement, PlayerController playerController)
            {
                if (playerController != null && !playerController.IsLocal())
                {
                    return;
                }
                if (!ApSaveContext.IsActive || Plugin.Instance?.Session?.IsConnected != true)
                {
                    return;
                }

                if (achievement == WobblyAchievement.SPACE_BEAT_VOID_BOSS)
                {
                    ApSaveContext.State.DefeatedVoidBoss = true;
                    ApSaveContext.SaveSidecar();
                    Plugin.Instance.Session.EvaluateGoalProgress();
                }
            }
        }

        [HarmonyPatch(typeof(WorldMissionFishing), nameof(WorldMissionFishing.IncrementCaughtCount))]
        private static class FishingCaughtPatch
        {
            private static void Postfix(string assetid, PlayerController playerController)
            {
                if (playerController != null && !playerController.IsLocal())
                {
                    return;
                }
                if (string.IsNullOrEmpty(assetid) || !ApSaveContext.IsActive || Plugin.Instance?.Session?.IsConnected != true)
                {
                    return;
                }
                if (!UnitySingleton<FishingSystem>.InstanceExists)
                {
                    return;
                }

                var areas = UnitySingleton<FishingSystem>.Instance.GetAllFishingArea();
                if (areas == null)
                {
                    return;
                }

                foreach (var area in areas)
                {
                    if (area == null) continue;
                    var catchables = area.GetAllCatchables();
                    if (catchables == null) continue;
                    foreach (var fish in catchables)
                    {
                        if (fish != null && string.Equals(fish.GetAssetid(), assetid, StringComparison.OrdinalIgnoreCase))
                        {
                            Plugin.Instance.Session.SendLocationCheckByGuid($"fish_area:{area.GetUniqueID()}");
                        }
                    }
                }
            }
        }

        [HarmonyPatch(typeof(PlayerControllerUnlocker), nameof(PlayerControllerUnlocker.SetWobblyStat))]
        private static class CounterSecretStatPatch
        {
            private static void Postfix(WobblyPlayerStat playerStat, ushort stat)
            {
                if (!ApSaveContext.IsActive || Plugin.Instance?.Session?.IsConnected != true)
                {
                    return;
                }

                var session = Plugin.Instance.Session;
                switch (playerStat)
                {
                    case WobblyPlayerStat.SnowmanDestroyed:
                        if (stat >= 10) session.SendLocationCheckByGuid("stat:SnowmanDestroyed:10");
                        break;
                    case WobblyPlayerStat.ToxicWasteBarrelsFed:
                        if (stat >= 25) session.SendLocationCheckByGuid("stat:ToxicWasteBarrelsFed:25");
                        if (stat >= 50) session.SendLocationCheckByGuid("stat:ToxicWasteBarrelsFed:50");
                        break;
                    case WobblyPlayerStat.CandyCanes:
                        if (stat >= 10) session.SendLocationCheckByGuid("stat:CandyCanes:10");
                        break;
                }
            }
        }

        [HarmonyPatch(typeof(ClothesShop), nameof(ClothesShop.Buy))]
        private static class ClothesShopBuyPatch
        {
            private static void Postfix(PlayerController playerController)
            {
                if (playerController != null && playerController.IsLocal() && ApSaveContext.IsActive && Plugin.Instance?.Session?.IsConnected == true)
                {
                    Plugin.Instance.Session.SendLocationCheckByGuid("shop:clothes");
                }
            }
        }

        [HarmonyPatch(typeof(VehicleShop), nameof(VehicleShop.Buy))]
        private static class VehicleShopBuyPatch
        {
            private static void Postfix(PlayerController playerController)
            {
                if (playerController != null && playerController.IsLocal() && ApSaveContext.IsActive && Plugin.Instance?.Session?.IsConnected == true)
                {
                    Plugin.Instance.Session.SendLocationCheckByGuid("shop:vehicle");
                }
            }
        }

        [HarmonyPatch(typeof(PetShop), nameof(PetShop.PurchasePet))]
        private static class PetShopBuyPatch
        {
            private static void Postfix(PlayerController playerController)
            {
                if (playerController != null && playerController.IsLocal() && ApSaveContext.IsActive && Plugin.Instance?.Session?.IsConnected == true)
                {
                    Plugin.Instance.Session.SendLocationCheckByGuid("shop:pet");
                }
            }
        }

        [HarmonyPatch(typeof(SpaceCenterAstronautTrainingLicenseShop), nameof(SpaceCenterAstronautTrainingLicenseShop.Purchase))]
        private static class AstronautLicenseBuyPatch
        {
            private static void Postfix(PlayerController controller)
            {
                if (controller != null && controller.IsLocal() && ApSaveContext.IsActive && Plugin.Instance?.Session?.IsConnected == true)
                {
                    Plugin.Instance.Session.SendLocationCheckByGuid("shop:astronaut_license");
                }
            }
        }
    }
}
