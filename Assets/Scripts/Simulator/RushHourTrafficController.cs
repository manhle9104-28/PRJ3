using System.Collections.Generic;
using PRJ3.Player;
using UnityEngine;

namespace PRJ3.Simulator
{
    /// <summary>
    /// Spawns and simulates a lightweight pooled stream of minimalist 3D Hanoi NPC vehicles
    /// (compact sedans & motorbikes with URP Lit materials and physical BoxColliders) driving
    /// along the corridor between Tower 789 (147 Hoàng Quốc Việt) and Đình Thôn.
    /// Daytime: sparse smooth flow (~4 vehicles at ~8 m/s).
    /// Rush hour (17:30–19:00): dense congested Hanoi traffic jam (~14 vehicles crawling at ~1.8–2.5 m/s
    /// with glowing brake lights and rhythmic junction honk flashes) that physically slows players
    /// unless they weave skillfully through gaps!
    /// </summary>
    public class RushHourTrafficController : MonoBehaviour
    {
        public static RushHourTrafficController Instance { get; private set; }

        [Header("Corridor Waypoints (Tower 789 <-> Dinh Thon)")]
        public Transform[] Waypoints;

        [Header("Traffic Density & Speed")]
        [SerializeField] private int daytimeVehicleCount = 4;
        [SerializeField] private int rushHourVehicleCount = 14;
        [SerializeField] private float daytimeSpeedMs = 8.2f;
        [SerializeField] private float rushHourMinSpeedMs = 1.8f;
        [SerializeField] private float rushHourMaxSpeedMs = 2.5f;

        [Header("Lane Layout")]
        [SerializeField] private float innerLaneOffset = 2.15f;
        [SerializeField] private float outerLaneOffset = 4.35f;
        [SerializeField] private float vehicleLengthHeadwaySedan = 6.2f;
        [SerializeField] private float vehicleLengthHeadwayBike = 3.9f;

        public int ActiveVehicleCount { get; private set; }
        public bool IsRushHourActive { get; private set; }
        public float AverageTrafficSpeedKmh { get; private set; }

        private class TrafficVehicle
        {
            public GameObject Root;
            public Transform VisualRoot;
            public bool IsSedan;
            public bool IsActive;
            public int Direction; // +1 forward along route, -1 reverse
            public int SubLane;   // 0 = inner lane (sedans), 1 = outer lane (bikes/mix)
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

        private readonly List<Vector3> _routePoints = new List<Vector3>();
        private readonly List<float> _cumulativeLengths = new List<float>();
        private readonly List<TrafficVehicle> _pool = new List<TrafficVehicle>();
        private readonly List<Material> _createdMaterials = new List<Material>();

        private float _totalRouteLength;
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
        /// Assigns ordered road waypoints between Tower 789 and Đình Thôn and rebuilds the corridor.
        /// </summary>
        public void SetWaypoints(Transform[] waypoints)
        {
            Waypoints = waypoints;
            RebuildRoutePoints();
            if (_initialized)
            {
                RedistributePoolSpacing();
            }
        }

