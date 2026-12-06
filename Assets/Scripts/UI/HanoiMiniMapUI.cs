using System.Collections.Generic;
using PRJ3.Player;
using PRJ3.Simulator;
using UnityEngine;
using UnityEngine.UI;

namespace PRJ3.UI
{
    /// <summary>
    /// Sleek, lightweight, zero-extra-camera 2D Vector uGUI Mini-Map for West Hanoi.
    /// Renders a player-centered North-Up clipped (<see cref="RectMask2D"/>) vector road map covering
    /// Lê Quang Đạo, Mễ Trì / Đình Thôn, Phạm Hùng &amp; Phạm Văn Đồng (with Vành Đai 3 elevated strip),
    /// Hồ Tùng Mậu / Xuân Thủy (Mai Dịch), Dương Đình Nghệ, and Hoàng Quốc Việt, plus landmark icons,
    /// rotating player chevron, Linh dot, Co-op teammate dots, edge-clamped pulsing Gold Objective beacon,
    /// North badge, and +/- zoom controls.
    /// Automatically shifts cleanly below the Co-op drawer when expanded so it never overlaps Co-op UI or Virtual Joystick.
    /// </summary>
    [DefaultExecutionOrder(70)]
    public class HanoiMiniMapUI : MonoBehaviour
    {
        public static HanoiMiniMapUI Instance { get; private set; }

        public RectTransform RootRect => _cardRect;
        public float ZoomPixelsPerMeter => ZoomPresets[_zoomIndex];

        private const float CardSize = 178f;
        private const float BorderThickness = 4f;
        private const float ViewportSize = CardSize - BorderThickness * 2f; // 170x170
        private const float ViewportHalf = ViewportSize * 0.5f;
        private const float EdgeClampHalf = ViewportHalf - 11f;

        private const float LeftEdgeX = 18f;
        private const float CollapsedTopY = -72f;   // Directly beneath GameHudBuilder's CoopHeader (-18..-66)
        private const float ExpandedTopY = -286f;   // Cleanly beneath CoopBody (-72..-278), well above VirtualJoystick

        // 3 crisp zoom presets (pixels per world meter)
        private static readonly float[] ZoomPresets = { 0.26f, 0.40f, 0.60f };

        // Palette aligned with SimulatorHudOverlay & Goldmoon OS
        private static readonly Color CardBorderColor = new Color(0.24f, 0.44f, 0.66f, 0.88f);
        private static readonly Color MapBgColor = new Color(0.05f, 0.08f, 0.13f, 0.92f);
        private static readonly Color ParkPatchColor = new Color(0.09f, 0.20f, 0.17f, 0.82f);
        private static readonly Color AlleyRoadColor = new Color(0.28f, 0.35f, 0.45f, 0.95f);
        private static readonly Color SecondaryRoadColor = new Color(0.32f, 0.38f, 0.48f, 0.95f);
        private static readonly Color MainAvenueColor = new Color(0.46f, 0.54f, 0.66f, 0.98f);
        private static readonly Color RingRoad3Color = new Color(0.32f, 0.70f, 0.96f, 0.92f);
        private static readonly Color MedianGreenColor = new Color(0.16f, 0.48f, 0.34f, 0.90f);
        private static readonly Color PlayerArrowColor = new Color(1.00f, 0.90f, 0.40f, 1f);
        private static readonly Color GoldObjectiveColor = new Color(1.00f, 0.78f, 0.16f, 1f);
        private static readonly Color LinhPinkColor = new Color(0.96f, 0.44f, 0.62f, 1f);
        private static readonly Color HomeGreenColor = new Color(0.22f, 0.84f, 0.48f, 1f);
        private static readonly Color StadiumCyanColor = new Color(0.84f, 0.96f, 1.00f, 1f);
        private static readonly Color Landmark72SkyColor = new Color(0.34f, 0.78f, 1.00f, 1f);
        private static readonly Color Tower789GoldColor = new Color(0.98f, 0.76f, 0.20f, 1f);
        private static readonly Color CafeAmberColor = new Color(0.96f, 0.60f, 0.18f, 1f);
        private static readonly Color LedCyanColor = new Color(0.18f, 0.92f, 0.98f, 1f);
        private static readonly Color GasOrangeColor = new Color(1.00f, 0.52f, 0.10f, 1f);
        private static readonly Color PhoRedColor = new Color(0.96f, 0.32f, 0.24f, 1f);
        private static readonly Color ShopTealColor = new Color(0.24f, 0.88f, 0.74f, 1f);
        private static readonly Color GymLimeColor = new Color(0.56f, 0.94f, 0.24f, 1f);
        private static readonly Color PoliceBlueColor = new Color(0.14f, 0.50f, 1.00f, 1f);
        private static readonly Color PoliceRedColor = new Color(0.96f, 0.20f, 0.22f, 1f);
        private static readonly Color Floor4BadgeColor = new Color(0.14f, 0.54f, 0.34f, 0.94f);
        private static readonly Color BasementB1BadgeColor = new Color(0.64f, 0.42f, 0.14f, 0.94f);
        private static readonly Color Floor18BadgeColor = new Color(0.10f, 0.46f, 0.70f, 0.94f);
        private static readonly Color BadgeBgColor = new Color(0.07f, 0.10f, 0.17f, 0.88f);
        private static readonly Color TextLightColor = new Color(0.94f, 0.96f, 1.00f, 1f);

        private static readonly Color[] TeammateColors =
        {
            new Color(0.22f, 0.88f, 0.96f, 1f), // Cyan teammate
            new Color(0.98f, 0.58f, 0.20f, 1f), // Orange teammate
            new Color(0.56f, 0.92f, 0.46f, 1f), // Lime teammate
            new Color(0.86f, 0.56f, 0.98f, 1f)  // Violet teammate
        };

        private struct RoadSegmentEntry
        {
            public RectTransform Rect;
            public Vector2 MidWorld;
            public float LengthWorld;
            public float WidthWorld;
            public float MinPixelWidth;
            public float AngleDeg;
        }

        private struct ParkPatchEntry
        {
            public RectTransform Rect;
            public Vector2 CenterWorld;
            public Vector2 SizeWorld;
        }

        private struct LandmarkEntry
        {
            public RectTransform Rect;
            public Vector2 WorldPos;
        }

        private bool _initialized;
        private bool _externalVisible = true;
        private int _zoomIndex = 1; // Default 0.40 px/m (~425m across — crisp while riding at 65 km/h!)

        private Font _font;
        private Sprite _roundedSprite;
        private Sprite _circleSprite;
        private Sprite _chevronSprite;
        private Texture2D _circleTex;
        private Texture2D _chevronTex;
        private Texture2D _ownedRoundedTex;

        private RectTransform _cardRect;
        private Image _cardBorderImg;
        private CanvasGroup _cardCanvasGroup;
        private RectTransform _mapContentRect;
        private RectTransform _playerArrowRect;
        private RectTransform _linhDotRect;
        private RectTransform _objectiveRootRect;
        private RectTransform _objectiveRingRect;
        private RectTransform _objectiveArrowRect;
        private Image _objectiveDotImg;
        private Image _objectiveRingImg;
        private GameObject _floor18BadgeObj;
        private Image _floor18BadgeImg;
        private Text _floor18BadgeText;
        private Text _zoomScaleText;

