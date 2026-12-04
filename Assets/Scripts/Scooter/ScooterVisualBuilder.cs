using System.Collections.Generic;
using UnityEngine;

namespace PRJ3.Scooter
{
    /// <summary>
    /// Procedurally constructs a sleek, modern Vietnamese step-through scooter (SH Mode / Vespa / Lead inspired lines)
    /// from built-in primitives + URP Lit materials (prefab-safe: every mesh is a built-in asset, zero pink materials).
    /// Includes a V-crease front apron with vertical LED DRL, chrome-ringed projector headlight + real SpotLight,
    /// telescopic chrome forks, multi-spoke alloy rims, ribbed floorboard, two-tone saddle, grab rail, dual rear shocks,
    /// chrome-tipped muffler, LED tail-lamp, white "29-E2 789" plate, and a handlebar-mounted live LCD dashboard anchor.
    /// </summary>
    public static class ScooterVisualBuilder
    {
        private const string VisualRootName = "ScooterVisualRoot";
        private const float SteeringRakeDegrees = 18f;
        private const float WheelRadius = 0.28f;

        private static readonly int BaseColorProp = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorProp = Shader.PropertyToID("_Color");
        private static readonly int SmoothnessProp = Shader.PropertyToID("_Smoothness");
        private static readonly int GlossinessProp = Shader.PropertyToID("_Glossiness");
        private static readonly int MetallicProp = Shader.PropertyToID("_Metallic");
        private static readonly int EmissionColorProp = Shader.PropertyToID("_EmissionColor");

