using HarmonyLib;
using WobblyLifeDecrypted.Core;

namespace WobblyLifeDecrypted.Patches
{
    /// <summary>
    /// Suppresses vanilla non-shop RewardData unlocks (quests, presents, museum, fishing)
    /// during active Archipelago sessions so randomized checks do not double-grant vanilla rewards.
    /// </summary>
    internal static class RewardInterceptionPatches
    {
        private static bool ShouldSuppressVanillaReward()
        {
            return ApSaveContext.IsActive
                && Plugin.Instance?.Session?.IsConnected == true
                && !ItemGrantService.IsGrantingApItem;
        }

        [HarmonyPatch(typeof(RewardClothesData), nameof(RewardClothesData.RewardLocal))]
        private static class SuppressRewardClothesPatch
        {
            private static bool Prefix() => !ShouldSuppressVanillaReward();
        }

        [HarmonyPatch(typeof(RewardVehicleData), nameof(RewardVehicleData.RewardLocal))]
        private static class SuppressRewardVehiclePatch
        {
            private static bool Prefix() => !ShouldSuppressVanillaReward();
        }

        [HarmonyPatch(typeof(RewardPetData), nameof(RewardPetData.RewardLocal))]
        private static class SuppressRewardPetPatch
        {
            private static bool Prefix() => !ShouldSuppressVanillaReward();
        }

        [HarmonyPatch(typeof(Present), "UnlockPresent_Rewards")]
        private static class SuppressPresentDirectRewardsPatch
        {
            private static bool Prefix() => !ShouldSuppressVanillaReward();
        }

        [HarmonyPatch(typeof(PresentRewardDataScriptableObject), nameof(PresentRewardDataScriptableObject.CheckUnlock))]
        private static class SuppressPresentMilestoneRewardsPatch
        {
            private static bool Prefix() => !ShouldSuppressVanillaReward();
        }
    }
}
