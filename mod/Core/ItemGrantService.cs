using System;
using System.Collections.Generic;
using UnityEngine;

namespace WobblyLifeDecrypted.Core
{
    /// <summary>
    /// Applies received Archipelago items and DeathLinks safely on the Unity main thread
    /// once the player is loaded into active gameplay.
    /// </summary>
    public sealed class ItemGrantService
    {
        private readonly ApSessionManager _session;
        private readonly System.Random _rng = new System.Random();

        internal static bool SuppressOutgoingDeathLink { get; private set; }

        public ItemGrantService(ApSessionManager session)
        {
            _session = session;
        }

        public void Tick()
        {
            if (!_session.IsConnected || !ApSaveContext.IsActive)
            {
                return;
            }

            if (!IsGameplayReady(out var controller, out var character))
            {
                return;
            }

            // Grant starting cash once per isolated AP save
            if (!ApSaveContext.State.StartingCashGranted && _session.SlotConfig.StartingCash > 0)
            {
                GrantMoney(controller, _session.SlotConfig.StartingCash);
                ApSaveContext.State.StartingCashGranted = true;
                ApSaveContext.SaveSidecar();
            }

            // Process queued AP items
            while (_session.TryDequeuePendingGrant(out var ev))
            {
                bool isNew = ev.Index >= ApSaveContext.State.LastReceivedIndex;
                ApplyItem(controller, ev, isNew);
                if (isNew)
                {
                    ApSaveContext.State.LastReceivedIndex = ev.Index + 1;
                    ApSaveContext.SaveSidecar();
                    _session.PushToast(
                        $"Received: {ev.ItemName} (from {ev.SenderName})",
                        ApSessionManager.ColorForFlags(ev.Flags)
                    );
                }
            }

            // Process queued DeathLinks
            if (_session.TryDequeuePendingDeathLink(out var dl))
            {
                ApplyIncomingDeathLink(character, dl.Source, dl.Cause);
            }
        }

        public static bool IsGameplayReady(out PlayerController controller, out PlayerCharacter character)
        {
            controller = null;
            character = null;

            if (!GameInstance.InstanceExists || !SaveGameManager.InstanceExists)
            {
                return false;
            }

            var scene = GameInstance.Instance.GetActiveLoadScene();
            if (scene != LoadScene.WobblyIsland && scene != LoadScene.Space)
            {
                return false;
            }

            if (!SaveGameManager.Instance.HasLoadedActiveSlot())
            {
                return false;
            }

            if (UnitySingleton<UILoadingCanvas>.InstanceExists && UnitySingleton<UILoadingCanvas>.Instance.IsShowingLoading())
            {
                return false;
            }

            controller = GameInstance.Instance.GetFirstLocalPlayerController();
            if (controller == null)
            {
                return false;
            }

            character = controller.GetPlayerCharacter();
            return character != null;
        }

