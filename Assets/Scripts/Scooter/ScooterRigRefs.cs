using System;
using UnityEngine;
using UnityEngine.UI;

namespace PRJ3.Scooter
{
    /// <summary>
    /// Authentic Vietnamese Honda motorbike silhouettes available in the Hanoi co-op world.
    /// </summary>
    public enum BikeModelType
    {
        HondaVision = 0,
        HondaAirBlade = 1,
        HondaWave = 2
    }

    /// <summary>
    /// Holds transform and renderer references for a procedurally constructed motorbike.
    /// Kept in its own file so Unity serializes the script reference cleanly on prefabs and scene instances.
    /// </summary>
    public class ScooterRigRefs : MonoBehaviour
    {
        [Header("Bike Identity")]
        public BikeModelType ModelType = BikeModelType.HondaVision;
        public string OwnerDisplayLabel = "Honda Vision (Mạnh)";
        public string LicensePlateText = "29-E2 789.01";

        [Header("Core Rig Anchors")]
        public Transform BodyVisualRoot;
        public Transform HandlebarPivot;
        public Transform LeftHandGrip;
        public Transform RightHandGrip;
        public Transform ThrottleGripVisual;
        public Transform LeftBrakeLeverPivot;
        public Transform RightBrakeLeverPivot;
        public Transform FrontWheel;
        public Transform RearWheel;
        public Transform SeatPoint;
        public Transform FirstPersonEyeAnchor;
        public Transform DismountPointLeft;
        public Transform DismountPointRight;
        public Renderer BodyPaintRenderer;

        // Optional visual accents driven by NetworkScooter
        public Renderer[] AdditionalPaintRenderers;
        public Transform DashSpeedBarFill;
        public Renderer TaillightRenderer;

        [Header("Lighting & Live Dashboard")]
        public Light HeadlightSpot;
        public Renderer HeadlightLensRenderer;
        public Renderer[] AdditionalHeadlightLensRenderers;
        public Renderer DaytimeRunningLightRenderer;
        public Transform DashboardLcdAnchor;
        public Transform LicensePlateTextAnchor;

        /// <summary>Runtime-only live LCD dashboard (built lazily in Play Mode, never serialized).</summary>
        [NonSerialized] public ScooterDigitalDashboard Dashboard;

        [NonSerialized] private bool _plateLabelBuilt;
        [NonSerialized] private string _renderedPlateText;

        /// <summary>
        /// Builds (once) and returns the runtime World-Space uGUI LCD dashboard mounted on the handlebar cowl.
        /// Returns null outside Play Mode or when the rig has no dashboard anchor.
        /// </summary>
        public ScooterDigitalDashboard EnsureDashboard()
        {
            if (!Application.isPlaying)
            {
                return null;
            }

            if (Dashboard == null && DashboardLcdAnchor != null)
            {
                Dashboard = ScooterDigitalDashboard.Build(DashboardLcdAnchor);
            }

            string desiredPlate = string.IsNullOrWhiteSpace(LicensePlateText) ? "29-E2 789.01" : LicensePlateText;
            if ((!_plateLabelBuilt || !string.Equals(_renderedPlateText, desiredPlate, StringComparison.Ordinal)) && LicensePlateTextAnchor != null)
            {
                _plateLabelBuilt = true;
                _renderedPlateText = desiredPlate;
                ScooterDigitalDashboard.BuildLicensePlateLabel(LicensePlateTextAnchor, desiredPlate);
            }

            return Dashboard;
        }

        /// <summary>
        /// Updates <see cref="LicensePlateText"/> and immediately refreshes the runtime World-Space plate label if playing.
        /// </summary>
        public void RefreshLicensePlateLabel(string plateText)
        {
            LicensePlateText = string.IsNullOrWhiteSpace(plateText) ? "29-E2 789.01" : plateText;
            if (Application.isPlaying && LicensePlateTextAnchor != null)
            {
                _plateLabelBuilt = true;
                _renderedPlateText = LicensePlateText;
                ScooterDigitalDashboard.BuildLicensePlateLabel(LicensePlateTextAnchor, LicensePlateText);
            }
            else
            {
                _plateLabelBuilt = false;
                _renderedPlateText = null;
            }
        }
    }

