using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using WobblyLifeDecrypted.Core;
using WobblyLifeDecrypted.UI;

namespace WobblyLifeDecrypted
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.decrypt.wobblylife.archipelago";
        public const string PluginName = "Wobbly Life Decrypted";
        public const string PluginVersion = "0.5.0";

        internal static Plugin Instance { get; private set; }
        internal static ManualLogSource Log => Instance.Logger;

        internal ConfigEntry<string> LastHost { get; private set; }
        internal ConfigEntry<int> LastPort { get; private set; }
        internal ConfigEntry<string> LastSlot { get; private set; }
        internal ConfigEntry<string> LastPassword { get; private set; }
        internal ConfigEntry<KeyCode> ToggleUiKey { get; private set; }

        internal ApSessionManager Session { get; private set; }
        internal ItemGrantService ItemGrant { get; private set; }
        internal CheckCompassService Compass { get; private set; }
        internal ArchipelagoOverlay Overlay { get; private set; }

        private Harmony _harmony;

        private void Awake()
        {
            Instance = this;

            LastHost = Config.Bind("Connection", "Host", "localhost", "Last Archipelago server hostname.");
            LastPort = Config.Bind("Connection", "Port", 38281, "Last Archipelago server port.");
            LastSlot = Config.Bind("Connection", "Slot", "WobblyPlayer", "Last Archipelago player slot name.");
            LastPassword = Config.Bind("Connection", "Password", "", "Optional Archipelago room password.");
            ToggleUiKey = Config.Bind("UI", "ToggleKey", KeyCode.F7, "Key to toggle the Archipelago overlay.");

            Session = new ApSessionManager();
            ItemGrant = new ItemGrantService(Session);
            Compass = new CheckCompassService();
            Overlay = gameObject.AddComponent<ArchipelagoOverlay>();

            SaveGameManager.onPreSave = (Action)Delegate.Combine(SaveGameManager.onPreSave, new Action(OnPreSave));

            _harmony = new Harmony(PluginGuid);
            _harmony.PatchAll(typeof(Plugin).Assembly);

            Logger.LogInfo($"{PluginName} v{PluginVersion} loaded. Press {ToggleUiKey.Value} to open the Archipelago panel.");
        }

        private void Update()
        {
            Session?.PumpMainThread();
            ItemGrant?.Tick();
            Compass?.Tick(Session);
        }

        private void OnDestroy()
        {
            SaveGameManager.onPreSave = (Action)Delegate.Remove(SaveGameManager.onPreSave, new Action(OnPreSave));
            ItemGrant?.RestoreTraps();
            if (ApSaveContext.IsActive)
            {
                ApSaveContext.SaveSidecar();
            }
            Session?.Disconnect(restoreVanillaSaves: false);
            _harmony?.UnpatchSelf();
        }

        private static void OnPreSave()
        {
            if (ApSaveContext.IsActive)
            {
                ApSaveContext.SaveSidecar();
            }
        }
    }
}
