using System.Collections.Generic;
using UnityEngine;

namespace PRJ3.Scooter
{
    /// <summary>
    /// Procedurally constructs a sleek, minimalist 3D step-through motor scooter using URP Lit materials.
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
        /// Builds the minimalist scooter visual hierarchy under <paramref name="root"/>.
        /// Idempotent: returns existing <see cref="ScooterRigRefs"/> if already built.
        /// </summary>
        public static ScooterRigRefs BuildMinimalistScooter(Transform root, Color bodyColor)
        {
            if (root == null)
            {
                return null;
            }

            Transform existingVisual = root.Find(VisualRootName);
            ScooterRigRefs existingRefs = root.GetComponent<ScooterRigRefs>();
            if (existingVisual != null && existingRefs != null)
            {
                ApplyBodyColor(existingRefs, bodyColor);
                return existingRefs;
            }

            if (existingVisual != null)
            {
                SafeDestroy(existingVisual.gameObject);
            }

            ScooterRigRefs refs = existingRefs != null ? existingRefs : root.gameObject.AddComponent<ScooterRigRefs>();
            EnsureRootCollider(root.gameObject);

            // Materials (URP Lit with Standard fallback, zero pink shaders)
            Material bodyMat = CreateMaterial("ScooterBodyPaint", bodyColor, 0.08f, 0.62f);
            Material charcoalMat = CreateMaterial("ScooterCharcoal", new Color(0.13f, 0.14f, 0.16f, 1f), 0.05f, 0.22f);
            Material tireMat = CreateMaterial("ScooterTire", new Color(0.09f, 0.095f, 0.11f, 1f), 0.0f, 0.16f);
            Material seatMat = CreateMaterial("ScooterSeat", new Color(0.19f, 0.17f, 0.16f, 1f), 0.02f, 0.34f);
            Material aluminumMat = CreateMaterial("ScooterAluminum", new Color(0.76f, 0.79f, 0.82f, 1f), 0.78f, 0.68f);
            Material dashMat = CreateMaterial("ScooterDash", new Color(0.06f, 0.08f, 0.11f, 1f), 0.10f, 0.88f);
            Material mirrorGlassMat = CreateMaterial("ScooterMirrorGlass", new Color(0.66f, 0.76f, 0.84f, 1f), 0.88f, 0.94f);
            Material headlightMat = CreateEmissiveMaterial("ScooterHeadlight", new Color(1f, 0.97f, 0.88f, 1f), new Color(1f, 0.94f, 0.76f, 1f) * 2.2f, 0.9f);
            Material taillightMat = CreateEmissiveMaterial("ScooterTaillight", new Color(0.85f, 0.12f, 0.12f, 1f), new Color(0.95f, 0.12f, 0.12f, 1f) * 1.6f, 0.8f);
            Material dashAccentMat = CreateEmissiveMaterial("ScooterDashAccent", new Color(0.28f, 0.95f, 0.78f, 1f), new Color(0.22f, 0.92f, 0.74f, 1f) * 1.7f, 0.6f);
            Material throttleIndexMat = CreateMaterial("ScooterThrottleAccent", new Color(0.92f, 0.38f, 0.24f, 1f), 0.10f, 0.55f);

            List<Renderer> paintRenderers = new List<Renderer>();

            // Visual Root (leans slightly into turns)
            Transform visualRoot = CreateEmpty(VisualRootName, root, Vector3.zero, Quaternion.identity);
            refs.BodyVisualRoot = visualRoot;

            // --- 1. REAR WHEEL & SWINGARM ---
            Transform rearWheel = BuildWheel("RearWheel", visualRoot, new Vector3(0f, WheelRadius, -0.62f), tireMat, aluminumMat);
            refs.RearWheel = rearWheel;

            // Rear swingarm & minimalist electric drive housing
            CreatePart("RearSwingarmLeft", PrimitiveType.Cube, visualRoot, new Vector3(-0.115f, 0.29f, -0.45f), Quaternion.Euler(4f, 0f, 0f), new Vector3(0.04f, 0.075f, 0.42f), aluminumMat);
            CreatePart("RearSwingarmRight", PrimitiveType.Cube, visualRoot, new Vector3(0.115f, 0.29f, -0.45f), Quaternion.Euler(4f, 0f, 0f), new Vector3(0.04f, 0.075f, 0.42f), aluminumMat);
            CreatePart("MinimalistMuffler", PrimitiveType.Capsule, visualRoot, new Vector3(0.165f, 0.30f, -0.52f), Quaternion.Euler(84f, 0f, 0f), new Vector3(0.085f, 0.22f, 0.085f), aluminumMat);
            CreatePart("RearShockLeft", PrimitiveType.Cylinder, visualRoot, new Vector3(-0.12f, 0.44f, -0.57f), Quaternion.Euler(-14f, 0f, 0f), new Vector3(0.036f, 0.14f, 0.036f), aluminumMat);
            CreatePart("RearShockRight", PrimitiveType.Cylinder, visualRoot, new Vector3(0.12f, 0.44f, -0.57f), Quaternion.Euler(-14f, 0f, 0f), new Vector3(0.036f, 0.14f, 0.036f), aluminumMat);

            // --- 2. FLAT STEP-THROUGH FLOORBOARD & LOWER CHASSIS ---
            CreatePart("LowerBellyPan", PrimitiveType.Cube, visualRoot, new Vector3(0f, 0.185f, 0.06f), Quaternion.identity, new Vector3(0.36f, 0.085f, 0.84f), charcoalMat);
            CreatePart("StepThroughFloorboard", PrimitiveType.Cube, visualRoot, new Vector3(0f, 0.24f, 0.08f), Quaternion.identity, new Vector3(0.44f, 0.032f, 0.58f), charcoalMat);
            // Subtle floorboard side trim strips
            paintRenderers.Add(CreatePart("FloorSideTrimLeft", PrimitiveType.Cube, visualRoot, new Vector3(-0.225f, 0.21f, 0.07f), Quaternion.identity, new Vector3(0.035f, 0.085f, 0.68f), bodyMat));
            paintRenderers.Add(CreatePart("FloorSideTrimRight", PrimitiveType.Cube, visualRoot, new Vector3(0.225f, 0.21f, 0.07f), Quaternion.identity, new Vector3(0.035f, 0.085f, 0.68f), bodyMat));
            // Anti-slip rubber deck ribs
            CreatePart("FloorRibLeft", PrimitiveType.Cube, visualRoot, new Vector3(-0.12f, 0.258f, 0.08f), Quaternion.identity, new Vector3(0.045f, 0.008f, 0.48f), tireMat);
            CreatePart("FloorRibCenter", PrimitiveType.Cube, visualRoot, new Vector3(0f, 0.258f, 0.08f), Quaternion.identity, new Vector3(0.055f, 0.008f, 0.48f), tireMat);
            CreatePart("FloorRibRight", PrimitiveType.Cube, visualRoot, new Vector3(0.12f, 0.258f, 0.08f), Quaternion.identity, new Vector3(0.045f, 0.008f, 0.48f), tireMat);

            // --- 3. REAR BODY SHELL & SCULPTED SEAT ---
            Renderer primaryBodyRenderer = CreatePart("RearBodyCore", PrimitiveType.Cube, visualRoot, new Vector3(0f, 0.50f, -0.37f), Quaternion.Euler(-4f, 0f, 0f), new Vector3(0.38f, 0.34f, 0.68f), bodyMat);
            refs.BodyPaintRenderer = primaryBodyRenderer;
            paintRenderers.Add(primaryBodyRenderer);

            // Sleek tapered tail cowl and side curves
            paintRenderers.Add(CreatePart("RearTailCap", PrimitiveType.Capsule, visualRoot, new Vector3(0f, 0.53f, -0.68f), Quaternion.Euler(90f, 0f, 90f), new Vector3(0.25f, 0.18f, 0.28f), bodyMat));
            paintRenderers.Add(CreatePart("RearSideCowlLeft", PrimitiveType.Capsule, visualRoot, new Vector3(-0.17f, 0.49f, -0.40f), Quaternion.Euler(86f, 0f, 0f), new Vector3(0.14f, 0.32f, 0.24f), bodyMat));
            paintRenderers.Add(CreatePart("RearSideCowlRight", PrimitiveType.Capsule, visualRoot, new Vector3(0.17f, 0.49f, -0.40f), Quaternion.Euler(86f, 0f, 0f), new Vector3(0.14f, 0.32f, 0.24f), bodyMat));
            // Under-seat front panel facing floorboard
            CreatePart("UnderSeatFrontPanel", PrimitiveType.Cube, visualRoot, new Vector3(0f, 0.46f, -0.14f), Quaternion.Euler(14f, 0f, 0f), new Vector3(0.34f, 0.36f, 0.08f), charcoalMat);

            // Sculpted minimalist saddle seat
            CreatePart("SeatCushionMain", PrimitiveType.Cube, visualRoot, new Vector3(0f, 0.715f, -0.33f), Quaternion.Euler(-2f, 0f, 0f), new Vector3(0.31f, 0.095f, 0.54f), seatMat);
            CreatePart("SeatFrontNose", PrimitiveType.Capsule, visualRoot, new Vector3(0f, 0.715f, -0.08f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.095f, 0.145f, 0.12f), seatMat);
            CreatePart("SeatRearContour", PrimitiveType.Capsule, visualRoot, new Vector3(0f, 0.73f, -0.58f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.105f, 0.15f, 0.13f), seatMat);
            // Minimalist rear grab bar
            CreatePart("RearGrabBarLeft", PrimitiveType.Cylinder, visualRoot, new Vector3(-0.15f, 0.72f, -0.64f), Quaternion.Euler(78f, 0f, 0f), new Vector3(0.022f, 0.12f, 0.022f), aluminumMat);
            CreatePart("RearGrabBarRight", PrimitiveType.Cylinder, visualRoot, new Vector3(0.15f, 0.72f, -0.64f), Quaternion.Euler(78f, 0f, 0f), new Vector3(0.022f, 0.12f, 0.022f), aluminumMat);
            CreatePart("RearGrabBarBack", PrimitiveType.Cylinder, visualRoot, new Vector3(0f, 0.74f, -0.74f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.024f, 0.16f, 0.024f), aluminumMat);

            // Slim LED taillight + rear fender
            refs.TaillightRenderer = CreatePart("TaillightStrip", PrimitiveType.Cube, visualRoot, new Vector3(0f, 0.625f, -0.81f), Quaternion.Euler(-12f, 0f, 0f), new Vector3(0.20f, 0.038f, 0.035f), taillightMat);
            CreatePart("RearMudguard", PrimitiveType.Cube, visualRoot, new Vector3(0f, 0.44f, -0.84f), Quaternion.Euler(-38f, 0f, 0f), new Vector3(0.16f, 0.26f, 0.025f), charcoalMat);

            // --- 4. FRONT LEG-SHIELD / FAIRING ---
            Quaternion apronRot = Quaternion.Euler(-SteeringRakeDegrees, 0f, 0f);
            paintRenderers.Add(CreatePart("FrontLegShield", PrimitiveType.Cube, visualRoot, new Vector3(0f, 0.56f, 0.49f), apronRot, new Vector3(0.40f, 0.66f, 0.12f), bodyMat));
            paintRenderers.Add(CreatePart("FrontNoseContour", PrimitiveType.Capsule, visualRoot, new Vector3(0f, 0.55f, 0.55f), apronRot, new Vector3(0.24f, 0.34f, 0.14f), bodyMat));
            CreatePart("InnerKneePanel", PrimitiveType.Cube, visualRoot, new Vector3(0f, 0.57f, 0.42f), apronRot, new Vector3(0.35f, 0.58f, 0.06f), charcoalMat);
            // Minimalist front nose accent badge
            CreatePart("FrontAccentStripe", PrimitiveType.Cube, visualRoot, new Vector3(0f, 0.64f, 0.605f), apronRot, new Vector3(0.032f, 0.24f, 0.02f), aluminumMat);

            // --- 5. STEERING COLUMN, FRONT FORK, FRONT WHEEL & HANDLEBARS ---
            Quaternion handlebarBaseRot = Quaternion.Euler(-SteeringRakeDegrees, 0f, 0f);
            Transform handlebarPivot = CreateEmpty("HandlebarPivot", visualRoot, new Vector3(0f, 0.96f, 0.44f), handlebarBaseRot);
            refs.HandlebarPivot = handlebarPivot;

            // Steering stem + twin telescopic front fork legs
            CreatePart("SteeringStem", PrimitiveType.Cylinder, handlebarPivot, new Vector3(0f, -0.18f, 0f), Quaternion.identity, new Vector3(0.055f, 0.20f, 0.055f), charcoalMat);
            CreatePart("ForkBridge", PrimitiveType.Cube, handlebarPivot, new Vector3(0f, -0.35f, 0.01f), Quaternion.identity, new Vector3(0.23f, 0.045f, 0.065f), aluminumMat);
            CreatePart("FrontForkLeft", PrimitiveType.Cylinder, handlebarPivot, new Vector3(-0.095f, -0.54f, 0.015f), Quaternion.identity, new Vector3(0.036f, 0.22f, 0.036f), aluminumMat);
            CreatePart("FrontForkRight", PrimitiveType.Cylinder, handlebarPivot, new Vector3(0.095f, -0.54f, 0.015f), Quaternion.identity, new Vector3(0.036f, 0.22f, 0.036f), aluminumMat);

            // Compute exact local position for FrontWheel so it sits at scooter (0, 0.28, +0.68) touching Y=0
            Vector3 frontWheelWorldDelta = new Vector3(0f, WheelRadius - 0.96f, 0.68f - 0.44f);
            Vector3 frontWheelLocalPos = Quaternion.Inverse(handlebarBaseRot) * frontWheelWorldDelta;
            Transform frontWheel = BuildWheel("FrontWheel", handlebarPivot, frontWheelLocalPos, tireMat, aluminumMat);
            frontWheel.localRotation = Quaternion.Euler(SteeringRakeDegrees, 0f, 0f);
            refs.FrontWheel = frontWheel;

            // Painted front mudguard hugging the front tire
            paintRenderers.Add(CreatePart("FrontMudguard", PrimitiveType.Capsule, handlebarPivot, frontWheelLocalPos + new Vector3(0f, 0.305f, 0.02f), Quaternion.Euler(78f, 0f, 0f), new Vector3(0.155f, 0.17f, 0.075f), bodyMat));

            // Level sub-orientation counteracting steering rake so dashboard, headlight, grips & mirrors sit ergonomically level
            Quaternion levelOnBarRot = Quaternion.Euler(SteeringRakeDegrees, 0f, 0f);

            // Central minimalist handlebar nacelle & LED headlight pod
            paintRenderers.Add(CreatePart("HandlebarCowl", PrimitiveType.Cube, handlebarPivot, new Vector3(0f, 0.022f, 0.015f), levelOnBarRot, new Vector3(0.24f, 0.095f, 0.16f), bodyMat));
            paintRenderers.Add(CreatePart("HeadlightHousing", PrimitiveType.Cylinder, handlebarPivot, new Vector3(0f, 0.024f, 0.088f), levelOnBarRot * Quaternion.Euler(90f, 0f, 0f), new Vector3(0.115f, 0.045f, 0.115f), bodyMat));
            CreatePart("HeadlightBezel", PrimitiveType.Cylinder, handlebarPivot, new Vector3(0f, 0.024f, 0.112f), levelOnBarRot * Quaternion.Euler(90f, 0f, 0f), new Vector3(0.106f, 0.018f, 0.106f), aluminumMat);
            CreatePart("HeadlightLens", PrimitiveType.Cylinder, handlebarPivot, new Vector3(0f, 0.024f, 0.122f), levelOnBarRot * Quaternion.Euler(90f, 0f, 0f), new Vector3(0.092f, 0.010f, 0.092f), headlightMat);

            // Sleek digital speedometer dash angled cleanly toward the 1st-person rider
            Quaternion dashTiltRot = levelOnBarRot * Quaternion.Euler(32f, 0f, 0f);
            Transform dashCluster = CreateEmpty("DashboardCluster", handlebarPivot, new Vector3(0f, 0.072f, -0.026f), dashTiltRot);
            CreatePart("DashBezel", PrimitiveType.Cube, dashCluster, Vector3.zero, Quaternion.identity, new Vector3(0.165f, 0.016f, 0.092f), aluminumMat);
            CreatePart("DashScreen", PrimitiveType.Cube, dashCluster, new Vector3(0f, 0.007f, 0f), Quaternion.identity, new Vector3(0.148f, 0.006f, 0.076f), dashMat);
            CreatePart("DashReadyDot", PrimitiveType.Cube, dashCluster, new Vector3(-0.055f, 0.0115f, 0.018f), Quaternion.identity, new Vector3(0.014f, 0.003f, 0.014f), dashAccentMat);
            CreatePart("DashSpeedBarTrack", PrimitiveType.Cube, dashCluster, new Vector3(0f, 0.011f, -0.012f), Quaternion.identity, new Vector3(0.122f, 0.002f, 0.018f), charcoalMat);
            Transform speedBarPivot = CreateEmpty("DashSpeedBarPivot", dashCluster, new Vector3(-0.060f, 0.0125f, -0.012f), Quaternion.identity);
            CreatePart("DashSpeedBarMesh", PrimitiveType.Cube, speedBarPivot, new Vector3(0.060f, 0f, 0f), Quaternion.identity, new Vector3(0.120f, 0.003f, 0.015f), dashAccentMat);
            speedBarPivot.localScale = new Vector3(0.04f, 1f, 1f);
            refs.DashSpeedBarFill = speedBarPivot;

            // Handlebar tubes extending cleanly from inside cowl to grips without poking through rear cowl face
            CreatePart("HandlebarTubeLeft", PrimitiveType.Cylinder, handlebarPivot, new Vector3(-0.205f, 0.026f, -0.036f), levelOnBarRot * Quaternion.Euler(0f, 10f, 90f), new Vector3(0.025f, 0.115f, 0.025f), aluminumMat);
            CreatePart("HandlebarTubeRight", PrimitiveType.Cylinder, handlebarPivot, new Vector3(0.205f, 0.026f, -0.036f), levelOnBarRot * Quaternion.Euler(0f, -10f, 90f), new Vector3(0.025f, 0.115f, 0.025f), aluminumMat);

            // Switch housings inboard of each grip
            CreatePart("LeftSwitchPod", PrimitiveType.Cube, handlebarPivot, new Vector3(-0.215f, 0.030f, -0.048f), levelOnBarRot, new Vector3(0.045f, 0.044f, 0.046f), charcoalMat);
            CreatePart("RightSwitchPod", PrimitiveType.Cube, handlebarPivot, new Vector3(0.215f, 0.030f, -0.048f), levelOnBarRot, new Vector3(0.045f, 0.044f, 0.046f), charcoalMat);

            // LeftHandGrip at exact local (-0.31, 0.03, -0.06) facing scooter +Z, up +Y
            Transform leftHandGrip = CreateEmpty("LeftHandGrip", handlebarPivot, new Vector3(-0.31f, 0.03f, -0.06f), levelOnBarRot);
            refs.LeftHandGrip = leftHandGrip;
            CreatePart("LeftGripRubber", PrimitiveType.Cylinder, leftHandGrip, Vector3.zero, Quaternion.Euler(0f, 0f, 90f), new Vector3(0.038f, 0.064f, 0.038f), tireMat);
            CreatePart("LeftGripCollar", PrimitiveType.Cylinder, leftHandGrip, new Vector3(0.066f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.044f, 0.008f, 0.044f), aluminumMat);
            CreatePart("LeftBarEnd", PrimitiveType.Cylinder, leftHandGrip, new Vector3(-0.072f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.034f, 0.012f, 0.034f), aluminumMat);

            // RightHandGrip at exact local (+0.31, 0.03, -0.06) facing scooter +Z, up +Y
            Transform rightHandGrip = CreateEmpty("RightHandGrip", handlebarPivot, new Vector3(0.31f, 0.03f, -0.06f), levelOnBarRot);
            refs.RightHandGrip = rightHandGrip;

            // Twistable ThrottleGripVisual around local X
            Transform throttleGripVisual = CreateEmpty("ThrottleGripVisual", rightHandGrip, Vector3.zero, Quaternion.identity);
            refs.ThrottleGripVisual = throttleGripVisual;
            CreatePart("RightGripRubber", PrimitiveType.Cylinder, throttleGripVisual, Vector3.zero, Quaternion.Euler(0f, 0f, 90f), new Vector3(0.040f, 0.064f, 0.040f), tireMat);
            CreatePart("ThrottleCollar", PrimitiveType.Cylinder, throttleGripVisual, new Vector3(-0.066f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.046f, 0.009f, 0.046f), aluminumMat);
            // High-contrast twist markers on top/front of throttle sleeve so twisting is clearly visible in 1st person
            CreatePart("ThrottleIndexStripTop", PrimitiveType.Cube, throttleGripVisual, new Vector3(-0.042f, 0.0205f, 0f), Quaternion.identity, new Vector3(0.032f, 0.004f, 0.009f), throttleIndexMat);
            CreatePart("ThrottleRibA", PrimitiveType.Cube, throttleGripVisual, new Vector3(0.012f, 0.020f, 0f), Quaternion.identity, new Vector3(0.078f, 0.003f, 0.006f), charcoalMat);
            CreatePart("ThrottleRibB", PrimitiveType.Cube, throttleGripVisual, new Vector3(0.012f, 0f, 0.020f), Quaternion.identity, new Vector3(0.078f, 0.006f, 0.003f), charcoalMat);
            CreatePart("RightBarEnd", PrimitiveType.Cylinder, rightHandGrip, new Vector3(0.072f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.034f, 0.012f, 0.034f), aluminumMat);

            // Left & Right Brake Lever Pivots in front of each grip (squeezing pivots cleanly toward grip!)
            Transform leftBrakeLeverPivot = CreateEmpty("LeftBrakeLeverPivot", handlebarPivot, new Vector3(-0.215f, 0.026f, -0.015f), levelOnBarRot);
            refs.LeftBrakeLeverPivot = leftBrakeLeverPivot;
            BuildBrakeLeverGeometry(leftBrakeLeverPivot, -1f, aluminumMat);

            Transform rightBrakeLeverPivot = CreateEmpty("RightBrakeLeverPivot", handlebarPivot, new Vector3(0.215f, 0.026f, -0.015f), levelOnBarRot);
            refs.RightBrakeLeverPivot = rightBrakeLeverPivot;
            BuildBrakeLeverGeometry(rightBrakeLeverPivot, 1f, aluminumMat);

            // Minimalist Side Mirrors on short stalks
            BuildMirror("LeftMirror", handlebarPivot, -1f, levelOnBarRot, aluminumMat, dashMat, mirrorGlassMat);
            BuildMirror("RightMirror", handlebarPivot, 1f, levelOnBarRot, aluminumMat, dashMat, mirrorGlassMat);

            // --- 6. RIDER ANCHORS & DISMOUNT POINTS ---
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

        private static Transform BuildWheel(string name, Transform parent, Vector3 localPos, Material tireMat, Material rimMat)
        {
            Transform wheelPivot = CreateEmpty(name, parent, localPos, Quaternion.identity);

            // Outer rubber tire (radius 0.28m -> diameter 0.56m)
            CreatePart("Tire", PrimitiveType.Cylinder, wheelPivot, Vector3.zero, Quaternion.Euler(0f, 0f, 90f), new Vector3(WheelRadius * 2f, 0.062f, WheelRadius * 2f), tireMat);

            // Inner brushed aluminum rim
            CreatePart("Rim", PrimitiveType.Cylinder, wheelPivot, Vector3.zero, Quaternion.Euler(0f, 0f, 90f), new Vector3(0.35f, 0.068f, 0.35f), rimMat);

            // Tire-side visual spokes so wheel spinning is unmistakable
            CreatePart("SpokeA", PrimitiveType.Cube, wheelPivot, Vector3.zero, Quaternion.Euler(0f, 0f, 0f), new Vector3(0.145f, 0.32f, 0.028f), tireMat);
            CreatePart("SpokeB", PrimitiveType.Cube, wheelPivot, Vector3.zero, Quaternion.Euler(60f, 0f, 0f), new Vector3(0.145f, 0.32f, 0.028f), tireMat);
            CreatePart("SpokeC", PrimitiveType.Cube, wheelPivot, Vector3.zero, Quaternion.Euler(120f, 0f, 0f), new Vector3(0.145f, 0.32f, 0.028f), tireMat);

            // Center hub cap
            CreatePart("HubCap", PrimitiveType.Cylinder, wheelPivot, Vector3.zero, Quaternion.Euler(0f, 0f, 90f), new Vector3(0.11f, 0.078f, 0.11f), rimMat);

            return wheelPivot;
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

            // Sleek rounded minimalist mirror head angled gently toward rider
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
