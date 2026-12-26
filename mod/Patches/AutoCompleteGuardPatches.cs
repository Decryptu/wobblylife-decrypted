using HarmonyLib;
using WobblyLifeDecrypted.Core;

namespace WobblyLifeDecrypted.Patches
{
    /// <summary>
    /// Prevents vanilla reward-ownership checks from auto-completing quests or museum
    /// collections when Archipelago grants a reward item early.
    /// </summary>
    internal static class AutoCompleteGuardPatches
    {
        [HarmonyPatch(typeof(WorldMission), "CheckMissionCompleteBasedUponRewards")]
        private static class WorldMissionAutoCompletePatch
        {
            private static bool Prefix()
            {
                return !ApSaveContext.IsActive;
            }
        }

        [HarmonyPatch(typeof(WorldMissionMuseum), "HasAPlayerRecievedAllTheRewardsForThisMission")]
        private static class MuseumAutoCompletePatch
        {
            private static bool Prefix(ref bool __result)
            {
                if (!ApSaveContext.IsActive)
                {
                    return true;
                }

                __result = false;
                return false;
            }
        }
    }
}
