using System;
using System.Collections.Generic;
using PRJ3.Input;
using PRJ3.Mobile;
using PRJ3.Simulator;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace PRJ3.UI
{
    /// <summary>
    /// Procedural dark-slate "Goldmoon OS — Tầng 18" laptop UI for Role 1 (DOOH LED Sales).
    /// Provides 4 sales pipeline tabs: Industry Research (LinkedIn/FB), Cold Calling,
    /// Zalo/Email Proposal Builder with 6% commission preview, and Meetings & Contracts KPIs.
    /// Built strictly with uGUI + SafeAreaFitter + Unity New Input System.
    /// </summary>
    public class GoldmoonLaptopUI : MonoBehaviour
    {
        public static GoldmoonLaptopUI Instance { get; private set; }
        public bool IsOpen { get; private set; }

        private enum LaptopTab
        {
            Research = 0,
            ColdCall = 1,
            Proposal = 2,
            MeetingsContracts = 3
        }

        private enum CallListFilter
        {
            All = 0,
            Uncalled = 1,
            Interested = 2,
            Rejected = 3
        }

        // Theme palette — modern dark-slate Goldmoon OS
        private static readonly Color BackdropColor = new Color(0.02f, 0.04f, 0.08f, 0.76f);
        private static readonly Color WindowBgColor = new Color(0.07f, 0.09f, 0.14f, 0.98f);
        private static readonly Color HeaderBgColor = new Color(0.05f, 0.07f, 0.11f, 1f);
        private static readonly Color TabBarBgColor = new Color(0.09f, 0.12f, 0.18f, 1f);
        private static readonly Color CardBgColor = new Color(0.11f, 0.14f, 0.21f, 0.96f);
        private static readonly Color CardSelectedColor = new Color(0.15f, 0.24f, 0.36f, 1f);
        private static readonly Color InnerPanelColor = new Color(0.08f, 0.10f, 0.16f, 0.96f);
        private static readonly Color GoldAccent = new Color(0.95f, 0.72f, 0.20f, 1f);
        private static readonly Color CyanAccent = new Color(0.18f, 0.64f, 0.88f, 1f);
        private static readonly Color LinkedInBlue = new Color(0.06f, 0.42f, 0.74f, 1f);
        private static readonly Color FacebookBlue = new Color(0.14f, 0.44f, 0.88f, 1f);
        private static readonly Color SuccessGreen = new Color(0.16f, 0.68f, 0.42f, 1f);
        private static readonly Color WarningAmber = new Color(0.88f, 0.56f, 0.16f, 1f);
        private static readonly Color DangerRed = new Color(0.80f, 0.25f, 0.26f, 1f);
        private static readonly Color NeutralBtn = new Color(0.20f, 0.25f, 0.34f, 1f);
        private static readonly Color TextPrimary = new Color(0.95f, 0.97f, 1f, 1f);
        private static readonly Color TextMuted = new Color(0.68f, 0.75f, 0.84f, 1f);

        private static readonly IndustryType[] AllIndustries =
        {
            IndustryType.RealEstate,
            IndustryType.Automotive,
            IndustryType.BankingFinance,
            IndustryType.CosmeticsBeauty,
            IndustryType.FoodBeverage,
            IndustryType.ElectronicsTech,
            IndustryType.InteriorDesign,
            IndustryType.LocalStreetFood,
            IndustryType.B2BIndustrial
        };

        private static readonly ContractDuration[] AllDurations =
        {
            ContractDuration.OneMonth,
            ContractDuration.TwoMonths,
            ContractDuration.SixMonths,
            ContractDuration.OneYear,
            ContractDuration.TwoYears
        };

        private static readonly float[] PriceMultipliers = { 0.85f, 0.95f, 1.00f, 1.10f };
        private static readonly string[] PriceLabels = { "-15% Cạnh tranh", "-5% Ưu đãi", "Giá chuẩn", "+10% Cao cấp" };

        private bool _built;
        private Font _font;
        private Sprite _roundedSprite;
        private Texture2D _roundedTexture;

        private GameObject _rootBackdrop;
        private Text _headerStatusText;

        private LaptopTab _activeTab = LaptopTab.Research;
        private readonly Button[] _tabButtons = new Button[4];
        private readonly Image[] _tabBgImages = new Image[4];
        private readonly Text[] _tabLabels = new Text[4];
        private readonly GameObject[] _tabPanels = new GameObject[4];

        // Tab 1: Research
        private IndustryType _selectedIndustry = IndustryType.RealEstate;
        private readonly Dictionary<IndustryType, Image> _industryCardImages = new Dictionary<IndustryType, Image>();
        private Text _industryDetailTitle;
        private Text _industryFitText;
        private Image _industryFitFill;
        private Text _industryTipText;
        private Transform _recentLeadsContainer;
        private Text _researchFeedbackText;
        private readonly List<SalesLead> _lastScannedLeads = new List<SalesLead>();

        // Tab 2: Cold Call
        private CallListFilter _callFilter = CallListFilter.All;
        private readonly Image[] _callFilterBg = new Image[4];
        private Image _callBannerBg;
        private Text _callBannerTitle;
        private Text _callBannerQuote;
        private Button _callBannerGoProposalBtn;
        private Text _callStatsText;
        private Transform _callListContainer;
        private string _lastCalledLeadId = string.Empty;
        private string _lastCallReply = "Chọn một khách hàng bên dưới và bấm 'Gọi ngay' để chào bán màn LED Goldmoon.";
        private bool _lastCallSucceeded;

        // Tab 3: Proposal Builder
        private string _selectedProposalLeadId = string.Empty;
        private LedScreenId _selectedScreen = LedScreenId.VincomOceanParkOutdoor;
        private ContractDuration _selectedDuration = ContractDuration.SixMonths;
        private int _selectedPricePresetIndex = 2; // Giá chuẩn
        private Transform _proposalLeadListContainer;
        private Text _proposalSelectedLeadText;
        private readonly Dictionary<LedScreenId, Image> _screenBtnImages = new Dictionary<LedScreenId, Image>();
        private readonly Dictionary<ContractDuration, Image> _durationBtnImages = new Dictionary<ContractDuration, Image>();
        private readonly Image[] _priceBtnImages = new Image[4];
        private Text _proposalPriceSummaryText;
        private Text _proposalCommissionText;
        private Button _sendProposalBtn;
        private Image _proposalReplyBg;
        private Text _proposalReplyText;
        private string _lastProposalReply = "Chọn khách hàng quan tâm → Chọn màn LED & thời hạn → Gửi báo giá để chốt lịch hẹn gặp trực tiếp.";
        private bool _lastProposalBooked;

        // Tab 4: Meetings & Contracts
        private Text _kpiHeaderText;
        private Image _kpiWarningBg;
        private Text _kpiWarningText;
        private Image _kpiProgressFill;
        private Transform _meetingsListContainer;
        private Transform _contractsListContainer;

        private GoldmoonGameState _subscribedState;
        private bool _stateDirty;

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

            BuildCanvasHierarchy();
            _rootBackdrop.SetActive(false);
            IsOpen = false;
        }

        private void OnEnable()
        {
            InteractableStation.LaptopOpenRequested += HandleLaptopOpenRequested;
            TrySubscribeGameState();
        }

        private void OnDisable()
        {
            InteractableStation.LaptopOpenRequested -= HandleLaptopOpenRequested;
            UnsubscribeGameState();
        }

        private void OnDestroy()
        {
            InteractableStation.LaptopOpenRequested -= HandleLaptopOpenRequested;
            UnsubscribeGameState();

            if (IsOpen)
            {
                IsOpen = false;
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
        }

        private void Update()
        {
            if (_subscribedState == null)
            {
                TrySubscribeGameState();
            }

            if (!IsOpen)
            {
                return;
            }

            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (state != null && state.IsMonthEnded)
            {
                Close();
                return;
            }

            Keyboard kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                Close();
                return;
            }

            if (_stateDirty)
            {
                _stateDirty = false;
                RefreshAllViews();
            }
            else
            {
                RefreshHeaderStatus();
            }
        }

        public void Open()
        {
            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (state != null && state.IsMonthEnded)
            {
                return;
            }

            TrySubscribeGameState();
            IsOpen = true;
            if (_rootBackdrop != null)
            {
                _rootBackdrop.SetActive(true);
            }

            SyncInputAndPauseState();
            RefreshAllViews();
        }

        public void Close()
        {
            if (!IsOpen && (_rootBackdrop == null || !_rootBackdrop.activeSelf))
            {
                return;
            }

            IsOpen = false;
            if (_rootBackdrop != null)
            {
                _rootBackdrop.SetActive(false);
            }

            SyncInputAndPauseState();
        }

        private void HandleLaptopOpenRequested()
        {
            Open();
        }

        private void TrySubscribeGameState()
        {
            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (state == null || state == _subscribedState)
            {
                return;
            }

            UnsubscribeGameState();
            _subscribedState = state;
            _subscribedState.StateChanged += HandleGameStateChanged;
        }

        private void UnsubscribeGameState()
        {
            if (_subscribedState != null)
            {
                _subscribedState.StateChanged -= HandleGameStateChanged;
                _subscribedState = null;
            }
        }

        private void HandleGameStateChanged()
        {
            _stateDirty = true;
        }

        private static void SyncInputAndPauseState()
        {
            SimulatorHudOverlay.SyncInputAndPauseState();
        }

        // ------------------------------------------------------------------
        // Canvas & Window Hierarchy Construction
        // ------------------------------------------------------------------

        private void BuildCanvasHierarchy()
        {
            GameObject canvasObj = new GameObject("GoldmoonLaptopCanvas");
            canvasObj.transform.SetParent(transform, false);

            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasObj.AddComponent<GraphicRaycaster>();

            // Dimmed full-screen modal backdrop (blocks raycasts to world/HUD behind it)
            _rootBackdrop = CreateUiObject("LaptopBackdrop", canvasObj.transform);
            StretchFull(_rootBackdrop.GetComponent<RectTransform>());
            Image backdropImg = _rootBackdrop.AddComponent<Image>();
            backdropImg.color = BackdropColor;
            backdropImg.raycastTarget = true;

            // SafeArea container inside backdrop
            GameObject safeRoot = CreateUiObject("SafeAreaRoot", _rootBackdrop.transform);
            StretchFull(safeRoot.GetComponent<RectTransform>());
            safeRoot.AddComponent<SafeAreaFitter>();

            // Main Laptop Desktop Frame
            GameObject windowObj = CreateRoundedPanel("GoldmoonLaptopWindow", safeRoot.transform, WindowBgColor);
            RectTransform winRt = windowObj.GetComponent<RectTransform>();
            winRt.anchorMin = new Vector2(0.06f, 0.05f);
            winRt.anchorMax = new Vector2(0.94f, 0.95f);
            winRt.offsetMin = Vector2.zero;
            winRt.offsetMax = Vector2.zero;

            BuildTitleBar(windowObj.transform);
            BuildTabBar(windowObj.transform);

            // Main content body container below Title (58) + TabBar (54)
            GameObject contentRoot = CreateUiObject("TabContentRoot", windowObj.transform);
            RectTransform contentRt = contentRoot.GetComponent<RectTransform>();
            contentRt.anchorMin = Vector2.zero;
            contentRt.anchorMax = Vector2.one;
            contentRt.offsetMin = new Vector2(18f, 16f);
            contentRt.offsetMax = new Vector2(-18f, -124f);

            _tabPanels[0] = BuildResearchTab(contentRoot.transform);
            _tabPanels[1] = BuildColdCallTab(contentRoot.transform);
            _tabPanels[2] = BuildProposalTab(contentRoot.transform);
            _tabPanels[3] = BuildMeetingsContractsTab(contentRoot.transform);

            SelectTab(LaptopTab.Research);
        }

        private void BuildTitleBar(Transform parent)
        {
            GameObject bar = CreateRoundedPanel("TitleBar", parent, HeaderBgColor);
            RectTransform rt = bar.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(0f, 58f);

            // Gold accent pill
            GameObject dot = CreateRoundedPanel("LogoBadge", bar.transform, GoldAccent);
            RectTransform dotRt = dot.GetComponent<RectTransform>();
            dotRt.anchorMin = new Vector2(0f, 0.5f);
            dotRt.anchorMax = new Vector2(0f, 0.5f);
            dotRt.pivot = new Vector2(0f, 0.5f);
            dotRt.anchoredPosition = new Vector2(18f, 0f);
            dotRt.sizeDelta = new Vector2(16f, 16f);

            Text title = CreateLabel(
                "TitleLabel",
                bar.transform,
                "Goldmoon OS • Tầng 18",
                21,
                TextAnchor.MiddleLeft,
                TextPrimary);
            title.fontStyle = FontStyle.Bold;
            RectTransform titleRt = title.rectTransform;
            titleRt.anchorMin = new Vector2(0f, 0f);
            titleRt.anchorMax = new Vector2(0.55f, 1f);
            titleRt.offsetMin = new Vector2(46f, 0f);
            titleRt.offsetMax = Vector2.zero;

            _headerStatusText = CreateLabel(
                "HeaderStatus",
                bar.transform,
                "Ngày 1/30 | 09:00 | HĐ: 0/1 | Com 6%: 0 đ",
                18,
                TextAnchor.MiddleRight,
                GoldAccent);
            _headerStatusText.fontStyle = FontStyle.Bold;
            RectTransform hsRt = _headerStatusText.rectTransform;
            hsRt.anchorMin = new Vector2(0.50f, 0f);
            hsRt.anchorMax = new Vector2(1f, 1f);
            hsRt.offsetMin = Vector2.zero;
            hsRt.offsetMax = new Vector2(-156f, 0f);

            Button closeBtn = CreateButton("CloseBtn", bar.transform, "[X] Đóng", 18, DangerRed, out _);
            RectTransform closeRt = closeBtn.GetComponent<RectTransform>();
            closeRt.anchorMin = new Vector2(1f, 0.5f);
            closeRt.anchorMax = new Vector2(1f, 0.5f);
            closeRt.pivot = new Vector2(1f, 0.5f);
            closeRt.anchoredPosition = new Vector2(-16f, 0f);
            closeRt.sizeDelta = new Vector2(124f, 38f);
            closeBtn.onClick.AddListener(Close);
        }

        private void BuildTabBar(Transform parent)
        {
            GameObject bar = CreateUiObject("TabBar", parent);
            RectTransform rt = bar.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -62f);
            rt.sizeDelta = new Vector2(-24f, 50f);

            HorizontalLayoutGroup hlg = bar.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            string[] captions =
            {
                "1. Tìm khách",
                "2. Cold Call",
                "3. Báo giá",
                "4. Lịch & HĐ"
            };

            for (int i = 0; i < 4; i++)
            {
                int tabIndex = i;
                Button btn = CreateButton($"TabBtn_{i}", bar.transform, captions[i], 19, TabBarBgColor, out Text lbl);
                _tabButtons[i] = btn;
                _tabBgImages[i] = btn.GetComponent<Image>();
                _tabLabels[i] = lbl;
                btn.onClick.AddListener(() => SelectTab((LaptopTab)tabIndex));
            }
        }

        // ------------------------------------------------------------------
        // TAB 1: Ý tưởng & Tìm khách (LinkedIn / Facebook)
        // ------------------------------------------------------------------

        private GameObject BuildResearchTab(Transform parent)
        {
            GameObject panel = CreateUiObject("Tab1_Research", parent);
            StretchFull(panel.GetComponent<RectTransform>());

            // Left panel: Industry 3x3 selection grid
            GameObject leftCard = CreateRoundedPanel("IndustryGridCard", panel.transform, CardBgColor);
            RectTransform leftRt = leftCard.GetComponent<RectTransform>();
            leftRt.anchorMin = new Vector2(0f, 0f);
            leftRt.anchorMax = new Vector2(0.57f, 1f);
            leftRt.offsetMin = Vector2.zero;
            leftRt.offsetMax = new Vector2(-8f, 0f);

            Text leftHeader = CreateLabel(
                "LeftHeader",
                leftCard.transform,
                "CHỌN NGÀNH HÀNG DOOH",
                20,
                TextAnchor.MiddleLeft,
                GoldAccent);
            leftHeader.fontStyle = FontStyle.Bold;
            SetTopStretch(leftHeader.rectTransform, 18f, -12f, 34f);

            Text leftSub = CreateLabel(
                "LeftSub",
                leftCard.transform,
                "Ngành hợp DOOH dễ hẹn hơn • Sales B2B thực tế thường cần 2–3 buổi qua nhiều ngày mới chốt ký.",
                14,
                TextAnchor.MiddleLeft,
                TextMuted);
            leftSub.resizeTextForBestFit = true;
            leftSub.resizeTextMinSize = 11;
            leftSub.resizeTextMaxSize = 14;
            SetTopStretch(leftSub.rectTransform, 18f, -46f, 28f);

            GameObject gridObj = CreateUiObject("IndustryGrid", leftCard.transform);
            RectTransform gridRt = gridObj.GetComponent<RectTransform>();
            gridRt.anchorMin = Vector2.zero;
            gridRt.anchorMax = Vector2.one;
            gridRt.offsetMin = new Vector2(16f, 16f);
            gridRt.offsetMax = new Vector2(-16f, -84f);

            GridLayoutGroup grid = gridObj.AddComponent<GridLayoutGroup>();
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 3;
            grid.spacing = new Vector2(12f, 12f);
            grid.cellSize = new Vector2(248f, 172f);
            grid.childAlignment = TextAnchor.UpperCenter;

            for (int i = 0; i < AllIndustries.Length; i++)
            {
                IndustryType ind = AllIndustries[i];
                float fit = SalesPipelineEngine.GetIndustryDoohFit(ind);
                int pct = Mathf.RoundToInt(fit * 100f);
                string indName = SalesPipelineEngine.GetIndustryNameVi(ind);
                Color fitColor = GetFitColor(fit);
                string rating = GetFitBadgeText(fit);

                GameObject cardBtnObj = CreateRoundedPanel($"Ind_{ind}", gridObj.transform, InnerPanelColor);
                Button btn = cardBtnObj.AddComponent<Button>();
                Image bgImg = cardBtnObj.GetComponent<Image>();
                btn.targetGraphic = bgImg;
                _industryCardImages[ind] = bgImg;

                Text nameLbl = CreateLabel("Name", cardBtnObj.transform, indName, 20, TextAnchor.UpperLeft, TextPrimary);
                nameLbl.fontStyle = FontStyle.Bold;
                RectTransform nRt = nameLbl.rectTransform;
                nRt.anchorMin = new Vector2(0f, 0.55f);
                nRt.anchorMax = new Vector2(1f, 1f);
                nRt.offsetMin = new Vector2(14f, 0f);
                nRt.offsetMax = new Vector2(-14f, -14f);
                nameLbl.raycastTarget = false;

                Text pctLbl = CreateLabel("Fit", cardBtnObj.transform, $"Độ hợp DOOH: {pct}%", 17, TextAnchor.MiddleLeft, fitColor);
                pctLbl.fontStyle = FontStyle.Bold;
                RectTransform pRt = pctLbl.rectTransform;
                pRt.anchorMin = new Vector2(0f, 0.25f);
                pRt.anchorMax = new Vector2(1f, 0.55f);
                pRt.offsetMin = new Vector2(14f, 0f);
                pRt.offsetMax = new Vector2(-14f, 0f);
                pctLbl.raycastTarget = false;

                Text badgeLbl = CreateLabel("Badge", cardBtnObj.transform, rating, 15, TextAnchor.LowerLeft, TextMuted);
                RectTransform bRt = badgeLbl.rectTransform;
                bRt.anchorMin = new Vector2(0f, 0f);
                bRt.anchorMax = new Vector2(1f, 0.28f);
                bRt.offsetMin = new Vector2(14f, 12f);
                bRt.offsetMax = new Vector2(-14f, 0f);
                badgeLbl.raycastTarget = false;

                IndustryType captured = ind;
                btn.onClick.AddListener(() =>
                {
                    _selectedIndustry = captured;
                    RefreshResearchTab();
                });
            }

            // Right panel: Scan controls + newly discovered leads
            GameObject rightCard = CreateRoundedPanel("ScanControlsCard", panel.transform, CardBgColor);
            RectTransform rightRt = rightCard.GetComponent<RectTransform>();
            rightRt.anchorMin = new Vector2(0.57f, 0f);
            rightRt.anchorMax = new Vector2(1f, 1f);
            rightRt.offsetMin = new Vector2(8f, 0f);
            rightRt.offsetMax = Vector2.zero;

            _industryDetailTitle = CreateLabel("DetailTitle", rightCard.transform, "Ngành: Bất động sản", 23, TextAnchor.MiddleLeft, TextPrimary);
            _industryDetailTitle.fontStyle = FontStyle.Bold;
            SetTopStretch(_industryDetailTitle.rectTransform, 18f, -14f, 36f);

            _industryFitText = CreateLabel("DetailFit", rightCard.transform, "Mức độ phù hợp DOOH LED: 92%", 18, TextAnchor.MiddleLeft, SuccessGreen);
            _industryFitText.fontStyle = FontStyle.Bold;
            SetTopStretch(_industryFitText.rectTransform, 18f, -52f, 28f);

            // Progress bar
            GameObject barBg = CreateRoundedPanel("FitBarBg", rightCard.transform, InnerPanelColor);
            SetTopStretch(barBg.GetComponent<RectTransform>(), 18f, -86f, 16f);
            GameObject barFillObj = CreateRoundedPanel("FitBarFill", barBg.transform, SuccessGreen);
            _industryFitFill = barFillObj.GetComponent<Image>();
            RectTransform fillRt = barFillObj.GetComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = new Vector2(0.9f, 1f);
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;

            _industryTipText = CreateLabel("Tip", rightCard.transform, string.Empty, 16, TextAnchor.UpperLeft, TextMuted);
            SetTopStretch(_industryTipText.rectTransform, 18f, -110f, 56f);

            // Scan buttons row
            GameObject scanRow = CreateUiObject("ScanButtonsRow", rightCard.transform);
            SetTopStretch(scanRow.GetComponent<RectTransform>(), 18f, -174f, 56f);
            HorizontalLayoutGroup scanHlg = scanRow.AddComponent<HorizontalLayoutGroup>();
            scanHlg.spacing = 12f;
            scanHlg.childControlWidth = true;
            scanHlg.childControlHeight = true;
            scanHlg.childForceExpandWidth = true;
            scanHlg.childForceExpandHeight = true;

            Button linkedInBtn = CreateButton("ScanLinkedInBtn", scanRow.transform, "Quét LinkedIn", 20, LinkedInBlue, out _);
            linkedInBtn.onClick.AddListener(() => OnScanLeadsClicked("LinkedIn"));

            Button facebookBtn = CreateButton("ScanFacebookBtn", scanRow.transform, "Quét Facebook", 20, FacebookBlue, out _);
            facebookBtn.onClick.AddListener(() => OnScanLeadsClicked("Facebook"));

            _researchFeedbackText = CreateLabel(
                "ResearchFeedback",
                rightCard.transform,
                "Bấm Quét LinkedIn hoặc Quét Facebook để thu thập SĐT Marketing / Brand Manager (+10 phút trong game).",
                16,
                TextAnchor.MiddleLeft,
                GoldAccent);
            SetTopStretch(_researchFeedbackText.rectTransform, 18f, -240f, 42f);

            // Newly discovered leads scroll area
            _recentLeadsContainer = CreateScrollList("RecentLeadsScroll", rightCard.transform, 18f, 70f, 18f, 290f);

            // Bottom quick button -> Tab 2
            Button goCallBtn = CreateButton("GoToCallsBtn", rightCard.transform, "Chuyển sang Tab Gọi điện (Cold Call) →", 19, SuccessGreen, out _);
            RectTransform goRt = goCallBtn.GetComponent<RectTransform>();
            goRt.anchorMin = new Vector2(0f, 0f);
            goRt.anchorMax = new Vector2(1f, 0f);
            goRt.pivot = new Vector2(0.5f, 0f);
            goRt.anchoredPosition = new Vector2(0f, 14f);
            goRt.sizeDelta = new Vector2(-36f, 44f);
            goCallBtn.onClick.AddListener(() => SelectTab(LaptopTab.ColdCall));

            return panel;
        }

        // ------------------------------------------------------------------
        // TAB 2: Gọi điện (Cold Call)
        // ------------------------------------------------------------------

        private GameObject BuildColdCallTab(Transform parent)
        {
            GameObject panel = CreateUiObject("Tab2_ColdCall", parent);
            StretchFull(panel.GetComponent<RectTransform>());

            // Top live call result banner
            GameObject banner = CreateRoundedPanel("CallResultBanner", panel.transform, CardBgColor);
            _callBannerBg = banner.GetComponent<Image>();
            SetTopStretch(banner.GetComponent<RectTransform>(), 0f, 0f, 108f);

            _callBannerTitle = CreateLabel(
                "CallBannerTitle",
                banner.transform,
                "TỔNG ĐÀI COLD CALL — GOLDMOON MEDIA",
                19,
                TextAnchor.MiddleLeft,
                GoldAccent);
            _callBannerTitle.fontStyle = FontStyle.Bold;
            SetTopStretch(_callBannerTitle.rectTransform, 18f, -10f, 30f);

            _callBannerQuote = CreateLabel(
                "CallBannerQuote",
                banner.transform,
                _lastCallReply,
                19,
                TextAnchor.UpperLeft,
                TextPrimary);
            RectTransform qRt = _callBannerQuote.rectTransform;
            qRt.anchorMin = new Vector2(0f, 0f);
            qRt.anchorMax = new Vector2(1f, 1f);
            qRt.offsetMin = new Vector2(18f, 10f);
            qRt.offsetMax = new Vector2(-240f, -42f);

            _callBannerGoProposalBtn = CreateButton("GoProposalQuickBtn", banner.transform, "Gửi Proposal ngay →", 18, SuccessGreen, out _);
            RectTransform gpRt = _callBannerGoProposalBtn.GetComponent<RectTransform>();
            gpRt.anchorMin = new Vector2(1f, 0.5f);
            gpRt.anchorMax = new Vector2(1f, 0.5f);
            gpRt.pivot = new Vector2(1f, 0.5f);
            gpRt.anchoredPosition = new Vector2(-18f, 0f);
            gpRt.sizeDelta = new Vector2(210f, 46f);
            _callBannerGoProposalBtn.onClick.AddListener(() =>
            {
                if (!string.IsNullOrEmpty(_lastCalledLeadId))
                {
                    _selectedProposalLeadId = _lastCalledLeadId;
                }
                SelectTab(LaptopTab.Proposal);
            });
            _callBannerGoProposalBtn.gameObject.SetActive(false);

            // Filter + Stats bar
            GameObject filterRow = CreateUiObject("FilterRow", panel.transform);
            SetTopStretch(filterRow.GetComponent<RectTransform>(), 0f, -118f, 44f);

            string[] filterNames = { "Tất cả", "Chưa gọi", "Quan tâm (Zalo/Mail)", "Đã từ chối" };
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                Button fBtn = CreateButton($"Filter_{i}", filterRow.transform, filterNames[i], 16, NeutralBtn, out _);
                _callFilterBg[i] = fBtn.GetComponent<Image>();
                RectTransform fRt = fBtn.GetComponent<RectTransform>();
                fRt.anchorMin = new Vector2(0f, 0.5f);
                fRt.anchorMax = new Vector2(0f, 0.5f);
                fRt.pivot = new Vector2(0f, 0.5f);
                fRt.anchoredPosition = new Vector2(i * 188f, 0f);
                fRt.sizeDelta = new Vector2(178f, 38f);
                fBtn.onClick.AddListener(() =>
                {
                    _callFilter = (CallListFilter)idx;
                    RefreshColdCallTab();
                });
            }

            _callStatsText = CreateLabel("CallStats", filterRow.transform, "Đã gọi: 0 | Từ chối: 0", 17, TextAnchor.MiddleRight, TextMuted);
            RectTransform csRt = _callStatsText.rectTransform;
            csRt.anchorMin = new Vector2(0.55f, 0f);
            csRt.anchorMax = new Vector2(1f, 1f);
            csRt.offsetMin = Vector2.zero;
            csRt.offsetMax = new Vector2(-8f, 0f);

            // Scrollable leads list
            _callListContainer = CreateScrollList("CallLeadsScroll", panel.transform, 0f, 0f, 0f, 172f);

            return panel;
        }

        // ------------------------------------------------------------------
        // TAB 3: Zalo / Email & Proposal LED
        // ------------------------------------------------------------------

        private GameObject BuildProposalTab(Transform parent)
        {
            GameObject panel = CreateUiObject("Tab3_Proposal", parent);
            StretchFull(panel.GetComponent<RectTransform>());

            // Left column: Interested leads selector
            GameObject leftCard = CreateRoundedPanel("WarmLeadsCard", panel.transform, CardBgColor);
            RectTransform leftRt = leftCard.GetComponent<RectTransform>();
            leftRt.anchorMin = new Vector2(0f, 0f);
            leftRt.anchorMax = new Vector2(0.38f, 1f);
            leftRt.offsetMin = Vector2.zero;
            leftRt.offsetMax = new Vector2(-8f, 0f);

            Text warmHeader = CreateLabel("WarmHeader", leftCard.transform, "KHÁCH XIN ZALO / EMAIL", 19, TextAnchor.MiddleLeft, GoldAccent);
            warmHeader.fontStyle = FontStyle.Bold;
            SetTopStretch(warmHeader.rectTransform, 16f, -12f, 32f);

            _proposalLeadListContainer = CreateScrollList("WarmLeadsScroll", leftCard.transform, 12f, 12f, 12f, 52f);

            // Right column: Proposal configurator
            GameObject rightCard = CreateRoundedPanel("ProposalBuilderCard", panel.transform, CardBgColor);
            RectTransform rightRt = rightCard.GetComponent<RectTransform>();
            rightRt.anchorMin = new Vector2(0.38f, 0f);
            rightRt.anchorMax = new Vector2(1f, 1f);
            rightRt.offsetMin = new Vector2(8f, 0f);
            rightRt.offsetMax = Vector2.zero;

            _proposalSelectedLeadText = CreateLabel(
                "SelectedLeadLabel",
                rightCard.transform,
                "Chọn một khách hàng ở cột bên trái để soạn Proposal LED Goldmoon",
                19,
                TextAnchor.MiddleLeft,
                TextPrimary);
            _proposalSelectedLeadText.fontStyle = FontStyle.Bold;
            SetTopStretch(_proposalSelectedLeadText.rectTransform, 18f, -12f, 38f);

            // 1. LED Screen Picker (2x2 grid)
            Text screenTitle = CreateLabel("ScreenTitle", rightCard.transform, "1. Chọn vị trí Màn hình LED Goldmoon:", 17, TextAnchor.MiddleLeft, GoldAccent);
            screenTitle.fontStyle = FontStyle.Bold;
            SetTopStretch(screenTitle.rectTransform, 18f, -54f, 26f);

            GameObject screenGridObj = CreateUiObject("ScreenGrid", rightCard.transform);
            SetTopStretch(screenGridObj.GetComponent<RectTransform>(), 18f, -84f, 146f);
            GridLayoutGroup screenGrid = screenGridObj.AddComponent<GridLayoutGroup>();
            screenGrid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            screenGrid.constraintCount = 2;
            screenGrid.spacing = new Vector2(10f, 10f);
            screenGrid.cellSize = new Vector2(455f, 66f);

            LedScreenInfo[] screens = SalesPipelineEngine.LedScreens;
            if (screens != null)
            {
                for (int i = 0; i < screens.Length; i++)
                {
                    LedScreenInfo info = screens[i];
                    if (info == null) continue;

                    GameObject btnObj = CreateRoundedPanel($"Screen_{info.Id}", screenGridObj.transform, InnerPanelColor);
                    Button btn = btnObj.AddComponent<Button>();
                    Image img = btnObj.GetComponent<Image>();
                    btn.targetGraphic = img;
                    _screenBtnImages[info.Id] = img;

                    string caption = $"{info.DisplayName}\n<size=14>{info.SizeSpec} • {SalesPipelineEngine.FormatVnd(info.BaseMonthlyPriceVnd)}/tháng</size>";
                    Text lbl = CreateLabel("Label", btnObj.transform, caption, 16, TextAnchor.MiddleLeft, TextPrimary);
                    lbl.supportRichText = true;
                    StretchFull(lbl.rectTransform, 12f, 4f);
                    lbl.raycastTarget = false;

                    LedScreenId capturedId = info.Id;
                    btn.onClick.AddListener(() =>
                    {
                        _selectedScreen = capturedId;
                        RefreshProposalTab();
                    });
                }
            }

            // 2. Contract Duration Picker
            Text durTitle = CreateLabel("DurTitle", rightCard.transform, "2. Thời hạn phát sóng (Gói dài hạn chiết khấu sâu hơn):", 17, TextAnchor.MiddleLeft, GoldAccent);
            durTitle.fontStyle = FontStyle.Bold;
            SetTopStretch(durTitle.rectTransform, 18f, -242f, 26f);

            GameObject durRow = CreateUiObject("DurationRow", rightCard.transform);
            SetTopStretch(durRow.GetComponent<RectTransform>(), 18f, -272f, 46f);
            HorizontalLayoutGroup durHlg = durRow.AddComponent<HorizontalLayoutGroup>();
            durHlg.spacing = 8f;
            durHlg.childControlWidth = true;
            durHlg.childControlHeight = true;
            durHlg.childForceExpandWidth = true;
            durHlg.childForceExpandHeight = true;

            for (int i = 0; i < AllDurations.Length; i++)
            {
                ContractDuration dur = AllDurations[i];
                Button btn = CreateButton($"Dur_{dur}", durRow.transform, GetDurationShortLabel(dur), 16, InnerPanelColor, out _);
                _durationBtnImages[dur] = btn.GetComponent<Image>();
                ContractDuration capturedDur = dur;
                btn.onClick.AddListener(() =>
                {
                    _selectedDuration = capturedDur;
                    RefreshProposalTab();
                });
            }

            // 3. Proposed Price Modifier
            Text priceTitle = CreateLabel("PriceTitle", rightCard.transform, "3. Mức giá đề xuất gửi khách:", 17, TextAnchor.MiddleLeft, GoldAccent);
            priceTitle.fontStyle = FontStyle.Bold;
            SetTopStretch(priceTitle.rectTransform, 18f, -330f, 26f);

            GameObject priceRow = CreateUiObject("PriceRow", rightCard.transform);
            SetTopStretch(priceRow.GetComponent<RectTransform>(), 18f, -360f, 46f);
            HorizontalLayoutGroup priceHlg = priceRow.AddComponent<HorizontalLayoutGroup>();
            priceHlg.spacing = 8f;
            priceHlg.childControlWidth = true;
            priceHlg.childControlHeight = true;
            priceHlg.childForceExpandWidth = true;
            priceHlg.childForceExpandHeight = true;

            for (int i = 0; i < PriceLabels.Length; i++)
            {
                int idx = i;
                Button btn = CreateButton($"Price_{i}", priceRow.transform, PriceLabels[i], 16, InnerPanelColor, out _);
                _priceBtnImages[i] = btn.GetComponent<Image>();
                btn.onClick.AddListener(() =>
                {
                    _selectedPricePresetIndex = idx;
                    RefreshProposalTab();
                });
            }

            // Summary & Commission Box
            GameObject summaryBox = CreateRoundedPanel("SummaryBox", rightCard.transform, InnerPanelColor);
            SetTopStretch(summaryBox.GetComponent<RectTransform>(), 18f, -420f, 94f);

            _proposalPriceSummaryText = CreateLabel(
                "PriceSummary",
                summaryBox.transform,
                "Tổng giá đề xuất: 0 đ (Giá chuẩn: 0 đ)",
                19,
                TextAnchor.MiddleLeft,
                TextPrimary);
            _proposalPriceSummaryText.fontStyle = FontStyle.Bold;
            SetTopStretch(_proposalPriceSummaryText.rectTransform, 16f, -10f, 34f);

            _proposalCommissionText = CreateLabel(
                "CommissionPreview",
                summaryBox.transform,
                "Hoa hồng dự kiến (6%): 0 đ",
                21,
                TextAnchor.MiddleLeft,
                GoldAccent);
            _proposalCommissionText.fontStyle = FontStyle.Bold;
            SetTopStretch(_proposalCommissionText.rectTransform, 16f, -48f, 36f);

            _sendProposalBtn = CreateButton("SendProposalBtn", rightCard.transform, "Gửi Proposal & Hẹn gặp", 21, SuccessGreen, out _);
            SetTopStretch(_sendProposalBtn.GetComponent<RectTransform>(), 18f, -526f, 54f);
            _sendProposalBtn.onClick.AddListener(OnSendProposalClicked);

            // Client Reply Banner at bottom
            GameObject replyBox = CreateRoundedPanel("ProposalReplyBox", rightCard.transform, InnerPanelColor);
            _proposalReplyBg = replyBox.GetComponent<Image>();
            RectTransform repRt = replyBox.GetComponent<RectTransform>();
            repRt.anchorMin = new Vector2(0f, 0f);
            repRt.anchorMax = new Vector2(1f, 0f);
            repRt.pivot = new Vector2(0.5f, 0f);
            repRt.anchoredPosition = new Vector2(0f, 14f);
            repRt.sizeDelta = new Vector2(-36f, 108f);

            _proposalReplyText = CreateLabel(
                "ReplyText",
                replyBox.transform,
                _lastProposalReply,
                17,
                TextAnchor.MiddleLeft,
                TextPrimary);
            StretchFull(_proposalReplyText.rectTransform, 14f, 8f);

            return panel;
        }

        // ------------------------------------------------------------------
        // TAB 4: Lịch hẹn & Hợp đồng
        // ------------------------------------------------------------------

        private GameObject BuildMeetingsContractsTab(Transform parent)
        {
            GameObject panel = CreateUiObject("Tab4_MeetingsContracts", parent);
            StretchFull(panel.GetComponent<RectTransform>());

            // Top Monthly KPI Bar
            GameObject kpiCard = CreateRoundedPanel("MonthlyKpiCard", panel.transform, CardBgColor);
            SetTopStretch(kpiCard.GetComponent<RectTransform>(), 0f, 0f, 104f);

            _kpiHeaderText = CreateLabel(
                "KpiHeader",
                kpiCard.transform,
                "Hợp đồng: 0/1  |  Hoa hồng 6%: 0 đ  |  Nghiệm thu ảnh LED: 0",
                22,
                TextAnchor.MiddleLeft,
                TextPrimary);
            _kpiHeaderText.fontStyle = FontStyle.Bold;
            SetTopStretch(_kpiHeaderText.rectTransform, 18f, -12f, 34f);

            GameObject warnPill = CreateRoundedPanel("KpiWarningPill", kpiCard.transform, DangerRed);
            _kpiWarningBg = warnPill.GetComponent<Image>();
            RectTransform wRt = warnPill.GetComponent<RectTransform>();
            wRt.anchorMin = new Vector2(1f, 1f);
            wRt.anchorMax = new Vector2(1f, 1f);
            wRt.pivot = new Vector2(1f, 1f);
            wRt.anchoredPosition = new Vector2(-18f, -12f);
            wRt.sizeDelta = new Vector2(610f, 36f);

            _kpiWarningText = CreateLabel("KpiWarningText", warnPill.transform, "CẢNH BÁO: 0 HĐ — Đừng để bị đuổi việc cuối tháng!", 16, TextAnchor.MiddleCenter, TextPrimary);
            _kpiWarningText.fontStyle = FontStyle.Bold;
            _kpiWarningText.resizeTextForBestFit = true;
            _kpiWarningText.resizeTextMinSize = 12;
            _kpiWarningText.resizeTextMaxSize = 16;
            StretchFull(_kpiWarningText.rectTransform, 10f, 2f);

            // KPI progress bar
            GameObject progBg = CreateRoundedPanel("KpiProgressBg", kpiCard.transform, InnerPanelColor);
            SetTopStretch(progBg.GetComponent<RectTransform>(), 18f, -62f, 24f);
            GameObject progFill = CreateRoundedPanel("KpiProgressFill", progBg.transform, GoldAccent);
            _kpiProgressFill = progFill.GetComponent<Image>();
            RectTransform pfRt = progFill.GetComponent<RectTransform>();
            pfRt.anchorMin = Vector2.zero;
            pfRt.anchorMax = new Vector2(0f, 1f);
            pfRt.offsetMin = Vector2.zero;
            pfRt.offsetMax = Vector2.zero;

            // Bottom split: Left = Meetings, Right = Signed Contracts
            GameObject meetCard = CreateRoundedPanel("MeetingsCard", panel.transform, CardBgColor);
            RectTransform mRt = meetCard.GetComponent<RectTransform>();
            mRt.anchorMin = new Vector2(0f, 0f);
            mRt.anchorMax = new Vector2(0.49f, 1f);
            mRt.offsetMin = Vector2.zero;
            mRt.offsetMax = new Vector2(-8f, -118f);

            Text meetHeader = CreateLabel(
                "MeetingsHeader",
                meetCard.transform,
                "LỊCH HẸN GẶP KHÁCH (Gặp bất kỳ giờ nào trừ 23:30–06:30)",
                18,
                TextAnchor.MiddleLeft,
                CyanAccent);
            meetHeader.fontStyle = FontStyle.Bold;
            SetTopStretch(meetHeader.rectTransform, 16f, -12f, 30f);

            Text meetB2bHint = CreateLabel(
                "MeetingsB2bHint",
                meetCard.transform,
                "Lưu ý B2B thực tế: Hầu hết khách cần hẹn gặp 2–3 buổi qua nhiều ngày mới chốt ký hợp đồng!",
                13,
                TextAnchor.MiddleLeft,
                GoldAccent);
            meetB2bHint.resizeTextForBestFit = true;
            meetB2bHint.resizeTextMinSize = 11;
            meetB2bHint.resizeTextMaxSize = 13;
            SetTopStretch(meetB2bHint.rectTransform, 16f, -44f, 22f);

            _meetingsListContainer = CreateScrollList("MeetingsScroll", meetCard.transform, 12f, 12f, 12f, 72f);

            GameObject contractCard = CreateRoundedPanel("ContractsCard", panel.transform, CardBgColor);
            RectTransform cRt = contractCard.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0.49f, 0f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.offsetMin = new Vector2(8f, 0f);
            cRt.offsetMax = new Vector2(0f, -118f);

            Text contractHeader = CreateLabel(
                "ContractsHeader",
                contractCard.transform,
                "HỢP ĐỒNG ĐÃ KÝ & NGHIỆM THU ẢNH MÀN LED (HOA HỒNG 6%)",
                18,
                TextAnchor.MiddleLeft,
                GoldAccent);
            contractHeader.fontStyle = FontStyle.Bold;
            SetTopStretch(contractHeader.rectTransform, 16f, -12f, 32f);

            _contractsListContainer = CreateScrollList("ContractsScroll", contractCard.transform, 12f, 12f, 12f, 52f);

            return panel;
        }

        // ------------------------------------------------------------------
        // Tab Switching & Data Refresh
        // ------------------------------------------------------------------

        private void SelectTab(LaptopTab tab)
        {
            _activeTab = tab;
            for (int i = 0; i < 4; i++)
            {
                bool active = i == (int)tab;
                if (_tabPanels[i] != null)
                {
                    _tabPanels[i].SetActive(active);
                }

                if (_tabBgImages[i] != null)
                {
                    _tabBgImages[i].color = active ? CyanAccent : TabBarBgColor;
                }

                if (_tabLabels[i] != null)
                {
                    _tabLabels[i].color = active ? Color.white : TextMuted;
                }
            }

            RefreshAllViews();
        }

        private void RefreshAllViews()
        {
            RefreshHeaderStatus();
            RefreshTabBadges();

            switch (_activeTab)
            {
                case LaptopTab.Research:
                    RefreshResearchTab();
                    break;
                case LaptopTab.ColdCall:
                    RefreshColdCallTab();
                    break;
                case LaptopTab.Proposal:
                    RefreshProposalTab();
                    break;
                case LaptopTab.MeetingsContracts:
                    RefreshMeetingsContractsTab();
                    break;
            }
        }

        private void RefreshHeaderStatus()
        {
            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (state == null || _headerStatusText == null)
            {
                return;
            }

            int contractCount = state.Contracts != null ? state.Contracts.Count : 0;
            _headerStatusText.text =
                $"Ngày {state.CurrentDay}/{GoldmoonGameState.TotalDaysInMonth}  |  {state.GetFormattedTime()}  |  HĐ: {contractCount}/1  |  Com 6%: {SalesPipelineEngine.FormatVnd(state.TotalCommissionVnd)}";
        }

        private void RefreshTabBadges()
        {
            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (state == null)
            {
                return;
            }

            int uncalled = 0;
            int warm = 0;
            int meetings = 0;
            if (state.Leads != null)
            {
                for (int i = 0; i < state.Leads.Count; i++)
                {
                    SalesLead lead = state.Leads[i];
                    if (lead == null) continue;
                    if (lead.Status == LeadStatus.Discovered) uncalled++;
                    else if (lead.Status == LeadStatus.WantsZalo || lead.Status == LeadStatus.WantsEmail || lead.Status == LeadStatus.ProposalSent) warm++;
                    else if (lead.Status == LeadStatus.MeetingBooked || lead.Status == LeadStatus.FollowUpScheduled) meetings++;
                }
            }

            int contracts = state.Contracts != null ? state.Contracts.Count : 0;

            if (_tabLabels[0] != null) _tabLabels[0].text = "1. Ý tưởng & Tìm khách";
            if (_tabLabels[1] != null) _tabLabels[1].text = $"2. Gọi điện ({uncalled})";
            if (_tabLabels[2] != null) _tabLabels[2].text = $"3. Zalo/Email & Proposal ({warm})";
            if (_tabLabels[3] != null) _tabLabels[3].text = $"4. Lịch hẹn ({meetings}) & HĐ ({contracts})";
        }

        private void RefreshResearchTab()
        {
            foreach (KeyValuePair<IndustryType, Image> kv in _industryCardImages)
            {
                if (kv.Value != null)
                {
                    kv.Value.color = kv.Key == _selectedIndustry ? CardSelectedColor : InnerPanelColor;
                }
            }

            float fit = SalesPipelineEngine.GetIndustryDoohFit(_selectedIndustry);
            int pct = Mathf.RoundToInt(fit * 100f);
            Color fitColor = GetFitColor(fit);
            string indName = SalesPipelineEngine.GetIndustryNameVi(_selectedIndustry);

            if (_industryDetailTitle != null)
            {
                _industryDetailTitle.text = $"Ngành đang chọn: {indName}";
            }

            if (_industryFitText != null)
            {
                _industryFitText.text = $"Độ phù hợp DOOH LED: {pct}% ({GetFitBadgeText(fit)})";
                _industryFitText.color = fitColor;
            }

            if (_industryFitFill != null)
            {
                _industryFitFill.color = fitColor;
                RectTransform rt = _industryFitFill.rectTransform;
                rt.anchorMax = new Vector2(Mathf.Clamp01(fit), 1f);
            }

            if (_industryTipText != null)
            {
                _industryTipText.text = fit >= 0.72f
                    ? "Nhận định: Nhóm ngành ngân sách lớn, rất chuộng LED Vincom & trục Hoàng Quốc Việt để phủ thương hiệu!"
                    : fit >= 0.50f
                        ? "Nhận định: Phù hợp ở mức khá, nên chào gói 2–6 tháng hoặc vị trí giá mềm hơn để dễ chốt."
                        : "Cảnh báo: Ngành này ít chạy LED lớn ngoài trời — gọi điện dễ bị từ chối hơn ngành cao cấp.";
            }

            RebuildRecentLeadsList();
        }

        private void RebuildRecentLeadsList()
        {
            ClearChildren(_recentLeadsContainer);

            List<SalesLead> displayList = _lastScannedLeads;
            if (displayList.Count == 0 && GoldmoonGameState.Instance != null && GoldmoonGameState.Instance.Leads != null)
            {
                int count = GoldmoonGameState.Instance.Leads.Count;
                int limit = Mathf.Min(6, count);
                for (int i = 0; i < limit; i++)
                {
                    AddRecentLeadRow(GoldmoonGameState.Instance.Leads[i]);
                }

                if (count == 0)
                {
                    AddEmptyHint(_recentLeadsContainer, "Chưa có đầu mối nào. Chọn ngành bên trái rồi bấm 'Quét LinkedIn' hoặc 'Quét Facebook'!");
                }
                return;
            }

            for (int i = 0; i < displayList.Count; i++)
            {
                AddRecentLeadRow(displayList[i]);
            }
        }

        private void AddRecentLeadRow(SalesLead lead)
        {
            if (lead == null) return;
            GameObject row = CreateRoundedPanel("LeadMiniRow", _recentLeadsContainer, InnerPanelColor);
            AddLayoutHeight(row, 68f);

            Text top = CreateLabel(
                "Top",
                row.transform,
                $"{lead.ContactName} — {lead.RoleTitle}",
                17,
                TextAnchor.MiddleLeft,
                TextPrimary);
            top.fontStyle = FontStyle.Bold;
            SetTopStretch(top.rectTransform, 12f, -6f, 26f);

            Text bot = CreateLabel(
                "Bot",
                row.transform,
                $"{lead.CompanyName}  |  SĐT: {lead.PhoneNumber}  |  Nguồn: {lead.SourceChannel}",
                15,
                TextAnchor.MiddleLeft,
                TextMuted);
            SetTopStretch(bot.rectTransform, 12f, -34f, 24f);
        }

        private void RefreshColdCallTab()
        {
            for (int i = 0; i < 4; i++)
            {
                if (_callFilterBg[i] != null)
                {
                    _callFilterBg[i].color = i == (int)_callFilter ? CyanAccent : NeutralBtn;
                }
            }

            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (_callStatsText != null && state != null)
            {
                int warmCount = 0;
                if (state.Leads != null)
                {
                    for (int i = 0; i < state.Leads.Count; i++)
                    {
                        LeadStatus st = state.Leads[i].Status;
                        if (st == LeadStatus.WantsZalo || st == LeadStatus.WantsEmail || st == LeadStatus.ProposalSent ||
                            st == LeadStatus.MeetingBooked || st == LeadStatus.FollowUpScheduled || st == LeadStatus.ContractSigned)
                        {
                            warmCount++;
                        }
                    }
                }

                _callStatsText.text = $"Đã gọi: {state.TotalCallsMade}  |  Từ chối: {state.TotalRejections}  |  Quan tâm: {warmCount}";
            }

            if (_callBannerBg != null)
            {
                _callBannerBg.color = _lastCallSucceeded
                    ? new Color(0.09f, 0.24f, 0.17f, 0.98f)
                    : CardBgColor;
            }

            if (_callBannerQuote != null)
            {
                _callBannerQuote.text = _lastCallReply;
            }

            if (_callBannerGoProposalBtn != null)
            {
                _callBannerGoProposalBtn.gameObject.SetActive(_lastCallSucceeded && !string.IsNullOrEmpty(_lastCalledLeadId));
            }

            ClearChildren(_callListContainer);
            if (state == null || state.Leads == null || state.Leads.Count == 0)
            {
                AddEmptyHint(_callListContainer, "Danh sách trống! Hãy vào Tab 1 ('Ý tưởng & Tìm khách') để tìm SĐT khách hàng trước.");
                return;
            }

            int shown = 0;
            for (int i = 0; i < state.Leads.Count; i++)
            {
                SalesLead lead = state.Leads[i];
                if (lead == null || !MatchesCallFilter(lead.Status))
                {
                    continue;
                }

                shown++;
                BuildColdCallRow(lead);
            }

            if (shown == 0)
            {
                AddEmptyHint(_callListContainer, "Không có khách hàng nào trong bộ lọc này.");
            }
        }

        private bool MatchesCallFilter(LeadStatus status)
        {
            switch (_callFilter)
            {
                case CallListFilter.Uncalled:
                    return status == LeadStatus.Discovered;
                case CallListFilter.Interested:
                    return status == LeadStatus.WantsZalo || status == LeadStatus.WantsEmail || status == LeadStatus.ProposalSent ||
                           status == LeadStatus.MeetingBooked || status == LeadStatus.FollowUpScheduled;
                case CallListFilter.Rejected:
                    return status == LeadStatus.CalledRejected || status == LeadStatus.Lost;
                default:
                    return true;
            }
        }

        private void BuildColdCallRow(SalesLead lead)
        {
            GameObject row = CreateRoundedPanel($"CallRow_{lead.Id}", _callListContainer, CardBgColor);
            AddLayoutHeight(row, 84f);

            // Contact info
            Text nameLbl = CreateLabel(
                "Name",
                row.transform,
                $"{lead.ContactName} ({lead.RoleTitle}) — {lead.CompanyName}",
                18,
                TextAnchor.MiddleLeft,
                TextPrimary);
            nameLbl.fontStyle = FontStyle.Bold;
            RectTransform nRt = nameLbl.rectTransform;
            nRt.anchorMin = new Vector2(0f, 0.52f);
            nRt.anchorMax = new Vector2(0.64f, 1f);
            nRt.offsetMin = new Vector2(16f, 0f);
            nRt.offsetMax = new Vector2(-8f, -6f);

            string subLine = $"SĐT: {lead.PhoneNumber}  •  {SalesPipelineEngine.GetIndustryNameVi(lead.Industry)}  •  {lead.SourceChannel}";
            if (!string.IsNullOrEmpty(lead.LastReplyText))
            {
                subLine += $"  |  \"{lead.LastReplyText}\"";
            }

            Text subLbl = CreateLabel("Sub", row.transform, subLine, 15, TextAnchor.MiddleLeft, TextMuted);
            RectTransform sRt = subLbl.rectTransform;
            sRt.anchorMin = new Vector2(0f, 0f);
            sRt.anchorMax = new Vector2(0.64f, 0.52f);
            sRt.offsetMin = new Vector2(16f, 6f);
            sRt.offsetMax = new Vector2(-8f, 0f);

            // Status badge
            GameObject badge = CreateRoundedPanel("Badge", row.transform, GetLeadStatusColor(lead.Status));
            RectTransform bRt = badge.GetComponent<RectTransform>();
            bRt.anchorMin = new Vector2(0.65f, 0.5f);
            bRt.anchorMax = new Vector2(0.81f, 0.5f);
            bRt.pivot = new Vector2(0.5f, 0.5f);
            bRt.sizeDelta = new Vector2(0f, 34f);

            Text badgeTxt = CreateLabel("BadgeTxt", badge.transform, GetLeadStatusVi(lead), 15, TextAnchor.MiddleCenter, TextPrimary);
            badgeTxt.fontStyle = FontStyle.Bold;
            badgeTxt.resizeTextForBestFit = true;
            badgeTxt.resizeTextMinSize = 11;
            badgeTxt.resizeTextMaxSize = 15;
            StretchFull(badgeTxt.rectTransform, 6f, 2f);

            // Action button
            if (lead.Status == LeadStatus.Discovered)
            {
                string capturedId = lead.Id;
                Button callBtn = CreateButton("CallBtn", row.transform, "Gọi ngay", 18, CyanAccent, out _);
                RectTransform cRt = callBtn.GetComponent<RectTransform>();
                cRt.anchorMin = new Vector2(0.83f, 0.5f);
                cRt.anchorMax = new Vector2(0.985f, 0.5f);
                cRt.pivot = new Vector2(0.5f, 0.5f);
                cRt.sizeDelta = new Vector2(0f, 44f);
                callBtn.onClick.AddListener(() => OnCallLeadClicked(capturedId));
            }
            else if (lead.Status == LeadStatus.WantsZalo || lead.Status == LeadStatus.WantsEmail || lead.Status == LeadStatus.ProposalSent)
            {
                string capturedId = lead.Id;
                Button propBtn = CreateButton("PropBtn", row.transform, "Gửi Proposal →", 16, SuccessGreen, out _);
                RectTransform cRt = propBtn.GetComponent<RectTransform>();
                cRt.anchorMin = new Vector2(0.83f, 0.5f);
                cRt.anchorMax = new Vector2(0.985f, 0.5f);
                cRt.pivot = new Vector2(0.5f, 0.5f);
                cRt.sizeDelta = new Vector2(0f, 44f);
                propBtn.onClick.AddListener(() =>
                {
                    _selectedProposalLeadId = capturedId;
                    SelectTab(LaptopTab.Proposal);
                });
            }
            else if (lead.Status == LeadStatus.MeetingBooked || lead.Status == LeadStatus.FollowUpScheduled)
            {
                Button viewMeetBtn = CreateButton(
                    "ViewMeetBtn",
                    row.transform,
                    "Xem lịch →",
                    16,
                    lead.Status == LeadStatus.FollowUpScheduled ? WarningAmber : NeutralBtn,
                    out _);
                RectTransform cRt = viewMeetBtn.GetComponent<RectTransform>();
                cRt.anchorMin = new Vector2(0.83f, 0.5f);
                cRt.anchorMax = new Vector2(0.985f, 0.5f);
                cRt.pivot = new Vector2(0.5f, 0.5f);
                cRt.sizeDelta = new Vector2(0f, 44f);
                viewMeetBtn.onClick.AddListener(() => SelectTab(LaptopTab.MeetingsContracts));
            }
        }

        private void RefreshProposalTab()
        {
            GoldmoonGameState state = GoldmoonGameState.Instance;
            List<SalesLead> warmLeads = new List<SalesLead>();
            if (state != null && state.Leads != null)
            {
                for (int i = 0; i < state.Leads.Count; i++)
                {
                    SalesLead l = state.Leads[i];
                    if (l != null && (l.Status == LeadStatus.WantsZalo || l.Status == LeadStatus.WantsEmail || l.Status == LeadStatus.ProposalSent))
                    {
                        warmLeads.Add(l);
                    }
                }
            }

            // Ensure selected lead is still in warm list, else auto-pick first
            SalesLead selectedLead = null;
            for (int i = 0; i < warmLeads.Count; i++)
            {
                if (warmLeads[i].Id == _selectedProposalLeadId)
                {
                    selectedLead = warmLeads[i];
                    break;
                }
            }

            if (selectedLead == null && warmLeads.Count > 0)
            {
                selectedLead = warmLeads[0];
                _selectedProposalLeadId = selectedLead.Id;
            }
            else if (warmLeads.Count == 0)
            {
                _selectedProposalLeadId = string.Empty;
            }

            // Rebuild left warm lead list
            ClearChildren(_proposalLeadListContainer);
            if (warmLeads.Count == 0)
            {
                AddEmptyHint(_proposalLeadListContainer, "Chưa có khách xin Zalo/Email.\nHãy gọi điện ở Tab 2 để tìm khách quan tâm!");
            }
            else
            {
                for (int i = 0; i < warmLeads.Count; i++)
                {
                    SalesLead lead = warmLeads[i];
                    bool isSel = selectedLead != null && lead.Id == selectedLead.Id;
                    GameObject card = CreateRoundedPanel($"Warm_{lead.Id}", _proposalLeadListContainer, isSel ? CardSelectedColor : InnerPanelColor);
                    AddLayoutHeight(card, 90f);

                    Button btn = card.AddComponent<Button>();
                    btn.targetGraphic = card.GetComponent<Image>();

                    string channelTag = lead.Status == LeadStatus.WantsZalo ? "Zalo" : lead.Status == LeadStatus.WantsEmail ? "Email" : "Đã gửi báo giá";
                    Text top = CreateLabel("Top", card.transform, $"{lead.ContactName} • [{channelTag}]", 17, TextAnchor.MiddleLeft, isSel ? GoldAccent : TextPrimary);
                    top.fontStyle = FontStyle.Bold;
                    SetTopStretch(top.rectTransform, 12f, -6f, 26f);
                    top.raycastTarget = false;

                    Text mid = CreateLabel("Mid", card.transform, $"{lead.CompanyName} ({SalesPipelineEngine.GetIndustryNameVi(lead.Industry)})", 15, TextAnchor.MiddleLeft, TextMuted);
                    SetTopStretch(mid.rectTransform, 12f, -34f, 22f);
                    mid.raycastTarget = false;

                    Text bot = CreateLabel("Bot", card.transform, string.IsNullOrEmpty(lead.LastReplyText) ? lead.PhoneNumber : $"\"{lead.LastReplyText}\"", 14, TextAnchor.MiddleLeft, TextMuted);
                    SetTopStretch(bot.rectTransform, 12f, -58f, 24f);
                    bot.raycastTarget = false;

                    string capturedId = lead.Id;
                    btn.onClick.AddListener(() =>
                    {
                        _selectedProposalLeadId = capturedId;
                        RefreshProposalTab();
                    });
                }
            }

            // Highlight selected screen, duration, price preset
            foreach (KeyValuePair<LedScreenId, Image> kv in _screenBtnImages)
            {
                if (kv.Value != null)
                {
                    kv.Value.color = kv.Key == _selectedScreen ? CardSelectedColor : InnerPanelColor;
                }
            }

            foreach (KeyValuePair<ContractDuration, Image> kv in _durationBtnImages)
            {
                if (kv.Value != null)
                {
                    kv.Value.color = kv.Key == _selectedDuration ? CyanAccent : InnerPanelColor;
                }
            }

            for (int i = 0; i < _priceBtnImages.Length; i++)
            {
                if (_priceBtnImages[i] != null)
                {
                    _priceBtnImages[i].color = i == _selectedPricePresetIndex ? WarningAmber : InnerPanelColor;
                }
            }

            // Price & Commission computation
            long recommended = SalesPipelineEngine.CalculateRecommendedTotalVnd(_selectedScreen, _selectedDuration);
            long proposed = (long)Math.Round(recommended * (double)PriceMultipliers[_selectedPricePresetIndex]);
            long commission = SalesPipelineEngine.CalculateCommissionVnd(proposed);

            if (_proposalSelectedLeadText != null)
            {
                if (selectedLead != null)
                {
                    string ch = selectedLead.Status == LeadStatus.WantsZalo ? "Zalo" : "Email";
                    _proposalSelectedLeadText.text = $"Soạn Proposal ({ch}) gửi: {selectedLead.ContactName} — {selectedLead.CompanyName}";
                }
                else
                {
                    _proposalSelectedLeadText.text = "Chưa chọn khách hàng (hãy gọi điện ở Tab 2 để có khách xin Zalo/Email)";
                }
            }

            if (_proposalPriceSummaryText != null)
            {
                _proposalPriceSummaryText.text =
                    $"Giá đề xuất: {SalesPipelineEngine.FormatVnd(proposed)}   (Giá niêm yết gói: {SalesPipelineEngine.FormatVnd(recommended)})";
            }

            if (_proposalCommissionText != null)
            {
                _proposalCommissionText.text =
                    $"Hoa hồng dự kiến (6%): {SalesPipelineEngine.FormatVnd(commission)}";
            }

            if (_sendProposalBtn != null)
            {
                _sendProposalBtn.interactable = selectedLead != null;
            }

            if (_proposalReplyBg != null)
            {
                _proposalReplyBg.color = _lastProposalBooked
                    ? new Color(0.09f, 0.24f, 0.17f, 0.98f)
                    : InnerPanelColor;
            }

            if (_proposalReplyText != null)
            {
                _proposalReplyText.text = _lastProposalReply;
            }
        }

        private void RefreshMeetingsContractsTab()
        {
            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (state == null) return;

            int contractsCount = state.Contracts != null ? state.Contracts.Count : 0;

            if (_kpiHeaderText != null)
            {
                _kpiHeaderText.text =
                    $"Hợp đồng: {contractsCount}/1  |  Hoa hồng 6%: {SalesPipelineEngine.FormatVnd(state.TotalCommissionVnd)}  |  Ảnh nghiệm thu LED: {state.PhotosAcceptedCount}";
            }

            if (_kpiWarningBg != null && _kpiWarningText != null)
            {
                if (contractsCount >= 1)
                {
                    _kpiWarningBg.color = SuccessGreen;
                    _kpiWarningText.text = $"ĐẠT KPI THÁNG ({contractsCount} HĐ) — An toàn & đang cộng dồn hoa hồng 6%!";
                }
                else
                {
                    _kpiWarningBg.color = DangerRed;
                    int daysLeft = Mathf.Max(0, GoldmoonGameState.TotalDaysInMonth - state.CurrentDay);
                    _kpiWarningText.text = $"CẢNH BÁO: 0 HĐ (Còn {daysLeft} ngày) — Không có HĐ sẽ bị đuổi việc!";
                }
            }

            if (_kpiProgressFill != null)
            {
                float ratio = Mathf.Clamp01(contractsCount >= 1 ? 1f : (state.TotalProposalsSent > 0 ? 0.45f : (state.TotalCallsMade > 0 ? 0.18f : 0.04f)));
                _kpiProgressFill.color = contractsCount >= 1 ? SuccessGreen : WarningAmber;
                _kpiProgressFill.rectTransform.anchorMax = new Vector2(ratio, 1f);
            }

            // Booked Meetings (ready today) + Multi-Day Follow-Up Scheduled pipeline
            ClearChildren(_meetingsListContainer);
            List<SalesLead> readyMeetings = new List<SalesLead>();
            List<SalesLead> followUpMeetings = new List<SalesLead>();

            if (state.Leads != null)
            {
                for (int i = 0; i < state.Leads.Count; i++)
                {
                    SalesLead lead = state.Leads[i];
                    if (lead == null) continue;
                    if (lead.Status == LeadStatus.MeetingBooked)
                    {
                        readyMeetings.Add(lead);
                    }
                    else if (lead.Status == LeadStatus.FollowUpScheduled)
                    {
                        followUpMeetings.Add(lead);
                    }
                }
            }

            followUpMeetings.Sort((a, b) => a.FollowUpDueDay.CompareTo(b.FollowUpDueDay));

            for (int i = 0; i < readyMeetings.Count; i++)
            {
                SalesLead lead = readyMeetings[i];
                int maxRounds = Mathf.Max(1, lead.MaxRoundsRequired);
                int roundNum = Mathf.Clamp(lead.MeetingRound, 1, maxRounds);
                string focus = string.IsNullOrWhiteSpace(lead.ClientObjectionFocus)
                    ? "Hiệu quả & ngân sách"
                    : lead.ClientObjectionFocus.Trim();

                GameObject row = CreateRoundedPanel($"Meet_{lead.Id}", _meetingsListContainer, InnerPanelColor);
                AddLayoutHeight(row, 122f);

                Text t1 = CreateLabel("T1", row.transform, $"{lead.ContactName} — {lead.CompanyName}", 17, TextAnchor.MiddleLeft, TextPrimary);
                t1.fontStyle = FontStyle.Bold;
                t1.resizeTextForBestFit = true;
                t1.resizeTextMinSize = 13;
                t1.resizeTextMaxSize = 17;
                RectTransform t1Rt = t1.rectTransform;
                t1Rt.anchorMin = new Vector2(0f, 1f);
                t1Rt.anchorMax = new Vector2(0.66f, 1f);
                t1Rt.pivot = new Vector2(0f, 1f);
                t1Rt.anchoredPosition = new Vector2(14f, -8f);
                t1Rt.sizeDelta = new Vector2(-18f, 26f);

                GameObject readyPill = CreateRoundedPanel("ReadyPill", row.transform, SuccessGreen);
                RectTransform rpRt = readyPill.GetComponent<RectTransform>();
                rpRt.anchorMin = new Vector2(0.67f, 1f);
                rpRt.anchorMax = new Vector2(1f, 1f);
                rpRt.pivot = new Vector2(1f, 1f);
                rpRt.anchoredPosition = new Vector2(-12f, -8f);
                rpRt.sizeDelta = new Vector2(-12f, 26f);

                Text readyTxt = CreateLabel("ReadyTxt", readyPill.transform, $"GẶP NGAY • B{roundNum}/{maxRounds}", 13, TextAnchor.MiddleCenter, TextPrimary);
                readyTxt.fontStyle = FontStyle.Bold;
                readyTxt.resizeTextForBestFit = true;
                readyTxt.resizeTextMinSize = 10;
                readyTxt.resizeTextMaxSize = 13;
                StretchFull(readyTxt.rectTransform, 6f, 2f);

                Text t2 = CreateLabel(
                    "T2",
                    row.transform,
                    $"Gói: {GetScreenShortName(lead.ProposedScreen)} • {GetDurationShortLabel(lead.ProposedDuration)} • {SalesPipelineEngine.FormatVnd(lead.ProposedTotalVnd)}",
                    14,
                    TextAnchor.MiddleLeft,
                    GoldAccent);
                SetTopStretch(t2.rectTransform, 14f, -38f, 22f);

                Text t3 = CreateLabel(
                    "T3",
                    row.transform,
                    $"Mối quan tâm: {focus} • Tin cậy tích lũy: {lead.AccumulatedTrustScore}",
                    14,
                    TextAnchor.MiddleLeft,
                    TextMuted);
                SetTopStretch(t3.rectTransform, 14f, -62f, 22f);

                string timeStr = FormatHour(lead.MeetingHour);
                Text t4 = CreateLabel(
                    "T4",
                    row.transform,
                    $"Sẵn sàng hôm nay (N{lead.MeetingDay} • {timeStr}) — Ra Quán Café đối diện 789 gặp khách!",
                    14,
                    TextAnchor.MiddleLeft,
                    CyanAccent);
                SetTopStretch(t4.rectTransform, 14f, -86f, 28f);
            }

            for (int i = 0; i < followUpMeetings.Count; i++)
            {
                SalesLead lead = followUpMeetings[i];
                int maxRounds = Mathf.Max(1, lead.MaxRoundsRequired);
                int roundNum = Mathf.Clamp(lead.MeetingRound, 1, maxRounds);
                int diff = Mathf.Max(0, lead.FollowUpDueDay - state.CurrentDay);
                string remainStr = diff > 0 ? $"còn {diff} ngày" : "đến hạn hôm nay";
                string focus = string.IsNullOrWhiteSpace(lead.ClientObjectionFocus)
                    ? "Hiệu quả & ngân sách"
                    : lead.ClientObjectionFocus.Trim();

                GameObject row = CreateRoundedPanel($"FollowUp_{lead.Id}", _meetingsListContainer, new Color(0.14f, 0.12f, 0.08f, 0.96f));
                AddLayoutHeight(row, 122f);

                Text t1 = CreateLabel("T1", row.transform, $"{lead.ContactName} — {lead.CompanyName}", 17, TextAnchor.MiddleLeft, TextPrimary);
                t1.fontStyle = FontStyle.Bold;
                t1.resizeTextForBestFit = true;
                t1.resizeTextMinSize = 13;
                t1.resizeTextMaxSize = 17;
                RectTransform t1Rt = t1.rectTransform;
                t1Rt.anchorMin = new Vector2(0f, 1f);
                t1Rt.anchorMax = new Vector2(0.64f, 1f);
                t1Rt.pivot = new Vector2(0f, 1f);
                t1Rt.anchoredPosition = new Vector2(14f, -8f);
                t1Rt.sizeDelta = new Vector2(-18f, 26f);

                GameObject fuPill = CreateRoundedPanel("FollowUpPill", row.transform, WarningAmber);
                RectTransform fpRt = fuPill.GetComponent<RectTransform>();
                fpRt.anchorMin = new Vector2(0.65f, 1f);
                fpRt.anchorMax = new Vector2(1f, 1f);
                fpRt.pivot = new Vector2(1f, 1f);
                fpRt.anchoredPosition = new Vector2(-12f, -8f);
                fpRt.sizeDelta = new Vector2(-12f, 26f);

                Text fuTxt = CreateLabel("FollowUpTxt", fuPill.transform, $"Hẹn B{roundNum}/{maxRounds} • N{lead.FollowUpDueDay}", 13, TextAnchor.MiddleCenter, TextPrimary);
                fuTxt.fontStyle = FontStyle.Bold;
                fuTxt.resizeTextForBestFit = true;
                fuTxt.resizeTextMinSize = 10;
                fuTxt.resizeTextMaxSize = 13;
                StretchFull(fuTxt.rectTransform, 6f, 2f);

                Text t2 = CreateLabel(
                    "T2",
                    row.transform,
                    $"Gói: {GetScreenShortName(lead.ProposedScreen)} • {GetDurationShortLabel(lead.ProposedDuration)} • {SalesPipelineEngine.FormatVnd(lead.ProposedTotalVnd)}",
                    14,
                    TextAnchor.MiddleLeft,
                    GoldAccent);
                SetTopStretch(t2.rectTransform, 14f, -38f, 22f);

                Text t3 = CreateLabel(
                    "T3",
                    row.transform,
                    $"Mối quan tâm: {focus} • Tin cậy tích lũy: {lead.AccumulatedTrustScore}",
                    14,
                    TextAnchor.MiddleLeft,
                    TextMuted);
                SetTopStretch(t3.rectTransform, 14f, -62f, 22f);

                Text t4 = CreateLabel(
                    "T4",
                    row.transform,
                    $"Chờ gặp tiếp vào Ngày {lead.FollowUpDueDay} ({remainStr}) — Quán Café đối diện 789",
                    14,
                    TextAnchor.MiddleLeft,
                    GoldAccent);
                SetTopStretch(t4.rectTransform, 14f, -86f, 28f);
            }

            if (readyMeetings.Count == 0 && followUpMeetings.Count == 0)
            {
                AddEmptyHint(_meetingsListContainer, "Chưa có lịch hẹn nào. Gửi Proposal ở Tab 3 để khách đồng ý gặp trực tiếp!");
            }

            // Signed Contracts
            ClearChildren(_contractsListContainer);
            if (state.Contracts == null || state.Contracts.Count == 0)
            {
                AddEmptyHint(_contractsListContainer, "Chưa ký hợp đồng nào trong tháng.\nHãy chốt lịch hẹn rồi chạy ra Quán Café Gặp Khách để thuyết trình & ký HĐ!");
            }
            else
            {
                for (int i = state.Contracts.Count - 1; i >= 0; i--)
                {
                    ActiveLedContract c = state.Contracts[i];
                    if (c == null) continue;

                    GameObject row = CreateRoundedPanel($"Contract_{c.Id}", _contractsListContainer, InnerPanelColor);
                    AddLayoutHeight(row, 114f);

                    Text t1 = CreateLabel("T1", row.transform, $"{c.ClientCompany} ({c.ContactName}) • Ngày {c.SignedDay}", 18, TextAnchor.MiddleLeft, TextPrimary);
                    t1.fontStyle = FontStyle.Bold;
                    SetTopStretch(t1.rectTransform, 14f, -8f, 26f);

                    Text t2 = CreateLabel(
                        "T2",
                        row.transform,
                        $"{GetScreenShortName(c.ScreenId)} • {GetDurationShortLabel(c.Duration)} • Giá trị: {SalesPipelineEngine.FormatVnd(c.ContractValueVnd)}",
                        15,
                        TextAnchor.MiddleLeft,
                        TextMuted);
                    SetTopStretch(t2.rectTransform, 14f, -36f, 22f);

                    Text t3 = CreateLabel(
                        "T3",
                        row.transform,
                        $"Hoa hồng 6%: +{SalesPipelineEngine.FormatVnd(c.CommissionVnd)}",
                        17,
                        TextAnchor.MiddleLeft,
                        GoldAccent);
                    t3.fontStyle = FontStyle.Bold;
                    SetTopStretch(t3.rectTransform, 14f, -62f, 24f);

                    bool pendingPhoto = c.NeedsPhotoAcceptance && !c.PhotoAcceptanceDone;
                    Text t4 = CreateLabel(
                        "T4",
                        row.transform,
                        pendingPhoto
                            ? $"CẦN CHỤP NGHIỆM THU: Chạy xe ra màn LED {GetScreenShortName(c.ScreenId)} để chụp gửi Zalo!"
                            : "Đã chụp ảnh nghiệm thu màn LED & gửi Zalo khách hàng ✓",
                        14,
                        TextAnchor.MiddleLeft,
                        pendingPhoto ? WarningAmber : SuccessGreen);
                    SetTopStretch(t4.rectTransform, 14f, -86f, 22f);
                }
            }
        }

        // ------------------------------------------------------------------
        // Button Actions
        // ------------------------------------------------------------------

        private void OnScanLeadsClicked(string channel)
        {
            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (state == null) return;

            SalesLead[] found = state.ResearchIndustryLeads(_selectedIndustry, channel);
            _lastScannedLeads.Clear();
            if (found != null)
            {
                for (int i = 0; i < found.Length; i++)
                {
                    if (found[i] != null)
                    {
                        _lastScannedLeads.Add(found[i]);
                    }
                }
            }

            if (_researchFeedbackText != null)
            {
                string indName = SalesPipelineEngine.GetIndustryNameVi(_selectedIndustry);
                _researchFeedbackText.text = _lastScannedLeads.Count > 0
                    ? $"Đã quét {channel}: tìm thấy {_lastScannedLeads.Count} liên hệ ngành {indName}! Sang Tab 2 để gọi điện."
                    : $"Không tìm thêm được liên hệ mới từ {channel}.";
            }

            RefreshAllViews();
        }

        private void OnCallLeadClicked(string leadId)
        {
            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (state == null) return;

            bool positive = state.CallLead(leadId, out string reply);
            _lastCalledLeadId = leadId;
            _lastCallSucceeded = positive;

            SalesLead lead = FindLeadById(state, leadId);
            string who = lead != null ? $"{lead.ContactName} ({lead.CompanyName} • {lead.PhoneNumber})" : "Khách hàng";

            if (_callBannerTitle != null)
            {
                _callBannerTitle.text = positive
                    ? $"KẾT QUẢ CUỘC GỌI — THÀNH CÔNG! {who}"
                    : $"KẾT QUẢ CUỘC GỌI — BỊ TỪ CHỐI: {who}";
                _callBannerTitle.color = positive ? SuccessGreen : WarningAmber;
            }

            _lastCallReply = string.IsNullOrEmpty(reply)
                ? (positive ? "\"Gửi Zalo/Email cho anh xem trước nhé!\"" : "\"Không có nhu cầu em ơi...\"")
                : $"\"{reply}\"";

            if (positive)
            {
                _selectedProposalLeadId = leadId;
            }

            RefreshAllViews();
        }

        private void OnSendProposalClicked()
        {
            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (state == null || string.IsNullOrEmpty(_selectedProposalLeadId))
            {
                return;
            }

            long recommended = SalesPipelineEngine.CalculateRecommendedTotalVnd(_selectedScreen, _selectedDuration);
            long proposed = (long)Math.Round(recommended * (double)PriceMultipliers[_selectedPricePresetIndex]);

            bool booked = state.SendProposal(_selectedProposalLeadId, _selectedScreen, _selectedDuration, proposed, out string reply);
            _lastProposalBooked = booked;
            _lastProposalReply = booked
                ? $"KHÁCH CHỐT LỊCH HẸN! \"{reply}\"\n→ Rời tầng 18 ra Quán Café Gặp Khách để thuyết trình & ký HĐ (gặp mọi giờ trừ giờ ngủ)!"
                : $"PHẢN HỒI KHÁCH HÀNG: \"{reply}\"\n→ Hãy giảm giá đề xuất hoặc đổi màn LED / thời hạn hợp lý hơn rồi gửi lại.";

            RefreshAllViews();
        }

        // ------------------------------------------------------------------
        // Helper Formatters & UI Factories
        // ------------------------------------------------------------------

        private static SalesLead FindLeadById(GoldmoonGameState state, string id)
        {
            if (state == null || state.Leads == null || string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < state.Leads.Count; i++)
            {
                if (state.Leads[i] != null && state.Leads[i].Id == id)
                {
                    return state.Leads[i];
                }
            }
            return null;
        }

        private static Color GetFitColor(float fit)
        {
            if (fit >= 0.72f) return SuccessGreen;
            if (fit >= 0.50f) return WarningAmber;
            return DangerRed;
        }

        private static string GetFitBadgeText(float fit)
        {
            if (fit >= 0.80f) return "★ Rất tiềm năng DOOH";
            if (fit >= 0.65f) return "★ Phù hợp tốt";
            if (fit >= 0.45f) return "Phù hợp trung bình";
            return "Ít chạy màn LED lớn";
        }

        private static string GetDurationShortLabel(ContractDuration duration)
        {
            switch (duration)
            {
                case ContractDuration.OneMonth: return "1 tháng";
                case ContractDuration.TwoMonths: return "2 tháng (-5%)";
                case ContractDuration.SixMonths: return "6 tháng (-12%)";
                case ContractDuration.OneYear: return "1 năm (-20%)";
                case ContractDuration.TwoYears: return "2 năm (-28%)";
                default: return "1 tháng";
            }
        }

        private static string GetScreenShortName(LedScreenId screenId)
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

        private static string GetLeadStatusVi(SalesLead lead)
        {
            if (lead == null) return string.Empty;
            if (lead.Status == LeadStatus.FollowUpScheduled)
            {
                int maxRounds = Mathf.Max(1, lead.MaxRoundsRequired);
                int roundNum = Mathf.Clamp(lead.MeetingRound, 1, maxRounds);
                return $"Hẹn B{roundNum}/{maxRounds} • N{lead.FollowUpDueDay}";
            }

            return GetLeadStatusVi(lead.Status);
        }

        private static string GetLeadStatusVi(LeadStatus status)
        {
            switch (status)
            {
                case LeadStatus.Discovered: return "Chưa gọi";
                case LeadStatus.CalledRejected: return "Từ chối";
                case LeadStatus.WantsZalo: return "Xin Zalo";
                case LeadStatus.WantsEmail: return "Xin Email";
                case LeadStatus.ProposalSent: return "Đã gửi giá";
                case LeadStatus.MeetingBooked: return "Đã hẹn gặp";
                case LeadStatus.FollowUpScheduled: return "Hẹn gặp lại";
                case LeadStatus.ContractSigned: return "Đã ký HĐ";
                case LeadStatus.Lost: return "Mất khách";
                default: return status.ToString();
            }
        }

        private static Color GetLeadStatusColor(LeadStatus status)
        {
            switch (status)
            {
                case LeadStatus.Discovered: return NeutralBtn;
                case LeadStatus.CalledRejected:
                case LeadStatus.Lost: return new Color(0.55f, 0.22f, 0.24f, 1f);
                case LeadStatus.WantsZalo:
                case LeadStatus.WantsEmail: return CyanAccent;
                case LeadStatus.ProposalSent: return WarningAmber;
                case LeadStatus.MeetingBooked: return new Color(0.52f, 0.34f, 0.86f, 1f);
                case LeadStatus.FollowUpScheduled: return WarningAmber;
                case LeadStatus.ContractSigned: return SuccessGreen;
                default: return NeutralBtn;
            }
        }

        private static string FormatHour(float hours)
        {
            int totalMinutes = Mathf.FloorToInt(hours * 60f);
            int h = ((totalMinutes / 60) % 24 + 24) % 24;
            int m = ((totalMinutes % 60) + 60) % 60;
            return $"{h:00}:{m:00}";
        }

        private void AddEmptyHint(Transform parent, string text)
        {
            GameObject box = CreateRoundedPanel("EmptyHint", parent, InnerPanelColor);
            AddLayoutHeight(box, 96f);
            Text lbl = CreateLabel("HintTxt", box.transform, text, 17, TextAnchor.MiddleCenter, TextMuted);
            StretchFull(lbl.rectTransform, 18f, 12f);
        }

        private Transform CreateScrollList(string name, Transform parent, float left, float bottom, float right, float top)
        {
            GameObject scrollObj = CreateRoundedPanel(name, parent, new Color(0.05f, 0.07f, 0.11f, 0.72f));
            RectTransform scrollRt = scrollObj.GetComponent<RectTransform>();
            scrollRt.anchorMin = Vector2.zero;
            scrollRt.anchorMax = Vector2.one;
            scrollRt.offsetMin = new Vector2(left, bottom);
            scrollRt.offsetMax = new Vector2(-right, -top);

            ScrollRect scroll = scrollObj.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 36f;

            GameObject viewport = CreateUiObject("Viewport", scrollObj.transform);
            RectTransform vpRt = viewport.GetComponent<RectTransform>();
            StretchFull(vpRt, 6f, 6f);
            viewport.AddComponent<RectMask2D>();
            scroll.viewport = vpRt;

            GameObject content = CreateUiObject("Content", viewport.transform);
            RectTransform cRt = content.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(0.5f, 1f);
            cRt.anchoredPosition = Vector2.zero;
            cRt.sizeDelta = Vector2.zero;

            VerticalLayoutGroup vlg = content.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 8f;
            vlg.padding = new RectOffset(4, 4, 4, 4);
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            ContentSizeFitter fitter = content.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.content = cRt;
            return content.transform;
        }

        private static void AddLayoutHeight(GameObject go, float height)
        {
            LayoutElement le = go.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;
        }

        private static void ClearChildren(Transform parent)
        {
            if (parent == null) return;
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Destroy(parent.GetChild(i).gameObject);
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
            cb.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.45f);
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
    }
}
