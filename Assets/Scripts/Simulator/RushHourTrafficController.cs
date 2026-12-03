using System.Collections.Generic;
using PRJ3.Player;
using UnityEngine;

namespace PRJ3.Simulator
{
    /// <summary>
    /// Spawns and simulates a lightweight pooled stream of minimalist 3D Hanoi NPC vehicles
    /// (compact sedans & motorbikes with URP Lit materials and physical BoxColliders).
    /// Supports both legacy single-corridor waypoints (<see cref="SetWaypoints"/> / <see cref="SetRouteEndpoints"/>)
    /// and the upgraded West Hanoi multi-lane corridor (<see cref="ConfigureHanoiCorridor"/>):
    /// - Northbound ground lane (Phạm Hùng East X=+10 -> Phạm Văn Đồng -> Hoàng Quốc Việt Z=+360)
    /// - Southbound ground lane (Hoàng Quốc Việt Z=+370 -> Phạm Văn Đồng X=-10 -> Cầu vượt Mai Dịch -> Phạm Hùng / Landmark 72)
    /// - Overhead Vành Đai 3 elevated viaduct express lane (Y=9.5m)
    /// Daytime: ~6–8 light vehicles moving briskly (~9 m/s).
    /// Rush hour (17:30–19:00): up to ~22 vehicles densely packed along Phạm Hùng, Cầu vượt Mai Dịch,
    /// and Ngã tư Landmark 72 crawling at 1.6–2.4 m/s with stop-and-go waves and glowing brake lights.
    /// </summary>
    public class RushHourTrafficController : MonoBehaviour
    {
        public static RushHourTrafficController Instance { get; private set; }

        [Header("Legacy Single-Corridor Waypoints")]
        public Transform[] Waypoints;

        [Header("West Hanoi Multi-Lane Corridor (Serialized)")]
        [SerializeField] private bool useMultiLaneHanoiCorridor;
        [SerializeField] private Vector3[] northboundLanePoints;
        [SerializeField] private Vector3[] southboundLanePoints;
        [SerializeField] private Vector3[] overheadViaductLanePoints;

        [Header("Traffic Density & Speed")]
        [SerializeField] private int daytimeVehicleCount = 8;
        [SerializeField] private int rushHourVehicleCount = 22;
        [SerializeField] private float daytimeSpeedMs = 9.0f;
        [SerializeField] private float rushHourMinSpeedMs = 1.6f;
        [SerializeField] private float rushHourMaxSpeedMs = 2.4f;
        [SerializeField] private float overheadDaytimeSpeedMs = 13.5f;
        [SerializeField] private float overheadRushHourSpeedMs = 6.5f;

        [Header("Lane Layout")]
        [SerializeField] private float innerLaneOffset = 2.15f;
        [SerializeField] private float outerLaneOffset = 4.35f;
        [SerializeField] private float oneWayInnerOffset = -1.25f;
        [SerializeField] private float oneWayOuterOffset = 1.35f;
        [SerializeField] private float overheadBidirectionalOffset = 2.65f;
        [SerializeField] private float vehicleLengthHeadwaySedan = 6.2f;
        [SerializeField] private float vehicleLengthHeadwayBike = 3.9f;

        public int ActiveVehicleCount { get; private set; }
        public bool IsRushHourActive { get; private set; }
        public float AverageTrafficSpeedKmh { get; private set; }
        public bool IsMultiLaneCorridorActive => useMultiLaneHanoiCorridor && _lanes.Count > 0;

        private enum LaneKind
        {
            LegacyBidirectional = 0,
            NorthboundGround = 1,
            SouthboundGround = 2,
            OverheadViaduct = 3
        }

        private class TrafficLane
        {
            public LaneKind Kind;
            public readonly List<Vector3> Points = new List<Vector3>();
            public readonly List<float> CumulativeLengths = new List<float>();
            public float TotalLength;
            public bool IsElevated;
            public bool IsBidirectional;
            public bool HasCongestionWindow;
            public float CongestionStartDist;
            public float CongestionEndDist;
        }

        private class TrafficVehicle
        {
            public GameObject Root;
            public Transform VisualRoot;
            public bool IsSedan;
            public bool IsActive;
            public int LaneIndex;
            public int Direction; // +1 forward along lane, -1 reverse (bidirectional lanes only)
            public int SubLane;   // 0 = inner lane (sedans), 1 = outer lane (bikes/mix)
            public bool IsRushHourSurge;
            public float DistanceAlongRoute;
            public float CurrentSpeedMs;
            public float SpeedVariance;
            public float HonkPhase;
            public float BaseVisualY;
            public Renderer TaillightRenderer;
            public Renderer HeadlightRenderer;
            public bool IsBrakingVisual;
            public bool IsHonkingVisual;
        }

        private readonly List<TrafficLane> _lanes = new List<TrafficLane>();
        private readonly List<TrafficVehicle> _pool = new List<TrafficVehicle>();
        private readonly List<Material> _createdMaterials = new List<Material>();

        private bool _initialized;

        // Shared URP Lit materials for low mobile draw calls
        private Material _tireMat;
        private Material _glassMat;
        private Material _darkTrimMat;
        private Material _helmetMat;
        private Material _headlightIdleMat;
        private Material _headlightFlashMat;
        private Material _taillightIdleMat;
        private Material _taillightBrakeMat;
        private Material[] _sedanBodyMats;
        private Material[] _bikeBodyMats;
        private Material[] _riderJacketMats;

        private static readonly int BaseColorProp = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorProp = Shader.PropertyToID("_Color");
        private static readonly int SmoothnessProp = Shader.PropertyToID("_Smoothness");
        private static readonly int MetallicProp = Shader.PropertyToID("_Metallic");
        private static readonly int EmissionColorProp = Shader.PropertyToID("_EmissionColor");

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

        private void Start()
        {
            InitializeIfNeeded();
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _createdMaterials.Count; i++)
            {
                if (_createdMaterials[i] != null)
                {
                    Destroy(_createdMaterials[i]);
                }
            }
            _createdMaterials.Clear();

            if (Instance == this)
            {
                Instance = null;
            }
        }

