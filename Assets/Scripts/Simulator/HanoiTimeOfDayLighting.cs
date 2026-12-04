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
            // 00:00 — Deep indigo-navy Hanoi night + soft moonlight
            new AtmosphereKeyframe
            {
                Hour = 0.0f,
                SunElevation = 36f,
                SunAzimuth = -46f,
                LightColor = new Color(0.46f, 0.58f, 0.88f, 1f),
                LightIntensity = 0.34f,
                ShadowStrength = 0.35f,
                SkyTint = new Color(0.05f, 0.08f, 0.21f, 1f),
                SkyGround = new Color(0.03f, 0.04f, 0.09f, 1f),
                AtmosphereThickness = 0.34f,
                SkyExposure = 0.36f,
                SunSize = 0.016f,
                FogColor = new Color(0.06f, 0.09f, 0.19f, 1f),
                FogDensityMultiplier = 1.04f,
                AmbientSky = new Color(0.13f, 0.17f, 0.32f, 1f),
                AmbientEquator = new Color(0.17f, 0.19f, 0.30f, 1f),
                AmbientGround = new Color(0.08f, 0.09f, 0.14f, 1f),
                NightFactor = 1.0f
            },
            // 05:15 — Pre-dawn deep blue
            new AtmosphereKeyframe
            {
                Hour = 5.25f,
                SunElevation = 28f,
                SunAzimuth = -54f,
                LightColor = new Color(0.50f, 0.60f, 0.88f, 1f),
                LightIntensity = 0.36f,
                ShadowStrength = 0.36f,
                SkyTint = new Color(0.08f, 0.12f, 0.28f, 1f),
                SkyGround = new Color(0.05f, 0.06f, 0.12f, 1f),
                AtmosphereThickness = 0.45f,
                SkyExposure = 0.44f,
                SunSize = 0.020f,
                FogColor = new Color(0.11f, 0.15f, 0.26f, 1f),
                FogDensityMultiplier = 1.08f,
                AmbientSky = new Color(0.18f, 0.23f, 0.40f, 1f),
                AmbientEquator = new Color(0.24f, 0.25f, 0.36f, 1f),
                AmbientGround = new Color(0.11f, 0.12f, 0.17f, 1f),
                NightFactor = 0.90f
            },
            // 06:00 — Hanoi dawn warm horizon
            new AtmosphereKeyframe
            {
                Hour = 6.0f,
                SunElevation = 11f,
                SunAzimuth = -68f,
                LightColor = new Color(1.00f, 0.78f, 0.56f, 1f),
                LightIntensity = 0.70f,
                ShadowStrength = 0.48f,
                SkyTint = new Color(0.56f, 0.68f, 0.88f, 1f),
                SkyGround = new Color(0.52f, 0.46f, 0.42f, 1f),
                AtmosphereThickness = 1.15f,
                SkyExposure = 0.96f,
                SunSize = 0.045f,
                FogColor = new Color(0.86f, 0.79f, 0.72f, 1f),
                FogDensityMultiplier = 1.12f,
                AmbientSky = new Color(0.58f, 0.66f, 0.84f, 1f),
                AmbientEquator = new Color(0.84f, 0.70f, 0.60f, 1f),
                AmbientGround = new Color(0.36f, 0.33f, 0.31f, 1f),
                NightFactor = 0.25f
            },
            // 07:00 — Warm golden morning sun (elevation ~22°), crisp fresh cyan-gold horizon
            new AtmosphereKeyframe
            {
                Hour = 7.0f,
                SunElevation = 22f,
                SunAzimuth = -56f,
                LightColor = new Color(1.00f, 0.91f, 0.74f, 1f),
                LightIntensity = 1.08f,
                ShadowStrength = 0.56f,
                SkyTint = new Color(0.47f, 0.75f, 0.96f, 1f),
                SkyGround = new Color(0.78f, 0.74f, 0.67f, 1f),
                AtmosphereThickness = 0.92f,
                SkyExposure = 1.15f,
                SunSize = 0.044f,
                FogColor = new Color(0.85f, 0.91f, 0.93f, 1f),
                FogDensityMultiplier = 1.00f,
                AmbientSky = new Color(0.71f, 0.83f, 0.97f, 1f),
                AmbientEquator = new Color(0.91f, 0.85f, 0.75f, 1f),
                AmbientGround = new Color(0.49f, 0.47f, 0.43f, 1f),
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
            // 17:30 — Rush Hour Hanoi Sunset begins (elevation ~14°, rich golden amber across Landmark 72 & Ring Road 3)
            new AtmosphereKeyframe
            {
                Hour = 17.5f,
                SunElevation = 14f,
                SunAzimuth = 64f,
                LightColor = new Color(1.00f, 0.67f, 0.35f, 1f),
                LightIntensity = 1.04f,
                ShadowStrength = 0.54f,
                SkyTint = new Color(0.78f, 0.55f, 0.46f, 1f),
                SkyGround = new Color(0.56f, 0.39f, 0.31f, 1f),
                AtmosphereThickness = 1.56f,
                SkyExposure = 1.04f,
                SunSize = 0.056f,
                FogColor = new Color(0.93f, 0.66f, 0.47f, 1f),
                FogDensityMultiplier = 1.12f,
                AmbientSky = new Color(0.66f, 0.54f, 0.62f, 1f),
                AmbientEquator = new Color(0.95f, 0.61f, 0.40f, 1f),
                AmbientGround = new Color(0.40f, 0.31f, 0.27f, 1f),
                NightFactor = 0.12f
            },
            // 18:20 — Peak rich amber-coral Hanoi Sunset (elevation ~6.5°)
            new AtmosphereKeyframe
            {
                Hour = 18.33f,
                SunElevation = 6.5f,
                SunAzimuth = 73f,
                LightColor = new Color(1.00f, 0.46f, 0.24f, 1f),
                LightIntensity = 0.74f,
                ShadowStrength = 0.46f,
                SkyTint = new Color(0.58f, 0.34f, 0.44f, 1f),
                SkyGround = new Color(0.32f, 0.22f, 0.22f, 1f),
                AtmosphereThickness = 1.85f,
                SkyExposure = 0.84f,
                SunSize = 0.062f,
                FogColor = new Color(0.74f, 0.42f, 0.36f, 1f),
                FogDensityMultiplier = 1.18f,
                AmbientSky = new Color(0.44f, 0.34f, 0.52f, 1f),
                AmbientEquator = new Color(0.84f, 0.44f, 0.33f, 1f),
                AmbientGround = new Color(0.26f, 0.20f, 0.21f, 1f),
                NightFactor = 0.45f
            },
            // 18:45 — Dusk coral-indigo twilight (elevation ~4°)
            new AtmosphereKeyframe
            {
                Hour = 18.75f,
                SunElevation = 4.0f,
                SunAzimuth = 78f,
                LightColor = new Color(0.82f, 0.38f, 0.28f, 1f),
                LightIntensity = 0.44f,
                ShadowStrength = 0.38f,
                SkyTint = new Color(0.27f, 0.23f, 0.43f, 1f),
                SkyGround = new Color(0.15f, 0.13f, 0.20f, 1f),
                AtmosphereThickness = 1.35f,
                SkyExposure = 0.62f,
                SunSize = 0.044f,
                FogColor = new Color(0.34f, 0.26f, 0.38f, 1f),
                FogDensityMultiplier = 1.14f,
                AmbientSky = new Color(0.25f, 0.26f, 0.46f, 1f),
                AmbientEquator = new Color(0.46f, 0.31f, 0.37f, 1f),
                AmbientGround = new Color(0.16f, 0.15f, 0.20f, 1f),
                NightFactor = 0.72f
            },
            // 19:15 — Deep indigo-navy Hanoi night + soft moonlight + glowing streetlamps & headlights
            new AtmosphereKeyframe
            {
                Hour = 19.25f,
                SunElevation = 36f,
                SunAzimuth = -46f,
                LightColor = new Color(0.46f, 0.58f, 0.88f, 1f),
                LightIntensity = 0.34f,
                ShadowStrength = 0.35f,
                SkyTint = new Color(0.05f, 0.08f, 0.21f, 1f),
                SkyGround = new Color(0.03f, 0.04f, 0.09f, 1f),
                AtmosphereThickness = 0.34f,
                SkyExposure = 0.36f,
                SunSize = 0.016f,
                FogColor = new Color(0.06f, 0.09f, 0.19f, 1f),
                FogDensityMultiplier = 1.04f,
                AmbientSky = new Color(0.13f, 0.17f, 0.32f, 1f),
                AmbientEquator = new Color(0.17f, 0.19f, 0.30f, 1f),
                AmbientGround = new Color(0.08f, 0.09f, 0.14f, 1f),
                NightFactor = 1.0f
            },
            // 24:00 — Wrap-around anchor matching 00:00
            new AtmosphereKeyframe
            {
                Hour = 24.0f,
                SunElevation = 36f,
                SunAzimuth = -46f,
                LightColor = new Color(0.46f, 0.58f, 0.88f, 1f),
                LightIntensity = 0.34f,
                ShadowStrength = 0.35f,
                SkyTint = new Color(0.05f, 0.08f, 0.21f, 1f),
                SkyGround = new Color(0.03f, 0.04f, 0.09f, 1f),
                AtmosphereThickness = 0.34f,
                SkyExposure = 0.36f,
                SunSize = 0.016f,
                FogColor = new Color(0.06f, 0.09f, 0.19f, 1f),
                FogDensityMultiplier = 1.04f,
                AmbientSky = new Color(0.13f, 0.17f, 0.32f, 1f),
                AmbientEquator = new Color(0.17f, 0.19f, 0.30f, 1f),
                AmbientGround = new Color(0.08f, 0.09f, 0.14f, 1f),
                NightFactor = 1.0f
            }
        };

        // Strategic warm sodium-gold streetlamp pools placed across signature West Hanoi corridors
        // (automatically stay disabled during daylight for zero runtime cost, illuminating the city from 18:15..05:45!)
        private static readonly Vector3[] KeyHanoiStreetPoolPositions =
        {
            new Vector3(-150f, 7.2f, -120f),  // Làng Phú Đô porch / scooter apron
            new Vector3(-150f, 8.2f,   15f),  // Đường Lê Quang Đạo / Sân Mỹ Đình
            new Vector3( -65f, 7.6f,  -12f),  // Phố Đình Thôn (Chỗ làm của Linh)
            new Vector3(  10f, 8.5f,  -15f),  // Ngã tư Phạm Hùng — Landmark 72
            new Vector3(  10f, 8.5f,  118f),  // Đường Phạm Hùng / Bến xe Mỹ Đình
            new Vector3(  10f, 8.5f,  245f),  // Cầu vượt Mai Dịch
            new Vector3(  10f, 8.5f,  365f),  // Ngã tư Phạm Văn Đồng — Hoàng Quốc Việt
            new Vector3( 135f, 7.6f,  356f)   // Mặt tiền Cao ốc 789 (147 Hoàng Quốc Việt)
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
                // Keep newly spawned scooters/headlights boosted smoothly at night
                UpdateNightLights(NightFactor);
            }
        }

        /// <summary>
        /// Immediately evaluates and applies Hanoi sun/moon rotation, procedural skybox,
        /// exponential-squared atmospheric fog, ambient trilight, streetlamps, and headlight boost
        /// for the given <paramref name="hours"/> (0..24).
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

            // 1. Directional Sun / Moonlight
            if (sunLight != null)
            {
                sunLight.transform.rotation = Quaternion.Euler(sample.SunElevation, sample.SunAzimuth, 0f);
                sunLight.color = sample.LightColor;
                sunLight.intensity = sample.LightIntensity;
                sunLight.shadowStrength = sample.ShadowStrength;
                RenderSettings.sun = sunLight;
            }

            // 2. Procedural Skybox (runtime clone only — never dirties .mat assets on disk)
            if (_runtimeSkybox != null)
            {
                if (_runtimeSkybox.HasProperty(SunSizeProp))
                    _runtimeSkybox.SetFloat(SunSizeProp, sample.SunSize);
                if (_runtimeSkybox.HasProperty(AtmosphereThicknessProp))
                    _runtimeSkybox.SetFloat(AtmosphereThicknessProp, sample.AtmosphereThickness);
                if (_runtimeSkybox.HasProperty(SkyTintProp))
                    _runtimeSkybox.SetColor(SkyTintProp, sample.SkyTint);
                if (_runtimeSkybox.HasProperty(GroundColorProp))
                    _runtimeSkybox.SetColor(GroundColorProp, sample.SkyGround);
                if (_runtimeSkybox.HasProperty(ExposureProp))
                    _runtimeSkybox.SetFloat(ExposureProp, sample.SkyExposure);
            }

            // 3. Ambient Trilight
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = sample.AmbientSky;
            RenderSettings.ambientEquatorColor = sample.AmbientEquator;
            RenderSettings.ambientGroundColor = sample.AmbientGround;

            // 4. Subtle Atmospheric Horizon Fog (ExponentialSquared, ~0.0014f tuned for 840m West Hanoi!)
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = Mathf.Clamp(baseFogDensity * sample.FogDensityMultiplier, 0.0008f, 0.0025f);
            RenderSettings.fogColor = sample.FogColor;

            // 5. Streetlamps & Scooter Headlights night boost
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
            for (int i = 0; i < KeyHanoiStreetPoolPositions.Length; i++)
            {
                GameObject lampGo = new GameObject($"StreetLampLight_{i}");
                lampGo.transform.SetParent(container.transform, false);
                lampGo.transform.position = KeyHanoiStreetPoolPositions[i];

                Light point = lampGo.AddComponent<Light>();
                point.type = LightType.Point;
                point.color = warmSodium;
                point.range = 34f;
                point.intensity = 0f;
                point.shadows = LightShadows.None;
                point.enabled = false;

                _nightPoolLights.Add(point);
                _lampBaseIntensity[point] = 18f;
            }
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
            float headlightBoost = Mathf.Lerp(1.0f, 2.0f, lampWeight);
            float headlightRangeBoost = Mathf.Lerp(1.0f, 1.35f, lampWeight);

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
            if (hours < 17.0f || hours > 19.25f)
            {
                return 0f;
            }

            if (hours <= 18.25f)
            {
                return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(17.0f, 18.25f, hours));
            }

            return Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(18.25f, 19.25f, hours));
        }

        private static string ResolvePhaseName(float hours)
        {
            if (hours >= 5.5f && hours < 9.5f) return "Sáng sớm Hà Nội";
            if (hours >= 9.5f && hours < 14.5f) return "Trưa nắng Hà Nội";
            if (hours >= 14.5f && hours < 17.25f) return "Chiều Tây Hà Nội";
            if (hours >= 17.25f && hours < 19.0f) return "Hoàng hôn giờ cao điểm";
            return "Đêm Hà Nội";
        }
    }
}
