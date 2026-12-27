using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Archipelago.MultiClient.Net;
using Archipelago.MultiClient.Net.BounceFeatures.DeathLink;
using Archipelago.MultiClient.Net.Enums;
using Archipelago.MultiClient.Net.MessageLog.Messages;
using Archipelago.MultiClient.Net.Models;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Color = UnityEngine.Color;

namespace WobblyLifeDecrypted.Core
{
    public enum ChatCategory
    {
        System,
        Item,
        Hint,
        Chat
    }

    public sealed class ToastNotification
    {
        public string Text;
        public Color Color;
        public float CreatedTime;
        public float ExpireTime;
    }

    public sealed class ChatLine
    {
        public string Text;
        public string RichText;
        public Color Color;
        public ChatCategory Category;
        public bool IsAboutMe;
    }

    public sealed class HintEntry
    {
        public string ItemName;
        public string LocationName;
        public string FinderName;
        public string ReceiverName;
        public bool IsForMe;
        public bool IsFromMe;
        public bool Found;
        public ItemFlags Flags;
    }

    public sealed class ReceivedItemEvent
    {
        public int Index;
        public long ItemId;
        public string ItemName;
        public string SenderName;
        public int SenderSlot;
        public int OwnSlot;
        public string LocationName;
        public ItemFlags Flags;
        public bool IsInitialReplay;
    }

    public sealed class ApSessionManager
    {
        private readonly ConcurrentQueue<Action> _mainThreadQueue = new ConcurrentQueue<Action>();
        private readonly Queue<ReceivedItemEvent> _pendingGrants = new Queue<ReceivedItemEvent>();
        private readonly Queue<DeathLink> _pendingDeathLinks = new Queue<DeathLink>();

        private ArchipelagoSession _session;
        private DeathLinkService _deathLinkService;
        private int _sessionGen;
        private bool _goalSent;
        private bool _manualDisconnect;
        private string _lastHost = "";
        private int _lastPort = 38281;
        private string _lastPassword = "";
        private int _reconnectAttempts;
        private float _nextReconnectTime;
        private int _sessionItemCursor;
        private float _connectedAtTime;
        private float _lastToastSoundTime;

        // Live player position publishing state
        private float _nextPosPublishTime;
        private Vector3 _lastPublishedPos;
        private string _lastPublishedWorld = "";

        public bool IsConnected { get; private set; }
        public string StatusMessage { get; private set; } = "Disconnected";
        public string SeedName { get; private set; } = "";
        public string SlotName { get; private set; } = "";
        public int OwnSlot { get; private set; }
        public int OwnTeam { get; private set; }
        public ApSlotConfig SlotConfig { get; private set; } = new ApSlotConfig();

        public List<ChatLine> ChatHistory { get; } = new List<ChatLine>();
        public List<ToastNotification> Toasts { get; } = new List<ToastNotification>();
        public List<HintEntry> Hints { get; } = new List<HintEntry>();
        public int HintsVersion { get; private set; }
        public int UnreadChatCount { get; set; }

        public int HintPoints => IsConnected && _session != null ? _session.RoomState.HintPoints : 0;
        public int HintCost => IsConnected && _session != null ? _session.RoomState.HintCost : 0;

        public int CheckedCount => ApSaveContext.State.CheckedLocationIds.Count;
        public int TotalLocations => SlotConfig.LocationsById.Count;

        public bool HasSpaceLicense => ApSaveContext.State.HasSpaceLicense;

        public const long EnergyPerDollar = 100_000_000L; // $1 = 100 MJ
        public long EnergyLinkBalance { get; private set; }
        public long EnergyLinkDollars => EnergyLinkBalance / EnergyPerDollar;

        public bool TryDequeuePendingGrant(out ReceivedItemEvent ev)
        {
            if (_pendingGrants.Count > 0)
            {
                ev = _pendingGrants.Dequeue();
                return true;
            }
            ev = null;
            return false;
        }

        public bool TryDequeuePendingDeathLink(out DeathLink dl)
        {
            if (_pendingDeathLinks.Count > 0)
            {
                dl = _pendingDeathLinks.Dequeue();
                return true;
            }
            dl = null;
            return false;
        }