        /// <summary>
        /// Configures the upgraded West Hanoi 3-lane corridor:
        /// northbound ground lane (Phạm Hùng -> Phạm Văn Đồng -> Hoàng Quốc Việt),
        /// southbound ground lane (Hoàng Quốc Việt -> Phạm Văn Đồng -> Cầu vượt Mai Dịch -> Phạm Hùng / Landmark 72),
        /// and the elevated Vành Đai 3 overhead viaduct lane.
        /// Safe to call both in Edit Mode (serialized into scene) and at Runtime.
        /// </summary>
        public void ConfigureHanoiCorridor(Vector3[] northboundLane, Vector3[] southboundLane, Vector3[] overheadViaductLane)
        {
            Waypoints = null;
            northboundLanePoints = ClonePoints(northboundLane);
            southboundLanePoints = ClonePoints(southboundLane);
            overheadViaductLanePoints = ClonePoints(overheadViaductLane);
            useMultiLaneHanoiCorridor =
                (northboundLanePoints != null && northboundLanePoints.Length >= 2) ||
                (southboundLanePoints != null && southboundLanePoints.Length >= 2) ||
                (overheadViaductLanePoints != null && overheadViaductLanePoints.Length >= 2);

            if (Application.isPlaying && _initialized)
            {
                RebuildLanes();
                EnsurePoolBuilt();
                AssignVehiclesToLanes();
                RedistributePoolSpacing();
            }
        }

        /// <summary>
        /// Assigns ordered road waypoints for a single bidirectional corridor (backward-compatible).
        /// </summary>
        public void SetWaypoints(Transform[] waypoints)
        {
            useMultiLaneHanoiCorridor = false;
            Waypoints = waypoints;

            if (Application.isPlaying && _initialized)
            {
                RebuildLanes();
                EnsurePoolBuilt();
                AssignVehiclesToLanes();
                RedistributePoolSpacing();
            }
        }

        /// <summary>
        /// Convenience helper to configure a straight or gentle boulevard corridor between two world endpoints
        /// (backward-compatible).
        /// </summary>
        public void SetRouteEndpoints(Vector3 tower789Pos, Vector3 dinhThonPos)
        {
            useMultiLaneHanoiCorridor = false;
            Waypoints = null;

            _lanes.Clear();
            Vector3 mid = Vector3.Lerp(tower789Pos, dinhThonPos, 0.5f);
            TrafficLane lane = CreateLane(
                LaneKind.LegacyBidirectional,
                new[] { tower789Pos, mid, dinhThonPos },
                isElevated: false,
                isBidirectional: true);
            if (lane != null)
            {
                _lanes.Add(lane);
            }

            if (Application.isPlaying && _initialized)
            {
                EnsurePoolBuilt();
                AssignVehiclesToLanes();
                RedistributePoolSpacing();
            }
        }

        private void InitializeIfNeeded()
        {
            if (_initialized)
            {
                return;
            }

            CreateSharedMaterials();
            if (_lanes.Count == 0)
            {
                RebuildLanes();
            }
            EnsurePoolBuilt();
            AssignVehiclesToLanes();
            RedistributePoolSpacing();
            _initialized = true;
        }

