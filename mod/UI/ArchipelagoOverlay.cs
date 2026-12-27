using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using WobblyLifeDecrypted.Core;

namespace WobblyLifeDecrypted.UI
{
    /// <summary>
    /// Native Wobbly Life styled uGUI + TextMeshPro Archipelago overlay (F8),
    /// with golden-amber cartoon panels, native game font & FMOD sounds,
    /// notification toasts, and strictly opt-in Assist/GPS helpers (off by default).
    /// </summary>
    public sealed class ArchipelagoOverlay : MonoBehaviour
    {
        private static readonly string[] Cardinals = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
        private static readonly string[] TabTitles = { "Connect & Chat", "Checks", "Hints", "Tools & Unlocks", "Assist & UI" };
        private static readonly string[] CategoryChips = { "All", "Presents", "Jobs", "Museum", "Houses", "Quests", "Space" };
        private static readonly string[] ChatFilterChips = { "All", "Mine", "Chat" };
        private static readonly float[] ScalePresets = { 0.85f, 1.0f, 1.15f, 1.30f };

        private const int MaxTrackerRows = 80;
        private const int MaxToastSlots = 8;

        private bool _showWindow = true;
        private int _activeTab;
        private string _activeCategory = "All";
        private string _activeChatFilter = "All";
        private readonly List<string> _sentChatHistory = new List<string>();
        private int _sentChatCursor = -1;
        private bool _suppressHostParse;

        // Canvas & root containers
        private Canvas _canvas;
        private CanvasScaler _scaler;
        private RectTransform _canvasRect;
        private GameObject _mainWindowGo;
        private RectTransform _mainWindowRect;

        // Header & status widgets
        private Image _statusDotImg;
        private TextMeshProUGUI _statusLabel;
        private GameObject _progressSectionGo;
        private TextMeshProUGUI _saveAndChecksLabel;
        private Image _goalFillImg;
        private TextMeshProUGUI _goalLabel;

        // Tabs
        private readonly Button[] _tabButtons = new Button[5];
        private readonly WobblyButtonFx[] _tabFx = new WobblyButtonFx[5];
        private readonly TextMeshProUGUI[] _tabLabels = new TextMeshProUGUI[5];
        private readonly GameObject[] _tabPages = new GameObject[5];

        // Tab 0: Connect & Chat
        private GameObject _disconnectedCardGo;
        private GameObject _connectedCardGo;
        private TextMeshProUGUI _connectedSummaryLabel;
        private TMP_InputField _hostField;
        private TMP_InputField _portField;
        private TMP_InputField _slotField;
        private TMP_InputField _passwordField;
        private readonly List<(string Filter, Button Btn, WobblyButtonFx Fx)> _chatFilterControls = new List<(string, Button, WobblyButtonFx)>();
        private ScrollRect _chatScroll;
        private RectTransform _chatContent;
        private TextMeshProUGUI _chatBodyText;
        private GameObject _chatInputRowGo;
        private TMP_InputField _chatInputField;
        private int _renderedChatCount = -1;
        private string _lastChatTail = "";
        private string _lastChatFilterRendered = "";
        private int _lastUnreadBadge = -1;

        // Tab 1: Checks
        private GameObject _trackerDisconnectedGo;
        private GameObject _trackerConnectedGo;
        private TMP_InputField _trackerFilterField;
        private Button _clearPinButton;
        private readonly List<(string Category, Button Btn, WobblyButtonFx Fx)> _categoryChipControls = new List<(string, Button, WobblyButtonFx)>();
        private TextMeshProUGUI _trackerCountLabel;
        private RectTransform _trackerContent;
        private readonly List<TrackerRowView> _trackerRowPool = new List<TrackerRowView>();
        private float _nextTrackerRefreshTime;
        private string _lastTrackerFilter = "";
        private string _lastTrackerCategory = "All";
        private int _lastTrackerCheckedCount = -1;
        private string _lastTrackerWorld = "";
        private long? _lastTrackerPinnedId;
        private bool _lastTrackerRadarState;
        private bool _lastTrackerTrackBtnState;

        // Tab 2: Hints
        private GameObject _hintsDisconnectedGo;
        private GameObject _hintsConnectedGo;
        private TextMeshProUGUI _hintsSummaryLabel;
        private TextMeshProUGUI _hintsBodyText;
        private int _renderedHintsVersion = -1;
        private int _renderedHintPoints = -1;

        // Tab 3: Tools & Unlocks
        private Button _warpBusBtn;
        private Button _warpHouseBtn;
        private Button _warpStartBtn;
        private GameObject _energyCardGo;
        private TextMeshProUGUI _energyBalanceLabel;
        private Button _depositBtn;
        private Button _withdrawBtn;
        private GameObject _unlocksCardGo;
        private TextMeshProUGUI _spaceLicenseLabel;
        private TextMeshProUGUI _vehicleLicensesLabel;
        private TextMeshProUGUI _abilitiesLabel;

        // Tab 4: Assist & UI
        private ToggleRowView _compassToggleRow;
        private ToggleRowView _waypointToggleRow;
        private ToggleRowView _radarToggleRow;
        private ToggleRowView _toastsToggleRow;
        private ToggleRowView _notifLevelRow;
        private ToggleRowView _toastSoundsRow;
        private ToggleRowView _livePosRow;
        private readonly List<(float Scale, Button Btn, WobblyButtonFx Fx)> _scaleButtons = new List<(float, Button, WobblyButtonFx)>();

        // HUD elements (Toasts, optional Compass, optional 3D Waypoint)
        private readonly List<ToastSlotView> _toastSlots = new List<ToastSlotView>();
        private GameObject _compassBannerGo;
        private Image _compassAccentDot;
        private TextMeshProUGUI _compassBannerLabel;
        private string _lastCompassText = "";
        private bool _lastCompassPinned;
        private GameObject _waypointGo;
        private RectTransform _waypointRect;
        private Image _waypointDot;
        private TextMeshProUGUI _waypointLabel;
        private string _lastWaypointText = "";
        private bool _lastWaypointPinned;

        // Input / cursor handle tracking so we integrate cleanly with Wobbly Life
        private PlayerControllerInputManager _lockedInputMgr;
        private bool _hasCursorLock;
        private bool _hasTypingInputLock;
        private float _nextUiSyncTime;

        private sealed class TrackerRowView
        {
            public GameObject Root;
            public TextMeshProUGUI PrefixLabel;
            public TextMeshProUGUI NameLabel;
            public Button TrackButton;
            public WobblyButtonFx TrackFx;
            public TextMeshProUGUI TrackBtnLabel;
            public Button HintButton;
            public LocationEntry BoundLocation;
        }

        private sealed class ToastSlotView
        {
            public GameObject Root;
            public CanvasGroup Group;
            public Image AccentBar;
            public TextMeshProUGUI Label;
            public string LastText = "";
        }

        private sealed class ToggleRowView
        {
            public Button Button;
            public WobblyButtonFx Fx;
            public TextMeshProUGUI StateLabel;
        }

        private void Start()
        {
            WobblyTheme.EnsureInitialized();
            BuildCanvasHierarchy();
            ApplyUiScale(Plugin.Instance.UiScale.Value);
            SyncAssistToggleVisuals();
            SelectTab(0);
            SetWindowVisible(_showWindow);
        }

        private void OnDestroy()
        {
            ReleaseInputLocks();
            if (_canvas != null)
            {
                Destroy(_canvas.gameObject);
            }
        }

        private void OnApplicationQuit()
        {
            ReleaseInputLocks();
            Plugin.Instance?.Shutdown();
        }

        private void Update()
        {
            var plugin = Plugin.Instance;
            if (plugin == null) return;

            plugin.Session?.PumpMainThread();
            plugin.ItemGrant?.Tick();

            bool compassNeeded = plugin.ShowCompassHud.Value || plugin.ShowWorldWaypoint.Value;
            plugin.Compass?.Tick(plugin.Session, enabled: compassNeeded);

            if (_canvas != null)
            {
                WobblyTheme.TryRefreshFontsUnder(_canvas.transform);
            }

            bool typing = IsTypingInOwnInputField();

            if (!typing && Input.GetKeyDown(plugin.ToggleUiKey.Value))
            {
                SetWindowVisible(!_showWindow);
                WobblyTheme.PlayClick();
            }
            else if (_showWindow && !typing && Input.GetKeyDown(KeyCode.Escape))
            {
                SetWindowVisible(false);
                WobblyTheme.PlayClick();
            }

            // Keyboard shortcuts inside Connect & Chat tab
            if (_showWindow && _activeTab == 0)
            {
                if (_chatInputField != null && _chatInputField.isFocused)
                {
                    if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                    {
                        SubmitChatInput();
                    }
                    else if (Input.GetKeyDown(KeyCode.UpArrow))
                    {
                        NavigateChatHistory(-1);
                    }
                    else if (Input.GetKeyDown(KeyCode.DownArrow))
                    {
                        NavigateChatHistory(1);
                    }
                }
                else if (plugin.Session != null && !plugin.Session.IsConnected && IsConnectFieldFocused())
                {
                    if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                    {
                        OnConnectClicked();
                    }
                }
            }

            UpdateGameplayInputLocks(typing);
            UpdateToasts();
            UpdateCompassHud();
            UpdateWorldWaypoint();

            if (_showWindow && Time.unscaledTime >= _nextUiSyncTime)
            {
                _nextUiSyncTime = Time.unscaledTime + 0.15f;
                RefreshMainWindowDynamicState();
            }
        }

        private void SetWindowVisible(bool visible)
        {
            _showWindow = visible;
            if (_mainWindowGo != null)
            {
                _mainWindowGo.SetActive(visible);
            }
            if (visible)
            {
                _nextUiSyncTime = 0f;
                _nextTrackerRefreshTime = 0f;
                RefreshMainWindowDynamicState();
            }
            else
            {
                ReleaseInputLocks();
            }
        }

        private bool IsTypingInOwnInputField()
        {
            if (!_showWindow || EventSystem.current == null) return false;
            var sel = EventSystem.current.currentSelectedGameObject;
            if (sel == null || _canvas == null) return false;
            if (!sel.transform.IsChildOf(_canvas.transform)) return false;
            var field = sel.GetComponent<TMP_InputField>();
            return field != null && field.isFocused;
        }