        private readonly List<RoadSegmentEntry> _roads = new List<RoadSegmentEntry>(26);
        private readonly List<ParkPatchEntry> _parks = new List<ParkPatchEntry>(8);
        private readonly List<LandmarkEntry> _landmarks = new List<LandmarkEntry>(24);
        private readonly List<RectTransform> _teammateDots = new List<RectTransform>(4);
        private readonly List<Image> _teammateImgs = new List<Image>(4);

        private Transform _cachedCoopBody;
        private float _nextCoopLookupTime;
        private bool _coopExpandedDetected;
        private bool _hasSnappedInitialCoopY;
        private float _currentTopY = CollapsedTopY;

        private NetworkPlayerController[] _cachedPlayers;
        private float _nextPlayerScanTime;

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
        }

        private void OnDestroy()
        {
            if (_circleTex != null) Destroy(_circleTex);
            if (_chevronTex != null) Destroy(_chevronTex);
            if (_ownedRoundedTex != null) Destroy(_ownedRoundedTex);
            _circleTex = null;
            _chevronTex = null;
            _ownedRoundedTex = null;

            if (Instance == this)
            {
                Instance = null;
            }
        }

        /// <summary>
        /// Builds the complete 2D Vector West Hanoi Mini-Map hierarchy inside <paramref name="parentSafeArea"/>.
        /// Safe to call once from <see cref="SimulatorHudOverlay"/>.
        /// </summary>
        public void Initialize(Transform parentSafeArea, Font font = null, Sprite roundedSprite = null)
        {
            if (_initialized)
            {
                return;
            }

            _initialized = true;
            _font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _roundedSprite = roundedSprite != null ? roundedSprite : CreateRoundedRectSprite(64, 12, out _ownedRoundedTex);
            _circleSprite = CreateCircleSprite(32, out _circleTex);
            _chevronSprite = CreateChevronSprite(40, out _chevronTex);

            if (parentSafeArea != null && transform.parent != parentSafeArea)
            {
                transform.SetParent(parentSafeArea, false);
            }

            BuildMiniMapUi();
            ApplyZoomLayout();
        }

        public void ZoomIn()
        {
            if (_zoomIndex < ZoomPresets.Length - 1)
            {
                _zoomIndex++;
                ApplyZoomLayout();
            }
        }

        public void ZoomOut()
        {
            if (_zoomIndex > 0)
            {
                _zoomIndex--;
                ApplyZoomLayout();
            }
        }

        public void SetVisible(bool visible)
        {
            _externalVisible = visible;
            if (_cardRect != null && _cardRect.gameObject.activeSelf != visible)
            {
                _cardRect.gameObject.SetActive(visible);
            }
        }

        public void SetCoopDrawerExpanded(bool expanded)
        {
            _coopExpandedDetected = expanded;
        }

        private void LateUpdate()
        {
            if (!_initialized || _cardRect == null)
            {
                return;
            }

            // Automatically hide when full-screen overlays / photo viewfinder / service modals are active
            bool laptopOpen = GoldmoonLaptopUI.Instance != null && GoldmoonLaptopUI.Instance.IsOpen;
            bool photoActive = LedPhotoCaptureController.Instance != null && LedPhotoCaptureController.Instance.IsCameraModeActive;
            bool hudFullModal = SimulatorHudOverlay.Instance != null && SimulatorHudOverlay.Instance.IsFullHudModalOpen;
            bool shopOrOpeningModal = ShopAndServiceModalsUI.Instance != null && ShopAndServiceModalsUI.Instance.IsBlockingModalOpen;
            bool shouldShow = _externalVisible && !laptopOpen && !photoActive && !hudFullModal && !shopOrOpeningModal;

            if (_cardRect.gameObject.activeSelf != shouldShow)
            {
                _cardRect.gameObject.SetActive(shouldShow);
            }

            if (!shouldShow)
            {
                return;
            }

            UpdateCoopOffsetPosition();
            UpdateMapMarkers();
        }

        // ------------------------------------------------------------------
        // UI Construction
        // ------------------------------------------------------------------