        /// <summary>
        /// Builds the scooter visual hierarchy under <paramref name="root"/>.
        /// Idempotent: returns existing <see cref="ScooterRigRefs"/> if already built (upgrading outdated rigs in Play Mode).
        /// </summary>
        public static ScooterRigRefs BuildMinimalistScooter(Transform root, Color bodyColor)
        {
            if (root == null)
            {
                return null;
            }

            Transform existingVisual = root.Find(VisualRootName);
            ScooterRigRefs existingRefs = root.GetComponent<ScooterRigRefs>();
            bool isOutdatedRig = existingRefs != null && existingRefs.DashboardLcdAnchor == null;

            if (existingVisual != null && existingRefs != null && !(isOutdatedRig && Application.isPlaying))
            {
                ApplyBodyColor(existingRefs, bodyColor);
                return existingRefs;
            }

            if (existingVisual != null)
            {
                existingVisual.name = VisualRootName + "_Outdated";
                SafeDestroy(existingVisual.gameObject);
            }

            DestroyNamedChild(root, "DismountPointLeft");
            DestroyNamedChild(root, "DismountPointRight");

            ScooterRigRefs refs = existingRefs != null ? existingRefs : root.gameObject.AddComponent<ScooterRigRefs>();
            refs.Dashboard = null;
            refs.DashSpeedBarFill = null;
            EnsureRootCollider(root.gameObject);

            // --- Materials (URP Lit with Standard fallback, zero pink shaders) ---
            Material bodyMat = CreateMaterial("ScooterBodyPaint", bodyColor, 0.08f, 0.66f);
            Material charcoalMat = CreateMaterial("ScooterCharcoal", new Color(0.12f, 0.13f, 0.15f, 1f), 0.10f, 0.34f);
            Material satinBlackMat = CreateMaterial("ScooterSatinBlack", new Color(0.07f, 0.075f, 0.085f, 1f), 0.20f, 0.52f);
            Material tireMat = CreateMaterial("ScooterTire", new Color(0.075f, 0.078f, 0.085f, 1f), 0.0f, 0.14f);
            Material seatMat = CreateMaterial("ScooterSeat", new Color(0.13f, 0.115f, 0.105f, 1f), 0.02f, 0.40f);
            Material seatAccentMat = CreateMaterial("ScooterSeatAccent", new Color(0.56f, 0.36f, 0.22f, 1f), 0.02f, 0.36f);
            Material alloyMat = CreateMaterial("ScooterAlloy", new Color(0.70f, 0.72f, 0.75f, 1f), 0.78f, 0.56f);
            Material chromeMat = CreateMaterial("ScooterChrome", new Color(0.86f, 0.88f, 0.90f, 1f), 0.95f, 0.93f);
            Material lcdGlassMat = CreateMaterial("ScooterLcdGlass", new Color(0.018f, 0.024f, 0.032f, 1f), 0.30f, 0.96f);
            Material mirrorGlassMat = CreateMaterial("ScooterMirrorGlass", new Color(0.66f, 0.76f, 0.84f, 1f), 0.88f, 0.94f);
            Material plateMat = CreateMaterial("ScooterPlateWhite", new Color(0.95f, 0.95f, 0.93f, 1f), 0.0f, 0.30f);
            Material amberLensMat = CreateMaterial("ScooterAmberLens", new Color(0.98f, 0.62f, 0.12f, 1f), 0.05f, 0.85f);
            Material redLensMat = CreateMaterial("ScooterRedLensHousing", new Color(0.45f, 0.05f, 0.06f, 1f), 0.10f, 0.88f);
            Material discMat = CreateMaterial("ScooterBrakeDisc", new Color(0.52f, 0.54f, 0.57f, 1f), 0.85f, 0.42f);
            Material caliperMat = CreateMaterial("ScooterCaliper", new Color(0.72f, 0.14f, 0.12f, 1f), 0.30f, 0.60f);
            Material headlightMat = CreateEmissiveMaterial("ScooterHeadlight", new Color(1f, 0.97f, 0.90f, 1f), new Color(1f, 0.95f, 0.80f, 1f) * 2.0f, 0.92f);
            Material drlMat = CreateEmissiveMaterial("ScooterDrlLed", new Color(0.92f, 0.98f, 1f, 1f), new Color(0.80f, 0.94f, 1f, 1f) * 2.6f, 0.90f);
            Material taillightMat = CreateEmissiveMaterial("ScooterTaillight", new Color(0.85f, 0.12f, 0.12f, 1f), new Color(0.95f, 0.12f, 0.12f, 1f) * 1.6f, 0.8f);
            Material throttleIndexMat = CreateMaterial("ScooterThrottleAccent", new Color(0.92f, 0.38f, 0.24f, 1f), 0.10f, 0.55f);

            List<Renderer> paintRenderers = new List<Renderer>();

            // Visual Root (leans into turns, rolls onto its side when crashed)
            Transform visualRoot = CreateEmpty(VisualRootName, root, Vector3.zero, Quaternion.identity);
            refs.BodyVisualRoot = visualRoot;

            // =====================================================================
            // 1. REAR WHEEL, CVT ENGINE CASE, SWINGARM, DUAL SHOCKS, MUFFLER
            // =====================================================================
            Transform rearWheel = BuildWheel("RearWheel", visualRoot, new Vector3(0f, WheelRadius, -0.62f), tireMat, alloyMat, satinBlackMat, chromeMat, null);
            refs.RearWheel = rearWheel;

            CreatePart("CvtEngineCase", PrimitiveType.Capsule, visualRoot, new Vector3(-0.115f, 0.29f, -0.40f), Quaternion.Euler(92f, 0f, 0f), new Vector3(0.095f, 0.23f, 0.15f), alloyMat);
            CreatePart("CvtCaseCover", PrimitiveType.Capsule, visualRoot, new Vector3(-0.162f, 0.295f, -0.42f), Quaternion.Euler(92f, 0f, 0f), new Vector3(0.012f, 0.17f, 0.11f), satinBlackMat);
            CreatePart("RearSwingarmRight", PrimitiveType.Cube, visualRoot, new Vector3(0.105f, 0.285f, -0.50f), Quaternion.Euler(4f, 0f, 0f), new Vector3(0.035f, 0.06f, 0.30f), satinBlackMat);
            CreatePart("RearAxleCap", PrimitiveType.Cylinder, visualRoot, new Vector3(0.118f, WheelRadius, -0.62f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.04f, 0.01f, 0.04f), chromeMat);

            BuildRearShock("RearShockLeft", visualRoot, new Vector3(-0.13f, 0.45f, -0.585f), chromeMat, charcoalMat, alloyMat);
            BuildRearShock("RearShockRight", visualRoot, new Vector3(0.13f, 0.45f, -0.585f), chromeMat, charcoalMat, alloyMat);

            // Angled chrome-tipped exhaust muffler (right side, rear end swept up 12 deg)
            Quaternion mufflerRot = Quaternion.Euler(102f, 0f, 0f);
            Vector3 mufflerAxis = mufflerRot * Vector3.up; // points forward/down
            Vector3 mufflerCenter = new Vector3(0.178f, 0.30f, -0.585f);
            CreatePart("ExhaustHeaderPipe", PrimitiveType.Cylinder, visualRoot, new Vector3(0.135f, 0.215f, -0.30f), Quaternion.Euler(70f, 0f, 0f), new Vector3(0.032f, 0.10f, 0.032f), satinBlackMat);
            CreatePart("MufflerBody", PrimitiveType.Capsule, visualRoot, mufflerCenter, mufflerRot, new Vector3(0.105f, 0.205f, 0.105f), satinBlackMat);
            CreatePart("MufflerHeatShield", PrimitiveType.Capsule, visualRoot, mufflerCenter + new Vector3(0.04f, 0.012f, 0f), mufflerRot, new Vector3(0.035f, 0.16f, 0.085f), chromeMat);
            CreatePart("MufflerChromeTip", PrimitiveType.Cylinder, visualRoot, mufflerCenter - mufflerAxis * 0.215f, mufflerRot, new Vector3(0.062f, 0.032f, 0.062f), chromeMat);
            CreatePart("MufflerTipBore", PrimitiveType.Cylinder, visualRoot, mufflerCenter - mufflerAxis * 0.235f, mufflerRot, new Vector3(0.040f, 0.022f, 0.040f), tireMat);

            // =====================================================================
            // 2. FLAT RIBBED FLOORBOARD, BELLY PAN & SIDE SKIRTS
            // =====================================================================
            CreatePart("LowerBellyPan", PrimitiveType.Capsule, visualRoot, new Vector3(0f, 0.19f, 0.04f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.34f, 0.44f, 0.10f), satinBlackMat);
            CreatePart("StepThroughFloorboard", PrimitiveType.Cube, visualRoot, new Vector3(0f, 0.24f, 0.08f), Quaternion.identity, new Vector3(0.42f, 0.030f, 0.58f), charcoalMat);
            CreatePart("FloorRubberMat", PrimitiveType.Cube, visualRoot, new Vector3(0f, 0.2555f, 0.08f), Quaternion.identity, new Vector3(0.34f, 0.004f, 0.50f), tireMat);
            for (int i = 0; i < 7; i++)
            {
                float x = -0.135f + i * 0.045f;
                CreatePart("FloorRib" + i, PrimitiveType.Cube, visualRoot, new Vector3(x, 0.259f, 0.08f), Quaternion.identity, new Vector3(0.016f, 0.006f, 0.46f), satinBlackMat);
            }
            paintRenderers.Add(CreatePart("FloorSideTrimLeft", PrimitiveType.Cube, visualRoot, new Vector3(-0.222f, 0.215f, 0.07f), Quaternion.identity, new Vector3(0.03f, 0.075f, 0.66f), bodyMat));
            paintRenderers.Add(CreatePart("FloorSideTrimRight", PrimitiveType.Cube, visualRoot, new Vector3(0.222f, 0.215f, 0.07f), Quaternion.identity, new Vector3(0.03f, 0.075f, 0.66f), bodyMat));
            CreatePart("FloorChromeLineLeft", PrimitiveType.Cube, visualRoot, new Vector3(-0.2385f, 0.236f, 0.07f), Quaternion.identity, new Vector3(0.004f, 0.008f, 0.62f), chromeMat);
            CreatePart("FloorChromeLineRight", PrimitiveType.Cube, visualRoot, new Vector3(0.2385f, 0.236f, 0.07f), Quaternion.identity, new Vector3(0.004f, 0.008f, 0.62f), chromeMat);

            // =====================================================================
            // 3. SCULPTED REAR BODY, TWO-TONE SADDLE, GRAB RAIL
            // =====================================================================
            Renderer primaryBodyRenderer = CreatePart("RearBodyCore", PrimitiveType.Capsule, visualRoot, new Vector3(0f, 0.50f, -0.40f), Quaternion.Euler(88f, 0f, 0f), new Vector3(0.34f, 0.38f, 0.33f), bodyMat);
            refs.BodyPaintRenderer = primaryBodyRenderer;
            paintRenderers.Add(primaryBodyRenderer);
            paintRenderers.Add(CreatePart("RearHipPanelLeft", PrimitiveType.Capsule, visualRoot, new Vector3(-0.148f, 0.47f, -0.43f), Quaternion.Euler(85f, 0f, 0f), new Vector3(0.11f, 0.31f, 0.27f), bodyMat));
            paintRenderers.Add(CreatePart("RearHipPanelRight", PrimitiveType.Capsule, visualRoot, new Vector3(0.148f, 0.47f, -0.43f), Quaternion.Euler(85f, 0f, 0f), new Vector3(0.11f, 0.31f, 0.27f), bodyMat));
            paintRenderers.Add(CreatePart("RearTailCowl", PrimitiveType.Capsule, visualRoot, new Vector3(0f, 0.585f, -0.73f), Quaternion.Euler(68f, 0f, 0f), new Vector3(0.22f, 0.12f, 0.15f), bodyMat));
            CreatePart("HipAccentStripeLeft", PrimitiveType.Cube, visualRoot, new Vector3(-0.193f, 0.50f, -0.44f), Quaternion.Euler(-6f, 0f, 0f), new Vector3(0.006f, 0.012f, 0.34f), chromeMat);
            CreatePart("HipAccentStripeRight", PrimitiveType.Cube, visualRoot, new Vector3(0.193f, 0.50f, -0.44f), Quaternion.Euler(-6f, 0f, 0f), new Vector3(0.006f, 0.012f, 0.34f), chromeMat);
            CreatePart("UnderSeatFrontPanel", PrimitiveType.Cube, visualRoot, new Vector3(0f, 0.45f, -0.135f), Quaternion.Euler(14f, 0f, 0f), new Vector3(0.32f, 0.36f, 0.06f), charcoalMat);

            // Contoured two-tone saddle (dark leather + cognac stitched center panel)
            CreatePart("SeatBase", PrimitiveType.Cube, visualRoot, new Vector3(0f, 0.676f, -0.35f), Quaternion.Euler(-2f, 0f, 0f), new Vector3(0.30f, 0.035f, 0.58f), satinBlackMat);
            CreatePart("SeatCushionMain", PrimitiveType.Capsule, visualRoot, new Vector3(0f, 0.722f, -0.31f), Quaternion.Euler(89f, 0f, 0f), new Vector3(0.30f, 0.27f, 0.105f), seatMat);
            CreatePart("SeatCenterPanel", PrimitiveType.Capsule, visualRoot, new Vector3(0f, 0.723f, -0.31f), Quaternion.Euler(89f, 0f, 0f), new Vector3(0.14f, 0.245f, 0.112f), seatAccentMat);
            CreatePart("SeatPillionStep", PrimitiveType.Capsule, visualRoot, new Vector3(0f, 0.745f, -0.56f), Quaternion.Euler(86f, 0f, 0f), new Vector3(0.28f, 0.13f, 0.11f), seatMat);
            CreatePart("SeatFrontNose", PrimitiveType.Capsule, visualRoot, new Vector3(0f, 0.712f, -0.07f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.095f, 0.13f, 0.11f), seatMat);

            // Chrome rear grab rail
            CreatePart("RearGrabRailLeft", PrimitiveType.Cylinder, visualRoot, new Vector3(-0.152f, 0.735f, -0.62f), Quaternion.Euler(82f, 0f, 0f), new Vector3(0.022f, 0.13f, 0.022f), chromeMat);
            CreatePart("RearGrabRailRight", PrimitiveType.Cylinder, visualRoot, new Vector3(0.152f, 0.735f, -0.62f), Quaternion.Euler(82f, 0f, 0f), new Vector3(0.022f, 0.13f, 0.022f), chromeMat);
            CreatePart("RearGrabRailBack", PrimitiveType.Capsule, visualRoot, new Vector3(0f, 0.752f, -0.75f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.024f, 0.165f, 0.024f), chromeMat);

            // Red LED tail-lamp + amber indicators
            CreatePart("TailLampHousing", PrimitiveType.Cube, visualRoot, new Vector3(0f, 0.612f, -0.835f), Quaternion.Euler(-14f, 0f, 0f), new Vector3(0.20f, 0.05f, 0.04f), redLensMat);
            refs.TaillightRenderer = CreatePart("TaillightStrip", PrimitiveType.Cube, visualRoot, new Vector3(0f, 0.612f, -0.852f), Quaternion.Euler(-14f, 0f, 0f), new Vector3(0.17f, 0.024f, 0.012f), taillightMat);
            CreatePart("RearIndicatorLeft", PrimitiveType.Cube, visualRoot, new Vector3(-0.122f, 0.60f, -0.818f), Quaternion.Euler(-14f, -18f, 0f), new Vector3(0.05f, 0.03f, 0.03f), amberLensMat);
            CreatePart("RearIndicatorRight", PrimitiveType.Cube, visualRoot, new Vector3(0.122f, 0.60f, -0.818f), Quaternion.Euler(-14f, 18f, 0f), new Vector3(0.05f, 0.03f, 0.03f), amberLensMat);

            // Rear hugger mudguard + white license plate (29-E2 789)
            CreatePart("RearMudguard", PrimitiveType.Cube, visualRoot, new Vector3(0f, 0.47f, -0.86f), Quaternion.Euler(-40f, 0f, 0f), new Vector3(0.15f, 0.20f, 0.022f), satinBlackMat);
            Quaternion plateRot = Quaternion.Euler(12f, 0f, 0f);
            Vector3 platePos = new Vector3(0f, 0.43f, -0.915f);
            CreatePart("LicensePlateFrame", PrimitiveType.Cube, visualRoot, platePos + plateRot * new Vector3(0f, 0f, 0.004f), plateRot, new Vector3(0.184f, 0.122f, 0.006f), satinBlackMat);
            CreatePart("LicensePlate", PrimitiveType.Cube, visualRoot, platePos, plateRot, new Vector3(0.172f, 0.110f, 0.005f), plateMat);
            refs.LicensePlateTextAnchor = CreateEmpty("LicensePlateTextAnchor", visualRoot, platePos + plateRot * new Vector3(0f, 0f, -0.0036f), plateRot);

            // =====================================================================
            // 4. SCULPTED V-CREASE FRONT APRON + VERTICAL LED DRL STRIP
            // =====================================================================
            // Raked front cover enclosing the steering column (bottom tucks just above the curved front mudguard)
            Transform apronFrame = CreateEmpty("FrontApronFrame", visualRoot, new Vector3(0f, 0.79f, 0.51f), Quaternion.Euler(-SteeringRakeDegrees, 0f, 0f));
            paintRenderers.Add(CreatePart("ApronPanelLeft", PrimitiveType.Cube, apronFrame, new Vector3(-0.1035f, 0f, -0.018f), Quaternion.Euler(0f, -10f, 0f), new Vector3(0.21f, 0.33f, 0.06f), bodyMat));
            paintRenderers.Add(CreatePart("ApronPanelRight", PrimitiveType.Cube, apronFrame, new Vector3(0.1035f, 0f, -0.018f), Quaternion.Euler(0f, 10f, 0f), new Vector3(0.21f, 0.33f, 0.06f), bodyMat));
            paintRenderers.Add(CreatePart("ApronEdgeLeft", PrimitiveType.Capsule, apronFrame, new Vector3(-0.198f, 0f, -0.052f), Quaternion.identity, new Vector3(0.065f, 0.18f, 0.07f), bodyMat));
            paintRenderers.Add(CreatePart("ApronEdgeRight", PrimitiveType.Capsule, apronFrame, new Vector3(0.198f, 0f, -0.052f), Quaternion.identity, new Vector3(0.065f, 0.18f, 0.07f), bodyMat));
            paintRenderers.Add(CreatePart("ApronTopNose", PrimitiveType.Capsule, apronFrame, new Vector3(0f, 0.165f, -0.035f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.09f, 0.20f, 0.09f), bodyMat));
            paintRenderers.Add(CreatePart("ApronBottomCurve", PrimitiveType.Capsule, apronFrame, new Vector3(0f, -0.165f, -0.04f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.08f, 0.20f, 0.08f), bodyMat));
            CreatePart("InnerKneePanel", PrimitiveType.Cube, apronFrame, new Vector3(0f, 0f, -0.075f), Quaternion.identity, new Vector3(0.37f, 0.33f, 0.03f), charcoalMat);
            CreatePart("InnerKneePocket", PrimitiveType.Cube, apronFrame, new Vector3(0.09f, 0.07f, -0.093f), Quaternion.identity, new Vector3(0.12f, 0.07f, 0.012f), satinBlackMat);

            // Vertical LED daytime running light strip along the V-crease + chrome emblem
            CreatePart("DrlChromeBezel", PrimitiveType.Cube, apronFrame, new Vector3(0f, 0.015f, 0.0275f), Quaternion.identity, new Vector3(0.036f, 0.27f, 0.010f), chromeMat);
            refs.DaytimeRunningLightRenderer = CreatePart("DrlLedStrip", PrimitiveType.Cube, apronFrame, new Vector3(0f, 0.015f, 0.0335f), Quaternion.identity, new Vector3(0.018f, 0.245f, 0.008f), drlMat);
            CreatePart("ApronEmblem", PrimitiveType.Cylinder, apronFrame, new Vector3(0f, -0.135f, 0.029f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.042f, 0.004f, 0.042f), chromeMat);
            CreatePart("FrontIndicatorLeft", PrimitiveType.Cube, apronFrame, new Vector3(-0.165f, 0.12f, 0.018f), Quaternion.Euler(0f, -14f, 0f), new Vector3(0.06f, 0.028f, 0.02f), amberLensMat);
            CreatePart("FrontIndicatorRight", PrimitiveType.Cube, apronFrame, new Vector3(0.165f, 0.12f, 0.018f), Quaternion.Euler(0f, 14f, 0f), new Vector3(0.06f, 0.028f, 0.02f), amberLensMat);

            // Lower front cover sweeping from the apron down behind the front tire into the floorboard
            paintRenderers.Add(CreatePart("LowerFrontCover", PrimitiveType.Cube, visualRoot, new Vector3(0f, 0.455f, 0.395f), Quaternion.Euler(15f, 0f, 0f), new Vector3(0.36f, 0.425f, 0.05f), bodyMat));
            CreatePart("HornGrille", PrimitiveType.Cube, visualRoot, new Vector3(0f, 0.36f, 0.395f), Quaternion.Euler(15f, 0f, 0f), new Vector3(0.12f, 0.06f, 0.054f), satinBlackMat);

            // =====================================================================
            // 5. STEERING COLUMN, TELESCOPIC FORKS, FRONT WHEEL & CURVED MUDGUARD
            // =====================================================================
            Quaternion handlebarBaseRot = Quaternion.Euler(-SteeringRakeDegrees, 0f, 0f);
            Transform handlebarPivot = CreateEmpty("HandlebarPivot", visualRoot, new Vector3(0f, 0.96f, 0.44f), handlebarBaseRot);
            refs.HandlebarPivot = handlebarPivot;

            CreatePart("SteeringStem", PrimitiveType.Cylinder, handlebarPivot, new Vector3(0f, -0.17f, 0f), Quaternion.identity, new Vector3(0.05f, 0.15f, 0.05f), satinBlackMat);
            CreatePart("ForkTopBridge", PrimitiveType.Cube, handlebarPivot, new Vector3(0f, -0.30f, 0.01f), Quaternion.identity, new Vector3(0.24f, 0.04f, 0.06f), alloyMat);
            for (int side = -1; side <= 1; side += 2)
            {
                float fx = side * 0.095f;
                string sideName = side < 0 ? "Left" : "Right";
                CreatePart("ForkTopCap" + sideName, PrimitiveType.Cylinder, handlebarPivot, new Vector3(fx, -0.272f, 0.015f), Quaternion.identity, new Vector3(0.038f, 0.012f, 0.038f), chromeMat);
                CreatePart("ForkStanchion" + sideName, PrimitiveType.Cylinder, handlebarPivot, new Vector3(fx, -0.44f, 0.015f), Quaternion.identity, new Vector3(0.034f, 0.125f, 0.034f), chromeMat);
                CreatePart("ForkDustSeal" + sideName, PrimitiveType.Cylinder, handlebarPivot, new Vector3(fx, -0.535f, 0.015f), Quaternion.identity, new Vector3(0.05f, 0.012f, 0.05f), tireMat);
                CreatePart("ForkSlider" + sideName, PrimitiveType.Cylinder, handlebarPivot, new Vector3(fx, -0.63f, 0.016f), Quaternion.identity, new Vector3(0.047f, 0.095f, 0.047f), satinBlackMat);
            }

            // Exact local position for FrontWheel so it sits at scooter (0, 0.28, +0.68) touching Y=0
            Vector3 frontWheelWorldDelta = new Vector3(0f, WheelRadius - 0.96f, 0.68f - 0.44f);
            Vector3 frontWheelLocalPos = Quaternion.Inverse(handlebarBaseRot) * frontWheelWorldDelta;
            Transform frontWheel = BuildWheel("FrontWheel", handlebarPivot, frontWheelLocalPos, tireMat, alloyMat, satinBlackMat, chromeMat, discMat);
            frontWheel.localRotation = Quaternion.Euler(SteeringRakeDegrees, 0f, 0f);
            refs.FrontWheel = frontWheel;

            // Level axle frame (non-spinning) for curved mudguard & brake caliper
            Transform frontAxleFrame = CreateEmpty("FrontAxleFrame", handlebarPivot, frontWheelLocalPos, Quaternion.Euler(SteeringRakeDegrees, 0f, 0f));
            float[] fenderAngles = { 40f, 6f, -24f };
            for (int i = 0; i < fenderAngles.Length; i++)
            {
                float a = fenderAngles[i];
                float rad = a * Mathf.Deg2Rad;
                Vector3 pos = new Vector3(0f, 0.318f * Mathf.Cos(rad), 0.318f * Mathf.Sin(rad));
                paintRenderers.Add(CreatePart("FrontMudguard" + i, PrimitiveType.Capsule, frontAxleFrame, pos, Quaternion.Euler(90f + a, 0f, 0f), new Vector3(0.15f, 0.115f, 0.045f), bodyMat));
            }
            CreatePart("FrontBrakeCaliper", PrimitiveType.Cube, frontAxleFrame, new Vector3(-0.082f, 0.075f, -0.075f), Quaternion.Euler(-40f, 0f, 0f), new Vector3(0.026f, 0.06f, 0.04f), caliperMat);
            CreatePart("FrontAxleCapLeft", PrimitiveType.Cylinder, frontAxleFrame, new Vector3(-0.098f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.036f, 0.008f, 0.036f), chromeMat);
            CreatePart("FrontAxleCapRight", PrimitiveType.Cylinder, frontAxleFrame, new Vector3(0.098f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.036f, 0.008f, 0.036f), chromeMat);

            // =====================================================================
            // 6. HANDLEBAR COWL, PROJECTOR HEADLIGHT + SPOTLIGHT, LIVE LCD DASHBOARD
            // =====================================================================
            Quaternion levelOnBarRot = Quaternion.Euler(SteeringRakeDegrees, 0f, 0f);
            Transform barLevel = CreateEmpty("BarLevelFrame", handlebarPivot, Vector3.zero, levelOnBarRot);

            paintRenderers.Add(CreatePart("HandlebarCowl", PrimitiveType.Capsule, barLevel, new Vector3(0f, 0.028f, 0.028f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.105f, 0.145f, 0.13f), bodyMat));
            CreatePart("HandlebarCowlRearCover", PrimitiveType.Cube, barLevel, new Vector3(0f, 0.022f, -0.028f), Quaternion.Euler(-12f, 0f, 0f), new Vector3(0.26f, 0.07f, 0.03f), satinBlackMat);

            // Round chrome-ringed projector headlight
            Quaternion lampRot = Quaternion.Euler(90f, 0f, 0f);
            paintRenderers.Add(CreatePart("HeadlightHousing", PrimitiveType.Cylinder, barLevel, new Vector3(0f, 0.026f, 0.098f), lampRot, new Vector3(0.122f, 0.026f, 0.122f), bodyMat));
            CreatePart("HeadlightChromeRing", PrimitiveType.Cylinder, barLevel, new Vector3(0f, 0.026f, 0.124f), lampRot, new Vector3(0.124f, 0.007f, 0.124f), chromeMat);
            refs.HeadlightLensRenderer = CreatePart("HeadlightLens", PrimitiveType.Cylinder, barLevel, new Vector3(0f, 0.026f, 0.1285f), lampRot, new Vector3(0.104f, 0.005f, 0.104f), headlightMat);
            CreatePart("HeadlightProjectorRing", PrimitiveType.Cylinder, barLevel, new Vector3(0f, 0.026f, 0.1325f), lampRot, new Vector3(0.062f, 0.004f, 0.062f), chromeMat);
            CreatePart("HeadlightProjectorEye", PrimitiveType.Sphere, barLevel, new Vector3(0f, 0.026f, 0.134f), Quaternion.identity, new Vector3(0.048f, 0.048f, 0.018f), headlightMat);

            GameObject spotGo = new GameObject("HeadlightSpot");
            spotGo.transform.SetParent(barLevel, false);
            spotGo.transform.localPosition = new Vector3(0f, 0.026f, 0.15f);
            spotGo.transform.localRotation = Quaternion.Euler(7f, 0f, 0f);
            Light spot = spotGo.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.color = new Color(1f, 0.95f, 0.84f, 1f);
            spot.range = 30f;
            spot.spotAngle = 64f;
            spot.innerSpotAngle = 34f;
            spot.intensity = 0f;
            spot.shadows = LightShadows.None;
            spot.renderMode = LightRenderMode.Auto;
            spot.enabled = false;
            refs.HeadlightSpot = spot;

            // Live LCD dashboard mounted flush on the cowl, angled squarely at the rider's eyes
            // (eye anchor sits ~0.46 m above / 0.70 m behind the pivot => ~30 deg downward line of sight).
            Quaternion lcdRot = Quaternion.Euler(30.5f, 0f, 0f);
            Vector3 lcdPos = new Vector3(0f, 0.080f, -0.046f);
            Vector3 lcdFwd = lcdRot * Vector3.forward;
            Vector3 lcdUp = lcdRot * Vector3.up;
            CreatePart("LcdBezelFrame", PrimitiveType.Cube, barLevel, lcdPos + lcdFwd * 0.010f, lcdRot, new Vector3(0.226f, 0.118f, 0.012f), satinBlackMat);
            CreatePart("LcdChromeTrim", PrimitiveType.Cube, barLevel, lcdPos + lcdFwd * 0.0105f - lcdUp * 0.0595f, lcdRot, new Vector3(0.226f, 0.004f, 0.014f), chromeMat);
            CreatePart("LcdGlass", PrimitiveType.Cube, barLevel, lcdPos + lcdFwd * 0.0035f, lcdRot, new Vector3(0.212f, 0.106f, 0.003f), lcdGlassMat);
            paintRenderers.Add(CreatePart("LcdSunVisor", PrimitiveType.Cube, barLevel, lcdPos + lcdUp * 0.061f + lcdFwd * 0.004f, lcdRot * Quaternion.Euler(-28f, 0f, 0f), new Vector3(0.226f, 0.008f, 0.034f), bodyMat));
            refs.DashboardLcdAnchor = CreateEmpty("DashboardLcdAnchor", barLevel, lcdPos, lcdRot);

            // Brushed alloy handlebar tubes + switch pods
            CreatePart("HandlebarTubeLeft", PrimitiveType.Cylinder, handlebarPivot, new Vector3(-0.205f, 0.026f, -0.036f), levelOnBarRot * Quaternion.Euler(0f, 10f, 90f), new Vector3(0.025f, 0.115f, 0.025f), alloyMat);
            CreatePart("HandlebarTubeRight", PrimitiveType.Cylinder, handlebarPivot, new Vector3(0.205f, 0.026f, -0.036f), levelOnBarRot * Quaternion.Euler(0f, -10f, 90f), new Vector3(0.025f, 0.115f, 0.025f), alloyMat);
            CreatePart("LeftSwitchPod", PrimitiveType.Cube, handlebarPivot, new Vector3(-0.215f, 0.030f, -0.048f), levelOnBarRot, new Vector3(0.045f, 0.044f, 0.046f), satinBlackMat);
            CreatePart("RightSwitchPod", PrimitiveType.Cube, handlebarPivot, new Vector3(0.215f, 0.030f, -0.048f), levelOnBarRot, new Vector3(0.045f, 0.044f, 0.046f), satinBlackMat);
            CreatePart("LeftSwitchButton", PrimitiveType.Cube, handlebarPivot, new Vector3(-0.215f, 0.054f, -0.052f), levelOnBarRot, new Vector3(0.016f, 0.006f, 0.012f), amberLensMat);
            CreatePart("RightStartButton", PrimitiveType.Cube, handlebarPivot, new Vector3(0.215f, 0.054f, -0.052f), levelOnBarRot, new Vector3(0.016f, 0.006f, 0.012f), caliperMat);

            // LeftHandGrip at exact local (-0.31, 0.03, -0.06) facing scooter +Z, up +Y
            Transform leftHandGrip = CreateEmpty("LeftHandGrip", handlebarPivot, new Vector3(-0.31f, 0.03f, -0.06f), levelOnBarRot);
            refs.LeftHandGrip = leftHandGrip;
            CreatePart("LeftGripRubber", PrimitiveType.Cylinder, leftHandGrip, Vector3.zero, Quaternion.Euler(0f, 0f, 90f), new Vector3(0.038f, 0.064f, 0.038f), tireMat);
            CreatePart("LeftGripCollar", PrimitiveType.Cylinder, leftHandGrip, new Vector3(0.066f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.044f, 0.008f, 0.044f), chromeMat);
            CreatePart("LeftBarEnd", PrimitiveType.Cylinder, leftHandGrip, new Vector3(-0.072f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.034f, 0.012f, 0.034f), chromeMat);

            // RightHandGrip at exact local (+0.31, 0.03, -0.06) facing scooter +Z, up +Y
            Transform rightHandGrip = CreateEmpty("RightHandGrip", handlebarPivot, new Vector3(0.31f, 0.03f, -0.06f), levelOnBarRot);
            refs.RightHandGrip = rightHandGrip;

            // Twistable ThrottleGripVisual around local X
            Transform throttleGripVisual = CreateEmpty("ThrottleGripVisual", rightHandGrip, Vector3.zero, Quaternion.identity);
            refs.ThrottleGripVisual = throttleGripVisual;
            CreatePart("RightGripRubber", PrimitiveType.Cylinder, throttleGripVisual, Vector3.zero, Quaternion.Euler(0f, 0f, 90f), new Vector3(0.040f, 0.064f, 0.040f), tireMat);
            CreatePart("ThrottleCollar", PrimitiveType.Cylinder, throttleGripVisual, new Vector3(-0.066f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.046f, 0.009f, 0.046f), chromeMat);
            CreatePart("ThrottleIndexStripTop", PrimitiveType.Cube, throttleGripVisual, new Vector3(-0.042f, 0.0205f, 0f), Quaternion.identity, new Vector3(0.032f, 0.004f, 0.009f), throttleIndexMat);
            CreatePart("ThrottleRibA", PrimitiveType.Cube, throttleGripVisual, new Vector3(0.012f, 0.020f, 0f), Quaternion.identity, new Vector3(0.078f, 0.003f, 0.006f), charcoalMat);
            CreatePart("ThrottleRibB", PrimitiveType.Cube, throttleGripVisual, new Vector3(0.012f, 0f, 0.020f), Quaternion.identity, new Vector3(0.078f, 0.006f, 0.003f), charcoalMat);
            CreatePart("RightBarEnd", PrimitiveType.Cylinder, rightHandGrip, new Vector3(0.072f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.034f, 0.012f, 0.034f), chromeMat);

            // Left & Right Brake Lever Pivots in front of each grip (squeezing pivots cleanly toward grip!)
            Transform leftBrakeLeverPivot = CreateEmpty("LeftBrakeLeverPivot", handlebarPivot, new Vector3(-0.215f, 0.026f, -0.015f), levelOnBarRot);
            refs.LeftBrakeLeverPivot = leftBrakeLeverPivot;
            BuildBrakeLeverGeometry(leftBrakeLeverPivot, -1f, alloyMat);

            Transform rightBrakeLeverPivot = CreateEmpty("RightBrakeLeverPivot", handlebarPivot, new Vector3(0.215f, 0.026f, -0.015f), levelOnBarRot);
            refs.RightBrakeLeverPivot = rightBrakeLeverPivot;
            BuildBrakeLeverGeometry(rightBrakeLeverPivot, 1f, alloyMat);

            // Sleek side mirrors on chrome stalks
            BuildMirror("LeftMirror", handlebarPivot, -1f, levelOnBarRot, chromeMat, satinBlackMat, mirrorGlassMat);
            BuildMirror("RightMirror", handlebarPivot, 1f, levelOnBarRot, chromeMat, satinBlackMat, mirrorGlassMat);

            // =====================================================================
            // 7. RIDER ANCHORS & DISMOUNT POINTS (unchanged contract positions)
            // =====================================================================
            refs.SeatPoint = CreateEmpty("SeatPoint", visualRoot, new Vector3(0f, 0.78f, -0.22f), Quaternion.identity);
            refs.FirstPersonEyeAnchor = CreateEmpty("FirstPersonEyeAnchor", visualRoot, new Vector3(0f, 1.42f, -0.26f), Quaternion.Euler(21.5f, 0f, 0f));

            // Dismount points live on root (always level with ground even when leaning)
            refs.DismountPointLeft = CreateEmpty("DismountPointLeft", root, new Vector3(-1.05f, 0.05f, -0.15f), Quaternion.identity);
            refs.DismountPointRight = CreateEmpty("DismountPointRight", root, new Vector3(1.05f, 0.05f, -0.15f), Quaternion.identity);

            refs.AdditionalPaintRenderers = paintRenderers.ToArray();
            return refs;
        }

