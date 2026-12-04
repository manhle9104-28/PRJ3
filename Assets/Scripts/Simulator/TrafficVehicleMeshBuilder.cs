using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PRJ3.Simulator
{
    /// <summary>
    /// Five distinct authentic Hanoi street vehicle archetypes built procedurally with cached URP Lit materials.
    /// </summary>
    public enum TrafficVehicleKind
    {
        HanoiSedan = 0,
        HanoiSuv = 1,
        HanoiBus = 2,
        NpcScooter = 3,
        HanoiShipper = 4
    }

    /// <summary>
    /// Lightweight handle returned by <see cref="TrafficVehicleMeshBuilder.BuildVehicle"/> so
    /// <see cref="RushHourTrafficController"/> can spin wheels, illuminate brake lights, flash headlights,
    /// and size each vehicle's root physical <see cref="BoxCollider"/> with zero runtime allocations.
    /// </summary>
    public sealed class TrafficVehicleVisual
    {
        public GameObject Root;
        public Transform VisualRoot;
        public Renderer[] BrakeLightRenderers;
        public Renderer[] HeadlightRenderers;
        public Transform[] WheelTransforms;
        public Vector3 CollisionBoundsSize;
        public Vector3 CollisionBoundsCenter;
        public float WheelRadius;
        public TrafficVehicleKind VehicleKind;

        private bool _isBraking;
        private bool _isHeadlightFlashing;

        public void SetBraking(bool braking)
        {
            if (_isBraking == braking || BrakeLightRenderers == null)
            {
                return;
            }

            _isBraking = braking;
            Material targetMat = TrafficVehicleMeshBuilder.GetBrakeLightMaterial(braking);
            if (targetMat == null)
            {
                return;
            }

            for (int i = 0; i < BrakeLightRenderers.Length; i++)
            {
                if (BrakeLightRenderers[i] != null)
                {
                    BrakeLightRenderers[i].sharedMaterial = targetMat;
                }
            }
        }

        public void SetHeadlightFlash(bool flashing)
        {
            if (_isHeadlightFlashing == flashing || HeadlightRenderers == null)
            {
                return;
            }

            _isHeadlightFlashing = flashing;
            Material targetMat = TrafficVehicleMeshBuilder.GetHeadlightMaterial(flashing);
            if (targetMat == null)
            {
                return;
            }

            for (int i = 0; i < HeadlightRenderers.Length; i++)
            {
                if (HeadlightRenderers[i] != null)
                {
                    HeadlightRenderers[i].sharedMaterial = targetMat;
                }
            }
        }

        public void SpinWheels(float speedMs, float deltaTime)
        {
            if (WheelTransforms == null || WheelRadius <= 0.01f || Mathf.Abs(speedMs) < 0.01f)
            {
                return;
            }

            float angleDeg = (speedMs / WheelRadius) * Mathf.Rad2Deg * deltaTime;
            for (int i = 0; i < WheelTransforms.Length; i++)
            {
                if (WheelTransforms[i] != null)
                {
                    WheelTransforms[i].Rotate(angleDeg, 0f, 0f, Space.Self);
                }
            }
        }
    }

    /// <summary>
    /// Procedural high-craft, mobile-friendly URP Lit vehicle factory for West Hanoi traffic.
    /// Caches all shared URP Lit materials and crisp procedural bitmap-font textures (Vietnamese license plates,
    /// Transerco Hanoi Bus route boards, and Grab/ShopeeFood/Xanh SM delivery boxes) so there are
    /// zero per-vehicle material leaks and zero pink shaders.
    /// </summary>
    public static class TrafficVehicleMeshBuilder
    {
        private static readonly int BaseColorProp = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorProp = Shader.PropertyToID("_Color");
        private static readonly int BaseMapProp = Shader.PropertyToID("_BaseMap");
        private static readonly int MainTexProp = Shader.PropertyToID("_MainTex");
        private static readonly int SmoothnessProp = Shader.PropertyToID("_Smoothness");
        private static readonly int MetallicProp = Shader.PropertyToID("_Metallic");
        private static readonly int EmissionColorProp = Shader.PropertyToID("_EmissionColor");

        private sealed class SharedPalette
        {
            public Material TireMat;
            public Material AlloyRimMat;
            public Material ChromeMat;
            public Material DarkTrimMat;
            public Material GlassMat;
            public Material HeadlightIdleMat;
            public Material HeadlightFlashMat;
            public Material DrlWhiteMat;
            public Material BrakeIdleMat;
            public Material BrakeActiveMat;
            public Material TurnAmberMat;
            public Material BusYellowMat;
            public Material BusRedMat;
            public Material BusBlueMat;
            public Material BusWhiteMat;
            public Material BusRoofAcMat;
            public Material SkinMat;
            public Material TrouserDarkMat;
            public Material SeatLeatherMat;
            public Material[] SedanBodyMats;
            public Material[] SuvBodyMats;
            public Material[] ScooterBodyMats;
            public Material[] CommuterJacketMats;
            public Material[] CommuterHelmetMats;
            public Material[] CarPlateMats;
            public Material[] BusPlateMats;
            public Material[] BusRouteBoardMats;
            public Material BikePlateMat;
            public Material GrabGreenMat;
            public Material GrabBoxMat;
            public Material ShopeeOrangeMat;
            public Material ShopeeBoxMat;
            public Material XanhSmCyanMat;
            public Material XanhSmBoxMat;

            public readonly List<Material> AllMaterials = new List<Material>();
            public readonly List<Texture2D> AllTextures = new List<Texture2D>();

            public bool IsValid => TireMat != null && BrakeIdleMat != null && BrakeActiveMat != null;
        }

        private static SharedPalette _palette;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _palette = null;
        }

        public static Material GetBrakeLightMaterial(bool braking)
        {
            SharedPalette pal = EnsurePalette();
            return braking ? pal.BrakeActiveMat : pal.BrakeIdleMat;
        }

        public static Material GetHeadlightMaterial(bool flashing)
        {
            SharedPalette pal = EnsurePalette();
            return flashing ? pal.HeadlightFlashMat : pal.HeadlightIdleMat;
        }

        /// <summary>
        /// Releases cached shared materials and procedural textures when the traffic system shuts down.
        /// </summary>
        public static void DisposeSharedMaterials()
        {
            if (_palette == null)
            {
                return;
            }

            for (int i = 0; i < _palette.AllMaterials.Count; i++)
            {
                Material m = _palette.AllMaterials[i];
                if (m != null)
                {
                    if (Application.isPlaying) Object.Destroy(m);
                    else Object.DestroyImmediate(m);
                }
            }

            for (int i = 0; i < _palette.AllTextures.Count; i++)
            {
                Texture2D t = _palette.AllTextures[i];
                if (t != null)
                {
                    if (Application.isPlaying) Object.Destroy(t);
                    else Object.DestroyImmediate(t);
                }
            }

            _palette.AllMaterials.Clear();
            _palette.AllTextures.Clear();
            _palette = null;
        }

        /// <summary>
        /// Builds one of the 5 Hanoi street vehicle archetypes under <paramref name="parent"/>.
        /// Caller attaches the single root <see cref="BoxCollider"/> using <see cref="TrafficVehicleVisual.CollisionBoundsSize"/>
        /// and <see cref="TrafficVehicleVisual.CollisionBoundsCenter"/>.
        /// </summary>
        public static TrafficVehicleVisual BuildVehicle(
            TrafficVehicleKind kind,
            int variantIndex,
            Transform parent,
            string rootName = null)
        {
            SharedPalette pal = EnsurePalette();

            string objName = string.IsNullOrEmpty(rootName)
                ? $"Hanoi_{kind}_{variantIndex:00}"
                : rootName;

            GameObject root = new GameObject(objName);
            if (parent != null)
            {
                root.transform.SetParent(parent, false);
            }

            GameObject visualRoot = new GameObject("VisualRoot");
            visualRoot.transform.SetParent(root.transform, false);

            List<Renderer> brakeRenderers = new List<Renderer>(4);
            List<Renderer> headRenderers = new List<Renderer>(4);
            List<Transform> wheelTransforms = new List<Transform>(4);

            Vector3 boundsSize;
            Vector3 boundsCenter;
            float wheelRadius;

            switch (kind)
            {
                case TrafficVehicleKind.HanoiSedan:
                    BuildHanoiSedan(visualRoot.transform, pal, variantIndex, brakeRenderers, headRenderers, wheelTransforms);
                    boundsSize = new Vector3(1.82f, 1.46f, 4.46f);
                    boundsCenter = new Vector3(0f, 0.73f, 0f);
                    wheelRadius = 0.32f;
                    break;

                case TrafficVehicleKind.HanoiSuv:
                    BuildHanoiSuv(visualRoot.transform, pal, variantIndex, brakeRenderers, headRenderers, wheelTransforms);
                    boundsSize = new Vector3(1.94f, 1.72f, 4.66f);
                    boundsCenter = new Vector3(0f, 0.86f, 0f);
                    wheelRadius = 0.37f;
                    break;

                case TrafficVehicleKind.HanoiBus:
                    BuildHanoiTransercoBus(visualRoot.transform, pal, variantIndex, brakeRenderers, headRenderers, wheelTransforms);
                    boundsSize = new Vector3(2.40f, 3.00f, 8.60f);
                    boundsCenter = new Vector3(0f, 1.50f, 0f);
                    wheelRadius = 0.48f;
                    break;

                case TrafficVehicleKind.HanoiShipper:
                    BuildHanoiShipper(visualRoot.transform, pal, variantIndex, brakeRenderers, headRenderers, wheelTransforms);
                    boundsSize = new Vector3(0.82f, 1.58f, 2.10f);
                    boundsCenter = new Vector3(0f, 0.79f, -0.02f);
                    wheelRadius = 0.27f;
                    break;

                default:
                    BuildNpcScooter(visualRoot.transform, pal, variantIndex, brakeRenderers, headRenderers, wheelTransforms);
                    boundsSize = new Vector3(0.78f, 1.56f, 1.98f);
                    boundsCenter = new Vector3(0f, 0.78f, 0f);
                    wheelRadius = 0.27f;
                    break;
            }

            return new TrafficVehicleVisual
            {
                Root = root,
                VisualRoot = visualRoot.transform,
                BrakeLightRenderers = brakeRenderers.ToArray(),
                HeadlightRenderers = headRenderers.ToArray(),
                WheelTransforms = wheelTransforms.ToArray(),
                CollisionBoundsSize = boundsSize,
                CollisionBoundsCenter = boundsCenter,
                WheelRadius = wheelRadius,
                VehicleKind = kind
            };
        }

        // ------------------------------------------------------------------
        // 1. Hanoi Sedan (Vios / VinFast Lux style)
        // ------------------------------------------------------------------

        private static void BuildHanoiSedan(
            Transform parent,
            SharedPalette pal,
            int variant,
            List<Renderer> brakes,
            List<Renderer> heads,
            List<Transform> wheels)
        {
            Material bodyMat = pal.SedanBodyMats[Mathf.Abs(variant) % pal.SedanBodyMats.Length];
            Material plateMat = pal.CarPlateMats[Mathf.Abs(variant) % pal.CarPlateMats.Length];

            // Lower rocker skirt & main sculpted body belt
            CreatePart("LowerSill", PrimitiveType.Cube, parent, new Vector3(0f, 0.34f, 0f), Quaternion.identity, new Vector3(1.74f, 0.24f, 4.30f), pal.DarkTrimMat);
            CreatePart("BodyCore", PrimitiveType.Cube, parent, new Vector3(0f, 0.62f, -0.04f), Quaternion.identity, new Vector3(1.78f, 0.44f, 4.24f), bodyMat);

            // Sloped aerodynamic hood (VinFast Lux / Vios nose)
            CreatePart("SlopedHood", PrimitiveType.Cube, parent, new Vector3(0f, 0.77f, 1.48f), Quaternion.Euler(7.5f, 0f, 0f), new Vector3(1.68f, 0.20f, 1.24f), bodyMat);
            CreatePart("FrontNoseCap", PrimitiveType.Cube, parent, new Vector3(0f, 0.56f, 2.13f), Quaternion.Euler(8f, 0f, 0f), new Vector3(1.70f, 0.34f, 0.22f), bodyMat);

            // Sculpted rear trunk deck
            CreatePart("TrunkDeck", PrimitiveType.Cube, parent, new Vector3(0f, 0.80f, -1.62f), Quaternion.Euler(-3.5f, 0f, 0f), new Vector3(1.66f, 0.22f, 0.92f), bodyMat);
            CreatePart("TrunkChromeLip", PrimitiveType.Cube, parent, new Vector3(0f, 0.83f, -2.13f), Quaternion.identity, new Vector3(1.24f, 0.04f, 0.05f), pal.ChromeMat);

            // Sculpted cabin greenhouse & roof
            CreatePart("CabinRoof", PrimitiveType.Cube, parent, new Vector3(0f, 1.38f, -0.18f), Quaternion.identity, new Vector3(1.42f, 0.11f, 1.66f), bodyMat);
            CreatePart("CabinInnerCore", PrimitiveType.Cube, parent, new Vector3(0f, 1.12f, -0.18f), Quaternion.identity, new Vector3(1.44f, 0.44f, 1.56f), pal.GlassMat);

            // Tinted angled front windshield & rear glass
            CreatePart("FrontWindshield", PrimitiveType.Cube, parent, new Vector3(0f, 1.12f, 0.77f), Quaternion.Euler(34f, 0f, 0f), new Vector3(1.40f, 0.58f, 0.08f), pal.GlassMat);
            CreatePart("RearWindshield", PrimitiveType.Cube, parent, new Vector3(0f, 1.13f, -1.11f), Quaternion.Euler(-32f, 0f, 0f), new Vector3(1.40f, 0.54f, 0.08f), pal.GlassMat);

            // Slim A / B / C pillars for realistic sedan silhouette
            for (int side = -1; side <= 1; side += 2)
            {
                float sx = side * 0.70f;
                CreatePart($"PillarA_{side}", PrimitiveType.Cube, parent, new Vector3(sx, 1.12f, 0.77f), Quaternion.Euler(34f, 0f, 0f), new Vector3(0.08f, 0.58f, 0.10f), bodyMat);
                CreatePart($"PillarB_{side}", PrimitiveType.Cube, parent, new Vector3(sx, 1.12f, -0.12f), Quaternion.identity, new Vector3(0.07f, 0.46f, 0.12f), pal.DarkTrimMat);
                CreatePart($"PillarC_{side}", PrimitiveType.Cube, parent, new Vector3(sx, 1.13f, -1.07f), Quaternion.Euler(-30f, 0f, 0f), new Vector3(0.09f, 0.52f, 0.16f), bodyMat);

                // Side door mirrors
                CreatePart($"MirrorStalk_{side}", PrimitiveType.Cube, parent, new Vector3(side * 0.88f, 0.92f, 0.62f), Quaternion.identity, new Vector3(0.14f, 0.05f, 0.06f), pal.DarkTrimMat);
                CreatePart($"MirrorCap_{side}", PrimitiveType.Cube, parent, new Vector3(side * 0.96f, 0.94f, 0.58f), Quaternion.identity, new Vector3(0.16f, 0.11f, 0.14f), bodyMat);
            }

            // Chrome front grille & lower air intake
            CreatePart("FrontGrilleBg", PrimitiveType.Cube, parent, new Vector3(0f, 0.56f, 2.21f), Quaternion.identity, new Vector3(0.96f, 0.22f, 0.06f), pal.DarkTrimMat);
            CreatePart("FrontGrilleBarTop", PrimitiveType.Cube, parent, new Vector3(0f, 0.63f, 2.23f), Quaternion.identity, new Vector3(0.94f, 0.035f, 0.04f), pal.ChromeMat);
            CreatePart("FrontGrilleBarMid", PrimitiveType.Cube, parent, new Vector3(0f, 0.56f, 2.23f), Quaternion.identity, new Vector3(0.84f, 0.030f, 0.04f), pal.ChromeMat);
            CreatePart("FrontGrilleVLeft", PrimitiveType.Cube, parent, new Vector3(-0.10f, 0.58f, 2.245f), Quaternion.Euler(0f, 0f, -28f), new Vector3(0.24f, 0.03f, 0.03f), pal.ChromeMat);
            CreatePart("FrontGrilleVRight", PrimitiveType.Cube, parent, new Vector3(0.10f, 0.58f, 2.245f), Quaternion.Euler(0f, 0f, 28f), new Vector3(0.24f, 0.03f, 0.03f), pal.ChromeMat);

            // Bumpers
            CreatePart("FrontBumper", PrimitiveType.Cube, parent, new Vector3(0f, 0.34f, 2.18f), Quaternion.identity, new Vector3(1.76f, 0.18f, 0.14f), pal.DarkTrimMat);
            CreatePart("RearBumper", PrimitiveType.Cube, parent, new Vector3(0f, 0.34f, -2.16f), Quaternion.identity, new Vector3(1.76f, 0.20f, 0.14f), pal.DarkTrimMat);

            // Glowing warm headlights & crisp DRLs
            heads.Add(CreatePart("Headlight_L", PrimitiveType.Cube, parent, new Vector3(-0.64f, 0.66f, 2.20f), Quaternion.Euler(0f, -8f, 0f), new Vector3(0.36f, 0.12f, 0.08f), pal.HeadlightIdleMat));
            heads.Add(CreatePart("Headlight_R", PrimitiveType.Cube, parent, new Vector3(0.64f, 0.66f, 2.20f), Quaternion.Euler(0f, 8f, 0f), new Vector3(0.36f, 0.12f, 0.08f), pal.HeadlightIdleMat));

            // Bright red rear brake light clusters
            brakes.Add(CreatePart("BrakeLight_L", PrimitiveType.Cube, parent, new Vector3(-0.64f, 0.72f, -2.17f), Quaternion.identity, new Vector3(0.42f, 0.14f, 0.07f), pal.BrakeIdleMat));
            brakes.Add(CreatePart("BrakeLight_R", PrimitiveType.Cube, parent, new Vector3(0.64f, 0.72f, -2.17f), Quaternion.identity, new Vector3(0.42f, 0.14f, 0.07f), pal.BrakeIdleMat));
            brakes.Add(CreatePart("CenterBrakeBar", PrimitiveType.Cube, parent, new Vector3(0f, 0.90f, -1.44f), Quaternion.identity, new Vector3(0.34f, 0.045f, 0.05f), pal.BrakeIdleMat));

            // White Vietnamese license plates (30G-xxx) front & rear
            CreatePart("FrontLicensePlate", PrimitiveType.Cube, parent, new Vector3(0f, 0.38f, 2.255f), Quaternion.identity, new Vector3(0.46f, 0.12f, 0.02f), plateMat);
            CreatePart("RearLicensePlate", PrimitiveType.Cube, parent, new Vector3(0f, 0.56f, -2.185f), Quaternion.identity, new Vector3(0.46f, 0.12f, 0.02f), plateMat);

            // 4 Wheel Arches + 4 Spinning Spoked Wheels
            BuildCarWheelSet(parent, pal, halfTrack: 0.85f, frontZ: 1.36f, rearZ: -1.32f, wheelRadius: 0.32f, tireWidth: 0.22f, archWidth: 0.16f, wheels);
        }

        // ------------------------------------------------------------------
        // 2. Hanoi SUV / Crossover (CX-5 / VF8 style)
        // ------------------------------------------------------------------

        private static void BuildHanoiSuv(
            Transform parent,
            SharedPalette pal,
            int variant,
            List<Renderer> brakes,
            List<Renderer> heads,
            List<Transform> wheels)
        {
            Material bodyMat = pal.SuvBodyMats[Mathf.Abs(variant) % pal.SuvBodyMats.Length];
            Material plateMat = pal.CarPlateMats[(Mathf.Abs(variant) + 2) % pal.CarPlateMats.Length];

            // Dark rugged lower cladding & skid plates
            CreatePart("LowerCladding", PrimitiveType.Cube, parent, new Vector3(0f, 0.42f, 0f), Quaternion.identity, new Vector3(1.88f, 0.28f, 4.44f), pal.DarkTrimMat);
            CreatePart("FrontSkidPlate", PrimitiveType.Cube, parent, new Vector3(0f, 0.32f, 2.24f), Quaternion.identity, new Vector3(1.16f, 0.14f, 0.14f), pal.AlloyRimMat);
            CreatePart("RearSkidPlate", PrimitiveType.Cube, parent, new Vector3(0f, 0.32f, -2.24f), Quaternion.identity, new Vector3(1.18f, 0.14f, 0.14f), pal.AlloyRimMat);

            // Taller sculpted crossover body
            CreatePart("SuvBodyCore", PrimitiveType.Cube, parent, new Vector3(0f, 0.78f, -0.04f), Quaternion.identity, new Vector3(1.90f, 0.54f, 4.46f), bodyMat);
            CreatePart("SuvHood", PrimitiveType.Cube, parent, new Vector3(0f, 0.97f, 1.54f), Quaternion.Euler(5f, 0f, 0f), new Vector3(1.78f, 0.20f, 1.30f), bodyMat);

            // Airy SUV cabin + roofline + rear spoiler
            CreatePart("SuvRoof", PrimitiveType.Cube, parent, new Vector3(0f, 1.63f, -0.34f), Quaternion.identity, new Vector3(1.56f, 0.12f, 2.34f), bodyMat);
            CreatePart("SuvGlasshouse", PrimitiveType.Cube, parent, new Vector3(0f, 1.32f, -0.34f), Quaternion.identity, new Vector3(1.58f, 0.52f, 2.22f), pal.GlassMat);
            CreatePart("SuvWindshield", PrimitiveType.Cube, parent, new Vector3(0f, 1.32f, 0.90f), Quaternion.Euler(28f, 0f, 0f), new Vector3(1.54f, 0.60f, 0.08f), pal.GlassMat);
            CreatePart("SuvTailgateGlass", PrimitiveType.Cube, parent, new Vector3(0f, 1.30f, -1.86f), Quaternion.Euler(-22f, 0f, 0f), new Vector3(1.50f, 0.56f, 0.08f), pal.GlassMat);
            CreatePart("RearSpoiler", PrimitiveType.Cube, parent, new Vector3(0f, 1.63f, -1.78f), Quaternion.Euler(-12f, 0f, 0f), new Vector3(1.56f, 0.08f, 0.42f), pal.DarkTrimMat);

            // Dark roof rails + pillars + side mirrors
            for (int side = -1; side <= 1; side += 2)
            {
                float sx = side * 0.76f;
                CreatePart($"RoofRail_{side}", PrimitiveType.Cube, parent, new Vector3(side * 0.64f, 1.72f, -0.32f), Quaternion.identity, new Vector3(0.07f, 0.07f, 1.92f), pal.DarkTrimMat);
                CreatePart($"SuvPillarA_{side}", PrimitiveType.Cube, parent, new Vector3(sx, 1.32f, 0.90f), Quaternion.Euler(28f, 0f, 0f), new Vector3(0.09f, 0.60f, 0.10f), bodyMat);
                CreatePart($"SuvPillarB_{side}", PrimitiveType.Cube, parent, new Vector3(sx, 1.32f, -0.10f), Quaternion.identity, new Vector3(0.08f, 0.52f, 0.14f), pal.DarkTrimMat);
                CreatePart($"SuvPillarC_{side}", PrimitiveType.Cube, parent, new Vector3(sx, 1.32f, -1.24f), Quaternion.identity, new Vector3(0.09f, 0.52f, 0.16f), pal.DarkTrimMat);
                CreatePart($"SuvPillarD_{side}", PrimitiveType.Cube, parent, new Vector3(sx, 1.30f, -1.82f), Quaternion.Euler(-20f, 0f, 0f), new Vector3(0.11f, 0.56f, 0.18f), bodyMat);

                CreatePart($"SuvMirrorStalk_{side}", PrimitiveType.Cube, parent, new Vector3(side * 0.94f, 1.08f, 0.66f), Quaternion.identity, new Vector3(0.16f, 0.06f, 0.07f), pal.DarkTrimMat);
                CreatePart($"SuvMirrorCap_{side}", PrimitiveType.Cube, parent, new Vector3(side * 1.03f, 1.11f, 0.62f), Quaternion.identity, new Vector3(0.18f, 0.13f, 0.16f), bodyMat);
            }

            // Modern SUV grille + crisp LED daytime light bar + twin headlights
            CreatePart("SuvGrille", PrimitiveType.Cube, parent, new Vector3(0f, 0.72f, 2.26f), Quaternion.identity, new Vector3(1.12f, 0.34f, 0.07f), pal.DarkTrimMat);
            CreatePart("SuvLedDrlBar", PrimitiveType.Cube, parent, new Vector3(0f, 0.90f, 2.28f), Quaternion.identity, new Vector3(1.52f, 0.045f, 0.05f), pal.DrlWhiteMat);
            heads.Add(CreatePart("SuvHeadlight_L", PrimitiveType.Cube, parent, new Vector3(-0.68f, 0.80f, 2.27f), Quaternion.identity, new Vector3(0.36f, 0.13f, 0.08f), pal.HeadlightIdleMat));
            heads.Add(CreatePart("SuvHeadlight_R", PrimitiveType.Cube, parent, new Vector3(0.68f, 0.80f, 2.27f), Quaternion.identity, new Vector3(0.36f, 0.13f, 0.08f), pal.HeadlightIdleMat));

            // Full-width LED rear brake light bar + outer pods (VF8 / CX-5 signature)
            brakes.Add(CreatePart("SuvBrakeBarFull", PrimitiveType.Cube, parent, new Vector3(0f, 0.96f, -2.27f), Quaternion.identity, new Vector3(1.66f, 0.08f, 0.06f), pal.BrakeIdleMat));
            brakes.Add(CreatePart("SuvBrakePod_L", PrimitiveType.Cube, parent, new Vector3(-0.72f, 0.94f, -2.28f), Quaternion.identity, new Vector3(0.34f, 0.16f, 0.07f), pal.BrakeIdleMat));
            brakes.Add(CreatePart("SuvBrakePod_R", PrimitiveType.Cube, parent, new Vector3(0.72f, 0.94f, -2.28f), Quaternion.identity, new Vector3(0.34f, 0.16f, 0.07f), pal.BrakeIdleMat));

            // Vietnamese License plates
            CreatePart("SuvPlateFront", PrimitiveType.Cube, parent, new Vector3(0f, 0.48f, 2.30f), Quaternion.identity, new Vector3(0.46f, 0.12f, 0.02f), plateMat);
            CreatePart("SuvPlateRear", PrimitiveType.Cube, parent, new Vector3(0f, 0.66f, -2.285f), Quaternion.identity, new Vector3(0.46f, 0.12f, 0.02f), plateMat);

            // 4 Flared Wheel Arches + 4 Large SUV Spinning Wheels
            BuildCarWheelSet(parent, pal, halfTrack: 0.91f, frontZ: 1.42f, rearZ: -1.40f, wheelRadius: 0.37f, tireWidth: 0.25f, archWidth: 0.20f, wheels);
        }

        // ------------------------------------------------------------------
        // 3. Xe buýt Hà Nội (Transerco iconic Yellow-Red-Blue livery, 8.6x2.4x3.0m)
        // ------------------------------------------------------------------

        private static void BuildHanoiTransercoBus(
            Transform parent,
            SharedPalette pal,
            int variant,
            List<Renderer> brakes,
            List<Renderer> heads,
            List<Transform> wheels)
        {
            Material routeBoardMat = pal.BusRouteBoardMats[Mathf.Abs(variant) % pal.BusRouteBoardMats.Length];
            Material busPlateMat = pal.BusPlateMats[Mathf.Abs(variant) % pal.BusPlateMats.Length];

            // Iconic Transerco Hanoi tri-color hull (8.60m L x 2.40m W x 3.00m H)
            // Lower Royal Blue skirt
            CreatePart("BusSkirtBlue", PrimitiveType.Cube, parent, new Vector3(0f, 0.72f, 0f), Quaternion.identity, new Vector3(2.36f, 0.56f, 8.52f), pal.BusBlueMat);
            // Mid Transerco Red livery stripe
            CreatePart("BusBeltRed", PrimitiveType.Cube, parent, new Vector3(0f, 1.20f, 0f), Quaternion.identity, new Vector3(2.38f, 0.42f, 8.54f), pal.BusRedMat);
            // Crisp white accent pinstripe
            CreatePart("BusStripeWhite", PrimitiveType.Cube, parent, new Vector3(0f, 1.44f, 0f), Quaternion.identity, new Vector3(2.40f, 0.07f, 8.56f), pal.BusWhiteMat);
            // Signature Hanoi Yellow upper body & roof canopy
            CreatePart("BusUpperYellow", PrimitiveType.Cube, parent, new Vector3(0f, 2.18f, 0f), Quaternion.identity, new Vector3(2.36f, 1.42f, 8.50f), pal.BusYellowMat);
            CreatePart("BusRoofCrown", PrimitiveType.Cube, parent, new Vector3(0f, 2.91f, 0f), Quaternion.identity, new Vector3(2.26f, 0.10f, 8.30f), pal.BusYellowMat);

            // Rooftop white AC condenser pod (iconic on every Hanoi bus!)
            CreatePart("BusRoofAcUnit", PrimitiveType.Cube, parent, new Vector3(0f, 3.04f, 0.25f), Quaternion.identity, new Vector3(1.56f, 0.20f, 3.30f), pal.BusRoofAcMat);

            // Panoramic tinted passenger windows (both sides) + slim mullions
            CreatePart("BusSideGlassL", PrimitiveType.Cube, parent, new Vector3(-1.19f, 2.10f, -0.15f), Quaternion.identity, new Vector3(0.05f, 1.02f, 7.65f), pal.GlassMat);
            CreatePart("BusSideGlassR", PrimitiveType.Cube, parent, new Vector3(1.19f, 2.10f, -0.15f), Quaternion.identity, new Vector3(0.05f, 1.02f, 7.65f), pal.GlassMat);

            float[] mullionZ = { -3.1f, -1.85f, -0.6f, 0.65f, 1.9f, 3.1f };
            for (int i = 0; i < mullionZ.Length; i++)
            {
                CreatePart($"BusMullionL_{i}", PrimitiveType.Cube, parent, new Vector3(-1.205f, 2.10f, mullionZ[i]), Quaternion.identity, new Vector3(0.04f, 1.04f, 0.09f), pal.DarkTrimMat);
                CreatePart($"BusMullionR_{i}", PrimitiveType.Cube, parent, new Vector3(1.205f, 2.10f, mullionZ[i]), Quaternion.identity, new Vector3(0.04f, 1.04f, 0.09f), pal.DarkTrimMat);
            }

            // Dual right-side passenger folding doors (front & mid-cabin)
            BuildBusDoor(parent, pal, "FrontDoor", 2.95f);
            BuildBusDoor(parent, pal, "MidDoor", -0.35f);

            // Large panoramic front windshield + rear window
            CreatePart("BusFrontWindshield", PrimitiveType.Cube, parent, new Vector3(0f, 2.02f, 4.26f), Quaternion.Euler(4f, 0f, 0f), new Vector3(2.14f, 1.24f, 0.08f), pal.GlassMat);
            CreatePart("BusRearWindow", PrimitiveType.Cube, parent, new Vector3(0f, 2.14f, -4.26f), Quaternion.identity, new Vector3(2.04f, 0.92f, 0.08f), pal.GlassMat);

            // Illuminated front route LED destination board (34 MY DINH / 29 GIAP BAT / 16 PHAM HUNG)
            CreatePart("BusRouteBoardFrame", PrimitiveType.Cube, parent, new Vector3(0f, 2.74f, 4.26f), Quaternion.identity, new Vector3(1.88f, 0.28f, 0.08f), pal.DarkTrimMat);
            CreatePart("BusRouteBoardGlow", PrimitiveType.Cube, parent, new Vector3(0f, 2.74f, 4.305f), Quaternion.identity, new Vector3(1.76f, 0.22f, 0.02f), routeBoardMat);

            // Heavy bumpers & front bus grille
            CreatePart("BusFrontBumper", PrimitiveType.Cube, parent, new Vector3(0f, 0.50f, 4.30f), Quaternion.identity, new Vector3(2.38f, 0.28f, 0.16f), pal.DarkTrimMat);
            CreatePart("BusRearBumper", PrimitiveType.Cube, parent, new Vector3(0f, 0.50f, -4.30f), Quaternion.identity, new Vector3(2.38f, 0.28f, 0.16f), pal.DarkTrimMat);
            CreatePart("BusFrontGrille", PrimitiveType.Cube, parent, new Vector3(0f, 0.94f, 4.28f), Quaternion.identity, new Vector3(1.26f, 0.26f, 0.06f), pal.DarkTrimMat);

            // Tall commercial side mirrors
            for (int side = -1; side <= 1; side += 2)
            {
                CreatePart($"BusMirrorArm_{side}", PrimitiveType.Cube, parent, new Vector3(side * 1.26f, 2.38f, 4.28f), Quaternion.identity, new Vector3(0.28f, 0.05f, 0.18f), pal.DarkTrimMat);
                CreatePart($"BusMirrorHead_{side}", PrimitiveType.Cube, parent, new Vector3(side * 1.38f, 2.16f, 4.36f), Quaternion.identity, new Vector3(0.14f, 0.44f, 0.10f), pal.DarkTrimMat);
            }

            // Twin headlights + amber corner markers
            heads.Add(CreatePart("BusHeadlight_L", PrimitiveType.Cube, parent, new Vector3(-0.88f, 0.88f, 4.30f), Quaternion.identity, new Vector3(0.36f, 0.18f, 0.08f), pal.HeadlightIdleMat));
            heads.Add(CreatePart("BusHeadlight_R", PrimitiveType.Cube, parent, new Vector3(0.88f, 0.88f, 4.30f), Quaternion.identity, new Vector3(0.36f, 0.18f, 0.08f), pal.HeadlightIdleMat));
            CreatePart("BusMarker_L", PrimitiveType.Cube, parent, new Vector3(-1.02f, 2.84f, 4.29f), Quaternion.identity, new Vector3(0.14f, 0.07f, 0.05f), pal.TurnAmberMat);
            CreatePart("BusMarker_R", PrimitiveType.Cube, parent, new Vector3(1.02f, 2.84f, 4.29f), Quaternion.identity, new Vector3(0.14f, 0.07f, 0.05f), pal.TurnAmberMat);

            // Tall vertical rear brake lights + high-mount stop lamp
            brakes.Add(CreatePart("BusBrake_L", PrimitiveType.Cube, parent, new Vector3(-0.98f, 1.06f, -4.30f), Quaternion.identity, new Vector3(0.22f, 0.48f, 0.08f), pal.BrakeIdleMat));
            brakes.Add(CreatePart("BusBrake_R", PrimitiveType.Cube, parent, new Vector3(0.98f, 1.06f, -4.30f), Quaternion.identity, new Vector3(0.22f, 0.48f, 0.08f), pal.BrakeIdleMat));
            brakes.Add(CreatePart("BusHighBrake", PrimitiveType.Cube, parent, new Vector3(0f, 2.74f, -4.29f), Quaternion.identity, new Vector3(0.68f, 0.09f, 0.06f), pal.BrakeIdleMat));

            // Hanoi 29B bus license plates front & rear
            CreatePart("BusPlateFront", PrimitiveType.Cube, parent, new Vector3(0f, 0.56f, 4.39f), Quaternion.identity, new Vector3(0.54f, 0.14f, 0.02f), busPlateMat);
            CreatePart("BusPlateRear", PrimitiveType.Cube, parent, new Vector3(0f, 0.72f, -4.39f), Quaternion.identity, new Vector3(0.54f, 0.14f, 0.02f), busPlateMat);

            // 4 Large Spinning Bus Wheels
            BuildCarWheelSet(parent, pal, halfTrack: 1.09f, frontZ: 2.55f, rearZ: -2.45f, wheelRadius: 0.48f, tireWidth: 0.30f, archWidth: 0.22f, wheels);
        }

        private static void BuildBusDoor(Transform parent, SharedPalette pal, string name, float centerZ)
        {
            CreatePart(name + "_Frame", PrimitiveType.Cube, parent, new Vector3(1.205f, 1.38f, centerZ), Quaternion.identity, new Vector3(0.05f, 2.02f, 1.04f), pal.DarkTrimMat);
            CreatePart(name + "_GlassL", PrimitiveType.Cube, parent, new Vector3(1.225f, 1.68f, centerZ - 0.24f), Quaternion.identity, new Vector3(0.03f, 1.24f, 0.40f), pal.GlassMat);
            CreatePart(name + "_GlassR", PrimitiveType.Cube, parent, new Vector3(1.225f, 1.68f, centerZ + 0.24f), Quaternion.identity, new Vector3(0.03f, 1.24f, 0.40f), pal.GlassMat);
        }

        // ------------------------------------------------------------------
        // 4. Xe máy tay ga NPC (Vision / SH style + commuter rider)
        // ------------------------------------------------------------------

        private static void BuildNpcScooter(
            Transform parent,
            SharedPalette pal,
            int variant,
            List<Renderer> brakes,
            List<Renderer> heads,
            List<Transform> wheels)
        {
            Material scooterPaint = pal.ScooterBodyMats[Mathf.Abs(variant) % pal.ScooterBodyMats.Length];
            Material jacketMat = pal.CommuterJacketMats[(Mathf.Abs(variant) * 3 + 1) % pal.CommuterJacketMats.Length];
            Material helmetMat = pal.CommuterHelmetMats[Mathf.Abs(variant) % pal.CommuterHelmetMats.Length];

            BuildScooterChassisAndRider(
                parent,
                pal,
                scooterPaint,
                jacketMat,
                helmetMat,
                deliveryBoxMat: null,
                brakes,
                heads,
                wheels);
        }

        // ------------------------------------------------------------------
        // 5. Shipper công nghệ Hà Nội (Grab / ShopeeFood / Xanh SM + delivery box)
        // ------------------------------------------------------------------

        private static void BuildHanoiShipper(
            Transform parent,
            SharedPalette pal,
            int variant,
            List<Renderer> brakes,
            List<Renderer> heads,
            List<Transform> wheels)
        {
            int brand = Mathf.Abs(variant) % 3;
            Material bikeMat;
            Material jacketMat;
            Material helmetMat;
            Material boxMat;

            if (brand == 0)
            {
                // Grab (Emerald Green jacket, helmet & delivery box)
                bikeMat = pal.ScooterBodyMats[2]; // Slate charcoal bike
                jacketMat = pal.GrabGreenMat;
                helmetMat = pal.GrabGreenMat;
                boxMat = pal.GrabBoxMat;
            }
            else if (brand == 1)
            {
                // ShopeeFood (Vibrant Orange jacket, helmet & delivery box)
                bikeMat = pal.ScooterBodyMats[0]; // Classic red/white bike
                jacketMat = pal.ShopeeOrangeMat;
                helmetMat = pal.ShopeeOrangeMat;
                boxMat = pal.ShopeeBoxMat;
            }
            else
            {
                // Xanh SM Bike (Iconic Cyan-Teal jacket, helmet, bike & box)
                bikeMat = pal.XanhSmCyanMat;
                jacketMat = pal.XanhSmCyanMat;
                helmetMat = pal.XanhSmCyanMat;
                boxMat = pal.XanhSmBoxMat;
            }

            BuildScooterChassisAndRider(
                parent,
                pal,
                bikeMat,
                jacketMat,
                helmetMat,
                deliveryBoxMat: boxMat,
                brakes,
                heads,
                wheels);
        }

        private static void BuildScooterChassisAndRider(
            Transform parent,
            SharedPalette pal,
            Material bodyMat,
            Material jacketMat,
            Material helmetMat,
            Material deliveryBoxMat,
            List<Renderer> brakes,
            List<Renderer> heads,
            List<Transform> wheels)
        {
            // Spinning front & rear scooter wheels
            wheels.Add(CreateSpinningWheel("FrontWheel", parent, pal, new Vector3(0f, 0.27f, 0.68f), 0.27f, 0.11f));
            wheels.Add(CreateSpinningWheel("RearWheel", parent, pal, new Vector3(0f, 0.27f, -0.62f), 0.27f, 0.12f));

            // Telescopic fork & front mudguard
            CreatePart("FrontForkL", PrimitiveType.Cylinder, parent, new Vector3(-0.08f, 0.56f, 0.56f), Quaternion.Euler(-18f, 0f, 0f), new Vector3(0.035f, 0.30f, 0.035f), pal.ChromeMat);
            CreatePart("FrontForkR", PrimitiveType.Cylinder, parent, new Vector3(0.08f, 0.56f, 0.56f), Quaternion.Euler(-18f, 0f, 0f), new Vector3(0.035f, 0.30f, 0.035f), pal.ChromeMat);
            CreatePart("FrontMudguard", PrimitiveType.Cube, parent, new Vector3(0f, 0.50f, 0.66f), Quaternion.Euler(14f, 0f, 0f), new Vector3(0.18f, 0.06f, 0.34f), bodyMat);

            // Sleek Vision / SH front apron + chrome V-trim
            CreatePart("FrontApron", PrimitiveType.Cube, parent, new Vector3(0f, 0.69f, 0.48f), Quaternion.Euler(-16f, 0f, 0f), new Vector3(0.44f, 0.58f, 0.18f), bodyMat);
            CreatePart("ApronChromeTrim", PrimitiveType.Cube, parent, new Vector3(0f, 0.72f, 0.575f), Quaternion.Euler(-16f, 0f, 0f), new Vector3(0.10f, 0.28f, 0.03f), pal.ChromeMat);

            // Flat floorboard, side rear fairing & contoured saddle
            CreatePart("Floorboard", PrimitiveType.Cube, parent, new Vector3(0f, 0.34f, 0.06f), Quaternion.identity, new Vector3(0.40f, 0.08f, 0.68f), pal.DarkTrimMat);
            CreatePart("RearBodyShell", PrimitiveType.Cube, parent, new Vector3(0f, 0.56f, -0.34f), Quaternion.identity, new Vector3(0.44f, 0.32f, 0.88f), bodyMat);
            CreatePart("SaddleSeat", PrimitiveType.Cube, parent, new Vector3(0f, 0.77f, -0.28f), Quaternion.identity, new Vector3(0.36f, 0.12f, 0.74f), pal.SeatLeatherMat);
            CreatePart("ExhaustMuffler", PrimitiveType.Cylinder, parent, new Vector3(0.24f, 0.36f, -0.52f), Quaternion.Euler(78f, 0f, 0f), new Vector3(0.09f, 0.30f, 0.09f), pal.DarkTrimMat);
            CreatePart("RearGrabRail", PrimitiveType.Cube, parent, new Vector3(0f, 0.82f, -0.74f), Quaternion.identity, new Vector3(0.34f, 0.05f, 0.14f), pal.ChromeMat);

            // Handlebar cowl, grips & twin mirrors
            CreatePart("HandlebarCowl", PrimitiveType.Cube, parent, new Vector3(0f, 1.02f, 0.42f), Quaternion.Euler(-10f, 0f, 0f), new Vector3(0.36f, 0.14f, 0.22f), bodyMat);
            CreatePart("HandlebarRod", PrimitiveType.Cylinder, parent, new Vector3(0f, 1.02f, 0.38f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.045f, 0.34f, 0.045f), pal.DarkTrimMat);
            CreatePart("MirrorL", PrimitiveType.Sphere, parent, new Vector3(-0.30f, 1.15f, 0.40f), Quaternion.identity, new Vector3(0.11f, 0.07f, 0.06f), pal.DarkTrimMat);
            CreatePart("MirrorR", PrimitiveType.Sphere, parent, new Vector3(0.30f, 1.15f, 0.40f), Quaternion.identity, new Vector3(0.11f, 0.07f, 0.06f), pal.DarkTrimMat);

            // Headlight, rear brake light & Vietnamese motorbike plate
            heads.Add(CreatePart("ScooterHeadlight", PrimitiveType.Cube, parent, new Vector3(0f, 1.01f, 0.54f), Quaternion.identity, new Vector3(0.20f, 0.12f, 0.06f), pal.HeadlightIdleMat));
            brakes.Add(CreatePart("ScooterTaillight", PrimitiveType.Cube, parent, new Vector3(0f, 0.68f, -0.80f), Quaternion.identity, new Vector3(0.24f, 0.11f, 0.06f), pal.BrakeIdleMat));
            CreatePart("ScooterPlateRear", PrimitiveType.Cube, parent, new Vector3(0f, 0.50f, -0.81f), Quaternion.Euler(14f, 0f, 0f), new Vector3(0.20f, 0.14f, 0.02f), pal.BikePlateMat);

            // Seated Hanoi rider
            // Lower legs resting on floorboard
            CreatePart("RiderLegL", PrimitiveType.Capsule, parent, new Vector3(-0.14f, 0.60f, 0.04f), Quaternion.Euler(26f, 0f, 0f), new Vector3(0.13f, 0.26f, 0.13f), pal.TrouserDarkMat);
            CreatePart("RiderLegR", PrimitiveType.Capsule, parent, new Vector3(0.14f, 0.60f, 0.04f), Quaternion.Euler(26f, 0f, 0f), new Vector3(0.13f, 0.26f, 0.13f), pal.TrouserDarkMat);
            // Torso jacket leaning gently forward
            CreatePart("RiderTorso", PrimitiveType.Capsule, parent, new Vector3(0f, 1.10f, -0.14f), Quaternion.Euler(14f, 0f, 0f), new Vector3(0.38f, 0.34f, 0.28f), jacketMat);
            // Arms reaching forward onto handlebar grips
            CreatePart("RiderArmL", PrimitiveType.Capsule, parent, new Vector3(-0.22f, 1.12f, 0.12f), Quaternion.Euler(68f, 12f, 0f), new Vector3(0.10f, 0.24f, 0.10f), jacketMat);
            CreatePart("RiderArmR", PrimitiveType.Capsule, parent, new Vector3(0.22f, 1.12f, 0.12f), Quaternion.Euler(68f, -12f, 0f), new Vector3(0.10f, 0.24f, 0.10f), jacketMat);
            // Head + open-face helmet + tinted visor
            CreatePart("RiderHead", PrimitiveType.Sphere, parent, new Vector3(0f, 1.44f, -0.06f), Quaternion.identity, new Vector3(0.22f, 0.23f, 0.23f), pal.SkinMat);
            CreatePart("RiderHelmet", PrimitiveType.Sphere, parent, new Vector3(0f, 1.48f, -0.07f), Quaternion.identity, new Vector3(0.28f, 0.26f, 0.29f), helmetMat);
            CreatePart("HelmetVisor", PrimitiveType.Cube, parent, new Vector3(0f, 1.47f, 0.07f), Quaternion.identity, new Vector3(0.21f, 0.08f, 0.07f), pal.GlassMat);

            // Tech Shipper rear insulated delivery box!
            if (deliveryBoxMat != null)
            {
                CreatePart("DeliveryRack", PrimitiveType.Cube, parent, new Vector3(0f, 0.83f, -0.68f), Quaternion.identity, new Vector3(0.46f, 0.05f, 0.46f), pal.DarkTrimMat);
                CreatePart("DeliveryBoxMain", PrimitiveType.Cube, parent, new Vector3(0f, 1.09f, -0.68f), Quaternion.identity, new Vector3(0.48f, 0.48f, 0.48f), deliveryBoxMat);
                CreatePart("DeliveryBoxLid", PrimitiveType.Cube, parent, new Vector3(0f, 1.35f, -0.68f), Quaternion.identity, new Vector3(0.50f, 0.05f, 0.50f), pal.DarkTrimMat);
                CreatePart("DeliveryReflector", PrimitiveType.Cube, parent, new Vector3(0f, 1.02f, -0.93f), Quaternion.identity, new Vector3(0.36f, 0.045f, 0.02f), pal.DrlWhiteMat);
            }
        }

        // ------------------------------------------------------------------
        // Wheel & Arch Builders (Spinning around local +X)
        // ------------------------------------------------------------------

        private static void BuildCarWheelSet(
            Transform parent,
            SharedPalette pal,
            float halfTrack,
            float frontZ,
            float rearZ,
            float wheelRadius,
            float tireWidth,
            float archWidth,
            List<Transform> wheels)
        {
            float[] xs = { -halfTrack, halfTrack, -halfTrack, halfTrack };
            float[] zs = { frontZ, frontZ, rearZ, rearZ };
            string[] tags = { "FL", "FR", "RL", "RR" };

            for (int i = 0; i < 4; i++)
            {
                Vector3 wheelPos = new Vector3(xs[i], wheelRadius, zs[i]);
                wheels.Add(CreateSpinningWheel("Wheel_" + tags[i], parent, pal, wheelPos, wheelRadius, tireWidth));

                // Flared dark wheel arch eyebrow above each wheel
                float archX = xs[i] + (xs[i] < 0f ? -0.02f : 0.02f);
                CreatePart(
                    "WheelArch_" + tags[i],
                    PrimitiveType.Cube,
                    parent,
                    new Vector3(archX, wheelRadius * 1.98f, zs[i]),
                    Quaternion.identity,
                    new Vector3(archWidth, 0.11f, wheelRadius * 2.15f),
                    pal.DarkTrimMat);
            }
        }

        private static Transform CreateSpinningWheel(
            string name,
            Transform parent,
            SharedPalette pal,
            Vector3 localPos,
            float radius,
            float width)
        {
            GameObject pivot = new GameObject(name);
            Transform pivotTr = pivot.transform;
            pivotTr.SetParent(parent, false);
            pivotTr.localPosition = localPos;
            pivotTr.localRotation = Quaternion.identity;

            float diameter = radius * 2f;
            // Rubber tire
            CreatePart("Tire", PrimitiveType.Cylinder, pivotTr, Vector3.zero, Quaternion.Euler(0f, 0f, 90f), new Vector3(diameter, width * 0.5f, diameter), pal.TireMat);
            // Brushed alloy hub rim
            CreatePart("Rim", PrimitiveType.Cylinder, pivotTr, Vector3.zero, Quaternion.Euler(0f, 0f, 90f), new Vector3(diameter * 0.62f, width * 0.52f, diameter * 0.62f), pal.AlloyRimMat);
            // Crossed spokes so rotation is clearly visible when rolling!
            CreatePart("SpokeA", PrimitiveType.Cube, pivotTr, Vector3.zero, Quaternion.identity, new Vector3(width * 1.07f, diameter * 0.56f, radius * 0.16f), pal.DarkTrimMat);
            CreatePart("SpokeB", PrimitiveType.Cube, pivotTr, Vector3.zero, Quaternion.identity, new Vector3(width * 1.07f, radius * 0.16f, diameter * 0.56f), pal.DarkTrimMat);

            return pivotTr;
        }

        // ------------------------------------------------------------------
        // Shared URP Lit Materials & Crisp Procedural Bitmap-Font Textures
        // ------------------------------------------------------------------

        private static SharedPalette EnsurePalette()
        {
            if (_palette != null && _palette.IsValid)
            {
                return _palette;
            }

            SharedPalette p = new SharedPalette();

            p.TireMat = CreateLit(p, "Traffic_Tire", new Color(0.09f, 0.095f, 0.11f, 1f), 0.18f, 0.02f);
            p.AlloyRimMat = CreateLit(p, "Traffic_AlloyRim", new Color(0.76f, 0.79f, 0.83f, 1f), 0.76f, 0.72f);
            p.ChromeMat = CreateLit(p, "Traffic_Chrome", new Color(0.86f, 0.89f, 0.92f, 1f), 0.90f, 0.88f);
            p.DarkTrimMat = CreateLit(p, "Traffic_DarkTrim", new Color(0.14f, 0.16f, 0.19f, 1f), 0.28f, 0.08f);
            p.GlassMat = CreateLit(p, "Traffic_TintedGlass", new Color(0.11f, 0.17f, 0.24f, 1f), 0.90f, 0.18f);
            p.SeatLeatherMat = CreateLit(p, "Traffic_SeatLeather", new Color(0.17f, 0.15f, 0.14f, 1f), 0.24f, 0.02f);
            p.SkinMat = CreateLit(p, "Traffic_RiderSkin", new Color(0.92f, 0.77f, 0.65f, 1f), 0.16f, 0f);
            p.TrouserDarkMat = CreateLit(p, "Traffic_TrouserDark", new Color(0.17f, 0.21f, 0.28f, 1f), 0.18f, 0f);

            // Emissive lights (URP Lit + _EMISSION)
            p.HeadlightIdleMat = CreateEmissive(p, "Traffic_HeadIdle", new Color(1.0f, 0.96f, 0.84f, 1f), new Color(1.0f, 0.93f, 0.76f, 1f) * 1.55f, 0.85f);
            p.HeadlightFlashMat = CreateEmissive(p, "Traffic_HeadFlash", Color.white, new Color(1.0f, 0.94f, 0.62f, 1f) * 4.2f, 0.92f);
            p.DrlWhiteMat = CreateEmissive(p, "Traffic_DrlWhite", new Color(0.92f, 0.97f, 1.0f, 1f), new Color(0.85f, 0.95f, 1.0f, 1f) * 1.35f, 0.85f);
            p.BrakeIdleMat = CreateEmissive(p, "Traffic_BrakeIdle", new Color(0.76f, 0.12f, 0.12f, 1f), new Color(0.85f, 0.10f, 0.08f, 1f) * 1.05f, 0.72f);
            p.BrakeActiveMat = CreateEmissive(p, "Traffic_BrakeActive", new Color(1.0f, 0.14f, 0.10f, 1f), new Color(1.0f, 0.08f, 0.06f, 1f) * 4.4f, 0.88f);
            p.TurnAmberMat = CreateEmissive(p, "Traffic_TurnAmber", new Color(1.0f, 0.68f, 0.12f, 1f), new Color(1.0f, 0.62f, 0.08f, 1f) * 1.6f, 0.75f);

            // Iconic Transerco Hanoi Bus Livery (Yellow - Red - Royal Blue)
            p.BusYellowMat = CreateLit(p, "Traffic_BusYellow", new Color(0.96f, 0.78f, 0.14f, 1f), 0.56f, 0.06f);
            p.BusRedMat = CreateLit(p, "Traffic_BusRed", new Color(0.86f, 0.17f, 0.15f, 1f), 0.54f, 0.06f);
            p.BusBlueMat = CreateLit(p, "Traffic_BusBlue", new Color(0.11f, 0.34f, 0.72f, 1f), 0.52f, 0.08f);
            p.BusWhiteMat = CreateLit(p, "Traffic_BusWhite", new Color(0.95f, 0.96f, 0.97f, 1f), 0.55f, 0.04f);
            p.BusRoofAcMat = CreateLit(p, "Traffic_BusAc", new Color(0.86f, 0.88f, 0.90f, 1f), 0.40f, 0.06f);

            // Hanoi Sedan paints (Vios / VinFast Lux / Xanh SM taxi)
            p.SedanBodyMats = new[]
            {
                CreateLit(p, "Sedan_PearlWhite", new Color(0.93f, 0.94f, 0.95f, 1f), 0.72f, 0.10f),
                CreateLit(p, "Sedan_MetallicSilver", new Color(0.68f, 0.72f, 0.77f, 1f), 0.76f, 0.32f),
                CreateLit(p, "Sedan_VinFastNavy", new Color(0.14f, 0.22f, 0.38f, 1f), 0.74f, 0.22f),
                CreateLit(p, "Sedan_XanhSmCyan", new Color(0.10f, 0.75f, 0.74f, 1f), 0.68f, 0.10f),
                CreateLit(p, "Sedan_Obsidian", new Color(0.15f, 0.17f, 0.20f, 1f), 0.78f, 0.26f),
                CreateLit(p, "Sedan_RubyRed", new Color(0.62f, 0.14f, 0.18f, 1f), 0.74f, 0.20f)
            };

            // Hanoi SUV / Crossover paints (CX-5 / VF8)
            p.SuvBodyMats = new[]
            {
                CreateLit(p, "Suv_Cx5SoulRed", new Color(0.72f, 0.13f, 0.16f, 1f), 0.78f, 0.24f),
                CreateLit(p, "Suv_Vf8Forest", new Color(0.12f, 0.32f, 0.26f, 1f), 0.74f, 0.22f),
                CreateLit(p, "Suv_GlacierWhite", new Color(0.92f, 0.93f, 0.95f, 1f), 0.70f, 0.10f),
                CreateLit(p, "Suv_Gunmetal", new Color(0.32f, 0.36f, 0.42f, 1f), 0.76f, 0.34f),
                CreateLit(p, "Suv_MidnightBlue", new Color(0.13f, 0.20f, 0.36f, 1f), 0.76f, 0.24f)
            };

            // NPC Scooter paints & commuter jackets/helmets
            p.ScooterBodyMats = new[]
            {
                CreateLit(p, "Scooter_VisionRed", new Color(0.80f, 0.18f, 0.18f, 1f), 0.62f, 0.10f),
                CreateLit(p, "Scooter_ShPearl", new Color(0.93f, 0.91f, 0.86f, 1f), 0.62f, 0.08f),
                CreateLit(p, "Scooter_MatteSlate", new Color(0.22f, 0.25f, 0.30f, 1f), 0.44f, 0.14f),
                CreateLit(p, "Scooter_RoyalBlue", new Color(0.18f, 0.40f, 0.72f, 1f), 0.62f, 0.12f),
                CreateLit(p, "Scooter_SageMint", new Color(0.46f, 0.70f, 0.62f, 1f), 0.58f, 0.08f)
            };

            p.CommuterJacketMats = new[]
            {
                CreateLit(p, "Commuter_Denim", new Color(0.24f, 0.36f, 0.56f, 1f), 0.20f, 0f),
                CreateLit(p, "Commuter_Cream", new Color(0.88f, 0.84f, 0.76f, 1f), 0.20f, 0f),
                CreateLit(p, "Commuter_Coral", new Color(0.82f, 0.38f, 0.36f, 1f), 0.20f, 0f),
                CreateLit(p, "Commuter_Olive", new Color(0.34f, 0.44f, 0.30f, 1f), 0.20f, 0f),
                CreateLit(p, "Commuter_Charcoal", new Color(0.22f, 0.24f, 0.28f, 1f), 0.22f, 0f)
            };

            p.CommuterHelmetMats = new[]
            {
                CreateLit(p, "Helmet_White", new Color(0.94f, 0.94f, 0.92f, 1f), 0.64f, 0.06f),
                CreateLit(p, "Helmet_Navy", new Color(0.16f, 0.24f, 0.38f, 1f), 0.62f, 0.08f),
                CreateLit(p, "Helmet_Burgundy", new Color(0.56f, 0.16f, 0.20f, 1f), 0.62f, 0.08f),
                CreateLit(p, "Helmet_MatteBlack", new Color(0.15f, 0.16f, 0.18f, 1f), 0.32f, 0.06f)
            };

            // Shipper brand uniforms & branded delivery boxes
            p.GrabGreenMat = CreateLit(p, "Shipper_GrabGreen", new Color(0.06f, 0.66f, 0.30f, 1f), 0.36f, 0.04f);
            p.GrabBoxMat = CreateSignMaterial(p, "Shipper_GrabBox", "GRAB", new Color(0.05f, 0.62f, 0.28f, 1f), Color.white, new Color(0.03f, 0.44f, 0.20f, 1f), emissive: false);

            p.ShopeeOrangeMat = CreateLit(p, "Shipper_ShopeeOrange", new Color(0.95f, 0.34f, 0.12f, 1f), 0.36f, 0.04f);
            p.ShopeeBoxMat = CreateSignMaterial(p, "Shipper_ShopeeBox", "SHOPEE", new Color(0.94f, 0.32f, 0.11f, 1f), Color.white, new Color(0.76f, 0.20f, 0.06f, 1f), emissive: false);

            p.XanhSmCyanMat = CreateLit(p, "Shipper_XanhSmCyan", new Color(0.07f, 0.74f, 0.72f, 1f), 0.46f, 0.06f);
            p.XanhSmBoxMat = CreateSignMaterial(p, "Shipper_XanhSmBox", "XANH SM", new Color(0.06f, 0.70f, 0.68f, 1f), Color.white, new Color(0.04f, 0.48f, 0.50f, 1f), emissive: false);

            // Crisp Vietnamese Hanoi License Plates (30G / 30H / 30K / 29B)
            p.CarPlateMats = new[]
            {
                CreateSignMaterial(p, "Plate_30G789", "30G-789.18", new Color(0.96f, 0.97f, 0.98f, 1f), new Color(0.08f, 0.09f, 0.12f, 1f), new Color(0.14f, 0.16f, 0.20f, 1f), emissive: false),
                CreateSignMaterial(p, "Plate_30H524", "30H-524.68", new Color(0.96f, 0.97f, 0.98f, 1f), new Color(0.08f, 0.09f, 0.12f, 1f), new Color(0.14f, 0.16f, 0.20f, 1f), emissive: false),
                CreateSignMaterial(p, "Plate_30K812", "30K-812.45", new Color(0.96f, 0.97f, 0.98f, 1f), new Color(0.08f, 0.09f, 0.12f, 1f), new Color(0.14f, 0.16f, 0.20f, 1f), emissive: false),
                CreateSignMaterial(p, "Plate_30G309", "30G-309.99", new Color(0.96f, 0.97f, 0.98f, 1f), new Color(0.08f, 0.09f, 0.12f, 1f), new Color(0.14f, 0.16f, 0.20f, 1f), emissive: false)
            };

            p.BusPlateMats = new[]
            {
                CreateSignMaterial(p, "Plate_29B168", "29B-168.34", new Color(0.98f, 0.84f, 0.20f, 1f), new Color(0.07f, 0.08f, 0.10f, 1f), new Color(0.16f, 0.14f, 0.08f, 1f), emissive: false),
                CreateSignMaterial(p, "Plate_29B209", "29B-209.16", new Color(0.98f, 0.84f, 0.20f, 1f), new Color(0.07f, 0.08f, 0.10f, 1f), new Color(0.16f, 0.14f, 0.08f, 1f), emissive: false)
            };

            p.BikePlateMat = CreateSignMaterial(p, "Plate_29E2", "29E2-789", new Color(0.96f, 0.97f, 0.98f, 1f), new Color(0.08f, 0.09f, 0.12f, 1f), new Color(0.18f, 0.20f, 0.24f, 1f), emissive: false);

            // Illuminated Transerco Front LED Route Boards
            p.BusRouteBoardMats = new[]
            {
                CreateSignMaterial(p, "BusRoute_34", "34 MY DINH", new Color(0.06f, 0.07f, 0.10f, 1f), new Color(1.0f, 0.78f, 0.18f, 1f), new Color(0.14f, 0.16f, 0.20f, 1f), emissive: true),
                CreateSignMaterial(p, "BusRoute_29", "29 PHAM HUNG", new Color(0.06f, 0.07f, 0.10f, 1f), new Color(1.0f, 0.78f, 0.18f, 1f), new Color(0.14f, 0.16f, 0.20f, 1f), emissive: true),
                CreateSignMaterial(p, "BusRoute_16", "16 HQV 789", new Color(0.06f, 0.07f, 0.10f, 1f), new Color(1.0f, 0.78f, 0.18f, 1f), new Color(0.14f, 0.16f, 0.20f, 1f), emissive: true)
            };

            _palette = p;
            return _palette;
        }

        private static Material CreateLit(SharedPalette pal, string matName, Color color, float smoothness, float metallic)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = new Material(shader) { name = matName };
            if (mat.HasProperty(BaseColorProp)) mat.SetColor(BaseColorProp, color);
            if (mat.HasProperty(ColorProp)) mat.SetColor(ColorProp, color);
            if (mat.HasProperty(SmoothnessProp)) mat.SetFloat(SmoothnessProp, smoothness);
            if (mat.HasProperty(MetallicProp)) mat.SetFloat(MetallicProp, metallic);
            pal.AllMaterials.Add(mat);
            return mat;
        }

        private static Material CreateEmissive(SharedPalette pal, string matName, Color baseColor, Color emission, float smoothness)
        {
            Material mat = CreateLit(pal, matName, baseColor, smoothness, 0f);
            if (mat.HasProperty(EmissionColorProp))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor(EmissionColorProp, emission);
            }
            return mat;
        }

        private static Material CreateSignMaterial(
            SharedPalette pal,
            string matName,
            string labelText,
            Color bgColor,
            Color fgColor,
            Color borderColor,
            bool emissive)
        {
            Texture2D tex = CreatePixelTextTexture(labelText, bgColor, fgColor, borderColor);
            pal.AllTextures.Add(tex);

            Material mat = CreateLit(pal, matName, Color.white, emissive ? 0.65f : 0.35f, 0.02f);
            if (mat.HasProperty(BaseMapProp)) mat.SetTexture(BaseMapProp, tex);
            if (mat.HasProperty(MainTexProp)) mat.SetTexture(MainTexProp, tex);

            if (emissive && mat.HasProperty(EmissionColorProp))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor(EmissionColorProp, fgColor * 1.1f);
                if (mat.HasProperty("_EmissionMap"))
                {
                    mat.SetTexture("_EmissionMap", tex);
                }
            }

            return mat;
        }

        private static Texture2D CreatePixelTextTexture(string text, Color bg, Color fg, Color border)
        {
            const int width = 128;
            const int height = 32;
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Point
            };

            Color[] pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    bool isBorder = x < 2 || x >= width - 2 || y < 2 || y >= height - 2;
                    pixels[y * width + x] = isBorder ? border : bg;
                }
            }

            if (!string.IsNullOrEmpty(text))
            {
                string upper = text.ToUpperInvariant();
                const int glyphW = 5;
                const int glyphH = 7;
                const int spacing = 1;
                int scale = upper.Length <= 8 ? 2 : 1;
                int totalW = (upper.Length * (glyphW + spacing) - spacing) * scale;
                int startX = Mathf.Max(4, (width - totalW) / 2);
                int startY = Mathf.Max(4, (height - glyphH * scale) / 2);

                int cursorX = startX;
                for (int c = 0; c < upper.Length; c++)
                {
                    string[] rows = GetGlyph5x7(upper[c]);
                    for (int row = 0; row < glyphH; row++)
                    {
                        string bits = rows[row];
                        for (int col = 0; col < glyphW; col++)
                        {
                            if (col < bits.Length && bits[col] == '#')
                            {
                                for (int sy = 0; sy < scale; sy++)
                                {
                                    for (int sx = 0; sx < scale; sx++)
                                    {
                                        int px = cursorX + col * scale + sx;
                                        int py = startY + (glyphH - 1 - row) * scale + sy;
                                        if (px >= 2 && px < width - 2 && py >= 2 && py < height - 2)
                                        {
                                            pixels[py * width + px] = fg;
                                        }
                                    }
                                }
                            }
                        }
                    }

                    cursorX += (glyphW + spacing) * scale;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private static string[] GetGlyph5x7(char ch)
        {
            switch (ch)
            {
                case '0': return new[] { ".###.", "#...#", "#..##", "#.#.#", "##..#", "#...#", ".###." };
                case '1': return new[] { "..#..", ".##..", "..#..", "..#..", "..#..", "..#..", ".###." };
                case '2': return new[] { ".###.", "#...#", "....#", "..##.", ".#...", "#....", "#####" };
                case '3': return new[] { "####.", "....#", "....#", ".###.", "....#", "....#", "####." };
                case '4': return new[] { "...#.", "..##.", ".#.#.", "#..#.", "#####", "...#.", "...#." };
                case '5': return new[] { "#####", "#....", "####.", "....#", "....#", "#...#", ".###." };
                case '6': return new[] { ".###.", "#....", "####.", "#...#", "#...#", "#...#", ".###." };
                case '7': return new[] { "#####", "....#", "...#.", "..#..", ".#...", ".#...", ".#..." };
                case '8': return new[] { ".###.", "#...#", "#...#", ".###.", "#...#", "#...#", ".###." };
                case '9': return new[] { ".###.", "#...#", "#...#", ".####", "....#", "...#.", ".##.." };
                case 'A': return new[] { ".###.", "#...#", "#...#", "#####", "#...#", "#...#", "#...#" };
                case 'B': return new[] { "####.", "#...#", "#...#", "####.", "#...#", "#...#", "####." };
                case 'D': return new[] { "####.", "#...#", "#...#", "#...#", "#...#", "#...#", "####." };
                case 'E': return new[] { "#####", "#....", "#....", "####.", "#....", "#....", "#####" };
                case 'G': return new[] { ".###.", "#...#", "#....", "#.###", "#...#", "#...#", ".###." };
                case 'H': return new[] { "#...#", "#...#", "#...#", "#####", "#...#", "#...#", "#...#" };
                case 'I': return new[] { ".###.", "..#..", "..#..", "..#..", "..#..", "..#..", ".###." };
                case 'K': return new[] { "#...#", "#..#.", "#.#..", "##...", "#.#..", "#..#.", "#...#" };
                case 'M': return new[] { "#...#", "##.##", "#.#.#", "#...#", "#...#", "#...#", "#...#" };
                case 'N': return new[] { "#...#", "##..#", "#.#.#", "#..##", "#...#", "#...#", "#...#" };
                case 'O': return new[] { ".###.", "#...#", "#...#", "#...#", "#...#", "#...#", ".###." };
                case 'P': return new[] { "####.", "#...#", "#...#", "####.", "#....", "#....", "#...." };
                case 'Q': return new[] { ".###.", "#...#", "#...#", "#...#", "#.#.#", "#..#.", ".##.#" };
                case 'R': return new[] { "####.", "#...#", "#...#", "####.", "#.#..", "#..#.", "#...#" };
                case 'S': return new[] { ".####", "#....", "#....", ".###.", "....#", "....#", "####." };
                case 'U': return new[] { "#...#", "#...#", "#...#", "#...#", "#...#", "#...#", ".###." };
                case 'V': return new[] { "#...#", "#...#", "#...#", "#...#", ".#.#.", ".#.#.", "..#.." };
                case 'X': return new[] { "#...#", "#...#", ".#.#.", "..#..", ".#.#.", "#...#", "#...#" };
                case 'Y': return new[] { "#...#", "#...#", ".#.#.", "..#..", "..#..", "..#..", "..#.." };
                case '-': return new[] { ".....", ".....", ".....", ".###.", ".....", ".....", "....." };
                case '.': return new[] { ".....", ".....", ".....", ".....", ".....", "..##.", "..##." };
                default:  return new[] { ".....", ".....", ".....", ".....", ".....", ".....", "....." };
            }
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
                if (Application.isPlaying) Object.Destroy(col);
                else Object.DestroyImmediate(col);
            }

            Transform tr = go.transform;
            tr.SetParent(parent, false);
            tr.localPosition = localPos;
            tr.localRotation = localRot;
            tr.localScale = localScale;

            Renderer r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
                if (mat != null)
                {
                    r.sharedMaterial = mat;
                }
            }

            return r;
        }
    }
}
