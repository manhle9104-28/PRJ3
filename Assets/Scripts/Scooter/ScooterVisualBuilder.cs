using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace PRJ3.Scooter
{
    /// <summary>
    /// Procedurally constructs 3 distinct, authentic, mobile-optimized Vietnamese Honda motorbikes
    /// (Honda Vision, Honda Air Blade, and Honda Wave Alpha/RSX) from built-in low-poly primitives
    /// + URP Lit materials persisted under <c>Assets/Materials/Scooter/</c> in Edit Mode (or shared cached
    /// runtime materials in Play Mode). Zero child colliders, single root BoxCollider, full ScooterRigRefs contract.
    /// </summary>
    public static class ScooterVisualBuilder
    {
        private const string VisualRootName = "ScooterVisualRoot";
        private const string EditorMaterialsDir = "Assets/Materials/Scooter";
        private const float SteeringRakeDegrees = 18f;

        private static readonly int BaseColorProp = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorProp = Shader.PropertyToID("_Color");
        private static readonly int SmoothnessProp = Shader.PropertyToID("_Smoothness");
        private static readonly int GlossinessProp = Shader.PropertyToID("_Glossiness");
        private static readonly int MetallicProp = Shader.PropertyToID("_Metallic");
        private static readonly int EmissionColorProp = Shader.PropertyToID("_EmissionColor");
        private static readonly int SurfaceProp = Shader.PropertyToID("_Surface");
        private static readonly int BlendProp = Shader.PropertyToID("_Blend");
        private static readonly int SrcBlendProp = Shader.PropertyToID("_SrcBlend");
        private static readonly int DstBlendProp = Shader.PropertyToID("_DstBlend");
        private static readonly int ZWriteProp = Shader.PropertyToID("_ZWrite");

        private static readonly Dictionary<string, Material> RuntimeMaterials = new Dictionary<string, Material>();
#if UNITY_EDITOR
        private static readonly Dictionary<string, Material> EditorMaterials = new Dictionary<string, Material>();
        private static bool _createdEditorAssetThisCall;
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticCaches()
        {
            RuntimeMaterials.Clear();
        }

        private sealed class BikePalette
        {
            public Material Body;
            public Material Charcoal;
            public Material SatinBlack;
            public Material Tire;
            public Material SeatDark;
            public Material SeatAccent;
            public Material Alloy;
            public Material DarkAlloy;
            public Material SilverBright;
            public Material Chrome;
            public Material LcdGlass;
            public Material MirrorGlass;
            public Material PlateWhite;
            public Material AmberLens;
            public Material RedLens;
            public Material DiscMetal;
            public Material CaliperRed;
            public Material CaliperSilver;
            public Material HeadlightEmissive;
            public Material DrlEmissive;
            public Material TaillightEmissive;
            public Material ThrottleAccent;
            public Material CrimsonSport;
            public Material GoldShock;
            public Material SmokedWindscreen;
            public Material WaveWhiteShield;
            public Material EngineGunmetal;
        }

        /// <summary>
        /// Returns the authentic wheel radius (meters) for each Honda motorbike model so
        /// tire contact and wheel-spin math stay exact.
        /// </summary>
        public static float GetWheelRadius(BikeModelType modelType)
        {
            switch (modelType)
            {
                case BikeModelType.HondaAirBlade:
                    return 0.275f;
                case BikeModelType.HondaWave:
                    return 0.31f;
                default:
                    return 0.27f;
            }
        }

        /// <summary>
        /// Backward-compatible wrapper that builds a <see cref="BikeModelType.HondaVision"/> scooter.
        /// </summary>
        public static ScooterRigRefs BuildMinimalistScooter(Transform root, Color bodyColor)
        {
            return BuildBike(root, BikeModelType.HondaVision, bodyColor);
        }

        /// <summary>
        /// Builds (or cleanly rebuilds when switching models) one of the 3 distinct Vietnamese Honda motorbike
        /// hierarchies under <paramref name="root"/>, populating every <see cref="ScooterRigRefs"/> anchor.
        /// </summary>
        public static ScooterRigRefs BuildBike(
            Transform root,
            BikeModelType modelType,
            Color bodyColor,
            string licensePlate = "29-E2 789.01")
        {
            if (root == null)
            {
                return null;
            }

            string resolvedPlate = string.IsNullOrWhiteSpace(licensePlate)
                ? GetDefaultPlate(modelType)
                : licensePlate;

            Transform existingVisual = root.Find(VisualRootName);
            ScooterRigRefs existingRefs = root.GetComponent<ScooterRigRefs>();
            bool isOutdatedRig = existingRefs == null ||
                                 existingRefs.DashboardLcdAnchor == null ||
                                 existingRefs.HandlebarPivot == null ||
                                 existingRefs.LeftHandGrip == null ||
                                 existingRefs.RightHandGrip == null ||
                                 existingRefs.ModelType != modelType;

            if (existingVisual != null && existingRefs != null && !isOutdatedRig)
            {
                existingRefs.ModelType = modelType;
                existingRefs.RefreshLicensePlateLabel(resolvedPlate);
                ApplyBodyColor(existingRefs, bodyColor);
                EnsureRootCollider(root.gameObject);
                return existingRefs;
            }

            if (existingVisual != null)
            {
                existingVisual.name = VisualRootName + "_Outdated";
                existingVisual.gameObject.SetActive(false);
                SafeDestroy(existingVisual.gameObject);
            }

            DestroyNamedChild(root, "DismountPointLeft");
            DestroyNamedChild(root, "DismountPointRight");

#if UNITY_EDITOR
            _createdEditorAssetThisCall = false;
#endif

            bool modelChanged = existingRefs == null || existingRefs.ModelType != modelType;
            ScooterRigRefs refs = existingRefs != null ? existingRefs : root.gameObject.AddComponent<ScooterRigRefs>();
            refs.ModelType = modelType;
            refs.LicensePlateText = resolvedPlate;
            if (modelChanged || string.IsNullOrWhiteSpace(refs.OwnerDisplayLabel))
            {
                refs.OwnerDisplayLabel = GetDefaultOwnerLabel(modelType);
            }
            refs.Dashboard = null;
            refs.DashSpeedBarFill = null;
            refs.HeadlightSpot = null;
            refs.HeadlightLensRenderer = null;
            refs.AdditionalHeadlightLensRenderers = null;
            refs.DaytimeRunningLightRenderer = null;
            refs.TaillightRenderer = null;
            EnsureRootCollider(root.gameObject);

            BikePalette pal = BuildPalette(modelType, bodyColor);
            List<Renderer> paintRenderers = new List<Renderer>(24);

            Transform visualRoot = CreateEmpty(VisualRootName, root, Vector3.zero, Quaternion.identity);
            refs.BodyVisualRoot = visualRoot;

            switch (modelType)
            {
                case BikeModelType.HondaAirBlade:
                    BuildHondaAirBlade(root, visualRoot, refs, pal, paintRenderers);
                    break;
                case BikeModelType.HondaWave:
                    BuildHondaWave(root, visualRoot, refs, pal, paintRenderers);
                    break;
                default:
                    BuildHondaVision(root, visualRoot, refs, pal, paintRenderers);
                    break;
            }

            // Dismount points always live directly on root (stay level with ground even while leaning/crashed)
            refs.DismountPointLeft = CreateEmpty("DismountPointLeft", root, new Vector3(-1.05f, 0.05f, -0.15f), Quaternion.identity);
            refs.DismountPointRight = CreateEmpty("DismountPointRight", root, new Vector3(1.05f, 0.05f, -0.15f), Quaternion.identity);
            refs.AdditionalPaintRenderers = paintRenderers.ToArray();

            if (Application.isPlaying)
            {
                refs.RefreshLicensePlateLabel(resolvedPlate);
            }

#if UNITY_EDITOR
            if (!Application.isPlaying && _createdEditorAssetThisCall)
            {
                _createdEditorAssetThisCall = false;
                AssetDatabase.SaveAssets();
            }
#endif

            return refs;
        }

        /// <summary>
        /// Updates the painted body panels of an existing bike rig using a shared cached (Play Mode)
        /// or persisted (Edit Mode) URP Lit material.
        /// </summary>
        public static void ApplyBodyColor(ScooterRigRefs refs, Color bodyColor)
        {
            if (refs == null)
            {
                return;
            }

#if UNITY_EDITOR
            _createdEditorAssetThisCall = false;
#endif

            Material paintMat = GetOrCreatePaintMaterial(refs.ModelType, bodyColor);
            if (paintMat == null)
            {
                return;
            }

            if (refs.AdditionalPaintRenderers != null && refs.AdditionalPaintRenderers.Length > 0)
            {
                for (int i = 0; i < refs.AdditionalPaintRenderers.Length; i++)
                {
                    if (refs.AdditionalPaintRenderers[i] != null)
                    {
                        refs.AdditionalPaintRenderers[i].sharedMaterial = paintMat;
                    }
                }
            }

            if (refs.BodyPaintRenderer != null)
            {
                refs.BodyPaintRenderer.sharedMaterial = paintMat;
            }

#if UNITY_EDITOR
            if (!Application.isPlaying && _createdEditorAssetThisCall)
            {
                _createdEditorAssetThisCall = false;
                AssetDatabase.SaveAssets();
            }
#endif
        }

        // =====================================================================
        // MODEL 1: HONDA VISION (Mạnh — Sales, Pearl White, 29-E2 789.01)
        // Compact curved shield, twin angled amber/clear front strips, large
        // handlebar-mounted headlight, flat wide floorboard, single left rear
        // shock, 6-twin-spoke dark 14" rims, tapered rounded rear panels.
        // =====================================================================
        private static void BuildHondaVision(
            Transform root,
            Transform visualRoot,
            ScooterRigRefs refs,
            BikePalette pal,
            List<Renderer> paintRenderers)
        {
            const float wheelR = 0.27f;
            const float rearAxleZ = -0.60f;
            const float frontAxleZ = 0.65f;
            const float pivotY = 0.945f;
            const float pivotZ = 0.43f;

            // 1. Rear 14" dark 6-twin-spoke wheel, compact CVT, SINGLE left rear shock, tidy muffler
            refs.RearWheel = BuildWheelVision14("RearWheel", visualRoot, new Vector3(0f, wheelR, rearAxleZ), wheelR, pal, withBrakeDisc: false);

            CreatePart("CvtEngineCase", PrimitiveType.Capsule, visualRoot, new Vector3(-0.108f, 0.28f, -0.39f), Quaternion.Euler(92f, 0f, 0f), new Vector3(0.088f, 0.215f, 0.140f), pal.Alloy);
            CreatePart("CvtAirbox", PrimitiveType.Capsule, visualRoot, new Vector3(-0.135f, 0.405f, -0.46f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.078f, 0.165f, 0.095f), pal.Charcoal);
            CreatePart("RearAxleNut", PrimitiveType.Cylinder, visualRoot, new Vector3(0.098f, wheelR, rearAxleZ), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.036f, 0.010f, 0.036f), pal.Chrome);

            // Iconic Honda Vision SINGLE left rear shock absorber
            BuildRearShock("RearShockLeft", visualRoot, new Vector3(-0.125f, 0.435f, -0.565f), pal.Chrome, pal.Charcoal, pal.Alloy, withReservoir: false, reservoirMat: null);

            // Compact clean Vision exhaust muffler (right side)
            Quaternion mufflerRot = Quaternion.Euler(100f, 0f, 0f);
            Vector3 mufflerAxis = mufflerRot * Vector3.up;
            Vector3 mufflerCenter = new Vector3(0.165f, 0.295f, -0.565f);
            CreatePart("ExhaustHeader", PrimitiveType.Cylinder, visualRoot, new Vector3(0.125f, 0.21f, -0.29f), Quaternion.Euler(70f, 0f, 0f), new Vector3(0.028f, 0.095f, 0.028f), pal.SatinBlack);
            CreatePart("MufflerBody", PrimitiveType.Capsule, visualRoot, mufflerCenter, mufflerRot, new Vector3(0.096f, 0.195f, 0.096f), pal.SatinBlack);
            CreatePart("MufflerHeatShield", PrimitiveType.Capsule, visualRoot, mufflerCenter + new Vector3(0.038f, 0.010f, 0f), mufflerRot, new Vector3(0.028f, 0.145f, 0.078f), pal.Alloy);
            CreatePart("MufflerTip", PrimitiveType.Cylinder, visualRoot, mufflerCenter - mufflerAxis * 0.195f, mufflerRot, new Vector3(0.048f, 0.025f, 0.048f), pal.Chrome);

            // 2. Clean wide FLAT floorboard + smooth curved side skirts
            CreatePart("LowerBellyPan", PrimitiveType.Capsule, visualRoot, new Vector3(0f, 0.185f, 0.04f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.35f, 0.42f, 0.095f), pal.SatinBlack);
            CreatePart("FlatFloorboard", PrimitiveType.Cube, visualRoot, new Vector3(0f, 0.236f, 0.08f), Quaternion.identity, new Vector3(0.435f, 0.028f, 0.57f), pal.Charcoal);
            CreatePart("FloorRubberMat", PrimitiveType.Cube, visualRoot, new Vector3(0f, 0.252f, 0.08f), Quaternion.identity, new Vector3(0.365f, 0.004f, 0.49f), pal.Tire);
            for (int i = 0; i < 5; i++)
            {
                float x = -0.12f + i * 0.06f;
                CreatePart("FloorRib" + i, PrimitiveType.Cube, visualRoot, new Vector3(x, 0.255f, 0.08f), Quaternion.identity, new Vector3(0.014f, 0.0045f, 0.44f), pal.SatinBlack);
            }
            paintRenderers.Add(CreatePart("FloorSkirtLeft", PrimitiveType.Capsule, visualRoot, new Vector3(-0.218f, 0.212f, 0.07f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.044f, 0.34f, 0.078f), pal.Body));
            paintRenderers.Add(CreatePart("FloorSkirtRight", PrimitiveType.Capsule, visualRoot, new Vector3(0.218f, 0.212f, 0.07f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.044f, 0.34f, 0.078f), pal.Body));
            CreatePart("FloorAccentLeft", PrimitiveType.Cube, visualRoot, new Vector3(-0.236f, 0.228f, 0.06f), Quaternion.identity, new Vector3(0.005f, 0.009f, 0.56f), pal.Alloy);
            CreatePart("FloorAccentRight", PrimitiveType.Cube, visualRoot, new Vector3(0.236f, 0.228f, 0.06f), Quaternion.identity, new Vector3(0.005f, 0.009f, 0.56f), pal.Alloy);

            // 3. Graceful tapered rounded rear panels, sleek dark saddle, compact alloy grab bar
            Renderer coreBody = CreatePart("RearBodyCore", PrimitiveType.Capsule, visualRoot, new Vector3(0f, 0.495f, -0.38f), Quaternion.Euler(88f, 0f, 0f), new Vector3(0.33f, 0.36f, 0.31f), pal.Body);
            refs.BodyPaintRenderer = coreBody;
            paintRenderers.Add(coreBody);
            paintRenderers.Add(CreatePart("RearPanelLeft", PrimitiveType.Capsule, visualRoot, new Vector3(-0.140f, 0.470f, -0.40f), Quaternion.Euler(84f, -6f, 0f), new Vector3(0.115f, 0.30f, 0.265f), pal.Body));
            paintRenderers.Add(CreatePart("RearPanelRight", PrimitiveType.Capsule, visualRoot, new Vector3(0.140f, 0.470f, -0.40f), Quaternion.Euler(84f, 6f, 0f), new Vector3(0.115f, 0.30f, 0.265f), pal.Body));
            paintRenderers.Add(CreatePart("RearTailTaper", PrimitiveType.Capsule, visualRoot, new Vector3(0f, 0.565f, -0.70f), Quaternion.Euler(70f, 0f, 0f), new Vector3(0.21f, 0.135f, 0.155f), pal.Body));
            CreatePart("VisionSideEmblemLeft", PrimitiveType.Cube, visualRoot, new Vector3(-0.188f, 0.495f, -0.42f), Quaternion.Euler(-5f, -4f, 0f), new Vector3(0.005f, 0.016f, 0.14f), pal.Chrome);
            CreatePart("VisionSideEmblemRight", PrimitiveType.Cube, visualRoot, new Vector3(0.188f, 0.495f, -0.42f), Quaternion.Euler(-5f, 4f, 0f), new Vector3(0.005f, 0.016f, 0.14f), pal.Chrome);
            CreatePart("UnderSeatCover", PrimitiveType.Cube, visualRoot, new Vector3(0f, 0.445f, -0.125f), Quaternion.Euler(14f, 0f, 0f), new Vector3(0.31f, 0.35f, 0.06f), pal.Charcoal);

            // Sleek contoured dark Vision saddle
            CreatePart("SeatBase", PrimitiveType.Cube, visualRoot, new Vector3(0f, 0.665f, -0.34f), Quaternion.Euler(-1.5f, 0f, 0f), new Vector3(0.29f, 0.032f, 0.56f), pal.SatinBlack);
            CreatePart("SeatMainCushion", PrimitiveType.Capsule, visualRoot, new Vector3(0f, 0.708f, -0.31f), Quaternion.Euler(89f, 0f, 0f), new Vector3(0.295f, 0.27f, 0.102f), pal.SeatDark);
            CreatePart("SeatPillion", PrimitiveType.Capsule, visualRoot, new Vector3(0f, 0.728f, -0.54f), Quaternion.Euler(86f, 0f, 0f), new Vector3(0.27f, 0.125f, 0.102f), pal.SeatDark);
            CreatePart("SeatNose", PrimitiveType.Capsule, visualRoot, new Vector3(0f, 0.698f, -0.075f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.092f, 0.12f, 0.105f), pal.SeatDark);

            // Compact alloy rear grab bar
            CreatePart("RearGrabLeft", PrimitiveType.Cylinder, visualRoot, new Vector3(-0.142f, 0.718f, -0.605f), Quaternion.Euler(82f, 0f, 0f), new Vector3(0.022f, 0.120f, 0.022f), pal.Alloy);
            CreatePart("RearGrabRight", PrimitiveType.Cylinder, visualRoot, new Vector3(0.142f, 0.718f, -0.605f), Quaternion.Euler(82f, 0f, 0f), new Vector3(0.022f, 0.120f, 0.022f), pal.Alloy);
            CreatePart("RearGrabRear", PrimitiveType.Capsule, visualRoot, new Vector3(0f, 0.735f, -0.725f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.024f, 0.155f, 0.024f), pal.Alloy);

            // Integrated Vision taillight + amber rear turn signals + plate
            CreatePart("TailLampHousing", PrimitiveType.Cube, visualRoot, new Vector3(0f, 0.592f, -0.805f), Quaternion.Euler(-15f, 0f, 0f), new Vector3(0.185f, 0.056f, 0.040f), pal.RedLens);
            refs.TaillightRenderer = CreatePart("TaillightGlow", PrimitiveType.Cube, visualRoot, new Vector3(0f, 0.592f, -0.822f), Quaternion.Euler(-15f, 0f, 0f), new Vector3(0.145f, 0.028f, 0.012f), pal.TaillightEmissive);
            CreatePart("RearBlinkLeft", PrimitiveType.Cube, visualRoot, new Vector3(-0.108f, 0.585f, -0.790f), Quaternion.Euler(-15f, -18f, 0f), new Vector3(0.044f, 0.036f, 0.026f), pal.AmberLens);
            CreatePart("RearBlinkRight", PrimitiveType.Cube, visualRoot, new Vector3(0.108f, 0.585f, -0.790f), Quaternion.Euler(-15f, 18f, 0f), new Vector3(0.044f, 0.036f, 0.026f), pal.AmberLens);
            BuildRearMudguardAndPlate(visualRoot, refs, new Vector3(0f, 0.42f, -0.885f), pal);

            // 4. Signature compact V-tapered Vision front shield + twin angled amber/clear turn-signal strips
            Transform apron = CreateEmpty("FrontApronFrame", visualRoot, new Vector3(0f, 0.775f, 0.495f), Quaternion.Euler(-SteeringRakeDegrees, 0f, 0f));
            paintRenderers.Add(CreatePart("VisionMaskLeft", PrimitiveType.Cube, apron, new Vector3(-0.095f, 0f, -0.015f), Quaternion.Euler(0f, -14f, 0f), new Vector3(0.195f, 0.34f, 0.056f), pal.Body));
            paintRenderers.Add(CreatePart("VisionMaskRight", PrimitiveType.Cube, apron, new Vector3(0.095f, 0f, -0.015f), Quaternion.Euler(0f, 14f, 0f), new Vector3(0.195f, 0.34f, 0.056f), pal.Body));
            paintRenderers.Add(CreatePart("VisionCheekLeft", PrimitiveType.Capsule, apron, new Vector3(-0.184f, -0.01f, -0.052f), Quaternion.Euler(0f, 0f, -5f), new Vector3(0.068f, 0.175f, 0.072f), pal.Body));
            paintRenderers.Add(CreatePart("VisionCheekRight", PrimitiveType.Capsule, apron, new Vector3(0.184f, -0.01f, -0.052f), Quaternion.Euler(0f, 0f, 5f), new Vector3(0.068f, 0.175f, 0.072f), pal.Body));
            paintRenderers.Add(CreatePart("VisionMaskTop", PrimitiveType.Capsule, apron, new Vector3(0f, 0.162f, -0.030f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.088f, 0.185f, 0.085f), pal.Body));
            paintRenderers.Add(CreatePart("VisionMaskBottom", PrimitiveType.Capsule, apron, new Vector3(0f, -0.170f, -0.036f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.072f, 0.165f, 0.076f), pal.Body));
            CreatePart("VisionCenterTie", PrimitiveType.Cube, apron, new Vector3(0f, 0.025f, 0.024f), Quaternion.identity, new Vector3(0.058f, 0.255f, 0.014f), pal.SatinBlack);
            CreatePart("VisionHondaBadge", PrimitiveType.Cylinder, apron, new Vector3(0f, 0.105f, 0.032f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.038f, 0.004f, 0.038f), pal.Chrome);

            // Twin signature angled amber/clear Vision turn-signal & DRL strips flanking the front V-shield
            CreatePart("FrontTurnStripLeft", PrimitiveType.Cube, apron, new Vector3(-0.132f, 0.045f, 0.020f), Quaternion.Euler(0f, -18f, 16f), new Vector3(0.034f, 0.185f, 0.016f), pal.AmberLens);
            CreatePart("FrontTurnStripRight", PrimitiveType.Cube, apron, new Vector3(0.132f, 0.045f, 0.020f), Quaternion.Euler(0f, 18f, -16f), new Vector3(0.034f, 0.185f, 0.016f), pal.AmberLens);
            refs.DaytimeRunningLightRenderer = CreatePart("VisionDrlStripLeft", PrimitiveType.Cube, apron, new Vector3(-0.118f, -0.015f, 0.026f), Quaternion.Euler(0f, -18f, 16f), new Vector3(0.012f, 0.160f, 0.010f), pal.DrlEmissive);
            CreatePart("VisionDrlStripRight", PrimitiveType.Cube, apron, new Vector3(0.118f, -0.015f, 0.026f), Quaternion.Euler(0f, 18f, -16f), new Vector3(0.012f, 0.160f, 0.010f), pal.DrlEmissive);

            CreatePart("InnerKneePanel", PrimitiveType.Cube, apron, new Vector3(0f, 0f, -0.072f), Quaternion.identity, new Vector3(0.355f, 0.335f, 0.028f), pal.Charcoal);
            CreatePart("InnerGlovePocket", PrimitiveType.Cube, apron, new Vector3(-0.088f, 0.055f, -0.088f), Quaternion.identity, new Vector3(0.115f, 0.085f, 0.014f), pal.SatinBlack);
            paintRenderers.Add(CreatePart("LowerFrontCover", PrimitiveType.Cube, visualRoot, new Vector3(0f, 0.445f, 0.385f), Quaternion.Euler(15f, 0f, 0f), new Vector3(0.35f, 0.415f, 0.048f), pal.Body));
            CreatePart("LowerHornVent", PrimitiveType.Cube, visualRoot, new Vector3(0f, 0.355f, 0.386f), Quaternion.Euler(15f, 0f, 0f), new Vector3(0.11f, 0.052f, 0.052f), pal.SatinBlack);

            // 5. Steering column, forks, front 14" wheel & curved Vision fender
            Quaternion barBaseRot = Quaternion.Euler(-SteeringRakeDegrees, 0f, 0f);
            Quaternion levelOnBar = Quaternion.Euler(SteeringRakeDegrees, 0f, 0f);
            Transform handlebarPivot = CreateEmpty("HandlebarPivot", visualRoot, new Vector3(0f, pivotY, pivotZ), barBaseRot);
            refs.HandlebarPivot = handlebarPivot;

            BuildTelescopicForks(handlebarPivot, 0.092f, 0.005f, -0.28f, -0.66f, pal.Alloy, pal.Chrome, pal.SatinBlack, pal.Tire);

            Vector3 frontWheelLocal = Quaternion.Inverse(barBaseRot) * new Vector3(0f, wheelR - pivotY, frontAxleZ - pivotZ);
            Transform frontWheel = BuildWheelVision14("FrontWheel", handlebarPivot, frontWheelLocal, wheelR, pal, withBrakeDisc: true);
            frontWheel.localRotation = levelOnBar;
            refs.FrontWheel = frontWheel;

            Transform frontAxleFrame = CreateEmpty("FrontAxleFrame", handlebarPivot, frontWheelLocal, levelOnBar);
            BuildCurvedMudguard(frontAxleFrame, wheelR + 0.036f, 0.142f, 0.108f, pal.Body, paintRenderers);
            CreatePart("FrontCaliper", PrimitiveType.Cube, frontAxleFrame, new Vector3(-0.076f, 0.072f, -0.072f), Quaternion.Euler(-40f, 0f, 0f), new Vector3(0.026f, 0.058f, 0.038f), pal.SatinBlack);

            // 6. Vision handlebar cowl with LARGE CURVED HEADLIGHT mounted ON the handlebar + compact Vision LCD dash
            Transform barLevel = CreateEmpty("BarLevelFrame", handlebarPivot, Vector3.zero, levelOnBar);
            paintRenderers.Add(CreatePart("VisionBarCowl", PrimitiveType.Capsule, barLevel, new Vector3(0f, 0.030f, 0.026f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.112f, 0.155f, 0.135f), pal.Body));
            CreatePart("VisionBarRearCover", PrimitiveType.Cube, barLevel, new Vector3(0f, 0.022f, -0.028f), Quaternion.Euler(-12f, 0f, 0f), new Vector3(0.26f, 0.072f, 0.030f), pal.Charcoal);

            // Large curved Vision headlight mounted directly on the handlebar cowl
            paintRenderers.Add(CreatePart("VisionHeadlightShell", PrimitiveType.Sphere, barLevel, new Vector3(0f, 0.028f, 0.088f), Quaternion.identity, new Vector3(0.195f, 0.125f, 0.090f), pal.Body));
            CreatePart("VisionHeadlightChromeBezel", PrimitiveType.Sphere, barLevel, new Vector3(0f, 0.028f, 0.106f), Quaternion.identity, new Vector3(0.178f, 0.108f, 0.068f), pal.Chrome);
            refs.HeadlightLensRenderer = CreatePart("VisionHeadlightLens", PrimitiveType.Sphere, barLevel, new Vector3(0f, 0.028f, 0.114f), Quaternion.identity, new Vector3(0.162f, 0.094f, 0.056f), pal.HeadlightEmissive);
            refs.HeadlightSpot = CreateHeadlightSpot(barLevel, new Vector3(0f, 0.028f, 0.155f), Quaternion.Euler(7f, 0f, 0f));

            // Compact Vision LCD/hybrid dash cluster
            BuildDashboardCluster(barLevel, refs, new Vector3(0f, 0.078f, -0.045f), 0.220f, 0.114f, pal.SatinBlack, pal.Alloy, pal.LcdGlass, pal.Body, paintRenderers);

            // Standard shared handlebar grips, throttle, brake levers & rounded mirrors
            BuildSharedHandlebarControls(handlebarPivot, refs, levelOnBar, pal, angularSportMirrors: false, chromeMirrorStalks: true);

            // 7. Rider anchors
            refs.SeatPoint = CreateEmpty("SeatPoint", visualRoot, new Vector3(0f, 0.77f, -0.22f), Quaternion.identity);
            refs.FirstPersonEyeAnchor = CreateEmpty("FirstPersonEyeAnchor", visualRoot, new Vector3(0f, 1.41f, -0.26f), Quaternion.Euler(21.5f, 0f, 0f));
        }

        // =====================================================================
        // MODEL 2: HONDA AIR BLADE (Long — Kế toán, Matte Black + Crimson Red, 29-E2 789.02)
        // Aggressive angular sport fairing, DUAL LOW V-shaped LED headlights with
        // DRL eyebrows on front apron (NOT on handlebar!), dark smoked windscreen
        // on handlebar cowl, raised central fuel-tank tunnel, twin red/gold shocks,
        // split sporty rear grab rails, beefy muffler, wide rectangular sport dash!
        // =====================================================================
        private static void BuildHondaAirBlade(
            Transform root,
            Transform visualRoot,
            ScooterRigRefs refs,
            BikePalette pal,
            List<Renderer> paintRenderers)
        {
            const float wheelR = 0.275f;
            const float rearAxleZ = -0.62f;
            const float frontAxleZ = 0.68f;
            const float pivotY = 0.96f;
            const float pivotZ = 0.44f;

            // 1. Rear sporty 14" wheel, black CVT + crimson accent, TWIN red/gold rear shocks, beefy sport muffler
            refs.RearWheel = BuildWheelAirBlade14("RearWheel", visualRoot, new Vector3(0f, wheelR, rearAxleZ), wheelR, pal, withBrakeDisc: false);

            CreatePart("AbCvtCase", PrimitiveType.Capsule, visualRoot, new Vector3(-0.118f, 0.29f, -0.40f), Quaternion.Euler(92f, 0f, 0f), new Vector3(0.100f, 0.235f, 0.155f), pal.SatinBlack);
            CreatePart("AbCvtRedBadge", PrimitiveType.Cube, visualRoot, new Vector3(-0.170f, 0.295f, -0.42f), Quaternion.identity, new Vector3(0.008f, 0.032f, 0.155f), pal.CrimsonSport);
            CreatePart("AbSwingarmRight", PrimitiveType.Cube, visualRoot, new Vector3(0.110f, 0.285f, -0.50f), Quaternion.Euler(4f, 0f, 0f), new Vector3(0.038f, 0.064f, 0.31f), pal.DarkAlloy);

            // Twin sporty rear shocks with bright crimson coils + gold piggyback canisters
            BuildRearShock("RearShockLeft", visualRoot, new Vector3(-0.136f, 0.455f, -0.585f), pal.Chrome, pal.CrimsonSport, pal.GoldShock, withReservoir: true, reservoirMat: pal.GoldShock);
            BuildRearShock("RearShockRight", visualRoot, new Vector3(0.136f, 0.455f, -0.585f), pal.Chrome, pal.CrimsonSport, pal.GoldShock, withReservoir: true, reservoirMat: pal.GoldShock);

            // Beefy upswept sporty Air Blade muffler with angular heat shield
            Quaternion mufflerRot = Quaternion.Euler(107f, 0f, 0f);
            Vector3 mufflerAxis = mufflerRot * Vector3.up;
            Vector3 mufflerCenter = new Vector3(0.188f, 0.32f, -0.575f);
            CreatePart("AbExhaustHeader", PrimitiveType.Cylinder, visualRoot, new Vector3(0.14f, 0.21f, -0.28f), Quaternion.Euler(68f, 0f, 0f), new Vector3(0.036f, 0.115f, 0.036f), pal.SatinBlack);
            CreatePart("AbMufflerBody", PrimitiveType.Capsule, visualRoot, mufflerCenter, mufflerRot, new Vector3(0.126f, 0.235f, 0.122f), pal.SatinBlack);
            CreatePart("AbMufflerHeatShield", PrimitiveType.Cube, visualRoot, mufflerCenter + new Vector3(0.052f, 0.016f, -0.010f), Quaternion.Euler(17f, 0f, 0f), new Vector3(0.024f, 0.105f, 0.34f), pal.Alloy);
            CreatePart("AbMufflerShieldTrim", PrimitiveType.Cube, visualRoot, mufflerCenter + new Vector3(0.065f, 0.018f, -0.012f), Quaternion.Euler(17f, 0f, 0f), new Vector3(0.008f, 0.024f, 0.26f), pal.CrimsonSport);
            CreatePart("AbMufflerEndCap", PrimitiveType.Cylinder, visualRoot, mufflerCenter - mufflerAxis * 0.240f, mufflerRot, new Vector3(0.082f, 0.034f, 0.082f), pal.Alloy);
            CreatePart("AbMufflerBore", PrimitiveType.Cylinder, visualRoot, mufflerCenter - mufflerAxis * 0.260f, mufflerRot, new Vector3(0.048f, 0.020f, 0.048f), pal.Tire);

            // 2. Iconic Air Blade RAISED CENTRAL FUEL-TANK SPINE/TUNNEL + recessed sport footwells
            CreatePart("AbLowerChassis", PrimitiveType.Cube, visualRoot, new Vector3(0f, 0.185f, 0.04f), Quaternion.identity, new Vector3(0.42f, 0.065f, 0.72f), pal.SatinBlack);
            CreatePart("AbFootwellLeft", PrimitiveType.Cube, visualRoot, new Vector3(-0.165f, 0.228f, 0.06f), Quaternion.Euler(0f, 0f, 6f), new Vector3(0.145f, 0.022f, 0.54f), pal.Tire);
            CreatePart("AbFootwellRight", PrimitiveType.Cube, visualRoot, new Vector3(0.165f, 0.228f, 0.06f), Quaternion.Euler(0f, 0f, -6f), new Vector3(0.145f, 0.022f, 0.54f), pal.Tire);

            // Bold raised central fuel-tank tunnel down the middle of the footboard
            paintRenderers.Add(CreatePart("AbCentralTunnelCore", PrimitiveType.Cube, visualRoot, new Vector3(0f, 0.335f, 0.06f), Quaternion.Euler(-4f, 0f, 0f), new Vector3(0.175f, 0.195f, 0.58f), pal.Body));
            CreatePart("AbTunnelTopSpine", PrimitiveType.Capsule, visualRoot, new Vector3(0f, 0.432f, 0.06f), Quaternion.Euler(86f, 0f, 0f), new Vector3(0.145f, 0.295f, 0.062f), pal.Charcoal);
            CreatePart("AbFuelTankHatch", PrimitiveType.Cube, visualRoot, new Vector3(0f, 0.464f, 0.12f), Quaternion.Euler(-4f, 0f, 0f), new Vector3(0.088f, 0.010f, 0.115f), pal.Alloy);
            CreatePart("AbTunnelRedStripeLeft", PrimitiveType.Cube, visualRoot, new Vector3(-0.091f, 0.355f, 0.07f), Quaternion.Euler(-4f, 0f, 0f), new Vector3(0.008f, 0.026f, 0.52f), pal.CrimsonSport);
            CreatePart("AbTunnelRedStripeRight", PrimitiveType.Cube, visualRoot, new Vector3(0.091f, 0.355f, 0.07f), Quaternion.Euler(-4f, 0f, 0f), new Vector3(0.008f, 0.026f, 0.52f), pal.CrimsonSport);
            paintRenderers.Add(CreatePart("AbLowerWingLeft", PrimitiveType.Cube, visualRoot, new Vector3(-0.232f, 0.230f, 0.06f), Quaternion.Euler(0f, 0f, -12f), new Vector3(0.036f, 0.090f, 0.68f), pal.Body));
            paintRenderers.Add(CreatePart("AbLowerWingRight", PrimitiveType.Cube, visualRoot, new Vector3(0.232f, 0.230f, 0.06f), Quaternion.Euler(0f, 0f, 12f), new Vector3(0.036f, 0.090f, 0.68f), pal.Body));
            CreatePart("AbLowerRedSlashLeft", PrimitiveType.Cube, visualRoot, new Vector3(-0.252f, 0.242f, 0.08f), Quaternion.Euler(0f, 0f, -12f), new Vector3(0.006f, 0.018f, 0.56f), pal.CrimsonSport);
            CreatePart("AbLowerRedSlashRight", PrimitiveType.Cube, visualRoot, new Vector3(0.252f, 0.242f, 0.08f), Quaternion.Euler(0f, 0f, 12f), new Vector3(0.006f, 0.018f, 0.56f), pal.CrimsonSport);

            // 3. Sharp multi-layered angular side fairings with crimson sport stripes + stepped sport saddle + SPLIT rear grab rails
            Renderer coreBody = CreatePart("AbRearBodyCore", PrimitiveType.Cube, visualRoot, new Vector3(0f, 0.515f, -0.40f), Quaternion.Euler(-8f, 0f, 0f), new Vector3(0.32f, 0.26f, 0.68f), pal.Body);
            refs.BodyPaintRenderer = coreBody;
            paintRenderers.Add(coreBody);
            paintRenderers.Add(CreatePart("AbAngularFairingLeft", PrimitiveType.Cube, visualRoot, new Vector3(-0.178f, 0.525f, -0.42f), Quaternion.Euler(-12f, -8f, 8f), new Vector3(0.065f, 0.21f, 0.66f), pal.Body));
            paintRenderers.Add(CreatePart("AbAngularFairingRight", PrimitiveType.Cube, visualRoot, new Vector3(0.178f, 0.525f, -0.42f), Quaternion.Euler(-12f, 8f, -8f), new Vector3(0.065f, 0.21f, 0.66f), pal.Body));
            CreatePart("AbFairingVentLeft", PrimitiveType.Cube, visualRoot, new Vector3(-0.206f, 0.495f, -0.26f), Quaternion.Euler(-14f, -8f, 0f), new Vector3(0.022f, 0.075f, 0.22f), pal.Charcoal);
            CreatePart("AbFairingVentRight", PrimitiveType.Cube, visualRoot, new Vector3(0.206f, 0.495f, -0.26f), Quaternion.Euler(-14f, 8f, 0f), new Vector3(0.022f, 0.075f, 0.22f), pal.Charcoal);
            CreatePart("AbSportStripeLeft", PrimitiveType.Cube, visualRoot, new Vector3(-0.213f, 0.555f, -0.43f), Quaternion.Euler(-14f, -8f, 0f), new Vector3(0.008f, 0.036f, 0.56f), pal.CrimsonSport);
            CreatePart("AbSportStripeRight", PrimitiveType.Cube, visualRoot, new Vector3(0.213f, 0.555f, -0.43f), Quaternion.Euler(-14f, 8f, 0f), new Vector3(0.008f, 0.036f, 0.56f), pal.CrimsonSport);
            paintRenderers.Add(CreatePart("AbTailPoint", PrimitiveType.Cube, visualRoot, new Vector3(0f, 0.625f, -0.76f), Quaternion.Euler(-16f, 0f, 0f), new Vector3(0.22f, 0.105f, 0.20f), pal.Body));

            // Stepped aggressive sport saddle with crimson accent trim
            CreatePart("AbSeatBase", PrimitiveType.Cube, visualRoot, new Vector3(0f, 0.675f, -0.35f), Quaternion.Euler(-3f, 0f, 0f), new Vector3(0.30f, 0.036f, 0.59f), pal.SatinBlack);
            CreatePart("AbSeatRider", PrimitiveType.Capsule, visualRoot, new Vector3(0f, 0.715f, -0.27f), Quaternion.Euler(89f, 0f, 0f), new Vector3(0.295f, 0.22f, 0.095f), pal.SeatDark);
            CreatePart("AbSeatPillionHigh", PrimitiveType.Capsule, visualRoot, new Vector3(0f, 0.762f, -0.56f), Quaternion.Euler(84f, 0f, 0f), new Vector3(0.275f, 0.145f, 0.105f), pal.SeatDark);
            CreatePart("AbSeatRedTrimLeft", PrimitiveType.Cube, visualRoot, new Vector3(-0.152f, 0.708f, -0.36f), Quaternion.Euler(-3f, 0f, 0f), new Vector3(0.008f, 0.014f, 0.48f), pal.CrimsonSport);
            CreatePart("AbSeatRedTrimRight", PrimitiveType.Cube, visualRoot, new Vector3(0.152f, 0.708f, -0.36f), Quaternion.Euler(-3f, 0f, 0f), new Vector3(0.008f, 0.014f, 0.48f), pal.CrimsonSport);

            // SPLIT sporty rear grab rails (iconic Air Blade separate left & right horns!)
            CreatePart("SplitGrabRailLeft", PrimitiveType.Cube, visualRoot, new Vector3(-0.158f, 0.755f, -0.635f), Quaternion.Euler(-12f, -14f, 8f), new Vector3(0.034f, 0.026f, 0.27f), pal.DarkAlloy);
            CreatePart("SplitGrabRailRight", PrimitiveType.Cube, visualRoot, new Vector3(0.158f, 0.755f, -0.635f), Quaternion.Euler(-12f, 14f, -8f), new Vector3(0.034f, 0.026f, 0.27f), pal.DarkAlloy);
            CreatePart("SplitGrabMountLeft", PrimitiveType.Cube, visualRoot, new Vector3(-0.148f, 0.720f, -0.545f), Quaternion.identity, new Vector3(0.028f, 0.065f, 0.045f), pal.DarkAlloy);
            CreatePart("SplitGrabMountRight", PrimitiveType.Cube, visualRoot, new Vector3(0.148f, 0.720f, -0.545f), Quaternion.identity, new Vector3(0.028f, 0.065f, 0.045f), pal.DarkAlloy);

            // Sharp split-V LED taillight + sport plate
            CreatePart("AbTailHousing", PrimitiveType.Cube, visualRoot, new Vector3(0f, 0.625f, -0.855f), Quaternion.Euler(-16f, 0f, 0f), new Vector3(0.22f, 0.062f, 0.042f), pal.RedLens);
            refs.TaillightRenderer = CreatePart("AbTailLedLeft", PrimitiveType.Cube, visualRoot, new Vector3(-0.048f, 0.628f, -0.872f), Quaternion.Euler(-16f, 0f, 14f), new Vector3(0.088f, 0.026f, 0.012f), pal.TaillightEmissive);
            CreatePart("AbTailLedRight", PrimitiveType.Cube, visualRoot, new Vector3(0.048f, 0.628f, -0.872f), Quaternion.Euler(-16f, 0f, -14f), new Vector3(0.088f, 0.026f, 0.012f), pal.TaillightEmissive);
            CreatePart("AbRearBlinkLeft", PrimitiveType.Cube, visualRoot, new Vector3(-0.132f, 0.608f, -0.842f), Quaternion.Euler(-16f, -20f, 0f), new Vector3(0.052f, 0.024f, 0.026f), pal.AmberLens);
            CreatePart("AbRearBlinkRight", PrimitiveType.Cube, visualRoot, new Vector3(0.132f, 0.608f, -0.842f), Quaternion.Euler(-16f, 20f, 0f), new Vector3(0.052f, 0.024f, 0.026f), pal.AmberLens);
            BuildRearMudguardAndPlate(visualRoot, refs, new Vector3(0f, 0.435f, -0.920f), pal);

            // 4. Aggressive wide angular front apron + LOW DUAL V-SHAPED LED HEADLIGHTS & DRL EYEBROWS!
            Transform apron = CreateEmpty("AbFrontApronFrame", visualRoot, new Vector3(0f, 0.745f, 0.515f), Quaternion.Euler(-SteeringRakeDegrees, 0f, 0f));
            paintRenderers.Add(CreatePart("AbNoseCenter", PrimitiveType.Cube, apron, new Vector3(0f, 0.065f, 0.015f), Quaternion.Euler(10f, 0f, 0f), new Vector3(0.16f, 0.25f, 0.085f), pal.Body));
            paintRenderers.Add(CreatePart("AbFairingWingLeft", PrimitiveType.Cube, apron, new Vector3(-0.155f, 0.015f, -0.022f), Quaternion.Euler(0f, -22f, -10f), new Vector3(0.205f, 0.34f, 0.065f), pal.Body));
            paintRenderers.Add(CreatePart("AbFairingWingRight", PrimitiveType.Cube, apron, new Vector3(0.155f, 0.015f, -0.022f), Quaternion.Euler(0f, 22f, 10f), new Vector3(0.205f, 0.34f, 0.065f), pal.Body));
            CreatePart("AbCheekRedAccentLeft", PrimitiveType.Cube, apron, new Vector3(-0.195f, 0.030f, 0.008f), Quaternion.Euler(0f, -24f, -18f), new Vector3(0.022f, 0.24f, 0.014f), pal.CrimsonSport);
            CreatePart("AbCheekRedAccentRight", PrimitiveType.Cube, apron, new Vector3(0.195f, 0.030f, 0.008f), Quaternion.Euler(0f, 24f, 18f), new Vector3(0.022f, 0.24f, 0.014f), pal.CrimsonSport);
            CreatePart("AbCenterVBeak", PrimitiveType.Cube, apron, new Vector3(0f, -0.055f, 0.048f), Quaternion.Euler(14f, 0f, 0f), new Vector3(0.072f, 0.16f, 0.055f), pal.SatinBlack);
            CreatePart("AbNoseEmblem", PrimitiveType.Cube, apron, new Vector3(0f, 0.125f, 0.060f), Quaternion.identity, new Vector3(0.046f, 0.032f, 0.008f), pal.CrimsonSport);

            // DUAL aggressive V-shaped LED headlights mounted LOW on the front apron + DRL eyebrows!
            CreatePart("AbDualLampPocketLeft", PrimitiveType.Cube, apron, new Vector3(-0.108f, -0.105f, 0.038f), Quaternion.Euler(6f, -18f, -16f), new Vector3(0.132f, 0.072f, 0.042f), pal.SatinBlack);
            CreatePart("AbDualLampPocketRight", PrimitiveType.Cube, apron, new Vector3(0.108f, -0.105f, 0.038f), Quaternion.Euler(6f, 18f, 16f), new Vector3(0.132f, 0.072f, 0.042f), pal.SatinBlack);
            Renderer leftLed = CreatePart("AbLedHeadlightLeft", PrimitiveType.Cube, apron, new Vector3(-0.106f, -0.108f, 0.058f), Quaternion.Euler(6f, -18f, -16f), new Vector3(0.112f, 0.044f, 0.014f), pal.HeadlightEmissive);
            Renderer rightLed = CreatePart("AbLedHeadlightRight", PrimitiveType.Cube, apron, new Vector3(0.106f, -0.108f, 0.058f), Quaternion.Euler(6f, 18f, 16f), new Vector3(0.112f, 0.044f, 0.014f), pal.HeadlightEmissive);
            refs.HeadlightLensRenderer = leftLed;
            refs.AdditionalHeadlightLensRenderers = new[] { rightLed };

            // Crisp glowing V-shaped DRL eyebrows above both low LED headlights
            refs.DaytimeRunningLightRenderer = CreatePart("AbDrlEyebrowLeft", PrimitiveType.Cube, apron, new Vector3(-0.116f, -0.058f, 0.056f), Quaternion.Euler(6f, -20f, -20f), new Vector3(0.138f, 0.015f, 0.012f), pal.DrlEmissive);
            CreatePart("AbDrlEyebrowRight", PrimitiveType.Cube, apron, new Vector3(0.116f, -0.058f, 0.056f), Quaternion.Euler(6f, 20f, 20f), new Vector3(0.138f, 0.015f, 0.012f), pal.DrlEmissive);
            CreatePart("AbFrontTurnLeft", PrimitiveType.Cube, apron, new Vector3(-0.172f, -0.032f, 0.034f), Quaternion.Euler(0f, -26f, -16f), new Vector3(0.055f, 0.018f, 0.016f), pal.AmberLens);
            CreatePart("AbFrontTurnRight", PrimitiveType.Cube, apron, new Vector3(0.172f, -0.032f, 0.034f), Quaternion.Euler(0f, 26f, 16f), new Vector3(0.055f, 0.018f, 0.016f), pal.AmberLens);

            // Real SpotLight mounted LOW on the front apron (fixed chassis LED beam!)
            refs.HeadlightSpot = CreateHeadlightSpot(visualRoot, new Vector3(0f, 0.625f, 0.64f), Quaternion.Euler(6f, 0f, 0f));

            CreatePart("AbInnerKneeShield", PrimitiveType.Cube, apron, new Vector3(0f, 0.01f, -0.072f), Quaternion.identity, new Vector3(0.39f, 0.34f, 0.032f), pal.Charcoal);
            paintRenderers.Add(CreatePart("AbLowerFrontCover", PrimitiveType.Cube, visualRoot, new Vector3(0f, 0.455f, 0.41f), Quaternion.Euler(14f, 0f, 0f), new Vector3(0.37f, 0.38f, 0.055f), pal.Body));

            // 5. Steering column, forks, sporty 14" front wheel + sharp angular mudguard + crimson caliper
            Quaternion barBaseRot = Quaternion.Euler(-SteeringRakeDegrees, 0f, 0f);
            Quaternion levelOnBar = Quaternion.Euler(SteeringRakeDegrees, 0f, 0f);
            Transform handlebarPivot = CreateEmpty("HandlebarPivot", visualRoot, new Vector3(0f, pivotY, pivotZ), barBaseRot);
            refs.HandlebarPivot = handlebarPivot;

            BuildTelescopicForks(handlebarPivot, 0.098f, 0.016f, -0.29f, -0.68f, pal.DarkAlloy, pal.Chrome, pal.SatinBlack, pal.Tire);

            Vector3 frontWheelLocal = Quaternion.Inverse(barBaseRot) * new Vector3(0f, wheelR - pivotY, frontAxleZ - pivotZ);
            Transform frontWheel = BuildWheelAirBlade14("FrontWheel", handlebarPivot, frontWheelLocal, wheelR, pal, withBrakeDisc: true);
            frontWheel.localRotation = levelOnBar;
            refs.FrontWheel = frontWheel;

            Transform frontAxleFrame = CreateEmpty("FrontAxleFrame", handlebarPivot, frontWheelLocal, levelOnBar);
            BuildCurvedMudguard(frontAxleFrame, wheelR + 0.040f, 0.158f, 0.120f, pal.Body, paintRenderers);
            CreatePart("AbFrontRedCaliper", PrimitiveType.Cube, frontAxleFrame, new Vector3(-0.084f, 0.075f, -0.075f), Quaternion.Euler(-40f, 0f, 0f), new Vector3(0.028f, 0.064f, 0.042f), pal.CaliperRed);

            // 6. Angular matte-black handlebar cowl (ZERO headlight on bar!) + DARK SMOKED SPORTY WINDSCREEN + wide sport LCD dash
            Transform barLevel = CreateEmpty("BarLevelFrame", handlebarPivot, Vector3.zero, levelOnBar);
            paintRenderers.Add(CreatePart("AbBarCowlMain", PrimitiveType.Cube, barLevel, new Vector3(0f, 0.032f, 0.022f), Quaternion.Euler(-12f, 0f, 0f), new Vector3(0.285f, 0.088f, 0.125f), pal.Body));
            CreatePart("AbBarCowlSideLeft", PrimitiveType.Cube, barLevel, new Vector3(-0.155f, 0.030f, 0.005f), Quaternion.Euler(-10f, -16f, 0f), new Vector3(0.085f, 0.076f, 0.105f), pal.SatinBlack);
            CreatePart("AbBarCowlSideRight", PrimitiveType.Cube, barLevel, new Vector3(0.155f, 0.030f, 0.005f), Quaternion.Euler(-10f, 16f, 0f), new Vector3(0.085f, 0.076f, 0.105f), pal.SatinBlack);
            CreatePart("AbBarRedLip", PrimitiveType.Cube, barLevel, new Vector3(0f, 0.062f, 0.082f), Quaternion.Euler(-22f, 0f, 0f), new Vector3(0.22f, 0.014f, 0.014f), pal.CrimsonSport);

            // Dark smoked sporty windscreen mounted cleanly FORWARD of the LCD dashboard (frames view without blocking digits!)
            CreatePart("AbWindscreenBracketLeft", PrimitiveType.Cube, barLevel, new Vector3(-0.085f, 0.102f, 0.062f), Quaternion.Euler(-42f, 0f, 0f), new Vector3(0.018f, 0.095f, 0.012f), pal.SatinBlack);
            CreatePart("AbWindscreenBracketRight", PrimitiveType.Cube, barLevel, new Vector3(0.085f, 0.102f, 0.062f), Quaternion.Euler(-42f, 0f, 0f), new Vector3(0.018f, 0.095f, 0.012f), pal.SatinBlack);
            CreatePart("AbSmokedWindscreenCenter", PrimitiveType.Cube, barLevel, new Vector3(0f, 0.145f, 0.084f), Quaternion.Euler(-44f, 0f, 0f), new Vector3(0.205f, 0.185f, 0.009f), pal.SmokedWindscreen);
            CreatePart("AbSmokedWindscreenWingLeft", PrimitiveType.Cube, barLevel, new Vector3(-0.118f, 0.132f, 0.070f), Quaternion.Euler(-44f, -20f, -6f), new Vector3(0.068f, 0.155f, 0.009f), pal.SmokedWindscreen);
            CreatePart("AbSmokedWindscreenWingRight", PrimitiveType.Cube, barLevel, new Vector3(0.118f, 0.132f, 0.070f), Quaternion.Euler(-44f, 20f, 6f), new Vector3(0.068f, 0.155f, 0.009f), pal.SmokedWindscreen);

            // Crisp wide rectangular Air Blade sport LCD dash
            BuildDashboardCluster(barLevel, refs, new Vector3(0f, 0.082f, -0.048f), 0.242f, 0.122f, pal.SatinBlack, pal.CrimsonSport, pal.LcdGlass, pal.SatinBlack, null);

            // Shared handlebar grips, throttle, brake levers & angular black sport mirrors
            BuildSharedHandlebarControls(handlebarPivot, refs, levelOnBar, pal, angularSportMirrors: true, chromeMirrorStalks: false);

            // 7. Rider anchors
            refs.SeatPoint = CreateEmpty("SeatPoint", visualRoot, new Vector3(0f, 0.78f, -0.22f), Quaternion.identity);
            refs.FirstPersonEyeAnchor = CreateEmpty("FirstPersonEyeAnchor", visualRoot, new Vector3(0f, 1.43f, -0.26f), Quaternion.Euler(21.5f, 0f, 0f));
        }

        // =====================================================================
        // MODEL 3: HONDA WAVE ALPHA / RSX (Huy — Coder, Flag Red + White Yếm, 29-E2 789.03)
        // Tall slender 17" silver spoked wheels (0.31m), flaring white wing
        // leg-shields (yếm xe số), open low underbone step-through with gleaming
        // chrome center rack (baga inox), exposed metallic engine + silver
        // crankcases + footpegs + brake/gear pedals, enclosed left chain guard
        // (hộp xích), long bright chrome upswept exhaust, angular handlebar cowl
        // with wide headlight & side amber blinkers, slender saddle & chrome grab bar!
        // =====================================================================
        private static void BuildHondaWave(
            Transform root,
            Transform visualRoot,
            ScooterRigRefs refs,
            BikePalette pal,
            List<Renderer> paintRenderers)
        {
            const float wheelR = 0.31f;
            const float rearAxleZ = -0.60f;
            const float frontAxleZ = 0.66f;
            const float pivotY = 0.96f;
            const float pivotZ = 0.44f;

            // 1. Tall slender 17" silver spoked rear wheel, enclosed left chain guard (hộp xích), twin chrome shocks, long chrome exhaust
            refs.RearWheel = BuildWheelWave17("RearWheel", visualRoot, new Vector3(0f, wheelR, rearAxleZ), wheelR, pal, withBrakeDisc: false);

            // Enclosed silver-black sheet-metal chain guard (hộp xích xe số) on left rear
            CreatePart("WaveChainGuardUpper", PrimitiveType.Cube, visualRoot, new Vector3(-0.088f, 0.335f, -0.355f), Quaternion.Euler(-4f, 0f, 0f), new Vector3(0.036f, 0.068f, 0.50f), pal.Alloy);
            CreatePart("WaveChainGuardLower", PrimitiveType.Cube, visualRoot, new Vector3(-0.088f, 0.275f, -0.355f), Quaternion.Euler(3f, 0f, 0f), new Vector3(0.034f, 0.058f, 0.49f), pal.Charcoal);
            CreatePart("WaveChainGuardRearDrum", PrimitiveType.Cylinder, visualRoot, new Vector3(-0.086f, wheelR, rearAxleZ), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.155f, 0.019f, 0.155f), pal.Alloy);
            CreatePart("WaveRearSwingarmRight", PrimitiveType.Cube, visualRoot, new Vector3(0.082f, 0.305f, -0.43f), Quaternion.Euler(2f, 0f, 0f), new Vector3(0.026f, 0.044f, 0.38f), pal.SatinBlack);

            // Twin gleaming chrome-spring rear shocks
            BuildRearShock("RearShockLeft", visualRoot, new Vector3(-0.112f, 0.475f, -0.56f), pal.Chrome, pal.Chrome, pal.Alloy, withReservoir: false, reservoirMat: null);
            BuildRearShock("RearShockRight", visualRoot, new Vector3(0.112f, 0.475f, -0.56f), pal.Chrome, pal.Chrome, pal.Alloy, withReservoir: false, reservoirMat: null);

            // Long gleaming bright chrome Honda Wave exhaust pipe sweeping upward on right rear
            CreatePart("WaveExhaustDownpipe", PrimitiveType.Cylinder, visualRoot, new Vector3(0.092f, 0.220f, 0.08f), Quaternion.Euler(52f, 0f, 10f), new Vector3(0.026f, 0.135f, 0.026f), pal.Chrome);
            CreatePart("WaveExhaustMidPipe", PrimitiveType.Cylinder, visualRoot, new Vector3(0.128f, 0.225f, -0.14f), Quaternion.Euler(86f, 6f, 0f), new Vector3(0.028f, 0.165f, 0.028f), pal.Chrome);
            Quaternion waveMuffRot = Quaternion.Euler(101f, 0f, 0f);
            Vector3 waveMuffAxis = waveMuffRot * Vector3.up;
            Vector3 waveMuffCenter = new Vector3(0.148f, 0.330f, -0.535f);
            CreatePart("WaveChromeMuffler", PrimitiveType.Capsule, visualRoot, waveMuffCenter, waveMuffRot, new Vector3(0.078f, 0.285f, 0.078f), pal.Chrome);
            CreatePart("WaveMufflerHeatGuard", PrimitiveType.Capsule, visualRoot, waveMuffCenter + new Vector3(0.032f, 0.008f, 0.03f), waveMuffRot, new Vector3(0.020f, 0.175f, 0.056f), pal.SilverBright);
            CreatePart("WaveMufflerBore", PrimitiveType.Cylinder, visualRoot, waveMuffCenter - waveMuffAxis * 0.282f, waveMuffRot, new Vector3(0.034f, 0.014f, 0.034f), pal.Tire);

            // 2. Exposed underbone dark metallic engine cylinder + silver crankcases + rider footpegs + brake/gear pedals!
            CreatePart("WaveEngineBlock", PrimitiveType.Cube, visualRoot, new Vector3(0f, 0.285f, -0.02f), Quaternion.identity, new Vector3(0.165f, 0.145f, 0.22f), pal.EngineGunmetal);
            CreatePart("WaveCrankcaseLeft", PrimitiveType.Capsule, visualRoot, new Vector3(-0.095f, 0.285f, -0.04f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.045f, 0.115f, 0.125f), pal.SilverBright);
            CreatePart("WaveCrankcaseRight", PrimitiveType.Capsule, visualRoot, new Vector3(0.095f, 0.285f, -0.03f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.048f, 0.120f, 0.130f), pal.SilverBright);
            CreatePart("WaveCylinderHead", PrimitiveType.Cylinder, visualRoot, new Vector3(0f, 0.310f, 0.155f), Quaternion.Euler(78f, 0f, 0f), new Vector3(0.112f, 0.095f, 0.112f), pal.EngineGunmetal);
            for (int f = 0; f < 4; f++)
            {
                float fz = 0.095f + f * 0.032f;
                CreatePart("WaveCoolingFin" + f, PrimitiveType.Cube, visualRoot, new Vector3(0f, 0.305f + f * 0.007f, fz), Quaternion.Euler(-12f, 0f, 0f), new Vector3(0.132f, 0.118f, 0.008f), pal.SilverBright);
            }

            // Rider footpeg crossbar + black rubber footpegs + right rear brake pedal + left gear shifter + rear pegs
            CreatePart("WaveFootpegBar", PrimitiveType.Cylinder, visualRoot, new Vector3(0f, 0.245f, 0.045f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.018f, 0.22f, 0.018f), pal.SatinBlack);
            CreatePart("WaveFootpegLeft", PrimitiveType.Cylinder, visualRoot, new Vector3(-0.225f, 0.245f, 0.045f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.030f, 0.045f, 0.030f), pal.Tire);
            CreatePart("WaveFootpegRight", PrimitiveType.Cylinder, visualRoot, new Vector3(0.225f, 0.245f, 0.045f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.030f, 0.045f, 0.030f), pal.Tire);
            CreatePart("WaveRearBrakePedal", PrimitiveType.Cube, visualRoot, new Vector3(0.155f, 0.262f, 0.135f), Quaternion.Euler(14f, 12f, 0f), new Vector3(0.022f, 0.014f, 0.155f), pal.Chrome);
            CreatePart("WaveBrakePedalPad", PrimitiveType.Cube, visualRoot, new Vector3(0.175f, 0.278f, 0.195f), Quaternion.identity, new Vector3(0.048f, 0.010f, 0.028f), pal.Chrome);
            CreatePart("WaveGearShifter", PrimitiveType.Cube, visualRoot, new Vector3(-0.155f, 0.262f, 0.115f), Quaternion.Euler(10f, -10f, 0f), new Vector3(0.018f, 0.012f, 0.185f), pal.Chrome);
            CreatePart("WavePassengerPegLeft", PrimitiveType.Cylinder, visualRoot, new Vector3(-0.168f, 0.340f, -0.34f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.024f, 0.042f, 0.024f), pal.Alloy);
            CreatePart("WavePassengerPegRight", PrimitiveType.Cylinder, visualRoot, new Vector3(0.168f, 0.340f, -0.34f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.024f, 0.042f, 0.024f), pal.Alloy);

            // 3. Open low underbone center step-through backbone + gleaming CHROME CENTER RACK (baga inox)!
            paintRenderers.Add(CreatePart("WaveUnderboneSpine", PrimitiveType.Capsule, visualRoot, new Vector3(0f, 0.485f, 0.08f), Quaternion.Euler(78f, 0f, 0f), new Vector3(0.145f, 0.26f, 0.125f), pal.Body));
            CreatePart("WaveSpineTopTrim", PrimitiveType.Cube, visualRoot, new Vector3(0f, 0.542f, 0.08f), Quaternion.Euler(-12f, 0f, 0f), new Vector3(0.110f, 0.025f, 0.36f), pal.SatinBlack);

            // Iconic Vietnamese Honda Wave gleaming chrome center cargo rack (baga inox)
            CreatePart("BagaInoxRailLeft", PrimitiveType.Cylinder, visualRoot, new Vector3(-0.072f, 0.585f, 0.095f), Quaternion.Euler(78f, 0f, 0f), new Vector3(0.012f, 0.195f, 0.012f), pal.Chrome);
            CreatePart("BagaInoxRailRight", PrimitiveType.Cylinder, visualRoot, new Vector3(0.072f, 0.585f, 0.095f), Quaternion.Euler(78f, 0f, 0f), new Vector3(0.012f, 0.195f, 0.012f), pal.Chrome);
            CreatePart("BagaInoxCrossA", PrimitiveType.Cylinder, visualRoot, new Vector3(0f, 0.612f, 0.21f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.011f, 0.078f, 0.011f), pal.Chrome);
            CreatePart("BagaInoxCrossB", PrimitiveType.Cylinder, visualRoot, new Vector3(0f, 0.582f, 0.08f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.011f, 0.078f, 0.011f), pal.Chrome);
            CreatePart("BagaInoxCrossC", PrimitiveType.Cylinder, visualRoot, new Vector3(0f, 0.556f, -0.04f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.011f, 0.078f, 0.011f), pal.Chrome);
            CreatePart("BagaInoxSpringClip", PrimitiveType.Cube, visualRoot, new Vector3(0f, 0.598f, 0.11f), Quaternion.Euler(-12f, 0f, 0f), new Vector3(0.075f, 0.008f, 0.145f), pal.Chrome);

            // 4. Slender Flag Red rear body panels + stepped underbone saddle + rear chrome grab bar
            Renderer coreBody = CreatePart("WaveRearBodyCore", PrimitiveType.Capsule, visualRoot, new Vector3(0f, 0.570f, -0.36f), Quaternion.Euler(84f, 0f, 0f), new Vector3(0.245f, 0.355f, 0.215f), pal.Body);
            refs.BodyPaintRenderer = coreBody;
            paintRenderers.Add(coreBody);
            paintRenderers.Add(CreatePart("WaveSidePanelLeft", PrimitiveType.Cube, visualRoot, new Vector3(-0.128f, 0.565f, -0.40f), Quaternion.Euler(-10f, -6f, 6f), new Vector3(0.036f, 0.165f, 0.58f), pal.Body));
            paintRenderers.Add(CreatePart("WaveSidePanelRight", PrimitiveType.Cube, visualRoot, new Vector3(0.128f, 0.565f, -0.40f), Quaternion.Euler(-10f, 6f, -6f), new Vector3(0.036f, 0.165f, 0.58f), pal.Body));
            CreatePart("WaveGraphicStripeLeft", PrimitiveType.Cube, visualRoot, new Vector3(-0.148f, 0.578f, -0.41f), Quaternion.Euler(-10f, -6f, 0f), new Vector3(0.005f, 0.028f, 0.42f), pal.WaveWhiteShield);
            CreatePart("WaveGraphicStripeRight", PrimitiveType.Cube, visualRoot, new Vector3(0.148f, 0.578f, -0.41f), Quaternion.Euler(-10f, 6f, 0f), new Vector3(0.005f, 0.028f, 0.42f), pal.WaveWhiteShield);
            paintRenderers.Add(CreatePart("WaveTailCowl", PrimitiveType.Cube, visualRoot, new Vector3(0f, 0.650f, -0.71f), Quaternion.Euler(-14f, 0f, 0f), new Vector3(0.195f, 0.090f, 0.17f), pal.Body));

            // Slender stepped underbone black saddle
            CreatePart("WaveSeatBase", PrimitiveType.Cube, visualRoot, new Vector3(0f, 0.692f, -0.34f), Quaternion.Euler(-2f, 0f, 0f), new Vector3(0.245f, 0.028f, 0.60f), pal.SatinBlack);
            CreatePart("WaveSeatFront", PrimitiveType.Capsule, visualRoot, new Vector3(0f, 0.728f, -0.24f), Quaternion.Euler(89f, 0f, 0f), new Vector3(0.245f, 0.22f, 0.088f), pal.SeatDark);
            CreatePart("WaveSeatRear", PrimitiveType.Capsule, visualRoot, new Vector3(0f, 0.752f, -0.53f), Quaternion.Euler(86f, 0f, 0f), new Vector3(0.235f, 0.15f, 0.092f), pal.SeatDark);

            // Gleaming tubular chrome rear grab bar (cảng sau inox)
            CreatePart("WaveGrabLeft", PrimitiveType.Cylinder, visualRoot, new Vector3(-0.125f, 0.752f, -0.625f), Quaternion.Euler(82f, 0f, 0f), new Vector3(0.018f, 0.125f, 0.018f), pal.Chrome);
            CreatePart("WaveGrabRight", PrimitiveType.Cylinder, visualRoot, new Vector3(0.125f, 0.752f, -0.625f), Quaternion.Euler(82f, 0f, 0f), new Vector3(0.018f, 0.125f, 0.018f), pal.Chrome);
            CreatePart("WaveGrabBack", PrimitiveType.Capsule, visualRoot, new Vector3(0f, 0.768f, -0.750f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.020f, 0.145f, 0.020f), pal.Chrome);

            // Classic wide Wave tail-lamp + amber blinkers + slender rear mudguard & plate
            CreatePart("WaveTailHousing", PrimitiveType.Cube, visualRoot, new Vector3(0f, 0.635f, -0.800f), Quaternion.Euler(-14f, 0f, 0f), new Vector3(0.185f, 0.068f, 0.040f), pal.RedLens);
            refs.TaillightRenderer = CreatePart("WaveTailGlow", PrimitiveType.Cube, visualRoot, new Vector3(0f, 0.635f, -0.818f), Quaternion.Euler(-14f, 0f, 0f), new Vector3(0.115f, 0.042f, 0.012f), pal.TaillightEmissive);
            CreatePart("WaveRearBlinkLeft", PrimitiveType.Cube, visualRoot, new Vector3(-0.088f, 0.635f, -0.812f), Quaternion.Euler(-14f, -12f, 0f), new Vector3(0.046f, 0.044f, 0.018f), pal.AmberLens);
            CreatePart("WaveRearBlinkRight", PrimitiveType.Cube, visualRoot, new Vector3(0.088f, 0.635f, -0.812f), Quaternion.Euler(-14f, 12f, 0f), new Vector3(0.046f, 0.044f, 0.018f), pal.AmberLens);
            BuildRearMudguardAndPlate(visualRoot, refs, new Vector3(0f, 0.460f, -0.865f), pal);

            // 5. Iconic FLARING WHITE WING LEG-SHIELDS (Yếm xe số) + Flag Red center nose mask!
            Transform apron = CreateEmpty("WaveFrontApronFrame", visualRoot, new Vector3(0f, 0.725f, 0.445f), Quaternion.Euler(-SteeringRakeDegrees, 0f, 0f));
            // Flag Red narrow center nose ("mặt nạ Wave")
            paintRenderers.Add(CreatePart("WaveRedFrontMask", PrimitiveType.Cube, apron, new Vector3(0f, 0.055f, 0.020f), Quaternion.Euler(6f, 0f, 0f), new Vector3(0.165f, 0.305f, 0.068f), pal.Body));
            CreatePart("WaveMaskCenterLouvre", PrimitiveType.Cube, apron, new Vector3(0f, 0.015f, 0.056f), Quaternion.Euler(6f, 0f, 0f), new Vector3(0.048f, 0.145f, 0.010f), pal.SatinBlack);
            CreatePart("WaveHondaBadge", PrimitiveType.Cylinder, apron, new Vector3(0f, 0.135f, 0.056f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.038f, 0.004f, 0.038f), pal.Chrome);
            refs.DaytimeRunningLightRenderer = CreatePart("WaveFrontPositionStrip", PrimitiveType.Cube, apron, new Vector3(0f, 0.095f, 0.058f), Quaternion.identity, new Vector3(0.095f, 0.014f, 0.008f), pal.DrlEmissive);

            // Flaring iconic WHITE wing leg-shields (yếm trắng xe số) — left & right sweeping wings!
            CreatePart("WaveWhiteYemUpperLeft", PrimitiveType.Cube, apron, new Vector3(-0.148f, -0.015f, -0.015f), Quaternion.Euler(4f, -24f, -14f), new Vector3(0.165f, 0.345f, 0.034f), pal.WaveWhiteShield);
            CreatePart("WaveWhiteYemUpperRight", PrimitiveType.Cube, apron, new Vector3(0.148f, -0.015f, -0.015f), Quaternion.Euler(4f, 24f, 14f), new Vector3(0.165f, 0.345f, 0.034f), pal.WaveWhiteShield);
            CreatePart("WaveWhiteYemLowerLeft", PrimitiveType.Cube, visualRoot, new Vector3(-0.175f, 0.425f, 0.300f), Quaternion.Euler(16f, -22f, -10f), new Vector3(0.160f, 0.340f, 0.032f), pal.WaveWhiteShield);
            CreatePart("WaveWhiteYemLowerRight", PrimitiveType.Cube, visualRoot, new Vector3(0.175f, 0.425f, 0.300f), Quaternion.Euler(16f, 22f, 10f), new Vector3(0.160f, 0.340f, 0.032f), pal.WaveWhiteShield);
            CreatePart("WaveWhiteYemFlankLeft", PrimitiveType.Capsule, visualRoot, new Vector3(-0.232f, 0.520f, 0.315f), Quaternion.Euler(16f, 0f, -6f), new Vector3(0.042f, 0.245f, 0.068f), pal.WaveWhiteShield);
            CreatePart("WaveWhiteYemFlankRight", PrimitiveType.Capsule, visualRoot, new Vector3(0.232f, 0.520f, 0.315f), Quaternion.Euler(16f, 0f, 6f), new Vector3(0.042f, 0.245f, 0.068f), pal.WaveWhiteShield);
            CreatePart("WaveInnerNeckCover", PrimitiveType.Cube, apron, new Vector3(0f, 0.015f, -0.055f), Quaternion.identity, new Vector3(0.195f, 0.31f, 0.028f), pal.SatinBlack);

            // 6. Steering column, slender forks, tall 17" front wheel & high slender red mudguard
            Quaternion barBaseRot = Quaternion.Euler(-SteeringRakeDegrees, 0f, 0f);
            Quaternion levelOnBar = Quaternion.Euler(SteeringRakeDegrees, 0f, 0f);
            Transform handlebarPivot = CreateEmpty("HandlebarPivot", visualRoot, new Vector3(0f, pivotY, pivotZ), barBaseRot);
            refs.HandlebarPivot = handlebarPivot;

            BuildTelescopicForks(handlebarPivot, 0.084f, 0.008f, -0.27f, -0.64f, pal.Alloy, pal.Chrome, pal.SilverBright, pal.Tire);

            Vector3 frontWheelLocal = Quaternion.Inverse(barBaseRot) * new Vector3(0f, wheelR - pivotY, frontAxleZ - pivotZ);
            Transform frontWheel = BuildWheelWave17("FrontWheel", handlebarPivot, frontWheelLocal, wheelR, pal, withBrakeDisc: true);
            frontWheel.localRotation = levelOnBar;
            refs.FrontWheel = frontWheel;

            Transform frontAxleFrame = CreateEmpty("FrontAxleFrame", handlebarPivot, frontWheelLocal, levelOnBar);
            BuildCurvedMudguard(frontAxleFrame, wheelR + 0.034f, 0.112f, 0.118f, pal.Body, paintRenderers);
            CreatePart("WaveFrontCaliper", PrimitiveType.Cube, frontAxleFrame, new Vector3(-0.064f, 0.072f, -0.072f), Quaternion.Euler(-40f, 0f, 0f), new Vector3(0.024f, 0.056f, 0.036f), pal.CaliperSilver);

            // 7. Angular Honda Wave handlebar head cowl with WIDE front headlight & flanking amber turn signals
            Transform barLevel = CreateEmpty("BarLevelFrame", handlebarPivot, Vector3.zero, levelOnBar);
            paintRenderers.Add(CreatePart("WaveHeadCowlCenter", PrimitiveType.Cube, barLevel, new Vector3(0f, 0.034f, 0.032f), Quaternion.Euler(-10f, 0f, 0f), new Vector3(0.245f, 0.095f, 0.135f), pal.Body));
            paintRenderers.Add(CreatePart("WaveHeadWingLeft", PrimitiveType.Cube, barLevel, new Vector3(-0.155f, 0.030f, 0.008f), Quaternion.Euler(-8f, -18f, 0f), new Vector3(0.095f, 0.082f, 0.110f), pal.Body));
            paintRenderers.Add(CreatePart("WaveHeadWingRight", PrimitiveType.Cube, barLevel, new Vector3(0.155f, 0.030f, 0.008f), Quaternion.Euler(-8f, 18f, 0f), new Vector3(0.095f, 0.082f, 0.110f), pal.Body));
            CreatePart("WaveBarRearBlack", PrimitiveType.Cube, barLevel, new Vector3(0f, 0.024f, -0.030f), Quaternion.Euler(-12f, 0f, 0f), new Vector3(0.28f, 0.076f, 0.032f), pal.SatinBlack);

            // Wide Wave front headlight + flanking amber side turn signals right on the head cowl
            CreatePart("WaveLampReflector", PrimitiveType.Cube, barLevel, new Vector3(0f, 0.030f, 0.096f), Quaternion.Euler(-6f, 0f, 0f), new Vector3(0.165f, 0.072f, 0.024f), pal.Chrome);
            refs.HeadlightLensRenderer = CreatePart("WaveHeadlightLens", PrimitiveType.Cube, barLevel, new Vector3(0f, 0.030f, 0.106f), Quaternion.Euler(-6f, 0f, 0f), new Vector3(0.148f, 0.058f, 0.016f), pal.HeadlightEmissive);
            CreatePart("WaveHeadTurnLeft", PrimitiveType.Cube, barLevel, new Vector3(-0.118f, 0.030f, 0.084f), Quaternion.Euler(-6f, -24f, 0f), new Vector3(0.068f, 0.048f, 0.018f), pal.AmberLens);
            CreatePart("WaveHeadTurnRight", PrimitiveType.Cube, barLevel, new Vector3(0.118f, 0.030f, 0.084f), Quaternion.Euler(-6f, 24f, 0f), new Vector3(0.068f, 0.048f, 0.018f), pal.AmberLens);
            refs.HeadlightSpot = CreateHeadlightSpot(barLevel, new Vector3(0f, 0.030f, 0.150f), Quaternion.Euler(7f, 0f, 0f));

            // Classic compact Wave instrument cluster (hosting clean readable LCD anchor)
            BuildDashboardCluster(barLevel, refs, new Vector3(0f, 0.078f, -0.045f), 0.218f, 0.114f, pal.SatinBlack, pal.Chrome, pal.LcdGlass, pal.Body, paintRenderers);

            // Shared handlebar grips, throttle, brake levers & classic black-stalk Wave mirrors
            BuildSharedHandlebarControls(handlebarPivot, refs, levelOnBar, pal, angularSportMirrors: false, chromeMirrorStalks: false);

            // 8. Rider anchors
            refs.SeatPoint = CreateEmpty("SeatPoint", visualRoot, new Vector3(0f, 0.79f, -0.22f), Quaternion.identity);
            refs.FirstPersonEyeAnchor = CreateEmpty("FirstPersonEyeAnchor", visualRoot, new Vector3(0f, 1.43f, -0.26f), Quaternion.Euler(21.5f, 0f, 0f));
        }

        // =====================================================================
        // SHARED MODULAR SUB-ASSEMBLIES (ZERO COLLIDERS)
        // =====================================================================

        private static Transform BuildWheelVision14(string name, Transform parent, Vector3 localPos, float radius, BikePalette pal, bool withBrakeDisc)
        {
            Transform pivot = CreateEmpty(name, parent, localPos, Quaternion.identity);
            Quaternion axleRot = Quaternion.Euler(0f, 0f, 90f);
            float dia = radius * 2f;

            CreatePart("Tire", PrimitiveType.Cylinder, pivot, Vector3.zero, axleRot, new Vector3(dia - 0.008f, 0.048f, dia - 0.008f), pal.Tire);
            CreatePart("TireCrown", PrimitiveType.Cylinder, pivot, Vector3.zero, axleRot, new Vector3(dia, 0.032f, dia), pal.Tire);
            CreatePart("RimLip", PrimitiveType.Cylinder, pivot, Vector3.zero, axleRot, new Vector3(0.365f, 0.050f, 0.365f), pal.DarkAlloy);
            CreatePart("RimRecess", PrimitiveType.Cylinder, pivot, Vector3.zero, axleRot, new Vector3(0.325f, 0.052f, 0.325f), pal.SatinBlack);

            // 6-twin-spoke dark 14" Honda Vision alloy wheel
            for (int i = 0; i < 6; i++)
            {
                for (int k = -1; k <= 1; k += 2)
                {
                    float angle = i * 60f + k * 6.5f;
                    Quaternion spokeRot = Quaternion.Euler(angle, 0f, 0f);
                    CreatePart("Spoke" + i + (k < 0 ? "A" : "B"), PrimitiveType.Cube, pivot, spokeRot * new Vector3(0f, 0.082f, 0f), spokeRot, new Vector3(0.106f, 0.122f, 0.011f), pal.DarkAlloy);
                }
            }

            CreatePart("Hub", PrimitiveType.Cylinder, pivot, Vector3.zero, axleRot, new Vector3(0.082f, 0.056f, 0.082f), pal.DarkAlloy);
            CreatePart("HubCap", PrimitiveType.Cylinder, pivot, Vector3.zero, axleRot, new Vector3(0.046f, 0.059f, 0.046f), pal.Chrome);

            if (withBrakeDisc)
            {
                CreatePart("BrakeDisc", PrimitiveType.Cylinder, pivot, new Vector3(-0.060f, 0f, 0f), axleRot, new Vector3(0.21f, 0.003f, 0.21f), pal.DiscMetal);
                CreatePart("BrakeCarrier", PrimitiveType.Cylinder, pivot, new Vector3(-0.0615f, 0f, 0f), axleRot, new Vector3(0.095f, 0.003f, 0.095f), pal.SatinBlack);
            }
            return pivot;
        }

        private static Transform BuildWheelAirBlade14(string name, Transform parent, Vector3 localPos, float radius, BikePalette pal, bool withBrakeDisc)
        {
            Transform pivot = CreateEmpty(name, parent, localPos, Quaternion.identity);
            Quaternion axleRot = Quaternion.Euler(0f, 0f, 90f);
            float dia = radius * 2f;

            CreatePart("Tire", PrimitiveType.Cylinder, pivot, Vector3.zero, axleRot, new Vector3(dia - 0.008f, 0.056f, dia - 0.008f), pal.Tire);
            CreatePart("TireCrown", PrimitiveType.Cylinder, pivot, Vector3.zero, axleRot, new Vector3(dia, 0.038f, dia), pal.Tire);
            CreatePart("RimLip", PrimitiveType.Cylinder, pivot, Vector3.zero, axleRot, new Vector3(0.375f, 0.058f, 0.375f), pal.DarkAlloy);
            CreatePart("RimSportRing", PrimitiveType.Cylinder, pivot, Vector3.zero, axleRot, new Vector3(0.352f, 0.0595f, 0.352f), pal.CrimsonSport);
            CreatePart("RimRecess", PrimitiveType.Cylinder, pivot, Vector3.zero, axleRot, new Vector3(0.336f, 0.061f, 0.336f), pal.SatinBlack);

            // 5-split-Y sport black alloy spokes
            for (int i = 0; i < 5; i++)
            {
                for (int k = -1; k <= 1; k += 2)
                {
                    float angle = i * 72f + k * 8.5f;
                    Quaternion spokeRot = Quaternion.Euler(angle, 0f, 0f);
                    CreatePart("Spoke" + i + (k < 0 ? "A" : "B"), PrimitiveType.Cube, pivot, spokeRot * new Vector3(0f, 0.084f, 0f), spokeRot, new Vector3(0.124f, 0.126f, 0.014f), pal.DarkAlloy);
                }
            }

            CreatePart("Hub", PrimitiveType.Cylinder, pivot, Vector3.zero, axleRot, new Vector3(0.088f, 0.064f, 0.088f), pal.DarkAlloy);
            CreatePart("HubCap", PrimitiveType.Cylinder, pivot, Vector3.zero, axleRot, new Vector3(0.050f, 0.067f, 0.050f), pal.CrimsonSport);

            if (withBrakeDisc)
            {
                CreatePart("BrakeDisc", PrimitiveType.Cylinder, pivot, new Vector3(-0.068f, 0f, 0f), axleRot, new Vector3(0.225f, 0.003f, 0.225f), pal.DiscMetal);
                CreatePart("BrakeCarrier", PrimitiveType.Cylinder, pivot, new Vector3(-0.0695f, 0f, 0f), axleRot, new Vector3(0.10f, 0.003f, 0.10f), pal.SatinBlack);
            }
            return pivot;
        }

        private static Transform BuildWheelWave17(string name, Transform parent, Vector3 localPos, float radius, BikePalette pal, bool withBrakeDisc)
        {
            Transform pivot = CreateEmpty(name, parent, localPos, Quaternion.identity);
            Quaternion axleRot = Quaternion.Euler(0f, 0f, 90f);
            float dia = radius * 2f;

            // Tall slender 17" underbone tire + gleaming silver spoked rim!
            CreatePart("Tire", PrimitiveType.Cylinder, pivot, Vector3.zero, axleRot, new Vector3(dia - 0.008f, 0.036f, dia - 0.008f), pal.Tire);
            CreatePart("TireCrown", PrimitiveType.Cylinder, pivot, Vector3.zero, axleRot, new Vector3(dia, 0.025f, dia), pal.Tire);
            CreatePart("RimLip", PrimitiveType.Cylinder, pivot, Vector3.zero, axleRot, new Vector3(0.455f, 0.038f, 0.455f), pal.Chrome);
            CreatePart("RimRecess", PrimitiveType.Cylinder, pivot, Vector3.zero, axleRot, new Vector3(0.420f, 0.040f, 0.420f), pal.SatinBlack);

            // Crisp bright-silver 5-spoke / classic spoked 17" Honda Wave pattern
            for (int i = 0; i < 8; i++)
            {
                float angle = i * 45f;
                Quaternion spokeRot = Quaternion.Euler(angle, 0f, 0f);
                CreatePart("WaveSpoke" + i, PrimitiveType.Cube, pivot, spokeRot * new Vector3(0f, 0.105f, 0f), spokeRot, new Vector3(0.082f, 0.175f, 0.009f), pal.SilverBright);
            }

            CreatePart("Hub", PrimitiveType.Cylinder, pivot, Vector3.zero, axleRot, new Vector3(0.092f, 0.044f, 0.092f), pal.SilverBright);
            CreatePart("HubCap", PrimitiveType.Cylinder, pivot, Vector3.zero, axleRot, new Vector3(0.054f, 0.047f, 0.054f), pal.Chrome);

            if (withBrakeDisc)
            {
                CreatePart("BrakeDisc", PrimitiveType.Cylinder, pivot, new Vector3(-0.048f, 0f, 0f), axleRot, new Vector3(0.22f, 0.003f, 0.22f), pal.DiscMetal);
                CreatePart("BrakeCarrier", PrimitiveType.Cylinder, pivot, new Vector3(-0.0495f, 0f, 0f), axleRot, new Vector3(0.095f, 0.003f, 0.095f), pal.SilverBright);
            }
            return pivot;
        }

        private static void BuildTelescopicForks(
            Transform handlebarPivot,
            float halfWidth,
            float localZ,
            float topY,
            float bottomY,
            Material bridgeMat,
            Material stanchionMat,
            Material sliderMat,
            Material sealMat)
        {
            CreatePart("SteeringStem", PrimitiveType.Cylinder, handlebarPivot, new Vector3(0f, topY * 0.55f, 0f), Quaternion.identity, new Vector3(0.048f, Mathf.Abs(topY) * 0.52f, 0.048f), sliderMat);
            CreatePart("ForkTopBridge", PrimitiveType.Cube, handlebarPivot, new Vector3(0f, topY, localZ), Quaternion.identity, new Vector3(halfWidth * 2.4f, 0.036f, 0.056f), bridgeMat);

            float midY = Mathf.Lerp(topY, bottomY, 0.45f);
            float lowerMidY = Mathf.Lerp(midY, bottomY, 0.52f);
            float upperHalfLen = Mathf.Abs(midY - topY) * 0.52f;
            float lowerHalfLen = Mathf.Abs(bottomY - midY) * 0.55f;

            for (int side = -1; side <= 1; side += 2)
            {
                float fx = side * halfWidth;
                string s = side < 0 ? "Left" : "Right";
                CreatePart("ForkCap" + s, PrimitiveType.Cylinder, handlebarPivot, new Vector3(fx, topY + 0.022f, localZ), Quaternion.identity, new Vector3(0.036f, 0.011f, 0.036f), stanchionMat);
                CreatePart("ForkStanchion" + s, PrimitiveType.Cylinder, handlebarPivot, new Vector3(fx, Mathf.Lerp(topY, midY, 0.5f), localZ), Quaternion.identity, new Vector3(0.032f, upperHalfLen, 0.032f), stanchionMat);
                CreatePart("ForkSeal" + s, PrimitiveType.Cylinder, handlebarPivot, new Vector3(fx, midY, localZ), Quaternion.identity, new Vector3(0.046f, 0.011f, 0.046f), sealMat);
                CreatePart("ForkSlider" + s, PrimitiveType.Cylinder, handlebarPivot, new Vector3(fx, lowerMidY, localZ), Quaternion.identity, new Vector3(0.044f, lowerHalfLen, 0.044f), sliderMat);
            }
        }

        private static void BuildCurvedMudguard(
            Transform frontAxleFrame,
            float arcRadius,
            float width,
            float segmentLength,
            Material bodyMat,
            List<Renderer> paintRenderers)
        {
            float[] fenderAngles = { 38f, 6f, -24f };
            for (int i = 0; i < fenderAngles.Length; i++)
            {
                float a = fenderAngles[i];
                float rad = a * Mathf.Deg2Rad;
                Vector3 pos = new Vector3(0f, arcRadius * Mathf.Cos(rad), arcRadius * Mathf.Sin(rad));
                Renderer r = CreatePart("FrontMudguard" + i, PrimitiveType.Capsule, frontAxleFrame, pos, Quaternion.Euler(90f + a, 0f, 0f), new Vector3(width, segmentLength, 0.042f), bodyMat);
                paintRenderers?.Add(r);
            }
        }

        private static void BuildRearShock(
            string name,
            Transform parent,
            Vector3 midPos,
            Material chromeMat,
            Material springMat,
            Material mountMat,
            bool withReservoir,
            Material reservoirMat)
        {
            Transform shock = CreateEmpty(name, parent, midPos, Quaternion.Euler(17f, 0f, 0f));
            CreatePart("ShockRod", PrimitiveType.Cylinder, shock, Vector3.zero, Quaternion.identity, new Vector3(0.020f, 0.130f, 0.020f), chromeMat);
            CreatePart("ShockTopEye", PrimitiveType.Cylinder, shock, new Vector3(0f, 0.134f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.028f, 0.014f, 0.028f), mountMat);
            CreatePart("ShockBottomEye", PrimitiveType.Cylinder, shock, new Vector3(0f, -0.134f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.028f, 0.014f, 0.028f), mountMat);

            for (int i = 0; i < 6; i++)
            {
                float y = -0.080f + i * 0.032f;
                CreatePart("SpringCoil" + i, PrimitiveType.Cylinder, shock, new Vector3(0f, y, 0f), Quaternion.Euler(0f, 0f, i % 2 == 0 ? 4f : -4f), new Vector3(0.048f, 0.005f, 0.048f), springMat);
            }

            if (withReservoir && reservoirMat != null)
            {
                CreatePart("ShockPiggybackCanister", PrimitiveType.Cylinder, shock, new Vector3(0f, 0.072f, -0.040f), Quaternion.identity, new Vector3(0.032f, 0.048f, 0.032f), reservoirMat);
            }
        }

        private static void BuildRearMudguardAndPlate(Transform visualRoot, ScooterRigRefs refs, Vector3 platePos, BikePalette pal)
        {
            CreatePart("RearMudguard", PrimitiveType.Cube, visualRoot, platePos + new Vector3(0f, 0.042f, 0.052f), Quaternion.Euler(-40f, 0f, 0f), new Vector3(0.148f, 0.205f, 0.020f), pal.SatinBlack);
            Quaternion plateRot = Quaternion.Euler(12f, 0f, 0f);
            CreatePart("LicensePlateFrame", PrimitiveType.Cube, visualRoot, platePos + plateRot * new Vector3(0f, 0f, 0.004f), plateRot, new Vector3(0.184f, 0.122f, 0.006f), pal.SatinBlack);
            CreatePart("LicensePlate", PrimitiveType.Cube, visualRoot, platePos, plateRot, new Vector3(0.172f, 0.110f, 0.005f), pal.PlateWhite);
            refs.LicensePlateTextAnchor = CreateEmpty("LicensePlateTextAnchor", visualRoot, platePos + plateRot * new Vector3(0f, 0f, -0.0036f), plateRot);
        }

        private static Light CreateHeadlightSpot(Transform parent, Vector3 localPos, Quaternion localRot)
        {
            GameObject spotGo = new GameObject("HeadlightSpot");
            spotGo.transform.SetParent(parent, false);
            spotGo.transform.localPosition = localPos;
            spotGo.transform.localRotation = localRot;

            Light spot = spotGo.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.color = new Color(1f, 0.95f, 0.86f, 1f);
            spot.range = 30f;
            spot.spotAngle = 64f;
            spot.innerSpotAngle = 34f;
            spot.intensity = 0f;
            spot.shadows = LightShadows.None;
            spot.renderMode = LightRenderMode.Auto;
            spot.enabled = false;
            return spot;
        }

        private static void BuildDashboardCluster(
            Transform barLevel,
            ScooterRigRefs refs,
            Vector3 lcdPos,
            float bezelW,
            float bezelH,
            Material bezelMat,
            Material trimMat,
            Material glassMat,
            Material visorMat,
            List<Renderer> visorPaintList)
        {
            Quaternion lcdRot = Quaternion.Euler(30.5f, 0f, 0f);
            Vector3 lcdFwd = lcdRot * Vector3.forward;
            Vector3 lcdUp = lcdRot * Vector3.up;

            CreatePart("LcdBezelFrame", PrimitiveType.Cube, barLevel, lcdPos + lcdFwd * 0.010f, lcdRot, new Vector3(bezelW, bezelH, 0.012f), bezelMat);
            CreatePart("LcdAccentTrim", PrimitiveType.Cube, barLevel, lcdPos + lcdFwd * 0.0105f - lcdUp * (bezelH * 0.50f), lcdRot, new Vector3(bezelW, 0.005f, 0.014f), trimMat);
            CreatePart("LcdGlass", PrimitiveType.Cube, barLevel, lcdPos + lcdFwd * 0.0035f, lcdRot, new Vector3(bezelW - 0.014f, bezelH - 0.012f, 0.003f), glassMat);
            Renderer visor = CreatePart("LcdSunVisor", PrimitiveType.Cube, barLevel, lcdPos + lcdUp * (bezelH * 0.52f) + lcdFwd * 0.004f, lcdRot * Quaternion.Euler(-28f, 0f, 0f), new Vector3(bezelW, 0.008f, 0.032f), visorMat);
            visorPaintList?.Add(visor);

            refs.DashboardLcdAnchor = CreateEmpty("DashboardLcdAnchor", barLevel, lcdPos, lcdRot);
        }

        private static void BuildSharedHandlebarControls(
            Transform handlebarPivot,
            ScooterRigRefs refs,
            Quaternion levelOnBarRot,
            BikePalette pal,
            bool angularSportMirrors,
            bool chromeMirrorStalks)
        {
            // Brushed alloy handlebar tubes + switch pods
            CreatePart("HandlebarTubeLeft", PrimitiveType.Cylinder, handlebarPivot, new Vector3(-0.205f, 0.026f, -0.036f), levelOnBarRot * Quaternion.Euler(0f, 10f, 90f), new Vector3(0.025f, 0.115f, 0.025f), pal.Alloy);
            CreatePart("HandlebarTubeRight", PrimitiveType.Cylinder, handlebarPivot, new Vector3(0.205f, 0.026f, -0.036f), levelOnBarRot * Quaternion.Euler(0f, -10f, 90f), new Vector3(0.025f, 0.115f, 0.025f), pal.Alloy);
            CreatePart("LeftSwitchPod", PrimitiveType.Cube, handlebarPivot, new Vector3(-0.215f, 0.030f, -0.048f), levelOnBarRot, new Vector3(0.045f, 0.044f, 0.046f), pal.SatinBlack);
            CreatePart("RightSwitchPod", PrimitiveType.Cube, handlebarPivot, new Vector3(0.215f, 0.030f, -0.048f), levelOnBarRot, new Vector3(0.045f, 0.044f, 0.046f), pal.SatinBlack);
            CreatePart("LeftTurnButton", PrimitiveType.Cube, handlebarPivot, new Vector3(-0.215f, 0.054f, -0.052f), levelOnBarRot, new Vector3(0.016f, 0.006f, 0.012f), pal.AmberLens);
            CreatePart("RightStartButton", PrimitiveType.Cube, handlebarPivot, new Vector3(0.215f, 0.054f, -0.052f), levelOnBarRot, new Vector3(0.016f, 0.006f, 0.012f), pal.CaliperRed);

            // LeftHandGrip at exact contract local (-0.31, 0.03, -0.06)
            Transform leftHandGrip = CreateEmpty("LeftHandGrip", handlebarPivot, new Vector3(-0.31f, 0.03f, -0.06f), levelOnBarRot);
            refs.LeftHandGrip = leftHandGrip;
            CreatePart("LeftGripRubber", PrimitiveType.Cylinder, leftHandGrip, Vector3.zero, Quaternion.Euler(0f, 0f, 90f), new Vector3(0.038f, 0.064f, 0.038f), pal.Tire);
            CreatePart("LeftGripCollar", PrimitiveType.Cylinder, leftHandGrip, new Vector3(0.066f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.044f, 0.008f, 0.044f), pal.Chrome);
            CreatePart("LeftBarEnd", PrimitiveType.Cylinder, leftHandGrip, new Vector3(-0.072f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.034f, 0.012f, 0.034f), pal.Chrome);

            // RightHandGrip at exact contract local (+0.31, 0.03, -0.06)
            Transform rightHandGrip = CreateEmpty("RightHandGrip", handlebarPivot, new Vector3(0.31f, 0.03f, -0.06f), levelOnBarRot);
            refs.RightHandGrip = rightHandGrip;

            Transform throttleGripVisual = CreateEmpty("ThrottleGripVisual", rightHandGrip, Vector3.zero, Quaternion.identity);
            refs.ThrottleGripVisual = throttleGripVisual;
            CreatePart("RightGripRubber", PrimitiveType.Cylinder, throttleGripVisual, Vector3.zero, Quaternion.Euler(0f, 0f, 90f), new Vector3(0.040f, 0.064f, 0.040f), pal.Tire);
            CreatePart("ThrottleCollar", PrimitiveType.Cylinder, throttleGripVisual, new Vector3(-0.066f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.046f, 0.009f, 0.046f), pal.Chrome);
            CreatePart("ThrottleIndexStrip", PrimitiveType.Cube, throttleGripVisual, new Vector3(-0.042f, 0.0205f, 0f), Quaternion.identity, new Vector3(0.032f, 0.004f, 0.009f), pal.ThrottleAccent);
            CreatePart("ThrottleRibA", PrimitiveType.Cube, throttleGripVisual, new Vector3(0.012f, 0.020f, 0f), Quaternion.identity, new Vector3(0.078f, 0.003f, 0.006f), pal.Charcoal);
            CreatePart("ThrottleRibB", PrimitiveType.Cube, throttleGripVisual, new Vector3(0.012f, 0f, 0.020f), Quaternion.identity, new Vector3(0.078f, 0.006f, 0.003f), pal.Charcoal);
            CreatePart("RightBarEnd", PrimitiveType.Cylinder, rightHandGrip, new Vector3(0.072f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.034f, 0.012f, 0.034f), pal.Chrome);

            // Brake levers
            Transform leftBrakeLeverPivot = CreateEmpty("LeftBrakeLeverPivot", handlebarPivot, new Vector3(-0.215f, 0.026f, -0.015f), levelOnBarRot);
            refs.LeftBrakeLeverPivot = leftBrakeLeverPivot;
            BuildBrakeLeverGeometry(leftBrakeLeverPivot, -1f, pal.Alloy);

            Transform rightBrakeLeverPivot = CreateEmpty("RightBrakeLeverPivot", handlebarPivot, new Vector3(0.215f, 0.026f, -0.015f), levelOnBarRot);
            refs.RightBrakeLeverPivot = rightBrakeLeverPivot;
            BuildBrakeLeverGeometry(rightBrakeLeverPivot, 1f, pal.Alloy);

            // Side mirrors
            Material stalkMat = chromeMirrorStalks ? pal.Chrome : pal.SatinBlack;
            BuildMirror("LeftMirror", handlebarPivot, -1f, levelOnBarRot, stalkMat, pal.SatinBlack, pal.MirrorGlass, angularSportMirrors);
            BuildMirror("RightMirror", handlebarPivot, 1f, levelOnBarRot, stalkMat, pal.SatinBlack, pal.MirrorGlass, angularSportMirrors);
        }

        private static void BuildBrakeLeverGeometry(Transform pivot, float sideSign, Material leverMat)
        {
            CreatePart("LeverMount", PrimitiveType.Cylinder, pivot, Vector3.zero, Quaternion.identity, new Vector3(0.022f, 0.012f, 0.022f), leverMat);
            CreatePart("LeverArm", PrimitiveType.Cube, pivot, new Vector3(sideSign * 0.068f, 0f, 0.016f), Quaternion.Euler(0f, -sideSign * 14f, 0f), new Vector3(0.135f, 0.012f, 0.015f), leverMat);
            CreatePart("LeverBallTip", PrimitiveType.Sphere, pivot, new Vector3(sideSign * 0.138f, 0f, 0.034f), Quaternion.identity, new Vector3(0.022f, 0.022f, 0.022f), leverMat);
        }

        private static void BuildMirror(
            string name,
            Transform handlebarPivot,
            float sideSign,
            Quaternion levelRot,
            Material stalkMat,
            Material backMat,
            Material glassMat,
            bool angularSport)
        {
            Transform mirrorRoot = CreateEmpty(name, handlebarPivot, new Vector3(sideSign * 0.165f, 0.056f, -0.018f), levelRot);
            CreatePart("Stalk", PrimitiveType.Cylinder, mirrorRoot, new Vector3(sideSign * 0.048f, 0.068f, 0.008f), Quaternion.Euler(6f, 0f, -sideSign * 34f), new Vector3(0.011f, 0.082f, 0.011f), stalkMat);

            Transform head = CreateEmpty("MirrorHead", mirrorRoot, new Vector3(sideSign * 0.105f, 0.135f, 0.018f), Quaternion.Euler(8f, -sideSign * 16f, angularSport ? -sideSign * 8f : 0f));
            if (angularSport)
            {
                CreatePart("Backing", PrimitiveType.Cube, head, new Vector3(0f, 0f, 0.005f), Quaternion.identity, new Vector3(0.122f, 0.062f, 0.018f), backMat);
                CreatePart("Glass", PrimitiveType.Cube, head, new Vector3(0f, 0f, -0.005f), Quaternion.identity, new Vector3(0.106f, 0.048f, 0.005f), glassMat);
            }
            else
            {
                CreatePart("Backing", PrimitiveType.Sphere, head, new Vector3(0f, 0f, 0.005f), Quaternion.identity, new Vector3(0.112f, 0.068f, 0.022f), backMat);
                CreatePart("Glass", PrimitiveType.Cube, head, new Vector3(0f, 0f, -0.006f), Quaternion.identity, new Vector3(0.094f, 0.052f, 0.006f), glassMat);
            }
        }

        // =====================================================================
        // COLLIDER, HIERARCHY & MATERIAL PERSISTENCE HELPERS
        // =====================================================================

        private static BikePalette BuildPalette(BikeModelType modelType, Color bodyColor)
        {
            return new BikePalette
            {
                Body = GetOrCreatePaintMaterial(modelType, bodyColor),
                Charcoal = GetOrCreateMaterial("ScooterCharcoal", new Color(0.12f, 0.13f, 0.15f, 1f), 0.10f, 0.34f),
                SatinBlack = GetOrCreateMaterial("ScooterSatinBlack", new Color(0.07f, 0.075f, 0.085f, 1f), 0.20f, 0.50f),
                Tire = GetOrCreateMaterial("ScooterTire", new Color(0.072f, 0.075f, 0.082f, 1f), 0.0f, 0.14f),
                SeatDark = GetOrCreateMaterial("ScooterSeat", new Color(0.115f, 0.110f, 0.112f, 1f), 0.02f, 0.38f),
                SeatAccent = GetOrCreateMaterial("ScooterSeatAccent", new Color(0.56f, 0.36f, 0.22f, 1f), 0.02f, 0.36f),
                Alloy = GetOrCreateMaterial("ScooterAlloy", new Color(0.70f, 0.72f, 0.75f, 1f), 0.78f, 0.58f),
                DarkAlloy = GetOrCreateMaterial("ScooterDarkAlloy", new Color(0.22f, 0.24f, 0.27f, 1f), 0.68f, 0.52f),
                SilverBright = GetOrCreateMaterial("ScooterSilverBright", new Color(0.80f, 0.83f, 0.86f, 1f), 0.84f, 0.72f),
                Chrome = GetOrCreateMaterial("ScooterChrome", new Color(0.88f, 0.90f, 0.92f, 1f), 0.95f, 0.93f),
                LcdGlass = GetOrCreateMaterial("ScooterLcdGlass", new Color(0.018f, 0.024f, 0.032f, 1f), 0.30f, 0.96f),
                MirrorGlass = GetOrCreateMaterial("ScooterMirrorGlass", new Color(0.66f, 0.76f, 0.84f, 1f), 0.88f, 0.94f),
                PlateWhite = GetOrCreateMaterial("ScooterPlateWhite", new Color(0.95f, 0.95f, 0.93f, 1f), 0.0f, 0.30f),
                AmberLens = GetOrCreateMaterial("ScooterAmberLens", new Color(0.98f, 0.62f, 0.12f, 1f), 0.05f, 0.85f),
                RedLens = GetOrCreateMaterial("ScooterRedLensHousing", new Color(0.45f, 0.05f, 0.06f, 1f), 0.10f, 0.88f),
                DiscMetal = GetOrCreateMaterial("ScooterBrakeDisc", new Color(0.54f, 0.56f, 0.60f, 1f), 0.85f, 0.44f),
                CaliperRed = GetOrCreateMaterial("ScooterCaliper", new Color(0.76f, 0.13f, 0.12f, 1f), 0.30f, 0.60f),
                CaliperSilver = GetOrCreateMaterial("ScooterCaliperSilver", new Color(0.68f, 0.70f, 0.74f, 1f), 0.72f, 0.58f),
                HeadlightEmissive = GetOrCreateEmissiveMaterial("ScooterHeadlight", new Color(1f, 0.97f, 0.90f, 1f), new Color(1f, 0.95f, 0.82f, 1f) * 2.0f, 0.92f),
                DrlEmissive = GetOrCreateEmissiveMaterial("ScooterDrlLed", new Color(0.92f, 0.98f, 1f, 1f), new Color(0.80f, 0.94f, 1f, 1f) * 2.6f, 0.90f),
                TaillightEmissive = GetOrCreateEmissiveMaterial("ScooterTaillight", new Color(0.85f, 0.12f, 0.12f, 1f), new Color(0.95f, 0.12f, 0.12f, 1f) * 1.6f, 0.80f),
                ThrottleAccent = GetOrCreateMaterial("ScooterThrottleAccent", new Color(0.92f, 0.38f, 0.24f, 1f), 0.10f, 0.55f),
                CrimsonSport = GetOrCreateMaterial("ScooterAirBladeCrimson", new Color(0.82f, 0.11f, 0.13f, 1f), 0.16f, 0.72f),
                GoldShock = GetOrCreateMaterial("ScooterGoldShock", new Color(0.88f, 0.68f, 0.18f, 1f), 0.86f, 0.78f),
                SmokedWindscreen = GetOrCreateTransparentMaterial("ScooterSmokedWindscreen", new Color(0.05f, 0.07f, 0.10f, 0.64f), 0.94f),
                WaveWhiteShield = GetOrCreateMaterial("ScooterWaveWhiteShield", new Color(0.96f, 0.97f, 0.98f, 1f), 0.06f, 0.74f),
                EngineGunmetal = GetOrCreateMaterial("ScooterEngineGunmetal", new Color(0.28f, 0.30f, 0.33f, 1f), 0.72f, 0.44f)
            };
        }

        private static Material GetOrCreatePaintMaterial(BikeModelType modelType, Color bodyColor)
        {
            float metallic;
            float smoothness;
            switch (modelType)
            {
                case BikeModelType.HondaAirBlade:
                    metallic = 0.18f;
                    smoothness = 0.42f;
                    break;
                case BikeModelType.HondaWave:
                    metallic = 0.10f;
                    smoothness = 0.74f;
                    break;
                default:
                    metallic = 0.12f;
                    smoothness = 0.78f;
                    break;
            }

            Color32 c32 = bodyColor;
            string matName = $"ScooterBodyPaint_{modelType}_{c32.r:X2}{c32.g:X2}{c32.b:X2}";
            return GetOrCreateMaterial(matName, bodyColor, metallic, smoothness);
        }

        private static string GetDefaultOwnerLabel(BikeModelType modelType)
        {
            switch (modelType)
            {
                case BikeModelType.HondaAirBlade:
                    return "Honda Air Blade (Long)";
                case BikeModelType.HondaWave:
                    return "Honda Wave (Huy)";
                default:
                    return "Honda Vision (Mạnh)";
            }
        }

        private static string GetDefaultPlate(BikeModelType modelType)
        {
            switch (modelType)
            {
                case BikeModelType.HondaAirBlade:
                    return "29-E2 789.02";
                case BikeModelType.HondaWave:
                    return "29-E2 789.03";
                default:
                    return "29-E2 789.01";
            }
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

        private static Material GetOrCreateMaterial(string matName, Color color, float metallic, float smoothness)
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                if (EditorMaterials.TryGetValue(matName, out Material cachedEd) && cachedEd != null)
                {
                    return cachedEd;
                }

                EnsureEditorFolder(EditorMaterialsDir);
                string assetPath = $"{EditorMaterialsDir}/{matName}.mat";
                Material existing = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
                if (existing != null)
                {
                    ApplyLitProperties(existing, color, metallic, smoothness, false);
                    EditorMaterials[matName] = existing;
                    return existing;
                }

                Material created = CreateMaterialInstance(matName, color, metallic, smoothness, false);
                AssetDatabase.CreateAsset(created, assetPath);
                EditorUtility.SetDirty(created);
                _createdEditorAssetThisCall = true;
                EditorMaterials[matName] = created;
                return created;
            }