        public void Connect(string host, int port, string slot, string password, bool isReconnect = false)
        {
            if (IsConnected)
            {
                Disconnect(restoreVanillaSaves: true);
            }

            _manualDisconnect = false;
            _lastHost = host;
            _lastPort = port;
            _lastPassword = password ?? "";
            if (!isReconnect)
            {
                _reconnectAttempts = 0;
            }
            _sessionItemCursor = 0;
            _pendingGrants.Clear();
            Hints.Clear();
            HintsVersion++;
            _lastPublishedWorld = "";

            StatusMessage = $"Connecting to {host}:{port}...";
            Plugin.Instance.LastHost.Value = host;
            Plugin.Instance.LastPort.Value = port;
            Plugin.Instance.LastSlot.Value = slot;
            Plugin.Instance.LastPassword.Value = password ?? "";

            int gen = ++_sessionGen;

            try
            {
                var session = ArchipelagoSessionFactory.CreateSession(host, port);
                _session = session;

                session.MessageLog.OnMessageReceived += msg => OnMessageReceived(gen, session, msg);
                session.Items.ItemReceived += _ => EnqueueForSession(gen, session, () => DrainReceivedItems(isInitialReplay: false));
                session.Socket.SocketClosed += reason => OnSocketClosed(gen, session, reason);

                var result = session.TryConnectAndLogin(
                    "Wobbly Life",
                    slot,
                    ItemsHandlingFlags.AllItems,
                    new Version(0, 6, 8),
                    tags: null,
                    uuid: null,
                    password: string.IsNullOrEmpty(password) ? null : password
                );

                if (!result.Successful)
                {
                    var fail = (LoginFailure)result;
                    string reason = string.Join("; ", fail.Errors ?? Array.Empty<string>());
                    StatusMessage = $"Login failed: {reason}";
                    PushChat(StatusMessage, new Color(1f, 0.45f, 0.45f), ChatCategory.System, isAboutMe: true);
                    CleanupSocket();
                    return;
                }

                var ok = (LoginSuccessful)result;
                SlotName = slot;
                OwnSlot = session.ConnectionInfo.Slot;
                OwnTeam = session.ConnectionInfo.Team;
                SeedName = session.RoomState.Seed ?? $"{host}_{port}";
                SlotConfig = ApSlotConfig.FromSlotData(ok.SlotData);
                _connectedAtTime = Time.unscaledTime;

                // Activate M1.2 isolated save directory before gameplay loads
                ApSaveContext.Activate(SeedName, SlotName, host, port);
                _goalSent = ApSaveContext.State.GoalSent;

                // Reconcile server checked locations with local sidecar
                foreach (long checkedId in session.Locations.AllLocationsChecked)
                {
                    ApSaveContext.State.CheckedLocationIds.Add(checkedId);
                }

                // Re-send any local offline checks not yet on server
                var missingOnServer = ApSaveContext.State.CheckedLocationIds
                    .Where(id => !session.Locations.AllLocationsChecked.Contains(id))
                    .ToArray();
                if (missingOnServer.Length > 0)
                {
                    session.Locations.CompleteLocationChecks(missingOnServer);
                    PushChat($"Synced {missingOnServer.Length} offline check(s) to Archipelago.", new Color(0.6f, 0.9f, 1f), ChatCategory.System, isAboutMe: true);
                }

                // Configure DeathLink if enabled in slot_data
                if (SlotConfig.DeathLink)
                {
                    _deathLinkService = session.CreateDeathLinkService();
                    _deathLinkService.EnableDeathLink();
                    _deathLinkService.OnDeathLinkReceived += dl =>
                    {
                        EnqueueForSession(gen, session, () => _pendingDeathLinks.Enqueue(dl));
                    };
                }

                // Configure EnergyLink if enabled in slot_data
                EnergyLinkBalance = 0;
                if (SlotConfig.EnergyLink)
                {
                    InitEnergyLink(gen, session);
                }

                // Subscribe to live Hints tracking
                InitHintsTracking(gen, session);

                // Drain any items already queued during login with exact sequential indices
                DrainReceivedItems(isInitialReplay: true);

                _reconnectAttempts = 0;
                IsConnected = true;
                StatusMessage = $"Connected ({SlotName} @ {host}:{port})";
                PushChat(StatusMessage, new Color(0.55f, 0.95f, 0.6f), ChatCategory.System, isAboutMe: true);
                PushToast($"Connected to Archipelago as {ApMessageFormatter.SanitizeRichText(SlotName)}", new Color(0.55f, 0.95f, 0.6f));
            }
            catch (Exception ex)
            {
                StatusMessage = $"Connection error: {ex.Message}";
                PushChat(StatusMessage, new Color(1f, 0.45f, 0.45f), ChatCategory.System, isAboutMe: true);
                Plugin.Log.LogError(ex);
                CleanupSocket();
            }
        }