        private void Update()
        {
            if (!_initialized)
            {
                InitializeIfNeeded();
            }

            if (_lanes.Count == 0 || _pool.Count == 0)
            {
                return;
            }

            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            GoldmoonGameState state = GoldmoonGameState.Instance;
            bool rushHour = state != null && state.IsRushHour;
            IsRushHourActive = rushHour;

            int desiredActiveCount = Mathf.Clamp(
                rushHour ? rushHourVehicleCount : daytimeVehicleCount,
                0,
                _pool.Count);

            SyncActivePoolCount(desiredActiveCount, rushHour);

            Transform playerTransform = GetPlayerTransform();
            Vector3 playerPos = playerTransform != null ? playerTransform.position : new Vector3(99999f, 0f, 99999f);

            int activeCount = 0;
            float speedSum = 0f;

            for (int i = 0; i < _pool.Count; i++)
            {
                TrafficVehicle v = _pool[i];
                if (!v.IsActive || v.LaneIndex < 0 || v.LaneIndex >= _lanes.Count)
                {
                    continue;
                }

                TrafficLane lane = _lanes[v.LaneIndex];
                if (lane == null || lane.TotalLength < 5f)
                {
                    continue;
                }

                activeCount++;

                SampleLanePose(lane, v.DistanceAlongRoute, v.Direction, v.SubLane, out Vector3 currentPos, out Vector3 forwardDir);

                // Determine whether this vehicle is inside the congested Hanoi rush-hour zone
                bool inCongestionHotspot;
                if (lane.IsElevated)
                {
                    inCongestionHotspot = false;
                }
                else if (lane.Kind == LaneKind.LegacyBidirectional)
                {
                    float normalizedT = Mathf.Clamp01(v.DistanceAlongRoute / lane.TotalLength);
                    inCongestionHotspot = rushHour && normalizedT >= 0.28f && normalizedT <= 0.72f;
                }
                else
                {
                    inCongestionHotspot = rushHour && IsInHanoiCongestionHotspot(currentPos);
                }

                float baseSpeed;
                if (lane.IsElevated)
                {
                    float viaductBase = rushHour ? overheadRushHourSpeedMs : overheadDaytimeSpeedMs;
                    baseSpeed = viaductBase * Mathf.Lerp(0.88f, 1.12f, v.SpeedVariance);
                }
                else if (rushHour)
                {
                    baseSpeed = Mathf.Lerp(rushHourMinSpeedMs, rushHourMaxSpeedMs, v.SpeedVariance);
                    if (inCongestionHotspot)
                    {
                        // Authentic Hanoi 17:30 Phạm Hùng / Cầu vượt Mai Dịch / Landmark 72 stop-and-go wave
                        float stopGoWave = Mathf.Sin(Time.time * 1.18f + v.HonkPhase * 1.65f);
                        float jamFactor = stopGoWave < -0.22f ? 0.28f : (stopGoWave < 0.35f ? 0.68f : 0.96f);
                        baseSpeed *= jamFactor;
                    }
                    else
                    {
                        // Still busy evening traffic on connecting Hoàng Quốc Việt / outer segments
                        baseSpeed *= 1.25f;
                    }
                }
                else
                {
                    baseSpeed = daytimeSpeedMs * Mathf.Lerp(0.88f, 1.12f, v.SpeedVariance);
                }

                // Check headway to vehicles ahead in the same lane, direction & sub-lane
                float desiredHeadway = v.IsSedan ? vehicleLengthHeadwaySedan : vehicleLengthHeadwayBike;
                if (rushHour && !lane.IsElevated)
                {
                    desiredHeadway *= inCongestionHotspot ? 0.72f : 0.80f;
                }

                float nearestAheadGap = FindNearestSameLaneGap(i, lane.TotalLength);
                bool blockedByTraffic = nearestAheadGap < desiredHeadway * 1.50f;
                if (nearestAheadGap < desiredHeadway)
                {
                    baseSpeed = 0f;
                }
                else if (blockedByTraffic)
                {
                    float slowT = Mathf.InverseLerp(desiredHeadway, desiredHeadway * 1.50f, nearestAheadGap);
                    baseSpeed *= slowT;
                }

                // Yield politely if local player / scooter is directly in front on the same vertical level
                bool blockedByPlayer = !lane.IsElevated &&
                                       IsPlayerDirectlyAhead(currentPos, forwardDir, playerPos, v.IsSedan ? 4.8f : 3.6f);
                if (blockedByPlayer)
                {
                    baseSpeed = 0f;
                }

                float accelRate = baseSpeed < v.CurrentSpeedMs ? 9.8f : 3.8f;
                v.CurrentSpeedMs = Mathf.MoveTowards(v.CurrentSpeedMs, baseSpeed, accelRate * dt);
                speedSum += v.CurrentSpeedMs;

                // Advance along lane, looping smoothly at ends
                v.DistanceAlongRoute += v.CurrentSpeedMs * dt * v.Direction;
                if (v.DistanceAlongRoute > lane.TotalLength)
                {
                    v.DistanceAlongRoute -= lane.TotalLength;
                }
                else if (v.DistanceAlongRoute < 0f)
                {
                    v.DistanceAlongRoute += lane.TotalLength;
                }

                SampleLanePose(lane, v.DistanceAlongRoute, v.Direction, v.SubLane, out Vector3 nextPos, out Vector3 nextForward);
                Quaternion nextRot = nextForward.sqrMagnitude > 0.0001f
                    ? Quaternion.LookRotation(nextForward, Vector3.up)
                    : Quaternion.identity;

                v.Root.transform.SetPositionAndRotation(nextPos, nextRot);

                // Brake light visual state
                bool braking = blockedByPlayer || blockedByTraffic || (!lane.IsElevated && rushHour && v.CurrentSpeedMs < 2.25f);
                if (braking != v.IsBrakingVisual && v.TaillightRenderer != null)
                {
                    v.TaillightRenderer.sharedMaterial = braking ? _taillightBrakeMat : _taillightIdleMat;
                    v.IsBrakingVisual = braking;
                }

                // Rush-hour junction "honk" rhythm: brief headlight double-flash + subtle vibration
                bool honking = false;
                if (inCongestionHotspot && v.CurrentSpeedMs < 2.1f)
                {
                    float rhythm = Mathf.Repeat(Time.time * 0.65f + v.HonkPhase, 4.2f);
                    honking = (rhythm > 0.0f && rhythm < 0.14f) || (rhythm > 0.24f && rhythm < 0.38f);
                }

                if (honking != v.IsHonkingVisual && v.HeadlightRenderer != null)
                {
                    v.HeadlightRenderer.sharedMaterial = honking ? _headlightFlashMat : _headlightIdleMat;
                    v.IsHonkingVisual = honking;
                }

                if (v.VisualRoot != null)
                {
                    float jitterY = honking ? Mathf.Sin(Time.time * 48f) * 0.022f : 0f;
                    Vector3 lp = v.VisualRoot.localPosition;
                    lp.y = v.BaseVisualY + jitterY;
                    v.VisualRoot.localPosition = lp;
                }
            }

            ActiveVehicleCount = activeCount;
            AverageTrafficSpeedKmh = activeCount > 0 ? (speedSum / activeCount) * 3.6f : 0f;
        }

        private void SyncActivePoolCount(int desiredCount, bool rushHour)
        {
            Transform playerTransform = GetPlayerTransform();
            Vector3 playerPos = playerTransform != null ? playerTransform.position : new Vector3(99999f, 0f, 99999f);

            for (int i = 0; i < _pool.Count; i++)
            {
                TrafficVehicle v = _pool[i];
                bool shouldBeActive = i < desiredCount;
                if (shouldBeActive == v.IsActive)
                {
                    continue;
                }

                if (shouldBeActive && v.LaneIndex >= 0 && v.LaneIndex < _lanes.Count)
                {
                    TrafficLane lane = _lanes[v.LaneIndex];

                    // Ensure newly activated rush-hour surge vehicles start inside the Phạm Hùng / Mai Dịch / Landmark 72 hotspot
                    if (rushHour && v.IsRushHourSurge && lane.HasCongestionWindow &&
                        (v.DistanceAlongRoute < lane.CongestionStartDist || v.DistanceAlongRoute > lane.CongestionEndDist))
                    {
                        float frac = ((i * 31) % 100) / 100f;
                        v.DistanceAlongRoute = Mathf.Lerp(lane.CongestionStartDist, lane.CongestionEndDist, frac);
                    }

                    SampleLanePose(lane, v.DistanceAlongRoute, v.Direction, v.SubLane, out Vector3 spawnPos, out Vector3 fwd);
                    if ((spawnPos - playerPos).sqrMagnitude < 16f * 16f)
                    {
                        v.DistanceAlongRoute = Mathf.Repeat(v.DistanceAlongRoute + lane.TotalLength * 0.37f, lane.TotalLength);
                        SampleLanePose(lane, v.DistanceAlongRoute, v.Direction, v.SubLane, out spawnPos, out fwd);
                    }

                    Quaternion rot = fwd.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(fwd, Vector3.up) : Quaternion.identity;
                    v.Root.transform.SetPositionAndRotation(spawnPos, rot);
                    v.CurrentSpeedMs = lane.IsElevated
                        ? (rushHour ? overheadRushHourSpeedMs : overheadDaytimeSpeedMs)
                        : (rushHour ? rushHourMinSpeedMs : daytimeSpeedMs * 0.75f);
                }

                v.IsActive = shouldBeActive;
                v.Root.SetActive(shouldBeActive);
            }
        }

