using System;
using PRJ3.Input;
using PRJ3.Mobile;
using PRJ3.Networking;
using PRJ3.Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace PRJ3.UI
{
    /// <summary>
    /// Builds a minimalist, mobile-first uGUI Canvas at runtime wrapped in SafeAreaFitter
    /// with New Input System UI support (InputSystemUIInputModule).
    /// </summary>
    public class GameHudBuilder : MonoBehaviour
    {
        private static readonly Color CardBgColor = new Color(0.08f, 0.10f, 0.14f, 0.84f);
        private static readonly Color CardHeaderColor = new Color(0.12f, 0.15f, 0.21f, 0.92f);
        private static readonly Color PrimaryAccentColor = new Color(0.18f, 0.56f, 0.86f, 0.95f);
        private static readonly Color NeutralBtnColor = new Color(0.22f, 0.26f, 0.34f, 0.92f);
        private static readonly Color GasAccentColor = new Color(0.16f, 0.68f, 0.42f, 0.94f);
        private static readonly Color BrakeAccentColor = new Color(0.84f, 0.26f, 0.26f, 0.94f);
        private static readonly Color InteractAccentColor = new Color(0.92f, 0.60f, 0.16f, 0.96f);
        private static readonly Color SprintAccentColor = new Color(0.24f, 0.54f, 0.78f, 0.90f);
        private static readonly Color JumpAccentColor = new Color(0.16f, 0.68f, 0.50f, 0.92f);
        private static readonly Color DangerBtnColor = new Color(0.68f, 0.24f, 0.24f, 0.92f);
        private static readonly Color TextPrimaryColor = new Color(0.96f, 0.97f, 0.99f, 1f);
        private static readonly Color TextMutedColor = new Color(0.74f, 0.79f, 0.86f, 1f);

        private bool _built;
        private Font _font;
        private Sprite _circleSprite;
        private Sprite _roundedSprite;

        // Top-left Co-op panel refs
        private GameObject _coopBody;
        private Text _coopToggleLabel;
        private Text _coopCollapsedStatus;
        private Text _coopStatusText;
        private InputField _joinCodeInput;
        private Button _hostOnlineBtn;
        private Button _joinCodeBtn;
        private Button _localHostBtn;
        private Button _localJoinBtn;
        private Button _leaveBtn;
        private bool _coopExpanded;
        private bool _wasSessionActive;
        private CoopSessionManager _subscribedSessionManager;

        // Center & HUD refs
        private GameObject _crosshairObj;
        private GameObject _helpHintCard;
        private GameObject _interactButtonObj;
        private Text _interactButtonText;
        private GameObject _walkingControlsRoot;
        private GameObject _ridingControlsRoot;
        private Text _speedValueText;

        private void Awake()
        {
            if (_built)
            {
                return;
            }

            _built = true;
            _ = GameInputBridge.Instance;
            EnsureEventSystem();

            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _circleSprite = CreateCircleSprite(64);
            _roundedSprite = CreateRoundedRectSprite(64, 14);

            BuildCanvasHierarchy();
            TrySubscribeSessionManager();
            RefreshSessionUi();
        }

        private void OnDestroy()
        {
            if (_subscribedSessionManager != null)
            {
                _subscribedSessionManager.StateChanged -= RefreshSessionUi;
                _subscribedSessionManager = null;
            }
        }

        private void Update()
        {
            if (_subscribedSessionManager == null)
            {
                TrySubscribeSessionManager();
            }

            UpdateGameplayHud();
        }

        private void EnsureEventSystem()
        {
            EventSystem es = EventSystem.current;
            if (es == null)
            {
                es = FindFirstObjectByType<EventSystem>();
            }

            if (es == null)
            {
                GameObject esObj = new GameObject("EventSystem");
                es = esObj.AddComponent<EventSystem>();
                esObj.AddComponent<InputSystemUIInputModule>();
                return;
            }

            // Replace legacy StandaloneInputModule if present in scene
            StandaloneInputModule legacyModule = es.GetComponent<StandaloneInputModule>();
            if (legacyModule != null)
            {
                Destroy(legacyModule);
            }

            if (es.GetComponent<InputSystemUIInputModule>() == null)
            {
                es.gameObject.AddComponent<InputSystemUIInputModule>();
            }
        }

        private void BuildCanvasHierarchy()
        {
            GameObject canvasObj = new GameObject("GameHudCanvas");
            canvasObj.transform.SetParent(transform, false);

            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasObj.AddComponent<GraphicRaycaster>();

            // Safe area wrapper for Android/iOS notches & rounded screens
            GameObject safeRootObj = CreateUiObject("SafeAreaRoot", canvasObj.transform);
            RectTransform safeRect = safeRootObj.GetComponent<RectTransform>();
            StretchFull(safeRect);
            safeRootObj.AddComponent<SafeAreaFitter>();

            // 1. Right-side transparent Touch Look Zone (MUST be behind buttons in sibling order)
            BuildTouchLookZone(safeRootObj.transform);

            // 2. Top-center crosshair dot + PC control hint
            BuildCenterCrosshairAndHint(safeRootObj.transform);

            // 3. Top-left collapsible Co-op Session Panel
            BuildCoopPanel(safeRootObj.transform);

            // 4. Bottom-left Virtual Joystick
            BuildVirtualJoystick(safeRootObj.transform);

            // 5. Bottom-right Context Interact + Walking/Riding Controls
            BuildRightSideControls(safeRootObj.transform);
        }

        private void BuildTouchLookZone(Transform parent)
        {
            GameObject lookZone = CreateUiObject("TouchLookZone", parent);
            RectTransform rt = lookZone.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.40f, 0f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            Image img = lookZone.AddComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0f);
            img.raycastTarget = true;

            lookZone.AddComponent<TouchLookPad>();
        }

        private void BuildCenterCrosshairAndHint(Transform parent)
        {
            // Small center crosshair dot (walking only)
            _crosshairObj = CreateUiObject("Crosshair", parent);
            RectTransform crossRt = _crosshairObj.GetComponent<RectTransform>();
            crossRt.anchorMin = new Vector2(0.5f, 0.5f);
            crossRt.anchorMax = new Vector2(0.5f, 0.5f);
            crossRt.sizeDelta = new Vector2(12f, 12f);

            Image outerDot = _crosshairObj.AddComponent<Image>();
            outerDot.sprite = _circleSprite;
            outerDot.color = new Color(0f, 0f, 0f, 0.45f);
            outerDot.raycastTarget = false;

            GameObject innerDotObj = CreateUiObject("Dot", _crosshairObj.transform);
            RectTransform innerRt = innerDotObj.GetComponent<RectTransform>();
            innerRt.anchorMin = new Vector2(0.5f, 0.5f);
            innerRt.anchorMax = new Vector2(0.5f, 0.5f);
            innerRt.sizeDelta = new Vector2(6f, 6f);
            Image innerDot = innerDotObj.AddComponent<Image>();
            innerDot.sprite = _circleSprite;
            innerDot.color = new Color(1f, 1f, 1f, 0.92f);
            innerDot.raycastTarget = false;

            // Collapsible PC hotkey popover (hidden by default so the top sky stays 100% clean; toggled via tiny '?' button)
            _helpHintCard = CreateRoundedPanel("ControlHintPill", parent, new Color(0.06f, 0.08f, 0.12f, 0.90f));
            RectTransform hintRt = _helpHintCard.GetComponent<RectTransform>();
            hintRt.anchorMin = new Vector2(0f, 1f);
            hintRt.anchorMax = new Vector2(0f, 1f);
            hintRt.pivot = new Vector2(0f, 1f);
            hintRt.anchoredPosition = new Vector2(20f, -72f);
            hintRt.sizeDelta = new Vector2(510f, 56f);
            _helpHintCard.GetComponent<Image>().raycastTarget = false;

            Text hintText = CreateLabel(
                "HintText",
                _helpHintCard.transform,
                "WASD: Đi/Lái • Space: Nhảy (đi bộ) / Phanh (lái xe) • E: Tương tác/Xe\nShift: Chạy • H: Đội mũ • F: Dắt xe • P: Điện thoại",
                14,
                TextAnchor.MiddleCenter,
                TextPrimaryColor);
            hintText.resizeTextForBestFit = true;
            hintText.resizeTextMinSize = 11;
            hintText.resizeTextMaxSize = 14;
            StretchFull(hintText.rectTransform, 10f, 4f);
            hintText.raycastTarget = false;
            _helpHintCard.SetActive(false);
        }

        private void BuildCoopPanel(Transform parent)
        {
            GameObject panel = CreateUiObject("CoopPanel", parent);
            RectTransform panelRt = panel.GetComponent<RectTransform>();
            panelRt.anchorMin = new Vector2(0f, 1f);
            panelRt.anchorMax = new Vector2(0f, 1f);
            panelRt.pivot = new Vector2(0f, 1f);
            panelRt.anchoredPosition = new Vector2(20f, -18f);
            panelRt.sizeDelta = new Vector2(430f, 260f);

            // Header bar (always visible)
            GameObject header = CreateRoundedPanel("CoopHeader", panel.transform, CardHeaderColor);
            RectTransform headerRt = header.GetComponent<RectTransform>();
            headerRt.anchorMin = new Vector2(0f, 1f);
            headerRt.anchorMax = new Vector2(1f, 1f);
            headerRt.pivot = new Vector2(0.5f, 1f);
            headerRt.anchoredPosition = Vector2.zero;
            headerRt.sizeDelta = new Vector2(0f, 48f);

            Button toggleBtn = CreateButton(
                "CoopToggleBtn",
                header.transform,
                "Co-op ▸",
                18,
                PrimaryAccentColor,
                out _coopToggleLabel);
            RectTransform toggleRt = toggleBtn.GetComponent<RectTransform>();
            toggleRt.anchorMin = new Vector2(0f, 0.5f);
            toggleRt.anchorMax = new Vector2(0f, 0.5f);
            toggleRt.pivot = new Vector2(0f, 0.5f);
            toggleRt.anchoredPosition = new Vector2(8f, 0f);
            toggleRt.sizeDelta = new Vector2(106f, 32f);
            toggleBtn.onClick.AddListener(ToggleCoopPanel);

            _coopCollapsedStatus = CreateLabel(
                "CompactStatus",
                header.transform,
                "Offline",
                16,
                TextAnchor.MiddleLeft,
                TextPrimaryColor);
            RectTransform csRt = _coopCollapsedStatus.rectTransform;
            csRt.anchorMin = new Vector2(0f, 0f);
            csRt.anchorMax = new Vector2(1f, 1f);
            csRt.offsetMin = new Vector2(124f, 4f);
            csRt.offsetMax = new Vector2(-46f, -4f);
            _coopCollapsedStatus.raycastTarget = false;

            // Tiny '?' hotkey help toggle button inside Co-op header
            Button helpBtn = CreateButton("HelpToggleBtn", header.transform, "?", 16, NeutralBtnColor, out _);
            RectTransform hRt = helpBtn.GetComponent<RectTransform>();
            hRt.anchorMin = new Vector2(1f, 0.5f);
            hRt.anchorMax = new Vector2(1f, 0.5f);
            hRt.pivot = new Vector2(1f, 0.5f);
            hRt.anchoredPosition = new Vector2(-8f, 0f);
            hRt.sizeDelta = new Vector2(32f, 32f);
            helpBtn.onClick.AddListener(ToggleHelpHint);

            // Collapsible body card (starts collapsed cleanly once entering gameplay)
            _coopBody = CreateRoundedPanel("CoopBody", panel.transform, CardBgColor);
            RectTransform bodyRt = _coopBody.GetComponent<RectTransform>();
            bodyRt.anchorMin = new Vector2(0f, 1f);
            bodyRt.anchorMax = new Vector2(1f, 1f);
            bodyRt.pivot = new Vector2(0.5f, 1f);
            bodyRt.anchoredPosition = new Vector2(0f, -54f);
            bodyRt.sizeDelta = new Vector2(0f, 206f);

            // Status text
            _coopStatusText = CreateLabel(
                "StatusText",
                _coopBody.transform,
                "Chưa kết nối",
                16,
                TextAnchor.MiddleLeft,
                TextMutedColor);
            RectTransform stRt = _coopStatusText.rectTransform;
            stRt.anchorMin = new Vector2(0f, 1f);
            stRt.anchorMax = new Vector2(1f, 1f);
            stRt.pivot = new Vector2(0.5f, 1f);
            stRt.anchoredPosition = new Vector2(0f, -10f);
            stRt.sizeDelta = new Vector2(-24f, 36f);
            _coopStatusText.raycastTarget = false;

            // Row 1: Tạo phòng Online | Rời phòng
            _hostOnlineBtn = CreateButton("HostOnlineBtn", _coopBody.transform, "Tạo phòng Online", 18, PrimaryAccentColor, out _);
            SetAnchoredBox(_hostOnlineBtn.GetComponent<RectTransform>(), 12f, -54f, 250f, 40f);
            _hostOnlineBtn.onClick.AddListener(OnHostOnlineClicked);

            _leaveBtn = CreateButton("LeaveBtn", _coopBody.transform, "Rời phòng", 18, DangerBtnColor, out _);
            SetAnchoredBox(_leaveBtn.GetComponent<RectTransform>(), 270f, -54f, 148f, 40f);
            _leaveBtn.onClick.AddListener(OnLeaveClicked);

            // Row 2: Join code InputField | Vào bằng mã
            _joinCodeInput = CreateInputField("JoinCodeInput", _coopBody.transform, "Mã phòng...");
            SetAnchoredBox(_joinCodeInput.GetComponent<RectTransform>(), 12f, -102f, 224f, 40f);

            _joinCodeBtn = CreateButton("JoinCodeBtn", _coopBody.transform, "Vào bằng mã", 18, PrimaryAccentColor, out _);
            SetAnchoredBox(_joinCodeBtn.GetComponent<RectTransform>(), 244f, -102f, 174f, 40f);
            _joinCodeBtn.onClick.AddListener(OnJoinByCodeClicked);

            // Row 3: Local Host | Local Join
            _localHostBtn = CreateButton("LocalHostBtn", _coopBody.transform, "Local Host", 18, NeutralBtnColor, out _);
            SetAnchoredBox(_localHostBtn.GetComponent<RectTransform>(), 12f, -150f, 198f, 40f);
            _localHostBtn.onClick.AddListener(OnLocalHostClicked);

            _localJoinBtn = CreateButton("LocalJoinBtn", _coopBody.transform, "Local Join", 18, NeutralBtnColor, out _);
            SetAnchoredBox(_localJoinBtn.GetComponent<RectTransform>(), 220f, -150f, 198f, 40f);
            _localJoinBtn.onClick.AddListener(OnLocalJoinClicked);

            // Start collapsed so Minimap and top-left stay sleek and clean
            SetCoopExpanded(false);
        }

        private void BuildVirtualJoystick(Transform parent)
        {
            GameObject padObj = CreateUiObject("VirtualJoystick", parent);
            RectTransform padRt = padObj.GetComponent<RectTransform>();
            padRt.anchorMin = new Vector2(0f, 0f);
            padRt.anchorMax = new Vector2(0f, 0f);
            padRt.pivot = new Vector2(0.5f, 0.5f);
            padRt.anchoredPosition = new Vector2(160f, 155f);
            padRt.sizeDelta = new Vector2(210f, 210f);

            Image padImg = padObj.AddComponent<Image>();
            padImg.sprite = _circleSprite;
            padImg.color = new Color(0.08f, 0.10f, 0.14f, 0.45f);

            GameObject ringObj = CreateUiObject("InnerRing", padObj.transform);
            RectTransform ringRt = ringObj.GetComponent<RectTransform>();
            ringRt.anchorMin = new Vector2(0.5f, 0.5f);
            ringRt.anchorMax = new Vector2(0.5f, 0.5f);
            ringRt.sizeDelta = new Vector2(182f, 182f);
            Image ringImg = ringObj.AddComponent<Image>();
            ringImg.sprite = _circleSprite;
            ringImg.color = new Color(1f, 1f, 1f, 0.08f);
            ringImg.raycastTarget = false;

            GameObject knobObj = CreateUiObject("Knob", padObj.transform);
            RectTransform knobRt = knobObj.GetComponent<RectTransform>();
            knobRt.anchorMin = new Vector2(0.5f, 0.5f);
            knobRt.anchorMax = new Vector2(0.5f, 0.5f);
            knobRt.sizeDelta = new Vector2(82f, 82f);
            Image knobImg = knobObj.AddComponent<Image>();
            knobImg.sprite = _circleSprite;
            knobImg.color = new Color(0.95f, 0.97f, 1f, 0.78f);
            knobImg.raycastTarget = false;

            VirtualJoystickPad joystick = padObj.AddComponent<VirtualJoystickPad>();
            joystick.Configure(padRt, knobRt, 72f);
        }

        private void BuildRightSideControls(Transform parent)
        {
            // Context Interact Button (LÊN XE [E] / XUỐNG XE [E])
            Button interactBtn = CreateButton(
                "InteractBtn",
                parent,
                "LÊN XE [E]",
                22,
                InteractAccentColor,
                out _interactButtonText);
            _interactButtonObj = interactBtn.gameObject;
            RectTransform intRt = _interactButtonObj.GetComponent<RectTransform>();
            intRt.anchorMin = new Vector2(1f, 0f);
            intRt.anchorMax = new Vector2(1f, 0f);
            intRt.pivot = new Vector2(1f, 0f);
            intRt.anchoredPosition = new Vector2(-42f, 260f);
            intRt.sizeDelta = new Vector2(210f, 64f);
            interactBtn.onClick.AddListener(OnInteractClicked);
            _interactButtonObj.SetActive(false);

            // Walking controls group (Jump tap button + Sprint hold button; hides automatically when riding)
            _walkingControlsRoot = CreateUiObject("WalkingControls", parent);
            RectTransform walkRt = _walkingControlsRoot.GetComponent<RectTransform>();
            walkRt.anchorMin = new Vector2(1f, 0f);
            walkRt.anchorMax = new Vector2(1f, 0f);
            walkRt.pivot = new Vector2(1f, 0f);
            walkRt.anchoredPosition = new Vector2(-42f, 52f);
            walkRt.sizeDelta = new Vector2(310f, 170f);

            GameObject sprintBtn = CreateHoldButton(
                "SprintHoldBtn",
                _walkingControlsRoot.transform,
                "CHẠY",
                24,
                SprintAccentColor,
                held => GameInputBridge.Instance?.SetVirtualSprint(held));
            RectTransform sprintRt = sprintBtn.GetComponent<RectTransform>();
            sprintRt.anchorMin = new Vector2(1f, 0f);
            sprintRt.anchorMax = new Vector2(1f, 0f);
            sprintRt.pivot = new Vector2(1f, 0f);
            sprintRt.anchoredPosition = Vector2.zero;
            sprintRt.sizeDelta = new Vector2(136f, 136f);

            GameObject jumpBtn = CreateInstantTapButton(
                "JumpBtn",
                _walkingControlsRoot.transform,
                "NHẢY",
                24,
                JumpAccentColor,
                () => GameInputBridge.Instance?.QueueVirtualJump());
            RectTransform jumpRt = jumpBtn.GetComponent<RectTransform>();
            jumpRt.anchorMin = new Vector2(1f, 0f);
            jumpRt.anchorMax = new Vector2(1f, 0f);
            jumpRt.pivot = new Vector2(1f, 0f);
            jumpRt.anchoredPosition = new Vector2(-152f, 6f);
            jumpRt.sizeDelta = new Vector2(126f, 126f);

            // Riding controls group (Speedometer + Brake + Gas)
            _ridingControlsRoot = CreateUiObject("RidingControls", parent);
            RectTransform rideRt = _ridingControlsRoot.GetComponent<RectTransform>();
            rideRt.anchorMin = new Vector2(1f, 0f);
            rideRt.anchorMax = new Vector2(1f, 0f);
            rideRt.pivot = new Vector2(1f, 0f);
            rideRt.anchoredPosition = new Vector2(-42f, 44f);
            rideRt.sizeDelta = new Vector2(360f, 200f);

            // Speedometer pill (placed cleanly in top-right corner so it never obscures handlebars or hands)
            GameObject speedCard = CreateRoundedPanel("Speedometer", _ridingControlsRoot.transform, CardBgColor);
            RectTransform speedRt = speedCard.GetComponent<RectTransform>();
            speedRt.anchorMin = new Vector2(1f, 0f);
            speedRt.anchorMax = new Vector2(1f, 0f);
            speedRt.pivot = new Vector2(1f, 0f);
            speedRt.anchoredPosition = new Vector2(0f, 290f);
            speedRt.sizeDelta = new Vector2(180f, 70f);
            speedCard.GetComponent<Image>().raycastTarget = false;

            _speedValueText = CreateLabel(
                "SpeedValue",
                speedCard.transform,
                "0 km/h",
                28,
                TextAnchor.MiddleCenter,
                TextPrimaryColor);
            _speedValueText.fontStyle = FontStyle.Bold;
            StretchFull(_speedValueText.rectTransform, 8f, 4f);
            _speedValueText.raycastTarget = false;

            // PHANH hold button
            GameObject brakeBtn = CreateHoldButton(
                "BrakeHoldBtn",
                _ridingControlsRoot.transform,
                "PHANH",
                22,
                BrakeAccentColor,
                held => GameInputBridge.Instance?.SetVirtualBrake(held));
            RectTransform brakeRt = brakeBtn.GetComponent<RectTransform>();
            brakeRt.anchorMin = new Vector2(0f, 0f);
            brakeRt.anchorMax = new Vector2(0f, 0f);
            brakeRt.pivot = new Vector2(0f, 0f);
            brakeRt.anchoredPosition = new Vector2(16f, 0f);
            brakeRt.sizeDelta = new Vector2(142f, 124f);

            // GA hold button
            GameObject gasBtn = CreateHoldButton(
                "GasHoldBtn",
                _ridingControlsRoot.transform,
                "GA",
                28,
                GasAccentColor,
                held => GameInputBridge.Instance?.SetVirtualGas(held));
            RectTransform gasRt = gasBtn.GetComponent<RectTransform>();
            gasRt.anchorMin = new Vector2(1f, 0f);
            gasRt.anchorMax = new Vector2(1f, 0f);
            gasRt.pivot = new Vector2(1f, 0f);
            gasRt.anchoredPosition = Vector2.zero;
            gasRt.sizeDelta = new Vector2(166f, 166f);

            _ridingControlsRoot.SetActive(false);
        }

        private void UpdateGameplayHud()
        {
            NetworkPlayerController player = NetworkPlayerController.LocalInstance;
            bool isRiding = player != null && player.IsRiding;

            if (_crosshairObj != null)
            {
                bool showCrosshair = player != null && !isRiding;
                if (_crosshairObj.activeSelf != showCrosshair)
                {
                    _crosshairObj.SetActive(showCrosshair);
                }
            }

            if (_walkingControlsRoot != null && _walkingControlsRoot.activeSelf == isRiding)
            {
                _walkingControlsRoot.SetActive(!isRiding);
            }

            if (_ridingControlsRoot != null && _ridingControlsRoot.activeSelf != isRiding)
            {
                _ridingControlsRoot.SetActive(isRiding);
            }

            if (_interactButtonObj != null)
            {
                bool showInteract = player != null && (isRiding || player.CanMountNearbyScooter);
                if (_interactButtonObj.activeSelf != showInteract)
                {
                    _interactButtonObj.SetActive(showInteract);
                }

                if (showInteract && _interactButtonText != null)
                {
                    _interactButtonText.text = isRiding ? "XUỐNG XE [E]" : "LÊN XE [E]";
                }
            }

            if (isRiding && _speedValueText != null)
            {
                int kmh = Mathf.RoundToInt(Mathf.Abs(player.CurrentScooterSpeedKmh));
                _speedValueText.text = $"{kmh} km/h";
            }
        }

        private void TrySubscribeSessionManager()
        {
            CoopSessionManager mgr = CoopSessionManager.Instance;
            if (mgr == null || mgr == _subscribedSessionManager)
            {
                return;
            }

            _subscribedSessionManager = mgr;
            _subscribedSessionManager.StateChanged += RefreshSessionUi;
            RefreshSessionUi();
        }

        private void RefreshSessionUi()
        {
            CoopSessionManager mgr = CoopSessionManager.Instance;
            if (mgr == null)
            {
                if (_coopStatusText != null)
                {
                    _coopStatusText.text = "Chưa kết nối (chọn Local Host để test ngay)";
                }

                if (_coopCollapsedStatus != null)
                {
                    _coopCollapsedStatus.text = "Chưa kết nối";
                }

                SetSessionButtonsState(false, false);
                return;
            }

            bool active = mgr.IsSessionActive;
            bool busy = mgr.IsBusy;
            int count = mgr.ConnectedPlayerCount;
            string code = mgr.CurrentJoinCode;

            // Auto-collapse Co-op drawer as soon as a session starts so gameplay HUD stays minimal & open
            if (active && !_wasSessionActive)
            {
                SetCoopExpanded(false);
            }
            _wasSessionActive = active;

            string statusLine;
            string compactLine;

            if (active)
            {
                if (!string.IsNullOrEmpty(code) && code != "LOCAL")
                {
                    statusLine = $"Online: {code} • {count}/{CoopSessionManager.MaxPlayers}";
                    compactLine = $"Mã {code} • {count}/{CoopSessionManager.MaxPlayers}";
                }
                else
                {
                    statusLine = $"Local • {count}/{CoopSessionManager.MaxPlayers} người";
                    compactLine = $"Local • {count}/{CoopSessionManager.MaxPlayers}";
                }
            }
            else
            {
                statusLine = string.IsNullOrEmpty(mgr.StatusText) ? "Chưa kết nối" : mgr.StatusText;
                compactLine = busy ? "Đang kết nối..." : "Offline";
            }

            if (_coopStatusText != null)
            {
                _coopStatusText.text = statusLine;
            }

            if (_coopCollapsedStatus != null)
            {
                _coopCollapsedStatus.text = compactLine;
            }

            SetSessionButtonsState(active, busy);
        }

        private void SetSessionButtonsState(bool isSessionActive, bool isBusy)
        {
            bool canStart = !isSessionActive && !isBusy;
            if (_hostOnlineBtn != null) _hostOnlineBtn.interactable = canStart;
            if (_joinCodeBtn != null) _joinCodeBtn.interactable = canStart;
            if (_localHostBtn != null) _localHostBtn.interactable = canStart;
            if (_localJoinBtn != null) _localJoinBtn.interactable = canStart;
            if (_joinCodeInput != null) _joinCodeInput.interactable = canStart;
            if (_leaveBtn != null) _leaveBtn.interactable = isSessionActive && !isBusy;
        }

        private void ToggleCoopPanel()
        {
            SetCoopExpanded(!_coopExpanded);
        }

        private void SetCoopExpanded(bool expanded)
        {
            _coopExpanded = expanded;
            if (_coopBody != null)
            {
                _coopBody.SetActive(_coopExpanded);
            }

            if (_coopExpanded && _helpHintCard != null && _helpHintCard.activeSelf)
            {
                _helpHintCard.SetActive(false);
            }

            if (_coopToggleLabel != null)
            {
                _coopToggleLabel.text = _coopExpanded ? "Co-op ▾" : "Co-op ▸";
            }
        }

        private void ToggleHelpHint()
        {
            if (_helpHintCard == null) return;
            bool next = !_helpHintCard.activeSelf;
            if (next && _coopExpanded)
            {
                SetCoopExpanded(false);
            }
            _helpHintCard.SetActive(next);
        }

        private async void OnHostOnlineClicked()
        {
            CoopSessionManager mgr = CoopSessionManager.Instance;
            if (mgr == null) return;
            try
            {
                await mgr.HostOnlineAsync();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GameHudBuilder] HostOnlineAsync failed: {ex.Message}");
            }
            RefreshSessionUi();
        }

        private async void OnJoinByCodeClicked()
        {
            CoopSessionManager mgr = CoopSessionManager.Instance;
            if (mgr == null || _joinCodeInput == null) return;

            string code = _joinCodeInput.text != null ? _joinCodeInput.text.Trim() : string.Empty;
            if (string.IsNullOrEmpty(code))
            {
                if (_coopStatusText != null)
                {
                    _coopStatusText.text = "Vui lòng nhập mã phòng trước khi vào.";
                }
                return;
            }

            try
            {
                await mgr.JoinOnlineByCodeAsync(code);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GameHudBuilder] JoinOnlineByCodeAsync failed: {ex.Message}");
            }
            RefreshSessionUi();
        }

        private void OnLocalHostClicked()
        {
            CoopSessionManager mgr = CoopSessionManager.Instance;
            if (mgr == null) return;
            mgr.StartLocalHost();
            RefreshSessionUi();
        }

        private void OnLocalJoinClicked()
        {
            CoopSessionManager mgr = CoopSessionManager.Instance;
            if (mgr == null) return;
            mgr.StartLocalClient();
            RefreshSessionUi();
        }

        private async void OnLeaveClicked()
        {
            CoopSessionManager mgr = CoopSessionManager.Instance;
            if (mgr == null) return;
            try
            {
                await mgr.LeaveSessionAsync();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GameHudBuilder] LeaveSessionAsync failed: {ex.Message}");
            }
            RefreshSessionUi();
        }

        private void OnInteractClicked()
        {
            NetworkPlayerController player = NetworkPlayerController.LocalInstance;
            if (player != null)
            {
                player.TryToggleMount();
            }
        }

        // ------------------------------------------------------------------
        // UI Factory Helpers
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

        private Text CreateLabel(
            string name,
            Transform parent,
            string text,
            int fontSize,
            TextAnchor alignment,
            Color color)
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

        private Button CreateButton(
            string name,
            Transform parent,
            string caption,
            int fontSize,
            Color bgColor,
            out Text captionLabel)
        {
            GameObject go = CreateRoundedPanel(name, parent, bgColor);
            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = go.GetComponent<Image>();

            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
            cb.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f);
            cb.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.48f);
            btn.colors = cb;

            captionLabel = CreateLabel("Label", go.transform, caption, fontSize, TextAnchor.MiddleCenter, TextPrimaryColor);
            captionLabel.fontStyle = FontStyle.Bold;
            StretchFull(captionLabel.rectTransform, 8f, 2f);
            captionLabel.raycastTarget = false;

            return btn;
        }

        private GameObject CreateHoldButton(
            string name,
            Transform parent,
            string caption,
            int fontSize,
            Color bgColor,
            Action<bool> onHeldChanged)
        {
            GameObject go = CreateRoundedPanel(name, parent, bgColor);
            Image img = go.GetComponent<Image>();

            Text label = CreateLabel("Label", go.transform, caption, fontSize, TextAnchor.MiddleCenter, TextPrimaryColor);
            label.fontStyle = FontStyle.Bold;
            StretchFull(label.rectTransform, 6f, 4f);
            label.raycastTarget = false;

            HoldButtonHandler handler = go.AddComponent<HoldButtonHandler>();
            handler.Configure(img, bgColor, onHeldChanged);
            return go;
        }

        private GameObject CreateInstantTapButton(
            string name,
            Transform parent,
            string caption,
            int fontSize,
            Color bgColor,
            Action onPressed)
        {
            Button btn = CreateButton(name, parent, caption, fontSize, bgColor, out _);
            InstantTapButtonHandler handler = btn.gameObject.AddComponent<InstantTapButtonHandler>();
            handler.Configure(btn, onPressed);
            return btn.gameObject;
        }

        private InputField CreateInputField(string name, Transform parent, string placeholderText)
        {
            GameObject go = CreateRoundedPanel(name, parent, new Color(0.14f, 0.17f, 0.24f, 0.96f));
            InputField field = go.AddComponent<InputField>();
            field.characterLimit = 12;

            Text textComp = CreateLabel("Text", go.transform, string.Empty, 18, TextAnchor.MiddleLeft, TextPrimaryColor);
            StretchFull(textComp.rectTransform, 10f, 4f);
            textComp.supportRichText = false;

            Text placeholder = CreateLabel("Placeholder", go.transform, placeholderText, 18, TextAnchor.MiddleLeft, new Color(0.62f, 0.67f, 0.74f, 0.75f));
            placeholder.fontStyle = FontStyle.Italic;
            StretchFull(placeholder.rectTransform, 10f, 4f);
            placeholder.raycastTarget = false;

            field.textComponent = textComp;
            field.placeholder = placeholder;
            field.targetGraphic = go.GetComponent<Image>();
            return field;
        }

        private static void SetAnchoredBox(RectTransform rt, float x, float y, float width, float height)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(width, height);
        }

        private static void StretchFull(RectTransform rt, float padX = 0f, float padY = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padX, padY);
            rt.offsetMax = new Vector2(-padX, -padY);
        }

        private static Sprite CreateCircleSprite(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            float half = (size - 1) * 0.5f;
            float radius = half - 1f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - half;
                    float dy = y - half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(radius - dist + 0.75f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateRoundedRectSprite(int size, int cornerRadius)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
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

        // ------------------------------------------------------------------
        // Interactive Touch / Pointer Components
        // ------------------------------------------------------------------

        private class VirtualJoystickPad : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
        {
            private RectTransform _padRect;
            private RectTransform _knobRect;
            private float _maxRadius = 72f;
            private int _activePointerId = int.MinValue;

            public void Configure(RectTransform padRect, RectTransform knobRect, float maxRadius)
            {
                _padRect = padRect;
                _knobRect = knobRect;
                _maxRadius = maxRadius;
            }

            public void OnPointerDown(PointerEventData eventData)
            {
                if (_activePointerId != int.MinValue)
                {
                    return;
                }

                _activePointerId = eventData.pointerId;
                UpdateJoystick(eventData);
            }

            public void OnDrag(PointerEventData eventData)
            {
                if (eventData.pointerId != _activePointerId)
                {
                    return;
                }

                UpdateJoystick(eventData);
            }

            public void OnPointerUp(PointerEventData eventData)
            {
                if (eventData.pointerId != _activePointerId)
                {
                    return;
                }

                ResetJoystick();
            }

            private void OnDisable()
            {
                ResetJoystick();
            }

            private void UpdateJoystick(PointerEventData eventData)
            {
                if (_padRect == null)
                {
                    return;
                }

                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    _padRect, eventData.position, eventData.pressEventCamera, out Vector2 localPos))
                {
                    Vector2 clamped = Vector2.ClampMagnitude(localPos, _maxRadius);
                    if (_knobRect != null)
                    {
                        _knobRect.anchoredPosition = clamped;
                    }

                    Vector2 normalized = clamped / _maxRadius;
                    GameInputBridge.Instance?.SetVirtualMove(normalized);
                }
            }

            private void ResetJoystick()
            {
                _activePointerId = int.MinValue;
                if (_knobRect != null)
                {
                    _knobRect.anchoredPosition = Vector2.zero;
                }

                GameInputBridge.Instance?.SetVirtualMove(Vector2.zero);
            }
        }

        private class TouchLookPad : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
        {
            private int _activePointerId = int.MinValue;

            public void OnPointerDown(PointerEventData eventData)
            {
                if (_activePointerId == int.MinValue)
                {
                    _activePointerId = eventData.pointerId;
                }
            }

            public void OnDrag(PointerEventData eventData)
            {
                if (eventData.pointerId == _activePointerId)
                {
                    GameInputBridge.Instance?.AddTouchLookDelta(eventData.delta);
                }
            }

            public void OnPointerUp(PointerEventData eventData)
            {
                if (eventData.pointerId == _activePointerId)
                {
                    _activePointerId = int.MinValue;
                }
            }

            private void OnDisable()
            {
                _activePointerId = int.MinValue;
            }
        }

        private class HoldButtonHandler : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
        {
            private Image _image;
            private Color _normalColor;
            private Action<bool> _onHeldChanged;
            private int _activePointerId = int.MinValue;

            public void Configure(Image image, Color normalColor, Action<bool> onHeldChanged)
            {
                _image = image;
                _normalColor = normalColor;
                _onHeldChanged = onHeldChanged;
            }

            public void OnPointerDown(PointerEventData eventData)
            {
                if (_activePointerId != int.MinValue)
                {
                    return;
                }

                _activePointerId = eventData.pointerId;
                if (_image != null)
                {
                    _image.color = new Color(
                        _normalColor.r * 0.78f,
                        _normalColor.g * 0.78f,
                        _normalColor.b * 0.78f,
                        1f);
                }

                _onHeldChanged?.Invoke(true);
            }

            public void OnPointerUp(PointerEventData eventData)
            {
                if (eventData.pointerId != _activePointerId)
                {
                    return;
                }

                Release();
            }

            private void OnDisable()
            {
                if (_activePointerId != int.MinValue)
                {
                    Release();
                }
            }

            private void Release()
            {
                _activePointerId = int.MinValue;
                if (_image != null)
                {
                    _image.color = _normalColor;
                }

                _onHeldChanged?.Invoke(false);
            }
        }

        /// <summary>
        /// Fires the action immediately on PointerDown for zero-latency mobile taps while still
        /// honoring programmatic Button.onClick.Invoke() calls without double-firing on a touch click.
        /// </summary>
        private class InstantTapButtonHandler : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
        {
            private Action _onPressed;
            private bool _triggeredOnPointerDown;
            private int _lastPointerUpFrame = -1;

            public void Configure(Button button, Action onPressed)
            {
                _onPressed = onPressed;
                if (button != null)
                {
                    button.onClick.AddListener(HandleButtonClick);
                }
            }

            public void OnPointerDown(PointerEventData eventData)
            {
                _triggeredOnPointerDown = true;
                _onPressed?.Invoke();
            }

            public void OnPointerUp(PointerEventData eventData)
            {
                _lastPointerUpFrame = Time.frameCount;
            }

            private void OnDisable()
            {
                _triggeredOnPointerDown = false;
                _lastPointerUpFrame = -1;
            }

            private void HandleButtonClick()
            {
                if (_triggeredOnPointerDown && _lastPointerUpFrame == Time.frameCount)
                {
                    _triggeredOnPointerDown = false;
                    return;
                }

                _triggeredOnPointerDown = false;
                _onPressed?.Invoke();
            }
        }
    }
}
