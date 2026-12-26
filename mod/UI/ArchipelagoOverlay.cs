using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using WobblyLifeDecrypted.Core;

namespace WobblyLifeDecrypted.UI
{
    /// <summary>
    /// Toggleable IMGUI Archipelago panel (F8) with Goal Progress Bar, Connection/Chat,
    /// distance-sorted Check Tracker with one-click !hint, QoL Warps, Compass HUD, and Toast Feed.
    /// </summary>
    public sealed class ArchipelagoOverlay : MonoBehaviour
    {
        private static readonly string[] Cardinals = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };

        private bool _showWindow = true;
        private bool _showCompass = true;
        private bool _showWaypoint3D = true;
        private int _activeTab;
        private Rect _windowRect = new Rect(20, 20, 480, 500);
        private Vector2 _chatScroll = Vector2.zero;
        private Vector2 _trackerScroll = Vector2.zero;
        private string _trackerFilter = "";
        private List<LocationEntry> _cachedTrackerEntries = new List<LocationEntry>();
        private float _nextTrackerRefreshTime;
        private string _lastTrackerFilter = "";
        private int _lastTrackerCheckedCount = -1;
        private string _lastTrackerWorld = "";

        private string _hostInput = "localhost";
        private string _portInput = "38281";
        private string _slotInput = "WobblyPlayer";
        private string _passwordInput = "";
        private string _chatInput = "";

        private static readonly string[] TabLabels = { "Connect & Chat", "Check Tracker", "QoL Warps" };

        private void Start()
        {
            _hostInput = Plugin.Instance.LastHost.Value;
            _portInput = Plugin.Instance.LastPort.Value.ToString();
            _slotInput = Plugin.Instance.LastSlot.Value;
            _passwordInput = Plugin.Instance.LastPassword.Value;
        }

        private void Update()
        {
            Plugin.Instance?.Session?.PumpMainThread();
            Plugin.Instance?.ItemGrant?.Tick();
            Plugin.Instance?.Compass?.Tick(Plugin.Instance.Session);

            if (Input.GetKeyDown(Plugin.Instance.ToggleUiKey.Value))
            {
                _showWindow = !_showWindow;
            }
        }

        private void OnApplicationQuit()
        {
            Plugin.Instance?.Shutdown();
        }

        private void OnGUI()
        {
            DrawToasts();
            if (_showCompass)
            {
                DrawCompassBanner();
            }
            if (_showWaypoint3D)
            {
                DrawWorldWaypoint();
            }

            if (_showWindow)
            {
                _windowRect = GUILayout.Window(
                    1211020,
                    _windowRect,
                    DrawMainWindow,
                    $"Wobbly Life Decrypted v{Plugin.PluginVersion}  [{Plugin.Instance.ToggleUiKey.Value} to hide]"
                );
            }
        }

        private void DrawMainWindow(int id)
        {
            var session = Plugin.Instance.Session;

            GUILayout.Label($"Status: {session.StatusMessage}");
            if (ApSaveContext.IsActive && session.IsConnected)
            {
                GUILayout.Label($"Save: {ApSaveContext.SlotKey} | Checks: {session.CheckedCount}/{session.TotalLocations}");
                DrawGoalProgressBar(session);
            }

            _activeTab = GUILayout.Toolbar(_activeTab, TabLabels);
            GUILayout.Space(6);

            switch (_activeTab)
            {
                case 0:
                    DrawConnectAndChatTab(session);
                    break;
                case 1:
                    DrawTrackerTab(session);
                    break;
                case 2:
                    DrawQolTab(session);
                    break;
            }

            GUI.DragWindow(new Rect(0, 0, 10000, 24));
        }

