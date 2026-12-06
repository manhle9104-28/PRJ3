using System;
using System.Collections.Generic;
using PRJ3.Player;
using PRJ3.Scooter;
using UnityEngine;
using UnityEngine.Rendering;

namespace PRJ3.Simulator
{
    /// <summary>
    /// West Hanoi Traffic Police (CSGT) wrong-way enforcement, high-speed patrol motorbike chase,
    /// procedural two-tone siren audio, safe-zone escape detection (Tower 789 / Phú Đô Home),
    /// and traffic stop negotiation trigger for <c>ShopAndServiceModalsUI</c>.
    /// </summary>
    [DefaultExecutionOrder(-45)]
    public class HanoiPoliceController : MonoBehaviour
    {
        public const long BaseWrongWayFineVnd = 500_000L;
        public const long BaseNoHelmetFineVnd = 300_000L;
        public const long BaseBothFineVnd = 750_000L;

        private const string DefaultViolationReason = "Đi ngược chiều trên tuyến Phạm Hùng / Hoàng Quốc Việt";
        private const string NoHelmetViolationReason = "Không đội mũ bảo hiểm khi lái xe máy";
        private const string BothViolationReason = "Đi ngược chiều & Không đội mũ bảo hiểm";

        private static readonly Vector3[] DefaultCheckpointPositions =
        {
            new Vector3(0f, 0f, -15f),   // Ngã tư Phạm Hùng – Mễ Trì
            new Vector3(0f, 0f, 245f),   // Cầu vượt Mai Dịch
            new Vector3(0f, 0f, 365f)    // Ngã tư Phạm Văn Đồng – Hoàng Quốc Việt
        };

        private static readonly Vector3 Tower789SafeZoneCenter = new Vector3(135f, 0f, 345f);
        private const float Tower789SafeZoneRadius = 28f;

        // Deep Ngõ 147 Phú Đô 4-floor home (-242, 0, -182) & bike parking courtyard (-242, 0, -169)
        private static readonly Vector3 PhuDoSafeZoneCenter = new Vector3(-242f, 0f, -182f);
        private const float PhuDoSafeZoneRadius = 28f;
        private static readonly Vector3 Ngo147CourtyardCenter = new Vector3(-242f, 0f, -169f);
        private const float Ngo147CourtyardRadius = 18f;

        private const float CheckpointDetectionRadius = 45f;
        private const float MinDetectionSpeedKmh = 10f;
        private const float WrongWaySustainSeconds = 0.30f;
        private const float PatrolChaseSpeedMs = 17.5f;
        private const float CatchDistanceMeters = 5.5f;
        private const float SlowCatchSpeedKmh = 6.0f;
        private const float SlowCatchDurationSeconds = 2.5f;
        private const float PostEncounterGraceSeconds = 15.0f;
        private const float PostEscapeGraceSeconds = 12.0f;

        private static HanoiPoliceController _instance;
        private static bool _isQuitting;

        public static HanoiPoliceController Instance
        {
            get
            {
                if (_isQuitting)
                {
                    return null;
                }

                if (_instance == null)
                {
                    _instance = FindFirstObjectByType<HanoiPoliceController>();
                }

                return _instance;
            }
        }

        public bool IsChasing { get; private set; }
        public bool IsStopDialogueActive { get; private set; }
        public float ChaseEscapeProgress { get; private set; }
        public float DistanceToNearestOfficer { get; private set; } = 999f;
        public PoliceViolationType CurrentViolationType { get; private set; } = PoliceViolationType.WrongWay;
        public long CurrentBaseFineVnd { get; private set; } = BaseWrongWayFineVnd;
        public string ViolationReason { get; private set; } = DefaultViolationReason;
        public IReadOnlyList<Vector3> CheckpointPositions => _checkpoints;

        public event Action StateChanged;
        public event Action<long, string> CaughtByPoliceRequested;

        private readonly List<Vector3> _checkpoints = new List<Vector3>(DefaultCheckpointPositions);
        private readonly List<GameObject> _checkpointVisuals = new List<GameObject>();
        private readonly List<Material> _runtimeMaterials = new List<Material>();

        private AudioSource _sirenSource;
        private AudioClip _sirenClip;

        // Chasing patrol bike hierarchy
        private GameObject _patrolBikeRoot;
        private Transform _patrolBikeBody;
        private Transform _patrolFrontWheel;
        private Transform _patrolRearWheel;
        private StylizedCharacterRig _patrolOfficerRig;
        private Renderer _beaconRedRenderer;
        private Renderer _beaconBlueRenderer;
        private Light _beaconRedLight;
        private Light _beaconBlueLight;

        private Material _matRedBeaconOn;
        private Material _matRedBeaconOff;
        private Material _matBlueBeaconOn;
        private Material _matBlueBeaconOff;

        private float _wrongWaySustainTimer;
        private float _slowSpeedTimer;
        private float _graceCooldownUntil;
        private float _initialEscapeDistance = 120f;
        private float _patrolCurrentSpeedMs;
        private bool _beaconRedPhase;
        private float _beaconFlashTimer;
        private bool _pausedGameStateForStop;
        private bool _startedAtPhuDoSafe;
        private bool _startedAtTower789Safe;

        private static readonly int BaseColorProp = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorProp = Shader.PropertyToID("_Color");
        private static readonly int SmoothnessProp = Shader.PropertyToID("_Smoothness");
        private static readonly int MetallicProp = Shader.PropertyToID("_Metallic");
        private static readonly int EmissionColorProp = Shader.PropertyToID("_EmissionColor");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
            _isQuitting = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrapAfterSceneLoad()
        {
            if (!_isQuitting && Application.isPlaying)
            {
                EnsureInstance();
            }
        }

