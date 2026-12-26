using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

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

        // Verified BuyableHouse GUIDs from data/world_catalog.json
        private static readonly Dictionary<long, (string SceneName, Guid HouseGuid, bool IsMansion)> HouseDeeds =
            new Dictionary<long, (string, Guid, bool)>
            {
                [IdSpace.DeedCozyApartment] = ("WobblyIsland", new Guid("b772e6c4-e169-491e-befa-484d4f1f62e7"), false),
                [IdSpace.DeedMountainCabin] = ("WobblyIsland", new Guid("5cdd6eff-5406-402b-b7e0-a26bb62199e3"), false),
                [IdSpace.DeedBeachHouse] = ("WobblyIsland", new Guid("9d0dfc43-668d-45b8-9cad-1954167cb5b8"), false),
                [IdSpace.DeedIslandMansion] = ("WobblyIsland", new Guid("45150353-0ad8-4ae5-a4a1-286cbf943eae"), true),
                [IdSpace.DeedSpaceHotelSuite] = ("Space", new Guid("b33e9efe-9315-48f8-8e26-4ad287968a47"), false),
                [IdSpace.DeedSpaceMansion] = ("Space", new Guid("a7fbdc13-0591-4012-b60c-163c52fb0d31"), true),
            };

        // Verified PetAssetReference GUIDs from data/world_catalog.json
        private static readonly Dictionary<long, Guid> PetUnlocks = new Dictionary<long, Guid>
        {
            [IdSpace.PetGhost] = new Guid("8fa92079-f006-4997-aba3-7fad5a838d1b"),
            [IdSpace.PetFrog] = new Guid("456a045e-09ca-4e19-aebf-a5fe50298f53"),
            [IdSpace.PetDino] = new Guid("1c0e9c5d-44f6-42cd-abb6-b15e84ca9473"),
            [IdSpace.PetBee] = new Guid("15d5e1e1-2286-49ce-bb7e-294ab6a42180"),
            [IdSpace.PetNinja] = new Guid("9c84f9db-bdf4-4491-9025-5740a03d208f"),
            [IdSpace.PetToxicWasteMonster] = new Guid("a5aa1c42-9b2a-46e2-b070-a04d269524fa"),
            [IdSpace.PetRobotButler] = new Guid("f8b22ee1-f950-4d92-9a29-b60fd79a338b"),
            [IdSpace.PetCopterBot] = new Guid("f7167669-a432-46b3-a117-ea315de99d47"),
            [IdSpace.PetVoidCrystal] = new Guid("9fea066a-c0de-4d39-a56f-e3638d252673"),
        };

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
            if (HouseDeeds.TryGetValue(ev.ItemId, out var deed))
            {
                GrantHouseDeed(controller, deed.SceneName, deed.HouseGuid, deed.IsMansion);
                return;
            }

            if (PetUnlocks.TryGetValue(ev.ItemId, out var petGuid))
            {
                GrantPet(controller, petGuid);
                return;
            }

            switch (ev.ItemId)
            {
                case IdSpace.SpaceLicense:
                    ApSaveContext.State.HasSpaceLicense = true;
                    break;

                // Traversal abilities & vehicle licenses (enforced in AccessGatePatches)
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
                case IdSpace.HelicopterLicense:
                case IdSpace.PlaneLicense:
                case IdSpace.SpeedboatLicense:
                case IdSpace.UfoLicense:
                case IdSpace.SpaceshipLicense:
                case IdSpace.AsteroidRoverLicense:
                    ApSaveContext.State.UnlockedAbilities.Add(ev.ItemName);
                    break;

                // Consumable currency, random unlocks, & traps only apply for strictly new indices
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
                case IdSpace.RandomOutfitPiece:
                    if (isNew) GrantRandomClothing(controller);
                    break;
                case IdSpace.RandomVehicleUnlock:
                    if (isNew) GrantMoney(controller, 350);
                    break;

                case IdSpace.TrapRagdoll:
                case IdSpace.TrapTinyWobbly:
                case IdSpace.TrapGravityFlip:
                    if (isNew) ApplyRagdollTrap(controller);
                    break;
                case IdSpace.TrapTaxAudit:
                    if (isNew) ApplyTaxAuditTrap(controller);
                    break;
            }
        }

        private void GrantHouseDeed(PlayerController controller, string sceneName, Guid houseGuid, bool isMansion)
        {
            if (isMansion)
            {
                ApSaveContext.State.OwnsMansion = true;
                _session.EvaluateGoalProgress();
            }

            var unlocker = controller.GetPlayerControllerUnlocker();
            var activeScene = SceneManager.GetActiveScene();
            if (unlocker != null && string.Equals(activeScene.name, sceneName, StringComparison.OrdinalIgnoreCase))
            {
                unlocker.UnlockHouse(activeScene, houseGuid);
                return;
            }

            // Persist into HousesData for the target scene even if received while in another world
            var housesData = SaveGameManager.Instance.GetLastSelectedPlayerPersistentData()?.HousesData;
            if (housesData?.worldHouses != null)
            {
                var worldEntry = housesData.worldHouses.Find(x => x.GetSceneName() == sceneName);
                if (worldEntry == null)
                {
                    worldEntry = new PlayerWorldHousesData(sceneName);
                    housesData.worldHouses.Add(worldEntry);
                }
                worldEntry.AddHouse(houseGuid);
            }
        }

        private static void GrantPet(PlayerController controller, Guid petGuid)
        {
            if (!UnitySingleton<PetManager>.InstanceExists)
            {
                return;
            }

            var petRef = UnitySingleton<PetManager>.Instance.GetPetPrefab(petGuid);
            var unlocker = controller.GetPlayerControllerUnlocker();
            if (petRef != null && unlocker != null)
            {
                unlocker.UnlockPet(petRef.prefab);
            }
        }

        private void GrantRandomClothing(PlayerController controller)
        {
            if (!UnitySingleton<ClothingManager>.InstanceExists)
            {
                return;
            }

            var unlocker = controller.GetPlayerControllerUnlocker();
            var all = UnitySingleton<ClothingManager>.Instance.GetAllClothingReferences();
            if (unlocker == null || all == null || all.Length == 0)
            {
                return;
            }

            var chosen = all[_rng.Next(all.Length)];
            if (chosen != null)
            {
                unlocker.UnlockClothing(this, chosen);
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