#endif

            if (RuntimeMaterials.TryGetValue(matName, out Material cachedRt) && cachedRt != null)
            {
                return cachedRt;
            }

            Material rtMat = CreateMaterialInstance(matName, color, metallic, smoothness, false);
            RuntimeMaterials[matName] = rtMat;
            return rtMat;
        }

        private static Material GetOrCreateEmissiveMaterial(string matName, Color baseColor, Color emissionColor, float smoothness)
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                if (EditorMaterials.TryGetValue(matName, out Material cachedEd) && cachedEd != null)
                {
                    return cachedEd;
                }

                EnsureEditorFolder(EditorMaterialsDir);
                string assetPath = $"{EditorMaterialsDir}/{matName}.mat";
                Material existing = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
                if (existing != null)
                {
                    ApplyLitProperties(existing, baseColor, 0.0f, smoothness, false);
                    ApplyEmissive(existing, emissionColor);
                    EditorMaterials[matName] = existing;
                    return existing;
                }

                Material created = CreateMaterialInstance(matName, baseColor, 0.0f, smoothness, false);
                ApplyEmissive(created, emissionColor);
                AssetDatabase.CreateAsset(created, assetPath);
                EditorUtility.SetDirty(created);
                _createdEditorAssetThisCall = true;
                EditorMaterials[matName] = created;
                return created;
            }
