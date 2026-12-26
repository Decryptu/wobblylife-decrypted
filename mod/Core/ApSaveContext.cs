using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using Steamworks;
using UnityEngine;

namespace WobblyLifeDecrypted.Core
{
    public sealed class ApSidecarState
    {
        public int SchemaVersion { get; set; } = 1;
        public string SeedName { get; set; } = "";
        public string SlotName { get; set; } = "";
        public string LastHost { get; set; } = "";
        public int LastPort { get; set; } = 38281;
        public int LastReceivedIndex { get; set; }
        public bool StartingCashGranted { get; set; }
        public HashSet<long> CheckedLocationIds { get; set; } = new HashSet<long>();
        public HashSet<string> CompletedJobGuids { get; set; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> CompletedMuseumCollections { get; set; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> UnlockedAbilities { get; set; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public bool HasSpaceLicense { get; set; }
        public bool DefeatedVoidBoss { get; set; }
        public bool OwnsMansion { get; set; }
    }

    /// <summary>
    /// Manages M1.2 sibling-directory save isolation so vanilla saves and backups are never touched.
    /// </summary>
    public static class ApSaveContext
    {
        public static bool IsActive { get; private set; }
        public static string SlotKey { get; private set; } = "";
        public static ApSidecarState State { get; private set; } = new ApSidecarState();

        public static string GetSteamIdSegment()
        {
            return SteamClient.IsValid ? Convert.ToString(SteamClient.SteamId) : "DEVELOPER";
        }

        public static string GetIsolatedUserPath()
        {
            return "/" + GetSteamIdSegment() + "_Archipelago/" + SlotKey + "/";
        }

        public static string GetIsolatedRootDir()
        {
            string baseSave = Path.Combine(Application.persistentDataPath, "Save");
            return Path.Combine(baseSave, GetSteamIdSegment() + "_Archipelago", SlotKey);
        }

        public static string ComputeSlotKey(string seedName, string slotName)
        {
            var sb = new StringBuilder();
            string cleanSlot = string.IsNullOrWhiteSpace(slotName) ? "player" : slotName.Trim().ToLowerInvariant();
            foreach (char c in cleanSlot)
            {
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-' || c == '_')
                {
                    sb.Append(c);
                }
                else
                {
                    sb.Append('_');
                }
            }
            string prefix = sb.ToString().Trim('_');
            if (string.IsNullOrEmpty(prefix))
            {
                prefix = "player";
            }
            if (prefix.Length > 32)
            {
                prefix = prefix.Substring(0, 32);
            }

            using var sha = SHA256.Create();
            byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(seedName ?? "default"));
            string shortHash = BitConverter.ToString(hash, 0, 4).Replace("-", "").ToLowerInvariant();
            return $"{prefix}_{shortHash}";
        }

        public static void Activate(string seedName, string slotName, string host, int port)
        {
            SlotKey = ComputeSlotKey(seedName, slotName);
            string root = GetIsolatedRootDir();
            Directory.CreateDirectory(root);

            SeedSettingsFromVanillaReadOnly(root);
            LoadSidecar(root, seedName, slotName, host, port);

            IsActive = true;
            Plugin.Log.LogInfo($"Activated isolated AP save context: {root}");

            if (SaveGameManager.InstanceExists)
            {
                SaveGameManager.Instance.LoadAll();
            }
        }

        public static void Deactivate(bool reloadVanillaSaves)
        {
            if (!IsActive)
            {
                return;
            }

            SaveSidecar();
            if (SaveGameManager.InstanceExists)
            {
                SaveGameManager.Instance.SaveAll();
            }

            IsActive = false;
            SlotKey = "";
            State = new ApSidecarState();

            if (reloadVanillaSaves && SaveGameManager.InstanceExists)
            {
                SaveGameManager.Instance.LoadAll();
            }

            Plugin.Log.LogInfo("Deactivated isolated AP save context; vanilla saves restored.");
        }

        private static void SeedSettingsFromVanillaReadOnly(string isolatedRoot)
        {
            string dstSettings = Path.Combine(isolatedRoot, "Settings");
            if (Directory.Exists(dstSettings))
            {
                return;
            }

            string vanillaSettings = Path.Combine(Application.persistentDataPath, "Save", GetSteamIdSegment(), "Settings");
            if (!Directory.Exists(vanillaSettings))
            {
                return;
            }

            try
            {
                Directory.CreateDirectory(dstSettings);
                foreach (string file in Directory.GetFiles(vanillaSettings, "*.sav"))
                {
                    string target = Path.Combine(dstSettings, Path.GetFileName(file));
                    File.Copy(file, target, overwrite: false);
                }
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"Could not seed settings from vanilla (non-fatal): {ex.Message}");
            }
        }

        private static void LoadSidecar(string root, string seedName, string slotName, string host, int port)
        {
            string sidecarPath = Path.Combine(root, "ap_state.json");
            if (File.Exists(sidecarPath))
            {
                try
                {
                    var loaded = JsonConvert.DeserializeObject<ApSidecarState>(File.ReadAllText(sidecarPath, Encoding.UTF8));
                    if (loaded != null)
                    {
                        State = loaded;
                        State.LastHost = host;
                        State.LastPort = port;
                        return;
                    }
                }
                catch (Exception ex)
                {
                    Plugin.Log.LogWarning($"Failed reading {sidecarPath}, creating fresh sidecar: {ex.Message}");
                }
            }

            State = new ApSidecarState
            {
                SeedName = seedName ?? "",
                SlotName = slotName ?? "",
                LastHost = host ?? "",
                LastPort = port
            };
            SaveSidecar();
        }

        public static void SaveSidecar()
        {
            if (string.IsNullOrEmpty(SlotKey))
            {
                return;
            }

            try
            {
                string root = GetIsolatedRootDir();
                Directory.CreateDirectory(root);
                string finalPath = Path.Combine(root, "ap_state.json");
                string tempPath = finalPath + ".tmp";
                File.WriteAllText(tempPath, JsonConvert.SerializeObject(State, Formatting.Indented), Encoding.UTF8);
                File.Copy(tempPath, finalPath, overwrite: true);
                File.Delete(tempPath);
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError($"Failed saving ap_state.json: {ex}");
            }
        }
    }
}
