using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using WobblyLifeDecrypted.Core;
using Xunit;

namespace WobblyLifeDecrypted.Tests
{
    public sealed class CoreLogicTests
    {
        [Fact]
        public void IdSpace_BaseIdMatchesSteamAppIdConvention()
        {
            Assert.Equal(1_211_020_000L, IdSpace.BaseId);
            Assert.Equal(IdSpace.BaseId + 1, IdSpace.SpaceLicense);
            Assert.True(IdSpace.TrapTaxAudit > IdSpace.SpaceLicense);
        }

        [Fact]
        public void ComputeSlotKey_IsDeterministicAndSanitizesSlotName()
        {
            string k1 = SlotKeyUtility.ComputeSlotKey("seed-123", "  Wobbly Hero! #1  ");
            string k2 = SlotKeyUtility.ComputeSlotKey("seed-123", "Wobbly Hero! #1");
            string k3 = SlotKeyUtility.ComputeSlotKey("seed-999", "Wobbly Hero! #1");

            Assert.Equal(k1, k2);
            Assert.NotEqual(k1, k3);
            Assert.StartsWith("wobbly_hero___1_", k1);
            Assert.DoesNotContain(" ", k1);
            Assert.DoesNotContain("/", k1);
        }

        [Fact]
        public void ComputeSlotKey_TruncatesLongSlotNamesAndHandlesEmpty()
        {
            string longKey = SlotKeyUtility.ComputeSlotKey("seed", new string('a', 80));
            Assert.Equal(32 + 1 + 8, longKey.Length);

            string emptyKey = SlotKeyUtility.ComputeSlotKey("seed", "   ");
            Assert.StartsWith("player_", emptyKey);
        }

        [Fact]
        public void ApSlotConfig_ParsesOptionsAndLocationMap()
        {
            var locMap = new JObject
            {
                ["1211021001"] = new JObject
                {
                    ["kind"] = "present",
                    ["guid"] = "ABCDEF-1234",
                    ["name"] = "Wobbly Island Present #001",
                    ["world"] = "wobbly_island",
                    ["meta"] = "present_1",
                    ["pos"] = new JArray(12.5f, 45.0f, -88.25f)
                },
                ["1211022001"] = new JObject
                {
                    ["kind"] = "shop",
                    ["guid"] = "",
                    ["name"] = "Shop Milestone - First Clothes Purchase",
                    ["world"] = "wobbly_island",
                    ["meta"] = "clothes_first"
                }
            };

            var aliasMap = new JObject
            {
                ["SECONDARY-JOB-GUID"] = 1211022001L
            };

            var slotData = new Dictionary<string, object>
            {
                ["schema_version"] = 1,
                ["goal"] = "void_boss",
                ["include_space"] = true,
                ["presents_mode"] = "all",
                ["museum_mode"] = "artifacts_and_collections",
                ["jobs_mode"] = "all_dispensors",
                ["include_missions"] = true,
                ["houses_mode"] = "all",
                ["include_fishing"] = true,
                ["include_secrets"] = false,
                ["include_shops"] = false,
                ["present_goal_count"] = 80,
                ["museum_goal_collections"] = 10,
                ["job_goal_count"] = 20,
                ["starting_cash"] = 500,
                ["gate_vehicles"] = true,
                ["energy_link"] = true,
                ["death_link"] = true,
                ["death_link_mode"] = "knockout",
                ["job_alias_map"] = aliasMap,
                ["location_guid_map"] = locMap
            };

            var cfg = ApSlotConfig.FromSlotData(slotData);

            Assert.Equal("void_boss", cfg.Goal);
            Assert.True(cfg.IncludeSpace);
            Assert.False(cfg.IncludeSecrets);
            Assert.False(cfg.IncludeShops);
            Assert.True(cfg.GateVehicles);
            Assert.True(cfg.EnergyLink);
            Assert.True(cfg.DeathLink);
            Assert.Equal("knockout", cfg.DeathLinkMode);
            Assert.Equal(500, cfg.StartingCash);

            Assert.Equal(2, cfg.LocationsById.Count);
            Assert.True(cfg.LocationsByGuid.TryGetValue("abcdef-1234", out var present));
            Assert.True(present.HasPosition);
            Assert.Equal(12.5f, present.Position.x);
            Assert.Equal(45.0f, present.Position.y);
            Assert.Equal(-88.25f, present.Position.z);

            Assert.True(cfg.LocationsByGuid.TryGetValue("secondary-job-guid", out var aliased));
            Assert.Equal(1211022001L, aliased.LocationId);

            Assert.True(cfg.LocationsByMeta.TryGetValue("shop:wobbly_island:clothes_first", out var shop));
            Assert.False(shop.HasPosition);
            Assert.Equal(1211022001L, shop.LocationId);
        }

        [Fact]
        public void ApSlotConfig_NullSlotDataReturnsSafeDefaults()
        {
            var cfg = ApSlotConfig.FromSlotData(null);

            Assert.Equal("present_hunt", cfg.Goal);
            Assert.False(cfg.IncludeSpace);
            Assert.False(cfg.GateVehicles);
            Assert.False(cfg.EnergyLink);
            Assert.False(cfg.DeathLink);
            Assert.Empty(cfg.LocationsById);
        }

        [Fact]
        public void ApMessageFormatter_FormatsReceivedAndSentToastsWithPlayerNames()
        {
            Assert.Equal("Found Jetpack!", ApMessageFormatter.FormatReceivedToast("Jetpack", "Alice", senderSlot: 2, ownSlot: 2));
            Assert.Equal("Received Space License from Bob", ApMessageFormatter.FormatReceivedToast("Space License", "Bob", senderSlot: 1, ownSlot: 2));
            Assert.Equal("Received $500 Cash (Server)", ApMessageFormatter.FormatReceivedToast("$500 Cash", "Archipelago", senderSlot: 0, ownSlot: 2));
            Assert.Equal("Sent Moon Boots to Charlie!", ApMessageFormatter.FormatSentToast("Moon Boots", "Charlie"));
        }

        [Fact]
        public void ApMessageFormatter_SanitizesRichTextTagsInPlayerNames()
        {
            string msg = ApMessageFormatter.FormatSentToast("Jetpack", "<color=red>Evil</color>");
            Assert.DoesNotContain("<", msg);
            Assert.DoesNotContain(">", msg);
            Assert.Contains("Evil", msg);
        }

        [Fact]
        public void ApMessageFormatter_ParsesArchipelagoUriAndHostPort()
        {
            Assert.True(ApMessageFormatter.TryParseConnectionString(
                "archipelago://Wobbly%20Hero:s3cr3t@archipelago.gg:45123",
                out string host, out int port, out string slot, out string pass));
            Assert.Equal("archipelago.gg", host);
            Assert.Equal(45123, port);
            Assert.Equal("Wobbly Hero", slot);
            Assert.Equal("s3cr3t", pass);

            Assert.True(ApMessageFormatter.TryParseConnectionString(
                "localhost:38281",
                out host, out port, out slot, out pass));
            Assert.Equal("localhost", host);
            Assert.Equal(38281, port);
            Assert.Equal("", slot);
            Assert.Equal("", pass);

            Assert.False(ApMessageFormatter.TryParseConnectionString("archipelago.gg", out _, out _, out _, out _));
        }
    }
}