        public static HanoiPoliceController EnsureInstance()
        {
            if (_isQuitting)
            {
                return null;
            }

            if (_instance != null)
            {
                return _instance;
            }

            _instance = FindFirstObjectByType<HanoiPoliceController>();
            if (_instance == null)
            {
                GameObject systems = GameObject.Find("GameSystems");
                if (systems != null)
                {
                    _instance = systems.AddComponent<HanoiPoliceController>();
                }
                else
                {
                    GameObject go = new GameObject("HanoiPoliceController");
                    _instance = go.AddComponent<HanoiPoliceController>();
                }
            }

            return _instance;
        }

        private void Awake()
        {
            _isQuitting = false;
            if (_instance != null && _instance != this)
            {
                Destroy(this);
                return;
            }

            _instance = this;
            EnsureSirenAudio();
            RebuildCheckpointVisuals();
            EnsurePatrolBikeBuilt();
            if (_patrolBikeRoot != null)
            {
                _patrolBikeRoot.SetActive(false);
            }
        }

        private void OnApplicationQuit()
        {
            _isQuitting = true;
        }

        private void OnDestroy()
        {
            StopSiren();

            if (_sirenClip != null)
            {
                Destroy(_sirenClip);
                _sirenClip = null;
            }

            for (int i = 0; i < _runtimeMaterials.Count; i++)
            {
                if (_runtimeMaterials[i] != null)
                {
                    Destroy(_runtimeMaterials[i]);
                }
            }
            _runtimeMaterials.Clear();

            if (_instance == this)
            {
                _instance = null;
            }
        }

        /// <summary>
        /// Configures the West Hanoi CSGT checkpoint positions and refreshes roadside officer posts.
        /// </summary>
        public void ConfigureCheckpoints(Vector3[] positions)
        {
            _checkpoints.Clear();
            if (positions != null && positions.Length > 0)
            {
                for (int i = 0; i < positions.Length; i++)
                {
                    _checkpoints.Add(positions[i]);
                }
            }
            else
            {
                _checkpoints.AddRange(DefaultCheckpointPositions);
            }

            RebuildCheckpointVisuals();
        }