        private void BuildMiniMapUi()
        {
            // Outer rounded card with crisp border
            GameObject cardObj = CreateUiObject("HanoiMiniMapCard", transform);
            _cardRect = cardObj.GetComponent<RectTransform>();
            _cardRect.anchorMin = new Vector2(0f, 1f);
            _cardRect.anchorMax = new Vector2(0f, 1f);
            _cardRect.pivot = new Vector2(0f, 1f);
            _cardRect.anchoredPosition = new Vector2(LeftEdgeX, CollapsedTopY);
            _cardRect.sizeDelta = new Vector2(CardSize, CardSize);
            _cardCanvasGroup = cardObj.AddComponent<CanvasGroup>();

            _cardBorderImg = cardObj.AddComponent<Image>();
            _cardBorderImg.sprite = _roundedSprite;
            _cardBorderImg.type = Image.Type.Sliced;
            _cardBorderImg.color = CardBorderColor;
            _cardBorderImg.raycastTarget = false;

            // Clipped inner viewport with RectMask2D
            GameObject viewportObj = CreateUiObject("MapViewport", cardObj.transform);
            RectTransform vpRt = viewportObj.GetComponent<RectTransform>();
            vpRt.anchorMin = Vector2.zero;
            vpRt.anchorMax = Vector2.one;
            vpRt.offsetMin = new Vector2(BorderThickness, BorderThickness);
            vpRt.offsetMax = new Vector2(-BorderThickness, -BorderThickness);

            Image vpBg = viewportObj.AddComponent<Image>();
            vpBg.sprite = _roundedSprite;
            vpBg.type = Image.Type.Sliced;
            vpBg.color = MapBgColor;
            vpBg.raycastTarget = false;
            viewportObj.AddComponent<RectMask2D>();

            // Subtle radar crosshairs inside background
            CreateStaticLine("GridH", viewportObj.transform, Vector2.zero, new Vector2(ViewportSize, 1f), new Color(1f, 1f, 1f, 0.05f));
            CreateStaticLine("GridV", viewportObj.transform, Vector2.zero, new Vector2(1f, ViewportSize), new Color(1f, 1f, 1f, 0.05f));

            // Scrolling world container (anchored at viewport center, translated by -playerPos * scale)
            GameObject contentObj = CreateUiObject("MapWorldContent", viewportObj.transform);
            _mapContentRect = contentObj.GetComponent<RectTransform>();
            _mapContentRect.anchorMin = new Vector2(0.5f, 0.5f);
            _mapContentRect.anchorMax = new Vector2(0.5f, 0.5f);
            _mapContentRect.pivot = new Vector2(0.5f, 0.5f);
            _mapContentRect.anchoredPosition = Vector2.zero;
            _mapContentRect.sizeDelta = Vector2.zero;

            // 1. Subtle park & stadium green patches
            BuildParkPatches(_mapContentRect);

            // 2. Exact scaled West Hanoi road polylines
            BuildWestHanoiRoads(_mapContentRect);

            // 3. Landmark icons & tiny crisp labels
            BuildWestHanoiLandmarks(_mapContentRect);

            // 4. Dynamic overlay layer (above roads & landmarks, still inside RectMask2D)
            GameObject dynamicLayer = CreateUiObject("DynamicMarkers", viewportObj.transform);
            StretchFull(dynamicLayer.GetComponent<RectTransform>());

            // Linh pink dot
            _linhDotRect = CreateMarkerDot("LinhDot", dynamicLayer.transform, 10f, LinhPinkColor, Color.white);
            _linhDotRect.gameObject.SetActive(false);

            // Pooled Co-op teammate dots (up to 4)
            for (int i = 0; i < 4; i++)
            {
                RectTransform dot = CreateMarkerDot($"TeammateDot_{i}", dynamicLayer.transform, 9f, TeammateColors[i], Color.white);
                dot.gameObject.SetActive(false);
                _teammateDots.Add(dot);
                Image innerImg = dot.Find("Core")?.GetComponent<Image>();
                _teammateImgs.Add(innerImg);
            }

            // Pulsing Gold Objective beacon dot + outer halo ring (clamps cleanly to minimap edge!)
            GameObject objRoot = CreateUiObject("ObjectiveBeacon", dynamicLayer.transform);
            _objectiveRootRect = objRoot.GetComponent<RectTransform>();
            _objectiveRootRect.anchorMin = new Vector2(0.5f, 0.5f);
            _objectiveRootRect.anchorMax = new Vector2(0.5f, 0.5f);
            _objectiveRootRect.sizeDelta = new Vector2(18f, 18f);

            GameObject objRing = CreateUiObject("Ring", objRoot.transform);
            _objectiveRingRect = objRing.GetComponent<RectTransform>();
            _objectiveRingRect.anchorMin = new Vector2(0.5f, 0.5f);
            _objectiveRingRect.anchorMax = new Vector2(0.5f, 0.5f);
            _objectiveRingRect.sizeDelta = new Vector2(18f, 18f);
            _objectiveRingImg = objRing.AddComponent<Image>();
            _objectiveRingImg.sprite = _circleSprite;
            _objectiveRingImg.color = new Color(GoldObjectiveColor.r, GoldObjectiveColor.g, GoldObjectiveColor.b, 0.42f);
            _objectiveRingImg.raycastTarget = false;

            GameObject objCore = CreateUiObject("Core", objRoot.transform);
            RectTransform coreRt = objCore.GetComponent<RectTransform>();
            coreRt.anchorMin = new Vector2(0.5f, 0.5f);
            coreRt.anchorMax = new Vector2(0.5f, 0.5f);
            coreRt.sizeDelta = new Vector2(10f, 10f);
            _objectiveDotImg = objCore.AddComponent<Image>();
            _objectiveDotImg.sprite = _circleSprite;
            _objectiveDotImg.color = GoldObjectiveColor;
            _objectiveDotImg.raycastTarget = false;

            GameObject objArrow = CreateUiObject("EdgePointer", objRoot.transform);
            _objectiveArrowRect = objArrow.GetComponent<RectTransform>();
            _objectiveArrowRect.anchorMin = new Vector2(0.5f, 0.5f);
            _objectiveArrowRect.anchorMax = new Vector2(0.5f, 0.5f);
            _objectiveArrowRect.sizeDelta = new Vector2(14f, 14f);
            Image arrowImg = objArrow.AddComponent<Image>();
            arrowImg.sprite = _chevronSprite;
            arrowImg.color = GoldObjectiveColor;
            arrowImg.raycastTarget = false;
            objArrow.SetActive(false);

            // Player rotating white/gold chevron fixed cleanly at viewport center
            GameObject playerObj = CreateUiObject("PlayerArrow", dynamicLayer.transform);
            _playerArrowRect = playerObj.GetComponent<RectTransform>();
            _playerArrowRect.anchorMin = new Vector2(0.5f, 0.5f);
            _playerArrowRect.anchorMax = new Vector2(0.5f, 0.5f);
            _playerArrowRect.anchoredPosition = Vector2.zero;
            _playerArrowRect.sizeDelta = new Vector2(18f, 18f);

            Image playerImg = playerObj.AddComponent<Image>();
            playerImg.sprite = _chevronSprite;
            playerImg.color = PlayerArrowColor;
            playerImg.raycastTarget = false;

            // 5. Chrome overlays on top of viewport (North badge, Floor 18 badge, Zoom +/- buttons)
            BuildOverlayControls(cardObj.transform);
        }

        private void BuildParkPatches(Transform parent)
        {
            // Matching HanoiGoldmoonWorldBuilder urban park coordinates
            AddParkPatch(parent, "Park_MyDinh", new Vector2(-220f, 15f), new Vector2(110f, 130f));
            AddParkPatch(parent, "Park_PhuDoWest", new Vector2(-248f, -112f), new Vector2(56f, 68f));
            AddParkPatch(parent, "Park_MeTriSouth", new Vector2(-82f, -80f), new Vector2(92f, 68f));
            AddParkPatch(parent, "Park_MyDinhMid", new Vector2(-96f, 52f), new Vector2(68f, 76f));
            AddParkPatch(parent, "Park_CauGiayWest", new Vector2(-92f, 185f), new Vector2(64f, 62f));
            AddParkPatch(parent, "Park_DDN", new Vector2(118f, 118f), new Vector2(64f, 76f));
            AddParkPatch(parent, "Park_NghiaDoHQV", new Vector2(120f, 412f), new Vector2(140f, 38f));
        }

