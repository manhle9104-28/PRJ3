using System.Collections.Generic;
using PRJ3.Input;
using PRJ3.Networking;
using PRJ3.Scooter;
using PRJ3.Simulator;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;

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
        public NetworkVariable<bool> IsWearingHelmetNet = new NetworkVariable<bool>(false);

        public bool IsRiding => MountedScooterNetId.Value != 0;
        public bool IsWearingHelmet => GetEffectiveWearingHelmet();
        public bool CanMountNearbyScooter { get; private set; }
        public bool IsPushingScooter { get; private set; }
        public bool CanPushNearbyScooter { get; private set; }
        public NetworkScooter PushedScooter { get; private set; }
        public bool IsSittingAtCafe { get; private set; }
        public float CurrentScooterSpeedKmh { get; private set; }
        public string InteractPromptText { get; private set; } = string.Empty;
        public InteractableStation NearestStation { get; private set; }
        public string StationPromptText { get; private set; } = string.Empty;
        public NetworkScooter ActiveScooter { get; private set; }
        public Camera FirstPersonCamera { get; private set; }
        public FirstPersonHandsRig HandsRig => _handsRig;
        public Transform ThirdPersonBodyRoot => _bodyVisualRoot;
        public GameObject ThirdPersonVisualObject => _bodyVisualRoot != null ? _bodyVisualRoot.gameObject : null;
        public StylizedCharacterRig ThirdPersonCharacterRig => _characterRig;
        public bool IsCrashTumbling => _isCrashTumbling;
        public bool IsMountTransitioning => _mountTransitionMode != MountTransitionMode.None;
        public bool IsGrounded => _characterController != null && _characterController.isGrounded;
        public bool IsJumping => _verticalVelocity > 0.35f && !IsGrounded;
        public bool IsPerformingGymWorkout => _gymWorkoutActive;

        [Header("Locomotion")]
        [SerializeField] private float walkSpeed = 4.5f;
        [SerializeField] private float sprintSpeed = 7.2f;
        [SerializeField] private float gravity = -18f;
        [SerializeField] private float standingEyeHeight = 1.60f;
        [SerializeField] private float seatedEyeHeight = 1.18f;
        [SerializeField] private float lookSensitivity = 0.16f;
        [SerializeField] private float scooterInteractRadius = 3.2f;

        [Header("Transitions & Crash")]
        [SerializeField] private float mountTransitionDuration = 0.55f;
        [SerializeField] private float cafeSitTransitionDuration = 0.55f;
        [SerializeField] private float cafeStandTransitionDuration = 0.45f;
        [SerializeField] private float crashTumbleDuration = 1.8f;

        private const float DriveSendInterval = 1f / 30f;
        private const float JumpHeightMeters = 1.15f;
        private const float JumpStaminaCost = 12f;
        private const float JumpCoyoteTime = 0.10f;
        private const float SprintStaminaDrainPerSec = 18f;
        private const float PushScooterStaminaDrainPerSec = 7f;
        private const float SprintExhaustThreshold = 2f;
        private const float SprintRecoverThreshold = 15f;

        private enum MountTransitionMode
        {
            None = 0,
            Mounting = 1,
            Dismounting = 2
        }

        private static readonly Color[] SlotJacketColors =
        {
            new Color(0.14f, 0.23f, 0.42f), // Slot 0 (Mạnh): Tailored Goldmoon Navy Blazer
            new Color(0.16f, 0.46f, 0.44f), // Slot 1: Sage Teal Blazer
            new Color(0.76f, 0.30f, 0.26f)  // Slot 2: Warm Terracotta Blazer
        };

        private CharacterController _characterController;
        private NetworkTransform _networkTransform;
        private Transform _bodyVisualRoot;
        private StylizedCharacterRig _characterRig;
        private Vector3 _lastRemoteBodyWorldPos;
        private bool _hasLastRemoteBodyWorldPos;
        private float _remoteMoveSpeedNormalized;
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
        private float _lastGroundedTime = -10f;
        private bool _wasGroundedLastFrame = true;
        private bool _jumpedThisAirborne;
        private float _peakFallSpeed;
        private float _landingDipOffset;
        private float _landingDipVelocity;
        private bool _sprintExhausted;

        // 1P Gym workout camera & locomotion lock state
        private bool _gymWorkoutActive;
        private float _gymCamVerticalOffset;
        private float _gymCamPitchOffset;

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

        // Push scooter ("Dắt xe") state
        private float _sentPushMove;
        private float _sentPushSteer;
        private float _nextPushSendTime;
        private float _pushStartTime;

        // Café sitting meeting animation state (~0.55s sit down, ~0.45s stand up)
        private bool _cafeStandTransitionActive;
        private float _cafeTransitionElapsed;
        private Vector3 _cafeCamStartPos;
        private Quaternion _cafeCamStartRot = Quaternion.identity;
        private Vector3 _cafeTargetEyePos;
        private Quaternion _cafeTargetEyeRot = Quaternion.identity;
        private Vector3 _cafeReturnStandingPos;
        private bool _cafeMeetingTalking = true;
        private GameObject _cafePropsRoot;
        private Transform _cafeTableSurfaceAnchor;

        // Event subscriptions
        private NetworkScooter _subscribedCrashScooter;
        private GoldmoonGameState _subscribedGameState;

        private void Awake()
        {
            if (Mathf.Approximately(standingEyeHeight, 1.62f))
            {
                standingEyeHeight = 1.60f;
            }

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
            IsWearingHelmetNet.OnValueChanged += OnWearingHelmetNetChanged;

            ApplySlotColor(SlotIndex.Value);

            if (IsOwner)
            {
                LocalInstance = this;
                EnsureGameStateSubscribed();
                SyncOwnerHelmetStateToNetwork();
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
            ApplyCharacterHelmetVisual();
        }

        public override void OnNetworkDespawn()
        {
            if (IsOwner && IsPushingScooter)
            {
                StopPushingScooter();
            }

            SlotIndex.OnValueChanged -= OnSlotIndexChanged;
            MountedScooterNetId.OnValueChanged -= OnMountedScooterNetIdChanged;
            IsWearingHelmetNet.OnValueChanged -= OnWearingHelmetNetChanged;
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

            if (_cafePropsRoot != null)
            {
                Destroy(_cafePropsRoot);
                _cafePropsRoot = null;
                _cafeTableSurfaceAnchor = null;
            }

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
            SyncOwnerHelmetStateToNetwork();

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
                CanPushNearbyScooter = false;
                InteractPromptText = string.Empty;
                CurrentScooterSpeedKmh = 0f;
                return;
            }

            // While seated in a café client meeting (or smoothly standing back up), lock street locomotion
            if (IsSittingAtCafe || _cafeStandTransitionActive)
            {
                if (IsSittingAtCafe)
                {
                    GoldmoonGameState.Instance?.RegenerateStamina(Time.deltaTime, isIdle: true);
                }
                CanMountNearbyScooter = false;
                CanPushNearbyScooter = false;
                InteractPromptText = string.Empty;
                CurrentScooterSpeedKmh = 0f;
                return;
            }

            GameInputBridge input = GameInputBridge.Instance;
            if (input == null)
            {
                return;
            }

            if (_gymWorkoutActive && (_handsRig == null || !_handsRig.IsPlayingActionAnimation || !FirstPersonHandsRig.IsGymActionAnim(_handsRig.ActiveActionAnim)))
            {
                _gymWorkoutActive = false;
            }

            RefreshNearestStation();

            // [F] key toggles "Dắt xe" push mode; [H] key toggles motorbike helmet (New Input System ONLY)
            if (!_gymWorkoutActive && !input.IsUiOverlayBlockingGameplay && !IsTypingInInputField())
            {
                Keyboard kb = Keyboard.current;
                if (kb != null)
                {
                    if (kb.fKey.wasPressedThisFrame)
                    {
                        TryTogglePushScooter();
                    }

                    if (kb.hKey.wasPressedThisFrame)
                    {
                        TryToggleHelmet();
                    }
                }
            }

            if (!_gymWorkoutActive && input.ConsumeInteractPressed())
            {
                bool handledByStation = false;
                if (NearestStation != null)
                {
                    if (!IsRiding)
                    {
                        float stationDist = Vector3.Distance(transform.position, NearestStation.transform.position);
                        if ((!CanMountNearbyScooter && !IsPushingScooter) || stationDist <= 2.6f || IsPushingScooter)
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
                    if (IsPushingScooter)
                    {
                        StopPushingScooter();
                        TryToggleMount();
                    }
                    else
                    {
                        TryToggleMount();
                    }
                }
            }

            if (IsPushingScooter && PushedScooter != null)
            {
                UpdatePushingScooter(input);
            }
            else if (IsRiding && ActiveScooter != null)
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

            // 1B. Café meeting sitting / standing camera transition & table-level talking hands
            if (IsOwner && (IsSittingAtCafe || _cafeStandTransitionActive))
            {
                if (_bodyVisualRoot != null)
                {
                    _bodyVisualRoot.localPosition = Vector3.zero;
                }

                if (_characterRig != null)
                {
                    ApplyCharacterHelmetVisual();

                    if (_characterRig.IsSeated != IsSittingAtCafe)
                    {
                        _characterRig.SetSeatedPose(IsSittingAtCafe);
                    }
                }

                UpdateCafeSeatLateUpdate(Time.deltaTime);
                return;
            }

            // 1C. "Dắt xe" Push Scooter mode: player walks alongside left flank gripping both handlebars
            if (IsOwner && IsPushingScooter && PushedScooter != null)
            {
                if (_bodyVisualRoot != null && _bodyVisualRoot.localPosition != Vector3.zero)
                {
                    _bodyVisualRoot.localPosition = Vector3.zero;
                }

                UpdatePushingScooterLateUpdate();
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

                // Shift third-person stylized body so seated hips rest cleanly on SeatPoint cushion
                if (_bodyVisualRoot != null)
                {
                    _bodyVisualRoot.localPosition = new Vector3(0f, -0.46f, -0.02f);
                }

                if (_characterRig != null)
                {
                    ApplyCharacterHelmetVisual();

                    _characterRig.SetScooterRiderPose(isPassenger: false, steerNormalized: IsOwner ? _lastSteer : 0f, time: Time.time);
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
                        Quaternion targetEyeRot = eyeAnchor.rotation * Quaternion.Euler(_riderLookPitch, _riderLookYaw, 0f) * ComputeActionCameraHeadOffset();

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

                if (_characterRig != null)
                {
                    ApplyCharacterHelmetVisual();

                    if (!IsOwner)
                    {
                        float dt = Mathf.Max(0.001f, Time.deltaTime);
                        if (_hasLastRemoteBodyWorldPos)
                        {
                            Vector3 delta = transform.position - _lastRemoteBodyWorldPos;
                            delta.y = 0f;
                            float speed01 = Mathf.Clamp01((delta.magnitude / dt) / Mathf.Max(1f, walkSpeed));
                            _remoteMoveSpeedNormalized = Mathf.Lerp(_remoteMoveSpeedNormalized, speed01, 1f - Mathf.Exp(-10f * dt));
                        }
                        _lastRemoteBodyWorldPos = transform.position;
                        _hasLastRemoteBodyWorldPos = true;

                        _characterRig.SetWalkingStride(_remoteMoveSpeedNormalized, Time.time);
                    }
                    else if (_characterRig.IsSeated)
                    {
                        _characterRig.SetSeatedPose(false);
                    }
                }

                if (IsOwner)
                {
                    float targetGymY = (_gymWorkoutActive && _handsRig != null) ? _handsRig.GetGymCameraVerticalOffset() : 0f;
                    float targetGymPitch = (_gymWorkoutActive && _handsRig != null) ? _handsRig.GetGymCameraPitchOffset() : 0f;
                    float gymCamLerp = 1f - Mathf.Exp(-16f * Time.deltaTime);
                    _gymCamVerticalOffset = Mathf.Lerp(_gymCamVerticalOffset, targetGymY, gymCamLerp);
                    _gymCamPitchOffset = Mathf.Lerp(_gymCamPitchOffset, targetGymPitch, gymCamLerp);
                    if (!_gymWorkoutActive && Mathf.Abs(_gymCamVerticalOffset) < 0.0005f) _gymCamVerticalOffset = 0f;
                    if (!_gymWorkoutActive && Mathf.Abs(_gymCamPitchOffset) < 0.01f) _gymCamPitchOffset = 0f;

                    if (_cameraPivot != null)
                    {
                        float eyeY = standingEyeHeight + _landingDipOffset + _gymCamVerticalOffset;
                        float effectivePitch = Mathf.Clamp(_pitch + _gymCamPitchOffset, -75f, 75f);
                        _cameraPivot.localPosition = new Vector3(0f, eyeY, 0f);
                        _cameraPivot.localRotation = Quaternion.Euler(effectivePitch, 0f, 0f);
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
                            if (_gymWorkoutActive && (!_handsRig.IsPlayingActionAnimation || !FirstPersonHandsRig.IsGymActionAnim(_handsRig.ActiveActionAnim)))
                            {
                                _gymWorkoutActive = false;
                            }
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

            if (_handsRig.ActiveActionAnim == FirstPersonActionAnimType.EatPho)
            {
                // Gentle rhythmic slurp/nod across the 3 Hanoi Phở chopstick bites
                float biteT = Mathf.Clamp01((p - 0.12f) / 0.76f);
                float nodPitch = Mathf.Sin(biteT * Mathf.PI * 6f) * 3.1f * envelope;
                float slightYaw = Mathf.Sin(biteT * Mathf.PI * 3f) * 1.4f * envelope;
                return Quaternion.Euler(nodPitch, slightYaw, 0f);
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

            if (_handsRig.ActiveActionAnim == FirstPersonActionAnimType.PutOnHelmet)
            {
                // Subtle upward brow-clear lift followed by a crisp settling nod as visor taps down
                float lift = Mathf.Sin(Mathf.Clamp01(p / 0.65f) * Mathf.PI) * -2.2f;
                float tapNod = p > 0.65f ? Mathf.Sin(Mathf.Clamp01((p - 0.65f) / 0.35f) * Mathf.PI) * 2.6f : 0f;
                return Quaternion.Euler((lift + tapNod) * envelope, 0f, 0f);
            }

            if (_handsRig.ActiveActionAnim == FirstPersonActionAnimType.TakeOffHelmet)
            {
                // Gentle upward release lift as helmet slides off the head
                float pullLift = Mathf.Sin(Mathf.Clamp01(p / 0.70f) * Mathf.PI) * -2.5f;
                return Quaternion.Euler(pullLift * envelope, 0f, 0f);
            }

            if (_handsRig.ActiveActionAnim == FirstPersonActionAnimType.GymTreadmillRun)
            {
                // Subtle rhythmic running stride roll synced with treadmill footfalls
                float strideRoll = Mathf.Sin(p * Mathf.PI * 14f) * 1.25f * envelope;
                return Quaternion.Euler(0f, 0f, strideRoll);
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

            if (_isCrashTumbling || _gymWorkoutActive)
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

            // Cancel any active camera arc, crash tumble, cafe sit, push mode, gym workout, or hand action cleanly
            _mountTransitionMode = MountTransitionMode.None;
            _dismountTransitionScooter = null;
            _isCrashTumbling = false;
            _gymWorkoutActive = false;
            _gymCamVerticalOffset = 0f;
            _gymCamPitchOffset = 0f;
            _landingDipOffset = 0f;
            _landingDipVelocity = 0f;
            _jumpedThisAirborne = false;
            _peakFallSpeed = 0f;
            _handsRig?.StopActionAnimation();

            if (IsSittingAtCafe || _cafeStandTransitionActive)
            {
                ExitCafeMeetingSeatImmediate();
            }

            if (IsPushingScooter)
            {
                StopPushingScooter();
            }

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

        /// <summary>
        /// Temporarily toggles the third-person stylized body visual for real planar mirror rendering
        /// without affecting remote teammates or first-person camera occlusion.
        /// </summary>
        public void SetMirrorBodyPreview(bool showInMirrorOnly)
        {
            if (_bodyVisualRoot == null)
            {
                return;
            }

            if (IsSpawned && !IsOwner)
            {
                if (!_bodyVisualRoot.gameObject.activeSelf)
                {
                    _bodyVisualRoot.gameObject.SetActive(true);
                }
                return;
            }

            if (showInMirrorOnly && _characterRig != null)
            {
                // Sync helmet directly to GoldmoonGameState.IsWearingHelmet so putting on your helmet
                // in front of the bathroom mirror reflects accurately!
                ApplyCharacterHelmetVisual();

                if (!IsRiding && !IsSittingAtCafe)
                {
                    if (_characterRig.IsSeated)
                    {
                        _characterRig.SetSeatedPose(false);
                    }

                    _characterRig.SetIdleBreathing(Time.time);
                    if (_characterRig.Head != null)
                    {
                        _characterRig.Head.localRotation = Quaternion.Euler(Mathf.Clamp(_pitch * 0.45f, -22f, 22f), 0f, 0f);
                    }
                }
            }

            if (_bodyVisualRoot.gameObject.activeSelf != showInMirrorOnly)
            {
                _bodyVisualRoot.gameObject.SetActive(showInMirrorOnly);
            }

            // Temporarily hide floating 1st-person hands during mirror camera render so only the complete stylized 3P body reflects!
            if (_handsRig != null && _handsRig.gameObject.activeSelf == showInMirrorOnly)
            {
                _handsRig.gameObject.SetActive(!showInMirrorOnly);
            }
        }

        /// <summary>
        /// Toggles the player's Hanoi motorbike helmet via <see cref="GoldmoonGameState.ToggleHelmet"/>.
        /// Works both on foot and while sitting on a parked or moving motorbike, triggering the 1st-person
        /// PutOnHelmet / TakeOffHelmet hand animation and syncing mirror &amp; remote Co-op teammate visuals.
        /// </summary>
        public bool TryToggleHelmet()
        {
            if ((IsSpawned && !IsOwner) || _isCrashTumbling || IsSittingAtCafe || _cafeStandTransitionActive || _gymWorkoutActive)
            {
                return false;
            }

            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (state == null)
            {
                return false;
            }

            state.ToggleHelmet();
            SyncOwnerHelmetStateToNetwork();
            ApplyCharacterHelmetVisual();
            return true;
        }

        /// <summary>
        /// Toggles "Dắt xe" scooter push mode (also bound to [F]).
        /// If riding an out-of-fuel scooter, immediately dismounts and begins pushing it.
        /// If on foot near an unoccupied scooter (preferring out-of-fuel), enters push mode.
        /// If already pushing, releases the scooter cleanly.
        /// </summary>
        public bool TryTogglePushScooter()
        {
            if (!IsSpawned || !IsOwner || _isCrashTumbling || IsSittingAtCafe || _cafeStandTransitionActive || _gymWorkoutActive)
            {
                return false;
            }

            if (IsPushingScooter)
            {
                StopPushingScooter();
                return true;
            }

            if (IsRiding && ActiveScooter != null)
            {
                if (!ActiveScooter.IsOutOfFuel)
                {
                    return false;
                }

                NetworkScooter emptyScooter = ActiveScooter;
                DismountCurrentScooter(immediate: true);
                return StartPushingScooter(emptyScooter, allowJustDismounted: true);
            }

            NetworkScooter candidate = FindNearestPushableScooter();
            if (candidate == null)
            {
                return false;
            }

            return StartPushingScooter(candidate, allowJustDismounted: false);
        }

        private bool StartPushingScooter(NetworkScooter scooter, bool allowJustDismounted)
        {
            if (scooter == null || !scooter.IsSpawned)
            {
                return false;
            }

            if (scooter.IsOccupied && !(allowJustDismounted && scooter.IsDrivenBy(OwnerClientId)))
            {
                return false;
            }

            if (scooter.IsBeingPushed && !scooter.IsPushedBy(OwnerClientId))
            {
                return false;
            }

            _mountTransitionMode = MountTransitionMode.None;
            _dismountTransitionScooter = null;
            _gymWorkoutActive = false;
            _gymCamVerticalOffset = 0f;
            _gymCamPitchOffset = 0f;
            _handsRig?.StopActionAnimation();

            PushedScooter = scooter;
            IsPushingScooter = true;
            _pushStartTime = Time.time;
            _sentPushMove = -99f;
            _sentPushSteer = -99f;
            _nextPushSendTime = 0f;
            _lastSteer = 0f;
            _lastThrottle = 0f;
            _lastBrake = 0f;
            _riderLookYaw = 0f;
            _riderLookPitch = 0f;
            _verticalVelocity = 0f;

            if (_characterController != null)
            {
                _characterController.enabled = false;
            }

            scooter.RequestStartPushServerRpc();

            // Place immediately alongside the scooter's left flank
            Vector3 sidePos = scooter.transform.TransformPoint(-0.68f, 0f, -0.35f);
            Quaternion sideRot = scooter.transform.rotation;
            _yaw = sideRot.eulerAngles.y;
            _pitch = 0f;
            transform.SetPositionAndRotation(sidePos, sideRot);
            if (_networkTransform != null)
            {
                _networkTransform.Teleport(sidePos, sideRot, transform.localScale);
            }

            Physics.SyncTransforms();
            return true;
        }

        private void StopPushingScooter()
        {
            NetworkScooter scooter = PushedScooter;
            IsPushingScooter = false;
            PushedScooter = null;
            _lastSteer = 0f;
            _lastMoveSpeedNormalized = 0f;
            CurrentScooterSpeedKmh = 0f;

            if (scooter != null && scooter.IsSpawned)
            {
                scooter.SetLocalPredictedControlVisuals(0f, 0f, 0f);
                scooter.SubmitPushInputServerRpc(0f, 0f);
                scooter.RequestStopPushServerRpc();
            }

            _yaw = transform.eulerAngles.y;
            _pitch = 0f;
            _riderLookYaw = 0f;
            _riderLookPitch = 0f;
            _verticalVelocity = 0f;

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

            if (_characterController != null && !IsRiding && !_isCrashTumbling && !IsSittingAtCafe)
            {
                _characterController.enabled = true;
            }
        }

        private void UpdatePushingScooter(GameInputBridge input)
        {
            bool occupiedByOther = PushedScooter != null && PushedScooter.IsOccupied &&
                (!PushedScooter.IsDrivenBy(OwnerClientId) || Time.time - _pushStartTime > 1.2f);
            if (PushedScooter == null || !PushedScooter.IsSpawned || occupiedByOther)
            {
                StopPushingScooter();
                return;
            }

            // If server rejected push request after brief grace window, release cleanly
            if (!PushedScooter.IsPushedBy(OwnerClientId) && Time.time - _pushStartTime > 1.2f)
            {
                StopPushingScooter();
                return;
            }

            if (_characterController != null && _characterController.enabled)
            {
                _characterController.enabled = false;
            }

            Vector2 look = input.LookDelta;
            _riderLookYaw = Mathf.Clamp(_riderLookYaw + look.x * lookSensitivity, -45f, 45f);
            _riderLookPitch = Mathf.Clamp(_riderLookPitch - look.y * lookSensitivity, -22f, 24f);

            Vector2 move = input.MoveInput;
            float pushMove = move.y;
            if (Mathf.Abs(pushMove) < 0.05f)
            {
                pushMove = input.ThrottleInput - input.BrakeInput;
            }
            pushMove = Mathf.Clamp(pushMove, -1f, 1f);

            float pushSteer = Mathf.Clamp(Mathf.Abs(move.x) >= 0.05f ? move.x : input.SteerInput, -1f, 1f);
            _lastSteer = pushSteer;
            _lastThrottle = 0f;
            _lastBrake = 0f;

            PushedScooter.SetLocalPredictedControlVisuals(0f, 0f, pushSteer);

            bool changed =
                Mathf.Abs(pushMove - _sentPushMove) > 0.02f ||
                Mathf.Abs(pushSteer - _sentPushSteer) > 0.02f;

            if (changed || Time.time >= _nextPushSendTime)
            {
                _sentPushMove = pushMove;
                _sentPushSteer = pushSteer;
                _nextPushSendTime = Time.time + DriveSendInterval;
                PushedScooter.SubmitPushInputServerRpc(pushMove, pushSteer);
            }

            float kmh = PushedScooter.CurrentSpeedKmh.Value;
            CurrentScooterSpeedKmh = kmh;
            _lastMoveSpeedNormalized = Mathf.Clamp01(Mathf.Abs(kmh) / 8.6f);

            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (state != null)
            {
                bool pushingMoving = Mathf.Abs(pushMove) > 0.08f || Mathf.Abs(kmh) > 0.25f;
                if (pushingMoving)
                {
                    state.DrainStaminaContinuous(PushScooterStaminaDrainPerSec, Time.deltaTime);
                }
                else
                {
                    state.RegenerateStamina(Time.deltaTime, isIdle: true);
                }
            }

            CanMountNearbyScooter = false;
            CanPushNearbyScooter = false;
            InteractPromptText = "Thả xe [F] • Lên xe [E]";
        }

        private void UpdatePushingScooterLateUpdate()
        {
            if (PushedScooter == null)
            {
                return;
            }

            Vector3 sidePos = PushedScooter.transform.TransformPoint(-0.68f, 0f, -0.35f);
            Quaternion sideRot = PushedScooter.transform.rotation;
            transform.SetPositionAndRotation(sidePos, sideRot);
            _yaw = sideRot.eulerAngles.y;

            float pushSpeed01 = Mathf.Clamp01(Mathf.Abs(PushedScooter.CurrentSpeedKmh.Value) / 8.6f);
            float headBob = Mathf.Abs(Mathf.Sin(Time.time * 6.8f)) * 0.024f * pushSpeed01;

            if (_cameraPivot != null)
            {
                _cameraPivot.localPosition = new Vector3(0f, standingEyeHeight + headBob, 0f);
                // Angle slightly right (+11 deg) and slightly down (+9 deg) so handlebars & road stay centered
                _cameraPivot.localRotation = Quaternion.Euler(9f + _riderLookPitch, 11f + _riderLookYaw, 0f);
            }

            if (FirstPersonCamera != null)
            {
                FirstPersonCamera.transform.localPosition = Vector3.zero;
                FirstPersonCamera.transform.localRotation = Quaternion.identity;
            }

            if (_handsRig != null)
            {
                _handsRig.SetPushingScooterPose(PushedScooter.Rig, _lastSteer, pushSpeed01, Time.time);
            }
        }

        /// <summary>
        /// Smoothly sits the local player down (~0.55s) into a café meeting seat at eye height 1.18m
        /// facing <paramref name="lookTargetPos"/> across the café table (showing coffee cup + Goldmoon proposal folder)
        /// and plays <c>HandsRig.SetCafeSittingPose(...)</c>.
        /// </summary>
        public void EnterCafeMeetingSeat(Vector3 seatPos, Vector3 lookTargetPos)
        {
            if (IsSpawned && !IsOwner)
            {
                return;
            }

            if (IsPushingScooter)
            {
                StopPushingScooter();
            }

            if (IsRiding || (ActiveScooter != null && ActiveScooter.IsDrivenBy(OwnerClientId)))
            {
                DismountCurrentScooter(immediate: true);
            }

            _mountTransitionMode = MountTransitionMode.None;
            _dismountTransitionScooter = null;
            _isCrashTumbling = false;
            _gymWorkoutActive = false;
            _gymCamVerticalOffset = 0f;
            _gymCamPitchOffset = 0f;
            _cafeStandTransitionActive = false;
            _handsRig?.StopActionAnimation();

            _cafeReturnStandingPos = transform.position;

            _cafeCamStartPos = FirstPersonCamera != null
                ? FirstPersonCamera.transform.position
                : transform.position + Vector3.up * standingEyeHeight;
            _cafeCamStartRot = FirstPersonCamera != null
                ? FirstPersonCamera.transform.rotation
                : Quaternion.Euler(_pitch, _yaw, 0f);

            Vector3 flatToTarget = lookTargetPos - seatPos;
            flatToTarget.y = 0f;
            if (flatToTarget.sqrMagnitude < 0.0001f)
            {
                flatToTarget = transform.forward;
                flatToTarget.y = 0f;
                if (flatToTarget.sqrMagnitude < 0.0001f)
                {
                    flatToTarget = Vector3.forward;
                }
            }
            flatToTarget.Normalize();

            float seatYaw = Quaternion.LookRotation(flatToTarget, Vector3.up).eulerAngles.y;
            Quaternion seatRot = Quaternion.Euler(0f, seatYaw, 0f);

            if (_characterController != null)
            {
                _characterController.enabled = false;
            }

            _yaw = seatYaw;
            _pitch = 0f;
            _verticalVelocity = 0f;
            _lastMoveSpeedNormalized = 0f;

            transform.SetPositionAndRotation(seatPos, seatRot);
            if (IsSpawned && _networkTransform != null)
            {
                _networkTransform.Teleport(seatPos, seatRot, transform.localScale);
            }

            _cafeTargetEyePos = seatPos + Vector3.up * seatedEyeHeight;
            Vector3 eyeAimPoint = lookTargetPos;
            if (eyeAimPoint.y - seatPos.y < 0.45f)
            {
                eyeAimPoint.y = seatPos.y + 1.14f;
            }

            Vector3 aimDir = eyeAimPoint - _cafeTargetEyePos;
            _cafeTargetEyeRot = aimDir.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(aimDir.normalized, Vector3.up)
                : seatRot;

            EnsureCafeMeetingTableProps(seatPos, flatToTarget);

            _cafeMeetingTalking = true;
            _cafeTransitionElapsed = 0f;
            IsSittingAtCafe = true;

            Physics.SyncTransforms();
        }

        /// <summary>
        /// Toggles whether the right hand gestures expressively while pitching Goldmoon Media LED slots at the café.
        /// </summary>
        public void SetCafeMeetingTalking(bool isTalking)
        {
            _cafeMeetingTalking = isTalking;
        }

        /// <summary>
        /// Smoothly stands the local player back up (~0.45s) from the café meeting seat to standing eye height (1.62m)
        /// and re-enables the CharacterController.
        /// </summary>
        public void ExitCafeMeetingSeat()
        {
            if (IsSpawned && !IsOwner)
            {
                return;
            }

            if (!IsSittingAtCafe)
            {
                return;
            }

            _cafeCamStartPos = FirstPersonCamera != null
                ? FirstPersonCamera.transform.position
                : _cafeTargetEyePos;
            _cafeCamStartRot = FirstPersonCamera != null
                ? FirstPersonCamera.transform.rotation
                : _cafeTargetEyeRot;

            IsSittingAtCafe = false;
            _cafeStandTransitionActive = true;
            _cafeTransitionElapsed = 0f;

            if (_cafePropsRoot != null)
            {
                _cafePropsRoot.SetActive(false);
            }

            // Step back onto the unobstructed pre-seat standing spot if nearby so the player clears the chair collider
            Vector3 standPos = (_cafeReturnStandingPos - transform.position).sqrMagnitude <= 12.25f
                ? _cafeReturnStandingPos
                : transform.position;
            Quaternion standRot = Quaternion.Euler(0f, _yaw, 0f);
            transform.SetPositionAndRotation(standPos, standRot);
            if (IsSpawned && _networkTransform != null)
            {
                _networkTransform.Teleport(standPos, standRot, transform.localScale);
            }
            if (_cameraPivot != null)
            {
                _cameraPivot.localPosition = new Vector3(0f, standingEyeHeight, 0f);
                _cameraPivot.localRotation = Quaternion.identity;
            }
        }

        private void ExitCafeMeetingSeatImmediate()
        {
            IsSittingAtCafe = false;
            _cafeStandTransitionActive = false;
            _cafeTransitionElapsed = 0f;
            if (_cafePropsRoot != null)
            {
                _cafePropsRoot.SetActive(false);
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

            if (_characterController != null && !IsRiding && !IsPushingScooter && !_isCrashTumbling)
            {
                _characterController.enabled = true;
            }
        }

        private void UpdateCafeSeatLateUpdate(float dt)
        {
            if (IsSittingAtCafe)
            {
                float duration = Mathf.Max(0.1f, cafeSitTransitionDuration);
                _cafeTransitionElapsed += dt;
                float s = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_cafeTransitionElapsed / duration));

                if (FirstPersonCamera != null)
                {
                    float breathY = s >= 0.99f ? Mathf.Sin(Time.time * 1.8f) * 0.005f : 0f;
                    Vector3 targetPos = _cafeTargetEyePos + new Vector3(0f, breathY, 0f);
                    FirstPersonCamera.transform.SetPositionAndRotation(
                        Vector3.Lerp(_cafeCamStartPos, targetPos, s),
                        Quaternion.Slerp(_cafeCamStartRot, _cafeTargetEyeRot, s));
                }

                if (_handsRig != null)
                {
                    _handsRig.SetCafeSittingPose(_cafeTableSurfaceAnchor, Time.time, _cafeMeetingTalking);
                }

                return;
            }

            if (_cafeStandTransitionActive)
            {
                float duration = Mathf.Max(0.1f, cafeStandTransitionDuration);
                _cafeTransitionElapsed += dt;
                float rawT = Mathf.Clamp01(_cafeTransitionElapsed / duration);
                float s = Mathf.SmoothStep(0f, 1f, rawT);

                if (FirstPersonCamera != null && _cameraPivot != null)
                {
                    FirstPersonCamera.transform.SetPositionAndRotation(
                        Vector3.Lerp(_cafeCamStartPos, _cameraPivot.position, s),
                        Quaternion.Slerp(_cafeCamStartRot, _cameraPivot.rotation, s));
                }

                if (_handsRig != null)
                {
                    _handsRig.SetWalkingPose(0f, Time.time);
                }

                if (rawT >= 1f)
                {
                    _cafeStandTransitionActive = false;
                    _pitch = 0f;

                    if (FirstPersonCamera != null)
                    {
                        FirstPersonCamera.transform.localPosition = Vector3.zero;
                        FirstPersonCamera.transform.localRotation = Quaternion.identity;
                    }

                    Physics.SyncTransforms();

                    if (_characterController != null && !IsRiding && !IsPushingScooter && !_isCrashTumbling)
                    {
                        _characterController.enabled = true;
                    }

                    RefreshNearestStation();
                }
            }
        }

        private void EnsureCafeMeetingTableProps(Vector3 seatPos, Vector3 flatForward)
        {
            if (_cafePropsRoot == null)
            {
                _cafePropsRoot = new GameObject("CafeMeetingTableProps");
                _cafeTableSurfaceAnchor = _cafePropsRoot.transform;

                Material cupCeramicMat = CreateLitMaterial(new Color(0.96f, 0.95f, 0.93f, 1f), 0.78f, 0.02f);
                Material coffeeMat = CreateLitMaterial(new Color(0.14f, 0.08f, 0.05f, 1f), 0.88f, 0.04f);
                Material spoonMetalMat = CreateLitMaterial(new Color(0.84f, 0.87f, 0.90f, 1f), 0.88f, 0.90f);
                Material folderNavyMat = CreateLitMaterial(new Color(0.08f, 0.14f, 0.28f, 1f), 0.42f, 0.08f);
                Material folderGoldMat = CreateLitMaterial(new Color(0.92f, 0.74f, 0.24f, 1f), 0.74f, 0.72f);
                Material paperWhiteMat = CreateLitMaterial(new Color(0.97f, 0.97f, 0.96f, 1f), 0.22f, 0.0f);

                // Left side: Vietnamese café espresso cup + saucer + spoon
                Transform cupGroup = new GameObject("CafeCoffeeCup").transform;
                cupGroup.SetParent(_cafeTableSurfaceAnchor, false);
                cupGroup.localPosition = new Vector3(-0.18f, 0f, -0.02f);
                CreateVisualPrimitive(PrimitiveType.Cylinder, "Saucer", cupGroup, new Vector3(0f, 0.006f, 0f), new Vector3(0.145f, 0.006f, 0.145f), cupCeramicMat);
                CreateVisualPrimitive(PrimitiveType.Cylinder, "CupBody", cupGroup, new Vector3(0f, 0.046f, 0f), new Vector3(0.086f, 0.040f, 0.086f), cupCeramicMat);
                CreateVisualPrimitive(PrimitiveType.Cylinder, "CoffeeLiquid", cupGroup, new Vector3(0f, 0.082f, 0f), new Vector3(0.074f, 0.004f, 0.074f), coffeeMat);
                CreateVisualPrimitive(PrimitiveType.Cube, "CupHandle", cupGroup, new Vector3(-0.048f, 0.048f, 0f), new Vector3(0.022f, 0.036f, 0.012f), cupCeramicMat);
                CreateVisualPrimitive(PrimitiveType.Cube, "CoffeeSpoon", cupGroup, new Vector3(0.056f, 0.013f, -0.014f), new Vector3(0.012f, 0.003f, 0.095f), spoonMetalMat, Quaternion.Euler(0f, 24f, 0f));

                // Right-center: Goldmoon Media LED Proposal Folder + presentation slides + gold emblem
                Transform folderGroup = new GameObject("GoldmoonProposalFolder").transform;
                folderGroup.SetParent(_cafeTableSurfaceAnchor, false);
                folderGroup.localPosition = new Vector3(0.13f, 0f, 0.03f);
                folderGroup.localRotation = Quaternion.Euler(0f, -14f, 0f);
                CreateVisualPrimitive(PrimitiveType.Cube, "FolderCover", folderGroup, new Vector3(0f, 0.007f, 0f), new Vector3(0.24f, 0.012f, 0.31f), folderNavyMat);
                CreateVisualPrimitive(PrimitiveType.Cube, "FolderPages", folderGroup, new Vector3(0.004f, 0.014f, 0f), new Vector3(0.224f, 0.004f, 0.292f), paperWhiteMat);
                CreateVisualPrimitive(PrimitiveType.Cube, "FolderGoldBand", folderGroup, new Vector3(0f, 0.0165f, 0.095f), new Vector3(0.224f, 0.002f, 0.032f), folderGoldMat);
                CreateVisualPrimitive(PrimitiveType.Cylinder, "GoldmoonCrest", folderGroup, new Vector3(-0.065f, 0.017f, 0.095f), new Vector3(0.026f, 0.002f, 0.026f), folderGoldMat);
                CreateVisualPrimitive(PrimitiveType.Cube, "SlideChartBarA", folderGroup, new Vector3(-0.045f, 0.0165f, -0.02f), new Vector3(0.028f, 0.002f, 0.075f), folderNavyMat);
                CreateVisualPrimitive(PrimitiveType.Cube, "SlideChartBarB", folderGroup, new Vector3(0.005f, 0.0165f, -0.005f), new Vector3(0.028f, 0.002f, 0.105f), folderGoldMat);
                CreateVisualPrimitive(PrimitiveType.Cube, "SlideChartBarC", folderGroup, new Vector3(0.055f, 0.0165f, 0.010f), new Vector3(0.028f, 0.002f, 0.130f), folderNavyMat);

                // Ensure zero shadow clutter on close-up table props
                Renderer[] renderers = _cafePropsRoot.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < renderers.Length; i++)
                {
                    if (renderers[i] != null)
                    {
                        renderers[i].shadowCastingMode = ShadowCastingMode.Off;
                    }
                }
            }

            Vector3 probeCenter = seatPos + flatForward * 0.56f;
            float tableY = seatPos.y + 0.78f;
            if (Physics.Raycast(probeCenter + Vector3.up * 1.25f, Vector3.down, out RaycastHit hit, 1.35f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.point.y >= seatPos.y + 0.62f && hit.point.y <= seatPos.y + 0.90f)
                {
                    tableY = hit.point.y + 0.004f;
                }
            }

            _cafeTableSurfaceAnchor.SetPositionAndRotation(
                new Vector3(probeCenter.x, tableY, probeCenter.z),
                Quaternion.LookRotation(flatForward, Vector3.up));
            _cafePropsRoot.SetActive(true);
        }

        private NetworkScooter FindNearestPushableScooter()
        {
            NetworkScooter[] scooters = FindObjectsByType<NetworkScooter>(FindObjectsSortMode.None);
            NetworkScooter bestEmpty = null;
            float bestEmptyDistSq = scooterInteractRadius * scooterInteractRadius;
            NetworkScooter bestAny = null;
            float bestAnyDistSq = scooterInteractRadius * scooterInteractRadius;
            Vector3 myPos = transform.position;

            for (int i = 0; i < scooters.Length; i++)
            {
                NetworkScooter candidate = scooters[i];
                if (candidate == null || !candidate.IsSpawned || candidate.IsOccupied)
                {
                    continue;
                }

                if (candidate.IsBeingPushed && !candidate.IsPushedBy(OwnerClientId))
                {
                    continue;
                }

                float distSq = (candidate.transform.position - myPos).sqrMagnitude;
                if (distSq > scooterInteractRadius * scooterInteractRadius)
                {
                    continue;
                }

                if (candidate.IsOutOfFuel && distSq < bestEmptyDistSq)
                {
                    bestEmptyDistSq = distSq;
                    bestEmpty = candidate;
                }

                if (distSq < bestAnyDistSq)
                {
                    bestAnyDistSq = distSq;
                    bestAny = candidate;
                }
            }

            return bestEmpty != null ? bestEmpty : bestAny;
        }

        private static bool IsTypingInInputField()
        {
            EventSystem current = EventSystem.current;
            if (current == null || current.currentSelectedGameObject == null)
            {
                return false;
            }

            return current.currentSelectedGameObject.GetComponent<InputField>() != null;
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
            if (!IsSpawned || !IsOwner || _isCrashTumbling || IsSittingAtCafe || _cafeStandTransitionActive || _gymWorkoutActive)
            {
                return false;
            }

            if (IsPushingScooter)
            {
                StopPushingScooter();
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
            _gymWorkoutActive = false;
            _gymCamVerticalOffset = 0f;
            _gymCamPitchOffset = 0f;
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

            bool isHelmetAnim = animType == FirstPersonActionAnimType.PutOnHelmet ||
                                animType == FirstPersonActionAnimType.TakeOffHelmet;
            bool isGymAnim = FirstPersonHandsRig.IsGymActionAnim(animType);

            if (_isCrashTumbling || IsSittingAtCafe || _cafeStandTransitionActive)
            {
                return;
            }

            if (!isHelmetAnim && (IsRiding || IsPushingScooter))
            {
                return;
            }

            if (isGymAnim)
            {
                _gymWorkoutActive = true;
                _lastMoveSpeedNormalized = 0f;
            }

            _handsRig.PlayActionAnimation(animType);
        }

        /// <summary>
        /// Triggers an on-foot jump using coyote time (0.10s) and Stamina consumption (12 stamina).
        /// Callable from Space bar, mobile NHẢY HUD button, or scripted verification hooks.
        /// </summary>
        public bool TryTriggerJump()
        {
            if ((IsSpawned && !IsOwner) || _characterController == null || !_characterController.enabled)
            {
                return false;
            }

            if (IsRiding || IsPushingScooter || IsSittingAtCafe || _cafeStandTransitionActive ||
                _isCrashTumbling || _gymWorkoutActive || IsMountTransitioning)
            {
                return false;
            }

            bool withinCoyote = _characterController.isGrounded ||
                                (!_jumpedThisAirborne && (Time.time - _lastGroundedTime) <= JumpCoyoteTime);
            if (!withinCoyote)
            {
                return false;
            }

            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (state != null && !state.TryConsumeStamina(JumpStaminaCost))
            {
                state.ShowToast("Hết thể lực — nghỉ một chút để hồi phục!");
                return false;
            }

            _verticalVelocity = Mathf.Sqrt(2f * Mathf.Abs(gravity) * JumpHeightMeters);
            _jumpedThisAirborne = true;
            _lastGroundedTime = -10f;
            _wasGroundedLastFrame = false;
            _peakFallSpeed = 0f;
            _landingDipOffset = 0f;
            return true;
        }

        private void UpdateWalking(GameInputBridge input)
        {
            if (_characterController != null && !_characterController.enabled)
            {
                _characterController.enabled = true;
            }

            Vector2 look = input.LookDelta;
            _yaw += look.x * lookSensitivity;
            float pitchLimit = _gymWorkoutActive ? 45f : 75f;
            _pitch = Mathf.Clamp(_pitch - look.y * lookSensitivity, -pitchLimit, pitchLimit);
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);

            bool grounded = _characterController != null && _characterController.isGrounded;
            if (grounded && _verticalVelocity <= 0.1f)
            {
                if (!_wasGroundedLastFrame && _peakFallSpeed > 2.2f)
                {
                    _landingDipOffset = -Mathf.Clamp((_peakFallSpeed - 2.0f) * 0.014f, 0.025f, 0.085f);
                }

                _lastGroundedTime = Time.time;
                _jumpedThisAirborne = false;
                _peakFallSpeed = 0f;
                if (_verticalVelocity < 0f)
                {
                    _verticalVelocity = -2f;
                }
            }
            else if (!grounded && _verticalVelocity < 0f)
            {
                _peakFallSpeed = Mathf.Max(_peakFallSpeed, -_verticalVelocity);
            }
            _wasGroundedLastFrame = grounded;

            _landingDipOffset = Mathf.SmoothDamp(_landingDipOffset, 0f, ref _landingDipVelocity, 0.085f);
            if (Mathf.Abs(_landingDipOffset) < 0.0005f)
            {
                _landingDipOffset = 0f;
            }

            Vector3 horizontalMove;
            if (_gymWorkoutActive)
            {
                // Gently lock locomotion & discard stray jump taps while performing a 1P Gym set
                input.ConsumeJumpPressed();
                horizontalMove = Vector3.zero;
            }
            else
            {
                if (!IsMountTransitioning && input.ConsumeJumpPressed())
                {
                    TryTriggerJump();
                }

                Vector2 move = input.MoveInput;
                bool isMoving = move.sqrMagnitude > 0.04f;
                GoldmoonGameState state = GoldmoonGameState.Instance;

                if (state != null)
                {
                    if (state.Stamina <= SprintExhaustThreshold)
                    {
                        _sprintExhausted = true;
                    }
                    else if (state.Stamina >= SprintRecoverThreshold)
                    {
                        _sprintExhausted = false;
                    }
                }

                bool wantsSprint = input.SprintHeld && isMoving;
                bool canSprint = wantsSprint && !_sprintExhausted && (state == null || state.Stamina > SprintExhaustThreshold);
                float fitnessSpeedBoost = state != null ? 1f + (Mathf.Max(1, state.FitnessLevel) - 1) * 0.03f : 1f;
                float targetSpeed = canSprint ? (sprintSpeed * fitnessSpeedBoost) : walkSpeed;
                horizontalMove = (transform.right * move.x + transform.forward * move.y) * targetSpeed;

                if (state != null)
                {
                    if (canSprint)
                    {
                        state.DrainStaminaContinuous(SprintStaminaDrainPerSec, Time.deltaTime);
                        if (state.Stamina <= SprintExhaustThreshold)
                        {
                            _sprintExhausted = true;
                        }
                    }
                    else
                    {
                        bool isIdle = !isMoving && grounded;
                        state.RegenerateStamina(Time.deltaTime, isIdle);
                    }
                }
            }

            if (_characterController != null)
            {
                _verticalVelocity += gravity * Time.deltaTime;
                Vector3 velocity = horizontalMove + Vector3.up * _verticalVelocity;
                CollisionFlags flags = _characterController.Move(velocity * Time.deltaTime);
                if ((flags & CollisionFlags.Above) != 0 && _verticalVelocity > 0f)
                {
                    _verticalVelocity = 0f;
                }
            }

            _lastMoveSpeedNormalized = Mathf.Clamp01(horizontalMove.magnitude / sprintSpeed);
            CurrentScooterSpeedKmh = 0f;

            if (_gymWorkoutActive)
            {
                CanMountNearbyScooter = false;
                CanPushNearbyScooter = false;
                InteractPromptText = string.Empty;
                return;
            }

            if (Time.time >= _nextScooterScanTime)
            {
                _nextScooterScanTime = Time.time + 0.1f;
                _nearbyScooter = FindNearestMountableScooter();
            }

            if (_nearbyScooter != null && !_nearbyScooter.IsOccupied &&
                Vector3.Distance(transform.position, _nearbyScooter.transform.position) <= scooterInteractRadius)
            {
                CanMountNearbyScooter = true;
                CanPushNearbyScooter = _nearbyScooter.IsOutOfFuel && (!_nearbyScooter.IsBeingPushed || _nearbyScooter.IsPushedBy(OwnerClientId));
                string bikeLabel = ResolveBikeDisplayLabel(_nearbyScooter);
                if (_nearbyScooter.IsOutOfFuel)
                {
                    InteractPromptText = $"Hết xăng ({bikeLabel})! Dắt xe [F] • Lên xe [E]";
                }
                else
                {
                    InteractPromptText = _nearbyScooter.IsCrashed
                        ? $"Dựng & lên xe {bikeLabel} [E]"
                        : $"Lên xe {bikeLabel} [E]";
                }
            }
            else
            {
                CanMountNearbyScooter = false;
                CanPushNearbyScooter = false;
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
            GoldmoonGameState.Instance?.RegenerateStamina(Time.deltaTime, isIdle: true);
            CanMountNearbyScooter = false;
            CanPushNearbyScooter = ActiveScooter.IsOutOfFuel;
            string activeBikeLabel = ResolveBikeDisplayLabel(ActiveScooter);
            InteractPromptText = ActiveScooter.IsOutOfFuel
                ? "Hết xăng! Bấm [F] để dắt xe"
                : $"Xuống xe {activeBikeLabel} [E]";
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void SetWearingHelmetServerRpc(bool wearing)
        {
            IsWearingHelmetNet.Value = wearing;
        }

        private void OnWearingHelmetNetChanged(bool previous, bool current)
        {
            ApplyCharacterHelmetVisual();
        }

        private bool GetEffectiveWearingHelmet()
        {
            if (!IsSpawned || IsOwner)
            {
                GoldmoonGameState state = GoldmoonGameState.Instance;
                if (state != null)
                {
                    return state.IsWearingHelmet;
                }
            }

            return IsWearingHelmetNet.Value;
        }

        private void SyncOwnerHelmetStateToNetwork()
        {
            if (!IsSpawned || !IsOwner)
            {
                return;
            }

            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (state == null)
            {
                return;
            }

            bool wearing = state.IsWearingHelmet;
            if (IsWearingHelmetNet.Value != wearing)
            {
                if (IsServer)
                {
                    IsWearingHelmetNet.Value = wearing;
                }
                else
                {
                    SetWearingHelmetServerRpc(wearing);
                }
            }
        }

        private void ApplyCharacterHelmetVisual()
        {
            if (_characterRig == null || _characterRig.HelmetObject == null)
            {
                return;
            }

            bool wearing = GetEffectiveWearingHelmet();
            if (_characterRig.HelmetObject.activeSelf != wearing)
            {
                _characterRig.HelmetObject.SetActive(wearing);
            }
        }

        private static string ResolveBikeDisplayLabel(NetworkScooter scooter)
        {
            if (scooter == null)
            {
                return "xe máy";
            }

            if (!string.IsNullOrWhiteSpace(scooter.OwnerDisplayLabel))
            {
                return scooter.OwnerDisplayLabel;
            }

            if (scooter.Rig != null && !string.IsNullOrWhiteSpace(scooter.Rig.OwnerDisplayLabel))
            {
                return scooter.Rig.OwnerDisplayLabel;
            }

            switch (scooter.ModelType)
            {
                case BikeModelType.HondaAirBlade:
                    return "Honda Air Blade";
                case BikeModelType.HondaWave:
                    return "Honda Wave";
                default:
                    return "Honda Vision";
            }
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
                _gymWorkoutActive = false;
                _gymCamVerticalOffset = 0f;
                _gymCamPitchOffset = 0f;
                _riderLookYaw = 0f;
                _riderLookPitch = 0f;
                _verticalVelocity = 0f;
                _sentThrottle = -1f;
                _sentBrake = -1f;
                _sentSteer = 99f;

                if (_handsRig != null &&
                    _handsRig.ActiveActionAnim != FirstPersonActionAnimType.PutOnHelmet &&
                    _handsRig.ActiveActionAnim != FirstPersonActionAnimType.TakeOffHelmet)
                {
                    _handsRig.StopActionAnimation();
                }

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
            _subscribedGameState.StateChanged += HandleGameStateChanged;
        }

        private void UnsubscribeGameState()
        {
            if (_subscribedGameState != null)
            {
                _subscribedGameState.FirstPersonActionAnimRequested -= HandleFirstPersonActionAnimRequested;
                _subscribedGameState.StateChanged -= HandleGameStateChanged;
                _subscribedGameState = null;
            }
        }

        private void HandleGameStateChanged()
        {
            if (!IsOwner)
            {
                return;
            }

            SyncOwnerHelmetStateToNetwork();
            ApplyCharacterHelmetVisual();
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

                if (candidate.IsBeingPushed && !candidate.IsPushedBy(OwnerClientId))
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
            if (_characterRig == null)
            {
                return;
            }

            int idx = Mathf.Abs(slot) % SlotJacketColors.Length;
            _characterRig.SetAccentColor(SlotJacketColors[idx], 0.24f);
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

            cc.radius = 0.28f;
            cc.height = 1.72f;
            cc.center = new Vector3(0f, 0.86f, 0f);
            cc.stepOffset = 0.35f;
            cc.slopeLimit = 45f;
            cc.skinWidth = 0.04f;
        }

        private void BuildProceduralVisuals()
        {
            Transform existing = transform.Find("BodyVisualRoot");
            if (existing != null)
            {
                StylizedCharacterRig existingRig = existing.GetComponentInChildren<StylizedCharacterRig>(true);
                if (existingRig != null)
                {
                    _bodyVisualRoot = existing;
                    _characterRig = existingRig;
                    _characterRig.EnableAutoIdleBreathing = false;
                    return;
                }

                // Upgrade outdated legacy capsule body cleanly
                existing.name = "BodyVisualRoot_Legacy";
                if (Application.isPlaying)
                {
                    Destroy(existing.gameObject);
                }
                else
                {
                    DestroyImmediate(existing.gameObject);
                }
            }

            GameObject rootObj = new GameObject("BodyVisualRoot");
            rootObj.transform.SetParent(transform, false);
            _bodyVisualRoot = rootObj.transform;

            _characterRig = StylizedCharacterBuilder.BuildCharacter(
                _bodyVisualRoot,
                CharacterVisualPreset.ManhSales,
                primaryAccent: SlotJacketColors[0],
                isSeated: false);

            if (_characterRig != null)
            {
                _characterRig.EnableAutoIdleBreathing = false;
            }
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