    /// <summary>
    /// Live digital LCD speedometer cluster built from a tiny World-Space uGUI Canvas (LegacyRuntime font,
    /// zero TMP dependency). Shows KM/H, 10-segment power bar, odometer, clock, fuel, turn signals,
    /// brake and headlight indicators. Plain C# helper (not a MonoBehaviour) so prefab serialization stays clean.
    /// </summary>
    public sealed class ScooterDigitalDashboard
    {
        public const string CanvasObjectName = "LcdDashboardCanvas";
        public const float CanvasScale = 0.0007f;
        public const float CanvasWidth = 290f;
        public const float CanvasHeight = 140f;
        public const int PowerSegmentCount = 10;
        public const int FuelSegmentCount = 5;

        private static readonly Color LcdBackColor = new Color(0.015f, 0.03f, 0.045f, 0.96f);
        private static readonly Color LcdFrameColor = new Color(0.20f, 0.85f, 0.95f, 0.30f);
        private static readonly Color SpeedColor = new Color(0.72f, 0.98f, 1.00f, 1f);
        private static readonly Color LabelColor = new Color(0.55f, 0.80f, 0.88f, 1f);
        private static readonly Color WhiteText = new Color(0.94f, 0.97f, 1.00f, 1f);
        private static readonly Color SegmentOff = new Color(0.10f, 0.15f, 0.17f, 1f);
        private static readonly Color SegmentGreen = new Color(0.18f, 0.95f, 0.52f, 1f);
        private static readonly Color SegmentAmber = new Color(1.00f, 0.74f, 0.14f, 1f);
        private static readonly Color SegmentRed = new Color(1.00f, 0.24f, 0.20f, 1f);
        private static readonly Color SignalOn = new Color(0.25f, 1.00f, 0.42f, 1f);
        private static readonly Color SignalOff = new Color(0.10f, 0.20f, 0.13f, 1f);
        private static readonly Color BrakeOn = new Color(1.00f, 0.22f, 0.18f, 1f);
        private static readonly Color BrakeOff = new Color(0.24f, 0.10f, 0.10f, 1f);
        private static readonly Color HeadlightOn = new Color(0.30f, 0.62f, 1.00f, 1f);
        private static readonly Color HeadlightOff = new Color(0.10f, 0.14f, 0.22f, 1f);
        private static readonly Color FuelOn = new Color(0.95f, 0.96f, 0.98f, 1f);

        public Canvas Canvas { get; private set; }
        public Transform Root { get; private set; }

        /// <summary>Fuel level 0..1 shown on the E [|||||] F bar.</summary>
        public float FuelLevel01 { get; set; } = 1f;

        // Last rendered values (read-only diagnostics for automated Play Mode verification)
        public int DisplayedSpeedKmh { get; private set; } = -1;
        public int LitPowerSegments { get; private set; } = -1;
        public int LitFuelSegments { get; private set; } = -1;
        public bool IsLowFuelWarningActive { get; private set; }
        public bool IsOutOfFuelWarningActive { get; private set; }
        public string DisplayedOdometerText { get; private set; } = string.Empty;
        public string DisplayedClockText { get; private set; } = string.Empty;
        public bool LeftSignalLit { get; private set; }
        public bool RightSignalLit { get; private set; }
        public bool BrakeLit { get; private set; }
        public bool HeadlightIconLit { get; private set; }

        private Text _speedText;
        private Text _odoText;
        private Text _clockText;
        private Text _leftSignal;
        private Text _rightSignal;
        private Text _brakeText;
        private Text _headlightD;
        private Text _fuelFLabel;
        private Text _fuelELabel;
        private Image _outOfFuelBadgeBg;
        private Text _outOfFuelText;
        private Image[] _headlightBeams;
        private Image[] _powerSegments;
        private Image[] _fuelSegments;
        private int _litFuel = -1;
        private int _odoTenths = int.MinValue;
        private bool _wasLowFuelVisual;
        private bool _lastFuelBlinkState;

        private ScooterDigitalDashboard()
        {
        }