        private void BuildWestHanoiRoads(Transform parent)
        {
            // 1. Deep winding Ngõ 147 Phú Đô -> Phố Phú Đô -> Cổng Làng Phú Đô -> Đường Lê Quang Đạo
            AddRoadSegment(parent, "Road_Ngo147_HomeSpur", new Vector2(-242f, -182f), new Vector2(-242f, -168f), 7.5f, 2.8f, AlleyRoadColor);
            AddRoadSegment(parent, "Road_Ngo147_East", new Vector2(-242f, -168f), new Vector2(-202f, -168f), 7.5f, 2.8f, AlleyRoadColor);
            AddRoadSegment(parent, "Road_Ngo147_North", new Vector2(-202f, -168f), new Vector2(-202f, -135f), 7.5f, 2.8f, AlleyRoadColor);
            AddRoadSegment(parent, "Road_PhoPhuDo_East", new Vector2(-202f, -135f), new Vector2(-150f, -135f), 9.5f, 3.2f, SecondaryRoadColor);
            AddRoadSegment(parent, "Road_PhoPhuDo_North", new Vector2(-150f, -135f), new Vector2(-150f, -96f), 10.5f, 3.5f, SecondaryRoadColor);
            AddRoadSegment(parent, "Road_CongLangPhuDo", new Vector2(-150f, -96f), new Vector2(-150f, -58f), 12.5f, 4.0f, SecondaryRoadColor);
            AddRoadSegment(parent, "Road_LeQuangDao", new Vector2(-150f, -58f), new Vector2(-150f, 92f), 17f, 5.0f, MainAvenueColor);

            // 2. Đường Mễ Trì / Phố Đình Thôn / Dương Đình Nghệ (E-W at Z = -15)
            AddRoadSegment(parent, "Road_MeTri_DinhThon", new Vector2(-158.5f, -15f), new Vector2(92.5f, -15f), 17f, 5.0f, MainAvenueColor);

            // 3. Dương Đình Nghệ / Client Café Feeder Loop (East of Phạm Hùng)
            AddRoadSegment(parent, "Road_CafeEW", new Vector2(4f, 78f), new Vector2(92f, 78f), 11f, 3.5f, SecondaryRoadColor);
            AddRoadSegment(parent, "Road_DDN_NS", new Vector2(86f, -20f), new Vector2(86f, 84f), 11f, 3.5f, SecondaryRoadColor);

            // 4. Hồ Tùng Mậu / Xuân Thủy cross-avenue at Cầu vượt Mai Dịch (Z = +245)
            AddRoadSegment(parent, "Road_MaiDichEW", new Vector2(-115f, 245f), new Vector2(125f, 245f), 18f, 5.0f, MainAvenueColor);

            // 5. Đường Hoàng Quốc Việt (Z = +365, X = 0..+205) + green central median strip
            AddRoadSegment(parent, "Road_HoangQuocViet", new Vector2(0f, 365f), new Vector2(205f, 365f), 19f, 5.5f, MainAvenueColor);
            AddRoadSegment(parent, "Median_HQV", new Vector2(22f, 365f), new Vector2(198f, 365f), 3.2f, 1.4f, MedianGreenColor);

            // 6. Trục Phạm Hùng & Phạm Văn Đồng (Dual Carriageway at X = -10.5 and X = +10.5, Z = -85..+415)
            AddRoadSegment(parent, "Road_PhamHung_SB", new Vector2(-10.5f, -85f), new Vector2(-10.5f, 415f), 9.5f, 3.5f, MainAvenueColor);
            AddRoadSegment(parent, "Road_PhamHung_NB", new Vector2(10.5f, -85f), new Vector2(10.5f, 415f), 9.5f, 3.5f, MainAvenueColor);

            // 7. Highlighted Đường Vành Đai 3 trên cao central elevated express strip (X = 0, Z = -85..+415)
            AddRoadSegment(parent, "Road_VanhDai3_Strip", new Vector2(0f, -85f), new Vector2(0f, 415f), 6.2f, 2.4f, RingRoad3Color);
        }

        private void BuildWestHanoiLandmarks(Transform parent)
        {
            // Primary landmarks with color-coded icons & crisp tiny labels
            AddLandmark(parent, "LM_PhuDoHome", new Vector2(-242f, -182f), "Nhà", HomeGreenColor, 9f, isOval: false, isSquare: true, labelOffsetY: -10f);
            AddLandmark(parent, "LM_CongLangPhuDo", new Vector2(-150f, -96f), "Cổng Làng", Tower789GoldColor, 6.5f, isOval: false, isSquare: true, labelOffsetY: -10f);
            AddLandmark(parent, "LM_MyDinh", new Vector2(-215f, 15f), "Mỹ Đình", StadiumCyanColor, 14f, isOval: true, isSquare: false, labelOffsetY: -12f);
            AddLandmark(parent, "LM_DinhThon", new Vector2(-65f, -2f), "Đình Thôn", LinhPinkColor, 8.5f, isOval: false, isSquare: false, labelOffsetY: 10f);
            AddLandmark(parent, "LM_Landmark72", new Vector2(48f, -34f), "LM72", Landmark72SkyColor, 9.5f, isOval: false, isSquare: true, labelOffsetY: -10f);
            AddLandmark(parent, "LM_Tower789", new Vector2(135f, 332f), "789", Tower789GoldColor, 10f, isOval: false, isSquare: true, labelOffsetY: -10f);
            AddLandmark(parent, "LM_ClientCafe", new Vector2(62f, 82f), "Café", CafeAmberColor, 8.5f, isOval: false, isSquare: false, labelOffsetY: 10f);

            // 4 Goldmoon DOOH LED Billboard micro-dots
            AddLandmark(parent, "LED_HQV", new Vector2(22.5f, 381f), "LED", LedCyanColor, 5.5f, isOval: false, isSquare: false, labelOffsetY: 8f, microLabel: true);
            AddLandmark(parent, "LED_SmartCity", new Vector2(-125f, 42f), "LED", LedCyanColor, 5.5f, isOval: false, isSquare: false, labelOffsetY: 8f, microLabel: true);
            AddLandmark(parent, "LED_RoyalCity", new Vector2(80f, 264f), "LED", LedCyanColor, 5.5f, isOval: false, isSquare: false, labelOffsetY: 8f, microLabel: true);
            AddLandmark(parent, "LED_OceanPark", new Vector2(29f, 146f), "LED", LedCyanColor, 5.5f, isOval: false, isSquare: false, labelOffsetY: 8f, microLabel: true);

            // Essential Hanoi Service Stations: Phú Đô Gym + Gas Station (Lê Quang Đạo) + Phở & Tạp hóa near Tower 789
            AddLandmark(parent, "SVC_PhuDoGym", new Vector2(-127f, -116f), "Gym", GymLimeColor, 8.5f, isOval: false, isSquare: true, labelOffsetY: -11f);
            AddLandmark(parent, "SVC_GasStation", new Vector2(-131f, -56f), "Xăng", GasOrangeColor, 8.5f, isOval: false, isSquare: true, labelOffsetY: 10f);
            AddLandmark(parent, "SVC_Pho789", new Vector2(106f, 351f), "Phở", PhoRedColor, 7.5f, isOval: false, isSquare: false, labelOffsetY: 10f);
            AddLandmark(parent, "SVC_Shop789", new Vector2(164f, 351f), "Tạp hóa", ShopTealColor, 7.5f, isOval: false, isSquare: true, labelOffsetY: 10f);

            // 3 Chốt CSGT (blue-red police shield dots along Phạm Hùng / Mai Dịch / PVĐ–Hoàng Quốc Việt)
            AddPoliceCheckpointMarker(parent, "CSGT_MeTri", new Vector2(0f, -15f));
            AddPoliceCheckpointMarker(parent, "CSGT_MaiDich", new Vector2(0f, 245f));
            AddPoliceCheckpointMarker(parent, "CSGT_HQV", new Vector2(0f, 365f));
        }