        private void UpdateGameplayInputLocks(bool typing)
        {
            bool inGameplay = ItemGrantService.IsGameplayReady(out var controller, out _);
            var inputMgr = inGameplay && controller != null ? controller.GetPlayerControllerInputManager() : null;

            if (!_showWindow || inputMgr == null)
            {
                ReleaseInputLocks();
                return;
            }

            if (_lockedInputMgr != inputMgr)
            {
                ReleaseInputLocks();
                _lockedInputMgr = inputMgr;
            }

            if (!_hasCursorLock)
            {
                _lockedInputMgr.ShowCursor(this);
                _lockedInputMgr.DisableGameplayCameraInput(this);
                _hasCursorLock = true;
            }

            if (typing && !_hasTypingInputLock)
            {
                _lockedInputMgr.DisableGameplayInput(this);
                _hasTypingInputLock = true;
            }
            else if (!typing && _hasTypingInputLock)
            {
                _lockedInputMgr.EnableGameplayInput(this);
                _hasTypingInputLock = false;
            }
        }

        private void ReleaseInputLocks()
        {
            if (_lockedInputMgr != null)
            {
                if (_hasTypingInputLock)
                {
                    _lockedInputMgr.EnableGameplayInput(this);
                }
                if (_hasCursorLock)
                {
                    _lockedInputMgr.EnableGameplayCameraInput(this);
                    _lockedInputMgr.HideCursor(this);
                }
            }
            _lockedInputMgr = null;
            _hasCursorLock = false;
            _hasTypingInputLock = false;
        }

        // =========================================================================
        // Canvas & Hierarchy Construction
        // =========================================================================

        private void BuildCanvasHierarchy()
        {
            var canvasGo = new GameObject("WobblyLifeDecrypted_Canvas");
            DontDestroyOnLoad(canvasGo);
            canvasGo.hideFlags = HideFlags.HideAndDontSave;

            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 500;

            _scaler = canvasGo.AddComponent<CanvasScaler>();
            _scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            _scaler.referenceResolution = new Vector2(1920f, 1080f);
            _scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            _scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();
            _canvasRect = canvasGo.GetComponent<RectTransform>();

            BuildHudToasts();
            BuildHudCompassBanner();
            BuildHudWorldWaypoint();
            BuildMainWindow();
        }

        private void ApplyUiScale(float scale)
        {
            float clamped = Mathf.Clamp(scale, 0.85f, 1.30f);
            if (_scaler != null)
            {
                _scaler.referenceResolution = new Vector2(1920f / clamped, 1080f / clamped);
            }
            foreach (var item in _scaleButtons)
            {
                bool active = Mathf.Abs(item.Scale - clamped) < 0.03f;
                item.Fx.SetForcedActive(active);
            }
        }

        private void BuildMainWindow()
        {
            var outerImg = WobblyTheme.CreateSlicedImage("MainWindow", _canvas.transform, WobblyTheme.PanelOuterSprite);
            _mainWindowGo = outerImg.gameObject;
            _mainWindowRect = outerImg.rectTransform;
            _mainWindowRect.anchorMin = new Vector2(0.5f, 0.5f);
            _mainWindowRect.anchorMax = new Vector2(0.5f, 0.5f);
            _mainWindowRect.pivot = new Vector2(0.5f, 0.5f);
            _mainWindowRect.sizeDelta = new Vector2(600f, 650f);
            _mainWindowRect.anchoredPosition = new Vector2(-580f, 20f);

            var rootLayout = _mainWindowGo.AddComponent<VerticalLayoutGroup>();
            rootLayout.padding = new RectOffset(16, 16, 14, 14);
            rootLayout.spacing = 10f;
            rootLayout.childControlWidth = true;
            rootLayout.childControlHeight = true;
            rootLayout.childForceExpandWidth = true;
            rootLayout.childForceExpandHeight = false;

            BuildHeaderBar(_mainWindowRect);
            BuildStatusAndProgressBar(_mainWindowRect);
            BuildTabBar(_mainWindowRect);

            // Tab content host
            var contentHost = WobblyTheme.CreateRect("TabContentHost", _mainWindowRect);
            var hostLe = contentHost.AddComponent<LayoutElement>();
            hostLe.flexibleHeight = 1f;
            hostLe.flexibleWidth = 1f;

            _tabPages[0] = BuildConnectAndChatTab(contentHost.transform);
            _tabPages[1] = BuildChecksTab(contentHost.transform);
            _tabPages[2] = BuildHintsTab(contentHost.transform);
            _tabPages[3] = BuildToolsAndUnlocksTab(contentHost.transform);
            _tabPages[4] = BuildAssistAndUiTab(contentHost.transform);
        }

        private void BuildHeaderBar(Transform parent)
        {
            var headerImg = WobblyTheme.CreateSlicedImage("HeaderBar", parent, WobblyTheme.HeaderBarSprite);
            var le = headerImg.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 46f;
            le.minHeight = 46f;

            var dragger = headerImg.gameObject.AddComponent<WobblyWindowDragger>();
            dragger.Configure(_mainWindowRect, _canvasRect);

            var hlg = headerImg.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(14, 10, 6, 6);
            hlg.spacing = 10f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            // Status dot
            var dotGo = WobblyTheme.CreateRect("StatusDot", headerImg.transform);
            _statusDotImg = dotGo.AddComponent<Image>();
            _statusDotImg.sprite = WobblyTheme.CircleDotSprite;
            _statusDotImg.color = WobblyTheme.StatusDisconnected;
            var dotLe = dotGo.AddComponent<LayoutElement>();
            dotLe.preferredWidth = 14f;
            dotLe.preferredHeight = 14f;

            // Title
            var titleTmp = WobblyTheme.CreateLabel(
                "Title",
                headerImg.transform,
                "Wobbly Life Decrypted",
                19f,
                WobblyTheme.TextLight,
                TextAlignmentOptions.MidlineLeft,
                bold: true,
                outlined: true
            );
            var titleLe = titleTmp.gameObject.AddComponent<LayoutElement>();
            titleLe.flexibleWidth = 1f;

            // Version & keybind hint
            var verTmp = WobblyTheme.CreateLabel(
                "VersionHint",
                headerImg.transform,
                $"v{Plugin.PluginVersion}  [{Plugin.Instance.ToggleUiKey.Value}]",
                12.5f,
                WobblyTheme.TextCream,
                TextAlignmentOptions.MidlineRight,
                bold: true,
                outlined: true
            );
            var verLe = verTmp.gameObject.AddComponent<LayoutElement>();
            verLe.preferredWidth = 120f;

            // Close button
            WobblyTheme.CreateButton(
                "CloseBtn",
                headerImg.transform,
                "X",
                WobblyButtonVariant.DangerRed,
                () => SetWindowVisible(false),
                height: 30f,
                fontSize: 15f,
                fixedWidth: 34f
            );
        }

        private void BuildStatusAndProgressBar(Transform parent)
        {
            var card = WobblyTheme.CreateSlicedImage("StatusCard", parent, WobblyTheme.WellSprite);
            var vlg = card.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(12, 12, 8, 8);
            vlg.spacing = 6f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            _statusLabel = WobblyTheme.CreateLabel("StatusText", card.transform, "Status: Disconnected", 13.5f, WobblyTheme.TextCream, TextAlignmentOptions.MidlineLeft, bold: true, outlined: true);

            _progressSectionGo = WobblyTheme.CreateRect("ProgressSection", card.transform);
            var progVlg = _progressSectionGo.AddComponent<VerticalLayoutGroup>();
            progVlg.spacing = 5f;
            progVlg.childControlWidth = true;
            progVlg.childControlHeight = true;
            progVlg.childForceExpandWidth = true;
            progVlg.childForceExpandHeight = false;

            _saveAndChecksLabel = WobblyTheme.CreateLabel("SaveChecks", _progressSectionGo.transform, "", 12.5f, WobblyTheme.TextGold, TextAlignmentOptions.MidlineLeft, bold: true, outlined: true);

            // Goal Progress Bar
            var trackImg = WobblyTheme.CreateSlicedImage("GoalTrack", _progressSectionGo.transform, WobblyTheme.ProgressTrackSprite);
            var trackLe = trackImg.gameObject.AddComponent<LayoutElement>();
            trackLe.preferredHeight = 24f;
            trackLe.minHeight = 24f;

            var fillGo = WobblyTheme.CreateRect("GoalFill", trackImg.transform);
            _goalFillImg = fillGo.AddComponent<Image>();
            _goalFillImg.sprite = WobblyTheme.ProgressFillBlueSprite;
            _goalFillImg.type = Image.Type.Sliced;
            var fillRt = _goalFillImg.rectTransform;
            fillRt.anchorMin = new Vector2(0f, 0f);
            fillRt.anchorMax = new Vector2(0f, 1f);
            fillRt.offsetMin = new Vector2(3f, 3f);
            fillRt.offsetMax = new Vector2(-3f, -3f);

            _goalLabel = WobblyTheme.CreateLabel("GoalText", trackImg.transform, "", 12.5f, WobblyTheme.TextLight, TextAlignmentOptions.Center, bold: true, outlined: true);
            WobblyTheme.StretchFill(_goalLabel.rectTransform, 8f, 0f, 8f, 0f);

            _progressSectionGo.SetActive(false);
        }

        private void BuildTabBar(Transform parent)
        {
            var barGo = WobblyTheme.CreateRect("TabBar", parent);
            var le = barGo.AddComponent<LayoutElement>();
            le.preferredHeight = 38f;
            le.minHeight = 38f;

            var hlg = barGo.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 6f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            for (int i = 0; i < TabTitles.Length; i++)
            {
                int tabIndex = i;
                var btn = WobblyTheme.CreateButton(
                    $"Tab_{i}",
                    barGo.transform,
                    TabTitles[i],
                    WobblyButtonVariant.Tab,
                    () => SelectTab(tabIndex),
                    height: 36f,
                    fontSize: 13.5f
                );
                _tabButtons[i] = btn;
                _tabFx[i] = btn.GetComponent<WobblyButtonFx>();
                _tabLabels[i] = btn.GetComponentInChildren<TextMeshProUGUI>();
            }
        }

        private void SelectTab(int index)
        {
            _activeTab = Mathf.Clamp(index, 0, _tabPages.Length - 1);
            for (int i = 0; i < _tabPages.Length; i++)
            {
                if (_tabPages[i] != null)
                {
                    _tabPages[i].SetActive(i == _activeTab);
                }
                if (_tabFx[i] != null)
                {
                    _tabFx[i].SetForcedActive(i == _activeTab);
                }
            }
            if (_activeTab == 0 && Plugin.Instance?.Session != null)
            {
                Plugin.Instance.Session.UnreadChatCount = 0;
            }
            _nextUiSyncTime = 0f;
            _nextTrackerRefreshTime = 0f;
        }

