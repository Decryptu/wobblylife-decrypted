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
        public const string PluginVersion = "1.3.0";

        internal static Plugin Instance { get; private set; }
        internal static ManualLogSource Log => Instance.Logger;

        internal ConfigEntry<string> LastHost { get; private set; }
        internal ConfigEntry<int> LastPort { get; private set; }
        internal ConfigEntry<string> LastSlot { get; private set; }
        internal ConfigEntry<string> LastPassword { get; private set; }
        internal ConfigEntry<KeyCode> ToggleUiKey { get; private set; }
        internal ConfigEntry<bool> ShowItemToasts { get; private set; }
        internal ConfigEntry<string> NotificationLevel { get; private set; }
        internal ConfigEntry<bool> ToastSounds { get; private set; }
        internal ConfigEntry<bool> PublishLiveMapPosition { get; private set; }
        internal ConfigEntry<float> UiScale { get; private set; }
        internal ConfigEntry<bool> ShowCompassHud { get; private set; }
        internal ConfigEntry<bool> ShowWorldWaypoint { get; private set; }
        internal ConfigEntry<bool> ShowTrackerDistances { get; private set; }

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
            ToggleUiKey = Config.Bind("UI", "ToggleKey", KeyCode.F8, "Key to toggle the Archipelago overlay (F8 by default to avoid UnityExplorer F7).");
            ShowItemToasts = Config.Bind("UI", "ShowItemToasts", true, "Show notification toasts when items are received or checks are sent.");
            NotificationLevel = Config.Bind("UI", "NotificationLevel", "All", "Toast notification level: All, ItemsAndHints, or Off.");
            ToastSounds = Config.Bind("UI", "ToastSounds", true, "Play a subtle UI sound cue when receiving progression items or traps.");
            PublishLiveMapPosition = Config.Bind("Tracker", "PublishLiveMapPosition", true, "Publish your live world & coordinates to Archipelago DataStorage for the web Live Map.");
            UiScale = Config.Bind("UI", "Scale", 1.0f, "Scale multiplier for the Archipelago in-game UI (0.85 to 1.30).");

            ShowCompassHud = Config.Bind("Assist", "ShowCompassHud", false, "Optional real-time Compass HUD showing direction and distance to the nearest or pinned check (off by default).");
            ShowWorldWaypoint = Config.Bind("Assist", "ShowWorldWaypoint", false, "Optional 3D in-world waypoint marker pointing to the nearest or pinned check (off by default).");
            ShowTrackerDistances = Config.Bind("Assist", "ShowTrackerDistances", false, "Optional real-time distance/direction radar and distance sorting in the Check Tracker (off by default).");

            Session = new ApSessionManager();
            ItemGrant = new ItemGrantService(Session);
            Compass = new CheckCompassService();

            // Host runtime & UI on a dedicated HideAndDontSave GameObject so Unity never destroys it
            // during scene loads even when BepInEx.cfg has HideManagerGameObject = false.
            var runtimeHost = new GameObject("WobblyLifeDecrypted_Host");
            UnityEngine.Object.DontDestroyOnLoad(runtimeHost);
            runtimeHost.hideFlags = HideFlags.HideAndDontSave;
            Overlay = runtimeHost.AddComponent<ArchipelagoOverlay>();

            SaveGameManager.onPreSave = (Action)Delegate.Combine(SaveGameManager.onPreSave, new Action(OnPreSave));

            _harmony = new Harmony(PluginGuid);
            int patchedTypes = 0;
            foreach (var type in typeof(Plugin).Assembly.GetTypes())
            {
                if (type.GetCustomAttributes(typeof(HarmonyPatch), inherit: false).Length == 0)
                {
                    continue;
                }
                try
                {
                    _harmony.CreateClassProcessor(type).Patch();
                    patchedTypes++;
                }
                catch (Exception ex)
                {
                    Logger.LogError($"Failed to apply Harmony patch {type.FullName}: {ex}");
                }
            }

            Logger.LogInfo($"{PluginName} v{PluginVersion} loaded ({patchedTypes} patch classes). Press {ToggleUiKey.Value} to open the Archipelago panel.");
        }

        internal void Shutdown()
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
