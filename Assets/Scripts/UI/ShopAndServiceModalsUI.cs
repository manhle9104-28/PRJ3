using System;
using PRJ3.Mobile;
using PRJ3.Networking;
using PRJ3.Player;
using PRJ3.Scooter;
using PRJ3.Simulator;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace PRJ3.UI
{
    /// <summary>
    /// Unified modal manager (sortingOrder 32, SafeAreaFitter wrapped) owning 5 distinct modals:
    /// 1. Cảnh mở đầu (Opening Title Screen over live West Hanoi skyline, with Start Day 1 + Co-op Online drawer)
    /// 2. Cây xăng Lê Quang Đạo (Scooter Refuel: 30,000đ +50% / Fill Tank up to 65,000đ)
    /// 3. Cửa hàng Tạp hóa 789 (4 Vietnamese convenience items)
    /// 4. Quán Phở Bò 789 (45,000đ Phở Bò Tái Chín -> closes modal &amp; triggers 1st-person Eat Pho animation)
    /// 5. Đối thoại CSGT (Wrong-way traffic stop with 50% quick-rule negotiation / full fine / argue choices)
    /// </summary>
    public class ShopAndServiceModalsUI : MonoBehaviour
    {
        public static ShopAndServiceModalsUI Instance { get; private set; }

        public bool IsOpeningScreenOpen => _openingModalOpen;
        public bool IsGasStationModalOpen => _gasModalOpen;
        public bool IsConvenienceStoreModalOpen => _shopModalOpen;
        public bool IsPhoShopModalOpen => _phoModalOpen;
        public bool IsPoliceModalOpen => _policeModalOpen;
        public long CurrentPoliceModalBaseFineVnd => _policeBaseFineVnd;
        public string CurrentPoliceModalReason => _policeViolationReason;
        public bool IsBlockingModalOpen =>
            _openingModalOpen ||
            _gasModalOpen ||
            _shopModalOpen ||
            _phoModalOpen ||
            _policeModalOpen;

        // Visual palette
        private static readonly Color OpeningScrimColor = new Color(0.03f, 0.04f, 0.07f, 0.50f);
        private static readonly Color ServiceScrimColor = new Color(0.02f, 0.03f, 0.07f, 0.72f);
        private static readonly Color CardDarkBg = new Color(0.07f, 0.09f, 0.14f, 0.96f);
        private static readonly Color OpeningCardBg = new Color(0.07f, 0.08f, 0.12f, 0.91f);
        private static readonly Color InnerCardBg = new Color(0.11f, 0.14f, 0.21f, 0.96f);
        private static readonly Color GoldAccent = new Color(0.96f, 0.74f, 0.22f, 1f);
        private static readonly Color CyanAccent = new Color(0.18f, 0.64f, 0.90f, 1f);
        private static readonly Color PetrolOrange = new Color(0.92f, 0.48f, 0.12f, 1f);
        private static readonly Color PhoRedHeader = new Color(0.66f, 0.14f, 0.14f, 0.98f);
        private static readonly Color PoliceRed = new Color(0.86f, 0.18f, 0.20f, 1f);
        private static readonly Color PoliceBlue = new Color(0.12f, 0.42f, 0.88f, 1f);
        private static readonly Color SuccessGreen = new Color(0.16f, 0.68f, 0.42f, 1f);
        private static readonly Color WarningAmber = new Color(0.90f, 0.56f, 0.14f, 1f);
        private static readonly Color DangerRed = new Color(0.82f, 0.24f, 0.24f, 1f);
        private static readonly Color NeutralBtn = new Color(0.20f, 0.25f, 0.34f, 0.96f);
        private static readonly Color TextPrimary = new Color(0.96f, 0.97f, 1f, 1f);
        private static readonly Color TextMuted = new Color(0.74f, 0.80f, 0.88f, 1f);
        private static readonly Color DarkInk = new Color(0.08f, 0.08f, 0.10f, 1f);

        private bool _built;
        private Font _font;
        private Sprite _roundedSprite;
        private Texture2D _roundedTexture;

        // Subscriptions
        private GoldmoonGameState _subscribedState;
        private HanoiPoliceController _subscribedPolice;
        private CoopSessionManager _subscribedCoop;

        // 1. Opening Title Screen (SỐNG CHO ĐỜI TA — 3 Role Cards)
        private GameObject _openingRoot;
        private CanvasGroup _openingCanvasGroup;
        private bool _openingModalOpen;
        private bool _openingFadingOut;
        private bool _openingCoopExpanded;
        private Text _openingNoticeText;
        private float _openingNoticeHideAt;
        private GameObject _openingCoopDrawer;
        private Text _openingCoopStatusText;
        private InputField _openingJoinCodeInput;
        private Button _openingHostOnlineBtn;
        private Button _openingJoinCodeBtn;
        private Button _openingLocalHostBtn;
        private Button _openingLeaveBtn;

        // 2. Gas Station Modal
        private GameObject _gasRoot;
        private bool _gasModalOpen;
        private Text _gasCashText;
        private Text _gasFuelPercentText;
        private RectTransform _gasFuelFillRect;
        private Image _gasFuelFillImg;
        private Button _gasHalfBtn;
        private Button _gasFullBtn;
        private Text _gasFullBtnLabel;
        private Text _gasFeedbackText;

        // 3. Convenience Store 789 Modal
        private GameObject _shopRoot;
        private bool _shopModalOpen;
        private Text _shopCashText;
        private Text _shopStatsText;
        private Text _shopFeedbackText;

        // 4. Pho Bo 789 Modal
        private GameObject _phoRoot;
        private bool _phoModalOpen;
        private Text _phoCashText;
        private Text _phoFeedbackText;

        // 5. Police CSGT Modal
        private GameObject _policeRoot;
        private bool _policeModalOpen;
        private bool _policeResolved;
        private long _policeBaseFineVnd = 500_000L;
        private string _policeViolationReason = "Đi ngược chiều trên tuyến đường tới Hoàng Quốc Việt";
        private Image _policeHeaderLeftLamp;
        private Image _policeHeaderRightLamp;
        private Text _policeHeaderTitleText;
        private Text _policeWalletText;
        private Text _policeOfficerQuoteText;
        private GameObject _policeChoicesGroup;
        private GameObject _policeResultGroup;
        private Text _policeChoiceALabel;
        private Text _policeChoiceBLabel;
        private Text _policeChoiceCQuoteLabel;
        private Text _policeChoiceCLabel;
        private Text _policeResultTitle;
        private Text _policeResultBody;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
        }

        public static ShopAndServiceModalsUI EnsureInstance()
        {
            if (Instance != null)
            {
                return Instance;
            }

            Instance = FindFirstObjectByType<ShopAndServiceModalsUI>();
            if (Instance == null && Application.isPlaying)
            {
                GameObject go = new GameObject("ShopAndServiceModalsUI");
                Instance = go.AddComponent<ShopAndServiceModalsUI>();
            }

            return Instance;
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
            _roundedSprite = CreateRoundedRectSprite(64, 14, out _roundedTexture);

            BuildCanvasHierarchy();
            TrySubscribeSingletons();
        }

        private void Start()
        {
            TrySubscribeSingletons();

            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (state != null && !state.HasCompletedOpening && !state.IsMonthEnded)
            {
                OpenOpeningScreen();
            }
        }

        private void OnEnable()
        {
            InteractableStation.GasStationOpenRequested += OpenGasStationModal;
            InteractableStation.ConvenienceStoreOpenRequested += OpenConvenienceStoreModal;
            InteractableStation.PhoShopOpenRequested += OpenPhoShopModal;
            TrySubscribeSingletons();
        }

        private void OnDisable()
        {
            InteractableStation.GasStationOpenRequested -= OpenGasStationModal;
            InteractableStation.ConvenienceStoreOpenRequested -= OpenConvenienceStoreModal;
            InteractableStation.PhoShopOpenRequested -= OpenPhoShopModal;
            UnsubscribeSingletons();
        }

        private void OnDestroy()
        {
            InteractableStation.GasStationOpenRequested -= OpenGasStationModal;
            InteractableStation.ConvenienceStoreOpenRequested -= OpenConvenienceStoreModal;
            InteractableStation.PhoShopOpenRequested -= OpenPhoShopModal;
            UnsubscribeSingletons();

            if (IsBlockingModalOpen)
            {
                _openingModalOpen = false;
                _gasModalOpen = false;
                _shopModalOpen = false;
                _phoModalOpen = false;
                _policeModalOpen = false;
                SimulatorHudOverlay.SyncInputAndPauseState();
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
        }

        private void Update()
        {
            if (_subscribedState == null || _subscribedPolice == null || _subscribedCoop == null)
            {
                TrySubscribeSingletons();
            }

            GoldmoonGameState state = GoldmoonGameState.Instance;

            // Respect external programmatic completion of the opening screen (e.g. automated tests)
            if (_openingModalOpen && state != null && state.HasCompletedOpening)
            {
                DismissOpeningScreen(smoothFade: false);
            }

            // Auto-hide locked role notice after a few seconds
            if (_openingNoticeText != null && _openingNoticeText.gameObject.activeSelf && Time.unscaledTime >= _openingNoticeHideAt)
            {
                _openingNoticeText.gameObject.SetActive(false);
            }

            // Smooth fade-out animation for Opening Screen after clicking Start
            if (_openingFadingOut && _openingRoot != null && _openingCanvasGroup != null)
            {
                _openingCanvasGroup.alpha = Mathf.MoveTowards(_openingCanvasGroup.alpha, 0f, Time.unscaledDeltaTime * 3.2f);
                if (_openingCanvasGroup.alpha <= 0.01f)
                {
                    _openingFadingOut = false;
                    _openingRoot.SetActive(false);
                    _openingCanvasGroup.alpha = 1f;
                    _openingCanvasGroup.blocksRaycasts = true;
                }
            }

            // Flashing red/blue siren accents on Police modal header
            if (_policeModalOpen && _policeHeaderLeftLamp != null && _policeHeaderRightLamp != null)
            {
                bool phase = Mathf.FloorToInt(Time.unscaledTime * 6f) % 2 == 0;
                _policeHeaderLeftLamp.color = phase ? PoliceRed : PoliceBlue;
                _policeHeaderRightLamp.color = phase ? PoliceBlue : PoliceRed;
            }

            HandleEscapeKey();
        }

        // ------------------------------------------------------------------
        // Public Open / Close API
        // ------------------------------------------------------------------

        public void OpenOpeningScreen()
        {
            _openingFadingOut = false;
            _openingModalOpen = true;
            if (_openingRoot != null)
            {
                _openingRoot.SetActive(true);
            }

            if (_openingCanvasGroup != null)
            {
                _openingCanvasGroup.alpha = 1f;
                _openingCanvasGroup.blocksRaycasts = true;
            }

            RefreshOpeningCoopUi();
            SimulatorHudOverlay.SyncInputAndPauseState();
        }

        public void StartDay1FromOpening()
        {
            CoopSessionManager coop = CoopSessionManager.Instance;
            if (coop != null && !coop.IsSessionActive && !coop.IsBusy)
            {
                coop.StartLocalHost();
            }

            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (state != null)
            {
                state.HasCompletedOpening = true;
            }

            DismissOpeningScreen(smoothFade: true);
            SimulatorHudOverlay.Instance?.ShowToast("Ngày 1 • Cuộc đời của Mạnh (Phòng trọ T4 Phú Đô)");
        }

        public void OpenGasStationModal()
        {
            if (IsMonthEndedOrPoliceBlocking()) return;
            CloseOtherNonPoliceModals();

            _gasModalOpen = true;
            if (_gasRoot != null) _gasRoot.SetActive(true);
            if (_gasFeedbackText != null) _gasFeedbackText.text = string.Empty;

            RefreshGasStationUi();
            SimulatorHudOverlay.SyncInputAndPauseState();
        }

        public void OpenConvenienceStoreModal()
        {
            if (IsMonthEndedOrPoliceBlocking()) return;
            CloseOtherNonPoliceModals();

            _shopModalOpen = true;
            if (_shopRoot != null) _shopRoot.SetActive(true);
            if (_shopFeedbackText != null) _shopFeedbackText.text = string.Empty;

            RefreshConvenienceStoreUi();
            SimulatorHudOverlay.SyncInputAndPauseState();
        }

        public void OpenPhoShopModal()
        {
            if (IsMonthEndedOrPoliceBlocking()) return;
            CloseOtherNonPoliceModals();

            _phoModalOpen = true;
            if (_phoRoot != null) _phoRoot.SetActive(true);
            if (_phoFeedbackText != null) _phoFeedbackText.text = string.Empty;

            RefreshPhoShopUi();
            SimulatorHudOverlay.SyncInputAndPauseState();
        }

        public void OpenPoliceModal(long baseFineVnd, string violationReason)
        {
            CloseOtherNonPoliceModals();
            PhoneOverlayUI.Instance?.Close();
            GoldmoonLaptopUI.Instance?.Close();

            HanoiPoliceController police = HanoiPoliceController.Instance;
            long fallbackFine = police != null && police.CurrentBaseFineVnd > 0L
                ? police.CurrentBaseFineVnd
                : HanoiPoliceController.BaseWrongWayFineVnd;
            string fallbackReason = police != null && !string.IsNullOrWhiteSpace(police.ViolationReason)
                ? police.ViolationReason
                : "Đi ngược chiều trên tuyến đường tới Hoàng Quốc Việt";

            _policeBaseFineVnd = baseFineVnd > 0L ? baseFineVnd : fallbackFine;
            _policeViolationReason = string.IsNullOrWhiteSpace(violationReason)
                ? fallbackReason
                : violationReason.Trim();
            _policeResolved = false;
            _policeModalOpen = true;

            if (_policeRoot != null) _policeRoot.SetActive(true);
            if (_policeChoicesGroup != null) _policeChoicesGroup.SetActive(true);
            if (_policeResultGroup != null) _policeResultGroup.SetActive(false);

            RefreshPoliceUi();
            SimulatorHudOverlay.SyncInputAndPauseState();
        }

        public void CloseActiveServiceModal()
        {
            bool changed = false;
            if (_gasModalOpen)
            {
                _gasModalOpen = false;
                if (_gasRoot != null) _gasRoot.SetActive(false);
                changed = true;
            }

            if (_shopModalOpen)
            {
                _shopModalOpen = false;
                if (_shopRoot != null) _shopRoot.SetActive(false);
                changed = true;
            }

            if (_phoModalOpen)
            {
                _phoModalOpen = false;
                if (_phoRoot != null) _phoRoot.SetActive(false);
                changed = true;
            }

            if (changed)
            {
                SimulatorHudOverlay.SyncInputAndPauseState();
            }
        }

        // ------------------------------------------------------------------
        // Subscriptions & Input
        // ------------------------------------------------------------------

        private void TrySubscribeSingletons()
        {
            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (state != null && state != _subscribedState)
            {
                if (_subscribedState != null)
                {
                    _subscribedState.StateChanged -= RefreshActiveModalValues;
                }

                _subscribedState = state;
                _subscribedState.StateChanged += RefreshActiveModalValues;
            }

            HanoiPoliceController police = HanoiPoliceController.Instance;
            if (police != null && police != _subscribedPolice)
            {
                if (_subscribedPolice != null)
                {
                    _subscribedPolice.CaughtByPoliceRequested -= OpenPoliceModal;
                }

                _subscribedPolice = police;
                _subscribedPolice.CaughtByPoliceRequested += OpenPoliceModal;
            }

            CoopSessionManager coop = CoopSessionManager.Instance;
            if (coop != null && coop != _subscribedCoop)
            {
                if (_subscribedCoop != null)
                {
                    _subscribedCoop.StateChanged -= RefreshOpeningCoopUi;
                }

                _subscribedCoop = coop;
                _subscribedCoop.StateChanged += RefreshOpeningCoopUi;
            }
        }

        private void UnsubscribeSingletons()
        {
            if (_subscribedState != null)
            {
                _subscribedState.StateChanged -= RefreshActiveModalValues;
                _subscribedState = null;
            }

            if (_subscribedPolice != null)
            {
                _subscribedPolice.CaughtByPoliceRequested -= OpenPoliceModal;
                _subscribedPolice = null;
            }

            if (_subscribedCoop != null)
            {
                _subscribedCoop.StateChanged -= RefreshOpeningCoopUi;
                _subscribedCoop = null;
            }
        }

        private void HandleEscapeKey()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null || !kb.escapeKey.wasPressedThisFrame)
            {
                return;
            }

            if (_policeModalOpen)
            {
                if (_policeResolved)
                {
                    OnPoliceContinueClicked();
                }
                return;
            }

            if (_gasModalOpen || _shopModalOpen || _phoModalOpen)
            {
                CloseActiveServiceModal();
            }
        }

        private bool IsMonthEndedOrPoliceBlocking()
        {
            GoldmoonGameState state = GoldmoonGameState.Instance;
            return _policeModalOpen || (state != null && state.IsMonthEnded);
        }

        private void CloseOtherNonPoliceModals()
        {
            PhoneOverlayUI.Instance?.Close();
            _gasModalOpen = false;
            _shopModalOpen = false;
            _phoModalOpen = false;
            if (_gasRoot != null) _gasRoot.SetActive(false);
            if (_shopRoot != null) _shopRoot.SetActive(false);
            if (_phoRoot != null) _phoRoot.SetActive(false);
        }

        private void DismissOpeningScreen(bool smoothFade)
        {
            _openingModalOpen = false;
            if (_openingCanvasGroup != null)
            {
                _openingCanvasGroup.blocksRaycasts = false;
            }

            if (smoothFade && _openingRoot != null && _openingRoot.activeSelf)
            {
                _openingFadingOut = true;
            }
            else if (_openingRoot != null)
            {
                _openingFadingOut = false;
                _openingRoot.SetActive(false);
            }

            SimulatorHudOverlay.SyncInputAndPauseState();
        }

        private void RefreshActiveModalValues()
        {
            if (_gasModalOpen) RefreshGasStationUi();
            if (_shopModalOpen) RefreshConvenienceStoreUi();
            if (_phoModalOpen) RefreshPhoShopUi();
            if (_policeModalOpen) RefreshPoliceUi();
        }

        // ------------------------------------------------------------------
        // Canvas Construction
        // ------------------------------------------------------------------

        private void BuildCanvasHierarchy()
        {
            GameObject canvasObj = new GameObject("ShopAndServiceModalsCanvas");
            canvasObj.transform.SetParent(transform, false);

            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasObj.AddComponent<GraphicRaycaster>();

            GameObject safeRoot = CreateUiObject("SafeAreaRoot", canvasObj.transform);
            StretchFull(safeRoot.GetComponent<RectTransform>());
            safeRoot.AddComponent<SafeAreaFitter>();

            BuildOpeningTitleModal(safeRoot.transform);
            BuildGasStationModal(safeRoot.transform);
            BuildConvenienceStoreModal(safeRoot.transform);
            BuildPhoShopModal(safeRoot.transform);
            BuildPoliceModal(safeRoot.transform);
        }

        // ------------------------------------------------------------------
        // Modal 1: Main Menu Screen — SỐNG CHO ĐỜI TA (3 Role Cards)
        // ------------------------------------------------------------------

        private void BuildOpeningTitleModal(Transform safeParent)
        {
            _openingRoot = CreateUiObject("OpeningTitleModal", safeParent);
            StretchFull(_openingRoot.GetComponent<RectTransform>());
            _openingCanvasGroup = _openingRoot.AddComponent<CanvasGroup>();

            Image scrim = _openingRoot.AddComponent<Image>();
            scrim.color = OpeningScrimColor;
            scrim.raycastTarget = true;

            // Sleek centered Main Menu container over the live sunlit West Hanoi skyline
            GameObject card = CreateRoundedPanel("OpeningCard", _openingRoot.transform, OpeningCardBg);
            RectTransform cardRt = card.GetComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = new Vector2(1080f, 590f);

            Outline goldBorder = card.AddComponent<Outline>();
            goldBorder.effectColor = new Color(0.96f, 0.74f, 0.22f, 0.72f);
            goldBorder.effectDistance = new Vector2(2f, -2f);

            // Top gold accent trim
            GameObject topTrim = CreateRoundedPanel("GoldTopBar", card.transform, GoldAccent);
            SetTopStretch(topTrim.GetComponent<RectTransform>(), 0f, 0f, 6f);
            topTrim.GetComponent<Image>().raycastTarget = false;

            // Official Game Title: SỐNG CHO ĐỜI TA
            Text title = CreateLabel(
                "OpeningTitle",
                card.transform,
                "SỐNG CHO ĐỜI TA",
                46,
                TextAnchor.MiddleCenter,
                GoldAccent);
            title.fontStyle = FontStyle.Bold;
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 30;
            title.resizeTextMaxSize = 46;
            SetTopStretch(title.rectTransform, 28f, -24f, 62f);

            // Clean minimal subtitle
            Text subtitle = CreateLabel(
                "OpeningSubtitle",
                card.transform,
                "Hà Nội Life Simulator  •  Chọn vai của bạn",
                18,
                TextAnchor.MiddleCenter,
                TextMuted);
            SetTopStretch(subtitle.rectTransform, 32f, -88f, 28f);

            // 3 Role Cards side-by-side
            GameObject rolesRow = CreateUiObject("RoleCardsRow", card.transform);
            RectTransform rowRt = rolesRow.GetComponent<RectTransform>();
            rowRt.anchorMin = new Vector2(0f, 0f);
            rowRt.anchorMax = new Vector2(1f, 1f);
            rowRt.offsetMin = new Vector2(30f, 96f);
            rowRt.offsetMax = new Vector2(-30f, -130f);

            HorizontalLayoutGroup rowHlg = rolesRow.AddComponent<HorizontalLayoutGroup>();
            rowHlg.spacing = 20f;
            rowHlg.childControlWidth = true;
            rowHlg.childControlHeight = true;
            rowHlg.childForceExpandWidth = true;
            rowHlg.childForceExpandHeight = true;

            // Card 1: UNLOCKED — Cuộc đời của Mạnh (Sales)
            BuildUnlockedRoleCard(
                rolesRow.transform,
                "RoleCard_Manh",
                "Cuộc đời của Mạnh",
                "Sales",
                "• Sale LED Goldmoon • Tầng 18 789\n• Phòng trọ T4 Phú Đô • 1,000,000 đ",
                StartDay1FromOpening);

            // Card 2: LOCKED — Cuộc đời của Huy (Coder)
            BuildLockedRoleCard(
                rolesRow.transform,
                "RoleCard_Huy",
                "Cuộc đời của Huy",
                "Coder",
                () => OnLockedRoleClicked("Cuộc đời của Huy (Coder) đang khóa — sẽ mở sau!"));

            // Card 3: LOCKED — Cuộc đời của Long (Kế toán)
            BuildLockedRoleCard(
                rolesRow.transform,
                "RoleCard_Long",
                "Cuộc đời của Long",
                "Kế toán",
                () => OnLockedRoleClicked("Cuộc đời của Long (Kế toán) đang khóa — sẽ mở sau!"));

            // Locked-role feedback notice (appears cleanly above footer button when tapping Huy/Long)
            _openingNoticeText = CreateLabel("LockedRoleNotice", card.transform, string.Empty, 15, TextAnchor.MiddleCenter, WarningAmber);
            _openingNoticeText.fontStyle = FontStyle.Bold;
            RectTransform ntRt = _openingNoticeText.rectTransform;
            ntRt.anchorMin = new Vector2(0f, 0f);
            ntRt.anchorMax = new Vector2(1f, 0f);
            ntRt.pivot = new Vector2(0.5f, 0f);
            ntRt.anchoredPosition = new Vector2(0f, 66f);
            ntRt.sizeDelta = new Vector2(-60f, 24f);
            _openingNoticeText.gameObject.SetActive(false);

            // Compact bottom Co-op Online (3 người) button
            Button coopBtn = CreateButton("OpenCoopBtn", card.transform, "Co-op Online (3 người)", 17, CyanAccent, out _);
            RectTransform coopRt = coopBtn.GetComponent<RectTransform>();
            coopRt.anchorMin = new Vector2(0.5f, 0f);
            coopRt.anchorMax = new Vector2(0.5f, 0f);
            coopRt.pivot = new Vector2(0.5f, 0f);
            coopRt.anchoredPosition = new Vector2(0f, 18f);
            coopRt.sizeDelta = new Vector2(280f, 44f);
            coopBtn.onClick.AddListener(ToggleOpeningCoopDrawer);

            // Inline Co-op Online Drawer (opens centered above cards when toggled)
            BuildOpeningCoopDrawer(_openingRoot.transform);

            _openingRoot.SetActive(false);
        }

        private void BuildUnlockedRoleCard(
            Transform parent,
            string objName,
            string titleText,
            string roleTag,
            string bulletsText,
            UnityEngine.Events.UnityAction onPlay)
        {
            GameObject card = CreateRoundedPanel(objName, parent, new Color(0.09f, 0.14f, 0.18f, 0.98f));

            Outline glowBorder = card.AddComponent<Outline>();
            glowBorder.effectColor = GoldAccent;
            glowBorder.effectDistance = new Vector2(2f, -2f);

            // Top emerald-gold bar
            GameObject topBar = CreateRoundedPanel("TopBar", card.transform, SuccessGreen);
            SetTopStretch(topBar.GetComponent<RectTransform>(), 0f, 0f, 6f);
            topBar.GetComponent<Image>().raycastTarget = false;

            // Top row: Unlocked badge + Role tag
            GameObject badge = CreateRoundedPanel("StatusBadge", card.transform, SuccessGreen);
            RectTransform bRt = badge.GetComponent<RectTransform>();
            bRt.anchorMin = new Vector2(0f, 1f);
            bRt.anchorMax = new Vector2(0f, 1f);
            bRt.pivot = new Vector2(0f, 1f);
            bRt.anchoredPosition = new Vector2(18f, -22f);
            bRt.sizeDelta = new Vector2(102f, 28f);
            Text bTxt = CreateLabel("Txt", badge.transform, "ĐANG MỞ", 13, TextAnchor.MiddleCenter, TextPrimary);
            bTxt.fontStyle = FontStyle.Bold;
            StretchFull(bTxt.rectTransform, 4f, 2f);

            GameObject rolePill = CreateRoundedPanel("RoleTag", card.transform, GoldAccent);
            RectTransform rRt = rolePill.GetComponent<RectTransform>();
            rRt.anchorMin = new Vector2(1f, 1f);
            rRt.anchorMax = new Vector2(1f, 1f);
            rRt.pivot = new Vector2(1f, 1f);
            rRt.anchoredPosition = new Vector2(-18f, -22f);
            rRt.sizeDelta = new Vector2(96f, 28f);
            Text rTxt = CreateLabel("Txt", rolePill.transform, roleTag, 14, TextAnchor.MiddleCenter, DarkInk);
            rTxt.fontStyle = FontStyle.Bold;
            StretchFull(rTxt.rectTransform, 4f, 2f);

            // Role Name
            Text nameLbl = CreateLabel("Name", card.transform, titleText, 26, TextAnchor.MiddleLeft, GoldAccent);
            nameLbl.fontStyle = FontStyle.Bold;
            nameLbl.resizeTextForBestFit = true;
            nameLbl.resizeTextMinSize = 18;
            nameLbl.resizeTextMaxSize = 26;
            SetTopStretch(nameLbl.rectTransform, 18f, -68f, 44f);

            // Short crisp bullets
            GameObject bulletBox = CreateRoundedPanel("BulletBox", card.transform, InnerCardBg);
            SetTopStretch(bulletBox.GetComponent<RectTransform>(), 18f, -124f, 118f);

            Text bulletsLbl = CreateLabel("Bullets", bulletBox.transform, bulletsText, 16, TextAnchor.MiddleLeft, TextPrimary);
            bulletsLbl.lineSpacing = 1.35f;
            bulletsLbl.resizeTextForBestFit = true;
            bulletsLbl.resizeTextMinSize = 13;
            bulletsLbl.resizeTextMaxSize = 16;
            StretchFull(bulletsLbl.rectTransform, 14f, 10f);

            // Big primary button: CHƠI NGAY
            Button playBtn = CreateButton("PlayManhBtn", card.transform, "CHƠI NGAY", 22, GoldAccent, out Text playLbl);
            playLbl.color = DarkInk;
            RectTransform pRt = playBtn.GetComponent<RectTransform>();
            pRt.anchorMin = new Vector2(0f, 0f);
            pRt.anchorMax = new Vector2(1f, 0f);
            pRt.pivot = new Vector2(0.5f, 0f);
            pRt.anchoredPosition = new Vector2(0f, 18f);
            pRt.sizeDelta = new Vector2(-36f, 58f);
            playBtn.onClick.AddListener(onPlay);
        }

        private void BuildLockedRoleCard(
            Transform parent,
            string objName,
            string titleText,
            string roleTag,
            UnityEngine.Events.UnityAction onLockedClick)
        {
            GameObject card = CreateRoundedPanel(objName, parent, new Color(0.08f, 0.09f, 0.13f, 0.86f));

            Outline dimBorder = card.AddComponent<Outline>();
            dimBorder.effectColor = new Color(0.26f, 0.30f, 0.38f, 0.55f);
            dimBorder.effectDistance = new Vector2(1.5f, -1.5f);

            // Lock badge [KHÓA]
            GameObject lockPill = CreateRoundedPanel("LockBadge", card.transform, new Color(0.28f, 0.22f, 0.24f, 0.96f));
            RectTransform lRt = lockPill.GetComponent<RectTransform>();
            lRt.anchorMin = new Vector2(0f, 1f);
            lRt.anchorMax = new Vector2(0f, 1f);
            lRt.pivot = new Vector2(0f, 1f);
            lRt.anchoredPosition = new Vector2(18f, -22f);
            lRt.sizeDelta = new Vector2(92f, 28f);
            Text lTxt = CreateLabel("Txt", lockPill.transform, "[KHÓA]", 13, TextAnchor.MiddleCenter, new Color(0.90f, 0.54f, 0.54f, 1f));
            lTxt.fontStyle = FontStyle.Bold;
            StretchFull(lTxt.rectTransform, 4f, 2f);

            // Dimmed Role tag
            GameObject rolePill = CreateRoundedPanel("RoleTag", card.transform, new Color(0.18f, 0.22f, 0.29f, 0.92f));
            RectTransform rRt = rolePill.GetComponent<RectTransform>();
            rRt.anchorMin = new Vector2(1f, 1f);
            rRt.anchorMax = new Vector2(1f, 1f);
            rRt.pivot = new Vector2(1f, 1f);
            rRt.anchoredPosition = new Vector2(-18f, -22f);
            rRt.sizeDelta = new Vector2(96f, 28f);
            Text rTxt = CreateLabel("Txt", rolePill.transform, roleTag, 14, TextAnchor.MiddleCenter, TextMuted);
            rTxt.fontStyle = FontStyle.Bold;
            StretchFull(rTxt.rectTransform, 4f, 2f);

            // Dimmed Name
            Text nameLbl = CreateLabel("Name", card.transform, titleText, 25, TextAnchor.MiddleLeft, new Color(0.68f, 0.72f, 0.80f, 0.90f));
            nameLbl.fontStyle = FontStyle.Bold;
            nameLbl.resizeTextForBestFit = true;
            nameLbl.resizeTextMinSize = 18;
            nameLbl.resizeTextMaxSize = 25;
            SetTopStretch(nameLbl.rectTransform, 18f, -68f, 44f);

            // Coming soon badge box
            GameObject soonBox = CreateRoundedPanel("ComingSoonBox", card.transform, new Color(0.06f, 0.08f, 0.12f, 0.82f));
            SetTopStretch(soonBox.GetComponent<RectTransform>(), 18f, -124f, 118f);

            Text soonLbl = CreateLabel("SoonTxt", soonBox.transform, "Sắp ra mắt", 20, TextAnchor.MiddleCenter, new Color(0.56f, 0.62f, 0.72f, 0.92f));
            soonLbl.fontStyle = FontStyle.Bold;
            StretchFull(soonLbl.rectTransform, 12f, 8f);

            // Dimmed locked button (shows toast feedback when clicked)
            Button lockedBtn = CreateButton("LockedBtn", card.transform, "Sắp ra mắt", 18, new Color(0.16f, 0.19f, 0.25f, 0.88f), out Text lockedLbl);
            lockedLbl.color = new Color(0.56f, 0.62f, 0.70f, 0.92f);
            RectTransform bRt = lockedBtn.GetComponent<RectTransform>();
            bRt.anchorMin = new Vector2(0f, 0f);
            bRt.anchorMax = new Vector2(1f, 0f);
            bRt.pivot = new Vector2(0.5f, 0f);
            bRt.anchoredPosition = new Vector2(0f, 18f);
            bRt.sizeDelta = new Vector2(-36f, 54f);
            lockedBtn.onClick.AddListener(onLockedClick);
        }

        private void OnLockedRoleClicked(string message)
        {
            if (_openingNoticeText != null)
            {
                _openingNoticeText.text = message;
                _openingNoticeText.gameObject.SetActive(true);
                _openingNoticeHideAt = Time.unscaledTime + 3.2f;
            }

            SimulatorHudOverlay.Instance?.ShowToast(message);
        }

        private void BuildOpeningCoopDrawer(Transform parent)
        {
            _openingCoopDrawer = CreateRoundedPanel("OpeningCoopDrawer", parent, CardDarkBg);
            RectTransform rt = _openingCoopDrawer.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(640f, 330f);

            Outline border = _openingCoopDrawer.AddComponent<Outline>();
            border.effectColor = CyanAccent;
            border.effectDistance = new Vector2(2f, -2f);

            GameObject header = CreateRoundedPanel("Header", _openingCoopDrawer.transform, new Color(0.10f, 0.16f, 0.26f, 1f));
            SetTopStretch(header.GetComponent<RectTransform>(), 0f, 0f, 48f);

            Text title = CreateLabel("Title", header.transform, "PHÒNG CO-OP ONLINE (TỐI ĐA 3 NGƯỜI)", 18, TextAnchor.MiddleLeft, CyanAccent);
            title.fontStyle = FontStyle.Bold;
            StretchFull(title.rectTransform, 18f, 2f);

            Button closeBtn = CreateButton("CloseDrawerBtn", header.transform, "Đóng", 15, NeutralBtn, out _);
            RectTransform cRt = closeBtn.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(1f, 0.5f);
            cRt.anchorMax = new Vector2(1f, 0.5f);
            cRt.pivot = new Vector2(1f, 0.5f);
            cRt.anchoredPosition = new Vector2(-10f, 0f);
            cRt.sizeDelta = new Vector2(72f, 32f);
            closeBtn.onClick.AddListener(ToggleOpeningCoopDrawer);

            _openingCoopStatusText = CreateLabel("CoopStatus", _openingCoopDrawer.transform, "Chưa kết nối — Tạo phòng Online hoặc chọn Local Host", 16, TextAnchor.MiddleCenter, GoldAccent);
            _openingCoopStatusText.fontStyle = FontStyle.Bold;
            SetTopStretch(_openingCoopStatusText.rectTransform, 18f, -58f, 38f);

            // Row 1: Host Online | Leave
            GameObject r1 = CreateUiObject("Row1", _openingCoopDrawer.transform);
            SetTopStretch(r1.GetComponent<RectTransform>(), 24f, -104f, 46f);
            HorizontalLayoutGroup h1 = r1.AddComponent<HorizontalLayoutGroup>();
            h1.spacing = 12f;
            h1.childControlWidth = true;
            h1.childControlHeight = true;
            h1.childForceExpandWidth = true;
            h1.childForceExpandHeight = true;

            _openingHostOnlineBtn = CreateButton("HostOnline", r1.transform, "Tạo phòng Online (Relay)", 17, CyanAccent, out _);
            _openingHostOnlineBtn.onClick.AddListener(OnOpeningHostOnlineClicked);

            _openingLeaveBtn = CreateButton("LeaveRoom", r1.transform, "Rời phòng", 17, DangerRed, out _);
            _openingLeaveBtn.onClick.AddListener(OnOpeningLeaveClicked);

            // Row 2: Join code input + button
            GameObject r2 = CreateUiObject("Row2", _openingCoopDrawer.transform);
            SetTopStretch(r2.GetComponent<RectTransform>(), 24f, -162f, 46f);

            _openingJoinCodeInput = CreateInputField("JoinCodeInput", r2.transform, "Nhập mã phòng Co-op...");
            RectTransform inRt = _openingJoinCodeInput.GetComponent<RectTransform>();
            inRt.anchorMin = new Vector2(0f, 0f);
            inRt.anchorMax = new Vector2(0.62f, 1f);
            inRt.offsetMin = Vector2.zero;
            inRt.offsetMax = new Vector2(-8f, 0f);

            _openingJoinCodeBtn = CreateButton("JoinByCode", r2.transform, "Vào bằng mã", 17, SuccessGreen, out _);
            RectTransform jbRt = _openingJoinCodeBtn.GetComponent<RectTransform>();
            jbRt.anchorMin = new Vector2(0.62f, 0f);
            jbRt.anchorMax = new Vector2(1f, 1f);
            jbRt.offsetMin = new Vector2(8f, 0f);
            jbRt.offsetMax = Vector2.zero;
            _openingJoinCodeBtn.onClick.AddListener(OnOpeningJoinCodeClicked);

            // Row 3: Local Host | Enter Game Now
            GameObject r3 = CreateUiObject("Row3", _openingCoopDrawer.transform);
            SetTopStretch(r3.GetComponent<RectTransform>(), 24f, -222f, 48f);
            HorizontalLayoutGroup h3 = r3.AddComponent<HorizontalLayoutGroup>();
            h3.spacing = 12f;
            h3.childControlWidth = true;
            h3.childControlHeight = true;
            h3.childForceExpandWidth = true;
            h3.childForceExpandHeight = true;

            _openingLocalHostBtn = CreateButton("LocalHost", r3.transform, "Mở Local Host (LAN)", 17, NeutralBtn, out _);
            _openingLocalHostBtn.onClick.AddListener(OnOpeningLocalHostClicked);

            Button enterBtn = CreateButton("EnterDay1FromCoop", r3.transform, "Vào Ngày 1 ngay ▸", 18, GoldAccent, out Text enterLbl);
            enterLbl.color = DarkInk;
            enterBtn.onClick.AddListener(StartDay1FromOpening);

            _openingCoopDrawer.SetActive(false);
        }

        // ------------------------------------------------------------------
        // Modal 2: Cây xăng Lê Quang Đạo
        // ------------------------------------------------------------------

        private void BuildGasStationModal(Transform safeParent)
        {
            _gasRoot = CreateModalBackdrop("GasStationModal", safeParent, ServiceScrimColor, CloseActiveServiceModal);

            GameObject card = CreateRoundedPanel("GasCard", _gasRoot.transform, CardDarkBg);
            RectTransform rt = card.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(640f, 430f);

            GameObject header = CreateRoundedPanel("Header", card.transform, PetrolOrange);
            SetTopStretch(header.GetComponent<RectTransform>(), 0f, 0f, 54f);

            Text title = CreateLabel("Title", header.transform, "CÂY XĂNG LÊ QUANG ĐẠO", 20, TextAnchor.MiddleLeft, DarkInk);
            title.fontStyle = FontStyle.Bold;
            StretchFull(title.rectTransform, 20f, 4f);

            Button xBtn = CreateButton("CloseX", header.transform, "X", 17, DangerRed, out _);
            SetTopRightBox(xBtn.GetComponent<RectTransform>(), -12f, -10f, 42f, 38f);
            xBtn.onClick.AddListener(CloseActiveServiceModal);

            // Wallet & Fuel Panel
            GameObject statusBox = CreateRoundedPanel("FuelStatusBox", card.transform, InnerCardBg);
            SetTopStretch(statusBox.GetComponent<RectTransform>(), 24f, -74f, 126f);

            _gasCashText = CreateLabel("CashTxt", statusBox.transform, "Tiền mặt hiện có: 1,000,000 đ", 18, TextAnchor.MiddleLeft, GoldAccent);
            _gasCashText.fontStyle = FontStyle.Bold;
            SetTopStretch(_gasCashText.rectTransform, 18f, -12f, 28f);

            _gasFuelPercentText = CreateLabel("FuelTxt", statusBox.transform, "Mức xăng xe máy: 100%", 17, TextAnchor.MiddleLeft, TextPrimary);
            SetTopStretch(_gasFuelPercentText.rectTransform, 18f, -46f, 26f);

            GameObject fuelTrack = CreateRoundedPanel("FuelTrack", statusBox.transform, new Color(0.16f, 0.20f, 0.28f, 1f));
            SetTopStretch(fuelTrack.GetComponent<RectTransform>(), 18f, -82f, 26f);

            GameObject fuelFill = CreateRoundedPanel("FuelFill", fuelTrack.transform, SuccessGreen);
            _gasFuelFillRect = fuelFill.GetComponent<RectTransform>();
            _gasFuelFillRect.anchorMin = Vector2.zero;
            _gasFuelFillRect.anchorMax = Vector2.one;
            _gasFuelFillRect.offsetMin = Vector2.zero;
            _gasFuelFillRect.offsetMax = Vector2.zero;
            _gasFuelFillImg = fuelFill.GetComponent<Image>();

            // Refuel buttons
            _gasHalfBtn = CreateButton("Refuel30kBtn", card.transform, "Đổ 30,000 đ (+50% xăng)", 19, CyanAccent, out _);
            SetTopStretch(_gasHalfBtn.GetComponent<RectTransform>(), 24f, -218f, 54f);
            _gasHalfBtn.onClick.AddListener(OnRefuelHalfClicked);

            _gasFullBtn = CreateButton("RefuelFullBtn", card.transform, "Đổ đầy bình (tối đa 65,000 đ)", 19, PetrolOrange, out _gasFullBtnLabel);
            _gasFullBtnLabel.color = DarkInk;
            SetTopStretch(_gasFullBtn.GetComponent<RectTransform>(), 24f, -282f, 54f);
            _gasFullBtn.onClick.AddListener(OnRefuelFullClicked);

            _gasFeedbackText = CreateLabel("GasFeedback", card.transform, string.Empty, 15, TextAnchor.MiddleCenter, GoldAccent);
            SetTopStretch(_gasFeedbackText.rectTransform, 24f, -342f, 30f);

            Button closeBtn = CreateButton("CloseGasBtn", card.transform, "Đóng", 17, NeutralBtn, out _);
            RectTransform cbRt = closeBtn.GetComponent<RectTransform>();
            cbRt.anchorMin = new Vector2(0.5f, 0f);
            cbRt.anchorMax = new Vector2(0.5f, 0f);
            cbRt.pivot = new Vector2(0.5f, 0f);
            cbRt.anchoredPosition = new Vector2(0f, 18f);
            cbRt.sizeDelta = new Vector2(180f, 44f);
            closeBtn.onClick.AddListener(CloseActiveServiceModal);

            _gasRoot.SetActive(false);
        }

        // ------------------------------------------------------------------
        // Modal 3: Cửa hàng Tạp hóa 789
        // ------------------------------------------------------------------

        private void BuildConvenienceStoreModal(Transform safeParent)
        {
            _shopRoot = CreateModalBackdrop("ConvenienceStoreModal", safeParent, ServiceScrimColor, CloseActiveServiceModal);

            GameObject card = CreateRoundedPanel("ShopCard", _shopRoot.transform, CardDarkBg);
            RectTransform rt = card.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(820f, 540f);

            GameObject header = CreateRoundedPanel("Header", card.transform, new Color(0.10f, 0.48f, 0.62f, 0.98f));
            SetTopStretch(header.GetComponent<RectTransform>(), 0f, 0f, 58f);

            Text title = CreateLabel("Title", header.transform, "TẠP HÓA 789", 20, TextAnchor.MiddleLeft, TextPrimary);
            title.fontStyle = FontStyle.Bold;
            StretchFull(title.rectTransform, 20f, 4f);

            Button xBtn = CreateButton("CloseX", header.transform, "X", 17, DangerRed, out _);
            SetTopRightBox(xBtn.GetComponent<RectTransform>(), -12f, -10f, 42f, 38f);
            xBtn.onClick.AddListener(CloseActiveServiceModal);

            // Top wallet & survival bar
            GameObject infoStrip = CreateRoundedPanel("ShopInfoStrip", card.transform, InnerCardBg);
            SetTopStretch(infoStrip.GetComponent<RectTransform>(), 24f, -72f, 44f);

            _shopCashText = CreateLabel("CashTxt", infoStrip.transform, "1,000,000 đ", 17, TextAnchor.MiddleLeft, GoldAccent);
            _shopCashText.fontStyle = FontStyle.Bold;
            StretchFull(_shopCashText.rectTransform, 14f, 2f);

            _shopStatsText = CreateLabel("StatsTxt", infoStrip.transform, "Đói 72 • Khát 75 • Mệt 15", 15, TextAnchor.MiddleRight, TextMuted);
            StretchFull(_shopStatsText.rectTransform, 14f, 2f);

            // 2x2 Grid of 4 crisp item cards
            GameObject gridHost = CreateUiObject("ItemsGrid", card.transform);
            RectTransform gRt = gridHost.GetComponent<RectTransform>();
            gRt.anchorMin = new Vector2(0f, 0f);
            gRt.anchorMax = new Vector2(1f, 1f);
            gRt.offsetMin = new Vector2(24f, 114f);
            gRt.offsetMax = new Vector2(-24f, -130f);

            GridLayoutGroup grid = gridHost.AddComponent<GridLayoutGroup>();
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            grid.spacing = new Vector2(16f, 16f);
            grid.cellSize = new Vector2(378f, 138f);

            BuildShopItemCard(gridHost.transform, ShopItemId.WaterBottle, "Nước suối lạnh", "10,000 đ", "+50% Khát", CyanAccent);
            BuildShopItemCard(gridHost.transform, ShopItemId.IcedMilkCoffee, "Cà phê sữa đá", "25,000 đ", "+30% Khát • -25% Mệt", WarningAmber);
            BuildShopItemCard(gridHost.transform, ShopItemId.SnacksBanhMi, "Bánh mì & Bánh kẹo", "20,000 đ", "+35% Đói • -5% Mệt", GoldAccent);
            BuildShopItemCard(gridHost.transform, ShopItemId.EnergyDrink, "Nước tăng lực", "15,000 đ", "+35% Khát • -20% Mệt", SuccessGreen);

            _shopFeedbackText = CreateLabel("ShopFeedback", card.transform, string.Empty, 16, TextAnchor.MiddleCenter, GoldAccent);
            SetTopStretch(_shopFeedbackText.rectTransform, 24f, -434f, 34f);

            Button closeBtn = CreateButton("CloseShopBtn", card.transform, "Đóng", 17, NeutralBtn, out _);
            RectTransform cbRt = closeBtn.GetComponent<RectTransform>();
            cbRt.anchorMin = new Vector2(0.5f, 0f);
            cbRt.anchorMax = new Vector2(0.5f, 0f);
            cbRt.pivot = new Vector2(0.5f, 0f);
            cbRt.anchoredPosition = new Vector2(0f, 18f);
            cbRt.sizeDelta = new Vector2(180f, 44f);
            closeBtn.onClick.AddListener(CloseActiveServiceModal);

            _shopRoot.SetActive(false);
        }

        private void BuildShopItemCard(
            Transform parent,
            ShopItemId itemId,
            string itemName,
            string priceLabel,
            string effectDesc,
            Color accentColor)
        {
            GameObject card = CreateRoundedPanel($"ShopItem_{itemId}", parent, InnerCardBg);

            GameObject leftBar = CreateRoundedPanel("Accent", card.transform, accentColor);
            RectTransform lbRt = leftBar.GetComponent<RectTransform>();
            lbRt.anchorMin = new Vector2(0f, 0f);
            lbRt.anchorMax = new Vector2(0f, 1f);
            lbRt.pivot = new Vector2(0f, 0.5f);
            lbRt.anchoredPosition = Vector2.zero;
            lbRt.sizeDelta = new Vector2(8f, 0f);
            leftBar.GetComponent<Image>().raycastTarget = false;

            Text nameTxt = CreateLabel("ItemName", card.transform, itemName, 19, TextAnchor.MiddleLeft, TextPrimary);
            nameTxt.fontStyle = FontStyle.Bold;
            SetTopStretch(nameTxt.rectTransform, 18f, -10f, 28f);

            Text priceTxt = CreateLabel("ItemPrice", card.transform, priceLabel, 18, TextAnchor.MiddleRight, GoldAccent);
            priceTxt.fontStyle = FontStyle.Bold;
            SetTopStretch(priceTxt.rectTransform, 16f, -10f, 28f);

            Text descTxt = CreateLabel("ItemDesc", card.transform, effectDesc, 14, TextAnchor.UpperLeft, TextMuted);
            SetTopStretch(descTxt.rectTransform, 18f, -42f, 38f);

            Button buyBtn = CreateButton("BuyBtn", card.transform, $"Mua ngay ({priceLabel})", 15, accentColor, out Text buyLbl);
            if (accentColor == GoldAccent || accentColor == WarningAmber)
            {
                buyLbl.color = DarkInk;
            }
            RectTransform bRt = buyBtn.GetComponent<RectTransform>();
            bRt.anchorMin = new Vector2(0f, 0f);
            bRt.anchorMax = new Vector2(1f, 0f);
            bRt.pivot = new Vector2(0.5f, 0f);
            bRt.anchoredPosition = new Vector2(4f, 10f);
            bRt.sizeDelta = new Vector2(-32f, 38f);
            buyBtn.onClick.AddListener(() => OnBuyShopItemClicked(itemId));
        }

        // ------------------------------------------------------------------
        // Modal 4: Quán Phở Bò 789
        // ------------------------------------------------------------------

        private void BuildPhoShopModal(Transform safeParent)
        {
            _phoRoot = CreateModalBackdrop("PhoShopModal", safeParent, ServiceScrimColor, CloseActiveServiceModal);

            GameObject card = CreateRoundedPanel("PhoCard", _phoRoot.transform, new Color(0.12f, 0.07f, 0.07f, 0.97f));
            RectTransform rt = card.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(680f, 430f);

            Outline goldRim = card.AddComponent<Outline>();
            goldRim.effectColor = GoldAccent;
            goldRim.effectDistance = new Vector2(2f, -2f);

            GameObject header = CreateRoundedPanel("Header", card.transform, PhoRedHeader);
            SetTopStretch(header.GetComponent<RectTransform>(), 0f, 0f, 64f);

            Text title = CreateLabel("Title", header.transform, "PHỞ BÒ 789", 21, TextAnchor.MiddleLeft, GoldAccent);
            title.fontStyle = FontStyle.Bold;
            StretchFull(title.rectTransform, 20f, 4f);

            Button xBtn = CreateButton("CloseX", header.transform, "X", 17, NeutralBtn, out _);
            SetTopRightBox(xBtn.GetComponent<RectTransform>(), -12f, -12f, 42f, 38f);
            xBtn.onClick.AddListener(CloseActiveServiceModal);

            _phoCashText = CreateLabel("PhoCash", card.transform, "Ví: 1,000,000 đ", 17, TextAnchor.MiddleCenter, GoldAccent);
            _phoCashText.fontStyle = FontStyle.Bold;
            SetTopStretch(_phoCashText.rectTransform, 20f, -76f, 28f);

            // Featured menu card
            GameObject dishCard = CreateRoundedPanel("PhoDishCard", card.transform, new Color(0.18f, 0.10f, 0.09f, 0.98f));
            SetTopStretch(dishCard.GetComponent<RectTransform>(), 28f, -114f, 160f);

            Text dishTitle = CreateLabel("DishTitle", dishCard.transform, "Phở Bò Tái Chín — 45,000 đ", 24, TextAnchor.MiddleCenter, GoldAccent);
            dishTitle.fontStyle = FontStyle.Bold;
            SetTopStretch(dishTitle.rectTransform, 16f, -18f, 38f);

            Text dishDesc = CreateLabel(
                "DishDesc",
                dishCard.transform,
                "Nước dùng xương hầm nóng hổi, thịt bò tái chín mềm.",
                16,
                TextAnchor.MiddleCenter,
                TextPrimary);
            SetTopStretch(dishDesc.rectTransform, 22f, -64f, 36f);

            Text dishStats = CreateLabel(
                "DishStats",
                dishCard.transform,
                "+55 Đói  •  +20 Khát  •  -12 Mệt  •  +10 Máu",
                16,
                TextAnchor.MiddleCenter,
                SuccessGreen);
            dishStats.fontStyle = FontStyle.Bold;
            SetTopStretch(dishStats.rectTransform, 16f, -110f, 32f);

            _phoFeedbackText = CreateLabel("PhoFeedback", card.transform, string.Empty, 15, TextAnchor.MiddleCenter, WarningAmber);
            SetTopStretch(_phoFeedbackText.rectTransform, 24f, -284f, 30f);

            // Action row
            GameObject btnRow = CreateUiObject("PhoBtnRow", card.transform);
            SetTopStretch(btnRow.GetComponent<RectTransform>(), 38f, -328f, 58f);
            HorizontalLayoutGroup hlg = btnRow.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 16f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            Button eatBtn = CreateButton("OrderPhoBtn", btnRow.transform, "Ăn ngay • 45,000 đ", 19, GoldAccent, out Text eatLbl);
            eatLbl.color = DarkInk;
            eatBtn.onClick.AddListener(OnEatPhoClicked);

            Button closeBtn = CreateButton("LeavePhoBtn", btnRow.transform, "Đóng", 18, NeutralBtn, out _);
            closeBtn.onClick.AddListener(CloseActiveServiceModal);

            _phoRoot.SetActive(false);
        }

        // ------------------------------------------------------------------
        // Modal 5: Đối thoại CSGT — Bắt lỗi đi ngược chiều
        // ------------------------------------------------------------------

        private void BuildPoliceModal(Transform safeParent)
        {
            // Non-dismissible backdrop (must resolve traffic stop with CSGT!)
            _policeRoot = CreateUiObject("PoliceStopModal", safeParent);
            StretchFull(_policeRoot.GetComponent<RectTransform>());
            Image scrim = _policeRoot.AddComponent<Image>();
            scrim.color = ServiceScrimColor;
            scrim.raycastTarget = true;

            GameObject card = CreateRoundedPanel("PoliceCard", _policeRoot.transform, CardDarkBg);
            RectTransform rt = card.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(880f, 590f);

            // Red-Blue Police Header Bar
            GameObject header = CreateRoundedPanel("PoliceHeader", card.transform, new Color(0.08f, 0.14f, 0.28f, 1f));
            SetTopStretch(header.GetComponent<RectTransform>(), 0f, 0f, 66f);

            GameObject leftLamp = CreateRoundedPanel("LeftLamp", header.transform, PoliceRed);
            RectTransform llRt = leftLamp.GetComponent<RectTransform>();
            llRt.anchorMin = new Vector2(0f, 0f);
            llRt.anchorMax = new Vector2(0.12f, 1f);
            llRt.offsetMin = Vector2.zero;
            llRt.offsetMax = Vector2.zero;
            _policeHeaderLeftLamp = leftLamp.GetComponent<Image>();
            _policeHeaderLeftLamp.raycastTarget = false;

            GameObject rightLamp = CreateRoundedPanel("RightLamp", header.transform, PoliceBlue);
            RectTransform rlRt = rightLamp.GetComponent<RectTransform>();
            rlRt.anchorMin = new Vector2(0.88f, 0f);
            rlRt.anchorMax = new Vector2(1f, 1f);
            rlRt.offsetMin = Vector2.zero;
            rlRt.offsetMax = Vector2.zero;
            _policeHeaderRightLamp = rightLamp.GetComponent<Image>();
            _policeHeaderRightLamp.raycastTarget = false;

            _policeHeaderTitleText = CreateLabel("Title", header.transform, "CSGT TUÝT CÒI — LỖI ĐI NGƯỢC CHIỀU", 23, TextAnchor.MiddleCenter, TextPrimary);
            _policeHeaderTitleText.fontStyle = FontStyle.Bold;
            _policeHeaderTitleText.resizeTextForBestFit = true;
            _policeHeaderTitleText.resizeTextMinSize = 15;
            _policeHeaderTitleText.resizeTextMaxSize = 23;
            StretchFull(_policeHeaderTitleText.rectTransform, 110f, 4f);

            // Live Wallet / Debt info
            _policeWalletText = CreateLabel("PoliceWallet", card.transform, "Tiền mặt: 1,000,000 đ   |   Nợ hiện tại: 0 đ", 16, TextAnchor.MiddleCenter, GoldAccent);
            _policeWalletText.fontStyle = FontStyle.Bold;
            SetTopStretch(_policeWalletText.rectTransform, 24f, -78f, 28f);

            // Officer Quote Box
            GameObject quoteBox = CreateRoundedPanel("OfficerQuoteBox", card.transform, InnerCardBg);
            SetTopStretch(quoteBox.GetComponent<RectTransform>(), 28f, -114f, 108f);

            Text officerTag = CreateLabel("OfficerTag", quoteBox.transform, "CẢNH SÁT GIAO THÔNG HÀ NỘI:", 14, TextAnchor.MiddleLeft, CyanAccent);
            officerTag.fontStyle = FontStyle.Bold;
            SetTopStretch(officerTag.rectTransform, 18f, -10f, 22f);

            _policeOfficerQuoteText = CreateLabel(
                "OfficerQuote",
                quoteBox.transform,
                "\"Chào em, em vừa đi ngược chiều trên tuyến đường tới Hoàng Quốc Việt. Mức phạt lỗi này là 500,000 đ.\"",
                18,
                TextAnchor.UpperLeft,
                TextPrimary);
            RectTransform oqRt = _policeOfficerQuoteText.rectTransform;
            oqRt.anchorMin = Vector2.zero;
            oqRt.anchorMax = Vector2.one;
            oqRt.offsetMin = new Vector2(18f, 10f);
            oqRt.offsetMax = new Vector2(-18f, -36f);

            // Choices Group
            _policeChoicesGroup = CreateUiObject("PoliceChoicesGroup", card.transform);
            RectTransform pcRt = _policeChoicesGroup.GetComponent<RectTransform>();
            pcRt.anchorMin = Vector2.zero;
            pcRt.anchorMax = Vector2.one;
            pcRt.offsetMin = new Vector2(28f, 24f);
            pcRt.offsetMax = new Vector2(-28f, -236f);

            // Option A: Negotiate quick rule (-50%)
            Button optA = BuildPoliceChoiceButton(
                _policeChoicesGroup.transform,
                "PoliceOptA",
                0f,
                WarningAmber,
                "A. \"Anh làm luật nhanh giúp em để em đi làm, em đang vội gặp khách ạ...\"",
                "Giảm 50% • Còn 250,000 đ (thiếu ghi nợ)",
                out _,
                out _policeChoiceALabel);
            optA.onClick.AddListener(() => OnPoliceOptionSelected(negotiatedQuickRule: true, argued: false));

            // Option B: Accept & pay 100%
            Button optB = BuildPoliceChoiceButton(
                _policeChoicesGroup.transform,
                "PoliceOptB",
                -112f,
                PoliceBlue,
                "B. \"Em xin nhận lỗi và nộp phạt đủ theo quy định ạ.\"",
                "Đủ 100% • 500,000 đ (thiếu ghi nợ)",
                out _,
                out _policeChoiceBLabel);
            optB.onClick.AddListener(() => OnPoliceOptionSelected(negotiatedQuickRule: false, argued: false));

            // Option C: Argue (100% + 20 mins delay)
            Button optC = BuildPoliceChoiceButton(
                _policeChoicesGroup.transform,
                "PoliceOptC",
                -224f,
                DangerRed,
                "C. \"Em có đi ngược chiều đâu anh, đường đông quá mà!\"",
                "Tranh cãi tại chốt — Phạt đủ 100% (500,000 đ) + mất 20 phút!",
                out _policeChoiceCQuoteLabel,
                out _policeChoiceCLabel);
            optC.onClick.AddListener(() => OnPoliceOptionSelected(negotiatedQuickRule: false, argued: true));

            // Result Group (hidden until option selected)
            _policeResultGroup = CreateUiObject("PoliceResultGroup", card.transform);
            RectTransform prRt = _policeResultGroup.GetComponent<RectTransform>();
            prRt.anchorMin = Vector2.zero;
            prRt.anchorMax = Vector2.one;
            prRt.offsetMin = new Vector2(28f, 24f);
            prRt.offsetMax = new Vector2(-28f, -236f);

            GameObject resBox = CreateRoundedPanel("PoliceResBox", _policeResultGroup.transform, InnerCardBg);
            RectTransform rbRt = resBox.GetComponent<RectTransform>();
            rbRt.anchorMin = new Vector2(0f, 0.28f);
            rbRt.anchorMax = new Vector2(1f, 1f);
            rbRt.offsetMin = Vector2.zero;
            rbRt.offsetMax = Vector2.zero;

            _policeResultTitle = CreateLabel("ResTitle", resBox.transform, "ĐÃ GIẢI QUYẾT VI PHẠM", 24, TextAnchor.MiddleCenter, GoldAccent);
            _policeResultTitle.fontStyle = FontStyle.Bold;
            SetTopStretch(_policeResultTitle.rectTransform, 18f, -18f, 40f);

            _policeResultBody = CreateLabel("ResBody", resBox.transform, string.Empty, 18, TextAnchor.MiddleCenter, TextPrimary);
            RectTransform rBodyRt = _policeResultBody.rectTransform;
            rBodyRt.anchorMin = Vector2.zero;
            rBodyRt.anchorMax = Vector2.one;
            rBodyRt.offsetMin = new Vector2(24f, 16f);
            rBodyRt.offsetMax = new Vector2(-24f, -66f);

            Button continueBtn = CreateButton("PoliceContinueBtn", _policeResultGroup.transform, "Tiếp tục đi", 21, SuccessGreen, out _);
            RectTransform cntRt = continueBtn.GetComponent<RectTransform>();
            cntRt.anchorMin = new Vector2(0.5f, 0f);
            cntRt.anchorMax = new Vector2(0.5f, 0f);
            cntRt.pivot = new Vector2(0.5f, 0f);
            cntRt.anchoredPosition = new Vector2(0f, 8f);
            cntRt.sizeDelta = new Vector2(320f, 58f);
            continueBtn.onClick.AddListener(OnPoliceContinueClicked);

            _policeResultGroup.SetActive(false);
            _policeRoot.SetActive(false);
        }

        private Button BuildPoliceChoiceButton(
            Transform parent,
            string name,
            float topOffsetY,
            Color accentColor,
            string quoteLine,
            string subDesc,
            out Text quoteLabel,
            out Text subDescLabel)
        {
            GameObject btnObj = CreateRoundedPanel(name, parent, InnerCardBg);
            SetTopStretch(btnObj.GetComponent<RectTransform>(), 0f, topOffsetY, 98f);

            Button btn = btnObj.AddComponent<Button>();
            btn.targetGraphic = btnObj.GetComponent<Image>();
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
            cb.pressedColor = new Color(0.84f, 0.84f, 0.84f, 1f);
            btn.colors = cb;

            GameObject strip = CreateRoundedPanel("Strip", btnObj.transform, accentColor);
            RectTransform sRt = strip.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0f, 0f);
            sRt.anchorMax = new Vector2(0f, 1f);
            sRt.pivot = new Vector2(0f, 0.5f);
            sRt.anchoredPosition = Vector2.zero;
            sRt.sizeDelta = new Vector2(10f, 0f);
            strip.GetComponent<Image>().raycastTarget = false;

            quoteLabel = CreateLabel("Quote", btnObj.transform, quoteLine, 18, TextAnchor.MiddleLeft, TextPrimary);
            quoteLabel.fontStyle = FontStyle.Bold;
            quoteLabel.resizeTextForBestFit = true;
            quoteLabel.resizeTextMinSize = 13;
            quoteLabel.resizeTextMaxSize = 18;
            SetTopStretch(quoteLabel.rectTransform, 22f, -12f, 40f);
            quoteLabel.raycastTarget = false;

            subDescLabel = CreateLabel("SubDesc", btnObj.transform, subDesc, 14, TextAnchor.MiddleLeft, accentColor == WarningAmber ? GoldAccent : TextMuted);
            subDescLabel.resizeTextForBestFit = true;
            subDescLabel.resizeTextMinSize = 11;
            subDescLabel.resizeTextMaxSize = 14;
            SetTopStretch(subDescLabel.rectTransform, 22f, -56f, 28f);
            subDescLabel.raycastTarget = false;

            return btn;
        }

        // ------------------------------------------------------------------
        // Modal Refresh & Action Handlers
        // ------------------------------------------------------------------

        private void ToggleOpeningCoopDrawer()
        {
            _openingCoopExpanded = !_openingCoopExpanded;
            if (_openingCoopDrawer != null)
            {
                _openingCoopDrawer.SetActive(_openingCoopExpanded);
            }

            RefreshOpeningCoopUi();
        }

        private void RefreshOpeningCoopUi()
        {
            CoopSessionManager coop = CoopSessionManager.Instance;
            bool active = coop != null && coop.IsSessionActive;
            bool busy = coop != null && coop.IsBusy;

            if (_openingCoopStatusText != null)
            {
                if (coop == null)
                {
                    _openingCoopStatusText.text = "Chế độ Local (chưa tìm thấy CoopSessionManager)";
                }
                else if (active)
                {
                    string code = coop.CurrentJoinCode;
                    string codePart = (!string.IsNullOrEmpty(code) && code != "LOCAL") ? $"Mã phòng: {code}  |  " : "Phòng Local  |  ";
                    _openingCoopStatusText.text = $"{codePart}{coop.ConnectedPlayerCount}/{CoopSessionManager.MaxPlayers} người chơi";
                }
                else
                {
                    _openingCoopStatusText.text = string.IsNullOrEmpty(coop.StatusText)
                        ? "Chưa kết nối — Tạo phòng Online hoặc Local Host"
                        : coop.StatusText;
                }
            }

            bool canStart = !active && !busy;
            if (_openingHostOnlineBtn != null) _openingHostOnlineBtn.interactable = canStart;
            if (_openingJoinCodeBtn != null) _openingJoinCodeBtn.interactable = canStart;
            if (_openingLocalHostBtn != null) _openingLocalHostBtn.interactable = canStart;
            if (_openingJoinCodeInput != null) _openingJoinCodeInput.interactable = canStart;
            if (_openingLeaveBtn != null) _openingLeaveBtn.interactable = active && !busy;
        }

        private async void OnOpeningHostOnlineClicked()
        {
            CoopSessionManager coop = CoopSessionManager.Instance;
            if (coop == null) return;
            try
            {
                await coop.HostOnlineAsync();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ShopAndServiceModalsUI] HostOnlineAsync failed: {ex.Message}");
            }
            RefreshOpeningCoopUi();
        }

        private async void OnOpeningJoinCodeClicked()
        {
            CoopSessionManager coop = CoopSessionManager.Instance;
            if (coop == null || _openingJoinCodeInput == null) return;

            string code = _openingJoinCodeInput.text != null ? _openingJoinCodeInput.text.Trim() : string.Empty;
            if (string.IsNullOrEmpty(code))
            {
                if (_openingCoopStatusText != null)
                {
                    _openingCoopStatusText.text = "Vui lòng nhập mã phòng trước khi vào!";
                }
                return;
            }

            try
            {
                await coop.JoinOnlineByCodeAsync(code);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ShopAndServiceModalsUI] JoinOnlineByCodeAsync failed: {ex.Message}");
            }
            RefreshOpeningCoopUi();
        }

        private void OnOpeningLocalHostClicked()
        {
            CoopSessionManager coop = CoopSessionManager.Instance;
            if (coop == null) return;
            coop.StartLocalHost();
            RefreshOpeningCoopUi();
        }

        private async void OnOpeningLeaveClicked()
        {
            CoopSessionManager coop = CoopSessionManager.Instance;
            if (coop == null) return;
            try
            {
                await coop.LeaveSessionAsync();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ShopAndServiceModalsUI] LeaveSessionAsync failed: {ex.Message}");
            }
            RefreshOpeningCoopUi();
        }

        private void RefreshGasStationUi()
        {
            GoldmoonGameState state = GoldmoonGameState.Instance;
            long cash = state != null ? state.CashVnd : 0L;

            if (_gasCashText != null)
            {
                _gasCashText.text = $"Tiền mặt hiện có: {SalesPipelineEngine.FormatVnd(cash)}";
            }

            NetworkScooter scooter = ResolvePlayerScooterForRefuel();
            if (scooter == null)
            {
                if (_gasFuelPercentText != null)
                {
                    _gasFuelPercentText.text = "Không tìm thấy xe máy gần trụ bơm — Hãy chạy hoặc dắt xe lại gần!";
                }
                if (_gasFuelFillRect != null)
                {
                    _gasFuelFillRect.anchorMax = new Vector2(0f, 1f);
                }
                if (_gasHalfBtn != null) _gasHalfBtn.interactable = false;
                if (_gasFullBtn != null) _gasFullBtn.interactable = false;
                return;
            }

            float fuelPct = Mathf.Clamp(scooter.FuelPercent.Value, 0f, 100f);
            bool alreadyFull = fuelPct >= 99.5f;
            long fullCostVnd = CalculateFullTankCostVnd(fuelPct);

            if (_gasFuelPercentText != null)
            {
                string lowTag = scooter.IsOutOfFuel ? " (HẾT XĂNG!)" : (scooter.IsLowFuel ? " (SẮP HẾT!)" : string.Empty);
                _gasFuelPercentText.text = $"Mức xăng xe máy: {Mathf.RoundToInt(fuelPct)}%{lowTag}";
            }

            if (_gasFuelFillRect != null)
            {
                _gasFuelFillRect.anchorMax = new Vector2(Mathf.Clamp01(fuelPct / 100f), 1f);
            }

            if (_gasFuelFillImg != null)
            {
                _gasFuelFillImg.color = fuelPct <= 15f ? DangerRed : (fuelPct <= 40f ? WarningAmber : SuccessGreen);
            }

            if (_gasHalfBtn != null)
            {
                _gasHalfBtn.interactable = !alreadyFull && cash >= 30_000L;
            }

            if (_gasFullBtn != null)
            {
                _gasFullBtn.interactable = !alreadyFull && fullCostVnd > 0 && cash >= fullCostVnd;
            }

            if (_gasFullBtnLabel != null)
            {
                _gasFullBtnLabel.text = alreadyFull
                    ? "Bình xăng đã đầy (100%)"
                    : $"Đổ đầy bình ({SalesPipelineEngine.FormatVnd(fullCostVnd)} — tối đa 65,000 đ)";
            }
        }

        private void OnRefuelHalfClicked()
        {
            GoldmoonGameState state = GoldmoonGameState.Instance;
            NetworkScooter scooter = ResolvePlayerScooterForRefuel();
            if (state == null || scooter == null) return;

            float currentFuel = Mathf.Clamp(scooter.FuelPercent.Value, 0f, 100f);
            float targetFuel = Mathf.Min(100f, currentFuel + 50f);

            bool ok = state.PerformRefuelScooter(targetFuel, 30_000L, out string feedback);
            if (ok)
            {
                scooter.RefuelTo(targetFuel);
            }

            if (_gasFeedbackText != null)
            {
                _gasFeedbackText.text = feedback ?? string.Empty;
                _gasFeedbackText.color = ok ? SuccessGreen : DangerRed;
            }

            if (!string.IsNullOrEmpty(feedback))
            {
                SimulatorHudOverlay.Instance?.ShowToast(feedback);
            }

            RefreshGasStationUi();
        }

        private void OnRefuelFullClicked()
        {
            GoldmoonGameState state = GoldmoonGameState.Instance;
            NetworkScooter scooter = ResolvePlayerScooterForRefuel();
            if (state == null || scooter == null) return;

            float currentFuel = Mathf.Clamp(scooter.FuelPercent.Value, 0f, 100f);
            long cost = CalculateFullTankCostVnd(currentFuel);
            if (cost <= 0L)
            {
                if (_gasFeedbackText != null)
                {
                    _gasFeedbackText.text = "Bình xăng xe đã đầy 100% rồi!";
                    _gasFeedbackText.color = GoldAccent;
                }
                return;
            }

            bool ok = state.PerformRefuelScooter(100f, cost, out string feedback);
            if (ok)
            {
                scooter.RefuelTo(100f);
            }

            if (_gasFeedbackText != null)
            {
                _gasFeedbackText.text = feedback ?? string.Empty;
                _gasFeedbackText.color = ok ? SuccessGreen : DangerRed;
            }

            if (!string.IsNullOrEmpty(feedback))
            {
                SimulatorHudOverlay.Instance?.ShowToast(feedback);
            }

            RefreshGasStationUi();
        }

        private static long CalculateFullTankCostVnd(float currentFuelPercent)
        {
            float missingRatio = Mathf.Clamp01((100f - Mathf.Clamp(currentFuelPercent, 0f, 100f)) / 100f);
            if (missingRatio <= 0.005f)
            {
                return 0L;
            }

            long rounded = (long)Math.Round((missingRatio * 65_000.0) / 1000.0) * 1000L;
            return Math.Min(65_000L, Math.Max(5_000L, rounded));
        }

        private static NetworkScooter ResolvePlayerScooterForRefuel()
        {
            NetworkPlayerController player = NetworkPlayerController.LocalInstance;
            if (player != null)
            {
                if (player.ActiveScooter != null)
                {
                    return player.ActiveScooter;
                }

                if (player.PushedScooter != null)
                {
                    return player.PushedScooter;
                }
            }

            Vector3 refPos = player != null
                ? player.transform.position
                : (Camera.main != null ? Camera.main.transform.position : new Vector3(-131f, 0f, -56f));

            NetworkScooter[] scooters = FindObjectsByType<NetworkScooter>(FindObjectsSortMode.None);
            NetworkScooter best = null;
            float bestDist = 28f;
            for (int i = 0; i < scooters.Length; i++)
            {
                NetworkScooter sc = scooters[i];
                if (sc == null || !sc.isActiveAndEnabled) continue;
                float d = Vector3.Distance(refPos, sc.transform.position);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = sc;
                }
            }

            return best;
        }

        private void RefreshConvenienceStoreUi()
        {
            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (state == null) return;

            if (_shopCashText != null)
            {
                _shopCashText.text = $"Ví: {SalesPipelineEngine.FormatVnd(state.CashVnd)}";
            }

            if (_shopStatsText != null)
            {
                _shopStatsText.text =
                    $"Đói {Mathf.RoundToInt(state.Hunger)} • Khát {Mathf.RoundToInt(state.Thirst)} • Mệt {Mathf.RoundToInt(state.Fatigue)}";
            }
        }

        private void OnBuyShopItemClicked(ShopItemId itemId)
        {
            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (state == null) return;

            bool ok = state.PerformBuyShopItem(itemId, out string feedback);
            if (_shopFeedbackText != null)
            {
                _shopFeedbackText.text = feedback ?? string.Empty;
                _shopFeedbackText.color = ok ? SuccessGreen : DangerRed;
            }

            if (!string.IsNullOrEmpty(feedback))
            {
                SimulatorHudOverlay.Instance?.ShowToast(feedback);
            }

            RefreshConvenienceStoreUi();
        }

        private void RefreshPhoShopUi()
        {
            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (_phoCashText != null && state != null)
            {
                _phoCashText.text = $"Ví: {SalesPipelineEngine.FormatVnd(state.CashVnd)}";
            }
        }

        private void OnEatPhoClicked()
        {
            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (state == null) return;

            bool ok = state.PerformEatPho789(out string feedback);
            if (ok)
            {
                // Close immediately so player watches the 1st-person Eat Pho bowl & chopsticks animation!
                CloseActiveServiceModal();
                if (!string.IsNullOrEmpty(feedback))
                {
                    SimulatorHudOverlay.Instance?.ShowToast(feedback);
                }
            }
            else
            {
                if (_phoFeedbackText != null)
                {
                    _phoFeedbackText.text = string.IsNullOrEmpty(feedback) ? "Không đủ 45,000 đ để gọi Phở Bò!" : feedback;
                    _phoFeedbackText.color = DangerRed;
                }
            }
        }

        private PoliceViolationType ResolvePoliceViolationType()
        {
            HanoiPoliceController police = HanoiPoliceController.Instance;
            if (police != null &&
                police.CurrentBaseFineVnd == _policeBaseFineVnd &&
                !string.IsNullOrWhiteSpace(police.ViolationReason) &&
                string.Equals(police.ViolationReason.Trim(), _policeViolationReason, StringComparison.OrdinalIgnoreCase))
            {
                return police.CurrentViolationType;
            }

            bool mentionsHelmet = !string.IsNullOrEmpty(_policeViolationReason) &&
                                  _policeViolationReason.IndexOf("mũ", StringComparison.OrdinalIgnoreCase) >= 0;
            bool mentionsWrongWay = !string.IsNullOrEmpty(_policeViolationReason) &&
                                    _policeViolationReason.IndexOf("ngược chiều", StringComparison.OrdinalIgnoreCase) >= 0;

            if ((mentionsHelmet && mentionsWrongWay) || _policeBaseFineVnd >= 700_000L)
            {
                return PoliceViolationType.Both;
            }

            if (mentionsHelmet || _policeBaseFineVnd == 300_000L)
            {
                return PoliceViolationType.NoHelmet;
            }

            return PoliceViolationType.WrongWay;
        }

        private void RefreshPoliceUi()
        {
            GoldmoonGameState state = GoldmoonGameState.Instance;
            long cash = state != null ? state.CashVnd : 0L;
            long debt = state != null ? state.DebtVnd : 0L;
            PoliceViolationType violationType = ResolvePoliceViolationType();

            if (_policeHeaderTitleText != null)
            {
                switch (violationType)
                {
                    case PoliceViolationType.NoHelmet:
                        _policeHeaderTitleText.text = "CSGT TUÝT CÒI — KHÔNG ĐỘI MŨ BẢO HIỂM";
                        break;
                    case PoliceViolationType.Both:
                        _policeHeaderTitleText.text = "CSGT TUÝT CÒI — VI PHẠM KÉP GIAO THÔNG";
                        break;
                    default:
                        _policeHeaderTitleText.text = "CSGT TUÝT CÒI — LỖI ĐI NGƯỢC CHIỀU";
                        break;
                }
            }

            if (_policeWalletText != null)
            {
                string debtPart = debt > 0
                    ? $"Nợ: {SalesPipelineEngine.FormatVnd(debt)}"
                    : "Nợ: 0 đ";
                _policeWalletText.text = $"Ví: {SalesPipelineEngine.FormatVnd(cash)}  |  {debtPart}";
            }

            string formattedBaseFine = SalesPipelineEngine.FormatVnd(_policeBaseFineVnd);
            long halfFine = _policeBaseFineVnd / 2L;
            string formattedHalfFine = SalesPipelineEngine.FormatVnd(halfFine);

            if (_policeOfficerQuoteText != null)
            {
                _policeOfficerQuoteText.text =
                    $"\"Chào em, em vừa vi phạm lỗi: {_policeViolationReason}. Mức phạt lỗi này là {formattedBaseFine}.\"";
            }

            if (_policeChoiceALabel != null)
            {
                _policeChoiceALabel.text = $"Giảm 50% • Còn {formattedHalfFine} (thiếu ghi nợ)";
            }

            if (_policeChoiceBLabel != null)
            {
                _policeChoiceBLabel.text = $"Đủ 100% • {formattedBaseFine} (thiếu ghi nợ)";
            }

            if (_policeChoiceCQuoteLabel != null)
            {
                switch (violationType)
                {
                    case PoliceViolationType.NoHelmet:
                        _policeChoiceCQuoteLabel.text = "C. \"Em chạy ngay gần đây thôi mà anh, bỏ qua giúp em đi!\"";
                        break;
                    case PoliceViolationType.Both:
                        _policeChoiceCQuoteLabel.text = "C. \"Đường đông quá em vội đi làm quên đội mũ thôi mà anh!\"";
                        break;
                    default:
                        _policeChoiceCQuoteLabel.text = "C. \"Em có đi ngược chiều đâu anh, đường đông quá mà!\"";
                        break;
                }
            }

            if (_policeChoiceCLabel != null)
            {
                _policeChoiceCLabel.text = $"Tranh cãi tại chốt — Phạt đủ 100% ({formattedBaseFine}) + mất 20 phút!";
            }
        }

        private void OnPoliceOptionSelected(bool negotiatedQuickRule, bool argued)
        {
            if (_policeResolved) return;
            _policeResolved = true;

            GoldmoonGameState state = GoldmoonGameState.Instance;
            string outcome = string.Empty;
            if (state != null)
            {
                state.ResolvePoliceViolation(_policeBaseFineVnd, negotiatedQuickRule, argued, out outcome);
            }

            if (_policeChoicesGroup != null) _policeChoicesGroup.SetActive(false);
            if (_policeResultGroup != null) _policeResultGroup.SetActive(true);

            if (_policeResultTitle != null)
            {
                if (negotiatedQuickRule)
                {
                    _policeResultTitle.text = "ĐÃ LÀM LUẬT NHANH — GIẢM 50% TIỀN PHẠT!";
                    _policeResultTitle.color = GoldAccent;
                }
                else if (argued)
                {
                    _policeResultTitle.text = "BỊ LẬP BIÊN BẢN ĐỦ 100% + TRỄ 20 PHÚT!";
                    _policeResultTitle.color = DangerRed;
                }
                else
                {
                    _policeResultTitle.text = "ĐÃ NỘP PHẠT THEO QUY ĐỊNH";
                    _policeResultTitle.color = CyanAccent;
                }
            }

            if (_policeResultBody != null)
            {
                long cashNow = state != null ? state.CashVnd : 0L;
                long debtNow = state != null ? state.DebtVnd : 0L;
                string debtNote = debtNow > 0
                    ? $"\nTổng nợ phạt CSGT hiện tại: {SalesPipelineEngine.FormatVnd(debtNow)} (Mở Điện thoại [P] → Ví tiền để trả nợ!)"
                    : "\nKhông phát sinh thêm nợ phạt CSGT.";

                _policeResultBody.text =
                    $"{outcome}\n\n" +
                    $"Tiền mặt còn lại: {SalesPipelineEngine.FormatVnd(cashNow)}" +
                    debtNote;
            }

            RefreshPoliceUi();
        }

        private void OnPoliceContinueClicked()
        {
            _policeModalOpen = false;
            _policeResolved = false;
            if (_policeRoot != null)
            {
                _policeRoot.SetActive(false);
            }

            HanoiPoliceController.Instance?.FinishPoliceEncounter();
            SimulatorHudOverlay.SyncInputAndPauseState();
        }

        // ------------------------------------------------------------------
        // uGUI Factory Helpers
        // ------------------------------------------------------------------

        private GameObject CreateModalBackdrop(string name, Transform parent, Color scrimColor, UnityEngine.Events.UnityAction onBackdropDismiss)
        {
            GameObject root = CreateUiObject(name, parent);
            StretchFull(root.GetComponent<RectTransform>());

            GameObject scrim = CreateUiObject("DismissScrim", root.transform);
            StretchFull(scrim.GetComponent<RectTransform>());
            Image img = scrim.AddComponent<Image>();
            img.color = scrimColor;
            img.raycastTarget = true;

            if (onBackdropDismiss != null)
            {
                Button btn = scrim.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(onBackdropDismiss);
            }

            return root;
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
            cb.disabledColor = new Color(0.50f, 0.50f, 0.50f, 0.45f);
            btn.colors = cb;

            captionLabel = CreateLabel("Label", go.transform, caption, fontSize, TextAnchor.MiddleCenter, TextPrimary);
            captionLabel.fontStyle = FontStyle.Bold;
            StretchFull(captionLabel.rectTransform, 10f, 2f);
            captionLabel.raycastTarget = false;
            return btn;
        }

        private InputField CreateInputField(string name, Transform parent, string placeholderText)
        {
            GameObject go = CreateRoundedPanel(name, parent, new Color(0.14f, 0.17f, 0.24f, 0.96f));
            InputField field = go.AddComponent<InputField>();
            field.characterLimit = 16;

            Text textComp = CreateLabel("Text", go.transform, string.Empty, 17, TextAnchor.MiddleLeft, TextPrimary);
            StretchFull(textComp.rectTransform, 12f, 4f);
            textComp.supportRichText = false;

            Text placeholder = CreateLabel("Placeholder", go.transform, placeholderText, 17, TextAnchor.MiddleLeft, new Color(0.62f, 0.68f, 0.76f, 0.75f));
            placeholder.fontStyle = FontStyle.Italic;
            StretchFull(placeholder.rectTransform, 12f, 4f);
            placeholder.raycastTarget = false;

            field.textComponent = textComp;
            field.placeholder = placeholder;
            return field;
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

        private static void SetTopRightBox(RectTransform rt, float rightOffsetX, float topOffsetY, float width, float height)
        {
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(rightOffsetX, topOffsetY);
            rt.sizeDelta = new Vector2(width, height);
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
            tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp
            };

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
    }
}
