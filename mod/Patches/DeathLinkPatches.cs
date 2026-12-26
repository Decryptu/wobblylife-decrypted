using HarmonyLib;
using WobblyLifeDecrypted.Core;

namespace WobblyLifeDecrypted.Patches
{
    internal static class DeathLinkPatches
    {
        [HarmonyPatch(typeof(PlayerCharacter), nameof(PlayerCharacter.Kill))]
        private static class PlayerKillPatch
        {
            private static void Postfix(PlayerCharacter __instance)
            {
                if (__instance == null || ItemGrantService.SuppressOutgoingDeathLink)
                {
                    return;
                }

                if (!ApSaveContext.IsActive || Plugin.Instance?.Session?.IsConnected != true)
                {
                    return;
                }

                var controller = __instance.GetPlayerController();
                if (controller == null || !controller.IsLocal())
                {
                    return;
                }

                Plugin.Instance.Session.SendDeathLink($"{Plugin.Instance.Session.SlotName} wobbled too hard.");
            }
        }
    }
}