        public void Disconnect(bool restoreVanillaSaves)
        {
            _manualDisconnect = true;
            _reconnectAttempts = 0;
            _sessionGen++;
            CleanupSocket();
            IsConnected = false;
            _goalSent = false;
            OwnSlot = 0;
            OwnTeam = 0;
            _pendingGrants.Clear();
            _pendingDeathLinks.Clear();
            Hints.Clear();
            HintsVersion++;
            _lastPublishedWorld = "";

            if (ApSaveContext.IsActive)
            {
                ApSaveContext.Deactivate(restoreVanillaSaves);
            }

            StatusMessage = "Disconnected";
            PushChat("Disconnected from Archipelago.", Color.gray, ChatCategory.System, isAboutMe: true);
        }

        public void SendChat(string text)
        {
            if (!IsConnected || _session == null || string.IsNullOrWhiteSpace(text))
            {
                return;
            }
            _session.Say(text.Trim());
        }

        public void PublishPlayerPosition(string world, Vector3 pos)
        {
            if (!IsConnected || _session == null || OwnSlot <= 0)
            {
                return;
            }
            if (Plugin.Instance != null && !Plugin.Instance.PublishLiveMapPosition.Value)
            {
                return;
            }

            float now = Time.unscaledTime;
            bool worldChanged = !string.Equals(world, _lastPublishedWorld, StringComparison.Ordinal);
            if (!worldChanged && now < _nextPosPublishTime)
            {
                return;
            }
            if (!worldChanged && (pos - _lastPublishedPos).sqrMagnitude < 9f) // < 3m movement
            {
                return;
            }

            _nextPosPublishTime = now + 1.5f;
            _lastPublishedPos = pos;
            _lastPublishedWorld = world;

            try
            {
                string key = $"wobblylife_pos_{OwnTeam}_{OwnSlot}";
                var payload = new JObject
                {
                    ["world"] = world,
                    ["x"] = Math.Round(pos.x, 1),
                    ["y"] = Math.Round(pos.y, 1),
                    ["z"] = Math.Round(pos.z, 1),
                    ["ts"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
                };
                _session.DataStorage[Scope.Global, key] = payload;
            }
            catch
            {
                // Non-fatal: position sync is best-effort for the web Live Map.
            }
        }

        private string GetEnergyLinkKey(ArchipelagoSession session) => $"EnergyLink{session.ConnectionInfo.Team}";

        private void InitEnergyLink(int gen, ArchipelagoSession session)
        {
            try
            {
                var ds = session.DataStorage[Scope.Global, GetEnergyLinkKey(session)];
                ds.Initialize(0L);
                ds.OnValueChanged += (_, newVal, _) =>
                {
                    long parsed = 0;
                    if (newVal != null && long.TryParse(newVal.ToString(), out long val))
                    {
                        parsed = val;
                    }
                    EnqueueForSession(gen, session, () => EnergyLinkBalance = Math.Max(0L, parsed));
                };
                ds.GetAsync<long>().ContinueWith(t =>
                {
                    if (!t.IsFaulted && !t.IsCanceled)
                    {
                        long val = Math.Max(0L, t.Result);
                        EnqueueForSession(gen, session, () => EnergyLinkBalance = val);
                    }
                });
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"EnergyLink init warning: {ex.Message}");
            }
        }

