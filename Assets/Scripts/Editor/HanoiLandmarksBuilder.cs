using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace PRJ3.Editor
{
    /// <summary>
    /// High-craft, mobile-optimized (Android/iOS URP Lit) procedural landmark & urban streetscape builder
    /// for the West Hanoi commute map in C:\PRJ3:
    /// - Sân vận động Quốc gia Mỹ Đình (elliptical bowl, twin sweeping white roof canopies, floodlights, plaza)
    /// - Keangnam Hanoi Landmark 72 Complex (165m supertall tower + twin 108m residential towers + 5-story podium)
    /// - Đường Vành Đai 3 trên cao elevated concrete viaduct + T-shaped hammerhead piers + Cầu vượt Mai Dịch
    /// - Authentic Vietnamese blue highway & street signs (#0F52BA) with crisp built-in Vietnamese bitmap typography
    /// - West Hanoi urban backdrop (Làng Phú Đô nhà ống + village gate, Phố Đình Thôn, Bến xe Mỹ Đình,
    ///   Phạm Hùng / Mai Dịch office skyline, and Hoàng Quốc Việt tree-lined boulevard).
    ///
    /// All generated textures (.png), URP Lit materials (.mat), and procedural meshes (.asset) are persisted
    /// cleanly under Assets/Materials/HanoiLandmarks/ so zero unpersisted runtime assets enter saved scenes.
    /// </summary>
    public static class HanoiLandmarksBuilder
    {
        private const string LandmarksRootDir = "Assets/Materials/HanoiLandmarks";
        private const string TexturesDir = LandmarksRootDir + "/Textures";
        private const string MeshesDir = LandmarksRootDir + "/Meshes";

        private static readonly int BaseColorProp = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorProp = Shader.PropertyToID("_Color");
        private static readonly int BaseMapProp = Shader.PropertyToID("_BaseMap");
        private static readonly int MainTexProp = Shader.PropertyToID("_MainTex");
        private static readonly int MetallicProp = Shader.PropertyToID("_Metallic");
        private static readonly int SmoothnessProp = Shader.PropertyToID("_Smoothness");
        private static readonly int GlossinessProp = Shader.PropertyToID("_Glossiness");
        private static readonly int EmissionColorProp = Shader.PropertyToID("_EmissionColor");
        private static readonly int EmissionMapProp = Shader.PropertyToID("_EmissionMap");

        private const StaticEditorFlags LandmarkStaticFlags =
            StaticEditorFlags.BatchingStatic |
            StaticEditorFlags.OccluderStatic |
            StaticEditorFlags.OccludeeStatic;

        private class LandmarkPalette
        {
            public Material ConcreteLight;
            public Material ConcreteMedium;
            public Material ConcreteDark;
            public Material AsphaltExpressway;
            public Material LaneWhite;
            public Material WhiteCanopy;
            public Material SteelSilver;
            public Material SteelDark;
            public Material BridgeBlueSteel;
            public Material FloodlightGlow;
            public Material BeaconRedGlow;
            public Material WarmLampGlow;
            public Material AtriumGoldGlow;
            public Material StadiumPitch;
            public Material SeatCrimson;
            public Material SeatRoyalBlue;
            public Material PlazaSandstone;
            public Material Landmark72Glass;
            public Material Landmark72ResGlass;
            public Material OfficeGlassTeal;
            public Material OfficeGlassNavy;
            public Material ShophouseCream;
            public Material ShophouseMint;
            public Material ShophouseOchre;
            public Material ShophouseCoral;
            public Material ShophouseSky;
            public Material RoofTerracotta;
            public Material RoofCorrugatedBlue;
            public Material GoldAccent;
            public Material RedFlag;
            public Material HazardRed;
            public Material BusBlue;
            public Material BusOrange;
            public Material BusWhite;
            public Material TreeTrunk;
            public Material FoliageA;
            public Material FoliageB;
            public Material MedianGrass;
        }

        private static LandmarkPalette _cachedPalette;

        // =========================================================================
        // 1. Sân vận động Quốc gia Mỹ Đình
        // =========================================================================

        public static GameObject BuildMyDinhStadium(Transform parent, Vector3 position)
        {
            LandmarkPalette pal = EnsurePalette();

            GameObject root = new GameObject("Landmark_MyDinhStadium");
            if (parent != null)
            {
                root.transform.SetParent(parent, false);
            }
            root.transform.position = position;
            root.transform.rotation = Quaternion.identity;
            MarkStatic(root);

            // Persisted procedural meshes for elliptical bowl, terraced stands, twin sweeping roof canopies & arch trusses
            Mesh bowlMesh = GetOrCreateMyDinhBowlMesh();
            Mesh seatingMesh = GetOrCreateMyDinhSeatingMesh();
            Mesh canopyMesh = GetOrCreateMyDinhCanopyMesh();
            Mesh trussMesh = GetOrCreateMyDinhArchTrussMesh();

            CreateMeshObject(
                "Stadium_OuterBowl",
                root.transform,
                Vector3.zero,
                Quaternion.identity,
                bowlMesh,
                new[] { pal.ConcreteLight, pal.ConcreteMedium, pal.SteelDark });

            CreateMeshObject(
                "Stadium_TerracedSeating",
                root.transform,
                Vector3.zero,
                Quaternion.identity,
                seatingMesh,
                new[] { pal.ConcreteMedium, pal.SeatCrimson, pal.SeatRoyalBlue });

            CreateMeshObject(
                "Stadium_TwinRoofCanopies",
                root.transform,
                Vector3.zero,
                Quaternion.identity,
                canopyMesh,
                new[] { pal.WhiteCanopy, pal.SteelSilver });

            CreateMeshObject(
                "Stadium_SteelArchTrusses",
                root.transform,
                Vector3.zero,
                Quaternion.identity,
                trussMesh,
                new[] { pal.SteelSilver, pal.ConcreteDark });

            // Vivid green football pitch + brick-red 400m athletics track inside the bowl
            GameObject pitchObj = GameObject.CreatePrimitive(PrimitiveType.Quad);
            pitchObj.name = "Stadium_FootballPitch";
            pitchObj.transform.SetParent(root.transform, false);
            pitchObj.transform.localPosition = new Vector3(0f, 0.16f, 0f);
            pitchObj.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            pitchObj.transform.localScale = new Vector3(42f, 60f, 1f);
            pitchObj.GetComponent<Renderer>().sharedMaterial = pal.StadiumPitch;
            DestroyCollider(pitchObj);
            MarkStatic(pitchObj);

            // Minimalist football goals at North & South ends of the pitch (aligned to painted goal lines at +-22.2m)
            BuildStadiumGoal(root.transform, "Goal_North", new Vector3(0f, 0.16f, 22.2f), pal.WhiteCanopy);
            BuildStadiumGoal(root.transform, "Goal_South", new Vector3(0f, 0.16f, -22.2f), pal.WhiteCanopy);

            // 4 tall corner floodlight towers leaning slightly inward toward the pitch
            Vector3[] towerPos =
            {
                new Vector3(-28.5f, 0f, -35.5f),
                new Vector3( 28.5f, 0f, -35.5f),
                new Vector3(-28.5f, 0f,  35.5f),
                new Vector3( 28.5f, 0f,  35.5f)
            };

            for (int i = 0; i < towerPos.Length; i++)
            {
                BuildFloodlightTower(root.transform, $"FloodlightTower_{i + 1}", towerPos[i], pal);
            }

            // Front ceremonial plaza facing East (+X) toward Lê Quang Đạo
            // Bowl East edge is X = +34m; plaza reaches X = +46.5m (at world X=-215 -> -168.5, clear of road!)
            GameObject plaza = new GameObject("EastCeremonialPlaza");
            plaza.transform.SetParent(root.transform, false);
            MarkStatic(plaza);

            CreateBox("Plaza_Deck", plaza.transform, new Vector3(39.0f, 0.08f, 0f), Quaternion.identity, new Vector3(15.0f, 0.16f, 48.0f), pal.PlazaSandstone, false);
            // 3 low broad ceremonial steps descending East toward Lê Quang Đạo
            CreateBox("Plaza_Step1", plaza.transform, new Vector3(36.2f, 0.24f, 0f), Quaternion.identity, new Vector3(7.0f, 0.16f, 34.0f), pal.ConcreteLight, false);
            CreateBox("Plaza_Step2", plaza.transform, new Vector3(35.0f, 0.40f, 0f), Quaternion.identity, new Vector3(4.6f, 0.16f, 28.0f), pal.ConcreteLight, false);

            // Ceremonial East Portal Colonnade against East facade
            CreateBox("Portal_Canopy", plaza.transform, new Vector3(34.8f, 6.2f, 0f), Quaternion.identity, new Vector3(4.2f, 0.55f, 20.0f), pal.WhiteCanopy, false);
            CreateBox("Portal_RedAccent", plaza.transform, new Vector3(36.9f, 6.2f, 0f), Quaternion.identity, new Vector3(0.22f, 0.35f, 19.6f), pal.RedFlag, false);
            for (int c = -2; c <= 2; c++)
            {
                CreateBox($"Portal_Column_{c + 3}", plaza.transform, new Vector3(36.2f, 3.1f, c * 4.4f), Quaternion.identity, new Vector3(0.7f, 6.0f, 0.7f), pal.ConcreteLight, false);
            }

            // 3 Ceremonial Flagpoles on plaza flanks
            float[] flagZs = { -17f, 0f, 17f };
            for (int f = 0; f < flagZs.Length; f++)
            {
                float fx = f == 1 ? 43.2f : 42.6f;
                float fh = f == 1 ? 11.5f : 9.8f;
                CreatePrimitive(PrimitiveType.Cylinder, $"FlagPole_{f + 1}", plaza.transform, new Vector3(fx, fh * 0.5f, flagZs[f]), Quaternion.identity, new Vector3(0.14f, fh * 0.5f, 0.14f), pal.SteelSilver, false);
                CreateBox($"FlagBanner_{f + 1}", plaza.transform, new Vector3(fx + 0.95f, fh - 0.7f, flagZs[f]), Quaternion.identity, new Vector3(1.8f, 1.15f, 0.06f), pal.RedFlag, false);
                CreateBox($"FlagStar_{f + 1}", plaza.transform, new Vector3(fx + 0.95f, fh - 0.7f, flagZs[f]), Quaternion.identity, new Vector3(0.32f, 0.32f, 0.09f), pal.GoldAccent, false);
            }

            // Crisp monument sign facing East (+X) toward Lê Quang Đạo: "SÂN VẬN ĐỘNG QUỐC GIA MỸ ĐÌNH"
            Material stadiumSignMat = GetOrCreateSignMaterial(
                "Sign_MyDinhStadium",
                "SÂN VẬN ĐỘNG QUỐC GIA",
                "MỸ ĐÌNH",
                1024,
                256,
                new Color32(142, 22, 30, 255),
                new Color32(246, 208, 76, 255),
                new Color32(255, 255, 255, 255),
                0.32f);

            GameObject signRoot = new GameObject("MyDinhMonumentSign");
            signRoot.transform.SetParent(plaza.transform, false);
            signRoot.transform.localPosition = new Vector3(45.2f, 0f, 0f);
            signRoot.transform.localRotation = Quaternion.Euler(0f, 90f, 0f); // local +Z points East (+X)
            MarkStatic(signRoot);

            CreateBox("Monument_Base", signRoot.transform, new Vector3(0f, 0.65f, 0f), Quaternion.identity, new Vector3(13.8f, 1.3f, 1.1f), pal.ConcreteLight, false);
            CreateBox("Monument_Backing", signRoot.transform, new Vector3(0f, 2.95f, -0.08f), Quaternion.identity, new Vector3(13.2f, 3.3f, 0.42f), pal.ConcreteDark, false);
            CreateBox("Monument_GoldTop", signRoot.transform, new Vector3(0f, 4.68f, 0f), Quaternion.identity, new Vector3(13.4f, 0.18f, 0.50f), pal.GoldAccent, false);
            CreateSignFaceQuad("Monument_SignFace", signRoot.transform, new Vector3(0f, 2.95f, 0.16f), 12.8f, 3.05f, stadiumSignMat);

            // Minimal single outer perimeter collider on stadium bowl (mobile performance!)
            BoxCollider outerCol = root.AddComponent<BoxCollider>();
            outerCol.center = new Vector3(0f, 11.0f, 0f);
            outerCol.size = new Vector3(68.0f, 22.0f, 86.0f);

            AssetDatabase.SaveAssets();
            return root;
        }

        // =========================================================================
        // 2. Keangnam Hanoi Landmark 72 Complex
        // =========================================================================

        public static GameObject BuildLandmark72Complex(Transform parent, Vector3 position)
        {
            LandmarkPalette pal = EnsurePalette();

            GameObject root = new GameObject("Landmark_Keangnam72Complex");
            if (parent != null)
            {
                root.transform.SetParent(parent, false);
            }
            root.transform.position = position;
            root.transform.rotation = Quaternion.identity;
            MarkStatic(root);

            // Keep North face <= local Z=+5 (world Z<=-23, clear of Mễ Trì road at Z=-15)
            // Keep West face >= local X=-20 (world X>=+26, clear of Phạm Hùng road lanes at X in [-18, +18])
            Vector3 mainTowerLocal = new Vector3(-2f, 0f, -11.5f);
            Vector3 resTowerALocal = new Vector3(-4f, 0f, -44f);
            Vector3 resTowerBLocal = new Vector3(26f, 0f, -34f);

            // --- A. Sleek 5-Story Retail & Atrium Podium (Y = 0 .. 18m) uniting all 3 towers ---
            GameObject podiumGo = new GameObject("Landmark72_RetailPodium");
            podiumGo.transform.SetParent(root.transform, false);
            MarkStatic(podiumGo);

            // Main podium mass (X in [-19, +37], Z in [-55, +5])
            CreateBox("Podium_MainBody", podiumGo.transform, new Vector3(9f, 9.0f, -25f), Quaternion.identity, new Vector3(56f, 18f, 60f), pal.ConcreteLight, true);
            // Reflective glass podium curtain fascia facing North (Mễ Trì) and West (Phạm Hùng)
            CreateBox("Podium_GlassNorth", podiumGo.transform, new Vector3(9f, 9.2f, 5.12f), Quaternion.identity, new Vector3(52f, 14.5f, 0.25f), pal.Landmark72Glass, false);
            CreateBox("Podium_GlassWest", podiumGo.transform, new Vector3(-19.12f, 9.2f, -25f), Quaternion.identity, new Vector3(0.25f, 14.5f, 56f), pal.Landmark72Glass, false);
            // Warm glowing luxury retail atrium bands at street level
            CreateBox("Podium_AtriumGlowN", podiumGo.transform, new Vector3(5f, 3.0f, 5.22f), Quaternion.identity, new Vector3(44f, 4.2f, 0.14f), pal.AtriumGoldGlow, false);
            CreateBox("Podium_AtriumGlowW", podiumGo.transform, new Vector3(-19.22f, 3.0f, -20f), Quaternion.identity, new Vector3(0.14f, 4.2f, 42f), pal.AtriumGoldGlow, false);
            // Sleek horizontal aluminum podium roof cornice
            CreateBox("Podium_RoofCornice", podiumGo.transform, new Vector3(9f, 18.3f, -25f), Quaternion.identity, new Vector3(57.4f, 0.7f, 61.4f), pal.SteelSilver, false);
            // Cantilevered glass entrance canopy at the prominent NW corner facing Ngã tư Phạm Hùng - Mễ Trì
            CreateBox("Podium_NWCanopy", podiumGo.transform, new Vector3(-17.5f, 5.6f, 3.5f), Quaternion.Euler(0f, 45f, 0f), new Vector3(14f, 0.42f, 6.2f), pal.SteelSilver, false);
            CreateBox("Podium_NWPlaza", podiumGo.transform, new Vector3(-17.5f, 0.06f, 3.5f), Quaternion.Euler(0f, 45f, 0f), new Vector3(16f, 0.12f, 8.5f), pal.PlazaSandstone, false);

            // --- B. Main Landmark 72 Supertall Tower (~165m tall + diagonal crown fins up to 168.5m) ---
            Mesh mainTowerMesh = GetOrCreateLandmark72MainTowerMesh();
            GameObject mainTowerGo = CreateMeshObject(
                "Landmark72_SupertallTower",
                root.transform,
                mainTowerLocal,
                Quaternion.identity,
                mainTowerMesh,
                new[] { pal.Landmark72Glass, pal.SteelSilver, pal.SteelDark, pal.AtriumGoldGlow });

            // Single simple outer BoxCollider for main supertall tower
            BoxCollider mainCol = mainTowerGo.AddComponent<BoxCollider>();
            mainCol.center = new Vector3(0f, 82.5f, 0f);
            mainCol.size = new Vector3(31.5f, 165f, 31.5f);

            // Aviation red warning beacons on top crown corners (Tier 2 spans X in [-13.4, +10.6], Z in [-10.2, +11.8])
            CreateBox("CrownBeacon_NW", mainTowerGo.transform, new Vector3(-13.0f, 165.0f,  11.4f), Quaternion.identity, new Vector3(0.80f, 0.80f, 0.80f), pal.BeaconRedGlow, false);
            CreateBox("CrownBeacon_NE", mainTowerGo.transform, new Vector3( 10.2f, 169.0f,  11.4f), Quaternion.identity, new Vector3(0.80f, 0.80f, 0.80f), pal.BeaconRedGlow, false);
            CreateBox("CrownBeacon_SW", mainTowerGo.transform, new Vector3(-13.0f, 164.0f,  -9.8f), Quaternion.identity, new Vector3(0.80f, 0.80f, 0.80f), pal.BeaconRedGlow, false);
            CreateBox("CrownBeacon_SE", mainTowerGo.transform, new Vector3( 10.2f, 167.8f,  -9.8f), Quaternion.identity, new Vector3(0.80f, 0.80f, 0.80f), pal.BeaconRedGlow, false);

            // Bright glowing "LANDMARK 72" rooftop signage facing North (+Z) and West (-X)
            Material l72SignMat = GetOrCreateSignMaterial(
                "Sign_Landmark72_Crown",
                "LANDMARK 72",
                string.Empty,
                1024,
                256,
                new Color32(12, 26, 52, 255),
                new Color32(238, 210, 128, 255),
                new Color32(255, 250, 232, 255),
                1.45f);

            // Rooftop crown sign facing North (+Z, mounted cleanly +0.35m outside Tier 2 North glass face at Z=+11.8!)
            GameObject roofSignN = new GameObject("Landmark72_RoofSign_North");
            roofSignN.transform.SetParent(mainTowerGo.transform, false);
            roofSignN.transform.localPosition = new Vector3(-1.4f, 155.2f, 12.15f);
            roofSignN.transform.localRotation = Quaternion.identity; // +Z faces North
            MarkStatic(roofSignN);
            CreateBox("Backing", roofSignN.transform, new Vector3(0f, 0f, -0.15f), Quaternion.identity, new Vector3(19.6f, 4.6f, 0.35f), pal.SteelDark, false);
            CreateSignFaceQuad("SignFace", roofSignN.transform, new Vector3(0f, 0f, 0.08f), 19.0f, 4.3f, l72SignMat);

            // Rooftop crown sign facing West (-X, mounted cleanly -0.35m outside Tier 2 West glass face at X=-13.4!)
            GameObject roofSignW = new GameObject("Landmark72_RoofSign_West");
            roofSignW.transform.SetParent(mainTowerGo.transform, false);
            roofSignW.transform.localPosition = new Vector3(-13.75f, 155.2f, 0.8f);
            roofSignW.transform.localRotation = Quaternion.Euler(0f, -90f, 0f); // +Z faces West (-X)
            MarkStatic(roofSignW);
            CreateBox("Backing", roofSignW.transform, new Vector3(0f, 0f, -0.15f), Quaternion.identity, new Vector3(18.6f, 4.6f, 0.35f), pal.SteelDark, false);
            CreateSignFaceQuad("SignFace", roofSignW.transform, new Vector3(0f, 0f, 0.08f), 18.0f, 4.3f, l72SignMat);

            // Street-level illuminated podium fascia signs facing North & West (readable immediately from a scooter!)
            GameObject podSignN = new GameObject("Landmark72_PodiumSign_North");
            podSignN.transform.SetParent(podiumGo.transform, false);
            podSignN.transform.localPosition = new Vector3(-2f, 15.6f, 5.45f);
            podSignN.transform.localRotation = Quaternion.identity;
            MarkStatic(podSignN);
            CreateSignFaceQuad("SignFace", podSignN.transform, Vector3.zero, 12.0f, 2.8f, l72SignMat);

            GameObject podSignW = new GameObject("Landmark72_PodiumSign_West");
            podSignW.transform.SetParent(podiumGo.transform, false);
            podSignW.transform.localPosition = new Vector3(-19.45f, 15.6f, -10f);
            podSignW.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
            MarkStatic(podSignW);
            CreateSignFaceQuad("SignFace", podSignW.transform, Vector3.zero, 12.0f, 2.8f, l72SignMat);

            // --- C. Twin 48-Story Keangnam Residential Towers (~108m tall each) ---
            Mesh resTowerMesh = GetOrCreateLandmark72ResTowerMesh();
            Material[] resMats = { pal.Landmark72ResGlass, pal.SteelSilver, pal.SteelDark };

            GameObject resA = CreateMeshObject("Keangnam_ResTower_A", root.transform, resTowerALocal, Quaternion.identity, resTowerMesh, resMats);
            BoxCollider colA = resA.AddComponent<BoxCollider>();
            colA.center = new Vector3(0f, 54f, 0f);
            colA.size = new Vector3(21f, 108f, 21f);

            GameObject resB = CreateMeshObject("Keangnam_ResTower_B", root.transform, resTowerBLocal, Quaternion.identity, resTowerMesh, resMats);
            BoxCollider colB = resB.AddComponent<BoxCollider>();
            colB.center = new Vector3(0f, 54f, 0f);
            colB.size = new Vector3(21f, 108f, 21f);

            AssetDatabase.SaveAssets();
            return root;
        }

        // =========================================================================
        // 3. Đường Vành Đai 3 trên cao + Cầu vượt Mai Dịch
        // =========================================================================

        public static GameObject BuildRingRoad3Viaduct(Transform parent, float xCenter, float zStart, float zEnd, float maiDichZ)
        {
            LandmarkPalette pal = EnsurePalette();

            float zMin = Mathf.Min(zStart, zEnd);
            float zMax = Mathf.Max(zStart, zEnd);
            float totalLen = Mathf.Max(20f, zMax - zMin);
            float zMid = (zMin + zMax) * 0.5f;

            GameObject root = new GameObject("Landmark_RingRoad3Viaduct");
            if (parent != null)
            {
                root.transform.SetParent(parent, false);
            }
            root.transform.position = Vector3.zero;
            root.transform.rotation = Quaternion.identity;
            MarkStatic(root);

            // Deck geometry:
            // - Cantilevered outer deck soffit = Y 8.80m (8.8m clean clearance!)
            // - Central concrete box-girder spine soffit = Y 8.28m (thick structural spine down center median)
            // - Top asphalt riding surface = Y 9.48m (matches overhead Vành Đai 3 traffic at Y = 9.5m!)
            // - Width = 11.5m, overall concrete depth = 1.2m
            const float deckWidth = 11.5f;
            const float deckTopY = 9.48f;

            GameObject deckGroup = new GameObject("Viaduct_ContinuousDeck");
            deckGroup.transform.SetParent(root.transform, false);
            MarkStatic(deckGroup);

            // Upper cantilevered deck slab (Y = 8.80 .. 9.44, thickness 0.64m, width 11.5m)
            CreateBox("Deck_CantileverSlab", deckGroup.transform, new Vector3(xCenter, 9.12f, zMid), Quaternion.identity, new Vector3(deckWidth, 0.64f, totalLen), pal.ConcreteLight, false);
            // Central concrete box-girder spine beneath slab (Y = 8.28 .. 8.80, width 6.6m) -> total thickness 1.16..1.20m
            CreateBox("Deck_BoxGirderSpine", deckGroup.transform, new Vector3(xCenter, 8.54f, zMid), Quaternion.identity, new Vector3(6.6f, 0.52f, totalLen), pal.ConcreteMedium, false);
            // Dark asphalt top driving deck (top at Y = 9.48m)
            CreateBox("Deck_AsphaltTop", deckGroup.transform, new Vector3(xCenter, deckTopY - 0.03f, zMid), Quaternion.identity, new Vector3(deckWidth - 0.90f, 0.06f, totalLen), pal.AsphaltExpressway, false);

            // Concrete side parapet barriers (outer edges X = xCenter +- 5.525m, Y = 9.48 .. 10.65m)
            CreateBox("Parapet_West", deckGroup.transform, new Vector3(xCenter - 5.525f, 10.06f, zMid), Quaternion.identity, new Vector3(0.45f, 1.16f, totalLen), pal.ConcreteLight, false);
            CreateBox("Parapet_East", deckGroup.transform, new Vector3(xCenter + 5.525f, 10.06f, zMid), Quaternion.identity, new Vector3(0.45f, 1.16f, totalLen), pal.ConcreteLight, false);
            // Slim metallic guardrail rail atop parapets
            CreateBox("GuardRail_West", deckGroup.transform, new Vector3(xCenter - 5.525f, 10.86f, zMid), Quaternion.identity, new Vector3(0.10f, 0.10f, totalLen), pal.SteelSilver, false);
            CreateBox("GuardRail_East", deckGroup.transform, new Vector3(xCenter + 5.525f, 10.86f, zMid), Quaternion.identity, new Vector3(0.10f, 0.10f, totalLen), pal.SteelSilver, false);

            // Center Jersey concrete median on top of expressway
            CreateBox("Expressway_Median", deckGroup.transform, new Vector3(xCenter, 9.84f, zMid), Quaternion.identity, new Vector3(0.50f, 0.72f, totalLen), pal.ConcreteMedium, false);

            // Dashed white lane stripes on top expressway deck (northbound + southbound inner lane dividers)
            GameObject dashes = new GameObject("Expressway_LaneDashes");
            dashes.transform.SetParent(deckGroup.transform, false);
            MarkStatic(dashes);
            for (float z = zMin + 4f; z <= zMax - 4f; z += 9.0f)
            {
                CreateBox($"Dash_W_{z:F0}", dashes.transform, new Vector3(xCenter - 2.65f, deckTopY + 0.005f, z), Quaternion.identity, new Vector3(0.18f, 0.01f, 3.6f), pal.LaneWhite, false);
                CreateBox($"Dash_E_{z:F0}", dashes.transform, new Vector3(xCenter + 2.65f, deckTopY + 0.005f, z), Quaternion.identity, new Vector3(0.18f, 0.01f, 3.6f), pal.LaneWhite, false);
            }

            // Overhead twin-arm expressway streetlamps mounted on the viaduct center median
            GameObject lamps = new GameObject("Expressway_MedianLamps");
            lamps.transform.SetParent(deckGroup.transform, false);
            MarkStatic(lamps);
            for (float z = zMin + 14f; z <= zMax - 14f; z += 28.0f)
            {
                BuildViaductTwinLamp(lamps.transform, $"ViaductLamp_{z:F0}", new Vector3(xCenter, 10.18f, z), pal);
            }

            // --- Authentic T-shaped / Hammerhead Concrete Piers spaced ~28m ---
            // Strictly skip piers inside the 3 major intersections:
            //   1) Mễ Trì: Z = -15f (skip |Z - (-15)| < 16f)
            //   2) Mai Dịch: Z = maiDichZ (skip |Z - maiDichZ| < 22f)
            //   3) Hoàng Quốc Việt: Z = +365f (skip |Z - 365| < 16f)
            GameObject piersGroup = new GameObject("Viaduct_HammerheadPiers");
            piersGroup.transform.SetParent(root.transform, false);
            MarkStatic(piersGroup);

            List<float> pierZs = new List<float>();
            for (float z = zMin + 8f; z <= zMax - 8f; z += 28.0f)
            {
                if (IsInsideMajorIntersection(z, maiDichZ))
                {
                    continue;
                }
                pierZs.Add(z);
            }

            // Ensure dedicated flank anchor piers frame Cầu vượt Mai Dịch cleanly right outside the intersection box
            TryAddAnchorPier(pierZs, maiDichZ - 23.5f, zMin + 4f, zMax - 4f, maiDichZ);
            TryAddAnchorPier(pierZs, maiDichZ + 23.5f, zMin + 4f, zMax - 4f, maiDichZ);

            pierZs.Sort();
            for (int i = 0; i < pierZs.Count; i++)
            {
                BuildHammerheadPier(piersGroup.transform, $"Pier_{i + 1:00}_Z{pierZs[i]:F0}", xCenter, pierZs[i], pal);
            }

            // --- Cầu vượt Mai Dịch urban overpass visual frame + overhead gantry sign at maiDichZ ---
            if (maiDichZ >= zMin - 20f && maiDichZ <= zMax + 20f)
            {
                BuildMaiDichOverpassFrame(root.transform, xCenter, maiDichZ, pal);
            }

            AssetDatabase.SaveAssets();
            return root;
        }

        // =========================================================================
        // 4. Authentic Vietnamese Blue Street Sign / Overhead Expressway Gantry
        // =========================================================================

        public static GameObject BuildHanoiStreetSign(
            Transform parent,
            Vector3 position,
            float yRotationDeg,
            string line1,
            string line2,
            bool overheadGantry = false)
        {
            LandmarkPalette pal = EnsurePalette();

            string safeLine1 = string.IsNullOrWhiteSpace(line1) ? "HÀ NỘI" : line1.Trim();
            string safeLine2 = string.IsNullOrWhiteSpace(line2) ? string.Empty : line2.Trim();
            string slug = BuildDeterministicSignId(safeLine1, safeLine2, overheadGantry);

            int texW = overheadGantry ? 1024 : 512;
            int texH = 256;

            // Authentic Vietnamese Highway Sign Blue (#0F52BA = RGB 15, 82, 186) with crisp white border & text
            Material signMat = GetOrCreateSignMaterial(
                slug,
                safeLine1,
                safeLine2,
                texW,
                texH,
                new Color32(15, 82, 186, 255),
                new Color32(255, 255, 255, 255),
                new Color32(255, 255, 255, 255),
                0.30f);

            GameObject root = new GameObject(overheadGantry ? $"GantrySign_{slug}" : $"StreetSign_{slug}");
            if (parent != null)
            {
                root.transform.SetParent(parent, false);
            }
            root.transform.position = position;
            root.transform.rotation = Quaternion.Euler(0f, yRotationDeg, 0f);
            MarkStatic(root);

            if (overheadGantry)
            {
                // Tall galvanized steel portal truss gantry spanning a full multi-lane roadway (12.6m span, 6.2m clearance!)
                const float halfSpan = 6.3f;
                const float girderBottomY = 6.25f;
                const float girderTopY = 8.65f;
                const float boardWidth = 9.6f;
                const float boardHeight = 2.4f;
                const float boardCenterY = 7.45f;

                // Left & right truss portal legs with concrete footings (slim colliders ONLY on the outer legs!)
                for (int side = -1; side <= 1; side += 2)
                {
                    float lx = side * halfSpan;
                    string tag = side < 0 ? "L" : "R";

                    CreateBox($"Footing_{tag}", root.transform, new Vector3(lx, 0.35f, 0f), Quaternion.identity, new Vector3(0.95f, 0.70f, 1.35f), pal.ConcreteMedium, false);
                    CreateBox($"LegFront_{tag}", root.transform, new Vector3(lx, girderTopY * 0.5f, 0.34f), Quaternion.identity, new Vector3(0.26f, girderTopY, 0.26f), pal.SteelSilver, false);
                    CreateBox($"LegBack_{tag}", root.transform, new Vector3(lx, girderTopY * 0.5f, -0.34f), Quaternion.identity, new Vector3(0.26f, girderTopY, 0.26f), pal.SteelSilver, false);
                    // Slim unified BoxCollider per outer leg so road underneath is 100% open
                    GameObject legColGo = new GameObject($"LegCollider_{tag}");
                    legColGo.transform.SetParent(root.transform, false);
                    legColGo.transform.localPosition = new Vector3(lx, girderTopY * 0.5f, 0f);
                    BoxCollider legCol = legColGo.AddComponent<BoxCollider>();
                    legCol.size = new Vector3(0.55f, girderTopY, 0.95f);

                    // Horizontal truss rungs & red-white hazard stripes at vehicle eye level
                    for (float y = 1.6f; y < girderTopY - 0.5f; y += 1.4f)
                    {
                        CreateBox($"LegBrace_{tag}_{y:F0}", root.transform, new Vector3(lx, y, 0f), Quaternion.identity, new Vector3(0.18f, 0.14f, 0.72f), pal.SteelSilver, false);
                    }
                    CreateBox($"HazardBand1_{tag}", root.transform, new Vector3(lx, 1.15f, 0.36f), Quaternion.identity, new Vector3(0.28f, 0.32f, 0.28f), pal.HazardRed, false);
                    CreateBox($"HazardBand2_{tag}", root.transform, new Vector3(lx, 1.75f, 0.36f), Quaternion.identity, new Vector3(0.28f, 0.32f, 0.28f), pal.HazardRed, false);
                }

                // Overhead steel portal cross-truss (top chord, bottom chord, vertical web struts)
                float spanFull = halfSpan * 2f + 0.5f;
                CreateBox("TrussChord_TopF", root.transform, new Vector3(0f, girderTopY - 0.15f, 0.22f), Quaternion.identity, new Vector3(spanFull, 0.20f, 0.20f), pal.SteelSilver, false);
                CreateBox("TrussChord_TopB", root.transform, new Vector3(0f, girderTopY - 0.15f, -0.22f), Quaternion.identity, new Vector3(spanFull, 0.20f, 0.20f), pal.SteelSilver, false);
                CreateBox("TrussChord_BotF", root.transform, new Vector3(0f, girderBottomY + 0.15f, 0.22f), Quaternion.identity, new Vector3(spanFull, 0.20f, 0.20f), pal.SteelSilver, false);
                CreateBox("TrussChord_BotB", root.transform, new Vector3(0f, girderBottomY + 0.15f, -0.22f), Quaternion.identity, new Vector3(spanFull, 0.20f, 0.20f), pal.SteelSilver, false);

                for (float tx = -halfSpan + 1.4f; tx <= halfSpan - 1.4f; tx += 2.1f)
                {
                    CreateBox($"TrussWeb_{tx:F1}", root.transform, new Vector3(tx, boardCenterY, -0.20f), Quaternion.identity, new Vector3(0.14f, girderTopY - girderBottomY - 0.3f, 0.14f), pal.SteelSilver, false);
                }

                // Wide blue overhead highway sign panel (local +Z faces oncoming traffic!)
                CreateBox("GantryBoard_Back", root.transform, new Vector3(0f, boardCenterY, 0.28f), Quaternion.identity, new Vector3(boardWidth + 0.16f, boardHeight + 0.16f, 0.12f), pal.SteelSilver, false);
                CreateSignFaceQuad("GantryBoard_FrontFace", root.transform, new Vector3(0f, boardCenterY, 0.36f), boardWidth, boardHeight, signMat);
            }
            else
            {
                // Authentic Hanoi roadside directional sign (readable from 40m+ away!)
                const float boardWidth = 4.6f;
                const float boardHeight = 2.0f;
                const float boardCenterY = 4.55f;

                // Concrete foot + galvanized tubular pole (slim collider) + red-white reflective base stripes
                CreateBox("Pole_Footing", root.transform, new Vector3(0f, 0.22f, 0f), Quaternion.identity, new Vector3(0.65f, 0.44f, 0.65f), pal.ConcreteMedium, false);
                CreatePrimitive(PrimitiveType.Cylinder, "Sign_Mast", root.transform, new Vector3(0f, 2.75f, 0f), Quaternion.identity, new Vector3(0.18f, 2.75f, 0.18f), pal.SteelSilver, false);
                CreatePrimitive(PrimitiveType.Cylinder, "Mast_RedBand1", root.transform, new Vector3(0f, 0.85f, 0f), Quaternion.identity, new Vector3(0.20f, 0.18f, 0.20f), pal.HazardRed, false);
                CreatePrimitive(PrimitiveType.Cylinder, "Mast_RedBand2", root.transform, new Vector3(0f, 1.45f, 0f), Quaternion.identity, new Vector3(0.20f, 0.18f, 0.20f), pal.HazardRed, false);

                BoxCollider poleCol = root.AddComponent<BoxCollider>();
                poleCol.center = new Vector3(0f, 2.2f, 0f);
                poleCol.size = new Vector3(0.32f, 4.4f, 0.32f);

                // Backing aluminum plate + twin mounting rails + crisp front sign quad (local +Z)
                CreateBox("Sign_BackPlate", root.transform, new Vector3(0f, boardCenterY, 0.12f), Quaternion.identity, new Vector3(boardWidth + 0.12f, boardHeight + 0.12f, 0.08f), pal.SteelSilver, false);
                CreateBox("MountRail_Top", root.transform, new Vector3(0f, boardCenterY + 0.55f, 0.04f), Quaternion.identity, new Vector3(boardWidth * 0.72f, 0.10f, 0.10f), pal.SteelDark, false);
                CreateBox("MountRail_Bot", root.transform, new Vector3(0f, boardCenterY - 0.55f, 0.04f), Quaternion.identity, new Vector3(boardWidth * 0.72f, 0.10f, 0.10f), pal.SteelDark, false);
                CreateSignFaceQuad("Sign_FrontFace", root.transform, new Vector3(0f, boardCenterY, 0.18f), boardWidth, boardHeight, signMat);
            }

            AssetDatabase.SaveAssets();
            return root;
        }

        /// <summary>
        /// Compact authentic Vietnamese blue alley sign (zero collider so bikes gliding around tight corners never snag).
        /// Front face points along local +Z (yRotationDeg = -90f faces West toward Eastbound riders; 180f faces South).
        /// </summary>
        public static GameObject BuildHanoiAlleySign(
            Transform parent,
            Vector3 position,
            float yRotationDeg,
            string line1,
            string line2)
        {
            LandmarkPalette pal = EnsurePalette();

            string safeLine1 = string.IsNullOrWhiteSpace(line1) ? "NGÕ 147 PHÚ ĐÔ" : line1.Trim();
            string safeLine2 = string.IsNullOrWhiteSpace(line2) ? string.Empty : line2.Trim();
            string slug = BuildDeterministicSignId("ALLEY_" + safeLine1, safeLine2, false);

            Material signMat = GetOrCreateSignMaterial(
                slug,
                safeLine1,
                safeLine2,
                512,
                224,
                new Color32(15, 82, 186, 255),
                new Color32(255, 255, 255, 255),
                new Color32(255, 255, 255, 255),
                0.32f);

            GameObject root = new GameObject($"AlleySign_{slug}");
            if (parent != null)
            {
                root.transform.SetParent(parent, false);
            }
            root.transform.position = position;
            root.transform.rotation = Quaternion.Euler(0f, yRotationDeg, 0f);
            MarkStatic(root);

            const float boardWidth = 2.15f;
            const float boardHeight = 0.96f;
            const float boardCenterY = 2.82f;

            CreateBox("Pole_Footing", root.transform, new Vector3(0f, 0.14f, 0f), Quaternion.identity, new Vector3(0.32f, 0.28f, 0.32f), pal.ConcreteMedium, false);
            CreatePrimitive(PrimitiveType.Cylinder, "Sign_Mast", root.transform, new Vector3(0f, 1.65f, 0f), Quaternion.identity, new Vector3(0.09f, 1.65f, 0.09f), pal.SteelSilver, false);
            CreateBox("Sign_BackPlate", root.transform, new Vector3(0f, boardCenterY, 0.07f), Quaternion.identity, new Vector3(boardWidth + 0.08f, boardHeight + 0.08f, 0.06f), pal.SteelSilver, false);
            CreateSignFaceQuad("Sign_FrontFace", root.transform, new Vector3(0f, boardCenterY, 0.11f), boardWidth, boardHeight, signMat);

            AssetDatabase.SaveAssets();
            return root;
        }

        // =========================================================================
        // 5. West Hanoi Urban Streetscape Backdrop
        // =========================================================================

        public static GameObject BuildHanoiUrbanBackdrop(
            Transform parent,
            Vector3 phuDoCenter,
            Vector3 dinhThonCenter,
            Vector3 myDinhBusPos,
            float phamHungX,
            float hqvZ)
        {
            LandmarkPalette pal = EnsurePalette();

            GameObject root = new GameObject("Landmark_HanoiUrbanBackdrop");
            if (parent != null)
            {
                root.transform.SetParent(parent, false);
            }
            root.transform.position = Vector3.zero;
            root.transform.rotation = Quaternion.identity;
            MarkStatic(root);

            BuildPhuDoVillage(root.transform, phuDoCenter, pal);
            BuildDinhThonStreetscape(root.transform, dinhThonCenter, phamHungX, pal);
            BuildMyDinhBusStation(root.transform, myDinhBusPos, pal);
            BuildPhamHungAndMaiDichSkyline(root.transform, phamHungX, hqvZ, pal);
            BuildHoangQuocVietBoulevard(root.transform, phamHungX, hqvZ, pal);

            AssetDatabase.SaveAssets();
            return root;
        }

        // =========================================================================
        // Urban Sub-Builders
        // =========================================================================

        private static void BuildPhuDoVillage(Transform parent, Vector3 phuDoCenter, LandmarkPalette pal)
        {
            GameObject village = new GameObject("Zone_LangPhuDo");
            village.transform.SetParent(parent, false);
            MarkStatic(village);

            // 1. Traditional Village Gate Arch "CỔNG LÀNG PHÚ ĐÔ" strictly at (-150, 0, -96)
            // spanning Phố Phú Đô Leg 4 as riders exit out toward Đường Lê Quang Đạo!
            const float gateX = -150f;
            const float gateZ = -96f;
            Vector3 gatePos = new Vector3(gateX, 0f, gateZ);
            BuildPhuDoVillageGate(village.transform, gatePos, pal);

            // 2. Authentic Vietnamese Tube Houses framing Phố Phú Đô Leg 4 (X = -150, Z = -135 .. -72)
            // Strictly clear of Leg 3 entry on West (Z in [-140, -128]), Cổng Làng pillars (Z = -96),
            // and Cây xăng Petrolimex Lê Quang Đạo on East (Z in [-68, -44])!
            Material[] tubeMats =
            {
                pal.ShophouseCream,
                pal.ShophouseOchre,
                pal.ShophouseMint,
                pal.ShophouseCoral,
                pal.ShophouseSky
            };

            float[] westLeg4Zs = { -113.5f, -104.2f, -83.5f, -73.8f };
            for (int i = 0; i < westLeg4Zs.Length; i++)
            {
                float z = westLeg4Zs[i];
                float hW = 11.4f + ((i * 7) % 4) * 1.3f;
                BuildVietnameseTubeHouse(
                    village.transform,
                    $"PhuDo_Leg4_TubeHouse_W{i + 1}",
                    new Vector3(gateX - 15.8f, 0f, z),
                    90f, // face East toward Phố Phú Đô Leg 4
                    new Vector3(7.6f, hW, 9.0f),
                    tubeMats[i % tubeMats.Length],
                    i % 2 == 0 ? pal.RoofTerracotta : pal.RoofCorrugatedBlue,
                    pal);
            }

            // Keep East side of Phố Phú Đô Leg 4 clear across Z in [-131, -101] for spacious Phú Đô Fitness & Gym!
            float[] eastLeg4Zs = { -139.0f, -83.5f };
            for (int i = 0; i < eastLeg4Zs.Length; i++)
            {
                float z = eastLeg4Zs[i];
                float hE = 11.8f + ((i * 5 + 2) % 4) * 1.3f;
                string suffix = i == 0 ? "E1" : "E5";
                BuildVietnameseTubeHouse(
                    village.transform,
                    $"PhuDo_Leg4_TubeHouse_{suffix}",
                    new Vector3(gateX + 15.8f, 0f, z),
                    -90f, // face West toward Phố Phú Đô Leg 4
                    new Vector3(7.8f, hE, 9.0f),
                    tubeMats[(i + 2) % tubeMats.Length],
                    i % 2 == 1 ? pal.RoofTerracotta : pal.RoofCorrugatedBlue,
                    pal);
            }

            // Village shade trees flanking Phố Phú Đô Leg 4 outside the gate & clear of Phú Đô Gym & Petrolimex apron
            BuildLowPolyTree(village.transform, "PhuDo_GateTree_SW", new Vector3(gateX - 10.6f, 0f, gateZ - 8.5f), 0.96f, pal, false);
            BuildLowPolyTree(village.transform, "PhuDo_GateTree_SE", new Vector3(gateX + 10.6f, 0f, gateZ - 4.5f), 1.00f, pal, false);
            BuildLowPolyTree(village.transform, "PhuDo_GateTree_NW", new Vector3(gateX - 10.6f, 0f, gateZ + 11.5f), 1.02f, pal, false);
            BuildLowPolyTree(village.transform, "PhuDo_GateTree_NE", new Vector3(gateX + 10.6f, 0f, gateZ + 11.5f), 0.96f, pal, false);
        }

        private static void BuildPhuDoVillageGate(Transform parent, Vector3 position, LandmarkPalette pal)
        {
            GameObject gate = new GameObject("Gate_LangPhuDo");
            gate.transform.SetParent(parent, false);
            gate.transform.position = position;
            MarkStatic(gate);

            // Wide 12.6m clear span (pillars at X = +-6.8m, underside height = 5.9m) so scooters glide freely!
            const float halfSpan = 6.8f;
            for (int side = -1; side <= 1; side += 2)
            {
                float px = side * halfSpan;
                string tag = side < 0 ? "L" : "R";

                CreateBox($"PillarBase_{tag}", gate.transform, new Vector3(px, 0.55f, 0f), Quaternion.identity, new Vector3(1.65f, 1.1f, 1.65f), pal.ConcreteMedium, true);
                CreateBox($"PillarShaft_{tag}", gate.transform, new Vector3(px, 3.65f, 0f), Quaternion.identity, new Vector3(1.15f, 5.4f, 1.15f), pal.ShophouseOchre, true);
                CreateBox($"PillarCap_{tag}", gate.transform, new Vector3(px, 6.45f, 0f), Quaternion.identity, new Vector3(1.55f, 0.45f, 1.55f), pal.ConcreteLight, false);
                // Side pedestrian mini-roof eaves
                CreateBox($"SideRoof_{tag}", gate.transform, new Vector3(px + side * 1.15f, 5.65f, 0f), Quaternion.Euler(0f, 0f, -side * 12f), new Vector3(2.4f, 0.30f, 2.3f), pal.RoofTerracotta, false);
            }

            // Main arch crossbeam & classic curved multi-tier Vietnamese terracotta gate roof
            CreateBox("Arch_BeamMain", gate.transform, new Vector3(0f, 6.45f, 0f), Quaternion.identity, new Vector3(14.8f, 1.15f, 1.35f), pal.ShophouseOchre, false);
            CreateBox("Arch_RoofTier1", gate.transform, new Vector3(0f, 7.35f, 0f), Quaternion.identity, new Vector3(16.2f, 0.55f, 2.65f), pal.RoofTerracotta, false);
            CreateBox("Arch_RoofNeck", gate.transform, new Vector3(0f, 7.95f, 0f), Quaternion.identity, new Vector3(11.6f, 0.72f, 1.45f), pal.RedFlag, false);
            CreateBox("Arch_RoofTier2", gate.transform, new Vector3(0f, 8.55f, 0f), Quaternion.identity, new Vector3(12.8f, 0.52f, 2.35f), pal.RoofTerracotta, false);
            CreateBox("Arch_GoldRidge", gate.transform, new Vector3(0f, 8.95f, 0f), Quaternion.identity, new Vector3(12.2f, 0.22f, 0.30f), pal.GoldAccent, false);
            // Upturned traditional corner eaves tips
            CreateBox("EaveTip_L", gate.transform, new Vector3(-6.6f, 8.85f, 0f), Quaternion.Euler(0f, 0f, 24f), new Vector3(0.95f, 0.26f, 0.45f), pal.GoldAccent, false);
            CreateBox("EaveTip_R", gate.transform, new Vector3( 6.6f, 8.85f, 0f), Quaternion.Euler(0f, 0f, -24f), new Vector3(0.95f, 0.26f, 0.45f), pal.GoldAccent, false);

            // Crisp crimson-and-gold village plaque "CỔNG LÀNG PHÚ ĐÔ" facing BOTH South (exit Home) AND North (return Home)
            Material gateSignMat = GetOrCreateSignMaterial(
                "Sign_CongLangPhuDoGate",
                "CỔNG LÀNG PHÚ ĐÔ",
                string.Empty,
                768,
                160,
                new Color32(148, 24, 28, 255),
                new Color32(246, 206, 76, 255),
                new Color32(255, 232, 134, 255),
                0.38f);

            // North-facing plaque (+Z)
            CreateSignFaceQuad("Plaque_North", gate.transform, new Vector3(0f, 6.45f, 0.72f), 7.8f, 1.45f, gateSignMat);
            // South-facing plaque (-Z)
            GameObject southPlaque = new GameObject("Plaque_SouthPivot");
            southPlaque.transform.SetParent(gate.transform, false);
            southPlaque.transform.localPosition = new Vector3(0f, 6.45f, -0.72f);
            southPlaque.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            MarkStatic(southPlaque);
            CreateSignFaceQuad("Plaque_South", southPlaque.transform, Vector3.zero, 7.8f, 1.45f, gateSignMat);
        }

        private static void BuildDinhThonStreetscape(Transform parent, Vector3 dinhThonCenter, float phamHungX, LandmarkPalette pal)
        {
            GameObject dinhThon = new GameObject("Zone_PhoDinhThon");
            dinhThon.transform.SetParent(parent, false);
            MarkStatic(dinhThon);

            // Mid-rise shophouses & mini-office buildings flanking North (Z + 18m) & South (Z - 18m) of Đình Thôn street
            // Spanning X from -124 to -30, keeping a clean gap around dinhThonCenter.x (+-16m) for Linh's workplace!
            Material[] mats = { pal.ShophouseCream, pal.ShophouseSky, pal.ShophouseMint, pal.ShophouseOchre, pal.ShophouseCoral };
            float[] xs = { -122f, -109f, -96f, -44f, -32f };

            for (int i = 0; i < xs.Length; i++)
            {
                float bx = xs[i];
                if (Mathf.Abs(bx - dinhThonCenter.x) < 16f || Mathf.Abs(bx - phamHungX) < 26f)
                {
                    continue;
                }

                // North side of Đình Thôn street (facing South toward road)
                bool isMiniOfficeN = (i % 2 == 1);
                float hN = isMiniOfficeN ? 22f + (i % 3) * 3.5f : 15.5f + (i % 3) * 2.2f;
                BuildVietnameseTubeHouse(
                    dinhThon.transform,
                    $"DinhThon_North_{i + 1}",
                    new Vector3(bx, 0f, dinhThonCenter.z + 18.5f),
                    180f,
                    new Vector3(11.0f, hN, 12.0f),
                    isMiniOfficeN ? pal.OfficeGlassTeal : mats[i % mats.Length],
                    isMiniOfficeN ? pal.SteelSilver : pal.RoofTerracotta,
                    pal);

                // South side of Đình Thôn street (facing North toward road)
                bool isMiniOfficeS = (i % 2 == 0);
                float hS = isMiniOfficeS ? 20f + ((i + 1) % 3) * 4.0f : 14.8f + (i % 3) * 2.4f;
                BuildVietnameseTubeHouse(
                    dinhThon.transform,
                    $"DinhThon_South_{i + 1}",
                    new Vector3(bx, 0f, dinhThonCenter.z - 18.5f),
                    0f,
                    new Vector3(11.0f, hS, 12.0f),
                    isMiniOfficeS ? pal.OfficeGlassNavy : mats[(i + 2) % mats.Length],
                    isMiniOfficeS ? pal.SteelSilver : pal.RoofCorrugatedBlue,
                    pal);
            }

            // Sidewalk trees along Đình Thôn (outside the road lanes)
            float[] treeXs = { -116f, -98f, -44f, -30f };
            for (int t = 0; t < treeXs.Length; t++)
            {
                BuildLowPolyTree(dinhThon.transform, $"DinhThon_TreeN_{t + 1}", new Vector3(treeXs[t], 0f, dinhThonCenter.z + 10.6f), 0.96f, pal, false);
                BuildLowPolyTree(dinhThon.transform, $"DinhThon_TreeS_{t + 1}", new Vector3(treeXs[t], 0f, dinhThonCenter.z - 10.6f), 0.96f, pal, false);
            }
        }

        private static void BuildMyDinhBusStation(Transform parent, Vector3 myDinhBusPos, LandmarkPalette pal)
        {
            GameObject station = new GameObject("Zone_BenXeMyDinh");
            station.transform.SetParent(parent, false);
            station.transform.position = myDinhBusPos; // expected (-42, 0, +118), facing East (+X) toward Phạm Hùng!
            MarkStatic(station);

            // Concrete bus terminal apron (extends East toward Phạm Hùng sidewalk, clear of road!)
            CreateBox("BusStation_Apron", station.transform, new Vector3(4f, 0.05f, 0f), Quaternion.identity, new Vector3(32f, 0.10f, 44f), pal.ConcreteLight, false);

            // Main terminal hall behind canopy (single outer collider)
            CreateBox("Terminal_HallBody", station.transform, new Vector3(-9.5f, 4.8f, 0f), Quaternion.identity, new Vector3(11f, 9.6f, 36f), pal.ShophouseCream, true);
            CreateBox("Terminal_GlassFront", station.transform, new Vector3(-3.92f, 4.2f, 0f), Quaternion.identity, new Vector3(0.24f, 6.2f, 30f), pal.OfficeGlassTeal, false);
            CreateBox("Terminal_BlueCrown", station.transform, new Vector3(-9.5f, 9.9f, 0f), Quaternion.identity, new Vector3(11.8f, 0.95f, 37.2f), pal.BridgeBlueSteel, false);

            // Iconic arched/vaulted blue-and-silver passenger canopy roof projecting East over the boarding bays
            CreateBox("Canopy_CenterRoof", station.transform, new Vector3(3.0f, 7.65f, 0f), Quaternion.identity, new Vector3(14.5f, 0.45f, 35.0f), pal.SteelSilver, false);
            CreateBox("Canopy_VaultRidge", station.transform, new Vector3(3.0f, 8.35f, 0f), Quaternion.identity, new Vector3(8.2f, 0.85f, 35.4f), pal.BridgeBlueSteel, false);
            CreateBox("Canopy_EastFascia", station.transform, new Vector3(10.35f, 7.65f, 0f), Quaternion.identity, new Vector3(0.28f, 1.15f, 35.4f), pal.BridgeBlueSteel, false);

            // Steel canopy columns (visual-only)
            for (int c = -2; c <= 2; c++)
            {
                CreatePrimitive(PrimitiveType.Cylinder, $"Canopy_Col_{c + 3}", station.transform, new Vector3(9.4f, 3.8f, c * 8.0f), Quaternion.identity, new Vector3(0.32f, 3.8f, 0.32f), pal.SteelSilver, false);
            }

            // Crisp terminal fascia sign facing East (+X) toward Phạm Hùng: "BẾN XE MỸ ĐÌNH"
            Material busSignMat = GetOrCreateSignMaterial(
                "Sign_BenXeMyDinh",
                "BẾN XE MỸ ĐÌNH",
                "TUYẾN LIÊN TỈNH - PHẠM HÙNG",
                1024,
                256,
                new Color32(15, 82, 186, 255),
                new Color32(255, 255, 255, 255),
                new Color32(255, 255, 255, 255),
                0.34f);

            GameObject signPivot = new GameObject("BenXeMyDinh_SignPivot");
            signPivot.transform.SetParent(station.transform, false);
            signPivot.transform.localPosition = new Vector3(10.6f, 8.35f, 0f);
            signPivot.transform.localRotation = Quaternion.Euler(0f, 90f, 0f); // +Z faces East toward Phạm Hùng!
            MarkStatic(signPivot);
            CreateBox("Sign_Back", signPivot.transform, new Vector3(0f, 0f, -0.10f), Quaternion.identity, new Vector3(14.8f, 3.4f, 0.22f), pal.SteelDark, false);
            CreateSignFaceQuad("Sign_Face", signPivot.transform, new Vector3(0f, 0f, 0.06f), 14.4f, 3.1f, busSignMat);

            // 5 parked minimalist intercity & Hanoi city buses in angled boarding bays (zero colliders for mobile perf)
            (Vector3 pos, float yaw, Material bodyMat)[] buses =
            {
                (new Vector3(4.5f, 0f, -13.5f),  72f, pal.BusBlue),
                (new Vector3(4.5f, 0f,  -6.8f),  72f, pal.BusWhite),
                (new Vector3(4.5f, 0f,   0.0f),  72f, pal.BusOrange),
                (new Vector3(4.5f, 0f,   6.8f),  72f, pal.BusBlue),
                (new Vector3(4.5f, 0f,  13.5f),  72f, pal.BusWhite)
            };

            for (int b = 0; b < buses.Length; b++)
            {
                BuildMinimalistBus(station.transform, $"ParkedBus_{b + 1}", buses[b].pos, buses[b].yaw, buses[b].bodyMat, pal);
            }
        }

        private static void BuildPhamHungAndMaiDichSkyline(Transform parent, float phamHungX, float hqvZ, LandmarkPalette pal)
        {
            GameObject skyline = new GameObject("Zone_PhamHungMaiDichSkyline");
            skyline.transform.SetParent(parent, false);
            MarkStatic(skyline);

            // 1. Mễ Trì – Phạm Hùng Modern Glass Office Towers (Handico / CEO / Sông Đà / Duy Tân style)
            // Strictly outside |X - phamHungX| >= 40m so Phạm Hùng avenue + Vành Đai 3 + Landmark 72 stay wide open!
            (string name, Vector3 pos, Vector3 size, Material glassMat, Material trimMat)[] towers =
            {
                // West side of Phạm Hùng (Sông Đà / Sudico / CEO / FLC style)
                ("Office_SongDa_W1",     new Vector3(phamHungX - 44f, 0f,  26f), new Vector3(22f, 58f, 24f), pal.OfficeGlassTeal, pal.SteelSilver),
                ("Office_CEO_W2",        new Vector3(phamHungX - 46f, 0f,  66f), new Vector3(20f, 72f, 22f), pal.OfficeGlassNavy, pal.ConcreteLight),
                ("Office_MyDinhPlaza_W3",new Vector3(phamHungX - 46f, 0f, 174f), new Vector3(24f, 64f, 24f), pal.Landmark72ResGlass, pal.SteelSilver),

                // East side of Phạm Hùng North of Landmark 72 (Handico / Duy Tân / Indochina Cầu Giấy skyline)
                ("Office_Handico_E1",    new Vector3(phamHungX + 46f, 0f,  46f), new Vector3(22f, 78f, 22f), pal.OfficeGlassTeal, pal.SteelSilver),
                ("Office_DuyTan_E2",     new Vector3(phamHungX + 48f, 0f, 108f), new Vector3(24f, 56f, 26f), pal.OfficeGlassNavy, pal.ConcreteLight),
                ("Office_CauGiay_E3",    new Vector3(phamHungX + 46f, 0f, 168f), new Vector3(22f, 66f, 22f), pal.Landmark72ResGlass, pal.SteelSilver),

                // Đại học Quốc Gia / Cầu Giấy / Mai Dịch Skyline Blocks flanking Mai Dịch (Z ~ 245)
                ("Skyline_MaiDich_SW",   new Vector3(phamHungX - 50f, 0f, 212f), new Vector3(24f, 44f, 22f), pal.ShophouseCream, pal.RoofTerracotta),
                ("Skyline_VNU_SE",       new Vector3(phamHungX + 52f, 0f, 214f), new Vector3(28f, 38f, 24f), pal.ShophouseOchre, pal.RoofTerracotta),
                ("Skyline_IPH_NE",       new Vector3(phamHungX + 50f, 0f, 282f), new Vector3(24f, 68f, 24f), pal.OfficeGlassTeal, pal.SteelSilver),
                ("Skyline_MaiDich_NW",   new Vector3(phamHungX - 50f, 0f, 286f), new Vector3(24f, 52f, 22f), pal.OfficeGlassNavy, pal.ConcreteLight),

                // Phạm Văn Đồng Corridor Urban Blocks (Z = 318..342, clear of Hoàng Quốc Việt at hqvZ)
                ("PVD_Block_W1",         new Vector3(phamHungX - 46f, 0f, 326f), new Vector3(22f, 42f, 24f), pal.ShophouseSky, pal.ConcreteLight),
                ("PVD_Block_E1",         new Vector3(phamHungX + 46f, 0f, 326f), new Vector3(22f, 46f, 22f), pal.Landmark72ResGlass, pal.SteelSilver),
                ("PVD_Block_NW_North",   new Vector3(phamHungX - 44f, 0f, hqvZ + 30f), new Vector3(24f, 48f, 22f), pal.OfficeGlassTeal, pal.SteelSilver)
            };

            for (int i = 0; i < towers.Length; i++)
            {
                var t = towers[i];
                BuildModernOfficeTower(skyline.transform, t.name, t.pos, t.size, t.glassMat, t.trimMat, pal);
            }

            // Roadside trees along Phạm Hùng & Phạm Văn Đồng outer sidewalks (X = +-20.5m, skipping major intersections)
            for (float z = -70f; z <= hqvZ + 30f; z += 26f)
            {
                if (Mathf.Abs(z - (-15f)) < 20f || Mathf.Abs(z - 245f) < 28f || Mathf.Abs(z - hqvZ) < 20f)
                {
                    continue;
                }

                // Skip East trees directly in front of Landmark 72 NW entrance plaza
                if (z < -15f && z > -65f)
                {
                    BuildLowPolyTree(skyline.transform, $"PH_TreeW_{z:F0}", new Vector3(phamHungX - 20.5f, 0f, z), 1.05f, pal, false);
                    continue;
                }

                // Skip West trees directly in front of Bến xe Mỹ Đình entrance
                if (Mathf.Abs(z - 118f) < 22f)
                {
                    BuildLowPolyTree(skyline.transform, $"PH_TreeE_{z:F0}", new Vector3(phamHungX + 20.5f, 0f, z), 1.05f, pal, false);
                    continue;
                }

                BuildLowPolyTree(skyline.transform, $"PH_TreeW_{z:F0}", new Vector3(phamHungX - 20.5f, 0f, z), 1.05f, pal, false);
                BuildLowPolyTree(skyline.transform, $"PH_TreeE_{z:F0}", new Vector3(phamHungX + 20.5f, 0f, z), 1.05f, pal, false);
            }
        }

        private static void BuildHoangQuocVietBoulevard(Transform parent, float phamHungX, float hqvZ, LandmarkPalette pal)
        {
            GameObject hqv = new GameObject("Zone_HoangQuocViet");
            hqv.transform.SetParent(parent, false);
            MarkStatic(hqv);

            // Real Hoàng Quốc Việt green center median strip (Z = hqvZ, between Eastbound Z=hqvZ-5 and Westbound Z=hqvZ+5)
            // Split into 2 segments to leave a wide open turn bay directly in front of Cao ốc 789 (X in [116, 154])!
            // Segment A: X from +24 to +114 relative to phamHungX (length 90m, center +69m)
            CreateBox("HQV_MedianCurb_W", hqv.transform, new Vector3(phamHungX + 69f, 0.07f, hqvZ), Quaternion.identity, new Vector3(90f, 0.14f, 1.8f), pal.ConcreteLight, false);
            CreateBox("HQV_MedianGrass_W", hqv.transform, new Vector3(phamHungX + 69f, 0.145f, hqvZ), Quaternion.identity, new Vector3(88.8f, 0.04f, 1.35f), pal.MedianGrass, false);

            // Segment B: X from +156 to +196 relative to phamHungX (length 40m, center +176m)
            CreateBox("HQV_MedianCurb_E", hqv.transform, new Vector3(phamHungX + 176f, 0.07f, hqvZ), Quaternion.identity, new Vector3(40f, 0.14f, 1.8f), pal.ConcreteLight, false);
            CreateBox("HQV_MedianGrass_E", hqv.transform, new Vector3(phamHungX + 176f, 0.145f, hqvZ), Quaternion.identity, new Vector3(38.8f, 0.04f, 1.35f), pal.MedianGrass, false);

            // Lush green median trees + twin-arm Hanoi boulevard streetlamps along Hoàng Quốc Việt
            for (float x = 28f; x <= 192f; x += 14f)
            {
                if (x > 114f && x < 156f)
                {
                    continue; // Wide clear turning zone directly in front of Tower 789!
                }

                BuildLowPolyTree(hqv.transform, $"HQV_MedianTree_{x:F0}", new Vector3(phamHungX + x, 0.12f, hqvZ), 1.08f, pal, false);
            }

            for (float x = 35f; x <= 190f; x += 28f)
            {
                if (x > 114f && x < 156f)
                {
                    continue;
                }

                BuildBoulevardTwinLamp(hqv.transform, $"HQV_MedianLamp_{x:F0}", new Vector3(phamHungX + x, 0.12f, hqvZ), 90f, pal);
            }

            // Sidewalk trees & streetlamps on North side (Z = hqvZ + 13.5m) & South side (skipping Tower 789 forecourt X in [105, 165])
            for (float x = 28f; x <= 192f; x += 20f)
            {
                BuildLowPolyTree(hqv.transform, $"HQV_NorthTree_{x:F0}", new Vector3(phamHungX + x, 0f, hqvZ + 14.0f), 1.0f, pal, false);
                if (x < 102f || x > 168f)
                {
                    BuildLowPolyTree(hqv.transform, $"HQV_SouthTree_{x:F0}", new Vector3(phamHungX + x, 0f, hqvZ - 14.0f), 1.0f, pal, false);
                }
            }

            // North-side Hoàng Quốc Việt Hanoi shophouses & classic Research Institute (Viện Hàn Lâm) blocks
            Material[] hqvNorthMats = { pal.ShophouseCream, pal.ShophouseOchre, pal.OfficeGlassTeal, pal.ShophouseSky, pal.ShophouseMint };
            for (int i = 0; i < 6; i++)
            {
                float bx = phamHungX + 36f + i * 28f;
                float bh = (i == 2 || i == 4) ? 28f : 17f + (i % 3) * 3f;
                BuildVietnameseTubeHouse(
                    hqv.transform,
                    $"HQV_NorthBlock_{i + 1}",
                    new Vector3(bx, 0f, hqvZ + 28f),
                    180f,
                    new Vector3(20f, bh, 14f),
                    hqvNorthMats[i % hqvNorthMats.Length],
                    i % 2 == 0 ? pal.RoofTerracotta : pal.SteelSilver,
                    pal);
            }

            // South-side Hoàng Quốc Việt context blocks WELL WEST of Tower 789 (X = +52 & +82, leaving X in [95, 175] completely free for Tower 789!)
            BuildModernOfficeTower(hqv.transform, "HQV_SouthOffice_W1", new Vector3(phamHungX + 52f, 0f, hqvZ - 32f), new Vector3(22f, 34f, 18f), pal.OfficeGlassNavy, pal.ConcreteLight, pal);
            BuildVietnameseTubeHouse(hqv.transform, "HQV_SouthShophouse_W2", new Vector3(phamHungX + 82f, 0f, hqvZ - 26f), 0f, new Vector3(16f, 18f, 14f), pal.ShophouseCream, pal.RoofTerracotta, pal);

            // East-end backdrop past Tower 789 (X = +192, clear of Tower 789 at +135)
            BuildModernOfficeTower(hqv.transform, "HQV_EastSkyline", new Vector3(phamHungX + 192f, 0f, hqvZ - 34f), new Vector3(22f, 44f, 20f), pal.OfficeGlassTeal, pal.SteelSilver, pal);
        }

        // =========================================================================
        // Architectural Detail Sub-Builders
        // =========================================================================

        private static void BuildStadiumGoal(Transform parent, string name, Vector3 localPos, Material whiteMat)
        {
            GameObject goal = new GameObject(name);
            goal.transform.SetParent(parent, false);
            goal.transform.localPosition = localPos;
            MarkStatic(goal);

            CreateBox("Post_L", goal.transform, new Vector3(-3.6f, 1.25f, 0f), Quaternion.identity, new Vector3(0.18f, 2.5f, 0.18f), whiteMat, false);
            CreateBox("Post_R", goal.transform, new Vector3( 3.6f, 1.25f, 0f), Quaternion.identity, new Vector3(0.18f, 2.5f, 0.18f), whiteMat, false);
            CreateBox("Crossbar", goal.transform, new Vector3(0f, 2.45f, 0f), Quaternion.identity, new Vector3(7.38f, 0.18f, 0.18f), whiteMat, false);
        }

        private static void BuildFloodlightTower(Transform parent, string name, Vector3 localPos, LandmarkPalette pal)
        {
            GameObject tower = new GameObject(name);
            tower.transform.SetParent(parent, false);
            tower.transform.localPosition = localPos;

            // Face inward toward the stadium pitch center (0, 0, 0)
            Vector3 toCenter = new Vector3(-localPos.x, 0f, -localPos.z).normalized;
            tower.transform.localRotation = Quaternion.LookRotation(toCenter, Vector3.up);
            MarkStatic(tower);

            // Concrete pedestal + slender tapered dark-steel mast (42m tall, leaning slightly inward)
            CreateBox("Pedestal", tower.transform, new Vector3(0f, 1.5f, 0f), Quaternion.identity, new Vector3(3.2f, 3.0f, 3.2f), pal.ConcreteMedium, false);
            CreateBox("Mast_Lower", tower.transform, new Vector3(0f, 12.5f, 0.6f), Quaternion.Euler(4f, 0f, 0f), new Vector3(1.55f, 21.0f, 1.55f), pal.SteelDark, false);
            CreateBox("Mast_Upper", tower.transform, new Vector3(0f, 31.5f, 2.1f), Quaternion.Euler(5f, 0f, 0f), new Vector3(1.10f, 19.5f, 1.10f), pal.SteelSilver, false);

            // Tilted wide stadium floodlight lamp head bank with bright warm-white emissive face!
            GameObject head = new GameObject("LampBankHead");
            head.transform.SetParent(tower.transform, false);
            head.transform.localPosition = new Vector3(0f, 41.2f, 3.4f);
            head.transform.localRotation = Quaternion.Euler(28f, 0f, 0f);
            MarkStatic(head);

            CreateBox("LampHousing", head.transform, new Vector3(0f, 0f, -0.35f), Quaternion.identity, new Vector3(7.4f, 4.4f, 0.7f), pal.SteelDark, false);
            CreateBox("LampEmissiveFace", head.transform, new Vector3(0f, 0f, 0.08f), Quaternion.identity, new Vector3(6.8f, 3.8f, 0.18f), pal.FloodlightGlow, false);
        }

        private static bool IsInsideMajorIntersection(float z, float maiDichZ)
        {
            // Mễ Trì – Phạm Hùng (Z = -15)
            if (Mathf.Abs(z - (-15f)) < 16.0f) return true;
            // Cầu vượt Mai Dịch (Z = maiDichZ, default +245)
            if (Mathf.Abs(z - maiDichZ) < 22.0f) return true;
            // Phạm Văn Đồng – Hoàng Quốc Việt (Z = +365)
            if (Mathf.Abs(z - 365f) < 16.0f) return true;
            return false;
        }

        private static void TryAddAnchorPier(List<float> pierZs, float candidateZ, float minZ, float maxZ, float maiDichZ)
        {
            if (candidateZ < minZ || candidateZ > maxZ) return;
            if (IsInsideMajorIntersection(candidateZ, maiDichZ)) return;

            for (int i = 0; i < pierZs.Count; i++)
            {
                if (Mathf.Abs(pierZs[i] - candidateZ) < 10.0f)
                {
                    return;
                }
            }
            pierZs.Add(candidateZ);
        }

        private static void BuildHammerheadPier(Transform parent, string name, float xCenter, float zPos, LandmarkPalette pal)
        {
            GameObject pier = new GameObject(name);
            pier.transform.SetParent(parent, false);
            pier.transform.localPosition = new Vector3(xCenter, 0f, zPos);
            MarkStatic(pier);

            // Ground plinth & vertical concrete pier column STRICTLY in center median (width 2.4m -> X in [-1.2, +1.2])
            // ONLY the vertical column has a BoxCollider — never blocks ground road lanes at X = +-10m!
            CreateBox("Pier_BasePlinth", pier.transform, new Vector3(0f, 0.35f, 0f), Quaternion.identity, new Vector3(2.8f, 0.70f, 2.2f), pal.ConcreteDark, false);
            CreateBox("Pier_Column", pier.transform, new Vector3(0f, 3.65f, 0f), Quaternion.identity, new Vector3(2.4f, 7.30f, 1.8f), pal.ConcreteMedium, true);

            // Signature T-shaped hammerhead concrete cap flaring out beneath the box girder (zero colliders!)
            CreateBox("Hammerhead_CapMain", pier.transform, new Vector3(0f, 7.65f, 0f), Quaternion.identity, new Vector3(9.6f, 1.15f, 2.2f), pal.ConcreteLight, false);
            // Tapered angled concrete haunch brackets under both hammerhead arms
            CreateBox("Hammerhead_HaunchW", pier.transform, new Vector3(-2.6f, 6.85f, 0f), Quaternion.Euler(0f, 0f, -20f), new Vector3(3.4f, 0.85f, 1.9f), pal.ConcreteMedium, false);
            CreateBox("Hammerhead_HaunchE", pier.transform, new Vector3( 2.6f, 6.85f, 0f), Quaternion.Euler(0f, 0f,  20f), new Vector3(3.4f, 0.85f, 1.9f), pal.ConcreteMedium, false);
            // Twin dark elastomeric bridge bearings seating the box girder
            CreateBox("Bearing_W", pier.transform, new Vector3(-2.4f, 8.26f, 0f), Quaternion.identity, new Vector3(0.95f, 0.14f, 1.4f), pal.SteelDark, false);
            CreateBox("Bearing_E", pier.transform, new Vector3( 2.4f, 8.26f, 0f), Quaternion.identity, new Vector3(0.95f, 0.14f, 1.4f), pal.SteelDark, false);
        }

        private static void BuildMaiDichOverpassFrame(Transform parent, float xCenter, float maiDichZ, LandmarkPalette pal)
        {
            GameObject maiDich = new GameObject("CauVuot_MaiDich");
            maiDich.transform.SetParent(parent, false);
            maiDich.transform.localPosition = new Vector3(xCenter, 0f, maiDichZ);
            MarkStatic(maiDich);

            const float spanLen = 44.0f;
            const float outerOffsetX = 9.2f; // Widened flanking twin urban steel overpass girders beside Vành Đai 3!

            // Flanking twin steel-box urban overpass wings (East & West sides of Cầu vượt Mai Dịch)
            for (int side = -1; side <= 1; side += 2)
            {
                float wx = side * 7.65f;
                string tag = side < 0 ? "W" : "E";
                CreateBox($"OverpassWingDeck_{tag}", maiDich.transform, new Vector3(wx, 9.15f, 0f), Quaternion.identity, new Vector3(3.6f, 0.65f, spanLen), pal.BridgeBlueSteel, false);
                CreateBox($"OverpassWingTop_{tag}", maiDich.transform, new Vector3(wx, 9.50f, 0f), Quaternion.identity, new Vector3(3.2f, 0.08f, spanLen), pal.AsphaltExpressway, false);
                CreateBox($"OverpassOuterGirder_{tag}", maiDich.transform, new Vector3(side * outerOffsetX, 9.65f, 0f), Quaternion.identity, new Vector3(0.55f, 1.65f, spanLen + 1.0f), pal.BridgeBlueSteel, false);

                // Graceful shallow tied-arch steel bridge rib arching from Y=10.3m at ends to Y=15.0m at center!
                const int archSegs = 8;
                for (int s = 0; s < archSegs; s++)
                {
                    float t0 = s / (float)archSegs;
                    float t1 = (s + 1) / (float)archSegs;
                    float z0 = Mathf.Lerp(-spanLen * 0.48f, spanLen * 0.48f, t0);
                    float z1 = Mathf.Lerp(-spanLen * 0.48f, spanLen * 0.48f, t1);
                    float y0 = 10.35f + 4.7f * Mathf.Sin(t0 * Mathf.PI);
                    float y1 = 10.35f + 4.7f * Mathf.Sin(t1 * Mathf.PI);

                    Vector3 p0 = new Vector3(side * outerOffsetX, y0, z0);
                    Vector3 p1 = new Vector3(side * outerOffsetX, y1, z1);
                    Vector3 mid = (p0 + p1) * 0.5f;
                    float segLen = Vector3.Distance(p0, p1);
                    Quaternion rot = Quaternion.LookRotation((p1 - p0).normalized, Vector3.up);
                    CreateBox($"ArchRib_{tag}_{s}", maiDich.transform, mid, rot, new Vector3(0.45f, 0.52f, segLen + 0.12f), pal.SteelSilver, false);

                    // Vertical steel hanger rod down to girder
                    if (s > 0)
                    {
                        float rodH = y0 - 10.0f;
                        if (rodH > 0.4f)
                        {
                            CreateBox($"ArchHanger_{tag}_{s}", maiDich.transform, new Vector3(side * outerOffsetX, 10.0f + rodH * 0.5f, z0), Quaternion.identity, new Vector3(0.14f, rodH, 0.14f), pal.SteelSilver, false);
                        }
                    }
                }
            }

            // Overhead transverse steel portal cross-beams uniting the twin arches at the Mai Dịch crown
            CreateBox("ArchCrownBeam_C", maiDich.transform, new Vector3(0f, 14.95f, 0f), Quaternion.identity, new Vector3(outerOffsetX * 2f, 0.42f, 0.55f), pal.SteelSilver, false);
            CreateBox("ArchCrownBeam_S", maiDich.transform, new Vector3(0f, 13.75f, -10.5f), Quaternion.identity, new Vector3(outerOffsetX * 2f, 0.36f, 0.42f), pal.SteelSilver, false);
            CreateBox("ArchCrownBeam_N", maiDich.transform, new Vector3(0f, 13.75f,  10.5f), Quaternion.identity, new Vector3(outerOffsetX * 2f, 0.36f, 0.42f), pal.SteelSilver, false);

            // Crisp blue bridge fascia nameplate facing South (-Z, for northbound drivers from Phạm Hùng)
            // and North (+Z, for southbound drivers from Phạm Văn Đồng)!
            Material maiDichNameSouth = GetOrCreateSignMaterial(
                "Sign_CauVuotMaiDich_S",
                "CẦU VƯỢT MAI DỊCH",
                "PHẠM HÙNG - XUÂN THỦY - HỒ TÙNG MẬU",
                1024,
                256,
                new Color32(15, 82, 186, 255),
                new Color32(255, 255, 255, 255),
                new Color32(255, 255, 255, 255),
                0.35f);

            GameObject bannerS = new GameObject("MaiDich_FasciaSign_South");
            bannerS.transform.SetParent(maiDich.transform, false);
            bannerS.transform.localPosition = new Vector3(0f, 10.45f, -spanLen * 0.5f - 0.35f);
            bannerS.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // +Z points South (-Z)
            MarkStatic(bannerS);
            CreateBox("Back", bannerS.transform, new Vector3(0f, 0f, -0.10f), Quaternion.identity, new Vector3(13.2f, 2.75f, 0.18f), pal.SteelDark, false);
            CreateSignFaceQuad("Face", bannerS.transform, new Vector3(0f, 0f, 0.04f), 12.8f, 2.55f, maiDichNameSouth);

            GameObject bannerN = new GameObject("MaiDich_FasciaSign_North");
            bannerN.transform.SetParent(maiDich.transform, false);
            bannerN.transform.localPosition = new Vector3(0f, 10.45f, spanLen * 0.5f + 0.35f);
            bannerN.transform.localRotation = Quaternion.identity; // +Z points North (+Z)
            MarkStatic(bannerN);
            CreateBox("Back", bannerN.transform, new Vector3(0f, 0f, -0.10f), Quaternion.identity, new Vector3(13.2f, 2.75f, 0.18f), pal.SteelDark, false);
            CreateSignFaceQuad("Face", bannerN.transform, new Vector3(0f, 0f, 0.04f), 12.8f, 2.55f, maiDichNameSouth);

            // Overhead blue expressway gantry sign spanning the northbound East avenue just South of Mai Dịch!
            // Gantry at X = xCenter + 11.2m (legs at +4.9m and +17.5m, completely clear of East lane X=+10m!)
            BuildHanoiStreetSign(
                maiDich.transform,
                maiDich.transform.TransformPoint(new Vector3(11.2f, 0f, -28.0f)),
                180f,
                "^ PHẠM VĂN ĐỒNG - NỘI BÀI",
                "< HỒ TÙNG MẬU  |  XUÂN THỦY >",
                overheadGantry: true);
        }

        private static void BuildViaductTwinLamp(Transform parent, string name, Vector3 localPos, LandmarkPalette pal)
        {
            GameObject lamp = new GameObject(name);
            lamp.transform.SetParent(parent, false);
            lamp.transform.localPosition = localPos;
            MarkStatic(lamp);

            CreateBox("Pole", lamp.transform, new Vector3(0f, 2.9f, 0f), Quaternion.identity, new Vector3(0.16f, 5.8f, 0.16f), pal.SteelSilver, false);
            CreateBox("CrossArm", lamp.transform, new Vector3(0f, 5.75f, 0f), Quaternion.identity, new Vector3(3.4f, 0.12f, 0.12f), pal.SteelSilver, false);
            CreateBox("Bulb_W", lamp.transform, new Vector3(-1.55f, 5.62f, 0f), Quaternion.identity, new Vector3(0.50f, 0.10f, 0.24f), pal.WarmLampGlow, false);
            CreateBox("Bulb_E", lamp.transform, new Vector3( 1.55f, 5.62f, 0f), Quaternion.identity, new Vector3(0.50f, 0.10f, 0.24f), pal.WarmLampGlow, false);
        }

        private static void BuildBoulevardTwinLamp(Transform parent, string name, Vector3 worldPos, float yYaw, LandmarkPalette pal)
        {
            GameObject lamp = new GameObject(name);
            lamp.transform.SetParent(parent, false);
            lamp.transform.position = worldPos;
            lamp.transform.rotation = Quaternion.Euler(0f, yYaw, 0f);
            MarkStatic(lamp);

            CreateBox("Pole", lamp.transform, new Vector3(0f, 3.6f, 0f), Quaternion.identity, new Vector3(0.18f, 7.2f, 0.18f), pal.SteelDark, false);
            CreateBox("CrossArm", lamp.transform, new Vector3(0f, 7.1f, 0f), Quaternion.identity, new Vector3(3.6f, 0.12f, 0.12f), pal.SteelDark, false);
            CreateBox("Bulb_L", lamp.transform, new Vector3(-1.65f, 6.96f, 0f), Quaternion.identity, new Vector3(0.52f, 0.10f, 0.24f), pal.WarmLampGlow, false);
            CreateBox("Bulb_R", lamp.transform, new Vector3( 1.65f, 6.96f, 0f), Quaternion.identity, new Vector3(0.52f, 0.10f, 0.24f), pal.WarmLampGlow, false);
        }

        private static void BuildVietnameseTubeHouse(
            Transform parent,
            string name,
            Vector3 worldPos,
            float yYaw,
            Vector3 size,
            Material wallMat,
            Material roofMat,
            LandmarkPalette pal)
        {
            GameObject house = new GameObject(name);
            house.transform.SetParent(parent, false);
            house.transform.position = worldPos;
            house.transform.rotation = Quaternion.Euler(0f, yYaw, 0f);
            MarkStatic(house);

            // Main narrow tube house mass (single simple BoxCollider)
            CreateBox("Body", house.transform, new Vector3(0f, size.y * 0.5f, 0f), Quaternion.identity, size, wallMat, true);
            // Rooftop parapet & sloped corrugated/terracotta Hanoi sun-roof (mái tôn / mái ngói)
            CreateBox("RoofCap", house.transform, new Vector3(0f, size.y + 0.32f, 0f), Quaternion.identity, new Vector3(size.x + 0.35f, 0.64f, size.z + 0.35f), roofMat, false);

            // Front street-facing awning (local +Z) + protruding upper balconies
            float frontZ = size.z * 0.5f;
            CreateBox("GroundAwning", house.transform, new Vector3(0f, 3.15f, frontZ + 0.65f), Quaternion.Euler(14f, 0f, 0f), new Vector3(size.x * 0.92f, 0.14f, 1.45f), roofMat, false);

            int floors = Mathf.Max(2, Mathf.FloorToInt(size.y / 3.4f));
            for (int f = 1; f < Mathf.Min(floors, 5); f++)
            {
                float by = f * 3.4f;
                if (by + 1.2f >= size.y) break;
                CreateBox($"Balcony_{f}", house.transform, new Vector3(0f, by, frontZ + 0.42f), Quaternion.identity, new Vector3(size.x * 0.80f, 0.18f, 0.88f), pal.ConcreteLight, false);
                CreateBox($"BalconyRail_{f}", house.transform, new Vector3(0f, by + 0.45f, frontZ + 0.80f), Quaternion.identity, new Vector3(size.x * 0.78f, 0.75f, 0.08f), pal.SteelDark, false);
            }
        }

        private static void BuildModernOfficeTower(
            Transform parent,
            string name,
            Vector3 worldPos,
            Vector3 size,
            Material glassMat,
            Material trimMat,
            LandmarkPalette pal)
        {
            GameObject tower = new GameObject(name);
            tower.transform.SetParent(parent, false);
            tower.transform.position = worldPos;
            MarkStatic(tower);

            // Podium base (18% height) + glass main tower shaft (single collider on main shaft)
            float podH = Mathf.Min(11f, size.y * 0.22f);
            CreateBox("Podium", tower.transform, new Vector3(0f, podH * 0.5f, 0f), Quaternion.identity, new Vector3(size.x + 2.2f, podH, size.z + 2.2f), trimMat, false);
            CreateBox("MainShaft", tower.transform, new Vector3(0f, size.y * 0.5f, 0f), Quaternion.identity, size, glassMat, true);
            // Sleek horizontal rooftop crown cap & vertical corner architectural ribs
            CreateBox("CrownCap", tower.transform, new Vector3(0f, size.y + 1.1f, 0f), Quaternion.identity, new Vector3(size.x + 0.6f, 2.2f, size.z + 0.6f), trimMat, false);
            CreateBox("MechanicalPenthouse", tower.transform, new Vector3(0f, size.y + 3.2f, 0f), Quaternion.identity, new Vector3(size.x * 0.52f, 2.4f, size.z * 0.52f), pal.ConcreteMedium, false);
        }

        private static void BuildMinimalistBus(Transform parent, string name, Vector3 localPos, float yYaw, Material bodyMat, LandmarkPalette pal)
        {
            GameObject bus = new GameObject(name);
            bus.transform.SetParent(parent, false);
            bus.transform.localPosition = localPos;
            bus.transform.localRotation = Quaternion.Euler(0f, yYaw, 0f);
            MarkStatic(bus);

            // Low-poly Vietnamese intercity bus (zero colliders for mobile perf)
            CreateBox("Body", bus.transform, new Vector3(0f, 1.75f, 0f), Quaternion.identity, new Vector3(2.45f, 2.45f, 9.2f), bodyMat, false);
            CreateBox("RoofAC", bus.transform, new Vector3(0f, 3.12f, -0.5f), Quaternion.identity, new Vector3(1.55f, 0.32f, 3.4f), pal.WhiteCanopy, false);
            CreateBox("Windshield_Front", bus.transform, new Vector3(0f, 2.05f, 4.62f), Quaternion.identity, new Vector3(2.22f, 1.15f, 0.08f), pal.SteelDark, false);
            CreateBox("SideWindows_L", bus.transform, new Vector3(-1.24f, 2.15f, 0.2f), Quaternion.identity, new Vector3(0.06f, 0.92f, 7.8f), pal.SteelDark, false);
            CreateBox("SideWindows_R", bus.transform, new Vector3( 1.24f, 2.15f, 0.2f), Quaternion.identity, new Vector3(0.06f, 0.92f, 7.8f), pal.SteelDark, false);

            // 4 dark wheels
            float[] wheelZ = { -2.8f, 2.8f };
            for (int w = 0; w < wheelZ.Length; w++)
            {
                CreatePrimitive(PrimitiveType.Cylinder, $"Wheel_L{w}", bus.transform, new Vector3(-1.18f, 0.48f, wheelZ[w]), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.92f, 0.16f, 0.92f), pal.SteelDark, false);
                CreatePrimitive(PrimitiveType.Cylinder, $"Wheel_R{w}", bus.transform, new Vector3( 1.18f, 0.48f, wheelZ[w]), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.92f, 0.16f, 0.92f), pal.SteelDark, false);
            }
        }

        private static void BuildLowPolyTree(Transform parent, string name, Vector3 worldPos, float scale, LandmarkPalette pal, bool keepTrunkCollider)
        {
            GameObject tree = new GameObject(name);
            tree.transform.SetParent(parent, false);
            tree.transform.position = worldPos;
            tree.transform.localScale = Vector3.one * scale;
            MarkStatic(tree);

            Material leaf = ((Mathf.Abs(Mathf.RoundToInt(worldPos.x + worldPos.z)) % 2) == 0) ? pal.FoliageA : pal.FoliageB;
            CreatePrimitive(PrimitiveType.Cylinder, "Trunk", tree.transform, new Vector3(0f, 1.35f, 0f), Quaternion.identity, new Vector3(0.30f, 1.35f, 0.30f), pal.TreeTrunk, keepTrunkCollider);
            CreatePrimitive(PrimitiveType.Sphere, "CanopyLower", tree.transform, new Vector3(0f, 3.15f, 0f), Quaternion.identity, new Vector3(2.6f, 2.05f, 2.6f), leaf, false);
            CreatePrimitive(PrimitiveType.Sphere, "CanopyUpper", tree.transform, new Vector3(0.14f, 4.30f, -0.10f), Quaternion.identity, new Vector3(1.75f, 1.45f, 1.75f), leaf, false);
        }

        // =========================================================================
        // Procedural Custom Meshes (Persisted under Assets/Materials/HanoiLandmarks/Meshes/)
        // =========================================================================

        private static Mesh GetOrCreateMyDinhBowlMesh()
        {
            const string path = MeshesDir + "/SM_MyDinh_BowlOuter.asset";
            MeshBuilder mb = new MeshBuilder(3); // 0: ConcreteLight, 1: ConcreteMedium, 2: SteelDark

            const int segs = 40;
            const float rxBot = 31.8f, rzBot = 40.8f;
            const float rxTop = 34.2f, rzTop = 43.2f;
            const float rxRimIn = 31.5f, rzRimIn = 40.5f;
            const float bowlH = 18.2f;

            // Flared elliptical outer wall + top coping ring + recessed gallery band
            for (int i = 0; i < segs; i++)
            {
                float a0 = (i / (float)segs) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)segs) * Mathf.PI * 2f;
                float c0 = Mathf.Cos(a0), s0 = Mathf.Sin(a0);
                float c1 = Mathf.Cos(a1), s1 = Mathf.Sin(a1);

                // Lower concourse drum (0 .. 6m)
                Vector3 b0 = new Vector3(c0 * rxBot, 0f, s0 * rzBot);
                Vector3 b1 = new Vector3(c1 * rxBot, 0f, s1 * rzBot);
                float rxMid = Mathf.Lerp(rxBot, rxTop, 0.33f);
                float rzMid = Mathf.Lerp(rzBot, rzTop, 0.33f);
                Vector3 m0 = new Vector3(c0 * rxMid, 6.0f, s0 * rzMid);
                Vector3 m1 = new Vector3(c1 * rxMid, 6.0f, s1 * rzMid);

                // Mid dark gallery band (6 .. 8.2m)
                float rxBand = Mathf.Lerp(rxBot, rxTop, 0.45f);
                float rzBand = Mathf.Lerp(rzBot, rzTop, 0.45f);
                Vector3 g0 = new Vector3(c0 * rxBand, 8.2f, s0 * rzBand);
                Vector3 g1 = new Vector3(c1 * rxBand, 8.2f, s1 * rzBand);

                // Upper stadium drum (8.2 .. 18.2m)
                Vector3 t0 = new Vector3(c0 * rxTop, bowlH, s0 * rzTop);
                Vector3 t1 = new Vector3(c1 * rxTop, bowlH, s1 * rzTop);

                // Top coping ledge inward
                Vector3 in0 = new Vector3(c0 * rxRimIn, bowlH, s0 * rzRimIn);
                Vector3 in1 = new Vector3(c1 * rxRimIn, bowlH, s1 * rzRimIn);

                float u0 = i / (float)segs * 8f;
                float u1 = (i + 1) / (float)segs * 8f;

                // Outward-facing quads (verified left-handed cross product: Cross(+Y, +Z) = +X outward!)
                mb.AddQuad(1, b0, b1, m1, m0, new Vector2(u0, 0f), new Vector2(u1, 0f), new Vector2(u1, 1f), new Vector2(u0, 1f));
                mb.AddQuad(2, m0, m1, g1, g0, new Vector2(u0, 0f), new Vector2(u1, 0f), new Vector2(u1, 1f), new Vector2(u0, 1f));
                mb.AddQuad(0, g0, g1, t1, t0, new Vector2(u0, 0f), new Vector2(u1, 0f), new Vector2(u1, 2f), new Vector2(u0, 2f));
                // Top rim coping (+Y upward normal: Cross(-X, +Z) = +Y)
                mb.AddQuad(0, t0, t1, in1, in0, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);

                // Architectural exterior concrete buttress ribs every 2 segments (20 ribs around bowl!)
                if (i % 2 == 0)
                {
                    Vector3 dir = new Vector3(c0, 0f, s0).normalized;
                    Vector3 ribCenter = new Vector3(c0 * (rxTop + 0.35f), bowlH * 0.5f, s0 * (rzTop + 0.35f));
                    Quaternion ribRot = Quaternion.LookRotation(dir, Vector3.up);
                    mb.AddOrientedBox(0, ribCenter, new Vector3(0.95f, bowlH, 1.45f), ribRot);
                }
            }

            return SaveOrUpdateMesh(mb.ToMesh("SM_MyDinh_BowlOuter"), path);
        }

        private static Mesh GetOrCreateMyDinhSeatingMesh()
        {
            const string path = MeshesDir + "/SM_MyDinh_TerracedSeating.asset";
            MeshBuilder mb = new MeshBuilder(3); // 0: ConcreteMedium, 1: SeatCrimson (lower), 2: SeatRoyalBlue (upper)

            const int segs = 36;
            // 6 concentric terraced tiers stepping down from rim (rx=31.5, rz=40.5, Y=17.8) to inner track (rx=20.0, rz=29.0, Y=1.4)
            const int tiers = 6;
            for (int t = 0; t < tiers; t++)
            {
                float f0 = t / (float)tiers;
                float f1 = (t + 1) / (float)tiers;

                float rxOut = Mathf.Lerp(31.5f, 20.2f, f0);
                float rzOut = Mathf.Lerp(40.5f, 29.2f, f0);
                float rxIn = Mathf.Lerp(31.5f, 20.2f, f1);
                float rzIn = Mathf.Lerp(40.5f, 29.2f, f1);

                float yTop = Mathf.Lerp(17.8f, 1.8f, f0);
                float yBot = Mathf.Lerp(17.8f, 1.8f, f1);

                int seatSubmesh = (t < 3) ? 2 : 1; // Royal blue upper tiers, crimson lower tiers!

                for (int i = 0; i < segs; i++)
                {
                    float a0 = (i / (float)segs) * Mathf.PI * 2f;
                    float a1 = ((i + 1) / (float)segs) * Mathf.PI * 2f;
                    float c0 = Mathf.Cos(a0), s0 = Mathf.Sin(a0);
                    float c1 = Mathf.Cos(a1), s1 = Mathf.Sin(a1);

                    // Sloped terraced seat bank facing INWARD (-X) & UPWARD (+Y) toward the pitch
                    Vector3 out0 = new Vector3(c0 * rxOut, yTop, s0 * rzOut);
                    Vector3 out1 = new Vector3(c1 * rxOut, yTop, s1 * rzOut);
                    Vector3 in0 = new Vector3(c0 * rxIn, yBot, s0 * rzIn);
                    Vector3 in1 = new Vector3(c1 * rxIn, yBot, s1 * rzIn);

                    mb.AddQuad(seatSubmesh, in1, in0, out0, out1, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);

                    // Inner pitch retaining wall facing INWARD toward the pitch
                    if (t == tiers - 1)
                    {
                        Vector3 g0 = new Vector3(c0 * rxIn, 0f, s0 * rzIn);
                        Vector3 g1 = new Vector3(c1 * rxIn, 0f, s1 * rzIn);
                        mb.AddQuad(0, g1, g0, in0, in1, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                    }
                }
            }

            return SaveOrUpdateMesh(mb.ToMesh("SM_MyDinh_TerracedSeating"), path);
        }

        private static Mesh GetOrCreateMyDinhCanopyMesh()
        {
            const string path = MeshesDir + "/SM_MyDinh_RoofCanopy.asset";
            MeshBuilder mb = new MeshBuilder(2); // 0: WhiteCanopy, 1: SteelSilver

            // Twin sweeping arched white wing canopies covering the West (-X) and East (+X) stands!
            const int arcSegs = 22;
            const int radialSegs = 4;
            const float thickness = 0.72f;

            for (int side = -1; side <= 1; side += 2)
            {
                // side = +1 -> East stand centered at angle 0 (+X); side = -1 -> West stand centered at angle PI (-X)
                float centerAngle = side > 0 ? 0f : Mathf.PI;
                float halfArc = 58f * Mathf.Deg2Rad; // 116 deg sweep on each stand!

                for (int i = 0; i < arcSegs; i++)
                {
                    float u0 = i / (float)arcSegs;
                    float u1 = (i + 1) / (float)arcSegs;
                    float a0 = centerAngle + Mathf.Lerp(-halfArc, halfArc, u0);
                    float a1 = centerAngle + Mathf.Lerp(-halfArc, halfArc, u1);

                    // Dramatic My Dinh sweeping crest profile: rises smoothly from 21.5m at ends to 30.2m at center!
                    float lift0 = Mathf.Sin(u0 * Mathf.PI);
                    float lift1 = Mathf.Sin(u1 * Mathf.PI);

                    for (int r = 0; r < radialSegs; r++)
                    {
                        float v0 = r / (float)radialSegs;
                        float v1 = (r + 1) / (float)radialSegs;

                        // Cantilevers from outer bowl edge (rx=36.5, rz=45.0) inward over stands (rx=17.5, rz=27.0)
                        Vector3 p00 = EvalCanopyPoint(a0, v0, lift0, 0f);
                        Vector3 p10 = EvalCanopyPoint(a1, v0, lift1, 0f);
                        Vector3 p11 = EvalCanopyPoint(a1, v1, lift1, 0f);
                        Vector3 p01 = EvalCanopyPoint(a0, v1, lift0, 0f);

                        Vector3 b00 = EvalCanopyPoint(a0, v0, lift0, -thickness);
                        Vector3 b10 = EvalCanopyPoint(a1, v0, lift1, -thickness);
                        Vector3 b11 = EvalCanopyPoint(a1, v1, lift1, -thickness);
                        Vector3 b01 = EvalCanopyPoint(a0, v1, lift0, -thickness);

                        // Top white membrane (+Y upward normal) & underside (-Y downward normal)
                        mb.AddQuad(0, p00, p10, p11, p01, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                        mb.AddQuad(1, b00, b01, b11, b10, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);

                        // Outer rim & inner cantilever fascia edges
                        if (r == 0)
                        {
                            mb.AddQuad(1, b00, b10, p10, p00, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                        }
                        if (r == radialSegs - 1)
                        {
                            mb.AddQuad(0, b11, b01, p01, p11, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                        }
                        // Sealed North & South end-cap fascia
                        if (i == 0)
                        {
                            mb.AddQuad(1, b01, b00, p00, p01, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                        }
                        if (i == arcSegs - 1)
                        {
                            mb.AddQuad(1, b10, b11, p11, p10, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                        }
                    }
                }
            }

            return SaveOrUpdateMesh(mb.ToMesh("SM_MyDinh_RoofCanopy"), path);
        }

        private static Vector3 EvalCanopyPoint(float angleRad, float radialT, float archLift, float yOffset)
        {
            // radialT = 0 is outer edge, radialT = 1 is inner cantilever tip over the seating bowl
            float rx = Mathf.Lerp(36.2f, 17.8f, radialT);
            float rz = Mathf.Lerp(44.8f, 27.5f, radialT);
            // Outer edge sits at ~20.5..24.5m, sweeping up cleanly toward the dramatic inner cantilever apex (~23..30.6m)!
            float baseY = Mathf.Lerp(20.8f, 23.2f, radialT);
            float archY = archLift * Mathf.Lerp(3.2f, 7.6f, radialT) + Mathf.Sin(radialT * Mathf.PI) * 1.15f;
            return new Vector3(Mathf.Cos(angleRad) * rx, baseY + archY + yOffset, Mathf.Sin(angleRad) * rz);
        }

        private static Mesh GetOrCreateMyDinhArchTrussMesh()
        {
            const string path = MeshesDir + "/SM_MyDinh_ArchTrusses.asset";
            MeshBuilder mb = new MeshBuilder(2); // 0: SteelSilver, 1: ConcreteDark

            // Signature soaring twin tubular steel main arches arching over the West & East canopies + tension anchor struts
            const int segs = 18;
            for (int side = -1; side <= 1; side += 2)
            {
                float xAnchor = side * 34.5f;
                float xApex = side * 23.5f;
                const float zSpan = 35.5f;

                Vector3 prev = Vector3.zero;
                for (int i = 0; i <= segs; i++)
                {
                    float t = i / (float)segs;
                    float z = Mathf.Lerp(-zSpan, zSpan, t);
                    float sinT = Mathf.Sin(t * Mathf.PI);
                    float x = Mathf.Lerp(xAnchor, xApex, sinT * 0.72f);
                    float y = 17.5f + 18.0f * sinT; // Soars cleanly up to Y = 35.5m above the white roof canopy!
                    Vector3 cur = new Vector3(x, y, z);

                    if (i > 0)
                    {
                        Vector3 mid = (prev + cur) * 0.5f;
                        float len = Vector3.Distance(prev, cur);
                        Quaternion rot = Quaternion.LookRotation((cur - prev).normalized, Vector3.up);
                        mb.AddOrientedBox(0, mid, new Vector3(0.95f, 1.15f, len + 0.2f), rot);
                    }

                    // Diagonal hanger / strut bars connecting the soaring arch down into the roof canopy every 3 segments
                    if (i > 1 && i < segs - 1 && i % 2 == 0)
                    {
                        Vector3 roofPt = new Vector3(side * 25.5f, 22.8f + 5.8f * sinT, z);
                        Vector3 strutMid = (cur + roofPt) * 0.5f;
                        float strutLen = Vector3.Distance(cur, roofPt);
                        if (strutLen > 0.5f)
                        {
                            Quaternion sRot = Quaternion.LookRotation((roofPt - cur).normalized, Vector3.forward);
                            mb.AddOrientedBox(0, strutMid, new Vector3(0.32f, 0.32f, strutLen), sRot);
                        }
                    }

                    prev = cur;
                }

                // Concrete anchor thrust blocks at North & South ends of each steel arch
                mb.AddOrientedBox(1, new Vector3(xAnchor + side * 0.8f, 9.0f, -zSpan), new Vector3(3.0f, 18.0f, 3.0f), Quaternion.identity);
                mb.AddOrientedBox(1, new Vector3(xAnchor + side * 0.8f, 9.0f,  zSpan), new Vector3(3.0f, 18.0f, 3.0f), Quaternion.identity);
            }

            return SaveOrUpdateMesh(mb.ToMesh("SM_MyDinh_ArchTrusses"), path);
        }

        private static Mesh GetOrCreateLandmark72MainTowerMesh()
        {
            const string path = MeshesDir + "/SM_Landmark72_MainTower.asset";
            // Submeshes: 0 = Landmark72Glass (tiled 14m), 1 = SteelSilver, 2 = SteelDark (mechanical louvers), 3 = AtriumGoldGlow
            MeshBuilder mb = new MeshBuilder(4);

            // Lower Main Shaft: Y = 17.5 .. 108 (seated seamlessly into 18m podium) with mechanical louver sky-band at Y = 64..67.5
            mb.AddBoxTiled(0, new Vector3(0f, 40.75f, 0f), new Vector3(31.0f, 46.5f, 31.0f), 14.0f, 14.0f);
            mb.AddBoxTiled(2, new Vector3(0f, 65.75f, 0f), new Vector3(30.4f, 3.5f, 30.4f), 10.0f, 3.5f);
            mb.AddBoxTiled(0, new Vector3(0f, 87.75f, 0f), new Vector3(31.0f, 40.5f, 31.0f), 14.0f, 14.0f);

            // Mechanical louver setback collar at Y = 108 .. 111.5
            mb.AddBoxTiled(2, new Vector3(0f, 109.75f, 0f), new Vector3(29.2f, 3.5f, 28.0f), 10.0f, 3.5f);

            // Upper Setback Tier 1: Y = 111.5 .. 142.0 (30.5m, 27.6m x 25.6m, gracefully stepped inward!)
            mb.AddBoxTiled(0, new Vector3(-1.2f, 126.75f, 1.0f), new Vector3(27.6f, 30.5f, 25.6f), 14.0f, 14.0f);
            mb.AddBoxTiled(1, new Vector3(-1.2f, 142.3f, 1.0f), new Vector3(28.2f, 0.7f, 26.2f), 14.0f, 4.0f);

            // Upper Setback Tier 2 (Sky72 Observatory Crown): Y = 142.6 .. 160.5 (24.0m x 22.0m)
            mb.AddBoxTiled(0, new Vector3(-1.4f, 151.55f, 0.8f), new Vector3(24.0f, 17.9f, 22.0f), 14.0f, 14.0f);
            // Glowing subtle sky-observatory accent ribbon at Y = 147.2m
            mb.AddBoxTiled(3, new Vector3(-1.4f, 147.2f, 0.8f), new Vector3(24.35f, 0.65f, 22.35f), 8.0f, 1.0f);

            // Full-height crisp architectural vertical corner silver fins framing Landmark 72's silhouette!
            float[] cx = { -15.55f, 15.55f };
            float[] cz = { -15.55f, 15.55f };
            for (int ix = 0; ix < 2; ix++)
            {
                for (int iz = 0; iz < 2; iz++)
                {
                    mb.AddBoxTiled(1, new Vector3(cx[ix], 63.0f, cz[iz]), new Vector3(0.95f, 90.0f, 0.95f), 4f, 16f);
                }
            }

            // Iconic Diagonal Crown Fins rising asymmetrically from Y = 160.5 to Y = 168.5m!
            const int finSteps = 6;
            for (int f = 0; f < finSteps; f++)
            {
                float t = f / (float)(finSteps - 1);
                float fx = Mathf.Lerp(-12.4f, 10.6f, t);
                float finH = Mathf.Lerp(3.6f, 8.2f, t);
                mb.AddBoxTiled(1, new Vector3(fx, 160.5f + finH * 0.5f, 11.4f), new Vector3(3.4f, finH, 0.75f), 4f, 4f);
                mb.AddBoxTiled(1, new Vector3(fx, 160.5f + finH * 0.42f, -9.8f), new Vector3(3.4f, finH * 0.84f, 0.75f), 4f, 4f);
            }
            // Angled rooftop crown steel parapet screen on West & East crown edges
            mb.AddOrientedBox(1, new Vector3(-1.4f, 163.8f, 11.4f), new Vector3(24.4f, 1.0f, 0.95f), Quaternion.Euler(0f, 0f, 9.5f));
            mb.AddOrientedBox(1, new Vector3(-1.4f, 162.8f, -9.8f), new Vector3(24.4f, 1.0f, 0.95f), Quaternion.Euler(0f, 0f, 8.5f));
            mb.AddBoxTiled(2, new Vector3(-1.4f, 161.4f, 0.8f), new Vector3(21.6f, 2.0f, 19.6f), 8f, 4f);

            return SaveOrUpdateMesh(mb.ToMesh("SM_Landmark72_MainTower"), path);
        }

        private static Mesh GetOrCreateLandmark72ResTowerMesh()
        {
            const string path = MeshesDir + "/SM_Landmark72_ResTower.asset";
            // Submeshes: 0 = Landmark72ResGlass, 1 = SteelSilver, 2 = SteelDark
            MeshBuilder mb = new MeshBuilder(3);

            // 48-story Keangnam Residential Tower (~108m tall, 20.6m x 20.6m, seated seamlessly at Y=17.5m atop podium)
            mb.AddBoxTiled(0, new Vector3(0f, 58.75f, 0f), new Vector3(20.6f, 82.5f, 20.6f), 13.0f, 13.0f);
            mb.AddBoxTiled(2, new Vector3(0f, 58.0f, 0f), new Vector3(20.2f, 2.4f, 20.2f), 10.0f, 2.4f);
            // Stepped upper penthouse crown (Y = 100 .. 108m)
            mb.AddBoxTiled(1, new Vector3(0f, 100.4f, 0f), new Vector3(21.4f, 0.9f, 21.4f), 10f, 2f);
            mb.AddBoxTiled(0, new Vector3(0f, 104.2f, 0f), new Vector3(17.4f, 6.8f, 17.4f), 13.0f, 13.0f);
            mb.AddBoxTiled(1, new Vector3(0f, 108.0f, 0f), new Vector3(18.2f, 1.0f, 18.2f), 10f, 2f);

            // Vertical architectural silver mullions on faces
            mb.AddBoxTiled(1, new Vector3(-10.35f, 59.0f,  0f), new Vector3(0.55f, 82.0f, 2.2f), 4f, 16f);
            mb.AddBoxTiled(1, new Vector3( 10.35f, 59.0f,  0f), new Vector3(0.55f, 82.0f, 2.2f), 4f, 16f);
            mb.AddBoxTiled(1, new Vector3(0f, 59.0f, -10.35f), new Vector3(2.2f, 82.0f, 0.55f), 4f, 16f);
            mb.AddBoxTiled(1, new Vector3(0f, 59.0f,  10.35f), new Vector3(2.2f, 82.0f, 0.55f), 4f, 16f);

            return SaveOrUpdateMesh(mb.ToMesh("SM_Landmark72_ResTower"), path);
        }

        // =========================================================================
        // Shared Palette & Procedural Textures (Persisted PNGs + URP Lit .mat)
        // =========================================================================

        private static LandmarkPalette EnsurePalette()
        {
            EnsureFolder(LandmarksRootDir);
            EnsureFolder(TexturesDir);
            EnsureFolder(MeshesDir);

            // Re-validate cached references in case assets were reloaded or deleted
            if (_cachedPalette != null && _cachedPalette.ConcreteLight != null && _cachedPalette.Landmark72Glass != null)
            {
                return _cachedPalette;
            }

            string pitchTex = EnsureMyDinhPitchTexture();
            string l72GlassTex = EnsureGlassCurtainTexture(
                TexturesDir + "/T_Landmark72_GlassCurtain.png",
                new Color(0.24f, 0.44f, 0.62f, 1f),
                new Color(0.84f, 0.89f, 0.94f, 1f),
                new Color(0.95f, 0.86f, 0.62f, 1f),
                4);
            string l72ResTex = EnsureGlassCurtainTexture(
                TexturesDir + "/T_Landmark72_ResGlass.png",
                new Color(0.36f, 0.48f, 0.58f, 1f),
                new Color(0.90f, 0.88f, 0.84f, 1f),
                new Color(0.96f, 0.90f, 0.72f, 1f),
                4);
            string officeTealTex = EnsureGlassCurtainTexture(
                TexturesDir + "/T_Office_TealGlass.png",
                new Color(0.20f, 0.46f, 0.52f, 1f),
                new Color(0.78f, 0.84f, 0.88f, 1f),
                new Color(0.88f, 0.94f, 0.98f, 1f),
                4);
            string officeNavyTex = EnsureGlassCurtainTexture(
                TexturesDir + "/T_Office_NavyGlass.png",
                new Color(0.18f, 0.28f, 0.44f, 1f),
                new Color(0.82f, 0.85f, 0.90f, 1f),
                new Color(0.96f, 0.88f, 0.68f, 1f),
                4);
            string shophouseTex = EnsureShophouseFacadeTexture();

            _cachedPalette = new LandmarkPalette
            {
                ConcreteLight = CreateOrUpdateLitMaterial(LandmarksRootDir + "/M_ConcreteLight.mat", null, new Color(0.84f, 0.84f, 0.82f, 1f), 0.02f, 0.22f),
                ConcreteMedium = CreateOrUpdateLitMaterial(LandmarksRootDir + "/M_ConcreteMedium.mat", null, new Color(0.68f, 0.69f, 0.68f, 1f), 0.02f, 0.20f),
                ConcreteDark = CreateOrUpdateLitMaterial(LandmarksRootDir + "/M_ConcreteDark.mat", null, new Color(0.45f, 0.47f, 0.49f, 1f), 0.05f, 0.24f),
                AsphaltExpressway = CreateOrUpdateLitMaterial(LandmarksRootDir + "/M_AsphaltExpressway.mat", null, new Color(0.19f, 0.21f, 0.24f, 1f), 0.02f, 0.22f),
                LaneWhite = CreateOrUpdateLitMaterial(LandmarksRootDir + "/M_LaneWhite.mat", null, new Color(0.95f, 0.96f, 0.98f, 1f), 0.0f, 0.30f),
                WhiteCanopy = CreateOrUpdateLitMaterial(LandmarksRootDir + "/M_StadiumWhiteCanopy.mat", null, new Color(0.96f, 0.97f, 0.98f, 1f), 0.05f, 0.46f),
                SteelSilver = CreateOrUpdateLitMaterial(LandmarksRootDir + "/M_SteelSilver.mat", null, new Color(0.76f, 0.80f, 0.84f, 1f), 0.65f, 0.68f),
                SteelDark = CreateOrUpdateLitMaterial(LandmarksRootDir + "/M_SteelDark.mat", null, new Color(0.18f, 0.22f, 0.28f, 1f), 0.48f, 0.56f),
                BridgeBlueSteel = CreateOrUpdateLitMaterial(LandmarksRootDir + "/M_BridgeBlueSteel.mat", null, new Color(0.24f, 0.42f, 0.62f, 1f), 0.42f, 0.58f),
                FloodlightGlow = CreateOrUpdateLitMaterial(LandmarksRootDir + "/M_FloodlightGlow.mat", null, new Color(1.0f, 0.96f, 0.88f, 1f), 0.05f, 0.80f, new Color(1.0f, 0.94f, 0.78f, 1f) * 2.2f),
                BeaconRedGlow = CreateOrUpdateLitMaterial(LandmarksRootDir + "/M_BeaconRedGlow.mat", null, new Color(1.0f, 0.22f, 0.18f, 1f), 0.05f, 0.70f, new Color(1.0f, 0.18f, 0.12f, 1f) * 2.4f),
                WarmLampGlow = CreateOrUpdateLitMaterial(LandmarksRootDir + "/M_WarmLampGlow.mat", null, new Color(1.0f, 0.88f, 0.56f, 1f), 0.05f, 0.75f, new Color(1.0f, 0.84f, 0.45f, 1f) * 1.85f),
                AtriumGoldGlow = CreateOrUpdateLitMaterial(LandmarksRootDir + "/M_AtriumGoldGlow.mat", null, new Color(0.98f, 0.88f, 0.64f, 1f), 0.15f, 0.82f, new Color(1.0f, 0.82f, 0.44f, 1f) * 1.35f),
                StadiumPitch = CreateOrUpdateLitMaterial(LandmarksRootDir + "/M_MyDinhPitch.mat", pitchTex, Color.white, 0.0f, 0.16f),
                SeatCrimson = CreateOrUpdateLitMaterial(LandmarksRootDir + "/M_SeatCrimson.mat", null, new Color(0.76f, 0.18f, 0.20f, 1f), 0.04f, 0.28f),
                SeatRoyalBlue = CreateOrUpdateLitMaterial(LandmarksRootDir + "/M_SeatRoyalBlue.mat", null, new Color(0.16f, 0.36f, 0.72f, 1f), 0.04f, 0.28f),
                PlazaSandstone = CreateOrUpdateLitMaterial(LandmarksRootDir + "/M_PlazaSandstone.mat", null, new Color(0.82f, 0.78f, 0.71f, 1f), 0.02f, 0.24f),
                Landmark72Glass = CreateOrUpdateLitMaterial(LandmarksRootDir + "/M_Landmark72_Glass.mat", l72GlassTex, Color.white, 0.32f, 0.86f),
                Landmark72ResGlass = CreateOrUpdateLitMaterial(LandmarksRootDir + "/M_Landmark72_ResGlass.mat", l72ResTex, Color.white, 0.24f, 0.78f),
                OfficeGlassTeal = CreateOrUpdateLitMaterial(LandmarksRootDir + "/M_Office_TealGlass.mat", officeTealTex, Color.white, 0.28f, 0.82f),
                OfficeGlassNavy = CreateOrUpdateLitMaterial(LandmarksRootDir + "/M_Office_NavyGlass.mat", officeNavyTex, Color.white, 0.28f, 0.82f),
                ShophouseCream = CreateOrUpdateLitMaterial(LandmarksRootDir + "/M_ShophouseCream.mat", shophouseTex, new Color(0.97f, 0.94f, 0.87f, 1f), 0.02f, 0.24f),
                ShophouseMint = CreateOrUpdateLitMaterial(LandmarksRootDir + "/M_ShophouseMint.mat", shophouseTex, new Color(0.74f, 0.88f, 0.82f, 1f), 0.02f, 0.24f),
                ShophouseOchre = CreateOrUpdateLitMaterial(LandmarksRootDir + "/M_ShophouseOchre.mat", shophouseTex, new Color(0.95f, 0.84f, 0.60f, 1f), 0.02f, 0.24f),
                ShophouseCoral = CreateOrUpdateLitMaterial(LandmarksRootDir + "/M_ShophouseCoral.mat", shophouseTex, new Color(0.92f, 0.68f, 0.60f, 1f), 0.02f, 0.24f),
                ShophouseSky = CreateOrUpdateLitMaterial(LandmarksRootDir + "/M_ShophouseSky.mat", shophouseTex, new Color(0.76f, 0.86f, 0.95f, 1f), 0.02f, 0.24f),
                RoofTerracotta = CreateOrUpdateLitMaterial(LandmarksRootDir + "/M_RoofTerracotta.mat", null, new Color(0.78f, 0.34f, 0.22f, 1f), 0.04f, 0.26f),
                RoofCorrugatedBlue = CreateOrUpdateLitMaterial(LandmarksRootDir + "/M_RoofCorrugatedBlue.mat", null, new Color(0.20f, 0.42f, 0.66f, 1f), 0.30f, 0.45f),
                GoldAccent = CreateOrUpdateLitMaterial(LandmarksRootDir + "/M_GoldAccent.mat", null, new Color(0.94f, 0.74f, 0.24f, 1f), 0.72f, 0.76f),
                RedFlag = CreateOrUpdateLitMaterial(LandmarksRootDir + "/M_RedFlag.mat", null, new Color(0.84f, 0.14f, 0.16f, 1f), 0.04f, 0.28f),
                HazardRed = CreateOrUpdateLitMaterial(LandmarksRootDir + "/M_HazardRed.mat", null, new Color(0.88f, 0.18f, 0.16f, 1f), 0.06f, 0.42f),
                BusBlue = CreateOrUpdateLitMaterial(LandmarksRootDir + "/M_BusBlue.mat", null, new Color(0.16f, 0.48f, 0.82f, 1f), 0.18f, 0.62f),
                BusOrange = CreateOrUpdateLitMaterial(LandmarksRootDir + "/M_BusOrange.mat", null, new Color(0.92f, 0.46f, 0.16f, 1f), 0.18f, 0.62f),
                BusWhite = CreateOrUpdateLitMaterial(LandmarksRootDir + "/M_BusWhite.mat", null, new Color(0.94f, 0.95f, 0.96f, 1f), 0.15f, 0.62f),
                TreeTrunk = CreateOrUpdateLitMaterial(LandmarksRootDir + "/M_TreeTrunk.mat", null, new Color(0.44f, 0.32f, 0.22f, 1f), 0.0f, 0.16f),
                FoliageA = CreateOrUpdateLitMaterial(LandmarksRootDir + "/M_FoliageA.mat", null, new Color(0.34f, 0.64f, 0.40f, 1f), 0.0f, 0.22f),
                FoliageB = CreateOrUpdateLitMaterial(LandmarksRootDir + "/M_FoliageB.mat", null, new Color(0.46f, 0.72f, 0.44f, 1f), 0.0f, 0.22f),
                MedianGrass = CreateOrUpdateLitMaterial(LandmarksRootDir + "/M_MedianGrass.mat", null, new Color(0.38f, 0.66f, 0.36f, 1f), 0.0f, 0.16f)
            };

            return _cachedPalette;
        }

        private static string EnsureMyDinhPitchTexture()
        {
            const string path = TexturesDir + "/T_MyDinh_Pitch.png";
            const int w = 512;
            const int h = 512;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color32[] pixels = new Color32[w * h];

            Color trackRed = new Color(0.68f, 0.28f, 0.22f, 1f);
            Color trackLine = new Color(0.88f, 0.78f, 0.72f, 1f);
            Color grassLight = new Color(0.24f, 0.64f, 0.25f, 1f);
            Color grassDark = new Color(0.19f, 0.54f, 0.21f, 1f);
            Color chalkWhite = new Color(0.96f, 0.97f, 0.96f, 1f);

            for (int y = 0; y < h; y++)
            {
                float ny = (y / (float)(h - 1)) * 2f - 1f; // -1..+1
                int stripe = (y / 32) % 2;

                for (int x = 0; x < w; x++)
                {
                    float nx = (x / (float)(w - 1)) * 2f - 1f; // -1..+1
                    bool inPitch = Mathf.Abs(nx) <= 0.72f && Mathf.Abs(ny) <= 0.76f;

                    Color c;
                    if (!inPitch)
                    {
                        float eDist = Mathf.Sqrt((nx * nx) / (0.96f * 0.96f) + (ny * ny) / (0.96f * 0.96f));
                        c = trackRed;
                        if (Mathf.Abs(eDist - 0.86f) < 0.012f || Mathf.Abs(eDist - 0.93f) < 0.010f)
                        {
                            c = trackLine;
                        }
                    }
                    else
                    {
                        c = (stripe == 0) ? grassLight : grassDark;

                        // Touchlines & goal lines
                        bool outerLine =
                            (Mathf.Abs(Mathf.Abs(nx) - 0.70f) < 0.015f && Mathf.Abs(ny) <= 0.745f) ||
                            (Mathf.Abs(Mathf.Abs(ny) - 0.74f) < 0.015f && Mathf.Abs(nx) <= 0.705f);

                        // Halfway line
                        bool halfLine = Mathf.Abs(ny) < 0.012f && Mathf.Abs(nx) <= 0.70f;

                        // Center circle
                        float cr = Mathf.Sqrt(nx * nx + ny * ny);
                        bool centerCircle = Mathf.Abs(cr - 0.16f) < 0.013f || cr < 0.022f;

                        // North & South penalty boxes
                        float absY = Mathf.Abs(ny);
                        bool penBox =
                            (Mathf.Abs(absY - 0.50f) < 0.013f && Mathf.Abs(nx) <= 0.38f) ||
                            (Mathf.Abs(Mathf.Abs(nx) - 0.38f) < 0.013f && absY >= 0.50f && absY <= 0.74f);

                        if (outerLine || halfLine || centerCircle || penBox)
                        {
                            c = chalkWhite;
                        }
                    }

                    pixels[y * w + x] = c;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            WritePngAndConfigureImport(path, tex, TextureWrapMode.Clamp, 512);
            UnityEngine.Object.DestroyImmediate(tex);
            return path;
        }

        private static string EnsureGlassCurtainTexture(string assetPath, Color glassBase, Color spandrelColor, Color warmAccent, int floorsPerTile)
        {
            const int w = 512;
            const int h = 512;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color32[] pixels = new Color32[w * h];

            int floorH = h / floorsPerTile;
            int spandrelH = Mathf.RoundToInt(floorH * 0.24f);
            int bayW = w / 8;

            for (int y = 0; y < h; y++)
            {
                int floorIdx = y / floorH;
                int localY = y % floorH;
                bool isSpandrel = localY < spandrelH;
                bool isTransom = Mathf.Abs(localY - (spandrelH + (floorH - spandrelH) / 2)) < 2;

                for (int x = 0; x < w; x++)
                {
                    int bayIdx = x / bayW;
                    int localX = x % bayW;
                    bool isMullion = localX < 3 || localX >= bayW - 2;

                    Color c;
                    if (isSpandrel)
                    {
                        float sv = localY / (float)Mathf.Max(1, spandrelH);
                        float shade = 0.88f + 0.10f * Mathf.Sin(sv * Mathf.PI);
                        if (localY < 3 || localY >= spandrelH - 3) shade *= 0.68f;
                        c = new Color(spandrelColor.r * shade, spandrelColor.g * shade, spandrelColor.b * shade, 1f);
                    }
                    else if (isMullion)
                    {
                        c = new Color(glassBase.r * 0.55f, glassBase.g * 0.60f, glassBase.b * 0.66f, 1f);
                    }
                    else if (isTransom)
                    {
                        c = new Color(glassBase.r * 0.72f, glassBase.g * 0.76f, glassBase.b * 0.82f, 1f);
                    }
                    else
                    {
                        float gv = (localY - spandrelH) / (float)Mathf.Max(1, floorH - spandrelH);
                        int hash = ((bayIdx * 31 + floorIdx * 17) & 15);
                        float diagShimmer = Mathf.Sin((x / (float)w * 2.5f + y / (float)h * 1.8f) * Mathf.PI) * 0.055f;

                        // Subtle sky reflection + varied sunlit blinds / warm office interior pockets
                        Color tinted = new Color(
                            Mathf.Clamp01(glassBase.r + 0.16f * gv + diagShimmer),
                            Mathf.Clamp01(glassBase.g + 0.18f * gv + diagShimmer),
                            Mathf.Clamp01(glassBase.b + 0.18f * gv + diagShimmer),
                            1f);

                        if (hash == 2 || hash == 11)
                        {
                            tinted = Color.Lerp(tinted, warmAccent, 0.24f);
                        }
                        else if (hash == 5 || hash == 9)
                        {
                            tinted *= 0.84f;
                            tinted.a = 1f;
                        }

                        c = tinted;
                    }

                    pixels[y * w + x] = c;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            WritePngAndConfigureImport(assetPath, tex, TextureWrapMode.Repeat, 512);
            UnityEngine.Object.DestroyImmediate(tex);
            return assetPath;
        }

        private static string EnsureShophouseFacadeTexture()
        {
            const string path = TexturesDir + "/T_HanoiShophouse_Facade.png";
            const int w = 512;
            const int h = 512;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color32[] pixels = new Color32[w * h];

            Color plaster = new Color(0.95f, 0.94f, 0.92f, 1f);
            Color ledge = new Color(0.84f, 0.82f, 0.79f, 1f);
            Color frame = new Color(0.28f, 0.26f, 0.24f, 1f);
            Color glass = new Color(0.22f, 0.34f, 0.44f, 1f);
            Color shutter = new Color(0.72f, 0.76f, 0.80f, 1f);

            const int floors = 4;
            int floorH = h / floors;

            for (int y = 0; y < h; y++)
            {
                int floor = y / floorH;
                int ly = y % floorH;

                for (int x = 0; x < w; x++)
                {
                    Color c = plaster;

                    // Floor concrete molding band
                    if (ly < 12)
                    {
                        c = ledge;
                    }
                    else if (floor == 0)
                    {
                        // Ground-floor Vietnamese roll-up metal shop shutter door
                        if (x >= 56 && x < w - 56 && ly >= 14 && ly < floorH - 14)
                        {
                            c = ((ly % 8) < 2) ? frame : shutter;
                        }
                    }
                    else
                    {
                        // Upper stories: two crisp French-style Vietnamese windows per floor
                        int colW = w / 2;
                        int lx = x % colW;
                        bool inWin = lx >= 44 && lx < colW - 44 && ly >= 26 && ly < floorH - 22;
                        bool inFrame = lx >= 38 && lx < colW - 38 && ly >= 20 && ly < floorH - 16;

                        if (inWin)
                        {
                            bool muntin = Mathf.Abs(lx - colW / 2) < 3 || Mathf.Abs(ly - (floorH / 2 + 2)) < 3;
                            c = muntin ? frame : glass;
                        }
                        else if (inFrame)
                        {
                            c = frame;
                        }
                    }

                    pixels[y * w + x] = c;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            WritePngAndConfigureImport(path, tex, TextureWrapMode.Repeat, 512);
            UnityEngine.Object.DestroyImmediate(tex);
            return path;
        }

        // =========================================================================
        // Self-Contained Vietnamese Bitmap Font Sign Renderer (Zero External Deps)
        // Supports full uppercase Vietnamese diacritics + ASCII + arrows ^ < >
        // =========================================================================

        private static Material GetOrCreateSignMaterial(
            string assetSlug,
            string line1,
            string line2,
            int texW,
            int texH,
            Color32 bgColor,
            Color32 borderColor,
            Color32 textColor,
            float emissionStrength)
        {
            EnsureFolder(LandmarksRootDir);
            EnsureFolder(TexturesDir);

            string texPath = $"{TexturesDir}/{assetSlug}.png";
            string matPath = $"{LandmarksRootDir}/{assetSlug}.mat";

            Texture2D tex = RenderSignTexture(texW, texH, line1, line2, bgColor, borderColor, textColor);
            WritePngAndConfigureImport(texPath, tex, TextureWrapMode.Clamp, Mathf.Max(texW, texH));
            UnityEngine.Object.DestroyImmediate(tex);

            Color? emission = emissionStrength > 0.001f
                ? new Color(emissionStrength, emissionStrength, emissionStrength, 1f)
                : (Color?)null;

            return CreateOrUpdateLitMaterial(matPath, texPath, Color.white, 0.04f, 0.35f, emission, useTextureAsEmissionMap: emission.HasValue);
        }

        private static Texture2D RenderSignTexture(
            int w,
            int h,
            string line1,
            string line2,
            Color32 bgColor,
            Color32 borderColor,
            Color32 textColor)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color32[] pixels = new Color32[w * h];

            Color32 outerRim = new Color32(
                (byte)(bgColor.r * 0.72f),
                (byte)(bgColor.g * 0.72f),
                (byte)(bgColor.b * 0.72f),
                255);

            int rimPx = Mathf.Max(4, h / 42);
            int borderThick = Mathf.Max(6, h / 28);
            int cornerR = Mathf.Max(12, h / 12);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool inOuter = x < rimPx || x >= w - rimPx || y < rimPx || y >= h - rimPx;
                    if (inOuter)
                    {
                        pixels[y * w + x] = outerRim;
                        continue;
                    }

                    // Rounded inner white traffic-sign border
                    int dx = Mathf.Min(x - rimPx, (w - 1 - rimPx) - x);
                    int dy = Mathf.Min(y - rimPx, (h - 1 - rimPx) - y);

                    bool isBorder;
                    if (dx < cornerR && dy < cornerR)
                    {
                        float cx = cornerR - dx;
                        float cy = cornerR - dy;
                        float d = Mathf.Sqrt(cx * cx + cy * cy);
                        isBorder = d <= cornerR && d >= cornerR - borderThick;
                        if (d > cornerR)
                        {
                            pixels[y * w + x] = bgColor;
                            continue;
                        }
                    }
                    else
                    {
                        isBorder = dx < borderThick || dy < borderThick;
                    }

                    pixels[y * w + x] = isBorder ? borderColor : bgColor;
                }
            }

            string norm1 = NormalizeVietnameseUpper(line1);
            string norm2 = NormalizeVietnameseUpper(line2);
            bool hasLine2 = !string.IsNullOrEmpty(norm2);

            int padX = rimPx + borderThick + Mathf.Max(18, w / 28);
            int padY = rimPx + borderThick + Mathf.Max(12, h / 18);
            int availW = w - padX * 2;
            int availH = h - padY * 2;

            if (!hasLine2)
            {
                // Single bold centered line
                int scale = ComputeBestScale(norm1, availW, availH, 3, 12);
                int textW = MeasureLineUnits(norm1) * scale;
                int textH = 13 * scale;
                int startX = (w - textW) / 2;
                int topY = (h + textH) / 2 - 1;
                DrawBitmapTextLine(pixels, w, h, norm1, startX, topY, scale, textColor);
            }
            else
            {
                // Two crisp balanced lines with subtle clean divider line between them
                int dividerY = h / 2 - (h / 24);
                int divPad = padX + 8;
                for (int y = dividerY - 1; y <= dividerY + 1; y++)
                {
                    if (y < 0 || y >= h) continue;
                    for (int x = divPad; x < w - divPad; x++)
                    {
                        Color32 cur = pixels[y * w + x];
                        pixels[y * w + x] = Color32.Lerp(cur, borderColor, 0.55f);
                    }
                }

                int topBandH = (h - padY) - (dividerY + 8);
                int botBandH = (dividerY - 8) - padY;

                int scale1 = ComputeBestScale(norm1, availW, topBandH, 2, 9);
                int scale2 = ComputeBestScale(norm2, availW, botBandH, 2, 7);

                int w1 = MeasureLineUnits(norm1) * scale1;
                int h1 = 13 * scale1;
                int x1 = (w - w1) / 2;
                int topY1 = dividerY + 8 + (topBandH + h1) / 2 - 1;
                DrawBitmapTextLine(pixels, w, h, norm1, x1, topY1, scale1, textColor);

                int w2 = MeasureLineUnits(norm2) * scale2;
                int h2 = 13 * scale2;
                int x2 = (w - w2) / 2;
                int topY2 = padY + (botBandH + h2) / 2 - 1;
                DrawBitmapTextLine(pixels, w, h, norm2, x2, topY2, scale2, textColor);
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
        }

        private static string NormalizeVietnameseUpper(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return string.Empty;
            string nfc = input.Trim().Normalize(NormalizationForm.FormC);
            StringBuilder sb = new StringBuilder(nfc.Length);
            for (int i = 0; i < nfc.Length; i++)
            {
                char c = nfc[i];
                switch (c)
                {
                    case '\u2191': sb.Append('^'); break; // ↑
                    case '\u2190': sb.Append('<'); break; // ←
                    case '\u2192': sb.Append('>'); break; // →
                    case '\u2013':
                    case '\u2014': sb.Append('-'); break; // – —
                    case '\u2022': sb.Append('.'); break; // •
                    case '\u0111': sb.Append('\u0110'); break; // đ -> Đ
                    default:
                        sb.Append(char.ToUpperInvariant(c));
                        break;
                }
            }
            return sb.ToString();
        }

        private static int MeasureLineUnits(string line)
        {
            if (string.IsNullOrEmpty(line)) return 1;
            int total = 0;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                int w = (c == ' ') ? 4 : (c == 'I' || c == '|' || c == '.' || c == ':') ? 4 : 6;
                total += w + 1;
            }
            return Mathf.Max(1, total - 1);
        }

        private static int ComputeBestScale(string line, int availW, int availH, int minScale, int maxScale)
        {
            int unitsW = MeasureLineUnits(line);
            const int unitsH = 13;
            int maxByW = availW / Mathf.Max(1, unitsW);
            int maxByH = availH / unitsH;
            return Mathf.Clamp(Mathf.Min(maxByW, maxByH), minScale, maxScale);
        }

        private static void DrawBitmapTextLine(
            Color32[] pixels,
            int texW,
            int texH,
            string line,
            int startX,
            int topY,
            int scale,
            Color32 color)
        {
            int cursorX = startX;
            for (int i = 0; i < line.Length; i++)
            {
                char ch = line[i];
                if (ch == ' ')
                {
                    cursorX += 5 * scale;
                    continue;
                }

                DecomposeVietnamese(ch, out char baseChar, out int vowelMod, out int toneMark);
                int advance = DrawGlyphWithDiacritics(pixels, texW, texH, cursorX, topY, scale, baseChar, vowelMod, toneMark, color);
                cursorX += (advance + 1) * scale;
            }
        }

        private static void PlotBlock(Color32[] pixels, int texW, int texH, int originX, int topY, int gx, int gy, int scale, Color32 col)
        {
            int px0 = originX + gx * scale;
            int pyTop = topY - gy * scale;
            for (int dy = 0; dy < scale; dy++)
            {
                int py = pyTop - dy;
                if (py < 0 || py >= texH) continue;
                int row = py * texW;
                for (int dx = 0; dx < scale; dx++)
                {
                    int px = px0 + dx;
                    if (px >= 0 && px < texW)
                    {
                        pixels[row + px] = col;
                    }
                }
            }
        }

        private static int DrawGlyphWithDiacritics(
            Color32[] pixels,
            int texW,
            int texH,
            int originX,
            int topY,
            int scale,
            char baseChar,
            int vowelMod,
            int toneMark,
            Color32 color)
        {
            // Directional highway arrows (^, <, >) get bold 6x7 full arrow glyphs!
            if (baseChar == '^' || baseChar == '<' || baseChar == '>')
            {
                string[] arrow = GetArrowGlyph(baseChar);
                for (int r = 0; r < arrow.Length; r++)
                {
                    for (int c = 0; c < arrow[r].Length; c++)
                    {
                        if (arrow[r][c] == '#')
                        {
                            PlotBlock(pixels, texW, texH, originX, topY, c, 3 + r, scale, color);
                        }
                    }
                }
                return 6;
            }

            string[] rows = GetBaseGlyph5x7(baseChar);
            int widthUnits = (baseChar == 'I' || baseChar == '|' || baseChar == '.' || baseChar == ':') ? 4 : 6;
            int xShift = (widthUnits == 4) ? -1 : 0;

            for (int r = 0; r < 7; r++)
            {
                string rowStr = rows[r];
                for (int c = 0; c < 5; c++)
                {
                    if (rowStr[c] == '#')
                    {
                        PlotBlock(pixels, texW, texH, originX, topY, c + xShift, 4 + r, scale, color);
                    }
                }
            }

            // Special crossbar for Vietnamese Đ
            if (baseChar == '\u0110')
            {
                PlotBlock(pixels, texW, texH, originX, topY, -1, 7, scale, color);
                PlotBlock(pixels, texW, texH, originX, topY,  0, 7, scale, color);
                PlotBlock(pixels, texW, texH, originX, topY,  1, 7, scale, color);
                PlotBlock(pixels, texW, texH, originX, topY,  2, 7, scale, color);
            }

            // Vowel modifiers: 1 = circumflex (^), 2 = breve (˘), 3 = horn (Ơ/Ư)
            if (vowelMod == 1)
            {
                PlotBlock(pixels, texW, texH, originX, topY, 2 + xShift, 2, scale, color);
                PlotBlock(pixels, texW, texH, originX, topY, 1 + xShift, 3, scale, color);
                PlotBlock(pixels, texW, texH, originX, topY, 3 + xShift, 3, scale, color);
            }
            else if (vowelMod == 2)
            {
                PlotBlock(pixels, texW, texH, originX, topY, 1 + xShift, 2, scale, color);
                PlotBlock(pixels, texW, texH, originX, topY, 2 + xShift, 3, scale, color);
                PlotBlock(pixels, texW, texH, originX, topY, 3 + xShift, 2, scale, color);
            }
            else if (vowelMod == 3)
            {
                // Crisp horn attached to top-right of O / U
                PlotBlock(pixels, texW, texH, originX, topY, 5 + xShift, 4, scale, color);
                PlotBlock(pixels, texW, texH, originX, topY, 5 + xShift, 3, scale, color);
                PlotBlock(pixels, texW, texH, originX, topY, 4 + xShift, 3, scale, color);
            }

            // Tone marks: 1=sắc(/), 2=huyền(\), 3=hỏi(?), 4=ngã(~), 5=nặng(.)
            bool hasTopHat = (vowelMod == 1 || vowelMod == 2);
            switch (toneMark)
            {
                case 1: // acute /
                    if (hasTopHat)
                    {
                        PlotBlock(pixels, texW, texH, originX, topY, 4 + xShift, 0, scale, color);
                        PlotBlock(pixels, texW, texH, originX, topY, 3 + xShift, 1, scale, color);
                    }
                    else
                    {
                        PlotBlock(pixels, texW, texH, originX, topY, 3 + xShift, 1, scale, color);
                        PlotBlock(pixels, texW, texH, originX, topY, 2 + xShift, 2, scale, color);
                    }
                    break;
                case 2: // grave \
                    if (hasTopHat)
                    {
                        PlotBlock(pixels, texW, texH, originX, topY, 0 + xShift, 0, scale, color);
                        PlotBlock(pixels, texW, texH, originX, topY, 1 + xShift, 1, scale, color);
                    }
                    else
                    {
                        PlotBlock(pixels, texW, texH, originX, topY, 1 + xShift, 1, scale, color);
                        PlotBlock(pixels, texW, texH, originX, topY, 2 + xShift, 2, scale, color);
                    }
                    break;
                case 3: // hook ?
                    int hy = hasTopHat ? 0 : 1;
                    PlotBlock(pixels, texW, texH, originX, topY, 2 + xShift, hy, scale, color);
                    PlotBlock(pixels, texW, texH, originX, topY, 3 + xShift, hy, scale, color);
                    PlotBlock(pixels, texW, texH, originX, topY, 3 + xShift, hy + 1, scale, color);
                    if (!hasTopHat)
                    {
                        PlotBlock(pixels, texW, texH, originX, topY, 2 + xShift, hy + 2, scale, color);
                    }
                    break;
                case 4: // tilde ~
                    int ty = hasTopHat ? 0 : 1;
                    PlotBlock(pixels, texW, texH, originX, topY, 1 + xShift, ty + 1, scale, color);
                    PlotBlock(pixels, texW, texH, originX, topY, 2 + xShift, ty, scale, color);
                    PlotBlock(pixels, texW, texH, originX, topY, 3 + xShift, ty + 1, scale, color);
                    PlotBlock(pixels, texW, texH, originX, topY, 4 + xShift, ty, scale, color);
                    break;
                case 5: // dot below .
                    PlotBlock(pixels, texW, texH, originX, topY, 2 + xShift, 12, scale, color);
                    break;
            }

            return widthUnits;
        }

        private static void DecomposeVietnamese(char ch, out char baseChar, out int vowelMod, out int toneMark)
        {
            vowelMod = 0;
            toneMark = 0;
            baseChar = ch;

            switch (ch)
            {
                // A family
                case '\u00C1': baseChar = 'A'; toneMark = 1; break; // Á
                case '\u00C0': baseChar = 'A'; toneMark = 2; break; // À
                case '\u1EA2': baseChar = 'A'; toneMark = 3; break; // Ả
                case '\u00C3': baseChar = 'A'; toneMark = 4; break; // Ã
                case '\u1EA0': baseChar = 'A'; toneMark = 5; break; // Ạ

                // Ă family (breve = 2)
                case '\u0102': baseChar = 'A'; vowelMod = 2; break; // Ă
                case '\u1EAE': baseChar = 'A'; vowelMod = 2; toneMark = 1; break; // Ắ
                case '\u1EB0': baseChar = 'A'; vowelMod = 2; toneMark = 2; break; // Ằ
                case '\u1EB2': baseChar = 'A'; vowelMod = 2; toneMark = 3; break; // Ẳ
                case '\u1EB4': baseChar = 'A'; vowelMod = 2; toneMark = 4; break; // Ẵ
                case '\u1EB6': baseChar = 'A'; vowelMod = 2; toneMark = 5; break; // Ặ

                // Â family (circumflex = 1)
                case '\u00C2': baseChar = 'A'; vowelMod = 1; break; // Â
                case '\u1EA4': baseChar = 'A'; vowelMod = 1; toneMark = 1; break; // Ấ
                case '\u1EA6': baseChar = 'A'; vowelMod = 1; toneMark = 2; break; // Ầ
                case '\u1EA8': baseChar = 'A'; vowelMod = 1; toneMark = 3; break; // Ẩ
                case '\u1EAA': baseChar = 'A'; vowelMod = 1; toneMark = 4; break; // Ẫ
                case '\u1EAC': baseChar = 'A'; vowelMod = 1; toneMark = 5; break; // Ậ

                // Đ
                case '\u0110':
                case '\u00D0': baseChar = '\u0110'; break;

                // E family
                case '\u00C9': baseChar = 'E'; toneMark = 1; break; // É
                case '\u00C8': baseChar = 'E'; toneMark = 2; break; // È
                case '\u1EBA': baseChar = 'E'; toneMark = 3; break; // Ẻ
                case '\u1EBC': baseChar = 'E'; toneMark = 4; break; // Ẽ
                case '\u1EB8': baseChar = 'E'; toneMark = 5; break; // Ẹ

                // Ê family (circumflex = 1)
                case '\u00CA': baseChar = 'E'; vowelMod = 1; break; // Ê
                case '\u1EBE': baseChar = 'E'; vowelMod = 1; toneMark = 1; break; // Ế
                case '\u1EC0': baseChar = 'E'; vowelMod = 1; toneMark = 2; break; // Ề
                case '\u1EC2': baseChar = 'E'; vowelMod = 1; toneMark = 3; break; // Ể
                case '\u1EC4': baseChar = 'E'; vowelMod = 1; toneMark = 4; break; // Ễ
                case '\u1EC6': baseChar = 'E'; vowelMod = 1; toneMark = 5; break; // Ệ

                // I family
                case '\u00CD': baseChar = 'I'; toneMark = 1; break; // Í
                case '\u00CC': baseChar = 'I'; toneMark = 2; break; // Ì
                case '\u1EC8': baseChar = 'I'; toneMark = 3; break; // Ỉ
                case '\u0128': baseChar = 'I'; toneMark = 4; break; // Ĩ
                case '\u1ECA': baseChar = 'I'; toneMark = 5; break; // Ị

                // O family
                case '\u00D3': baseChar = 'O'; toneMark = 1; break; // Ó
                case '\u00D2': baseChar = 'O'; toneMark = 2; break; // Ò
                case '\u1ECE': baseChar = 'O'; toneMark = 3; break; // Ỏ
                case '\u00D5': baseChar = 'O'; toneMark = 4; break; // Õ
                case '\u1ECC': baseChar = 'O'; toneMark = 5; break; // Ọ

                // Ô family (circumflex = 1)
                case '\u00D4': baseChar = 'O'; vowelMod = 1; break; // Ô
                case '\u1ED0': baseChar = 'O'; vowelMod = 1; toneMark = 1; break; // Ố
                case '\u1ED2': baseChar = 'O'; vowelMod = 1; toneMark = 2; break; // Ồ
                case '\u1ED4': baseChar = 'O'; vowelMod = 1; toneMark = 3; break; // Ổ
                case '\u1ED6': baseChar = 'O'; vowelMod = 1; toneMark = 4; break; // Ỗ
                case '\u1ED8': baseChar = 'O'; vowelMod = 1; toneMark = 5; break; // Ộ

                // Ơ family (horn = 3)
                case '\u01A0': baseChar = 'O'; vowelMod = 3; break; // Ơ
                case '\u1EDA': baseChar = 'O'; vowelMod = 3; toneMark = 1; break; // Ớ
                case '\u1EDC': baseChar = 'O'; vowelMod = 3; toneMark = 2; break; // Ờ
                case '\u1EDE': baseChar = 'O'; vowelMod = 3; toneMark = 3; break; // Ở
                case '\u1EE0': baseChar = 'O'; vowelMod = 3; toneMark = 4; break; // Ỡ
                case '\u1EE2': baseChar = 'O'; vowelMod = 3; toneMark = 5; break; // Ợ

                // U family
                case '\u00DA': baseChar = 'U'; toneMark = 1; break; // Ú
                case '\u00D9': baseChar = 'U'; toneMark = 2; break; // Ù
                case '\u1EE6': baseChar = 'U'; toneMark = 3; break; // Ủ
                case '\u0168': baseChar = 'U'; toneMark = 4; break; // Ũ
                case '\u1EE4': baseChar = 'U'; toneMark = 5; break; // Ụ

                // Ư family (horn = 3)
                case '\u01AF': baseChar = 'U'; vowelMod = 3; break; // Ư
                case '\u1EE8': baseChar = 'U'; vowelMod = 3; toneMark = 1; break; // Ứ
                case '\u1EEA': baseChar = 'U'; vowelMod = 3; toneMark = 2; break; // Ừ
                case '\u1EEC': baseChar = 'U'; vowelMod = 3; toneMark = 3; break; // Ử
                case '\u1EEE': baseChar = 'U'; vowelMod = 3; toneMark = 4; break; // Ữ
                case '\u1EF0': baseChar = 'U'; vowelMod = 3; toneMark = 5; break; // Ự

                // Y family
                case '\u00DD': baseChar = 'Y'; toneMark = 1; break; // Ý
                case '\u1EF2': baseChar = 'Y'; toneMark = 2; break; // Ỳ
                case '\u1EF6': baseChar = 'Y'; toneMark = 3; break; // Ỷ
                case '\u1EF8': baseChar = 'Y'; toneMark = 4; break; // Ỹ
                case '\u1EF4': baseChar = 'Y'; toneMark = 5; break; // Ỵ
            }
        }

        private static string[] GetArrowGlyph(char arrow)
        {
            switch (arrow)
            {
                case '^':
                    return new[]
                    {
                        "..##..",
                        ".####.",
                        "######",
                        "..##..",
                        "..##..",
                        "..##..",
                        "..##.."
                    };
                case '<':
                    return new[]
                    {
                        "..#...",
                        ".##...",
                        "######",
                        "######",
                        ".##...",
                        "..#...",
                        "......"
                    };
                default: // '>'
                    return new[]
                    {
                        "...#..",
                        "...##.",
                        "######",
                        "######",
                        "...##.",
                        "...#..",
                        "......"
                    };
            }
        }

        private static string[] GetBaseGlyph5x7(char c)
        {
            switch (c)
            {
                case 'A': return new[] { ".###.", "#...#", "#...#", "#####", "#...#", "#...#", "#...#" };
                case 'B': return new[] { "####.", "#...#", "#...#", "####.", "#...#", "#...#", "####." };
                case 'C': return new[] { ".####", "#....", "#....", "#....", "#....", "#....", ".####" };
                case 'D':
                case '\u0110': return new[] { "####.", "#...#", "#...#", "#...#", "#...#", "#...#", "####." };
                case 'E': return new[] { "#####", "#....", "#....", "####.", "#....", "#....", "#####" };
                case 'F': return new[] { "#####", "#....", "#....", "####.", "#....", "#....", "#...." };
                case 'G': return new[] { ".####", "#....", "#....", "#..##", "#...#", "#...#", ".###." };
                case 'H': return new[] { "#...#", "#...#", "#...#", "#####", "#...#", "#...#", "#...#" };
                case 'I': return new[] { ".###.", "..#..", "..#..", "..#..", "..#..", "..#..", ".###." };
                case 'J': return new[] { "..###", "...#.", "...#.", "...#.", "#..#.", "#..#.", ".##.." };
                case 'K': return new[] { "#...#", "#..#.", "#.#..", "##...", "#.#..", "#..#.", "#...#" };
                case 'L': return new[] { "#....", "#....", "#....", "#....", "#....", "#....", "#####" };
                case 'M': return new[] { "#...#", "##.##", "#.#.#", "#...#", "#...#", "#...#", "#...#" };
                case 'N': return new[] { "#...#", "##..#", "#.#.#", "#..##", "#...#", "#...#", "#...#" };
                case 'O': return new[] { ".###.", "#...#", "#...#", "#...#", "#...#", "#...#", ".###." };
                case 'P': return new[] { "####.", "#...#", "#...#", "####.", "#....", "#....", "#...." };
                case 'Q': return new[] { ".###.", "#...#", "#...#", "#...#", "#.#.#", "#..#.", ".##.#" };
                case 'R': return new[] { "####.", "#...#", "#...#", "####.", "#.#..", "#..#.", "#...#" };
                case 'S': return new[] { ".####", "#....", "#....", ".###.", "....#", "....#", "####." };
                case 'T': return new[] { "#####", "..#..", "..#..", "..#..", "..#..", "..#..", "..#.." };
                case 'U': return new[] { "#...#", "#...#", "#...#", "#...#", "#...#", "#...#", ".###." };
                case 'V': return new[] { "#...#", "#...#", "#...#", "#...#", "#...#", ".#.#.", "..#.." };
                case 'W': return new[] { "#...#", "#...#", "#...#", "#...#", "#.#.#", "##.##", "#...#" };
                case 'X': return new[] { "#...#", "#...#", ".#.#.", "..#..", ".#.#.", "#...#", "#...#" };
                case 'Y': return new[] { "#...#", "#...#", ".#.#.", "..#..", "..#..", "..#..", "..#.." };
                case 'Z': return new[] { "#####", "....#", "...#.", "..#..", ".#...", "#....", "#####" };
                case '0': return new[] { ".###.", "#..##", "#.#.#", "#.#.#", "##..#", "#...#", ".###." };
                case '1': return new[] { "..#..", ".##..", "..#..", "..#..", "..#..", "..#..", ".###." };
                case '2': return new[] { ".###.", "#...#", "....#", "..##.", ".#...", "#....", "#####" };
                case '3': return new[] { "####.", "....#", "....#", ".###.", "....#", "....#", "####." };
                case '4': return new[] { "#...#", "#...#", "#...#", "#####", "....#", "....#", "....#" };
                case '5': return new[] { "#####", "#....", "####.", "....#", "....#", "#...#", ".###." };
                case '6': return new[] { ".###.", "#....", "####.", "#...#", "#...#", "#...#", ".###." };
                case '7': return new[] { "#####", "....#", "...#.", "..#..", ".#...", ".#...", ".#..." };
                case '8': return new[] { ".###.", "#...#", "#...#", ".###.", "#...#", "#...#", ".###." };
                case '9': return new[] { ".###.", "#...#", "#...#", ".####", "....#", "....#", ".###." };
                case '-': return new[] { ".....", ".....", ".....", "#####", ".....", ".....", "....." };
                case '.': return new[] { ".....", ".....", ".....", ".....", ".....", "..##.", "..##." };
                case ',': return new[] { ".....", ".....", ".....", ".....", "..#..", "..#..", ".#..." };
                case ':': return new[] { ".....", "..#..", "..#..", ".....", "..#..", "..#..", "....." };
                case '/': return new[] { "....#", "...#.", "...#.", "..#..", ".#...", ".#...", "#...." };
                case '|': return new[] { "..#..", "..#..", "..#..", "..#..", "..#..", "..#..", "..#.." };
                case '(': return new[] { "...#.", "..#..", ".#...", ".#...", ".#...", "..#..", "...#." };
                case ')': return new[] { ".#...", "..#..", "...#.", "...#.", "...#.", "..#..", ".#..." };
                case '&': return new[] { ".##..", "#..#.", ".##..", "#.#..", "#..#.", "#..#.", ".##.#" };
                case '!': return new[] { "..#..", "..#..", "..#..", "..#..", "..#..", ".....", "..#.." };
                default:  return new[] { ".....", ".....", ".....", ".....", ".....", ".....", "....." };
            }
        }

        private static string BuildDeterministicSignId(string line1, string line2, bool gantry)
        {
            string combined = (gantry ? "G|" : "R|") + line1 + "|" + line2;
            uint hash = 2166136261u;
            for (int i = 0; i < combined.Length; i++)
            {
                hash ^= combined[i];
                hash *= 16777619u;
            }

            StringBuilder clean = new StringBuilder();
            for (int i = 0; i < line1.Length && clean.Length < 14; i++)
            {
                char ch = char.ToUpperInvariant(line1[i]);
                if ((ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9'))
                {
                    clean.Append(ch);
                }
                else if (ch == ' ' && clean.Length > 0 && clean[clean.Length - 1] != '_')
                {
                    clean.Append('_');
                }
            }

            string prefix = clean.Length > 0 ? clean.ToString().Trim('_') : "HANOI";
            return $"Sign_{(gantry ? "Gantry_" : "")}{prefix}_{hash:X8}";
        }

        // =========================================================================
        // Asset Persistence & Scene Helper Utilities
        // =========================================================================

        private static void WritePngAndConfigureImport(string assetPath, Texture2D tex, TextureWrapMode wrapMode, int maxSize)
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string fullPath = Path.Combine(projectRoot, assetPath);
            string dir = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            File.WriteAllBytes(fullPath, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);

            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            }

            if (importer == null)
            {
                return;
            }

            importer.textureType = TextureImporterType.Default;
            importer.wrapMode = wrapMode;
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.anisoLevel = 4;
            importer.maxTextureSize = maxSize;
            importer.textureCompression = TextureImporterCompression.Compressed;

            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android",
                overridden = true,
                maxTextureSize = maxSize,
                format = TextureImporterFormat.ASTC_6x6,
                compressionQuality = 50
            });

            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "iPhone",
                overridden = true,
                maxTextureSize = maxSize,
                format = TextureImporterFormat.ASTC_6x6,
                compressionQuality = 50
            });

            importer.SaveAndReimport();
        }

        private static Material CreateOrUpdateLitMaterial(
            string assetPath,
            string textureAssetPath,
            Color baseColor,
            float metallic,
            float smoothness,
            Color? emission = null,
            bool useTextureAsEmissionMap = false)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                            ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                            ?? Shader.Find("Standard");

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                mat = new Material(shader) { name = Path.GetFileNameWithoutExtension(assetPath) };
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            if (mat.HasProperty(BaseColorProp)) mat.SetColor(BaseColorProp, baseColor);
            if (mat.HasProperty(ColorProp)) mat.SetColor(ColorProp, baseColor);
            if (mat.HasProperty(MetallicProp)) mat.SetFloat(MetallicProp, metallic);
            if (mat.HasProperty(SmoothnessProp)) mat.SetFloat(SmoothnessProp, smoothness);
            if (mat.HasProperty(GlossinessProp)) mat.SetFloat(GlossinessProp, smoothness);

            Texture2D tex = !string.IsNullOrEmpty(textureAssetPath)
                ? AssetDatabase.LoadAssetAtPath<Texture2D>(textureAssetPath)
                : null;

            if (mat.HasProperty(BaseMapProp)) mat.SetTexture(BaseMapProp, tex);
            if (mat.HasProperty(MainTexProp)) mat.SetTexture(MainTexProp, tex);

            if (emission.HasValue && mat.HasProperty(EmissionColorProp))
            {
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
                mat.SetColor(EmissionColorProp, emission.Value);
                if (mat.HasProperty(EmissionMapProp))
                {
                    mat.SetTexture(EmissionMapProp, useTextureAsEmissionMap ? tex : null);
                }
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                if (mat.HasProperty(EmissionColorProp)) mat.SetColor(EmissionColorProp, Color.black);
                if (mat.HasProperty(EmissionMapProp)) mat.SetTexture(EmissionMapProp, null);
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Mesh SaveOrUpdateMesh(Mesh generated, string assetPath)
        {
            EnsureFolder(MeshesDir);
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (existing != null)
            {
                EditorUtility.CopySerialized(generated, existing);
                EditorUtility.SetDirty(existing);
                UnityEngine.Object.DestroyImmediate(generated);
                return existing;
            }

            AssetDatabase.CreateAsset(generated, assetPath);
            return AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
        }

        private static GameObject CreateMeshObject(
            string name,
            Transform parent,
            Vector3 localPos,
            Quaternion localRot,
            Mesh mesh,
            Material[] sharedMaterials)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            MarkStatic(go);

            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = sharedMaterials;
            return go;
        }

        private static GameObject CreateSignFaceQuad(string name, Transform parent, Vector3 localPos, float width, float height, Material mat)
        {
            // PrimitiveType.Quad faces -Z with UV (0,0) bottom-left & (1,1) top-right.
            // Rotating 180 deg around Y makes it face +Z (parent forward) while remaining 100% upright & non-mirrored!
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = name;
            quad.transform.SetParent(parent, false);
            quad.transform.localPosition = localPos;
            quad.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            quad.transform.localScale = new Vector3(width, height, 1f);
            quad.GetComponent<Renderer>().sharedMaterial = mat;
            DestroyCollider(quad);
            MarkStatic(quad);
            return quad;
        }

        private static GameObject CreateBox(string name, Transform parent, Vector3 localPos, Quaternion localRot, Vector3 scale, Material mat, bool keepCollider)
        {
            return CreatePrimitive(PrimitiveType.Cube, name, parent, localPos, localRot, scale, mat, keepCollider);
        }

        private static GameObject CreatePrimitive(PrimitiveType type, string name, Transform parent, Vector3 localPos, Quaternion localRot, Vector3 scale, Material mat, bool keepCollider)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;

            if (!keepCollider)
            {
                DestroyCollider(go);
            }

            MarkStatic(go);
            return go;
        }

        private static void DestroyCollider(GameObject go)
        {
            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                UnityEngine.Object.DestroyImmediate(col);
            }
        }

        private static void MarkStatic(GameObject go)
        {
            GameObjectUtility.SetStaticEditorFlags(go, LandmarkStaticFlags);
        }

        private static void EnsureFolder(string assetFolderPath)
        {
            if (AssetDatabase.IsValidFolder(assetFolderPath))
            {
                return;
            }

            string[] parts = assetFolderPath.Split('/');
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

        // =========================================================================
        // Compact Procedural Multi-Submesh MeshBuilder
        // =========================================================================

        private class MeshBuilder
        {
            private readonly List<Vector3> _verts = new List<Vector3>(1024);
            private readonly List<Vector3> _normals = new List<Vector3>(1024);
            private readonly List<Vector2> _uvs = new List<Vector2>(1024);
            private readonly List<int>[] _submeshes;

            public MeshBuilder(int submeshCount)
            {
                _submeshes = new List<int>[submeshCount];
                for (int i = 0; i < submeshCount; i++)
                {
                    _submeshes[i] = new List<int>(512);
                }
            }

            public void AddQuad(int submesh, Vector3 bl, Vector3 br, Vector3 tr, Vector3 tl, Vector2 uvBl, Vector2 uvBr, Vector2 uvTr, Vector2 uvTl)
            {
                Vector3 n = Vector3.Cross(tl - bl, br - bl).normalized;
                if (n.sqrMagnitude < 0.0001f) n = Vector3.up;

                int i = _verts.Count;
                _verts.Add(bl); _verts.Add(br); _verts.Add(tr); _verts.Add(tl);
                _normals.Add(n); _normals.Add(n); _normals.Add(n); _normals.Add(n);
                _uvs.Add(uvBl); _uvs.Add(uvBr); _uvs.Add(uvTr); _uvs.Add(uvTl);

                List<int> tris = _submeshes[submesh];
                tris.Add(i); tris.Add(i + 3); tris.Add(i + 2);
                tris.Add(i); tris.Add(i + 2); tris.Add(i + 1);
            }

            public void AddBoxTiled(int submesh, Vector3 center, Vector3 size, float uMetersPerTile, float vMetersPerTile)
            {
                Vector3 h = size * 0.5f;
                Vector3 p000 = center + new Vector3(-h.x, -h.y, -h.z);
                Vector3 p100 = center + new Vector3( h.x, -h.y, -h.z);
                Vector3 p110 = center + new Vector3( h.x,  h.y, -h.z);
                Vector3 p010 = center + new Vector3(-h.x,  h.y, -h.z);
                Vector3 p001 = center + new Vector3(-h.x, -h.y,  h.z);
                Vector3 p101 = center + new Vector3( h.x, -h.y,  h.z);
                Vector3 p111 = center + new Vector3( h.x,  h.y,  h.z);
                Vector3 p011 = center + new Vector3(-h.x,  h.y,  h.z);

                float ux = size.x / Mathf.Max(0.1f, uMetersPerTile);
                float uz = size.z / Mathf.Max(0.1f, uMetersPerTile);
                float vy = size.y / Mathf.Max(0.1f, vMetersPerTile);

                // -Z & +Z faces
                AddQuad(submesh, p000, p100, p110, p010, new Vector2(0, 0), new Vector2(ux, 0), new Vector2(ux, vy), new Vector2(0, vy));
                AddQuad(submesh, p101, p001, p011, p111, new Vector2(0, 0), new Vector2(ux, 0), new Vector2(ux, vy), new Vector2(0, vy));
                // -X & +X faces
                AddQuad(submesh, p001, p000, p010, p011, new Vector2(0, 0), new Vector2(uz, 0), new Vector2(uz, vy), new Vector2(0, vy));
                AddQuad(submesh, p100, p101, p111, p110, new Vector2(0, 0), new Vector2(uz, 0), new Vector2(uz, vy), new Vector2(0, vy));
                // +Y & -Y faces
                AddQuad(submesh, p010, p110, p111, p011, new Vector2(0, 0), new Vector2(ux, 0), new Vector2(ux, uz), new Vector2(0, uz));
                AddQuad(submesh, p001, p101, p100, p000, new Vector2(0, 0), new Vector2(ux, 0), new Vector2(ux, uz), new Vector2(0, uz));
            }

            public void AddOrientedBox(int submesh, Vector3 center, Vector3 size, Quaternion rot)
            {
                Vector3 h = size * 0.5f;
                Vector3 T(float x, float y, float z) => center + rot * new Vector3(x, y, z);

                Vector3 p000 = T(-h.x, -h.y, -h.z);
                Vector3 p100 = T( h.x, -h.y, -h.z);
                Vector3 p110 = T( h.x,  h.y, -h.z);
                Vector3 p010 = T(-h.x,  h.y, -h.z);
                Vector3 p001 = T(-h.x, -h.y,  h.z);
                Vector3 p101 = T( h.x, -h.y,  h.z);
                Vector3 p111 = T( h.x,  h.y,  h.z);
                Vector3 p011 = T(-h.x,  h.y,  h.z);

                Vector2 z = Vector2.zero, rx = Vector2.right, ry = Vector2.up, o = Vector2.one;
                AddQuad(submesh, p000, p100, p110, p010, z, rx, o, ry);
                AddQuad(submesh, p101, p001, p011, p111, z, rx, o, ry);
                AddQuad(submesh, p001, p000, p010, p011, z, rx, o, ry);
                AddQuad(submesh, p100, p101, p111, p110, z, rx, o, ry);
                AddQuad(submesh, p010, p110, p111, p011, z, rx, o, ry);
                AddQuad(submesh, p001, p101, p100, p000, z, rx, o, ry);
            }

            public Mesh ToMesh(string meshName)
            {
                Mesh mesh = new Mesh
                {
                    name = meshName,
                    indexFormat = _verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16
                };

                mesh.SetVertices(_verts);
                mesh.SetNormals(_normals);
                mesh.SetUVs(0, _uvs);
                mesh.subMeshCount = _submeshes.Length;
                for (int i = 0; i < _submeshes.Length; i++)
                {
                    mesh.SetTriangles(_submeshes[i], i, true);
                }

                mesh.RecalculateBounds();
                mesh.Optimize();
                return mesh;
            }
        }
    }
}
