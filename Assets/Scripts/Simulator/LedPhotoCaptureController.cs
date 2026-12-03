using System;
using System.Collections.Generic;
using PRJ3.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PRJ3.Simulator
{
    /// <summary>
    /// Controls the 1st-person phone camera viewfinder mode for capturing DOOH LED acceptance photos
    /// to send back to Goldmoon Media clients over Zalo/Email.
    /// Also drives <see cref="LedBillboardVisualAnimator"/> so the 4 giant Hanoi LED billboards
    /// glow and cycle smoothly through live DOOH ad slots.
    /// Uses Unity New Input System only (zero legacy UnityEngine.Input).
    /// </summary>
    public class LedPhotoCaptureController : MonoBehaviour
    {
        public static LedPhotoCaptureController Instance { get; private set; }

        [Header("Framing Thresholds")]
        [SerializeField] private float minCaptureDistance = 1.5f;
        [SerializeField] private float maxCaptureDistance = 68f;
        [SerializeField] private float maxAimAngleDegrees = 34f;
        [SerializeField] private float viewportMargin = 0.14f;

        public bool IsCameraModeActive { get; private set; }
        public LedScreenId ActiveTargetScreen { get; private set; }
        public Transform ActiveBillboardTransform { get; private set; }
        public bool IsTargetWellFramed { get; private set; }
        public string FramingHintText { get; private set; } = "HƯỚNG CAMERA VÀO MÀN LED";
        public float ShutterFlashAlpha { get; private set; }

        public event Action StateChanged;

        private readonly LedBillboardVisualAnimator _billboardAnimator = new LedBillboardVisualAnimator();
        private float _nextAutoDiscoverTime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
        }

        /// <summary>
        /// Returns the active singleton, locating or creating one safely if needed.
        /// </summary>
        public static LedPhotoCaptureController EnsureInstance()
        {
            if (Instance != null)
            {
                return Instance;
            }

            Instance = FindFirstObjectByType<LedPhotoCaptureController>();
            if (Instance == null)
            {
                GameObject go = new GameObject("LedPhotoCaptureController");
                Instance = go.AddComponent<LedPhotoCaptureController>();
            }

            return Instance;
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

        private void OnEnable()
        {
            InteractableStation.LedPhotoModeRequested += HandleStationPhotoModeRequested;
        }

        private void OnDisable()
        {
            InteractableStation.LedPhotoModeRequested -= HandleStationPhotoModeRequested;
        }

        private void OnDestroy()
        {
            _billboardAnimator.Dispose();
            if (Instance == this)
            {
                Instance = null;
            }
        }

        /// <summary>
        /// Explicitly registers an LED billboard screen face renderer for animated DOOH playback.
        /// </summary>
        public void RegisterBillboardSurface(LedScreenId screenId, Renderer screenRenderer)
        {
            _billboardAnimator.RegisterSurface(screenId, screenRenderer);
        }

        /// <summary>
        /// Enters phone photo capture mode aimed at the specified LED billboard.
        /// Idempotent if already active for the same screen and transform.
        /// </summary>
        public void EnterPhotoMode(LedScreenId screenId, Transform billboardTransform)
        {
            if (IsCameraModeActive &&
                ActiveTargetScreen == screenId &&
                ActiveBillboardTransform == billboardTransform)
            {
                return;
            }

            ActiveTargetScreen = screenId;
            ActiveBillboardTransform = billboardTransform != null
                ? billboardTransform
                : ResolveBillboardTransform(screenId);

            IsCameraModeActive = true;
            EvaluateFraming(notifyOnChange: false);
            StateChanged?.Invoke();
        }

        /// <summary>
        /// Exits phone photo capture mode cleanly.
        /// </summary>
        public void ExitPhotoMode()
        {
            if (!IsCameraModeActive)
            {
                return;
            }

            IsCameraModeActive = false;
            IsTargetWellFramed = false;
            ActiveBillboardTransform = null;
            FramingHintText = "HƯỚNG CAMERA VÀO MÀN LED";
            StateChanged?.Invoke();
        }

        /// <summary>
        /// Checks framing against the active LED screen, triggers brief camera flash feedback,
        /// and submits the acceptance photo to <see cref="GoldmoonGameState"/>.
        /// Exits photo mode automatically on successful acceptance.
        /// </summary>
        public bool TrySnapAcceptancePhoto(out string feedback)
        {
            if (!IsCameraModeActive)
            {
                feedback = "Hãy mở chế độ chụp ảnh tại màn LED trước!";
                return false;
            }

            EvaluateFraming(notifyOnChange: true);

            if (!IsTargetWellFramed)
            {
                feedback = $"Chưa căn rõ màn LED! ({FramingHintText})";
                return false;
            }

            ShutterFlashAlpha = 1f;
            StateChanged?.Invoke();

            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (state == null)
            {
                feedback = "Đã chụp ảnh màn LED thành công!";
                ExitPhotoMode();
                return true;
            }

            bool completed = state.CompleteLedPhotoAcceptance(ActiveTargetScreen, out feedback);
            if (completed)
            {
                ExitPhotoMode();
            }

            return completed;
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            if (ShutterFlashAlpha > 0f)
            {
                ShutterFlashAlpha = Mathf.MoveTowards(ShutterFlashAlpha, 0f, dt * 3.4f);
                if (ShutterFlashAlpha <= 0f)
                {
                    StateChanged?.Invoke();
                }
            }

            // Periodically auto-discover LED billboards in the scene so all 4 screens animate even if not manually registered
            if (Time.time >= _nextAutoDiscoverTime)
            {
                _nextAutoDiscoverTime = Time.time + 1.5f;
                _billboardAnimator.AutoDiscoverFromStations();
            }

            _billboardAnimator.Tick(dt, GoldmoonGameState.Instance);

            if (!IsCameraModeActive)
            {
                return;
            }

            // Allow closing viewfinder cleanly with Escape via New Input System
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                ExitPhotoMode();
                return;
            }

            EvaluateFraming(notifyOnChange: true);
        }

        private void HandleStationPhotoModeRequested(LedScreenId screenId, Transform billboardTransform)
        {
            EnterPhotoMode(screenId, billboardTransform);
        }

        private void EvaluateFraming(bool notifyOnChange)
        {
            bool prevFramed = IsTargetWellFramed;
            string prevHint = FramingHintText;

            Camera cam = GetActiveCamera();
            if (cam == null)
            {
                IsTargetWellFramed = false;
                FramingHintText = "KHÔNG TÌM THẤY CAMERA";
            }
            else
            {
                if (ActiveBillboardTransform == null)
                {
                    ActiveBillboardTransform = ResolveBillboardTransform(ActiveTargetScreen);
                }

                if (ActiveBillboardTransform == null)
                {
                    IsTargetWellFramed = false;
                    FramingHintText = "HƯỚNG CAMERA VÀO MÀN LED";
                }
                else
                {
                    Vector3 targetCenter = ResolveTargetWorldCenter(ActiveBillboardTransform);
                    Vector3 camPos = cam.transform.position;
                    Vector3 toTarget = targetCenter - camPos;
                    float dist = toTarget.magnitude;

                    if (dist < minCaptureDistance)
                    {
                        IsTargetWellFramed = false;
                        FramingHintText = "LÙI RA CHÚT ĐỂ THẤY TRỌN MÀN LED";
                    }
                    else if (dist > maxCaptureDistance)
                    {
                        IsTargetWellFramed = false;
                        FramingHintText = "TIẾN LẠI GẦN MÀN LED HƠN";
                    }
                    else
                    {
                        Vector3 viewport = cam.WorldToViewportPoint(targetCenter);
                        float aimAngle = Vector3.Angle(cam.transform.forward, toTarget / dist);

                        bool inFront = viewport.z > 0f;
                        bool insideFrame =
                            viewport.x >= viewportMargin &&
                            viewport.x <= (1f - viewportMargin) &&
                            viewport.y >= viewportMargin &&
                            viewport.y <= (1f - viewportMargin);
                        bool goodAngle = aimAngle <= maxAimAngleDegrees;

                        if (inFront && insideFrame && goodAngle)
                        {
                            IsTargetWellFramed = true;
                            FramingHintText = "ĐÃ CĂN RÕ MÀN LED";
                        }
                        else
                        {
                            IsTargetWellFramed = false;
                            if (!inFront)
                            {
                                FramingHintText = "XOAY CAMERA VỀ PHÍA MÀN LED";
                            }
                            else if (viewport.y > 1f - viewportMargin)
                            {
                                FramingHintText = "NGƯỚC CAMERA LÊN MÀN LED";
                            }
                            else if (viewport.y < viewportMargin)
                            {
                                FramingHintText = "HẠ CAMERA XUỐNG MÀN LED";
                            }
                            else
                            {
                                FramingHintText = "HƯỚNG CAMERA VÀO GIỮA MÀN LED";
                            }
                        }
                    }
                }
            }

            if (notifyOnChange && (prevFramed != IsTargetWellFramed || prevHint != FramingHintText))
            {
                StateChanged?.Invoke();
            }
        }

        private static Camera GetActiveCamera()
        {
            if (NetworkPlayerController.LocalInstance != null &&
                NetworkPlayerController.LocalInstance.FirstPersonCamera != null &&
                NetworkPlayerController.LocalInstance.FirstPersonCamera.enabled)
            {
                return NetworkPlayerController.LocalInstance.FirstPersonCamera;
            }

            return Camera.main;
        }

        private static Transform ResolveBillboardTransform(LedScreenId screenId)
        {
            InteractableStation station = InteractableStation.FindByType(StationType.LedBillboard, screenId);
            return station != null ? station.PhotoTargetTransform : null;
        }

        private static Vector3 ResolveTargetWorldCenter(Transform target)
        {
            if (target == null)
            {
                return Vector3.zero;
            }

            Renderer directRenderer = target.GetComponent<Renderer>();
            if (directRenderer != null)
            {
                return directRenderer.bounds.center;
            }

            Renderer[] childRenderers = target.GetComponentsInChildren<Renderer>();
            Renderer bestScreen = FindBestScreenRenderer(childRenderers);
            if (bestScreen != null)
            {
                return bestScreen.bounds.center;
            }

            return target.position;
        }

        internal static Renderer FindBestScreenRenderer(Renderer[] renderers)
        {
            if (renderers == null || renderers.Length == 0)
            {
                return null;
            }

            Renderer bestNamed = null;
            float bestNamedArea = -1f;
            Renderer largestFallback = null;
            float largestArea = -1f;

            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null)
                {
                    continue;
                }

                string lower = r.gameObject.name.ToLowerInvariant();
                Vector3 sz = r.bounds.size;
                float area = Mathf.Max(sz.x * sz.y, Mathf.Max(sz.z * sz.y, sz.x * sz.z));

                bool isStructural =
                    lower.Contains("pole") ||
                    lower.Contains("pillar") ||
                    lower.Contains("post") ||
                    lower.Contains("frame") ||
                    lower.Contains("bezel") ||
                    lower.Contains("stand") ||
                    lower.Contains("base") ||
                    lower.Contains("support");

                bool isScreenNamed =
                    lower.Contains("screen") ||
                    lower.Contains("face") ||
                    lower.Contains("display") ||
                    lower.Contains("panel") ||
                    lower.Contains("banner") ||
                    lower.Contains("glow") ||
                    (lower.Contains("led") && !isStructural);

                if (isScreenNamed && !isStructural && area > bestNamedArea)
                {
                    bestNamedArea = area;
                    bestNamed = r;
                }

                if (!isStructural && area > largestArea)
                {
                    largestArea = area;
                    largestFallback = r;
                }
            }

            return bestNamed ?? largestFallback ?? renderers[0];
        }
    }

    /// <summary>
    /// Helper animator driven by <see cref="LedPhotoCaptureController"/> that brings the 4 giant
    /// Goldmoon Media DOOH LED billboards alive with scrolling procedural ad banners and
    /// vibrant URP Lit emissive color cycling (zero pink shaders).
    /// </summary>
    [Serializable]
    public class LedBillboardVisualAnimator
    {
        private class TrackedBillboard
        {
            public LedScreenId ScreenId;
            public Renderer Renderer;
            public Material RuntimeMaterial;
            public float PhaseOffset;
            public float ScrollU;
        }

        private static readonly int BaseMapProp = Shader.PropertyToID("_BaseMap");
        private static readonly int MainTexProp = Shader.PropertyToID("_MainTex");
        private static readonly int BaseColorProp = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorProp = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorProp = Shader.PropertyToID("_EmissionColor");
        private static readonly int EmissionMapProp = Shader.PropertyToID("_EmissionMap");
        private static readonly int SmoothnessProp = Shader.PropertyToID("_Smoothness");

        // Authentic vibrant Hanoi DOOH brand slot color palettes (Goldmoon Gold, VinFast Cyan, RealEstate Amber, Banking Crimson)
        private static readonly Color[] CampaignColors =
        {
            new Color(1.00f, 0.76f, 0.18f, 1f), // Goldmoon Media Signature Gold
            new Color(0.16f, 0.78f, 0.98f, 1f), // EV / Tech Cyan
            new Color(0.95f, 0.28f, 0.34f, 1f), // Banking / Retail Crimson
            new Color(0.24f, 0.90f, 0.62f, 1f), // Smart City Emerald
            new Color(0.76f, 0.42f, 0.98f, 1f)  // Cosmetics / Luxury Violet
        };

        private readonly List<TrackedBillboard> _tracked = new List<TrackedBillboard>();
        private Texture2D _sharedAdTexture;
        private float _elapsed;

        public void RegisterSurface(LedScreenId screenId, Renderer screenRenderer)
        {
            if (screenRenderer == null)
            {
                return;
            }

            for (int i = 0; i < _tracked.Count; i++)
            {
                if (_tracked[i].Renderer == screenRenderer)
                {
                    return;
                }
            }

            EnsureSharedAdTexture();
            Material mat = CreateAnimatedBillboardMaterial(screenId);
            screenRenderer.sharedMaterial = mat;

            _tracked.Add(new TrackedBillboard
            {
                ScreenId = screenId,
                Renderer = screenRenderer,
                RuntimeMaterial = mat,
                PhaseOffset = ((int)screenId) * 1.45f,
                ScrollU = 0f
            });
        }

        public void AutoDiscoverFromStations()
        {
            List<InteractableStation> stations = InteractableStation.All;
            for (int i = 0; i < stations.Count; i++)
            {
                InteractableStation station = stations[i];
                if (station == null || !station.isActiveAndEnabled || station.StationType != StationType.LedBillboard)
                {
                    continue;
                }

                Renderer target = null;
                if (station.PhotoTargetTransform != null)
                {
                    target = station.PhotoTargetTransform.GetComponent<Renderer>();
                }

                if (target == null)
                {
                    Renderer[] renderers = station.GetComponentsInChildren<Renderer>();
                    target = LedPhotoCaptureController.FindBestScreenRenderer(renderers);
                }

                if (target != null)
                {
                    RegisterSurface(station.LedScreenId, target);
                }
            }
        }

        public void Tick(float deltaTime, GoldmoonGameState state)
        {
            if (_tracked.Count == 0)
            {
                return;
            }

            _elapsed += deltaTime;

            for (int i = _tracked.Count - 1; i >= 0; i--)
            {
                TrackedBillboard item = _tracked[i];
                if (item.Renderer == null || item.RuntimeMaterial == null)
                {
                    _tracked.RemoveAt(i);
                    continue;
                }

                // Cycle through DOOH ad campaigns smoothly every ~5.5 seconds
                float cyclePos = (_elapsed * 0.18f + item.PhaseOffset) % CampaignColors.Length;
                int idxA = Mathf.FloorToInt(cyclePos);
                int idxB = (idxA + 1) % CampaignColors.Length;
                float blend = Mathf.SmoothStep(0f, 1f, cyclePos - idxA);
                Color adTint = Color.Lerp(CampaignColors[idxA], CampaignColors[idxB], blend);

                bool hasPendingPhoto = state != null && state.GetPendingPhotoTaskForScreen(item.ScreenId) != null;
                float pulseSpeed = hasPendingPhoto ? 4.2f : 1.8f;
                float pulse = 0.88f + 0.18f * Mathf.Sin(_elapsed * pulseSpeed + item.PhaseOffset);
                float emissionBoost = hasPendingPhoto ? 2.55f : 1.75f;

                item.ScrollU = (item.ScrollU + deltaTime * 0.11f) % 1f;
                Vector2 offset = new Vector2(item.ScrollU, 0f);

                Material mat = item.RuntimeMaterial;
                if (mat.HasProperty(BaseMapProp))
                {
                    mat.SetTextureOffset(BaseMapProp, offset);
                }
                if (mat.HasProperty(MainTexProp))
                {
                    mat.SetTextureOffset(MainTexProp, offset);
                }
                if (mat.HasProperty(BaseColorProp))
                {
                    mat.SetColor(BaseColorProp, Color.Lerp(Color.white, adTint, 0.45f));
                }
                if (mat.HasProperty(ColorProp))
                {
                    mat.SetColor(ColorProp, Color.Lerp(Color.white, adTint, 0.45f));
                }
                if (mat.HasProperty(EmissionColorProp))
                {
                    mat.SetColor(EmissionColorProp, adTint * (emissionBoost * pulse));
                }
            }
        }

        public void Dispose()
        {
            for (int i = 0; i < _tracked.Count; i++)
            {
                if (_tracked[i].RuntimeMaterial != null)
                {
                    UnityEngine.Object.Destroy(_tracked[i].RuntimeMaterial);
                }
            }
            _tracked.Clear();

            if (_sharedAdTexture != null)
            {
                UnityEngine.Object.Destroy(_sharedAdTexture);
                _sharedAdTexture = null;
            }
        }

        private Material CreateAnimatedBillboardMaterial(LedScreenId screenId)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = new Material(shader)
            {
                name = $"GoldmoonLedScreen_{screenId}"
            };

            Color accent = CampaignColors[((int)screenId) % CampaignColors.Length];
            if (mat.HasProperty(BaseMapProp))
            {
                mat.SetTexture(BaseMapProp, _sharedAdTexture);
            }
            if (mat.HasProperty(MainTexProp))
            {
                mat.SetTexture(MainTexProp, _sharedAdTexture);
            }
            if (mat.HasProperty(BaseColorProp))
            {
                mat.SetColor(BaseColorProp, Color.white);
            }
            if (mat.HasProperty(ColorProp))
            {
                mat.SetColor(ColorProp, Color.white);
            }
            if (mat.HasProperty(SmoothnessProp))
            {
                mat.SetFloat(SmoothnessProp, 0.78f);
            }
            if (mat.HasProperty(EmissionColorProp))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor(EmissionColorProp, accent * 1.85f);
            }
            if (mat.HasProperty(EmissionMapProp))
            {
                mat.SetTexture(EmissionMapProp, _sharedAdTexture);
            }

            return mat;
        }

        private void EnsureSharedAdTexture()
        {
            if (_sharedAdTexture != null)
            {
                return;
            }

            const int width = 256;
            const int height = 128;
            _sharedAdTexture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "GoldmoonDoohBannerTex",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };

            Color[] pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                float v = y / (float)(height - 1);
                for (int x = 0; x < width; x++)
                {
                    float u = x / (float)(width - 1);

                    // Clean modern DOOH LED grid with bright diagonal brand ribbons & Goldmoon framing bars
                    Color bg = Color.Lerp(new Color(0.10f, 0.14f, 0.24f, 1f), new Color(0.22f, 0.28f, 0.42f, 1f), v);

                    // Top & bottom glowing Goldmoon header/footer strips
                    if (v < 0.11f || v > 0.89f)
                    {
                        bg = new Color(0.98f, 0.94f, 0.82f, 1f);
                    }
                    else
                    {
                        // Scrolling geometric ad panels + diagonal motion ribbons
                        float diag = Mathf.Repeat(u * 2f + v * 0.45f, 1f);
                        if (diag > 0.08f && diag < 0.26f)
                        {
                            bg = Color.Lerp(bg, Color.white, 0.72f);
                        }
                        else if (diag > 0.52f && diag < 0.64f)
                        {
                            bg = Color.Lerp(bg, new Color(0.95f, 0.88f, 0.65f, 1f), 0.58f);
                        }

                        // Subtle horizontal headline bars to evoke high-impact DOOH ad typography
                        bool headlineBand =
                            (v > 0.54f && v < 0.70f && Mathf.Repeat(u * 3f, 1f) > 0.12f && Mathf.Repeat(u * 3f, 1f) < 0.82f) ||
                            (v > 0.28f && v < 0.40f && Mathf.Repeat(u * 3f + 0.15f, 1f) > 0.18f && Mathf.Repeat(u * 3f + 0.15f, 1f) < 0.74f);
                        if (headlineBand)
                        {
                            bg = Color.Lerp(bg, Color.white, 0.80f);
                        }
                    }

                    // Crisp micro LED pixel matrix texture feel
                    if ((x % 4 == 0) || (y % 4 == 0))
                    {
                        bg *= 0.86f;
                        bg.a = 1f;
                    }

                    pixels[y * width + x] = bg;
                }
            }

            _sharedAdTexture.SetPixels(pixels);
            _sharedAdTexture.Apply(false, false);
        }
    }
}
