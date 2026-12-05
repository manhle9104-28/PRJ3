using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PRJ3.Simulator
{
    /// <summary>
    /// Smoothly drives West Hanoi atmospheric lighting, directional sun/moon trajectory,
    /// procedural skybox tint/exposure, exponential-squared horizon fog, and night-time
    /// streetlamp + scooter headlight intensity from <see cref="GoldmoonGameState.TimeOfDayHours"/>.
    /// Safe against mutating persistent skybox material assets on disk (uses a runtime clone).
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class HanoiTimeOfDayLighting : MonoBehaviour
    {
        private static HanoiTimeOfDayLighting _instance;
        private static bool _isQuitting;

        private static readonly List<Light> RegisteredStreetLamps = new List<Light>();
        private static readonly List<Light> RegisteredHeadlights = new List<Light>();

        public static HanoiTimeOfDayLighting Instance
        {
            get
            {
                if (_isQuitting)
                {
                    return null;
                }

                if (_instance == null)
                {
                    _instance = FindFirstObjectByType<HanoiTimeOfDayLighting>();
                }

                return _instance;
            }
        }

        [Header("Atmosphere Settings")]
        [SerializeField] private Light sunLight;
        [SerializeField] private float baseFogDensity = 0.0014f;
        [SerializeField] private bool createNightStreetPoolLights = true;
        [SerializeField] private float lightDiscoveryInterval = 2.5f;

        /// <summary>Latest time-of-day hour (0..24) applied to scene lighting.</summary>
        public float CurrentTimeOfDayHours { get; private set; } = 7.0f;

        /// <summary>0 during daylight, ramps smoothly to 1 across 18:15..19:30 into deep Hanoi night.</summary>
        public float NightFactor { get; private set; }

        /// <summary>0 outside golden hour, peaks at 1 during the 17:30..18:45 Hanoi Rush Hour sunset.</summary>
        public float SunsetFactor { get; private set; }

        /// <summary>True when dusk/night streetlamps and scooter headlight boosts are engaged.</summary>
        public bool AreNightLightsActive => NightFactor >= 0.30f;

        /// <summary>Localized Vietnamese label describing the active time-of-day phase.</summary>
        public string CurrentAtmospherePhase { get; private set; } = "Sáng sớm Hà Nội";

        private Material _originalSkybox;
        private Material _runtimeSkybox;
        private bool _ownsRuntimeSkybox;

        private GameObject _starDomeRoot;
        private Mesh _starDomeMesh;
        private Material _starDomeMaterial;

        private readonly Dictionary<Light, float> _lampBaseIntensity = new Dictionary<Light, float>();
        private readonly Dictionary<Light, float> _headlightBaseIntensity = new Dictionary<Light, float>();
        private readonly Dictionary<Light, float> _headlightBaseRange = new Dictionary<Light, float>();
        private readonly List<Light> _discoveredStreetLamps = new List<Light>();
        private readonly List<Light> _discoveredHeadlights = new List<Light>();
        private readonly List<Light> _nightPoolLights = new List<Light>();

        private float _nextLightDiscoveryTime;
        private float _lastAppliedHours = -1f;
        private bool _wasNightMode;

        private static readonly int SunSizeProp = Shader.PropertyToID("_SunSize");
        private static readonly int AtmosphereThicknessProp = Shader.PropertyToID("_AtmosphereThickness");
        private static readonly int SkyTintProp = Shader.PropertyToID("_SkyTint");
        private static readonly int GroundColorProp = Shader.PropertyToID("_GroundColor");
        private static readonly int ExposureProp = Shader.PropertyToID("_Exposure");
        private static readonly int BaseColorProp = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorProp = Shader.PropertyToID("_Color");

        private struct AtmosphereKeyframe
        {
            public float Hour;
            public float SunElevation;
            public float SunAzimuth;
            public Color LightColor;
            public float LightIntensity;
            public float ShadowStrength;
            public Color SkyTint;
            public Color SkyGround;
            public float AtmosphereThickness;
            public float SkyExposure;
            public float SunSize;
            public Color FogColor;
            public float FogDensityMultiplier;
            public Color AmbientSky;
            public Color AmbientEquator;
            public Color AmbientGround;
            public float NightFactor;
        }

        private static readonly AtmosphereKeyframe[] Keyframes =
        {
            // 00:00 — True deep starry Hanoi night (19:45–05:30) + crisp silver-blue moonlight
            new AtmosphereKeyframe
            {
                Hour = 0.0f,
                SunElevation = 38f,
                SunAzimuth = -44f,
                LightColor = new Color(0.44f, 0.56f, 0.88f, 1f),
                LightIntensity = 0.30f,
                ShadowStrength = 0.32f,
                SkyTint = new Color(0.03f, 0.06f, 0.17f, 1f),
                SkyGround = new Color(0.02f, 0.03f, 0.07f, 1f),
                AtmosphereThickness = 0.28f,
                SkyExposure = 0.30f,
                SunSize = 0.014f,
                FogColor = new Color(0.05f, 0.08f, 0.17f, 1f),
                FogDensityMultiplier = 1.06f,
                AmbientSky = new Color(0.11f, 0.15f, 0.30f, 1f),
                AmbientEquator = new Color(0.15f, 0.17f, 0.28f, 1f),
                AmbientGround = new Color(0.07f, 0.08f, 0.13f, 1f),
                NightFactor = 1.0f
            },
            // 05:30 — End of true Hanoi night, pre-dawn indigo glow
            new AtmosphereKeyframe
            {
                Hour = 5.5f,
                SunElevation = 26f,
                SunAzimuth = -56f,
                LightColor = new Color(0.48f, 0.58f, 0.88f, 1f),
                LightIntensity = 0.34f,
                ShadowStrength = 0.34f,
                SkyTint = new Color(0.06f, 0.10f, 0.24f, 1f),
                SkyGround = new Color(0.04f, 0.05f, 0.10f, 1f),
                AtmosphereThickness = 0.42f,
                SkyExposure = 0.40f,
                SunSize = 0.018f,
                FogColor = new Color(0.10f, 0.14f, 0.25f, 1f),
                FogDensityMultiplier = 1.08f,
                AmbientSky = new Color(0.16f, 0.21f, 0.38f, 1f),
                AmbientEquator = new Color(0.22f, 0.23f, 0.34f, 1f),
                AmbientGround = new Color(0.10f, 0.11f, 0.16f, 1f),
                NightFactor = 0.92f
            },
            // 06:00 — Hanoi Dawn begins (06:00–07:30): warm peach-gold Eastern sunrise
            new AtmosphereKeyframe
            {
                Hour = 6.0f,
                SunElevation = 10f,
                SunAzimuth = -70f,
                LightColor = new Color(1.00f, 0.76f, 0.52f, 1f),
                LightIntensity = 0.70f,
                ShadowStrength = 0.48f,
                SkyTint = new Color(0.58f, 0.67f, 0.86f, 1f),
                SkyGround = new Color(0.52f, 0.45f, 0.40f, 1f),
                AtmosphereThickness = 1.22f,
                SkyExposure = 0.96f,
                SunSize = 0.048f,
                FogColor = new Color(0.88f, 0.78f, 0.70f, 1f),
                FogDensityMultiplier = 1.12f,
                AmbientSky = new Color(0.58f, 0.66f, 0.84f, 1f),
                AmbientEquator = new Color(0.86f, 0.69f, 0.58f, 1f),
                AmbientGround = new Color(0.36f, 0.33f, 0.30f, 1f),
                NightFactor = 0.28f
            },
            // 07:30 — Crisp bright Hanoi morning sun, fresh cyan-gold skyline
            new AtmosphereKeyframe
            {
                Hour = 7.5f,
                SunElevation = 25f,
                SunAzimuth = -54f,
                LightColor = new Color(1.00f, 0.92f, 0.78f, 1f),
                LightIntensity = 1.12f,
                ShadowStrength = 0.58f,
                SkyTint = new Color(0.46f, 0.75f, 0.97f, 1f),
                SkyGround = new Color(0.80f, 0.76f, 0.69f, 1f),
                AtmosphereThickness = 0.88f,
                SkyExposure = 1.16f,
                SunSize = 0.042f,
                FogColor = new Color(0.84f, 0.91f, 0.95f, 1f),
                FogDensityMultiplier = 0.96f,
                AmbientSky = new Color(0.72f, 0.85f, 0.98f, 1f),
                AmbientEquator = new Color(0.91f, 0.86f, 0.78f, 1f),
                AmbientGround = new Color(0.50f, 0.48f, 0.44f, 1f),
                NightFactor = 0.0f
            },
            // 12:00 — Bright Hanoi midday sun (elevation ~68°), crisp clear sky
            new AtmosphereKeyframe
            {
                Hour = 12.0f,
                SunElevation = 68f,
                SunAzimuth = -16f,
                LightColor = new Color(1.00f, 0.98f, 0.93f, 1f),
                LightIntensity = 1.28f,
                ShadowStrength = 0.62f,
                SkyTint = new Color(0.42f, 0.72f, 0.99f, 1f),
                SkyGround = new Color(0.84f, 0.82f, 0.78f, 1f),
                AtmosphereThickness = 0.72f,
                SkyExposure = 1.20f,
                SunSize = 0.038f,
                FogColor = new Color(0.80f, 0.89f, 0.98f, 1f),
                FogDensityMultiplier = 0.84f,
                AmbientSky = new Color(0.78f, 0.89f, 1.00f, 1f),
                AmbientEquator = new Color(0.91f, 0.88f, 0.84f, 1f),
                AmbientGround = new Color(0.56f, 0.54f, 0.50f, 1f),
                NightFactor = 0.0f
            },
            // 15:30 — Warm afternoon
            new AtmosphereKeyframe
            {
                Hour = 15.5f,
                SunElevation = 40f,
                SunAzimuth = 38f,
                LightColor = new Color(1.00f, 0.94f, 0.82f, 1f),
                LightIntensity = 1.15f,
                ShadowStrength = 0.58f,
                SkyTint = new Color(0.49f, 0.71f, 0.94f, 1f),
                SkyGround = new Color(0.80f, 0.75f, 0.68f, 1f),
                AtmosphereThickness = 0.88f,
                SkyExposure = 1.14f,
                SunSize = 0.042f,
                FogColor = new Color(0.86f, 0.87f, 0.90f, 1f),
                FogDensityMultiplier = 0.94f,
                AmbientSky = new Color(0.74f, 0.83f, 0.95f, 1f),
                AmbientEquator = new Color(0.90f, 0.82f, 0.72f, 1f),
                AmbientGround = new Color(0.52f, 0.48f, 0.44f, 1f),
                NightFactor = 0.0f
            },
            // 17:15 — Golden Sunset begins (17:15–18:45): warm amber across Landmark 72 & Ring Road 3
            new AtmosphereKeyframe
            {
                Hour = 17.25f,
                SunElevation = 16f,
                SunAzimuth = 62f,
                LightColor = new Color(1.00f, 0.70f, 0.38f, 1f),
                LightIntensity = 1.05f,
                ShadowStrength = 0.55f,
                SkyTint = new Color(0.80f, 0.57f, 0.47f, 1f),
                SkyGround = new Color(0.58f, 0.41f, 0.33f, 1f),
                AtmosphereThickness = 1.50f,
                SkyExposure = 1.05f,
                SunSize = 0.055f,
                FogColor = new Color(0.94f, 0.68f, 0.48f, 1f),
                FogDensityMultiplier = 1.10f,
                AmbientSky = new Color(0.67f, 0.56f, 0.63f, 1f),
                AmbientEquator = new Color(0.96f, 0.64f, 0.42f, 1f),
                AmbientGround = new Color(0.41f, 0.32f, 0.28f, 1f),
                NightFactor = 0.08f
            },
            // 18:15 — Peak rich amber-coral Hanoi Sunset
            new AtmosphereKeyframe
            {
                Hour = 18.25f,
                SunElevation = 7.0f,
                SunAzimuth = 72f,
                LightColor = new Color(1.00f, 0.47f, 0.24f, 1f),
                LightIntensity = 0.76f,
                ShadowStrength = 0.46f,
                SkyTint = new Color(0.60f, 0.35f, 0.44f, 1f),
                SkyGround = new Color(0.34f, 0.22f, 0.22f, 1f),
                AtmosphereThickness = 1.84f,
                SkyExposure = 0.85f,
                SunSize = 0.062f,
                FogColor = new Color(0.76f, 0.43f, 0.36f, 1f),
                FogDensityMultiplier = 1.18f,
                AmbientSky = new Color(0.46f, 0.35f, 0.53f, 1f),
                AmbientEquator = new Color(0.86f, 0.46f, 0.33f, 1f),
                AmbientGround = new Color(0.27f, 0.21f, 0.21f, 1f),
                NightFactor = 0.40f
            },
            // 18:45 — Twilight begins (18:45–19:45): deep violet-coral dusk, streetlamps warming up
            new AtmosphereKeyframe
            {
                Hour = 18.75f,
                SunElevation = 3.8f,
                SunAzimuth = 78f,
                LightColor = new Color(0.80f, 0.38f, 0.30f, 1f),
                LightIntensity = 0.44f,
                ShadowStrength = 0.38f,
                SkyTint = new Color(0.24f, 0.22f, 0.42f, 1f),
                SkyGround = new Color(0.14f, 0.12f, 0.19f, 1f),
                AtmosphereThickness = 1.28f,
                SkyExposure = 0.60f,
                SunSize = 0.040f,
                FogColor = new Color(0.32f, 0.25f, 0.38f, 1f),
                FogDensityMultiplier = 1.14f,
                AmbientSky = new Color(0.24f, 0.25f, 0.45f, 1f),
                AmbientEquator = new Color(0.44f, 0.30f, 0.37f, 1f),
                AmbientGround = new Color(0.15f, 0.14f, 0.19f, 1f),
                NightFactor = 0.72f
            },
            // 19:45 — True Hanoi Night (19:45–05:30): starry sky, glowing streetlamps, building accents & headlights
            new AtmosphereKeyframe
            {
                Hour = 19.75f,
                SunElevation = 38f,
                SunAzimuth = -44f,
                LightColor = new Color(0.44f, 0.56f, 0.88f, 1f),
                LightIntensity = 0.30f,
                ShadowStrength = 0.32f,
                SkyTint = new Color(0.03f, 0.06f, 0.17f, 1f),
                SkyGround = new Color(0.02f, 0.03f, 0.07f, 1f),
                AtmosphereThickness = 0.28f,
                SkyExposure = 0.30f,
                SunSize = 0.014f,
                FogColor = new Color(0.05f, 0.08f, 0.17f, 1f),
                FogDensityMultiplier = 1.06f,
                AmbientSky = new Color(0.11f, 0.15f, 0.30f, 1f),
                AmbientEquator = new Color(0.15f, 0.17f, 0.28f, 1f),
                AmbientGround = new Color(0.07f, 0.08f, 0.13f, 1f),
                NightFactor = 1.0f
            },
            // 24:00 — Wrap-around anchor matching 00:00
            new AtmosphereKeyframe
            {
                Hour = 24.0f,
                SunElevation = 38f,
                SunAzimuth = -44f,
                LightColor = new Color(0.44f, 0.56f, 0.88f, 1f),
                LightIntensity = 0.30f,
                ShadowStrength = 0.32f,
                SkyTint = new Color(0.03f, 0.06f, 0.17f, 1f),
                SkyGround = new Color(0.02f, 0.03f, 0.07f, 1f),
                AtmosphereThickness = 0.28f,
                SkyExposure = 0.30f,
                SunSize = 0.014f,
                FogColor = new Color(0.05f, 0.08f, 0.17f, 1f),
                FogDensityMultiplier = 1.06f,
                AmbientSky = new Color(0.11f, 0.15f, 0.30f, 1f),
                AmbientEquator = new Color(0.15f, 0.17f, 0.28f, 1f),
                AmbientGround = new Color(0.07f, 0.08f, 0.13f, 1f),
                NightFactor = 1.0f
            }
        };

        // Strategic warm sodium-gold streetlamp & landmark accent pools placed across signature West Hanoi corridors
        // (automatically stay disabled during daylight for zero runtime cost, illuminating the city from dusk to dawn!)
        private static readonly Vector3[] KeyHanoiStreetPoolPositions =
        {
            new Vector3(-150f, 7.2f, -120f),  // Làng Phú Đô porch / scooter apron
            new Vector3(-131f, 7.6f,  -56f),  // Cây xăng Lê Quang Đạo
            new Vector3(-150f, 8.2f,   15f),  // Đường Lê Quang Đạo / Sân Mỹ Đình
            new Vector3( -65f, 7.6f,  -12f),  // Phố Đình Thôn (Chỗ làm của Linh)
            new Vector3(  10f, 8.5f,  -15f),  // Ngã tư Phạm Hùng — Landmark 72
            new Vector3(  48f, 18.0f, -26f),  // Landmark 72 night facade accent glow
            new Vector3(  62f, 7.2f,   78f),  // Quán Café Gặp Khách
            new Vector3(  10f, 8.5f,  118f),  // Đường Phạm Hùng / Bến xe Mỹ Đình
            new Vector3(  10f, 8.5f,  245f),  // Cầu vượt Mai Dịch
            new Vector3(  10f, 8.5f,  365f),  // Ngã tư Phạm Văn Đồng — Hoàng Quốc Việt
            new Vector3( 106f, 7.5f,  351f),  // Quán Phở 789 / phố Hoàng Quốc Việt
            new Vector3( 135f, 8.0f,  356f),  // Mặt tiền Cao ốc 789 (147 Hoàng Quốc Việt)
            new Vector3( 164f, 7.5f,  351f)   // Cửa hàng Tạp hóa 789
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
            _isQuitting = false;
            RegisteredStreetLamps.Clear();
            RegisteredHeadlights.Clear();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrapAfterSceneLoad()
        {
            if (!_isQuitting && Application.isPlaying)
            {
                EnsureInstance();
            }
        }

        public static HanoiTimeOfDayLighting EnsureInstance()
        {
            if (_isQuitting)
            {
                return null;
            }

            if (_instance != null)
            {
                return _instance;
            }

            _instance = FindFirstObjectByType<HanoiTimeOfDayLighting>();
            if (_instance == null)
            {
                GameObject systems = GameObject.Find("GameSystems");
                if (systems != null)
                {
                    _instance = systems.AddComponent<HanoiTimeOfDayLighting>();
                }
                else
                {
                    GameObject go = new GameObject("HanoiTimeOfDayLighting");
                    _instance = go.AddComponent<HanoiTimeOfDayLighting>();
                }
            }

            return _instance;
        }

        /// <summary>Registers a streetlamp Light to be toggled and modulated automatically at dusk/night.</summary>
        public static void RegisterStreetLamp(Light lamp)
        {
            if (lamp != null && !RegisteredStreetLamps.Contains(lamp))
            {
                RegisteredStreetLamps.Add(lamp);
            }
        }

        /// <summary>Unregisters a previously registered streetlamp Light.</summary>
        public static void UnregisterStreetLamp(Light lamp)
        {
            if (lamp != null)
            {
                RegisteredStreetLamps.Remove(lamp);
            }
        }

        /// <summary>Registers a vehicle/scooter headlight Light to receive dusk/night intensity boost.</summary>
        public static void RegisterHeadlight(Light headlight)
        {
            if (headlight != null && !RegisteredHeadlights.Contains(headlight))
            {
                RegisteredHeadlights.Add(headlight);
            }
        }

        /// <summary>Unregisters a previously registered headlight Light.</summary>
        public static void UnregisterHeadlight(Light headlight)
        {
            if (headlight != null)
            {
                RegisteredHeadlights.Remove(headlight);
            }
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
            ResolveSunLight();
            PrepareRuntimeSkybox();
            if (createNightStreetPoolLights)
            {
                BuildNightStreetPoolLights();
            }
            if (Application.isPlaying)
            {
                BuildNightStarDome();
            }
        }

        private void Start()
        {
            DiscoverSceneLights();
            float initialHours = GoldmoonGameState.Instance != null
                ? GoldmoonGameState.Instance.TimeOfDayHours
                : 7.0f;
            ApplyTimeOfDay(initialHours);
        }

        private void OnApplicationQuit()
        {
            _isQuitting = true;
        }

        private void OnDestroy()
        {
            if (_ownsRuntimeSkybox && _runtimeSkybox != null)
            {
                if (RenderSettings.skybox == _runtimeSkybox)
                {
                    RenderSettings.skybox = _originalSkybox;
                }
                Destroy(_runtimeSkybox);
                _runtimeSkybox = null;
            }

            if (_starDomeMaterial != null)
            {
                Destroy(_starDomeMaterial);
                _starDomeMaterial = null;
            }

            if (_starDomeMesh != null)
            {
                Destroy(_starDomeMesh);
                _starDomeMesh = null;
            }

            if (_instance == this)
            {
                _instance = null;
            }
        }

        private void Update()
        {
            if (Time.unscaledTime >= _nextLightDiscoveryTime)
            {
                _nextLightDiscoveryTime = Time.unscaledTime + Mathf.Max(1.0f, lightDiscoveryInterval);
                DiscoverSceneLights();
            }

            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (state == null)
            {
                return;
            }

            float targetHours = state.TimeOfDayHours;
            if (Mathf.Abs(targetHours - _lastAppliedHours) > 0.0005f || _lastAppliedHours < 0f)
            {
                ApplyTimeOfDay(targetHours);
            }
            else if (NightFactor > 0.05f)
            {
                // Keep newly spawned scooters/headlights boosted smoothly at night and star dome centered
                UpdateNightLights(NightFactor);
                UpdateNightStarDome(NightFactor, GetCurrentRainIntensity());
            }
        }

        /// <summary>
        /// Immediately re-applies the active time-of-day lighting and current weather tint
        /// (called by <see cref="HanoiWeatherAndDayNight"/> when weather transitions).
        /// </summary>
        public void RefreshAtmosphereNow()
        {
            float hours = GoldmoonGameState.Instance != null
                ? GoldmoonGameState.Instance.TimeOfDayHours
                : CurrentTimeOfDayHours;
            ApplyTimeOfDay(hours);
        }

        /// <summary>
        /// Immediately evaluates and applies Hanoi sun/moon rotation, procedural skybox,
        /// exponential-squared atmospheric fog, ambient trilight, starry night dome, weather tint,
        /// streetlamps, and headlight boost for the given <paramref name="hours"/> (0..24).
        /// </summary>
        public void ApplyTimeOfDay(float hours)
        {
            hours = Mathf.Repeat(hours, 24f);
            CurrentTimeOfDayHours = hours;
            _lastAppliedHours = hours;

            ResolveSunLight();
            PrepareRuntimeSkybox();

            AtmosphereKeyframe sample = EvaluateKeyframes(hours);
            NightFactor = Mathf.Clamp01(sample.NightFactor);
            SunsetFactor = ComputeSunsetFactor(hours);
            CurrentAtmospherePhase = ResolvePhaseName(hours);

            // Weather atmosphere modifiers (subtle darkening + cool slate-blue fog & ambient while overcast/raining)
            float rainFactor = GetCurrentRainIntensity();
            float overcastFactor = GetCurrentOvercastIntensity();
            float weatherDarken = Mathf.Clamp01(Mathf.Max(overcastFactor * 0.65f, rainFactor));

            Color rainSlateSky = Color.Lerp(
                new Color(0.36f, 0.43f, 0.52f, 1f),
                new Color(0.04f, 0.06f, 0.13f, 1f),
                NightFactor);
            Color rainSlateFog = Color.Lerp(
                new Color(0.50f, 0.57f, 0.66f, 1f),
                new Color(0.05f, 0.08f, 0.14f, 1f),
                NightFactor);
            Color rainAmbientSky = Color.Lerp(
                new Color(0.45f, 0.52f, 0.62f, 1f),
                new Color(0.09f, 0.12f, 0.22f, 1f),
                NightFactor);

            // 1. Directional Sun / Moonlight
            if (sunLight != null)
            {
                sunLight.transform.rotation = Quaternion.Euler(sample.SunElevation, sample.SunAzimuth, 0f);
                sunLight.color = Color.Lerp(sample.LightColor, new Color(0.76f, 0.83f, 0.92f, 1f), weatherDarken * 0.45f);
                sunLight.intensity = sample.LightIntensity * Mathf.Lerp(1.0f, 0.56f, weatherDarken);
                sunLight.shadowStrength = sample.ShadowStrength * Mathf.Lerp(1.0f, 0.42f, weatherDarken);
                RenderSettings.sun = sunLight;
            }

            // 2. Procedural Skybox (runtime clone only — never dirties .mat assets on disk)
            if (_runtimeSkybox != null)
            {
                Color finalSkyTint = Color.Lerp(sample.SkyTint, rainSlateSky, weatherDarken * 0.68f);
                Color finalSkyGround = Color.Lerp(sample.SkyGround, rainSlateSky * 0.65f, weatherDarken * 0.55f);
                float finalExposure = sample.SkyExposure * Mathf.Lerp(1.0f, 0.72f, weatherDarken);
                float finalSunSize = sample.SunSize * Mathf.Lerp(1.0f, 0.35f, rainFactor);

                if (_runtimeSkybox.HasProperty(SunSizeProp))
                    _runtimeSkybox.SetFloat(SunSizeProp, finalSunSize);
                if (_runtimeSkybox.HasProperty(AtmosphereThicknessProp))
                    _runtimeSkybox.SetFloat(AtmosphereThicknessProp, sample.AtmosphereThickness);
                if (_runtimeSkybox.HasProperty(SkyTintProp))
                    _runtimeSkybox.SetColor(SkyTintProp, finalSkyTint);
                if (_runtimeSkybox.HasProperty(GroundColorProp))
                    _runtimeSkybox.SetColor(GroundColorProp, finalSkyGround);
                if (_runtimeSkybox.HasProperty(ExposureProp))
                    _runtimeSkybox.SetFloat(ExposureProp, finalExposure);
            }

            // 3. Ambient Trilight
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Color.Lerp(sample.AmbientSky, rainAmbientSky, weatherDarken * 0.55f);
            RenderSettings.ambientEquatorColor = Color.Lerp(sample.AmbientEquator, rainSlateFog, weatherDarken * 0.50f);
            RenderSettings.ambientGroundColor = Color.Lerp(sample.AmbientGround, rainSlateSky * 0.45f, weatherDarken * 0.45f);

            // 4. Atmospheric Horizon Fog (ExponentialSquared — cool slate-blue tint when raining!)
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            float weatherFogBoost = 1.0f + (overcastFactor * 0.18f) + (rainFactor * 0.55f);
            RenderSettings.fogDensity = Mathf.Clamp(baseFogDensity * sample.FogDensityMultiplier * weatherFogBoost, 0.0008f, 0.0042f);
            RenderSettings.fogColor = Color.Lerp(sample.FogColor, rainSlateFog, Mathf.Clamp01(overcastFactor * 0.30f + rainFactor * 0.68f));

            // 5. Starry Night Overhead Dome (visible during clear Hanoi nights 19:45–05:30)
            UpdateNightStarDome(NightFactor, rainFactor);

            // 6. Streetlamps, Building Night Accents & Scooter Headlights boost
            bool isNightNow = AreNightLightsActive;
            if (isNightNow != _wasNightMode)
            {
                _wasNightMode = isNightNow;
                DiscoverSceneLights();
            }

            UpdateNightLights(NightFactor);
        }

        private void ResolveSunLight()
        {
            if (sunLight != null)
            {
                return;
            }

            if (RenderSettings.sun != null && RenderSettings.sun.type == LightType.Directional)
            {
                sunLight = RenderSettings.sun;
                return;
            }

            Light[] allLights = FindObjectsByType<Light>(FindObjectsSortMode.None);
            for (int i = 0; i < allLights.Length; i++)
            {
                if (allLights[i] != null && allLights[i].type == LightType.Directional)
                {
                    sunLight = allLights[i];
                    RenderSettings.sun = sunLight;
                    return;
                }
            }
        }

        private void PrepareRuntimeSkybox()
        {
            if (_runtimeSkybox != null)
            {
                if (RenderSettings.skybox != _runtimeSkybox)
                {
                    RenderSettings.skybox = _runtimeSkybox;
                }
                return;
            }

            _originalSkybox = RenderSettings.skybox;
            if (_originalSkybox != null)
            {
                _runtimeSkybox = new Material(_originalSkybox)
                {
                    name = "HanoiTimeOfDaySky_Runtime"
                };
                _ownsRuntimeSkybox = true;
                RenderSettings.skybox = _runtimeSkybox;
                return;
            }

            Shader skyShader = Shader.Find("Skybox/Procedural");
            if (skyShader != null)
            {
                _runtimeSkybox = new Material(skyShader)
                {
                    name = "HanoiTimeOfDaySky_Runtime"
                };
                _ownsRuntimeSkybox = true;
                RenderSettings.skybox = _runtimeSkybox;
            }
        }

        private void BuildNightStreetPoolLights()
        {
            if (_nightPoolLights.Count > 0)
            {
                return;
            }

            GameObject container = new GameObject("HanoiNightStreetLamps");
            container.transform.SetParent(transform, false);

            Color warmSodium = new Color(1.00f, 0.78f, 0.44f, 1f);
            Color warmBuildingGlow = new Color(1.00f, 0.88f, 0.68f, 1f);
            for (int i = 0; i < KeyHanoiStreetPoolPositions.Length; i++)
            {
                Vector3 pos = KeyHanoiStreetPoolPositions[i];
                bool isBuildingAccent = pos.y >= 12f;

                GameObject lampGo = new GameObject($"StreetLampLight_{i}");
                lampGo.transform.SetParent(container.transform, false);
                lampGo.transform.position = pos;

                Light point = lampGo.AddComponent<Light>();
                point.type = LightType.Point;
                point.color = isBuildingAccent ? warmBuildingGlow : warmSodium;
                point.range = isBuildingAccent ? 48f : 38f;
                point.intensity = 0f;
                point.shadows = LightShadows.None;
                point.enabled = false;

                _nightPoolLights.Add(point);
                _lampBaseIntensity[point] = isBuildingAccent ? 28f : 22f;
            }
        }

        private void BuildNightStarDome()
        {
            if (_starDomeRoot != null)
            {
                return;
            }

            const int starCount = 140;
            const float domeRadius = 230f;

            _starDomeRoot = new GameObject("HanoiNightStarDome");
            _starDomeRoot.transform.SetParent(transform, false);

            MeshFilter mf = _starDomeRoot.AddComponent<MeshFilter>();
            MeshRenderer mr = _starDomeRoot.AddComponent<MeshRenderer>();

            _starDomeMesh = new Mesh { name = "HanoiStarDomeMesh" };
            Vector3[] vertices = new Vector3[starCount * 4];
            Color[] colors = new Color[starCount * 4];
            int[] triangles = new int[starCount * 6];

            System.Random rng = new System.Random(2026789);
            for (int i = 0; i < starCount; i++)
            {
                // Distribute stars cleanly across the upper hemisphere (elevation 14°..85°)
                float azimuth = (float)(rng.NextDouble() * Math.PI * 2.0d);
                float elevDeg = Mathf.Lerp(14f, 85f, Mathf.Pow((float)rng.NextDouble(), 0.75f));
                float elevRad = elevDeg * Mathf.Deg2Rad;

                float cosElev = Mathf.Cos(elevRad);
                Vector3 dir = new Vector3(
                    Mathf.Cos(azimuth) * cosElev,
                    Mathf.Sin(elevRad),
                    Mathf.Sin(azimuth) * cosElev);

                Vector3 center = dir * domeRadius;
                Vector3 right = Vector3.Cross(Vector3.up, dir);
                if (right.sqrMagnitude < 0.001f) right = Vector3.right;
                right.Normalize();
                Vector3 up = Vector3.Cross(dir, right).normalized;

                float size = Mathf.Lerp(0.45f, 1.15f, (float)rng.NextDouble());
                float brightness = Mathf.Lerp(0.55f, 1.0f, (float)rng.NextDouble());
                float tintShift = (float)rng.NextDouble();
                Color starCol = Color.Lerp(
                    new Color(0.84f, 0.91f, 1.0f, brightness),
                    new Color(1.0f, 0.94f, 0.80f, brightness),
                    tintShift);

                int vIdx = i * 4;
                vertices[vIdx + 0] = center - right * size - up * size;
                vertices[vIdx + 1] = center + right * size - up * size;
                vertices[vIdx + 2] = center + right * size + up * size;
                vertices[vIdx + 3] = center - right * size + up * size;

                colors[vIdx + 0] = starCol;
                colors[vIdx + 1] = starCol;
                colors[vIdx + 2] = starCol;
                colors[vIdx + 3] = starCol;

                int tIdx = i * 6;
                // Clockwise winding when viewed from inside the dome (Unity left-handed front face)
                triangles[tIdx + 0] = vIdx + 0;
                triangles[tIdx + 1] = vIdx + 3;
                triangles[tIdx + 2] = vIdx + 2;
                triangles[tIdx + 3] = vIdx + 0;
                triangles[tIdx + 4] = vIdx + 2;
                triangles[tIdx + 5] = vIdx + 1;
            }

            _starDomeMesh.vertices = vertices;
            _starDomeMesh.colors = colors;
            _starDomeMesh.triangles = triangles;
            _starDomeMesh.RecalculateBounds();
            mf.sharedMesh = _starDomeMesh;

            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Sprites/Default")
                ?? Shader.Find("Universal Render Pipeline/Unlit");
            _starDomeMaterial = new Material(shader) { name = "HanoiStarDomeMat_Runtime" };
            if (_starDomeMaterial.HasProperty("_Surface")) _starDomeMaterial.SetFloat("_Surface", 1f);
            if (_starDomeMaterial.HasProperty("_SrcBlend")) _starDomeMaterial.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (_starDomeMaterial.HasProperty("_DstBlend")) _starDomeMaterial.SetFloat("_DstBlend", (float)BlendMode.One);
            if (_starDomeMaterial.HasProperty("_ZWrite")) _starDomeMaterial.SetFloat("_ZWrite", 0f);
            if (_starDomeMaterial.HasProperty("_Cull")) _starDomeMaterial.SetFloat("_Cull", (float)CullMode.Off);
            _starDomeMaterial.renderQueue = (int)RenderQueue.Transparent - 10;
            _starDomeMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");

            mr.sharedMaterial = _starDomeMaterial;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            _starDomeRoot.SetActive(false);
        }

        private void UpdateNightStarDome(float nightFactor, float rainFactor)
        {
            if (_starDomeRoot == null || _starDomeMaterial == null)
            {
                return;
            }

            float starAlpha = Mathf.InverseLerp(0.55f, 1.0f, nightFactor) * Mathf.Clamp01(1f - rainFactor * 1.15f);
            bool showStars = starAlpha > 0.02f;
            if (_starDomeRoot.activeSelf != showStars)
            {
                _starDomeRoot.SetActive(showStars);
            }

            if (!showStars)
            {
                return;
            }

            Camera cam = Camera.main;
            if (cam != null)
            {
                Vector3 camPos = cam.transform.position;
                _starDomeRoot.transform.position = new Vector3(camPos.x, 0f, camPos.z);
            }

            Color col = new Color(0.92f, 0.95f, 1.0f, starAlpha * 0.85f);
            if (_starDomeMaterial.HasProperty(BaseColorProp)) _starDomeMaterial.SetColor(BaseColorProp, col);
            if (_starDomeMaterial.HasProperty(ColorProp)) _starDomeMaterial.SetColor(ColorProp, col);
        }

        private static float GetCurrentRainIntensity()
        {
            return HanoiWeatherAndDayNight.Instance != null
                ? Mathf.Clamp01(HanoiWeatherAndDayNight.Instance.RainIntensity01)
                : 0f;
        }

        private static float GetCurrentOvercastIntensity()
        {
            return HanoiWeatherAndDayNight.Instance != null
                ? Mathf.Clamp01(HanoiWeatherAndDayNight.Instance.OvercastIntensity01)
                : 0f;
        }

        private void DiscoverSceneLights()
        {
            _discoveredStreetLamps.Clear();
            _discoveredHeadlights.Clear();

            Light[] allLights = FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < allLights.Length; i++)
            {
                Light l = allLights[i];
                if (l == null || l == sunLight || _nightPoolLights.Contains(l))
                {
                    continue;
                }

                string n = l.gameObject.name;
                if (IsStreetLampName(n))
                {
                    _discoveredStreetLamps.Add(l);
                    if (!_lampBaseIntensity.ContainsKey(l))
                    {
                        _lampBaseIntensity[l] = l.intensity > 0.05f ? l.intensity : 12f;
                    }
                }
                else if (IsHeadlightLight(l, n))
                {
                    _discoveredHeadlights.Add(l);
                    if (!_headlightBaseIntensity.ContainsKey(l))
                    {
                        _headlightBaseIntensity[l] = l.intensity > 0.05f ? l.intensity : 6.0f;
                        _headlightBaseRange[l] = l.range > 1f ? l.range : 28f;
                    }
                }
            }
        }

        private void UpdateNightLights(float nightFactor)
        {
            bool lampsOn = nightFactor > 0.15f;
            float lampWeight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 0.85f, nightFactor));

            // 1. Built-in corridor streetlamp pools
            for (int i = 0; i < _nightPoolLights.Count; i++)
            {
                Light lamp = _nightPoolLights[i];
                if (lamp == null) continue;
                float baseIntensity = _lampBaseIntensity.TryGetValue(lamp, out float b) ? b : 18f;
                lamp.enabled = lampsOn;
                lamp.intensity = baseIntensity * lampWeight;
            }

            // 2. Registered streetlamps
            for (int i = RegisteredStreetLamps.Count - 1; i >= 0; i--)
            {
                Light lamp = RegisteredStreetLamps[i];
                if (lamp == null)
                {
                    RegisteredStreetLamps.RemoveAt(i);
                    continue;
                }

                if (!_lampBaseIntensity.TryGetValue(lamp, out float baseIntensity))
                {
                    baseIntensity = lamp.intensity > 0.05f ? lamp.intensity : 12f;
                    _lampBaseIntensity[lamp] = baseIntensity;
                }

                lamp.enabled = lampsOn;
                lamp.intensity = baseIntensity * lampWeight;
            }

            // 3. Auto-discovered streetlamps
            for (int i = _discoveredStreetLamps.Count - 1; i >= 0; i--)
            {
                Light lamp = _discoveredStreetLamps[i];
                if (lamp == null)
                {
                    _discoveredStreetLamps.RemoveAt(i);
                    continue;
                }

                if (RegisteredStreetLamps.Contains(lamp))
                {
                    continue;
                }

                float baseIntensity = _lampBaseIntensity.TryGetValue(lamp, out float b) ? b : 12f;
                lamp.enabled = lampsOn;
                lamp.intensity = baseIntensity * lampWeight;
            }

            // 4. Scooter / vehicle headlights intensity boost at dusk & night
            float headlightBoost = Mathf.Lerp(1.0f, 2.35f, lampWeight);
            float headlightRangeBoost = Mathf.Lerp(1.0f, 1.50f, lampWeight);

            for (int i = RegisteredHeadlights.Count - 1; i >= 0; i--)
            {
                Light hl = RegisteredHeadlights[i];
                if (hl == null)
                {
                    RegisteredHeadlights.RemoveAt(i);
                    continue;
                }

                ApplyHeadlightBoost(hl, lampsOn, headlightBoost, headlightRangeBoost);
            }

            for (int i = _discoveredHeadlights.Count - 1; i >= 0; i--)
            {
                Light hl = _discoveredHeadlights[i];
                if (hl == null)
                {
                    _discoveredHeadlights.RemoveAt(i);
                    continue;
                }

                if (RegisteredHeadlights.Contains(hl))
                {
                    continue;
                }

                ApplyHeadlightBoost(hl, lampsOn, headlightBoost, headlightRangeBoost);
            }
        }

        private void ApplyHeadlightBoost(Light headlight, bool forceNightEnable, float intensityMult, float rangeMult)
        {
            if (!_headlightBaseIntensity.TryGetValue(headlight, out float baseIntensity))
            {
                baseIntensity = headlight.intensity > 0.05f ? headlight.intensity : 6.0f;
                _headlightBaseIntensity[headlight] = baseIntensity;
            }

            if (!_headlightBaseRange.TryGetValue(headlight, out float baseRange))
            {
                baseRange = headlight.range > 1f ? headlight.range : 28f;
                _headlightBaseRange[headlight] = baseRange;
            }

            if (forceNightEnable && !headlight.enabled)
            {
                headlight.enabled = true;
            }

            headlight.intensity = baseIntensity * intensityMult;
            headlight.range = baseRange * rangeMult;
        }

        private static bool IsStreetLampName(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }

            return name.IndexOf("StreetLamp", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("StreetLight", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("LampLight", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsHeadlightLight(Light light, string name)
        {
            if (light == null)
            {
                return false;
            }

            if (!string.IsNullOrEmpty(name) &&
                name.IndexOf("Headlight", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            return light.type == LightType.Spot;
        }

        private static AtmosphereKeyframe EvaluateKeyframes(float hour)
        {
            if (hour <= Keyframes[0].Hour)
            {
                return Keyframes[0];
            }

            for (int i = 0; i < Keyframes.Length - 1; i++)
            {
                AtmosphereKeyframe a = Keyframes[i];
                AtmosphereKeyframe b = Keyframes[i + 1];
                if (hour >= a.Hour && hour <= b.Hour)
                {
                    float span = Mathf.Max(0.0001f, b.Hour - a.Hour);
                    float rawT = Mathf.Clamp01((hour - a.Hour) / span);
                    float t = Mathf.SmoothStep(0f, 1f, rawT);

                    return new AtmosphereKeyframe
                    {
                        Hour = hour,
                        SunElevation = Mathf.Lerp(a.SunElevation, b.SunElevation, t),
                        SunAzimuth = Mathf.LerpAngle(a.SunAzimuth, b.SunAzimuth, t),
                        LightColor = Color.Lerp(a.LightColor, b.LightColor, t),
                        LightIntensity = Mathf.Lerp(a.LightIntensity, b.LightIntensity, t),
                        ShadowStrength = Mathf.Lerp(a.ShadowStrength, b.ShadowStrength, t),
                        SkyTint = Color.Lerp(a.SkyTint, b.SkyTint, t),
                        SkyGround = Color.Lerp(a.SkyGround, b.SkyGround, t),
                        AtmosphereThickness = Mathf.Lerp(a.AtmosphereThickness, b.AtmosphereThickness, t),
                        SkyExposure = Mathf.Lerp(a.SkyExposure, b.SkyExposure, t),
                        SunSize = Mathf.Lerp(a.SunSize, b.SunSize, t),
                        FogColor = Color.Lerp(a.FogColor, b.FogColor, t),
                        FogDensityMultiplier = Mathf.Lerp(a.FogDensityMultiplier, b.FogDensityMultiplier, t),
                        AmbientSky = Color.Lerp(a.AmbientSky, b.AmbientSky, t),
                        AmbientEquator = Color.Lerp(a.AmbientEquator, b.AmbientEquator, t),
                        AmbientGround = Color.Lerp(a.AmbientGround, b.AmbientGround, t),
                        NightFactor = Mathf.Lerp(a.NightFactor, b.NightFactor, t)
                    };
                }
            }

            return Keyframes[Keyframes.Length - 1];
        }

        private static float ComputeSunsetFactor(float hours)
        {
            if (hours < 17.15f || hours > 19.25f)
            {
                return 0f;
            }

            if (hours <= 18.25f)
            {
                return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(17.15f, 18.25f, hours));
            }

            return Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(18.25f, 19.25f, hours));
        }

        private static string ResolvePhaseName(float hours)
        {
            if (hours >= 6.0f && hours < 7.5f) return "Bình minh Hà Nội";
            if (hours >= 7.5f && hours < 10.5f) return "Sáng nắng Hà Nội";
            if (hours >= 10.5f && hours < 14.5f) return "Trưa nắng Hà Nội";
            if (hours >= 14.5f && hours < 17.25f) return "Chiều Tây Hà Nội";
            if (hours >= 17.25f && hours < 18.75f) return "Hoàng hôn Hà Nội";
            if (hours >= 18.75f && hours < 19.75f) return "Chạng vạng Hà Nội";
            return "Đêm Hà Nội";
        }
    }
}
