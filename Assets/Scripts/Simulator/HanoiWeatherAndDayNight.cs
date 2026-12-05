using System;
using PRJ3.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace PRJ3.Simulator
{
    /// <summary>
    /// West Hanoi weather controller synced with <see cref="GoldmoonGameState"/> and
    /// <see cref="HanoiTimeOfDayLighting"/>. Rolls weather once per in-game day (~86% Clear/Sunny,
    /// ~14% Rare Rain limited to a brief 1.5–2.5h Hanoi shower window), drives a mobile-friendly
    /// camera-anchored rain <see cref="ParticleSystem"/> (~180 stretched translucent droplets, zero shadows),
    /// and plays a soft procedural filtered rain sound <see cref="AudioClip"/>.
    /// </summary>
    [DefaultExecutionOrder(-55)]
    public class HanoiWeatherAndDayNight : MonoBehaviour
    {
        private const float ClearDayProbability = 0.80f;
        private const float OvercastOnlyCeiling = 0.86f; // Remaining 0.14 (~14%) = Rare Rain day!
        private const float RainRampHours = 0.22f;
        private const float PrePostOvercastMarginHours = 0.45f;

        private static HanoiWeatherAndDayNight _instance;
        private static bool _isQuitting;

        public static HanoiWeatherAndDayNight Instance
        {
            get
            {
                if (_isQuitting)
                {
                    return null;
                }

                if (_instance == null)
                {
                    _instance = FindFirstObjectByType<HanoiWeatherAndDayNight>();
                }

                return _instance;
            }
        }

        public WeatherType CurrentWeather { get; private set; } = WeatherType.Clear;
        public bool IsRaining => CurrentWeather == WeatherType.RareRain && RainIntensity01 > 0.05f;
        public float RainIntensity01 { get; private set; }
        public float OvercastIntensity01 { get; private set; }
        public bool HasScheduledRainToday { get; private set; }
        public float RainWindowStartHour { get; private set; }
        public float RainWindowEndHour { get; private set; }

        public event Action WeatherChanged;

        private int _rolledForDay = -1;
        private bool _dayHasMildOvercastOnly;
        private bool _isManualOverride;
        private WeatherType _manualWeather = WeatherType.Clear;
        private bool _rainToastShownToday;

        private ParticleSystem _rainParticles;
        private Material _rainMaterial;
        private Texture2D _rainDropTexture;
        private AudioSource _rainAudioSource;
        private AudioClip _rainAudioClip;

        private float _lastNotifiedRain = -1f;
        private float _lastNotifiedOvercast = -1f;

        private static readonly int BaseColorProp = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorProp = Shader.PropertyToID("_Color");
        private static readonly int BaseMapProp = Shader.PropertyToID("_BaseMap");
        private static readonly int MainTexProp = Shader.PropertyToID("_MainTex");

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

        public static HanoiWeatherAndDayNight EnsureInstance()
        {
            if (_isQuitting)
            {
                return null;
            }

            if (_instance != null)
            {
                return _instance;
            }

            _instance = FindFirstObjectByType<HanoiWeatherAndDayNight>();
            if (_instance == null)
            {
                GameObject systems = GameObject.Find("GameSystems");
                if (systems != null)
                {
                    _instance = systems.AddComponent<HanoiWeatherAndDayNight>();
                }
                else
                {
                    GameObject go = new GameObject("HanoiWeatherAndDayNight");
                    _instance = go.AddComponent<HanoiWeatherAndDayNight>();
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
            if (Application.isPlaying)
            {
                EnsureRainParticlesBuilt();
                EnsureRainAudioBuilt();
            }
        }

        private void Start()
        {
            int day = GoldmoonGameState.Instance != null ? GoldmoonGameState.Instance.CurrentDay : 1;
            RollWeatherForDay(day);
            EvaluateAndApplyWeather(immediate: true);
        }

        private void OnApplicationQuit()
        {
            _isQuitting = true;
        }

        private void OnDestroy()
        {
            if (_rainAudioSource != null && _rainAudioSource.isPlaying)
            {
                _rainAudioSource.Stop();
            }

            if (_rainAudioClip != null)
            {
                Destroy(_rainAudioClip);
                _rainAudioClip = null;
            }

            if (_rainMaterial != null)
            {
                Destroy(_rainMaterial);
                _rainMaterial = null;
            }

            if (_rainDropTexture != null)
            {
                Destroy(_rainDropTexture);
                _rainDropTexture = null;
            }

            if (_instance == this)
            {
                _instance = null;
            }
        }

        private void Update()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (state != null && state.CurrentDay != _rolledForDay && !_isManualOverride)
            {
                RollWeatherForDay(state.CurrentDay);
            }

            EvaluateAndApplyWeather(immediate: false);
            UpdateRainAnchorAndEffects(Time.deltaTime);
        }

        /// <summary>
        /// Localized Vietnamese weather label for HUD and Smartphone status bars.
        /// </summary>
        public string GetWeatherLabelVi()
        {
            if (IsRaining || CurrentWeather == WeatherType.RareRain)
            {
                return "Mưa rào";
            }

            if (CurrentWeather == WeatherType.Overcast)
            {
                return "Nhiều mây";
            }

            float hours = GoldmoonGameState.Instance != null ? GoldmoonGameState.Instance.TimeOfDayHours : 8.0f;
            if (hours >= 19.75f || hours < 5.5f)
            {
                return "Quang đãng";
            }

            return "Nắng";
        }

        /// <summary>
        /// Rolls the weather schedule once for the specified in-game day:
        /// ~86% Clear/Sunny (80% Clear + 6% light Overcast), ~14% Rare Rain (1.5–2.5h shower window).
        /// </summary>
        public void RollWeatherForDay(int day)
        {
            _rolledForDay = Mathf.Max(1, day);
            _rainToastShownToday = false;
            HasScheduledRainToday = false;
            _dayHasMildOvercastOnly = false;
            RainWindowStartHour = 0f;
            RainWindowEndHour = 0f;

            float roll = UnityEngine.Random.value;
            if (roll < ClearDayProbability)
            {
                // Pure sunny Hanoi day
                HasScheduledRainToday = false;
                _dayHasMildOvercastOnly = false;
            }
            else if (roll < OvercastOnlyCeiling)
            {
                // Mild cloud cover, dry
                HasScheduledRainToday = false;
                _dayHasMildOvercastOnly = true;
            }
            else
            {
                // Rare Hanoi rain shower (~14% chance), brief 1.5 - 2.5 in-game hours
                HasScheduledRainToday = true;
                float duration = UnityEngine.Random.Range(1.5f, 2.5f);
                // Keep Day 1 morning clear & golden for the opening skyline; rain can appear in afternoon
                float minStart = _rolledForDay == 1 ? 13.5f : 9.5f;
                float maxStart = 19.0f - duration;
                RainWindowStartHour = UnityEngine.Random.Range(minStart, Mathf.Max(minStart + 0.5f, maxStart));
                RainWindowEndHour = RainWindowStartHour + duration;
            }

            if (!_isManualOverride)
            {
                EvaluateAndApplyWeather(immediate: true);
            }
        }

        /// <summary>
        /// Forces a specific weather state immediately (used by automated tests and debug verification).
        /// </summary>
        public void SetWeatherForTesting(WeatherType weather)
        {
            _isManualOverride = true;
            _manualWeather = weather;
            EvaluateAndApplyWeather(immediate: true);
            UpdateRainAnchorAndEffects(0.1f);
        }

        /// <summary>
        /// Releases a testing override and restores the automatic daily weather schedule.
        /// </summary>
        public void ClearTestingOverride()
        {
            _isManualOverride = false;
            EvaluateAndApplyWeather(immediate: true);
            UpdateRainAnchorAndEffects(0.1f);
        }

        private void EvaluateAndApplyWeather(bool immediate)
        {
            WeatherType prevWeather = CurrentWeather;
            float targetRain = 0f;
            float targetOvercast = 0f;
            WeatherType resolvedWeather = WeatherType.Clear;

            if (_isManualOverride)
            {
                resolvedWeather = _manualWeather;
                if (_manualWeather == WeatherType.RareRain)
                {
                    targetRain = 1.0f;
                    targetOvercast = 0.88f;
                }
                else if (_manualWeather == WeatherType.Overcast)
                {
                    targetRain = 0f;
                    targetOvercast = 0.48f;
                }
            }
            else if (HasScheduledRainToday)
            {
                float hours = GoldmoonGameState.Instance != null ? GoldmoonGameState.Instance.TimeOfDayHours : 7.0f;
                if (hours >= RainWindowStartHour && hours <= RainWindowEndHour)
                {
                    resolvedWeather = WeatherType.RareRain;
                    float fadeIn = Mathf.Clamp01((hours - RainWindowStartHour) / RainRampHours);
                    float fadeOut = Mathf.Clamp01((RainWindowEndHour - hours) / RainRampHours);
                    targetRain = Mathf.Clamp01(Mathf.Min(fadeIn, fadeOut));
                    targetOvercast = Mathf.Lerp(0.55f, 0.90f, targetRain);

                    if (!_rainToastShownToday && targetRain >= 0.25f)
                    {
                        _rainToastShownToday = true;
                        GoldmoonGameState.Instance?.ShowToast("Trời Hà Nội bất chợt đổ cơn mưa rào nhẹ — chạy xe cẩn thận nhé!");
                    }
                }
                else if (hours >= RainWindowStartHour - PrePostOvercastMarginHours &&
                         hours <= RainWindowEndHour + PrePostOvercastMarginHours)
                {
                    resolvedWeather = WeatherType.Overcast;
                    float distFromWindow = hours < RainWindowStartHour
                        ? RainWindowStartHour - hours
                        : hours - RainWindowEndHour;
                    float proximity = 1f - Mathf.Clamp01(distFromWindow / PrePostOvercastMarginHours);
                    targetOvercast = Mathf.Lerp(0.15f, 0.55f, proximity);
                }
            }
            else if (_dayHasMildOvercastOnly)
            {
                resolvedWeather = WeatherType.Overcast;
                targetOvercast = 0.35f;
            }

            CurrentWeather = resolvedWeather;

            if (immediate)
            {
                RainIntensity01 = targetRain;
                OvercastIntensity01 = targetOvercast;
            }
            else
            {
                float step = Time.deltaTime * 0.65f;
                RainIntensity01 = Mathf.MoveTowards(RainIntensity01, targetRain, step);
                OvercastIntensity01 = Mathf.MoveTowards(OvercastIntensity01, targetOvercast, step);
            }

            bool weatherEnumChanged = prevWeather != CurrentWeather;
            bool atmosphereChanged =
                Mathf.Abs(RainIntensity01 - _lastNotifiedRain) > 0.015f ||
                Mathf.Abs(OvercastIntensity01 - _lastNotifiedOvercast) > 0.015f;

            if (weatherEnumChanged || atmosphereChanged)
            {
                _lastNotifiedRain = RainIntensity01;
                _lastNotifiedOvercast = OvercastIntensity01;

                if (HanoiTimeOfDayLighting.Instance != null)
                {
                    HanoiTimeOfDayLighting.Instance.RefreshAtmosphereNow();
                }

                if (weatherEnumChanged)
                {
                    WeatherChanged?.Invoke();
                }
            }
        }

        private void UpdateRainAnchorAndEffects(float dt)
        {
            bool isIndoors = IsLocalPlayerIndoors();
            float outdoorRainFactor = isIndoors ? 0f : RainIntensity01;

            // 1. Mobile-friendly rain curtain anchored above active camera
            if (_rainParticles != null)
            {
                Camera activeCam = ResolveActiveCamera();
                if (activeCam != null)
                {
                    Vector3 camPos = activeCam.transform.position;
                    Vector3 flatFwd = activeCam.transform.forward;
                    flatFwd.y = 0f;
                    if (flatFwd.sqrMagnitude > 0.001f)
                    {
                        flatFwd.Normalize();
                    }
                    else
                    {
                        flatFwd = Vector3.forward;
                    }

                    _rainParticles.transform.position = camPos + flatFwd * 5.0f + Vector3.up * 13.5f;
                }

                var emission = _rainParticles.emission;
                if (outdoorRainFactor > 0.03f)
                {
                    emission.rateOverTime = 180f * outdoorRainFactor;
                    if (!_rainParticles.isPlaying)
                    {
                        _rainParticles.Play();
                    }
                }
                else
                {
                    emission.rateOverTime = 0f;
                    if (_rainParticles.isPlaying && _rainParticles.particleCount == 0)
                    {
                        _rainParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                    }
                }
            }

            // 2. Soft procedural filtered rain ambience (attenuated indoors for cozy atmosphere)
            if (_rainAudioSource != null && _rainAudioClip != null)
            {
                float targetVol = RainIntensity01 > 0.02f
                    ? 0.20f * RainIntensity01 * (isIndoors ? 0.35f : 1.0f)
                    : 0f;

                if (targetVol > 0.005f)
                {
                    if (!_rainAudioSource.isPlaying)
                    {
                        _rainAudioSource.volume = 0f;
                        _rainAudioSource.Play();
                    }
                    _rainAudioSource.volume = Mathf.MoveTowards(_rainAudioSource.volume, targetVol, dt * 0.45f);
                }
                else if (_rainAudioSource.isPlaying)
                {
                    _rainAudioSource.volume = Mathf.MoveTowards(_rainAudioSource.volume, 0f, dt * 0.6f);
                    if (_rainAudioSource.volume <= 0.002f)
                    {
                        _rainAudioSource.Stop();
                    }
                }
            }
        }

        private static bool IsLocalPlayerIndoors()
        {
            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (state != null && (state.IsOnFloor18 || state.IsInTower789Basement))
            {
                return true;
            }

            Camera cam = ResolveActiveCamera();
            if (cam == null)
            {
                return false;
            }

            Vector3 p = cam.transform.position;
            // High Floor 18 office or underground basement B1
            if (p.y >= 45f || p.y <= -1.5f)
            {
                return true;
            }

            // Inside Phú Đô Floor 4 room footprint
            if (p.y >= 8.5f && p.y <= 15.0f &&
                p.x >= -158f && p.x <= -142f &&
                p.z >= -143f && p.z <= -126f)
            {
                return true;
            }

            return false;
        }

        private static Camera ResolveActiveCamera()
        {
            if (NetworkPlayerController.LocalInstance != null &&
                NetworkPlayerController.LocalInstance.FirstPersonCamera != null &&
                NetworkPlayerController.LocalInstance.FirstPersonCamera.enabled)
            {
                return NetworkPlayerController.LocalInstance.FirstPersonCamera;
            }

            return Camera.main;
        }

        private void EnsureRainParticlesBuilt()
        {
            if (_rainParticles != null)
            {
                return;
            }

            GameObject go = new GameObject("HanoiRainCurtainParticles");
            go.transform.SetParent(transform, false);

            _rainParticles = go.AddComponent<ParticleSystem>();
            _rainParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = _rainParticles.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 220;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 0.95f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(18f, 24f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.075f);
            main.startColor = new Color(0.76f, 0.85f, 0.94f, 0.34f);
            main.gravityModifier = 0.25f;

            var emission = _rainParticles.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;

            var shape = _rainParticles.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(24f, 1.0f, 24f);
            shape.rotation = new Vector3(95f, 0f, 0f); // Emit downward with subtle wind slant

            var vel = _rainParticles.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-1.2f, -0.4f);
            vel.y = new ParticleSystem.MinMaxCurve(-2.5f, -1.5f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.8f, 0.8f);

            ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                psr.renderMode = ParticleSystemRenderMode.Stretch;
                psr.lengthScale = 6.2f;
                psr.velocityScale = 0.06f;
                psr.shadowCastingMode = ShadowCastingMode.Off;
                psr.receiveShadows = false;
                psr.sharedMaterial = CreateRainDropMaterial();
            }
        }

        private Material CreateRainDropMaterial()
        {
            if (_rainMaterial != null)
            {
                return _rainMaterial;
            }

            _rainDropTexture = CreateRainDropTexture();

            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Sprites/Default")
                ?? Shader.Find("Universal Render Pipeline/Unlit");

            _rainMaterial = new Material(shader) { name = "HanoiRainStreak_Runtime" };
            Color tint = new Color(0.82f, 0.90f, 0.98f, 0.42f);
            if (_rainMaterial.HasProperty(BaseColorProp)) _rainMaterial.SetColor(BaseColorProp, tint);
            if (_rainMaterial.HasProperty(ColorProp)) _rainMaterial.SetColor(ColorProp, tint);
            if (_rainMaterial.HasProperty(BaseMapProp)) _rainMaterial.SetTexture(BaseMapProp, _rainDropTexture);
            if (_rainMaterial.HasProperty(MainTexProp)) _rainMaterial.SetTexture(MainTexProp, _rainDropTexture);

            // Configure alpha blending safely on URP Particles/Unlit
            if (_rainMaterial.HasProperty("_Surface")) _rainMaterial.SetFloat("_Surface", 1f);
            if (_rainMaterial.HasProperty("_Blend")) _rainMaterial.SetFloat("_Blend", 0f);
            if (_rainMaterial.HasProperty("_SrcBlend")) _rainMaterial.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (_rainMaterial.HasProperty("_DstBlend")) _rainMaterial.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (_rainMaterial.HasProperty("_ZWrite")) _rainMaterial.SetFloat("_ZWrite", 0f);
            _rainMaterial.renderQueue = (int)RenderQueue.Transparent;
            _rainMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");

            return _rainMaterial;
        }

        private static Texture2D CreateRainDropTexture()
        {
            const int w = 8;
            const int h = 32;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "RainDropStreakTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color[] pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float ny = (float)y / (h - 1);
                // Tapered top tail -> brighter lower droplet tip
                float verticalAlpha = Mathf.Sin(ny * Mathf.PI) * Mathf.Lerp(0.35f, 1.0f, ny);
                for (int x = 0; x < w; x++)
                {
                    float nx = ((float)x / (w - 1)) * 2f - 1f;
                    float horizAlpha = Mathf.Clamp01(1f - nx * nx);
                    float a = Mathf.Clamp01(verticalAlpha * horizAlpha);
                    pixels[y * w + x] = new Color(1f, 1f, 1f, a);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private void EnsureRainAudioBuilt()
        {
            if (_rainAudioSource == null)
            {
                _rainAudioSource = gameObject.AddComponent<AudioSource>();
                _rainAudioSource.playOnAwake = false;
                _rainAudioSource.loop = true;
                _rainAudioSource.spatialBlend = 0f;
                _rainAudioSource.volume = 0f;
            }

            if (_rainAudioClip == null)
            {
                _rainAudioClip = CreateProceduralRainClip();
                _rainAudioSource.clip = _rainAudioClip;
            }
        }

        private static AudioClip CreateProceduralRainClip()
        {
            const int sampleRate = 22050;
            const float durationSeconds = 3.0f;
            int sampleCount = Mathf.RoundToInt(sampleRate * durationSeconds);
            float[] raw = new float[sampleCount];
            System.Random rng = new System.Random(789147);

            // Soft low-pass + gentle pink-like filtered white noise for calm natural rain wash
            float lp1 = 0f;
            float lp2 = 0f;
            float lpHi = 0f;
            for (int i = 0; i < sampleCount; i++)
            {
                float white = (float)(rng.NextDouble() * 2.0d - 1.0d);
                lp1 = lp1 * 0.88f + white * 0.12f;
                lp2 = lp2 * 0.96f + lp1 * 0.04f;
                lpHi = lpHi * 0.55f + white * 0.45f;

                // Blend warm rainfall bed (lp2) + soft raindrop patter (lpHi - lp1)
                float sample = (lp2 * 1.9f) + ((lpHi - lp1) * 0.28f);
                raw[i] = Mathf.Clamp(sample * 0.48f, -0.8f, 0.8f);
            }

            // Crossfade loop seam (last 0.25s blended smoothly into first 0.25s)
            int fadeSamples = Mathf.Min(sampleCount / 6, sampleRate / 4);
            for (int i = 0; i < fadeSamples; i++)
            {
                float t = (float)i / fadeSamples;
                int tailIdx = sampleCount - fadeSamples + i;
                raw[i] = Mathf.Lerp(raw[tailIdx], raw[i], t);
            }

            AudioClip clip = AudioClip.Create("HanoiRareRain_Procedural", sampleCount, 1, sampleRate, false);
            clip.SetData(raw, 0);
            return clip;
        }
    }
}