        private void InitHintsTracking(int gen, ArchipelagoSession session)
        {
            try
            {
                session.Hints.TrackHints(rawHints =>
                {
                    if (rawHints == null)
                    {
                        return;
                    }

                    var parsed = new List<HintEntry>(rawHints.Length);
                    foreach (var h in rawHints)
                    {
                        if (h == null) continue;
                        string receiverGame = session.Players.GetPlayerInfo(h.ReceivingPlayer)?.Game;
                        string finderGame = session.Players.GetPlayerInfo(h.FindingPlayer)?.Game;
                        string itemName = session.Items.GetItemName(h.ItemId, receiverGame) ?? $"Item #{h.ItemId}";
                        string locName = session.Locations.GetLocationNameFromId(h.LocationId, finderGame) ?? $"Location #{h.LocationId}";
                        string finderName = session.Players.GetPlayerAlias(h.FindingPlayer) ?? $"Player {h.FindingPlayer}";
                        string receiverName = session.Players.GetPlayerAlias(h.ReceivingPlayer) ?? $"Player {h.ReceivingPlayer}";

                        parsed.Add(new HintEntry
                        {
                            ItemName = ApMessageFormatter.SanitizeRichText(itemName),
                            LocationName = ApMessageFormatter.SanitizeRichText(locName),
                            FinderName = ApMessageFormatter.SanitizeRichText(finderName),
                            ReceiverName = ApMessageFormatter.SanitizeRichText(receiverName),
                            IsForMe = h.ReceivingPlayer == session.ConnectionInfo.Slot,
                            IsFromMe = h.FindingPlayer == session.ConnectionInfo.Slot,
                            Found = h.Found,
                            Flags = h.ItemFlags
                        });
                    }

                    EnqueueForSession(gen, session, () =>
                    {
                        Hints.Clear();
                        Hints.AddRange(parsed);
                        HintsVersion++;
                    });
                });
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"Hints tracking init warning: {ex.Message}");
            }
        }

        public bool DepositEnergyLinkCash(int dollars, PlayerController controller)
        {
            if (!IsConnected || _session == null || !SlotConfig.EnergyLink || dollars <= 0 || controller == null)
            {
                return false;
            }

            var employment = controller.GetPlayerControllerEmployment();
            if (employment == null || employment.GetLocalMoney() < dollars)
            {
                PushToast($"Not enough cash to deposit ${dollars}.", new Color(1f, 0.55f, 0.45f));
                return false;
            }

            employment.UpdateMoney(-dollars);
            long joules = dollars * EnergyPerDollar;
            EnergyLinkBalance += joules;
            _session.DataStorage[Scope.Global, GetEnergyLinkKey(_session)] += joules;
            PushToast($"Deposited ${dollars} into EnergyLink pool.", new Color(0.55f, 0.95f, 0.6f));
            return true;
        }

        public bool WithdrawEnergyLinkCash(int dollars, PlayerController controller)
        {
            if (!IsConnected || _session == null || !SlotConfig.EnergyLink || dollars <= 0 || controller == null)
            {
                return false;
            }

            var employment = controller.GetPlayerControllerEmployment();
            if (employment == null)
            {
                return false;
            }

            long joules = dollars * EnergyPerDollar;
            if (EnergyLinkBalance < joules)
            {
                PushToast($"EnergyLink pool only has ${EnergyLinkDollars} available.", new Color(1f, 0.55f, 0.45f));
                return false;
            }

            EnergyLinkBalance = Math.Max(0L, EnergyLinkBalance - joules);
            _session.DataStorage[Scope.Global, GetEnergyLinkKey(_session)] -= joules;
            employment.UpdateMoney(dollars);
            PushToast($"Withdrew ${dollars} from EnergyLink pool.", new Color(0.55f, 0.95f, 0.6f));
            return true;
        }

        public void SendLocationCheckByGuid(string guid, string fallbackLabel = null)
        {
            if ((!IsConnected && !ApSaveContext.IsActive) || string.IsNullOrEmpty(guid))
            {
                return;
            }

            string normalized = guid.Trim().ToLowerInvariant();
            if (!SlotConfig.LocationsByGuid.TryGetValue(normalized, out var entry))
            {
                return;
            }

            SendLocationCheck(entry.LocationId, entry.Name ?? fallbackLabel ?? normalized);
        }

        public void SendLocationCheckByMeta(string kind, string world, string meta)
        {
            if ((!IsConnected && !ApSaveContext.IsActive) || string.IsNullOrEmpty(meta))
            {
                return;
            }

            string key = $"{kind}:{world}:{meta}";
            if (!SlotConfig.LocationsByMeta.TryGetValue(key, out var entry))
            {
                return;
            }

            SendLocationCheck(entry.LocationId, entry.Name);
        }

