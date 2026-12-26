using HarmonyLib;
using WobblyLifeDecrypted.Core;

namespace WobblyLifeDecrypted.Patches
{
    /// <summary>
    /// Enforces Archipelago progression gates (e.g., Space License for LoadScene.Space).
    /// </summary>
    internal static class AccessGatePatches
    {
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
    }
}
