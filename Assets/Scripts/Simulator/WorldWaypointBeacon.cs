using System.Collections.Generic;
using PRJ3.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace PRJ3.Simulator
{
    /// <summary>
    /// Tracks <see cref="GoldmoonGameState.GetPrimaryObjectiveStation"/> and positions a clean
    /// translucent vertical light pillar + bobbing rotating diamond marker over the current
    /// objective station in Hanoi (Đình Thôn, Tòa nhà 789, Điểm hẹn khách, Màn LED cần nghiệm thu, Nhà).
    /// Exposes <see cref="DistanceToObjectiveMeters"/> and <see cref="ObjectiveLabel"/> for <c>SimulatorHudOverlay</c>.
    /// Uses URP Lit materials only (zero pink shaders).
    /// </summary>
    public class WorldWaypointBeacon : MonoBehaviour
    {
        public static WorldWaypointBeacon Instance { get; private set; }

        [Header("Beacon Dimensions")]
        [SerializeField] private float outdoorPillarHeight = 32f;
        [SerializeField] private float indoorPillarHeight = 3.1f;
        [SerializeField] private float outdoorDiamondHeight = 4.2f;
        [SerializeField] private float indoorDiamondHeight = 2.15f;
        [SerializeField] private float diamondBobAmplitude = 0.28f;
        [SerializeField] private float diamondBobSpeed = 2.6f;
        [SerializeField] private float diamondSpinSpeed = 72f;

        public float DistanceToObjectiveMeters { get; private set; }
        public string ObjectiveLabel { get; private set; } = string.Empty;
        public StationType CurrentTargetStationType { get; private set; }
        public InteractableStation CurrentTargetStation { get; private set; }
        public bool HasActiveTarget { get; private set; }

        private GameObject _beaconVisualRoot;
        private Transform _pillarTransform;
        private Transform _haloTransform;
        private Transform _diamondTransform;

        private Material _pillarMat;
        private Material _haloMat;
        private Material _diamondMat;

        private Color _currentAccentColor = new Color(1.0f, 0.76f, 0.20f, 1f);
        private float _nextTargetRefreshTime;

        private static readonly int BaseColorProp = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorProp = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorProp = Shader.PropertyToID("_EmissionColor");
        private static readonly int SmoothnessProp = Shader.PropertyToID("_Smoothness");
        private static readonly int SurfaceProp = Shader.PropertyToID("_Surface");
        private static readonly int BlendProp = Shader.PropertyToID("_Blend");
        private static readonly int SrcBlendProp = Shader.PropertyToID("_SrcBlend");
        private static readonly int DstBlendProp = Shader.PropertyToID("_DstBlend");
        private static readonly int ZWriteProp = Shader.PropertyToID("_ZWrite");

        private static readonly Color GoldmoonAccent = new Color(1.00f, 0.75f, 0.18f, 1f);
        private static readonly Color HomeLinhAccent = new Color(0.22f, 0.86f, 0.72f, 1f);
        private static readonly Color TowerAccessAccent = new Color(0.26f, 0.68f, 1.00f, 1f);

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
            EnsureVisualsBuilt();
        }

        private void OnEnable()
        {
            if (GoldmoonGameState.Instance != null)
            {
                GoldmoonGameState.Instance.StateChanged += OnGameStateChanged;
            }
        }

        private void OnDisable()
        {
            if (GoldmoonGameState.Instance != null)
            {
                GoldmoonGameState.Instance.StateChanged -= OnGameStateChanged;
            }
        }

        private void OnDestroy()
        {
            if (_pillarMat != null) Destroy(_pillarMat);
            if (_haloMat != null) Destroy(_haloMat);
            if (_diamondMat != null) Destroy(_diamondMat);

            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void OnGameStateChanged()
        {
            _nextTargetRefreshTime = 0f;
        }

        private void Update()
        {
            EnsureVisualsBuilt();

            if (Time.time >= _nextTargetRefreshTime || CurrentTargetStation == null)
            {
                _nextTargetRefreshTime = Time.time + 0.35f;
                RefreshObjectiveTarget();
            }

            if (!HasActiveTarget || CurrentTargetStation == null)
            {
                DistanceToObjectiveMeters = 0f;
                if (_beaconVisualRoot != null && _beaconVisualRoot.activeSelf)
                {
                    _beaconVisualRoot.SetActive(false);
                }
                return;
            }

            Vector3 targetPos = CurrentTargetStation.InteractionPosition;
            Vector3 playerPos = GetPlayerPosition();
            Vector3 delta = targetPos - playerPos;
            DistanceToObjectiveMeters = delta.magnitude;

            // Hide beacon beam while taking an LED photo OR once the player walks right up to the station
            // (so indoor beacons never float in front of the bathroom mirror, kitchen stove, or laptop desk!)
            bool isOutdoor = IsOutdoorLandmark(CurrentTargetStationType);
            bool photoModeActive = LedPhotoCaptureController.Instance != null &&
                                   LedPhotoCaptureController.Instance.IsCameraModeActive;
            float hideDist = isOutdoor ? 2.5f : 3.6f;
            bool shouldShowVisuals = !photoModeActive && DistanceToObjectiveMeters >= hideDist;

            if (_beaconVisualRoot != null && _beaconVisualRoot.activeSelf != shouldShowVisuals)
            {
                _beaconVisualRoot.SetActive(shouldShowVisuals);
            }

            if (!shouldShowVisuals)
            {
                return;
            }

            transform.position = targetPos;

            float pillarHeight = isOutdoor ? outdoorPillarHeight : indoorPillarHeight;
            float pillarRadius = isOutdoor ? 0.55f : 0.24f;
            float diamondBaseY = isOutdoor ? outdoorDiamondHeight : indoorDiamondHeight;

            float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * 3.2f);

            // Tall translucent vertical pillar (fades slightly when player stands right inside it)
            if (_pillarTransform != null)
            {
                float proximityScale = Mathf.Clamp01(Mathf.InverseLerp(1.2f, 4.5f, DistanceToObjectiveMeters));
                float width = Mathf.Lerp(pillarRadius * 0.35f, pillarRadius, proximityScale) * (0.94f + 0.06f * pulse);
                _pillarTransform.localPosition = new Vector3(0f, pillarHeight * 0.5f, 0f);
                _pillarTransform.localScale = new Vector3(width, pillarHeight * 0.5f, width);
            }

            // Ground halo pulse ring
            if (_haloTransform != null)
            {
                float haloSize = (isOutdoor ? 2.4f : 1.15f) * (0.90f + 0.14f * pulse);
                _haloTransform.localPosition = new Vector3(0f, 0.05f, 0f);
                _haloTransform.localScale = new Vector3(haloSize, 0.015f, haloSize);
            }

            // Bobbing & rotating diamond marker
            if (_diamondTransform != null)
            {
                float bob = Mathf.Sin(Time.time * diamondBobSpeed) * diamondBobAmplitude;
                _diamondTransform.localPosition = new Vector3(0f, diamondBaseY + bob, 0f);
                float diamondScale = isOutdoor ? 0.68f : 0.34f;
                _diamondTransform.localScale = Vector3.one * diamondScale;
                _diamondTransform.localRotation = Quaternion.Euler(45f, Time.time * diamondSpinSpeed, 45f);
            }

            // Subtle emissive pulse
            if (_diamondMat != null && _diamondMat.HasProperty(EmissionColorProp))
            {
                _diamondMat.SetColor(EmissionColorProp, _currentAccentColor * (2.0f * pulse));
            }
        }

        private void RefreshObjectiveTarget()
        {
            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (state == null)
            {
                HasActiveTarget = false;
                CurrentTargetStation = null;
                ObjectiveLabel = string.Empty;
                return;
            }

            // Ensure event subscription if GoldmoonGameState initialized after OnEnable
            state.StateChanged -= OnGameStateChanged;
            state.StateChanged += OnGameStateChanged;

            if (state.IsMonthEnded)
            {
                HasActiveTarget = false;
                CurrentTargetStation = null;
                ObjectiveLabel = "Kết thúc tháng";
                return;
            }

            StationType desiredType = state.GetPrimaryObjectiveStation();
            StationType routedType = ApplyFloorRouting(desiredType, state);
            CurrentTargetStationType = routedType;

            InteractableStation resolved = FindBestStationForObjective(routedType, state);
            if (resolved == null && routedType != desiredType)
            {
                resolved = FindBestStationForObjective(desiredType, state);
                if (resolved != null)
                {
                    CurrentTargetStationType = desiredType;
                }
            }

            CurrentTargetStation = resolved;
            HasActiveTarget = resolved != null;
            ObjectiveLabel = BuildObjectiveLabel(CurrentTargetStationType, resolved, state);

            ApplyAccentColor(GetAccentForStation(CurrentTargetStationType));
        }

        private static StationType ApplyFloorRouting(StationType primaryType, GoldmoonGameState state)
        {
            bool targetIsFloor18 = IsFloor18Station(primaryType);

            if (targetIsFloor18 && !state.IsOnFloor18)
            {
                return state.HasFloor18Card
                    ? StationType.ElevatorGroundTo18
                    : StationType.Tower789Reception;
            }

            if (!targetIsFloor18 && state.IsOnFloor18)
            {
                return StationType.Elevator18ToGround;
            }

            return primaryType;
        }

        private InteractableStation FindBestStationForObjective(StationType type, GoldmoonGameState state)
        {
            List<InteractableStation> all = InteractableStation.All;
            Vector3 playerPos = GetPlayerPosition();

            InteractableStation best = null;
            float bestDistSq = float.MaxValue;

            // Special priority: when objective is LedBillboard, point to the exact LED screen needing acceptance photo!
            if (type == StationType.LedBillboard && state != null)
            {
                for (int i = 0; i < all.Count; i++)
                {
                    InteractableStation s = all[i];
                    if (s == null || !s.isActiveAndEnabled || s.StationType != StationType.LedBillboard)
                    {
                        continue;
                    }

                    if (state.GetPendingPhotoTaskForScreen(s.LedScreenId) != null)
                    {
                        float dSq = (s.InteractionPosition - playerPos).sqrMagnitude;
                        if (dSq < bestDistSq)
                        {
                            bestDistSq = dSq;
                            best = s;
                        }
                    }
                }

                if (best != null)
                {
                    return best;
                }
            }

            for (int i = 0; i < all.Count; i++)
            {
                InteractableStation s = all[i];
                if (s == null || !s.isActiveAndEnabled || s.StationType != type)
                {
                    continue;
                }

                float dSq = (s.InteractionPosition - playerPos).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = s;
                }
            }

            return best;
        }

        private static string BuildObjectiveLabel(StationType type, InteractableStation station, GoldmoonGameState state)
        {
            switch (type)
            {
                case StationType.KitchenStove:
                    return (state.Today != null && !state.Today.AteMorningSausage && state.TimeOfDayHours < 12f)
                        ? "Nhà — Bếp (Xúc xích sáng)"
                        : "Nhà — Bếp (Nấu cơm tối)";
                case StationType.BathroomSink:
                    return (state.Today != null && !state.Today.BrushedAndWashed && state.TimeOfDayHours < 12f)
                        ? "Nhà — Phòng tắm (Đánh răng)"
                        : "Nhà — Phòng tắm (Tắm tối)";
                case StationType.DiningTable:
                    return state.IsLunchBreak ? "Nghỉ trưa" : "Nhà — Bàn ăn tối";
                case StationType.DishSink:
                    return "Nhà — Rửa bát";
                case StationType.Bed:
                    return "Nhà — Đi ngủ";
                case StationType.DinhThonStop:
                    return (state.Today != null && !state.Today.DroppedLinhAtDinhThon)
                        ? "Đình Thôn (Đưa Linh đi làm)"
                        : "Đình Thôn (Đón Linh về)";
                case StationType.Tower789Reception:
                    return state.HasFloor18Card
                        ? "Tòa nhà 789 — Trả thẻ lấy CCCD"
                        : "Tòa nhà 789 — Lễ tân đổi CCCD";
                case StationType.ElevatorGroundTo18:
                    return "Tòa nhà 789 — Thang máy lên T18";
                case StationType.Elevator18ToGround:
                    return "Tầng 18 — Thang máy xuống T1";
                case StationType.FingerprintScanner:
                    return (state.Today != null && !state.Today.CheckedInFingerprint)
                        ? "Goldmoon T18 — Chấm công sáng"
                        : "Goldmoon T18 — Chấm công tan làm";
                case StationType.GoldmoonLaptopDesk:
                    return "Goldmoon T18 — Bàn Laptop Sale";
                case StationType.ClientMeetingCafe:
                    return "Điểm hẹn khách hàng";
                case StationType.LedBillboard:
                    if (station != null)
                    {
                        return $"Màn LED — {InteractableStation.GetShortLedName(station.LedScreenId)}";
                    }
                    return "Màn LED cần nghiệm thu";
                default:
                    return station != null ? station.DisplayTitle : type.ToString();
            }
        }

        private static bool IsFloor18Station(StationType type)
        {
            return type == StationType.Elevator18ToGround ||
                   type == StationType.FingerprintScanner ||
                   type == StationType.GoldmoonLaptopDesk;
        }

        private static bool IsOutdoorLandmark(StationType type)
        {
            return type == StationType.DinhThonStop ||
                   type == StationType.ClientMeetingCafe ||
                   type == StationType.LedBillboard ||
                   type == StationType.Tower789Reception;
        }

        private static Color GetAccentForStation(StationType type)
        {
            switch (type)
            {
                case StationType.GoldmoonLaptopDesk:
                case StationType.ClientMeetingCafe:
                case StationType.LedBillboard:
                case StationType.FingerprintScanner:
                    return GoldmoonAccent;
                case StationType.Tower789Reception:
                case StationType.ElevatorGroundTo18:
                case StationType.Elevator18ToGround:
                    return TowerAccessAccent;
                default:
                    return HomeLinhAccent;
            }
        }

        private void ApplyAccentColor(Color accent)
        {
            _currentAccentColor = accent;

            if (_pillarMat != null)
            {
                Color translucent = new Color(accent.r, accent.g, accent.b, 0.24f);
                if (_pillarMat.HasProperty(BaseColorProp)) _pillarMat.SetColor(BaseColorProp, translucent);
                if (_pillarMat.HasProperty(ColorProp)) _pillarMat.SetColor(ColorProp, translucent);
                if (_pillarMat.HasProperty(EmissionColorProp)) _pillarMat.SetColor(EmissionColorProp, accent * 1.15f);
            }

            if (_haloMat != null)
            {
                Color haloCol = new Color(accent.r, accent.g, accent.b, 0.36f);
                if (_haloMat.HasProperty(BaseColorProp)) _haloMat.SetColor(BaseColorProp, haloCol);
                if (_haloMat.HasProperty(ColorProp)) _haloMat.SetColor(ColorProp, haloCol);
                if (_haloMat.HasProperty(EmissionColorProp)) _haloMat.SetColor(EmissionColorProp, accent * 1.35f);
            }

            if (_diamondMat != null)
            {
                if (_diamondMat.HasProperty(BaseColorProp)) _diamondMat.SetColor(BaseColorProp, accent);
                if (_diamondMat.HasProperty(ColorProp)) _diamondMat.SetColor(ColorProp, accent);
                if (_diamondMat.HasProperty(EmissionColorProp)) _diamondMat.SetColor(EmissionColorProp, accent * 2.0f);
            }
        }

        private void EnsureVisualsBuilt()
        {
            if (_beaconVisualRoot != null)
            {
                return;
            }

            _beaconVisualRoot = new GameObject("WaypointBeaconVisuals");
            _beaconVisualRoot.transform.SetParent(transform, false);

            _pillarMat = CreateTransparentLitMaterial("WaypointPillarMat", new Color(1f, 0.76f, 0.18f, 0.24f), GoldmoonAccent * 1.15f);
            _haloMat = CreateTransparentLitMaterial("WaypointHaloMat", new Color(1f, 0.76f, 0.18f, 0.36f), GoldmoonAccent * 1.35f);
            _diamondMat = CreateEmissiveOpaqueLitMaterial("WaypointDiamondMat", GoldmoonAccent, GoldmoonAccent * 2.0f);

            // Tall translucent light pillar
            GameObject pillar = CreateVisualPrimitive(PrimitiveType.Cylinder, "LightPillar", _beaconVisualRoot.transform, _pillarMat);
            _pillarTransform = pillar.transform;

            // Ground halo ring disc
            GameObject halo = CreateVisualPrimitive(PrimitiveType.Cylinder, "GroundHalo", _beaconVisualRoot.transform, _haloMat);
            _haloTransform = halo.transform;

            // Bobbing rotating diamond marker
            GameObject diamond = CreateVisualPrimitive(PrimitiveType.Cube, "DiamondMarker", _beaconVisualRoot.transform, _diamondMat);
            _diamondTransform = diamond.transform;

            _beaconVisualRoot.SetActive(false);
        }

        private static GameObject CreateVisualPrimitive(PrimitiveType type, string partName, Transform parent, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = partName;
            go.transform.SetParent(parent, false);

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

            Renderer r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }

            return go;
        }

        private static Material CreateTransparentLitMaterial(string matName, Color rgba, Color emission)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = new Material(shader) { name = matName };

            if (mat.HasProperty(BaseColorProp)) mat.SetColor(BaseColorProp, rgba);
            if (mat.HasProperty(ColorProp)) mat.SetColor(ColorProp, rgba);
            if (mat.HasProperty(SmoothnessProp)) mat.SetFloat(SmoothnessProp, 0.2f);

            // Configure URP Lit transparency cleanly without pink shaders
            if (mat.HasProperty(SurfaceProp)) mat.SetFloat(SurfaceProp, 1f); // Transparent
            if (mat.HasProperty(BlendProp)) mat.SetFloat(BlendProp, 0f);     // Alpha
            if (mat.HasProperty(SrcBlendProp)) mat.SetFloat(SrcBlendProp, (float)BlendMode.SrcAlpha);
            if (mat.HasProperty(DstBlendProp)) mat.SetFloat(DstBlendProp, (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty(ZWriteProp)) mat.SetFloat(ZWriteProp, 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = (int)RenderQueue.Transparent;

            if (mat.HasProperty(EmissionColorProp))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor(EmissionColorProp, emission);
            }

            return mat;
        }

        private static Material CreateEmissiveOpaqueLitMaterial(string matName, Color baseColor, Color emission)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = new Material(shader) { name = matName };

            if (mat.HasProperty(BaseColorProp)) mat.SetColor(BaseColorProp, baseColor);
            if (mat.HasProperty(ColorProp)) mat.SetColor(ColorProp, baseColor);
            if (mat.HasProperty(SmoothnessProp)) mat.SetFloat(SmoothnessProp, 0.72f);

            if (mat.HasProperty(EmissionColorProp))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor(EmissionColorProp, emission);
            }

            return mat;
        }

        private static Vector3 GetPlayerPosition()
        {
            if (NetworkPlayerController.LocalInstance != null)
            {
                return NetworkPlayerController.LocalInstance.transform.position;
            }

            Camera cam = Camera.main;
            return cam != null ? cam.transform.position : Vector3.zero;
        }
    }
}
