using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace PRJ3.Networking
{
    /// <summary>
    /// Coordinates 3-player co-op session lifecycle across Unity Multiplayer Services
    /// (Sessions + Relay) and Local Direct UnityTransport fallback, while enforcing
    /// MaxPlayers and deterministic slot assignment during NGO connection approval.
    /// </summary>
    public class CoopSessionManager : MonoBehaviour
    {
        public const int MaxPlayers = 3;

        private const string IdleStatusText = "Chưa kết nối (chọn Local Host để test ngay)";
        private const string LocalJoinCode = "LOCAL";
        private const int ShutdownWaitTimeoutMs = 2000;

        public static CoopSessionManager Instance { get; private set; }

        public string CurrentJoinCode { get; private set; } = string.Empty;
        public string StatusText { get; private set; } = IdleStatusText;
        public bool IsBusy { get; private set; }

        public bool IsSessionActive
        {
            get
            {
                if (m_ActiveSession != null)
                {
                    return true;
                }

                NetworkManager nm = ResolveNetworkManager();
                return nm != null && nm.IsListening;
            }
        }

        public int ConnectedPlayerCount
        {
            get
            {
                NetworkManager nm = ResolveNetworkManager();
                if (nm != null && nm.IsServer)
                {
                    return nm.ConnectedClientsIds.Count;
                }

                if (m_ActiveSession != null)
                {
                    return m_ActiveSession.PlayerCount;
                }

                if (nm != null && nm.IsConnectedClient)
                {
                    if (nm.SpawnManager != null)
                    {
                        int playerCount = 0;
                        foreach (NetworkObject netObj in nm.SpawnManager.SpawnedObjectsList)
                        {
                            if (netObj != null && netObj.IsPlayerObject)
                            {
                                playerCount++;
                            }
                        }

                        if (playerCount > 0)
                        {
                            return playerCount;
                        }
                    }

                    return Mathf.Max(1, nm.ConnectedClientsIds.Count);
                }

                return 0;
            }
        }

        public event Action StateChanged;

        private readonly Dictionary<ulong, int> m_ClientSlots = new Dictionary<ulong, int>(MaxPlayers);
        private NetworkManager m_BoundNetworkManager;
        private ISession m_ActiveSession;
        private bool m_IsLocalMode;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[CoopSessionManager] Duplicate instance detected; destroying duplicate.");
                Destroy(gameObject);
                return;
            }

            Instance = this;
            EnsureNetworkManagerBound();
        }

        private void OnEnable()
        {
            EnsureNetworkManagerBound();
        }

        private void Start()
        {
            EnsureNetworkManagerBound();
            RefreshStatusText();
            NotifyStateChanged();
        }

        private void OnDisable()
        {
            UnbindNetworkManager();
        }

        private void OnDestroy()
        {
            UnsubscribeSessionEvents(m_ActiveSession);
            UnbindNetworkManager();

            if (Instance == this)
            {
                Instance = null;
            }
        }

        /// <summary>
        /// Creates an online Relay-backed session via Unity Multiplayer Services.
        /// GameObjectsNetcodeNetworkHandler automatically configures Relay on UnityTransport
        /// and starts NetworkManager as Host; StartHost() is NOT called manually here.
        /// </summary>
        public async Task<bool> HostOnlineAsync()
        {
            if (IsBusy)
            {
                return false;
            }

            IsBusy = true;
            try
            {
                if (IsSessionActive)
                {
                    await LeaveSessionInternalAsync();
                }

                NetworkManager nm = EnsureNetworkManagerBound();
                if (nm == null)
                {
                    StatusText = "Không tìm thấy NetworkManager trong scene";
                    NotifyStateChanged();
                    return false;
                }

                StatusText = "Đang đăng nhập Unity Services...";
                NotifyStateChanged();

                bool signedIn = await PlayerAuthentication.SignedIn;
                if (!signedIn || MultiplayerService.Instance == null)
                {
                    StatusText = "Chưa đăng nhập Online (hãy dùng Local Host)";
                    NotifyStateChanged();
                    return false;
                }

                PrepareForServerApproval(nm);
                m_IsLocalMode = false;

                StatusText = "Đang tạo phòng Online (Relay)...";
                NotifyStateChanged();

                SessionOptions options = new SessionOptions
                {
                    MaxPlayers = MaxPlayers
                }.WithRelayNetwork();

                IHostSession session = await MultiplayerService.Instance.CreateSessionAsync(options);
                m_ActiveSession = session;
                SubscribeSessionEvents(m_ActiveSession);
                CurrentJoinCode = session.Code ?? string.Empty;

                RefreshStatusText();
                NotifyStateChanged();
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[CoopSessionManager] HostOnlineAsync failed: {ex.Message}");
                StatusText = $"Tạo phòng Online thất bại: {ex.Message}";
                CurrentJoinCode = string.Empty;
                NotifyStateChanged();
                return false;
            }
            finally
            {
                IsBusy = false;
                NotifyStateChanged();
            }
        }

        /// <summary>
        /// Joins an existing online Relay-backed session using its join code.
        /// </summary>
        public async Task<bool> JoinOnlineByCodeAsync(string joinCode)
        {
            if (IsBusy)
            {
                return false;
            }

            string trimmedCode = string.IsNullOrWhiteSpace(joinCode) ? string.Empty : joinCode.Trim();
            if (string.IsNullOrEmpty(trimmedCode))
            {
                StatusText = "Vui lòng nhập mã phòng";
                NotifyStateChanged();
                return false;
            }

            IsBusy = true;
            try
            {
                if (IsSessionActive)
                {
                    await LeaveSessionInternalAsync();
                }

                NetworkManager nm = EnsureNetworkManagerBound();
                if (nm == null)
                {
                    StatusText = "Không tìm thấy NetworkManager trong scene";
                    NotifyStateChanged();
                    return false;
                }

                StatusText = "Đang đăng nhập Unity Services...";
                NotifyStateChanged();

                bool signedIn = await PlayerAuthentication.SignedIn;
                if (!signedIn || MultiplayerService.Instance == null)
                {
                    StatusText = "Chưa đăng nhập Online (hãy dùng Local Join)";
                    NotifyStateChanged();
                    return false;
                }

                m_ClientSlots.Clear();
                m_IsLocalMode = false;

                StatusText = $"Đang vào phòng {trimmedCode}...";
                NotifyStateChanged();

                ISession session = await MultiplayerService.Instance.JoinSessionByCodeAsync(trimmedCode);
                m_ActiveSession = session;
                SubscribeSessionEvents(m_ActiveSession);
                CurrentJoinCode = !string.IsNullOrEmpty(session.Code) ? session.Code : trimmedCode;

                RefreshStatusText();
                NotifyStateChanged();
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[CoopSessionManager] JoinOnlineByCodeAsync failed: {ex.Message}");
                StatusText = $"Vào phòng thất bại: {ex.Message}";
                CurrentJoinCode = string.Empty;
                NotifyStateChanged();
                return false;
            }
            finally
            {
                IsBusy = false;
                NotifyStateChanged();
            }
        }

        /// <summary>
        /// Starts a local direct Listen Server host via UnityTransport for LAN or MPPM testing.
        /// </summary>
        public bool StartLocalHost(ushort port = 7777)
        {
            if (IsBusy)
            {
                return false;
            }

            NetworkManager nm = EnsureNetworkManagerBound();
            if (nm == null)
            {
                StatusText = "Không tìm thấy NetworkManager trong scene";
                NotifyStateChanged();
                return false;
            }

            if (nm.IsListening || nm.ShutdownInProgress)
            {
                StatusText = "Hãy rời phòng hiện tại trước khi mở Local Host";
                NotifyStateChanged();
                return false;
            }

            if (!TryGetUnityTransport(nm, out UnityTransport transport))
            {
                StatusText = "Thiếu UnityTransport trên NetworkManager";
                NotifyStateChanged();
                return false;
            }

            PrepareForServerApproval(nm);
            m_IsLocalMode = true;
            transport.SetConnectionData("0.0.0.0", port);

            bool started = nm.StartHost();
            if (started)
            {
                CurrentJoinCode = LocalJoinCode;
                RefreshStatusText();
            }
            else
            {
                m_IsLocalMode = false;
                CurrentJoinCode = string.Empty;
                StatusText = "Không thể mở Local Host";
            }

            NotifyStateChanged();
            return started;
        }

        /// <summary>
        /// Connects as a local direct client via UnityTransport for LAN or MPPM testing.
        /// </summary>
        public bool StartLocalClient(string address = "127.0.0.1", ushort port = 7777)
        {
            if (IsBusy)
            {
                return false;
            }

            NetworkManager nm = EnsureNetworkManagerBound();
            if (nm == null)
            {
                StatusText = "Không tìm thấy NetworkManager trong scene";
                NotifyStateChanged();
                return false;
            }

            if (nm.IsListening || nm.ShutdownInProgress)
            {
                StatusText = "Hãy rời phòng hiện tại trước khi kết nối Local";
                NotifyStateChanged();
                return false;
            }

            if (!TryGetUnityTransport(nm, out UnityTransport transport))
            {
                StatusText = "Thiếu UnityTransport trên NetworkManager";
                NotifyStateChanged();
                return false;
            }

            string targetAddress = string.IsNullOrWhiteSpace(address) ? "127.0.0.1" : address.Trim();
            m_ClientSlots.Clear();
            m_IsLocalMode = true;
            transport.SetConnectionData(targetAddress, port);

            bool started = nm.StartClient();
            if (started)
            {
                CurrentJoinCode = LocalJoinCode;
                StatusText = $"Đang kết nối {targetAddress}:{port}...";
            }
            else
            {
                m_IsLocalMode = false;
                CurrentJoinCode = string.Empty;
                StatusText = "Không thể kết nối Local Client";
            }

            NotifyStateChanged();
            return started;
        }

        /// <summary>
        /// Leaves the active online session (if any), shuts down NetworkManager cleanly,
        /// and resets local session/slot state.
        /// </summary>
        public async Task LeaveSessionAsync()
        {
            if (IsBusy)
            {
                return;
            }

            IsBusy = true;
            try
            {
                await LeaveSessionInternalAsync();
            }
            finally
            {
                IsBusy = false;
                NotifyStateChanged();
            }
        }

        /// <summary>
        /// Returns the server-assigned deterministic slot index (0, 1, or 2) for the given clientId.
        /// </summary>
        public int GetAssignedSlot(ulong clientId)
        {
            if (m_ClientSlots.TryGetValue(clientId, out int slot))
            {
                return slot;
            }

            return (int)(clientId % (ulong)MaxPlayers);
        }

        private async Task LeaveSessionInternalAsync()
        {
            ISession sessionToLeave = m_ActiveSession;
            m_ActiveSession = null;
            UnsubscribeSessionEvents(sessionToLeave);

            if (sessionToLeave != null)
            {
                try
                {
                    await sessionToLeave.LeaveAsync();
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[CoopSessionManager] LeaveAsync error: {ex.Message}");
                }
            }

            NetworkManager nm = ResolveNetworkManager();
            if (nm != null && (nm.IsListening || nm.ShutdownInProgress))
            {
                if (!nm.ShutdownInProgress)
                {
                    nm.Shutdown();
                }

                float deadline = Time.realtimeSinceStartup + (ShutdownWaitTimeoutMs * 0.001f);
                while (nm != null && (nm.ShutdownInProgress || nm.IsListening) && Time.realtimeSinceStartup < deadline)
                {
                    await Task.Yield();
                }
            }

            m_ClientSlots.Clear();
            m_IsLocalMode = false;
            CurrentJoinCode = string.Empty;
            StatusText = IdleStatusText;
            NotifyStateChanged();
        }

        private void PrepareForServerApproval(NetworkManager nm)
        {
            m_ClientSlots.Clear();
            if (nm.NetworkConfig != null)
            {
                nm.NetworkConfig.ConnectionApproval = true;
            }

            nm.ConnectionApprovalCallback = HandleConnectionApproval;
        }

        private void HandleConnectionApproval(
            NetworkManager.ConnectionApprovalRequest request,
            NetworkManager.ConnectionApprovalResponse response)
        {
            NetworkManager nm = m_BoundNetworkManager != null ? m_BoundNetworkManager : NetworkManager.Singleton;
            ulong clientId = request.ClientNetworkId;
            bool isHostClient = clientId == NetworkManager.ServerClientId;

            if (!isHostClient && nm != null && nm.ConnectedClientsIds.Count >= MaxPlayers)
            {
                response.Approved = false;
                response.CreatePlayerObject = false;
                response.Pending = false;
                response.Reason = $"Phòng đã đầy (tối đa {MaxPlayers} người).";
                return;
            }

            if (!TryAssignSlot(clientId, isHostClient, out int assignedSlot))
            {
                response.Approved = false;
                response.CreatePlayerObject = false;
                response.Pending = false;
                response.Reason = $"Phòng đã đầy (tối đa {MaxPlayers} người).";
                return;
            }

            Vector3 spawnPosition;
            Quaternion spawnRotation;
            if (CoopSpawnPoints.Instance != null)
            {
                CoopSpawnPoints.Instance.GetSpawnPose(assignedSlot, out spawnPosition, out spawnRotation);
            }
            else
            {
                CoopSpawnPoints.GetDefaultSpawnPose(assignedSlot, out spawnPosition, out spawnRotation);
            }

            response.Approved = true;
            response.CreatePlayerObject = true;
            response.PlayerPrefabHash = null;
            response.Position = spawnPosition;
            response.Rotation = spawnRotation;
            response.Pending = false;
        }

        private bool TryAssignSlot(ulong clientId, bool isHostClient, out int assignedSlot)
        {
            if (m_ClientSlots.TryGetValue(clientId, out assignedSlot))
            {
                return true;
            }

            for (int candidate = 0; candidate < MaxPlayers; candidate++)
            {
                if (!IsSlotOccupied(candidate))
                {
                    m_ClientSlots[clientId] = candidate;
                    assignedSlot = candidate;
                    return true;
                }
            }

            if (isHostClient)
            {
                m_ClientSlots[clientId] = 0;
                assignedSlot = 0;
                return true;
            }

            assignedSlot = -1;
            return false;
        }

        private bool IsSlotOccupied(int slotIndex)
        {
            foreach (KeyValuePair<ulong, int> kvp in m_ClientSlots)
            {
                if (kvp.Value == slotIndex)
                {
                    return true;
                }
            }

            return false;
        }

        private NetworkManager EnsureNetworkManagerBound()
        {
            NetworkManager nm = ResolveNetworkManager();
            if (nm == null)
            {
                return null;
            }

            if (m_BoundNetworkManager == nm)
            {
                if (nm.NetworkConfig != null)
                {
                    nm.NetworkConfig.ConnectionApproval = true;
                }

                if (nm.ConnectionApprovalCallback == null)
                {
                    nm.ConnectionApprovalCallback = HandleConnectionApproval;
                }

                return nm;
            }

            UnbindNetworkManager();
            m_BoundNetworkManager = nm;

            if (nm.NetworkConfig != null)
            {
                nm.NetworkConfig.ConnectionApproval = true;
            }

            nm.ConnectionApprovalCallback = HandleConnectionApproval;
            nm.OnClientConnectedCallback += HandleClientConnected;
            nm.OnClientDisconnectCallback += HandleClientDisconnected;
            nm.OnServerStarted += HandleServerStarted;
            nm.OnServerStopped += HandleServerStopped;
            nm.OnClientStopped += HandleClientStopped;

            return nm;
        }

        private void UnbindNetworkManager()
        {
            if (m_BoundNetworkManager == null)
            {
                return;
            }

            if (m_BoundNetworkManager.ConnectionApprovalCallback == HandleConnectionApproval)
            {
                m_BoundNetworkManager.ConnectionApprovalCallback = null;
            }

            m_BoundNetworkManager.OnClientConnectedCallback -= HandleClientConnected;
            m_BoundNetworkManager.OnClientDisconnectCallback -= HandleClientDisconnected;
            m_BoundNetworkManager.OnServerStarted -= HandleServerStarted;
            m_BoundNetworkManager.OnServerStopped -= HandleServerStopped;
            m_BoundNetworkManager.OnClientStopped -= HandleClientStopped;
            m_BoundNetworkManager = null;
        }

        private NetworkManager ResolveNetworkManager()
        {
            if (NetworkManager.Singleton != null)
            {
                return NetworkManager.Singleton;
            }

            if (m_BoundNetworkManager != null)
            {
                return m_BoundNetworkManager;
            }

            NetworkManager local = GetComponent<NetworkManager>();
            if (local != null)
            {
                return local;
            }

            return FindFirstObjectByType<NetworkManager>();
        }

        private static bool TryGetUnityTransport(NetworkManager nm, out UnityTransport transport)
        {
            transport = nm.NetworkConfig?.NetworkTransport as UnityTransport;
            if (transport != null)
            {
                return true;
            }

            transport = nm.GetComponent<UnityTransport>();
            if (transport != null && nm.NetworkConfig != null)
            {
                nm.NetworkConfig.NetworkTransport = transport;
                return true;
            }

            return false;
        }

        private void HandleClientConnected(ulong clientId)
        {
            RefreshStatusText();
            NotifyStateChanged();
        }

        private void HandleClientDisconnected(ulong clientId)
        {
            m_ClientSlots.Remove(clientId);
            RefreshStatusText();
            NotifyStateChanged();
        }

        private void HandleServerStarted()
        {
            RefreshStatusText();
            NotifyStateChanged();
        }

        private void HandleServerStopped(bool isHostMode)
        {
            m_ClientSlots.Clear();
            if (m_ActiveSession == null)
            {
                m_IsLocalMode = false;
                CurrentJoinCode = string.Empty;
            }

            RefreshStatusText();
            NotifyStateChanged();
        }

        private void HandleClientStopped(bool isHostMode)
        {
            if (!isHostMode)
            {
                m_ClientSlots.Clear();
                if (m_ActiveSession == null)
                {
                    m_IsLocalMode = false;
                    CurrentJoinCode = string.Empty;
                }
            }

            RefreshStatusText();
            NotifyStateChanged();
        }

        private void SubscribeSessionEvents(ISession session)
        {
            if (session == null)
            {
                return;
            }

            session.PlayerJoined += HandleOnlineSessionMemberChanged;
            session.PlayerHasLeft += HandleOnlineSessionMemberChanged;
            session.Deleted += HandleOnlineSessionClosed;
            session.RemovedFromSession += HandleOnlineSessionClosed;
        }

        private void UnsubscribeSessionEvents(ISession session)
        {
            if (session == null)
            {
                return;
            }

            session.PlayerJoined -= HandleOnlineSessionMemberChanged;
            session.PlayerHasLeft -= HandleOnlineSessionMemberChanged;
            session.Deleted -= HandleOnlineSessionClosed;
            session.RemovedFromSession -= HandleOnlineSessionClosed;
        }

        private void HandleOnlineSessionMemberChanged(string playerId)
        {
            RefreshStatusText();
            NotifyStateChanged();
        }

        private void HandleOnlineSessionClosed()
        {
            UnsubscribeSessionEvents(m_ActiveSession);
            m_ActiveSession = null;
            m_ClientSlots.Clear();
            CurrentJoinCode = string.Empty;
            RefreshStatusText();
            NotifyStateChanged();
        }

        private void RefreshStatusText()
        {
            NetworkManager nm = ResolveNetworkManager();

            if (m_ActiveSession != null)
            {
                string codeDisplay = string.IsNullOrEmpty(CurrentJoinCode) ? "..." : CurrentJoinCode;
                StatusText = $"Phòng Online: {codeDisplay} | {ConnectedPlayerCount}/{MaxPlayers} người";
                return;
            }

            if (nm != null && nm.IsListening)
            {
                if (nm.IsHost || nm.IsServer)
                {
                    StatusText = "Local Host";
                    return;
                }

                if (nm.IsConnectedClient)
                {
                    StatusText = "Local Client";
                    return;
                }

                StatusText = "Đang kết nối Local Host...";
                return;
            }

            if (!m_IsLocalMode)
            {
                StatusText = IdleStatusText;
            }
            else
            {
                m_IsLocalMode = false;
                StatusText = IdleStatusText;
            }
        }

        private void NotifyStateChanged()
        {
            StateChanged?.Invoke();
        }
    }
}