        /// <summary>
        /// Builds the LCD canvas under <paramref name="anchor"/>. The anchor's +Z must point from the rider's eye
        /// toward the screen (World-Space UI is viewed along its forward axis).
        /// </summary>
        public static ScooterDigitalDashboard Build(Transform anchor)
        {
            if (anchor == null)
            {
                return null;
            }

            Transform stale = anchor.Find(CanvasObjectName);
            if (stale != null)
            {
                stale.name = CanvasObjectName + "_Stale";
                UnityEngine.Object.Destroy(stale.gameObject);
            }

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            ScooterDigitalDashboard dash = new ScooterDigitalDashboard();

            GameObject canvasGo = new GameObject(CanvasObjectName, typeof(RectTransform));
            canvasGo.layer = anchor.gameObject.layer;
            RectTransform canvasRt = canvasGo.GetComponent<RectTransform>();
            canvasRt.SetParent(anchor, false);
            canvasRt.localPosition = Vector3.zero;
            canvasRt.localRotation = Quaternion.identity;
            canvasRt.localScale = Vector3.one * CanvasScale;
            canvasRt.sizeDelta = new Vector2(CanvasWidth, CanvasHeight);

            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 5;
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 3f;
            scaler.referencePixelsPerUnit = 100f;

            dash.Canvas = canvas;
            dash.Root = canvasGo.transform;

            // Glass frame + dark LCD background
            CreateImage("LcdFrame", canvasRt, Vector2.zero, new Vector2(CanvasWidth, CanvasHeight), LcdFrameColor);
            CreateImage("LcdBack", canvasRt, Vector2.zero, new Vector2(CanvasWidth - 6f, CanvasHeight - 6f), LcdBackColor);
            CreateImage("LcdTopSheen", canvasRt, new Vector2(0f, 50f), new Vector2(CanvasWidth - 14f, 26f), new Color(1f, 1f, 1f, 0.035f));
            CreateImage("DividerTop", canvasRt, new Vector2(0f, 33f), new Vector2(CanvasWidth - 26f, 1.5f), new Color(0.3f, 0.75f, 0.85f, 0.25f));
            CreateImage("DividerBottom", canvasRt, new Vector2(0f, -36f), new Vector2(CanvasWidth - 26f, 1.5f), new Color(0.3f, 0.75f, 0.85f, 0.25f));

            // Top row: turn signals + 10-segment power bar
            dash._leftSignal = CreateText("LeftSignal", canvasRt, font, "<", 34, new Vector2(-128f, 50f), new Vector2(30f, 34f), TextAnchor.MiddleCenter, SignalOff, FontStyle.Bold);
            dash._rightSignal = CreateText("RightSignal", canvasRt, font, ">", 34, new Vector2(128f, 50f), new Vector2(30f, 34f), TextAnchor.MiddleCenter, SignalOff, FontStyle.Bold);

            dash._powerSegments = new Image[PowerSegmentCount];
            const float segW = 17f;
            const float segGap = 3.2f;
            float barStart = -((PowerSegmentCount * segW) + ((PowerSegmentCount - 1) * segGap)) * 0.5f + segW * 0.5f;
            for (int i = 0; i < PowerSegmentCount; i++)
            {
                float h = 9f + i * 1.3f;
                Vector2 pos = new Vector2(barStart + i * (segW + segGap), 44f + h * 0.5f);
                dash._powerSegments[i] = CreateImage("PowerSeg" + i, canvasRt, pos, new Vector2(segW, h), SegmentOff);
            }
            CreateText("PwrLabel", canvasRt, font, "PWR", 11, new Vector2(-82f, 38f), new Vector2(40f, 14f), TextAnchor.MiddleLeft, LabelColor, FontStyle.Normal);
            CreateText("RpmLabel", canvasRt, font, "x1000", 11, new Vector2(84f, 38f), new Vector2(46f, 14f), TextAnchor.MiddleRight, LabelColor, FontStyle.Normal);

            // Middle row: BRK + big speed + km/h + headlight icon
            dash._brakeText = CreateText("BrakeIndicator", canvasRt, font, "BRK", 17, new Vector2(-114f, 2f), new Vector2(50f, 22f), TextAnchor.MiddleCenter, BrakeOff, FontStyle.Bold);
            dash._speedText = CreateText("SpeedValue", canvasRt, font, "00", 66, new Vector2(-14f, 1f), new Vector2(130f, 70f), TextAnchor.MiddleCenter, SpeedColor, FontStyle.Bold);
            Outline glow = dash._speedText.gameObject.AddComponent<Outline>();
            glow.effectColor = new Color(0.1f, 0.85f, 1f, 0.28f);
            glow.effectDistance = new Vector2(1.2f, -1.2f);
            CreateText("SpeedUnit", canvasRt, font, "km/h", 16, new Vector2(66f, -14f), new Vector2(50f, 20f), TextAnchor.MiddleLeft, LabelColor, FontStyle.Bold);

            // Headlight icon: "D" lamp + three beam bars
            dash._headlightD = CreateText("HeadlightIcon", canvasRt, font, "D", 20, new Vector2(124f, 4f), new Vector2(18f, 24f), TextAnchor.MiddleCenter, HeadlightOff, FontStyle.Bold);
            dash._headlightBeams = new Image[3];
            for (int i = 0; i < 3; i++)
            {
                dash._headlightBeams[i] = CreateImage("HeadlightBeam" + i, canvasRt, new Vector2(108f, 10f - i * 6f), new Vector2(11f, 2.6f), HeadlightOff);
            }

            // Out-of-fuel warning pill ("HẾT XĂNG") below BRK on the left-middle strip (hidden until fuel <= 0.1%)
            dash._outOfFuelBadgeBg = CreateImage("OutOfFuelBg", canvasRt, new Vector2(-97f, -21f), new Vector2(82f, 20f), new Color(0.55f, 0.06f, 0.06f, 0.94f));
            dash._outOfFuelText = CreateText("OutOfFuelLabel", canvasRt, font, "HẾT XĂNG", 13, new Vector2(-97f, -21f), new Vector2(80f, 18f), TextAnchor.MiddleCenter, SegmentRed, FontStyle.Bold);
            dash._outOfFuelBadgeBg.gameObject.SetActive(false);
            dash._outOfFuelText.gameObject.SetActive(false);

            // Bottom row: ODO + clock + fuel E [|||||] F
            dash._odoText = CreateText("Odometer", canvasRt, font, "ODO 000.0 km", 15, new Vector2(-88f, -52f), new Vector2(110f, 20f), TextAnchor.MiddleLeft, WhiteText, FontStyle.Normal);
            dash._clockText = CreateText("Clock", canvasRt, font, "07:00", 19, new Vector2(4f, -52f), new Vector2(64f, 22f), TextAnchor.MiddleCenter, WhiteText, FontStyle.Bold);
            dash._fuelELabel = CreateText("FuelE", canvasRt, font, "E", 14, new Vector2(70f, -52f), new Vector2(12f, 18f), TextAnchor.MiddleCenter, LabelColor, FontStyle.Bold);
            dash._fuelFLabel = CreateText("FuelF", canvasRt, font, "F", 14, new Vector2(133f, -52f), new Vector2(12f, 18f), TextAnchor.MiddleCenter, LabelColor, FontStyle.Bold);
            dash._fuelSegments = new Image[FuelSegmentCount];
            for (int i = 0; i < FuelSegmentCount; i++)
            {
                dash._fuelSegments[i] = CreateImage("FuelSeg" + i, canvasRt, new Vector2(83f + i * 9.5f, -52f), new Vector2(6.5f, 13f), SegmentOff);
            }

            dash.UpdateDashboard(0f, 0f, 0f, 0f, 0f, "07:00", false, 1f);
            return dash;
        }

