using System;
using System.Globalization;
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
        public bool IsFullHudModalOpen => _meetingModalOpen || _monthEndModalOpen;
        public bool IsHelmetVisorVisible => _helmetVisorAlpha > 0.05f;
        public float HelmetVisorAlpha => _helmetVisorAlpha;
        public bool IsBlockingModalOpen =>
            _meetingModalOpen ||
            _monthEndModalOpen ||
            (PhoneOverlayUI.Instance != null && PhoneOverlayUI.Instance.IsOpen) ||
            (ShopAndServiceModalsUI.Instance != null && ShopAndServiceModalsUI.Instance.IsBlockingModalOpen);

        // Palette aligned with GameHudBuilder & Goldmoon OS
        private static readonly Color CardBg = new Color(0.07f, 0.09f, 0.14f, 0.88f);
        private static readonly Color CardHeaderBg = new Color(0.10f, 0.13f, 0.20f, 0.94f);
        private static readonly Color ModalBg = new Color(0.07f, 0.09f, 0.15f, 0.98f);
        private static readonly Color ModalInnerBg = new Color(0.11f, 0.14f, 0.22f, 0.96f);
        private static readonly Color GoldAccent = new Color(0.95f, 0.72f, 0.20f, 1f);
        private static readonly Color StationBtnColor = new Color(0.14f, 0.62f, 0.84f, 0.96f);
        private static readonly Color CyanAccent = new Color(0.18f, 0.62f, 0.88f, 1f);
        private static readonly Color SuccessGreen = new Color(0.16f, 0.68f, 0.42f, 1f);
        private static readonly Color WarningAmber = new Color(0.90f, 0.56f, 0.14f, 1f);
        private static readonly Color DangerRed = new Color(0.82f, 0.24f, 0.24f, 1f);
        private static readonly Color PinkCoral = new Color(0.88f, 0.40f, 0.52f, 1f);
        private static readonly Color LeaveTeal = new Color(0.14f, 0.58f, 0.56f, 0.96f);
        private static readonly Color HelmetOnTeal = new Color(0.11f, 0.58f, 0.46f, 0.94f);
        private static readonly Color HelmetOffAmber = new Color(0.84f, 0.54f, 0.16f, 0.92f);
        private static readonly Color HelmetAlertGold = new Color(0.98f, 0.72f, 0.18f, 0.98f);
        private static readonly Color NeutralBtn = new Color(0.20f, 0.25f, 0.34f, 0.94f);
        private static readonly Color TextPrimary = new Color(0.96f, 0.97f, 1f, 1f);
        private static readonly Color TextMuted = new Color(0.72f, 0.78f, 0.86f, 1f);
        private static readonly Color SurvivalHealthColor = new Color(0.86f, 0.24f, 0.26f, 1f);
        private static readonly Color SurvivalHungerColor = new Color(0.92f, 0.54f, 0.16f, 1f);
        private static readonly Color SurvivalThirstColor = new Color(0.14f, 0.72f, 0.92f, 1f);
        private static readonly Color SurvivalFatigueColor = new Color(0.60f, 0.42f, 0.92f, 1f);
        private static readonly Color SurvivalStaminaColor = new Color(0.16f, 0.78f, 0.44f, 1f);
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
        private Texture2D _helmetVisorBrowTex;
        private Sprite _helmetVisorBrowSprite;

        // Subscriptions
        private GoldmoonGameState _subscribedState;
        private LedPhotoCaptureController _subscribedPhotoCtrl;

        // Top-Center Status Bar, 5-Bar Survival Cluster & Compact Role Pill
        private Text _statusBarText;
        private SurvivalBarUi _healthBar;
        private SurvivalBarUi _hungerBar;
        private SurvivalBarUi _thirstBar;
        private SurvivalBarUi _fatigueBar;
        private SurvivalBarUi _staminaBar;
        private Text _rolePillLabel;
        private GameObject _statusBadgeObj;
        private Button _statusBadgeBtn;
        private Image _statusBadgeImg;
        private Text _statusBadgeText;

        // Hosted 2D West Hanoi Mini-Map, Full-Screen Red Crash Impact Vignette & Subtle Helmet Visor Overlay
        private HanoiMiniMapUI _miniMap;
        private Image _crashVignetteImg;
        private float _crashVignetteAlpha;
        private float _crashVignetteHoldTimer;
        private GameObject _helmetVisorRoot;
        private CanvasGroup _helmetVisorCanvasGroup;
        private float _helmetVisorAlpha;

        // Compact Top-Right Objective Card & Collapsible Daily Checklist
        private Text _objectiveDistanceText;
        private Text _objectiveBodyText;
        private Text _hanoiStreetArrowText;
        private Button _checklistToggleBtn;
        private Text _checklistToggleLabel;
        private GameObject _checklistBody;
        private bool _checklistExpanded;
        private readonly Text[] _checklistItemLabels = new Text[10];

        // Dedicated Station Interact Button, Push Scooter [F] Button, Compact Phone [P] Button, Police Chase Banner
        private GameObject _stationActionObj;
        private RectTransform _stationActionRect;
        private Text _stationActionText;

        private GameObject _pushScooterBtnObj;
        private Image _pushScooterBtnImg;
        private Text _pushScooterBtnText;

        private GameObject _helmetBtnObj;
        private Image _helmetBtnImg;
        private Text _helmetBtnText;
        private Outline _helmetBtnOutline;

        private Button _phoneQuickBtn;
        private Text _phoneQuickBtnLabel;

        private GameObject _policeChaseBannerObj;
        private Image _policeChaseBgImg;
        private Image _policeChaseLeftLamp;
        private Image _policeChaseRightLamp;
        private RectTransform _toastRect;

        // LED Photo Viewfinder Overlay
        private GameObject _photoOverlayRoot;
        private Image _photoFlashOverlay;
        private Text _photoHeaderText;
        private Image[] _reticleBars;
        private Image _reticleStatusBg;
        private Text _reticleStatusText;
        private Button _photoSnapBtn;

        // Client Meeting Multi-Turn Lower-Third Dialogue Modal (with Café Sitting Animation)
        private GameObject _meetingBackdrop;
        private bool _meetingModalOpen;
        private SalesLead _activeMeetingLead;
        private MeetingDialogueTurn[] _meetingTurns;
        private int _meetingTurnIndex;
        private int _meetingPersuasionScore;
        private bool _meetingAwaitingAdvance;
        private Text _meetingClientHeader;
        private Text _meetingDealInfo;
        private Text _meetingTurnBadge;
        private Text _meetingSpeechText;
        private GameObject _meetingChoicesGroup;
        private readonly Button[] _meetingChoiceBtns = new Button[3];
        private readonly Text[] _meetingChoiceLabels = new Text[3];
        private GameObject _meetingContinueRow;
        private Text _meetingReactionTag;
        private Button _meetingContinueBtn;
        private Text _meetingContinueBtnLabel;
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
            _helmetVisorBrowSprite = CreateHelmetVisorBrowSprite(256, 64, out _helmetVisorBrowTex);

            BuildCanvasHierarchy();
            TrySubscribeSingletons();
            RefreshStateBoundUi();

            if (Application.isPlaying)
            {
                PhoneOverlayUI.EnsureInstance();
                ShopAndServiceModalsUI.EnsureInstance();
            }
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
                if (_meetingModalOpen)
                {
                    NetworkPlayerController.LocalInstance?.ExitCafeMeetingSeat();
                }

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

            if (_helmetVisorBrowTex != null)
            {
                Destroy(_helmetVisorBrowTex);
                _helmetVisorBrowTex = null;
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
            UpdateHelmetVisorFrame();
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

        public static void SyncInputAndPauseState()
        {
            bool laptopOpen = GoldmoonLaptopUI.Instance != null && GoldmoonLaptopUI.Instance.IsOpen;
            bool hudModalOpen = Instance != null && Instance.IsBlockingModalOpen;
            bool phoneOpen = PhoneOverlayUI.Instance != null && PhoneOverlayUI.Instance.IsOpen;
            bool shopModalOpen = ShopAndServiceModalsUI.Instance != null && ShopAndServiceModalsUI.Instance.IsBlockingModalOpen;
            bool blocking = laptopOpen || hudModalOpen || phoneOpen || shopModalOpen;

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

            // Ultra-subtle helmet brow/visor rim placed behind all HUD elements (zero raycast blocking)
            BuildHelmetVisorOverlay(canvasObj.transform);

            GameObject safeRoot = CreateUiObject("SafeAreaRoot", canvasObj.transform);
            StretchFull(safeRoot.GetComponent<RectTransform>());
            safeRoot.AddComponent<SafeAreaFitter>();

            BuildHanoiMiniMap(safeRoot.transform);
            BuildTopCenterStatusBar(safeRoot.transform);
            BuildPoliceChaseBanner(safeRoot.transform);
            BuildTopRightObjectiveCard(safeRoot.transform);
            BuildStationInteractButton(safeRoot.transform);
            BuildPushScooterButton(safeRoot.transform);
            BuildHelmetToggleButton(safeRoot.transform);
            BuildDialogueBanner(safeRoot.transform);
            BuildToastBanner(safeRoot.transform);
            BuildPhotoViewfinderOverlay(safeRoot.transform);
            BuildCrashImpactVignette(canvasObj.transform);
            BuildClientMeetingModal(canvasObj.transform);
            BuildMonthEndScreen(canvasObj.transform);
        }

        private void BuildHelmetVisorOverlay(Transform canvasParent)
        {
            _helmetVisorRoot = CreateUiObject("HelmetVisorOverlay", canvasParent);
            StretchFull(_helmetVisorRoot.GetComponent<RectTransform>());
            _helmetVisorCanvasGroup = _helmetVisorRoot.AddComponent<CanvasGroup>();
            _helmetVisorCanvasGroup.alpha = 0f;
            _helmetVisorCanvasGroup.interactable = false;
            _helmetVisorCanvasGroup.blocksRaycasts = false;

            // Ultra-subtle cool polycarbonate glass tint (~0.04 alpha)
            GameObject tintObj = CreateUiObject("VisorGlassTint", _helmetVisorRoot.transform);
            StretchFull(tintObj.GetComponent<RectTransform>());
            Image tintImg = tintObj.AddComponent<Image>();
            tintImg.color = new Color(0.70f, 0.86f, 0.96f, 0.04f);
            tintImg.raycastTarget = false;

            // Thin curved soft top-edge helmet brow shadow band (~28px nominal depth)
            GameObject browObj = CreateUiObject("VisorTopBrow", _helmetVisorRoot.transform);
            RectTransform browRt = browObj.GetComponent<RectTransform>();
            browRt.anchorMin = new Vector2(0f, 1f);
            browRt.anchorMax = new Vector2(1f, 1f);
            browRt.pivot = new Vector2(0.5f, 1f);
            browRt.anchoredPosition = Vector2.zero;
            browRt.sizeDelta = new Vector2(0f, 36f);
            Image browImg = browObj.AddComponent<Image>();
            browImg.sprite = _helmetVisorBrowSprite;
            browImg.type = Image.Type.Simple;
            browImg.color = Color.white;
            browImg.raycastTarget = false;

            _helmetVisorRoot.SetActive(false);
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
            // Ultra-compact top-center status pill (clear open sky, centered between Co-op header & Objective card)
            GameObject statusBar = CreateRoundedPanel("TopStatusBar", parent, CardBg);
            RectTransform rt = statusBar.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -16f);
            rt.sizeDelta = new Vector2(712f, 38f);
            statusBar.GetComponent<Image>().raycastTarget = false;

            _statusBarText = CreateLabel(
                "StatusBarText",
                statusBar.transform,
                "N1 • 07:00  |  1.0M đ  |  HĐ 0/1  |  Nắng",
                17,
                TextAnchor.MiddleCenter,
                TextPrimary);
            _statusBarText.fontStyle = FontStyle.Bold;
            _statusBarText.supportRichText = true;
            _statusBarText.resizeTextForBestFit = true;
            _statusBarText.resizeTextMinSize = 13;
            _statusBarText.resizeTextMaxSize = 17;
            StretchFull(_statusBarText.rectTransform, 14f, 2f);
            _statusBarText.raycastTarget = false;

            // Sleek horizontal 5-pill Survival Cluster directly beneath Status Bar (22px tall)
            BuildSurvivalBarStrip(parent);

            // Compact sub-row: tiny clean "Mạnh • Sales" pill + dynamic Context Badge (no dropdown clutter!)
            GameObject subRow = CreateUiObject("TopSubStrip", parent);
            RectTransform subRt = subRow.GetComponent<RectTransform>();
            subRt.anchorMin = new Vector2(0.5f, 1f);
            subRt.anchorMax = new Vector2(0.5f, 1f);
            subRt.pivot = new Vector2(0.5f, 1f);
            subRt.anchoredPosition = new Vector2(0f, -86f);
            subRt.sizeDelta = new Vector2(680f, 26f);

            GameObject rolePill = CreateRoundedPanel("RolePill", subRow.transform, CardHeaderBg);
            rolePill.GetComponent<Image>().raycastTarget = false;
            RectTransform roleRt = rolePill.GetComponent<RectTransform>();
            roleRt.anchorMin = new Vector2(0.5f, 0.5f);
            roleRt.anchorMax = new Vector2(0.5f, 0.5f);
            roleRt.pivot = new Vector2(1f, 0.5f);
            roleRt.anchoredPosition = new Vector2(-6f, 0f);
            roleRt.sizeDelta = new Vector2(138f, 24f);

            _rolePillLabel = CreateLabel("RolePillTxt", rolePill.transform, "Mạnh • Sales", 13, TextAnchor.MiddleCenter, GoldAccent);
            _rolePillLabel.fontStyle = FontStyle.Bold;
            StretchFull(_rolePillLabel.rectTransform, 6f, 1f);
            _rolePillLabel.raycastTarget = false;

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
            badgeRt.anchoredPosition = new Vector2(6f, 0f);
            badgeRt.sizeDelta = new Vector2(198f, 24f);

            _statusBadgeText = CreateLabel("BadgeText", _statusBadgeObj.transform, "TẮC ĐƯỜNG", 12, TextAnchor.MiddleCenter, TextPrimary);
            _statusBadgeText.fontStyle = FontStyle.Bold;
            StretchFull(_statusBadgeText.rectTransform, 8f, 1f);
            _statusBadgeText.raycastTarget = false;
            _statusBadgeObj.SetActive(false);
        }

        private void BuildPoliceChaseBanner(Transform parent)
        {
            _policeChaseBannerObj = CreateRoundedPanel("PoliceChaseBanner", parent, new Color(0.68f, 0.10f, 0.14f, 0.94f));
            _policeChaseBgImg = _policeChaseBannerObj.GetComponent<Image>();
            _policeChaseBgImg.raycastTarget = false;

            RectTransform rt = _policeChaseBannerObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -118f);
            rt.sizeDelta = new Vector2(640f, 40f);

            GameObject leftLamp = CreateRoundedPanel("ChaseLampL", _policeChaseBannerObj.transform, DangerRed);
            RectTransform llRt = leftLamp.GetComponent<RectTransform>();
            llRt.anchorMin = new Vector2(0f, 0f);
            llRt.anchorMax = new Vector2(0.06f, 1f);
            llRt.offsetMin = Vector2.zero;
            llRt.offsetMax = Vector2.zero;
            _policeChaseLeftLamp = leftLamp.GetComponent<Image>();
            _policeChaseLeftLamp.raycastTarget = false;

            GameObject rightLamp = CreateRoundedPanel("ChaseLampR", _policeChaseBannerObj.transform, CyanAccent);
            RectTransform rlRt = rightLamp.GetComponent<RectTransform>();
            rlRt.anchorMin = new Vector2(0.94f, 0f);
            rlRt.anchorMax = new Vector2(1f, 1f);
            rlRt.offsetMin = Vector2.zero;
            rlRt.offsetMax = Vector2.zero;
            _policeChaseRightLamp = rightLamp.GetComponent<Image>();
            _policeChaseRightLamp.raycastTarget = false;

            Text txt = CreateLabel(
                "ChaseBannerTxt",
                _policeChaseBannerObj.transform,
                "CSGT TRUY ĐUỔI! CHẠY VỀ 789 HOẶC PHÚ ĐÔ!",
                16,
                TextAnchor.MiddleCenter,
                TextPrimary);
            txt.fontStyle = FontStyle.Bold;
            txt.resizeTextForBestFit = true;
            txt.resizeTextMinSize = 12;
            txt.resizeTextMaxSize = 16;
            StretchFull(txt.rectTransform, 44f, 2f);
            txt.raycastTarget = false;

            _policeChaseBannerObj.SetActive(false);
        }

        private void BuildSurvivalBarStrip(Transform parent)
        {
            GameObject strip = CreateUiObject("SurvivalBarStrip", parent);
            RectTransform rt = strip.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -58f);
            rt.sizeDelta = new Vector2(712f, 22f);

            HorizontalLayoutGroup hlg = strip.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 8f;
            hlg.padding = new RectOffset(0, 0, 0, 0);
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            _healthBar = CreateSurvivalPill("HealthBar", strip.transform, "Máu 100", SurvivalHealthColor);
            _hungerBar = CreateSurvivalPill("HungerBar", strip.transform, "Đói 72", SurvivalHungerColor);
            _thirstBar = CreateSurvivalPill("ThirstBar", strip.transform, "Khát 75", SurvivalThirstColor);
            _fatigueBar = CreateSurvivalPill("FatigueBar", strip.transform, "Mệt 15", SurvivalFatigueColor);
            _staminaBar = CreateSurvivalPill("StaminaBar", strip.transform, "TL 100 • G1", SurvivalStaminaColor);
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
            lbl.resizeTextForBestFit = true;
            lbl.resizeTextMinSize = 10;
            lbl.resizeTextMaxSize = 13;
            StretchFull(lbl.rectTransform, 5f, 1f);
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
            cardRt.anchoredPosition = new Vector2(-18f, -16f);
            cardRt.sizeDelta = new Vector2(310f, 400f);

            // Drastically condensed Objective Card (128px tall: Header + Short Task + Street/Arrow + 3 compact buttons)
            GameObject mainBox = CreateRoundedPanel("ObjectiveMainBox", card.transform, CardBg);
            RectTransform mainRt = mainBox.GetComponent<RectTransform>();
            mainRt.anchorMin = new Vector2(0f, 1f);
            mainRt.anchorMax = new Vector2(1f, 1f);
            mainRt.pivot = new Vector2(0.5f, 1f);
            mainRt.anchoredPosition = Vector2.zero;
            mainRt.sizeDelta = new Vector2(0f, 130f);

            GameObject headerBar = CreateRoundedPanel("HeaderBar", mainBox.transform, CardHeaderBg);
            SetTopStretch(headerBar.GetComponent<RectTransform>(), 0f, 0f, 32f);
            headerBar.GetComponent<Image>().raycastTarget = false;

            _objectiveDistanceText = CreateLabel("DistanceText", headerBar.transform, "Phú Đô • Tại chỗ", 15, TextAnchor.MiddleLeft, GoldAccent);
            _objectiveDistanceText.fontStyle = FontStyle.Bold;
            _objectiveDistanceText.resizeTextForBestFit = true;
            _objectiveDistanceText.resizeTextMinSize = 11;
            _objectiveDistanceText.resizeTextMaxSize = 15;
            StretchFull(_objectiveDistanceText.rectTransform, 12f, 2f);
            _objectiveDistanceText.raycastTarget = false;

            _objectiveBodyText = CreateLabel(
                "ObjectiveText",
                mainBox.transform,
                "Ăn sáng & đi làm",
                15,
                TextAnchor.MiddleLeft,
                TextPrimary);
            _objectiveBodyText.resizeTextForBestFit = true;
            _objectiveBodyText.resizeTextMinSize = 12;
            _objectiveBodyText.resizeTextMaxSize = 15;
            SetTopStretch(_objectiveBodyText.rectTransform, 12f, -35f, 26f);
            _objectiveBodyText.raycastTarget = false;

            // Single concise street + compact arrow line (e.g. "Lê Quang Đạo [>]")
            _hanoiStreetArrowText = CreateLabel(
                "HanoiStreetArrowText",
                mainBox.transform,
                "Làng Phú Đô [^]",
                13,
                TextAnchor.MiddleLeft,
                CyanAccent);
            _hanoiStreetArrowText.fontStyle = FontStyle.Bold;
            _hanoiStreetArrowText.resizeTextForBestFit = true;
            _hanoiStreetArrowText.resizeTextMinSize = 10;
            _hanoiStreetArrowText.resizeTextMaxSize = 13;
            SetTopStretch(_hanoiStreetArrowText.rectTransform, 12f, -63f, 22f);
            _hanoiStreetArrowText.raycastTarget = false;

            // Compact bottom 3-button row: [Việc 0/10]  [>>]  [ĐT [P]]
            GameObject btnRow = CreateUiObject("ObjectiveBtnRow", mainBox.transform);
            RectTransform brRt = btnRow.GetComponent<RectTransform>();
            brRt.anchorMin = new Vector2(0f, 0f);
            brRt.anchorMax = new Vector2(1f, 0f);
            brRt.pivot = new Vector2(0.5f, 0f);
            brRt.anchoredPosition = new Vector2(0f, 8f);
            brRt.sizeDelta = new Vector2(-16f, 30f);

            HorizontalLayoutGroup bHlg = btnRow.AddComponent<HorizontalLayoutGroup>();
            bHlg.spacing = 6f;
            bHlg.childControlWidth = true;
            bHlg.childControlHeight = true;
            bHlg.childForceExpandWidth = false;
            bHlg.childForceExpandHeight = true;

            _checklistToggleBtn = CreateButton("ChecklistToggleBtn", btnRow.transform, "Việc 0/10", 13, NeutralBtn, out _checklistToggleLabel);
            LayoutElement leCheck = _checklistToggleBtn.gameObject.AddComponent<LayoutElement>();
            leCheck.flexibleWidth = 1.4f;
            _checklistToggleBtn.onClick.AddListener(ToggleDailyChecklist);

            Button fastForwardBtn = CreateButton("FastForwardBtn", btnRow.transform, ">>", 14, WarningAmber, out _);
            LayoutElement leSkip = fastForwardBtn.gameObject.AddComponent<LayoutElement>();
            leSkip.preferredWidth = 52f;
            fastForwardBtn.onClick.AddListener(OnSkipTimeClicked);

            _phoneQuickBtn = CreateButton("PhoneQuickBtn", btnRow.transform, "ĐT [P]", 13, new Color(0.12f, 0.44f, 0.72f, 0.96f), out _phoneQuickBtnLabel);
            LayoutElement lePhone = _phoneQuickBtn.gameObject.AddComponent<LayoutElement>();
            lePhone.flexibleWidth = 1.0f;
            _phoneQuickBtn.onClick.AddListener(OnPhoneButtonClicked);

            // Collapsible daily checklist card neatly tucked below condensed mainBox
            _checklistBody = CreateRoundedPanel("ChecklistBody", card.transform, CardBg);
            RectTransform cbRt = _checklistBody.GetComponent<RectTransform>();
            cbRt.anchorMin = new Vector2(0f, 1f);
            cbRt.anchorMax = new Vector2(1f, 1f);
            cbRt.pivot = new Vector2(0.5f, 1f);
            cbRt.anchoredPosition = new Vector2(0f, -136f);
            cbRt.sizeDelta = new Vector2(0f, 224f);

            GridLayoutGroup grid = _checklistBody.AddComponent<GridLayoutGroup>();
            grid.padding = new RectOffset(10, 10, 8, 8);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            grid.spacing = new Vector2(6f, 6f);
            grid.cellSize = new Vector2(142f, 36f);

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
                Text lbl = CreateLabel("Txt", itemObj.transform, $"○ {itemNames[i]}", 13, TextAnchor.MiddleLeft, TextMuted);
                StretchFull(lbl.rectTransform, 8f, 2f);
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
            // Above GameHudBuilder's LÊN XE [E] button (Y: 260..324) when walking
            _stationActionRect.anchoredPosition = new Vector2(-42f, 336f);
            _stationActionRect.sizeDelta = new Vector2(360f, 66f);
            btn.onClick.AddListener(OnStationActionClicked);
            _stationActionObj.SetActive(false);
        }

        private void BuildPushScooterButton(Transform parent)
        {
            // Dedicated DẮT XE [F] / THẢ XE [F] button positioned cleanly to the LEFT of LÊN XE [E] (-42, 260)
            Button btn = CreateButton(
                "PushScooterBtn",
                parent,
                "DẮT XE [F]",
                19,
                WarningAmber,
                out _pushScooterBtnText);
            _pushScooterBtnObj = btn.gameObject;
            _pushScooterBtnImg = _pushScooterBtnObj.GetComponent<Image>();

            RectTransform rt = _pushScooterBtnObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(-264f, 260f);
            rt.sizeDelta = new Vector2(196f, 64f);
            btn.onClick.AddListener(OnPushScooterClicked);
            _pushScooterBtnObj.SetActive(false);
        }

        private void BuildHelmetToggleButton(Transform parent)
        {
            // Sleek compact helmet chip positioned cleanly above Y = 205 (above NHẢY Y:58..184 & PHANH Y:44..168,
            // left of GA X:-208..-42, and cleanly below LÊN XE / DẮT XE Y:260..324) -> ZERO overlap!
            Button btn = CreateButton(
                "HelmetToggleBtn",
                parent,
                "ĐỘI MŨ [H]",
                15,
                HelmetOffAmber,
                out _helmetBtnText);
            _helmetBtnText.resizeTextForBestFit = true;
            _helmetBtnText.resizeTextMinSize = 11;
            _helmetBtnText.resizeTextMaxSize = 15;

            _helmetBtnObj = btn.gameObject;
            _helmetBtnImg = _helmetBtnObj.GetComponent<Image>();
            _helmetBtnOutline = _helmetBtnObj.AddComponent<Outline>();
            _helmetBtnOutline.effectColor = new Color(0.02f, 0.04f, 0.08f, 0.55f);
            _helmetBtnOutline.effectDistance = new Vector2(1.5f, -1.5f);

            RectTransform rt = _helmetBtnObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(-222f, 206f);
            rt.sizeDelta = new Vector2(168f, 42f);
            btn.onClick.AddListener(OnHelmetToggleClicked);
        }

        private void BuildDialogueBanner(Transform parent)
        {
            // Bottom-center cleanly between VirtualJoystick (X: 55..265) and RidingControls (X: 1534..1878)
            _dialogueBannerObj = CreateRoundedPanel("DialogueBanner", parent, CardBg);
            RectTransform rt = _dialogueBannerObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 26f);
            rt.sizeDelta = new Vector2(720f, 92f);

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
            _toastRect = _toastObj.GetComponent<RectTransform>();
            _toastRect.anchorMin = new Vector2(0.5f, 1f);
            _toastRect.anchorMax = new Vector2(0.5f, 1f);
            _toastRect.pivot = new Vector2(0.5f, 1f);
            _toastRect.anchoredPosition = new Vector2(0f, -118f);
            _toastRect.sizeDelta = new Vector2(620f, 38f);
            _toastObj.GetComponent<Image>().raycastTarget = false;

            _toastText = CreateLabel("ToastText", _toastObj.transform, string.Empty, 16, TextAnchor.MiddleCenter, GoldAccent);
            _toastText.fontStyle = FontStyle.Bold;
            _toastText.resizeTextForBestFit = true;
            _toastText.resizeTextMinSize = 12;
            _toastText.resizeTextMaxSize = 16;
            StretchFull(_toastText.rectTransform, 12f, 2f);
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
        // Client Meeting Multi-Turn Dialogue Modal (Lower-Third Café View)
        // ------------------------------------------------------------------

        private void BuildClientMeetingModal(Transform canvasParent)
        {
            // Transparent non-obscuring overlay so upper 2/3 of viewport shows Client NPC, café table,
            // coffee cups, proposal folder, and player's seated hands while talking!
            _meetingBackdrop = CreateUiObject("ClientMeetingBackdrop", canvasParent);
            StretchFull(_meetingBackdrop.GetComponent<RectTransform>());
            Image bg = _meetingBackdrop.AddComponent<Image>();
            bg.color = new Color(0f, 0f, 0f, 0f);
            bg.raycastTarget = true;

            GameObject safeRoot = CreateUiObject("SafeAreaRoot", _meetingBackdrop.transform);
            StretchFull(safeRoot.GetComponent<RectTransform>());
            safeRoot.AddComponent<SafeAreaFitter>();

            // Compact dialogue box docked cleanly in the LOWER THIRD of the screen
            GameObject card = CreateRoundedPanel("ClientMeetingCard", safeRoot.transform, new Color(0.06f, 0.08f, 0.13f, 0.94f));
            RectTransform rt = card.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 16f);
            rt.sizeDelta = new Vector2(1140f, 384f);

            Outline cardRim = card.AddComponent<Outline>();
            cardRim.effectColor = new Color(0.95f, 0.72f, 0.20f, 0.65f);
            cardRim.effectDistance = new Vector2(2f, -2f);

            // Slim header bar: Client Name (left) + Active Round & Turn Badge (right) + Close
            GameObject header = CreateRoundedPanel("Header", card.transform, CardHeaderBg);
            SetTopStretch(header.GetComponent<RectTransform>(), 0f, 0f, 42f);

            _meetingClientHeader = CreateLabel("ClientHeader", header.transform, "GẶP KHÁCH HÀNG TẠI QUÁN CAFÉ", 18, TextAnchor.MiddleLeft, GoldAccent);
            _meetingClientHeader.fontStyle = FontStyle.Bold;
            _meetingClientHeader.resizeTextForBestFit = true;
            _meetingClientHeader.resizeTextMinSize = 13;
            _meetingClientHeader.resizeTextMaxSize = 18;
            RectTransform chRt = _meetingClientHeader.rectTransform;
            chRt.anchorMin = new Vector2(0f, 0f);
            chRt.anchorMax = new Vector2(0.58f, 1f);
            chRt.offsetMin = new Vector2(16f, 2f);
            chRt.offsetMax = new Vector2(-8f, -2f);

            GameObject turnPill = CreateRoundedPanel("TurnPill", header.transform, new Color(0.16f, 0.26f, 0.40f, 1f));
            RectTransform tpRt = turnPill.GetComponent<RectTransform>();
            tpRt.anchorMin = new Vector2(1f, 0.5f);
            tpRt.anchorMax = new Vector2(1f, 0.5f);
            tpRt.pivot = new Vector2(1f, 0.5f);
            tpRt.anchoredPosition = new Vector2(-58f, 0f);
            tpRt.sizeDelta = new Vector2(400f, 28f);

            _meetingTurnBadge = CreateLabel("TurnBadge", turnPill.transform, "Buổi 1/3 • Lượt 1/5", 14, TextAnchor.MiddleCenter, GoldAccent);
            _meetingTurnBadge.fontStyle = FontStyle.Bold;
            _meetingTurnBadge.resizeTextForBestFit = true;
            _meetingTurnBadge.resizeTextMinSize = 11;
            _meetingTurnBadge.resizeTextMaxSize = 14;
            StretchFull(_meetingTurnBadge.rectTransform, 8f, 2f);

            Button closeBtn = CreateButton("CloseMeetingBtn", header.transform, "X", 15, DangerRed, out _);
            RectTransform cRt = closeBtn.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(1f, 0.5f);
            cRt.anchorMax = new Vector2(1f, 0.5f);
            cRt.pivot = new Vector2(1f, 0.5f);
            cRt.anchoredPosition = new Vector2(-10f, 0f);
            cRt.sizeDelta = new Vector2(40f, 28f);
            closeBtn.onClick.AddListener(CloseClientMeetingModal);

            // Slim sub-bar: Deal info + Client objection focus + Live persuasion progress
            GameObject dealBar = CreateRoundedPanel("DealSubBar", card.transform, new Color(0.08f, 0.11f, 0.18f, 0.96f));
            SetTopStretch(dealBar.GetComponent<RectTransform>(), 16f, -45f, 26f);
            dealBar.GetComponent<Image>().raycastTarget = false;

            _meetingDealInfo = CreateLabel("DealInfo", dealBar.transform, string.Empty, 14, TextAnchor.MiddleLeft, CyanAccent);
            _meetingDealInfo.fontStyle = FontStyle.Bold;
            _meetingDealInfo.supportRichText = true;
            _meetingDealInfo.resizeTextForBestFit = true;
            _meetingDealInfo.resizeTextMinSize = 11;
            _meetingDealInfo.resizeTextMaxSize = 14;
            StretchFull(_meetingDealInfo.rectTransform, 12f, 2f);
            _meetingDealInfo.raycastTarget = false;

            // Client speech / reaction quote box
            GameObject speechBox = CreateRoundedPanel("ClientSpeechBox", card.transform, ModalInnerBg);
            SetTopStretch(speechBox.GetComponent<RectTransform>(), 16f, -75f, 82f);

            _meetingSpeechText = CreateLabel("SpeechText", speechBox.transform, string.Empty, 17, TextAnchor.MiddleLeft, TextPrimary);
            _meetingSpeechText.resizeTextForBestFit = true;
            _meetingSpeechText.resizeTextMinSize = 13;
            _meetingSpeechText.resizeTextMaxSize = 17;
            StretchFull(_meetingSpeechText.rectTransform, 16f, 8f);

            // 3 Multi-choice response buttons stacked cleanly in bottom area
            _meetingChoicesGroup = CreateUiObject("MeetingChoicesGroup", card.transform);
            RectTransform cgRt = _meetingChoicesGroup.GetComponent<RectTransform>();
            cgRt.anchorMin = Vector2.zero;
            cgRt.anchorMax = Vector2.one;
            cgRt.offsetMin = new Vector2(16f, 12f);
            cgRt.offsetMax = new Vector2(-16f, -163f);

            Color[] choiceStrips = { CyanAccent, GoldAccent, SuccessGreen };
            for (int i = 0; i < 3; i++)
            {
                int choiceIdx = i;
                GameObject btnObj = CreateRoundedPanel($"ChoiceBtn_{i}", _meetingChoicesGroup.transform, ModalInnerBg);
                SetTopStretch(btnObj.GetComponent<RectTransform>(), 0f, -(i * 68f), 60f);

                Button cBtn = btnObj.AddComponent<Button>();
                cBtn.targetGraphic = btnObj.GetComponent<Image>();
                ColorBlock cb = cBtn.colors;
                cb.normalColor = Color.white;
                cb.highlightedColor = new Color(1.16f, 1.18f, 1.24f, 1f);
                cb.pressedColor = new Color(0.84f, 0.86f, 0.90f, 1f);
                cBtn.colors = cb;

                GameObject strip = CreateRoundedPanel("Strip", btnObj.transform, choiceStrips[i]);
                RectTransform sRt = strip.GetComponent<RectTransform>();
                sRt.anchorMin = new Vector2(0f, 0f);
                sRt.anchorMax = new Vector2(0f, 1f);
                sRt.pivot = new Vector2(0f, 0.5f);
                sRt.anchoredPosition = Vector2.zero;
                sRt.sizeDelta = new Vector2(8f, 0f);
                strip.GetComponent<Image>().raycastTarget = false;

                Text lbl = CreateLabel("ChoiceTxt", btnObj.transform, string.Empty, 16, TextAnchor.MiddleLeft, TextPrimary);
                lbl.resizeTextForBestFit = true;
                lbl.resizeTextMinSize = 12;
                lbl.resizeTextMaxSize = 16;
                StretchFull(lbl.rectTransform, 20f, 4f);
                lbl.raycastTarget = false;

                cBtn.onClick.AddListener(() => OnSelectMeetingChoice(choiceIdx));
                _meetingChoiceBtns[i] = cBtn;
                _meetingChoiceLabels[i] = lbl;
            }

            // Reaction / Continue strip (shown between turns after player picks an answer)
            _meetingContinueRow = CreateUiObject("MeetingContinueRow", card.transform);
            RectTransform crRt = _meetingContinueRow.GetComponent<RectTransform>();
            crRt.anchorMin = Vector2.zero;
            crRt.anchorMax = Vector2.one;
            crRt.offsetMin = new Vector2(16f, 16f);
            crRt.offsetMax = new Vector2(-16f, -163f);

            _meetingReactionTag = CreateLabel("ReactionTag", _meetingContinueRow.transform, string.Empty, 18, TextAnchor.MiddleCenter, GoldAccent);
            _meetingReactionTag.fontStyle = FontStyle.Bold;
            SetTopStretch(_meetingReactionTag.rectTransform, 10f, -16f, 44f);

            _meetingContinueBtn = CreateButton("ContinueTurnBtn", _meetingContinueRow.transform, "Tiếp tục cuộc trò chuyện ▸", 19, GoldAccent, out _meetingContinueBtnLabel);
            _meetingContinueBtnLabel.color = new Color(0.08f, 0.08f, 0.10f, 1f);
            RectTransform contRt = _meetingContinueBtn.GetComponent<RectTransform>();
            contRt.anchorMin = new Vector2(0.5f, 0f);
            contRt.anchorMax = new Vector2(0.5f, 0f);
            contRt.pivot = new Vector2(0.5f, 0f);
            contRt.anchoredPosition = new Vector2(0f, 22f);
            contRt.sizeDelta = new Vector2(420f, 56f);
            _meetingContinueBtn.onClick.AddListener(OnAdvanceMeetingTurnClicked);
            _meetingContinueRow.SetActive(false);

            // Final Result / Contract Signed OR Follow-up OR Rejection panel (also docked cleanly inside the lower-third card!)
            _meetingResultGroup = CreateUiObject("MeetingResultGroup", card.transform);
            RectTransform rgRt = _meetingResultGroup.GetComponent<RectTransform>();
            rgRt.anchorMin = Vector2.zero;
            rgRt.anchorMax = Vector2.one;
            rgRt.offsetMin = new Vector2(16f, 14f);
            rgRt.offsetMax = new Vector2(-16f, -75f);

            GameObject resBanner = CreateRoundedPanel("ResultBanner", _meetingResultGroup.transform, new Color(0.09f, 0.28f, 0.18f, 1f));
            _meetingResultBannerBg = resBanner.GetComponent<Image>();
            RectTransform rbRt = resBanner.GetComponent<RectTransform>();
            rbRt.anchorMin = new Vector2(0f, 0.25f);
            rbRt.anchorMax = new Vector2(1f, 1f);
            rbRt.offsetMin = Vector2.zero;
            rbRt.offsetMax = Vector2.zero;

            _meetingResultTitle = CreateLabel("ResTitle", resBanner.transform, "KÝ HỢP ĐỒNG THÀNH CÔNG!", 24, TextAnchor.MiddleCenter, GoldAccent);
            _meetingResultTitle.fontStyle = FontStyle.Bold;
            _meetingResultTitle.resizeTextForBestFit = true;
            _meetingResultTitle.resizeTextMinSize = 15;
            _meetingResultTitle.resizeTextMaxSize = 24;
            SetTopStretch(_meetingResultTitle.rectTransform, 16f, -12f, 38f);

            _meetingResultBody = CreateLabel("ResBody", resBanner.transform, string.Empty, 17, TextAnchor.MiddleCenter, TextPrimary);
            _meetingResultBody.resizeTextForBestFit = true;
            _meetingResultBody.resizeTextMinSize = 13;
            _meetingResultBody.resizeTextMaxSize = 17;
            RectTransform rBodyRt = _meetingResultBody.rectTransform;
            rBodyRt.anchorMin = Vector2.zero;
            rBodyRt.anchorMax = Vector2.one;
            rBodyRt.offsetMin = new Vector2(20f, 10f);
            rBodyRt.offsetMax = new Vector2(-20f, -56f);

            Button doneBtn = CreateButton("MeetingDoneBtn", _meetingResultGroup.transform, "Đứng dậy & Quay lại công việc", 19, GoldAccent, out Text doneLbl);
            doneLbl.color = new Color(0.08f, 0.08f, 0.10f, 1f);
            RectTransform doneRt = doneBtn.GetComponent<RectTransform>();
            doneRt.anchorMin = new Vector2(0.5f, 0f);
            doneRt.anchorMax = new Vector2(0.5f, 0f);
            doneRt.pivot = new Vector2(0.5f, 0f);
            doneRt.anchoredPosition = new Vector2(0f, 4f);
            doneRt.sizeDelta = new Vector2(400f, 52f);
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
            UpdatePoliceChaseBanner();
            UpdateWeatherAndPhoneStrip(state);
            UpdateStationInteractButton();
            UpdatePushScooterButton();
            UpdateHelmetToggleButton(state);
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
                $"Máu {Mathf.RoundToInt(health)}",
                SurvivalHealthColor,
                isWarning: health < 30f,
                pulse);

            ApplySurvivalBar(
                _hungerBar,
                hunger / 100f,
                $"Đói {Mathf.RoundToInt(hunger)}",
                SurvivalHungerColor,
                isWarning: hunger < 20f,
                pulse);

            ApplySurvivalBar(
                _thirstBar,
                thirst / 100f,
                $"Khát {Mathf.RoundToInt(thirst)}",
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
                $"Mệt {Mathf.RoundToInt(fatigue)}",
                fatigueFill,
                isWarning: fatigue > 80f,
                pulse);

            // Stamina / Gym Fitness bar (emerald green; pulses amber/red when below 22%)
            float staminaNorm = Mathf.Clamp01(state.StaminaNormalized);
            bool lowStamina = staminaNorm < 0.22f;
            Color staminaFill = lowStamina ? WarningAmber : SurvivalStaminaColor;
            int fitnessLv = Mathf.Max(1, state.FitnessLevel);

            ApplySurvivalBar(
                _staminaBar,
                staminaNorm,
                $"TL {Mathf.RoundToInt(Mathf.Max(0f, state.Stamina))} • G{fitnessLv}",
                staminaFill,
                isWarning: lowStamina,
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

        private void UpdateHelmetVisorFrame()
        {
            if (_helmetVisorRoot == null || _helmetVisorCanvasGroup == null)
            {
                return;
            }

            GoldmoonGameState state = GoldmoonGameState.Instance;
            LedPhotoCaptureController photo = LedPhotoCaptureController.Instance;
            bool photoActive = photo != null && photo.IsCameraModeActive;
            bool openingOpen = ShopAndServiceModalsUI.Instance != null && ShopAndServiceModalsUI.Instance.IsOpeningScreenOpen;
            bool shouldShow = state != null && state.IsWearingHelmet && !photoActive && !IsFullHudModalOpen && !openingOpen;

            float targetAlpha = shouldShow ? 1f : 0f;
            _helmetVisorAlpha = Mathf.MoveTowards(_helmetVisorAlpha, targetAlpha, Time.unscaledDeltaTime / 0.35f);

            bool visible = _helmetVisorAlpha > 0.001f;
            if (_helmetVisorRoot.activeSelf != visible)
            {
                _helmetVisorRoot.SetActive(visible);
            }

            if (visible)
            {
                _helmetVisorCanvasGroup.alpha = _helmetVisorAlpha;
            }
        }

        private void UpdateHelmetToggleButton(GoldmoonGameState state)
        {
            if (_helmetBtnObj == null)
            {
                return;
            }

            LedPhotoCaptureController photo = LedPhotoCaptureController.Instance;
            bool laptopOpen = GoldmoonLaptopUI.Instance != null && GoldmoonLaptopUI.Instance.IsOpen;
            bool photoActive = photo != null && photo.IsCameraModeActive;
            bool monthEnded = state != null && state.IsMonthEnded;

            bool show = !laptopOpen && !IsBlockingModalOpen && !photoActive && !monthEnded;
            if (_helmetBtnObj.activeSelf != show)
            {
                _helmetBtnObj.SetActive(show);
            }

            if (!show)
            {
                return;
            }

            bool wearing = state != null && state.IsWearingHelmet;
            NetworkPlayerController player = NetworkPlayerController.LocalInstance;
            bool ridingWithoutHelmet = !wearing && player != null && player.IsRiding;

            string desiredLabel = wearing ? "ĐÃ ĐỘI MŨ [H]" : "ĐỘI MŨ [H]";
            if (_helmetBtnText != null && _helmetBtnText.text != desiredLabel)
            {
                _helmetBtnText.text = desiredLabel;
            }

            if (_helmetBtnImg != null)
            {
                if (wearing)
                {
                    _helmetBtnImg.color = HelmetOnTeal;
                }
                else if (ridingWithoutHelmet)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5.2f);
                    _helmetBtnImg.color = Color.Lerp(HelmetOffAmber, HelmetAlertGold, pulse * 0.80f);
                }
                else
                {
                    _helmetBtnImg.color = HelmetOffAmber;
                }
            }

            if (_helmetBtnOutline != null)
            {
                if (wearing)
                {
                    _helmetBtnOutline.effectColor = new Color(0.28f, 0.90f, 0.72f, 0.55f);
                }
                else if (ridingWithoutHelmet)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5.2f);
                    _helmetBtnOutline.effectColor = Color.Lerp(
                        new Color(0.95f, 0.66f, 0.16f, 0.45f),
                        new Color(1.00f, 0.90f, 0.36f, 0.95f),
                        pulse);
                }
                else
                {
                    _helmetBtnOutline.effectColor = new Color(0.02f, 0.04f, 0.08f, 0.55f);
                }
            }
        }

        private void UpdateHanoiNavigationStrip()
        {
            if (_hanoiStreetArrowText == null)
            {
                return;
            }

            HanoiZoneTracker tracker = HanoiZoneTracker.Instance;
            if (tracker == null)
            {
                return;
            }

            string street = FormatCompactStreetName(tracker.CurrentZoneName);
            string arrow = FormatCompactArrow(tracker.CurrentCompassText);
            string combined = string.IsNullOrEmpty(arrow) ? street : $"{street} {arrow}";

            if (_hanoiStreetArrowText.text != combined)
            {
                _hanoiStreetArrowText.text = combined;
            }

            if (arrow == "[v]")
            {
                _hanoiStreetArrowText.color = WarningAmber;
            }
            else if (arrow == "[✓]")
            {
                _hanoiStreetArrowText.color = SuccessGreen;
            }
            else
            {
                _hanoiStreetArrowText.color = CyanAccent;
            }
        }

        private void UpdateStatusBarText(GoldmoonGameState state)
        {
            if (_statusBarText != null)
            {
                int contracts = state.Contracts != null ? state.Contracts.Count : 0;
                HanoiWeatherAndDayNight weather = HanoiWeatherAndDayNight.Instance;
                string weatherText = weather != null ? weather.GetWeatherLabelVi() : "Nắng";
                string weatherColored = (weather != null && weather.IsRaining)
                    ? $"<color=#5CC8FF>{weatherText}</color>"
                    : $"<color=#F8C846>{weatherText}</color>";
                string cashPart = $"<color=#6BF0A2>{FormatCompactVnd(state.CashVnd)}</color>";
                string debtPart = state.DebtVnd > 0
                    ? $"  |  <color=#FF6464>Nợ {FormatCompactVnd(state.DebtVnd)}</color>"
                    : string.Empty;

                _statusBarText.text =
                    $"N{state.CurrentDay} • {state.GetFormattedTime()}  |  {cashPart}{debtPart}  |  HĐ {contracts}/1  |  {weatherColored}";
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
                    _statusBadgeText.text = "TẮC ĐƯỜNG";
                }
                else if (state.IsOnApprovedLeaveToday)
                {
                    _statusBadgeObj.SetActive(true);
                    _statusBadgeImg.color = LeaveTeal;
                    _statusBadgeImg.raycastTarget = false;
                    if (_statusBadgeBtn != null) _statusBadgeBtn.interactable = false;
                    _statusBadgeText.text = "NGHỈ PHÉP";
                }
                else if (state.IsLunchBreak)
                {
                    _statusBadgeObj.SetActive(true);
                    _statusBadgeImg.color = WarningAmber;
                    _statusBadgeImg.raycastTarget = canQuickLunch;
                    if (_statusBadgeBtn != null) _statusBadgeBtn.interactable = canQuickLunch;
                    _statusBadgeText.text = canQuickLunch ? "NGHỈ TRƯA (+30)" : "NGHỈ TRƯA";
                }
                else if (state.IsOnFloor18)
                {
                    _statusBadgeObj.SetActive(true);
                    _statusBadgeImg.color = CyanAccent;
                    _statusBadgeImg.raycastTarget = false;
                    if (_statusBadgeBtn != null) _statusBadgeBtn.interactable = false;
                    _statusBadgeText.text = "TẦNG 18 • 789";
                }
                else if (state.IsLinhRidingWithPlayer)
                {
                    _statusBadgeObj.SetActive(true);
                    _statusBadgeImg.color = PinkCoral;
                    _statusBadgeImg.raycastTarget = false;
                    if (_statusBadgeBtn != null) _statusBadgeBtn.interactable = false;
                    _statusBadgeText.text = "LINH NGỒI SAU";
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
            if (_rolePillLabel == null) return;
            switch (state.ActiveRole)
            {
                case PlayerRoleType.GoldmoonLedSales:
                    _rolePillLabel.text = "Mạnh • Sales";
                    break;
                case PlayerRoleType.CoopRole2TBD:
                    _rolePillLabel.text = "Huy • Coder";
                    break;
                case PlayerRoleType.CoopRole3TBD:
                    _rolePillLabel.text = "Long • Kế toán";
                    break;
            }
        }

        private void UpdateObjectiveAndChecklist(GoldmoonGameState state)
        {
            if (_objectiveBodyText != null)
            {
                _objectiveBodyText.text = CondenseObjectiveText(state.GetCurrentObjectiveText());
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
                _checklistToggleLabel.text = $"Việc {doneCount}/10";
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
                float targetY = player.IsRiding ? 416f : 336f;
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

        private void UpdatePoliceChaseBanner()
        {
            if (_policeChaseBannerObj == null) return;

            HanoiPoliceController police = HanoiPoliceController.Instance;
            bool chasing = police != null && police.IsChasing && !IsBlockingModalOpen;

            if (_policeChaseBannerObj.activeSelf != chasing)
            {
                _policeChaseBannerObj.SetActive(chasing);
            }

            if (_toastRect != null)
            {
                float targetToastY = chasing ? -164f : -118f;
                if (Mathf.Abs(_toastRect.anchoredPosition.y - targetToastY) > 0.5f)
                {
                    _toastRect.anchoredPosition = new Vector2(0f, targetToastY);
                }
            }

            if (!chasing) return;

            bool flashPhase = Mathf.FloorToInt(Time.unscaledTime * 7.0f) % 2 == 0;
            Color redCol = new Color(0.86f, 0.14f, 0.16f, 0.96f);
            Color blueCol = new Color(0.10f, 0.38f, 0.90f, 0.96f);

            if (_policeChaseBgImg != null)
            {
                _policeChaseBgImg.color = flashPhase
                    ? new Color(0.58f, 0.10f, 0.14f, 0.94f)
                    : new Color(0.08f, 0.22f, 0.54f, 0.94f);
            }

            if (_policeChaseLeftLamp != null)
            {
                _policeChaseLeftLamp.color = flashPhase ? redCol : blueCol;
            }

            if (_policeChaseRightLamp != null)
            {
                _policeChaseRightLamp.color = flashPhase ? blueCol : redCol;
            }
        }

        private void UpdateWeatherAndPhoneStrip(GoldmoonGameState state)
        {
            if (_phoneQuickBtnLabel != null)
            {
                bool hasDebt = state != null && state.DebtVnd > 0;
                string caption = hasDebt ? "ĐT [P] • NỢ" : "ĐT [P]";
                if (_phoneQuickBtnLabel.text != caption)
                {
                    _phoneQuickBtnLabel.text = caption;
                }

                _phoneQuickBtnLabel.color = hasDebt ? GoldAccent : TextPrimary;
            }
        }

        private void UpdatePushScooterButton()
        {
            if (_pushScooterBtnObj == null) return;

            NetworkPlayerController player = NetworkPlayerController.LocalInstance;
            LedPhotoCaptureController photo = LedPhotoCaptureController.Instance;
            bool laptopOpen = GoldmoonLaptopUI.Instance != null && GoldmoonLaptopUI.Instance.IsOpen;
            bool photoActive = photo != null && photo.IsCameraModeActive;

            bool show = player != null &&
                        (player.CanPushNearbyScooter || player.IsPushingScooter) &&
                        !laptopOpen &&
                        !IsBlockingModalOpen &&
                        !photoActive;

            if (_pushScooterBtnObj.activeSelf != show)
            {
                _pushScooterBtnObj.SetActive(show);
            }

            if (!show) return;

            bool pushing = player.IsPushingScooter;
            if (_pushScooterBtnText != null)
            {
                string label = pushing ? "THẢ XE [F]" : "DẮT XE [F]";
                if (_pushScooterBtnText.text != label)
                {
                    _pushScooterBtnText.text = label;
                }
            }

            if (_pushScooterBtnImg != null)
            {
                _pushScooterBtnImg.color = pushing ? DangerRed : WarningAmber;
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
                    NetworkPlayerController.LocalInstance?.ExitCafeMeetingSeat();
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

        private void OnPushScooterClicked()
        {
            NetworkPlayerController player = NetworkPlayerController.LocalInstance;
            if (player != null)
            {
                player.TryTogglePushScooter();
            }
        }

        /// <summary>
        /// Toggles the safety helmet from the HUD chip (invokes NetworkPlayerController.TryToggleHelmet with GoldmoonGameState fallback).
        /// </summary>
        public void TriggerHelmetToggleFromHud()
        {
            OnHelmetToggleClicked();
        }

        private void OnHelmetToggleClicked()
        {
            NetworkPlayerController player = NetworkPlayerController.LocalInstance;
            if (player != null)
            {
                player.TryToggleHelmet();
                return;
            }

            GoldmoonGameState.Instance?.ToggleHelmet();
        }

        private void OnPhoneButtonClicked()
        {
            PhoneOverlayUI phone = PhoneOverlayUI.EnsureInstance();
            if (phone != null)
            {
                phone.Toggle();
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

            PhoneOverlayUI.Instance?.Close();
            ShopAndServiceModalsUI.Instance?.CloseActiveServiceModal();

            // Sit player smoothly down at the café table facing the Client NPC!
            TryEnterCafeMeetingSeatPose();

            _activeMeetingLead = state.GetBookableMeetingLeadNow();
            _meetingTurns = null;
            _meetingTurnIndex = 0;
            _meetingPersuasionScore = 0;
            _meetingAwaitingAdvance = false;
            _meetingModalOpen = true;

            if (_meetingBackdrop != null)
            {
                _meetingBackdrop.SetActive(true);
            }

            if (_activeMeetingLead == null)
            {
                SalesLead waitLead = state.GetNextFollowUpLeadWaiting();
                if (waitLead != null)
                {
                    ShowToast($"Chưa đến ngày hẹn với {waitLead.CompanyName} — hẹn Buổi {waitLead.MeetingRound} vào Ngày {waitLead.FollowUpDueDay}!");
                }

                if (_meetingSpeechText != null) _meetingSpeechText.text = string.Empty;
                if (_meetingChoicesGroup != null) _meetingChoicesGroup.SetActive(false);
                if (_meetingContinueRow != null) _meetingContinueRow.SetActive(false);

                if (!state.IsSleepBlockedHour && waitLead != null)
                {
                    int maxRounds = Mathf.Max(1, waitLead.MaxRoundsRequired);
                    int roundNum = Mathf.Clamp(waitLead.MeetingRound, 1, maxRounds);
                    int diffDays = Mathf.Max(0, waitLead.FollowUpDueDay - state.CurrentDay);
                    string focus = string.IsNullOrWhiteSpace(waitLead.ClientObjectionFocus)
                        ? "Hiệu quả & ngân sách"
                        : waitLead.ClientObjectionFocus.Trim();

                    if (_meetingClientHeader != null)
                    {
                        _meetingClientHeader.text = $"Chưa đến ngày hẹn — {waitLead.CompanyName}";
                    }

                    if (_meetingDealInfo != null)
                    {
                        _meetingDealInfo.text =
                            $"Buổi {roundNum}/{maxRounds} • Hẹn Ngày {waitLead.FollowUpDueDay} (còn {diffDays} ngày)  |  <color=#F8C846>Mối quan tâm: {focus}</color>";
                    }

                    if (_meetingTurnBadge != null)
                    {
                        _meetingTurnBadge.text = $"Hẹn Buổi {roundNum} • Ngày {waitLead.FollowUpDueDay}";
                    }

                    if (_meetingResultGroup != null)
                    {
                        _meetingResultGroup.SetActive(true);
                        if (_meetingResultBannerBg != null) _meetingResultBannerBg.color = new Color(0.32f, 0.22f, 0.07f, 1f);
                        if (_meetingResultTitle != null)
                        {
                            _meetingResultTitle.text = $"HẸN GẶP LẠI — BUỔI {roundNum} (NGÀY {waitLead.FollowUpDueDay})";
                            _meetingResultTitle.color = GoldAccent;
                        }

                        if (_meetingResultBody != null)
                        {
                            _meetingResultBody.text =
                                $"Chưa đến ngày hẹn với {waitLead.CompanyName} — hẹn Buổi {waitLead.MeetingRound} vào Ngày {waitLead.FollowUpDueDay}!\n" +
                                $"Hãy tiếp tục làm việc, tập gym hoặc sang ngày mới rồi quay lại Quán Café để tiếp tục thuyết phục khách nhé.";
                        }
                    }
                }
                else
                {
                    if (_meetingClientHeader != null)
                    {
                        _meetingClientHeader.text = state.IsSleepBlockedHour
                            ? "Đã quá khuya (23:30–06:30)"
                            : "Chưa có lịch hẹn gặp khách nào sẵn sàng";
                    }

                    if (_meetingDealInfo != null)
                    {
                        _meetingDealInfo.text = "Quán Café Goldmoon • Đối diện Cao ốc 789";
                    }

                    if (_meetingTurnBadge != null)
                    {
                        _meetingTurnBadge.text = "Chờ hẹn";
                    }

                    string infoBody = state.IsSleepBlockedHour
                        ? "Khách hàng đã nghỉ ngơi. Bạn có thể hẹn gặp ở mọi khung giờ khác trong ngày!"
                        : "Hãy lên Laptop Tầng 18 (Goldmoon OS) tìm khách → Gọi điện → Gửi Proposal để đặt lịch hẹn trước nhé!";

                    if (_meetingResultGroup != null)
                    {
                        _meetingResultGroup.SetActive(true);
                        if (_meetingResultBannerBg != null) _meetingResultBannerBg.color = ModalInnerBg;
                        if (_meetingResultTitle != null)
                        {
                            _meetingResultTitle.text = "CHƯA CÓ KHÁCH HÀNG HẸN GẶP";
                            _meetingResultTitle.color = GoldAccent;
                        }

                        if (_meetingResultBody != null) _meetingResultBody.text = infoBody;
                    }
                }
            }
            else
            {
                if (_meetingClientHeader != null)
                {
                    _meetingClientHeader.text = $"{_activeMeetingLead.ContactName} ({_activeMeetingLead.RoleTitle}) — {_activeMeetingLead.CompanyName}";
                }

                RefreshMeetingDealInfo(state);

                _meetingTurns = state.BuildMeetingScriptForLead(_activeMeetingLead);
                if (_meetingResultGroup != null) _meetingResultGroup.SetActive(false);
                if (_meetingContinueRow != null) _meetingContinueRow.SetActive(false);

                if (_meetingTurns != null && _meetingTurns.Length > 0)
                {
                    ShowCurrentMeetingTurn();
                }
                else
                {
                    FinalizeActiveMeetingChoices();
                }
            }

            SyncInputAndPauseState();
        }

        private void RefreshMeetingDealInfo(GoldmoonGameState state)
        {
            if (_meetingDealInfo == null || _activeMeetingLead == null || state == null)
            {
                return;
            }

            long estCom = SalesPipelineEngine.CalculateCommissionVnd(_activeMeetingLead.ProposedTotalVnd);
            int passThreshold = state.GetMeetingPassThreshold(_activeMeetingLead);
            string focus = string.IsNullOrWhiteSpace(_activeMeetingLead.ClientObjectionFocus)
                ? "Hiệu quả & chi phí"
                : _activeMeetingLead.ClientObjectionFocus.Trim();
            string scoreColor = _meetingPersuasionScore >= passThreshold ? "#6BF0A2" : "#F8C846";

            _meetingDealInfo.text =
                $"{GetScreenName(_activeMeetingLead.ProposedScreen)} • {GetDurationName(_activeMeetingLead.ProposedDuration)} • Com 6%: {SalesPipelineEngine.FormatVndShort(estCom)}" +
                $"  |  <color=#F8C846>Mối quan tâm: {focus}</color>" +
                $"  |  <color={scoreColor}>Điểm thuyết phục: {_meetingPersuasionScore}/{passThreshold}</color>";
        }

        private void ShowCurrentMeetingTurn()
        {
            if (_meetingTurns == null || _meetingTurnIndex < 0 || _meetingTurnIndex >= _meetingTurns.Length)
            {
                FinalizeActiveMeetingChoices();
                return;
            }

            GoldmoonGameState state = GoldmoonGameState.Instance;
            MeetingDialogueTurn turn = _meetingTurns[_meetingTurnIndex];
            _meetingAwaitingAdvance = false;
            NetworkPlayerController.LocalInstance?.SetCafeMeetingTalking(true);

            if (_meetingTurnBadge != null)
            {
                string roundTitle = state != null && _activeMeetingLead != null
                    ? state.GetMeetingRoundTitleVi(_activeMeetingLead)
                    : "Buổi gặp";
                _meetingTurnBadge.text = $"{roundTitle} • Lượt {_meetingTurnIndex + 1}/{_meetingTurns.Length}";
            }

            RefreshMeetingDealInfo(state);

            if (_meetingSpeechText != null)
            {
                string who = _activeMeetingLead != null ? _activeMeetingLead.ContactName : "Khách hàng";
                _meetingSpeechText.text = $"{who}: \"{turn.ClientLine}\"";
            }

            if (_meetingChoicesGroup != null) _meetingChoicesGroup.SetActive(true);
            if (_meetingContinueRow != null) _meetingContinueRow.SetActive(false);
            if (_meetingResultGroup != null) _meetingResultGroup.SetActive(false);

            MeetingChoiceOption[] opts = turn.Options;
            for (int i = 0; i < _meetingChoiceBtns.Length; i++)
            {
                bool hasOpt = opts != null && i < opts.Length && opts[i] != null;
                if (_meetingChoiceBtns[i] != null)
                {
                    _meetingChoiceBtns[i].gameObject.SetActive(hasOpt);
                }

                if (hasOpt && _meetingChoiceLabels[i] != null)
                {
                    _meetingChoiceLabels[i].text = $"{i + 1}. {opts[i].Text}";
                }
            }
        }

        /// <summary>
        /// Selects one of the 3 choice options for the current Client Meeting turn.
        /// Public so automated Play Mode tests can step through multi-turn negotiations deterministically.
        /// </summary>
        public void OnSelectMeetingChoice(int choiceIndex)
        {
            if (!_meetingModalOpen || _meetingAwaitingAdvance || _meetingTurns == null)
            {
                return;
            }

            if (_meetingTurnIndex < 0 || _meetingTurnIndex >= _meetingTurns.Length)
            {
                FinalizeActiveMeetingChoices();
                return;
            }

            MeetingDialogueTurn turn = _meetingTurns[_meetingTurnIndex];
            if (turn == null || turn.Options == null || choiceIndex < 0 || choiceIndex >= turn.Options.Length)
            {
                return;
            }

            MeetingChoiceOption picked = turn.Options[choiceIndex];
            if (picked == null) return;

            _meetingPersuasionScore += picked.PersuasionDelta;
            _meetingAwaitingAdvance = true;
            NetworkPlayerController.LocalInstance?.SetCafeMeetingTalking(false);
            RefreshMeetingDealInfo(GoldmoonGameState.Instance);

            if (_meetingSpeechText != null)
            {
                string who = _activeMeetingLead != null ? _activeMeetingLead.ContactName : "Khách hàng";
                _meetingSpeechText.text = $"{who} phản hồi: \"{picked.ClientReaction}\"";
            }

            if (_meetingChoicesGroup != null) _meetingChoicesGroup.SetActive(false);
            if (_meetingContinueRow != null) _meetingContinueRow.SetActive(true);

            if (_meetingReactionTag != null)
            {
                if (picked.PersuasionDelta >= 2)
                {
                    _meetingReactionTag.text = "Khách gật đầu hài lòng!";
                    _meetingReactionTag.color = SuccessGreen;
                }
                else if (picked.PersuasionDelta >= 1)
                {
                    _meetingReactionTag.text = "Khách lắng nghe, ghi nhận.";
                    _meetingReactionTag.color = GoldAccent;
                }
                else if (picked.PersuasionDelta == 0)
                {
                    _meetingReactionTag.text = "Khách cân nhắc, chưa thật yên tâm...";
                    _meetingReactionTag.color = WarningAmber;
                }
                else
                {
                    _meetingReactionTag.text = "Khách chưa thật thuyết phục...";
                    _meetingReactionTag.color = DangerRed;
                }
            }

            bool isLastTurn = _meetingTurnIndex >= _meetingTurns.Length - 1;
            if (_meetingContinueBtnLabel != null)
            {
                _meetingContinueBtnLabel.text = isLastTurn
                    ? "Xem kết quả ▸"
                    : $"Lượt {_meetingTurnIndex + 2}/{_meetingTurns.Length} ▸";
            }
        }

        public void OnAdvanceMeetingTurnClicked()
        {
            if (!_meetingModalOpen || !_meetingAwaitingAdvance)
            {
                return;
            }

            _meetingTurnIndex++;
            if (_meetingTurns == null || _meetingTurnIndex >= _meetingTurns.Length)
            {
                FinalizeActiveMeetingChoices();
            }
            else
            {
                ShowCurrentMeetingTurn();
            }
        }

        private void FinalizeActiveMeetingChoices()
        {
            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (state == null || _activeMeetingLead == null)
            {
                CloseClientMeetingModal();
                return;
            }

            MeetingOutcomeKind outcomeKind = state.FinalizeChoiceBasedMeetingDetailed(
                _activeMeetingLead.Id,
                _meetingPersuasionScore,
                out string outcome,
                out ActiveLedContract signedContract,
                out int scheduledNextDay,
                out int nextRound);

            RefreshMeetingDealInfo(state);

            if (_meetingChoicesGroup != null) _meetingChoicesGroup.SetActive(false);
            if (_meetingContinueRow != null) _meetingContinueRow.SetActive(false);
            if (_meetingResultGroup != null) _meetingResultGroup.SetActive(true);

            if (outcomeKind == MeetingOutcomeKind.Signed)
            {
                if (_meetingTurnBadge != null) _meetingTurnBadge.text = "CHỐT HỢP ĐỒNG!";
                if (_meetingResultBannerBg != null) _meetingResultBannerBg.color = new Color(0.09f, 0.28f, 0.18f, 1f);
                if (_meetingResultTitle != null)
                {
                    _meetingResultTitle.text = "KÝ HỢP ĐỒNG THÀNH CÔNG!";
                    _meetingResultTitle.color = GoldAccent;
                }

                if (_meetingResultBody != null)
                {
                    if (signedContract != null)
                    {
                        _meetingResultBody.text =
                            $"{outcome}\n" +
                            $"Hợp đồng: {signedContract.ClientCompany} • {GetScreenName(signedContract.ScreenId)} | Giá trị: {SalesPipelineEngine.FormatVnd(signedContract.ContractValueVnd)}\n" +
                            $"Hoa hồng 6% đã cộng ví: +{SalesPipelineEngine.FormatVnd(signedContract.CommissionVnd)} • Hãy tới màn LED chụp ảnh nghiệm thu!";
                    }
                    else
                    {
                        _meetingResultBody.text = string.IsNullOrEmpty(outcome)
                            ? "Khách hàng đã ký hợp đồng DOOH LED Goldmoon! Hãy tới màn LED chụp ảnh nghiệm thu."
                            : outcome;
                    }
                }
            }
            else if (outcomeKind == MeetingOutcomeKind.FollowUpScheduled)
            {
                if (_meetingTurnBadge != null) _meetingTurnBadge.text = $"HẸN BUỔI {nextRound} • N{scheduledNextDay}";
                if (_meetingResultBannerBg != null) _meetingResultBannerBg.color = new Color(0.34f, 0.23f, 0.07f, 1f);
                if (_meetingResultTitle != null)
                {
                    _meetingResultTitle.text = $"HẸN GẶP LẠI — BUỔI {nextRound} (NGÀY {scheduledNextDay})";
                    _meetingResultTitle.color = GoldAccent;
                }

                if (_meetingResultBody != null)
                {
                    _meetingResultBody.text = string.IsNullOrEmpty(outcome)
                        ? $"Khách hàng quan tâm nhưng cần thêm thời gian trình duyệt nội bộ.\nHẹn gặp lại vào Ngày {scheduledNextDay} (Buổi {nextRound}) tại Quán Café đối diện 789!"
                        : $"{outcome}\n→ Theo dõi lịch hẹn Buổi {nextRound} (Ngày {scheduledNextDay}) trong Laptop Goldmoon OS (Tab 4).";
                }
            }
            else
            {
                if (_meetingTurnBadge != null) _meetingTurnBadge.text = "BỊ TỪ CHỐI";
                if (_meetingResultBannerBg != null) _meetingResultBannerBg.color = new Color(0.32f, 0.12f, 0.13f, 1f);
                if (_meetingResultTitle != null)
                {
                    _meetingResultTitle.text = "KHÁCH TỪ CHỐI HỢP ĐỒNG";
                    _meetingResultTitle.color = new Color(1f, 0.56f, 0.52f, 1f);
                }

                if (_meetingResultBody != null)
                {
                    _meetingResultBody.text = string.IsNullOrEmpty(outcome)
                        ? "Khách hàng chưa thấy đủ thuyết phục nên từ chối ký đợt này. Hãy quay lại Laptop Goldmoon OS tìm khách mới!"
                        : outcome;
                }
            }

            RefreshStateBoundUi();
        }

        private static void TryEnterCafeMeetingSeatPose()
        {
            NetworkPlayerController player = NetworkPlayerController.LocalInstance;
            if (player == null)
            {
                return;
            }

            Vector3 seatPos;
            Vector3 clientPos;

            GameObject cafeObj = GameObject.Find("ClientMeetingCafe");
            if (cafeObj != null)
            {
                Transform chairW = cafeObj.transform.Find("ClientChair_W");
                Transform clientNpc = cafeObj.transform.Find("Client_NPC");
                Transform tableTop = cafeObj.transform.Find("MeetingTableTop");

                if (chairW != null && clientNpc != null)
                {
                    seatPos = new Vector3(chairW.position.x, chairW.position.y + 0.04f, chairW.position.z);
                    clientPos = clientNpc.position + Vector3.up * 1.26f;
                    player.EnterCafeMeetingSeat(seatPos, clientPos);
                    return;
                }

                if (tableTop != null)
                {
                    seatPos = tableTop.position - cafeObj.transform.right * 1.0f;
                    seatPos.y = cafeObj.transform.position.y + 0.04f;
                    clientPos = tableTop.position + cafeObj.transform.right * 1.1f + Vector3.up * 0.52f;
                    player.EnterCafeMeetingSeat(seatPos, clientPos);
                    return;
                }
            }

            InteractableStation cafeStation = InteractableStation.FindByType(StationType.ClientMeetingCafe);
            if (cafeStation != null)
            {
                Vector3 stPos = cafeStation.InteractionPosition;
                seatPos = stPos + new Vector3(1.2f, 0.04f, 5.2f);
                clientPos = stPos + new Vector3(1.2f, 1.28f, 7.5f);
            }
            else
            {
                seatPos = player.transform.position;
                clientPos = player.transform.position + player.transform.forward * 2.2f + Vector3.up * 1.24f;
            }

            player.EnterCafeMeetingSeat(seatPos, clientPos);
        }

        public void CloseClientMeetingModal()
        {
            bool wasOpen = _meetingModalOpen;
            _meetingModalOpen = false;
            _activeMeetingLead = null;
            _meetingTurns = null;
            _meetingAwaitingAdvance = false;

            if (_meetingBackdrop != null)
            {
                _meetingBackdrop.SetActive(false);
            }

            if (wasOpen)
            {
                NetworkPlayerController.LocalInstance?.ExitCafeMeetingSeat();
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

        private static string FormatCompactVnd(long amountVnd)
        {
            long abs = Math.Abs(amountVnd);
            string sign = amountVnd < 0 ? "-" : string.Empty;
            if (abs >= 1_000_000_000L)
            {
                return sign + (abs / 1_000_000_000.0).ToString("0.#", CultureInfo.InvariantCulture) + "B đ";
            }

            if (abs >= 1_000_000L)
            {
                string fmt = abs >= 10_000_000L ? "0.#" : "0.0";
                return sign + (abs / 1_000_000.0).ToString(fmt, CultureInfo.InvariantCulture) + "M đ";
            }

            if (abs >= 1_000L)
            {
                return sign + (abs / 1_000L).ToString(CultureInfo.InvariantCulture) + "k đ";
            }

            return sign + abs.ToString(CultureInfo.InvariantCulture) + " đ";
        }

        private static string FormatCompactStreetName(string rawZoneName)
        {
            if (string.IsNullOrWhiteSpace(rawZoneName))
            {
                return "Tây Hà Nội";
            }

            string s = rawZoneName.Trim();
            int parenIdx = s.IndexOf('(');
            if (parenIdx > 2)
            {
                s = s.Substring(0, parenIdx).Trim();
            }

            int dashIdx = s.IndexOf('–');
            if (dashIdx > 2)
            {
                s = s.Substring(0, dashIdx).Trim();
            }

            if (s.StartsWith("Đường ", StringComparison.OrdinalIgnoreCase))
            {
                s = s.Substring("Đường ".Length).Trim();
            }
            else if (s.StartsWith("Nút giao ", StringComparison.OrdinalIgnoreCase))
            {
                s = s.Substring("Nút giao ".Length).Trim();
            }

            return s.Length > 22 ? s.Substring(0, 22).Trim() : s;
        }

        private static string FormatCompactArrow(string rawCompass)
        {
            if (string.IsNullOrWhiteSpace(rawCompass))
            {
                return string.Empty;
            }

            if (rawCompass.IndexOf("[^]", StringComparison.Ordinal) >= 0) return "[^]";
            if (rawCompass.IndexOf("[>]", StringComparison.Ordinal) >= 0) return "[>]";
            if (rawCompass.IndexOf("[<]", StringComparison.Ordinal) >= 0) return "[<]";
            if (rawCompass.IndexOf("[v]", StringComparison.Ordinal) >= 0 || rawCompass.StartsWith("QUAY", StringComparison.Ordinal)) return "[v]";
            if (rawCompass.StartsWith("TẠI ĐÂY", StringComparison.Ordinal)) return "[✓]";
            return string.Empty;
        }

        private static string CondenseObjectiveText(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return "Làm việc & sinh hoạt";
            }

            string s = raw.Trim();
            // Trim trailing parenthetical or dash explanations
            int cut = s.IndexOf('(');
            if (cut > 8) s = s.Substring(0, cut).Trim();
            cut = s.IndexOf('—');
            if (cut > 8) s = s.Substring(0, cut).Trim();
            cut = s.IndexOf('•');
            if (cut > 8) s = s.Substring(0, cut).Trim();

            string[] words = s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length <= 7)
            {
                return s;
            }

            return string.Join(" ", words, 0, 7);
        }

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

        private static Sprite CreateHelmetVisorBrowSprite(int width, int height, out Texture2D tex)
        {
            tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp
            };

            for (int y = 0; y < height; y++)
            {
                // y = height - 1 is top edge of screen; distFromTop goes 0 (top) -> 1 (bottom of 36px strip)
                float distFromTop = 1f - (y / (float)(height - 1));
                for (int x = 0; x < width; x++)
                {
                    float nx = (x / (float)(width - 1)) * 2f - 1f; // -1 left .. +1 right
                    // Gently arched brow curve: slim ~20px at center, curving to ~34px near upper corners
                    float browDepth = 0.56f + 0.38f * (nx * nx);

                    Color pixel = new Color(0.03f, 0.04f, 0.07f, 0f);
                    if (distFromTop <= browDepth)
                    {
                        float t = distFromTop / Mathf.Max(0.01f, browDepth);
                        float browAlpha = (1f - Mathf.SmoothStep(0.16f, 1.0f, t)) * 0.60f;
                        pixel = new Color(0.03f, 0.04f, 0.07f, browAlpha);
                    }

                    // Whisper-thin visor lower-edge specular glint right along the brow arch
                    float rimDist = Mathf.Abs(distFromTop - browDepth);
                    if (rimDist < 0.07f)
                    {
                        float glint = (1f - rimDist / 0.07f) * 0.085f;
                        float outA = Mathf.Clamp01(pixel.a + glint);
                        if (outA > 0.0001f)
                        {
                            float w = glint / outA;
                            pixel = new Color(
                                Mathf.Lerp(pixel.r, 0.78f, w),
                                Mathf.Lerp(pixel.g, 0.90f, w),
                                Mathf.Lerp(pixel.b, 0.98f, w),
                                outA);
                        }
                    }

                    tex.SetPixel(x, y, pixel);
                }
            }

            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
