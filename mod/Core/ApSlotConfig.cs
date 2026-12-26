using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace WobblyLifeDecrypted.Core
{
    public sealed class LocationEntry
    {
        public long LocationId { get; set; }
        public string Kind { get; set; }
        public string Guid { get; set; }
        public string Name { get; set; }
        public string World { get; set; }
        public string Meta { get; set; }
        public bool HasPosition { get; set; }
        public Vector3 Position { get; set; }
    }

    public sealed class ApSlotConfig
    {
        public int SchemaVersion { get; private set; } = 1;
        public string Goal { get; private set; } = "present_hunt";
        public bool IncludeSpace { get; private set; }
        public string PresentsMode { get; private set; } = "milestones";
        public string MuseumMode { get; private set; } = "collections_only";
        public string JobsMode { get; private set; } = "unique_jobs";
        public bool IncludeMissions { get; private set; } = true;
        public string HousesMode { get; private set; } = "affordable";
        public bool IncludeFishing { get; private set; }
        public bool IncludeSecrets { get; private set; } = true;
        public bool IncludeShops { get; private set; } = true;
        public int PresentGoalCount { get; private set; } = 40;
        public int MuseumGoalCollections { get; private set; } = 6;
        public int JobGoalCount { get; private set; } = 15;
        public int StartingCash { get; private set; } = 200;
        public bool GateVehicles { get; private set; }
        public bool EnergyLink { get; private set; }
        public bool DeathLink { get; private set; }
        public string DeathLinkMode { get; private set; } = "respawn";

        public Dictionary<long, LocationEntry> LocationsById { get; } = new Dictionary<long, LocationEntry>();
        public Dictionary<string, LocationEntry> LocationsByGuid { get; } = new Dictionary<string, LocationEntry>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, LocationEntry> LocationsByMeta { get; } = new Dictionary<string, LocationEntry>(StringComparer.OrdinalIgnoreCase);

        public static ApSlotConfig FromSlotData(Dictionary<string, object> slotData)
        {
            var cfg = new ApSlotConfig();
            if (slotData == null)
            {
                return cfg;
            }

            cfg.SchemaVersion = ReadInt(slotData, "schema_version", 1);
            cfg.Goal = ReadString(slotData, "goal", "present_hunt");
            cfg.IncludeSpace = ReadBool(slotData, "include_space", false);
            cfg.PresentsMode = ReadString(slotData, "presents_mode", "milestones");
            cfg.MuseumMode = ReadString(slotData, "museum_mode", "collections_only");
            cfg.JobsMode = ReadString(slotData, "jobs_mode", "unique_jobs");
            cfg.IncludeMissions = ReadBool(slotData, "include_missions", true);
            cfg.HousesMode = ReadString(slotData, "houses_mode", "affordable");
            cfg.IncludeFishing = ReadBool(slotData, "include_fishing", false);
            cfg.IncludeSecrets = ReadBool(slotData, "include_secrets", true);
            cfg.IncludeShops = ReadBool(slotData, "include_shops", true);
            cfg.PresentGoalCount = ReadInt(slotData, "present_goal_count", 40);
            cfg.MuseumGoalCollections = ReadInt(slotData, "museum_goal_collections", 6);
            cfg.JobGoalCount = ReadInt(slotData, "job_goal_count", 15);
            cfg.StartingCash = ReadInt(slotData, "starting_cash", 200);
            cfg.GateVehicles = ReadBool(slotData, "gate_vehicles", false);
            cfg.EnergyLink = ReadBool(slotData, "energy_link", false);
            cfg.DeathLink = ReadBool(slotData, "death_link", false);
            cfg.DeathLinkMode = ReadString(slotData, "death_link_mode", "respawn");

            if (slotData.TryGetValue("location_guid_map", out var mapObj) && mapObj is JObject jObj)
            {
                foreach (var prop in jObj.Properties())
                {
                    if (!long.TryParse(prop.Name, out var locId) || !(prop.Value is JObject val))
                    {
                        continue;
                    }

                    var entry = new LocationEntry
                    {
                        LocationId = locId,
                        Kind = val.Value<string>("kind") ?? "",
                        Guid = (val.Value<string>("guid") ?? "").ToLowerInvariant(),
                        Name = val.Value<string>("name") ?? "",
                        World = val.Value<string>("world") ?? "wobbly_island",
                        Meta = val.Value<string>("meta") ?? ""
                    };

                    if (val["pos"] is JArray posArr && posArr.Count == 3)
                    {
                        entry.HasPosition = true;
                        entry.Position = new Vector3(
                            posArr[0].Value<float>(),
                            posArr[1].Value<float>(),
                            posArr[2].Value<float>()
                        );
                    }

                    cfg.LocationsById[locId] = entry;
                    if (!string.IsNullOrEmpty(entry.Guid))
                    {
                        cfg.LocationsByGuid[entry.Guid] = entry;
                    }
                    if (!string.IsNullOrEmpty(entry.Meta))
                    {
                        cfg.LocationsByMeta[$"{entry.Kind}:{entry.World}:{entry.Meta}"] = entry;
                    }
                }
            }

            if (slotData.TryGetValue("job_alias_map", out var aliasObj) && aliasObj is JObject aliasJObj)
            {
                foreach (var prop in aliasJObj.Properties())
                {
                    long targetLocId = prop.Value.Value<long>();
                    if (cfg.LocationsById.TryGetValue(targetLocId, out var targetEntry))
                    {
                        string aliasGuid = prop.Name.Trim().ToLowerInvariant();
                        if (!string.IsNullOrEmpty(aliasGuid) && !cfg.LocationsByGuid.ContainsKey(aliasGuid))
                        {
                            cfg.LocationsByGuid[aliasGuid] = targetEntry;
                        }
                    }
                }
            }

            return cfg;
        }

        private static string ReadString(Dictionary<string, object> d, string key, string fallback)
            => d.TryGetValue(key, out var v) && v != null ? v.ToString() : fallback;

        private static int ReadInt(Dictionary<string, object> d, string key, int fallback)
            => d.TryGetValue(key, out var v) && v != null && int.TryParse(v.ToString(), out var parsed) ? parsed : fallback;

        private static bool ReadBool(Dictionary<string, object> d, string key, bool fallback)
            => d.TryGetValue(key, out var v) && v != null && bool.TryParse(v.ToString(), out var parsed) ? parsed : fallback;
    }
}
