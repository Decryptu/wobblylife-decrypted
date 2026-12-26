using System;
using System.Linq;
using UnityEngine;
using WobblyLifeDecrypted.Core;

namespace WobblyLifeDecrypted.UI
{
    /// <summary>
    /// Toggleable IMGUI Archipelago panel (F7) with Connection/Chat, Check Tracker, QoL Warps, and Toast Feed.
    /// </summary>
    public sealed class ArchipelagoOverlay : MonoBehaviour
    {
        private bool _showWindow = true;
        private bool _showCompass = true;
        private int _activeTab;
        private Rect _windowRect = new Rect(20, 20, 450, 470);
        private Vector2 _chatScroll = Vector2.zero;
        private Vector2 _trackerScroll = Vector2.zero;
        private string _trackerFilter = "";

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
            if (Input.GetKeyDown(Plugin.Instance.ToggleUiKey.Value))
            {
                _showWindow = !_showWindow;
            }
        }

        private void OnGUI()
        {
            DrawToasts();
            if (_showCompass)
            {
                DrawCompassBanner();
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
            if (ApSaveContext.IsActive)
            {
                GUILayout.Label($"Save: {ApSaveContext.SlotKey} | Checks: {session.CheckedCount}/{session.TotalLocations} | Goal: {session.SlotConfig.Goal}");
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
                _chatInput = GUILayout.TextField(_chatInput);
                if (GUILayout.Button("Send", GUILayout.Width(60)) && !string.IsNullOrWhiteSpace(_chatInput))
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
            GUILayout.EndHorizontal();

            var uncheckedLocs = session.SlotConfig.LocationsById.Values
                .Where(l => !ApSaveContext.State.CheckedLocationIds.Contains(l.LocationId))
                .Where(l => string.IsNullOrWhiteSpace(_trackerFilter)
                    || l.Name.IndexOf(_trackerFilter, StringComparison.OrdinalIgnoreCase) >= 0
                    || l.Kind.IndexOf(_trackerFilter, StringComparison.OrdinalIgnoreCase) >= 0)
                .OrderBy(l => l.World)
                .ThenBy(l => l.Kind)
                .ThenBy(l => l.Name)
                .Take(100)
                .ToList();

            GUILayout.Label($"Remaining (showing {uncheckedLocs.Count} of {session.TotalLocations - session.CheckedCount}):");
            _trackerScroll = GUILayout.BeginScrollView(_trackerScroll, GUILayout.Height(300));
            foreach (var loc in uncheckedLocs)
            {
                GUILayout.Label($"[{loc.World}] {loc.Name}");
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
            GUILayout.Space(8);

            if (ApSaveContext.IsActive)
            {
                GUILayout.Label($"Space License: {(ApSaveContext.State.HasSpaceLicense ? "Unlocked" : "Locked")}");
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

            float width = 520f;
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
    }
}