        // ---------------- Tab 0: Connect & Chat ----------------

        private GameObject BuildConnectAndChatTab(Transform parent)
        {
            var page = CreateTabPageRoot("Tab_ConnectChat", parent);

            // Disconnected form card
            var formCard = WobblyTheme.CreateSlicedImage("ConnectCard", page.transform, WobblyTheme.CardSprite);
            _disconnectedCardGo = formCard.gameObject;
            var formVlg = formCard.gameObject.AddComponent<VerticalLayoutGroup>();
            formVlg.padding = new RectOffset(12, 12, 10, 10);
            formVlg.spacing = 7f;
            formVlg.childControlWidth = true;
            formVlg.childControlHeight = true;
            formVlg.childForceExpandWidth = true;
            formVlg.childForceExpandHeight = false;

            _hostField = AddLabeledInputRow(formCard.transform, "Host", "archipelago.gg (or paste archipelago://...)", Plugin.Instance.LastHost.Value, isPassword: false);
            _portField = AddLabeledInputRow(formCard.transform, "Port", "38281", Plugin.Instance.LastPort.Value.ToString(), isPassword: false);
            _slotField = AddLabeledInputRow(formCard.transform, "Slot", "WobblyPlayer", Plugin.Instance.LastSlot.Value, isPassword: false);
            _passwordField = AddLabeledInputRow(formCard.transform, "Password", "(optional)", Plugin.Instance.LastPassword.Value, isPassword: true);

            _hostField.onValueChanged.AddListener(OnHostFieldChanged);

            WobblyTheme.CreateButton(
                "ConnectBtn",
                formCard.transform,
                "Connect to Archipelago",
                WobblyButtonVariant.PrimaryGreen,
                OnConnectClicked,
                height: 38f,
                fontSize: 15f
            );

            // Connected bar card
            var connCard = WobblyTheme.CreateSlicedImage("ConnectedCard", page.transform, WobblyTheme.CardSprite);
            _connectedCardGo = connCard.gameObject;
            var connHlg = connCard.gameObject.AddComponent<HorizontalLayoutGroup>();
            connHlg.padding = new RectOffset(12, 12, 8, 8);
            connHlg.spacing = 10f;
            connHlg.childAlignment = TextAnchor.MiddleLeft;
            connHlg.childControlWidth = true;
            connHlg.childControlHeight = true;
            connHlg.childForceExpandWidth = false;
            connHlg.childForceExpandHeight = false;

            _connectedSummaryLabel = WobblyTheme.CreateLabel("ConnectedSummary", connCard.transform, "Connected", 13.5f, WobblyTheme.TextCream, TextAlignmentOptions.MidlineLeft, bold: true, outlined: true);
            _connectedSummaryLabel.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            WobblyTheme.CreateButton(
                "DisconnectBtn",
                connCard.transform,
                "Disconnect",
                WobblyButtonVariant.DangerRed,
                () => Plugin.Instance?.Session?.Disconnect(restoreVanillaSaves: true),
                height: 32f,
                fontSize: 13.5f,
                fixedWidth: 120f
            );
            _connectedCardGo.SetActive(false);

            // Chat header + filter chips
            var chatHdrRow = WobblyTheme.CreateRect("ChatHeaderRow", page.transform);
            chatHdrRow.AddComponent<LayoutElement>().preferredHeight = 26f;
            var chatHdrHlg = chatHdrRow.AddComponent<HorizontalLayoutGroup>();
            chatHdrHlg.spacing = 6f;
            chatHdrHlg.childAlignment = TextAnchor.MiddleLeft;
            chatHdrHlg.childControlWidth = true;
            chatHdrHlg.childControlHeight = true;
            chatHdrHlg.childForceExpandWidth = false;
            chatHdrHlg.childForceExpandHeight = true;

            var chatHdrTmp = WobblyTheme.CreateLabel("ChatHeader", chatHdrRow.transform, "Room Chat & !hint", 14f, WobblyTheme.TextGold, TextAlignmentOptions.MidlineLeft, bold: true, outlined: true);
            chatHdrTmp.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            foreach (var cf in ChatFilterChips)
            {
                string captured = cf;
                var btn = WobblyTheme.CreateButton(
                    $"ChatFilter_{cf}",
                    chatHdrRow.transform,
                    cf,
                    WobblyButtonVariant.SubtleDark,
                    () =>
                    {
                        _activeChatFilter = captured;
                        UpdateChatFilterChipVisuals();
                        _renderedChatCount = -1;
                        _nextUiSyncTime = 0f;
                    },
                    height: 24f,
                    fontSize: 11.5f,
                    fixedWidth: 54f
                );
                _chatFilterControls.Add((captured, btn, btn.GetComponent<WobblyButtonFx>()));
            }
            UpdateChatFilterChipVisuals();

            // Scrollable chat well
            _chatScroll = WobblyTheme.CreateScrollView("ChatScroll", page.transform, out _chatContent, minHeight: 150f);
            _chatBodyText = WobblyTheme.CreateLabel("ChatBody", _chatContent, "", 13f, WobblyTheme.TextCream, TextAlignmentOptions.TopLeft, bold: false, outlined: false);
            _chatBodyText.richText = true;

            // Chat input row
            _chatInputRowGo = WobblyTheme.CreateRect("ChatInputRow", page.transform);
            var chatRowLe = _chatInputRowGo.AddComponent<LayoutElement>();
            chatRowLe.preferredHeight = 36f;
            chatRowLe.minHeight = 36f;

            var chatHlg = _chatInputRowGo.AddComponent<HorizontalLayoutGroup>();
            chatHlg.spacing = 6f;
            chatHlg.childControlWidth = true;
            chatHlg.childControlHeight = true;
            chatHlg.childForceExpandWidth = false;
            chatHlg.childForceExpandHeight = true;

            _chatInputField = WobblyTheme.CreateInputField("ChatInput", _chatInputRowGo.transform, "Type message or !hint <item>...", "", isPassword: false, height: 34f, fontSize: 13.5f);

            WobblyTheme.CreateButton(
                "QuickHintBtn",
                _chatInputRowGo.transform,
                "!hint",
                WobblyButtonVariant.SubtleDark,
                () =>
                {
                    if (_chatInputField != null)
                    {
                        _chatInputField.text = "!hint ";
                        _chatInputField.ActivateInputField();
                        _chatInputField.caretPosition = _chatInputField.text.Length;
                    }
                },
                height: 34f,
                fontSize: 13f,
                fixedWidth: 64f
            );

            WobblyTheme.CreateButton(
                "SendChatBtn",
                _chatInputRowGo.transform,
                "Send",
                WobblyButtonVariant.PrimaryGreen,
                SubmitChatInput,
                height: 34f,
                fontSize: 13.5f,
                fixedWidth: 74f
            );

            _chatInputRowGo.SetActive(false);
            return page;
        }

        // ---------------- Tab 1: Checks ----------------

        private GameObject BuildChecksTab(Transform parent)
        {
            var page = CreateTabPageRoot("Tab_Checks", parent);

            var discCard = WobblyTheme.CreateSlicedImage("TrackerDisconnected", page.transform, WobblyTheme.WellSprite);
            _trackerDisconnectedGo = discCard.gameObject;
            var discLe = _trackerDisconnectedGo.AddComponent<LayoutElement>();
            discLe.preferredHeight = 76f;
            var discTmp = WobblyTheme.CreateLabel(
                "DiscLabel",
                discCard.transform,
                "Connect to an Archipelago room to view your remaining checks.",
                14f,
                WobblyTheme.TextCream,
                TextAlignmentOptions.Center,
                bold: true,
                outlined: true
            );
            WobblyTheme.StretchFill(discTmp.rectTransform, 14f, 10f, 14f, 10f);

            _trackerConnectedGo = WobblyTheme.CreateRect("TrackerConnected", page.transform);
            var connLe = _trackerConnectedGo.AddComponent<LayoutElement>();
            connLe.flexibleHeight = 1f;
            connLe.flexibleWidth = 1f;
            var connVlg = _trackerConnectedGo.AddComponent<VerticalLayoutGroup>();
            connVlg.spacing = 7f;
            connVlg.childControlWidth = true;
            connVlg.childControlHeight = true;
            connVlg.childForceExpandWidth = true;
            connVlg.childForceExpandHeight = false;

            // Search + Clear Pin row
            var filterRow = WobblyTheme.CreateRect("FilterRow", _trackerConnectedGo.transform);
            filterRow.AddComponent<LayoutElement>().preferredHeight = 34f;
            var filterHlg = filterRow.AddComponent<HorizontalLayoutGroup>();
            filterHlg.spacing = 6f;
            filterHlg.childControlWidth = true;
            filterHlg.childControlHeight = true;
            filterHlg.childForceExpandWidth = false;
            filterHlg.childForceExpandHeight = true;

            _trackerFilterField = WobblyTheme.CreateInputField("TrackerFilter", filterRow.transform, "Filter checks by name or type...", "", isPassword: false, height: 34f, fontSize: 13.5f);
            _trackerFilterField.onValueChanged.AddListener(_ => _nextTrackerRefreshTime = 0f);

            _clearPinButton = WobblyTheme.CreateButton(
                "ClearPinBtn",
                filterRow.transform,
                "Clear Pin",
                WobblyButtonVariant.DangerRed,
                () =>
                {
                    Plugin.Instance?.Compass?.ClearPin();
                    _nextTrackerRefreshTime = 0f;
                },
                height: 34f,
                fontSize: 12.5f,
                fixedWidth: 88f
            );
            _clearPinButton.gameObject.SetActive(false);

            // Category filter chips
            var chipsRow = WobblyTheme.CreateRect("CategoryChips", _trackerConnectedGo.transform);
            chipsRow.AddComponent<LayoutElement>().preferredHeight = 28f;
            var chipsHlg = chipsRow.AddComponent<HorizontalLayoutGroup>();
            chipsHlg.spacing = 4f;
            chipsHlg.childControlWidth = true;
            chipsHlg.childControlHeight = true;
            chipsHlg.childForceExpandWidth = true;
            chipsHlg.childForceExpandHeight = true;

            foreach (var cat in CategoryChips)
            {
                string captured = cat;
                var btn = WobblyTheme.CreateButton(
                    $"Chip_{cat}",
                    chipsRow.transform,
                    cat,
                    WobblyButtonVariant.SubtleDark,
                    () =>
                    {
                        _activeCategory = captured;
                        UpdateCategoryChipVisuals();
                        _nextTrackerRefreshTime = 0f;
                    },
                    height: 26f,
                    fontSize: 11.5f
                );
                _categoryChipControls.Add((captured, btn, btn.GetComponent<WobblyButtonFx>()));
            }
            UpdateCategoryChipVisuals();

            _trackerCountLabel = WobblyTheme.CreateLabel("TrackerCount", _trackerConnectedGo.transform, "Remaining checks:", 12.5f, WobblyTheme.TextCream, TextAlignmentOptions.MidlineLeft, bold: true, outlined: true);

            WobblyTheme.CreateScrollView("TrackerScroll", _trackerConnectedGo.transform, out _trackerContent, minHeight: 220f);

            // Pre-allocate pooled tracker rows
            for (int i = 0; i < MaxTrackerRows; i++)
            {
                _trackerRowPool.Add(CreateTrackerRow(_trackerContent));
            }

            _trackerConnectedGo.SetActive(false);
            return page;
        }