        private void ApplyItem(PlayerController controller, ReceivedItemEvent ev, bool isNew)
        {
            switch (ev.ItemId)
            {
                case IdSpace.SpaceLicense:
                    ApSaveContext.State.HasSpaceLicense = true;
                    break;

                // Traversal abilities (tracked persistently in UnlockedAbilities for AccessGatePatches)
                case IdSpace.Jetpack:
                case IdSpace.PropellerHat:
                case IdSpace.Parachute:
                case IdSpace.MoonBoots:
                case IdSpace.CloudPack:
                case IdSpace.Headlamp:
                case IdSpace.WizardMagicCape:
                case IdSpace.AncientTrialHat:
                case IdSpace.WeatherDataHat:
                case IdSpace.RobotFlightSuit:
                case IdSpace.AlienGravitySuit:
                case IdSpace.MiningDrillSuit:
                    ApSaveContext.State.UnlockedAbilities.Add(ev.ItemName);
                    break;

                case IdSpace.HelicopterLicense:
                case IdSpace.PlaneLicense:
                case IdSpace.SpeedboatLicense:
                case IdSpace.UfoLicense:
                case IdSpace.SpaceshipLicense:
                case IdSpace.AsteroidRoverLicense:
                    ApSaveContext.State.UnlockedAbilities.Add(ev.ItemName);
                    break;

                case IdSpace.DeedIslandMansion:
                case IdSpace.DeedSpaceMansion:
                    ApSaveContext.State.OwnsMansion = true;
                    _session.EvaluateGoalProgress();
                    break;

                // Consumable currency & traps only apply for strictly new item indices
                case IdSpace.Cash100:
                    if (isNew) GrantMoney(controller, 100);
                    break;
                case IdSpace.Cash250:
                    if (isNew) GrantMoney(controller, 250);
                    break;
                case IdSpace.Cash500:
                    if (isNew) GrantMoney(controller, 500);
                    break;
                case IdSpace.Cash1000:
                    if (isNew) GrantMoney(controller, 1000);
                    break;
                case IdSpace.SpaceCredits200:
                    if (isNew) GrantSpaceCredits(controller, 200);
                    break;
                case IdSpace.SpaceCredits500:
                    if (isNew) GrantSpaceCredits(controller, 500);
                    break;

                case IdSpace.TrapRagdoll:
                    if (isNew) ApplyRagdollTrap(controller);
                    break;
                case IdSpace.TrapTaxAudit:
                    if (isNew) ApplyTaxAuditTrap(controller);
                    break;
                case IdSpace.TrapTinyWobbly:
                case IdSpace.TrapGravityFlip:
                    if (isNew) ApplyRagdollTrap(controller);
                    break;
            }
        }

        private static void GrantMoney(PlayerController controller, int amount)
        {
            var employment = controller.GetPlayerControllerEmployment();
            if (employment != null)
            {
                employment.UpdateMoney(amount);
            }
        }

        private static void GrantSpaceCredits(PlayerController controller, int amount)
        {
            var employment = controller.GetPlayerControllerEmployment();
            if (employment is SpacePlayerControllerEmployment)
            {
                employment.UpdateMoney(amount);
                return;
            }

            // If currently on Wobbly Island, credit SaveSpacePlayer (internal in Space.dll) via ExternalData.
            var persistent = SaveGameManager.Instance.GetLastSelectedPlayerPersistentData();
            if (persistent?.ExternalData == null)
            {
                return;
            }

            var spaceType = HarmonyLib.AccessTools.TypeByName("SaveSpacePlayer");
            if (spaceType == null)
            {
                return;
            }

            var getData = typeof(PlayerExternalData).GetMethod("GetData", new[] { typeof(string) });
            var closedGetData = getData?.MakeGenericMethod(spaceType);
            object spaceData = closedGetData?.Invoke(persistent.ExternalData, new object[] { "6b31dacc-6295-467a-a1df-4b3ccff9537f" });
            var moneyField = spaceType.GetField("money");
            if (spaceData != null && moneyField != null)
            {
                int current = (int)moneyField.GetValue(spaceData);
                moneyField.SetValue(spaceData, Math.Max(0, current + amount));
            }
        }

        private static void ApplyRagdollTrap(PlayerController controller)
        {
            var character = controller.GetPlayerCharacter();
            var ragdoll = character?.GetRagdollController();
            ragdoll?.Knockout();
        }

        private static void ApplyTaxAuditTrap(PlayerController controller)
        {
            var employment = controller.GetPlayerControllerEmployment();
            if (employment == null)
            {
                return;
            }
            int current = employment.GetLocalMoney();
            int deduction = Math.Min(current, Math.Max(25, current / 10));
            if (deduction > 0)
            {
                employment.UpdateMoney(-deduction);
            }
        }

        private void ApplyIncomingDeathLink(PlayerCharacter character, string source, string cause)
        {
            string msg = string.IsNullOrWhiteSpace(cause)
                ? $"DeathLink from {source}!"
                : $"DeathLink from {source}: {cause}";
            _session.PushToast(msg, new Color(1f, 0.35f, 0.35f), 6f);

            SuppressOutgoingDeathLink = true;
            try
            {
                if (_session.SlotConfig.DeathLinkMode == "knockout")
                {
                    character.GetRagdollController()?.Knockout();
                }
                else
                {
                    character.Kill(0f);
                }
            }
            finally
            {
                SuppressOutgoingDeathLink = false;
            }
        }
    }
}