        /// <summary>
        /// Updates the painted body panels of an existing scooter rig.
        /// </summary>
        public static void ApplyBodyColor(ScooterRigRefs refs, Color bodyColor)
        {
            if (refs == null)
            {
                return;
            }

            if (refs.AdditionalPaintRenderers != null && refs.AdditionalPaintRenderers.Length > 0)
            {
                for (int i = 0; i < refs.AdditionalPaintRenderers.Length; i++)
                {
                    SetRendererColor(refs.AdditionalPaintRenderers[i], bodyColor);
                }
            }
            else if (refs.BodyPaintRenderer != null)
            {
                SetRendererColor(refs.BodyPaintRenderer, bodyColor);
            }
        }

        private static void SetRendererColor(Renderer renderer, Color color)
        {
            if (renderer == null)
            {
                return;
            }

            Material mat = Application.isPlaying ? renderer.material : renderer.sharedMaterial;
            if (mat == null)
            {
                return;
            }

            if (mat.HasProperty(BaseColorProp))
            {
                mat.SetColor(BaseColorProp, color);
            }
            if (mat.HasProperty(ColorProp))
            {
                mat.SetColor(ColorProp, color);
            }
        }

        private static Transform BuildWheel(string name, Transform parent, Vector3 localPos, Material tireMat, Material rimMat, Material recessMat, Material chromeMat, Material discMat)
        {
            Transform wheelPivot = CreateEmpty(name, parent, localPos, Quaternion.identity);
            Quaternion axleRot = Quaternion.Euler(0f, 0f, 90f);

            // Thick dark rubber tire (dia 0.56m, width ~0.11m) + rounded tread crown
            CreatePart("Tire", PrimitiveType.Cylinder, wheelPivot, Vector3.zero, axleRot, new Vector3(WheelRadius * 2f - 0.008f, 0.055f, WheelRadius * 2f - 0.008f), tireMat);
            CreatePart("TireTreadCrown", PrimitiveType.Cylinder, wheelPivot, Vector3.zero, axleRot, new Vector3(WheelRadius * 2f, 0.036f, WheelRadius * 2f), tireMat);

            // Brushed alloy rim lip + dark recessed barrel so the spokes pop
            CreatePart("RimLip", PrimitiveType.Cylinder, wheelPivot, Vector3.zero, axleRot, new Vector3(0.37f, 0.058f, 0.37f), rimMat);
            CreatePart("RimRecess", PrimitiveType.Cylinder, wheelPivot, Vector3.zero, axleRot, new Vector3(0.33f, 0.0605f, 0.33f), recessMat);

            // Multi-spoke (5 split pairs = 10 spokes) brushed alloy star
            for (int i = 0; i < 5; i++)
            {
                for (int k = -1; k <= 1; k += 2)
                {
                    float angle = i * 72f + k * 7.5f;
                    Quaternion spokeRot = Quaternion.Euler(angle, 0f, 0f);
                    Vector3 spokePos = spokeRot * new Vector3(0f, 0.083f, 0f);
                    CreatePart("Spoke" + i + (k < 0 ? "A" : "B"), PrimitiveType.Cube, wheelPivot, spokePos, spokeRot, new Vector3(0.124f, 0.125f, 0.014f), rimMat);
                }
            }

            CreatePart("Hub", PrimitiveType.Cylinder, wheelPivot, Vector3.zero, axleRot, new Vector3(0.085f, 0.064f, 0.085f), rimMat);
            CreatePart("HubCap", PrimitiveType.Cylinder, wheelPivot, Vector3.zero, axleRot, new Vector3(0.05f, 0.067f, 0.05f), chromeMat);

            if (discMat != null)
            {
                CreatePart("BrakeDisc", PrimitiveType.Cylinder, wheelPivot, new Vector3(-0.068f, 0f, 0f), axleRot, new Vector3(0.22f, 0.003f, 0.22f), discMat);
                CreatePart("BrakeDiscCarrier", PrimitiveType.Cylinder, wheelPivot, new Vector3(-0.0695f, 0f, 0f), axleRot, new Vector3(0.10f, 0.003f, 0.10f), recessMat);
            }

            return wheelPivot;
        }