        /// <summary>
        /// Refreshes every live LCD element. Text is only rebuilt when the rendered value changes (GC-friendly on mobile).
        /// </summary>
        public void UpdateDashboard(float speedKmh, float throttle, float brake, float steer, float odometerKm, string clockText, bool headlightOn, float fuelPercent01 = 1f)
        {
            if (Root == null)
            {
                return;
            }

            // 1. Big digital KM/H (00..67)
            int kmh = Mathf.Clamp(Mathf.RoundToInt(Mathf.Abs(speedKmh)), 0, 99);
            if (kmh != DisplayedSpeedKmh && _speedText != null)
            {
                DisplayedSpeedKmh = kmh;
                _speedText.text = kmh.ToString("00");
            }

            // 2. 10-segment power bar: emerald -> amber -> red with throttle & speed
            float speedNorm = Mathf.Clamp01(Mathf.Abs(speedKmh) / 67f);
            float power = Mathf.Clamp01(0.08f + Mathf.Clamp01(throttle) * 0.52f + speedNorm * 0.48f);
            int lit = Mathf.Clamp(Mathf.CeilToInt(power * PowerSegmentCount - 0.001f), 1, PowerSegmentCount);
            if (lit != LitPowerSegments && _powerSegments != null)
            {
                LitPowerSegments = lit;
                for (int i = 0; i < _powerSegments.Length; i++)
                {
                    if (_powerSegments[i] == null)
                    {
                        continue;
                    }

                    Color on = i < 6 ? SegmentGreen : (i < 8 ? SegmentAmber : SegmentRed);
                    _powerSegments[i].color = i < lit ? on : SegmentOff;
                }
            }

            // 3. Odometer
            int tenths = Mathf.FloorToInt(Mathf.Max(0f, odometerKm) * 10f);
            if (tenths != _odoTenths && _odoText != null)
            {
                _odoTenths = tenths;
                float shown = (tenths % 100000) / 10f;
                DisplayedOdometerText = "ODO " + shown.ToString("000.0", System.Globalization.CultureInfo.InvariantCulture) + " km";
                _odoText.text = DisplayedOdometerText;
            }

            // 4. Clock
            string clock = string.IsNullOrEmpty(clockText) ? "--:--" : clockText;
            if (!string.Equals(clock, DisplayedClockText, StringComparison.Ordinal) && _clockText != null)
            {
                DisplayedClockText = clock;
                _clockText.text = clock;
            }

            // 5. Fuel E [|||||] F with live low-fuel amber/red blink (<= 15%) & empty "HẾT XĂNG" (<= 0.1%)
            float clampedFuel01 = Mathf.Clamp01(fuelPercent01);
            FuelLevel01 = clampedFuel01;
            bool isOutOfFuel = clampedFuel01 <= 0.001f;
            bool isLowFuel = clampedFuel01 <= 0.15f;
            int fuelLit = isOutOfFuel
                ? 0
                : Mathf.Clamp(Mathf.CeilToInt(clampedFuel01 * FuelSegmentCount - 0.0001f), 1, FuelSegmentCount);
            bool fuelBlinkOn = Mathf.Repeat(Time.time, 0.56f) < 0.30f;

            IsLowFuelWarningActive = isLowFuel;
            IsOutOfFuelWarningActive = isOutOfFuel;
            LitFuelSegments = fuelLit;

            bool needsFuelRefresh =
                fuelLit != _litFuel ||
                isLowFuel != _wasLowFuelVisual ||
                (isLowFuel && fuelBlinkOn != _lastFuelBlinkState);

            if (needsFuelRefresh)
            {
                _litFuel = fuelLit;
                _wasLowFuelVisual = isLowFuel;
                _lastFuelBlinkState = fuelBlinkOn;

                if (_fuelSegments != null)
                {
                    Color barColor = FuelOn;
                    if (isLowFuel)
                    {
                        barColor = (clampedFuel01 <= 0.08f || !fuelBlinkOn) ? SegmentRed : SegmentAmber;
                    }
                    else if (fuelLit <= 2)
                    {
                        barColor = SegmentAmber;
                    }

                    for (int i = 0; i < _fuelSegments.Length; i++)
                    {
                        if (_fuelSegments[i] != null)
                        {
                            _fuelSegments[i].color = i < fuelLit ? barColor : SegmentOff;
                        }
                    }
                }

                if (_fuelFLabel != null)
                {
                    if (isOutOfFuel)
                    {
                        _fuelFLabel.color = fuelBlinkOn ? SegmentRed : BrakeOff;
                    }
                    else if (isLowFuel)
                    {
                        _fuelFLabel.color = fuelBlinkOn ? SegmentAmber : SegmentRed;
                    }
                    else
                    {
                        _fuelFLabel.color = LabelColor;
                    }
                }

                if (_fuelELabel != null)
                {
                    if (isOutOfFuel)
                    {
                        _fuelELabel.color = SegmentRed;
                    }
                    else if (isLowFuel)
                    {
                        _fuelELabel.color = fuelBlinkOn ? SegmentRed : SegmentAmber;
                    }
                    else
                    {
                        _fuelELabel.color = LabelColor;
                    }
                }

                if (_outOfFuelBadgeBg != null && _outOfFuelBadgeBg.gameObject.activeSelf != isOutOfFuel)
                {
                    _outOfFuelBadgeBg.gameObject.SetActive(isOutOfFuel);
                }
                if (_outOfFuelText != null)
                {
                    if (_outOfFuelText.gameObject.activeSelf != isOutOfFuel)
                    {
                        _outOfFuelText.gameObject.SetActive(isOutOfFuel);
                    }
                    if (isOutOfFuel)
                    {
                        _outOfFuelText.color = fuelBlinkOn ? WhiteText : SegmentAmber;
                    }
                }
            }

            // 6. Blinking turn signals (~1.6 Hz) when steering past 0.25
            bool blinkPhase = Mathf.Repeat(Time.time, 0.62f) < 0.34f;
            bool leftOn = steer < -0.25f && blinkPhase;
            bool rightOn = steer > 0.25f && blinkPhase;
            if (leftOn != LeftSignalLit && _leftSignal != null)
            {
                LeftSignalLit = leftOn;
                _leftSignal.color = leftOn ? SignalOn : SignalOff;
            }
            if (rightOn != RightSignalLit && _rightSignal != null)
            {
                RightSignalLit = rightOn;
                _rightSignal.color = rightOn ? SignalOn : SignalOff;
            }

            // 7. BRK indicator
            bool brakeOn = brake > 0.05f;
            if (brakeOn != BrakeLit && _brakeText != null)
            {
                BrakeLit = brakeOn;
                _brakeText.color = brakeOn ? BrakeOn : BrakeOff;
            }

            // 8. Blue headlight icon
            if (headlightOn != HeadlightIconLit)
            {
                HeadlightIconLit = headlightOn;
                Color c = headlightOn ? HeadlightOn : HeadlightOff;
                if (_headlightD != null)
                {
                    _headlightD.color = c;
                }
                if (_headlightBeams != null)
                {
                    for (int i = 0; i < _headlightBeams.Length; i++)
                    {
                        if (_headlightBeams[i] != null)
                        {
                            _headlightBeams[i].color = c;
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Builds a tiny World-Space uGUI license plate label (e.g. "29-E2 789") under <paramref name="anchor"/>.
        /// </summary>
        public static void BuildLicensePlateLabel(Transform anchor, string plateText)
        {
            if (anchor == null)
            {
                return;
            }

            const string labelName = "LicensePlateCanvas";
            Transform stale = anchor.Find(labelName);
            if (stale != null)
            {
                stale.name = labelName + "_Stale";
                UnityEngine.Object.Destroy(stale.gameObject);
            }

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            GameObject go = new GameObject(labelName, typeof(RectTransform));
            go.layer = anchor.gameObject.layer;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(anchor, false);
            rt.localPosition = Vector3.zero;
            rt.localRotation = Quaternion.identity;
            rt.localScale = Vector3.one * 0.001f;
            rt.sizeDelta = new Vector2(170f, 100f);

            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 2f;

            string text = string.IsNullOrEmpty(plateText) ? "29-E2 789.01" : plateText;
            string top = text;
            string bottom = string.Empty;
            int split = text.IndexOf(' ');
            if (split > 0)
            {
                top = text.Substring(0, split);
                bottom = text.Substring(split + 1);
            }

            Color ink = new Color(0.06f, 0.07f, 0.09f, 1f);
            CreateText("PlateTop", rt, font, top, 34, new Vector2(0f, 22f), new Vector2(166f, 44f), TextAnchor.MiddleCenter, ink, FontStyle.Bold);
            CreateText("PlateBottom", rt, font, bottom, 34, new Vector2(0f, -23f), new Vector2(166f, 44f), TextAnchor.MiddleCenter, ink, FontStyle.Bold);
        }

        private static Image CreateImage(string name, RectTransform parent, Vector2 pos, Vector2 size, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Image img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private static Text CreateText(
            string name,
            RectTransform parent,
            Font font,
            string value,
            int fontSize,
            Vector2 pos,
            Vector2 size,
            TextAnchor alignment,
            Color color,
            FontStyle style)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Text t = go.AddComponent<Text>();
            t.font = font;
            t.text = value;
            t.fontSize = fontSize;
            t.fontStyle = style;
            t.alignment = alignment;
            t.color = color;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.supportRichText = false;
            return t;
        }
    }
}
