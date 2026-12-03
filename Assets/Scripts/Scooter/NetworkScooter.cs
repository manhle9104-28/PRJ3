using Unity.Netcode;
using UnityEngine;

namespace PRJ3.Scooter
{
    /// <summary>
    /// Server-authoritative networked minimalist motor scooter with zero-lag local driver control visuals.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    [RequireComponent(typeof(NetworkObject))]
    public class NetworkScooter : NetworkBehaviour
    {
        public const ulong NoDriverId = ulong.MaxValue;

        [Header("Appearance")]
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

        public NetworkVariable<ulong> DriverClientId = new NetworkVariable<ulong>(NoDriverId);
        public NetworkVariable<float> CurrentSpeedKmh = new NetworkVariable<float>(0f);
        public NetworkVariable<float> CurrentSteer = new NetworkVariable<float>(0f);
        public NetworkVariable<float> CurrentThrottle = new NetworkVariable<float>(0f);
        public NetworkVariable<float> CurrentBrake = new NetworkVariable<float>(0f);

        public ScooterRigRefs Rig { get; private set; }
        public bool IsOccupied => DriverClientId.Value != NoDriverId;
        public bool IsDrivenBy(ulong clientId) => DriverClientId.Value == clientId;

        // Server simulation state
        private float _serverThrottle;
        private float _serverBrake;
        private float _serverSteer;
        private float _smoothedServerSteer;
        private float _forwardSpeedMs;
        private float _verticalVelocity;
        private float _reverseHoldTimer;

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

        // Cached base local rotations from procedural rig
        private Quaternion _handlebarBaseRot = Quaternion.identity;
        private Quaternion _throttleBaseRot = Quaternion.identity;
        private Quaternion _leftLeverBaseRot = Quaternion.identity;
        private Quaternion _rightLeverBaseRot = Quaternion.identity;
        private Quaternion _bodyBaseRot = Quaternion.identity;
        private bool _baseRotationsCached;
        private Material _taillightMat;
        private bool _taillightBraking;

        private static readonly int EmissionColorProp = Shader.PropertyToID("_EmissionColor");
        private static readonly Color TaillightIdleEmission = new Color(0.95f, 0.12f, 0.12f, 1f) * 1.5f;
        private static readonly Color TaillightBrakeEmission = new Color(1.0f, 0.10f, 0.10f, 1f) * 3.4f;

        private void Awake()
        {
            EnsureVisualBuilt();
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            EnsureVisualBuilt();
            ScooterVisualBuilder.ApplyBodyColor(Rig, bodyColor);

            DriverClientId.OnValueChanged += HandleDriverChanged;

            if (IsServer && NetworkManager != null)
            {
                NetworkManager.OnClientDisconnectCallback += HandleClientDisconnected;
            }
        }