        /// <summary>
        /// Convenience helper to configure a straight or gentle boulevard corridor between two world endpoints.
        /// </summary>
        public void SetRouteEndpoints(Vector3 tower789Pos, Vector3 dinhThonPos)
        {
            Waypoints = null;
            _routePoints.Clear();
            Vector3 mid = Vector3.Lerp(tower789Pos, dinhThonPos, 0.5f);
            _routePoints.Add(tower789Pos);
            _routePoints.Add(mid);
            _routePoints.Add(dinhThonPos);
            ComputeRouteLengths();

            if (_initialized)
            {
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
            RebuildRoutePoints();
            BuildVehiclePool();
            RedistributePoolSpacing();
            _initialized = true;
        }

        private void Update()
        {
            if (!_initialized)
            {
                InitializeIfNeeded();
            }

            if (_totalRouteLength < 5f || _pool.Count == 0)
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

            SyncActivePoolCount(desiredActiveCount);

            Transform playerTransform = GetPlayerTransform();
            Vector3 playerPos = playerTransform != null ? playerTransform.position : new Vector3(99999f, 0f, 99999f);

            int activeCount = 0;
            float speedSum = 0f;

            for (int i = 0; i < _pool.Count; i++)
            {
                TrafficVehicle v = _pool[i];
                if (!v.IsActive)
                {
                    continue;
                }

                activeCount++;

                // Determine base target speed (daytime ~8 m/s vs rush hour crawl ~1.8-2.5 m/s)
                float normalizedT = Mathf.Clamp01(v.DistanceAlongRoute / _totalRouteLength);
                bool inJunctionJamZone = rushHour && normalizedT >= 0.28f && normalizedT <= 0.72f;

                float baseSpeed;
                if (rushHour)
                {
                    baseSpeed = Mathf.Lerp(rushHourMinSpeedMs, rushHourMaxSpeedMs, v.SpeedVariance);
                    if (inJunctionJamZone)
                    {
                        // Authentic stop-and-go Hanoi junction crawl rhythm
                        float stopGoWave = Mathf.Sin(Time.time * 1.15f + v.HonkPhase * 1.7f);
                        float jamFactor = stopGoWave < -0.25f ? 0.35f : 0.78f;
                        baseSpeed *= jamFactor;
                    }
                }
                else
                {
                    baseSpeed = daytimeSpeedMs * Mathf.Lerp(0.88f, 1.12f, v.SpeedVariance);
                }

                // Check headway to vehicles ahead in the same direction & sub-lane
                float desiredHeadway = v.IsSedan ? vehicleLengthHeadwaySedan : vehicleLengthHeadwayBike;
                if (rushHour)
                {
                    desiredHeadway *= 0.76f; // Bumper-to-bumper Hanoi rush hour packing
                }

                float nearestAheadGap = FindNearestSameLaneGap(i);
                bool blockedByTraffic = nearestAheadGap < desiredHeadway * 1.45f;
                if (nearestAheadGap < desiredHeadway)
                {
                    baseSpeed = 0f;
                }
                else if (blockedByTraffic)
                {
                    float slowT = Mathf.InverseLerp(desiredHeadway, desiredHeadway * 1.45f, nearestAheadGap);
                    baseSpeed *= slowT;
                }

                // Politely yield if local player or player's scooter is right in front of this NPC vehicle
                SampleRoutePose(v.DistanceAlongRoute, v.Direction, v.SubLane, out Vector3 currentPos, out Vector3 forwardDir);
                bool blockedByPlayer = IsPlayerDirectlyAhead(currentPos, forwardDir, playerPos, v.IsSedan ? 4.8f : 3.6f);
                if (blockedByPlayer)
                {
                    baseSpeed = 0f;
                }

                float accelRate = baseSpeed < v.CurrentSpeedMs ? 9.5f : 3.8f;
                v.CurrentSpeedMs = Mathf.MoveTowards(v.CurrentSpeedMs, baseSpeed, accelRate * dt);
                speedSum += v.CurrentSpeedMs;

                // Advance along bidirectional route, looping seamlessly around ends
                v.DistanceAlongRoute += v.CurrentSpeedMs * dt * v.Direction;
                if (v.DistanceAlongRoute > _totalRouteLength)
                {
                    v.DistanceAlongRoute -= _totalRouteLength;
                }
                else if (v.DistanceAlongRoute < 0f)
                {
                    v.DistanceAlongRoute += _totalRouteLength;
                }

                SampleRoutePose(v.DistanceAlongRoute, v.Direction, v.SubLane, out Vector3 nextPos, out Vector3 nextForward);
                Quaternion nextRot = nextForward.sqrMagnitude > 0.0001f
                    ? Quaternion.LookRotation(nextForward, Vector3.up)
                    : Quaternion.identity;

                v.Root.transform.SetPositionAndRotation(nextPos, nextRot);

                // Brake light state
                bool braking = blockedByPlayer || blockedByTraffic || (rushHour && v.CurrentSpeedMs < 2.2f);
                if (braking != v.IsBrakingVisual && v.TaillightRenderer != null)
                {
                    v.TaillightRenderer.sharedMaterial = braking ? _taillightBrakeMat : _taillightIdleMat;
                    v.IsBrakingVisual = braking;
                }

                // Rush-hour junction "honk" rhythm: brief headlight double-flash + subtle engine/horn jitter
                bool honking = false;
                if (inJunctionJamZone && v.CurrentSpeedMs < 2.1f)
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

        private void SyncActivePoolCount(int desiredCount)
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

                if (shouldBeActive)
                {
                    // Avoid spawning a newly activated rush-hour car right on top of the player
                    SampleRoutePose(v.DistanceAlongRoute, v.Direction, v.SubLane, out Vector3 spawnPos, out Vector3 fwd);
                    if ((spawnPos - playerPos).sqrMagnitude < 14f * 14f)
                    {
                        v.DistanceAlongRoute = Mathf.Repeat(v.DistanceAlongRoute + _totalRouteLength * 0.42f, _totalRouteLength);
                        SampleRoutePose(v.DistanceAlongRoute, v.Direction, v.SubLane, out spawnPos, out fwd);
                    }

                    Quaternion rot = fwd.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(fwd, Vector3.up) : Quaternion.identity;
                    v.Root.transform.SetPositionAndRotation(spawnPos, rot);
                    v.CurrentSpeedMs = IsRushHourActive ? rushHourMinSpeedMs : daytimeSpeedMs * 0.7f;
                }

                v.IsActive = shouldBeActive;
                v.Root.SetActive(shouldBeActive);
            }
        }

        private float FindNearestSameLaneGap(int vehicleIndex)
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
                if (!other.IsActive || other.Direction != self.Direction || other.SubLane != self.SubLane)
                {
                    continue;
                }

                float delta = self.Direction > 0
                    ? other.DistanceAlongRoute - self.DistanceAlongRoute
                    : self.DistanceAlongRoute - other.DistanceAlongRoute;

                if (delta < 0f)
                {
                    delta += _totalRouteLength;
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

        private void SampleRoutePose(float distance, int direction, int subLane, out Vector3 worldPos, out Vector3 forwardDir)
        {
            float clampedDist = Mathf.Clamp(distance, 0f, _totalRouteLength);
            int segIndex = 0;

            for (int i = 0; i < _cumulativeLengths.Count - 1; i++)
            {
                if (clampedDist <= _cumulativeLengths[i + 1])
                {
                    segIndex = i;
                    break;
                }
                segIndex = i;
            }

            float segStart = _cumulativeLengths[segIndex];
            float segEnd = _cumulativeLengths[segIndex + 1];
            float segLen = Mathf.Max(0.001f, segEnd - segStart);
            float t = Mathf.Clamp01((clampedDist - segStart) / segLen);

            Vector3 a = _routePoints[segIndex];
            Vector3 b = _routePoints[segIndex + 1];
            Vector3 centerPos = Vector3.Lerp(a, b, t);

            Vector3 tangent = (b - a);
            tangent.y = 0f;
            if (tangent.sqrMagnitude < 0.0001f)
            {
                tangent = Vector3.forward;
            }
            tangent.Normalize();

            forwardDir = direction >= 0 ? tangent : -tangent;
            // Right-hand Vietnamese traffic lane shift
            Vector3 rightOfTravel = new Vector3(forwardDir.z, 0f, -forwardDir.x);
            float lateralOffset = subLane == 0 ? innerLaneOffset : outerLaneOffset;
            worldPos = centerPos + rightOfTravel * lateralOffset;
        }

        private void RebuildRoutePoints()
        {
            _routePoints.Clear();

            if (Waypoints != null && Waypoints.Length >= 2)
            {
                for (int i = 0; i < Waypoints.Length; i++)
                {
                    if (Waypoints[i] != null)
                    {
                        _routePoints.Add(Waypoints[i].position);
                    }
                }
            }

            if (_routePoints.Count < 2)
            {
                // Auto-discover Tower 789 <-> Dinh Thon corridor from registered stations
                InteractableStation tower = InteractableStation.FindByType(StationType.Tower789Reception);
                InteractableStation dinhThon = InteractableStation.FindByType(StationType.DinhThonStop);

                if (tower != null && dinhThon != null)
                {
                    Vector3 p0 = tower.InteractionPosition;
                    Vector3 p2 = dinhThon.InteractionPosition;
                    p0.y = 0f;
                    p2.y = 0f;
                    _routePoints.Add(p0);
                    _routePoints.Add(Vector3.Lerp(p0, p2, 0.5f));
                    _routePoints.Add(p2);
                }
                else
                {
                    // Clean default Hanoi boulevard fallback if scene waypoints aren't wired yet
                    _routePoints.Add(new Vector3(0f, 0f, -60f));
                    _routePoints.Add(new Vector3(0f, 0f, 0f));
                    _routePoints.Add(new Vector3(0f, 0f, 90f));
                }
            }

            ComputeRouteLengths();
        }

        private void ComputeRouteLengths()
        {
            _cumulativeLengths.Clear();
            _cumulativeLengths.Add(0f);
            float total = 0f;

            for (int i = 1; i < _routePoints.Count; i++)
            {
                total += Vector3.Distance(_routePoints[i - 1], _routePoints[i]);
                _cumulativeLengths.Add(total);
            }

            _totalRouteLength = total;
        }

        private void BuildVehiclePool()
        {
            int poolSize = Mathf.Max(daytimeVehicleCount, rushHourVehicleCount);
            if (poolSize <= 0)
            {
                return;
            }

            for (int i = 0; i < poolSize; i++)
            {
                // Mix of ~42% compact Hanoi sedans & ~58% motorbikes (iconic Hanoi street ratio!)
                bool isSedan = (i % 5 == 0) || (i % 5 == 2);
                int direction = (i % 2 == 0) ? 1 : -1;
                int subLane = isSedan ? 0 : (i % 3 == 1 ? 0 : 1);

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
                    Direction = direction,
                    SubLane = subLane,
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

        private void RedistributePoolSpacing()
        {
            if (_pool.Count == 0 || _totalRouteLength < 1f)
            {
                return;
            }

            // Evenly stagger vehicles within each (direction, subLane) group along the corridor
            int[,] groupCounts = new int[2, 2];
            for (int i = 0; i < _pool.Count; i++)
            {
                int dIdx = _pool[i].Direction > 0 ? 0 : 1;
                int lIdx = _pool[i].SubLane;
                groupCounts[dIdx, lIdx]++;
            }

            int[,] groupSeen = new int[2, 2];
            for (int i = 0; i < _pool.Count; i++)
            {
                TrafficVehicle v = _pool[i];
                int dIdx = v.Direction > 0 ? 0 : 1;
                int lIdx = v.SubLane;
                int totalInLane = Mathf.Max(1, groupCounts[dIdx, lIdx]);
                int slot = groupSeen[dIdx, lIdx]++;

                float offsetFrac = (slot + 0.25f * lIdx + 0.15f * dIdx) / totalInLane;
                v.DistanceAlongRoute = Mathf.Repeat(offsetFrac, 1f) * _totalRouteLength;
            }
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