        private static void DrawGoalProgressBar(ApSessionManager session)
        {
            var cfg = session.SlotConfig;
            float progress = 0f;
            string label;

            switch (cfg.Goal)
            {
                case "present_hunt":
                {
                    int cur = session.GetCollectedPresentCount();
                    int req = Math.Max(1, cfg.PresentGoalCount);
                    progress = Mathf.Clamp01((float)cur / req);
                    label = $"Goal (Present Hunt): {cur} / {req} ({Mathf.RoundToInt(progress * 100f)}%)";
                    break;
                }
                case "museum_curator":
                {
                    int cur = ApSaveContext.State.CompletedMuseumCollections.Count;
                    int req = Math.Max(1, cfg.MuseumGoalCollections);
                    progress = Mathf.Clamp01((float)cur / req);
                    label = $"Goal (Museum Curator): {cur} / {req} collections";
                    break;
                }
                case "job_master":
                {
                    int cur = ApSaveContext.State.CompletedJobGuids.Count;
                    int req = Math.Max(1, cfg.JobGoalCount);
                    progress = Mathf.Clamp01((float)cur / req);
                    label = $"Goal (Job Master): {cur} / {req} jobs";
                    break;
                }
                case "mansion_owner":
                    progress = ApSaveContext.State.OwnsMansion ? 1f : 0f;
                    label = $"Goal (Mansion Owner): {(ApSaveContext.State.OwnsMansion ? "Owned!" : "Not yet owned")}";
                    break;
                case "void_boss":
                    progress = ApSaveContext.State.DefeatedVoidBoss ? 1f : 0f;
                    label = $"Goal (Void Boss): {(ApSaveContext.State.DefeatedVoidBoss ? "Defeated!" : "Alive in Space")}";
                    break;
                case "all_rounder":
                {
                    int pCur = session.GetCollectedPresentCount();
                    int pReq = Math.Max(1, cfg.PresentGoalCount);
                    int mCur = ApSaveContext.State.CompletedMuseumCollections.Count;
                    int mReq = Math.Max(1, cfg.MuseumGoalCollections);
                    int jCur = ApSaveContext.State.CompletedJobGuids.Count;
                    int jReq = Math.Max(1, cfg.JobGoalCount);
                    float parts = Mathf.Clamp01((float)pCur / pReq)
                        + Mathf.Clamp01((float)mCur / mReq)
                        + Mathf.Clamp01((float)jCur / jReq);
                    float denom = cfg.IncludeSpace ? 4f : 3f;
                    if (cfg.IncludeSpace && ApSaveContext.State.DefeatedVoidBoss)
                    {
                        parts += 1f;
                    }
                    progress = Mathf.Clamp01(parts / denom);
                    string bossPart = cfg.IncludeSpace ? $" | Boss:{(ApSaveContext.State.DefeatedVoidBoss ? "OK" : "-")}" : "";
                    label = $"All-Rounder: P {pCur}/{pReq} | M {mCur}/{mReq} | J {jCur}/{jReq}{bossPart}";
                    break;
                }
                default:
                    progress = session.TotalLocations > 0 ? Mathf.Clamp01((float)session.CheckedCount / session.TotalLocations) : 0f;
                    label = $"Goal ({cfg.Goal}): {session.CheckedCount}/{session.TotalLocations} checks";
                    break;
            }

            var barRect = GUILayoutUtility.GetRect(18, 20, GUILayout.ExpandWidth(true));
            var prevBg = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.12f, 0.15f, 0.22f, 0.95f);
            GUI.Box(barRect, GUIContent.none);