        public void SendLocationCheck(long locationId, string displayName)
        {
            if (!ApSaveContext.IsActive)
            {
                return;
            }

            if (!ApSaveContext.State.CheckedLocationIds.Add(locationId))
            {
                return;
            }

            ApSaveContext.SaveSidecar();

            if (IsConnected && _session != null)
            {
                // Server immediately sends ItemSendLogMessage / ReceivedItems with the exact item & player name.
                _session.Locations.CompleteLocationChecks(locationId);
                EvaluateGoalProgress();
            }
            else
            {
                // Offline check queue — will flush automatically on reconnect.
                PushToast($"Check saved offline: {ApMessageFormatter.SanitizeRichText(displayName)}", new Color(1f, 0.85f, 0.4f));
            }
        }

        public void SendDeathLink(string cause)
        {
            if (!IsConnected || !SlotConfig.DeathLink || _deathLinkService == null)
            {
                return;
            }

            try
            {
                _deathLinkService.SendDeathLink(new DeathLink(SlotName, cause));
                PushToast("Sent DeathLink!", new Color(1f, 0.5f, 0.45f), playCue: true);
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"Failed sending DeathLink: {ex.Message}");
            }
        }

        public void EvaluateGoalProgress()
        {
            if (!IsConnected || _session == null || _goalSent)
            {
                return;
            }

            int presentCount = GetCollectedPresentCount();
            int museumCount = ApSaveContext.State.CompletedMuseumCollections.Count;
            int jobCount = ApSaveContext.State.CompletedJobGuids.Count;

            bool achieved = SlotConfig.Goal switch
            {
                "present_hunt" => presentCount >= SlotConfig.PresentGoalCount,
                "museum_curator" => museumCount >= SlotConfig.MuseumGoalCollections,
                "job_master" => jobCount >= SlotConfig.JobGoalCount,
                "mansion_owner" => ApSaveContext.State.OwnsMansion,
                "void_boss" => ApSaveContext.State.DefeatedVoidBoss,
                "all_rounder" => presentCount >= SlotConfig.PresentGoalCount
                    && museumCount >= SlotConfig.MuseumGoalCollections
                    && jobCount >= SlotConfig.JobGoalCount
                    && (!SlotConfig.IncludeSpace || ApSaveContext.State.DefeatedVoidBoss),
                _ => false
            };

            if (achieved)
            {
                _goalSent = true;
                ApSaveContext.State.GoalSent = true;
                ApSaveContext.SaveSidecar();
                _session.SetGoalAchieved();
                PushToast("GOAL ACHIEVED! Victory sent to Archipelago!", new Color(1f, 0.85f, 0.25f), 8f, playCue: true);
                PushChat("GOAL ACHIEVED! Victory sent to Archipelago!", new Color(1f, 0.85f, 0.25f), ChatCategory.System, isAboutMe: true);
            }
        }

        public int GetCollectedPresentCount()
        {
            if (!SaveGameManager.InstanceExists)
            {
                return 0;
            }
            var data = SaveGameManager.Instance.GetLastSelectedPlayerPersistentData();
            return data?.MiscData?.presentsUnlocked?.Count ?? 0;
        }

        public void PumpMainThread()
        {
            while (_mainThreadQueue.TryDequeue(out var action))
            {
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    Plugin.Log.LogError($"AP main-thread callback error: {ex}");
                }
            }

            float now = Time.unscaledTime;
            if (!IsConnected && !_manualDisconnect && ApSaveContext.IsActive && _reconnectAttempts > 0 && _reconnectAttempts <= 5 && now >= _nextReconnectTime)
            {
                int attempt = _reconnectAttempts;
                _reconnectAttempts++;
                _nextReconnectTime = now + Math.Min(30f, attempt * 5f);
                PushChat($"Auto-reconnect attempt {attempt}/5...", new Color(1f, 0.85f, 0.4f), ChatCategory.System, isAboutMe: true);
                Connect(_lastHost, _lastPort, SlotName, _lastPassword, isReconnect: true);
            }

            for (int i = Toasts.Count - 1; i >= 0; i--)
            {
                if (Toasts[i].ExpireTime <= now)
                {
                    Toasts.RemoveAt(i);
                }
            }
        }

        public void PushToast(string text, Color color, float durationSeconds = -1f, bool playCue = false, bool isChatOrSocial = false)
        {
            string level = Plugin.Instance?.NotificationLevel?.Value ?? "All";
            if (string.Equals(level, "Off", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
            if (isChatOrSocial && string.Equals(level, "ItemsAndHints", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            string clean = ApMessageFormatter.SanitizeRichText(text);
            float now = Time.unscaledTime;
            float dur = durationSeconds > 0f ? durationSeconds : ApMessageFormatter.ComputeToastDuration(clean);

            Toasts.Add(new ToastNotification
            {
                Text = clean,
                Color = color,
                CreatedTime = now,
                ExpireTime = now + dur
            });
            while (Toasts.Count > 6)
            {
                Toasts.RemoveAt(0);
            }

            if (playCue && (Plugin.Instance?.ToastSounds?.Value ?? true) && now - _lastToastSoundTime >= 0.45f)
            {
                _lastToastSoundTime = now;
                UI.WobblyTheme.PlayHover();
            }
        }

        public void PushChat(string text, Color color, ChatCategory category = ChatCategory.System, bool isAboutMe = false, string richText = null)
        {
            ChatHistory.Add(new ChatLine
            {
                Text = text ?? "",
                RichText = richText,
                Color = color,
                Category = category,
                IsAboutMe = isAboutMe
            });
            while (ChatHistory.Count > 250)
            {
                ChatHistory.RemoveAt(0);
            }
        }

        public static Color ColorForFlags(ItemFlags flags)
        {
            if ((flags & ItemFlags.Advancement) != 0)
            {
                return new Color(0.95f, 0.72f, 1f); // Progression (plum/lavender)
            }
            if ((flags & ItemFlags.NeverExclude) != 0)
            {
                return new Color(0.55f, 0.85f, 1f); // Useful (sky blue)
            }
            if ((flags & ItemFlags.Trap) != 0)
            {
                return new Color(1f, 0.45f, 0.42f); // Trap (salmon red)
            }
            return new Color(0.92f, 0.90f, 0.84f); // Filler
        }

        private void EnqueueForSession(int gen, ArchipelagoSession session, Action action)
        {
            _mainThreadQueue.Enqueue(() =>
            {
                if (_sessionGen != gen || _session != session)
                {
                    return;
                }
                action();
            });
        }

        private void DrainReceivedItems(bool isInitialReplay)
        {
            if (_session == null)
            {
                return;
            }

            while (_session.Items.Any())
            {
                var item = _session.Items.DequeueItem();
                if (item == null)
                {
                    break;
                }
                int idx = _sessionItemCursor++;
                EnqueueItemEvent(idx, item, isInitialReplay);
            }
        }

        private void EnqueueItemEvent(int index, ItemInfo item, bool isInitialReplay)
        {
            string itemName = item.ItemDisplayName ?? $"Item #{item.ItemId}";
            int senderSlot = item.Player?.Slot ?? 0;
            string sender = item.Player?.Alias ?? item.Player?.Name ?? "Archipelago";
            string locationName = item.LocationDisplayName ?? "";

            _pendingGrants.Enqueue(new ReceivedItemEvent
            {
                Index = index,
                ItemId = item.ItemId,
                ItemName = itemName,
                SenderName = sender,
                SenderSlot = senderSlot,
                OwnSlot = OwnSlot,
                LocationName = locationName,
                Flags = item.Flags,
                IsInitialReplay = isInitialReplay
            });
        }

        private void OnMessageReceived(int gen, ArchipelagoSession session, LogMessage message)
        {
            string text = message?.ToString();
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            EnqueueForSession(gen, session, () => HandleLogMessageOnMainThread(message, text));
        }

        private void HandleLogMessageOnMainThread(LogMessage message, string rawText)
        {
            if (message is HintItemSendLogMessage hintMsg)
            {
                bool aboutMe = hintMsg.IsSenderTheActivePlayer || hintMsg.IsReceiverTheActivePlayer;
                Color col = new Color(1f, 0.9f, 0.45f);
                PushChat(rawText, col, ChatCategory.Hint, isAboutMe: aboutMe);

                // Avoid flooding toasts with existing hints during the first 5s after connecting
                if (aboutMe && !hintMsg.IsFound && Time.unscaledTime - _connectedAtTime > 5f)
                {
                    string itemName = hintMsg.Item?.ItemDisplayName ?? "an item";
                    string locName = hintMsg.Item?.LocationDisplayName ?? "a location";
                    string finder = hintMsg.Sender?.Alias ?? hintMsg.Sender?.Name ?? "a player";
                    string receiver = hintMsg.Receiver?.Alias ?? hintMsg.Receiver?.Name ?? "a player";
                    string toastText = ApMessageFormatter.FormatHintToast(
                        itemName, locName, finder, receiver,
                        hintMsg.IsReceiverTheActivePlayer,
                        hintMsg.IsSenderTheActivePlayer
                    );
                    PushToast(toastText, col, playCue: true);
                }
                return;
            }

            if (message is ItemSendLogMessage itemMsg)
            {
                bool aboutMe = itemMsg.IsSenderTheActivePlayer || itemMsg.IsReceiverTheActivePlayer;
                Color col = ColorForFlags(itemMsg.Item.Flags);
                PushChat(rawText, col, ChatCategory.Item, isAboutMe: aboutMe);

                // Show a toast when WE send an item to ANOTHER player (with their username!).
                // Self-found items are toasted by ItemGrantService when ReceivedItems arrives so we never double-toast.
                if (itemMsg.IsSenderTheActivePlayer
                    && !itemMsg.IsReceiverTheActivePlayer
                    && !(message is ItemCheatLogMessage))
                {
                    string itemName = itemMsg.Item?.ItemDisplayName ?? $"Item #{itemMsg.Item?.ItemId}";
                    string receiver = itemMsg.Receiver?.Alias ?? itemMsg.Receiver?.Name ?? "another player";
                    bool isNotable = (itemMsg.Item.Flags & (ItemFlags.Advancement | ItemFlags.Trap)) != 0;
                    PushToast(ApMessageFormatter.FormatSentToast(itemName, receiver), col, playCue: isNotable);
                }
                return;
            }

            if (message is ChatLogMessage chatMsg)
            {
                Color col = new Color(0.95f, 0.96f, 1f);
                bool own = chatMsg.Player != null && chatMsg.Player.Slot == OwnSlot;
                PushChat(rawText, col, ChatCategory.Chat, isAboutMe: own);
                if (!own && !(chatMsg.Message ?? "").TrimStart().StartsWith("!", StringComparison.Ordinal))
                {
                    UnreadChatCount++;
                    string sender = chatMsg.Player?.Alias ?? chatMsg.Player?.Name ?? "Player";
                    PushToast($"{sender}: {chatMsg.Message}", col, isChatOrSocial: true);
                }
                return;
            }

            if (message is ServerChatLogMessage serverMsg)
            {
                Color col = new Color(1f, 0.85f, 0.55f);
                PushChat(rawText, col, ChatCategory.Chat, isAboutMe: true);
                UnreadChatCount++;
                PushToast(serverMsg.Message ?? rawText, col, isChatOrSocial: true);
                return;
            }

            if (message is GoalLogMessage goalMsg)
            {
                Color col = new Color(1f, 0.88f, 0.35f);
                bool own = goalMsg.Player != null && goalMsg.Player.Slot == OwnSlot;
                PushChat(rawText, col, ChatCategory.System, isAboutMe: own);
                if (!own)
                {
                    string who = goalMsg.Player?.Alias ?? goalMsg.Player?.Name ?? "A player";
                    PushToast($"{who} completed their goal!", col, isChatOrSocial: true);
                }
                return;
            }

            PushChat(rawText, Color.white, ChatCategory.System, isAboutMe: false);
        }

        private void OnSocketClosed(int gen, ArchipelagoSession session, string reason)
        {
            EnqueueForSession(gen, session, () =>
            {
                if (IsConnected)
                {
                    IsConnected = false;
                    StatusMessage = $"Disconnected: {reason}";
                    PushChat(StatusMessage, new Color(1f, 0.55f, 0.45f), ChatCategory.System, isAboutMe: true);
                    if (!_manualDisconnect && ApSaveContext.IsActive)
                    {
                        _reconnectAttempts = 1;
                        _nextReconnectTime = Time.unscaledTime + 5f;
                        PushToast("Connection lost — will auto-reconnect in 5s", new Color(1f, 0.8f, 0.35f));
                    }
                }
            });
        }

        private void CleanupSocket()
        {
            if (_session != null)
            {
                try
                {
                    _session.Socket.DisconnectAsync();
                }
                catch
                {
                    // Ignore disconnect errors during cleanup.
                }
                _session = null;
                _deathLinkService = null;
            }
        }
    }
}
