using System.Collections.Generic;
using PRJ3.Input;
using PRJ3.Networking;
using PRJ3.Scooter;
using PRJ3.Simulator;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace PRJ3.Player
{
    /// <summary>
    /// Networked first-person player controller with owner-authoritative on-foot locomotion,
    /// third-person procedural teammate body visuals, sculpted first-person hands rig, smooth mount/dismount
    /// camera arcs, 1st-person action animations (Eat Sausage / Brush &amp; Wash), scooter crash fall tumble,
    /// and bulletproof elevator teleportation.
    /// Runs at execution order 50 so LateUpdate aligns camera and hands AFTER NetworkScooter visuals update.
    /// </summary>
    [DefaultExecutionOrder(50)]
    [RequireComponent(typeof(NetworkObject))]
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(NetworkTransform))]
    public class NetworkPlayerController : NetworkBehaviour
    {
        public static NetworkPlayerController LocalInstance { get; private set; }

        public NetworkVariable<int> SlotIndex = new NetworkVariable<int>(0);
        public NetworkVariable<ulong> MountedScooterNetId = new NetworkVariable<ulong>(0);

        public bool IsRiding => MountedScooterNetId.Value != 0;
        public bool CanMountNearbyScooter { get; private set; }
        public float CurrentScooterSpeedKmh { get; private set; }
        public string InteractPromptText { get; private set; } = string.Empty;
        public InteractableStation NearestStation { get; private set; }
        public string StationPromptText { get; private set; } = string.Empty;
        public NetworkScooter ActiveScooter { get; private set; }
        public Camera FirstPersonCamera { get; private set; }
        public FirstPersonHandsRig HandsRig => _handsRig;
        public bool IsCrashTumbling => _isCrashTumbling;
        public bool IsMountTransitioning => _mountTransitionMode != MountTransitionMode.None;

        [Header("Locomotion")]
        [SerializeField] private float walkSpeed = 4.5f;
        [SerializeField] private float sprintSpeed = 7.2f;
        [SerializeField] private float gravity = -18f;
        [SerializeField] private float standingEyeHeight = 1.62f;
        [SerializeField] private float lookSensitivity = 0.16f;
        [SerializeField] private float scooterInteractRadius = 3.2f;

        [Header("Transitions & Crash")]
        [SerializeField] private float mountTransitionDuration = 0.55f;
        [SerializeField] private float crashTumbleDuration = 1.8f;

        private const float DriveSendInterval = 1f / 30f;

        private enum MountTransitionMode
        {
            None = 0,
            Mounting = 1,
            Dismounting = 2
        }

        private static readonly Color[] SlotJacketColors =
        {
            new Color(0.88f, 0.36f, 0.32f), // Slot 0: Warm Coral
            new Color(0.24f, 0.68f, 0.62f), // Slot 1: Sage Teal
            new Color(0.90f, 0.68f, 0.24f)  // Slot 2: Amber Gold
        };

        private CharacterController _characterController;
        private NetworkTransform _networkTransform;
        private Transform _bodyVisualRoot;
        private Material _jacketMaterial;
        private Transform _cameraPivot;
        private AudioListener _audioListener;
        private FirstPersonHandsRig _handsRig;

        private readonly List<Camera> _disabledFallbackCameras = new List<Camera>();
        private readonly List<AudioListener> _disabledFallbackListeners = new List<AudioListener>();

        private float _yaw;
        private float _pitch;
        private float _riderLookYaw;
        private float _riderLookPitch;
        private float _verticalVelocity;
        private float _lastMoveSpeedNormalized;

        private float _lastSteer;
        private float _lastThrottle;
        private float _lastBrake;
        private float _sentSteer;
        private float _sentThrottle;
        private float _sentBrake;
        private float _nextDriveSendTime;

        private NetworkScooter _nearbyScooter;
        private float _nextScooterScanTime;
        private NetworkScooter _pendingMountScooter;
        private float _pendingMountTime;
        private bool _wasLocallyRiding;

        // Smooth mount / dismount camera arc state (~0.55s)
        private MountTransitionMode _mountTransitionMode = MountTransitionMode.None;
        private float _mountTransitionElapsed;
        private Vector3 _mountCamStartPos;
        private Quaternion _mountCamStartRot = Quaternion.identity;
        private NetworkScooter _dismountTransitionScooter;

        // Crash fall tumble state (~1.8s)
        private bool _isCrashTumbling;
        private float _crashTumbleElapsed;
        private float _crashRollDirection = 1f;
        private float _crashSeverity01 = 0.5f;
        private Vector3 _crashCamStartPos;
        private Quaternion _crashCamStartRot = Quaternion.identity;

        // Event subscriptions
        private NetworkScooter _subscribedCrashScooter;
        private GoldmoonGameState _subscribedGameState;

        private void Awake()
        {
            _characterController = GetComponent<CharacterController>();
            ConfigureCharacterController(_characterController);

            _networkTransform = GetComponent<NetworkTransform>();
            if (_networkTransform != null)
            {
                _networkTransform.AuthorityMode = NetworkTransform.AuthorityModes.Owner;
            }

            BuildProceduralVisuals();
            BuildFirstPersonRig();
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();

            if (IsServer)
            {
                int slot = CoopSessionManager.Instance != null
                    ? CoopSessionManager.Instance.GetAssignedSlot(OwnerClientId)
                    : (int)(OwnerClientId % 3);
                SlotIndex.Value = slot;
            }

            SlotIndex.OnValueChanged += OnSlotIndexChanged;
            MountedScooterNetId.OnValueChanged += OnMountedScooterNetIdChanged;

            ApplySlotColor(SlotIndex.Value);

            if (IsOwner)
            {
                LocalInstance = this;
                EnsureGameStateSubscribed();
                Floor18TeleportRegistry.EnsureSubscribed();
                _yaw = transform.eulerAngles.y;
                _pitch = 0f;

                if (_bodyVisualRoot != null)
                {
                    _bodyVisualRoot.gameObject.SetActive(false);
                }

                DisableSceneFallbackCameras();

                if (FirstPersonCamera != null)
                {
                    FirstPersonCamera.enabled = true;
                    FirstPersonCamera.gameObject.tag = "MainCamera";
                }

                if (_audioListener != null)
                {
                    _audioListener.enabled = true;
                }

                if (_handsRig != null)
                {
                    _handsRig.SetVisible(true);
                }

                if (_characterController != null)
                {
                    _characterController.enabled = !IsRiding;
                }
            }
            else
            {
                if (_bodyVisualRoot != null)
                {
                    _bodyVisualRoot.gameObject.SetActive(true);
                }

                if (FirstPersonCamera != null)
                {
                    FirstPersonCamera.enabled = false;
                }

                if (_audioListener != null)
                {
                    _audioListener.enabled = false;
                }

                if (_handsRig != null)
                {
                    _handsRig.SetVisible(false);
                }

                // Remote proxies are positioned by NetworkTransform or ActiveScooter seat
                if (_characterController != null)
                {
                    _characterController.enabled = false;
                }
            }

            ResolveActiveScooter(MountedScooterNetId.Value);
            SyncLocalRidingTransition(IsRiding, animateTransition: false);
        }

        public override void OnNetworkDespawn()
        {
            SlotIndex.OnValueChanged -= OnSlotIndexChanged;
            MountedScooterNetId.OnValueChanged -= OnMountedScooterNetIdChanged;
            UnsubscribeGameState();
            UnsubscribeScooterCrash();

            if (LocalInstance == this)
            {
                LocalInstance = null;
                RestoreSceneFallbackCameras();
            }

            base.OnNetworkDespawn();
        }

        private void OnDestroy()
        {
            UnsubscribeGameState();
            UnsubscribeScooterCrash();

            if (LocalInstance == this)
            {
                LocalInstance = null;
                RestoreSceneFallbackCameras();
            }
        }

        private void Update()
        {
            if (!IsSpawned)
            {
                return;
            }

            // Ensure ActiveScooter reference stays resolved (handles late-join or spawn ordering)
            if (MountedScooterNetId.Value != 0 &&
                (ActiveScooter == null || ActiveScooter.NetworkObjectId != MountedScooterNetId.Value))
            {
                ResolveActiveScooter(MountedScooterNetId.Value);
            }

            // Server safety: if scooter released our driver (e.g. crash eject or disconnect), clear MountedScooterNetId
            if (IsServer && MountedScooterNetId.Value != 0)
            {
                if (ActiveScooter == null || !ActiveScooter.IsDrivenBy(OwnerClientId))
                {
                    MountedScooterNetId.Value = 0;
                }
            }

            if (!IsOwner)
            {
                return;
            }

            EnsureGameStateSubscribed();

            // Complete pending mount once server confirms DriverClientId on the scooter
            if (_pendingMountScooter != null)
            {
                if (_pendingMountScooter.IsDrivenBy(OwnerClientId))
                {
                    ulong netId = _pendingMountScooter.NetworkObjectId;
                    _pendingMountScooter = null;
                    SetMountedScooterServerRpc(netId);
                }
                else if (Time.time - _pendingMountTime > 1.5f)
                {
                    _pendingMountScooter = null;
                }
            }

            // While tumbling onto asphalt after a crash, lock locomotion & prompts until recovery finishes
            if (_isCrashTumbling)
            {
                CanMountNearbyScooter = false;
                InteractPromptText = string.Empty;
                CurrentScooterSpeedKmh = 0f;
                return;
            }

            GameInputBridge input = GameInputBridge.Instance;
            if (input == null)
            {
                return;
            }

            RefreshNearestStation();

            if (input.ConsumeInteractPressed())
            {
                bool handledByStation = false;
                if (NearestStation != null)
                {
                    if (!IsRiding)
                    {
                        float stationDist = Vector3.Distance(transform.position, NearestStation.transform.position);
                        if (!CanMountNearbyScooter || stationDist <= 2.6f)
                        {
                            handledByStation = TryInteractStation();
                        }
                    }
                    else
                    {
                        handledByStation = TryInteractStation();
                    }
                }

                if (!handledByStation)
                {
                    TryToggleMount();
                }
            }

            if (IsRiding && ActiveScooter != null)
            {
                UpdateRiding(input);
            }
            else
            {
                UpdateWalking(input);
            }
        }

        private void LateUpdate()
        {
            if (!IsSpawned)
            {
                return;
            }

            // 1. Active crash fall tumble takes exclusive control of 1st-person camera & defensive reflex hands
            if (IsOwner && _isCrashTumbling)
            {
                if (_bodyVisualRoot != null && _bodyVisualRoot.localPosition != Vector3.zero)
                {
                    _bodyVisualRoot.localPosition = Vector3.zero;
                }

                UpdateCrashTumbleLateUpdate(Time.deltaTime);
                return;
            }

            // 2. Riding branch (including smooth ~0.55s mount camera arc + grip reach blend)
            if (IsRiding && ActiveScooter != null && ActiveScooter.Rig != null)
            {
                // Place player body cleanly on the scooter seat for both owner and remote teammates
                if (ActiveScooter.Rig.SeatPoint != null)
                {
                    transform.SetPositionAndRotation(
                        ActiveScooter.Rig.SeatPoint.position,
                        ActiveScooter.Rig.SeatPoint.rotation);
                }

                // Shift third-person body down so hips rest on SeatPoint rather than feet standing on saddle
                if (_bodyVisualRoot != null)
                {
                    _bodyVisualRoot.localPosition = new Vector3(0f, -0.68f, 0f);
                }

                if (IsOwner)
                {
                    float mountBlend = 1f;
                    if (_mountTransitionMode == MountTransitionMode.Mounting)
                    {
                        float duration = Mathf.Max(0.1f, mountTransitionDuration);
                        _mountTransitionElapsed += Time.deltaTime;
                        float rawT = Mathf.Clamp01(_mountTransitionElapsed / duration);
                        mountBlend = Mathf.SmoothStep(0f, 1f, rawT);
                        if (rawT >= 1f)
                        {
                            _mountTransitionMode = MountTransitionMode.None;
                            mountBlend = 1f;
                        }
                    }

                    if (FirstPersonCamera != null && ActiveScooter.Rig.FirstPersonEyeAnchor != null)
                    {
                        Transform eyeAnchor = ActiveScooter.Rig.FirstPersonEyeAnchor;
                        Vector3 targetEyePos = eyeAnchor.position;
                        Quaternion targetEyeRot = eyeAnchor.rotation * Quaternion.Euler(_riderLookPitch, _riderLookYaw, 0f);

                        if (mountBlend < 0.999f)
                        {
                            // Smooth arc over the saddle from standing height (1.62m) into FirstPersonEyeAnchor
                            Vector3 arcOffset = Vector3.up * (Mathf.Sin(mountBlend * Mathf.PI) * 0.14f);
                            FirstPersonCamera.transform.position = Vector3.Lerp(_mountCamStartPos, targetEyePos, mountBlend) + arcOffset;
                            FirstPersonCamera.transform.rotation = Quaternion.Slerp(_mountCamStartRot, targetEyeRot, mountBlend);
                        }
                        else
                        {
                            FirstPersonCamera.transform.position = targetEyePos;
                            FirstPersonCamera.transform.rotation = targetEyeRot;
                        }
                    }

                    if (_handsRig != null)
                    {
                        _handsRig.SetRidingPose(ActiveScooter.Rig, _lastSteer, _lastThrottle, _lastBrake, mountBlend);
                    }
                }
            }
            else
            {
                // 3. Standing / walking branch (including smooth ~0.55s dismount step-off arc & action anim head motion)
                if (_bodyVisualRoot != null && _bodyVisualRoot.localPosition != Vector3.zero)
                {
                    _bodyVisualRoot.localPosition = Vector3.zero;
                }

                if (IsOwner)
                {
                    if (_cameraPivot != null)
                    {
                        _cameraPivot.localPosition = new Vector3(0f, standingEyeHeight, 0f);
                        _cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
                    }

                    if (_mountTransitionMode == MountTransitionMode.Dismounting)
                    {
                        float duration = Mathf.Max(0.1f, mountTransitionDuration);
                        _mountTransitionElapsed += Time.deltaTime;
                        float rawT = Mathf.Clamp01(_mountTransitionElapsed / duration);
                        float s = Mathf.SmoothStep(0f, 1f, rawT);

                        if (FirstPersonCamera != null && _cameraPivot != null)
                        {
                            Vector3 targetStandPos = _cameraPivot.position;
                            Quaternion targetStandRot = _cameraPivot.rotation;
                            Vector3 stepArc = Vector3.up * (Mathf.Sin(s * Mathf.PI) * 0.12f);
                            FirstPersonCamera.transform.position = Vector3.Lerp(_mountCamStartPos, targetStandPos, s) + stepArc;
                            FirstPersonCamera.transform.rotation = Quaternion.Slerp(_mountCamStartRot, targetStandRot, s);
                        }

                        if (_handsRig != null)
                        {
                            if (_dismountTransitionScooter != null && _dismountTransitionScooter.Rig != null)
                            {
                                _handsRig.SetRidingPose(_dismountTransitionScooter.Rig, 0f, 0f, 0f, 1f - s);
                            }
                            else
                            {
                                _handsRig.SetWalkingPose(_lastMoveSpeedNormalized, Time.time);
                            }
                        }

                        if (rawT >= 1f)
                        {
                            _mountTransitionMode = MountTransitionMode.None;
                            _dismountTransitionScooter = null;
                            if (FirstPersonCamera != null)
                            {
                                FirstPersonCamera.transform.localPosition = Vector3.zero;
                                FirstPersonCamera.transform.localRotation = Quaternion.identity;
                            }
                        }
                    }
                    else
                    {
                        if (FirstPersonCamera != null)
                        {
                            FirstPersonCamera.transform.localPosition = Vector3.zero;
                            FirstPersonCamera.transform.localRotation = ComputeActionCameraHeadOffset();
                        }

                        if (_handsRig != null)
                        {
                            _handsRig.SetWalkingPose(_lastMoveSpeedNormalized, Time.time);
                        }
                    }
                }
            }
        }

        private Quaternion ComputeActionCameraHeadOffset()
        {
            if (_handsRig == null || !_handsRig.IsPlayingActionAnimation)
            {
                return Quaternion.identity;
            }

            float p = _handsRig.ActionAnimProgress01;
            float envelope = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(p / 0.12f)) *
                             Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - p) / 0.12f));

            if (_handsRig.ActiveActionAnim == FirstPersonActionAnimType.EatSausage)
            {
                // Subtle rhythmic chewing/bite nod across the 3 bites
                float biteT = Mathf.Clamp01((p - 0.14f) / 0.72f);
                float nodPitch = Mathf.Sin(biteT * Mathf.PI * 6f) * 2.8f * envelope;
                float slightTilt = Mathf.Sin(biteT * Mathf.PI * 3f) * 1.1f * envelope;
                return Quaternion.Euler(nodPitch, 0f, slightTilt);
            }

            if (_handsRig.ActiveActionAnim == FirstPersonActionAnimType.BrushAndWash)
            {
                // Gentle head sway while brushing (0..~0.58), then refreshed nod during 2 water splashes (0.58..1.0)
                if (p < 0.58f)
                {
                    float t = p * 2.6f;
                    float swayYaw = Mathf.Sin(t * 10.5f) * 2.2f * envelope;
                    float swayRoll = Mathf.Sin(t * 10.5f) * 1.5f * envelope;
                    return Quaternion.Euler(1.5f * envelope, swayYaw, swayRoll);
                }
                else
                {
                    float washT = Mathf.Clamp01((p - 0.58f) / 0.42f);
                    float splashPitch = Mathf.Sin(washT * Mathf.PI * 4f) * 4.2f * envelope;
                    return Quaternion.Euler(splashPitch, 0f, 0f);
                }
            }

            return Quaternion.identity;
        }

        private void UpdateCrashTumbleLateUpdate(float dt)
        {
            float duration = Mathf.Max(0.4f, crashTumbleDuration);
            _crashTumbleElapsed += dt;
            float p = Mathf.Clamp01(_crashTumbleElapsed / duration);

            Vector3 standingPos = transform.position + Vector3.up * standingEyeHeight;
            Quaternion standingRot = Quaternion.Euler(0f, _yaw, 0f);

            // Grounded fallen-on-asphalt camera pose (~68 deg roll, low to asphalt)
            Vector3 asphaltPos = transform.position + Vector3.up * 0.34f;
            Quaternion asphaltRot = Quaternion.Euler(14f, _yaw + _crashRollDirection * 18f, _crashRollDirection * 68f);

            Vector3 camPos;
            Quaternion camRot;

            if (p < 0.30f)
            {
                // Phase 1: Drop & roll dramatically toward the asphalt
                float t = p / 0.30f;
                float fallEase = t * t;
                camPos = Vector3.Lerp(_crashCamStartPos, asphaltPos, fallEase);
                camRot = Quaternion.Slerp(_crashCamStartRot, asphaltRot, Mathf.SmoothStep(0f, 1f, t));

                if (t > 0.72f)
                {
                    float impactT = (t - 0.72f) / 0.28f;
                    float shakeAmp = (0.04f + 0.03f * _crashSeverity01) * impactT;
                    camPos += new Vector3(
                        Mathf.Sin(_crashTumbleElapsed * 55f) * shakeAmp,
                        Mathf.Cos(_crashTumbleElapsed * 62f) * shakeAmp * 0.6f,
                        0f);
                }
            }
            else if (p < 0.62f)
            {
                // Phase 2: Hold briefly on asphalt with decaying impact tremor
                float localT = (p - 0.30f) / 0.32f;
                float decay = 1f - localT;
                float shakeAmp = (0.045f + 0.035f * _crashSeverity01) * decay * decay;
                Vector3 tremor = new Vector3(
                    Mathf.Sin(_crashTumbleElapsed * 44f) * shakeAmp,
                    Mathf.Cos(_crashTumbleElapsed * 51f) * shakeAmp * 0.5f,
                    0f);
                float rollTremor = Mathf.Sin(_crashTumbleElapsed * 32f) * 4.5f * decay;

                camPos = asphaltPos + tremor;
                camRot = asphaltRot * Quaternion.Euler(0f, 0f, rollTremor);
            }
            else
            {
                // Phase 3: Smoothly push back up to standing height beside the fallen scooter
                float upT = Mathf.SmoothStep(0f, 1f, (p - 0.62f) / 0.38f);
                float pushBob = Mathf.Sin(upT * Mathf.PI) * 0.04f;
                camPos = Vector3.Lerp(asphaltPos, standingPos, upT) + Vector3.up * pushBob;
                camRot = Quaternion.Slerp(asphaltRot, standingRot, upT);
            }

            if (FirstPersonCamera != null)
            {
                FirstPersonCamera.transform.SetPositionAndRotation(camPos, camRot);
            }

            if (_handsRig != null)
            {
                _handsRig.SetCrashPose(p);
            }

            if (p >= 1f)
            {
                _isCrashTumbling = false;
                _pitch = 0f;

                if (_cameraPivot != null)
                {
                    _cameraPivot.localPosition = new Vector3(0f, standingEyeHeight, 0f);
                    _cameraPivot.localRotation = Quaternion.identity;
                }

                if (FirstPersonCamera != null)
                {
                    FirstPersonCamera.transform.localPosition = Vector3.zero;
                    FirstPersonCamera.transform.localRotation = Quaternion.identity;
                }

                Physics.SyncTransforms();

                if (_characterController != null)
                {
                    _characterController.enabled = true;
                }

                RefreshNearestStation();
            }
        }

        /// <summary>
        /// Triggers the nearest actionable InteractableStation, if any.
        /// Callable from the dedicated Station Interact HUD button so station actions
        /// never conflict with scooter mount/dismount buttons.
        /// </summary>
        public bool TryInteractStation()
        {
            if (IsSpawned && !IsOwner)
            {
                return false;
            }

            if (_isCrashTumbling)
            {
                return false;
            }

            RefreshNearestStation();
            if (NearestStation == null)
            {
                return false;
            }

            NearestStation.TriggerInteract();
            RefreshNearestStation();
            return true;
        }

        /// <summary>
        /// Bulletproof teleport for the local player (used by Tower 789 Ground Lobby &lt;-&gt; Floor 18 elevators):
        /// cleanly dismounts if riding, cancels transitions, disables CharacterController, zeroes vertical velocity,
        /// writes Transform directly AND calls NetworkTransform.Teleport, flushes Physics.SyncTransforms,
        /// resets camera pitch, and re-enables CharacterController.
        /// </summary>
        public void TeleportPlayer(Vector3 worldPos, Quaternion worldRot)
        {
            if (IsSpawned && !IsOwner)
            {
                return;
            }

            // Cancel any active camera arc, crash tumble, or hand action cleanly
            _mountTransitionMode = MountTransitionMode.None;
            _dismountTransitionScooter = null;
            _isCrashTumbling = false;
            _handsRig?.StopActionAnimation();

            if (IsRiding || (ActiveScooter != null && ActiveScooter.IsDrivenBy(OwnerClientId)))
            {
                DismountCurrentScooter(immediate: true);
            }

            if (_characterController != null)
            {
                _characterController.enabled = false;
            }

            _verticalVelocity = 0f;
            _lastMoveSpeedNormalized = 0f;
            _yaw = worldRot.eulerAngles.y;
            _pitch = 0f;
            _riderLookYaw = 0f;
            _riderLookPitch = 0f;

            Quaternion uprightRot = Quaternion.Euler(0f, _yaw, 0f);
            transform.SetPositionAndRotation(worldPos, uprightRot);

            if (IsSpawned && _networkTransform != null)
            {
                _networkTransform.Teleport(worldPos, uprightRot, transform.localScale);
            }

            if (_cameraPivot != null)
            {
                _cameraPivot.localPosition = new Vector3(0f, standingEyeHeight, 0f);
                _cameraPivot.localRotation = Quaternion.identity;
            }

            if (FirstPersonCamera != null)
            {
                FirstPersonCamera.transform.localPosition = Vector3.zero;
                FirstPersonCamera.transform.localRotation = Quaternion.identity;
            }

            Physics.SyncTransforms();

            if (_characterController != null)
            {
                _characterController.enabled = true;
            }

            RefreshNearestStation();
        }

        private void RefreshNearestStation()
        {
            NearestStation = InteractableStation.FindNearest(transform.position, IsRiding, out string prompt);
            StationPromptText = NearestStation != null ? (prompt ?? string.Empty) : string.Empty;
        }

        /// <summary>
        /// Mounts the nearest unoccupied scooter within 3.2m, or dismounts if currently riding.
        /// Callable from HUD buttons and automated MPPM verification tests.
        /// </summary>
        public bool TryToggleMount()
        {
            if (!IsSpawned || !IsOwner || _isCrashTumbling)
            {
                return false;
            }

            if (IsRiding || (ActiveScooter != null && ActiveScooter.IsDrivenBy(OwnerClientId)))
            {
                DismountCurrentScooter(immediate: false);
                return true;
            }

            NetworkScooter target = FindNearestMountableScooter();
            if (target == null)
            {
                return false;
            }

            _pendingMountScooter = target;
            _pendingMountTime = Time.time;
            target.RequestMountServerRpc();

            // Send immediate follow-up mount sync RPC (verified server-side against scooter.IsDrivenBy);
            // _pendingMountScooter remains as fallback if reliable RPCs across objects reorder.
            SetMountedScooterServerRpc(target.NetworkObjectId);
            if (target.IsDrivenBy(OwnerClientId))
            {
                _pendingMountScooter = null;
            }

            return true;
        }

        private void DismountCurrentScooter(bool immediate)
        {
            NetworkScooter scooter = ActiveScooter;
            Vector3 dismountPos = scooter != null
                ? scooter.GetSafeDismountPosition()
                : transform.position + transform.right * -1.1f;
            float dismountYaw = scooter != null
                ? scooter.transform.eulerAngles.y
                : transform.eulerAngles.y;

            _pendingMountScooter = null;
            _lastThrottle = 0f;
            _lastBrake = 0f;
            _lastSteer = 0f;

            if (scooter != null)
            {
                scooter.SetLocalPredictedControlVisuals(0f, 0f, 0f);
                scooter.RequestDismountServerRpc();
            }

            SetMountedScooterServerRpc(0);
            FinishLocalDismount(dismountPos, dismountYaw, scooter, immediate);
        }

        private void FinishLocalDismount(Vector3 dismountPos, float dismountYaw, NetworkScooter scooter, bool immediate)
        {
            // Capture current camera pose BEFORE teleporting root so the ~0.55s step-off arc starts seamlessly
            Vector3 prevCamPos = FirstPersonCamera != null
                ? FirstPersonCamera.transform.position
                : transform.position + Vector3.up * standingEyeHeight;
            Quaternion prevCamRot = FirstPersonCamera != null
                ? FirstPersonCamera.transform.rotation
                : Quaternion.Euler(0f, dismountYaw, 0f);

            _wasLocallyRiding = false;
            CurrentScooterSpeedKmh = 0f;
            _verticalVelocity = 0f;
            _yaw = dismountYaw;
            _pitch = 0f;
            _riderLookYaw = 0f;
            _riderLookPitch = 0f;

            if (_characterController != null)
            {
                _characterController.enabled = false;
            }

            Quaternion dismountRot = Quaternion.Euler(0f, _yaw, 0f);
            transform.SetPositionAndRotation(dismountPos, dismountRot);

            if (IsSpawned && _networkTransform != null)
            {
                _networkTransform.Teleport(dismountPos, dismountRot, transform.localScale);
            }

            if (_cameraPivot != null)
            {
                _cameraPivot.localPosition = new Vector3(0f, standingEyeHeight, 0f);
                _cameraPivot.localRotation = Quaternion.identity;
            }

            if (immediate)
            {
                _mountTransitionMode = MountTransitionMode.None;
                _dismountTransitionScooter = null;
                if (FirstPersonCamera != null)
                {
                    FirstPersonCamera.transform.localPosition = Vector3.zero;
                    FirstPersonCamera.transform.localRotation = Quaternion.identity;
                }
            }
            else
            {
                _mountTransitionMode = MountTransitionMode.Dismounting;
                _mountTransitionElapsed = 0f;
                _mountCamStartPos = prevCamPos;
                _mountCamStartRot = prevCamRot;
                _dismountTransitionScooter = scooter;
                if (FirstPersonCamera != null)
                {
                    FirstPersonCamera.transform.SetPositionAndRotation(prevCamPos, prevCamRot);
                }
            }

            Physics.SyncTransforms();

            if (_characterController != null)
            {
                _characterController.enabled = true;
            }
        }

        private void HandleActiveScooterCrashed(float impactSpeedKmh)
        {
            if (!IsOwner || _isCrashTumbling)
            {
                return;
            }

            NetworkScooter crashedScooter = ActiveScooter != null ? ActiveScooter : _subscribedCrashScooter;
            if (crashedScooter == null)
            {
                return;
            }

            // Capture camera world pose at exact moment of crash impact
            _crashCamStartPos = FirstPersonCamera != null
                ? FirstPersonCamera.transform.position
                : transform.position + Vector3.up * 1.38f;
            _crashCamStartRot = FirstPersonCamera != null
                ? FirstPersonCamera.transform.rotation
                : transform.rotation;

            float rollSide = crashedScooter.CrashRollSide.Value;
            _crashRollDirection = rollSide >= 0f ? 1f : -1f;
            _crashSeverity01 = Mathf.Clamp01((impactSpeedKmh - 18f) / 48f);

            // Apply survival HP/Fatigue damage & HUD red crash vignette via GoldmoonGameState
            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (state != null)
            {
                state.ApplyScooterCrashDamage(impactSpeedKmh);
            }

            // Eject cleanly to the safe side beside the fallen scooter
            Vector3 ejectPos = crashedScooter.GetSafeDismountPosition();
            float ejectYaw = crashedScooter.transform.eulerAngles.y;

            _wasLocallyRiding = false;
            _pendingMountScooter = null;
            _mountTransitionMode = MountTransitionMode.None;
            _dismountTransitionScooter = null;
            _lastThrottle = 0f;
            _lastBrake = 0f;
            _lastSteer = 0f;
            _lastMoveSpeedNormalized = 0f;
            CurrentScooterSpeedKmh = 0f;
            _verticalVelocity = 0f;
            _yaw = ejectYaw;
            _pitch = 0f;
            _riderLookYaw = 0f;
            _riderLookPitch = 0f;

            crashedScooter.SetLocalPredictedControlVisuals(0f, 0f, 0f);
            SetMountedScooterServerRpc(0);

            if (_characterController != null)
            {
                _characterController.enabled = false;
            }

            Quaternion ejectRot = Quaternion.Euler(0f, _yaw, 0f);
            transform.SetPositionAndRotation(ejectPos, ejectRot);
            if (IsSpawned && _networkTransform != null)
            {
                _networkTransform.Teleport(ejectPos, ejectRot, transform.localScale);
            }

            Physics.SyncTransforms();

            _isCrashTumbling = true;
            _crashTumbleElapsed = 0f;
        }

        private void HandleFirstPersonActionAnimRequested(FirstPersonActionAnimType animType)
        {
            if (!IsOwner || _handsRig == null || animType == FirstPersonActionAnimType.None)
            {
                return;
            }

            if (IsRiding || _isCrashTumbling)
            {
                return;
            }

            _handsRig.PlayActionAnimation(animType);
        }

        private void UpdateWalking(GameInputBridge input)
        {
            if (_characterController != null && !_characterController.enabled)
            {
                _characterController.enabled = true;
            }

            Vector2 look = input.LookDelta;
            _yaw += look.x * lookSensitivity;
            _pitch = Mathf.Clamp(_pitch - look.y * lookSensitivity, -75f, 75f);
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);

            Vector2 move = input.MoveInput;
            float targetSpeed = input.SprintHeld ? sprintSpeed : walkSpeed;
            Vector3 horizontalMove = (transform.right * move.x + transform.forward * move.y) * targetSpeed;

            if (_characterController != null)
            {
                if (_characterController.isGrounded && _verticalVelocity < 0f)
                {
                    _verticalVelocity = -2f;
                }

                _verticalVelocity += gravity * Time.deltaTime;
                Vector3 velocity = horizontalMove + Vector3.up * _verticalVelocity;
                _characterController.Move(velocity * Time.deltaTime);
            }

            _lastMoveSpeedNormalized = Mathf.Clamp01(horizontalMove.magnitude / sprintSpeed);
            CurrentScooterSpeedKmh = 0f;

            if (Time.time >= _nextScooterScanTime)
            {
                _nextScooterScanTime = Time.time + 0.1f;
                _nearbyScooter = FindNearestMountableScooter();
            }

            if (_nearbyScooter != null && !_nearbyScooter.IsOccupied &&
                Vector3.Distance(transform.position, _nearbyScooter.transform.position) <= scooterInteractRadius)
            {
                CanMountNearbyScooter = true;
                InteractPromptText = _nearbyScooter.IsCrashed ? "Dựng & lên xe máy [E]" : "Lên xe máy [E]";
            }
            else
            {
                CanMountNearbyScooter = false;
                InteractPromptText = string.Empty;
            }
        }

        private void UpdateRiding(GameInputBridge input)
        {
            if (_characterController != null && _characterController.enabled)
            {
                _characterController.enabled = false;
            }

            Vector2 look = input.LookDelta;
            _riderLookYaw = Mathf.Clamp(_riderLookYaw + look.x * lookSensitivity, -45f, 45f);
            _riderLookPitch = Mathf.Clamp(_riderLookPitch - look.y * lookSensitivity, -18f, 22f);

            float throttle = input.ThrottleInput;
            float brake = input.BrakeInput;
            float steer = input.SteerInput;

            _lastThrottle = throttle;
            _lastBrake = brake;
            _lastSteer = steer;
            _lastMoveSpeedNormalized = 0f;

            // Immediate local visual prediction for zero-lag handlebars, throttle twist, and brake levers
            ActiveScooter.SetLocalPredictedControlVisuals(throttle, brake, steer);

            bool inputChanged =
                Mathf.Abs(throttle - _sentThrottle) > 0.02f ||
                Mathf.Abs(brake - _sentBrake) > 0.02f ||
                Mathf.Abs(steer - _sentSteer) > 0.02f;

            if (inputChanged || Time.time >= _nextDriveSendTime)
            {
                _sentThrottle = throttle;
                _sentBrake = brake;
                _sentSteer = steer;
                _nextDriveSendTime = Time.time + DriveSendInterval;
                ActiveScooter.SubmitDriveInputServerRpc(throttle, brake, steer);
            }

            CurrentScooterSpeedKmh = ActiveScooter.CurrentSpeedKmh.Value;
            CanMountNearbyScooter = false;
            InteractPromptText = "Xuống xe máy [E]";
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void SetMountedScooterServerRpc(ulong scooterNetId, RpcParams rpcParams = default)
        {
            if (scooterNetId == 0)
            {
                MountedScooterNetId.Value = 0;
                return;
            }

            if (NetworkManager != null &&
                NetworkManager.SpawnManager != null &&
                NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(scooterNetId, out NetworkObject netObj) &&
                netObj != null &&
                netObj.TryGetComponent(out NetworkScooter scooter) &&
                scooter.IsDrivenBy(rpcParams.Receive.SenderClientId))
            {
                MountedScooterNetId.Value = scooterNetId;
            }
        }

        private void OnSlotIndexChanged(int previous, int current)
        {
            ApplySlotColor(current);
        }

        private void OnMountedScooterNetIdChanged(ulong previous, ulong current)
        {
            NetworkScooter previousScooter = ActiveScooter;
            ResolveActiveScooter(current);

            if (!IsOwner)
            {
                return;
            }

            if (current != 0)
            {
                SyncLocalRidingTransition(true, animateTransition: true);
            }
            else if (_wasLocallyRiding && !_isCrashTumbling)
            {
                Vector3 dismountPos = previousScooter != null
                    ? previousScooter.GetSafeDismountPosition()
                    : transform.position + transform.right * -1.1f;
                float dismountYaw = previousScooter != null
                    ? previousScooter.transform.eulerAngles.y
                    : _yaw;
                FinishLocalDismount(dismountPos, dismountYaw, previousScooter, immediate: false);
            }
        }

        private void SyncLocalRidingTransition(bool riding, bool animateTransition)
        {
            if (!IsOwner)
            {
                return;
            }

            if (riding && !_wasLocallyRiding)
            {
                if (animateTransition)
                {
                    _mountCamStartPos = FirstPersonCamera != null
                        ? FirstPersonCamera.transform.position
                        : transform.position + Vector3.up * standingEyeHeight;
                    _mountCamStartRot = FirstPersonCamera != null
                        ? FirstPersonCamera.transform.rotation
                        : Quaternion.Euler(_pitch, _yaw, 0f);
                    _mountTransitionMode = MountTransitionMode.Mounting;
                    _mountTransitionElapsed = 0f;
                    _dismountTransitionScooter = null;
                }
                else
                {
                    _mountTransitionMode = MountTransitionMode.None;
                }

                _wasLocallyRiding = true;
                _riderLookYaw = 0f;
                _riderLookPitch = 0f;
                _verticalVelocity = 0f;
                _sentThrottle = -1f;
                _sentBrake = -1f;
                _sentSteer = 99f;

                _handsRig?.StopActionAnimation();

                if (_characterController != null)
                {
                    _characterController.enabled = false;
                }
            }
            else if (!riding)
            {
                _wasLocallyRiding = false;
                if (_characterController != null && !_isCrashTumbling)
                {
                    _characterController.enabled = true;
                }
            }
        }

        private void ResolveActiveScooter(ulong scooterNetId)
        {
            if (scooterNetId == 0)
            {
                ActiveScooter = null;
                return;
            }

            if (NetworkManager != null &&
                NetworkManager.SpawnManager != null &&
                NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(scooterNetId, out NetworkObject netObj) &&
                netObj != null)
            {
                ActiveScooter = netObj.GetComponent<NetworkScooter>();
                if (IsOwner && ActiveScooter != null)
                {
                    BindScooterCrashSubscription(ActiveScooter);
                }
            }
            else
            {
                ActiveScooter = null;
            }
        }

        private void BindScooterCrashSubscription(NetworkScooter scooter)
        {
            if (_subscribedCrashScooter == scooter)
            {
                return;
            }

            UnsubscribeScooterCrash();
            if (scooter != null)
            {
                _subscribedCrashScooter = scooter;
                _subscribedCrashScooter.DriverCrashed += HandleActiveScooterCrashed;
            }
        }

        private void UnsubscribeScooterCrash()
        {
            if (_subscribedCrashScooter != null)
            {
                _subscribedCrashScooter.DriverCrashed -= HandleActiveScooterCrashed;
                _subscribedCrashScooter = null;
            }
        }

        private void EnsureGameStateSubscribed()
        {
            if (!IsOwner)
            {
                return;
            }

            GoldmoonGameState current = GoldmoonGameState.Instance;
            if (current == null || current == _subscribedGameState)
            {
                return;
            }

            UnsubscribeGameState();
            _subscribedGameState = current;
            _subscribedGameState.FirstPersonActionAnimRequested += HandleFirstPersonActionAnimRequested;
        }

        private void UnsubscribeGameState()
        {
            if (_subscribedGameState != null)
            {
                _subscribedGameState.FirstPersonActionAnimRequested -= HandleFirstPersonActionAnimRequested;
                _subscribedGameState = null;
            }
        }

        private NetworkScooter FindNearestMountableScooter()
        {
            NetworkScooter[] scooters = FindObjectsByType<NetworkScooter>(FindObjectsSortMode.None);
            NetworkScooter closest = null;
            float closestDistSq = scooterInteractRadius * scooterInteractRadius;
            Vector3 myPos = transform.position;

            for (int i = 0; i < scooters.Length; i++)
            {
                NetworkScooter candidate = scooters[i];
                if (candidate == null || !candidate.IsSpawned || candidate.IsOccupied)
                {
                    continue;
                }

                float distSq = (candidate.transform.position - myPos).sqrMagnitude;
                if (distSq <= closestDistSq)
                {
                    closestDistSq = distSq;
                    closest = candidate;
                }
            }

            return closest;
        }

        private void ApplySlotColor(int slot)
        {
            if (_jacketMaterial == null)
            {
                return;
            }

            int idx = Mathf.Abs(slot) % SlotJacketColors.Length;
            Color c = SlotJacketColors[idx];
            _jacketMaterial.color = c;
            if (_jacketMaterial.HasProperty("_BaseColor"))
            {
                _jacketMaterial.SetColor("_BaseColor", c);
            }
        }

        private void DisableSceneFallbackCameras()
        {
            _disabledFallbackCameras.Clear();
            _disabledFallbackListeners.Clear();

            Camera[] allCameras = FindObjectsByType<Camera>(FindObjectsSortMode.None);
            for (int i = 0; i < allCameras.Length; i++)
            {
                Camera cam = allCameras[i];
                if (cam == null || cam == FirstPersonCamera || !cam.enabled)
                {
                    continue;
                }

                if (cam.CompareTag("MainCamera"))
                {
                    cam.enabled = false;
                    _disabledFallbackCameras.Add(cam);

                    AudioListener listener = cam.GetComponent<AudioListener>();
                    if (listener != null && listener.enabled)
                    {
                        listener.enabled = false;
                        _disabledFallbackListeners.Add(listener);
                    }
                }
            }
        }

        private void RestoreSceneFallbackCameras()
        {
            for (int i = 0; i < _disabledFallbackCameras.Count; i++)
            {
                if (_disabledFallbackCameras[i] != null)
                {
                    _disabledFallbackCameras[i].enabled = true;
                }
            }

            for (int i = 0; i < _disabledFallbackListeners.Count; i++)
            {
                if (_disabledFallbackListeners[i] != null)
                {
                    _disabledFallbackListeners[i].enabled = true;
                }
            }

            _disabledFallbackCameras.Clear();
            _disabledFallbackListeners.Clear();
        }

        private static void ConfigureCharacterController(CharacterController cc)
        {
            if (cc == null)
            {
                return;
            }

            cc.radius = 0.34f;
            cc.height = 1.75f;
            cc.center = new Vector3(0f, 0.875f, 0f);
            cc.stepOffset = 0.35f;
            cc.slopeLimit = 45f;
            cc.skinWidth = 0.04f;
        }

        private void BuildProceduralVisuals()
        {
            Transform existing = transform.Find("BodyVisualRoot");
            if (existing != null)
            {
                _bodyVisualRoot = existing;
                Transform jacket = existing.Find("JacketTorso");
                if (jacket != null)
                {
                    Renderer jacketRenderer = jacket.GetComponent<Renderer>();
                    if (jacketRenderer != null)
                    {
                        _jacketMaterial = jacketRenderer.material;
                    }
                }

                return;
            }

            GameObject rootObj = new GameObject("BodyVisualRoot");
            rootObj.transform.SetParent(transform, false);
            _bodyVisualRoot = rootObj.transform;

            Material pantsMat = CreateLitMaterial(new Color(0.16f, 0.18f, 0.22f), 0.2f);
            _jacketMaterial = CreateLitMaterial(SlotJacketColors[0], 0.28f);
            Material helmetMat = CreateLitMaterial(new Color(0.94f, 0.94f, 0.92f), 0.55f);
            Material visorMat = CreateLitMaterial(new Color(0.08f, 0.10f, 0.14f), 0.85f, 0.15f);

            // Lower body / legs capsule
            CreateVisualPrimitive(
                PrimitiveType.Capsule,
                "LowerBody",
                _bodyVisualRoot,
                new Vector3(0f, 0.52f, 0f),
                new Vector3(0.42f, 0.50f, 0.36f),
                pantsMat);

            // Upper torso jacket (slot-colored)
            CreateVisualPrimitive(
                PrimitiveType.Capsule,
                "JacketTorso",
                _bodyVisualRoot,
                new Vector3(0f, 1.06f, 0f),
                new Vector3(0.50f, 0.44f, 0.38f),
                _jacketMaterial);

            // Minimalist left & right third-person arms
            CreateVisualPrimitive(
                PrimitiveType.Capsule,
                "LeftArm3P",
                _bodyVisualRoot,
                new Vector3(-0.30f, 1.02f, 0.06f),
                new Vector3(0.13f, 0.28f, 0.13f),
                _jacketMaterial,
                Quaternion.Euler(14f, 0f, 8f));

            CreateVisualPrimitive(
                PrimitiveType.Capsule,
                "RightArm3P",
                _bodyVisualRoot,
                new Vector3(0.30f, 1.02f, 0.06f),
                new Vector3(0.13f, 0.28f, 0.13f),
                _jacketMaterial,
                Quaternion.Euler(14f, 0f, -8f));

            // Stylized open-face minimalist helmet
            CreateVisualPrimitive(
                PrimitiveType.Sphere,
                "HelmetHead",
                _bodyVisualRoot,
                new Vector3(0f, 1.56f, 0f),
                new Vector3(0.33f, 0.34f, 0.35f),
                helmetMat);

            // Glossy dark visor facing +Z so teammates see facing direction
            CreateVisualPrimitive(
                PrimitiveType.Cube,
                "HelmetVisor",
                _bodyVisualRoot,
                new Vector3(0f, 1.57f, 0.13f),
                new Vector3(0.24f, 0.10f, 0.12f),
                visorMat);
        }

        private void BuildFirstPersonRig()
        {
            Transform existingPivot = transform.Find("CameraPivot");
            if (existingPivot != null)
            {
                _cameraPivot = existingPivot;
                FirstPersonCamera = existingPivot.GetComponentInChildren<Camera>(true);
                _audioListener = existingPivot.GetComponentInChildren<AudioListener>(true);
                _handsRig = existingPivot.GetComponentInChildren<FirstPersonHandsRig>(true);
                return;
            }

            GameObject pivotObj = new GameObject("CameraPivot");
            pivotObj.transform.SetParent(transform, false);
            pivotObj.transform.localPosition = new Vector3(0f, standingEyeHeight, 0f);
            _cameraPivot = pivotObj.transform;

            GameObject camObj = new GameObject("FirstPersonCamera");
            camObj.transform.SetParent(_cameraPivot, false);
            camObj.transform.localPosition = Vector3.zero;
            camObj.transform.localRotation = Quaternion.identity;

            FirstPersonCamera = camObj.AddComponent<Camera>();
            FirstPersonCamera.fieldOfView = 65f;
            FirstPersonCamera.nearClipPlane = 0.05f;
            FirstPersonCamera.farClipPlane = 500f;
            FirstPersonCamera.enabled = false;

            _audioListener = camObj.AddComponent<AudioListener>();
            _audioListener.enabled = false;

            GameObject handsObj = new GameObject("FirstPersonHandsRig");
            handsObj.transform.SetParent(camObj.transform, false);
            handsObj.transform.localPosition = Vector3.zero;
            handsObj.transform.localRotation = Quaternion.identity;
            _handsRig = handsObj.AddComponent<FirstPersonHandsRig>();
            _handsRig.SetVisible(false);
        }

        private static GameObject CreateVisualPrimitive(
            PrimitiveType type,
            string name,
            Transform parent,
            Vector3 localPos,
            Vector3 localScale,
            Material mat,
            Quaternion? localRot = null)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot ?? Quaternion.identity;
            go.transform.localScale = localScale;

            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                Destroy(col);
            }

            Renderer renderer = go.GetComponent<Renderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = mat;
            }

            return go;
        }

        private static Material CreateLitMaterial(Color color, float smoothness = 0.25f, float metallic = 0f)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }

            Material mat = new Material(shader);
            mat.color = color;
            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", color);
            }

            if (mat.HasProperty("_Smoothness"))
            {
                mat.SetFloat("_Smoothness", smoothness);
            }

            if (mat.HasProperty("_Metallic"))
            {
                mat.SetFloat("_Metallic", metallic);
            }

            return mat;
        }
    }
}
