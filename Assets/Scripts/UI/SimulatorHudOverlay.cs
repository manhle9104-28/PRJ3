using System;
using PRJ3.Input;
using PRJ3.Mobile;
using PRJ3.Player;
using PRJ3.Simulator;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace PRJ3.UI
{
    /// <summary>
    /// Main non-overlapping simulator HUD overlay for Role 1 (Goldmoon Media DOOH LED Sales).
    /// Carefully positioned inside SafeAreaFitter so GameHudBuilder's Co-op panel (top-left),
    /// Virtual Joystick (bottom-left), Control Hint (top-center), and GA/PHANH/LÊN XE/Speedometer
    /// (bottom-right) stay 100% unobstructed on both mobile and PC.
    /// Includes: Top Status Bar + Role Dropdown + Rush/Lunch badges, Top-Right Objective & Checklist Card,
    /// Dedicated Station Action Button, LED Photo Viewfinder, Client Meeting Pitch Modal,
    /// Dialogue & Toast Banners, and End-of-Month Summary / Fired Screen.
    /// </summary>
    public class SimulatorHudOverlay : MonoBehaviour
    {
        public static SimulatorHudOverlay Instance { get; private set; }
        public bool IsBlockingModalOpen => _meetingModalOpen || _monthEndModalOpen;

        // Palette aligned with GameHudBuilder & Goldmoon OS
        private static readonly Color CardBg = new Color(0.07f, 0.09f, 0.14f, 0.88f);
        private static readonly Color CardHeaderBg = new Color(0.10f, 0.13f, 0.20f, 0.94f);
        private static readonly Color ModalBg = new Color(0.07f, 0.09f, 0.15f, 0.98f);
        private static readonly Color ModalInnerBg = new Color(0.11f, 0.14f, 0.22f, 0.96f);
        private static readonly Color BackdropColor = new Color(0.02f, 0.04f, 0.08f, 0.78f);
        private static readonly Color GoldAccent = new Color(0.95f, 0.72f, 0.20f, 1f);
        private static readonly Color StationBtnColor = new Color(0.14f, 0.62f, 0.84f, 0.96f);
        private static readonly Color CyanAccent = new Color(0.18f, 0.62f, 0.88f, 1f);
        private static readonly Color SuccessGreen = new Color(0.16f, 0.68f, 0.42f, 1f);
        private static readonly Color WarningAmber = new Color(0.90f, 0.56f, 0.14f, 1f);
        private static readonly Color DangerRed = new Color(0.82f, 0.24f, 0.24f, 1f);
        private static readonly Color PinkCoral = new Color(0.88f, 0.40f, 0.52f, 1f);
        private static readonly Color NeutralBtn = new Color(0.20f, 0.25f, 0.34f, 0.94f);
        private static readonly Color TextPrimary = new Color(0.96f, 0.97f, 1f, 1f);
        private static readonly Color TextMuted = new Color(0.72f, 0.78f, 0.86f, 1f);
        private static readonly Color SurvivalHealthColor = new Color(0.86f, 0.24f, 0.26f, 1f);
        private static readonly Color SurvivalHungerColor = new Color(0.92f, 0.54f, 0.16f, 1f);
        private static readonly Color SurvivalThirstColor = new Color(0.14f, 0.72f, 0.92f, 1f);
        private static readonly Color SurvivalFatigueColor = new Color(0.60f, 0.42f, 0.92f, 1f);
        private static readonly Color SurvivalPillBg = new Color(0.06f, 0.08f, 0.13f, 0.86f);
        private static readonly Color SurvivalTrackBg = new Color(0.14f, 0.17f, 0.25f, 0.92f);

        private struct SurvivalBarUi
        {
            public Image PillBg;
            public RectTransform FillRect;
            public Image FillImg;
            public Text Label;
            public Color BaseColor;
        }

        private bool _built;
        private Font _font;
        private Sprite _roundedSprite;
        private Texture2D _roundedTexture;
        private Texture2D _crashVignetteTex;
        private Sprite _crashVignetteSprite;

        // Subscriptions
        private GoldmoonGameState _subscribedState;
        private LedPhotoCaptureController _subscribedPhotoCtrl;

        // Top-Center Status Bar, 4-Bar Survival Cluster & Role Switcher
        private Text _statusBarText;
        private SurvivalBarUi _healthBar;
        private SurvivalBarUi _hungerBar;
        private SurvivalBarUi _thirstBar;
        private SurvivalBarUi _fatigueBar;
        private Button _roleToggleBtn;
        private Text _roleToggleLabel;
        private GameObject _roleDropdownPanel;
        private bool _roleDropdownOpen;
        private GameObject _statusBadgeObj;
        private Button _statusBadgeBtn;
        private Image _statusBadgeImg;
        private Text _statusBadgeText;

        // Hosted 2D West Hanoi Mini-Map & Full-Screen Red Crash Impact Vignette
        private HanoiMiniMapUI _miniMap;
        private Image _crashVignetteImg;
        private float _crashVignetteAlpha;
        private float _crashVignetteHoldTimer;

        // Top-Right Objective, Hanoi Navigation Strip & Collapsible Daily Checklist
        private Text _objectiveDistanceText;
        private Text _objectiveBodyText;
        private Text _hanoiZoneText;
        private Text _hanoiCompassText;
        private Text _hanoiRouteHintText;
        private Button _checklistToggleBtn;
        private Text _checklistToggleLabel;
        private GameObject _checklistBody;
        private bool _checklistExpanded;
        private readonly Text[] _checklistItemLabels = new Text[10];

        // Dedicated Station Interact Button (bottom-right above LÊN XE / Speedometer)
        private GameObject _stationActionObj;
        private RectTransform _stationActionRect;
        private Text _stationActionText;

        // LED Photo Viewfinder Overlay
        private GameObject _photoOverlayRoot;
        private Image _photoFlashOverlay;
        private Text _photoHeaderText;
        private Image[] _reticleBars;
        private Image _reticleStatusBg;
        private Text _reticleStatusText;
        private Button _photoSnapBtn;

        // Client Meeting Pitch Modal
        private GameObject _meetingBackdrop;
        private bool _meetingModalOpen;
        private SalesLead _activeMeetingLead;
        private Text _meetingClientHeader;
        private Text _meetingDealInfo;
        private GameObject _meetingPitchGroup;
        private GameObject _meetingResultGroup;
        private Image _meetingResultBannerBg;
        private Text _meetingResultTitle;
        private Text _meetingResultBody;

        // Dialogue & Toast Banners
        private GameObject _dialogueBannerObj;
        private Image _dialogueSpeakerBg;
        private Text _dialogueSpeakerText;
        private Text _dialogueMessageText;
        private float _dialogueHideAt;

        private GameObject _toastObj;
        private Text _toastText;
        private float _toastHideAt;

        // End-of-Month Screen
        private GameObject _monthEndBackdrop;
        private bool _monthEndModalOpen;
        private Image _monthEndHeaderBg;
        private Text _monthEndTitle;
        private Text _monthEndSubtitle;
        private Text _monthEndStatsText;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            if (_built)
            {
                return;
            }

            _built = true;
            EnsureEventSystem();
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _roundedSprite = CreateRoundedRectSprite(64, 12, out _roundedTexture);
            _crashVignetteSprite = CreateCrashVignetteSprite(128, out _crashVignetteTex);

            BuildCanvasHierarchy();
            TrySubscribeSingletons();
            RefreshStateBoundUi();
        }

        private void OnEnable()
        {
            InteractableStation.ClientMeetingOpenRequested += HandleClientMeetingRequested;
            InteractableStation.LedPhotoModeRequested += HandleLedPhotoModeRequested;
            TrySubscribeSingletons();
        }

        private void OnDisable()
        {
            InteractableStation.ClientMeetingOpenRequested -= HandleClientMeetingRequested;
            InteractableStation.LedPhotoModeRequested -= HandleLedPhotoModeRequested;
            UnsubscribeSingletons();
        }

        private void OnDestroy()
        {
            InteractableStation.ClientMeetingOpenRequested -= HandleClientMeetingRequested;
            InteractableStation.LedPhotoModeRequested -= HandleLedPhotoModeRequested;
            UnsubscribeSingletons();

            if (_meetingModalOpen || _monthEndModalOpen)
            {
                _meetingModalOpen = false;
                _monthEndModalOpen = false;
                SyncInputAndPauseState();
            }

            if (Instance == this)
            {
                Instance = null;
            }

            if (_roundedTexture != null)
            {
                Destroy(_roundedTexture);
                _roundedTexture = null;
            }

            if (_crashVignetteTex != null)
            {
                Destroy(_crashVignetteTex);
                _crashVignetteTex = null;
            }
        }

        private void Update()
        {
            if (_subscribedState == null || _subscribedPhotoCtrl == null)
            {
                TrySubscribeSingletons();
            }

            UpdateDynamicHudFrame();
            UpdateCrashVignetteFrame();
            UpdatePhotoViewfinderFrame();
            UpdateDialogueAndToastTimers();
            HandleEscapeKey();
        }

        private void TrySubscribeSingletons()
        {
            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (state != null && state != _subscribedState)
            {
                if (_subscribedState != null)
                {
                    _subscribedState.StateChanged -= RefreshStateBoundUi;
                    _subscribedState.DialogueRequested -= ShowDialogue;
                    _subscribedState.ToastRequested -= ShowToast;
                    _subscribedState.CrashFeedbackRequested -= HandleCrashFeedback;
                }

                _subscribedState = state;
                _subscribedState.StateChanged += RefreshStateBoundUi;
                _subscribedState.DialogueRequested += ShowDialogue;
                _subscribedState.ToastRequested += ShowToast;
                _subscribedState.CrashFeedbackRequested += HandleCrashFeedback;
                RefreshStateBoundUi();
            }

            LedPhotoCaptureController photoCtrl = LedPhotoCaptureController.Instance;
            if (photoCtrl != null && photoCtrl != _subscribedPhotoCtrl)
            {
                if (_subscribedPhotoCtrl != null)
                {
                    _subscribedPhotoCtrl.StateChanged -= RefreshPhotoOverlayVisibility;
                }

                _subscribedPhotoCtrl = photoCtrl;
                _subscribedPhotoCtrl.StateChanged += RefreshPhotoOverlayVisibility;
                RefreshPhotoOverlayVisibility();
            }
        }

        private void UnsubscribeSingletons()
        {
            if (_subscribedState != null)
            {
                _subscribedState.StateChanged -= RefreshStateBoundUi;
                _subscribedState.DialogueRequested -= ShowDialogue;
                _subscribedState.ToastRequested -= ShowToast;
                _subscribedState.CrashFeedbackRequested -= HandleCrashFeedback;
                _subscribedState = null;
            }

            if (_subscribedPhotoCtrl != null)
            {
                _subscribedPhotoCtrl.StateChanged -= RefreshPhotoOverlayVisibility;
                _subscribedPhotoCtrl = null;
            }
        }

        private void HandleEscapeKey()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null || !kb.escapeKey.wasPressedThisFrame)
            {
                return;
            }

            if (_meetingModalOpen)
            {
                CloseClientMeetingModal();
                return;
            }

            LedPhotoCaptureController photo = LedPhotoCaptureController.Instance;
            if (photo != null && photo.IsCameraModeActive)
            {
                photo.ExitPhotoMode();
            }
        }

        private static void SyncInputAndPauseState()
        {
            bool laptopOpen = GoldmoonLaptopUI.Instance != null && GoldmoonLaptopUI.Instance.IsOpen;
            bool hudModalOpen = Instance != null && Instance.IsBlockingModalOpen;
            bool blocking = laptopOpen || hudModalOpen;

            GameInputBridge input = GameInputBridge.Instance;
            if (input != null)
            {
                input.IsUiOverlayBlockingGameplay = blocking;
            }

            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (state != null)
            {
                state.IsTimePaused = blocking || state.IsMonthEnded;
            }
        }

        // ------------------------------------------------------------------
        // Canvas Construction
        // ------------------------------------------------------------------

        private void BuildCanvasHierarchy()
        {
            GameObject canvasObj = new GameObject("SimulatorHudCanvas");
            canvasObj.transform.SetParent(transform, false);

            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasObj.AddComponent<GraphicRaycaster>();

            GameObject safeRoot = CreateUiObject("SafeAreaRoot", canvasObj.transform);
            StretchFull(safeRoot.GetComponent<RectTransform>());
            safeRoot.AddComponent<SafeAreaFitter>();

            BuildHanoiMiniMap(safeRoot.transform);
            BuildTopCenterStatusBar(safeRoot.transform);
            BuildTopRightObjectiveCard(safeRoot.transform);
            BuildStationInteractButton(safeRoot.transform);
            BuildDialogueBanner(safeRoot.transform);
            BuildToastBanner(safeRoot.transform);
            BuildPhotoViewfinderOverlay(safeRoot.transform);
            BuildCrashImpactVignette(canvasObj.transform);
            BuildClientMeetingModal(canvasObj.transform);
            BuildMonthEndScreen(canvasObj.transform);
        }

        private void BuildHanoiMiniMap(Transform safeParent)
        {
            GameObject hostObj = CreateUiObject("HanoiMiniMapHost", safeParent);
            StretchFull(hostObj.GetComponent<RectTransform>());
            _miniMap = hostObj.AddComponent<HanoiMiniMapUI>();
            _miniMap.Initialize(safeParent, _font, _roundedSprite);
        }

        private void BuildCrashImpactVignette(Transform canvasParent)
        {
            GameObject vigObj = CreateUiObject("CrashImpactVignette", canvasParent);
            StretchFull(vigObj.GetComponent<RectTransform>());
            _crashVignetteImg = vigObj.AddComponent<Image>();
            _crashVignetteImg.sprite = _crashVignetteSprite;
            _crashVignetteImg.type = Image.Type.Simple;
            _crashVignetteImg.color = new Color(1f, 1f, 1f, 0f);
            _crashVignetteImg.raycastTarget = false;
            vigObj.SetActive(false);
        }

        private void BuildTopCenterStatusBar(Transform parent)
        {
            // Placed cleanly below GameHudBuilder's ControlHintPill (Y: -18..-56)
            // and centered well between CoopPanel (X: 20..450) and ObjectiveCard (X: 1528..1900).
            GameObject statusBar = CreateRoundedPanel("TopStatusBar", parent, CardBg);
            RectTransform rt = statusBar.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -64f);
            rt.sizeDelta = new Vector2(840f, 48f);
            statusBar.GetComponent<Image>().raycastTarget = false;

            _statusBarText = CreateLabel(
                "StatusBarText",
                statusBar.transform,
                "Ngày 1/30  |  07:00  |  HĐ: 0/1  |  Com 6%: 0 đ  |  Năng lượng: 85%",
                19,
                TextAnchor.MiddleCenter,
                TextPrimary);
            _statusBarText.fontStyle = FontStyle.Bold;
            StretchFull(_statusBarText.rectTransform, 14f, 4f);
            _statusBarText.raycastTarget = false;

            // Compact horizontal 4-pill Survival Cluster directly beneath Status Bar (ONLY 26px height!)
            BuildSurvivalBarStrip(parent);

            // Second compact row right beneath: Role tag dropdown + Rush Hour / Lunch badge
            GameObject subRow = CreateUiObject("TopSubStrip", parent);
            RectTransform subRt = subRow.GetComponent<RectTransform>();
            subRt.anchorMin = new Vector2(0.5f, 1f);
            subRt.anchorMax = new Vector2(0.5f, 1f);
            subRt.pivot = new Vector2(0.5f, 1f);
            subRt.anchoredPosition = new Vector2(0f, -148f);
            subRt.sizeDelta = new Vector2(840f, 36f);

            _roleToggleBtn = CreateButton("RoleSwitchBtn", subRow.transform, "Role 1: Sale LED Goldmoon ▾", 16, CardHeaderBg, out _roleToggleLabel);
            RectTransform roleRt = _roleToggleBtn.GetComponent<RectTransform>();
            roleRt.anchorMin = new Vector2(0.5f, 0.5f);
            roleRt.anchorMax = new Vector2(0.5f, 0.5f);
            roleRt.pivot = new Vector2(1f, 0.5f);
            roleRt.anchoredPosition = new Vector2(60f, 0f);
            roleRt.sizeDelta = new Vector2(340f, 34f);
            _roleToggleBtn.onClick.AddListener(ToggleRoleDropdown);

            // Dynamic context badge (TẮC ĐƯỜNG / NGHỈ TRƯA / TẦNG 18 / LINH)
            _statusBadgeObj = CreateRoundedPanel("ContextBadge", subRow.transform, DangerRed);
            _statusBadgeImg = _statusBadgeObj.GetComponent<Image>();
            _statusBadgeImg.raycastTarget = false;
            _statusBadgeBtn = _statusBadgeObj.AddComponent<Button>();
            _statusBadgeBtn.targetGraphic = _statusBadgeImg;
            _statusBadgeBtn.interactable = false;
            _statusBadgeBtn.onClick.AddListener(OnStatusBadgeClicked);
            RectTransform badgeRt = _statusBadgeObj.GetComponent<RectTransform>();
            badgeRt.anchorMin = new Vector2(0.5f, 0.5f);
            badgeRt.anchorMax = new Vector2(0.5f, 0.5f);
            badgeRt.pivot = new Vector2(0f, 0.5f);
            badgeRt.anchoredPosition = new Vector2(72f, 0f);
            badgeRt.sizeDelta = new Vector2(268f, 32f);

            _statusBadgeText = CreateLabel("BadgeText", _statusBadgeObj.transform, "TẮC ĐƯỜNG", 15, TextAnchor.MiddleCenter, TextPrimary);
            _statusBadgeText.fontStyle = FontStyle.Bold;
            StretchFull(_statusBadgeText.rectTransform, 8f, 2f);
            _statusBadgeText.raycastTarget = false;
            _statusBadgeObj.SetActive(false);

            // Role switch dropdown menu (hidden until clicked)
            _roleDropdownPanel = CreateRoundedPanel("RoleDropdownMenu", parent, ModalBg);
            RectTransform ddRt = _roleDropdownPanel.GetComponent<RectTransform>();
            ddRt.anchorMin = new Vector2(0.5f, 1f);
            ddRt.anchorMax = new Vector2(0.5f, 1f);
            ddRt.pivot = new Vector2(0.5f, 1f);
            ddRt.anchoredPosition = new Vector2(-110f, -188f);
            ddRt.sizeDelta = new Vector2(430f, 134f);

            VerticalLayoutGroup vlg = _roleDropdownPanel.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(8, 8, 8, 8);
            vlg.spacing = 6f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = true;

            Button r1 = CreateButton("Role1Btn", _roleDropdownPanel.transform, "Role 1: Sale LED Goldmoon (Kịch bản chính)", 15, CyanAccent, out _);
            r1.onClick.AddListener(() => SelectRole(PlayerRoleType.GoldmoonLedSales));

            Button r2 = CreateButton("Role2Btn", _roleDropdownPanel.transform, "Role 2: [Sắp có kịch bản - Co-op tự do]", 15, NeutralBtn, out _);
            r2.onClick.AddListener(() => SelectRole(PlayerRoleType.CoopRole2TBD));

            Button r3 = CreateButton("Role3Btn", _roleDropdownPanel.transform, "Role 3: [Sắp có kịch bản - Co-op tự do]", 15, NeutralBtn, out _);
            r3.onClick.AddListener(() => SelectRole(PlayerRoleType.CoopRole3TBD));

            _roleDropdownPanel.SetActive(false);
        }

        private void BuildSurvivalBarStrip(Transform parent)
        {
            GameObject strip = CreateUiObject("SurvivalBarStrip", parent);
            RectTransform rt = strip.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -116f);
            rt.sizeDelta = new Vector2(840f, 26f);

            HorizontalLayoutGroup hlg = strip.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 8f;
            hlg.padding = new RectOffset(0, 0, 0, 0);
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            _healthBar = CreateSurvivalPill("HealthBar", strip.transform, "Máu 100%", SurvivalHealthColor);
            _hungerBar = CreateSurvivalPill("HungerBar", strip.transform, "Đói 72%", SurvivalHungerColor);
            _thirstBar = CreateSurvivalPill("ThirstBar", strip.transform, "Khát 75%", SurvivalThirstColor);
            _fatigueBar = CreateSurvivalPill("FatigueBar", strip.transform, "Mệt 15%", SurvivalFatigueColor);
        }

        private SurvivalBarUi CreateSurvivalPill(string name, Transform parent, string initialText, Color fillColor)
        {
            GameObject pill = CreateRoundedPanel(name, parent, SurvivalPillBg);
            Image pillBg = pill.GetComponent<Image>();
            pillBg.raycastTarget = false;

            // Inner dark track
            GameObject track = CreateRoundedPanel("Track", pill.transform, SurvivalTrackBg);
            RectTransform trackRt = track.GetComponent<RectTransform>();
            trackRt.anchorMin = new Vector2(0f, 0f);
            trackRt.anchorMax = new Vector2(1f, 1f);
            trackRt.offsetMin = new Vector2(3f, 3f);
            trackRt.offsetMax = new Vector2(-3f, -3f);
            track.GetComponent<Image>().raycastTarget = false;

            // Anchor-scaled fill bar (0..1 on anchorMax.x)
            GameObject fill = CreateRoundedPanel("Fill", track.transform, fillColor);
            RectTransform fillRt = fill.GetComponent<RectTransform>();
            fillRt.anchorMin = new Vector2(0f, 0f);
            fillRt.anchorMax = new Vector2(1f, 1f);
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            Image fillImg = fill.GetComponent<Image>();
            fillImg.raycastTarget = false;

            // Crisp centered text readout over bar
            Text lbl = CreateLabel("Label", pill.transform, initialText, 13, TextAnchor.MiddleCenter, TextPrimary);
            lbl.fontStyle = FontStyle.Bold;
            StretchFull(lbl.rectTransform, 6f, 1f);
            lbl.raycastTarget = false;

            Outline outline = lbl.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.02f, 0.03f, 0.06f, 0.90f);
            outline.effectDistance = new Vector2(1f, -1f);

            return new SurvivalBarUi
            {
                PillBg = pillBg,
                FillRect = fillRt,
                FillImg = fillImg,
                Label = lbl,
                BaseColor = fillColor
            };
        }

        private void BuildTopRightObjectiveCard(Transform parent)
        {
            GameObject card = CreateUiObject("ObjectiveCardRoot", parent);
            RectTransform cardRt = card.GetComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(1f, 1f);
            cardRt.anchorMax = new Vector2(1f, 1f);
            cardRt.pivot = new Vector2(1f, 1f);
            cardRt.anchoredPosition = new Vector2(-20f, -18f);
            cardRt.sizeDelta = new Vector2(372f, 500f);

            // Top objective header + body + Hanoi street/route guidance card
            GameObject mainBox = CreateRoundedPanel("ObjectiveMainBox", card.transform, CardBg);
            RectTransform mainRt = mainBox.GetComponent<RectTransform>();
            mainRt.anchorMin = new Vector2(0f, 1f);
            mainRt.anchorMax = new Vector2(1f, 1f);
            mainRt.pivot = new Vector2(0.5f, 1f);
            mainRt.anchoredPosition = Vector2.zero;
            mainRt.sizeDelta = new Vector2(0f, 224f);

            GameObject headerBar = CreateRoundedPanel("HeaderBar", mainBox.transform, CardHeaderBg);
            SetTopStretch(headerBar.GetComponent<RectTransform>(), 0f, 0f, 36f);
            headerBar.GetComponent<Image>().raycastTarget = false;

            Text headerTitle = CreateLabel("HeaderTitle", headerBar.transform, "MỤC TIÊU", 15, TextAnchor.MiddleLeft, GoldAccent);
            headerTitle.fontStyle = FontStyle.Bold;
            RectTransform htRt = headerTitle.rectTransform;
            htRt.anchorMin = new Vector2(0f, 0f);
            htRt.anchorMax = new Vector2(0.38f, 1f);
            htRt.offsetMin = new Vector2(12f, 0f);
            htRt.offsetMax = Vector2.zero;
            headerTitle.raycastTarget = false;

            _objectiveDistanceText = CreateLabel("DistanceText", headerBar.transform, "Đang định vị...", 15, TextAnchor.MiddleRight, CyanAccent);
            _objectiveDistanceText.fontStyle = FontStyle.Bold;
            _objectiveDistanceText.resizeTextForBestFit = true;
            _objectiveDistanceText.resizeTextMinSize = 11;
            _objectiveDistanceText.resizeTextMaxSize = 15;
            RectTransform dtRt = _objectiveDistanceText.rectTransform;
            dtRt.anchorMin = new Vector2(0.28f, 0f);
            dtRt.anchorMax = new Vector2(1f, 1f);
            dtRt.offsetMin = Vector2.zero;
            dtRt.offsetMax = new Vector2(-12f, 0f);
            _objectiveDistanceText.raycastTarget = false;

            _objectiveBodyText = CreateLabel(
                "ObjectiveText",
                mainBox.transform,
                "Đang tải nhiệm vụ trong ngày...",
                16,
                TextAnchor.UpperLeft,
                TextPrimary);
            _objectiveBodyText.resizeTextForBestFit = true;
            _objectiveBodyText.resizeTextMinSize = 13;
            _objectiveBodyText.resizeTextMaxSize = 16;
            SetTopStretch(_objectiveBodyText.rectTransform, 12f, -40f, 46f);
            _objectiveBodyText.raycastTarget = false;

            // Integrated West Hanoi Street/Zone + Compass + Route Turn Guidance strip
            // Placed cleanly inside the top-right card so the center screen stays 100% unobstructed.
            GameObject navBox = CreateRoundedPanel("HanoiNavBox", mainBox.transform, ModalInnerBg);
            SetTopStretch(navBox.GetComponent<RectTransform>(), 10f, -90f, 82f);
            navBox.GetComponent<Image>().raycastTarget = false;

            GameObject navAccent = CreateRoundedPanel("NavAccentBar", navBox.transform, CyanAccent);
            RectTransform naRt = navAccent.GetComponent<RectTransform>();
            naRt.anchorMin = new Vector2(0f, 0f);
            naRt.anchorMax = new Vector2(0f, 1f);
            naRt.pivot = new Vector2(0f, 0.5f);
            naRt.anchoredPosition = Vector2.zero;
            naRt.sizeDelta = new Vector2(4f, 0f);
            navAccent.GetComponent<Image>().raycastTarget = false;

            GameObject navTopRow = CreateUiObject("NavTopRow", navBox.transform);
            SetTopStretch(navTopRow.GetComponent<RectTransform>(), 0f, -3f, 24f);

            _hanoiZoneText = CreateLabel("HanoiZoneText", navTopRow.transform, "Làng Phú Đô (Nhà của bạn & Linh)", 13, TextAnchor.MiddleLeft, GoldAccent);
            _hanoiZoneText.fontStyle = FontStyle.Bold;
            _hanoiZoneText.resizeTextForBestFit = true;
            _hanoiZoneText.resizeTextMinSize = 10;
            _hanoiZoneText.resizeTextMaxSize = 13;
            RectTransform hzRt = _hanoiZoneText.rectTransform;
            hzRt.anchorMin = new Vector2(0f, 0f);
            hzRt.anchorMax = new Vector2(0.66f, 1f);
            hzRt.offsetMin = new Vector2(12f, 0f);
            hzRt.offsetMax = new Vector2(-4f, 0f);
            _hanoiZoneText.raycastTarget = false;

            _hanoiCompassText = CreateLabel("HanoiCompassText", navTopRow.transform, "THẲNG [^]", 13, TextAnchor.MiddleRight, CyanAccent);
            _hanoiCompassText.fontStyle = FontStyle.Bold;
            _hanoiCompassText.resizeTextForBestFit = true;
            _hanoiCompassText.resizeTextMinSize = 10;
            _hanoiCompassText.resizeTextMaxSize = 13;
            RectTransform hcRt = _hanoiCompassText.rectTransform;
            hcRt.anchorMin = new Vector2(0.66f, 0f);
            hcRt.anchorMax = new Vector2(1f, 1f);
            hcRt.offsetMin = new Vector2(2f, 0f);
            hcRt.offsetMax = new Vector2(-8f, 0f);
            _hanoiCompassText.raycastTarget = false;

            _hanoiRouteHintText = CreateLabel(
                "HanoiRouteHintText",
                navBox.transform,
                "Đi Bắc qua Lê Quang Đạo (ngang Sân Mỹ Đình) rồi rẽ phải vào Đình Thôn",
                13,
                TextAnchor.UpperLeft,
                new Color(0.80f, 0.88f, 0.96f, 1f));
            _hanoiRouteHintText.resizeTextForBestFit = true;
            _hanoiRouteHintText.resizeTextMinSize = 10;
            _hanoiRouteHintText.resizeTextMaxSize = 13;
            RectTransform hrRt = _hanoiRouteHintText.rectTransform;
            hrRt.anchorMin = Vector2.zero;
            hrRt.anchorMax = Vector2.one;
            hrRt.offsetMin = new Vector2(12f, 4f);
            hrRt.offsetMax = new Vector2(-8f, -29f);
            _hanoiRouteHintText.raycastTarget = false;

            // Bottom buttons row inside mainBox: Checklist toggle + Tua nhanh giờ
            _checklistToggleBtn = CreateButton("ChecklistToggleBtn", mainBox.transform, "Việc ngày (0/10) ▸", 15, NeutralBtn, out _checklistToggleLabel);
            RectTransform ctRt = _checklistToggleBtn.GetComponent<RectTransform>();
            ctRt.anchorMin = new Vector2(0f, 0f);
            ctRt.anchorMax = new Vector2(0f, 0f);
            ctRt.pivot = new Vector2(0f, 0f);
            ctRt.anchoredPosition = new Vector2(10f, 8f);
            ctRt.sizeDelta = new Vector2(196f, 32f);
            _checklistToggleBtn.onClick.AddListener(ToggleDailyChecklist);

            Button fastForwardBtn = CreateButton("FastForwardBtn", mainBox.transform, "Tua nhanh >>", 15, WarningAmber, out _);
            RectTransform ffRt = fastForwardBtn.GetComponent<RectTransform>();
            ffRt.anchorMin = new Vector2(1f, 0f);
            ffRt.anchorMax = new Vector2(1f, 0f);
            ffRt.pivot = new Vector2(1f, 0f);
            ffRt.anchoredPosition = new Vector2(-10f, 8f);
            ffRt.sizeDelta = new Vector2(150f, 32f);
            fastForwardBtn.onClick.AddListener(OnSkipTimeClicked);

            // Collapsible daily checklist card below mainBox
            _checklistBody = CreateRoundedPanel("ChecklistBody", card.transform, CardBg);
            RectTransform cbRt = _checklistBody.GetComponent<RectTransform>();
            cbRt.anchorMin = new Vector2(0f, 1f);
            cbRt.anchorMax = new Vector2(1f, 1f);
            cbRt.pivot = new Vector2(0.5f, 1f);
            cbRt.anchoredPosition = new Vector2(0f, -230f);
            cbRt.sizeDelta = new Vector2(0f, 266f);

            GridLayoutGroup grid = _checklistBody.AddComponent<GridLayoutGroup>();
            grid.padding = new RectOffset(12, 12, 10, 10);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            grid.spacing = new Vector2(8f, 6f);
            grid.cellSize = new Vector2(170f, 44f);

            string[] itemNames =
            {
                "Xúc xích", "Đánh răng",
                "Đưa Linh", "Đổi CCCD",
                "Vân tay", "Đón Linh",
                "Nấu ăn", "Tắm",
                "Ăn cơm", "Rửa bát"
            };

            for (int i = 0; i < 10; i++)
            {
                GameObject itemObj = CreateRoundedPanel($"Check_{i}", _checklistBody.transform, ModalInnerBg);
                itemObj.GetComponent<Image>().raycastTarget = false;
                Text lbl = CreateLabel("Txt", itemObj.transform, $"○ {itemNames[i]}", 15, TextAnchor.MiddleLeft, TextMuted);
                StretchFull(lbl.rectTransform, 10f, 2f);
                lbl.raycastTarget = false;
                _checklistItemLabels[i] = lbl;
            }

            _checklistExpanded = false;
            _checklistBody.SetActive(false);
        }

        private void BuildStationInteractButton(Transform parent)
        {
            Button btn = CreateButton(
                "StationInteractBtn",
                parent,
                "TƯƠNG TÁC [E]",
                20,
                StationBtnColor,
                out _stationActionText);
            _stationActionObj = btn.gameObject;
            _stationActionRect = _stationActionObj.GetComponent<RectTransform>();
            _stationActionRect.anchorMin = new Vector2(1f, 0f);
            _stationActionRect.anchorMax = new Vector2(1f, 0f);
            _stationActionRect.pivot = new Vector2(1f, 0f);
            // Above GameHudBuilder's LÊN XE [E] button (Y: 250..314) when walking
            _stationActionRect.anchoredPosition = new Vector2(-42f, 326f);
            _stationActionRect.sizeDelta = new Vector2(360f, 66f);
            btn.onClick.AddListener(OnStationActionClicked);
            _stationActionObj.SetActive(false);
        }

        private void BuildDialogueBanner(Transform parent)
        {
            // Bottom-center cleanly between VirtualJoystick (X: 55..265) and RidingControls (X: 1534..1878)
            _dialogueBannerObj = CreateRoundedPanel("DialogueBanner", parent, CardBg);
            RectTransform rt = _dialogueBannerObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 30f);
            rt.sizeDelta = new Vector2(820f, 112f);

            GameObject speakerPill = CreateRoundedPanel("SpeakerPill", _dialogueBannerObj.transform, PinkCoral);
            _dialogueSpeakerBg = speakerPill.GetComponent<Image>();
            RectTransform spRt = speakerPill.GetComponent<RectTransform>();
            spRt.anchorMin = new Vector2(0f, 1f);
            spRt.anchorMax = new Vector2(0f, 1f);
            spRt.pivot = new Vector2(0f, 1f);
            spRt.anchoredPosition = new Vector2(14f, -10f);
            spRt.sizeDelta = new Vector2(190f, 30f);
            _dialogueSpeakerBg.raycastTarget = false;

            _dialogueSpeakerText = CreateLabel("SpeakerName", speakerPill.transform, "Linh", 16, TextAnchor.MiddleCenter, TextPrimary);
            _dialogueSpeakerText.fontStyle = FontStyle.Bold;
            StretchFull(_dialogueSpeakerText.rectTransform, 8f, 2f);
            _dialogueSpeakerText.raycastTarget = false;

            Button dismissBtn = CreateButton("DismissDialogueBtn", _dialogueBannerObj.transform, "OK", 15, NeutralBtn, out _);
            RectTransform dRt = dismissBtn.GetComponent<RectTransform>();
            dRt.anchorMin = new Vector2(1f, 1f);
            dRt.anchorMax = new Vector2(1f, 1f);
            dRt.pivot = new Vector2(1f, 1f);
            dRt.anchoredPosition = new Vector2(-12f, -10f);
            dRt.sizeDelta = new Vector2(64f, 30f);
            dismissBtn.onClick.AddListener(() => _dialogueBannerObj.SetActive(false));

            _dialogueMessageText = CreateLabel("MessageText", _dialogueBannerObj.transform, string.Empty, 18, TextAnchor.UpperLeft, TextPrimary);
            RectTransform mRt = _dialogueMessageText.rectTransform;
            mRt.anchorMin = Vector2.zero;
            mRt.anchorMax = Vector2.one;
            mRt.offsetMin = new Vector2(16f, 10f);
            mRt.offsetMax = new Vector2(-16f, -46f);
            _dialogueMessageText.raycastTarget = false;

            _dialogueBannerObj.SetActive(false);
        }

        private void BuildToastBanner(Transform parent)
        {
            _toastObj = CreateRoundedPanel("ToastBanner", parent, new Color(0.10f, 0.14f, 0.22f, 0.94f));
            RectTransform rt = _toastObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -192f);
            rt.sizeDelta = new Vector2(680f, 44f);
            _toastObj.GetComponent<Image>().raycastTarget = false;

            _toastText = CreateLabel("ToastText", _toastObj.transform, string.Empty, 17, TextAnchor.MiddleCenter, GoldAccent);
            _toastText.fontStyle = FontStyle.Bold;
            StretchFull(_toastText.rectTransform, 14f, 4f);
            _toastText.raycastTarget = false;

            _toastObj.SetActive(false);
        }

        // ------------------------------------------------------------------
        // LED Photo Viewfinder Overlay
        // ------------------------------------------------------------------

        private void BuildPhotoViewfinderOverlay(Transform parent)
        {
            _photoOverlayRoot = CreateUiObject("LedPhotoViewfinder", parent);
            StretchFull(_photoOverlayRoot.GetComponent<RectTransform>());

            // Brief camera shutter flash layer (non-raycast)
            GameObject flashObj = CreateUiObject("ShutterFlash", _photoOverlayRoot.transform);
            StretchFull(flashObj.GetComponent<RectTransform>());
            _photoFlashOverlay = flashObj.AddComponent<Image>();
            _photoFlashOverlay.color = new Color(1f, 1f, 1f, 0f);
            _photoFlashOverlay.raycastTarget = false;

            // Top camera mode header (non-blocking raycast so user can aim camera freely!)
            GameObject topPill = CreateRoundedPanel("PhotoHeader", _photoOverlayRoot.transform, CardBg);
            RectTransform topRt = topPill.GetComponent<RectTransform>();
            topRt.anchorMin = new Vector2(0.5f, 1f);
            topRt.anchorMax = new Vector2(0.5f, 1f);
            topRt.pivot = new Vector2(0.5f, 1f);
            topRt.anchoredPosition = new Vector2(0f, -198f);
            topRt.sizeDelta = new Vector2(660f, 46f);
            topPill.GetComponent<Image>().raycastTarget = false;

            _photoHeaderText = CreateLabel("HeaderTxt", topPill.transform, "CAMERA NGHIỆM THU MÀN LED", 19, TextAnchor.MiddleCenter, GoldAccent);
            _photoHeaderText.fontStyle = FontStyle.Bold;
            StretchFull(_photoHeaderText.rectTransform, 14f, 4f);
            _photoHeaderText.raycastTarget = false;

            // Center viewfinder bracket frame (non-raycast)
            GameObject reticleRoot = CreateUiObject("ViewfinderReticle", _photoOverlayRoot.transform);
            RectTransform retRt = reticleRoot.GetComponent<RectTransform>();
            retRt.anchorMin = new Vector2(0.5f, 0.5f);
            retRt.anchorMax = new Vector2(0.5f, 0.5f);
            retRt.sizeDelta = new Vector2(620f, 360f);

            // 8 corner bracket bars (4 corners x 2 lines)
            _reticleBars = new Image[8];
            _reticleBars[0] = CreateReticleBar(reticleRoot.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(64f, 6f));
            _reticleBars[1] = CreateReticleBar(reticleRoot.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(6f, 64f));
            _reticleBars[2] = CreateReticleBar(reticleRoot.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0f, 0f), new Vector2(64f, 6f));
            _reticleBars[3] = CreateReticleBar(reticleRoot.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0f, 0f), new Vector2(6f, 64f));
            _reticleBars[4] = CreateReticleBar(reticleRoot.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(64f, 6f));
            _reticleBars[5] = CreateReticleBar(reticleRoot.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(6f, 64f));
            _reticleBars[6] = CreateReticleBar(reticleRoot.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(64f, 6f));
            _reticleBars[7] = CreateReticleBar(reticleRoot.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(6f, 64f));

            // Framing status pill below reticle
            GameObject statusPill = CreateRoundedPanel("ReticleStatusPill", reticleRoot.transform, WarningAmber);
            _reticleStatusBg = statusPill.GetComponent<Image>();
            _reticleStatusBg.raycastTarget = false;
            RectTransform stRt = statusPill.GetComponent<RectTransform>();
            stRt.anchorMin = new Vector2(0.5f, 0f);
            stRt.anchorMax = new Vector2(0.5f, 0f);
            stRt.pivot = new Vector2(0.5f, 1f);
            stRt.anchoredPosition = new Vector2(0f, -14f);
            stRt.sizeDelta = new Vector2(460f, 40f);

            _reticleStatusText = CreateLabel("ReticleTxt", statusPill.transform, "HƯỚNG CAMERA VÀO MÀN LED", 17, TextAnchor.MiddleCenter, TextPrimary);
            _reticleStatusText.fontStyle = FontStyle.Bold;
            StretchFull(_reticleStatusText.rectTransform, 10f, 2f);
            _reticleStatusText.raycastTarget = false;

            // Bottom camera controls bar (clear of VirtualJoystick & RidingControls)
            GameObject shutterBar = CreateUiObject("ShutterBar", _photoOverlayRoot.transform);
            RectTransform sbRt = shutterBar.GetComponent<RectTransform>();
            sbRt.anchorMin = new Vector2(0.5f, 0f);
            sbRt.anchorMax = new Vector2(0.5f, 0f);
            sbRt.pivot = new Vector2(0.5f, 0f);
            sbRt.anchoredPosition = new Vector2(0f, 152f);
            sbRt.sizeDelta = new Vector2(540f, 66f);

            _photoSnapBtn = CreateButton("SnapPhotoBtn", shutterBar.transform, "CHỤP & GỬI ZALO KHÁCH", 20, SuccessGreen, out _);
            RectTransform snapRt = _photoSnapBtn.GetComponent<RectTransform>();
            snapRt.anchorMin = new Vector2(0f, 0.5f);
            snapRt.anchorMax = new Vector2(0f, 0.5f);
            snapRt.pivot = new Vector2(0f, 0.5f);
            snapRt.anchoredPosition = Vector2.zero;
            snapRt.sizeDelta = new Vector2(360f, 62f);
            _photoSnapBtn.onClick.AddListener(OnSnapPhotoClicked);

            Button exitBtn = CreateButton("ExitPhotoBtn", shutterBar.transform, "THOÁT", 20, DangerRed, out _);
            RectTransform exRt = exitBtn.GetComponent<RectTransform>();
            exRt.anchorMin = new Vector2(1f, 0.5f);
            exRt.anchorMax = new Vector2(1f, 0.5f);
            exRt.pivot = new Vector2(1f, 0.5f);
            exRt.anchoredPosition = Vector2.zero;
            exRt.sizeDelta = new Vector2(162f, 62f);
            exitBtn.onClick.AddListener(OnExitPhotoClicked);

            _photoOverlayRoot.SetActive(false);
        }

        private Image CreateReticleBar(Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            GameObject go = CreateUiObject("Bar", parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Image img = go.AddComponent<Image>();
            img.color = WarningAmber;
            img.raycastTarget = false;
            return img;
        }

        // ------------------------------------------------------------------
        // Client Meeting Pitch Modal
        // ------------------------------------------------------------------

        private void BuildClientMeetingModal(Transform canvasParent)
        {
            _meetingBackdrop = CreateUiObject("ClientMeetingBackdrop", canvasParent);
            StretchFull(_meetingBackdrop.GetComponent<RectTransform>());
            Image bg = _meetingBackdrop.AddComponent<Image>();
            bg.color = BackdropColor;
            bg.raycastTarget = true;

            GameObject safeRoot = CreateUiObject("SafeAreaRoot", _meetingBackdrop.transform);
            StretchFull(safeRoot.GetComponent<RectTransform>());
            safeRoot.AddComponent<SafeAreaFitter>();

            GameObject card = CreateRoundedPanel("ClientMeetingCard", safeRoot.transform, ModalBg);
            RectTransform rt = card.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(1060f, 680f);

            // Header bar
            GameObject header = CreateRoundedPanel("Header", card.transform, CardHeaderBg);
            SetTopStretch(header.GetComponent<RectTransform>(), 0f, 0f, 60f);

            Text title = CreateLabel("Title", header.transform, "GẶP GỠ KHÁCH HÀNG & THUYẾT TRÌNH GOLDMOON LED", 22, TextAnchor.MiddleLeft, GoldAccent);
            title.fontStyle = FontStyle.Bold;
            StretchFull(title.rectTransform, 22f, 4f);

            Button closeBtn = CreateButton("CloseMeetingBtn", header.transform, "[X]", 18, DangerRed, out _);
            RectTransform cRt = closeBtn.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(1f, 0.5f);
            cRt.anchorMax = new Vector2(1f, 0.5f);
            cRt.pivot = new Vector2(1f, 0.5f);
            cRt.anchoredPosition = new Vector2(-14f, 0f);
            cRt.sizeDelta = new Vector2(54f, 38f);
            closeBtn.onClick.AddListener(CloseClientMeetingModal);

            // Client info box
            GameObject infoBox = CreateRoundedPanel("ClientInfoBox", card.transform, ModalInnerBg);
            SetTopStretch(infoBox.GetComponent<RectTransform>(), 24f, -76f, 128f);

            _meetingClientHeader = CreateLabel("ClientHeader", infoBox.transform, "Khách hàng:", 21, TextAnchor.MiddleLeft, TextPrimary);
            _meetingClientHeader.fontStyle = FontStyle.Bold;
            SetTopStretch(_meetingClientHeader.rectTransform, 18f, -12f, 34f);

            _meetingDealInfo = CreateLabel("DealInfo", infoBox.transform, string.Empty, 17, TextAnchor.UpperLeft, TextMuted);
            RectTransform diRt = _meetingDealInfo.rectTransform;
            diRt.anchorMin = Vector2.zero;
            diRt.anchorMax = Vector2.one;
            diRt.offsetMin = new Vector2(18f, 12f);
            diRt.offsetMax = new Vector2(-18f, -50f);

            // Pitch choices container
            _meetingPitchGroup = CreateUiObject("PitchChoicesGroup", card.transform);
            RectTransform pgRt = _meetingPitchGroup.GetComponent<RectTransform>();
            pgRt.anchorMin = Vector2.zero;
            pgRt.anchorMax = Vector2.one;
            pgRt.offsetMin = new Vector2(24f, 24f);
            pgRt.offsetMax = new Vector2(-24f, -222f);

            Text pitchPrompt = CreateLabel(
                "PitchPrompt",
                _meetingPitchGroup.transform,
                "Bạn đã giới thiệu Goldmoon Media (Tầng 18 Cao ốc 789). Hãy chọn điểm nhấn chốt hợp đồng:",
                18,
                TextAnchor.MiddleLeft,
                CyanAccent);
            pitchPrompt.fontStyle = FontStyle.Bold;
            SetTopStretch(pitchPrompt.rectTransform, 0f, 0f, 34f);

            string[] pitchTitles =
            {
                "1. Lưu lượng & Vị trí vàng Vincom / Hoàng Quốc Việt",
                "2. Chiết khấu gói dài hạn 6 Tháng – 2 Năm",
                "3. Cam kết nghiệm thu chụp ảnh màn LED hàng tuần"
            };
            string[] pitchDescs =
            {
                "Nhấn mạnh hàng trăm nghìn lượt khách mỗi ngày tại Vincom Mega Mall & trục 147 Hoàng Quốc Việt.",
                "Chứng minh đơn giá hiển thị (CPM) cực tối ưu khi ký dài hạn, giúp thương hiệu phủ đều cả năm.",
                "Cam kết minh bạch phát sóng — đích thân Sale chạy ra màn LED chụp nghiệm thu gửi Zalo mỗi tuần."
            };
            Color[] pitchColors = { CyanAccent, WarningAmber, SuccessGreen };

            for (int i = 0; i < 3; i++)
            {
                int pitchIdx = i;
                GameObject pBtnObj = CreateRoundedPanel($"PitchBtn_{i}", _meetingPitchGroup.transform, ModalInnerBg);
                SetTopStretch(pBtnObj.GetComponent<RectTransform>(), 0f, -(48f + i * 124f), 110f);
                Button pBtn = pBtnObj.AddComponent<Button>();
                pBtn.targetGraphic = pBtnObj.GetComponent<Image>();

                GameObject accentStrip = CreateRoundedPanel("Strip", pBtnObj.transform, pitchColors[i]);
                RectTransform asRt = accentStrip.GetComponent<RectTransform>();
                asRt.anchorMin = new Vector2(0f, 0f);
                asRt.anchorMax = new Vector2(0f, 1f);
                asRt.pivot = new Vector2(0f, 0.5f);
                asRt.anchoredPosition = Vector2.zero;
                asRt.sizeDelta = new Vector2(10f, 0f);
                accentStrip.GetComponent<Image>().raycastTarget = false;

                Text tLbl = CreateLabel("T", pBtnObj.transform, pitchTitles[i], 20, TextAnchor.MiddleLeft, TextPrimary);
                tLbl.fontStyle = FontStyle.Bold;
                SetTopStretch(tLbl.rectTransform, 24f, -14f, 34f);
                tLbl.raycastTarget = false;

                Text dLbl = CreateLabel("D", pBtnObj.transform, pitchDescs[i], 16, TextAnchor.UpperLeft, TextMuted);
                RectTransform dRt = dLbl.rectTransform;
                dRt.anchorMin = Vector2.zero;
                dRt.anchorMax = Vector2.one;
                dRt.offsetMin = new Vector2(24f, 12f);
                dRt.offsetMax = new Vector2(-18f, -52f);
                dLbl.raycastTarget = false;

                pBtn.onClick.AddListener(() => OnSelectMeetingPitch(pitchIdx));
            }

            // Result / Contract signed celebration group
            _meetingResultGroup = CreateUiObject("MeetingResultGroup", card.transform);
            RectTransform rgRt = _meetingResultGroup.GetComponent<RectTransform>();
            rgRt.anchorMin = Vector2.zero;
            rgRt.anchorMax = Vector2.one;
            rgRt.offsetMin = new Vector2(24f, 24f);
            rgRt.offsetMax = new Vector2(-24f, -222f);

            GameObject resBanner = CreateRoundedPanel("ResultBanner", _meetingResultGroup.transform, new Color(0.10f, 0.28f, 0.19f, 1f));
            _meetingResultBannerBg = resBanner.GetComponent<Image>();
            RectTransform rbRt = resBanner.GetComponent<RectTransform>();
            rbRt.anchorMin = new Vector2(0f, 0.24f);
            rbRt.anchorMax = new Vector2(1f, 1f);
            rbRt.offsetMin = Vector2.zero;
            rbRt.offsetMax = Vector2.zero;

            _meetingResultTitle = CreateLabel("ResTitle", resBanner.transform, "KÝ HỢP ĐỒNG THÀNH CÔNG!", 28, TextAnchor.MiddleCenter, GoldAccent);
            _meetingResultTitle.fontStyle = FontStyle.Bold;
            SetTopStretch(_meetingResultTitle.rectTransform, 20f, -24f, 48f);

            _meetingResultBody = CreateLabel("ResBody", resBanner.transform, string.Empty, 20, TextAnchor.MiddleCenter, TextPrimary);
            RectTransform rBodyRt = _meetingResultBody.rectTransform;
            rBodyRt.anchorMin = Vector2.zero;
            rBodyRt.anchorMax = Vector2.one;
            rBodyRt.offsetMin = new Vector2(24f, 20f);
            rBodyRt.offsetMax = new Vector2(-24f, -84f);

            Button doneBtn = CreateButton("MeetingDoneBtn", _meetingResultGroup.transform, "Hoàn tất & Quay lại công việc", 21, GoldAccent, out Text doneLbl);
            doneLbl.color = new Color(0.08f, 0.08f, 0.10f, 1f);
            RectTransform doneRt = doneBtn.GetComponent<RectTransform>();
            doneRt.anchorMin = new Vector2(0.5f, 0f);
            doneRt.anchorMax = new Vector2(0.5f, 0f);
            doneRt.pivot = new Vector2(0.5f, 0f);
            doneRt.anchoredPosition = new Vector2(0f, 6f);
            doneRt.sizeDelta = new Vector2(400f, 58f);
            doneBtn.onClick.AddListener(CloseClientMeetingModal);

            _meetingResultGroup.SetActive(false);
            _meetingBackdrop.SetActive(false);
        }

        // ------------------------------------------------------------------
        // End-of-Month Screen (Win / Promotion OR Fired)
        // ------------------------------------------------------------------

        private void BuildMonthEndScreen(Transform canvasParent)
        {
            _monthEndBackdrop = CreateUiObject("MonthEndBackdrop", canvasParent);
            StretchFull(_monthEndBackdrop.GetComponent<RectTransform>());
            Image bg = _monthEndBackdrop.AddComponent<Image>();
            bg.color = new Color(0.02f, 0.03f, 0.07f, 0.88f);
            bg.raycastTarget = true;

            GameObject safeRoot = CreateUiObject("SafeAreaRoot", _monthEndBackdrop.transform);
            StretchFull(safeRoot.GetComponent<RectTransform>());
            safeRoot.AddComponent<SafeAreaFitter>();

            GameObject card = CreateRoundedPanel("MonthEndCard", safeRoot.transform, ModalBg);
            RectTransform rt = card.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(960f, 640f);

            GameObject header = CreateRoundedPanel("Header", card.transform, DangerRed);
            _monthEndHeaderBg = header.GetComponent<Image>();
            SetTopStretch(header.GetComponent<RectTransform>(), 0f, 0f, 118f);

            _monthEndTitle = CreateLabel("Title", header.transform, "TỔNG KẾT THÁNG — GOLDMOON MEDIA", 30, TextAnchor.MiddleCenter, TextPrimary);
            _monthEndTitle.fontStyle = FontStyle.Bold;
            SetTopStretch(_monthEndTitle.rectTransform, 20f, -14f, 48f);

            _monthEndSubtitle = CreateLabel("Subtitle", header.transform, string.Empty, 18, TextAnchor.MiddleCenter, TextPrimary);
            SetTopStretch(_monthEndSubtitle.rectTransform, 24f, -66f, 40f);

            GameObject statsBox = CreateRoundedPanel("StatsBox", card.transform, ModalInnerBg);
            RectTransform sRt = statsBox.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0f, 0f);
            sRt.anchorMax = new Vector2(1f, 1f);
            sRt.offsetMin = new Vector2(28f, 108f);
            sRt.offsetMax = new Vector2(-28f, -138f);

            _monthEndStatsText = CreateLabel("StatsText", statsBox.transform, string.Empty, 21, TextAnchor.MiddleLeft, TextPrimary);
            _monthEndStatsText.supportRichText = true;
            StretchFull(_monthEndStatsText.rectTransform, 28f, 20f);

            Button restartBtn = CreateButton("RestartMonthBtn", card.transform, "Chơi lại tháng mới", 23, SuccessGreen, out _);
            RectTransform rRt = restartBtn.GetComponent<RectTransform>();
            rRt.anchorMin = new Vector2(0.5f, 0f);
            rRt.anchorMax = new Vector2(0.5f, 0f);
            rRt.pivot = new Vector2(0.5f, 0f);
            rRt.anchoredPosition = new Vector2(0f, 26f);
            rRt.sizeDelta = new Vector2(360f, 60f);
            restartBtn.onClick.AddListener(OnRestartMonthClicked);

            _monthEndBackdrop.SetActive(false);
        }

        // ------------------------------------------------------------------
        // Per-Frame & Event-Driven UI Updates
        // ------------------------------------------------------------------

        private void RefreshStateBoundUi()
        {
            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (state == null)
            {
                return;
            }

            UpdateStatusBarText(state);
            UpdateSurvivalBars(state);
            UpdateRoleLabel(state);
            UpdateObjectiveAndChecklist(state);
            UpdateMonthEndVisibility(state);
        }

        private void UpdateDynamicHudFrame()
        {
            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (state != null)
            {
                UpdateStatusBarText(state);
                UpdateSurvivalBars(state);

                if (_objectiveDistanceText != null)
                {
                    WorldWaypointBeacon beacon = WorldWaypointBeacon.Instance;
                    if (beacon != null && !string.IsNullOrEmpty(beacon.ObjectiveLabel))
                    {
                        float dist = beacon.DistanceToObjectiveMeters;
                        _objectiveDistanceText.text = dist < 3f
                            ? $"{beacon.ObjectiveLabel} • Tại chỗ"
                            : $"{beacon.ObjectiveLabel} • {Mathf.RoundToInt(dist)}m";
                    }
                    else
                    {
                        _objectiveDistanceText.text = state.IsOnFloor18 ? "Tầng 18 • 789" : "Hà Nội";
                    }
                }

                if (state.IsMonthEnded != _monthEndModalOpen)
                {
                    UpdateMonthEndVisibility(state);
                }
            }

            UpdateHanoiNavigationStrip();
            UpdateStationInteractButton();
        }

        private void UpdateSurvivalBars(GoldmoonGameState state)
        {
            if (state == null) return;

            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 7.0f);

            float health = Mathf.Clamp(state.Health, 0f, 100f);
            float hunger = Mathf.Clamp(state.Hunger, 0f, 100f);
            float thirst = Mathf.Clamp(state.Thirst, 0f, 100f);
            float fatigue = Mathf.Clamp(state.Fatigue, 0f, 100f);

            ApplySurvivalBar(
                _healthBar,
                health / 100f,
                $"Máu {Mathf.RoundToInt(health)}%",
                SurvivalHealthColor,
                isWarning: health < 30f,
                pulse);

            ApplySurvivalBar(
                _hungerBar,
                hunger / 100f,
                $"Đói {Mathf.RoundToInt(hunger)}%",
                SurvivalHungerColor,
                isWarning: hunger < 20f,
                pulse);

            ApplySurvivalBar(
                _thirstBar,
                thirst / 100f,
                $"Khát {Mathf.RoundToInt(thirst)}%",
                SurvivalThirstColor,
                isWarning: thirst < 20f,
                pulse);

            // Fatigue warms from purple -> amber -> red as fatigue climbs above 60%
            Color fatigueFill = fatigue > 80f
                ? DangerRed
                : (fatigue > 55f ? Color.Lerp(SurvivalFatigueColor, WarningAmber, (fatigue - 55f) / 25f) : SurvivalFatigueColor);

            ApplySurvivalBar(
                _fatigueBar,
                fatigue / 100f,
                $"Mệt {Mathf.RoundToInt(fatigue)}%",
                fatigueFill,
                isWarning: fatigue > 80f,
                pulse);
        }

        private static void ApplySurvivalBar(
            SurvivalBarUi bar,
            float normalizedFill,
            string text,
            Color fillColor,
            bool isWarning,
            float pulse)
        {
            if (bar.FillRect != null)
            {
                float clamped = Mathf.Clamp01(normalizedFill);
                Vector2 maxAnchor = bar.FillRect.anchorMax;
                if (Mathf.Abs(maxAnchor.x - clamped) > 0.002f)
                {
                    maxAnchor.x = clamped;
                    bar.FillRect.anchorMax = maxAnchor;
                }
            }

            if (bar.FillImg != null)
            {
                bar.FillImg.color = isWarning
                    ? Color.Lerp(fillColor, new Color(1f, 0.22f, 0.18f, 1f), 0.35f + 0.55f * pulse)
                    : fillColor;
            }

            if (bar.PillBg != null)
            {
                bar.PillBg.color = isWarning
                    ? Color.Lerp(SurvivalPillBg, new Color(0.55f, 0.08f, 0.08f, 0.94f), 0.35f + 0.65f * pulse)
                    : SurvivalPillBg;
            }

            if (bar.Label != null)
            {
                if (bar.Label.text != text)
                {
                    bar.Label.text = text;
                }

                bar.Label.color = isWarning
                    ? Color.Lerp(TextPrimary, new Color(1f, 0.86f, 0.32f, 1f), pulse)
                    : TextPrimary;
            }
        }

        /// <summary>
        /// Triggers the non-blocking full-screen red crash impact vignette flash (severity in 0..1).
        /// Automatically invoked when <see cref="GoldmoonGameState.CrashFeedbackRequested"/> fires.
        /// </summary>
        public void TriggerCrashFlash(float severity)
        {
            HandleCrashFeedback(severity);
        }

        private void HandleCrashFeedback(float severity)
        {
            float clamped = Mathf.Clamp01(severity);
            float peakAlpha = Mathf.Lerp(0.48f, 0.95f, clamped);
            _crashVignetteAlpha = Mathf.Max(_crashVignetteAlpha, peakAlpha);
            _crashVignetteHoldTimer = 0.14f;

            if (_crashVignetteImg != null)
            {
                if (!_crashVignetteImg.gameObject.activeSelf)
                {
                    _crashVignetteImg.gameObject.SetActive(true);
                }

                _crashVignetteImg.color = new Color(1f, 1f, 1f, _crashVignetteAlpha);
            }
        }

        private void UpdateCrashVignetteFrame()
        {
            if (_crashVignetteImg == null)
            {
                return;
            }

            if (_crashVignetteAlpha <= 0.001f)
            {
                if (_crashVignetteImg.gameObject.activeSelf)
                {
                    _crashVignetteImg.gameObject.SetActive(false);
                }
                return;
            }

            float dt = Time.unscaledDeltaTime;
            if (_crashVignetteHoldTimer > 0f)
            {
                _crashVignetteHoldTimer -= dt;
            }
            else
            {
                _crashVignetteAlpha = Mathf.MoveTowards(_crashVignetteAlpha, 0f, dt * 0.82f);
            }

            _crashVignetteImg.color = new Color(1f, 1f, 1f, _crashVignetteAlpha);
        }

        private void UpdateHanoiNavigationStrip()
        {
            HanoiZoneTracker tracker = HanoiZoneTracker.Instance;
            if (tracker == null)
            {
                return;
            }

            if (_hanoiZoneText != null)
            {
                string zone = string.IsNullOrEmpty(tracker.CurrentZoneName) ? "Tây Hà Nội" : tracker.CurrentZoneName;
                if (_hanoiZoneText.text != zone)
                {
                    _hanoiZoneText.text = zone;
                }
            }

            if (_hanoiCompassText != null)
            {
                string compass = tracker.CurrentCompassText ?? string.Empty;
                if (_hanoiCompassText.text != compass)
                {
                    _hanoiCompassText.text = compass;
                }

                if (compass.StartsWith("QUAY", StringComparison.Ordinal))
                {
                    _hanoiCompassText.color = WarningAmber;
                }
                else if (compass.StartsWith("TẠI ĐÂY", StringComparison.Ordinal))
                {
                    _hanoiCompassText.color = SuccessGreen;
                }
                else
                {
                    _hanoiCompassText.color = CyanAccent;
                }
            }

            if (_hanoiRouteHintText != null)
            {
                string hint = string.IsNullOrEmpty(tracker.NextTurnHint)
                    ? "Theo cột sáng dẫn đường tới mục tiêu"
                    : tracker.NextTurnHint;
                if (_hanoiRouteHintText.text != hint)
                {
                    _hanoiRouteHintText.text = hint;
                }
            }
        }

        private void UpdateStatusBarText(GoldmoonGameState state)
        {
            if (_statusBarText != null)
            {
                int contracts = state.Contracts != null ? state.Contracts.Count : 0;
                _statusBarText.text =
                    $"Ngày {state.CurrentDay}/{GoldmoonGameState.TotalDaysInMonth}  |  {state.GetFormattedTime()}  |  HĐ: {contracts}/1  |  Com 6%: {SalesPipelineEngine.FormatVnd(state.TotalCommissionVnd)}  |  Năng lượng: {state.Energy}%";
            }

            if (_statusBadgeObj != null && _statusBadgeImg != null && _statusBadgeText != null)
            {
                bool canQuickLunch = state.IsLunchBreak && state.Today != null && !state.Today.AteLunchOrRested;
                if (state.IsRushHour)
                {
                    _statusBadgeObj.SetActive(true);
                    _statusBadgeImg.color = DangerRed;
                    _statusBadgeImg.raycastTarget = false;
                    if (_statusBadgeBtn != null) _statusBadgeBtn.interactable = false;
                    _statusBadgeText.text = "TẮC ĐƯỜNG (17:30–19:00)";
                }
                else if (state.IsLunchBreak)
                {
                    _statusBadgeObj.SetActive(true);
                    _statusBadgeImg.color = WarningAmber;
                    _statusBadgeImg.raycastTarget = canQuickLunch;
                    if (_statusBadgeBtn != null) _statusBadgeBtn.interactable = canQuickLunch;
                    _statusBadgeText.text = canQuickLunch ? "NGHỈ TRƯA • Bấm để nghỉ (+30 NL)" : "NGHỈ TRƯA (12:00–13:30)";
                }
                else if (state.IsOnFloor18)
                {
                    _statusBadgeObj.SetActive(true);
                    _statusBadgeImg.color = CyanAccent;
                    _statusBadgeImg.raycastTarget = false;
                    if (_statusBadgeBtn != null) _statusBadgeBtn.interactable = false;
                    _statusBadgeText.text = "TẦNG 18 • GOLDMOON";
                }
                else if (state.IsLinhRidingWithPlayer)
                {
                    _statusBadgeObj.SetActive(true);
                    _statusBadgeImg.color = PinkCoral;
                    _statusBadgeImg.raycastTarget = false;
                    if (_statusBadgeBtn != null) _statusBadgeBtn.interactable = false;
                    _statusBadgeText.text = "LINH ĐANG NGỒI SAU XE";
                }
                else
                {
                    _statusBadgeImg.raycastTarget = false;
                    if (_statusBadgeBtn != null) _statusBadgeBtn.interactable = false;
                    _statusBadgeObj.SetActive(false);
                }
            }
        }

        private void UpdateRoleLabel(GoldmoonGameState state)
        {
            if (_roleToggleLabel == null) return;
            string arrow = _roleDropdownOpen ? "▴" : "▾";
            switch (state.ActiveRole)
            {
                case PlayerRoleType.GoldmoonLedSales:
                    _roleToggleLabel.text = $"Role 1: Sale LED Goldmoon {arrow}";
                    break;
                case PlayerRoleType.CoopRole2TBD:
                    _roleToggleLabel.text = $"Role 2: Co-op tự do {arrow}";
                    break;
                case PlayerRoleType.CoopRole3TBD:
                    _roleToggleLabel.text = $"Role 3: Co-op tự do {arrow}";
                    break;
            }
        }

        private void UpdateObjectiveAndChecklist(GoldmoonGameState state)
        {
            if (_objectiveBodyText != null)
            {
                _objectiveBodyText.text = state.GetCurrentObjectiveText();
            }

            DailyChecklist c = state.Today;
            if (c == null) return;

            bool[] doneFlags =
            {
                c.AteMorningSausage,
                c.BrushedAndWashed,
                c.DroppedLinhAtDinhThon,
                c.ExchangedCccdForCard18,
                c.CheckedInFingerprint,
                c.PickedUpLinh,
                c.CookedDinner,
                c.Showered,
                c.AteDinner,
                c.WashedDishes
            };
            string[] names =
            {
                "Xúc xích", "Đánh răng",
                "Đưa Linh", "Đổi CCCD",
                "Vân tay", "Đón Linh",
                "Nấu ăn", "Tắm",
                "Ăn cơm", "Rửa bát"
            };

            int doneCount = 0;
            for (int i = 0; i < 10; i++)
            {
                if (doneFlags[i]) doneCount++;
                if (_checklistItemLabels[i] != null)
                {
                    _checklistItemLabels[i].text = doneFlags[i] ? $"✓ {names[i]}" : $"○ {names[i]}";
                    _checklistItemLabels[i].color = doneFlags[i] ? SuccessGreen : TextMuted;
                }
            }

            if (_checklistToggleLabel != null)
            {
                string arrow = _checklistExpanded ? "▾" : "▸";
                _checklistToggleLabel.text = $"Việc ngày ({doneCount}/10) {arrow}";
            }
        }

        private void UpdateStationInteractButton()
        {
            if (_stationActionObj == null) return;

            NetworkPlayerController player = NetworkPlayerController.LocalInstance;
            LedPhotoCaptureController photo = LedPhotoCaptureController.Instance;
            bool laptopOpen = GoldmoonLaptopUI.Instance != null && GoldmoonLaptopUI.Instance.IsOpen;
            bool photoActive = photo != null && photo.IsCameraModeActive;

            bool show = player != null &&
                        player.NearestStation != null &&
                        !laptopOpen &&
                        !IsBlockingModalOpen &&
                        !photoActive;

            if (_stationActionObj.activeSelf != show)
            {
                _stationActionObj.SetActive(show);
            }

            if (!show) return;

            // Keep cleanly above LÊN XE [E] (walking) AND cleanly above Speedometer (riding)!
            if (_stationActionRect != null)
            {
                float targetY = player.IsRiding ? 416f : 326f;
                if (Mathf.Abs(_stationActionRect.anchoredPosition.y - targetY) > 0.5f)
                {
                    _stationActionRect.anchoredPosition = new Vector2(-42f, targetY);
                }
            }

            if (_stationActionText != null)
            {
                string prompt = player.StationPromptText;
                if (string.IsNullOrWhiteSpace(prompt))
                {
                    prompt = "TƯƠNG TÁC [E]";
                }
                else
                {
                    prompt = prompt.Trim().ToUpperInvariant();
                    if (!prompt.Contains("[E]"))
                    {
                        prompt += " [E]";
                    }
                }

                _stationActionText.text = prompt;
            }
        }

        private void RefreshPhotoOverlayVisibility()
        {
            LedPhotoCaptureController photo = LedPhotoCaptureController.Instance;
            bool active = photo != null && photo.IsCameraModeActive;
            if (_photoOverlayRoot != null && _photoOverlayRoot.activeSelf != active)
            {
                _photoOverlayRoot.SetActive(active);
            }

            if (active && _photoHeaderText != null)
            {
                _photoHeaderText.text = $"CAMERA NGHIỆM THU — {GetScreenName(photo.ActiveTargetScreen).ToUpperInvariant()}";
            }
        }

        private void UpdatePhotoViewfinderFrame()
        {
            LedPhotoCaptureController photo = LedPhotoCaptureController.Instance;
            bool active = photo != null && photo.IsCameraModeActive;
            if (_photoOverlayRoot != null && _photoOverlayRoot.activeSelf != active)
            {
                RefreshPhotoOverlayVisibility();
            }

            if (!active) return;

            bool framed = photo.IsTargetWellFramed;
            Color frameColor = framed ? SuccessGreen : WarningAmber;

            if (_reticleBars != null)
            {
                for (int i = 0; i < _reticleBars.Length; i++)
                {
                    if (_reticleBars[i] != null)
                    {
                        _reticleBars[i].color = frameColor;
                    }
                }
            }

            if (_reticleStatusBg != null)
            {
                _reticleStatusBg.color = frameColor;
            }

            if (_reticleStatusText != null)
            {
                if (framed)
                {
                    _reticleStatusText.text = "ĐÃ CĂN RÕ MÀN LED ✓ — BẤM CHỤP NGAY!";
                }
                else
                {
                    string hint = photo.FramingHintText;
                    _reticleStatusText.text = string.IsNullOrEmpty(hint) ? "HƯỚNG CAMERA VÀO MÀN LED" : hint;
                }
            }

            if (_photoFlashOverlay != null)
            {
                float alpha = Mathf.Clamp01(photo.ShutterFlashAlpha) * 0.75f;
                _photoFlashOverlay.color = new Color(1f, 1f, 1f, alpha);
            }
        }

        private void UpdateDialogueAndToastTimers()
        {
            if (_dialogueBannerObj != null && _dialogueBannerObj.activeSelf && Time.unscaledTime >= _dialogueHideAt)
            {
                _dialogueBannerObj.SetActive(false);
            }

            if (_toastObj != null && _toastObj.activeSelf && Time.unscaledTime >= _toastHideAt)
            {
                _toastObj.SetActive(false);
            }
        }

        private void UpdateMonthEndVisibility(GoldmoonGameState state)
        {
            bool shouldShow = state != null && state.IsMonthEnded;
            _monthEndModalOpen = shouldShow;

            if (_monthEndBackdrop != null && _monthEndBackdrop.activeSelf != shouldShow)
            {
                _monthEndBackdrop.SetActive(shouldShow);
            }

            if (shouldShow)
            {
                if (_meetingModalOpen)
                {
                    _meetingModalOpen = false;
                    if (_meetingBackdrop != null) _meetingBackdrop.SetActive(false);
                }

                PopulateMonthEndStats(state);
            }

            SyncInputAndPauseState();
        }

        private void PopulateMonthEndStats(GoldmoonGameState state)
        {
            int contractCount = state.Contracts != null ? state.Contracts.Count : 0;

            if (state.IsFired)
            {
                if (_monthEndHeaderBg != null) _monthEndHeaderBg.color = DangerRed;
                if (_monthEndTitle != null) _monthEndTitle.text = "BỊ ĐUỔI VIỆC — 0 HỢP ĐỒNG TRONG THÁNG";
                if (_monthEndSubtitle != null)
                {
                    _monthEndSubtitle.text = "Kết thúc 30 ngày tại Goldmoon Media (Tầng 18, Cao ốc 789) nhưng chưa có hợp đồng LED nào.";
                }
            }
            else
            {
                if (_monthEndHeaderBg != null) _monthEndHeaderBg.color = SuccessGreen;
                if (_monthEndTitle != null)
                {
                    _monthEndTitle.text = contractCount >= 3
                        ? "THĂNG CHỨC BEST SELLER — GOLDMOON MEDIA!"
                        : "VƯỢT KPI THÁNG — NHẬN HOA HỒNG 6%!";
                }

                if (_monthEndSubtitle != null)
                {
                    _monthEndSubtitle.text = "Bạn đã hoàn thành chỉ tiêu Sale DOOH LED và giữ vững công việc tại Goldmoon Media!";
                }
            }

            if (_monthEndStatsText != null)
            {
                _monthEndStatsText.text =
                    $"• Hợp đồng LED đã ký:  <b>{contractCount} hợp đồng</b>\n" +
                    $"• Tổng hoa hồng nhận được (6%):  <b>{SalesPipelineEngine.FormatVnd(state.TotalCommissionVnd)}</b>\n" +
                    $"• Tổng cuộc gọi Cold Call:  <b>{state.TotalCallsMade} cuộc</b>  (Bị từ chối: {state.TotalRejections})\n" +
                    $"• Proposal đã gửi qua Zalo / Email:  <b>{state.TotalProposalsSent} bản</b>\n" +
                    $"• Ảnh nghiệm thu màn LED đã chụp:  <b>{state.PhotosAcceptedCount} ảnh</b>\n" +
                    $"• Chỉ số tình cảm với Linh:  <b>{state.LinhAffection}/100</b>";
            }
        }

        // ------------------------------------------------------------------
        // Event & Button Handlers
        // ------------------------------------------------------------------

        private void ToggleRoleDropdown()
        {
            _roleDropdownOpen = !_roleDropdownOpen;
            if (_roleDropdownPanel != null)
            {
                _roleDropdownPanel.SetActive(_roleDropdownOpen);
            }

            if (GoldmoonGameState.Instance != null)
            {
                UpdateRoleLabel(GoldmoonGameState.Instance);
            }
        }

        private void SelectRole(PlayerRoleType role)
        {
            _roleDropdownOpen = false;
            if (_roleDropdownPanel != null)
            {
                _roleDropdownPanel.SetActive(false);
            }

            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (state != null)
            {
                bool changed = state.ActiveRole != role;
                state.ActiveRole = role;
                UpdateRoleLabel(state);
                if (!changed)
                {
                    ShowToast(role == PlayerRoleType.GoldmoonLedSales
                        ? "Đang chơi Role 1: Sale LED Goldmoon Media (Tầng 18, Cao ốc 789)."
                        : $"{(role == PlayerRoleType.CoopRole2TBD ? "Role 2" : "Role 3")}: [Sắp có kịch bản - Co-op tự do].");
                }
            }
        }

        private void ToggleDailyChecklist()
        {
            _checklistExpanded = !_checklistExpanded;
            if (_checklistBody != null)
            {
                _checklistBody.SetActive(_checklistExpanded);
            }

            if (GoldmoonGameState.Instance != null)
            {
                UpdateObjectiveAndChecklist(GoldmoonGameState.Instance);
            }
        }

        private void OnSkipTimeClicked()
        {
            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (state == null) return;
            state.SkipToNextImportantTime();
            RefreshStateBoundUi();
        }

        private void OnStatusBadgeClicked()
        {
            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (state != null && state.IsLunchBreak && state.Today != null && !state.Today.AteLunchOrRested)
            {
                state.PerformLunchRest();
                RefreshStateBoundUi();
            }
        }

        private void OnStationActionClicked()
        {
            NetworkPlayerController player = NetworkPlayerController.LocalInstance;
            if (player != null)
            {
                player.TryInteractStation();
            }
        }

        private void HandleLedPhotoModeRequested(LedScreenId screenId, Transform billboardTransform)
        {
            LedPhotoCaptureController photo = LedPhotoCaptureController.Instance;
            if (photo != null && !photo.IsCameraModeActive)
            {
                photo.EnterPhotoMode(screenId, billboardTransform);
            }

            RefreshPhotoOverlayVisibility();
        }

        private void OnSnapPhotoClicked()
        {
            LedPhotoCaptureController photo = LedPhotoCaptureController.Instance;
            if (photo == null) return;

            bool ok = photo.TrySnapAcceptancePhoto(out string feedback);
            if (!string.IsNullOrEmpty(feedback))
            {
                ShowToast(feedback);
            }

            if (ok)
            {
                RefreshPhotoOverlayVisibility();
                RefreshStateBoundUi();
            }
        }

        private void OnExitPhotoClicked()
        {
            LedPhotoCaptureController photo = LedPhotoCaptureController.Instance;
            if (photo != null)
            {
                photo.ExitPhotoMode();
            }

            RefreshPhotoOverlayVisibility();
        }

        private void HandleClientMeetingRequested()
        {
            OpenClientMeetingModal();
        }

        public void OpenClientMeetingModal()
        {
            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (state == null || state.IsMonthEnded)
            {
                return;
            }

            _activeMeetingLead = state.GetBookableMeetingLeadNow();
            _meetingModalOpen = true;
            if (_meetingBackdrop != null)
            {
                _meetingBackdrop.SetActive(true);
            }

            if (_activeMeetingLead == null)
            {
                if (_meetingClientHeader != null)
                {
                    _meetingClientHeader.text = state.IsSleepBlockedHour
                        ? "Đã quá khuya (23:30–06:30)"
                        : "Chưa có lịch hẹn gặp khách nào sẵn sàng";
                }

                if (_meetingDealInfo != null)
                {
                    _meetingDealInfo.text = state.IsSleepBlockedHour
                        ? "Khách hàng đã nghỉ ngơi. Bạn có thể hẹn gặp ở mọi khung giờ khác trong ngày!"
                        : "Hãy lên Laptop Tầng 18 (Goldmoon OS) tìm khách → Gọi điện → Gửi Proposal để đặt lịch hẹn trước nhé!";
                }

                if (_meetingPitchGroup != null) _meetingPitchGroup.SetActive(false);
                if (_meetingResultGroup != null)
                {
                    _meetingResultGroup.SetActive(true);
                    if (_meetingResultBannerBg != null) _meetingResultBannerBg.color = ModalInnerBg;
                    if (_meetingResultTitle != null) _meetingResultTitle.text = "CHƯA CÓ KHÁCH HÀNG HẸN GẶP";
                    if (_meetingResultBody != null) _meetingResultBody.text = _meetingDealInfo != null ? _meetingDealInfo.text : string.Empty;
                }
            }
            else
            {
                long estCom = SalesPipelineEngine.CalculateCommissionVnd(_activeMeetingLead.ProposedTotalVnd);
                if (_meetingClientHeader != null)
                {
                    _meetingClientHeader.text = $"{_activeMeetingLead.ContactName} ({_activeMeetingLead.RoleTitle}) — {_activeMeetingLead.CompanyName}";
                }

                if (_meetingDealInfo != null)
                {
                    _meetingDealInfo.text =
                        $"Màn LED quan tâm: {GetScreenName(_activeMeetingLead.ProposedScreen)}  •  Thời hạn: {GetDurationName(_activeMeetingLead.ProposedDuration)}\n" +
                        $"Giá trị đề xuất: {SalesPipelineEngine.FormatVnd(_activeMeetingLead.ProposedTotalVnd)}   |   Hoa hồng 6% nếu chốt: {SalesPipelineEngine.FormatVnd(estCom)}";
                }

                if (_meetingPitchGroup != null) _meetingPitchGroup.SetActive(true);
                if (_meetingResultGroup != null) _meetingResultGroup.SetActive(false);
            }

            SyncInputAndPauseState();
        }

        private void OnSelectMeetingPitch(int pitchIndex)
        {
            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (state == null || _activeMeetingLead == null)
            {
                CloseClientMeetingModal();
                return;
            }

            bool signedOk = state.CompleteClientMeeting(_activeMeetingLead.Id, pitchIndex, out string outcome, out ActiveLedContract signed);

            if (_meetingPitchGroup != null) _meetingPitchGroup.SetActive(false);
            if (_meetingResultGroup != null) _meetingResultGroup.SetActive(true);

            if (signedOk && signed != null)
            {
                if (_meetingResultBannerBg != null) _meetingResultBannerBg.color = new Color(0.09f, 0.28f, 0.18f, 1f);
                if (_meetingResultTitle != null) _meetingResultTitle.text = "CHÚC MỪNG! ĐÃ KÝ HỢP ĐỒNG + HOA HỒNG 6%!";
                if (_meetingResultBody != null)
                {
                    _meetingResultBody.text =
                        $"{outcome}\n\n" +
                        $"Hợp đồng: {signed.ClientCompany} • {GetScreenName(signed.ScreenId)}\n" +
                        $"Giá trị: {SalesPipelineEngine.FormatVnd(signed.ContractValueVnd)}  |  Hoa hồng 6%: +{SalesPipelineEngine.FormatVnd(signed.CommissionVnd)}\n" +
                        $"Bước tiếp theo: Chạy xe tới màn LED {GetScreenName(signed.ScreenId)} để chụp ảnh nghiệm thu gửi Zalo khách!";
                }
            }
            else
            {
                if (_meetingResultBannerBg != null) _meetingResultBannerBg.color = new Color(0.28f, 0.16f, 0.14f, 1f);
                if (_meetingResultTitle != null) _meetingResultTitle.text = "KHÁCH CẦN CÂN NHẮC THÊM";
                if (_meetingResultBody != null)
                {
                    _meetingResultBody.text = string.IsNullOrEmpty(outcome)
                        ? "Khách hàng chưa chốt ngay lần này. Hãy tiếp tục chào thêm khách khác trên Goldmoon OS!"
                        : outcome;
                }
            }

            RefreshStateBoundUi();
        }

        public void CloseClientMeetingModal()
        {
            _meetingModalOpen = false;
            _activeMeetingLead = null;
            if (_meetingBackdrop != null)
            {
                _meetingBackdrop.SetActive(false);
            }

            SyncInputAndPauseState();
        }

        private void OnRestartMonthClicked()
        {
            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (state != null)
            {
                state.RestartMonth();
            }

            _monthEndModalOpen = false;
            if (_monthEndBackdrop != null)
            {
                _monthEndBackdrop.SetActive(false);
            }

            SyncInputAndPauseState();
            RefreshStateBoundUi();
        }

        public void ShowDialogue(string speaker, string message)
        {
            if (_dialogueBannerObj == null || string.IsNullOrEmpty(message)) return;

            _dialogueBannerObj.SetActive(true);
            _dialogueHideAt = Time.unscaledTime + 6.5f;

            string who = string.IsNullOrEmpty(speaker) ? "Thông báo" : speaker;
            if (_dialogueSpeakerText != null)
            {
                _dialogueSpeakerText.text = who;
            }

            if (_dialogueSpeakerBg != null)
            {
                if (who.IndexOf("Linh", StringComparison.OrdinalIgnoreCase) >= 0)
                    _dialogueSpeakerBg.color = PinkCoral;
                else if (who.IndexOf("Lễ tân", StringComparison.OrdinalIgnoreCase) >= 0)
                    _dialogueSpeakerBg.color = CyanAccent;
                else if (who.IndexOf("Khách", StringComparison.OrdinalIgnoreCase) >= 0)
                    _dialogueSpeakerBg.color = WarningAmber;
                else
                    _dialogueSpeakerBg.color = NeutralBtn;
            }

            if (_dialogueMessageText != null)
            {
                _dialogueMessageText.text = message;
            }
        }

        public void ShowToast(string message)
        {
            if (_toastObj == null || string.IsNullOrEmpty(message)) return;
            _toastObj.SetActive(true);
            _toastHideAt = Time.unscaledTime + 3.8f;
            if (_toastText != null)
            {
                _toastText.text = message;
            }
        }

        // ------------------------------------------------------------------
        // Helpers & uGUI Factories
        // ------------------------------------------------------------------

        private static string GetScreenName(LedScreenId screenId)
        {
            LedScreenInfo[] screens = SalesPipelineEngine.LedScreens;
            if (screens != null)
            {
                for (int i = 0; i < screens.Length; i++)
                {
                    if (screens[i] != null && screens[i].Id == screenId)
                    {
                        return screens[i].DisplayName;
                    }
                }
            }
            return screenId.ToString();
        }

        private static string GetDurationName(ContractDuration duration)
        {
            switch (duration)
            {
                case ContractDuration.OneMonth: return "1 tháng";
                case ContractDuration.TwoMonths: return "2 tháng";
                case ContractDuration.SixMonths: return "6 tháng";
                case ContractDuration.OneYear: return "1 năm";
                case ContractDuration.TwoYears: return "2 năm";
                default: return "1 tháng";
            }
        }

        private static GameObject CreateUiObject(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private GameObject CreateRoundedPanel(string name, Transform parent, Color color)
        {
            GameObject go = CreateUiObject(name, parent);
            Image img = go.AddComponent<Image>();
            img.sprite = _roundedSprite;
            img.type = Image.Type.Sliced;
            img.color = color;
            return go;
        }

        private Text CreateLabel(string name, Transform parent, string text, int fontSize, TextAnchor alignment, Color color)
        {
            GameObject go = CreateUiObject(name, parent);
            Text label = go.AddComponent<Text>();
            label.font = _font;
            label.text = text;
            label.fontSize = fontSize;
            label.alignment = alignment;
            label.color = color;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            return label;
        }

        private Button CreateButton(string name, Transform parent, string caption, int fontSize, Color bgColor, out Text captionLabel)
        {
            GameObject go = CreateRoundedPanel(name, parent, bgColor);
            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = go.GetComponent<Image>();

            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
            cb.pressedColor = new Color(0.84f, 0.84f, 0.84f, 1f);
            cb.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.48f);
            btn.colors = cb;

            captionLabel = CreateLabel("Label", go.transform, caption, fontSize, TextAnchor.MiddleCenter, TextPrimary);
            captionLabel.fontStyle = FontStyle.Bold;
            StretchFull(captionLabel.rectTransform, 8f, 2f);
            captionLabel.raycastTarget = false;
            return btn;
        }

        private static void StretchFull(RectTransform rt, float padX = 0f, float padY = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padX, padY);
            rt.offsetMax = new Vector2(-padX, -padY);
        }

        private static void SetTopStretch(RectTransform rt, float padX, float topOffsetY, float height)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, topOffsetY);
            rt.sizeDelta = new Vector2(-padX * 2f, height);
        }

        private static void EnsureEventSystem()
        {
            EventSystem es = EventSystem.current;
            if (es == null)
            {
                es = FindFirstObjectByType<EventSystem>();
            }

            if (es == null)
            {
                GameObject esObj = new GameObject("EventSystem");
                esObj.AddComponent<EventSystem>();
                esObj.AddComponent<InputSystemUIInputModule>();
                return;
            }

            StandaloneInputModule legacy = es.GetComponent<StandaloneInputModule>();
            if (legacy != null)
            {
                Destroy(legacy);
            }

            if (es.GetComponent<InputSystemUIInputModule>() == null)
            {
                es.gameObject.AddComponent<InputSystemUIInputModule>();
            }
        }

        private static Sprite CreateRoundedRectSprite(int size, int cornerRadius, out Texture2D tex)
        {
            tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            float r = cornerRadius;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float cx = Mathf.Clamp(x, r, size - 1 - r);
                    float cy = Mathf.Clamp(y, r, size - 1 - r);
                    float dist = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                    float alpha = Mathf.Clamp01(r - dist + 0.5f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            tex.Apply();
            Vector4 border = new Vector4(cornerRadius + 2, cornerRadius + 2, cornerRadius + 2, cornerRadius + 2);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        }

        private static Sprite CreateCrashVignetteSprite(int size, out Texture2D tex)
        {
            tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp
            };

            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                float ny = (y - half) / half;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - half) / half;
                    // Smooth elliptical radial distance from screen center (0 at center, ~1 at edge, ~1.41 at corners)
                    float radial = Mathf.Sqrt(nx * nx + ny * ny);
                    float edgeFactor = Mathf.SmoothStep(0.36f, 1.18f, radial);
                    float alpha = edgeFactor * edgeFactor * 0.92f;
                    // Deep crimson outer ring transitioning to vivid red mid-feather
                    float r = Mathf.Lerp(0.95f, 0.72f, edgeFactor);
                    float g = Mathf.Lerp(0.14f, 0.03f, edgeFactor);
                    float b = Mathf.Lerp(0.12f, 0.04f, edgeFactor);
                    tex.SetPixel(x, y, new Color(r, g, b, alpha));
                }
            }

            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