        public override void OnNetworkDespawn()
        {
            DriverClientId.OnValueChanged -= HandleDriverChanged;

            if (NetworkManager != null)
            {
                NetworkManager.OnClientDisconnectCallback -= HandleClientDisconnected;
            }

            base.OnNetworkDespawn();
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
        /// Updates local zero-lag visual control prediction for the active local driver.
        /// </summary>
        public void SetLocalPredictedControlVisuals(float throttle, float brake, float steer)
        {
            _hasLocalPrediction = true;
            _localPredThrottle = Mathf.Clamp01(throttle);
            _localPredBrake = Mathf.Clamp01(brake);
            _localPredSteer = Mathf.Clamp(steer, -1f, 1f);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestMountServerRpc(RpcParams rpcParams = default)
        {
            if (IsOccupied)
            {
                return;
            }

            DriverClientId.Value = rpcParams.Receive.SenderClientId;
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

            _serverThrottle = Mathf.Clamp01(throttle);
            _serverBrake = Mathf.Clamp01(brake);
            _serverSteer = Mathf.Clamp(steer, -1f, 1f);
        }

        /// <summary>
        /// Returns an unobstructed world-space position next to the scooter for safe dismounting.
        /// Checks DismountPointLeft first, then DismountPointRight, then a rear fallback.
        /// </summary>
        public Vector3 GetSafeDismountPosition()
        {
            EnsureVisualBuilt();

            if (Rig != null && Rig.DismountPointLeft != null && IsDismountSpotClear(Rig.DismountPointLeft.position, out Vector3 leftPos))
            {
                return leftPos;
            }

            if (Rig != null && Rig.DismountPointRight != null && IsDismountSpotClear(Rig.DismountPointRight.position, out Vector3 rightPos))
            {
                return rightPos;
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

            if (!IsOccupied)
            {
                ResetServerInputs();
            }

            SimulateServerDrive(dt);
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

            bool isLocalDriver = IsSpawned && NetworkManager != null && IsDrivenBy(NetworkManager.LocalClientId);

            float targetThrottle = (isLocalDriver && _hasLocalPrediction) ? _localPredThrottle : CurrentThrottle.Value;
            float targetBrake = (isLocalDriver && _hasLocalPrediction) ? _localPredBrake : CurrentBrake.Value;
            float targetSteer = (isLocalDriver && _hasLocalPrediction) ? _localPredSteer : CurrentSteer.Value;

            float dt = Time.deltaTime;
            float smooth = 1f - Mathf.Exp(-18f * dt);

            _visSteer = Mathf.Lerp(_visSteer, targetSteer, smooth);
            _visThrottle = Mathf.Lerp(_visThrottle, targetThrottle, smooth);
            _visBrake = Mathf.Lerp(_visBrake, targetBrake, smooth);

            float speedMs = CurrentSpeedKmh.Value / 3.6f;

            // 1. Handlebar steering around angled steering column
            if (Rig.HandlebarPivot != null)
            {
                Rig.HandlebarPivot.localRotation = _handlebarBaseRot * Quaternion.Euler(0f, _visSteer * 28f, 0f);
            }

            // 2. Subtle lean into turns + crisp suspension pitch
            if (Rig.BodyVisualRoot != null)
            {
                float speedFactor = Mathf.Clamp01(Mathf.Abs(speedMs) / 10f);
                float directionSign = speedMs >= -0.05f ? 1f : -1f;
                float targetLean = -_visSteer * speedFactor * 12f * directionSign;
                float targetPitch = (-_visThrottle * 1.2f + (_visBrake > 0.05f && speedMs > 1f ? _visBrake * 2.0f : 0f));

                float bodySmooth = 1f - Mathf.Exp(-10f * dt);
                _visLeanDeg = Mathf.Lerp(_visLeanDeg, targetLean, bodySmooth);
                _visPitchDeg = Mathf.Lerp(_visPitchDeg, targetPitch, bodySmooth);

                Rig.BodyVisualRoot.localRotation = _bodyBaseRot * Quaternion.Euler(_visPitchDeg, 0f, _visLeanDeg);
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

            // 6. Optional minimalist dash speedometer bar & brake light glow
            if (Rig.DashSpeedBarFill != null)
            {
                float normSpeed = Mathf.Clamp01(Mathf.Abs(CurrentSpeedKmh.Value) / (maxForwardSpeedMs * 3.6f));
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
        }

        private void SimulateServerDrive(float dt)
        {
            _smoothedServerSteer = Mathf.MoveTowards(_smoothedServerSteer, _serverSteer, steerResponseSpeed * dt);

            // Longitudinal acceleration / braking / gentle reverse / natural coasting
            if (_serverThrottle > 0.02f)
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
                    float targetSpeed = maxForwardSpeedMs * _serverThrottle;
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
                    _forwardSpeedMs = Mathf.MoveTowards(_forwardSpeedMs, 0f, brakeDeceleration * _serverBrake * dt);
                }
                else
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
            }
            else
            {
                _reverseHoldTimer = 0f;
                float drag = coastDrag + 0.015f * _forwardSpeedMs * _forwardSpeedMs;
                _forwardSpeedMs = Mathf.MoveTowards(_forwardSpeedMs, 0f, drag * dt);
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

            // Horizontal movement with gentle obstacle collision check (kinematic-safe)
            Vector3 currentPos = transform.position;
            Vector3 desiredDisplacement = transform.forward * (_forwardSpeedMs * dt);

            if (desiredDisplacement.sqrMagnitude > 1e-8f)
            {
                Vector3 moveDir = desiredDisplacement.normalized;
                float moveDist = desiredDisplacement.magnitude;
                Vector3 probeOrigin = currentPos + Vector3.up * collisionProbeHeight;

                if (TryFindBlockingObstacle(probeOrigin, moveDir, moveDist + collisionClearance, out RaycastHit hit))
                {
                    // Slide smoothly along wall normal if glancing, stop if head-on
                    Vector3 flatNormal = new Vector3(hit.normal.x, 0f, hit.normal.z);
                    if (flatNormal.sqrMagnitude > 0.001f)
                    {
                        flatNormal.Normalize();
                        float intoWall = Vector3.Dot(moveDir, -flatNormal);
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

            Vector3 nextPos = currentPos + desiredDisplacement;

            // Ground clamping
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
            if (NetworkManager == null || newDriver != NetworkManager.LocalClientId)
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
        }

        private void ResetServerInputs()
        {
            _serverThrottle = 0f;
            _serverBrake = 0f;
            _serverSteer = 0f;
        }

        private void EnsureVisualBuilt()
        {
            if (Rig == null)
            {
                Rig = ScooterVisualBuilder.BuildMinimalistScooter(transform, bodyColor);
            }

            if (Rig != null && !_baseRotationsCached)
            {
                _handlebarBaseRot = Rig.HandlebarPivot != null ? Rig.HandlebarPivot.localRotation : Quaternion.identity;
                _throttleBaseRot = Rig.ThrottleGripVisual != null ? Rig.ThrottleGripVisual.localRotation : Quaternion.identity;
                _leftLeverBaseRot = Rig.LeftBrakeLeverPivot != null ? Rig.LeftBrakeLeverPivot.localRotation : Quaternion.identity;
                _rightLeverBaseRot = Rig.RightBrakeLeverPivot != null ? Rig.RightBrakeLeverPivot.localRotation : Quaternion.identity;
                _bodyBaseRot = Rig.BodyVisualRoot != null ? Rig.BodyVisualRoot.localRotation : Quaternion.identity;
                _baseRotationsCached = true;
            }
        }
    }
}