        private static void BuildRearShock(string name, Transform parent, Vector3 midPos, Material chromeMat, Material springMat, Material mountMat)
        {
            // Local +Y runs along the shock axis, tilted so the top leans forward toward the seat frame
            Transform shock = CreateEmpty(name, parent, midPos, Quaternion.Euler(17f, 0f, 0f));
            CreatePart("ShockRod", PrimitiveType.Cylinder, shock, Vector3.zero, Quaternion.identity, new Vector3(0.022f, 0.13f, 0.022f), chromeMat);
            CreatePart("ShockBody", PrimitiveType.Cylinder, shock, new Vector3(0f, -0.07f, 0f), Quaternion.identity, new Vector3(0.034f, 0.055f, 0.034f), chromeMat);
            CreatePart("ShockTopEye", PrimitiveType.Cylinder, shock, new Vector3(0f, 0.135f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.03f, 0.014f, 0.03f), mountMat);
            CreatePart("ShockBottomEye", PrimitiveType.Cylinder, shock, new Vector3(0f, -0.135f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.03f, 0.014f, 0.03f), mountMat);
            for (int i = 0; i < 7; i++)
            {
                float y = -0.085f + i * 0.03f;
                CreatePart("SpringCoil" + i, PrimitiveType.Cylinder, shock, new Vector3(0f, y, 0f), Quaternion.Euler(0f, 0f, i % 2 == 0 ? 4f : -4f), new Vector3(0.05f, 0.0045f, 0.05f), springMat);
            }
        }