        /// <summary>
        /// Pure Vietnam right-hand traffic lane check for Phạm Hùng / Phạm Văn Đồng and Hoàng Quốc Việt.
        /// </summary>
        public static bool IsWrongWayPosition(Vector3 pos, Vector3 forward)
        {
            Vector3 flatFwd = new Vector3(forward.x, 0f, forward.z);
            if (flatFwd.sqrMagnitude < 0.0001f)
            {
                return false;
            }
            flatFwd.Normalize();

            // 1. Phạm Hùng / Phạm Văn Đồng corridor (|x| <= 18, z in -60..390)
            // West carriageway (x < -1.5) is Southbound (-Z) -> going North (fwd.z > 0.45) is WRONG WAY.
            // East carriageway (x > 1.5) is Northbound (+Z) -> going South (fwd.z < -0.45) is WRONG WAY.
            if (Mathf.Abs(pos.x) <= 18f && pos.z >= -60f && pos.z <= 390f)
            {
                if (pos.x < -1.5f && flatFwd.z > 0.45f)
                {
                    return true;
                }

                if (pos.x > 1.5f && flatFwd.z < -0.45f)
                {
                    return true;
                }
            }

            // 2. Hoàng Quốc Việt corridor (x in 12..190, |z - 365| <= 16)
            // South carriageway (z < 363.5) is Eastbound (+X) -> going West (fwd.x < -0.45) is WRONG WAY.
            // North carriageway (z > 366.5) is Westbound (-X) -> going East (fwd.x > 0.45) is WRONG WAY.
            if (pos.x >= 12f && pos.x <= 190f && Mathf.Abs(pos.z - 365f) <= 16f)
            {
                if (pos.z < 363.5f && flatFwd.x < -0.45f)
                {
                    return true;
                }

                if (pos.z > 366.5f && flatFwd.x > 0.45f)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Resolves the base CSGT fine (VND) for a given violation category.
        /// </summary>
        public static long GetBaseFineForViolation(PoliceViolationType violationType)
        {
            switch (violationType)
            {
                case PoliceViolationType.NoHelmet:
                    return BaseNoHelmetFineVnd;
                case PoliceViolationType.Both:
                    return BaseBothFineVnd;
                default:
                    return BaseWrongWayFineVnd;
            }
        }

        /// <summary>
        /// Resolves the human-readable Vietnamese CSGT citation reason for a given violation category.
        /// </summary>
        public static string GetReasonForViolation(PoliceViolationType violationType)
        {
            switch (violationType)
            {
                case PoliceViolationType.NoHelmet:
                    return NoHelmetViolationReason;
                case PoliceViolationType.Both:
                    return BothViolationReason;
                default:
                    return DefaultViolationReason;
            }
        }

        /// <summary>
        /// Immediately starts a CSGT pursuit for wrong-way riding (usable for automated Play Mode verification).
        /// </summary>
        public void TriggerScriptedWrongWayViolation()
        {
            TriggerScriptedViolation(PoliceViolationType.WrongWay);
        }

        /// <summary>
        /// Immediately starts a CSGT pursuit for riding without a helmet (usable for automated Play Mode verification).
        /// </summary>
        public void TriggerScriptedNoHelmetViolation()
        {
            TriggerScriptedViolation(PoliceViolationType.NoHelmet);
        }

        /// <summary>
        /// Immediately starts a CSGT pursuit for the specified violation type.
        /// </summary>
        public void TriggerScriptedViolation(PoliceViolationType violationType)
        {
            if (IsStopDialogueActive)
            {
                return;
            }

            Vector3 targetPos = GetCurrentPlayerPosition(out Vector3 playerFwd);
            StartChase(targetPos, playerFwd, violationType);
        }

        /// <summary>
        /// Immediately triggers the CSGT stop dialogue encounter (usable for verification or scripted catch).
        /// Preserves the active chase's violation type &amp; fine if already chasing; otherwise defaults to WrongWay.
        /// </summary>
        public void TriggerScriptedCatch()
        {
            if (IsStopDialogueActive)
            {
                return;
            }

            Vector3 targetPos = GetCurrentPlayerPosition(out Vector3 playerFwd);
            if (!IsChasing)
            {
                CurrentViolationType = PoliceViolationType.WrongWay;
                CurrentBaseFineVnd = BaseWrongWayFineVnd;
                ViolationReason = DefaultViolationReason;
            }

            HandleCaught(targetPos, playerFwd);
        }

        /// <summary>
        /// Ends the CSGT stop dialogue, parks the patrol bike, resumes time, and grants a 15-second grace cooldown
        /// so the player can safely turn back onto the legal lane.
        /// </summary>
        public void FinishPoliceEncounter()
        {
            IsChasing = false;
            IsStopDialogueActive = false;
            _wrongWaySustainTimer = 0f;
            _slowSpeedTimer = 0f;
            _graceCooldownUntil = Time.unscaledTime + PostEncounterGraceSeconds;
            ChaseEscapeProgress = 0f;

            StopSiren();
            if (_patrolBikeRoot != null)
            {
                _patrolBikeRoot.SetActive(false);
            }

            if (_pausedGameStateForStop)
            {
                _pausedGameStateForStop = false;
                GoldmoonGameState state = GoldmoonGameState.Instance;
                if (state != null && !state.IsMonthEnded)
                {
                    state.IsTimePaused = false;
                }
            }

            NotifyStateChanged();
        }

        private void Update()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            if (IsStopDialogueActive)
            {
                AnimateBeaconFlash(Time.unscaledDeltaTime);
                if (_patrolOfficerRig != null)
                {
                    if (_patrolOfficerRig.PropObject != null && !_patrolOfficerRig.PropObject.activeSelf)
                    {
                        _patrolOfficerRig.PropObject.SetActive(true);
                    }
                    _patrolOfficerRig.SetIdleBreathing(Time.unscaledTime);
                    if (_patrolOfficerRig.RightArm != null)
                    {
                        _patrolOfficerRig.RightArm.localRotation = Quaternion.Euler(-58f, -14f, -10f);
                    }
                    if (_patrolOfficerRig.RightForearm != null)
                    {
                        _patrolOfficerRig.RightForearm.localRotation = Quaternion.Euler(-38f, 0f, 0f);
                    }
                }
                return;
            }

            if (IsChasing)
            {
                UpdateActiveChase(Time.deltaTime);
                return;
            }

            UpdateWrongWayMonitoring(Time.deltaTime);
        }

        private void UpdateWrongWayMonitoring(float dt)
        {
            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (state != null && (state.IsMonthEnded || state.IsTimePaused))
            {
                _wrongWaySustainTimer = 0f;
                return;
            }

            NetworkPlayerController localPlayer = NetworkPlayerController.LocalInstance;
            if (localPlayer == null)
            {
                DistanceToNearestOfficer = 999f;
                _wrongWaySustainTimer = 0f;
                return;
            }

            Vector3 playerPos = localPlayer.IsRiding && localPlayer.ActiveScooter != null
                ? localPlayer.ActiveScooter.transform.position
                : localPlayer.transform.position;

            DistanceToNearestOfficer = ComputeNearestCheckpointDistanceXz(playerPos, out _);

            if (Time.unscaledTime < _graceCooldownUntil)
            {
                _wrongWaySustainTimer = 0f;
                return;
            }

            if (!localPlayer.IsRiding || localPlayer.ActiveScooter == null)
            {
                _wrongWaySustainTimer = 0f;
                return;
            }

            NetworkScooter scooter = localPlayer.ActiveScooter;
            float speedKmh = Mathf.Max(localPlayer.CurrentScooterSpeedKmh, scooter.CurrentSpeedKmh.Value);
            if (speedKmh < MinDetectionSpeedKmh || scooter.CurrentSpeedKmh.Value < -0.5f)
            {
                _wrongWaySustainTimer = Mathf.Max(0f, _wrongWaySustainTimer - dt * 2f);
                return;
            }

            if (DistanceToNearestOfficer > CheckpointDetectionRadius)
            {
                _wrongWaySustainTimer = Mathf.Max(0f, _wrongWaySustainTimer - dt * 2f);
                return;
            }

            bool wrongWay = IsWrongWayPosition(scooter.transform.position, scooter.transform.forward);
            bool noHelmet = state != null && !state.IsWearingHelmet;

            if (wrongWay || noHelmet)
            {
                _wrongWaySustainTimer += dt;
                if (_wrongWaySustainTimer >= WrongWaySustainSeconds)
                {
                    _wrongWaySustainTimer = 0f;
                    PoliceViolationType violationType = wrongWay && noHelmet
                        ? PoliceViolationType.Both
                        : (wrongWay ? PoliceViolationType.WrongWay : PoliceViolationType.NoHelmet);
                    StartChase(scooter.transform.position, scooter.transform.forward, violationType);
                }
            }
            else
            {
                _wrongWaySustainTimer = Mathf.Max(0f, _wrongWaySustainTimer - dt * 3f);
            }
        }

        private void StartChase(Vector3 playerPos, Vector3 playerFwd, PoliceViolationType violationType)
        {
            IsChasing = true;
            IsStopDialogueActive = false;
            CurrentViolationType = violationType;
            CurrentBaseFineVnd = GetBaseFineForViolation(violationType);
            ViolationReason = GetReasonForViolation(violationType);
            _slowSpeedTimer = 0f;
            _patrolCurrentSpeedMs = PatrolChaseSpeedMs * 0.72f;

            GoldmoonGameState state = GoldmoonGameState.Instance;
            _startedAtTower789Safe =
                HorizontalDistance(playerPos, Tower789SafeZoneCenter) <= Tower789SafeZoneRadius ||
                (state != null && (state.IsOnFloor18 || state.IsInTower789Basement));
            _startedAtPhuDoSafe = IsInPhuDoSafeZone(playerPos, state);

            float safeDist = ComputeNearestSafeZoneClearance(playerPos);
            _initialEscapeDistance = Mathf.Max(45f, safeDist);
            ChaseEscapeProgress = 0f;

            EnsurePatrolBikeBuilt();
            if (_patrolBikeRoot != null)
            {
                Vector3 flatFwd = new Vector3(playerFwd.x, 0f, playerFwd.z);
                if (flatFwd.sqrMagnitude < 0.001f)
                {
                    flatFwd = Vector3.forward;
                }
                flatFwd.Normalize();

                // Spawn patrol bike ~24m behind player so they can see/hear it chasing in pursuit!
                Vector3 spawnPos = new Vector3(playerPos.x, 0f, playerPos.z) - flatFwd * 24f;
                _patrolBikeRoot.transform.position = spawnPos;
                _patrolBikeRoot.transform.rotation = Quaternion.LookRotation(flatFwd, Vector3.up);
                _patrolBikeRoot.SetActive(true);
            }

            StartSiren();
            DistanceToNearestOfficer = 24f;

            if (GoldmoonGameState.Instance != null)
            {
                string chaseToast;
                switch (violationType)
                {
                    case PoliceViolationType.NoHelmet:
                        chaseToast = "CSGT phát hiện không đội mũ bảo hiểm! Chạy về Cao ốc 789 hoặc Nhà Ngõ 147 Phú Đô để cắt đuôi (nhớ bấm [H] đội mũ)!";
                        break;
                    case PoliceViolationType.Both:
                        chaseToast = "CSGT phát hiện đi ngược chiều & không đội mũ bảo hiểm! Chạy hết ga về Cao ốc 789 hoặc Nhà Ngõ 147 Phú Đô!";
                        break;
                    default:
                        chaseToast = "CSGT phát hiện đi ngược chiều! Chạy hết ga về Cao ốc 789 hoặc Nhà Ngõ 147 Phú Đô để cắt đuôi!";
                        break;
                }

                GoldmoonGameState.Instance.ShowToast(chaseToast);
            }

            NotifyStateChanged();
        }

        private void UpdateActiveChase(float dt)
        {
            AnimateBeaconFlash(dt);

            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (state != null && state.IsMonthEnded)
            {
                FinishPoliceEncounter();
                return;
            }

            Vector3 playerPos = GetCurrentPlayerPosition(out Vector3 playerFwd);

            // 1. Check Escape Safe Zones (Tower 789 / Deep Ngõ 147 Phú Đô Home & Courtyard / Indoors)
            float dist789 = HorizontalDistance(playerPos, Tower789SafeZoneCenter);
            bool inTower789Safe = dist789 <= Tower789SafeZoneRadius ||
                                  (state != null && (state.IsOnFloor18 || state.IsInTower789Basement));
            bool inPhuDoSafe = IsInPhuDoSafeZone(playerPos, state);

            if (!inTower789Safe) _startedAtTower789Safe = false;
            if (!inPhuDoSafe) _startedAtPhuDoSafe = false;

            if ((inTower789Safe && !_startedAtTower789Safe) || (inPhuDoSafe && !_startedAtPhuDoSafe))
            {
                HandleEscaped();
                return;
            }

            float clearance = ComputeNearestSafeZoneClearance(playerPos);
            ChaseEscapeProgress = Mathf.Clamp01(1f - (clearance / Mathf.Max(45f, _initialEscapeDistance)));

            // 2. Drive the CSGT Chasing Patrol Motorbike smoothly toward the player
            if (_patrolBikeRoot != null && _patrolBikeRoot.activeSelf)
            {
                Vector3 bikePos = _patrolBikeRoot.transform.position;
                Vector3 toPlayer = new Vector3(playerPos.x - bikePos.x, 0f, playerPos.z - bikePos.z);
                float dist = toPlayer.magnitude;
                DistanceToNearestOfficer = dist;

                if (dist > 0.1f)
                {
                    Vector3 desiredDir = toPlayer / dist;
                    Quaternion targetRot = Quaternion.LookRotation(desiredDir, Vector3.up);
                    _patrolBikeRoot.transform.rotation = Quaternion.RotateTowards(
                        _patrolBikeRoot.transform.rotation,
                        targetRot,
                        210f * dt);

                    // Slight rubber-band acceleration if very far, capping near PatrolChaseSpeedMs (17.5 m/s)
                    float targetSpeed = dist > 55f ? PatrolChaseSpeedMs + 1.2f : PatrolChaseSpeedMs;
                    _patrolCurrentSpeedMs = Mathf.MoveTowards(_patrolCurrentSpeedMs, targetSpeed, 14f * dt);

                    Vector3 nextPos = bikePos + _patrolBikeRoot.transform.forward * (_patrolCurrentSpeedMs * dt);
                    nextPos.y = Mathf.Clamp(playerPos.y, -4.5f, 2.0f) > -0.8f ? 0f : playerPos.y;
                    _patrolBikeRoot.transform.position = nextPos;

                    // Spin wheels & bank patrol bike slightly on turns
                    float wheelSpinDeg = (_patrolCurrentSpeedMs / 0.30f) * Mathf.Rad2Deg * dt;
                    if (_patrolFrontWheel != null) _patrolFrontWheel.Rotate(wheelSpinDeg, 0f, 0f, Space.Self);
                    if (_patrolRearWheel != null) _patrolRearWheel.Rotate(wheelSpinDeg, 0f, 0f, Space.Self);

                    if (_patrolBikeBody != null)
                    {
                        float signedTurn = Vector3.SignedAngle(_patrolBikeRoot.transform.forward, desiredDir, Vector3.up);
                        float lean = Mathf.Clamp(-signedTurn * 0.45f, -18f, 18f);
                        _patrolBikeBody.localRotation = Quaternion.Slerp(
                            _patrolBikeBody.localRotation,
                            Quaternion.Euler(0f, 0f, lean),
                            Mathf.Clamp01(dt * 8f));

                        if (_patrolOfficerRig != null)
                        {
                            if (_patrolOfficerRig.PropObject != null && _patrolOfficerRig.PropObject.activeSelf)
                            {
                                _patrolOfficerRig.PropObject.SetActive(false);
                            }

                            float steerNorm = Mathf.Clamp(signedTurn / 35f, -1f, 1f);
                            _patrolOfficerRig.SetScooterRiderPose(isPassenger: false, steerNormalized: steerNorm, time: Time.time);
                        }
                    }
                }

                if (dist <= CatchDistanceMeters)
                {
                    HandleCaught(playerPos, playerFwd);
                    return;
                }
            }

            // 3. Check if player slowed down (< 6 km/h) or stopped for 2.5s while chased
            float playerSpeedKmh = GetCurrentPlayerSpeedKmh();
            if (playerSpeedKmh < SlowCatchSpeedKmh)
            {
                _slowSpeedTimer += dt;
                if (_slowSpeedTimer >= SlowCatchDurationSeconds)
                {
                    HandleCaught(playerPos, playerFwd);
                    return;
                }
            }
            else
            {
                _slowSpeedTimer = Mathf.Max(0f, _slowSpeedTimer - dt * 1.5f);
            }
        }

        private void HandleEscaped()
        {
            IsChasing = false;
            IsStopDialogueActive = false;
            ChaseEscapeProgress = 1f;
            _slowSpeedTimer = 0f;
            _wrongWaySustainTimer = 0f;
            _graceCooldownUntil = Time.unscaledTime + PostEscapeGraceSeconds;

            StopSiren();
            if (_patrolBikeRoot != null)
            {
                _patrolBikeRoot.SetActive(false);
            }

            if (GoldmoonGameState.Instance != null)
            {
                GoldmoonGameState.Instance.ShowToast("Đã chạy thoát về điểm an toàn!");
            }

            NotifyStateChanged();
        }

        private void HandleCaught(Vector3 playerPos, Vector3 playerFwd)
        {
            IsChasing = false;
            IsStopDialogueActive = true;
            _slowSpeedTimer = 0f;
            _wrongWaySustainTimer = 0f;
            StopSiren();

            EnsurePatrolBikeBuilt();
            if (_patrolBikeRoot != null)
            {
                Vector3 flatFwd = new Vector3(playerFwd.x, 0f, playerFwd.z);
                if (flatFwd.sqrMagnitude < 0.001f) flatFwd = Vector3.forward;
                flatFwd.Normalize();
                Vector3 side = Vector3.Cross(Vector3.up, flatFwd);
                Vector3 stopPos = new Vector3(playerPos.x, 0f, playerPos.z) + flatFwd * 3.4f + side * 1.4f;
                _patrolBikeRoot.transform.position = stopPos;
                _patrolBikeRoot.transform.rotation = Quaternion.LookRotation(-flatFwd, Vector3.up);
                _patrolBikeRoot.SetActive(true);
            }

            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (state != null && !state.IsTimePaused)
            {
                state.IsTimePaused = true;
                _pausedGameStateForStop = true;
            }

            long fineToCharge = CurrentBaseFineVnd > 0L ? CurrentBaseFineVnd : BaseWrongWayFineVnd;
            NotifyStateChanged();
            CaughtByPoliceRequested?.Invoke(fineToCharge, ViolationReason);
        }

        private Vector3 GetCurrentPlayerPosition(out Vector3 forward)
        {
            NetworkPlayerController localPlayer = NetworkPlayerController.LocalInstance;
            if (localPlayer != null)
            {
                if (localPlayer.IsRiding && localPlayer.ActiveScooter != null)
                {
                    forward = localPlayer.ActiveScooter.transform.forward;
                    return localPlayer.ActiveScooter.transform.position;
                }

                forward = localPlayer.transform.forward;
                return localPlayer.transform.position;
            }

            Camera cam = Camera.main;
            if (cam != null)
            {
                forward = cam.transform.forward;
                return cam.transform.position;
            }

            forward = Vector3.forward;
            return _checkpoints.Count > 0 ? _checkpoints[0] : Vector3.zero;
        }

        private float GetCurrentPlayerSpeedKmh()
        {
            NetworkPlayerController localPlayer = NetworkPlayerController.LocalInstance;
            if (localPlayer == null)
            {
                return 0f;
            }

            if (localPlayer.IsRiding && localPlayer.ActiveScooter != null)
            {
                return Mathf.Max(
                    Mathf.Abs(localPlayer.CurrentScooterSpeedKmh),
                    Mathf.Abs(localPlayer.ActiveScooter.CurrentSpeedKmh.Value));
            }

            return 0f;
        }

        private float ComputeNearestCheckpointDistanceXz(Vector3 pos, out int nearestIdx)
        {
            float best = float.MaxValue;
            nearestIdx = -1;
            for (int i = 0; i < _checkpoints.Count; i++)
            {
                float d = HorizontalDistance(pos, _checkpoints[i]);
                if (d < best)
                {
                    best = d;
                    nearestIdx = i;
                }
            }

            return best < float.MaxValue ? best : 999f;
        }

        private static bool IsInPhuDoSafeZone(Vector3 pos, GoldmoonGameState state)
        {
            if (state != null && state.IsOnHomeFloor4)
            {
                return true;
            }

            if (HorizontalDistance(pos, PhuDoSafeZoneCenter) <= PhuDoSafeZoneRadius)
            {
                return true;
            }

            if (HorizontalDistance(pos, Ngo147CourtyardCenter) <= Ngo147CourtyardRadius)
            {
                return true;
            }

            // Reaching the Ngõ 147 Phú Đô home courtyard corridor safely shakes off CSGT patrol bikes.
            return pos.x <= -220f && pos.x >= -268f && pos.z <= -156f && pos.z >= -205f;
        }

        private static float ComputeNearestSafeZoneClearance(Vector3 pos)
        {
            float d789 = Mathf.Max(0f, HorizontalDistance(pos, Tower789SafeZoneCenter) - Tower789SafeZoneRadius);
            float dHome = Mathf.Max(0f, HorizontalDistance(pos, PhuDoSafeZoneCenter) - PhuDoSafeZoneRadius);
            float dCourtyard = Mathf.Max(0f, HorizontalDistance(pos, Ngo147CourtyardCenter) - Ngo147CourtyardRadius);
            return Mathf.Min(d789, Mathf.Min(dHome, dCourtyard));
        }

        private static float HorizontalDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private void NotifyStateChanged()
        {
            StateChanged?.Invoke();
        }

        // ------------------------------------------------------------------
        // Procedural Two-Tone Police Siren Audio
        // ------------------------------------------------------------------

        private void EnsureSirenAudio()
        {
            if (_sirenSource == null)
            {
                _sirenSource = gameObject.AddComponent<AudioSource>();
                _sirenSource.playOnAwake = false;
                _sirenSource.loop = true;
                _sirenSource.spatialBlend = 0f;
                _sirenSource.volume = 0.40f;
            }

            if (_sirenClip == null)
            {
                _sirenClip = CreateProceduralSirenClip();
                _sirenSource.clip = _sirenClip;
            }
        }

        private void StartSiren()
        {
            EnsureSirenAudio();
            if (_sirenSource != null && _sirenClip != null && !_sirenSource.isPlaying)
            {
                _sirenSource.Play();
            }
        }

        private void StopSiren()
        {
            if (_sirenSource != null && _sirenSource.isPlaying)
            {
                _sirenSource.Stop();
            }
        }

        private static AudioClip CreateProceduralSirenClip()
        {
            const int sampleRate = 44100;
            const float durationSeconds = 1.2f;
            int sampleCount = Mathf.RoundToInt(sampleRate * durationSeconds);
            float[] samples = new float[sampleCount];

            const float minFreq = 650f;
            const float maxFreq = 1180f;
            double phase = 0d;

            for (int i = 0; i < sampleCount; i++)
            {
                float tNorm = (float)i / sampleCount;
                // Smooth periodic sweep 650 Hz <-> 1180 Hz (matches start/end for seamless loop)
                float sweep = 0.5f - 0.5f * Mathf.Cos(tNorm * Mathf.PI * 2f);
                float freq = Mathf.Lerp(minFreq, maxFreq, sweep);
                phase += (2.0d * Math.PI * freq) / sampleRate;
                if (phase > 2.0d * Math.PI)
                {
                    phase -= 2.0d * Math.PI;
                }

                float sine = (float)Math.Sin(phase);
                float harm2 = (float)Math.Sin(phase * 2.0d);
                float saw = (float)((phase / Math.PI) - 1.0d);
                float wave = (sine * 0.70f) + (harm2 * 0.18f) + (saw * 0.12f);
                samples[i] = wave * 0.36f;
            }

            AudioClip clip = AudioClip.Create("CSGT_PoliceSiren_Procedural", sampleCount, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        // ------------------------------------------------------------------
        // Procedural URP Lit CSGT Patrol Motorbike & Roadside Posts
        // ------------------------------------------------------------------

        private void EnsurePatrolBikeBuilt()
        {
            if (_patrolBikeRoot != null)
            {
                return;
            }

            Material matWhite = CreateLitMaterial("CSGT_White", new Color(0.95f, 0.96f, 0.98f, 1f), 0.15f, 0.65f);
            Material matNavy = CreateLitMaterial("CSGT_Navy", new Color(0.10f, 0.24f, 0.58f, 1f), 0.10f, 0.50f);
            Material matTire = CreateLitMaterial("CSGT_Tire", new Color(0.11f, 0.11f, 0.13f, 1f), 0.0f, 0.18f);
            Material matChrome = CreateLitMaterial("CSGT_Chrome", new Color(0.82f, 0.85f, 0.90f, 1f), 0.75f, 0.80f);

            _matRedBeaconOn = CreateEmissiveLitMaterial("CSGT_BeaconRedOn", new Color(1f, 0.16f, 0.16f, 1f), new Color(1f, 0.12f, 0.12f, 1f) * 3.8f);
            _matRedBeaconOff = CreateLitMaterial("CSGT_BeaconRedOff", new Color(0.45f, 0.08f, 0.08f, 1f), 0.05f, 0.55f);
            _matBlueBeaconOn = CreateEmissiveLitMaterial("CSGT_BeaconBlueOn", new Color(0.16f, 0.52f, 1f, 1f), new Color(0.12f, 0.45f, 1f, 1f) * 3.8f);
            _matBlueBeaconOff = CreateLitMaterial("CSGT_BeaconBlueOff", new Color(0.08f, 0.18f, 0.45f, 1f), 0.05f, 0.55f);

            _patrolBikeRoot = new GameObject("CSGT_PatrolMotorbike");
            _patrolBikeRoot.transform.SetParent(transform, false);

            GameObject bodyGo = new GameObject("BikeBody");
            bodyGo.transform.SetParent(_patrolBikeRoot.transform, false);
            _patrolBikeBody = bodyGo.transform;

            // Wheels
            _patrolFrontWheel = CreateNoColliderPrimitive(
                PrimitiveType.Cylinder, "FrontWheel", _patrolBikeBody,
                new Vector3(0f, 0.30f, 0.72f), Quaternion.Euler(0f, 0f, 90f),
                new Vector3(0.60f, 0.08f, 0.60f), matTire);
            _patrolRearWheel = CreateNoColliderPrimitive(
                PrimitiveType.Cylinder, "RearWheel", _patrolBikeBody,
                new Vector3(0f, 0.30f, -0.68f), Quaternion.Euler(0f, 0f, 90f),
                new Vector3(0.60f, 0.09f, 0.60f), matTire);

            // White patrol fairing + blue police side panels + windshield + saddlebags
            CreateNoColliderPrimitive(PrimitiveType.Cube, "Chassis", _patrolBikeBody,
                new Vector3(0f, 0.56f, 0.02f), Quaternion.identity, new Vector3(0.44f, 0.36f, 1.48f), matWhite);
            CreateNoColliderPrimitive(PrimitiveType.Cube, "FrontFairing", _patrolBikeBody,
                new Vector3(0f, 0.90f, 0.62f), Quaternion.Euler(-14f, 0f, 0f), new Vector3(0.48f, 0.50f, 0.42f), matWhite);
            CreateNoColliderPrimitive(PrimitiveType.Cube, "PoliceStripeL", _patrolBikeBody,
                new Vector3(-0.23f, 0.62f, 0.05f), Quaternion.identity, new Vector3(0.03f, 0.12f, 1.25f), matNavy);
            CreateNoColliderPrimitive(PrimitiveType.Cube, "PoliceStripeR", _patrolBikeBody,
                new Vector3(0.23f, 0.62f, 0.05f), Quaternion.identity, new Vector3(0.03f, 0.12f, 1.25f), matNavy);
            CreateNoColliderPrimitive(PrimitiveType.Cube, "Windshield", _patrolBikeBody,
                new Vector3(0f, 1.24f, 0.64f), Quaternion.Euler(-22f, 0f, 0f), new Vector3(0.44f, 0.34f, 0.04f), matChrome);
            CreateNoColliderPrimitive(PrimitiveType.Cube, "Handlebar", _patrolBikeBody,
                new Vector3(0f, 1.08f, 0.44f), Quaternion.identity, new Vector3(0.76f, 0.05f, 0.06f), matChrome);
            CreateNoColliderPrimitive(PrimitiveType.Cube, "Seat", _patrolBikeBody,
                new Vector3(0f, 0.80f, -0.22f), Quaternion.identity, new Vector3(0.36f, 0.12f, 0.72f), matTire);
            CreateNoColliderPrimitive(PrimitiveType.Cube, "SaddlebagL", _patrolBikeBody,
                new Vector3(-0.30f, 0.62f, -0.58f), Quaternion.identity, new Vector3(0.18f, 0.30f, 0.44f), matWhite);
            CreateNoColliderPrimitive(PrimitiveType.Cube, "SaddlebagR", _patrolBikeBody,
                new Vector3(0.30f, 0.62f, -0.58f), Quaternion.identity, new Vector3(0.18f, 0.30f, 0.44f), matWhite);

            // Rear beacon pole + dual Red/Blue flashing lights
            CreateNoColliderPrimitive(PrimitiveType.Cylinder, "BeaconPole", _patrolBikeBody,
                new Vector3(0f, 1.15f, -0.82f), Quaternion.identity, new Vector3(0.04f, 0.42f, 0.04f), matChrome);

            Transform redBeacon = CreateNoColliderPrimitive(PrimitiveType.Cube, "BeaconRed", _patrolBikeBody,
                new Vector3(-0.14f, 1.56f, -0.82f), Quaternion.identity, new Vector3(0.14f, 0.14f, 0.14f), _matRedBeaconOn);
            Transform blueBeacon = CreateNoColliderPrimitive(PrimitiveType.Cube, "BeaconBlue", _patrolBikeBody,
                new Vector3(0.14f, 1.56f, -0.82f), Quaternion.identity, new Vector3(0.14f, 0.14f, 0.14f), _matBlueBeaconOff);
            _beaconRedRenderer = redBeacon.GetComponent<Renderer>();
            _beaconBlueRenderer = blueBeacon.GetComponent<Renderer>();

            _beaconRedLight = CreateNoShadowPointLight("RedLight", redBeacon, new Color(1f, 0.14f, 0.14f, 1f), 8f, 10f);
            _beaconBlueLight = CreateNoShadowPointLight("BlueLight", blueBeacon, new Color(0.16f, 0.50f, 1f, 1f), 8f, 10f);

            // Seated stylized CSGT Officer in Vietnamese traffic police khaki-yellow uniform & képi cap
            _patrolOfficerRig = StylizedCharacterBuilder.BuildCharacter(
                _patrolBikeBody,
                CharacterVisualPreset.PoliceCsgt,
                primaryAccent: null,
                isSeated: true);
            if (_patrolOfficerRig != null)
            {
                _patrolOfficerRig.name = "CSGT_PatrolOfficer";
                _patrolOfficerRig.transform.localPosition = new Vector3(0f, 0.36f, -0.22f);
                _patrolOfficerRig.transform.localRotation = Quaternion.identity;
                _patrolOfficerRig.EnableAutoIdleBreathing = false;
                if (_patrolOfficerRig.PropObject != null)
                {
                    _patrolOfficerRig.PropObject.SetActive(false);
                }
                _patrolOfficerRig.SetScooterRiderPose(isPassenger: false, steerNormalized: 0f, time: 0f);
            }
        }

        private void RebuildCheckpointVisuals()
        {
            for (int i = 0; i < _checkpointVisuals.Count; i++)
            {
                if (_checkpointVisuals[i] != null)
                {
                    Destroy(_checkpointVisuals[i]);
                }
            }
            _checkpointVisuals.Clear();

            if (!Application.isPlaying)
            {
                return;
            }

            Material matWhite = CreateLitMaterial("CSGT_PostWhite", new Color(0.95f, 0.96f, 0.98f, 1f), 0.05f, 0.55f);
            Material matRed = CreateLitMaterial("CSGT_PostRed", new Color(0.90f, 0.16f, 0.16f, 1f), 0.05f, 0.40f);
            Material matBlue = CreateLitMaterial("CSGT_PostBlue", new Color(0.14f, 0.40f, 0.85f, 1f), 0.05f, 0.45f);

            for (int i = 0; i < _checkpoints.Count; i++)
            {
                Vector3 cp = _checkpoints[i];
                // Place standing roadside CSGT officer + cones safely off the driving lanes on the curb
                Vector3 curbOffset = cp.z >= 350f
                    ? new Vector3(14.5f, 0f, -13.5f)
                    : new Vector3(14.5f, 0f, 4.0f);

                GameObject post = new GameObject($"CSGT_CheckpointPost_{i}");
                post.transform.SetParent(transform, false);
                post.transform.position = new Vector3(cp.x + curbOffset.x, 0f, cp.z + curbOffset.z);
                post.transform.rotation = Quaternion.Euler(0f, -90f, 0f);

                // Standing stylized CSGT officer (khaki-yellow uniform, red collar tabs, epaulettes, képi cap & red-white traffic baton)
                StylizedCharacterRig officerRig = StylizedCharacterBuilder.BuildCharacter(
                    post.transform,
                    CharacterVisualPreset.PoliceCsgt,
                    primaryAccent: null,
                    isSeated: false);
                if (officerRig != null)
                {
                    officerRig.name = $"CSGT_CheckpointOfficer_{i}";
                    officerRig.EnableAutoIdleBreathing = true;
                    if (officerRig.HelmetObject != null)
                    {
                        officerRig.HelmetObject.SetActive(true);
                    }
                    if (officerRig.PropObject != null)
                    {
                        officerRig.PropObject.SetActive(true);
                    }
                }

                // Roadside police barrier + two warning cones
                CreateNoColliderPrimitive(PrimitiveType.Cube, "PostSign", post.transform,
                    new Vector3(-0.95f, 0.55f, 0f), Quaternion.identity, new Vector3(0.18f, 1.10f, 0.95f), matBlue);
                CreateNoColliderPrimitive(PrimitiveType.Cube, "PostSignStripe", post.transform,
                    new Vector3(-0.95f, 0.85f, 0f), Quaternion.identity, new Vector3(0.20f, 0.18f, 0.97f), matWhite);
                CreateNoColliderPrimitive(PrimitiveType.Cylinder, "ConeA", post.transform,
                    new Vector3(0.90f, 0.26f, 0.45f), Quaternion.identity, new Vector3(0.26f, 0.26f, 0.26f), matRed);
                CreateNoColliderPrimitive(PrimitiveType.Cylinder, "ConeB", post.transform,
                    new Vector3(0.90f, 0.26f, -0.45f), Quaternion.identity, new Vector3(0.26f, 0.26f, 0.26f), matRed);

                _checkpointVisuals.Add(post);
            }
        }

        private void AnimateBeaconFlash(float dt)
        {
            _beaconFlashTimer += dt;
            if (_beaconFlashTimer < 0.15f)
            {
                return;
            }

            _beaconFlashTimer = 0f;
            _beaconRedPhase = !_beaconRedPhase;

            if (_beaconRedRenderer != null)
            {
                _beaconRedRenderer.sharedMaterial = _beaconRedPhase ? _matRedBeaconOn : _matRedBeaconOff;
            }
            if (_beaconBlueRenderer != null)
            {
                _beaconBlueRenderer.sharedMaterial = _beaconRedPhase ? _matBlueBeaconOff : _matBlueBeaconOn;
            }
            if (_beaconRedLight != null)
            {
                _beaconRedLight.enabled = _beaconRedPhase;
            }
            if (_beaconBlueLight != null)
            {
                _beaconBlueLight.enabled = !_beaconRedPhase;
            }
        }

        private Material CreateLitMaterial(string name, Color color, float metallic, float smoothness)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Standard")
                ?? Shader.Find("Sprites/Default");
            Material mat = new Material(shader) { name = name };
            if (mat.HasProperty(BaseColorProp)) mat.SetColor(BaseColorProp, color);
            if (mat.HasProperty(ColorProp)) mat.SetColor(ColorProp, color);
            if (mat.HasProperty(MetallicProp)) mat.SetFloat(MetallicProp, metallic);
            if (mat.HasProperty(SmoothnessProp)) mat.SetFloat(SmoothnessProp, smoothness);
            _runtimeMaterials.Add(mat);
            return mat;
        }

        private Material CreateEmissiveLitMaterial(string name, Color baseColor, Color emissionColor)
        {
            Material mat = CreateLitMaterial(name, baseColor, 0.1f, 0.7f);
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty(EmissionColorProp))
            {
                mat.SetColor(EmissionColorProp, emissionColor);
            }
            return mat;
        }

        private static Transform CreateNoColliderPrimitive(
            PrimitiveType primitiveType,
            string objName,
            Transform parent,
            Vector3 localPos,
            Quaternion localRot,
            Vector3 localScale,
            Material material)
        {
            GameObject go = GameObject.CreatePrimitive(primitiveType);
            go.name = objName;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;

            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                Destroy(col);
            }

            Renderer rend = go.GetComponent<Renderer>();
            if (rend != null)
            {
                rend.sharedMaterial = material;
                rend.shadowCastingMode = ShadowCastingMode.Off;
                rend.receiveShadows = false;
            }

            return go.transform;
        }

        private static Light CreateNoShadowPointLight(string name, Transform parent, Color color, float intensity, float range)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            return l;
        }
    }
}
