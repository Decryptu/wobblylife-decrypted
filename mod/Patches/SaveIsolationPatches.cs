using HarmonyLib;
using WobblyLifeDecrypted.Core;

namespace WobblyLifeDecrypted.Patches
{
    [HarmonyPatch(typeof(ComputerSaveGameManager))]
    internal static class SaveIsolationPatches
    {
        [HarmonyPostfix]
        [HarmonyPatch(nameof(ComputerSaveGameManager.GetUserPath))]
        private static void GetUserPath_Postfix(ref string __result)
        {
            if (ApSaveContext.IsActive && !string.IsNullOrEmpty(ApSaveContext.SlotKey))
            {
                __result = ApSaveContext.GetIsolatedUserPath();
            }
        }

        [HarmonyPrefix]
        [HarmonyPatch("ConvertOldSaveSystemToSlotSystem")]
        private static bool ConvertOldSaveSystemToSlotSystem_Prefix()
        {
            // Never attempt legacy pre-slot migration inside an isolated AP save folder.
            return !ApSaveContext.IsActive;
        }
    }
}