        private float FindNearestSameLaneGap(int vehicleIndex, float laneLength)
        {
            TrafficVehicle self = _pool[vehicleIndex];
            float minGap = float.MaxValue;

            for (int j = 0; j < _pool.Count; j++)
            {
                if (j == vehicleIndex)
                {
                    continue;
                }

                TrafficVehicle other = _pool[j];
                if (!other.IsActive ||
                    other.LaneIndex != self.LaneIndex ||
                    other.Direction != self.Direction ||
                    other.SubLane != self.SubLane)
                {
                    continue;
                }

                float delta = self.Direction > 0
                    ? other.DistanceAlongRoute - self.DistanceAlongRoute
                    : self.DistanceAlongRoute - other.DistanceAlongRoute;

                if (delta < 0f)
                {
                    delta += laneLength;
                }

                if (delta > 0.01f && delta < minGap)
                {
                    minGap = delta;
                }
            }

            return minGap;
        }

        private static bool IsPlayerDirectlyAhead(Vector3 vehiclePos, Vector3 forwardDir, Vector3 playerPos, float checkDistance)
        {
            if (Mathf.Abs(playerPos.y - vehiclePos.y) > 3.5f)
            {
                return false;
            }

            Vector3 toPlayer = playerPos - vehiclePos;
            toPlayer.y = 0f;
            float sqrDist = toPlayer.sqrMagnitude;
            if (sqrDist > checkDistance * checkDistance || sqrDist < 0.01f)
            {
                return false;
            }

            float forwardProj = Vector3.Dot(toPlayer, forwardDir);
            if (forwardProj < 0.2f || forwardProj > checkDistance)
            {
                return false;
            }

            Vector3 rightDir = new Vector3(forwardDir.z, 0f, -forwardDir.x);
            float lateral = Mathf.Abs(Vector3.Dot(toPlayer, rightDir));
            return lateral <= 1.65f;
        }

        private static bool IsInHanoiCongestionHotspot(Vector3 worldPos)
        {
            // Pham Hung + Cau vuot Mai Dich + Nga tu Landmark 72 ground corridor
            return worldPos.y < 4.5f &&
                   worldPos.x >= -35f &&
                   worldPos.x <= 45f &&
                   worldPos.z >= -45f &&
                   worldPos.z <= 275f;
        }

        private void SampleLanePose(TrafficLane lane, float distance, int direction, int subLane, out Vector3 worldPos, out Vector3 forwardDir)
        {
            float clampedDist = Mathf.Clamp(distance, 0f, lane.TotalLength);
            int segIndex = 0;

            for (int i = 0; i < lane.CumulativeLengths.Count - 1; i++)
            {
                if (clampedDist <= lane.CumulativeLengths[i + 1])
                {
                    segIndex = i;
                    break;
                }
                segIndex = i;
            }

            float segStart = lane.CumulativeLengths[segIndex];
            float segEnd = lane.CumulativeLengths[segIndex + 1];
            float segLen = Mathf.Max(0.001f, segEnd - segStart);
            float t = Mathf.Clamp01((clampedDist - segStart) / segLen);

            Vector3 a = lane.Points[segIndex];
            Vector3 b = lane.Points[segIndex + 1];
            Vector3 centerPos = Vector3.Lerp(a, b, t);

            Vector3 tangent = b - a;
            tangent.y = 0f;
            if (tangent.sqrMagnitude < 0.0001f)
            {
                tangent = Vector3.forward;
            }
            tangent.Normalize();

            forwardDir = direction >= 0 ? tangent : -tangent;
            Vector3 rightOfTravel = new Vector3(forwardDir.z, 0f, -forwardDir.x);

            float lateralOffset;
            if (lane.Kind == LaneKind.LegacyBidirectional)
            {
                lateralOffset = subLane == 0 ? innerLaneOffset : outerLaneOffset;
            }
            else if (lane.Kind == LaneKind.OverheadViaduct)
            {
                lateralOffset = lane.IsBidirectional ? overheadBidirectionalOffset : 0f;
            }
            else
            {
                // One-way carriageway: sedans stay inner-left, motorbikes outer-right
                lateralOffset = subLane == 0 ? oneWayInnerOffset : oneWayOuterOffset;
            }

            worldPos = centerPos + rightOfTravel * lateralOffset;
        }

        private void RebuildLanes()
        {
            _lanes.Clear();

            if (useMultiLaneHanoiCorridor)
            {
                AddMultiLaneIfValid(LaneKind.NorthboundGround, northboundLanePoints, isElevated: false);
                AddMultiLaneIfValid(LaneKind.SouthboundGround, southboundLanePoints, isElevated: false);
                AddMultiLaneIfValid(LaneKind.OverheadViaduct, overheadViaductLanePoints, isElevated: true);

                if (_lanes.Count > 0)
                {
                    return;
                }
            }

            // Legacy waypoints if assigned
            if (Waypoints != null && Waypoints.Length >= 2)
            {
                List<Vector3> pts = new List<Vector3>(Waypoints.Length);
                for (int i = 0; i < Waypoints.Length; i++)
                {
                    if (Waypoints[i] != null)
                    {
                        pts.Add(Waypoints[i].position);
                    }
                }

                TrafficLane legacyLane = CreateLane(LaneKind.LegacyBidirectional, pts, isElevated: false, isBidirectional: true);
                if (legacyLane != null)
                {
                    _lanes.Add(legacyLane);
                    return;
                }
            }

            // Auto-discover corridor from registered stations
            InteractableStation tower = InteractableStation.FindByType(StationType.Tower789Reception);
            InteractableStation dinhThon = InteractableStation.FindByType(StationType.DinhThonStop);

            if (tower != null && tower.InteractionPosition.z > 250f)
            {
                // Upgraded West Hanoi map detected: build default 3-lane Pham Hung -> PVD -> HQV + Vanh Dai 3 corridor
                useMultiLaneHanoiCorridor = true;
                AddMultiLaneIfValid(LaneKind.NorthboundGround, BuildDefaultNorthboundLane(), isElevated: false);
                AddMultiLaneIfValid(LaneKind.SouthboundGround, BuildDefaultSouthboundLane(), isElevated: false);
                AddMultiLaneIfValid(LaneKind.OverheadViaduct, BuildDefaultOverheadLane(), isElevated: true);
                return;
            }

            if (tower != null && dinhThon != null)
            {
                Vector3 p0 = tower.InteractionPosition;
                Vector3 p2 = dinhThon.InteractionPosition;
                p0.y = 0f;
                p2.y = 0f;
                TrafficLane autoLane = CreateLane(
                    LaneKind.LegacyBidirectional,
                    new[] { p0, Vector3.Lerp(p0, p2, 0.5f), p2 },
                    isElevated: false,
                    isBidirectional: true);
                if (autoLane != null)
                {
                    _lanes.Add(autoLane);
                    return;
                }
            }

            // Clean default boulevard fallback
            TrafficLane fallback = CreateLane(
                LaneKind.LegacyBidirectional,
                new[] { new Vector3(0f, 0f, -60f), Vector3.zero, new Vector3(0f, 0f, 90f) },
                isElevated: false,
                isBidirectional: true);
            if (fallback != null)
            {
                _lanes.Add(fallback);
            }
        }

