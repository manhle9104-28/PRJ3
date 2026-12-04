using System.Collections.Generic;
using PRJ3.Player;
using UnityEngine;

namespace PRJ3.Simulator
{
    /// <summary>
    /// Spawns and simulates a pooled stream of high-craft 3D Hanoi NPC vehicles built by
    /// <see cref="TrafficVehicleMeshBuilder"/> (Hanoi Sedans, SUVs, Transerco Yellow-Red-Blue Buses,
    /// NPC Vision/SH Scooters, and Grab/ShopeeFood/Xanh SM Shippers) with spinning wheels, glowing brake lights,
    /// and physical BoxColliders for realistic scooter crash physics.
    /// Supports both legacy single-corridor waypoints (<see cref="SetWaypoints"/> / <see cref="SetRouteEndpoints"/>)
    /// and the full West Hanoi multi-lane network (<see cref="ConfigureHanoiCorridor"/> + <see cref="ConfigureSecondaryLanes"/>):
    /// - Northbound ground lane (Phạm Hùng East X=+10.5 -> Phạm Văn Đồng -> Hoàng Quốc Việt Eastbound Z=+360)
    /// - Southbound ground lane (Hoàng Quốc Việt Westbound Z=+370 -> Phạm Văn Đồng X=-10.5 -> Cầu vượt Mai Dịch -> Phạm Hùng / Landmark 72)
    /// - Overhead Vành Đai 3 elevated viaduct express lane (Y=9.55m, sedans &amp; SUVs only)
    /// - Secondary West Hanoi lanes: Đường Lê Quang Đạo (Mỹ Đình) &amp; Đường Mễ Trì / Phố Đình Thôn / Dương Đình Nghệ
    /// Daytime: 20 active vehicles smoothly flowing across West Hanoi.
    /// Rush hour (17:30–19:00): 42 active vehicles crawling at 1.6–2.8 m/s with stop-and-go waves,
    /// glowing red brake lights, headlight honk flashes, and spinning wheels.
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
        [SerializeField] private Vector3[] leQuangDaoLanePoints;
        [SerializeField] private Vector3[] meTriDinhThonLanePoints;

        [Header("Traffic Density & Speed")]
        [SerializeField] private int daytimeVehicleCount = 20;
        [SerializeField] private int rushHourVehicleCount = 42;
        [SerializeField] private float daytimeSpeedMs = 9.2f;
        [SerializeField] private float rushHourMinSpeedMs = 1.6f;
        [SerializeField] private float rushHourMaxSpeedMs = 2.8f;
        [SerializeField] private float overheadDaytimeSpeedMs = 13.5f;
        [SerializeField] private float overheadRushHourSpeedMs = 6.5f;

        [Header("Lane Layout")]
        [SerializeField] private float innerLaneOffset = 2.35f;
        [SerializeField] private float outerLaneOffset = 4.65f;
        [SerializeField] private float oneWayInnerOffset = -1.55f;
        [SerializeField] private float oneWayOuterOffset = 1.75f;
        [SerializeField] private float overheadBidirectionalOffset = 2.65f;

        public int ActiveVehicleCount { get; private set; }
        public bool IsRushHourActive { get; private set; }
        public float AverageTrafficSpeedKmh { get; private set; }
        public bool IsMultiLaneCorridorActive => useMultiLaneHanoiCorridor && _lanes.Count > 0;

        private enum LaneKind
        {
            LegacyBidirectional = 0,
            NorthboundGround = 1,
            SouthboundGround = 2,
            OverheadViaduct = 3,
            SecondaryLeQuangDao = 4,
            SecondaryMeTriDinhThon = 5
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
            public TrafficVehicleVisual Visual;
            public TrafficVehicleKind Kind;
            public float HalfLength;
            public bool IsActive;
            public int LaneIndex;
            public int Direction; // +1 forward along lane, -1 reverse (bidirectional lanes only)
            public int SubLane;   // 0 = inner lane (cars/SUVs/buses), 1 = outer lane (scooters/shippers)
            public bool IsRushHourSurge;
            public float DistanceAlongRoute;
            public float CurrentSpeedMs;
            public float SpeedVariance;
            public float HonkPhase;
            public float BaseVisualY;
        }