#endif

            if (RuntimeMaterials.TryGetValue(matName, out Material cachedRt) && cachedRt != null)
            {
                return cachedRt;
            }

            Material rtMat = CreateMaterialInstance(matName, baseColor, 0.0f, smoothness, false);
            ApplyEmissive(rtMat, emissionColor);
            RuntimeMaterials[matName] = rtMat;
            return rtMat;
        }

        private static Material GetOrCreateTransparentMaterial(string matName, Color rgba, float smoothness)
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                if (EditorMaterials.TryGetValue(matName, out Material cachedEd) && cachedEd != null)
                {
                    return cachedEd;
                }

                EnsureEditorFolder(EditorMaterialsDir);
                string assetPath = $"{EditorMaterialsDir}/{matName}.mat";
                Material existing = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
                if (existing != null)
                {
                    ApplyLitProperties(existing, rgba, 0.08f, smoothness, true);
                    EditorMaterials[matName] = existing;
                    return existing;
                }

                Material created = CreateMaterialInstance(matName, rgba, 0.08f, smoothness, true);
                AssetDatabase.CreateAsset(created, assetPath);
                EditorUtility.SetDirty(created);
                _createdEditorAssetThisCall = true;
                EditorMaterials[matName] = created;
                return created;
            }
#endif

            if (RuntimeMaterials.TryGetValue(matName, out Material cachedRt) && cachedRt != null)
            {
                return cachedRt;
            }

            Material rtMat = CreateMaterialInstance(matName, rgba, 0.08f, smoothness, true);
            RuntimeMaterials[matName] = rtMat;
            return rtMat;
        }

        private static Material CreateMaterialInstance(string name, Color color, float metallic, float smoothness, bool transparent)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = new Material(shader) { name = name };
            ApplyLitProperties(mat, color, metallic, smoothness, transparent);
            return mat;
        }

        private static void ApplyLitProperties(Material mat, Color color, float metallic, float smoothness, bool transparent)
        {
            if (mat.HasProperty(BaseColorProp)) mat.SetColor(BaseColorProp, color);
            if (mat.HasProperty(ColorProp)) mat.SetColor(ColorProp, color);
            if (mat.HasProperty(MetallicProp)) mat.SetFloat(MetallicProp, metallic);
            if (mat.HasProperty(SmoothnessProp)) mat.SetFloat(SmoothnessProp, smoothness);
            if (mat.HasProperty(GlossinessProp)) mat.SetFloat(GlossinessProp, smoothness);

            if (transparent)
            {
                if (mat.HasProperty(SurfaceProp)) mat.SetFloat(SurfaceProp, 1f);
                if (mat.HasProperty(BlendProp)) mat.SetFloat(BlendProp, 0f);
                if (mat.HasProperty(SrcBlendProp)) mat.SetInt(SrcBlendProp, (int)BlendMode.SrcAlpha);
                if (mat.HasProperty(DstBlendProp)) mat.SetInt(DstBlendProp, (int)BlendMode.OneMinusSrcAlpha);
                if (mat.HasProperty(ZWriteProp)) mat.SetInt(ZWriteProp, 0);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.renderQueue = (int)RenderQueue.Transparent;
            }
        }

        private static void ApplyEmissive(Material mat, Color emissionColor)
        {
            if (mat.HasProperty(EmissionColorProp))
            {
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                mat.SetColor(EmissionColorProp, emissionColor);
            }
        }

#if UNITY_EDITOR
        private static void EnsureEditorFolder(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath))
            {
                return;
            }

            string[] parts = folderPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }
#endif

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
#if UNITY_EDITOR
                GameObject go = obj as GameObject;
                if (go != null && PrefabUtility.IsPartOfPrefabInstance(go))
                {
                    GameObject outermost = PrefabUtility.GetOutermostPrefabInstanceRoot(go);
                    if (outermost != null)
                    {
                        PrefabUtility.UnpackPrefabInstance(outermost, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                    }
                }
#endif
                Object.DestroyImmediate(obj);
            }
        }
    }
}