        private void BuildOverlayControls(Transform cardTransform)
        {
            // Top-Right crisp North badge ("N")
            GameObject northObj = CreateRoundedPanel("NorthBadge", cardTransform, BadgeBgColor);
            RectTransform nRt = northObj.GetComponent<RectTransform>();
            nRt.anchorMin = new Vector2(1f, 1f);
            nRt.anchorMax = new Vector2(1f, 1f);
            nRt.pivot = new Vector2(1f, 1f);
            nRt.anchoredPosition = new Vector2(-8f, -8f);
            nRt.sizeDelta = new Vector2(22f, 22f);
            northObj.GetComponent<Image>().raycastTarget = false;

            Text nLabel = CreateLabel("NorthTxt", northObj.transform, "N", 12, TextAnchor.MiddleCenter, new Color(1f, 0.42f, 0.36f, 1f));
            nLabel.fontStyle = FontStyle.Bold;
            StretchFull(nLabel.rectTransform);
            nLabel.raycastTarget = false;

            // Top-Left subtle map title pill
            GameObject titlePill = CreateRoundedPanel("MapTitlePill", cardTransform, BadgeBgColor);
            RectTransform tRt = titlePill.GetComponent<RectTransform>();
            tRt.anchorMin = new Vector2(0f, 1f);
            tRt.anchorMax = new Vector2(0f, 1f);
            tRt.pivot = new Vector2(0f, 1f);
            tRt.anchoredPosition = new Vector2(8f, -8f);
            tRt.sizeDelta = new Vector2(74f, 20f);
            titlePill.GetComponent<Image>().raycastTarget = false;

            _zoomScaleText = CreateLabel("TitleTxt", titlePill.transform, "Tây Hà Nội", 10, TextAnchor.MiddleCenter, new Color(0.80f, 0.88f, 0.96f, 1f));
            _zoomScaleText.fontStyle = FontStyle.Bold;
            StretchFull(_zoomScaleText.rectTransform, 2f, 0f);
            _zoomScaleText.raycastTarget = false;

            // Bottom-Left Multi-Floor Context Pill (TẦNG 4 • NGÕ 147 / HẦM B1 • 789 / TẦNG 18 • 789)
            _floor18BadgeObj = CreateRoundedPanel("FloorContextBadge", cardTransform, Floor18BadgeColor);
            _floor18BadgeImg = _floor18BadgeObj.GetComponent<Image>();
            _floor18BadgeImg.raycastTarget = false;
            RectTransform f18Rt = _floor18BadgeObj.GetComponent<RectTransform>();
            f18Rt.anchorMin = new Vector2(0f, 0f);
            f18Rt.anchorMax = new Vector2(0f, 0f);
            f18Rt.pivot = new Vector2(0f, 0f);
            f18Rt.anchoredPosition = new Vector2(8f, 8f);
            f18Rt.sizeDelta = new Vector2(108f, 20f);

            _floor18BadgeText = CreateLabel("ContextTxt", _floor18BadgeObj.transform, "TẦNG 4 • NGÕ 147", 10, TextAnchor.MiddleCenter, TextLightColor);
            _floor18BadgeText.fontStyle = FontStyle.Bold;
            _floor18BadgeText.resizeTextForBestFit = true;
            _floor18BadgeText.resizeTextMinSize = 8;
            _floor18BadgeText.resizeTextMaxSize = 10;
            StretchFull(_floor18BadgeText.rectTransform, 4f, 0f);
            _floor18BadgeText.raycastTarget = false;
            _floor18BadgeObj.SetActive(false);

            // Bottom-Right Zoom + / - buttons
            Button zoomOutBtn = CreateMiniButton("ZoomOutBtn", cardTransform, "-", new Vector2(-34f, 8f), ZoomOut);
            Button zoomInBtn = CreateMiniButton("ZoomInBtn", cardTransform, "+", new Vector2(-8f, 8f), ZoomIn);
            _ = zoomOutBtn;
            _ = zoomInBtn;
        }

        private Button CreateMiniButton(string name, Transform parent, string caption, Vector2 bottomRightOffset, UnityEngine.Events.UnityAction onClick)
        {
            GameObject go = CreateRoundedPanel(name, parent, BadgeBgColor);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = bottomRightOffset;
            rt.sizeDelta = new Vector2(22f, 22f);

            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = go.GetComponent<Image>();
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.25f, 1.35f, 1.45f, 1f);
            cb.pressedColor = new Color(0.80f, 0.85f, 0.90f, 1f);
            btn.colors = cb;
            btn.onClick.AddListener(onClick);