        private readonly List<TrafficLane> _lanes = new List<TrafficLane>();
        private readonly List<TrafficVehicle> _pool = new List<TrafficVehicle>();
        private bool _initialized;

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

            // Ensure upgraded West Hanoi traffic targets even when loading a scene serialized with older counts
            if (daytimeVehicleCount < 20) daytimeVehicleCount = 20;
            if (rushHourVehicleCount < 42) rushHourVehicleCount = 42;
            if (rushHourMaxSpeedMs < 2.6f) rushHourMaxSpeedMs = 2.8f;
        }

        private void Start()
        {
            InitializeIfNeeded();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
                TrafficVehicleMeshBuilder.DisposeSharedMaterials();
            }
        }

        /// <summary>
        /// Configures the West Hanoi primary 3-lane corridor:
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
        /// Configures the secondary West Hanoi street corridors:
        /// Đường Lê Quang Đạo (passing Sân Mỹ Đình) and Đường Mễ Trì / Phố Đình Thôn / Dương Đình Nghệ.
        /// Safe to call in both Edit Mode and Runtime.
        /// </summary>
        public void ConfigureSecondaryLanes(Vector3[] leQuangDaoLane, Vector3[] meTriDinhThonLane)
        {
            leQuangDaoLanePoints = ClonePoints(leQuangDaoLane);
            meTriDinhThonLanePoints = ClonePoints(meTriDinhThonLane);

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

            if (daytimeVehicleCount < 20) daytimeVehicleCount = 20;
            if (rushHourVehicleCount < 42) rushHourVehicleCount = 42;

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
                    if (v.Kind == TrafficVehicleKind.HanoiBus)
                    {
                        baseSpeed *= 0.86f;
                    }

                    if (inCongestionHotspot)
                    {
                        // Authentic Hanoi 17:30 Phạm Hùng / Cầu vượt Mai Dịch / Landmark 72 stop-and-go waves
                        float stopGoWave = Mathf.Sin(Time.time * 1.15f + v.HonkPhase * 1.72f);
                        float jamFactor = stopGoWave < -0.20f ? 0.25f : (stopGoWave < 0.35f ? 0.68f : 1.0f);
                        baseSpeed *= jamFactor;
                    }
                    else
                    {
                        baseSpeed *= 1.24f;
                    }
                }
                else
                {
                    float typeScale = v.Kind == TrafficVehicleKind.HanoiBus
                        ? 0.78f
                        : (IsTwoWheeler(v.Kind) ? 1.04f : 1.0f);
                    baseSpeed = daytimeSpeedMs * typeScale * Mathf.Lerp(0.86f, 1.12f, v.SpeedVariance);
                }

                // Bumper-to-bumper headway check against nearest vehicle ahead in the same lane/direction/sub-lane
                float desiredGap = GetDesiredBumperGap(v.Kind, rushHour && !lane.IsElevated, inCongestionHotspot);
                float nearestBumperGap = FindNearestSameLaneBumperGap(i, lane.TotalLength);
                bool blockedByTraffic = nearestBumperGap < desiredGap * 2.15f;
                if (nearestBumperGap <= desiredGap)
                {
                    baseSpeed = 0f;
                }
                else if (blockedByTraffic)
                {
                    float slowT = Mathf.InverseLerp(desiredGap, desiredGap * 2.15f, nearestBumperGap);
                    baseSpeed *= slowT;
                }

                // Yield smoothly if local player / scooter is directly in front on the same vertical level
                float playerCheckDist = v.HalfLength + (IsTwoWheeler(v.Kind) ? 2.8f : 3.4f);
                bool blockedByPlayer = !lane.IsElevated &&
                                       IsPlayerDirectlyAhead(currentPos, forwardDir, playerPos, v.HalfLength, playerCheckDist);
                if (blockedByPlayer)
                {
                    baseSpeed = 0f;
                }

                float accelRate = baseSpeed < v.CurrentSpeedMs ? 10.2f : 3.9f;
                float prevSpeed = v.CurrentSpeedMs;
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

                if (v.Visual != null)
                {
                    // Spin wheels proportionally to linear ground speed
                    v.Visual.SpinWheels(v.CurrentSpeedMs, dt);

                    // Bright red brake lights when decelerating, blocked, or crawling in peak traffic
                    bool deceleratingHard = prevSpeed - v.CurrentSpeedMs > 1.4f * dt;
                    bool braking = blockedByPlayer || blockedByTraffic || deceleratingHard ||
                                   (!lane.IsElevated && rushHour && v.CurrentSpeedMs < 2.25f);
                    v.Visual.SetBraking(braking);

                    // Rush-hour junction "honk" rhythm: brief headlight double-flash + subtle engine vibration
                    bool honking = false;
                    if (inCongestionHotspot && v.CurrentSpeedMs < 2.15f)
                    {
                        float rhythm = Mathf.Repeat(Time.time * 0.65f + v.HonkPhase, 4.2f);
                        honking = (rhythm > 0.0f && rhythm < 0.14f) || (rhythm > 0.24f && rhythm < 0.38f);
                    }
                    v.Visual.SetHeadlightFlash(honking);

                    if (v.VisualRoot != null)
                    {
                        float jitterY = honking ? Mathf.Sin(Time.time * 48f) * 0.020f : 0f;
                        Vector3 lp = v.VisualRoot.localPosition;
                        lp.y = v.BaseVisualY + jitterY;
                        v.VisualRoot.localPosition = lp;
                    }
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

                    // Place newly activated rush-hour surge vehicles inside the Phạm Hùng / Mai Dịch / Landmark 72 hotspot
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

        private float FindNearestSameLaneBumperGap(int vehicleIndex, float laneLength)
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

                float centerDelta = self.Direction > 0
                    ? other.DistanceAlongRoute - self.DistanceAlongRoute
                    : self.DistanceAlongRoute - other.DistanceAlongRoute;

                if (centerDelta < 0f)
                {
                    centerDelta += laneLength;
                }

                if (centerDelta > 0.01f)
                {
                    float bumperGap = centerDelta - (self.HalfLength + other.HalfLength);
                    if (bumperGap < minGap)
                    {
                        minGap = bumperGap;
                    }
                }
            }

            return minGap;
        }

        private static float GetDesiredBumperGap(TrafficVehicleKind kind, bool rushHourGround, bool inHotspot)
        {
            float baseGap;
            switch (kind)
            {
                case TrafficVehicleKind.HanoiBus:
                    baseGap = 3.6f;
                    break;
                case TrafficVehicleKind.HanoiSuv:
                case TrafficVehicleKind.HanoiSedan:
                    baseGap = 2.6f;
                    break;
                default:
                    baseGap = 1.9f;
                    break;
            }

            if (rushHourGround)
            {
                return baseGap * (inHotspot ? 0.58f : 0.72f);
            }

            return baseGap;
        }

        private static bool IsPlayerDirectlyAhead(
            Vector3 vehiclePos,
            Vector3 forwardDir,
            Vector3 playerPos,
            float vehicleHalfLength,
            float checkDistance)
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
            if (forwardProj < vehicleHalfLength * 0.4f || forwardProj > checkDistance)
            {
                return false;
            }

            Vector3 rightDir = new Vector3(forwardDir.z, 0f, -forwardDir.x);
            float lateral = Mathf.Abs(Vector3.Dot(toPlayer, rightDir));
            return lateral <= 1.65f;
        }

        private static bool IsInHanoiCongestionHotspot(Vector3 worldPos)
        {
            // Phạm Hùng + Cầu vượt Mai Dịch + Ngã tư Landmark 72 + Phạm Văn Đồng ground corridor
            return worldPos.y < 4.5f &&
                   worldPos.x >= -40f &&
                   worldPos.x <= 65f &&
                   worldPos.z >= -45f &&
                   worldPos.z <= 368f;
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
            if (lane.Kind == LaneKind.OverheadViaduct)
            {
                lateralOffset = lane.IsBidirectional ? overheadBidirectionalOffset : 0f;
            }
            else if (lane.IsBidirectional)
            {
                // Right-hand Vietnamese traffic: cars/SUVs in inner lane, motorbikes/shippers in outer curb lane
                lateralOffset = subLane == 0 ? innerLaneOffset : outerLaneOffset;
            }
            else
            {
                // One-way multi-lane avenue (Phạm Hùng / PVĐ / HQV): cars & buses inner-left, bikes outer-right
                lateralOffset = subLane == 0 ? oneWayInnerOffset : oneWayOuterOffset;
            }

            worldPos = centerPos + rightOfTravel * lateralOffset;
        }

        private void RebuildLanes()
        {
            _lanes.Clear();

            if (useMultiLaneHanoiCorridor)
            {
                AddMultiLaneIfValid(LaneKind.NorthboundGround, northboundLanePoints, isElevated: false, forceBidirectional: false);
                AddMultiLaneIfValid(LaneKind.SouthboundGround, southboundLanePoints, isElevated: false, forceBidirectional: false);
                AddMultiLaneIfValid(LaneKind.OverheadViaduct, overheadViaductLanePoints, isElevated: true, forceBidirectional: false);

                // Secondary West Hanoi avenues (use explicit points if configured, else exact West Hanoi defaults)
                Vector3[] lqdPts = (leQuangDaoLanePoints != null && leQuangDaoLanePoints.Length >= 2)
                    ? leQuangDaoLanePoints
                    : BuildDefaultLeQuangDaoLane();
                Vector3[] mtPts = (meTriDinhThonLanePoints != null && meTriDinhThonLanePoints.Length >= 2)
                    ? meTriDinhThonLanePoints
                    : BuildDefaultMeTriDinhThonLane();

                AddMultiLaneIfValid(LaneKind.SecondaryLeQuangDao, lqdPts, isElevated: false, forceBidirectional: true);
                AddMultiLaneIfValid(LaneKind.SecondaryMeTriDinhThon, mtPts, isElevated: false, forceBidirectional: true);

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

            // Auto-discover West Hanoi corridor from registered stations
            InteractableStation tower = InteractableStation.FindByType(StationType.Tower789Reception);
            InteractableStation dinhThon = InteractableStation.FindByType(StationType.DinhThonStop);

            if (tower != null && tower.InteractionPosition.z > 250f)
            {
                useMultiLaneHanoiCorridor = true;
                AddMultiLaneIfValid(LaneKind.NorthboundGround, BuildDefaultNorthboundLane(), isElevated: false, forceBidirectional: false);
                AddMultiLaneIfValid(LaneKind.SouthboundGround, BuildDefaultSouthboundLane(), isElevated: false, forceBidirectional: false);
                AddMultiLaneIfValid(LaneKind.OverheadViaduct, BuildDefaultOverheadLane(), isElevated: true, forceBidirectional: false);
                AddMultiLaneIfValid(LaneKind.SecondaryLeQuangDao, BuildDefaultLeQuangDaoLane(), isElevated: false, forceBidirectional: true);
                AddMultiLaneIfValid(LaneKind.SecondaryMeTriDinhThon, BuildDefaultMeTriDinhThonLane(), isElevated: false, forceBidirectional: true);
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

        private void AddMultiLaneIfValid(LaneKind kind, Vector3[] points, bool isElevated, bool forceBidirectional)
        {
            if (points == null || points.Length < 2)
            {
                return;
            }

            bool isBidirectional = forceBidirectional;
            if (kind == LaneKind.OverheadViaduct)
            {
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

            if (!isElevated && (kind == LaneKind.NorthboundGround || kind == LaneKind.SouthboundGround))
            {
                ComputeCongestionWindow(lane);
            }

            return lane;
        }

        private static void ComputeCongestionWindow(TrafficLane lane)
        {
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
                TrafficVehicleKind kind = GetSlotVehicleKind(i);
                string rootName = $"Npc{kind}_{i:00}";

                TrafficVehicleVisual visual = TrafficVehicleMeshBuilder.BuildVehicle(kind, i, transform, rootName);
                GameObject root = visual.Root;

                // Single physical BoxCollider + kinematic Rigidbody so NetworkScooter crash physics detects traffic impacts
                BoxCollider col = root.AddComponent<BoxCollider>();
                col.isTrigger = false;
                col.center = visual.CollisionBoundsCenter;
                col.size = visual.CollisionBoundsSize;

                Rigidbody rb = root.AddComponent<Rigidbody>();
                rb.isKinematic = true;
                rb.useGravity = false;

                TrafficVehicle v = new TrafficVehicle
                {
                    Root = root,
                    VisualRoot = visual.VisualRoot,
                    Visual = visual,
                    Kind = kind,
                    HalfLength = visual.CollisionBoundsSize.z * 0.5f,
                    IsActive = false,
                    LaneIndex = 0,
                    Direction = 1,
                    SubLane = IsTwoWheeler(kind) ? 1 : 0,
                    IsRushHourSurge = i >= daytimeVehicleCount,
                    DistanceAlongRoute = 0f,
                    CurrentSpeedMs = daytimeSpeedMs,
                    SpeedVariance = ((i * 37) % 100) / 100f,
                    HonkPhase = (i * 1.13f) % 4.2f,
                    BaseVisualY = 0f
                };

                root.SetActive(false);
                _pool.Add(v);
            }
        }

        /// <summary>
        /// Deterministic authentic Hanoi fleet composition across 42 pooled vehicles:
        /// ~35.7% Motorbikes/Shippers (8 Scooters + 7 Grab/ShopeeFood/Xanh SM Shippers),
        /// ~35.7% Hanoi Sedans (15), ~19.0% Hanoi SUVs (8), ~9.5% Transerco Hanoi Buses (4).
        /// Overhead Vành Đai 3 slots (17, 18, 19, 39, 40, 41) are strictly Sedans &amp; SUVs.
        /// </summary>
        private static TrafficVehicleKind GetSlotVehicleKind(int slotIndex)
        {
            switch (slotIndex)
            {
                // --- Daytime Active Pool (0..19 = 20 vehicles) ---
                case 0:  return TrafficVehicleKind.HanoiBus;     // NB Phạm Hùng -> HQV
                case 1:  return TrafficVehicleKind.HanoiBus;     // SB HQV -> Phạm Hùng
                case 2:  return TrafficVehicleKind.HanoiSuv;     // NB
                case 3:  return TrafficVehicleKind.HanoiSedan;   // SB
                case 4:  return TrafficVehicleKind.NpcScooter;   // NB outer
                case 5:  return TrafficVehicleKind.HanoiShipper; // SB outer (Grab)
                case 6:  return TrafficVehicleKind.HanoiSuv;     // SB
                case 7:  return TrafficVehicleKind.HanoiSedan;   // NB
                case 8:  return TrafficVehicleKind.NpcScooter;   // SB outer
                case 9:  return TrafficVehicleKind.HanoiShipper; // NB outer (ShopeeFood)
                case 10: return TrafficVehicleKind.HanoiSedan;   // Mễ Trì / Đình Thôn
                case 11: return TrafficVehicleKind.HanoiSuv;     // Lê Quang Đạo
                case 12: return TrafficVehicleKind.NpcScooter;   // Mễ Trì / Đình Thôn
                case 13: return TrafficVehicleKind.HanoiSedan;   // SB
                case 14: return TrafficVehicleKind.HanoiShipper; // Lê Quang Đạo (Xanh SM)
                case 15: return TrafficVehicleKind.HanoiSedan;   // Mễ Trì / Đình Thôn
                case 16: return TrafficVehicleKind.NpcScooter;   // NB outer
                case 17: return TrafficVehicleKind.HanoiSedan;   // Overhead Vành Đai 3
                case 18: return TrafficVehicleKind.HanoiSuv;     // Overhead Vành Đai 3
                case 19: return TrafficVehicleKind.HanoiSedan;   // Overhead Vành Đai 3

                // --- Rush Hour Surge Pool (20..41 = +22 vehicles -> 42 total) ---
                case 20: return TrafficVehicleKind.HanoiBus;     // SB peak bus
                case 21: return TrafficVehicleKind.HanoiBus;     // NB peak bus
                case 22: return TrafficVehicleKind.HanoiSedan;   // SB
                case 23: return TrafficVehicleKind.NpcScooter;   // SB outer
                case 24: return TrafficVehicleKind.HanoiSuv;     // SB
                case 25: return TrafficVehicleKind.HanoiShipper; // SB outer
                case 26: return TrafficVehicleKind.HanoiSedan;   // NB
                case 27: return TrafficVehicleKind.NpcScooter;   // NB outer
                case 28: return TrafficVehicleKind.HanoiShipper; // SB outer
                case 29: return TrafficVehicleKind.HanoiSuv;     // NB
                case 30: return TrafficVehicleKind.HanoiSedan;   // SB
                case 31: return TrafficVehicleKind.HanoiShipper; // NB outer
                case 32: return TrafficVehicleKind.NpcScooter;   // SB outer
                case 33: return TrafficVehicleKind.HanoiSedan;   // Mễ Trì / Đình Thôn
                case 34: return TrafficVehicleKind.HanoiSuv;     // SB
                case 35: return TrafficVehicleKind.HanoiShipper; // Mễ Trì / Đình Thôn
                case 36: return TrafficVehicleKind.HanoiSedan;   // NB
                case 37: return TrafficVehicleKind.NpcScooter;   // Lê Quang Đạo
                case 38: return TrafficVehicleKind.HanoiSedan;   // SB
                case 39: return TrafficVehicleKind.HanoiSuv;     // Overhead Vành Đai 3
                case 40: return TrafficVehicleKind.HanoiSedan;   // Overhead Vành Đai 3
                case 41: return TrafficVehicleKind.HanoiSedan;   // Overhead Vành Đai 3

                default:
                    int m = slotIndex % 10;
                    if (m == 0) return TrafficVehicleKind.HanoiBus;
                    if (m == 1 || m == 6) return TrafficVehicleKind.HanoiSuv;
                    if (m == 2 || m == 4 || m == 8) return TrafficVehicleKind.HanoiSedan;
                    return (m % 2 == 1) ? TrafficVehicleKind.HanoiShipper : TrafficVehicleKind.NpcScooter;
            }
        }

        private static bool IsTwoWheeler(TrafficVehicleKind kind)
        {
            return kind == TrafficVehicleKind.NpcScooter || kind == TrafficVehicleKind.HanoiShipper;
        }

        private static bool IsOverheadEligible(TrafficVehicleKind kind)
        {
            return kind == TrafficVehicleKind.HanoiSedan || kind == TrafficVehicleKind.HanoiSuv;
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
            int lqdIdx = FindLaneIndex(LaneKind.SecondaryLeQuangDao);
            int meTriIdx = FindLaneIndex(LaneKind.SecondaryMeTriDinhThon);
            bool multiLane = northIdx >= 0 || southIdx >= 0 || overheadIdx >= 0;

            for (int i = 0; i < _pool.Count; i++)
            {
                TrafficVehicle v = _pool[i];
                v.IsRushHourSurge = i >= daytimeVehicleCount;

                if (!multiLane)
                {
                    v.LaneIndex = 0;
                    v.Direction = (i % 2 == 0) ? 1 : -1;
                    v.SubLane = IsTwoWheeler(v.Kind) ? 1 : 0;
                    continue;
                }

                int assignedLane;
                int direction = 1;

                // Overhead Vành Đai 3 expressway: Sedans & SUVs only (slots 17, 18, 19, 39, 40, 41)
                if ((i == 17 || i == 18 || i == 19 || i == 39 || i == 40 || i == 41) &&
                    overheadIdx >= 0 &&
                    IsOverheadEligible(v.Kind))
                {
                    assignedLane = overheadIdx;
                    TrafficLane ovLane = _lanes[overheadIdx];
                    direction = (ovLane.IsBidirectional && (i == 18 || i == 39 || i == 41)) ? -1 : 1;
                }
                // Secondary Đường Lê Quang Đạo (Mỹ Đình): slots 11, 14, 37
                else if ((i == 11 || i == 14 || i == 37) && lqdIdx >= 0 && v.Kind != TrafficVehicleKind.HanoiBus)
                {
                    assignedLane = lqdIdx;
                    direction = (i == 14) ? -1 : 1;
                }
                // Secondary Đường Mễ Trì / Phố Đình Thôn: slots 10, 12, 15, 33, 35
                else if ((i == 10 || i == 12 || i == 15 || i == 33 || i == 35) && meTriIdx >= 0 && v.Kind != TrafficVehicleKind.HanoiBus)
                {
                    assignedLane = meTriIdx;
                    direction = (i == 12 || i == 33) ? -1 : 1;
                }
                else
                {
                    bool preferSouthbound = IsSouthboundSlot(i);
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
                    : (IsTwoWheeler(v.Kind) ? 1 : 0);
            }
        }

        private static bool IsSouthboundSlot(int slotIndex)
        {
            switch (slotIndex)
            {
                case 1:
                case 3:
                case 5:
                case 6:
                case 8:
                case 13:
                case 20:
                case 22:
                case 23:
                case 24:
                case 25:
                case 28:
                case 30:
                case 32:
                case 34:
                case 38:
                    return true;
                default:
                    return slotIndex >= 42 && (slotIndex % 2 == 0);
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
                new Vector3(10.5f, 0f, -75f),
                new Vector3(10.5f, 0f, -15f),
                new Vector3(10.5f, 0f, 118f),
                new Vector3(10.5f, 0f, 245f),
                new Vector3(10.5f, 0f, 360f),
                new Vector3(188f, 0f, 360f)
            };
        }

        private static Vector3[] BuildDefaultSouthboundLane()
        {
            return new[]
            {
                new Vector3(188f, 0f, 370f),
                new Vector3(-10.5f, 0f, 370f),
                new Vector3(-10.5f, 0f, 245f),
                new Vector3(-10.5f, 0f, 118f),
                new Vector3(-10.5f, 0f, -15f),
                new Vector3(-10.5f, 0f, -75f)
            };
        }

        private static Vector3[] BuildDefaultOverheadLane()
        {
            return new[]
            {
                new Vector3(0f, 9.55f, -80f),
                new Vector3(0f, 9.55f, 118f),
                new Vector3(0f, 9.55f, 245f),
                new Vector3(0f, 9.55f, 405f)
            };
        }

        private static Vector3[] BuildDefaultLeQuangDaoLane()
        {
            // Đường Lê Quang Đạo wide 17m boulevard passing Sân Mỹ Đình (stays north of Phú Đô parked scooters)
            return new[]
            {
                new Vector3(-150f, 0f, -54f),
                new Vector3(-150f, 0f, -15f),
                new Vector3(-150f, 0f, 15f),
                new Vector3(-150f, 0f, 86f)
            };
        }

        private static Vector3[] BuildDefaultMeTriDinhThonLane()
        {
            // Đường Mễ Trì / Phố Đình Thôn / Dương Đình Nghệ E-W avenue at Z = -15
            return new[]
            {
                new Vector3(-144f, 0f, -15f),
                new Vector3(-65f, 0f, -15f),
                new Vector3(0f, 0f, -15f),
                new Vector3(84f, 0f, -15f)
            };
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