            if (progress > 0f)
            {
                var fillRect = new Rect(barRect.x + 1, barRect.y + 1, (barRect.width - 2) * progress, barRect.height - 2);
                GUI.backgroundColor = progress >= 1f ? new Color(0.25f, 0.85f, 0.4f, 0.95f) : new Color(0.28f, 0.56f, 0.95f, 0.95f);
                GUI.Box(fillRect, GUIContent.none);
            }
            GUI.backgroundColor = prevBg;
            GUI.Label(new Rect(barRect.x + 8, barRect.y + 1, barRect.width - 16, barRect.height), label);
        }

        private void DrawConnectAndChatTab(ApSessionManager session)
        {
            if (!session.IsConnected)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("Host:", GUILayout.Width(70));
                _hostInput = GUILayout.TextField(_hostInput);
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                GUILayout.Label("Port:", GUILayout.Width(70));
                _portInput = GUILayout.TextField(_portInput);
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                GUILayout.Label("Slot:", GUILayout.Width(70));
                _slotInput = GUILayout.TextField(_slotInput);
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                GUILayout.Label("Password:", GUILayout.Width(70));
                _passwordInput = GUILayout.PasswordField(_passwordInput, '*');
                GUILayout.EndHorizontal();

                if (GUILayout.Button("Connect to Archipelago"))
                {
                    int port = int.TryParse(_portInput, out var parsed) ? parsed : 38281;
                    session.Connect(_hostInput.Trim(), port, _slotInput.Trim(), _passwordInput);
                }
            }
            else
            {
                if (GUILayout.Button("Disconnect (Restore Vanilla Saves)"))
                {
                    session.Disconnect(restoreVanillaSaves: true);
                }
            }

            GUILayout.Space(6);
            GUILayout.Label("Room Chat & !hint:");

            _chatScroll = GUILayout.BeginScrollView(_chatScroll, GUILayout.Height(180));
            foreach (var line in session.ChatHistory)
            {
                var prev = GUI.color;
                GUI.color = line.Color;
                GUILayout.Label(line.Text);
                GUI.color = prev;
            }
            GUILayout.EndScrollView();

            if (session.IsConnected)
            {
                GUILayout.BeginHorizontal();
                GUI.SetNextControlName("ApChatInput");
                _chatInput = GUILayout.TextField(_chatInput);
                bool enterPressed = Event.current.type == EventType.KeyDown
                    && (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter)
                    && GUI.GetNameOfFocusedControl() == "ApChatInput";
                if ((GUILayout.Button("Send", GUILayout.Width(60)) || enterPressed) && !string.IsNullOrWhiteSpace(_chatInput))
                {
                    session.SendChat(_chatInput);
                    _chatInput = "";
                }
                GUILayout.EndHorizontal();
            }
        }

        private void DrawTrackerTab(ApSessionManager session)
        {
            if (!session.IsConnected)
            {
                GUILayout.Label("Connect to an Archipelago room to view remaining checks.");
                return;
            }

            GUILayout.BeginHorizontal();
            GUILayout.Label("Filter:", GUILayout.Width(45));
            _trackerFilter = GUILayout.TextField(_trackerFilter);
            if (Plugin.Instance.Compass.PinnedLocationId.HasValue && GUILayout.Button("Clear Pin", GUILayout.Width(72)))
            {
                Plugin.Instance.Compass.ClearPin();
            }
            GUILayout.EndHorizontal();

            bool inGame = ItemGrantService.IsGameplayReady(out _, out var character);
            Vector3 playerPos = inGame ? character.GetPlayerPosition() : Vector3.zero;
            string activeWorld = inGame && GameInstance.Instance.GetActiveLoadScene() == LoadScene.Space
                ? "space"
                : "wobbly_island";

            // Refresh filtered/sorted tracker list at most every 0.5s (or when filter/check count/world changes)
            float now = Time.unscaledTime;
            if (now >= _nextTrackerRefreshTime
                || !string.Equals(_trackerFilter, _lastTrackerFilter, StringComparison.Ordinal)
                || session.CheckedCount != _lastTrackerCheckedCount
                || !string.Equals(activeWorld, _lastTrackerWorld, StringComparison.Ordinal))
            {
                _nextTrackerRefreshTime = now + 0.5f;
                _lastTrackerFilter = _trackerFilter;
                _lastTrackerCheckedCount = session.CheckedCount;
                _lastTrackerWorld = activeWorld;

                var candidates = session.SlotConfig.LocationsById.Values
                    .Where(l => !ApSaveContext.State.CheckedLocationIds.Contains(l.LocationId))
                    .Where(l => string.IsNullOrWhiteSpace(_trackerFilter)
                        || l.Name.IndexOf(_trackerFilter, StringComparison.OrdinalIgnoreCase) >= 0
                        || l.Kind.IndexOf(_trackerFilter, StringComparison.OrdinalIgnoreCase) >= 0);

                _cachedTrackerEntries = inGame
                    ? candidates
                        .OrderBy(l => l.World == activeWorld ? 0 : 1)
                        .ThenBy(l => l.HasPosition ? (l.Position - playerPos).sqrMagnitude : float.MaxValue)
                        .ThenBy(l => l.Name)
                        .Take(80)
                        .ToList()
                    : candidates
                        .OrderBy(l => l.World)
                        .ThenBy(l => l.Kind)
                        .ThenBy(l => l.Name)
                        .Take(80)
                        .ToList();
            }

            List<LocationEntry> ordered = _cachedTrackerEntries;

            GUILayout.Label($"Remaining (showing {ordered.Count} of {session.TotalLocations - session.CheckedCount}, sorted by distance):");
            _trackerScroll = GUILayout.BeginScrollView(_trackerScroll, GUILayout.Height(300));
            foreach (var loc in ordered)
            {
                GUILayout.BeginHorizontal();
                string prefix;
                if (inGame && loc.HasPosition && loc.World == activeWorld)
                {
                    Vector3 delta = loc.Position - playerPos;
                    float dist = delta.magnitude;
                    float angle = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;
                    if (angle < 0f) angle += 360f;
                    string dir = Cardinals[Mathf.RoundToInt(angle / 45f) % 8];
                    prefix = $"[{Mathf.RoundToInt(dist)}m {dir}]";
                }
                else
                {
                    prefix = $"[{loc.World}]";
                }

                GUILayout.Label($"{prefix} {loc.Name}");
                if (loc.HasPosition || loc.Kind == "present")
                {
                    bool pinned = Plugin.Instance.Compass.PinnedLocationId == loc.LocationId;
                    if (GUILayout.Button(pinned ? "Pinned" : "Track", GUILayout.Width(54)))
                    {
                        if (pinned) Plugin.Instance.Compass.ClearPin();
                        else Plugin.Instance.Compass.PinLocation(loc.LocationId);
                    }
                }
                if (GUILayout.Button("Hint", GUILayout.Width(44)))
                {
                    session.SendChat($"!hint_location {loc.Name}");
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();
        }

        private void DrawQolTab(ApSessionManager session)
        {
            GUILayout.Label("Fast-Travel & Recovery (uses vanilla Respawn system):");

            bool ready = ItemGrantService.IsGameplayReady(out var controller, out _);
            GUI.enabled = ready;

            if (GUILayout.Button("Warp to Nearest Bus Stop"))
            {
                controller.ClientRequestRespawn(-1);
            }
            if (GUILayout.Button("Warp to Owned House"))
            {
                controller.ClientRequestRespawn(-2);
            }
            if (GUILayout.Button("Warp to Island Start Spawn"))
            {
                controller.ClientRequestRespawn(-3);
            }

            GUI.enabled = true;
            GUILayout.Space(8);
            _showCompass = GUILayout.Toggle(_showCompass, " Show Nearest-Check Compass HUD");
            _showWaypoint3D = GUILayout.Toggle(_showWaypoint3D, " Show 3D In-World Waypoint Marker");
            GUILayout.Space(8);

            var apSession = Plugin.Instance?.Session;
            if (apSession != null && apSession.IsConnected && apSession.SlotConfig.EnergyLink)
            {
                GUILayout.Label($"EnergyLink Pool: ${apSession.EnergyLinkDollars} ({apSession.EnergyLinkBalance / 1_000_000_000.0:F2} GJ)");
                GUI.enabled = controller != null;
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Deposit $50"))
                {
                    apSession.DepositEnergyLinkCash(50, controller);
                }
                if (GUILayout.Button("Withdraw $50"))
                {
                    apSession.WithdrawEnergyLinkCash(50, controller);
                }
                GUILayout.EndHorizontal();
                GUI.enabled = true;
                GUILayout.Space(8);
            }

            if (ApSaveContext.IsActive)
            {
                GUILayout.Label($"Space License: {(ApSaveContext.State.HasSpaceLicense ? "Unlocked" : "Locked")}");
                if (apSession?.SlotConfig.GateVehicles == true)
                {
                    GUILayout.Label($"Vehicle Licenses ({ApSaveContext.State.UnlockedVehicleLicenses.Count}/6): {string.Join(", ", ApSaveContext.State.UnlockedVehicleLicenses.OrderBy(x => x))}");
                }
                GUILayout.Label($"Unlocked Abilities ({ApSaveContext.State.UnlockedAbilities.Count}):");
                GUILayout.Label(string.Join(", ", ApSaveContext.State.UnlockedAbilities.OrderBy(x => x)));
            }
        }

        private void DrawToasts()
        {
            var toasts = Plugin.Instance.Session?.Toasts;
            if (toasts == null || toasts.Count == 0)
            {
                return;
            }

            float width = 380f;
            float x = Screen.width - width - 16f;
            float y = 16f;

            foreach (var toast in toasts)
            {
                var rect = new Rect(x, y, width, 28f);
                var prevBg = GUI.backgroundColor;
                GUI.backgroundColor = new Color(0.08f, 0.08f, 0.12f, 0.85f);
                GUI.Box(rect, GUIContent.none);
                GUI.backgroundColor = prevBg;

                var prev = GUI.color;
                GUI.color = toast.Color;
                GUI.Label(new Rect(x + 8f, y + 4f, width - 16f, 22f), toast.Text);
                GUI.color = prev;

                y += 32f;
            }
        }

        private static void DrawCompassBanner()
        {
            string banner = Plugin.Instance?.Compass?.CachedBanner;
            if (string.IsNullOrEmpty(banner))
            {
                return;
            }

            float width = 540f;
            float x = (Screen.width - width) * 0.5f;
            var rect = new Rect(x, 12f, width, 28f);

            var prevBg = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.06f, 0.1f, 0.16f, 0.85f);
            GUI.Box(rect, GUIContent.none);
            GUI.backgroundColor = prevBg;

            var prev = GUI.color;
            GUI.color = new Color(0.7f, 0.92f, 1f);
            GUI.Label(new Rect(x + 12f, 16f, width - 24f, 22f), banner);
            GUI.color = prev;
        }

        private static void DrawWorldWaypoint()
        {
            var compass = Plugin.Instance?.Compass;
            if (compass == null || !compass.HasActiveTarget)
            {
                return;
            }

            var cam = Camera.main;
            if (cam == null)
            {
                return;
            }

            Vector3 screenPos = cam.WorldToScreenPoint(compass.ActiveTargetPos + Vector3.up * 2f);
            if (screenPos.z <= 0.5f)
            {
                return;
            }

            float guiX = Mathf.Clamp(screenPos.x, 80f, Screen.width - 80f);
            float guiY = Mathf.Clamp(Screen.height - screenPos.y, 50f, Screen.height - 40f);

            string text = $"♦ {compass.ActiveTargetLabel} ({compass.ActiveTargetDistance}m)";
            float width = Mathf.Clamp(text.Length * 7.2f + 16f, 140f, 340f);
            var rect = new Rect(guiX - width * 0.5f, guiY - 12f, width, 24f);

            var prevBg = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.08f, 0.14f, 0.24f, 0.8f);
            GUI.Box(rect, GUIContent.none);
            GUI.backgroundColor = prevBg;

            var prev = GUI.color;
            GUI.color = compass.PinnedLocationId.HasValue ? new Color(1f, 0.88f, 0.4f) : new Color(0.65f, 0.95f, 1f);
            GUI.Label(new Rect(rect.x + 8f, rect.y + 2f, rect.width - 16f, 20f), text);
            GUI.color = prev;
        }
    }
}
