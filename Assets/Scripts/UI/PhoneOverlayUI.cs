using System;
using System.Collections.Generic;
using PRJ3.Mobile;
using PRJ3.Networking;
using PRJ3.Player;
using PRJ3.Simulator;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace PRJ3.UI
{
    /// <summary>
    /// Sleek vertical smartphone overlay docked right-center (340 x 560 inside SafeAreaFitter, sortingOrder 35).
    /// Toggled via [P] key (New Input System) or the HUD Phone button.
    /// Provides 4 apps:
    /// 1. Tin nhắn (Linh &amp; Co-op teammate live chat via NGO CustomMessagingManager / local fallback)
    /// 2. Danh bạ &amp; Gọi điện (Linh, Co-op Slot 2/3 online status + ping/call, Goldmoon Manager)
    /// 3. Ví tiền &amp; Nợ (CashVnd, TotalCommissionVnd 6%, DebtVnd + instant Repay Debt)
    /// 4. Tiện ích / Camera LED (quick LED Photo Mode launcher + West Hanoi quick handbook)
    /// </summary>
    public class PhoneOverlayUI : MonoBehaviour
    {
        public static PhoneOverlayUI Instance { get; private set; }

        public bool IsOpen { get; private set; }
        public int ActiveTabIndex => (int)_activeTab;
        public bool IsCompanyGroupTabActive => _activeMessageSubTab == MessageSubTab.CompanyGroup;

        private enum PhoneTab
        {
            Messages = 0,
            Contacts = 1,
            Wallet = 2,
            Utilities = 3
        }

        private enum MessageSubTab
        {
            LinhAndCoop = 0,
            CompanyGroup = 1
        }

        // Modern dark-glass smartphone palette
        private static readonly Color DimBackdropColor = new Color(0.01f, 0.02f, 0.05f, 0.24f);
        private static readonly Color BezelColor = new Color(0.11f, 0.14f, 0.20f, 0.99f);
        private static readonly Color ScreenBgColor = new Color(0.05f, 0.07f, 0.11f, 0.99f);
        private static readonly Color StatusBarBgColor = new Color(0.04f, 0.05f, 0.09f, 1f);
        private static readonly Color CardBgColor = new Color(0.10f, 0.13f, 0.20f, 0.96f);
        private static readonly Color CardInnerColor = new Color(0.08f, 0.10f, 0.16f, 0.96f);
        private static readonly Color TabBarBgColor = new Color(0.06f, 0.08f, 0.13f, 1f);
        private static readonly Color GoldAccent = new Color(0.96f, 0.74f, 0.22f, 1f);
        private static readonly Color CyanAccent = new Color(0.18f, 0.66f, 0.92f, 1f);
        private static readonly Color SuccessGreen = new Color(0.18f, 0.72f, 0.44f, 1f);
        private static readonly Color WarningAmber = new Color(0.92f, 0.56f, 0.16f, 1f);
        private static readonly Color DangerRed = new Color(0.84f, 0.26f, 0.26f, 1f);
        private static readonly Color PinkLinh = new Color(0.86f, 0.36f, 0.52f, 1f);
        private static readonly Color CoopTeal = new Color(0.14f, 0.58f, 0.62f, 1f);
        private static readonly Color SelfBubbleBlue = new Color(0.14f, 0.44f, 0.76f, 0.96f);
        private static readonly Color NeutralBtn = new Color(0.19f, 0.24f, 0.33f, 0.96f);
        private static readonly Color TextPrimary = new Color(0.96f, 0.97f, 1f, 1f);
        private static readonly Color TextMuted = new Color(0.68f, 0.75f, 0.84f, 1f);

        private const string PhoneChatMessageName = "PRJ3_PhoneChat";
        private const string PhoneCallPingMessageName = "PRJ3_PhonePing";

        private bool _built;
        private Font _font;
        private Sprite _roundedSprite;
        private Texture2D _roundedTexture;

        private GameObject _rootBackdrop;
        private Text _statusTimeText;
        private Text _statusWeatherText;
        private Text _statusSignalText;

        private PhoneTab _activeTab = PhoneTab.Messages;
        private readonly Image[] _tabBgImgs = new Image[4];
        private readonly Text[] _tabLabels = new Text[4];
        private readonly GameObject[] _tabPanels = new GameObject[4];

        // Tab 1: Messages (Linh & Co-op | Nhóm Goldmoon)
        private MessageSubTab _activeMessageSubTab = MessageSubTab.LinhAndCoop;
        private Image _subTabLinhBg;
        private Text _subTabLinhLabel;
        private Image _subTabCompanyBg;
        private Text _subTabCompanyLabel;
        private GameObject _companyLeaveBadgeDot;
        private Text _chatHeaderTitleText;
        private Text _chatHeaderCountText;
        private ScrollRect _chatScrollRect;
        private RectTransform _chatScrollRectTransform;
        private RectTransform _chatContentRect;
        private InputField _chatInputField;
        private Text _chatInputPlaceholder;
        private GameObject _morningLeaveCardObj;
        private Text _leaveQuotaText;
        private Text _leavePreviewText;
        private InputField _leaveReasonInputField;
        private int _renderedMessageCount = -1;
        private MessageSubTab _renderedSubTab = MessageSubTab.LinhAndCoop;
        private bool _renderedCanRequestLeave;
        private bool _renderedOnApprovedLeave;
        private int _renderedLeaveDaysUsed = -1;
        private float _lastLinhAutoReplyTime = -999f;

        // Tab 2: Contacts & Calls
        private GameObject _activeCallBanner;
        private Image _activeCallBannerBg;
        private Text _activeCallTitleText;
        private Text _activeCallBodyText;
        private float _activeCallHideAt;
        private Text _contactLinhStatusText;
        private Text _contactCoop2StatusText;
        private Text _contactCoop3StatusText;
        private Text _contactManagerStatusText;

        // Tab 3: Wallet & Debt
        private Text _walletCashText;
        private Text _walletCommissionText;
        private Text _walletDebtText;
        private Button _repayDebtBtn;
        private Text _repayDebtBtnLabel;
        private Text _walletFeedbackText;

        // Tab 4: Utilities & LED Camera
        private Text _ledCameraStatusText;
        private Button _ledCameraLaunchBtn;
        private Text _ledCameraBtnLabel;

        // Subscriptions & NGO Bridge
        private GoldmoonGameState _subscribedState;
        private CoopSessionManager _subscribedCoop;
        private NetworkManager _registeredNgoManager;
        private bool _messagesDirty = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
        }

        public static PhoneOverlayUI EnsureInstance()
        {
            if (Instance != null)
            {
                return Instance;
            }

            Instance = FindFirstObjectByType<PhoneOverlayUI>();
            if (Instance == null && Application.isPlaying)
            {
                GameObject go = new GameObject("PhoneOverlayUI");
                Instance = go.AddComponent<PhoneOverlayUI>();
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
            _rootBackdrop.SetActive(false);
            IsOpen = false;
            TrySubscribeSingletons();
        }

        private void OnEnable()
        {
            TrySubscribeSingletons();
            TryRegisterCoopPhoneBridge();
        }

        private void OnDisable()
        {
            UnsubscribeSingletons();
            UnregisterCoopPhoneBridge();
        }

        private void OnDestroy()
        {
            UnsubscribeSingletons();
            UnregisterCoopPhoneBridge();

            if (IsOpen)
            {
                IsOpen = false;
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
            if (_subscribedState == null || _subscribedCoop == null)
            {
                TrySubscribeSingletons();
            }

            TryRegisterCoopPhoneBridge();
            HandleHotkeys();

            if (!IsOpen)
            {
                return;
            }

            // Auto-close phone if a higher-priority full modal takes over (e.g. Month End or Police Stop)
            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (state != null && state.IsMonthEnded)
            {
                Close();
                return;
            }

            if (ShopAndServiceModalsUI.Instance != null && ShopAndServiceModalsUI.Instance.IsPoliceModalOpen)
            {
                Close();
                return;
            }

            RefreshStatusBar();
            RefreshActiveTabLive();

            if (_activeCallBanner != null && _activeCallBanner.activeSelf && Time.unscaledTime >= _activeCallHideAt)
            {
                _activeCallBanner.SetActive(false);
            }
        }

        // ------------------------------------------------------------------
        // Public API
        // ------------------------------------------------------------------

        public void Toggle()
        {
            if (IsOpen)
            {
                Close();
            }
            else
            {
                Open();
            }
        }

        public void Open()
        {
            OpenTab((int)_activeTab);
        }

        public void OpenTab(int tabIndex)
        {
            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (state != null && state.IsMonthEnded)
            {
                return;
            }

            if (ShopAndServiceModalsUI.Instance != null && ShopAndServiceModalsUI.Instance.IsBlockingModalOpen)
            {
                return;
            }

            if (GoldmoonLaptopUI.Instance != null && GoldmoonLaptopUI.Instance.IsOpen)
            {
                return;
            }

            LedPhotoCaptureController photo = LedPhotoCaptureController.Instance;
            if (photo != null && photo.IsCameraModeActive)
            {
                photo.ExitPhotoMode();
            }

            TrySubscribeSingletons();
            IsOpen = true;
            if (_rootBackdrop != null)
            {
                _rootBackdrop.SetActive(true);
            }

            SelectTab((PhoneTab)Mathf.Clamp(tabIndex, 0, 3));
            _messagesDirty = true;
            RefreshStatusBar();
            RefreshActiveTabLive();
            SimulatorHudOverlay.SyncInputAndPauseState();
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

            SimulatorHudOverlay.SyncInputAndPauseState();
        }

        /// <summary>
        /// Opens the smartphone directly onto Tab 0 (Tin nhắn) with the "Nhóm Goldmoon" sub-tab active.
        /// </summary>
        public void OpenCompanyGroupTab()
        {
            _activeMessageSubTab = MessageSubTab.CompanyGroup;
            _messagesDirty = true;

            if (!IsOpen)
            {
                OpenTab((int)PhoneTab.Messages);
            }
            else
            {
                SelectTab(PhoneTab.Messages);
            }

            SelectMessageSubTab(MessageSubTab.CompanyGroup);
        }

        /// <summary>
        /// Submits a morning company leave request through GoldmoonGameState and immediately refreshes
        /// &amp; scrolls the Nhóm Goldmoon chat thread to show both the formatted request and Manager reply.
        /// </summary>
        public bool SendLeaveRequestFromPhone(string reason)
        {
            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (state == null)
            {
                return false;
            }

            bool ok = state.RequestMorningLeave(reason, out _, out _);
            _activeMessageSubTab = MessageSubTab.CompanyGroup;

            if (ok && _leaveReasonInputField != null)
            {
                _leaveReasonInputField.text = string.Empty;
                UpdateLeavePreviewText(string.Empty);
            }
            else if (!ok && !state.CanRequestMorningLeave(out string cantReason) && !string.IsNullOrWhiteSpace(cantReason))
            {
                SimulatorHudOverlay.Instance?.ShowToast(cantReason);
            }

            _messagesDirty = true;
            UpdateMessageSubTabVisuals();
            RefreshMessagesTab();
            return ok;
        }

        /// <summary>
        /// Sends a chat message from the local player to the active phone thread (Linh &amp; Co-op or Nhóm Goldmoon).
        /// </summary>
        public void SendPhoneMessage(string rawText)
        {
            string trimmed = string.IsNullOrWhiteSpace(rawText) ? string.Empty : rawText.Trim();
            if (string.IsNullOrEmpty(trimmed))
            {
                return;
            }

            if (trimmed.Length > 180)
            {
                trimmed = trimmed.Substring(0, 180);
            }

            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (_activeMessageSubTab == MessageSubTab.CompanyGroup)
            {
                if (state != null)
                {
                    state.AddPhoneMessage("Mạnh (Sales)", trimmed, isCoopPeer: false, isCompanyGroup: true);
                }
            }
            else
            {
                if (state != null)
                {
                    state.AddPhoneMessage("Bạn", trimmed, isCoopPeer: false);
                }

                // Broadcast over NGO CustomMessagingManager when in an active Co-op session
                bool sentOverNetwork = BroadcastCoopPhoneChat(trimmed);

                // Friendly local reply from Linh when playing solo or addressing Linh
                if (!sentOverNetwork && state != null && Time.unscaledTime - _lastLinhAutoReplyTime > 8f)
                {
                    _lastLinhAutoReplyTime = Time.unscaledTime;
                    string reply = BuildContextualLinhReply(trimmed, state);
                    state.AddPhoneMessage("Linh", reply, isCoopPeer: false);
                }
            }

            if (_chatInputField != null)
            {
                _chatInputField.text = string.Empty;
            }

            _messagesDirty = true;
            RefreshMessagesTab();
        }

        /// <summary>
        /// Triggers an outgoing call or Co-op ping card inside the Contacts tab.
        /// </summary>
        public void TriggerCallContact(string contactName, string statusNote)
        {
            if (_activeCallBanner != null)
            {
                _activeCallBanner.SetActive(true);
                _activeCallHideAt = Time.unscaledTime + 7.5f;
            }

            if (_activeCallTitleText != null)
            {
                _activeCallTitleText.text = $"ĐANG GỌI: {contactName.ToUpperInvariant()}";
            }

            if (_activeCallBodyText != null)
            {
                _activeCallBodyText.text = statusNote;
            }

            if (_activeCallBannerBg != null)
            {
                _activeCallBannerBg.color = contactName.IndexOf("Linh", StringComparison.OrdinalIgnoreCase) >= 0
                    ? new Color(0.46f, 0.16f, 0.28f, 0.96f)
                    : new Color(0.10f, 0.30f, 0.44f, 0.96f);
            }

            SimulatorHudOverlay.Instance?.ShowToast($"Điện thoại: {contactName} — {statusNote}");
        }

        // ------------------------------------------------------------------
        // Input & Subscriptions
        // ------------------------------------------------------------------

        private void HandleHotkeys()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null)
            {
                return;
            }

            bool typing = IsTypingInInputField();

            if (IsOpen && kb.escapeKey.wasPressedThisFrame)
            {
                Close();
                return;
            }

            if (IsOpen && _activeTab == PhoneTab.Messages &&
                (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
            {
                if (_leaveReasonInputField != null && _leaveReasonInputField.isFocused)
                {
                    SendLeaveRequestFromPhone(_leaveReasonInputField.text);
                    return;
                }

                if (_chatInputField != null && _chatInputField.isFocused)
                {
                    SendPhoneMessage(_chatInputField.text);
                    return;
                }
            }

            if (!typing && kb.pKey.wasPressedThisFrame)
            {
                if (IsOpen)
                {
                    Close();
                }
                else
                {
                    // Do not pop open on top of Laptop, Opening Screen, Police/Shop modals, or Client Meeting
                    bool otherModalOpen =
                        (GoldmoonLaptopUI.Instance != null && GoldmoonLaptopUI.Instance.IsOpen) ||
                        (ShopAndServiceModalsUI.Instance != null && ShopAndServiceModalsUI.Instance.IsBlockingModalOpen) ||
                        (SimulatorHudOverlay.Instance != null && SimulatorHudOverlay.Instance.IsBlockingModalOpen);

                    if (!otherModalOpen)
                    {
                        Open();
                    }
                }
            }
        }

        private void TrySubscribeSingletons()
        {
            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (state != null && state != _subscribedState)
            {
                if (_subscribedState != null)
                {
                    _subscribedState.StateChanged -= HandleExternalStateChanged;
                }

                _subscribedState = state;
                _subscribedState.StateChanged += HandleExternalStateChanged;
                _messagesDirty = true;
            }

            CoopSessionManager coop = CoopSessionManager.Instance;
            if (coop != null && coop != _subscribedCoop)
            {
                if (_subscribedCoop != null)
                {
                    _subscribedCoop.StateChanged -= HandleExternalStateChanged;
                }

                _subscribedCoop = coop;
                _subscribedCoop.StateChanged += HandleExternalStateChanged;
            }
        }

        private void UnsubscribeSingletons()
        {
            if (_subscribedState != null)
            {
                _subscribedState.StateChanged -= HandleExternalStateChanged;
                _subscribedState = null;
            }

            if (_subscribedCoop != null)
            {
                _subscribedCoop.StateChanged -= HandleExternalStateChanged;
                _subscribedCoop = null;
            }
        }

        private void HandleExternalStateChanged()
        {
            _messagesDirty = true;
            if (IsOpen)
            {
                RefreshActiveTabLive();
            }
        }

        // ------------------------------------------------------------------
        // Co-op Phone Bridge (NGO 2.14 CustomMessagingManager + Local Fallback)
        // ------------------------------------------------------------------

        private void TryRegisterCoopPhoneBridge()
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsListening || nm.CustomMessagingManager == null)
            {
                if (_registeredNgoManager != null)
                {
                    _registeredNgoManager = null;
                }
                return;
            }

            if (_registeredNgoManager == nm)
            {
                return;
            }

            UnregisterCoopPhoneBridge();
            _registeredNgoManager = nm;
            try
            {
                _registeredNgoManager.CustomMessagingManager.RegisterNamedMessageHandler(PhoneChatMessageName, OnReceiveCoopPhoneChat);
                _registeredNgoManager.CustomMessagingManager.RegisterNamedMessageHandler(PhoneCallPingMessageName, OnReceiveCoopCallPing);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[PhoneOverlayUI] CoopPhoneBridge register skipped: {ex.Message}");
            }
        }

        private void UnregisterCoopPhoneBridge()
        {
            if (_registeredNgoManager == null)
            {
                return;
            }

            try
            {
                if (_registeredNgoManager.CustomMessagingManager != null)
                {
                    _registeredNgoManager.CustomMessagingManager.UnregisterNamedMessageHandler(PhoneChatMessageName);
                    _registeredNgoManager.CustomMessagingManager.UnregisterNamedMessageHandler(PhoneCallPingMessageName);
                }
            }
            catch
            {
                // Ignore teardown races during NetworkManager shutdown
            }

            _registeredNgoManager = null;
        }

        private bool BroadcastCoopPhoneChat(string body)
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsListening || nm.CustomMessagingManager == null)
            {
                return false;
            }

            int players = CoopSessionManager.Instance != null ? CoopSessionManager.Instance.ConnectedPlayerCount : 1;
            if (players <= 1)
            {
                return false;
            }

            string senderLabel = GetLocalCoopSenderLabel(nm);
            int writeSize = FastBufferWriter.GetWriteSize(senderLabel) + FastBufferWriter.GetWriteSize(body) + 16;
            using (FastBufferWriter writer = new FastBufferWriter(writeSize, Allocator.Temp))
            {
                writer.WriteValueSafe(senderLabel);
                writer.WriteValueSafe(body);

                if (nm.IsServer)
                {
                    nm.CustomMessagingManager.SendNamedMessageToAll(PhoneChatMessageName, writer, NetworkDelivery.ReliableSequenced);
                }
                else
                {
                    nm.CustomMessagingManager.SendNamedMessage(PhoneChatMessageName, NetworkManager.ServerClientId, writer, NetworkDelivery.ReliableSequenced);
                }
            }

            return true;
        }

        private bool BroadcastCoopCallPing(int targetSlot)
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsListening || nm.CustomMessagingManager == null)
            {
                return false;
            }

            string senderLabel = GetLocalCoopSenderLabel(nm);
            string pingText = $"{senderLabel} vừa nháy máy gọi Slot {targetSlot}!";
            int writeSize = FastBufferWriter.GetWriteSize(senderLabel) + FastBufferWriter.GetWriteSize(pingText) + 16;
            using (FastBufferWriter writer = new FastBufferWriter(writeSize, Allocator.Temp))
            {
                writer.WriteValueSafe(senderLabel);
                writer.WriteValueSafe(pingText);

                if (nm.IsServer)
                {
                    nm.CustomMessagingManager.SendNamedMessageToAll(PhoneCallPingMessageName, writer, NetworkDelivery.ReliableSequenced);
                }
                else
                {
                    nm.CustomMessagingManager.SendNamedMessage(PhoneCallPingMessageName, NetworkManager.ServerClientId, writer, NetworkDelivery.ReliableSequenced);
                }
            }

            return true;
        }

        private void OnReceiveCoopPhoneChat(ulong senderClientId, FastBufferReader reader)
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null) return;

            reader.ReadValueSafe(out string senderLabel);
            reader.ReadValueSafe(out string body);

            if (string.IsNullOrWhiteSpace(body)) return;

            // Server relays client chat to all other connected peers
            if (nm.IsServer && senderClientId != nm.LocalClientId)
            {
                int writeSize = FastBufferWriter.GetWriteSize(senderLabel) + FastBufferWriter.GetWriteSize(body) + 16;
                using (FastBufferWriter relay = new FastBufferWriter(writeSize, Allocator.Temp))
                {
                    relay.WriteValueSafe(senderLabel);
                    relay.WriteValueSafe(body);
                    IReadOnlyList<ulong> ids = nm.ConnectedClientsIds;
                    for (int i = 0; i < ids.Count; i++)
                    {
                        ulong targetId = ids[i];
                        if (targetId != senderClientId && targetId != nm.LocalClientId)
                        {
                            nm.CustomMessagingManager.SendNamedMessage(PhoneChatMessageName, targetId, relay, NetworkDelivery.ReliableSequenced);
                        }
                    }
                }
            }

            if (senderClientId == nm.LocalClientId)
            {
                return;
            }

            string safeSender = string.IsNullOrWhiteSpace(senderLabel) ? "Đồng đội Co-op" : senderLabel;
            GoldmoonGameState.Instance?.AddPhoneMessage(safeSender, body, isCoopPeer: true);
            SimulatorHudOverlay.Instance?.ShowToast($"Tin nhắn mới từ {safeSender}: {body}");
            _messagesDirty = true;
            if (IsOpen && _activeTab == PhoneTab.Messages)
            {
                RefreshMessagesTab();
            }
        }

        private void OnReceiveCoopCallPing(ulong senderClientId, FastBufferReader reader)
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null) return;

            reader.ReadValueSafe(out string senderLabel);
            reader.ReadValueSafe(out string pingText);

            if (nm.IsServer && senderClientId != nm.LocalClientId)
            {
                int writeSize = FastBufferWriter.GetWriteSize(senderLabel) + FastBufferWriter.GetWriteSize(pingText) + 16;
                using (FastBufferWriter relay = new FastBufferWriter(writeSize, Allocator.Temp))
                {
                    relay.WriteValueSafe(senderLabel);
                    relay.WriteValueSafe(pingText);
                    IReadOnlyList<ulong> ids = nm.ConnectedClientsIds;
                    for (int i = 0; i < ids.Count; i++)
                    {
                        ulong targetId = ids[i];
                        if (targetId != senderClientId && targetId != nm.LocalClientId)
                        {
                            nm.CustomMessagingManager.SendNamedMessage(PhoneCallPingMessageName, targetId, relay, NetworkDelivery.ReliableSequenced);
                        }
                    }
                }
            }

            if (senderClientId == nm.LocalClientId)
            {
                return;
            }

            GoldmoonGameState.Instance?.AddPhoneMessage(senderLabel, $"[Nháy máy] {pingText}", isCoopPeer: true);
            SimulatorHudOverlay.Instance?.ShowToast(pingText);
            _messagesDirty = true;
        }

        private static string GetLocalCoopSenderLabel(NetworkManager nm)
        {
            int slot = 1;
            NetworkPlayerController local = NetworkPlayerController.LocalInstance;
            if (local != null && local.SlotIndex != null)
            {
                slot = local.SlotIndex.Value + 1;
            }
            else if (CoopSessionManager.Instance != null && nm != null)
            {
                slot = CoopSessionManager.Instance.GetAssignedSlot(nm.LocalClientId) + 1;
            }

            return $"Đồng đội Slot {slot}";
        }

        private static string BuildContextualLinhReply(string message, GoldmoonGameState state)
        {
            string lower = message.ToLowerInvariant();
            if (lower.Contains("phở") || lower.Contains("ăn") || lower.Contains("đói"))
            {
                return "Anh nhớ ghé quán Phở Bò 789 ăn no nha, đừng để đói tụt sức đó!";
            }

            if (lower.Contains("xăng") || lower.Contains("xe"))
            {
                return "Cây xăng Lê Quang Đạo ngay trên đường đi đó anh, nhớ đổ đầy bình kẻo phải dắt xe nha!";
            }

            if (lower.Contains("csgt") || lower.Contains("công an") || lower.Contains("phạt"))
            {
                return "Hic anh chạy đúng chiều Phạm Hùng & Hoàng Quốc Việt thôi nha, 3 chốt CSGT đứng gắt lắm!";
            }

            if (lower.Contains("hợp đồng") || lower.Contains("khách") || lower.Contains("led") || lower.Contains("chốt"))
            {
                return "Cố lên anh Sale Goldmoon ơi! Chốt được HĐ LED có 6% hoa hồng tối nay mình ăn ngon nhé!";
            }

            if (state.IsLinhRidingWithPlayer)
            {
                return "Em đang ngồi ngay sau lưng anh nè, chạy cẩn thận đừng đánh lái gắt nha anh!";
            }

            if (state.TimeOfDayHours >= 17.0f && state.Today != null && !state.Today.PickedUpLinh)
            {
                return "Em sắp tan ca ở Đình Thôn rồi, lát anh chạy qua đón em về Phú Đô nhé!";
            }

            return "Em nhận được tin rồi anh ơi! Đi làm vui vẻ và cẩn thận ngoài đường Hà Nội nha!";
        }

        // ------------------------------------------------------------------
        // Canvas & Smartphone Frame Construction
        // ------------------------------------------------------------------

        private void BuildCanvasHierarchy()
        {
            GameObject canvasObj = new GameObject("PhoneOverlayCanvas");
            canvasObj.transform.SetParent(transform, false);

            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 35;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasObj.AddComponent<GraphicRaycaster>();

            _rootBackdrop = CreateUiObject("PhoneBackdrop", canvasObj.transform);
            StretchFull(_rootBackdrop.GetComponent<RectTransform>());

            // Sibling dismiss scrim behind smartphone so clicking empty space inside the phone NEVER bubbles to close
            GameObject dismissScrim = CreateUiObject("DismissScrim", _rootBackdrop.transform);
            StretchFull(dismissScrim.GetComponent<RectTransform>());
            Image dimImg = dismissScrim.AddComponent<Image>();
            dimImg.color = DimBackdropColor;
            dimImg.raycastTarget = true;

            Button backdropCloseBtn = dismissScrim.AddComponent<Button>();
            backdropCloseBtn.transition = Selectable.Transition.None;
            backdropCloseBtn.onClick.AddListener(Close);

            GameObject safeRoot = CreateUiObject("SafeAreaRoot", _rootBackdrop.transform);
            StretchFull(safeRoot.GetComponent<RectTransform>());
            safeRoot.AddComponent<SafeAreaFitter>();

            // Sleek vertical smartphone frame docked right-center (340 x 560)
            GameObject bezel = CreateRoundedPanel("SmartphoneFrame", safeRoot.transform, BezelColor);
            RectTransform bezelRt = bezel.GetComponent<RectTransform>();
            bezelRt.anchorMin = new Vector2(1f, 0.5f);
            bezelRt.anchorMax = new Vector2(1f, 0.5f);
            bezelRt.pivot = new Vector2(1f, 0.5f);
            bezelRt.anchoredPosition = new Vector2(-28f, -10f);
            bezelRt.sizeDelta = new Vector2(340f, 560f);

            Outline bezelOutline = bezel.AddComponent<Outline>();
            bezelOutline.effectColor = new Color(0.32f, 0.44f, 0.62f, 0.65f);
            bezelOutline.effectDistance = new Vector2(2f, -2f);

            // Inner screen surface
            GameObject screen = CreateRoundedPanel("PhoneScreen", bezel.transform, ScreenBgColor);
            StretchFull(screen.GetComponent<RectTransform>(), 8f, 10f);

            // Subtle speaker notch pill at top center
            GameObject notch = CreateRoundedPanel("DynamicNotch", bezel.transform, new Color(0.03f, 0.04f, 0.06f, 1f));
            RectTransform notchRt = notch.GetComponent<RectTransform>();
            notchRt.anchorMin = new Vector2(0.5f, 1f);
            notchRt.anchorMax = new Vector2(0.5f, 1f);
            notchRt.pivot = new Vector2(0.5f, 1f);
            notchRt.anchoredPosition = new Vector2(0f, -6f);
            notchRt.sizeDelta = new Vector2(86f, 12f);
            notch.GetComponent<Image>().raycastTarget = false;

            BuildStatusBar(screen.transform);
            BuildAppContentHost(screen.transform);
            BuildBottomTabBar(screen.transform);

            // Home gesture indicator pill at bottom
            GameObject homeBar = CreateRoundedPanel("HomeIndicator", bezel.transform, new Color(0.75f, 0.80f, 0.90f, 0.45f));
            RectTransform hbRt = homeBar.GetComponent<RectTransform>();
            hbRt.anchorMin = new Vector2(0.5f, 0f);
            hbRt.anchorMax = new Vector2(0.5f, 0f);
            hbRt.pivot = new Vector2(0.5f, 0f);
            hbRt.anchoredPosition = new Vector2(0f, 4f);
            hbRt.sizeDelta = new Vector2(104f, 4f);
            homeBar.GetComponent<Image>().raycastTarget = false;
        }

        private void BuildStatusBar(Transform screenParent)
        {
            GameObject bar = CreateRoundedPanel("PhoneStatusBar", screenParent, StatusBarBgColor);
            SetTopStretch(bar.GetComponent<RectTransform>(), 0f, 0f, 36f);
            bar.GetComponent<Image>().raycastTarget = false;

            _statusTimeText = CreateLabel("TimeTxt", bar.transform, "07:25", 14, TextAnchor.MiddleLeft, TextPrimary);
            _statusTimeText.fontStyle = FontStyle.Bold;
            RectTransform tRt = _statusTimeText.rectTransform;
            tRt.anchorMin = new Vector2(0f, 0f);
            tRt.anchorMax = new Vector2(0.28f, 1f);
            tRt.offsetMin = new Vector2(10f, 0f);
            tRt.offsetMax = Vector2.zero;
            _statusTimeText.raycastTarget = false;

            _statusWeatherText = CreateLabel("WeatherTxt", bar.transform, "Nắng", 12, TextAnchor.MiddleCenter, GoldAccent);
            _statusWeatherText.fontStyle = FontStyle.Bold;
            RectTransform wRt = _statusWeatherText.rectTransform;
            wRt.anchorMin = new Vector2(0.25f, 0f);
            wRt.anchorMax = new Vector2(0.60f, 1f);
            wRt.offsetMin = Vector2.zero;
            wRt.offsetMax = Vector2.zero;
            _statusWeatherText.raycastTarget = false;

            _statusSignalText = CreateLabel("SignalTxt", bar.transform, "5G  92%", 12, TextAnchor.MiddleRight, SuccessGreen);
            _statusSignalText.fontStyle = FontStyle.Bold;
            RectTransform sRt = _statusSignalText.rectTransform;
            sRt.anchorMin = new Vector2(0.56f, 0f);
            sRt.anchorMax = new Vector2(0.87f, 1f);
            sRt.offsetMin = Vector2.zero;
            sRt.offsetMax = new Vector2(-4f, 0f);
            _statusSignalText.raycastTarget = false;

            Button closeBtn = CreateButton("ClosePhoneBtn", bar.transform, "X", 13, DangerRed, out _);
            RectTransform cRt = closeBtn.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(1f, 0.5f);
            cRt.anchorMax = new Vector2(1f, 0.5f);
            cRt.pivot = new Vector2(1f, 0.5f);
            cRt.anchoredPosition = new Vector2(-6f, 0f);
            cRt.sizeDelta = new Vector2(28f, 24f);
            closeBtn.onClick.AddListener(Close);
        }

        private void BuildAppContentHost(Transform screenParent)
        {
            GameObject host = CreateUiObject("AppContentHost", screenParent);
            RectTransform hostRt = host.GetComponent<RectTransform>();
            hostRt.anchorMin = Vector2.zero;
            hostRt.anchorMax = Vector2.one;
            hostRt.offsetMin = new Vector2(0f, 58f);  // above bottom tab bar
            hostRt.offsetMax = new Vector2(0f, -38f); // below status bar

            _tabPanels[0] = BuildMessagesTab(host.transform);
            _tabPanels[1] = BuildContactsTab(host.transform);
            _tabPanels[2] = BuildWalletTab(host.transform);
            _tabPanels[3] = BuildUtilitiesTab(host.transform);
        }

        private void BuildBottomTabBar(Transform screenParent)
        {
            GameObject bar = CreateRoundedPanel("BottomTabBar", screenParent, TabBarBgColor);
            RectTransform rt = bar.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(0f, 56f);

            HorizontalLayoutGroup hlg = bar.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(6, 6, 6, 6);
            hlg.spacing = 4f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            string[] captions = { "Tin nhắn", "Danh bạ", "Ví tiền", "Tiện ích" };
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                Button btn = CreateButton($"Tab_{i}", bar.transform, captions[i], 13, NeutralBtn, out Text lbl);
                lbl.resizeTextForBestFit = true;
                lbl.resizeTextMinSize = 10;
                lbl.resizeTextMaxSize = 13;
                _tabBgImgs[i] = btn.GetComponent<Image>();
                _tabLabels[i] = lbl;
                btn.onClick.AddListener(() => SelectTab((PhoneTab)idx));
            }
        }

        // ------------------------------------------------------------------
        // Tab 1: Tin nhắn (Linh & Co-op | Nhóm Goldmoon)
        // ------------------------------------------------------------------

        private GameObject BuildMessagesTab(Transform parent)
        {
            GameObject root = CreateUiObject("Tab_Messages", parent);
            StretchFull(root.GetComponent<RectTransform>(), 8f, 4f);

            // Clean 2-pill sub-tab bar at the top: Linh & Co-op | Nhóm Goldmoon
            GameObject subTabBar = CreateUiObject("MsgSubTabBar", root.transform);
            SetTopStretch(subTabBar.GetComponent<RectTransform>(), 0f, 0f, 32f);

            HorizontalLayoutGroup subHlg = subTabBar.AddComponent<HorizontalLayoutGroup>();
            subHlg.spacing = 6f;
            subHlg.padding = new RectOffset(0, 0, 0, 0);
            subHlg.childControlWidth = true;
            subHlg.childControlHeight = true;
            subHlg.childForceExpandWidth = true;
            subHlg.childForceExpandHeight = true;

            Button linhSubBtn = CreateButton("SubTab_LinhCoop", subTabBar.transform, "Linh & Co-op", 12, CyanAccent, out _subTabLinhLabel);
            _subTabLinhBg = linhSubBtn.GetComponent<Image>();
            _subTabLinhLabel.resizeTextForBestFit = true;
            _subTabLinhLabel.resizeTextMinSize = 10;
            _subTabLinhLabel.resizeTextMaxSize = 12;
            linhSubBtn.onClick.AddListener(() => SelectMessageSubTab(MessageSubTab.LinhAndCoop));

            Button companySubBtn = CreateButton("SubTab_CompanyGroup", subTabBar.transform, "Nhóm Goldmoon", 12, NeutralBtn, out _subTabCompanyLabel);
            _subTabCompanyBg = companySubBtn.GetComponent<Image>();
            _subTabCompanyLabel.resizeTextForBestFit = true;
            _subTabCompanyLabel.resizeTextMinSize = 10;
            _subTabCompanyLabel.resizeTextMaxSize = 12;
            companySubBtn.onClick.AddListener(() => SelectMessageSubTab(MessageSubTab.CompanyGroup));

            // Tiny green badge dot on Nhóm Goldmoon pill when morning leave hasn't been used yet
            _companyLeaveBadgeDot = CreateRoundedPanel("LeaveAvailBadge", companySubBtn.transform, SuccessGreen);
            RectTransform badgeRt = _companyLeaveBadgeDot.GetComponent<RectTransform>();
            badgeRt.anchorMin = new Vector2(1f, 1f);
            badgeRt.anchorMax = new Vector2(1f, 1f);
            badgeRt.pivot = new Vector2(1f, 1f);
            badgeRt.anchoredPosition = new Vector2(-5f, -5f);
            badgeRt.sizeDelta = new Vector2(9f, 9f);
            _companyLeaveBadgeDot.GetComponent<Image>().raycastTarget = false;
            Outline badgeOutline = _companyLeaveBadgeDot.AddComponent<Outline>();
            badgeOutline.effectColor = new Color(0.03f, 0.05f, 0.08f, 0.95f);
            badgeOutline.effectDistance = new Vector2(1f, -1f);

            // Compact thread status header
            GameObject header = CreateRoundedPanel("MsgHeader", root.transform, CardBgColor);
            SetTopStretch(header.GetComponent<RectTransform>(), 0f, -36f, 24f);
            header.GetComponent<Image>().raycastTarget = false;

            _chatHeaderTitleText = CreateLabel("Title", header.transform, "Linh & Co-op", 12, TextAnchor.MiddleLeft, GoldAccent);
            _chatHeaderTitleText.fontStyle = FontStyle.Bold;
            _chatHeaderTitleText.resizeTextForBestFit = true;
            _chatHeaderTitleText.resizeTextMinSize = 10;
            _chatHeaderTitleText.resizeTextMaxSize = 12;
            StretchFull(_chatHeaderTitleText.rectTransform, 10f, 1f);
            _chatHeaderTitleText.raycastTarget = false;

            _chatHeaderCountText = CreateLabel("Count", header.transform, "0 tin", 11, TextAnchor.MiddleRight, TextMuted);
            StretchFull(_chatHeaderCountText.rectTransform, 10f, 1f);
            _chatHeaderCountText.raycastTarget = false;

            // Scrollable chat thread
            GameObject scrollObj = CreateRoundedPanel("ChatScroll", root.transform, CardInnerColor);
            _chatScrollRectTransform = scrollObj.GetComponent<RectTransform>();
            _chatScrollRectTransform.anchorMin = Vector2.zero;
            _chatScrollRectTransform.anchorMax = Vector2.one;
            _chatScrollRectTransform.offsetMin = new Vector2(0f, 44f);
            _chatScrollRectTransform.offsetMax = new Vector2(0f, -64f);

            _chatScrollRect = scrollObj.AddComponent<ScrollRect>();
            _chatScrollRect.horizontal = false;
            _chatScrollRect.vertical = true;
            _chatScrollRect.movementType = ScrollRect.MovementType.Clamped;
            _chatScrollRect.scrollSensitivity = 28f;

            GameObject viewport = CreateUiObject("Viewport", scrollObj.transform);
            RectTransform vpRt = viewport.GetComponent<RectTransform>();
            StretchFull(vpRt, 4f, 4f);
            viewport.AddComponent<RectMask2D>();
            _chatScrollRect.viewport = vpRt;

            GameObject content = CreateUiObject("Content", viewport.transform);
            _chatContentRect = content.GetComponent<RectTransform>();
            _chatContentRect.anchorMin = new Vector2(0f, 1f);
            _chatContentRect.anchorMax = new Vector2(1f, 1f);
            _chatContentRect.pivot = new Vector2(0.5f, 1f);
            _chatContentRect.anchoredPosition = Vector2.zero;
            _chatContentRect.sizeDelta = new Vector2(0f, 0f);

            VerticalLayoutGroup vlg = content.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(6, 6, 6, 6);
            vlg.spacing = 6f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            ContentSizeFitter csf = content.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _chatScrollRect.content = _chatContentRect;

            // Sleek compact "Xin nghỉ sáng" card right above composer (visible in Nhóm Goldmoon when CanRequestMorningLeave)
            BuildMorningLeaveCard(root.transform);

            // Bottom composer bar
            GameObject composer = CreateUiObject("Composer", root.transform);
            RectTransform compRt = composer.GetComponent<RectTransform>();
            compRt.anchorMin = new Vector2(0f, 0f);
            compRt.anchorMax = new Vector2(1f, 0f);
            compRt.pivot = new Vector2(0.5f, 0f);
            compRt.anchoredPosition = Vector2.zero;
            compRt.sizeDelta = new Vector2(0f, 38f);

            _chatInputField = CreateInputField("ChatInput", composer.transform, "Nhắn Linh / Co-op...");
            _chatInputPlaceholder = _chatInputField.placeholder as Text;
            RectTransform inRt = _chatInputField.GetComponent<RectTransform>();
            inRt.anchorMin = new Vector2(0f, 0f);
            inRt.anchorMax = new Vector2(1f, 1f);
            inRt.offsetMin = Vector2.zero;
            inRt.offsetMax = new Vector2(-72f, 0f);

            Button sendBtn = CreateButton("SendMsgBtn", composer.transform, "Gửi", 13, CyanAccent, out _);
            RectTransform sbRt = sendBtn.GetComponent<RectTransform>();
            sbRt.anchorMin = new Vector2(1f, 0f);
            sbRt.anchorMax = new Vector2(1f, 1f);
            sbRt.pivot = new Vector2(1f, 0.5f);
            sbRt.anchoredPosition = Vector2.zero;
            sbRt.sizeDelta = new Vector2(66f, 0f);
            sendBtn.onClick.AddListener(() => SendPhoneMessage(_chatInputField.text));

            UpdateMessageSubTabVisuals();
            return root;
        }

        private void BuildMorningLeaveCard(Transform parent)
        {
            _morningLeaveCardObj = CreateRoundedPanel("MorningLeaveCard", parent, new Color(0.08f, 0.14f, 0.19f, 0.98f));
            RectTransform cardRt = _morningLeaveCardObj.GetComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0f, 0f);
            cardRt.anchorMax = new Vector2(1f, 0f);
            cardRt.pivot = new Vector2(0.5f, 0f);
            cardRt.anchoredPosition = new Vector2(0f, 44f);
            cardRt.sizeDelta = new Vector2(0f, 128f);

            Outline cardOutline = _morningLeaveCardObj.AddComponent<Outline>();
            cardOutline.effectColor = new Color(0.18f, 0.72f, 0.44f, 0.58f);
            cardOutline.effectDistance = new Vector2(1.2f, -1.2f);

            // Header strip inside card
            Text titleTxt = CreateLabel("LeaveCardTitle", _morningLeaveCardObj.transform, "XIN NGHỈ SÁNG", 11, TextAnchor.MiddleLeft, SuccessGreen);
            titleTxt.fontStyle = FontStyle.Bold;
            SetTopStretch(titleTxt.rectTransform, 8f, -5f, 16f);
            titleTxt.raycastTarget = false;

            _leaveQuotaText = CreateLabel("LeaveQuota", _morningLeaveCardObj.transform, "Miễn phí: 3/3 ngày", 10, TextAnchor.MiddleRight, TextMuted);
            _leaveQuotaText.fontStyle = FontStyle.Bold;
            SetTopStretch(_leaveQuotaText.rectTransform, 8f, -5f, 16f);
            _leaveQuotaText.raycastTarget = false;

            // Live template preview
            _leavePreviewText = CreateLabel(
                "LeavePreview",
                _morningLeaveCardObj.transform,
                "Mẫu: Dear công ty, em xin nghỉ vì [...], em cảm ơn ạ.",
                11,
                TextAnchor.MiddleLeft,
                new Color(0.95f, 0.90f, 0.74f, 1f));
            _leavePreviewText.resizeTextForBestFit = true;
            _leavePreviewText.resizeTextMinSize = 9;
            _leavePreviewText.resizeTextMaxSize = 11;
            SetTopStretch(_leavePreviewText.rectTransform, 8f, -22f, 30f);
            _leavePreviewText.raycastTarget = false;

            // 3 one-tap quick reason chips
            GameObject chipsRow = CreateUiObject("LeaveQuickChips", _morningLeaveCardObj.transform);
            SetTopStretch(chipsRow.GetComponent<RectTransform>(), 8f, -54f, 26f);

            HorizontalLayoutGroup chipHlg = chipsRow.AddComponent<HorizontalLayoutGroup>();
            chipHlg.spacing = 4f;
            chipHlg.childControlWidth = true;
            chipHlg.childControlHeight = true;
            chipHlg.childForceExpandWidth = true;
            chipHlg.childForceExpandHeight = true;

            string[] quickReasons = { "bị ốm/mệt", "việc gia đình", "xe hỏng/mưa" };
            Color chipBg = new Color(0.14f, 0.25f, 0.34f, 0.98f);
            for (int i = 0; i < quickReasons.Length; i++)
            {
                string reasonText = quickReasons[i];
                Button chipBtn = CreateButton($"LeaveChip_{i}", chipsRow.transform, reasonText, 11, chipBg, out Text chipLbl);
                chipLbl.resizeTextForBestFit = true;
                chipLbl.resizeTextMinSize = 9;
                chipLbl.resizeTextMaxSize = 11;
                StretchFull(chipLbl.rectTransform, 3f, 1f);
                chipBtn.onClick.AddListener(() => OnLeaveQuickChipClicked(reasonText));
            }

            // Bottom reason input + primary Gửi xin nghỉ button
            GameObject actionRow = CreateUiObject("LeaveActionRow", _morningLeaveCardObj.transform);
            RectTransform arRt = actionRow.GetComponent<RectTransform>();
            arRt.anchorMin = new Vector2(0f, 0f);
            arRt.anchorMax = new Vector2(1f, 0f);
            arRt.pivot = new Vector2(0.5f, 0f);
            arRt.anchoredPosition = new Vector2(0f, 7f);
            arRt.sizeDelta = new Vector2(-16f, 32f);

            _leaveReasonInputField = CreateInputField("LeaveReasonInput", actionRow.transform, "Lý do xin nghỉ...");
            _leaveReasonInputField.characterLimit = 90;
            _leaveReasonInputField.onValueChanged.AddListener(UpdateLeavePreviewText);
            RectTransform lrRt = _leaveReasonInputField.GetComponent<RectTransform>();
            lrRt.anchorMin = new Vector2(0f, 0f);
            lrRt.anchorMax = new Vector2(1f, 1f);
            lrRt.offsetMin = Vector2.zero;
            lrRt.offsetMax = new Vector2(-102f, 0f);

            Button submitLeaveBtn = CreateButton("SendLeaveBtn", actionRow.transform, "Gửi xin nghỉ", 12, SuccessGreen, out Text submitLbl);
            submitLbl.resizeTextForBestFit = true;
            submitLbl.resizeTextMinSize = 10;
            submitLbl.resizeTextMaxSize = 12;
            RectTransform slRt = submitLeaveBtn.GetComponent<RectTransform>();
            slRt.anchorMin = new Vector2(1f, 0f);
            slRt.anchorMax = new Vector2(1f, 1f);
            slRt.pivot = new Vector2(1f, 0.5f);
            slRt.anchoredPosition = Vector2.zero;
            slRt.sizeDelta = new Vector2(96f, 0f);
            submitLeaveBtn.onClick.AddListener(() =>
                SendLeaveRequestFromPhone(_leaveReasonInputField != null ? _leaveReasonInputField.text : string.Empty));

            _morningLeaveCardObj.SetActive(false);
        }

        private void SelectMessageSubTab(MessageSubTab subTab)
        {
            _activeMessageSubTab = subTab;
            _messagesDirty = true;
            UpdateMessageSubTabVisuals();
            RefreshMessagesTab();
        }

        private void UpdateMessageSubTabVisuals()
        {
            bool isCompany = _activeMessageSubTab == MessageSubTab.CompanyGroup;

            if (_subTabLinhBg != null)
            {
                _subTabLinhBg.color = isCompany ? NeutralBtn : CyanAccent;
            }

            if (_subTabLinhLabel != null)
            {
                _subTabLinhLabel.color = isCompany ? TextMuted : Color.white;
            }

            if (_subTabCompanyBg != null)
            {
                _subTabCompanyBg.color = isCompany ? SuccessGreen : NeutralBtn;
            }

            if (_subTabCompanyLabel != null)
            {
                _subTabCompanyLabel.color = isCompany ? Color.white : TextMuted;
            }

            if (_chatInputPlaceholder != null)
            {
                _chatInputPlaceholder.text = isCompany ? "Nhắn vào Nhóm Goldmoon..." : "Nhắn Linh / Co-op...";
            }
        }

        private void OnLeaveQuickChipClicked(string chipReason)
        {
            if (_leaveReasonInputField != null)
            {
                _leaveReasonInputField.text = chipReason;
            }

            UpdateLeavePreviewText(chipReason);
        }

        private void UpdateLeavePreviewText(string rawReason)
        {
            if (_leavePreviewText == null)
            {
                return;
            }

            string trimmed = string.IsNullOrWhiteSpace(rawReason) ? string.Empty : rawReason.Trim();
            _leavePreviewText.text = string.IsNullOrEmpty(trimmed)
                ? "Mẫu: Dear công ty, em xin nghỉ vì [...], em cảm ơn ạ."
                : $"Mẫu: Dear công ty, em xin nghỉ vì {trimmed}, em cảm ơn ạ.";
        }

        // ------------------------------------------------------------------
        // Tab 2: Danh bạ & Gọi điện
        // ------------------------------------------------------------------

        private GameObject BuildContactsTab(Transform parent)
        {
            GameObject root = CreateUiObject("Tab_Contacts", parent);
            StretchFull(root.GetComponent<RectTransform>(), 8f, 4f);

            GameObject header = CreateRoundedPanel("ContactsHeader", root.transform, CardBgColor);
            SetTopStretch(header.GetComponent<RectTransform>(), 0f, 0f, 34f);

            Text title = CreateLabel("Title", header.transform, "Danh bạ & Gọi điện Co-op", 14, TextAnchor.MiddleLeft, GoldAccent);
            title.fontStyle = FontStyle.Bold;
            StretchFull(title.rectTransform, 10f, 2f);

            // Active Call Banner (shown when calling/pinging)
            _activeCallBanner = CreateRoundedPanel("ActiveCallBanner", root.transform, new Color(0.10f, 0.30f, 0.44f, 0.96f));
            _activeCallBannerBg = _activeCallBanner.GetComponent<Image>();
            SetTopStretch(_activeCallBanner.GetComponent<RectTransform>(), 0f, -40f, 76f);

            _activeCallTitleText = CreateLabel("CallTitle", _activeCallBanner.transform, "ĐANG GỌI...", 13, TextAnchor.UpperLeft, GoldAccent);
            _activeCallTitleText.fontStyle = FontStyle.Bold;
            SetTopStretch(_activeCallTitleText.rectTransform, 10f, -6f, 20f);

            _activeCallBodyText = CreateLabel("CallBody", _activeCallBanner.transform, string.Empty, 12, TextAnchor.UpperLeft, TextPrimary);
            RectTransform cbRt = _activeCallBodyText.rectTransform;
            cbRt.anchorMin = Vector2.zero;
            cbRt.anchorMax = Vector2.one;
            cbRt.offsetMin = new Vector2(10f, 6f);
            cbRt.offsetMax = new Vector2(-62f, -26f);

            Button endCallBtn = CreateButton("EndCallBtn", _activeCallBanner.transform, "Tắt", 12, DangerRed, out _);
            RectTransform ecRt = endCallBtn.GetComponent<RectTransform>();
            ecRt.anchorMin = new Vector2(1f, 0.5f);
            ecRt.anchorMax = new Vector2(1f, 0.5f);
            ecRt.pivot = new Vector2(1f, 0.5f);
            ecRt.anchoredPosition = new Vector2(-8f, 0f);
            ecRt.sizeDelta = new Vector2(46f, 32f);
            endCallBtn.onClick.AddListener(() => _activeCallBanner.SetActive(false));

            _activeCallBanner.SetActive(false);

            // Contact Cards List
            GameObject listObj = CreateUiObject("ContactsList", root.transform);
            RectTransform listRt = listObj.GetComponent<RectTransform>();
            listRt.anchorMin = Vector2.zero;
            listRt.anchorMax = Vector2.one;
            listRt.offsetMin = new Vector2(0f, 4f);
            listRt.offsetMax = new Vector2(0f, -42f);

            VerticalLayoutGroup vlg = listObj.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 8f;
            vlg.padding = new RectOffset(0, 0, 2, 2);
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            BuildContactCard(
                listObj.transform,
                "Contact_Linh",
                "Linh (Người yêu)",
                "Phòng trọ Tầng 4 Phú Đô",
                PinkLinh,
                "Gọi",
                out _contactLinhStatusText,
                OnCallLinhClicked);

            BuildContactCard(
                listObj.transform,
                "Contact_Coop2",
                "Đồng đội Co-op Slot 2",
                "○ Offline — Mời bạn bằng mã phòng",
                CoopTeal,
                "Nháy máy",
                out _contactCoop2StatusText,
                () => OnCallCoopSlotClicked(2));

            BuildContactCard(
                listObj.transform,
                "Contact_Coop3",
                "Đồng đội Co-op Slot 3",
                "○ Offline — Slot Co-op đang mở",
                CoopTeal,
                "Nháy máy",
                out _contactCoop3StatusText,
                () => OnCallCoopSlotClicked(3));

            BuildContactCard(
                listObj.transform,
                "Contact_Manager",
                "Quản lý Goldmoon",
                "Tầng 18 Cao ốc 789 • KPI >= 1 HĐ/tháng",
                GoldAccent,
                "Gọi",
                out _contactManagerStatusText,
                OnCallManagerClicked);

            // Bring active call banner above cards when displayed
            _activeCallBanner.transform.SetAsLastSibling();

            return root;
        }

        private void BuildContactCard(
            Transform parent,
            string name,
            string contactName,
            string defaultStatus,
            Color accentColor,
            string actionCaption,
            out Text statusLabel,
            UnityEngine.Events.UnityAction onClick)
        {
            GameObject card = CreateRoundedPanel(name, parent, CardBgColor);
            RectTransform rt = card.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(0f, 78f);
            LayoutElement le = card.AddComponent<LayoutElement>();
            le.preferredHeight = 78f;

            // Left accent strip
            GameObject strip = CreateRoundedPanel("Accent", card.transform, accentColor);
            RectTransform sRt = strip.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0f, 0f);
            sRt.anchorMax = new Vector2(0f, 1f);
            sRt.pivot = new Vector2(0f, 0.5f);
            sRt.anchoredPosition = Vector2.zero;
            sRt.sizeDelta = new Vector2(6f, 0f);
            strip.GetComponent<Image>().raycastTarget = false;

            Text nameLbl = CreateLabel("Name", card.transform, contactName, 14, TextAnchor.UpperLeft, TextPrimary);
            nameLbl.fontStyle = FontStyle.Bold;
            RectTransform nRt = nameLbl.rectTransform;
            nRt.anchorMin = new Vector2(0f, 0.5f);
            nRt.anchorMax = new Vector2(1f, 1f);
            nRt.offsetMin = new Vector2(14f, 0f);
            nRt.offsetMax = new Vector2(-88f, -10f);
            nameLbl.raycastTarget = false;

            statusLabel = CreateLabel("Status", card.transform, defaultStatus, 12, TextAnchor.UpperLeft, TextMuted);
            RectTransform stRt = statusLabel.rectTransform;
            stRt.anchorMin = new Vector2(0f, 0f);
            stRt.anchorMax = new Vector2(1f, 0.55f);
            stRt.offsetMin = new Vector2(14f, 8f);
            stRt.offsetMax = new Vector2(-88f, -2f);
            statusLabel.raycastTarget = false;

            Button callBtn = CreateButton("CallBtn", card.transform, actionCaption, 12, SuccessGreen, out _);
            RectTransform bRt = callBtn.GetComponent<RectTransform>();
            bRt.anchorMin = new Vector2(1f, 0.5f);
            bRt.anchorMax = new Vector2(1f, 0.5f);
            bRt.pivot = new Vector2(1f, 0.5f);
            bRt.anchoredPosition = new Vector2(-8f, 0f);
            bRt.sizeDelta = new Vector2(74f, 36f);
            callBtn.onClick.AddListener(onClick);
        }

        // ------------------------------------------------------------------
        // Tab 3: Ví tiền & Nợ
        // ------------------------------------------------------------------

        private GameObject BuildWalletTab(Transform parent)
        {
            GameObject root = CreateUiObject("Tab_Wallet", parent);
            StretchFull(root.GetComponent<RectTransform>(), 8f, 4f);

            // Crisp virtual Goldmoon Bank Card
            GameObject bankCard = CreateRoundedPanel("BankCard", root.transform, new Color(0.12f, 0.16f, 0.25f, 0.98f));
            SetTopStretch(bankCard.GetComponent<RectTransform>(), 0f, 0f, 178f);

            GameObject goldBar = CreateRoundedPanel("GoldAccent", bankCard.transform, GoldAccent);
            SetTopStretch(goldBar.GetComponent<RectTransform>(), 0f, 0f, 6f);
            goldBar.GetComponent<Image>().raycastTarget = false;

            Text cardBrand = CreateLabel("Brand", bankCard.transform, "GOLDMOON PAY • VÍ HÀ NỘI", 12, TextAnchor.MiddleLeft, GoldAccent);
            cardBrand.fontStyle = FontStyle.Bold;
            SetTopStretch(cardBrand.rectTransform, 14f, -12f, 20f);

            Text cashCaption = CreateLabel("CashCap", bankCard.transform, "Tiền mặt hiện có", 12, TextAnchor.MiddleLeft, TextMuted);
            SetTopStretch(cashCaption.rectTransform, 14f, -38f, 18f);

            _walletCashText = CreateLabel("CashVal", bankCard.transform, "1,000,000 đ", 26, TextAnchor.MiddleLeft, TextPrimary);
            _walletCashText.fontStyle = FontStyle.Bold;
            _walletCashText.resizeTextForBestFit = true;
            _walletCashText.resizeTextMinSize = 18;
            _walletCashText.resizeTextMaxSize = 26;
            SetTopStretch(_walletCashText.rectTransform, 14f, -56f, 36f);

            _walletCommissionText = CreateLabel("ComVal", bankCard.transform, "Hoa hồng 6% tích lũy: 0 đ", 13, TextAnchor.MiddleLeft, CyanAccent);
            _walletCommissionText.fontStyle = FontStyle.Bold;
            SetTopStretch(_walletCommissionText.rectTransform, 14f, -104f, 22f);

            _walletDebtText = CreateLabel("DebtVal", bankCard.transform, "Nợ phạt CSGT: 0 đ", 14, TextAnchor.MiddleLeft, TextMuted);
            _walletDebtText.fontStyle = FontStyle.Bold;
            SetTopStretch(_walletDebtText.rectTransform, 14f, -132f, 24f);

            // Repay Debt CTA button
            _repayDebtBtn = CreateButton("RepayDebtBtn", root.transform, "Trả nợ ngay", 15, SuccessGreen, out _repayDebtBtnLabel);
            SetTopStretch(_repayDebtBtn.GetComponent<RectTransform>(), 0f, -188f, 44f);
            _repayDebtBtn.onClick.AddListener(OnRepayDebtClicked);

            _walletFeedbackText = CreateLabel("WalletFeedback", root.transform, string.Empty, 12, TextAnchor.MiddleCenter, GoldAccent);
            SetTopStretch(_walletFeedbackText.rectTransform, 4f, -238f, 34f);

            // Finance quick breakdown card
            GameObject infoBox = CreateRoundedPanel("FinanceGuide", root.transform, CardInnerColor);
            RectTransform iRt = infoBox.GetComponent<RectTransform>();
            iRt.anchorMin = new Vector2(0f, 0f);
            iRt.anchorMax = new Vector2(1f, 1f);
            iRt.offsetMin = new Vector2(0f, 4f);
            iRt.offsetMax = new Vector2(0f, -278f);

            Text guideTxt = CreateLabel(
                "GuideTxt",
                infoBox.transform,
                "THU CHI NHANH:\n" +
                "• Ký HĐ LED: +6% hoa hồng\n" +
                "• Phở 789: 45k  •  Tạp hóa: 10k–25k\n" +
                "• Xăng: 30k (+50%) / Đầy <= 65k\n" +
                "• CSGT: 300k–750k (làm luật nhanh -50%)",
                12,
                TextAnchor.UpperLeft,
                TextMuted);
            StretchFull(guideTxt.rectTransform, 10f, 8f);

            return root;
        }

        // ------------------------------------------------------------------
        // Tab 4: Tiện ích / Camera LED
        // ------------------------------------------------------------------

        private GameObject BuildUtilitiesTab(Transform parent)
        {
            GameObject root = CreateUiObject("Tab_Utilities", parent);
            StretchFull(root.GetComponent<RectTransform>(), 8f, 4f);

            // Camera LED card
            GameObject camCard = CreateRoundedPanel("LedCameraCard", root.transform, CardBgColor);
            SetTopStretch(camCard.GetComponent<RectTransform>(), 0f, 0f, 134f);

            Text camTitle = CreateLabel("CamTitle", camCard.transform, "CAMERA LED", 14, TextAnchor.MiddleLeft, GoldAccent);
            camTitle.fontStyle = FontStyle.Bold;
            SetTopStretch(camTitle.rectTransform, 12f, -8f, 24f);

            _ledCameraStatusText = CreateLabel("CamStatus", camCard.transform, "Lại gần màn LED để chụp nghiệm thu.", 12, TextAnchor.UpperLeft, TextMuted);
            SetTopStretch(_ledCameraStatusText.rectTransform, 12f, -34f, 44f);

            _ledCameraLaunchBtn = CreateButton("LaunchLedCamBtn", camCard.transform, "Mở Camera LED", 14, CyanAccent, out _ledCameraBtnLabel);
            SetTopStretch(_ledCameraLaunchBtn.GetComponent<RectTransform>(), 12f, -84f, 40f);
            _ledCameraLaunchBtn.onClick.AddListener(OnLaunchLedCameraClicked);

            // West Hanoi Quick Guide Card
            GameObject guideCard = CreateRoundedPanel("HanoiQuickGuide", root.transform, CardInnerColor);
            RectTransform gRt = guideCard.GetComponent<RectTransform>();
            gRt.anchorMin = Vector2.zero;
            gRt.anchorMax = Vector2.one;
            gRt.offsetMin = new Vector2(0f, 4f);
            gRt.offsetMax = new Vector2(0f, -142f);

            Text guideHeader = CreateLabel("GuideHead", guideCard.transform, "BẢN ĐỒ NHANH", 13, TextAnchor.MiddleLeft, CyanAccent);
            guideHeader.fontStyle = FontStyle.Bold;
            SetTopStretch(guideHeader.rectTransform, 12f, -8f, 22f);

            Text guideBody = CreateLabel(
                "GuideBody",
                guideCard.transform,
                "• Phú Đô (T4): Ăn sáng, soi gương, thang máy T1 lấy xe.\n" +
                "• Xăng Lê Quang Đạo: Đổ 30k/65k. Hết xăng bấm [F] dắt xe.\n" +
                "• Cao ốc 789: Hầm B1 gửi xe → T1 đổi CCCD → T18 Laptop.\n" +
                "• Phở & Tạp hóa: Ngay sảnh 789.\n" +
                "• CSGT: Đi đúng làn phải Phạm Hùng & Hoàng Quốc Việt.",
                12,
                TextAnchor.UpperLeft,
                TextPrimary);
            RectTransform gbRt = guideBody.rectTransform;
            gbRt.anchorMin = Vector2.zero;
            gbRt.anchorMax = Vector2.one;
            gbRt.offsetMin = new Vector2(12f, 8f);
            gbRt.offsetMax = new Vector2(-12f, -34f);

            return root;
        }

        // ------------------------------------------------------------------
        // Tab Switching & Live Refreshes
        // ------------------------------------------------------------------

        private void SelectTab(PhoneTab tab)
        {
            _activeTab = tab;
            for (int i = 0; i < 4; i++)
            {
                bool active = i == (int)tab;
                if (_tabPanels[i] != null)
                {
                    _tabPanels[i].SetActive(active);
                }

                if (_tabBgImgs[i] != null)
                {
                    _tabBgImgs[i].color = active ? CyanAccent : NeutralBtn;
                }

                if (_tabLabels[i] != null)
                {
                    _tabLabels[i].color = active ? Color.white : TextMuted;
                }
            }

            if (tab == PhoneTab.Messages)
            {
                _messagesDirty = true;
            }

            RefreshActiveTabLive();
        }

        private void RefreshStatusBar()
        {
            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (_statusTimeText != null)
            {
                _statusTimeText.text = state != null ? state.GetFormattedTime() : "07:25";
            }

            if (_statusWeatherText != null)
            {
                HanoiWeatherAndDayNight weather = HanoiWeatherAndDayNight.Instance;
                string weatherLabel = weather != null ? weather.GetWeatherLabelVi() : "Nắng";
                _statusWeatherText.text = weatherLabel;
                _statusWeatherText.color = (weather != null && weather.IsRaining) ? CyanAccent : GoldAccent;
            }

            if (_statusSignalText != null)
            {
                CoopSessionManager coop = CoopSessionManager.Instance;
                string netTag = (coop != null && coop.IsSessionActive) ? "5G+" : "5G";
                _statusSignalText.text = $"{netTag}  92%";
            }
        }

        private void RefreshActiveTabLive()
        {
            switch (_activeTab)
            {
                case PhoneTab.Messages:
                    RefreshMessagesTab();
                    break;
                case PhoneTab.Contacts:
                    RefreshContactsTab();
                    break;
                case PhoneTab.Wallet:
                    RefreshWalletTab();
                    break;
                case PhoneTab.Utilities:
                    RefreshUtilitiesTab();
                    break;
            }
        }

        private void RefreshMessagesTab()
        {
            GoldmoonGameState state = GoldmoonGameState.Instance;
            List<PhoneMessageEntry> list = state != null ? state.PhoneMessages : null;
            int totalCount = list != null ? list.Count : 0;

            bool isCompanyGroup = _activeMessageSubTab == MessageSubTab.CompanyGroup;
            bool canRequestLeave = state != null && state.CanRequestMorningLeave(out _);
            bool onApprovedLeave = state != null && state.IsOnApprovedLeaveToday;
            int leaveDaysUsed = state != null ? state.LeaveDaysUsedThisMonth : 0;
            int maxFreeLeave = GoldmoonGameState.MaxFreeLeaveDaysPerMonth;

            // Tiny green badge on Nhóm Goldmoon pill whenever morning leave is unused & available
            if (_companyLeaveBadgeDot != null)
            {
                bool showLeaveBadge = state != null && !onApprovedLeave && canRequestLeave && leaveDaysUsed < maxFreeLeave;
                if (_companyLeaveBadgeDot.activeSelf != showLeaveBadge)
                {
                    _companyLeaveBadgeDot.SetActive(showLeaveBadge);
                }
            }

            // Show compact Xin nghỉ sáng card only inside Nhóm Goldmoon when morning leave is allowed
            bool showLeaveCard = isCompanyGroup && canRequestLeave;
            if (_morningLeaveCardObj != null && _morningLeaveCardObj.activeSelf != showLeaveCard)
            {
                _morningLeaveCardObj.SetActive(showLeaveCard);
            }

            if (_chatScrollRectTransform != null)
            {
                float targetBottom = showLeaveCard ? 178f : 44f;
                if (Mathf.Abs(_chatScrollRectTransform.offsetMin.y - targetBottom) > 0.5f)
                {
                    _chatScrollRectTransform.offsetMin = new Vector2(0f, targetBottom);
                }
            }

            if (_leaveQuotaText != null)
            {
                int remaining = Math.Max(0, maxFreeLeave - leaveDaysUsed);
                _leaveQuotaText.text = remaining > 0
                    ? $"Miễn phí: {remaining}/{maxFreeLeave} ngày"
                    : $"Đã dùng {leaveDaysUsed}/{maxFreeLeave} (-100k)";
                _leaveQuotaText.color = remaining > 0 ? TextMuted : WarningAmber;
            }

            if (_chatHeaderTitleText != null)
            {
                if (isCompanyGroup)
                {
                    _chatHeaderTitleText.text = onApprovedLeave
                        ? "Nhóm Goldmoon • Đã xin nghỉ ✓"
                        : $"Nhóm Goldmoon • Phép {leaveDaysUsed}/{maxFreeLeave}";
                    _chatHeaderTitleText.color = onApprovedLeave ? SuccessGreen : GoldAccent;
                }
                else
                {
                    _chatHeaderTitleText.text = "Tin nhắn • Linh & Co-op";
                    _chatHeaderTitleText.color = GoldAccent;
                }
            }

            bool stateFlagsChanged =
                _renderedSubTab != _activeMessageSubTab ||
                _renderedCanRequestLeave != canRequestLeave ||
                _renderedOnApprovedLeave != onApprovedLeave ||
                _renderedLeaveDaysUsed != leaveDaysUsed;

            if (!_messagesDirty && !stateFlagsChanged && totalCount == _renderedMessageCount)
            {
                return;
            }

            _messagesDirty = false;
            _renderedMessageCount = totalCount;
            _renderedSubTab = _activeMessageSubTab;
            _renderedCanRequestLeave = canRequestLeave;
            _renderedOnApprovedLeave = onApprovedLeave;
            _renderedLeaveDaysUsed = leaveDaysUsed;

            UpdateMessageSubTabVisuals();

            List<PhoneMessageEntry> filtered = new List<PhoneMessageEntry>();
            if (list != null)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    PhoneMessageEntry msg = list[i];
                    if (msg == null) continue;
                    if (msg.IsCompanyGroup == isCompanyGroup)
                    {
                        filtered.Add(msg);
                    }
                }
            }

            if (_chatHeaderCountText != null)
            {
                _chatHeaderCountText.text = $"{filtered.Count} tin";
            }

            if (_chatContentRect == null) return;

            for (int i = _chatContentRect.childCount - 1; i >= 0; i--)
            {
                Destroy(_chatContentRect.GetChild(i).gameObject);
            }

            if (filtered.Count == 0)
            {
                if (isCompanyGroup)
                {
                    AddChatBubble(
                        "Quản lý Goldmoon",
                        "Chào cả team Goldmoon Tầng 18! Chấm công trước 09:00 nhé. Ai xin nghỉ sáng nhắn vào nhóm theo mẫu nha.",
                        "07:05",
                        false);
                }
                else
                {
                    AddChatBubble(
                        "Linh",
                        "Chào buổi sáng anh ơi! Nhớ ăn xúc xích, đổ xăng đầy rồi hãy đi làm ở 789 nhé!",
                        "07:00",
                        false);
                }
            }
            else
            {
                int start = Math.Max(0, filtered.Count - 40);
                for (int i = start; i < filtered.Count; i++)
                {
                    PhoneMessageEntry msg = filtered[i];
                    AddChatBubble(msg.Sender, msg.Body, msg.TimeText, msg.IsFromCoopPeer);
                }
            }

            Canvas.ForceUpdateCanvases();
            if (_chatScrollRect != null)
            {
                _chatScrollRect.verticalNormalizedPosition = 0f;
            }
        }

        private void AddChatBubble(string sender, string body, string timeText, bool isCoopPeer)
        {
            bool isSelf =
                string.Equals(sender, "Bạn", StringComparison.OrdinalIgnoreCase) ||
                (sender != null && sender.StartsWith("Mạnh", StringComparison.OrdinalIgnoreCase));
            bool isLinh = !isSelf && sender != null && sender.IndexOf("Linh", StringComparison.OrdinalIgnoreCase) >= 0;
            bool isCompanyMgr = !isSelf && sender != null &&
                                (sender.IndexOf("Goldmoon", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 sender.IndexOf("Quản lý", StringComparison.OrdinalIgnoreCase) >= 0);

            Color bubbleBg;
            if (isSelf) bubbleBg = SelfBubbleBlue;
            else if (isCoopPeer) bubbleBg = new Color(0.11f, 0.34f, 0.38f, 0.96f);
            else if (isLinh) bubbleBg = new Color(0.36f, 0.16f, 0.26f, 0.96f);
            else if (isCompanyMgr) bubbleBg = new Color(0.24f, 0.19f, 0.10f, 0.96f);
            else bubbleBg = CardBgColor;

            GameObject row = CreateUiObject("MsgRow", _chatContentRect);
            HorizontalLayoutGroup rowHlg = row.AddComponent<HorizontalLayoutGroup>();
            rowHlg.padding = isSelf ? new RectOffset(36, 2, 0, 0) : new RectOffset(2, 36, 0, 0);
            rowHlg.childControlWidth = true;
            rowHlg.childControlHeight = true;
            rowHlg.childForceExpandWidth = true;
            rowHlg.childForceExpandHeight = false;

            GameObject bubble = CreateRoundedPanel("Bubble", row.transform, bubbleBg);
            VerticalLayoutGroup bVlg = bubble.AddComponent<VerticalLayoutGroup>();
            bVlg.padding = new RectOffset(8, 8, 5, 6);
            bVlg.spacing = 2f;
            bVlg.childControlWidth = true;
            bVlg.childControlHeight = true;
            bVlg.childForceExpandWidth = true;
            bVlg.childForceExpandHeight = false;

            string senderHeader = isCoopPeer
                ? $"[Co-op] {sender}  •  {timeText}"
                : $"{(string.IsNullOrEmpty(sender) ? "Thông báo" : sender)}  •  {(string.IsNullOrEmpty(timeText) ? "--:--" : timeText)}";

            Text headTxt = CreateLabel("Head", bubble.transform, senderHeader, 11, isSelf ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft, GoldAccent);
            headTxt.fontStyle = FontStyle.Bold;
            headTxt.verticalOverflow = VerticalWrapMode.Overflow;

            Text bodyTxt = CreateLabel("Body", bubble.transform, body ?? string.Empty, 13, TextAnchor.UpperLeft, TextPrimary);
            bodyTxt.verticalOverflow = VerticalWrapMode.Overflow;
        }

        private void RefreshContactsTab()
        {
            GoldmoonGameState state = GoldmoonGameState.Instance;
            CoopSessionManager coop = CoopSessionManager.Instance;
            int connected = coop != null ? coop.ConnectedPlayerCount : 0;

            if (_contactLinhStatusText != null)
            {
                if (state != null && state.IsLinhRidingWithPlayer)
                {
                    _contactLinhStatusText.text = "● Đang ngồi sau xe cùng bạn";
                    _contactLinhStatusText.color = PinkLinh;
                }
                else if (state != null && state.Today != null && state.Today.DroppedLinhAtDinhThon && !state.Today.PickedUpLinh)
                {
                    _contactLinhStatusText.text = "● Đang làm việc tại Đình Thôn";
                    _contactLinhStatusText.color = GoldAccent;
                }
                else
                {
                    _contactLinhStatusText.text = "● Đang ở phòng trọ Tầng 4 Phú Đô";
                    _contactLinhStatusText.color = SuccessGreen;
                }
            }

            if (_contactCoop2StatusText != null)
            {
                bool online2 = connected >= 2;
                _contactCoop2StatusText.text = online2
                    ? "● Online — Đang trong phòng Co-op"
                    : "○ Offline — Gửi mã phòng để mời bạn";
                _contactCoop2StatusText.color = online2 ? SuccessGreen : TextMuted;
            }

            if (_contactCoop3StatusText != null)
            {
                bool online3 = connected >= 3;
                _contactCoop3StatusText.text = online3
                    ? "● Online — Đang trong phòng Co-op"
                    : "○ Offline — Slot Co-op đang mở";
                _contactCoop3StatusText.color = online3 ? SuccessGreen : TextMuted;
            }

            if (_contactManagerStatusText != null)
            {
                int contracts = state != null && state.Contracts != null ? state.Contracts.Count : 0;
                _contactManagerStatusText.text = contracts >= 1
                    ? $"Tầng 18 • 789 — Đã đạt {contracts} HĐ tháng này!"
                    : "Tầng 18 • 789 — KPI: Tối thiểu 1 HĐ/tháng";
            }
        }

        private void RefreshWalletTab()
        {
            GoldmoonGameState state = GoldmoonGameState.Instance;
            long cash = state != null ? state.CashVnd : GoldmoonGameState.StartingCashVnd;
            long commission = state != null ? state.TotalCommissionVnd : 0L;
            long debt = state != null ? state.DebtVnd : 0L;

            if (_walletCashText != null)
            {
                _walletCashText.text = SalesPipelineEngine.FormatVnd(cash);
            }

            if (_walletCommissionText != null)
            {
                _walletCommissionText.text = $"Tổng hoa hồng 6%: {SalesPipelineEngine.FormatVnd(commission)}";
            }

            if (_walletDebtText != null)
            {
                if (debt > 0)
                {
                    _walletDebtText.text = $"Nợ phạt CSGT: {SalesPipelineEngine.FormatVnd(debt)}";
                    _walletDebtText.color = DangerRed;
                }
                else
                {
                    _walletDebtText.text = "Nợ phạt CSGT: 0 đ (Sạch nợ)";
                    _walletDebtText.color = SuccessGreen;
                }
            }

            if (_repayDebtBtn != null)
            {
                bool canRepay = debt > 0 && cash > 0;
                _repayDebtBtn.gameObject.SetActive(debt > 0);
                _repayDebtBtn.interactable = canRepay;

                if (_repayDebtBtnLabel != null)
                {
                    _repayDebtBtnLabel.text = canRepay
                        ? $"Trả nợ ngay ({SalesPipelineEngine.FormatVnd(Math.Min(cash, debt))})"
                        : "Cần thêm tiền mặt để trả nợ";
                }
            }
        }

        private void RefreshUtilitiesTab()
        {
            InteractableStation nearestLed = FindNearestLedBillboard(out float distMeters);
            bool inRange = nearestLed != null && distMeters <= 72f;

            if (_ledCameraStatusText != null)
            {
                if (nearestLed != null && inRange)
                {
                    _ledCameraStatusText.text = $"Đang ở gần: {nearestLed.DisplayTitle} ({Mathf.RoundToInt(distMeters)}m) — Sẵn sàng mở Camera LED!";
                    _ledCameraStatusText.color = SuccessGreen;
                }
                else if (nearestLed != null)
                {
                    _ledCameraStatusText.text = $"Màn LED gần nhất: {nearestLed.DisplayTitle} (cách {Mathf.RoundToInt(distMeters)}m). Chạy tới gần hơn (<= 70m) để chụp nghiệm thu.";
                    _ledCameraStatusText.color = TextMuted;
                }
                else
                {
                    _ledCameraStatusText.text = "Chưa tìm thấy màn LED Goldmoon trong khu vực.";
                    _ledCameraStatusText.color = TextMuted;
                }
            }

            if (_ledCameraLaunchBtn != null)
            {
                _ledCameraLaunchBtn.interactable = nearestLed != null;
            }

            if (_ledCameraBtnLabel != null)
            {
                _ledCameraBtnLabel.text = inRange ? "Mở Camera Nghiệm Thu LED" : "Bật Camera LED (Cần lại gần)";
            }
        }

        // ------------------------------------------------------------------
        // Button Callbacks
        // ------------------------------------------------------------------

        private void OnCallLinhClicked()
        {
            GoldmoonGameState state = GoldmoonGameState.Instance;
            string reply;
            if (state != null && state.IsLinhRidingWithPlayer)
            {
                reply = "\"Em ngồi ngay sau anh mà còn gọi điện nữa hihi!\"";
            }
            else if (state != null && state.Today != null && state.Today.DroppedLinhAtDinhThon && !state.Today.PickedUpLinh)
            {
                reply = "\"Alo anh ơi, em đang làm ở Đình Thôn. Chiều 17h30 anh qua đón em nha!\"";
            }
            else
            {
                reply = "\"Alo anh! Anh nhớ ăn uống đầy đủ và chạy đúng luật giao thông Hà Nội nha!\"";
            }

            TriggerCallContact("Linh (Người yêu)", reply);
            state?.AddPhoneMessage("Linh", reply.Trim('"'), isCoopPeer: false);
        }

        private void OnCallCoopSlotClicked(int slotNumber)
        {
            CoopSessionManager coop = CoopSessionManager.Instance;
            int connected = coop != null ? coop.ConnectedPlayerCount : 0;
            bool isOnline = connected >= slotNumber;

            if (isOnline)
            {
                BroadcastCoopCallPing(slotNumber);
                TriggerCallContact($"Đồng đội Co-op Slot {slotNumber}", "Đã gửi tín hiệu nháy máy qua phòng Co-op!");
            }
            else
            {
                string code = coop != null ? coop.CurrentJoinCode : string.Empty;
                string hint = !string.IsNullOrEmpty(code) && code != "LOCAL"
                    ? $"Slot {slotNumber} đang Offline. Chia sẻ mã phòng [{code}] để bạn cùng vào Hà Nội!"
                    : $"Slot {slotNumber} đang Offline. Mở bảng Co-op Online để tạo phòng & mời đồng đội!";
                TriggerCallContact($"Đồng đội Co-op Slot {slotNumber}", hint);
            }
        }

        private void OnCallManagerClicked()
        {
            GoldmoonGameState state = GoldmoonGameState.Instance;
            int contracts = state != null && state.Contracts != null ? state.Contracts.Count : 0;
            string quote = contracts >= 1
                ? $"\"Làm tốt lắm em! Em đã chốt {contracts} hợp đồng LED rồi, cố đẩy thêm doanh số lấy 6% hoa hồng nhé!\""
                : "\"Alo em! Tháng này cố chốt ít nhất 1 hợp đồng LED Goldmoon để giữ KPI và nhận 6% hoa hồng nhé!\"";

            TriggerCallContact("Quản lý Goldmoon", quote);
        }

        private void OnRepayDebtClicked()
        {
            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (state == null) return;

            bool ok = state.TryRepayDebt(out string feedback);
            if (_walletFeedbackText != null)
            {
                _walletFeedbackText.text = feedback ?? string.Empty;
                _walletFeedbackText.color = ok ? SuccessGreen : WarningAmber;
            }

            if (!string.IsNullOrEmpty(feedback))
            {
                SimulatorHudOverlay.Instance?.ShowToast(feedback);
            }

            RefreshWalletTab();
        }

        private void OnLaunchLedCameraClicked()
        {
            InteractableStation nearestLed = FindNearestLedBillboard(out float distMeters);
            if (nearestLed == null)
            {
                SimulatorHudOverlay.Instance?.ShowToast("Không tìm thấy màn LED Goldmoon gần đây.");
                return;
            }

            if (distMeters > 72f)
            {
                SimulatorHudOverlay.Instance?.ShowToast($"Còn cách {nearestLed.DisplayTitle} {Mathf.RoundToInt(distMeters)}m — chạy tới gần hơn để chụp nghiệm thu!");
                return;
            }

            Close();
            LedPhotoCaptureController photo = LedPhotoCaptureController.EnsureInstance();
            if (photo != null)
            {
                photo.EnterPhotoMode(nearestLed.LedScreenId, nearestLed.PhotoTargetTransform);
            }
        }

        private static InteractableStation FindNearestLedBillboard(out float distanceMeters)
        {
            distanceMeters = float.MaxValue;
            Vector3 refPos = Vector3.zero;

            NetworkPlayerController player = NetworkPlayerController.LocalInstance;
            if (player != null)
            {
                refPos = player.transform.position;
            }
            else if (Camera.main != null)
            {
                refPos = Camera.main.transform.position;
            }

            InteractableStation best = null;
            List<InteractableStation> all = InteractableStation.All;
            for (int i = 0; i < all.Count; i++)
            {
                InteractableStation st = all[i];
                if (st == null || !st.isActiveAndEnabled || st.StationType != StationType.LedBillboard)
                {
                    continue;
                }

                float d = Vector3.Distance(refPos, st.InteractionPosition);
                if (d < distanceMeters)
                {
                    distanceMeters = d;
                    best = st;
                }
            }

            return best;
        }

        // ------------------------------------------------------------------
        // uGUI Factory Helpers
        // ------------------------------------------------------------------

        private static bool IsTypingInInputField()
        {
            EventSystem current = EventSystem.current;
            if (current == null || current.currentSelectedGameObject == null)
            {
                return false;
            }

            return current.currentSelectedGameObject.GetComponent<InputField>() != null;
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
            StretchFull(captionLabel.rectTransform, 6f, 2f);
            captionLabel.raycastTarget = false;
            return btn;
        }

        private InputField CreateInputField(string name, Transform parent, string placeholderText)
        {
            GameObject go = CreateRoundedPanel(name, parent, new Color(0.13f, 0.17f, 0.25f, 0.98f));
            InputField field = go.AddComponent<InputField>();
            field.characterLimit = 180;

            Text textComp = CreateLabel("Text", go.transform, string.Empty, 13, TextAnchor.MiddleLeft, TextPrimary);
            StretchFull(textComp.rectTransform, 8f, 3f);
            textComp.supportRichText = false;

            Text placeholder = CreateLabel("Placeholder", go.transform, placeholderText, 13, TextAnchor.MiddleLeft, new Color(0.60f, 0.67f, 0.76f, 0.75f));
            placeholder.fontStyle = FontStyle.Italic;
            StretchFull(placeholder.rectTransform, 8f, 3f);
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