        private static void BuildBrakeLeverGeometry(Transform pivot, float sideSign, Material leverMat)
        {
            // Pivot sits inboard near switch pod; blade extends outward in front of the fingers
            CreatePart("LeverMount", PrimitiveType.Cylinder, pivot, Vector3.zero, Quaternion.identity, new Vector3(0.022f, 0.012f, 0.022f), leverMat);
            CreatePart("LeverArm", PrimitiveType.Cube, pivot, new Vector3(sideSign * 0.068f, 0f, 0.016f), Quaternion.Euler(0f, -sideSign * 14f, 0f), new Vector3(0.135f, 0.012f, 0.015f), leverMat);
            CreatePart("LeverBallTip", PrimitiveType.Sphere, pivot, new Vector3(sideSign * 0.138f, 0f, 0.034f), Quaternion.identity, new Vector3(0.022f, 0.022f, 0.022f), leverMat);
        }

        private static void BuildMirror(string name, Transform handlebarPivot, float sideSign, Quaternion levelRot, Material stalkMat, Material backMat, Material glassMat)
        {
            Transform mirrorRoot = CreateEmpty(name, handlebarPivot, new Vector3(sideSign * 0.165f, 0.056f, -0.018f), levelRot);

            // Short minimalist stalk angled up and slightly outward
            CreatePart("Stalk", PrimitiveType.Cylinder, mirrorRoot, new Vector3(sideSign * 0.048f, 0.068f, 0.008f), Quaternion.Euler(6f, 0f, -sideSign * 34f), new Vector3(0.011f, 0.082f, 0.011f), stalkMat);

            // Sleek rounded mirror head angled gently toward rider
            Transform head = CreateEmpty("MirrorHead", mirrorRoot, new Vector3(sideSign * 0.105f, 0.135f, 0.018f), Quaternion.Euler(8f, -sideSign * 16f, 0f));
            CreatePart("Backing", PrimitiveType.Sphere, head, new Vector3(0f, 0f, 0.005f), Quaternion.identity, new Vector3(0.112f, 0.068f, 0.022f), backMat);
            CreatePart("Glass", PrimitiveType.Cube, head, new Vector3(0f, 0f, -0.006f), Quaternion.identity, new Vector3(0.094f, 0.052f, 0.006f), glassMat);
        }