        private void AddMultiLaneIfValid(LaneKind kind, Vector3[] points, bool isElevated)
        {
            if (points == null || points.Length < 2)
            {
                return;
            }

            bool isBidirectional = false;
            if (kind == LaneKind.OverheadViaduct)
            {
                // If passed as viaduct centerline (near X=0), run two-way express streams on +/-2.65m
                float absXSum = 0f;
                for (int i = 0; i < points.Length; i++)
                {
                    absXSum += Mathf.Abs(points[i].x);
                }
                isBidirectional = (absXSum / points.Length) < 1.5f;
            }

            TrafficLane lane = CreateLane(kind, points, isElevated, isBidirectional);
            if (lane != null)
            {
                _lanes.Add(lane);
            }
        }

        private static TrafficLane CreateLane(LaneKind kind, IList<Vector3> points, bool isElevated, bool isBidirectional)
        {
            if (points == null || points.Count < 2)
            {
                return null;
            }

            TrafficLane lane = new TrafficLane
            {
                Kind = kind,
                IsElevated = isElevated,
                IsBidirectional = isBidirectional
            };

            for (int i = 0; i < points.Count; i++)
            {
                lane.Points.Add(points[i]);
            }

            lane.CumulativeLengths.Add(0f);
            float total = 0f;
            for (int i = 1; i < lane.Points.Count; i++)
            {
                total += Vector3.Distance(lane.Points[i - 1], lane.Points[i]);
                lane.CumulativeLengths.Add(total);
            }

            if (total < 5f)
            {
                return null;
            }

            lane.TotalLength = total;

            if (!isElevated && kind != LaneKind.LegacyBidirectional)
            {
                ComputeCongestionWindow(lane);
            }

            return lane;
        }

        private static void ComputeCongestionWindow(TrafficLane lane)
        {
            // Sample along the lane to find the Pham Hung / Mai Dich / Landmark 72 hotspot distance span
            const int samples = 48;
            float minHotDist = float.MaxValue;
            float maxHotDist = float.MinValue;

            for (int s = 0; s <= samples; s++)
            {
                float d = (s / (float)samples) * lane.TotalLength;
                Vector3 pos = SampleRawCenterline(lane, d);
                if (IsInHanoiCongestionHotspot(pos))
                {
                    if (d < minHotDist) minHotDist = d;
                    if (d > maxHotDist) maxHotDist = d;
                }
            }

            if (maxHotDist - minHotDist >= 20f)
            {
                lane.HasCongestionWindow = true;
                lane.CongestionStartDist = minHotDist;
                lane.CongestionEndDist = maxHotDist;
            }
        }

        private static Vector3 SampleRawCenterline(TrafficLane lane, float dist)
        {
            float clamped = Mathf.Clamp(dist, 0f, lane.TotalLength);
            int segIndex = 0;
            for (int i = 0; i < lane.CumulativeLengths.Count - 1; i++)
            {
                if (clamped <= lane.CumulativeLengths[i + 1])
                {
                    segIndex = i;
                    break;
                }
                segIndex = i;
            }

            float segStart = lane.CumulativeLengths[segIndex];
            float segEnd = lane.CumulativeLengths[segIndex + 1];
            float segLen = Mathf.Max(0.001f, segEnd - segStart);
            float t = Mathf.Clamp01((clamped - segStart) / segLen);
            return Vector3.Lerp(lane.Points[segIndex], lane.Points[segIndex + 1], t);
        }

        private void EnsurePoolBuilt()
        {
            int targetPoolSize = Mathf.Max(daytimeVehicleCount, rushHourVehicleCount);
            if (targetPoolSize <= _pool.Count)
            {
                return;
            }

            for (int i = _pool.Count; i < targetPoolSize; i++)
            {
                // Slots 6, 7, 21 are always sedans so Overhead Vanh Dai 3 expressway carries cars only.
                // Overall mix: ~45% compact Hanoi sedans & ~55% motorbikes.
                bool isSedan = IsSedanSlot(i);

                GameObject root = new GameObject(isSedan ? $"NpcSedan_{i:00}" : $"NpcMotorbike_{i:00}");
                root.transform.SetParent(transform, false);

                // Root physical BoxCollider + kinematic Rigidbody so NetworkScooter physically collides/weaves around traffic
                BoxCollider col = root.AddComponent<BoxCollider>();
                col.isTrigger = false;
                if (isSedan)
                {
                    col.center = new Vector3(0f, 0.72f, 0f);
                    col.size = new Vector3(1.76f, 1.44f, 3.85f);
                }
                else
                {
                    col.center = new Vector3(0f, 0.72f, 0f);
                    col.size = new Vector3(0.74f, 1.44f, 1.88f);
                }

                Rigidbody rb = root.AddComponent<Rigidbody>();
                rb.isKinematic = true;
                rb.useGravity = false;

                GameObject visualRoot = new GameObject("VisualRoot");
                visualRoot.transform.SetParent(root.transform, false);

                Renderer tailRenderer;
                Renderer headRenderer;
                if (isSedan)
                {
                    Material paint = _sedanBodyMats[i % _sedanBodyMats.Length];
                    BuildMinimalistSedan(visualRoot.transform, paint, out headRenderer, out tailRenderer);
                }
                else
                {
                    Material bikePaint = _bikeBodyMats[i % _bikeBodyMats.Length];
                    Material jacketPaint = _riderJacketMats[i % _riderJacketMats.Length];
                    BuildMinimalistMotorbike(visualRoot.transform, bikePaint, jacketPaint, out headRenderer, out tailRenderer);
                }

                TrafficVehicle v = new TrafficVehicle
                {
                    Root = root,
                    VisualRoot = visualRoot.transform,
                    IsSedan = isSedan,
                    IsActive = false,
                    LaneIndex = 0,
                    Direction = 1,
                    SubLane = isSedan ? 0 : 1,
                    IsRushHourSurge = i >= daytimeVehicleCount,
                    DistanceAlongRoute = 0f,
                    CurrentSpeedMs = daytimeSpeedMs,
                    SpeedVariance = ((i * 37) % 100) / 100f,
                    HonkPhase = (i * 1.13f) % 4.2f,
                    BaseVisualY = 0f,
                    TaillightRenderer = tailRenderer,
                    HeadlightRenderer = headRenderer,
                    IsBrakingVisual = false,
                    IsHonkingVisual = false
                };

                root.SetActive(false);
                _pool.Add(v);
            }
        }