            Text lbl = CreateLabel("Lbl", go.transform, caption, 15, TextAnchor.MiddleCenter, TextLightColor);
            lbl.fontStyle = FontStyle.Bold;
            StretchFull(lbl.rectTransform);
            lbl.raycastTarget = false;
            return btn;
        }

        private void AddParkPatch(Transform parent, string name, Vector2 centerWorld, Vector2 sizeWorld)
        {
            GameObject go = CreateUiObject(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);

            Image img = go.AddComponent<Image>();
            img.color = ParkPatchColor;
            img.raycastTarget = false;

            _parks.Add(new ParkPatchEntry
            {
                Rect = rt,
                CenterWorld = centerWorld,
                SizeWorld = sizeWorld
            });
        }

        private void AddRoadSegment(Transform parent, string name, Vector2 startWorld, Vector2 endWorld, float widthWorld, float minPixelWidth, Color color)
        {
            GameObject go = CreateUiObject(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);

            Image img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;

            Vector2 delta = endWorld - startWorld;
            float angleDeg = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;

            _roads.Add(new RoadSegmentEntry
            {
                Rect = rt,
                MidWorld = (startWorld + endWorld) * 0.5f,
                LengthWorld = delta.magnitude,
                WidthWorld = widthWorld,
                MinPixelWidth = minPixelWidth,
                AngleDeg = angleDeg
            });
        }

        private void AddLandmark(
            Transform parent,
            string name,
            Vector2 worldPos,
            string labelText,
            Color iconColor,
            float iconSize,
            bool isOval,
            bool isSquare,
            float labelOffsetY,
            bool microLabel = false)
        {
            GameObject root = CreateUiObject(name, parent);
            RectTransform rt = root.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(iconSize, iconSize);

            GameObject iconObj = CreateUiObject("Icon", root.transform);
            RectTransform iconRt = iconObj.GetComponent<RectTransform>();
            iconRt.anchorMin = new Vector2(0.5f, 0.5f);
            iconRt.anchorMax = new Vector2(0.5f, 0.5f);
            iconRt.sizeDelta = isOval ? new Vector2(iconSize * 1.15f, iconSize * 1.48f) : new Vector2(iconSize, iconSize);

            Image iconImg = iconObj.AddComponent<Image>();
            iconImg.sprite = isSquare ? _roundedSprite : _circleSprite;
            iconImg.type = isSquare ? Image.Type.Sliced : Image.Type.Simple;
            iconImg.color = iconColor;
            iconImg.raycastTarget = false;

            if (isOval)
            {
                // Hollow dark inner oval so Mỹ Đình Stadium reads unmistakably as a stadium!
                GameObject inner = CreateUiObject("StadiumPitch", iconObj.transform);
                RectTransform inRt = inner.GetComponent<RectTransform>();
                inRt.anchorMin = new Vector2(0.5f, 0.5f);
                inRt.anchorMax = new Vector2(0.5f, 0.5f);
                inRt.sizeDelta = new Vector2(iconSize * 0.65f, iconSize * 0.96f);
                Image inImg = inner.AddComponent<Image>();
                inImg.sprite = _circleSprite;
                inImg.color = new Color(0.12f, 0.36f, 0.24f, 1f);
                inImg.raycastTarget = false;
            }

            if (!string.IsNullOrEmpty(labelText))
            {
                Text lbl = CreateLabel("Label", root.transform, labelText, microLabel ? 8 : 10, TextAnchor.MiddleCenter, microLabel ? LedCyanColor : TextLightColor);
                lbl.fontStyle = FontStyle.Bold;
                lbl.horizontalOverflow = HorizontalWrapMode.Overflow;
                lbl.verticalOverflow = VerticalWrapMode.Overflow;
                lbl.raycastTarget = false;

                RectTransform lRt = lbl.rectTransform;
                lRt.anchorMin = new Vector2(0.5f, 0.5f);
                lRt.anchorMax = new Vector2(0.5f, 0.5f);
                lRt.anchoredPosition = new Vector2(0f, labelOffsetY);
                lRt.sizeDelta = new Vector2(68f, 14f);

                Outline outline = lbl.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(0.02f, 0.04f, 0.08f, 0.95f);
                outline.effectDistance = new Vector2(1f, -1f);
            }

            _landmarks.Add(new LandmarkEntry
            {
                Rect = rt,
                WorldPos = worldPos
            });
        }

        private void AddPoliceCheckpointMarker(Transform parent, string name, Vector2 worldPos)
        {
            GameObject root = CreateUiObject(name, parent);
            RectTransform rt = root.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(10f, 10f);

            // Distinctive tiny blue-red police shield badge
            GameObject blueOuter = CreateUiObject("BlueShield", root.transform);
            RectTransform boRt = blueOuter.GetComponent<RectTransform>();
            boRt.anchorMin = new Vector2(0.5f, 0.5f);
            boRt.anchorMax = new Vector2(0.5f, 0.5f);
            boRt.sizeDelta = new Vector2(9.5f, 9.5f);
            Image boImg = blueOuter.AddComponent<Image>();
            boImg.sprite = _circleSprite;
            boImg.color = PoliceBlueColor;
            boImg.raycastTarget = false;

            GameObject redCore = CreateUiObject("RedLight", root.transform);
            RectTransform rcRt = redCore.GetComponent<RectTransform>();
            rcRt.anchorMin = new Vector2(0.5f, 0.5f);
            rcRt.anchorMax = new Vector2(0.5f, 0.5f);
            rcRt.sizeDelta = new Vector2(4.8f, 4.8f);
            Image rcImg = redCore.AddComponent<Image>();
            rcImg.sprite = _circleSprite;
            rcImg.color = PoliceRedColor;
            rcImg.raycastTarget = false;

            Text lbl = CreateLabel("Label", root.transform, "CSGT", 8, TextAnchor.MiddleCenter, new Color(0.76f, 0.88f, 1f, 1f));
            lbl.fontStyle = FontStyle.Bold;
            lbl.horizontalOverflow = HorizontalWrapMode.Overflow;
            lbl.verticalOverflow = VerticalWrapMode.Overflow;
            lbl.raycastTarget = false;

            RectTransform lRt = lbl.rectTransform;
            lRt.anchorMin = new Vector2(0.5f, 0.5f);
            lRt.anchorMax = new Vector2(0.5f, 0.5f);
            lRt.anchoredPosition = new Vector2(0f, -9f);
            lRt.sizeDelta = new Vector2(40f, 12f);

            Outline outline = lbl.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.02f, 0.04f, 0.08f, 0.96f);
            outline.effectDistance = new Vector2(1f, -1f);

            _landmarks.Add(new LandmarkEntry
            {
                Rect = rt,
                WorldPos = worldPos
            });
        }

        private RectTransform CreateMarkerDot(string name, Transform parent, float size, Color coreColor, Color rimColor)
        {
            GameObject go = CreateUiObject(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size + 3f, size + 3f);

            Image rim = go.AddComponent<Image>();
            rim.sprite = _circleSprite;
            rim.color = rimColor;
            rim.raycastTarget = false;

            GameObject core = CreateUiObject("Core", go.transform);
            RectTransform cRt = core.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0.5f, 0.5f);
            cRt.anchorMax = new Vector2(0.5f, 0.5f);
            cRt.sizeDelta = new Vector2(size, size);

            Image coreImg = core.AddComponent<Image>();
            coreImg.sprite = _circleSprite;
            coreImg.color = coreColor;
            coreImg.raycastTarget = false;

            return rt;
        }

        // ------------------------------------------------------------------
        // Zoom & Per-Frame Marker Updates
        // ------------------------------------------------------------------

        private void ApplyZoomLayout()
        {
            float scale = ZoomPixelsPerMeter;

            for (int i = 0; i < _parks.Count; i++)
            {
                ParkPatchEntry p = _parks[i];
                if (p.Rect == null) continue;
                p.Rect.anchoredPosition = p.CenterWorld * scale;
                p.Rect.sizeDelta = p.SizeWorld * scale;
            }

            for (int i = 0; i < _roads.Count; i++)
            {
                RoadSegmentEntry r = _roads[i];
                if (r.Rect == null) continue;
                r.Rect.anchoredPosition = r.MidWorld * scale;
                float pxWidth = Mathf.Max(r.MinPixelWidth, r.WidthWorld * scale);
                float pxLen = r.LengthWorld * scale + pxWidth * 0.85f;
                r.Rect.sizeDelta = new Vector2(pxLen, pxWidth);
                r.Rect.localRotation = Quaternion.Euler(0f, 0f, r.AngleDeg);
            }

            for (int i = 0; i < _landmarks.Count; i++)
            {
                LandmarkEntry l = _landmarks[i];
                if (l.Rect == null) continue;
                l.Rect.anchoredPosition = l.WorldPos * scale;
            }

            if (_zoomScaleText != null)
            {
                _zoomScaleText.text = _zoomIndex == 0 ? "Tây HN (Xa)" : (_zoomIndex == 2 ? "Tây HN (Gần)" : "Tây Hà Nội");
            }
        }

        private void UpdateCoopOffsetPosition()
        {
            if (_cachedCoopBody == null && Time.unscaledTime >= _nextCoopLookupTime)
            {
                _nextCoopLookupTime = Time.unscaledTime + 0.5f;
                GameObject found = GameObject.Find("GameHudCanvas/SafeAreaRoot/CoopPanel/CoopBody");
                if (found != null)
                {
                    _cachedCoopBody = found.transform;
                }
            }

            if (_cachedCoopBody != null)
            {
                _coopExpandedDetected = _cachedCoopBody.gameObject.activeInHierarchy;
            }

            float targetY = _coopExpandedDetected ? ExpandedTopY : CollapsedTopY;
            if (!_hasSnappedInitialCoopY && _cachedCoopBody != null)
            {
                _hasSnappedInitialCoopY = true;
                _currentTopY = targetY;
            }
            else
            {
                _currentTopY = Mathf.Lerp(_currentTopY, targetY, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
            }

            _cardRect.anchoredPosition = new Vector2(LeftEdgeX, _currentTopY);

            if (_cardCanvasGroup != null)
            {
                _cardCanvasGroup.alpha = _coopExpandedDetected ? 0.90f : 1f;
            }
        }

        private void UpdateMapMarkers()
        {
            float scale = ZoomPixelsPerMeter;
            GoldmoonGameState state = GoldmoonGameState.Instance;

            GetPlayerWorldPose(out Vector3 playerPos, out float playerYawDeg);

            bool onFloor18 = (state != null && state.IsOnFloor18) || playerPos.y > 45f;
            bool inBasementB1 = !onFloor18 && ((state != null && state.IsInTower789Basement) || playerPos.y < -1.5f);
            bool onHomeFloor4 = !onFloor18 && !inBasementB1 &&
                                ((state != null && state.IsOnHomeFloor4) ||
                                 (playerPos.y > 6.5f && playerPos.y < 30f && playerPos.x < -80f && playerPos.z < -80f));

            UpdateFloorContextPill(onFloor18, inBasementB1, onHomeFloor4);

            // Flash minimap border red/blue when CSGT is actively chasing!
            if (_cardBorderImg != null)
            {
                HanoiPoliceController police = HanoiPoliceController.Instance;
                if (police != null && police.IsChasing)
                {
                    bool flashRed = Mathf.FloorToInt(Time.unscaledTime * 7f) % 2 == 0;
                    _cardBorderImg.color = flashRed ? PoliceRedColor : PoliceBlueColor;
                }
                else
                {
                    _cardBorderImg.color = CardBorderColor;
                }
            }

            // When on Floor 18 interior (X=330, Y=64, Z=332), center the map on Tower 789 so West Hanoi remains legible!
            Vector2 centerWorld = onFloor18
                ? new Vector2(135f, 332f)
                : (inBasementB1 ? new Vector2(135f, 332f) : new Vector2(playerPos.x, playerPos.z));

            if (_mapContentRect != null)
            {
                _mapContentRect.anchoredPosition = -centerWorld * scale;
            }

            // Rotate player chevron to exact world yaw (North = +Z = UP; +Yaw = clockwise = -Z UI rotation)
            if (_playerArrowRect != null)
            {
                _playerArrowRect.localRotation = Quaternion.Euler(0f, 0f, -playerYawDeg);
            }

            // Linh pink dot (shown whenever she is NOT riding pillion behind the player)
            UpdateLinhMarker(state, centerWorld, scale);

            // Remote Co-op teammate dots
            UpdateTeammateMarkers(centerWorld, scale);

            // Pulsing Gold Objective beacon (clamped cleanly to minimap perimeter if out of view!)
            UpdateObjectiveBeacon(state, centerWorld, scale, onFloor18);
        }

        private void UpdateFloorContextPill(bool onFloor18, bool inBasementB1, bool onHomeFloor4)
        {
            if (_floor18BadgeObj == null)
            {
                return;
            }

            bool show = onFloor18 || inBasementB1 || onHomeFloor4;
            if (_floor18BadgeObj.activeSelf != show)
            {
                _floor18BadgeObj.SetActive(show);
            }

            if (!show)
            {
                return;
            }

            string label;
            Color bgColor;
            if (onFloor18)
            {
                label = "TẦNG 18 • 789";
                bgColor = Floor18BadgeColor;
            }
            else if (inBasementB1)
            {
                label = "HẦM B1 • 789";
                bgColor = BasementB1BadgeColor;
            }
            else
            {
                label = "TẦNG 4 • NGÕ 147";
                bgColor = Floor4BadgeColor;
            }

            if (_floor18BadgeText != null && _floor18BadgeText.text != label)
            {
                _floor18BadgeText.text = label;
            }

            if (_floor18BadgeImg != null && _floor18BadgeImg.color != bgColor)
            {
                _floor18BadgeImg.color = bgColor;
            }
        }

        private void UpdateLinhMarker(GoldmoonGameState state, Vector2 centerWorld, float scale)
        {
            if (_linhDotRect == null) return;

            LinhCompanionController linh = LinhCompanionController.Instance;
            bool ridingWithPlayer = (state != null && state.IsLinhRidingWithPlayer) ||
                                    (linh != null && linh.IsRidingPillion);

            if (linh == null || ridingWithPlayer)
            {
                if (_linhDotRect.gameObject.activeSelf)
                {
                    _linhDotRect.gameObject.SetActive(false);
                }
                return;
            }

            Vector3 lPos = linh.transform.position;
            Vector2 offsetPx = (new Vector2(lPos.x, lPos.z) - centerWorld) * scale;
            bool inside = Mathf.Abs(offsetPx.x) <= ViewportHalf - 6f && Mathf.Abs(offsetPx.y) <= ViewportHalf - 6f;

            if (_linhDotRect.gameObject.activeSelf != inside)
            {
                _linhDotRect.gameObject.SetActive(inside);
            }

            if (inside)
            {
                _linhDotRect.anchoredPosition = offsetPx;
            }
        }

        private void UpdateTeammateMarkers(Vector2 centerWorld, float scale)
        {
            if (Time.unscaledTime >= _nextPlayerScanTime)
            {
                _nextPlayerScanTime = Time.unscaledTime + 0.5f;
                _cachedPlayers = FindObjectsByType<NetworkPlayerController>(FindObjectsSortMode.None);
            }

            NetworkPlayerController local = NetworkPlayerController.LocalInstance;
            int dotIdx = 0;

            if (_cachedPlayers != null)
            {
                for (int i = 0; i < _cachedPlayers.Length && dotIdx < _teammateDots.Count; i++)
                {
                    NetworkPlayerController p = _cachedPlayers[i];
                    if (p == null || p == local || !p.isActiveAndEnabled)
                    {
                        continue;
                    }

                    Vector3 pos = p.transform.position;
                    Vector2 worldXZ = pos.y > 45f ? new Vector2(135f, 332f) : new Vector2(pos.x, pos.z);
                    Vector2 offsetPx = (worldXZ - centerWorld) * scale;

                    // Clamp teammate dots subtly so teammates across West Hanoi remain trackable
                    Vector2 clampedPx = ClampToBoxEdge(offsetPx, EdgeClampHalf, out _);

                    RectTransform dot = _teammateDots[dotIdx];
                    if (!dot.gameObject.activeSelf)
                    {
                        dot.gameObject.SetActive(true);
                    }
                    dot.anchoredPosition = clampedPx;

                    if (dotIdx < _teammateImgs.Count && _teammateImgs[dotIdx] != null)
                    {
                        int slotVal = p.SlotIndex != null ? p.SlotIndex.Value : dotIdx;
                        int slotColor = Mathf.Abs(slotVal) % TeammateColors.Length;
                        _teammateImgs[dotIdx].color = TeammateColors[slotColor];
                    }

                    dotIdx++;
                }
            }

            for (int i = dotIdx; i < _teammateDots.Count; i++)
            {
                if (_teammateDots[i].gameObject.activeSelf)
                {
                    _teammateDots[i].gameObject.SetActive(false);
                }
            }
        }

        private void UpdateObjectiveBeacon(GoldmoonGameState state, Vector2 centerWorld, float scale, bool playerOnFloor18)
        {
            if (_objectiveRootRect == null) return;

            if (!TryResolveObjectiveWorldPos(state, playerOnFloor18, out Vector2 targetWorldXZ))
            {
                if (_objectiveRootRect.gameObject.activeSelf)
                {
                    _objectiveRootRect.gameObject.SetActive(false);
                }
                return;
            }

            if (!_objectiveRootRect.gameObject.activeSelf)
            {
                _objectiveRootRect.gameObject.SetActive(true);
            }

            Vector2 rawOffsetPx = (targetWorldXZ - centerWorld) * scale;
            Vector2 clampedPx = ClampToBoxEdge(rawOffsetPx, EdgeClampHalf, out bool wasClamped);
            _objectiveRootRect.anchoredPosition = clampedPx;

            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4.8f);

            if (_objectiveRingRect != null)
            {
                float ringScale = Mathf.Lerp(0.88f, 1.48f, pulse);
                _objectiveRingRect.localScale = Vector3.one * ringScale;
                if (_objectiveRingImg != null)
                {
                    _objectiveRingImg.color = new Color(GoldObjectiveColor.r, GoldObjectiveColor.g, GoldObjectiveColor.b, Mathf.Lerp(0.55f, 0.14f, pulse));
                }
            }

            if (_objectiveDotImg != null)
            {
                _objectiveDotImg.enabled = !wasClamped;
            }

            if (_objectiveArrowRect != null)
            {
                if (_objectiveArrowRect.gameObject.activeSelf != wasClamped)
                {
                    _objectiveArrowRect.gameObject.SetActive(wasClamped);
                }

                if (wasClamped && rawOffsetPx.sqrMagnitude > 0.001f)
                {
                    // Rotate chevron to point outward along rawOffsetPx (+Y sprite points up)
                    float angleDeg = Mathf.Atan2(rawOffsetPx.y, rawOffsetPx.x) * Mathf.Rad2Deg - 90f;
                    _objectiveArrowRect.localRotation = Quaternion.Euler(0f, 0f, angleDeg);
                }
            }
        }

        private static bool TryResolveObjectiveWorldPos(GoldmoonGameState state, bool playerOnFloor18, out Vector2 targetXZ)
        {
            if (state != null && state.IsMonthEnded)
            {
                targetXZ = Vector2.zero;
                return false;
            }

            WorldWaypointBeacon beacon = WorldWaypointBeacon.Instance;
            if (beacon != null && beacon.HasActiveTarget && beacon.CurrentTargetStation != null)
            {
                Vector3 pos = beacon.CurrentTargetStation.InteractionPosition;
                targetXZ = pos.y > 45f ? new Vector2(135f, 332f) : new Vector2(pos.x, pos.z);
                return true;
            }

            if (state != null)
            {
                StationType desired = state.GetPrimaryObjectiveStation();
                if (!playerOnFloor18 && (desired == StationType.FingerprintScanner || desired == StationType.GoldmoonLaptopDesk || desired == StationType.Elevator18ToGround))
                {
                    targetXZ = new Vector2(135f, 332f);
                    return true;
                }

                InteractableStation station = InteractableStation.FindByType(desired);
                if (station != null)
                {
                    Vector3 pos = station.InteractionPosition;
                    targetXZ = pos.y > 45f ? new Vector2(135f, 332f) : new Vector2(pos.x, pos.z);
                    return true;
                }
            }

            targetXZ = Vector2.zero;
            return false;
        }

        private static Vector2 ClampToBoxEdge(Vector2 offset, float halfExtent, out bool clamped)
        {
            float absX = Mathf.Abs(offset.x);
            float absY = Mathf.Abs(offset.y);
            if (absX <= halfExtent && absY <= halfExtent)
            {
                clamped = false;
                return offset;
            }

            clamped = true;
            float maxAxis = Mathf.Max(absX, absY);
            if (maxAxis < 0.0001f)
            {
                return Vector2.zero;
            }

            return offset * (halfExtent / maxAxis);
        }

        private static void GetPlayerWorldPose(out Vector3 worldPos, out float yawDeg)
        {
            NetworkPlayerController player = NetworkPlayerController.LocalInstance;
            if (player != null)
            {
                worldPos = player.transform.position;
                Vector3 fwd;
                if (player.IsRiding && player.ActiveScooter != null)
                {
                    fwd = player.ActiveScooter.transform.forward;
                }
                else if (player.FirstPersonCamera != null)
                {
                    fwd = player.FirstPersonCamera.transform.forward;
                }
                else
                {
                    fwd = player.transform.forward;
                }

                yawDeg = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
                return;
            }

            Camera cam = Camera.main;
            if (cam != null)
            {
                worldPos = cam.transform.position;
                Vector3 fwd = cam.transform.forward;
                yawDeg = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
                return;
            }

            worldPos = new Vector3(-242f, 0f, -182f);
            yawDeg = 0f;
        }

        // ------------------------------------------------------------------
        // uGUI & Procedural Sprite Helpers
        // ------------------------------------------------------------------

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

        private void CreateStaticLine(string name, Transform parent, Vector2 anchoredPos, Vector2 size, Color color)
        {
            GameObject go = CreateUiObject(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            Image img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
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

        private static void StretchFull(RectTransform rt, float padX = 0f, float padY = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padX, padY);
            rt.offsetMax = new Vector2(-padX, -padY);
        }

        private static Sprite CreateCircleSprite(int size, out Texture2D tex)
        {
            tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp
            };

            float center = (size - 1) * 0.5f;
            float radius = center - 1f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(radius - dist + 0.7f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>
        /// Draws a razor-sharp upward-pointing navigation chevron (arrow) sprite for the live player heading marker.
        /// </summary>
        private static Sprite CreateChevronSprite(int size, out Texture2D tex)
        {
            tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp
            };

            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                float ny = (y / (float)(size - 1)) * 2f - 1f; // -1 bottom .. +1 top
                for (int x = 0; x < size; x++)
                {
                    float nx = Mathf.Abs((x - half) / half); // 0 center .. 1 edge
                    // Sharp top nose at (0, +0.88), wings flare down to (+/-0.72, -0.78), center notch at (0, -0.34)
                    float outerEdge = (0.88f - ny) * 0.44f;
                    float notchLine = -0.34f - nx * 0.62f;

                    bool inside = ny <= 0.88f && ny >= -0.78f && nx <= outerEdge && ny >= notchLine;
                    float alpha = 0f;
                    Color pixel = new Color(1f, 1f, 1f, 0f);
                    if (inside)
                    {
                        float edgeDist = Mathf.Min(outerEdge - nx, ny - notchLine);
                        bool isOutline = edgeDist < 0.11f || (0.88f - ny) < 0.12f;
                        alpha = Mathf.Clamp01(edgeDist * 14f);
                        pixel = isOutline
                            ? new Color(0.08f, 0.10f, 0.14f, alpha)
                            : new Color(1f, 1f, 1f, alpha);
                    }

                    tex.SetPixel(x, y, pixel);
                }
            }

            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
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