        private static void EnsureRootCollider(GameObject rootObj)
        {
            BoxCollider box = rootObj.GetComponent<BoxCollider>();
            if (box == null)
            {
                box = rootObj.AddComponent<BoxCollider>();
            }

            box.center = new Vector3(0f, 0.56f, 0.02f);
            box.size = new Vector3(0.66f, 1.12f, 1.84f);
            box.isTrigger = false;
        }

        private static void DestroyNamedChild(Transform root, string childName)
        {
            if (!Application.isPlaying)
            {
                return;
            }

            for (int i = root.childCount - 1; i >= 0; i--)
            {
                Transform child = root.GetChild(i);
                if (child != null && child.name == childName)
                {
                    child.name = childName + "_Outdated";
                    SafeDestroy(child.gameObject);
                }
            }
        }

        private static Transform CreateEmpty(string name, Transform parent, Vector3 localPos, Quaternion localRot)
        {
            GameObject go = new GameObject(name);
            Transform tr = go.transform;
            tr.SetParent(parent, false);
            tr.localPosition = localPos;
            tr.localRotation = localRot;
            tr.localScale = Vector3.one;
            return tr;
        }

        private static Renderer CreatePart(
            string name,
            PrimitiveType primitiveType,
            Transform parent,
            Vector3 localPos,
            Quaternion localRot,
            Vector3 localScale,
            Material material)
        {
            GameObject go = GameObject.CreatePrimitive(primitiveType);
            go.name = name;

            // Remove collider from decorative child primitives so root BoxCollider stays clean
            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                SafeDestroy(col);
            }