        private static bool IsSedanSlot(int slotIndex)
        {
            switch (slotIndex)
            {
                case 0:
                case 3:
                case 6:
                case 7:
                case 8:
                case 10:
                case 12:
                case 15:
                case 18:
                case 21:
                    return true;
                default:
                    return slotIndex >= 22 && (slotIndex % 5 == 0 || slotIndex % 5 == 2);
            }
        }

        private void AssignVehiclesToLanes()
        {
            if (_lanes.Count == 0 || _pool.Count == 0)
            {
                return;
            }

            int northIdx = FindLaneIndex(LaneKind.NorthboundGround);
            int southIdx = FindLaneIndex(LaneKind.SouthboundGround);
            int overheadIdx = FindLaneIndex(LaneKind.OverheadViaduct);
            bool multiLane = northIdx >= 0 || southIdx >= 0 || overheadIdx >= 0;

            for (int i = 0; i < _pool.Count; i++)
            {
                TrafficVehicle v = _pool[i];
                v.IsRushHourSurge = i >= daytimeVehicleCount;

                if (!multiLane)
                {
                    v.LaneIndex = 0;
                    v.Direction = (i % 2 == 0) ? 1 : -1;
                    v.SubLane = v.IsSedan ? 0 : (i % 3 == 1 ? 0 : 1);
                    continue;
                }

                // Multi-lane West Hanoi assignment:
                // Daytime (0..7): 3 Southbound, 3 Northbound, 2 Overhead Vanh Dai 3
                // Rush hour surge (8..21): 8 Southbound (heaviest 17:30 pickup congestion!), 5 Northbound, 1 Overhead
                int assignedLane;
                int direction = 1;

                if ((i == 6 || i == 7 || i == 21) && overheadIdx >= 0 && v.IsSedan)
                {
                    assignedLane = overheadIdx;
                    TrafficLane ovLane = _lanes[overheadIdx];
                    direction = (ovLane.IsBidirectional && i == 7) ? -1 : 1;
                }
                else
                {
                    bool preferSouthbound = i < 8
                        ? (i == 0 || i == 2 || i == 4)
                        : (i == 8 || i == 9 || i == 11 || i == 12 || i == 14 || i == 16 || i == 18 || i == 19 || (i > 21 && i % 2 == 0));

                    if (preferSouthbound && southIdx >= 0)
                    {
                        assignedLane = southIdx;
                    }
                    else if (!preferSouthbound && northIdx >= 0)
                    {
                        assignedLane = northIdx;
                    }
                    else if (southIdx >= 0)
                    {
                        assignedLane = southIdx;
                    }
                    else if (northIdx >= 0)
                    {
                        assignedLane = northIdx;
                    }
                    else
                    {
                        assignedLane = 0;
                    }
                }

                v.LaneIndex = assignedLane;
                v.Direction = direction;
                v.SubLane = _lanes[assignedLane].IsElevated
                    ? 0
                    : (v.IsSedan ? 0 : (i % 4 == 0 ? 0 : 1));
            }
        }

        private int FindLaneIndex(LaneKind kind)
        {
            for (int i = 0; i < _lanes.Count; i++)
            {
                if (_lanes[i].Kind == kind)
                {
                    return i;
                }
            }
            return -1;
        }