        private TrackerRowView CreateTrackerRow(Transform parent)
        {
            var rowBg = WobblyTheme.CreateSlicedImage("CheckRow", parent, WobblyTheme.CardSprite);
            var rowLe = rowBg.gameObject.AddComponent<LayoutElement>();
            rowLe.preferredHeight = 34f;
            rowLe.minHeight = 34f;

            var hlg = rowBg.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(8, 6, 3, 3);
            hlg.spacing = 6f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            var prefixTmp = WobblyTheme.CreateLabel("Prefix", rowBg.transform, "", 11.5f, WobblyTheme.TextGold, TextAlignmentOptions.MidlineLeft, bold: true, outlined: true);
            prefixTmp.enableWordWrapping = false;
            var prefixLe = prefixTmp.gameObject.AddComponent<LayoutElement>();
            prefixLe.preferredWidth = 86f;
            prefixLe.minWidth = 76f;

            var nameTmp = WobblyTheme.CreateLabel("Name", rowBg.transform, "", 13f, WobblyTheme.TextLight, TextAlignmentOptions.MidlineLeft, bold: true, outlined: true);
            nameTmp.enableWordWrapping = false;
            nameTmp.overflowMode = TextOverflowModes.Ellipsis;
            nameTmp.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            var view = new TrackerRowView
            {
                Root = rowBg.gameObject,
                PrefixLabel = prefixTmp,
                NameLabel = nameTmp
            };

            view.TrackButton = WobblyTheme.CreateButton(
                "TrackBtn",
                rowBg.transform,
                "Track",
                WobblyButtonVariant.Amber,
                () =>
                {
                    if (view.BoundLocation == null) return;
                    var compass = Plugin.Instance?.Compass;
                    if (compass == null) return;
                    if (compass.PinnedLocationId == view.BoundLocation.LocationId)
                    {
                        compass.ClearPin();
                    }
                    else
                    {
                        compass.PinLocation(view.BoundLocation.LocationId);
                    }
                    _nextTrackerRefreshTime = 0f;
                },
                height: 26f,
                fontSize: 11.5f,
                fixedWidth: 62f
            );
            view.TrackFx = view.TrackButton.GetComponent<WobblyButtonFx>();
            view.TrackBtnLabel = view.TrackButton.GetComponentInChildren<TextMeshProUGUI>();

            view.HintButton = WobblyTheme.CreateButton(
                "HintBtn",
                rowBg.transform,
                "Hint",
                WobblyButtonVariant.SubtleDark,
                () =>
                {
                    if (view.BoundLocation == null) return;
                    Plugin.Instance?.Session?.SendChat($"!hint_location {view.BoundLocation.Name}");
                },
                height: 26f,
                fontSize: 11.5f,
                fixedWidth: 50f
            );

            view.Root.SetActive(false);
            return view;
        }

        // ---------------- Tab 2: Hints ----------------

        private GameObject BuildHintsTab(Transform parent)
        {
            var page = CreateTabPageRoot("Tab_Hints", parent);

            var discCard = WobblyTheme.CreateSlicedImage("HintsDisconnected", page.transform, WobblyTheme.WellSprite);
            _hintsDisconnectedGo = discCard.gameObject;
            _hintsDisconnectedGo.AddComponent<LayoutElement>().preferredHeight = 76f;
            var discTmp = WobblyTheme.CreateLabel(
                "HintsDiscLabel",
                discCard.transform,
                "Connect to an Archipelago room to view your active hints.",
                14f,
                WobblyTheme.TextCream,
                TextAlignmentOptions.Center,
                bold: true,
                outlined: true
            );
            WobblyTheme.StretchFill(discTmp.rectTransform, 14f, 10f, 14f, 10f);

            _hintsConnectedGo = WobblyTheme.CreateRect("HintsConnected", page.transform);
            var connLe = _hintsConnectedGo.AddComponent<LayoutElement>();
            connLe.flexibleHeight = 1f;
            connLe.flexibleWidth = 1f;
            var connVlg = _hintsConnectedGo.AddComponent<VerticalLayoutGroup>();
            connVlg.spacing = 7f;
            connVlg.childControlWidth = true;
            connVlg.childControlHeight = true;
            connVlg.childForceExpandWidth = true;
            connVlg.childForceExpandHeight = false;

            _hintsSummaryLabel = WobblyTheme.CreateLabel(
                "HintsSummary",
                _hintsConnectedGo.transform,
                "Hint Points: 0 / 0",
                13.5f,
                WobblyTheme.TextGold,
                TextAlignmentOptions.MidlineLeft,
                bold: true,
                outlined: true
            );

            WobblyTheme.CreateScrollView("HintsScroll", _hintsConnectedGo.transform, out var hintsContent, minHeight: 240f);
            _hintsBodyText = WobblyTheme.CreateLabel("HintsBody", hintsContent, "", 13f, WobblyTheme.TextCream, TextAlignmentOptions.TopLeft, bold: false, outlined: false);
            _hintsBodyText.richText = true;

            _hintsConnectedGo.SetActive(false);
            return page;
        }

        // ---------------- Tab 3: Tools & Unlocks ----------------

        private GameObject BuildToolsAndUnlocksTab(Transform parent)
        {
            var page = CreateTabPageRoot("Tab_ToolsUnlocks", parent);
            WobblyTheme.CreateScrollView("ToolsScroll", page.transform, out var content, minHeight: 260f);

            // Fast-Travel Warps card
            var warpCard = CreateSectionCard(content, "Fast-Travel & Recovery", "Uses Wobbly Life's built-in Respawn system.");
            var warpRow = WobblyTheme.CreateRect("WarpBtns", warpCard);
            warpRow.AddComponent<LayoutElement>().preferredHeight = 36f;
            var warpHlg = warpRow.AddComponent<HorizontalLayoutGroup>();
            warpHlg.spacing = 6f;
            warpHlg.childControlWidth = true;
            warpHlg.childControlHeight = true;
            warpHlg.childForceExpandWidth = true;
            warpHlg.childForceExpandHeight = true;

            _warpBusBtn = WobblyTheme.CreateButton("WarpBus", warpRow.transform, "Nearest Bus Stop", WobblyButtonVariant.Amber, () => TryRespawn(-1), height: 34f, fontSize: 13f);
            _warpHouseBtn = WobblyTheme.CreateButton("WarpHouse", warpRow.transform, "Owned House", WobblyButtonVariant.Amber, () => TryRespawn(-2), height: 34f, fontSize: 13f);
            _warpStartBtn = WobblyTheme.CreateButton("WarpStart", warpRow.transform, "Island Start", WobblyButtonVariant.Amber, () => TryRespawn(-3), height: 34f, fontSize: 13f);

            // EnergyLink card
            var energyCard = CreateSectionCard(content, "EnergyLink Cash Pool", "Share cash across your Archipelago multiworld.");
            _energyCardGo = energyCard.gameObject;
            _energyBalanceLabel = WobblyTheme.CreateLabel("EnergyBalance", energyCard, "Pool: $0 (0.00 GJ)", 14f, WobblyTheme.TextGold, TextAlignmentOptions.MidlineLeft, bold: true, outlined: true);

            var energyRow = WobblyTheme.CreateRect("EnergyBtns", energyCard);
            energyRow.AddComponent<LayoutElement>().preferredHeight = 36f;
            var energyHlg = energyRow.AddComponent<HorizontalLayoutGroup>();
            energyHlg.spacing = 8f;
            energyHlg.childControlWidth = true;
            energyHlg.childControlHeight = true;
            energyHlg.childForceExpandWidth = true;
            energyHlg.childForceExpandHeight = true;

            _depositBtn = WobblyTheme.CreateButton("DepositBtn", energyRow.transform, "Deposit $50", WobblyButtonVariant.PrimaryGreen, () =>
            {
                if (ItemGrantService.IsGameplayReady(out var controller, out _))
                {
                    Plugin.Instance?.Session?.DepositEnergyLinkCash(50, controller);
                }
            }, height: 34f, fontSize: 13.5f);

            _withdrawBtn = WobblyTheme.CreateButton("WithdrawBtn", energyRow.transform, "Withdraw $50", WobblyButtonVariant.Amber, () =>
            {
                if (ItemGrantService.IsGameplayReady(out var controller, out _))
                {
                    Plugin.Instance?.Session?.WithdrawEnergyLinkCash(50, controller);
                }
            }, height: 34f, fontSize: 13.5f);
            _energyCardGo.SetActive(false);

            // Progression & Unlocks card
            var unlocksCard = CreateSectionCard(content, "Unlocked Progression", "Key licenses and traversal abilities received from Archipelago.");
            _unlocksCardGo = unlocksCard.gameObject;
            _spaceLicenseLabel = WobblyTheme.CreateLabel("SpaceLicense", unlocksCard, "Space License: Locked", 13.5f, WobblyTheme.TextCream, TextAlignmentOptions.MidlineLeft, bold: true, outlined: true);
            _vehicleLicensesLabel = WobblyTheme.CreateLabel("VehicleLicenses", unlocksCard, "", 13f, WobblyTheme.TextCream, TextAlignmentOptions.MidlineLeft, bold: false, outlined: false);
            _abilitiesLabel = WobblyTheme.CreateLabel("Abilities", unlocksCard, "Unlocked Abilities (0): None yet", 13f, WobblyTheme.TextCream, TextAlignmentOptions.MidlineLeft, bold: false, outlined: false);
            _unlocksCardGo.SetActive(false);

            return page;
        }

