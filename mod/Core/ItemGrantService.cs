using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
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

        private float _tinyTrapEndTime;
        private PlayerCharacter _tinyTrapCharacter;
        private float _gravityTrapEndTime;
        private bool _gravityTrapActive;
        private Vector3 _savedGravity = new Vector3(0f, -9.81f, 0f);
        private float _lastInboundDeathLinkTime = -999f;

        internal static bool SuppressOutgoingDeathLink { get; private set; }
        internal static bool IsGrantingApItem { get; private set; }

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

        // Verified VehicleAssetReference GUIDs from data/world_catalog.json
        private static readonly Dictionary<long, Guid> VehicleLicenseUnlocks = new Dictionary<long, Guid>
        {
            [IdSpace.HelicopterLicense] = new Guid("ae817284-a7c1-4bb2-a9c3-f11c06cfee7c"),
            [IdSpace.PlaneLicense] = new Guid("b8fd9c41-e921-45b1-9948-75c344f5c322"),
            [IdSpace.SpeedboatLicense] = new Guid("3cdb94f4-3103-4195-9371-515f8754ec72"),
            [IdSpace.UfoLicense] = new Guid("f0f17d03-ac72-47df-9b05-4cc5536d9438"),
            [IdSpace.SpaceshipLicense] = new Guid("0530d82c-0b9e-41c2-859f-d7313cafbb3d"),
            [IdSpace.AsteroidRoverLicense] = new Guid("f8a06400-f73a-4479-892f-ae767cb1eba9"),
        };

        // Verified ClothingAssetReference GUIDs for all 12 traversal outfits from data/world_catalog.json
        private static readonly Dictionary<long, Guid[]> TraversalOutfitUnlocks = new Dictionary<long, Guid[]>
        {
            [IdSpace.Jetpack] = new[] { new Guid("37a8d222-e1cb-4a0e-94e0-63cb234e8023") }, // Shirt_Alien (ClothingJetpack)
            [IdSpace.PropellerHat] = new[] { new Guid("54d8f8a6-ff13-4fe3-bb89-3927f3659baf") },
            [IdSpace.Parachute] = new[] { new Guid("4c4581da-ade8-498d-ab55-07ebd1ffde73") },
            [IdSpace.MoonBoots] = new[] { new Guid("d52a4849-630a-4442-9a29-8b5d7ea59ef4") },
            [IdSpace.CloudPack] = new[] { new Guid("d8a0e99a-f33d-48e6-a43d-0e09873daee0") },
            [IdSpace.Headlamp] = new[] { new Guid("b8bf0df3-850f-4f45-abbb-8d8d21225fb3") },
            [IdSpace.WizardMagicCape] = new[] { new Guid("4e11d509-6c6f-414b-8d36-09eff4ef6068") },
            [IdSpace.AncientTrialHat] = new[] { new Guid("e3fb17ff-d839-429d-beae-43dc44cd454d") },
            [IdSpace.WeatherDataHat] = new[] { new Guid("ab083962-03d3-4c5c-9786-43cf00eef7a0") }, // Hat_Data (ClothingWeatherDataHat)
            [IdSpace.RobotFlightSuit] = new[]
            {
                new Guid("93ea09ce-bd34-4d2f-a8ae-b96efae41e4e"),
                new Guid("c3d1d6fd-15af-4b5d-8a67-80773b96c91b"),
                new Guid("89545d11-d794-40a2-8ca3-89c2fc52cc12"),
            },
            [IdSpace.AlienGravitySuit] = new[]
            {
                new Guid("60f1ce47-ff28-4656-a8a8-ae648149bdb3"),
                new Guid("01943f00-e10f-4c1d-b874-53be97975169"),
                new Guid("5405b825-a02f-493d-85d3-d62412301ad7"),
            },
            [IdSpace.MiningDrillSuit] = new[]
            {
                new Guid("60b1d92a-1f76-4ac6-ab49-a9b0e4d3642b"),
                new Guid("f6f3be71-17ec-4f71-892b-1f8a3b6fda44"),
                new Guid("6abf1d08-92de-45eb-85b5-bec90b7ccf73"),
            },
        };

        private static readonly FieldInfo VehicleRefsListField =
            AccessTools.Field(typeof(VehicleManager), "allVehiclesAssetReferences");

        public ItemGrantService(ApSessionManager session)
        {
            _session = session;
        }

        public void Tick()
        {
            TickActiveTraps();

            if (!_session.IsConnected || !ApSaveContext.IsActive)
            {
                return;
            }

            if (!IsGameplayReady(out var controller, out var character))
            {
                return;
            }

            // Publish live player position to AP DataStorage for the web Live Map
            string activeWorld = GameInstance.Instance.GetActiveLoadScene() == LoadScene.Space
                ? "space"
                : "wobbly_island";
            _session.PublishPlayerPosition(activeWorld, character.GetPlayerPosition());

            // Grant starting cash once per isolated AP save
            if (!ApSaveContext.State.StartingCashGranted && _session.SlotConfig.StartingCash > 0)
            {
                GrantMoney(controller, _session.SlotConfig.StartingCash);
                ApSaveContext.State.StartingCashGranted = true;
                ApSaveContext.SaveSidecar();
            }

            // Process queued AP items (batching bulk offline/replay arrivals so toasts don't flood)
            var newlyReceived = new List<ReceivedItemEvent>();
            while (_session.TryDequeuePendingGrant(out var ev))
            {
                bool isNew = ev.Index >= ApSaveContext.State.LastReceivedIndex;
                IsGrantingApItem = true;
                try
                {
                    ApplyItem(controller, ev, isNew);
                }
                finally
                {
                    IsGrantingApItem = false;
                }

                if (isNew)
                {
                    ApSaveContext.State.LastReceivedIndex = ev.Index + 1;
                    newlyReceived.Add(ev);
                }
            }

            if (newlyReceived.Count > 0)
            {
                ApSaveContext.SaveSidecar();
                if (newlyReceived.Count > 3 && newlyReceived.TrueForAll(x => x.IsInitialReplay))
                {
                    _session.PushToast(
                        $"Received {newlyReceived.Count} items while away — check Chat!",
                        new Color(0.95f, 0.78f, 0.35f),
                        playCue: true
                    );
                }
                else
                {
                    foreach (var ev in newlyReceived)
                    {
                        bool isNotable = (ev.Flags & (Archipelago.MultiClient.Net.Enums.ItemFlags.Advancement
                            | Archipelago.MultiClient.Net.Enums.ItemFlags.NeverExclude
                            | Archipelago.MultiClient.Net.Enums.ItemFlags.Trap)) != 0;
                        _session.PushToast(
                            ApMessageFormatter.FormatReceivedToast(ev.ItemName, ev.SenderName, ev.SenderSlot, ev.OwnSlot),
                            ApSessionManager.ColorForFlags(ev.Flags),
                            playCue: isNotable
                        );
                    }
                }
            }

            // Process queued DeathLinks (with 5s inbound debounce to prevent death loops)
            if (_session.TryDequeuePendingDeathLink(out var dl))
            {
                if (Time.unscaledTime - _lastInboundDeathLinkTime >= 5f)
                {
                    _lastInboundDeathLinkTime = Time.unscaledTime;
                    ApplyIncomingDeathLink(character, dl.Source, dl.Cause);
                }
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

            if (VehicleLicenseUnlocks.TryGetValue(ev.ItemId, out var vehicleGuid))
            {
                ApSaveContext.State.UnlockedAbilities.Add(ev.ItemName);
                ApSaveContext.State.UnlockedVehicleLicenses.Add(ev.ItemName);
                GrantVehicleByGuid(controller, vehicleGuid);
                return;
            }

            if (TraversalOutfitUnlocks.TryGetValue(ev.ItemId, out var outfitGuids))
            {
                ApSaveContext.State.UnlockedAbilities.Add(ev.ItemName);
                GrantClothingByGuids(controller, outfitGuids);
                return;
            }

            switch (ev.ItemId)
            {
                case IdSpace.SpaceLicense:
                    ApSaveContext.State.HasSpaceLicense = true;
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
                    if (isNew) GrantRandomVehicle(controller);
                    break;

                case IdSpace.TrapRagdoll:
                    if (isNew) ApplyRagdollTrap(controller);
                    break;
                case IdSpace.TrapTinyWobbly:
                    if (isNew) ApplyTinyWobblyTrap(controller);
                    break;
                case IdSpace.TrapGravityFlip:
                    if (isNew) ApplyGravityFlipTrap();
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

        private void GrantClothingByGuids(PlayerController controller, Guid[] guids)
        {
            if (!UnitySingleton<ClothingManager>.InstanceExists)
            {
                return;
            }

            var unlocker = controller.GetPlayerControllerUnlocker();
            if (unlocker == null)
            {
                return;
            }

            foreach (var guid in guids)
            {
                var clothRef = UnitySingleton<ClothingManager>.Instance.GetClothingReference(guid);
                if (clothRef != null)
                {
                    unlocker.UnlockClothing(this, clothRef);
                }
            }
        }

        private static void GrantVehicleByGuid(PlayerController controller, Guid vehicleGuid)
        {
            if (!UnitySingleton<VehicleManager>.InstanceExists)
            {
                return;
            }

            var unlocker = controller.GetPlayerControllerUnlocker();
            var vehRef = UnitySingleton<VehicleManager>.Instance.GetVehicleReference(vehicleGuid);
            if (unlocker != null && vehRef != null)
            {
                unlocker.UnlockVehicle(vehRef);
            }
        }

        private void GrantRandomClothing(PlayerController controller)
        {
            if (!UnitySingleton<ClothingManager>.InstanceExists)
            {
                GrantMoney(controller, 200);
                return;
            }

            var unlocker = controller.GetPlayerControllerUnlocker();
            var all = UnitySingleton<ClothingManager>.Instance.GetAllClothingReferences();
            if (unlocker == null || all == null || all.Length == 0)
            {
                GrantMoney(controller, 200);
                return;
            }

            var candidates = new List<ClothingAssetReference>();
            foreach (var cloth in all)
            {
                if (cloth != null && !unlocker.IsClothingUnlocked(cloth))
                {
                    candidates.Add(cloth);
                }
            }

            if (candidates.Count == 0)
            {
                GrantMoney(controller, 200);
                return;
            }

            unlocker.UnlockClothing(this, candidates[_rng.Next(candidates.Count)]);
        }

        private void GrantRandomVehicle(PlayerController controller)
        {
            if (!UnitySingleton<VehicleManager>.InstanceExists)
            {
                GrantMoney(controller, 350);
                return;
            }

            var unlocker = controller.GetPlayerControllerUnlocker();
            if (unlocker == null)
            {
                return;
            }

            var groups = VehicleRefsListField?.GetValue(UnitySingleton<VehicleManager>.Instance) as List<AllVehiclesAssetReferences>;
            if (groups == null || groups.Count == 0)
            {
                GrantMoney(controller, 350);
                return;
            }

            var candidates = new List<VehicleAssetReference>();
            foreach (var group in groups)
            {
                if (group == null) continue;
                var refs = group.GetAllVehicleReferences();
                if (refs == null) continue;
                foreach (var vr in refs)
                {
                    if (vr != null && !unlocker.IsVehicleUnlocked(vr.vehicleGuid))
                    {
                        candidates.Add(vr);
                    }
                }
            }

            if (candidates.Count == 0)
            {
                GrantMoney(controller, 350);
                return;
            }

            unlocker.UnlockVehicle(candidates[_rng.Next(candidates.Count)]);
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

            var spaceType = AccessTools.TypeByName("SaveSpacePlayer");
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

        private void ApplyTinyWobblyTrap(PlayerController controller)
        {
            var character = controller.GetPlayerCharacter();
            if (character == null)
            {
                return;
            }
            _tinyTrapCharacter = character;
            character.transform.localScale = Vector3.one * 0.45f;
            _tinyTrapEndTime = Time.unscaledTime + 15f;
            _session.PushToast("Tiny Wobbly Trap! (15s)", new Color(1f, 0.5f, 0.45f));
        }

        private void ApplyGravityFlipTrap()
        {
            if (!_gravityTrapActive)
            {
                _savedGravity = Physics.gravity;
                _gravityTrapActive = true;
            }
            Physics.gravity = new Vector3(0f, -2.5f, 0f);
            _gravityTrapEndTime = Time.unscaledTime + 12f;
            _session.PushToast("Low-Gravity Trap! (12s)", new Color(1f, 0.5f, 0.45f));
        }

        private void TickActiveTraps()
        {
            float now = Time.unscaledTime;
            if (_tinyTrapCharacter != null && now >= _tinyTrapEndTime)
            {
                if (_tinyTrapCharacter)
                {
                    _tinyTrapCharacter.transform.localScale = Vector3.one;
                }
                _tinyTrapCharacter = null;
            }

            if (_gravityTrapActive && now >= _gravityTrapEndTime)
            {
                Physics.gravity = _savedGravity;
                _gravityTrapActive = false;
            }
        }

        public void RestoreTraps()
        {
            if (_tinyTrapCharacter != null && _tinyTrapCharacter)
            {
                _tinyTrapCharacter.transform.localScale = Vector3.one;
                _tinyTrapCharacter = null;
            }
            if (_gravityTrapActive)
            {
                Physics.gravity = _savedGravity;
                _gravityTrapActive = false;
            }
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