        private void RedistributePoolSpacing()
        {
            if (_pool.Count == 0 || _lanes.Count == 0)
            {
                return;
            }

            // Evenly stagger vehicles within each (laneIndex, direction, subLane) bucket
            Dictionary<int, List<TrafficVehicle>> buckets = new Dictionary<int, List<TrafficVehicle>>();
            for (int i = 0; i < _pool.Count; i++)
            {
                TrafficVehicle v = _pool[i];
                int dIdx = v.Direction > 0 ? 0 : 1;
                int key = (v.LaneIndex << 4) | (dIdx << 2) | (v.SubLane & 3);
                if (!buckets.TryGetValue(key, out List<TrafficVehicle> list))
                {
                    list = new List<TrafficVehicle>();
                    buckets[key] = list;
                }
                list.Add(v);
            }

            foreach (KeyValuePair<int, List<TrafficVehicle>> kvp in buckets)
            {
                List<TrafficVehicle> list = kvp.Value;
                if (list.Count == 0) continue;

                TrafficLane lane = _lanes[list[0].LaneIndex];
                if (lane == null || lane.TotalLength < 1f) continue;

                int daytimeInBucket = 0;
                int surgeInBucket = 0;
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i].IsRushHourSurge && lane.HasCongestionWindow)
                    {
                        surgeInBucket++;
                    }
                    else
                    {
                        daytimeInBucket++;
                    }
                }

                int daySlot = 0;
                int surgeSlot = 0;
                for (int i = 0; i < list.Count; i++)
                {
                    TrafficVehicle v = list[i];
                    if (v.IsRushHourSurge && lane.HasCongestionWindow)
                    {
                        float frac = (surgeSlot + 0.5f) / Mathf.Max(1, surgeInBucket);
                        v.DistanceAlongRoute = Mathf.Lerp(lane.CongestionStartDist, lane.CongestionEndDist, frac);
                        surgeSlot++;
                    }
                    else
                    {
                        float offsetFrac = (daySlot + 0.22f * v.SubLane + 0.13f * (v.Direction > 0 ? 0 : 1)) / Mathf.Max(1, daytimeInBucket);
                        v.DistanceAlongRoute = Mathf.Repeat(offsetFrac, 1f) * lane.TotalLength;
                        daySlot++;
                    }

                    if (v.IsActive && v.Root != null)
                    {
                        SampleLanePose(lane, v.DistanceAlongRoute, v.Direction, v.SubLane, out Vector3 snappedPos, out Vector3 snappedFwd);
                        Quaternion snappedRot = snappedFwd.sqrMagnitude > 0.0001f
                            ? Quaternion.LookRotation(snappedFwd, Vector3.up)
                            : Quaternion.identity;
                        v.Root.transform.SetPositionAndRotation(snappedPos, snappedRot);
                    }
                }
            }
        }

        private static Vector3[] ClonePoints(Vector3[] src)
        {
            if (src == null || src.Length == 0)
            {
                return null;
            }

            Vector3[] copy = new Vector3[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                copy[i] = src[i];
            }
            return copy;
        }

        private static Vector3[] BuildDefaultNorthboundLane()
        {
            return new[]
            {
                new Vector3(10f, 0f, -55f),
                new Vector3(10f, 0f, -15f),
                new Vector3(10f, 0f, 118f),
                new Vector3(10f, 0f, 245f),
                new Vector3(10f, 0f, 360f),
                new Vector3(170f, 0f, 360f)
            };
        }

        private static Vector3[] BuildDefaultSouthboundLane()
        {
            return new[]
            {
                new Vector3(170f, 0f, 370f),
                new Vector3(-10f, 0f, 370f),
                new Vector3(-10f, 0f, 245f),
                new Vector3(-10f, 0f, 118f),
                new Vector3(-10f, 0f, -15f),
                new Vector3(-10f, 0f, -55f)
            };
        }

        private static Vector3[] BuildDefaultOverheadLane()
        {
            return new[]
            {
                new Vector3(0f, 9.5f, -80f),
                new Vector3(0f, 9.5f, 118f),
                new Vector3(0f, 9.5f, 245f),
                new Vector3(0f, 9.5f, 395f)
            };
        }

        private void BuildMinimalistSedan(Transform parent, Material bodyMat, out Renderer headlight, out Renderer taillight)
        {
            // Lower body shell
            CreatePart("ChassisLower", PrimitiveType.Cube, parent, new Vector3(0f, 0.56f, 0f), Quaternion.identity, new Vector3(1.68f, 0.58f, 3.76f), bodyMat);
            // Cabin roof & greenhouse
            CreatePart("CabinRoof", PrimitiveType.Cube, parent, new Vector3(0f, 1.08f, -0.14f), Quaternion.identity, new Vector3(1.44f, 0.50f, 1.92f), bodyMat);
            CreatePart("Windshield", PrimitiveType.Cube, parent, new Vector3(0f, 1.05f, 0.80f), Quaternion.Euler(24f, 0f, 0f), new Vector3(1.36f, 0.44f, 0.10f), _glassMat);
            CreatePart("RearWindow", PrimitiveType.Cube, parent, new Vector3(0f, 1.05f, -1.08f), Quaternion.Euler(-24f, 0f, 0f), new Vector3(1.36f, 0.42f, 0.10f), _glassMat);
            CreatePart("SideWindows", PrimitiveType.Cube, parent, new Vector3(0f, 1.06f, -0.14f), Quaternion.identity, new Vector3(1.48f, 0.36f, 1.66f), _glassMat);

            // 4 wheels
            CreatePart("WheelFL", PrimitiveType.Cylinder, parent, new Vector3(-0.82f, 0.30f, 1.18f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.60f, 0.12f, 0.60f), _tireMat);
            CreatePart("WheelFR", PrimitiveType.Cylinder, parent, new Vector3(0.82f, 0.30f, 1.18f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.60f, 0.12f, 0.60f), _tireMat);
            CreatePart("WheelRL", PrimitiveType.Cylinder, parent, new Vector3(-0.82f, 0.30f, -1.18f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.60f, 0.12f, 0.60f), _tireMat);
            CreatePart("WheelRR", PrimitiveType.Cylinder, parent, new Vector3(0.82f, 0.30f, -1.18f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.60f, 0.12f, 0.60f), _tireMat);

            // Bumpers
            CreatePart("FrontBumper", PrimitiveType.Cube, parent, new Vector3(0f, 0.30f, 1.88f), Quaternion.identity, new Vector3(1.66f, 0.22f, 0.12f), _darkTrimMat);
            CreatePart("RearBumper", PrimitiveType.Cube, parent, new Vector3(0f, 0.30f, -1.88f), Quaternion.identity, new Vector3(1.66f, 0.22f, 0.12f), _darkTrimMat);

            // Headlight bar & Taillight bar (swapped on honk / braking)
            headlight = CreatePart("Headlights", PrimitiveType.Cube, parent, new Vector3(0f, 0.60f, 1.89f), Quaternion.identity, new Vector3(1.44f, 0.14f, 0.06f), _headlightIdleMat);
            taillight = CreatePart("Taillights", PrimitiveType.Cube, parent, new Vector3(0f, 0.64f, -1.89f), Quaternion.identity, new Vector3(1.48f, 0.15f, 0.06f), _taillightIdleMat);
        }

        private void BuildMinimalistMotorbike(Transform parent, Material bikeMat, Material jacketMat, out Renderer headlight, out Renderer taillight)
        {
            // Wheels
            CreatePart("FrontWheel", PrimitiveType.Cylinder, parent, new Vector3(0f, 0.28f, 0.62f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.56f, 0.06f, 0.56f), _tireMat);
            CreatePart("RearWheel", PrimitiveType.Cylinder, parent, new Vector3(0f, 0.28f, -0.60f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.56f, 0.06f, 0.56f), _tireMat);

            // Scooter body & apron
            CreatePart("BodyShell", PrimitiveType.Cube, parent, new Vector3(0f, 0.52f, -0.22f), Quaternion.identity, new Vector3(0.42f, 0.34f, 0.96f), bikeMat);
            CreatePart("FrontApron", PrimitiveType.Cube, parent, new Vector3(0f, 0.62f, 0.44f), Quaternion.Euler(-16f, 0f, 0f), new Vector3(0.42f, 0.62f, 0.16f), bikeMat);
            CreatePart("Handlebar", PrimitiveType.Cylinder, parent, new Vector3(0f, 0.96f, 0.38f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.05f, 0.34f, 0.05f), _darkTrimMat);

            // Stylized Hanoi commuter rider
            CreatePart("RiderTorso", PrimitiveType.Capsule, parent, new Vector3(0f, 1.06f, -0.14f), Quaternion.Euler(10f, 0f, 0f), new Vector3(0.40f, 0.36f, 0.30f), jacketMat);
            CreatePart("RiderHelmet", PrimitiveType.Sphere, parent, new Vector3(0f, 1.46f, -0.08f), Quaternion.identity, new Vector3(0.28f, 0.28f, 0.30f), _helmetMat);

            headlight = CreatePart("BikeHeadlight", PrimitiveType.Cube, parent, new Vector3(0f, 0.88f, 0.54f), Quaternion.identity, new Vector3(0.18f, 0.12f, 0.06f), _headlightIdleMat);
            taillight = CreatePart("BikeTaillight", PrimitiveType.Cube, parent, new Vector3(0f, 0.64f, -0.74f), Quaternion.identity, new Vector3(0.22f, 0.10f, 0.06f), _taillightIdleMat);
        }

        private void CreateSharedMaterials()
        {
            _tireMat = CreateLitMaterial("TrafficTire", new Color(0.09f, 0.095f, 0.11f, 1f), 0.15f, 0f);
            _glassMat = CreateLitMaterial("TrafficGlass", new Color(0.14f, 0.20f, 0.26f, 1f), 0.88f, 0.15f);
            _darkTrimMat = CreateLitMaterial("TrafficTrim", new Color(0.16f, 0.17f, 0.20f, 1f), 0.25f, 0.05f);
            _helmetMat = CreateLitMaterial("TrafficHelmet", new Color(0.92f, 0.92f, 0.90f, 1f), 0.55f, 0.05f);

            _headlightIdleMat = CreateEmissiveLitMaterial("TrafficHeadIdle", new Color(1f, 0.96f, 0.84f, 1f), new Color(1f, 0.95f, 0.80f, 1f) * 1.4f, 0.8f);
            _headlightFlashMat = CreateEmissiveLitMaterial("TrafficHeadHonk", Color.white, new Color(1f, 0.92f, 0.55f, 1f) * 4.2f, 0.9f);
            _taillightIdleMat = CreateEmissiveLitMaterial("TrafficTailIdle", new Color(0.75f, 0.12f, 0.12f, 1f), new Color(0.85f, 0.10f, 0.10f, 1f) * 1.1f, 0.7f);
            _taillightBrakeMat = CreateEmissiveLitMaterial("TrafficTailBrake", new Color(1f, 0.14f, 0.10f, 1f), new Color(1f, 0.10f, 0.08f, 1f) * 4.0f, 0.85f);

            _sedanBodyMats = new[]
            {
                CreateLitMaterial("SedanWhite", new Color(0.92f, 0.93f, 0.94f, 1f), 0.65f, 0.08f),
                CreateLitMaterial("SedanSilver", new Color(0.68f, 0.72f, 0.76f, 1f), 0.72f, 0.25f),
                CreateLitMaterial("SedanNavy", new Color(0.16f, 0.24f, 0.38f, 1f), 0.68f, 0.18f),
                CreateLitMaterial("SedanCyanTaxi", new Color(0.18f, 0.76f, 0.74f, 1f), 0.64f, 0.08f), // Xanh SM Hanoi vibe
                CreateLitMaterial("SedanBurgundy", new Color(0.58f, 0.16f, 0.18f, 1f), 0.65f, 0.15f)
            };

            _bikeBodyMats = new[]
            {
                CreateLitMaterial("BikeRed", new Color(0.82f, 0.20f, 0.18f, 1f), 0.58f, 0.1f),
                CreateLitMaterial("BikeCream", new Color(0.93f, 0.90f, 0.84f, 1f), 0.55f, 0.05f),
                CreateLitMaterial("BikeSlate", new Color(0.24f, 0.27f, 0.31f, 1f), 0.50f, 0.12f),
                CreateLitMaterial("BikeBlue", new Color(0.20f, 0.44f, 0.74f, 1f), 0.60f, 0.1f)
            };

            _riderJacketMats = new[]
            {
                CreateLitMaterial("RiderGreen", new Color(0.16f, 0.64f, 0.34f, 1f), 0.25f, 0f), // Grab/Be commuter vibe
                CreateLitMaterial("RiderYellow", new Color(0.94f, 0.76f, 0.18f, 1f), 0.25f, 0f),
                CreateLitMaterial("RiderDenim", new Color(0.24f, 0.36f, 0.54f, 1f), 0.22f, 0f),
                CreateLitMaterial("RiderCharcoal", new Color(0.22f, 0.24f, 0.27f, 1f), 0.22f, 0f)
            };
        }

        private Material CreateLitMaterial(string matName, Color color, float smoothness, float metallic)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = new Material(shader) { name = matName };
            if (mat.HasProperty(BaseColorProp)) mat.SetColor(BaseColorProp, color);
            if (mat.HasProperty(ColorProp)) mat.SetColor(ColorProp, color);
            if (mat.HasProperty(SmoothnessProp)) mat.SetFloat(SmoothnessProp, smoothness);
            if (mat.HasProperty(MetallicProp)) mat.SetFloat(MetallicProp, metallic);
            _createdMaterials.Add(mat);
            return mat;
        }

        private Material CreateEmissiveLitMaterial(string matName, Color baseColor, Color emission, float smoothness)
        {
            Material mat = CreateLitMaterial(matName, baseColor, smoothness, 0f);
            if (mat.HasProperty(EmissionColorProp))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor(EmissionColorProp, emission);
            }
            return mat;
        }

        private static Renderer CreatePart(
            string partName,
            PrimitiveType type,
            Transform parent,
            Vector3 localPos,
            Quaternion localRot,
            Vector3 localScale,
            Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = partName;

            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(col);
                }
                else
                {
                    DestroyImmediate(col);
                }
            }

            Transform tr = go.transform;
            tr.SetParent(parent, false);
            tr.localPosition = localPos;
            tr.localRotation = localRot;
            tr.localScale = localScale;

            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null)
            {
                r.sharedMaterial = mat;
            }
            return r;
        }

        private static Transform GetPlayerTransform()
        {
            if (NetworkPlayerController.LocalInstance != null)
            {
                return NetworkPlayerController.LocalInstance.transform;
            }

            Camera cam = Camera.main;
            return cam != null ? cam.transform : null;
        }
    }
}