            Transform tr = go.transform;
            tr.SetParent(parent, false);
            tr.localPosition = localPos;
            tr.localRotation = localRot;
            tr.localScale = localScale;

            Renderer renderer = go.GetComponent<Renderer>();
            if (renderer != null && material != null)
            {
                renderer.sharedMaterial = material;
            }

            return renderer;
        }

        private static Material CreateMaterial(string name, Color color, float metallic, float smoothness)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = new Material(shader) { name = name };

            if (mat.HasProperty(BaseColorProp))
            {
                mat.SetColor(BaseColorProp, color);
            }
            if (mat.HasProperty(ColorProp))
            {
                mat.SetColor(ColorProp, color);
            }
            if (mat.HasProperty(MetallicProp))
            {
                mat.SetFloat(MetallicProp, metallic);
            }
            if (mat.HasProperty(SmoothnessProp))
            {
                mat.SetFloat(SmoothnessProp, smoothness);
            }
            if (mat.HasProperty(GlossinessProp))
            {
                mat.SetFloat(GlossinessProp, smoothness);
            }

            return mat;
        }

        private static Material CreateEmissiveMaterial(string name, Color baseColor, Color emissionColor, float smoothness)
        {
            Material mat = CreateMaterial(name, baseColor, 0.0f, smoothness);
            if (mat.HasProperty(EmissionColorProp))
            {
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                mat.SetColor(EmissionColorProp, emissionColor);
            }
            return mat;
        }

        private static void SafeDestroy(Object obj)
        {
            if (obj == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Object.Destroy(obj);
            }
            else
            {
                Object.DestroyImmediate(obj);
            }
        }
    }
}