        // ---------------- Tab 3: Assist & UI ----------------

        private GameObject BuildAssistAndUiTab(Transform parent)
        {
            var page = CreateTabPageRoot("Tab_AssistUi", parent);
            WobblyTheme.CreateScrollView("AssistScroll", page.transform, out var content, minHeight: 260f);

            // Optional Assist Helpers card
            var assistCard = CreateSectionCard(
                content,
                "Optional Assist Helpers (Off by Default)",
                "All real-time GPS and radar helpers are strictly optional so you can play completely vanilla or enable only what you like."
            );

            _compassToggleRow = AddToggleRow(
                assistCard,
                "Nearest-Check Compass HUD",
                "Shows a top-center GPS banner with direction and distance to the nearest or pinned check.",
                () =>
                {
                    Plugin.Instance.ShowCompassHud.Value = !Plugin.Instance.ShowCompassHud.Value;
                    SyncAssistToggleVisuals();
                    _nextTrackerRefreshTime = 0f;
                }
            );

            _waypointToggleRow = AddToggleRow(
                assistCard,
                "3D In-World Waypoint Marker",
                "Shows a floating diamond marker in the 3D world pointing toward the active or pinned check.",
                () =>
                {
                    Plugin.Instance.ShowWorldWaypoint.Value = !Plugin.Instance.ShowWorldWaypoint.Value;
                    SyncAssistToggleVisuals();
                    _nextTrackerRefreshTime = 0f;
                }
            );

            _radarToggleRow = AddToggleRow(
                assistCard,
                "Check Tracker Live Distance Radar",
                "Sorts the Checks tab by live distance to you and shows [distance & compass direction].",
                () =>
                {
                    Plugin.Instance.ShowTrackerDistances.Value = !Plugin.Instance.ShowTrackerDistances.Value;
                    SyncAssistToggleVisuals();
                    _nextTrackerRefreshTime = 0f;
                }
            );

            // UI Preferences card
            var uiCard = CreateSectionCard(
                content,
                "Interface Preferences",
                $"Press {Plugin.Instance.ToggleUiKey.Value} anytime to open or hide this menu."
            );

            _toastsToggleRow = AddToggleRow(
                uiCard,
                "Notification Toasts",
                "Show Wobbly-styled popups in the top-right when items are received or checks are sent.",
                () =>
                {
                    Plugin.Instance.ShowItemToasts.Value = !Plugin.Instance.ShowItemToasts.Value;
                    SyncAssistToggleVisuals();
                }
            );

            _notifLevelRow = AddToggleRow(
                uiCard,
                "Toast Verbosity",
                "Cycle between All (items, hints & chat), Items & Hints only, or Off.",
                () =>
                {
                    string cur = Plugin.Instance.NotificationLevel.Value;
                    Plugin.Instance.NotificationLevel.Value = cur == "All" ? "ItemsAndHints" : (cur == "ItemsAndHints" ? "Off" : "All");
                    SyncAssistToggleVisuals();
                }
            );

            _toastSoundsRow = AddToggleRow(
                uiCard,
                "Notification Sound Cues",
                "Play a gentle UI sound when receiving progression items, hints, or traps.",
                () =>
                {
                    Plugin.Instance.ToastSounds.Value = !Plugin.Instance.ToastSounds.Value;
                    SyncAssistToggleVisuals();
                }
            );

            _livePosRow = AddToggleRow(
                uiCard,
                "Web Live Map Position Sync",
                "Publish your world & coordinates to Archipelago DataStorage for the website Live Map.",
                () =>
                {
                    Plugin.Instance.PublishLiveMapPosition.Value = !Plugin.Instance.PublishLiveMapPosition.Value;
                    SyncAssistToggleVisuals();
                }
            );

            // UI Scale selector
            var scaleLabel = WobblyTheme.CreateLabel("ScaleTitle", uiCard, "UI Scale", 13.5f, WobblyTheme.TextGold, TextAlignmentOptions.MidlineLeft, bold: true, outlined: true);
            scaleLabel.gameObject.AddComponent<LayoutElement>().preferredHeight = 20f;

            var scaleRow = WobblyTheme.CreateRect("ScaleRow", uiCard);
            scaleRow.AddComponent<LayoutElement>().preferredHeight = 32f;
            var scaleHlg = scaleRow.AddComponent<HorizontalLayoutGroup>();
            scaleHlg.spacing = 6f;
            scaleHlg.childControlWidth = true;
            scaleHlg.childControlHeight = true;
            scaleHlg.childForceExpandWidth = true;
            scaleHlg.childForceExpandHeight = true;

            foreach (float preset in ScalePresets)
            {
                float captured = preset;
                var btn = WobblyTheme.CreateButton(
                    $"Scale_{Mathf.RoundToInt(preset * 100)}",
                    scaleRow.transform,
                    $"{Mathf.RoundToInt(preset * 100)}%",
                    WobblyButtonVariant.SubtleDark,
                    () =>
                    {
                        Plugin.Instance.UiScale.Value = captured;
                        ApplyUiScale(captured);
                    },
                    height: 30f,
                    fontSize: 13f
                );
                _scaleButtons.Add((captured, btn, btn.GetComponent<WobblyButtonFx>()));
            }

            return page;
        }

        // =========================================================================
        // HUD Elements (Toasts, Optional Compass, Optional 3D Waypoint)
        // =========================================================================

        private void BuildHudToasts()
        {
            var container = WobblyTheme.CreateRect("ToastContainer", _canvas.transform);
            var rt = container.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-20f, -20f);
            rt.sizeDelta = new Vector2(410f, 360f);

            var vlg = container.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 7f;
            vlg.childAlignment = TextAnchor.UpperRight;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            for (int i = 0; i < MaxToastSlots; i++)
            {
                var pill = WobblyTheme.CreateSlicedImage($"Toast_{i}", container.transform, WobblyTheme.HudPillSprite);
                pill.raycastTarget = false;
                var le = pill.gameObject.AddComponent<LayoutElement>();
                le.preferredHeight = 36f;
                le.minHeight = 36f;

                var cg = pill.gameObject.AddComponent<CanvasGroup>();
                cg.blocksRaycasts = false;
                cg.interactable = false;

                var hlg = pill.gameObject.AddComponent<HorizontalLayoutGroup>();
                hlg.padding = new RectOffset(10, 12, 5, 5);
                hlg.spacing = 9f;
                hlg.childAlignment = TextAnchor.MiddleLeft;
                hlg.childControlWidth = true;
                hlg.childControlHeight = true;
                hlg.childForceExpandWidth = false;
                hlg.childForceExpandHeight = false;

                var barGo = WobblyTheme.CreateRect("Accent", pill.transform);
                var barImg = barGo.AddComponent<Image>();
                barImg.sprite = WobblyTheme.CircleDotSprite;
                barImg.raycastTarget = false;
                var barLe = barGo.AddComponent<LayoutElement>();
                barLe.preferredWidth = 10f;
                barLe.preferredHeight = 10f;

                var label = WobblyTheme.CreateLabel("Text", pill.transform, "", 13.5f, WobblyTheme.TextLight, TextAlignmentOptions.MidlineLeft, bold: true, outlined: true);
                label.enableWordWrapping = false;
                label.overflowMode = TextOverflowModes.Ellipsis;
                label.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

                pill.gameObject.SetActive(false);
                _toastSlots.Add(new ToastSlotView
                {
                    Root = pill.gameObject,
                    Group = cg,
                    AccentBar = barImg,
                    Label = label
                });
            }
        }

        private void BuildHudCompassBanner()
        {
            var pill = WobblyTheme.CreateSlicedImage("CompassBanner", _canvas.transform, WobblyTheme.HudPillSprite);
            pill.raycastTarget = false;
            _compassBannerGo = pill.gameObject;

            var rt = pill.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -14f);
            rt.sizeDelta = new Vector2(560f, 38f);

            var hlg = pill.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(16, 16, 6, 6);
            hlg.spacing = 10f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            var dotGo = WobblyTheme.CreateRect("CompassDot", pill.transform);
            _compassAccentDot = dotGo.AddComponent<Image>();
            _compassAccentDot.sprite = WobblyTheme.CircleDotSprite;
            _compassAccentDot.raycastTarget = false;
            var dotLe = dotGo.AddComponent<LayoutElement>();
            dotLe.preferredWidth = 11f;
            dotLe.preferredHeight = 11f;

