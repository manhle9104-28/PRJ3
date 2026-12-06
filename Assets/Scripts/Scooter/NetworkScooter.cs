using System;
using PRJ3.Simulator;
using Unity.Netcode;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace PRJ3.Scooter
{
    /// <summary>
    /// Server-authoritative networked minimalist motor scooter with zero-lag local driver control visuals,
    /// live handlebar LCD dashboard + odometer, dusk/night headlight lighting, and high-speed collision / skid crash physics.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    [RequireComponent(typeof(NetworkObject))]
    public class NetworkScooter : NetworkBehaviour
    {
        public const ulong NoDriverId = ulong.MaxValue;

        [Header("Appearance")]
        [SerializeField] private BikeModelType bikeModelType = BikeModelType.HondaVision;
        [SerializeField] private string ownerDisplayLabel = "Honda Vision (Mạnh)";
        [SerializeField] private string licensePlate = "29-E2 789.01";
        [SerializeField] private Color bodyColor = new Color(0.94f, 0.94f, 0.92f, 1f);

        [Header("Scooter Handling")]
        [SerializeField] private float maxForwardSpeedMs = 18.5f; // ~66.6 km/h for West Hanoi commute
        [SerializeField] private float maxReverseSpeedMs = 3.33f; // ~12 km/h
        [SerializeField] private float acceleration = 10.4f;
        [SerializeField] private float brakeDeceleration = 19.0f;
        [SerializeField] private float coastDrag = 2.9f;
        [SerializeField] private float lowSpeedYawRate = 108f;
        [SerializeField] private float highSpeedYawRate = 48f;
        [SerializeField] private float steerResponseSpeed = 9.6f;
        [SerializeField] private float wheelRadius = 0.28f;

        [Header("Collision & Grounding")]
        [SerializeField] private LayerMask environmentMask = ~0;
        [SerializeField] private float groundProbeUpOffset = 0.95f;
        [SerializeField] private float groundProbeDistance = 2.6f;
        [SerializeField] private float collisionProbeRadius = 0.36f;
        [SerializeField] private float collisionProbeHeight = 0.56f;
        [SerializeField] private float collisionClearance = 0.62f;

        [Header("Crash Physics")]
        [SerializeField] private float crashCollisionSpeedMs = 6.8f;  // ~24.5 km/h
        [SerializeField] private float skidEntrySpeedMs = 14.5f;      // ~52.2 km/h
        [SerializeField] private float skidSustainSeconds = 0.55f;
        [SerializeField] private float crashedSideRollDegrees = 74f;
        [SerializeField] private float crashCooldownSeconds = 1.5f;

        [Header("Fuel & Push Mode (Dắt xe)")]
        [SerializeField] private float fuelDrainPer100Meters = 2.4f;  // ~35-42% per Phú Đô <-> 789 round trip
        [SerializeField] private float fuelThrottleBurnPerSec = 0.045f;
        [SerializeField] private float pushForwardSpeedMs = 2.4f;
        [SerializeField] private float pushReverseSpeedMs = 1.2f;
        [SerializeField] private float pushAcceleration = 8.0f;
        [SerializeField] private float pushYawRate = 68f;

        public NetworkVariable<ulong> DriverClientId = new NetworkVariable<ulong>(NoDriverId);
        public NetworkVariable<ulong> PusherClientId = new NetworkVariable<ulong>(NoDriverId);
        public NetworkVariable<float> FuelPercent = new NetworkVariable<float>(100f);
        public NetworkVariable<float> CurrentSpeedKmh = new NetworkVariable<float>(0f);
        public NetworkVariable<float> CurrentSteer = new NetworkVariable<float>(0f);
        public NetworkVariable<float> CurrentThrottle = new NetworkVariable<float>(0f);
        public NetworkVariable<float> CurrentBrake = new NetworkVariable<float>(0f);
        public NetworkVariable<bool> CrashedState = new NetworkVariable<bool>(false);
        public NetworkVariable<float> CrashRollSide = new NetworkVariable<float>(1f);

        public ScooterRigRefs Rig { get; private set; }
        public BikeModelType ModelType => bikeModelType;
        public string OwnerDisplayLabel => ownerDisplayLabel;
        public string LicensePlate => licensePlate;
        public bool IsOccupied => DriverClientId.Value != NoDriverId;
        public bool IsDrivenBy(ulong clientId) => DriverClientId.Value == clientId;
        public bool IsOutOfFuel => FuelPercent.Value <= 0.05f;
        public bool IsLowFuel => FuelPercent.Value <= 15f;
        public bool IsBeingPushed => PusherClientId.Value != NoDriverId;
        public bool IsPushedBy(ulong clientId) => PusherClientId.Value == clientId;
        public bool IsCrashed => _localCrashedOverride || CrashedState.Value;
        public float OdometerKm { get; private set; }

        /// <summary>
        /// Fired on the driver's machine when this scooter suffers a high-speed collision, extreme skid fall,
        /// or scripted crash. Passes impact speed in km/h.
        /// </summary>
        public event Action<float> DriverCrashed;

        // Server simulation state
        private float _serverThrottle;
        private float _serverBrake;
        private float _serverSteer;
        private float _serverPushMove;
        private float _serverPushSteer;
        private float _serverFuelPercent = 100f;
        private float _smoothedServerSteer;
        private float _forwardSpeedMs;
        private float _verticalVelocity;
        private float _reverseHoldTimer;
        private float _skidFallTimer;
        private float _skidPeakSpeedMs;
        private float _crashCooldownUntil;

        // Fallback crash state if triggered outside NGO spawn (e.g., unit/offline scene tests)
        private bool _localCrashedOverride;
        private float _localCrashRollSide = 1f;

        // Local predicted driver visuals (zero-lag feedback for local rider)
        private bool _hasLocalPrediction;
        private float _localPredThrottle;
        private float _localPredBrake;
        private float _localPredSteer;

        // Smoothed visual state
        private float _visSteer;
        private float _visThrottle;
        private float _visBrake;
        private float _visLeanDeg;
        private float _visPitchDeg;
        private float _crashFallBlend;

        // Cached base local transforms from procedural rig
        private Quaternion _handlebarBaseRot = Quaternion.identity;
        private Quaternion _throttleBaseRot = Quaternion.identity;
        private Quaternion _leftLeverBaseRot = Quaternion.identity;
        private Quaternion _rightLeverBaseRot = Quaternion.identity;
        private Quaternion _bodyBaseRot = Quaternion.identity;
        private Vector3 _bodyBaseLocalPos = Vector3.zero;
        private bool _baseRotationsCached;

        private Material _taillightMat;
        private bool _taillightBraking;
        private Material _headlightMat;
        private Material[] _additionalHeadlightMats;
        private bool _headlightBright;
        private bool _headlightRegistered;

        private static readonly int EmissionColorProp = Shader.PropertyToID("_EmissionColor");
        private static readonly Color TaillightIdleEmission = new Color(0.95f, 0.12f, 0.12f, 1f) * 1.5f;
        private static readonly Color TaillightBrakeEmission = new Color(1.0f, 0.10f, 0.10f, 1f) * 3.4f;
        private static readonly Color HeadlightDayEmission = new Color(1.0f, 0.96f, 0.84f, 1f) * 1.4f;
        private static readonly Color HeadlightNightEmission = new Color(1.0f, 0.96f, 0.86f, 1f) * 3.8f;

        private void Awake()
        {
            EnsureVisualBuilt();
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            EnsureVisualBuilt();
            ScooterVisualBuilder.ApplyBodyColor(Rig, bodyColor);
            RegisterHeadlightWithLightingSystem();

            DriverClientId.OnValueChanged += HandleDriverChanged;
            PusherClientId.OnValueChanged += HandlePusherChanged;

            if (IsServer)
            {
                _serverFuelPercent = Mathf.Clamp(FuelPercent.Value, 0f, 100f);
                if (NetworkManager != null)
                {
                    NetworkManager.OnClientDisconnectCallback += HandleClientDisconnected;
                }
            }
        }

        public override void OnNetworkDespawn()
        {
            DriverClientId.OnValueChanged -= HandleDriverChanged;
            PusherClientId.OnValueChanged -= HandlePusherChanged;

            if (NetworkManager != null)
            {
                NetworkManager.OnClientDisconnectCallback -= HandleClientDisconnected;
            }

            UnregisterHeadlightFromLightingSystem();
            base.OnNetworkDespawn();
        }

        private void OnDestroy()
        {
            UnregisterHeadlightFromLightingSystem();
        }

        /// <summary>
        /// Sets the scooter's painted body color and immediately updates its visual renderer(s) if built.
        /// </summary>
        public void SetBodyColor(Color color)
        {
            bodyColor = color;
            if (Rig != null)
            {
                ScooterVisualBuilder.ApplyBodyColor(Rig, bodyColor);
            }
        }

        /// <summary>
        /// Configures this motorbike's Honda model silhouette, paint color, owner display label,
        /// license plate, and authentic model-specific handling &amp; fuel economy.
        /// Cleanly rebuilds visuals in both Edit Mode and Play Mode.
        /// </summary>
        public void ConfigureBikeModel(BikeModelType modelType, Color color, string ownerLabel, string plate)
        {
            bikeModelType = modelType;
            bodyColor = color;
            ownerDisplayLabel = string.IsNullOrWhiteSpace(ownerLabel) ? GetDefaultOwnerLabel(modelType) : ownerLabel;
            licensePlate = string.IsNullOrWhiteSpace(plate) ? GetDefaultPlate(modelType) : plate;

            ApplyHandlingProfile(modelType);

            UnregisterHeadlightFromLightingSystem();
            _baseRotationsCached = false;
            _taillightMat = null;
            _headlightMat = null;
            _additionalHeadlightMats = null;
            _headlightBright = false;

            Rig = ScooterVisualBuilder.BuildBike(transform, bikeModelType, bodyColor, licensePlate);
            if (Rig != null)
            {
                Rig.ModelType = bikeModelType;
                Rig.OwnerDisplayLabel = ownerDisplayLabel;
                Rig.LicensePlateText = licensePlate;
                ScooterVisualBuilder.ApplyBodyColor(Rig, bodyColor);
                if (Application.isPlaying)
                {
                    Rig.RefreshLicensePlateLabel(licensePlate);
                }
            }

            CacheRigBaseRotations();

            if (Application.isPlaying && IsSpawned)
            {
                RegisterHeadlightWithLightingSystem();
            }

#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                EditorUtility.SetDirty(this);
                if (Rig != null)
                {
                    EditorUtility.SetDirty(Rig);
                }
            }
#endif
        }

        private void ApplyHandlingProfile(BikeModelType modelType)
        {
            wheelRadius = ScooterVisualBuilder.GetWheelRadius(modelType);

            switch (modelType)
            {
                case BikeModelType.HondaAirBlade:
                    maxForwardSpeedMs = 19.8f;      // ~71.3 km/h, punchy sporty 160/125 feel
                    acceleration = 11.4f;
                    brakeDeceleration = 20.0f;
                    coastDrag = 2.8f;
                    lowSpeedYawRate = 104f;
                    highSpeedYawRate = 50f;
                    steerResponseSpeed = 9.8f;
                    fuelDrainPer100Meters = 2.6f;
                    fuelThrottleBurnPerSec = 0.048f;
                    break;

                case BikeModelType.HondaWave:
                    maxForwardSpeedMs = 17.8f;      // ~64.1 km/h, light agile underbone & extra fuel-efficient
                    acceleration = 10.0f;
                    brakeDeceleration = 18.5f;
                    coastDrag = 2.6f;
                    lowSpeedYawRate = 116f;
                    highSpeedYawRate = 51f;
                    steerResponseSpeed = 10.4f;
                    fuelDrainPer100Meters = 1.65f;
                    fuelThrottleBurnPerSec = 0.030f;
                    break;

                default: // HondaVision
                    maxForwardSpeedMs = 18.3f;      // ~65.9 km/h, nimble & smooth urban commuter
                    acceleration = 10.4f;
                    brakeDeceleration = 19.0f;
                    coastDrag = 2.9f;
                    lowSpeedYawRate = 110f;
                    highSpeedYawRate = 48f;
                    steerResponseSpeed = 9.6f;
                    fuelDrainPer100Meters = 2.3f;
                    fuelThrottleBurnPerSec = 0.042f;
                    break;
            }
        }

        private static string GetDefaultOwnerLabel(BikeModelType modelType)
        {
            switch (modelType)
            {
                case BikeModelType.HondaAirBlade:
                    return "Honda Air Blade (Long)";
                case BikeModelType.HondaWave:
                    return "Honda Wave (Huy)";
                default:
                    return "Honda Vision (Mạnh)";
            }
        }

        private static string GetDefaultPlate(BikeModelType modelType)
        {
            switch (modelType)
            {
                case BikeModelType.HondaAirBlade:
                    return "29-E2 789.02";
                case BikeModelType.HondaWave:
                    return "29-E2 789.03";
                default:
                    return "29-E2 789.01";
            }
        }

        /// <summary>
        /// Updates local zero-lag visual control prediction for the active local driver.
        /// </summary>
        public void SetLocalPredictedControlVisuals(float throttle, float brake, float steer)
        {
            _hasLocalPrediction = true;
            _localPredThrottle = Mathf.Clamp01(throttle);
            _localPredBrake = Mathf.Clamp01(brake);
            _localPredSteer = Mathf.Clamp(steer, -1f, 1f);
        }

        /// <summary>
        /// Triggers a crash immediately (for automated Play Mode verification or scripted events).
        /// Works from both server/host and client (relays to server when spawned as a client).
        /// </summary>
        public void TriggerScriptedCrash(float impactSpeedKmh)
        {
            float clampedKmh = Mathf.Clamp(impactSpeedKmh > 0.1f ? impactSpeedKmh : 36f, 18f, 95f);
            float side = Mathf.Abs(_visSteer) > 0.1f ? -Mathf.Sign(_visSteer) : 1f;

            if (!IsSpawned)
            {
                _localCrashedOverride = true;
                _localCrashRollSide = side;
                _forwardSpeedMs = 0f;
                ResetServerInputs();
                DriverCrashed?.Invoke(clampedKmh);
                return;
            }

            if (IsServer)
            {
                TriggerCrash(clampedKmh, side, ignoreCooldown: true);
            }
            else
            {
                RequestScriptedCrashServerRpc(clampedKmh, side);
            }
        }

        /// <summary>
        /// Server-side crash handler: halts scooter, tips body visual onto its side, notifies driver to tumble,
        /// and ejects the driver so the bike lies crashed on the asphalt until re-mounted.
        /// </summary>
        public void TriggerCrash(float impactSpeedKmh, float fallSide = 1f, bool ignoreCooldown = false)
        {
            if (!ignoreCooldown && Time.time < _crashCooldownUntil)
            {
                return;
            }

            _crashCooldownUntil = Time.time + crashCooldownSeconds;
            float clampedKmh = Mathf.Clamp(impactSpeedKmh, 18f, 95f);
            float resolvedSide = fallSide >= 0f ? 1f : -1f;

            _forwardSpeedMs = Mathf.Clamp(_forwardSpeedMs * 0.12f, -1f, 1.2f);
            _skidFallTimer = 0f;
            _skidPeakSpeedMs = 0f;
            ResetServerInputs();

            if (IsSpawned && IsServer)
            {
                ulong crashedDriverId = DriverClientId.Value;
                CrashedState.Value = true;
                CrashRollSide.Value = resolvedSide;
                CurrentSpeedKmh.Value = _forwardSpeedMs * 3.6f;
                CurrentThrottle.Value = 0f;
                CurrentBrake.Value = 0f;

                // Notify driver BEFORE clearing DriverClientId so NetworkPlayerController enters crash-tumble mode
                NotifyDriverCrashedClientRpc(crashedDriverId, clampedKmh, resolvedSide);

                if (crashedDriverId != NoDriverId)
                {
                    DriverClientId.Value = NoDriverId;
                }
            }
            else if (!IsSpawned)
            {
                _localCrashedOverride = true;
                _localCrashRollSide = resolvedSide;
                DriverCrashed?.Invoke(clampedKmh);
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestScriptedCrashServerRpc(float impactSpeedKmh, float fallSide)
        {
            TriggerCrash(impactSpeedKmh, fallSide, ignoreCooldown: true);
        }

        [Rpc(SendTo.Everyone)]
        private void NotifyDriverCrashedClientRpc(ulong crashedDriverClientId, float impactSpeedKmh, float fallSide)
        {
            _localCrashRollSide = fallSide >= 0f ? 1f : -1f;
            _hasLocalPrediction = false;
            _localPredThrottle = 0f;
            _localPredBrake = 0f;
            _localPredSteer = 0f;

            bool isTargetDriver =
                NetworkManager == null ||
                crashedDriverClientId == NoDriverId ||
                NetworkManager.LocalClientId == crashedDriverClientId;

            if (isTargetDriver)
            {
                DriverCrashed?.Invoke(impactSpeedKmh);
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestMountServerRpc(RpcParams rpcParams = default)
        {
            ulong senderId = rpcParams.Receive.SenderClientId;
            if (IsOccupied)
            {
                return;
            }

            if (IsBeingPushed && PusherClientId.Value != senderId)
            {
                return;
            }

            if (IsBeingPushed)
            {
                PusherClientId.Value = NoDriverId;
                ResetPushInputs();
            }

            // Smoothly upright the scooter when the rider picks it back up and mounts
            if (CrashedState.Value)
            {
                CrashedState.Value = false;
            }
            _localCrashedOverride = false;

            DriverClientId.Value = senderId;
            ResetServerInputs();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestDismountServerRpc(RpcParams rpcParams = default)
        {
            if (DriverClientId.Value != rpcParams.Receive.SenderClientId)
            {
                return;
            }

            DriverClientId.Value = NoDriverId;
            ResetServerInputs();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void SubmitDriveInputServerRpc(float throttle, float brake, float steer, RpcParams rpcParams = default)
        {
            if (DriverClientId.Value != rpcParams.Receive.SenderClientId)
            {
                return;
            }

            if (IsCrashed)
            {
                ResetServerInputs();
                return;
            }

            _serverThrottle = Mathf.Clamp01(throttle);
            _serverBrake = Mathf.Clamp01(brake);
            _serverSteer = Mathf.Clamp(steer, -1f, 1f);
        }

        /// <summary>
        /// Refuels the scooter to <paramref name="targetFuelPercent"/> (0..100).
        /// Works cleanly on host, client (relays via ServerRpc), or unspawned test instances.
        /// </summary>
        public void RefuelTo(float targetFuelPercent)
        {
            float clamped = Mathf.Clamp(targetFuelPercent, 0f, 100f);
            if (!IsSpawned)
            {
                _serverFuelPercent = clamped;
                FuelPercent.Value = clamped;
                return;
            }

            if (IsServer)
            {
                _serverFuelPercent = clamped;
                FuelPercent.Value = clamped;
            }
            else
            {
                RequestRefuelServerRpc(clamped);
            }
        }

        /// <summary>
        /// Sets fuel percentage immediately (0..100) for automated Play Mode verification of empty fuel + push mode.
        /// </summary>
        public void SetFuelForTesting(float percent)
        {
            RefuelTo(percent);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestRefuelServerRpc(float targetFuelPercent, RpcParams rpcParams = default)
        {
            float clamped = Mathf.Clamp(targetFuelPercent, 0f, 100f);
            _serverFuelPercent = clamped;
            FuelPercent.Value = clamped;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestStartPushServerRpc(RpcParams rpcParams = default)
        {
            ulong senderId = rpcParams.Receive.SenderClientId;
            if (IsOccupied)
            {
                return;
            }

            if (IsBeingPushed && PusherClientId.Value != senderId)
            {
                return;
            }

            // Upright the scooter smoothly if it had fallen before being pushed
            if (CrashedState.Value)
            {
                CrashedState.Value = false;
            }
            _localCrashedOverride = false;

            PusherClientId.Value = senderId;
            ResetServerInputs();
            ResetPushInputs();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestStopPushServerRpc(RpcParams rpcParams = default)
        {
            if (PusherClientId.Value != rpcParams.Receive.SenderClientId)
            {
                return;
            }

            PusherClientId.Value = NoDriverId;
            ResetPushInputs();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void SubmitPushInputServerRpc(float moveForward, float steer, RpcParams rpcParams = default)
        {
            if (PusherClientId.Value != rpcParams.Receive.SenderClientId || IsOccupied)
            {
                return;
            }

            if (CrashedState.Value)
            {
                CrashedState.Value = false;
                _localCrashedOverride = false;
            }

            _serverPushMove = Mathf.Clamp(moveForward, -1f, 1f);
            _serverPushSteer = Mathf.Clamp(steer, -1f, 1f);
        }

        /// <summary>
        /// Returns an unobstructed world-space position next to the scooter for safe dismounting.
        /// When crashed on its side, prefers the upright side away from the fallen body first.
        /// </summary>
        public Vector3 GetSafeDismountPosition()
        {
            EnsureVisualBuilt();

            Transform firstChoice = Rig != null ? Rig.DismountPointLeft : null;
            Transform secondChoice = Rig != null ? Rig.DismountPointRight : null;

            // Positive roll around +Z tips the scooter toward -X (left), so eject to +X (right) first
            float rollSide = IsSpawned ? CrashRollSide.Value : _localCrashRollSide;
            if (IsCrashed && rollSide > 0f)
            {
                firstChoice = Rig != null ? Rig.DismountPointRight : null;
                secondChoice = Rig != null ? Rig.DismountPointLeft : null;
            }

            if (firstChoice != null && IsDismountSpotClear(firstChoice.position, out Vector3 primaryPos))
            {
                return primaryPos;
            }

            if (secondChoice != null && IsDismountSpotClear(secondChoice.position, out Vector3 secondaryPos))
            {
                return secondaryPos;
            }

            Vector3 rearFallback = transform.position - transform.forward * 1.45f + Vector3.up * 0.1f;
            if (TrySampleGround(rearFallback, out float groundY))
            {
                rearFallback.y = groundY + 0.05f;
            }
            return rearFallback;
        }

        private void FixedUpdate()
        {
            if (!IsSpawned || !IsServer)
            {
                return;
            }

            float dt = Time.fixedDeltaTime;

            if (!IsOccupied && IsBeingPushed)
            {
                ResetServerInputs();
                SimulateServerPush(dt);
            }
            else
            {
                ResetPushInputs();
                if (!IsOccupied || IsCrashed)
                {
                    ResetServerInputs();
                }

                SimulateServerDrive(dt);
            }

            SyncNetworkVariables();
        }

        private void LateUpdate()
        {
            if (Rig == null)
            {
                EnsureVisualBuilt();
                if (Rig == null)
                {
                    return;
                }
            }

            bool isLocalController = IsSpawned && NetworkManager != null &&
                (IsDrivenBy(NetworkManager.LocalClientId) || IsPushedBy(NetworkManager.LocalClientId));

            float targetThrottle = (isLocalController && _hasLocalPrediction && !IsCrashed && !IsBeingPushed) ? _localPredThrottle : CurrentThrottle.Value;
            float targetBrake = (isLocalController && _hasLocalPrediction && !IsCrashed && !IsBeingPushed) ? _localPredBrake : CurrentBrake.Value;
            float targetSteer = (isLocalController && _hasLocalPrediction && !IsCrashed) ? _localPredSteer : CurrentSteer.Value;

            float dt = Time.deltaTime;
            float smooth = 1f - Mathf.Exp(-18f * dt);

            _visSteer = Mathf.Lerp(_visSteer, targetSteer, smooth);
            _visThrottle = Mathf.Lerp(_visThrottle, targetThrottle, smooth);
            _visBrake = Mathf.Lerp(_visBrake, targetBrake, smooth);

            float speedKmh = CurrentSpeedKmh.Value;
            float speedMs = speedKmh / 3.6f;

            // Integrate odometer cleanly while moving (single source of truth, no host double-counting)
            if (Mathf.Abs(speedMs) > 0.05f && dt > 0f)
            {
                OdometerKm += Mathf.Abs(speedMs) * dt * 0.001f;
            }

            // Smooth crash lay-down & mount upright blend
            bool crashedNow = IsCrashed;
            float fallSpeed = crashedNow ? 10.5f : 6.5f;
            _crashFallBlend = Mathf.Lerp(_crashFallBlend, crashedNow ? 1f : 0f, 1f - Mathf.Exp(-fallSpeed * dt));
            if (!crashedNow && _crashFallBlend < 0.001f)
            {
                _crashFallBlend = 0f;
            }

            float rollSide = IsSpawned ? CrashRollSide.Value : _localCrashRollSide;
            if (Mathf.Abs(rollSide) < 0.5f)
            {
                rollSide = 1f;
            }

            // 1. Handlebar steering around angled steering column (kicks naturally when lying crashed)
            if (Rig.HandlebarPivot != null)
            {
                float crashedSteerDeg = rollSide * 26f;
                float steerDeg = Mathf.Lerp(_visSteer * 28f, crashedSteerDeg, _crashFallBlend);
                Rig.HandlebarPivot.localRotation = _handlebarBaseRot * Quaternion.Euler(0f, steerDeg, 0f);
            }

            // 2. Subtle lean into turns (or gentle upright tilt toward pusher) + crisp suspension pitch + 74 deg crash roll
            if (Rig.BodyVisualRoot != null)
            {
                float speedFactor = Mathf.Clamp01(Mathf.Abs(speedMs) / 10f);
                float directionSign = speedMs >= -0.05f ? 1f : -1f;
                float rideLean = IsBeingPushed ? 3.2f : (-_visSteer * speedFactor * 12f * directionSign);
                float ridePitch = IsBeingPushed ? 0f : (-_visThrottle * 1.2f + (_visBrake > 0.05f && speedMs > 1f ? _visBrake * 2.0f : 0f));

                float bodySmooth = 1f - Mathf.Exp(-10f * dt);
                _visLeanDeg = Mathf.Lerp(_visLeanDeg, crashedNow ? 0f : rideLean, bodySmooth);
                _visPitchDeg = Mathf.Lerp(_visPitchDeg, crashedNow ? 0f : ridePitch, bodySmooth);

                float finalRollDeg = Mathf.Lerp(_visLeanDeg, rollSide * crashedSideRollDegrees, _crashFallBlend);
                float finalPitchDeg = Mathf.Lerp(_visPitchDeg, 3.5f, _crashFallBlend);
                Rig.BodyVisualRoot.localRotation = _bodyBaseRot * Quaternion.Euler(finalPitchDeg, 0f, finalRollDeg);

                // Keep fallen side fairing & bar-end resting flush on asphalt (no deep ground clipping)
                Rig.BodyVisualRoot.localPosition = _bodyBaseLocalPos + new Vector3(0f, 0.08f * _crashFallBlend, 0f);
            }

            // 3. Spin both wheels proportional to speed
            float wheelCircumference = 2f * Mathf.PI * Mathf.Max(0.05f, wheelRadius);
            float spinDegrees = (speedMs * dt / wheelCircumference) * 360f;
            if (Mathf.Abs(spinDegrees) > 0.0001f)
            {
                if (Rig.FrontWheel != null)
                {
                    Rig.FrontWheel.Rotate(Vector3.right, spinDegrees, Space.Self);
                }

                if (Rig.RearWheel != null)
                {
                    Rig.RearWheel.Rotate(Vector3.right, spinDegrees, Space.Self);
                }
            }

            // 4. Twist right throttle grip backward toward rider (-X in Unity left-handed coords)
            if (Rig.ThrottleGripVisual != null)
            {
                Rig.ThrottleGripVisual.localRotation = _throttleBaseRot * Quaternion.Euler(-_visThrottle * 38f, 0f, 0f);
            }

            // 5. Squeeze left & right brake levers toward grips when braking
            float leverSqueeze = _visBrake > 0.05f ? _visBrake : 0f;
            if (Rig.LeftBrakeLeverPivot != null)
            {
                Rig.LeftBrakeLeverPivot.localRotation = _leftLeverBaseRot * Quaternion.Euler(0f, -leverSqueeze * 24f, 0f);
            }

            if (Rig.RightBrakeLeverPivot != null)
            {
                Rig.RightBrakeLeverPivot.localRotation = _rightLeverBaseRot * Quaternion.Euler(0f, leverSqueeze * 24f, 0f);
            }

            // 6. Legacy dash bar (if present on any older rig) + brake taillight glow
            if (Rig.DashSpeedBarFill != null)
            {
                float normSpeed = Mathf.Clamp01(Mathf.Abs(speedKmh) / (maxForwardSpeedMs * 3.6f));
                Vector3 barScale = Rig.DashSpeedBarFill.localScale;
                barScale.x = Mathf.Lerp(0.04f, 1.0f, normSpeed);
                Rig.DashSpeedBarFill.localScale = barScale;
            }

            if (Application.isPlaying && Rig.TaillightRenderer != null)
            {
                bool brakingNow = leverSqueeze > 0.05f;
                if (_taillightMat == null)
                {
                    _taillightMat = Rig.TaillightRenderer.material;
                    _taillightBraking = !brakingNow;
                }

                if (_taillightMat != null && brakingNow != _taillightBraking && _taillightMat.HasProperty(EmissionColorProp))
                {
                    _taillightMat.SetColor(EmissionColorProp, brakingNow ? TaillightBrakeEmission : TaillightIdleEmission);
                    _taillightBraking = brakingNow;
                }
            }

            // 7. Live Digital LCD Dashboard + Dusk/Night Headlight Spot
            if (Application.isPlaying)
            {
                GoldmoonGameState state = GoldmoonGameState.Instance;
                float timeHours = state != null ? state.TimeOfDayHours : 7.5f;
                string clockText = state != null ? state.GetFormattedTime() : "07:30";
                bool headlightOn = timeHours >= 18f || timeHours < 6.2f;

                UpdateHeadlightVisuals(headlightOn, timeHours);

                ScooterDigitalDashboard dash = Rig.EnsureDashboard();
                if (dash != null)
                {
                    float fuel01 = Mathf.Clamp01(FuelPercent.Value / 100f);
                    dash.UpdateDashboard(Mathf.Abs(speedKmh), _visThrottle, _visBrake, _visSteer, OdometerKm, clockText, headlightOn, fuel01);
                }
            }
        }

        private void UpdateHeadlightVisuals(bool headlightOn, float timeHours)
        {
            if (Rig == null)
            {
                return;
            }

            HanoiTimeOfDayLighting tod = HanoiTimeOfDayLighting.Instance;
            bool duskOrNight = headlightOn || timeHours >= 17.5f || (tod != null && tod.AreNightLightsActive);

            if (Rig.HeadlightSpot != null)
            {
                if (duskOrNight)
                {
                    if (!Rig.HeadlightSpot.enabled)
                    {
                        Rig.HeadlightSpot.enabled = true;
                    }

                    // If HanoiTimeOfDayLighting is absent, drive soft dusk/night beam directly
                    if (tod == null)
                    {
                        float duskT = timeHours >= 17.5f
                            ? Mathf.Clamp01((timeHours - 17.5f) / 1.2f)
                            : 1f;
                        Rig.HeadlightSpot.intensity = Mathf.Lerp(2.2f, 9.5f, duskT);
                        Rig.HeadlightSpot.range = Mathf.Lerp(24f, 36f, duskT);
                    }
                    else if (Rig.HeadlightSpot.intensity < 1.2f)
                    {
                        Rig.HeadlightSpot.intensity = 6.5f;
                    }
                }
                else if (Rig.HeadlightSpot.enabled)
                {
                    Rig.HeadlightSpot.intensity = 0f;
                    Rig.HeadlightSpot.enabled = false;
                }
            }

            if (Rig.HeadlightLensRenderer != null)
            {
                if (_headlightMat == null)
                {
                    _headlightMat = Rig.HeadlightLensRenderer.material;
                    _headlightBright = !duskOrNight;
                }

                if (_additionalHeadlightMats == null && Rig.AdditionalHeadlightLensRenderers != null && Rig.AdditionalHeadlightLensRenderers.Length > 0)
                {
                    _additionalHeadlightMats = new Material[Rig.AdditionalHeadlightLensRenderers.Length];
                    for (int i = 0; i < Rig.AdditionalHeadlightLensRenderers.Length; i++)
                    {
                        if (Rig.AdditionalHeadlightLensRenderers[i] != null)
                        {
                            _additionalHeadlightMats[i] = Rig.AdditionalHeadlightLensRenderers[i].material;
                        }
                    }
                }

                if (duskOrNight != _headlightBright)
                {
                    Color targetEmission = duskOrNight ? HeadlightNightEmission : HeadlightDayEmission;
                    if (_headlightMat != null && _headlightMat.HasProperty(EmissionColorProp))
                    {
                        _headlightMat.SetColor(EmissionColorProp, targetEmission);
                    }

                    if (_additionalHeadlightMats != null)
                    {
                        for (int i = 0; i < _additionalHeadlightMats.Length; i++)
                        {
                            if (_additionalHeadlightMats[i] != null && _additionalHeadlightMats[i].HasProperty(EmissionColorProp))
                            {
                                _additionalHeadlightMats[i].SetColor(EmissionColorProp, targetEmission);
                            }
                        }
                    }

                    _headlightBright = duskOrNight;
                }
            }
        }

        private void SimulateServerDrive(float dt)
        {
            _smoothedServerSteer = Mathf.MoveTowards(_smoothedServerSteer, _serverSteer, steerResponseSpeed * dt);

            // When crashed, rapidly skid to a complete stop on the asphalt
            if (IsCrashed)
            {
                _skidFallTimer = 0f;
                _skidPeakSpeedMs = 0f;
                _forwardSpeedMs = Mathf.MoveTowards(_forwardSpeedMs, 0f, 16f * dt);
                ApplyGroundAndPosition(transform.position + transform.forward * (_forwardSpeedMs * dt), dt);
                return;
            }

            // Detect sustained extreme high-speed braking skid (>52 km/h, full brake >0.8, hard steer >0.85 for >0.55s)
            bool hardBrakeSteer = IsOccupied && _serverBrake > 0.8f && Mathf.Abs(_serverSteer) > 0.85f;
            bool isSkidding = false;
            if (hardBrakeSteer && (_forwardSpeedMs >= skidEntrySpeedMs || (_skidFallTimer > 0f && _forwardSpeedMs >= 7.5f)))
            {
                isSkidding = true;
                if (_skidFallTimer <= 0f)
                {
                    _skidPeakSpeedMs = _forwardSpeedMs;
                }
                else
                {
                    _skidPeakSpeedMs = Mathf.Max(_skidPeakSpeedMs, _forwardSpeedMs);
                }

                _skidFallTimer += dt;
                if (_skidFallTimer > skidSustainSeconds)
                {
                    float impactKmh = Mathf.Max(_forwardSpeedMs, _skidPeakSpeedMs * 0.85f) * 3.6f;
                    float fallSide = -Mathf.Sign(_serverSteer);
                    TriggerCrash(impactKmh, fallSide);
                    return;
                }
            }
            else
            {
                _skidFallTimer = 0f;
                _skidPeakSpeedMs = 0f;
            }

            // Longitudinal acceleration / braking / gentle reverse / natural coasting
            bool outOfFuel = _serverFuelPercent <= 0.05f;
            float effectiveThrottle = outOfFuel ? 0f : _serverThrottle;

            if (effectiveThrottle > 0.02f)
            {
                _reverseHoldTimer = 0f;
                if (_forwardSpeedMs < -0.1f)
                {
                    _forwardSpeedMs = Mathf.MoveTowards(_forwardSpeedMs, 0f, brakeDeceleration * dt);
                }
                else
                {
                    float speedRatio = Mathf.Clamp01(_forwardSpeedMs / maxForwardSpeedMs);
                    float torqueFactor = Mathf.Lerp(1.15f, 0.42f, speedRatio);
                    float targetSpeed = maxForwardSpeedMs * effectiveThrottle;
                    if (_forwardSpeedMs < targetSpeed)
                    {
                        _forwardSpeedMs = Mathf.MoveTowards(_forwardSpeedMs, targetSpeed, acceleration * torqueFactor * dt);
                    }
                    else
                    {
                        _forwardSpeedMs = Mathf.MoveTowards(_forwardSpeedMs, targetSpeed, coastDrag * dt);
                    }
                }
            }
            else if (_serverBrake > 0.02f)
            {
                if (_forwardSpeedMs > 0.12f)
                {
                    _reverseHoldTimer = 0f;
                    // Locked-wheel slide loses some traction while skidding hard
                    float effectiveBrake = isSkidding ? brakeDeceleration * 0.55f : brakeDeceleration;
                    _forwardSpeedMs = Mathf.MoveTowards(_forwardSpeedMs, 0f, effectiveBrake * _serverBrake * dt);
                }
                else if (!outOfFuel)
                {
                    _reverseHoldTimer += dt;
                    if (_reverseHoldTimer >= 0.22f)
                    {
                        float targetReverse = -maxReverseSpeedMs * _serverBrake;
                        _forwardSpeedMs = Mathf.MoveTowards(_forwardSpeedMs, targetReverse, acceleration * 0.55f * dt);
                    }
                    else
                    {
                        _forwardSpeedMs = Mathf.MoveTowards(_forwardSpeedMs, 0f, brakeDeceleration * dt);
                    }
                }
                else
                {
                    _reverseHoldTimer = 0f;
                    _forwardSpeedMs = Mathf.MoveTowards(_forwardSpeedMs, 0f, brakeDeceleration * dt);
                }
            }
            else
            {
                _reverseHoldTimer = 0f;
                float drag = coastDrag + 0.015f * _forwardSpeedMs * _forwardSpeedMs;
                _forwardSpeedMs = Mathf.MoveTowards(_forwardSpeedMs, 0f, drag * dt);
            }

            // Realistic game-paced fuel drain (~2.4% per 100m + small throttle burn while driven)
            if (IsOccupied && !outOfFuel)
            {
                float distMeters = Mathf.Abs(_forwardSpeedMs) * dt;
                if (distMeters > 0.0001f || _serverThrottle > 0.02f)
                {
                    float distBurn = (distMeters / 100f) * fuelDrainPer100Meters;
                    float throttleBurn = _serverThrottle * fuelThrottleBurnPerSec * dt;
                    _serverFuelPercent = Mathf.Clamp(_serverFuelPercent - distBurn - throttleBurn, 0f, 100f);
                }
            }

            // Speed-dependent agile scooter steering
            float absSpeed = Mathf.Abs(_forwardSpeedMs);
            if (absSpeed > 0.08f && Mathf.Abs(_smoothedServerSteer) > 0.001f)
            {
                float launchRamp = Mathf.Clamp01((absSpeed - 0.08f) / 1.8f);
                float highSpeedT = Mathf.Clamp01(absSpeed / maxForwardSpeedMs);
                float yawRate = Mathf.Lerp(lowSpeedYawRate, highSpeedYawRate, highSpeedT) * launchRamp;
                float dirSign = _forwardSpeedMs >= 0f ? 1f : -1f;
                float deltaYaw = _smoothedServerSteer * yawRate * dirSign * dt;
                transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y + deltaYaw, 0f);
            }

            // Horizontal movement with obstacle collision check + high-speed crash detection
            Vector3 currentPos = transform.position;
            Vector3 desiredDisplacement = transform.forward * (_forwardSpeedMs * dt);

            if (desiredDisplacement.sqrMagnitude > 1e-8f)
            {
                Vector3 moveDir = desiredDisplacement.normalized;
                float moveDist = desiredDisplacement.magnitude;
                Vector3 probeOrigin = currentPos + Vector3.up * collisionProbeHeight;

                if (TryFindBlockingObstacle(probeOrigin, moveDir, moveDist + collisionClearance, out RaycastHit hit))
                {
                    float preImpactSpeedMs = _forwardSpeedMs;
                    Vector3 flatNormal = new Vector3(hit.normal.x, 0f, hit.normal.z);
                    float intoWall = 1f;
                    if (flatNormal.sqrMagnitude > 0.001f)
                    {
                        flatNormal.Normalize();
                        intoWall = Vector3.Dot(moveDir, -flatNormal);
                    }

                    bool hitTrafficVehicle = IsTrafficVehicleCollider(hit.collider);
                    bool significantImpact = hitTrafficVehicle ? intoWall > 0.18f : intoWall > 0.34f;

                    if (IsOccupied && preImpactSpeedMs >= crashCollisionSpeedMs && significantImpact)
                    {
                        float impactKmh = preImpactSpeedMs * 3.6f;
                        float sideDot = Vector3.Dot(transform.right, flatNormal);
                        float fallSide = Mathf.Abs(_smoothedServerSteer) > 0.15f
                            ? -Mathf.Sign(_smoothedServerSteer)
                            : (sideDot >= 0f ? 1f : -1f);
                        TriggerCrash(impactKmh, fallSide);
                        return;
                    }

                    // Low-speed bump or gentle grazing: slide smoothly along wall normal
                    if (flatNormal.sqrMagnitude > 0.001f)
                    {
                        if (intoWall > 0.72f)
                        {
                            desiredDisplacement = Vector3.zero;
                            _forwardSpeedMs *= 0.25f;
                        }
                        else
                        {
                            Vector3 slide = Vector3.ProjectOnPlane(desiredDisplacement, flatNormal);
                            if (slide.sqrMagnitude > 1e-8f &&
                                !TryFindBlockingObstacle(probeOrigin, slide.normalized, slide.magnitude + collisionClearance * 0.8f, out _))
                            {
                                desiredDisplacement = slide;
                                _forwardSpeedMs *= 0.85f;
                            }
                            else
                            {
                                desiredDisplacement = Vector3.zero;
                                _forwardSpeedMs *= 0.3f;
                            }
                        }
                    }
                    else
                    {
                        desiredDisplacement = Vector3.zero;
                        _forwardSpeedMs *= 0.25f;
                    }
                }
            }

            ApplyGroundAndPosition(currentPos + desiredDisplacement, dt);
        }

        private void SimulateServerPush(float dt)
        {
            if (CrashedState.Value)
            {
                CrashedState.Value = false;
                _localCrashedOverride = false;
            }

            _skidFallTimer = 0f;
            _skidPeakSpeedMs = 0f;
            _reverseHoldTimer = 0f;

            _smoothedServerSteer = Mathf.MoveTowards(_smoothedServerSteer, _serverPushSteer, steerResponseSpeed * dt);

            float targetSpeed = _serverPushMove >= 0f
                ? _serverPushMove * pushForwardSpeedMs
                : _serverPushMove * pushReverseSpeedMs;
            _forwardSpeedMs = Mathf.MoveTowards(_forwardSpeedMs, targetSpeed, pushAcceleration * dt);

            float absSpeed = Mathf.Abs(_forwardSpeedMs);
            if (Mathf.Abs(_smoothedServerSteer) > 0.01f && (absSpeed > 0.04f || Mathf.Abs(_serverPushMove) > 0.05f))
            {
                float speedFactor = Mathf.Clamp01(Mathf.Max(absSpeed / 1.2f, 0.35f));
                float dirSign = _forwardSpeedMs >= -0.05f ? 1f : -1f;
                float deltaYaw = _smoothedServerSteer * pushYawRate * speedFactor * dirSign * dt;
                transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y + deltaYaw, 0f);
            }

            Vector3 currentPos = transform.position;
            Vector3 desiredDisplacement = transform.forward * (_forwardSpeedMs * dt);

            if (desiredDisplacement.sqrMagnitude > 1e-8f)
            {
                Vector3 moveDir = desiredDisplacement.normalized;
                float moveDist = desiredDisplacement.magnitude;
                Vector3 probeOrigin = currentPos + Vector3.up * collisionProbeHeight;

                if (TryFindBlockingObstacle(probeOrigin, moveDir, moveDist + collisionClearance, out RaycastHit hit))
                {
                    Vector3 flatNormal = new Vector3(hit.normal.x, 0f, hit.normal.z);
                    if (flatNormal.sqrMagnitude > 0.001f)
                    {
                        flatNormal.Normalize();
                        float intoWall = Vector3.Dot(moveDir, -flatNormal);
                        if (intoWall > 0.75f)
                        {
                            desiredDisplacement = Vector3.zero;
                            _forwardSpeedMs *= 0.25f;
                        }
                        else
                        {
                            Vector3 slide = Vector3.ProjectOnPlane(desiredDisplacement, flatNormal);
                            if (slide.sqrMagnitude > 1e-8f &&
                                !TryFindBlockingObstacle(probeOrigin, slide.normalized, slide.magnitude + collisionClearance * 0.8f, out _))
                            {
                                desiredDisplacement = slide;
                            }
                            else
                            {
                                desiredDisplacement = Vector3.zero;
                                _forwardSpeedMs *= 0.25f;
                            }
                        }
                    }
                    else
                    {
                        desiredDisplacement = Vector3.zero;
                        _forwardSpeedMs *= 0.25f;
                    }
                }
            }

            ApplyGroundAndPosition(currentPos + desiredDisplacement, dt);
        }

        private void ApplyGroundAndPosition(Vector3 nextPos, float dt)
        {
            if (TrySampleGround(nextPos, out float groundY))
            {
                float heightDiff = groundY - nextPos.y;
                if (heightDiff >= -0.35f)
                {
                    nextPos.y = Mathf.Lerp(nextPos.y, groundY, 1f - Mathf.Exp(-24f * dt));
                    _verticalVelocity = 0f;
                }
                else
                {
                    _verticalVelocity -= 18f * dt;
                    nextPos.y += _verticalVelocity * dt;
                    if (nextPos.y < groundY)
                    {
                        nextPos.y = groundY;
                        _verticalVelocity = 0f;
                    }
                }
            }
            else
            {
                _verticalVelocity -= 18f * dt;
                nextPos.y += _verticalVelocity * dt;
                if (nextPos.y < 0f)
                {
                    nextPos.y = 0f;
                    _verticalVelocity = 0f;
                }
            }

            transform.position = nextPos;
        }

        private static bool IsTrafficVehicleCollider(Collider col)
        {
            if (col == null)
            {
                return false;
            }

            if (col.attachedRigidbody != null)
            {
                return true;
            }

            string n = col.gameObject.name;
            return !string.IsNullOrEmpty(n) &&
                   (n.IndexOf("Traffic", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Vehicle", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Car", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Bus", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private void SyncNetworkVariables()
        {
            float kmh = _forwardSpeedMs * 3.6f;
            if (Mathf.Abs(CurrentSpeedKmh.Value - kmh) > 0.08f || (kmh == 0f && CurrentSpeedKmh.Value != 0f))
            {
                CurrentSpeedKmh.Value = kmh;
            }

            if (Mathf.Abs(CurrentSteer.Value - _smoothedServerSteer) > 0.005f || (_smoothedServerSteer == 0f && CurrentSteer.Value != 0f))
            {
                CurrentSteer.Value = _smoothedServerSteer;
            }

            if (Mathf.Abs(CurrentThrottle.Value - _serverThrottle) > 0.005f || (_serverThrottle == 0f && CurrentThrottle.Value != 0f))
            {
                CurrentThrottle.Value = _serverThrottle;
            }

            if (Mathf.Abs(CurrentBrake.Value - _serverBrake) > 0.005f || (_serverBrake == 0f && CurrentBrake.Value != 0f))
            {
                CurrentBrake.Value = _serverBrake;
            }

            if (Mathf.Abs(FuelPercent.Value - _serverFuelPercent) > 0.05f ||
                (_serverFuelPercent <= 0.001f && FuelPercent.Value != 0f) ||
                (_serverFuelPercent >= 99.999f && FuelPercent.Value != 100f))
            {
                FuelPercent.Value = _serverFuelPercent;
            }
        }

        private bool TryFindBlockingObstacle(Vector3 origin, Vector3 direction, float maxDistance, out RaycastHit closestHit)
        {
            closestHit = default;
            RaycastHit[] hits = Physics.SphereCastAll(origin, collisionProbeRadius, direction, maxDistance, environmentMask, QueryTriggerInteraction.Ignore);
            float bestDist = float.MaxValue;
            bool found = false;

            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (IsIgnoredCollision(col))
                {
                    continue;
                }

                // Ignore flat walkable ground slopes
                if (hits[i].normal.y > 0.65f)
                {
                    continue;
                }

                if (hits[i].distance < bestDist)
                {
                    bestDist = hits[i].distance;
                    closestHit = hits[i];
                    found = true;
                }
            }

            return found;
        }

        private bool TrySampleGround(Vector3 worldPos, out float groundY)
        {
            groundY = worldPos.y;
            Vector3 origin = worldPos + Vector3.up * groundProbeUpOffset;
            RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, groundProbeDistance, environmentMask, QueryTriggerInteraction.Ignore);

            float bestY = float.NegativeInfinity;
            bool found = false;

            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (IsIgnoredCollision(col))
                {
                    continue;
                }

                if (hits[i].normal.y < 0.45f)
                {
                    continue;
                }

                if (hits[i].point.y > bestY)
                {
                    bestY = hits[i].point.y;
                    found = true;
                }
            }

            if (found)
            {
                groundY = bestY;
            }
            return found;
        }

        private bool IsDismountSpotClear(Vector3 candidatePos, out Vector3 resolvedPos)
        {
            resolvedPos = candidatePos;
            if (TrySampleGround(candidatePos, out float groundY))
            {
                resolvedPos.y = groundY + 0.05f;
            }

            Vector3 p1 = resolvedPos + Vector3.up * 0.42f;
            Vector3 p2 = resolvedPos + Vector3.up * 1.48f;
            Collider[] overlaps = Physics.OverlapCapsule(p1, p2, 0.32f, environmentMask, QueryTriggerInteraction.Ignore);

            for (int i = 0; i < overlaps.Length; i++)
            {
                if (!IsIgnoredCollision(overlaps[i]))
                {
                    return false;
                }
            }

            return true;
        }

        private bool IsIgnoredCollision(Collider col)
        {
            if (col == null)
            {
                return true;
            }

            if (col.transform == transform || col.transform.IsChildOf(transform))
            {
                return true;
            }

            // Ignore player CharacterControllers so rider capsule doesn't block scooter motion
            if (col is CharacterController)
            {
                return true;
            }

            return false;
        }

        private void HandleDriverChanged(ulong previousDriver, ulong newDriver)
        {
            bool localControls = NetworkManager != null &&
                (newDriver == NetworkManager.LocalClientId || PusherClientId.Value == NetworkManager.LocalClientId);
            if (!localControls)
            {
                _hasLocalPrediction = false;
                _localPredThrottle = 0f;
                _localPredBrake = 0f;
                _localPredSteer = 0f;
            }
        }

        private void HandlePusherChanged(ulong previousPusher, ulong newPusher)
        {
            bool localControls = NetworkManager != null &&
                (DriverClientId.Value == NetworkManager.LocalClientId || newPusher == NetworkManager.LocalClientId);
            if (!localControls)
            {
                _hasLocalPrediction = false;
                _localPredThrottle = 0f;
                _localPredBrake = 0f;
                _localPredSteer = 0f;
            }
        }

        private void HandleClientDisconnected(ulong clientId)
        {
            if (IsServer && DriverClientId.Value == clientId)
            {
                DriverClientId.Value = NoDriverId;
                ResetServerInputs();
            }

            if (IsServer && PusherClientId.Value == clientId)
            {
                PusherClientId.Value = NoDriverId;
                ResetPushInputs();
            }
        }

        private void ResetServerInputs()
        {
            _serverThrottle = 0f;
            _serverBrake = 0f;
            _serverSteer = 0f;
        }

        private void ResetPushInputs()
        {
            _serverPushMove = 0f;
            _serverPushSteer = 0f;
        }

        private void RegisterHeadlightWithLightingSystem()
        {
            if (_headlightRegistered || Rig == null || Rig.HeadlightSpot == null)
            {
                return;
            }

            HanoiTimeOfDayLighting.RegisterHeadlight(Rig.HeadlightSpot);
            _headlightRegistered = true;
        }

        private void UnregisterHeadlightFromLightingSystem()
        {
            if (!_headlightRegistered)
            {
                return;
            }

            if (Rig != null && Rig.HeadlightSpot != null)
            {
                HanoiTimeOfDayLighting.UnregisterHeadlight(Rig.HeadlightSpot);
            }
            _headlightRegistered = false;
        }

        private void EnsureVisualBuilt()
        {
            if (Rig == null || Rig.ModelType != bikeModelType)
            {
                Rig = ScooterVisualBuilder.BuildBike(transform, bikeModelType, bodyColor, licensePlate);
                _baseRotationsCached = false;
            }

            if (Rig != null)
            {
                Rig.ModelType = bikeModelType;
                if (!string.IsNullOrWhiteSpace(ownerDisplayLabel))
                {
                    Rig.OwnerDisplayLabel = ownerDisplayLabel;
                }
                if (!string.IsNullOrWhiteSpace(licensePlate))
                {
                    Rig.LicensePlateText = licensePlate;
                }
            }

            wheelRadius = ScooterVisualBuilder.GetWheelRadius(bikeModelType);
            CacheRigBaseRotations();
        }

        private void CacheRigBaseRotations()
        {
            if (Rig != null && !_baseRotationsCached)
            {
                _handlebarBaseRot = Rig.HandlebarPivot != null ? Rig.HandlebarPivot.localRotation : Quaternion.identity;
                _throttleBaseRot = Rig.ThrottleGripVisual != null ? Rig.ThrottleGripVisual.localRotation : Quaternion.identity;
                _leftLeverBaseRot = Rig.LeftBrakeLeverPivot != null ? Rig.LeftBrakeLeverPivot.localRotation : Quaternion.identity;
                _rightLeverBaseRot = Rig.RightBrakeLeverPivot != null ? Rig.RightBrakeLeverPivot.localRotation : Quaternion.identity;
                _bodyBaseRot = Rig.BodyVisualRoot != null ? Rig.BodyVisualRoot.localRotation : Quaternion.identity;
                _bodyBaseLocalPos = Rig.BodyVisualRoot != null ? Rig.BodyVisualRoot.localPosition : Vector3.zero;
                _baseRotationsCached = true;
            }
        }
    }
}