            _compassBannerLabel = WobblyTheme.CreateLabel("BannerText", pill.transform, "", 14.5f, WobblyTheme.TextLight, TextAlignmentOptions.MidlineLeft, bold: true, outlined: true);
            _compassBannerLabel.enableWordWrapping = false;
            _compassBannerLabel.overflowMode = TextOverflowModes.Ellipsis;
            _compassBannerLabel.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            _compassBannerGo.SetActive(false);
        }

        private void BuildHudWorldWaypoint()
        {
            var pill = WobblyTheme.CreateSlicedImage("WorldWaypoint", _canvas.transform, WobblyTheme.HudPillSprite);
            pill.raycastTarget = false;
            _waypointGo = pill.gameObject;
            _waypointRect = pill.rectTransform;
            _waypointRect.anchorMin = new Vector2(0.5f, 0.5f);
            _waypointRect.anchorMax = new Vector2(0.5f, 0.5f);
            _waypointRect.pivot = new Vector2(0.5f, 0.5f);
            _waypointRect.sizeDelta = new Vector2(240f, 32f);

            var hlg = pill.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(10, 12, 4, 4);
            hlg.spacing = 7f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            var dotGo = WobblyTheme.CreateRect("WaypointDot", pill.transform);
            _waypointDot = dotGo.AddComponent<Image>();
            _waypointDot.sprite = WobblyTheme.CircleDotSprite;
            _waypointDot.raycastTarget = false;
            var dotLe = dotGo.AddComponent<LayoutElement>();
            dotLe.preferredWidth = 9f;
            dotLe.preferredHeight = 9f;

            _waypointLabel = WobblyTheme.CreateLabel("WaypointText", pill.transform, "", 13f, WobblyTheme.TextLight, TextAlignmentOptions.MidlineLeft, bold: true, outlined: true);
            _waypointLabel.enableWordWrapping = false;
            _waypointLabel.overflowMode = TextOverflowModes.Ellipsis;
            _waypointLabel.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            _waypointGo.SetActive(false);
        }

        // =========================================================================
        // Dynamic Updates
        // =========================================================================

        private void RefreshMainWindowDynamicState()
        {
            var session = Plugin.Instance?.Session;
            if (session == null) return;

            // Header & status
            if (_statusDotImg != null)
            {
                _statusDotImg.color = session.IsConnected ? WobblyTheme.StatusConnected : WobblyTheme.StatusDisconnected;
            }
            if (_statusLabel != null)
            {
                _statusLabel.text = $"Status: {session.StatusMessage}";
            }

            bool showProgress = ApSaveContext.IsActive && session.IsConnected;
            if (_progressSectionGo != null)
            {
                _progressSectionGo.SetActive(showProgress);
            }
            if (showProgress)
            {
                _saveAndChecksLabel.text = $"Save: {ApSaveContext.SlotKey}   •   Checks: {session.CheckedCount} / {session.TotalLocations}";
                UpdateGoalProgressBar(session);
            }

            // Tab 0: Connect & Chat
            if (_disconnectedCardGo != null) _disconnectedCardGo.SetActive(!session.IsConnected);
            if (_connectedCardGo != null) _connectedCardGo.SetActive(session.IsConnected);
            if (_chatInputRowGo != null) _chatInputRowGo.SetActive(session.IsConnected);
            if (session.IsConnected && _connectedSummaryLabel != null)
            {
                _connectedSummaryLabel.text = $"Connected as {session.SlotName} ({session.CheckedCount}/{session.TotalLocations} checks)";
            }

            // Update unread badge on Connect & Chat tab
            int unread = _activeTab == 0 ? 0 : session.UnreadChatCount;
            if (_activeTab == 0 && session.UnreadChatCount > 0)
            {
                session.UnreadChatCount = 0;
            }
            if (unread != _lastUnreadBadge && _tabLabels[0] != null)
            {
                _lastUnreadBadge = unread;
                _tabLabels[0].text = unread > 0 ? $"Chat ({unread})" : TabTitles[0];
            }

            if (_activeTab == 0)
            {
                RefreshChatLog(session);
            }
            else if (_activeTab == 1)
            {
                RefreshChecksTab(session);
            }
            else if (_activeTab == 2)
            {
                RefreshHintsTab(session);
            }
            else if (_activeTab == 3)
            {
                RefreshToolsAndUnlocksTab(session);
            }
        }

        private void UpdateGoalProgressBar(ApSessionManager session)
        {
            var cfg = session.SlotConfig;
            float progress;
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
                    string bossPart = cfg.IncludeSpace ? $" | Boss: {(ApSaveContext.State.DefeatedVoidBoss ? "OK" : "-")}" : "";
                    label = $"All-Rounder: P {pCur}/{pReq} | M {mCur}/{mReq} | J {jCur}/{jReq}{bossPart}";
                    break;
                }
                default:
                    progress = session.TotalLocations > 0 ? Mathf.Clamp01((float)session.CheckedCount / session.TotalLocations) : 0f;
                    label = $"Goal ({cfg.Goal}): {session.CheckedCount}/{session.TotalLocations} checks";
                    break;
            }

            if (_goalFillImg != null)
            {
                _goalFillImg.gameObject.SetActive(progress > 0.001f);
                _goalFillImg.sprite = progress >= 1f ? WobblyTheme.ProgressFillGreenSprite : WobblyTheme.ProgressFillBlueSprite;
                var rt = _goalFillImg.rectTransform;
                rt.anchorMax = new Vector2(progress, 1f);
            }
            if (_goalLabel != null)
            {
                _goalLabel.text = label;
            }
        }

        private void RefreshChatLog(ApSessionManager session)
        {
            if (_chatBodyText == null) return;
            var history = session.ChatHistory;
            string tail = history.Count > 0 ? history[history.Count - 1].Text : "";
            if (history.Count == _renderedChatCount
                && string.Equals(tail, _lastChatTail, StringComparison.Ordinal)
                && string.Equals(_activeChatFilter, _lastChatFilterRendered, StringComparison.Ordinal))
            {
                return;
            }
            _renderedChatCount = history.Count;
            _lastChatTail = tail;
            _lastChatFilterRendered = _activeChatFilter;

            var filtered = new List<ChatLine>(history.Count);
            for (int i = 0; i < history.Count; i++)
            {
                var line = history[i];
                if (_activeChatFilter == "Mine" && !line.IsAboutMe) continue;
                if (_activeChatFilter == "Chat" && line.Category != ChatCategory.Chat && line.Category != ChatCategory.Hint) continue;
                filtered.Add(line);
            }

            if (filtered.Count == 0)
            {
                _chatBodyText.text = "<color=#EED8A6><i>No matching room messages yet. Connect to see items, checks, and !hint replies.</i></color>";
                return;
            }

            var sb = new System.Text.StringBuilder(filtered.Count * 48);
            for (int i = 0; i < filtered.Count; i++)
            {
                var line = filtered[i];
                string hex = ColorUtility.ToHtmlStringRGB(line.Color);
                string escaped = EscapeTmpRichText(line.Text ?? "");
                if (i > 0) sb.Append('\n');
                sb.Append("<color=#").Append(hex).Append('>').Append(escaped).Append("</color>");
            }
            _chatBodyText.text = sb.ToString();

            if (_chatScroll != null)
            {
                Canvas.ForceUpdateCanvases();
                _chatScroll.verticalNormalizedPosition = 0f;
            }
        }

        private void RefreshHintsTab(ApSessionManager session)
        {
            if (_hintsDisconnectedGo != null) _hintsDisconnectedGo.SetActive(!session.IsConnected);
            if (_hintsConnectedGo != null) _hintsConnectedGo.SetActive(session.IsConnected);
            if (!session.IsConnected) return;

            if (_renderedHintsVersion == session.HintsVersion && _renderedHintPoints == session.HintPoints)
            {
                return;
            }
            _renderedHintsVersion = session.HintsVersion;
            _renderedHintPoints = session.HintPoints;

            int unfoundForMe = 0;
            int unfoundForOthers = 0;
            int foundCount = 0;
            foreach (var h in session.Hints)
            {
                if (h.Found) foundCount++;
                else if (h.IsForMe) unfoundForMe++;
                else unfoundForOthers++;
            }

            _hintsSummaryLabel.text = $"Hint Points: {session.HintPoints} / {session.HintCost}   •   For Me: {unfoundForMe}  |  For Others: {unfoundForOthers}  |  Found: {foundCount}";

            if (session.Hints.Count == 0)
            {
                _hintsBodyText.text = "<color=#EED8A6><i>No hints yet. Use !hint &lt;item&gt; in Chat or click Hint on any check in the Checks tab.</i></color>";
                return;
            }

            var sb = new System.Text.StringBuilder(session.Hints.Count * 80);
            AppendHintSection(sb, "FOR ME (UNFOUND)", session.Hints.Where(h => !h.Found && h.IsForMe));
            AppendHintSection(sb, "FOR OTHERS (IN MY WORLD)", session.Hints.Where(h => !h.Found && !h.IsForMe));
            AppendHintSection(sb, "FOUND", session.Hints.Where(h => h.Found), muted: true);
            _hintsBodyText.text = sb.ToString();
        }

        private static void AppendHintSection(System.Text.StringBuilder sb, string header, IEnumerable<HintEntry> entries, bool muted = false)
        {
            var list = entries.ToList();
            if (list.Count == 0) return;

            if (sb.Length > 0) sb.Append("\n\n");
            sb.Append("<color=#FFE57F><b>").Append(header).Append(" (").Append(list.Count).Append(")</b></color>");
            foreach (var h in list)
            {
                string itemHex = muted ? "B8A88A" : ColorUtility.ToHtmlStringRGB(ApSessionManager.ColorForFlags(h.Flags));
                string metaHex = muted ? "96886F" : "FFF6D6";
                sb.Append("\n• <color=#").Append(itemHex).Append("><b>").Append(EscapeTmpRichText(h.ItemName)).Append("</b></color>");
                sb.Append("<color=#").Append(metaHex).Append(">  @  ").Append(EscapeTmpRichText(h.LocationName));
                if (h.IsForMe && !h.IsFromMe)
                {
                    sb.Append(" (").Append(EscapeTmpRichText(h.FinderName)).Append(")");
                }
                else if (!h.IsForMe)
                {
                    sb.Append(" -> ").Append(EscapeTmpRichText(h.ReceiverName));
                }
                sb.Append("</color>");
            }
        }

        private void RefreshChecksTab(ApSessionManager session)
        {
            if (_trackerDisconnectedGo != null) _trackerDisconnectedGo.SetActive(!session.IsConnected);
            if (_trackerConnectedGo != null) _trackerConnectedGo.SetActive(session.IsConnected);
            if (!session.IsConnected) return;

            var plugin = Plugin.Instance;
            bool radarEnabled = plugin.ShowTrackerDistances.Value;
            bool trackBtnAllowed = plugin.ShowCompassHud.Value || plugin.ShowWorldWaypoint.Value;
            long? pinnedId = plugin.Compass.PinnedLocationId;

            if (_clearPinButton != null)
            {
                _clearPinButton.gameObject.SetActive(pinnedId.HasValue);
            }

            bool inGame = ItemGrantService.IsGameplayReady(out _, out var character);
            Vector3 playerPos = inGame ? character.GetPlayerPosition() : Vector3.zero;
            string activeWorld = inGame && GameInstance.Instance.GetActiveLoadScene() == LoadScene.Space
                ? "space"
                : "wobbly_island";

            string filter = _trackerFilterField != null ? _trackerFilterField.text : "";
            float now = Time.unscaledTime;

            bool needsRefresh = now >= _nextTrackerRefreshTime
                || !string.Equals(filter, _lastTrackerFilter, StringComparison.Ordinal)
                || !string.Equals(_activeCategory, _lastTrackerCategory, StringComparison.Ordinal)
                || session.CheckedCount != _lastTrackerCheckedCount
                || !string.Equals(activeWorld, _lastTrackerWorld, StringComparison.Ordinal)
                || pinnedId != _lastTrackerPinnedId
                || radarEnabled != _lastTrackerRadarState
                || trackBtnAllowed != _lastTrackerTrackBtnState;

            if (!needsRefresh) return;

            _nextTrackerRefreshTime = now + (radarEnabled ? 0.5f : 2.0f);
            _lastTrackerFilter = filter;
            _lastTrackerCategory = _activeCategory;
            _lastTrackerCheckedCount = session.CheckedCount;
            _lastTrackerWorld = activeWorld;
            _lastTrackerPinnedId = pinnedId;
            _lastTrackerRadarState = radarEnabled;
            _lastTrackerTrackBtnState = trackBtnAllowed;

            var candidates = session.SlotConfig.LocationsById.Values
                .Where(l => !ApSaveContext.State.CheckedLocationIds.Contains(l.LocationId))
                .Where(l => MatchesCategory(l, _activeCategory))
                .Where(l => string.IsNullOrWhiteSpace(filter)
                    || l.Name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0
                    || l.Kind.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0);

            List<LocationEntry> ordered = (radarEnabled && inGame)
                ? candidates
                    .OrderBy(l => l.World == activeWorld ? 0 : 1)
                    .ThenBy(l => l.HasPosition ? (l.Position - playerPos).sqrMagnitude : float.MaxValue)
                    .ThenBy(l => l.Name)
                    .Take(MaxTrackerRows)
                    .ToList()
                : candidates
                    .OrderBy(l => l.World == activeWorld ? 0 : 1)
                    .ThenBy(l => l.Kind)
                    .ThenBy(l => l.Name)
                    .Take(MaxTrackerRows)
                    .ToList();

            int totalRemaining = Math.Max(0, session.TotalLocations - session.CheckedCount);
            string sortNote = (radarEnabled && inGame) ? "sorted by live distance" : "sorted A–Z";
            _trackerCountLabel.text = $"Remaining: showing {ordered.Count} of {totalRemaining} ({sortNote})";

            for (int i = 0; i < _trackerRowPool.Count; i++)
            {
                var row = _trackerRowPool[i];
                if (i >= ordered.Count)
                {
                    row.Root.SetActive(false);
                    row.BoundLocation = null;
                    continue;
                }

                var loc = ordered[i];
                row.BoundLocation = loc;
                row.Root.SetActive(true);

                if (radarEnabled && inGame && loc.HasPosition && loc.World == activeWorld)
                {
                    Vector3 delta = loc.Position - playerPos;
                    float dist = delta.magnitude;
                    float angle = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;
                    if (angle < 0f) angle += 360f;
                    string dir = Cardinals[Mathf.RoundToInt(angle / 45f) % 8];
                    row.PrefixLabel.text = $"{Mathf.RoundToInt(dist)}m {dir}";
                    row.PrefixLabel.color = WobblyTheme.AccentSky;
                }
                else
                {
                    row.PrefixLabel.text = loc.World == "space" ? "Space" : FormatKindBadge(loc.Kind);
                    row.PrefixLabel.color = WobblyTheme.TextGold;
                }

                row.NameLabel.text = loc.Name;

                bool canTrack = trackBtnAllowed && (loc.HasPosition || loc.Kind == "present");
                row.TrackButton.gameObject.SetActive(canTrack);
                if (canTrack)
                {
                    bool isPinned = pinnedId == loc.LocationId;
                    row.TrackBtnLabel.text = isPinned ? "Pinned" : "Track";
                    row.TrackFx.SetForcedActive(isPinned);
                }
            }
        }

        private void RefreshToolsAndUnlocksTab(ApSessionManager session)
        {
            bool ready = ItemGrantService.IsGameplayReady(out var controller, out _);
            SetButtonInteractable(_warpBusBtn, ready);
            SetButtonInteractable(_warpHouseBtn, ready);
            SetButtonInteractable(_warpStartBtn, ready);

            bool showEnergy = session.IsConnected && session.SlotConfig.EnergyLink;
            if (_energyCardGo != null) _energyCardGo.SetActive(showEnergy);
            if (showEnergy)
            {
                _energyBalanceLabel.text = $"Pool Balance: ${session.EnergyLinkDollars}  ({session.EnergyLinkBalance / 1_000_000_000.0:F2} GJ)";
                bool canTransact = controller != null;
                SetButtonInteractable(_depositBtn, canTransact);
                SetButtonInteractable(_withdrawBtn, canTransact);
            }

            bool hasSave = ApSaveContext.IsActive;
            if (_unlocksCardGo != null) _unlocksCardGo.SetActive(hasSave);
            if (hasSave)
            {
                bool hasSpace = ApSaveContext.State.HasSpaceLicense;
                _spaceLicenseLabel.text = $"Space License: {(hasSpace ? "Unlocked" : "Locked")}";
                _spaceLicenseLabel.color = hasSpace ? WobblyTheme.StatusConnected : WobblyTheme.TextCream;

                bool gateVehicles = session.SlotConfig.GateVehicles;
                _vehicleLicensesLabel.gameObject.SetActive(gateVehicles);
                if (gateVehicles)
                {
                    var vehicles = ApSaveContext.State.UnlockedVehicleLicenses.OrderBy(x => x).ToList();
                    _vehicleLicensesLabel.text = vehicles.Count > 0
                        ? $"Vehicle Licenses ({vehicles.Count}/6): {string.Join(", ", vehicles)}"
                        : "Vehicle Licenses (0/6): None yet";
                }

                var abilities = ApSaveContext.State.UnlockedAbilities.OrderBy(x => x).ToList();
                _abilitiesLabel.text = abilities.Count > 0
                    ? $"Traversal Abilities ({abilities.Count}): {string.Join(", ", abilities)}"
                    : "Traversal Abilities (0): None yet";
            }
        }

        private void UpdateToasts()
        {
            bool showToasts = Plugin.Instance != null && Plugin.Instance.ShowItemToasts.Value;
            var toasts = showToasts ? Plugin.Instance.Session?.Toasts : null;
            float now = Time.unscaledTime;

            for (int i = 0; i < _toastSlots.Count; i++)
            {
                var slot = _toastSlots[i];
                if (toasts == null || i >= toasts.Count)
                {
                    if (slot.Root.activeSelf)
                    {
                        slot.Root.SetActive(false);
                        slot.LastText = "";
                    }
                    continue;
                }

                var t = toasts[i];
                if (!slot.Root.activeSelf) slot.Root.SetActive(true);
                if (!string.Equals(slot.LastText, t.Text, StringComparison.Ordinal))
                {
                    slot.LastText = t.Text;
                    slot.Label.text = t.Text;
                    slot.Label.color = Color.Lerp(t.Color, Color.white, 0.25f);
                    slot.AccentBar.color = t.Color;
                }

                float age = now - t.CreatedTime;
                float remaining = t.ExpireTime - now;
                float fadeIn = age < 0.18f ? Mathf.Clamp01(age / 0.18f) : 1f;
                float fadeOut = remaining < 0.6f ? Mathf.Clamp01(remaining / 0.6f) : 1f;
                slot.Group.alpha = Mathf.Min(fadeIn, fadeOut);
            }
        }

        private void UpdateCompassHud()
        {
            if (_compassBannerGo == null) return;
            bool enabled = Plugin.Instance != null && Plugin.Instance.ShowCompassHud.Value;
            string banner = enabled ? Plugin.Instance.Compass?.CachedBanner : null;

            if (string.IsNullOrEmpty(banner))
            {
                if (_compassBannerGo.activeSelf)
                {
                    _compassBannerGo.SetActive(false);
                    _lastCompassText = "";
                }
                return;
            }

            if (!_compassBannerGo.activeSelf) _compassBannerGo.SetActive(true);
            bool pinned = Plugin.Instance.Compass.PinnedLocationId.HasValue;
            if (!string.Equals(_lastCompassText, banner, StringComparison.Ordinal) || _lastCompassPinned != pinned)
            {
                _lastCompassText = banner;
                _lastCompassPinned = pinned;
                _compassAccentDot.color = pinned ? WobblyTheme.TextGold : WobblyTheme.AccentSky;
                _compassBannerLabel.text = banner;
                _compassBannerLabel.color = pinned ? WobblyTheme.TextGold : WobblyTheme.TextLight;
            }
        }

        private void UpdateWorldWaypoint()
        {
            if (_waypointGo == null) return;
            bool enabled = Plugin.Instance != null && Plugin.Instance.ShowWorldWaypoint.Value;
            var compass = Plugin.Instance?.Compass;

            if (!enabled || compass == null || !compass.HasActiveTarget)
            {
                if (_waypointGo.activeSelf)
                {
                    _waypointGo.SetActive(false);
                    _lastWaypointText = "";
                }
                return;
            }

            var cam = Camera.main;
            if (cam == null)
            {
                if (_waypointGo.activeSelf) _waypointGo.SetActive(false);
                return;
            }

            Vector3 screenPos = cam.WorldToScreenPoint(compass.ActiveTargetPos + Vector3.up * 2f);
            if (screenPos.z <= 0.5f)
            {
                if (_waypointGo.activeSelf) _waypointGo.SetActive(false);
                return;
            }

            float clampedX = Mathf.Clamp(screenPos.x, 110f, Screen.width - 110f);
            float clampedY = Mathf.Clamp(screenPos.y, 60f, Screen.height - 70f);

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, new Vector2(clampedX, clampedY), null, out var localPos))
            {
                return;
            }

            if (!_waypointGo.activeSelf) _waypointGo.SetActive(true);
            bool pinned = compass.PinnedLocationId.HasValue;
            string text = $"{compass.ActiveTargetLabel} ({compass.ActiveTargetDistance}m)";
            if (!string.Equals(_lastWaypointText, text, StringComparison.Ordinal) || _lastWaypointPinned != pinned)
            {
                _lastWaypointText = text;
                _lastWaypointPinned = pinned;
                _waypointLabel.text = text;
                _waypointLabel.color = pinned ? WobblyTheme.TextGold : WobblyTheme.TextLight;
                _waypointDot.color = pinned ? WobblyTheme.TextGold : WobblyTheme.AccentSky;
                float pillWidth = Mathf.Clamp(text.Length * 8.2f + 42f, 160f, 360f);
                _waypointRect.sizeDelta = new Vector2(pillWidth, 32f);
            }

            _waypointRect.anchoredPosition = localPos;
        }

        // =========================================================================
        // Actions & Helpers
        // =========================================================================

        private void OnConnectClicked()
        {
            var session = Plugin.Instance?.Session;
            if (session == null) return;

            string host = (_hostField != null ? _hostField.text : "").Trim();
            string portStr = (_portField != null ? _portField.text : "").Trim();
            string slot = (_slotField != null ? _slotField.text : "").Trim();
            string password = _passwordField != null ? _passwordField.text : "";

            int port = int.TryParse(portStr, out var parsed) ? parsed : 38281;
            session.Connect(host, port, slot, password);
            _nextUiSyncTime = 0f;
        }

        private void OnHostFieldChanged(string value)
        {
            if (_suppressHostParse || string.IsNullOrWhiteSpace(value)) return;
            if (ApMessageFormatter.TryParseConnectionString(value, out string host, out int port, out string slot, out string password))
            {
                _suppressHostParse = true;
                try
                {
                    if (_hostField != null) _hostField.text = host;
                    if (_portField != null) _portField.text = port.ToString();
                    if (!string.IsNullOrEmpty(slot) && _slotField != null) _slotField.text = slot;
                    if (!string.IsNullOrEmpty(password) && _passwordField != null) _passwordField.text = password;
                }
                finally
                {
                    _suppressHostParse = false;
                }
            }
        }

        private bool IsConnectFieldFocused()
        {
            return (_hostField != null && _hostField.isFocused)
                || (_portField != null && _portField.isFocused)
                || (_slotField != null && _slotField.isFocused)
                || (_passwordField != null && _passwordField.isFocused);
        }

        private void NavigateChatHistory(int direction)
        {
            if (_chatInputField == null || _sentChatHistory.Count == 0) return;
            if (_sentChatCursor < 0)
            {
                _sentChatCursor = _sentChatHistory.Count;
            }
            _sentChatCursor = Mathf.Clamp(_sentChatCursor + direction, 0, _sentChatHistory.Count);
            _chatInputField.text = _sentChatCursor < _sentChatHistory.Count ? _sentChatHistory[_sentChatCursor] : "";
            _chatInputField.caretPosition = _chatInputField.text.Length;
        }

        private void SubmitChatInput()
        {
            if (_chatInputField == null) return;
            string msg = _chatInputField.text;
            if (string.IsNullOrWhiteSpace(msg)) return;
            string trimmed = msg.Trim();
            if (_sentChatHistory.Count == 0 || _sentChatHistory[_sentChatHistory.Count - 1] != trimmed)
            {
                _sentChatHistory.Add(trimmed);
                if (_sentChatHistory.Count > 40) _sentChatHistory.RemoveAt(0);
            }
            _sentChatCursor = _sentChatHistory.Count;
            Plugin.Instance?.Session?.SendChat(trimmed);
            _chatInputField.text = "";
            _chatInputField.ActivateInputField();
        }

        private static void TryRespawn(int option)
        {
            if (ItemGrantService.IsGameplayReady(out var controller, out _))
            {
                controller.ClientRequestRespawn(option);
            }
        }

        private void SyncAssistToggleVisuals()
        {
            var p = Plugin.Instance;
            if (p == null) return;
            SetToggleRowState(_compassToggleRow, p.ShowCompassHud.Value);
            SetToggleRowState(_waypointToggleRow, p.ShowWorldWaypoint.Value);
            SetToggleRowState(_radarToggleRow, p.ShowTrackerDistances.Value);
            SetToggleRowState(_toastsToggleRow, p.ShowItemToasts.Value);
            SetToggleRowState(_toastSoundsRow, p.ToastSounds.Value);
            SetToggleRowState(_livePosRow, p.PublishLiveMapPosition.Value);

            if (_notifLevelRow != null)
            {
                string lvl = p.NotificationLevel.Value;
                _notifLevelRow.StateLabel.text = lvl == "ItemsAndHints" ? "Items" : lvl;
                bool active = !string.Equals(lvl, "Off", StringComparison.OrdinalIgnoreCase);
                WobblyTheme.GetButtonSprites(active ? WobblyButtonVariant.PrimaryGreen : WobblyButtonVariant.SubtleDark, out var normal, out var hover);
                _notifLevelRow.Fx.SetSprites(normal, hover);
            }
        }

        private void UpdateChatFilterChipVisuals()
        {
            foreach (var chip in _chatFilterControls)
            {
                chip.Fx.SetForcedActive(string.Equals(chip.Filter, _activeChatFilter, StringComparison.Ordinal));
            }
        }

        private void UpdateCategoryChipVisuals()
        {
            foreach (var chip in _categoryChipControls)
            {
                chip.Fx.SetForcedActive(string.Equals(chip.Category, _activeCategory, StringComparison.Ordinal));
            }
        }

        private static GameObject CreateTabPageRoot(string name, Transform parent)
        {
            var go = WobblyTheme.CreateRect(name, parent);
            WobblyTheme.StretchFill(go.GetComponent<RectTransform>());
            var vlg = go.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 8f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            return go;
        }

        private static TMP_InputField AddLabeledInputRow(Transform parent, string label, string placeholder, string initialValue, bool isPassword)
        {
            var row = WobblyTheme.CreateRect($"Row_{label}", parent);
            row.AddComponent<LayoutElement>().preferredHeight = 34f;
            var hlg = row.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 8f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = true;

            var lbl = WobblyTheme.CreateLabel("Lbl", row.transform, $"{label}:", 14f, WobblyTheme.TextLight, TextAlignmentOptions.MidlineLeft, bold: true, outlined: true);
            var lblLe = lbl.gameObject.AddComponent<LayoutElement>();
            lblLe.preferredWidth = 86f;
            lblLe.minWidth = 86f;

            return WobblyTheme.CreateInputField($"Input_{label}", row.transform, placeholder, initialValue, isPassword, height: 34f, fontSize: 13.5f);
        }

        private static Transform CreateSectionCard(Transform parent, string title, string subtitle)
        {
            var card = WobblyTheme.CreateSlicedImage($"Card_{title}", parent, WobblyTheme.CardSprite);
            var vlg = card.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(12, 12, 10, 10);
            vlg.spacing = 7f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            WobblyTheme.CreateLabel("Title", card.transform, title, 15f, WobblyTheme.TextGold, TextAlignmentOptions.MidlineLeft, bold: true, outlined: true);
            if (!string.IsNullOrEmpty(subtitle))
            {
                WobblyTheme.CreateLabel("Subtitle", card.transform, subtitle, 12.5f, WobblyTheme.TextCream, TextAlignmentOptions.MidlineLeft, bold: false, outlined: false);
            }
            return card.transform;
        }

        private static ToggleRowView AddToggleRow(Transform parent, string title, string description, UnityEngine.Events.UnityAction onToggle)
        {
            var box = WobblyTheme.CreateSlicedImage($"Toggle_{title}", parent, WobblyTheme.WellSprite);
            var hlg = box.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(10, 10, 8, 8);
            hlg.spacing = 10f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            var textCol = WobblyTheme.CreateRect("TextCol", box.transform);
            textCol.AddComponent<LayoutElement>().flexibleWidth = 1f;
            var colVlg = textCol.AddComponent<VerticalLayoutGroup>();
            colVlg.spacing = 2f;
            colVlg.childControlWidth = true;
            colVlg.childControlHeight = true;
            colVlg.childForceExpandWidth = true;
            colVlg.childForceExpandHeight = false;

            WobblyTheme.CreateLabel("Title", textCol.transform, title, 13.5f, WobblyTheme.TextLight, TextAlignmentOptions.MidlineLeft, bold: true, outlined: true);
            WobblyTheme.CreateLabel("Desc", textCol.transform, description, 11.5f, WobblyTheme.TextCream, TextAlignmentOptions.MidlineLeft, bold: false, outlined: false);

            var btn = WobblyTheme.CreateButton("ToggleBtn", box.transform, "OFF", WobblyButtonVariant.SubtleDark, onToggle, height: 32f, fontSize: 13f, fixedWidth: 74f);
            return new ToggleRowView
            {
                Button = btn,
                Fx = btn.GetComponent<WobblyButtonFx>(),
                StateLabel = btn.GetComponentInChildren<TextMeshProUGUI>()
            };
        }

        private static void SetToggleRowState(ToggleRowView row, bool isOn)
        {
            if (row == null) return;
            row.StateLabel.text = isOn ? "ON" : "OFF";
            WobblyTheme.GetButtonSprites(isOn ? WobblyButtonVariant.PrimaryGreen : WobblyButtonVariant.SubtleDark, out var normal, out var hover);
            row.Fx.SetSprites(normal, hover);
        }

        private static void SetButtonInteractable(Button btn, bool interactable)
        {
            if (btn == null) return;
            if (btn.interactable != interactable)
            {
                btn.interactable = interactable;
                btn.GetComponent<WobblyButtonFx>()?.ApplyVisual();
            }
        }

        private static bool MatchesCategory(LocationEntry loc, string category)
        {
            if (string.IsNullOrEmpty(category) || category == "All") return true;
            switch (category)
            {
                case "Presents":
                    return loc.Kind.IndexOf("present", StringComparison.OrdinalIgnoreCase) >= 0;
                case "Jobs":
                    return loc.Kind.IndexOf("job", StringComparison.OrdinalIgnoreCase) >= 0;
                case "Museum":
                    return loc.Kind.IndexOf("museum", StringComparison.OrdinalIgnoreCase) >= 0
                        || loc.Kind.IndexOf("artifact", StringComparison.OrdinalIgnoreCase) >= 0;
                case "Houses":
                    return loc.Kind.IndexOf("house", StringComparison.OrdinalIgnoreCase) >= 0;
                case "Quests":
                    return loc.Kind.IndexOf("mission", StringComparison.OrdinalIgnoreCase) >= 0
                        || loc.Kind.IndexOf("quest", StringComparison.OrdinalIgnoreCase) >= 0
                        || loc.Kind.IndexOf("fish", StringComparison.OrdinalIgnoreCase) >= 0;
                case "Space":
                    return string.Equals(loc.World, "space", StringComparison.OrdinalIgnoreCase);
                default:
                    return true;
            }
        }

        private static string FormatKindBadge(string kind)
        {
            if (string.IsNullOrEmpty(kind)) return "Check";
            if (kind.IndexOf("present", StringComparison.OrdinalIgnoreCase) >= 0) return "Present";
            if (kind.IndexOf("job", StringComparison.OrdinalIgnoreCase) >= 0) return "Job";
            if (kind.IndexOf("museum", StringComparison.OrdinalIgnoreCase) >= 0 || kind.IndexOf("artifact", StringComparison.OrdinalIgnoreCase) >= 0) return "Museum";
            if (kind.IndexOf("house", StringComparison.OrdinalIgnoreCase) >= 0) return "House";
            if (kind.IndexOf("fish", StringComparison.OrdinalIgnoreCase) >= 0) return "Fishing";
            if (kind.IndexOf("mission", StringComparison.OrdinalIgnoreCase) >= 0 || kind.IndexOf("quest", StringComparison.OrdinalIgnoreCase) >= 0) return "Quest";
            return kind;
        }

        private static string EscapeTmpRichText(string text)
        {
            return text.Replace("<", "<noparse><</noparse>");
        }
    }
}
