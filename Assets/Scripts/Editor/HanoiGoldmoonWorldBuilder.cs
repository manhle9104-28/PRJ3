using System.Collections.Generic;
using System.IO;
using System.Reflection;
using PRJ3.Input;
using PRJ3.Networking;
using PRJ3.Player;
using PRJ3.Scooter;
using PRJ3.Simulator;
using PRJ3.UI;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PRJ3.Editor
{
    /// <summary>
    /// Builds the complete Google Maps-faithful West Hanoi Goldmoon Media DOOH LED Sales &amp; Life Simulator world
    /// in Assets/Scenes/SampleScene.unity (+Z = North, +X = East, ~1:8.5 scale, ~780m commute):
    /// Làng Phú Đô -&gt; Đường Lê Quang Đạo (Sân Mỹ Đình) -&gt; Phố Đình Thôn -&gt; Ngã tư Phạm Hùng (Keangnam Landmark 72)
    /// -&gt; Đường Phạm Hùng / Bến xe Mỹ Đình under Đường Vành Đai 3 trên cao -&gt; Cầu vượt Mai Dịch
    /// -&gt; Đường Phạm Văn Đồng -&gt; Đường Hoàng Quốc Việt -&gt; Cao ốc 789 (147 HQV, Tầng 18 Goldmoon Media).
    /// Preserves 3-player NGO co-op, 3 minimalist scooters, and PF_Tower789_Shell.prefab.
    /// </summary>
    public static class HanoiGoldmoonWorldBuilder
    {
        private const string PrefabsDir = "Assets/Prefabs";
        private const string ScooterMaterialsDir = "Assets/Materials/Scooter";
        private const string WorldMaterialsDir = "Assets/Materials/HanoiWorld";
        private const string ScenePath = "Assets/Scenes/SampleScene.unity";
        private const string VolumeProfilePath = "Assets/Settings/SampleSceneProfile.asset";

        private const string PlayerPrefabPath = PrefabsDir + "/NetworkPlayer.prefab";
        private const string ScooterPrefabPath = PrefabsDir + "/MinimalistScooter.prefab";
        private const string NetworkPrefabsListPath = PrefabsDir + "/DefaultNetworkPrefabs.asset";
        private const string Tower789PrefabPath = "Assets/Buildings/Tower789/Prefabs/PF_Tower789_Shell.prefab";

        // West Hanoi Master Coordinate Constants (+Z = North, +X = East)
        private static readonly Vector3 PhuDoHomePos = new Vector3(-242f, 0f, -182f);
        private static readonly Vector3 CongLangPhuDoPos = new Vector3(-150f, 0f, -96f);
        private static readonly Vector3 PhuDoGymPos = new Vector3(-127.0f, 0f, -116.0f);
        private static readonly Vector3 GasStationPos = new Vector3(-131f, 0f, -56f);
        private static readonly Vector3 MyDinhStadiumPos = new Vector3(-215f, 0f, 15f);
        private static readonly Vector3 DinhThonWorkplacePos = new Vector3(-65f, 0f, -2f);
        private static readonly Vector3 Landmark72Pos = new Vector3(48f, 0f, -34f);
        private static readonly Vector3 MyDinhBusPos = new Vector3(-42f, 0f, 118f);
        private static readonly Vector3 ClientCafePos = new Vector3(62f, 0f, 78f);
        private static readonly Vector3 Tower789Pos = new Vector3(135f, 0f, 332f);
        private static readonly Vector3 Tower789BasementPos = new Vector3(135f, -4.2f, 336f);
        private static readonly Vector3 PhoShop789Pos = new Vector3(98f, 0f, 350f);
        private static readonly Vector3 ConvenienceStore789Pos = new Vector3(170f, 0f, 350f);
        private static readonly Vector3 Floor18OfficePos = new Vector3(330f, 64f, 332f);
        private const float HomeFloor4Y = 10.8f;

        // Tower 789 Basement B1 ramp cutout bounds in world XZ (clear of PF_Tower789_Shell X>=115 & Pho789 X<=104.5)
        private const float RampCenterX = 112.0f;
        private const float RampCutoutMinX = 108.8f;
        private const float RampCutoutMaxX = 115.2f;
        private const float RampCutoutMinZ = 335.5f;
        private const float RampCutoutMaxZ = 354.5f;

        private const float PhamHungX = 0f;
        private const float MeTriZ = -15f;
        private const float CafeFeederZ = 78f;
        private const float MaiDichZ = 245f;
        private const float HoangQuocVietZ = 365f;

        private static readonly int BaseColorProp = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorProp = Shader.PropertyToID("_Color");
        private static readonly int MetallicProp = Shader.PropertyToID("_Metallic");
        private static readonly int SmoothnessProp = Shader.PropertyToID("_Smoothness");
        private static readonly int GlossinessProp = Shader.PropertyToID("_Glossiness");
        private static readonly int EmissionColorProp = Shader.PropertyToID("_EmissionColor");
        private static readonly int SurfaceProp = Shader.PropertyToID("_Surface");
        private static readonly int BlendProp = Shader.PropertyToID("_Blend");
        private static readonly int SrcBlendProp = Shader.PropertyToID("_SrcBlend");
        private static readonly int DstBlendProp = Shader.PropertyToID("_DstBlend");
        private static readonly int ZWriteProp = Shader.PropertyToID("_ZWrite");

        private class WorldPalette
        {
            public Material GroundPlaza;
            public Material GrassLawn;
            public Material RoadAsphalt;
            public Material LaneDashWhite;
            public Material SidewalkStone;
            public Material MedianCurb;
            public Material MarbleFloor;
            public Material WoodFloorWarm;
            public Material WoodOak;
            public Material WoodDark;
            public Material WallCream;
            public Material WallPlasterWarm;
            public Material WallOfficeLight;
            public Material WallGoldmoonNavy;
            public Material GoldAccent;
            public Material GoldGlow;
            public Material RoofTerracotta;
            public Material DarkSteel;
            public Material ChromeMetal;
            public Material GlassClear;
            public Material GlassTintBlue;
            public Material FabricCream;
            public Material FabricCoral;
            public Material FabricMint;
            public Material FabricSky;
            public Material FabricOchre;
            public Material TileBath;
            public Material StoveDark;
            public Material SausageBrown;
            public Material ScannerGlow;
            public Material LaptopScreenGlow;
            public Material TreeTrunk;
            public Material FoliageA;
            public Material FoliageB;
            public Material NpcSkin;
            public Material NpcHair;
            public Material NpcBlazerNavy;
            public Material NpcUniformCoral;
            public Material LedFrameDark;
            public Material LedScreenBaseGold;
            public Material LedScreenBaseCyan;
            public Material LedScreenBaseCrimson;
            public Material LedScreenBaseEmerald;
            public Material WoodSlatWarm;
            public Material CeramicWhite;
            public Material WaterBottleBlue;
            public Material WaterHotRed;
            public Material WaterColdBlue;
            public Material BacksplashTile;
            public Material FridgeSilver;
            public Material CurtainSheer;
            public Material ArtCanvasGold;
            public Material ArtCanvasTeal;
            public Material RugWarm;
            public Material BrassGlow;
            public Material CeilingPanelGlow;
            public Material CoffeeDark;
            public Material MirrorGlass;
            public Material ScreenDoohShowcase;
            public Material PetrolimexBlue;
            public Material PetrolimexOrange;
            public Material HazardYellow;
            public Material PhoRed;
            public Material ShopAmber;
            public Material GarageConcrete;
            public Material GarageFloorDark;
            public Material PhoBrothGold;
            public Material SteamWhite;
            public Material AcUnitWhite;
            public Material PetrolimexOrangeGlow;
            public Material PhoLanternGlow;
            public Material GymRubberFloor;
            public Material GymMatHeavy;
            public Material GymWallSlate;
            public Material GymFacadeDark;
            public Material GymAccentLime;
            public Material GymAccentCyan;
            public Material GymTealStripe;
            public Material GymBenchRed;
            public Material GymFoamBlue;
        }

        [MenuItem("PRJ3/Build Hanoi Goldmoon Simulator World")]
        public static void BuildMenuItem()
        {
            string summary = BuildAndSaveWorld();
            Debug.Log("[HanoiGoldmoonWorldBuilder] " + summary);
        }

        public static string BuildAndSaveWorld()
        {
            EnsureFolder(PrefabsDir);
            EnsureFolder("Assets/Materials");
            EnsureFolder(ScooterMaterialsDir);
            EnsureFolder(WorldMaterialsDir);
            EnsureFolder("Assets/Scenes");
            EnsureFolder("Assets/Settings");

            GameObject playerPrefab = BuildNetworkPlayerPrefab();
            GameObject scooterPrefab = BuildMinimalistScooterPrefab();
            NetworkPrefabsList prefabsList = BuildNetworkPrefabsList(playerPrefab, scooterPrefab);
            WorldPalette pal = CreateWorldPalette();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            BuildLightingAndEnvironment();

            GameObject worldRoot = new GameObject("HanoiGoldmoonWorld");

            // 1. 840x840 West Hanoi Ground & Road Network (split around Tower 789 B1 ramp opening, zero z-fighting)
            BuildGroundAndRoads(worldRoot.transform, pal);

            // 2. Authentic West Hanoi Landmarks, Viaduct, Streetscape & Blue Highway/Street Signs (+ simplified Làng Phú Đô)
            BuildWestHanoiLandmarksAndSigns(worldRoot.transform);

            // 3. Zone 1 — Nhà trọ 4 tầng Phú Đô deep inside Ngõ 147 at (-242, 0, -182)
            BuildHomeApartment(
                worldRoot.transform,
                pal,
                out Transform homeKitchenPt,
                out Transform homeDiningPt,
                out Transform homeDoorPt,
                out Transform homeFloor4LobbySpawn,
                out Transform homeFloor1LobbySpawn);

            // 3A. Deep Winding Ngõ 147 Phú Đô -> Phố Phú Đô & Mini Chợ Phú Đô Village Streetscape
            BuildNgo147AndPhoPhuDoVillage(worldRoot.transform, pal);

            // 3A-2. Spacious Phú Đô Fitness & Gym Commercial Center at (-127, 0, -116) on East frontage of Phố Phú Đô Leg 4
            BuildPhuDoFitnessGym(worldRoot.transform, pal);

            // 3B. Cây xăng Petrolimex Lê Quang Đạo at (-131, 0, -56)
            BuildPetrolimexGasStation(worldRoot.transform, pal);

            // 4. Zone 3 — Phố Đình Thôn Workplace & Curbside Drop-off Bay
            BuildDinhThonWorkplace(worldRoot.transform, pal, out Transform dinhThonWaitPt);

            // 5. Zone 5 — Cao ốc 789 (147 HQV) + Walk-in Sảnh Lễ Tân Tầng 1 + Hầm gửi xe B1 + Ramp
            BuildTower789AndGroundLobby(
                worldRoot.transform,
                pal,
                out Transform groundLobbySpawn,
                out Transform tower789BasementSpawn);

            // 5B. Quán Phở Bò 789 (98, 0, 350) & Cửa hàng Tạp hóa 789 (170, 0, 350) right below Tower 789
            BuildPhoShop789(worldRoot.transform, pal);
            BuildConvenienceStore789(worldRoot.transform, pal);

            // 6. Goldmoon Media Floor 18 Panoramic Glass Office at (+330, 64, +332)
            BuildFloor18GoldmoonOffice(worldRoot.transform, pal, out Transform floor18LobbySpawn);

            // 7. Zone 6 — Quán Café Gặp Khách Hàng on Dương Đình Nghệ feeder (+62, 0, +78)
            BuildClientMeetingCafe(worldRoot.transform, pal);

            // 8. Zone 7 — 4 Glowing Goldmoon DOOH LED Billboards across West Hanoi
            BuildFourLedBillboards(worldRoot.transform, pal);

            // 8B. Atmospheric Hanoi Streetlamps & Lush Urban Greenery along Lê Quang Đạo, Phú Đô & Tower 789 Forecourt
            BuildStreetlampsAndGreenery(worldRoot.transform, pal);

            // 9. Linh Companion NPC wired to all 4 daily anchors (Floor 4 Home + Đình Thôn)
            BuildLinhCompanion(worldRoot.transform, homeKitchenPt, homeDiningPt, homeDoorPt, dinhThonWaitPt);

            // 10. NetworkManager, CoopSessionManager, CoopSpawnPoints (slot 0 Floor 4 Phú Đô, slots 1-2 outside Floor 1)
            BuildNetworkManager(playerPrefab, prefabsList);

            // 11. GameSystems (+ Police, Weather/DayNight, PhoneOverlayUI, ShopAndServiceModalsUI, Traffic)
            BuildGameSystems();

            // 12. 3 Tinted Minimalist Scooters parked outside Phú Đô Floor 1 facing +Z
            BuildSceneScooters(scooterPrefab);

            // 13. Cinematic Opening Main Camera framing Phú Đô 4F, Sân Mỹ Đình, Cây xăng Lê Quang Đạo & Landmark 72/789 skyline
            BuildFallbackCamera();

            // Register all 3 multi-elevator pairs immediately (InteractableStation.OnEnable also self-registers at runtime)
            Floor18TeleportRegistry.RegisterAnchors(groundLobbySpawn, floor18LobbySpawn);
            MultiElevatorRegistry.RegisterHomeAnchors(homeFloor4LobbySpawn, homeFloor1LobbySpawn);
            MultiElevatorRegistry.RegisterTower789BasementAnchors(tower789BasementSpawn, groundLobbySpawn);

            EditorSceneManager.MarkSceneDirty(scene);
            EnsureSceneInBuildSettings(ScenePath);
            bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();

            // Re-open saved scene and invoke NetworkObject.OnValidate() so all 3 scene scooters get unique GlobalObjectIdHash!
            if (saved)
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                MethodInfo onValidate = typeof(NetworkObject).GetMethod("OnValidate", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                NetworkObject[] sceneNetObjs = Object.FindObjectsByType<NetworkObject>(FindObjectsInactive.Include);
                for (int i = 0; i < sceneNetObjs.Length; i++)
                {
                    if (sceneNetObjs[i] != null && onValidate != null)
                    {
                        onValidate.Invoke(sceneNetObjs[i], null);
                        EditorUtility.SetDirty(sceneNetObjs[i]);
                    }
                }

                EditorSceneManager.MarkSceneDirty(scene);
                saved = EditorSceneManager.SaveScene(scene, ScenePath);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            int stationCount = Object.FindObjectsByType<InteractableStation>(FindObjectsInactive.Include).Length;
            int scooterCount = Object.FindObjectsByType<NetworkScooter>(FindObjectsInactive.Include).Length;

            return saved
                ? $"Built West Hanoi Goldmoon Simulator World in {ScenePath} | Stations: {stationCount} | Scooters: {scooterCount} | Home4F: (-242,10.8,-182) | PhuDoGym: {PhuDoGymPos} | CongLang: {CongLangPhuDoPos} | Gas: {GasStationPos} | B1: {Tower789BasementPos} | Pho789: {PhoShop789Pos} | Shop789: {ConvenienceStore789Pos} | Floor18: {Floor18OfficePos}."
                : $"WARNING: World built, but failed to save {ScenePath}.";
        }

        // ------------------------------------------------------------------
        // Prefabs & NetworkPrefabsList
        // ------------------------------------------------------------------

        private static GameObject BuildNetworkPlayerPrefab()
        {
            GameObject temp = new GameObject("NetworkPlayer");
            try
            {
                temp.AddComponent<NetworkObject>();

                CharacterController cc = temp.AddComponent<CharacterController>();
                cc.height = 1.72f;
                cc.radius = 0.28f;
                cc.center = new Vector3(0f, 0.86f, 0f);
                cc.stepOffset = 0.35f;
                cc.slopeLimit = 45f;
                cc.skinWidth = 0.04f;

                NetworkTransform nt = temp.AddComponent<NetworkTransform>();
                nt.AuthorityMode = NetworkTransform.AuthorityModes.Owner;

                temp.AddComponent<NetworkPlayerController>();

                return PrefabUtility.SaveAsPrefabAsset(temp, PlayerPrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(temp);
            }
        }

        private static GameObject BuildMinimalistScooterPrefab()
        {
            GameObject temp = new GameObject("MinimalistScooter");
            try
            {
                temp.AddComponent<NetworkObject>();

                NetworkTransform nt = temp.AddComponent<NetworkTransform>();
                nt.AuthorityMode = NetworkTransform.AuthorityModes.Server;

                NetworkScooter scooter = temp.AddComponent<NetworkScooter>();
                ScooterRigRefs rig = ScooterVisualBuilder.BuildMinimalistScooter(temp.transform, new Color(0.95f, 0.95f, 0.93f, 1f));

                PersistMaterialsOnHierarchy(temp, ScooterMaterialsDir);

                SerializedObject so = new SerializedObject(scooter);
                SerializedProperty colorProp = so.FindProperty("bodyColor");
                if (colorProp != null)
                {
                    colorProp.colorValue = new Color(0.95f, 0.95f, 0.93f, 1f);
                }
                so.ApplyModifiedPropertiesWithoutUndo();

                if (rig != null)
                {
                    EditorUtility.SetDirty(rig);
                }

                return PrefabUtility.SaveAsPrefabAsset(temp, ScooterPrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(temp);
            }
        }

        private static NetworkPrefabsList BuildNetworkPrefabsList(GameObject playerPrefab, GameObject scooterPrefab)
        {
            NetworkPrefabsList list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(NetworkPrefabsListPath);
            if (list == null)
            {
                list = ScriptableObject.CreateInstance<NetworkPrefabsList>();
                AssetDatabase.CreateAsset(list, NetworkPrefabsListPath);
            }

            List<NetworkPrefab> existing = new List<NetworkPrefab>(list.PrefabList);
            for (int i = 0; i < existing.Count; i++)
            {
                list.Remove(existing[i]);
            }

            if (playerPrefab != null)
            {
                list.Add(new NetworkPrefab { Prefab = playerPrefab });
            }

            if (scooterPrefab != null)
            {
                list.Add(new NetworkPrefab { Prefab = scooterPrefab });
            }

            EditorUtility.SetDirty(list);
            AssetDatabase.SaveAssets();
            return list;
        }

        // ------------------------------------------------------------------
        // Lighting, Skybox & Global Volume
        // ------------------------------------------------------------------

        private static void BuildLightingAndEnvironment()
        {
            Shader skyShader = Shader.Find("Skybox/Procedural");
            if (skyShader != null)
            {
                string skyPath = WorldMaterialsDir + "/HanoiDaySky.mat";
                Material skyMat = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
                if (skyMat == null)
                {
                    skyMat = new Material(skyShader);
                    AssetDatabase.CreateAsset(skyMat, skyPath);
                }
                else
                {
                    skyMat.shader = skyShader;
                }

                if (skyMat.HasProperty("_SunSize")) skyMat.SetFloat("_SunSize", 0.042f);
                if (skyMat.HasProperty("_AtmosphereThickness")) skyMat.SetFloat("_AtmosphereThickness", 0.80f);
                if (skyMat.HasProperty("_SkyTint")) skyMat.SetColor("_SkyTint", new Color(0.48f, 0.73f, 0.97f, 1f));
                if (skyMat.HasProperty("_GroundColor")) skyMat.SetColor("_GroundColor", new Color(0.84f, 0.81f, 0.76f, 1f));
                if (skyMat.HasProperty("_Exposure")) skyMat.SetFloat("_Exposure", 1.16f);
                EditorUtility.SetDirty(skyMat);
                RenderSettings.skybox = skyMat;
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.78f, 0.88f, 0.99f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.90f, 0.86f, 0.80f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.56f, 0.54f, 0.50f, 1f);

            // Soft Hanoi skyline haze tuned for 840m West Hanoi visibility
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.84f, 0.90f, 0.97f, 1f);
            RenderSettings.fogStartDistance = 260f;
            RenderSettings.fogEndDistance = 740f;

            // Warm sunlit Hanoi directional sun angled to illuminate West/South/North facades & skyline depth cleanly
            GameObject lightGo = new GameObject("Directional Light");
            Light sun = lightGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.96f, 0.88f, 1f);
            sun.intensity = 1.22f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.58f;
            lightGo.transform.rotation = Quaternion.Euler(42f, -38f, 0f);
            RenderSettings.sun = sun;

            // URP Global Volume: ACES Tonemapping + soft Bloom + subtle Vignette + vibrant Color Adjustments
            GameObject volumeGo = new GameObject("Global Volume");
            Volume volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 0f;

            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, VolumeProfilePath);
            }

            if (!profile.TryGet(out Tonemapping tonemapping))
            {
                tonemapping = profile.Add<Tonemapping>(true);
            }
            tonemapping.active = true;
            tonemapping.mode.overrideState = true;
            tonemapping.mode.value = TonemappingMode.ACES;

            if (!profile.TryGet(out Bloom bloom))
            {
                bloom = profile.Add<Bloom>(true);
            }
            bloom.active = true;
            bloom.threshold.overrideState = true;
            bloom.threshold.value = 0.96f;
            bloom.intensity.overrideState = true;
            bloom.intensity.value = 0.32f;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = 0.62f;

            if (!profile.TryGet(out Vignette vignette))
            {
                vignette = profile.Add<Vignette>(true);
            }
            vignette.active = true;
            vignette.color.overrideState = true;
            vignette.color.value = new Color(0.05f, 0.07f, 0.12f, 1f);
            vignette.intensity.overrideState = true;
            vignette.intensity.value = 0.14f;
            vignette.smoothness.overrideState = true;
            vignette.smoothness.value = 0.38f;

            if (!profile.TryGet(out ColorAdjustments colorAdj))
            {
                colorAdj = profile.Add<ColorAdjustments>(true);
            }
            colorAdj.active = true;
            colorAdj.postExposure.overrideState = true;
            colorAdj.postExposure.value = 0.08f;
            colorAdj.contrast.overrideState = true;
            colorAdj.contrast.value = 8f;
            colorAdj.saturation.overrideState = true;
            colorAdj.saturation.value = 12f;

            EditorUtility.SetDirty(profile);
            volume.sharedProfile = profile;
        }

        // ------------------------------------------------------------------
        // 1. 840m x 840m Ground & Google Maps-Faithful West Hanoi Road Network
        // ------------------------------------------------------------------

        private static void BuildGroundAndRoads(Transform parent, WorldPalette pal)
        {
            GameObject groundRoot = new GameObject("GroundAndRoads");
            groundRoot.transform.SetParent(parent, false);

            // 840m x 840m ground terrain covering X in [-420,+420], Z in [-300,+540]
            // Split cleanly into 4 airtight non-overlapping BoxCollider tiles around the Tower 789 Basement B1
            // ramp opening (X in [108.8, 115.2], Z in [335.5, 354.5]) so scooters physically drive down into B1
            // with ZERO invisible ground plane obstruction!
            const float worldMinX = -420f;
            const float worldMaxX = 420f;
            const float worldMinZ = -300f;
            const float worldMaxZ = 540f;
            const float fullZ = worldMaxZ - worldMinZ;
            const float worldMidZ = (worldMinZ + worldMaxZ) * 0.5f;

            float westW = RampCutoutMinX - worldMinX;
            CreateBox("GroundBase_West", groundRoot.transform,
                new Vector3(worldMinX + westW * 0.5f, -0.25f, worldMidZ), Quaternion.identity,
                new Vector3(westW, 0.5f, fullZ), pal.GroundPlaza, true);

            float eastW = worldMaxX - RampCutoutMaxX;
            CreateBox("GroundBase_East", groundRoot.transform,
                new Vector3(RampCutoutMaxX + eastW * 0.5f, -0.25f, worldMidZ), Quaternion.identity,
                new Vector3(eastW, 0.5f, fullZ), pal.GroundPlaza, true);

            float stripW = RampCutoutMaxX - RampCutoutMinX;
            float stripMidX = (RampCutoutMinX + RampCutoutMaxX) * 0.5f;
            float southLen = RampCutoutMinZ - worldMinZ;
            CreateBox("GroundBase_SouthStrip", groundRoot.transform,
                new Vector3(stripMidX, -0.25f, worldMinZ + southLen * 0.5f), Quaternion.identity,
                new Vector3(stripW, 0.5f, southLen), pal.GroundPlaza, true);

            float northLen = worldMaxZ - RampCutoutMaxZ;
            CreateBox("GroundBase_NorthStrip", groundRoot.transform,
                new Vector3(stripMidX, -0.25f, RampCutoutMaxZ + northLen * 0.5f), Quaternion.identity,
                new Vector3(stripW, 0.5f, northLen), pal.GroundPlaza, true);

            // Soft urban green park lawn patches bordering West Hanoi corridors (top at Y = 0.008, visual-only)
            CreateBox("Lawn_MyDinhStadiumPark", groundRoot.transform, new Vector3(-220f, 0.004f, 15f), Quaternion.identity, new Vector3(110f, 0.008f, 130f), pal.GrassLawn, false);
            CreateBox("Lawn_PhuDoWestGreen", groundRoot.transform, new Vector3(-248f, 0.004f, -112f), Quaternion.identity, new Vector3(56f, 0.008f, 68f), pal.GrassLawn, false);
            CreateBox("Lawn_MeTriSouthBelt", groundRoot.transform, new Vector3(-72f, 0.004f, -80f), Quaternion.identity, new Vector3(78f, 0.008f, 68f), pal.GrassLawn, false);
            CreateBox("Lawn_MyDinhMidPark", groundRoot.transform, new Vector3(-96f, 0.004f, 52f), Quaternion.identity, new Vector3(68f, 0.008f, 76f), pal.GrassLawn, false);
            CreateBox("Lawn_CauGiayParkWest", groundRoot.transform, new Vector3(-92f, 0.004f, 185f), Quaternion.identity, new Vector3(64f, 0.008f, 62f), pal.GrassLawn, false);
            CreateBox("Lawn_DuongDinhNghePark", groundRoot.transform, new Vector3(118f, 0.004f, 118f), Quaternion.identity, new Vector3(64f, 0.008f, 76f), pal.GrassLawn, false);
            CreateBox("Lawn_NghiaDoParkHQV", groundRoot.transform, new Vector3(120f, 0.004f, 412f), Quaternion.identity, new Vector3(140f, 0.008f, 38f), pal.GrassLawn, false);

            GameObject roads = new GameObject("RoadNetwork");
            roads.transform.SetParent(groundRoot.transform, false);

            // Elevation layering for ZERO z-fighting:
            //   Ground top          = 0.000
            //   N-S road asphalt    = top 0.025 (y=0.015, h=0.020)
            //   E-W road asphalt    = top 0.021 (y=0.011, h=0.020)
            //   Aprons / forecourts = top 0.029 (y=0.019, h=0.020)
            //   Lane dashes/stripes = top 0.045 (y=0.042, h=0.006)
            //   Sidewalks / medians = top 0.140 (y=0.070, h=0.140, visual-only)

            // ---- Road 1A: Deep Winding Ngõ 147 Phú Đô -> Phố Phú Đô -> Cổng Làng Phú Đô -> Đường Lê Quang Đạo ----
            // Leg 1 (Ngõ 147 heading East): (-250, -168) -> (-198.5, -168), width 6.4m (E-W top 0.021)
            CreateBox("Road_Ngo147_Leg1_EW", roads.transform, new Vector3(-224.25f, 0.011f, -168.0f), Quaternion.identity, new Vector3(51.5f, 0.020f, 6.4f), pal.RoadAsphalt, false);
            // Leg 2 (Ngõ 147 turning North): (-202, -171.3) -> (-202, -131.5), width 6.4m (N-S top 0.025)
            CreateBox("Road_Ngo147_Leg2_NS", roads.transform, new Vector3(-202.0f, 0.015f, -151.4f), Quaternion.identity, new Vector3(6.4f, 0.020f, 39.8f), pal.RoadAsphalt, false);
            // Leg 3 (Phố Phú Đô heading East past Mini Chợ Phú Đô): (-205.3, -135) -> (-144.5, -135), width 7.6m (E-W top 0.021)
            CreateBox("Road_PhoPhuDo_Leg3_EW", roads.transform, new Vector3(-174.9f, 0.011f, -135.0f), Quaternion.identity, new Vector3(60.8f, 0.020f, 7.6f), pal.RoadAsphalt, false);
            // Leg 4 (Phố Phú Đô heading North under Cổng Làng Phú Đô at Z=-96 to Lê Quang Đạo at Z=-58): width 10.4m (N-S top 0.025)
            CreateBox("Road_NgoPhuDo", roads.transform, new Vector3(-150f, 0.015f, -98.4f), Quaternion.identity, new Vector3(10.4f, 0.020f, 80.8f), pal.RoadAsphalt, false);
            // Đường Lê Quang Đạo: wide boulevard from Z = -58 to Z = +92 passing Sân Mỹ Đình on the left (width 17m)
            CreateBox("Road_LeQuangDao", roads.transform, new Vector3(-150f, 0.015f, 17f), Quaternion.identity, new Vector3(17f, 0.020f, 150f), pal.RoadAsphalt, false);

            // ---- Road 1B: Đường Mễ Trì / Phố Đình Thôn / Dương Đình Nghệ (E-W at Z = -15) ----
            // Width 17m (Z in [-23.5, -6.5], curb edge at Z=-6.5!) spanning X = -158.5 to +92.5
            CreateBox("Road_MeTri_DinhThon_DuongDinhNghe", roads.transform, new Vector3(-33f, 0.011f, MeTriZ), Quaternion.identity, new Vector3(251f, 0.020f, 17f), pal.RoadAsphalt, false);

            // ---- Road 2: Trục Phạm Hùng & Phạm Văn Đồng (Dual Carriageway along X = 0, Z = -85..+415) ----
            // Southbound carriageway centered X = -10.5 (width 9.5m -> X in [-15.25, -5.75])
            CreateBox("Road_PhamHung_PVD_Southbound", roads.transform, new Vector3(-10.5f, 0.015f, 165f), Quaternion.identity, new Vector3(9.5f, 0.020f, 500f), pal.RoadAsphalt, false);
            // Northbound carriageway centered X = +10.5 (width 9.5m -> X in [+5.75, +15.25])
            CreateBox("Road_PhamHung_PVD_Northbound", roads.transform, new Vector3(10.5f, 0.015f, 165f), Quaternion.identity, new Vector3(9.5f, 0.020f, 500f), pal.RoadAsphalt, false);
            // Smooth continuous asphalt floor beneath center median & intersections (X in [-5.8, +5.8], top 0.023)
            CreateBox("Road_PhamHung_CenterApron", roads.transform, new Vector3(0f, 0.013f, 165f), Quaternion.identity, new Vector3(11.6f, 0.020f, 500f), pal.RoadAsphalt, false);

            // ---- Cross-Avenue at Cầu vượt Mai Dịch (Z = +245): Hồ Tùng Mậu (West) <-> Xuân Thủy (East) ----
            // Width 18m (Z in [236, 254]), X from -115 to +125
            CreateBox("Road_HoTungMau_XuanThuy", roads.transform, new Vector3(5f, 0.011f, MaiDichZ), Quaternion.identity, new Vector3(240f, 0.020f, 18f), pal.RoadAsphalt, false);

            // ---- Dương Đình Nghệ / Client Café Feeder Loop (East of Phạm Hùng) ----
            // E-W road at Z = +78 connecting Phạm Hùng (X=+10) to Client Café & East feeder (X=+92), width 11m
            CreateBox("Road_ClientCafe_EW", roads.transform, new Vector3(48f, 0.011f, CafeFeederZ), Quaternion.identity, new Vector3(88f, 0.020f, 11f), pal.RoadAsphalt, false);
            // N-S Dương Đình Nghệ feeder at X = +86 connecting Z = -15 (past Landmark 72) North to Z = +78 (Client Café), width 11m
            CreateBox("Road_DuongDinhNghe_FeederNS", roads.transform, new Vector3(86f, 0.015f, 31.5f), Quaternion.identity, new Vector3(11f, 0.020f, 104f), pal.RoadAsphalt, false);

            // ---- Road 3: Đường Hoàng Quốc Việt (Z = +365, X = 0..+205) ----
            // Dual carriageway spanning Z in [355.5, 374.5] (Eastbound center Z=360, Westbound center Z=370; green median built by HanoiLandmarksBuilder!)
            CreateBox("Road_HoangQuocViet", roads.transform, new Vector3(101f, 0.011f, HoangQuocVietZ), Quaternion.identity, new Vector3(212f, 0.020f, 19f), pal.RoadAsphalt, false);

            // ---- Sandstone Forecourts & Parking Aprons (top Y = 0.029) ----
            // Deep Ngõ 147 Phú Đô 4F Home scooter parking courtyard apron (between front portal Z=-174.7 and Ngõ 147 Leg 1 Z=-171.2)
            CreateBox("Apron_PhuDoHome", roads.transform, new Vector3(-242f, 0.019f, -172.8f), Quaternion.identity, new Vector3(16.0f, 0.020f, 4.0f), pal.SidewalkStone, false);
            // Mỹ Đình Stadium West-side avenue transition apron connecting Lê Quang Đạo curb (-158.5) to East Plaza (-168.5)
            CreateBox("Apron_MyDinhCurbTransition", roads.transform, new Vector3(-163.5f, 0.019f, 15f), Quaternion.identity, new Vector3(10.5f, 0.020f, 48f), pal.SidewalkStone, false);
            // Tower 789 Grand Entrance Forecourt along South side of Hoàng Quốc Việt (X in [115.2, 158], keeping B1 ramp cutout 108.8..115.2 open!)
            CreateBox("Apron_Tower789Forecourt", roads.transform, new Vector3(136.6f, 0.019f, 351.8f), Quaternion.identity, new Vector3(42.8f, 0.020f, 7.8f), pal.SidewalkStone, false);

            // ---- Raised Center Median Under Ring Road 3 Viaduct (top Y = 0.14, visual-only) ----
            // Interrupted FLAT & CLEAR through intersections: Mễ Trì (Z=-15), Café turn (Z=+78), Mai Dịch (Z=+245), Hoàng Quốc Việt (Z=+365)!
            GameObject medians = new GameObject("ViaductCenterMedians");
            medians.transform.SetParent(roads.transform, false);

            (string name, float z0, float z1)[] medianSpans =
            {
                ("Median_SouthOfMeTri", -83f, -27f),
                ("Median_MeTriToCafe", -3f, 70f),
                ("Median_CafeToMaiDich", 86f, 223f),
                ("Median_MaiDichToHQV", 267f, 352f),
                ("Median_NorthOfHQV", 378f, 413f)
            };

            for (int i = 0; i < medianSpans.Length; i++)
            {
                var m = medianSpans[i];
                float len = m.z1 - m.z0;
                float midZ = (m.z0 + m.z1) * 0.5f;
                CreateBox(m.name, medians.transform, new Vector3(PhamHungX, 0.07f, midZ), Quaternion.identity, new Vector3(9.6f, 0.14f, len), pal.MedianCurb, false);
                CreateBox(m.name + "_Grass", medians.transform, new Vector3(PhamHungX, 0.144f, midZ), Quaternion.identity, new Vector3(7.6f, 0.012f, Mathf.Max(2f, len - 2.0f)), pal.GrassLawn, false);
            }

            // ---- Raised Sidewalks (top Y = 0.14, visual-only so scooters never snag!) ----
            GameObject sidewalks = new GameObject("Sidewalks");
            sidewalks.transform.SetParent(roads.transform, false);

            // Along Phạm Hùng / PVĐ outer edges (X = +-17.25, width 3.6m) split around intersections
            float[] phSides = { -17.25f, 17.25f };
            for (int s = 0; s < phSides.Length; s++)
            {
                float sx = phSides[s];
                string tag = sx < 0f ? "W" : "E";
                CreateBox($"SW_PH_{tag}_1", sidewalks.transform, new Vector3(sx, 0.07f, -55f), Quaternion.identity, new Vector3(3.6f, 0.14f, 56f), pal.SidewalkStone, false);
                CreateBox($"SW_PH_{tag}_2", sidewalks.transform, new Vector3(sx, 0.07f, 33f), Quaternion.identity, new Vector3(3.6f, 0.14f, 72f), pal.SidewalkStone, false);
                CreateBox($"SW_PH_{tag}_3", sidewalks.transform, new Vector3(sx, 0.07f, 155f), Quaternion.identity, new Vector3(3.6f, 0.14f, 134f), pal.SidewalkStone, false);
                CreateBox($"SW_PH_{tag}_4", sidewalks.transform, new Vector3(sx, 0.07f, 305f), Quaternion.identity, new Vector3(3.6f, 0.14f, 92f), pal.SidewalkStone, false);
                CreateBox($"SW_PH_{tag}_5", sidewalks.transform, new Vector3(sx, 0.07f, 396f), Quaternion.identity, new Vector3(3.6f, 0.14f, 36f), pal.SidewalkStone, false);
            }

            // Along Lê Quang Đạo (X = -160.2 West & -139.8 East, skipping Mễ Trì intersection & Petrolimex apron Z in [-67, -45]!)
            CreateBox("SW_LQD_W_S", sidewalks.transform, new Vector3(-160.2f, 0.07f, -42f), Quaternion.identity, new Vector3(3.0f, 0.14f, 32f), pal.SidewalkStone, false);
            CreateBox("SW_LQD_W_N", sidewalks.transform, new Vector3(-160.2f, 0.07f, 43f), Quaternion.identity, new Vector3(3.0f, 0.14f, 96f), pal.SidewalkStone, false);
            CreateBox("SW_LQD_E_S", sidewalks.transform, new Vector3(-139.8f, 0.07f, -35f), Quaternion.identity, new Vector3(3.0f, 0.14f, 18f), pal.SidewalkStone, false);
            CreateBox("SW_LQD_E_N", sidewalks.transform, new Vector3(-139.8f, 0.07f, 43f), Quaternion.identity, new Vector3(3.0f, 0.14f, 96f), pal.SidewalkStone, false);

            // Along Mễ Trì / Phố Đình Thôn (Z = -5.0 North & Z = -25.0 South, skipping Lê Quang Đạo & Phạm Hùng)
            CreateBox("SW_DinhThon_NW", sidewalks.transform, new Vector3(-109f, 0.07f, -5.0f), Quaternion.identity, new Vector3(60f, 0.14f, 2.8f), pal.SidewalkStone, false);
            CreateBox("SW_DinhThon_NE", sidewalks.transform, new Vector3(-37f, 0.07f, -5.0f), Quaternion.identity, new Vector3(34f, 0.14f, 2.8f), pal.SidewalkStone, false);
            CreateBox("SW_DinhThon_S", sidewalks.transform, new Vector3(-80f, 0.07f, -25.0f), Quaternion.identity, new Vector3(120f, 0.14f, 2.8f), pal.SidewalkStone, false);
            CreateBox("SW_DuongDinhNghe_N", sidewalks.transform, new Vector3(49f, 0.07f, -5.0f), Quaternion.identity, new Vector3(60f, 0.14f, 2.8f), pal.SidewalkStone, false);
            CreateBox("SW_DuongDinhNghe_S", sidewalks.transform, new Vector3(54f, 0.07f, -25.0f), Quaternion.identity, new Vector3(70f, 0.14f, 2.8f), pal.SidewalkStone, false);

            // Along Hoàng Quốc Việt (North Z = 376.1, South Z = 353.9 leaving Phở 789, B1 ramp, Tower 789 & Tạp hóa 789 flush!)
            CreateBox("SW_HQV_North", sidewalks.transform, new Vector3(111f, 0.07f, 376.1f), Quaternion.identity, new Vector3(186f, 0.14f, 3.0f), pal.SidewalkStone, false);
            CreateBox("SW_HQV_South_W", sidewalks.transform, new Vector3(54.5f, 0.07f, 353.9f), Quaternion.identity, new Vector3(73f, 0.14f, 3.0f), pal.SidewalkStone, false);
            CreateBox("SW_HQV_South_E", sidewalks.transform, new Vector3(191.0f, 0.07f, 353.9f), Quaternion.identity, new Vector3(26f, 0.14f, 3.0f), pal.SidewalkStone, false);

            // ---- Lane Markings, Dashes & Zebra Crosswalks (top strictly Y = 0.045!) ----
            GameObject markings = new GameObject("LaneMarkings");
            markings.transform.SetParent(roads.transform, false);

            // Phố Phú Đô Leg 3 & Leg 4 + Lê Quang Đạo dashes
            for (float x = -194f; x <= -158f; x += 6.5f)
            {
                CreateBox($"Dash_PhoPhuDo3_{x:F0}", markings.transform, new Vector3(x, 0.042f, -135f), Quaternion.identity, new Vector3(2.4f, 0.006f, 0.18f), pal.LaneDashWhite, false);
            }
            for (float z = -128f; z <= 86f; z += 7.5f)
            {
                if (Mathf.Abs(z - MeTriZ) < 11f) continue;
                CreateBox($"Dash_LQD_{z:F0}", markings.transform, new Vector3(-150f, 0.042f, z), Quaternion.identity, new Vector3(0.24f, 0.006f, 3.2f), pal.LaneDashWhite, false);
            }

            // Mễ Trì / Đình Thôn / Dương Đình Nghệ dashes
            for (float x = -136f; x <= 78f; x += 7.5f)
            {
                if (Mathf.Abs(x - PhamHungX) < 18f) continue;
                CreateBox($"Dash_MeTri_{x:F0}", markings.transform, new Vector3(x, 0.042f, MeTriZ), Quaternion.identity, new Vector3(3.2f, 0.006f, 0.24f), pal.LaneDashWhite, false);
            }

            // Phạm Hùng & Phạm Văn Đồng dual-carriageway dashes (Northbound X=+10.5 & Southbound X=-10.5)
            for (float z = -78f; z <= 408f; z += 8.5f)
            {
                if (Mathf.Abs(z - MeTriZ) < 12f || Mathf.Abs(z - MaiDichZ) < 14f || Mathf.Abs(z - HoangQuocVietZ) < 13f)
                {
                    continue;
                }
                CreateBox($"Dash_PH_N_{z:F0}", markings.transform, new Vector3(10.5f, 0.042f, z), Quaternion.identity, new Vector3(0.22f, 0.006f, 3.4f), pal.LaneDashWhite, false);
                CreateBox($"Dash_PH_S_{z:F0}", markings.transform, new Vector3(-10.5f, 0.042f, z), Quaternion.identity, new Vector3(0.22f, 0.006f, 3.4f), pal.LaneDashWhite, false);
            }

            // Hồ Tùng Mậu & Xuân Thủy dashes
            for (float x = -108f; x <= 118f; x += 8.5f)
            {
                if (Mathf.Abs(x - PhamHungX) < 19f) continue;
                CreateBox($"Dash_MaiDichEW_{x:F0}", markings.transform, new Vector3(x, 0.042f, MaiDichZ), Quaternion.identity, new Vector3(3.4f, 0.006f, 0.24f), pal.LaneDashWhite, false);
            }

            // Hoàng Quốc Việt Eastbound (Z=360) & Westbound (Z=370) dashes
            for (float x = 22f; x <= 198f; x += 8.0f)
            {
                CreateBox($"Dash_HQV_E_{x:F0}", markings.transform, new Vector3(x, 0.042f, 360f), Quaternion.identity, new Vector3(3.2f, 0.006f, 0.20f), pal.LaneDashWhite, false);
                CreateBox($"Dash_HQV_W_{x:F0}", markings.transform, new Vector3(x, 0.042f, 370f), Quaternion.identity, new Vector3(3.2f, 0.006f, 0.20f), pal.LaneDashWhite, false);
            }

            // Client Café feeder dashes
            for (float x = 22f; x <= 78f; x += 7.5f)
            {
                CreateBox($"Dash_CafeEW_{x:F0}", markings.transform, new Vector3(x, 0.042f, CafeFeederZ), Quaternion.identity, new Vector3(2.8f, 0.006f, 0.20f), pal.LaneDashWhite, false);
            }
            for (float z = -2f; z <= 68f; z += 7.5f)
            {
                CreateBox($"Dash_DDN_NS_{z:F0}", markings.transform, new Vector3(86f, 0.042f, z), Quaternion.identity, new Vector3(0.20f, 0.006f, 2.8f), pal.LaneDashWhite, false);
            }

            // Crisp zebra crosswalks at the 3 signature West Hanoi intersections
            BuildIntersectionCrosswalk(markings.transform, "Crosswalk_MeTri", new Vector3(PhamHungX, 0.042f, MeTriZ), 15.5f, 11.5f, pal.LaneDashWhite);
            BuildIntersectionCrosswalk(markings.transform, "Crosswalk_MaiDich", new Vector3(PhamHungX, 0.042f, MaiDichZ), 16.0f, 12.5f, pal.LaneDashWhite);
            BuildIntersectionCrosswalk(markings.transform, "Crosswalk_PVD_HQV", new Vector3(PhamHungX, 0.042f, HoangQuocVietZ), 16.0f, 12.5f, pal.LaneDashWhite);
        }

        private static void BuildIntersectionCrosswalk(Transform parent, string prefix, Vector3 center, float halfX, float halfZ, Material whiteMat)
        {
            for (int i = -3; i <= 3; i++)
            {
                float offset = i * 1.45f;
                // Northbound & Southbound zebra stripes on N & S approaches
                CreateBox($"{prefix}_NB_N_{i}", parent, new Vector3(center.x + 10.5f + offset * 0.8f, center.y, center.z + halfZ), Quaternion.identity, new Vector3(0.60f, 0.006f, 2.8f), whiteMat, false);
                CreateBox($"{prefix}_SB_S_{i}", parent, new Vector3(center.x - 10.5f + offset * 0.8f, center.y, center.z - halfZ), Quaternion.identity, new Vector3(0.60f, 0.006f, 2.8f), whiteMat, false);
                // East & West approach zebra stripes
                CreateBox($"{prefix}_W_{i}", parent, new Vector3(center.x - halfX - 1.8f, center.y, center.z + offset * 1.15f), Quaternion.identity, new Vector3(2.8f, 0.006f, 0.60f), whiteMat, false);
                CreateBox($"{prefix}_E_{i}", parent, new Vector3(center.x + halfX + 1.8f, center.y, center.z + offset * 1.15f), Quaternion.identity, new Vector3(2.8f, 0.006f, 0.60f), whiteMat, false);
            }
        }

        // ------------------------------------------------------------------
        // 2. West Hanoi Iconic Landmarks, Viaduct, Streetscape & Blue Street Signs
        // ------------------------------------------------------------------

        private static void BuildWestHanoiLandmarksAndSigns(Transform parent)
        {
            GameObject landmarksRoot = new GameObject("WestHanoiLandmarks");
            landmarksRoot.transform.SetParent(parent, false);

            // Zone 2 — Sân vận động Quốc gia Mỹ Đình on West side of Lê Quang Đạo
            HanoiLandmarksBuilder.BuildMyDinhStadium(landmarksRoot.transform, MyDinhStadiumPos);

            // Zone 4 — Keangnam Hanoi Landmark 72 Complex at SE corner of Phạm Hùng & Mễ Trì
            // Podium North face sits at Z = -34 + 5 = -29 (clear of Mễ Trì Z=-23.5); West face at X = 48 - 19 = +29 (clear of Phạm Hùng X=+15.25)
            HanoiLandmarksBuilder.BuildLandmark72Complex(landmarksRoot.transform, Landmark72Pos);

            // Road 2 — Continuous Elevated Đường Vành Đai 3 trên cao + Cầu vượt Mai Dịch
            HanoiLandmarksBuilder.BuildRingRoad3Viaduct(landmarksRoot.transform, PhamHungX, -85f, 415f, MaiDichZ);

            // Streetscape Urban Backdrop (Cổng Làng Phú Đô at (-150,0,-96) & Leg 4 nhà ống, Phố Đình Thôn, Bến xe Mỹ Đình, Phạm Hùng skyline, Hoàng Quốc Việt median/trees)
            HanoiLandmarksBuilder.BuildHanoiUrbanBackdrop(
                landmarksRoot.transform,
                CongLangPhuDoPos,
                new Vector3(-65f, 0f, MeTriZ),
                MyDinhBusPos,
                PhamHungX,
                HoangQuocVietZ);

            // Authentic Blue Vietnamese Hanoi Street, Alley & Overhead Expressway Signs
            // NOTE: BuildHanoiStreetSign / BuildHanoiAlleySign front face points along local +Z, so:
            //   - Approaching Northbound (+Z) -> yRotationDeg = 180f (sign faces South toward rider)
            //   - Approaching Eastbound (+X)  -> yRotationDeg = -90f (sign faces West toward rider)
            GameObject signsRoot = new GameObject("HanoiStreetSigns");
            signsRoot.transform.SetParent(landmarksRoot.transform, false);

            // 0A. Deep Ngõ 147 Phú Đô entrance sign right beside Home & the 3 Honda bikes (facing West toward bikes, 100% clear of wall/awning!)
            HanoiLandmarksBuilder.BuildHanoiAlleySign(
                signsRoot.transform,
                new Vector3(-234.6f, 0f, -164.65f),
                -90f,
                "NGÕ 147 PHÚ ĐÔ",
                "RA PHỐ PHÚ ĐÔ >");

            // 0B. Corner 1 T-bend sign at East end of Leg 1 pointing North up Ngõ 147 toward Phố Phú Đô
            HanoiLandmarksBuilder.BuildHanoiAlleySign(
                signsRoot.transform,
                new Vector3(-197.4f, 0f, -168.0f),
                -90f,
                "NGÕ 147 -> PHỐ PHÚ ĐÔ",
                "< RẼ TRÁI RA CỔNG LÀNG");

            // 0C. Corner 2 sign at North end of Leg 2 turning East onto Phố Phú Đô & Mini Chợ Phú Đô
            HanoiLandmarksBuilder.BuildHanoiAlleySign(
                signsRoot.transform,
                new Vector3(-202.0f, 0f, -129.6f),
                180f,
                "PHỐ PHÚ ĐÔ",
                "CHỢ PHÚ ĐÔ -> CỔNG LÀNG");

            // 0D. Corner 3 sign turning North under Cổng Làng Phú Đô out onto Đường Lê Quang Đạo
            HanoiLandmarksBuilder.BuildHanoiAlleySign(
                signsRoot.transform,
                new Vector3(-141.6f, 0f, -135.0f),
                -90f,
                "CỔNG LÀNG PHÚ ĐÔ",
                "< RẼ TRÁI RA LÊ QUANG ĐẠO");

            // 1. Exiting Phú Đô onto Lê Quang Đạo (Northbound approach on East verge, clear of tube houses)
            HanoiLandmarksBuilder.BuildHanoiStreetSign(
                signsRoot.transform,
                new Vector3(-139.0f, 0f, -34.0f),
                180f,
                "LÊ QUANG ĐẠO",
                "^ SÂN MỸ ĐÌNH  > ĐÌNH THÔN",
                overheadGantry: false);

            // 2. Approaching Phố Đình Thôn / Linh's Workplace (Eastbound on Mễ Trì/Đình Thôn)
            HanoiLandmarksBuilder.BuildHanoiStreetSign(
                signsRoot.transform,
                new Vector3(-81.5f, 0f, -4.5f),
                -90f,
                "PHỐ ĐÌNH THÔN",
                "CHỖ LÀM CỦA LINH",
                overheadGantry: false);

            // 3. Approaching Ngã tư Phạm Hùng from Đình Thôn (Eastbound, framed with Landmark 72 ahead!)
            HanoiLandmarksBuilder.BuildHanoiStreetSign(
                signsRoot.transform,
                new Vector3(-22.5f, 0f, -25.2f),
                -90f,
                "NGÃ TƯ PHẠM HÙNG",
                "< PHẠM HÙNG 789 | LANDMARK 72 >",
                overheadGantry: false);

            // 4. Approaching Cầu vượt Mai Dịch on Northbound Phạm Hùng (overhead gantry cleanly South of Mai Dịch bridge gantry at Z=217)
            HanoiLandmarksBuilder.BuildHanoiStreetSign(
                signsRoot.transform,
                new Vector3(10.5f, 0f, 168.0f),
                180f,
                "CẦU VƯỢT MAI DỊCH",
                "^ PHẠM VĂN ĐỒNG   > XUÂN THỦY",
                overheadGantry: true);

            // 5. Approaching Ngã tư Phạm Văn Đồng – Hoàng Quốc Việt (overhead gantry spanning Northbound PVĐ)
            HanoiLandmarksBuilder.BuildHanoiStreetSign(
                signsRoot.transform,
                new Vector3(10.5f, 0f, 338.0f),
                180f,
                "HOÀNG QUỐC VIỆT",
                "> RẼ PHẢI: 147 CAO ỐC 789",
                overheadGantry: true);

            // 6. Outside Cao ốc 789 on South sidewalk of Hoàng Quốc Việt (Eastbound approach right before Phở 789 & Tower 789!)
            HanoiLandmarksBuilder.BuildHanoiStreetSign(
                signsRoot.transform,
                new Vector3(90.5f, 0f, 353.8f),
                -90f,
                "147 HOÀNG QUỐC VIỆT",
                "CAO ỐC 789 - HẦM B1 - GOLDMOON T18",
                overheadGantry: false);
        }

        // ------------------------------------------------------------------
        // 3. Zone 1 — Nhà trọ 4 tầng ở Làng Phú Đô at (-150, 0, -135)
        // ------------------------------------------------------------------

        private static void BuildHomeApartment(
            Transform parent,
            WorldPalette pal,
            out Transform homeKitchenPoint,
            out Transform homeDiningPoint,
            out Transform homeDoorPoint,
            out Transform homeFloor4LobbySpawn,
            out Transform homeFloor1LobbySpawn)
        {
            GameObject home = new GameObject("HomeApartment_LangPhuDo_4F");
            home.transform.SetParent(parent, false);
            home.transform.position = PhuDoHomePos;

            // Realistic 4-story Hanoi mini-apartment (~14m wide x 13.5m deep, total height 14.4m):
            //   X local in [-7.0, +7.0], Z local in [-6.0, +7.5] (front facade at world Z = -127.5, 6.5m South of the 3 scooters!)
            //   Floor 1 (Y = 0.0..3.6): Open motorbike parking vestibule + Ground Elevator (1->4)
            //   Floors 2 & 3 (Y = 3.6..10.8): Hanoi plaster facade, recessed balconies, sliding windows, AC outdoor units
            //   Floor 4 (Y = 10.8..14.4): Walk-in rented room for You & Linh, panoramic window, real reflection bathroom mirror & Elevator (4->1)

            // ========== FLOOR 1 (Y = 0.0 .. 3.6m): Motorbike Parking Vestibule & Ground Elevator ==========
            GameObject floor1 = new GameObject("Floor1_ParkingAndLobby");
            floor1.transform.SetParent(home.transform, false);

            CreateBox("F1_FloorConcrete", floor1.transform, new Vector3(0f, 0.022f, 0.75f), Quaternion.identity, new Vector3(13.8f, 0.04f, 13.3f), pal.SidewalkStone, false);
            CreateBox("F1_WallBack", floor1.transform, new Vector3(0f, 1.80f, -5.95f), Quaternion.identity, new Vector3(14.0f, 3.6f, 0.28f), pal.WallCream, true);
            CreateBox("F1_WallLeft", floor1.transform, new Vector3(-6.90f, 1.80f, 0.75f), Quaternion.identity, new Vector3(0.28f, 3.6f, 13.5f), pal.WallCream, true);
            CreateBox("F1_WallRight", floor1.transform, new Vector3(6.90f, 1.80f, 0.75f), Quaternion.identity, new Vector3(0.28f, 3.6f, 13.5f), pal.WallCream, true);

            // Open front motorbike portal columns along North face (Z = +7.40, leaving wide 8.0m open entry bay!)
            CreateBox("F1_PortalCol_WL", floor1.transform, new Vector3(-6.80f, 1.80f, 7.35f), Quaternion.identity, new Vector3(0.50f, 3.6f, 0.50f), pal.WallPlasterWarm, true);
            CreateBox("F1_PortalCol_WM", floor1.transform, new Vector3(-4.20f, 1.80f, 7.35f), Quaternion.identity, new Vector3(0.42f, 3.6f, 0.42f), pal.WallPlasterWarm, true);
            CreateBox("F1_PortalCol_EM", floor1.transform, new Vector3( 4.20f, 1.80f, 7.35f), Quaternion.identity, new Vector3(0.42f, 3.6f, 0.42f), pal.WallPlasterWarm, true);
            CreateBox("F1_PortalCol_ER", floor1.transform, new Vector3( 6.80f, 1.80f, 7.35f), Quaternion.identity, new Vector3(0.50f, 3.6f, 0.50f), pal.WallPlasterWarm, true);
            CreateBox("F1_PortalHeader", floor1.transform, new Vector3(0f, 3.38f, 7.35f), Quaternion.identity, new Vector3(14.0f, 0.52f, 0.52f), pal.WallPlasterWarm, true);
            CreateBox("F1_Awning", floor1.transform, new Vector3(0f, 3.16f, 8.15f), Quaternion.Euler(7f, 0f, 0f), new Vector3(10.6f, 0.14f, 1.45f), pal.RoofTerracotta, false);

            // Crisp building signboard above Floor 1 portal facing North (+Z)
            CreateBox("F1_SignBack", floor1.transform, new Vector3(0f, 3.84f, 7.56f), Quaternion.identity, new Vector3(9.4f, 0.78f, 0.16f), pal.WallGoldmoonNavy, false);
            CreateBox("F1_SignGoldBar", floor1.transform, new Vector3(0f, 3.46f, 7.62f), Quaternion.identity, new Vector3(9.4f, 0.08f, 0.08f), pal.GoldGlow, false);
            CreateWorldSignText("F1_SignText", floor1.transform, new Vector3(0f, 3.86f, 7.66f), Vector3.forward, "NHÀ TRỌ NGÕ 147 PHÚ ĐÔ — P.401", 8.8f, 0.62f, 40, new Color(1.0f, 0.90f, 0.48f, 1f));

            // Painted indoor motorbike parking bay lines & mailboxes in Floor 1 vestibule
            for (int b = -2; b <= 2; b++)
            {
                if (b == 0) continue;
                CreateBox($"F1_ParkLine_{b + 3}", floor1.transform, new Vector3(b * 2.15f, 0.044f, 2.2f), Quaternion.identity, new Vector3(0.08f, 0.008f, 3.8f), pal.LaneDashWhite, false);
            }
            CreateBox("F1_MailboxBank", floor1.transform, new Vector3(-6.62f, 1.45f, 5.2f), Quaternion.identity, new Vector3(0.26f, 0.95f, 1.85f), pal.ChromeMetal, false);
            CreateBox("F1_SecurityBoard", floor1.transform, new Vector3(6.64f, 1.65f, 5.2f), Quaternion.identity, new Vector3(0.10f, 1.15f, 1.65f), pal.WallGoldmoonNavy, false);
            CreateBox("F1_CeilingStrip_L", floor1.transform, new Vector3(-3.2f, 3.46f, 4.6f), Quaternion.identity, new Vector3(2.4f, 0.05f, 0.28f), pal.CeilingPanelGlow, false);
            CreateBox("F1_CeilingStrip_R", floor1.transform, new Vector3( 3.2f, 3.46f, 4.6f), Quaternion.identity, new Vector3(2.4f, 0.05f, 0.28f), pal.CeilingPanelGlow, false);
            CreatePointLight("F1_VestibuleLight", floor1.transform, new Vector3(0f, 3.15f, 5.4f), new Color(1f, 0.96f, 0.88f, 1f), 7.5f, 15f);
            BuildPottedPlant(floor1.transform, "F1_Plant_W", new Vector3(-5.6f, 0.04f, 6.7f), pal);
            BuildPottedPlant(floor1.transform, "F1_Plant_E", new Vector3( 5.6f, 0.04f, 6.7f), pal);

            // Floor 1 arrival anchor strictly at world (-242, 0.15, -175.8) facing +Z toward the 3 parked Honda bikes & Ngõ 147!
            homeFloor1LobbySpawn = CreateAnchor("HomeFloor1LobbySpawn", home.transform, new Vector3(0f, 0.15f, 6.2f), Quaternion.identity);

            // Floor 1 Elevator Bank (centered behind HomeFloor1LobbySpawn facing +Z)
            GameObject elev1To4Go = new GameObject("Station_HomeElevator1To4");
            elev1To4Go.transform.SetParent(floor1.transform, false);
            elev1To4Go.transform.localPosition = new Vector3(0f, 0f, 4.1f);
            CreateBox("Elev1_CoreShaft", elev1To4Go.transform, new Vector3(0f, 1.80f, -1.20f), Quaternion.identity, new Vector3(3.10f, 3.60f, 1.80f), pal.WallOfficeLight, true);
            CreateBox("Elev1_Frame", elev1To4Go.transform, new Vector3(0f, 1.48f, -0.24f), Quaternion.identity, new Vector3(2.35f, 2.96f, 0.16f), pal.WallGoldmoonNavy, false);
            CreateBox("Elev1_DoorL", elev1To4Go.transform, new Vector3(-0.48f, 1.32f, -0.16f), Quaternion.identity, new Vector3(0.92f, 2.60f, 0.08f), pal.ChromeMetal, false);
            CreateBox("Elev1_DoorR", elev1To4Go.transform, new Vector3( 0.48f, 1.32f, -0.16f), Quaternion.identity, new Vector3(0.92f, 2.60f, 0.08f), pal.ChromeMetal, false);
            CreateBox("Elev1_Seam", elev1To4Go.transform, new Vector3(0f, 1.32f, -0.11f), Quaternion.identity, new Vector3(0.03f, 2.58f, 0.02f), pal.DarkSteel, false);
            CreateBox("Elev1_Indicator", elev1To4Go.transform, new Vector3(0f, 3.16f, -0.15f), Quaternion.identity, new Vector3(1.56f, 0.36f, 0.08f), pal.DarkSteel, false);
            CreateBox("Elev1_GoldLine", elev1To4Go.transform, new Vector3(0f, 2.96f, -0.14f), Quaternion.identity, new Vector3(1.50f, 0.05f, 0.05f), pal.GoldGlow, false);
            CreateWorldSignText("Elev1_Label", elev1To4Go.transform, new Vector3(0f, 3.17f, -0.09f), Vector3.forward, "THANG MÁY ▲ T4", 1.48f, 0.32f, 28, new Color(1.0f, 0.88f, 0.38f, 1f));
            CreateBox("Elev1_CallBtn", elev1To4Go.transform, new Vector3(1.36f, 1.18f, -0.16f), Quaternion.identity, new Vector3(0.14f, 0.24f, 0.06f), pal.ScannerGlow, false);

            // ========== FLOORS 2 & 3 (Y = 3.6 .. 10.8m): Hanoi Mini-Apartment Facade, Balconies & AC Units ==========
            GameObject midFloors = new GameObject("Floors2And3_Facade");
            midFloors.transform.SetParent(home.transform, false);

            CreateBox("MidFloors_Body", midFloors.transform, new Vector3(0f, 7.20f, 0.75f), Quaternion.identity, new Vector3(14.0f, 7.20f, 13.5f), pal.WallPlasterWarm, true);
            // Architectural horizontal floor ledge trims
            CreateBox("Ledge_F2", midFloors.transform, new Vector3(0f, 3.62f, 0.75f), Quaternion.identity, new Vector3(14.35f, 0.22f, 13.85f), pal.WallCream, false);
            CreateBox("Ledge_F3", midFloors.transform, new Vector3(0f, 7.20f, 0.75f), Quaternion.identity, new Vector3(14.35f, 0.22f, 13.85f), pal.WallCream, false);
            CreateBox("Ledge_F4", midFloors.transform, new Vector3(0f, 10.74f, 0.75f), Quaternion.identity, new Vector3(14.35f, 0.24f, 13.85f), pal.WallCream, false);

            // Corner vertical pilasters spanning full 4 stories
            CreateBox("Pilaster_NW", midFloors.transform, new Vector3(-6.98f, 7.20f, 7.48f), Quaternion.identity, new Vector3(0.42f, 14.4f, 0.42f), pal.WallCream, false);
            CreateBox("Pilaster_NE", midFloors.transform, new Vector3( 6.98f, 7.20f, 7.48f), Quaternion.identity, new Vector3(0.42f, 14.4f, 0.42f), pal.WallCream, false);
            CreateBox("Pilaster_SW", midFloors.transform, new Vector3(-6.98f, 7.20f, -5.98f), Quaternion.identity, new Vector3(0.42f, 14.4f, 0.42f), pal.WallCream, false);
            CreateBox("Pilaster_SE", midFloors.transform, new Vector3( 6.98f, 7.20f, -5.98f), Quaternion.identity, new Vector3(0.42f, 14.4f, 0.42f), pal.WallCream, false);

            float[] midFloorBaseYs = { 3.6f, 7.2f };
            for (int f = 0; f < midFloorBaseYs.Length; f++)
            {
                float fy = midFloorBaseYs[f];
                int floorNum = f + 2;

                // Front balconies (Left & Right bays facing North +Z)
                float[] balcXs = { -3.8f, 3.8f };
                for (int b = 0; b < balcXs.Length; b++)
                {
                    float bx = balcXs[b];
                    string bTag = $"F{floorNum}_{(b == 0 ? "W" : "E")}";
                    CreateBox($"BalconySlab_{bTag}", midFloors.transform, new Vector3(bx, fy + 0.14f, 8.10f), Quaternion.identity, new Vector3(4.6f, 0.18f, 1.35f), pal.WallCream, false);
                    CreateBox($"BalconyGlass_{bTag}", midFloors.transform, new Vector3(bx, fy + 0.68f, 8.70f), Quaternion.identity, new Vector3(4.5f, 0.90f, 0.08f), pal.GlassClear, false);
                    CreateBox($"BalconyRailTop_{bTag}", midFloors.transform, new Vector3(bx, fy + 1.14f, 8.70f), Quaternion.identity, new Vector3(4.6f, 0.07f, 0.10f), pal.DarkSteel, false);
                    CreateBox($"BalconyRailSideL_{bTag}", midFloors.transform, new Vector3(bx - 2.25f, fy + 0.68f, 8.10f), Quaternion.identity, new Vector3(0.08f, 0.94f, 1.25f), pal.DarkSteel, false);
                    CreateBox($"BalconyRailSideR_{bTag}", midFloors.transform, new Vector3(bx + 2.25f, fy + 0.68f, 8.10f), Quaternion.identity, new Vector3(0.08f, 0.94f, 1.25f), pal.DarkSteel, false);
                    // Sliding glass balcony doors
                    CreateBox($"BalconyWinFrame_{bTag}", midFloors.transform, new Vector3(bx, fy + 1.65f, 7.52f), Quaternion.identity, new Vector3(3.2f, 2.35f, 0.10f), pal.DarkSteel, false);
                    CreateBox($"BalconyWinGlass_{bTag}", midFloors.transform, new Vector3(bx, fy + 1.65f, 7.55f), Quaternion.identity, new Vector3(2.95f, 2.15f, 0.06f), pal.GlassTintBlue, false);
                    // Iconic Hanoi wall-mounted AC outdoor unit beside each balcony
                    float acX = bx + (b == 0 ? 2.55f : -2.55f);
                    BuildAcOutdoorUnit($"ACUnit_{bTag}", midFloors.transform, new Vector3(acX, fy + 2.35f, 7.66f), Quaternion.identity, pal);
                }

                // Center staircase/elevator glass bay window
                CreateBox($"CenterShaftWin_F{floorNum}", midFloors.transform, new Vector3(0f, fy + 1.85f, 7.54f), Quaternion.identity, new Vector3(1.65f, 2.10f, 0.08f), pal.GlassTintBlue, false);

                // Side facade windows (East & West)
                for (float wz = -3.0f; wz <= 4.0f; wz += 3.5f)
                {
                    CreateBox($"SideWinW_F{floorNum}_{wz:F0}", midFloors.transform, new Vector3(-7.04f, fy + 1.80f, wz), Quaternion.identity, new Vector3(0.08f, 1.45f, 1.75f), pal.GlassTintBlue, false);
                    CreateBox($"SideWinE_F{floorNum}_{wz:F0}", midFloors.transform, new Vector3( 7.04f, fy + 1.80f, wz), Quaternion.identity, new Vector3(0.08f, 1.45f, 1.75f), pal.GlassTintBlue, false);
                }
            }

            // ========== FLOOR 4 (Y = 10.8 .. 14.4m): Walk-In Rented Room for You & Linh ==========
            GameObject floor4 = new GameObject("Floor4_Room401");
            floor4.transform.SetParent(home.transform, false);
            floor4.transform.localPosition = new Vector3(0f, HomeFloor4Y, 0f);

            // Solid structural floor slab (top strictly at local Y = 0.00 -> world Y = 10.80m!)
            CreateBox("F4_StructuralSlab", floor4.transform, new Vector3(0f, -0.14f, 0.75f), Quaternion.identity, new Vector3(14.0f, 0.28f, 13.5f), pal.WallCream, true);
            CreateBox("F4_InteriorWoodFloor", floor4.transform, new Vector3(0f, 0.02f, 0.75f), Quaternion.identity, new Vector3(13.5f, 0.04f, 13.1f), pal.WoodFloorWarm, false);
            CreateBox("F4_BathroomTileFloor", floor4.transform, new Vector3(4.70f, 0.028f, 4.55f), Quaternion.identity, new Vector3(4.15f, 0.04f, 5.45f), pal.TileBath, false);

            // Cozy woven rugs & elevator welcome mat
            CreateBox("LivingAreaRug", floor4.transform, new Vector3(-1.4f, 0.046f, -1.8f), Quaternion.identity, new Vector3(4.4f, 0.012f, 3.2f), pal.RugWarm, false);
            CreateBox("BedsideRug", floor4.transform, new Vector3(3.4f, 0.046f, -1.6f), Quaternion.identity, new Vector3(2.4f, 0.012f, 1.5f), pal.FabricSky, false);
            CreateBox("ElevEntryMat", floor4.transform, new Vector3(0f, 0.046f, 6.0f), Quaternion.identity, new Vector3(1.8f, 0.014f, 0.9f), pal.WoodOak, false);

            // Outer walls of Floor 4 (all with solid colliders!)
            CreateBox("Wall_BackSouth", floor4.transform, new Vector3(0f, 1.80f, -5.95f), Quaternion.identity, new Vector3(14.0f, 3.6f, 0.26f), pal.WallCream, true);
            CreateBox("Wall_LeftWest", floor4.transform, new Vector3(-6.90f, 1.80f, 0.75f), Quaternion.identity, new Vector3(0.26f, 3.6f, 13.5f), pal.WallCream, true);
            CreateBox("Wall_RightEast", floor4.transform, new Vector3(6.90f, 1.80f, 0.75f), Quaternion.identity, new Vector3(0.26f, 3.6f, 13.5f), pal.WallCream, true);

            // North facade wall (Z = +7.40) with WIDE PANORAMIC WINDOW overlooking Phú Đô, Cây xăng & Sân Mỹ Đình!
            // West panoramic section: X in [-6.8, -1.7]
            CreateBox("NorthPano_Sill", floor4.transform, new Vector3(-4.25f, 0.44f, 7.40f), Quaternion.identity, new Vector3(5.3f, 0.88f, 0.26f), pal.WallPlasterWarm, true);
            CreateBox("NorthPano_Header", floor4.transform, new Vector3(-4.25f, 3.36f, 7.40f), Quaternion.identity, new Vector3(5.3f, 0.48f, 0.26f), pal.WallPlasterWarm, true);
            CreateBox("NorthPano_Glass", floor4.transform, new Vector3(-4.25f, 2.00f, 7.40f), Quaternion.identity, new Vector3(5.1f, 2.24f, 0.10f), pal.GlassClear, true);
            CreateBox("NorthPano_Mullion1", floor4.transform, new Vector3(-5.85f, 2.00f, 7.40f), Quaternion.identity, new Vector3(0.10f, 2.24f, 0.14f), pal.DarkSteel, false);
            CreateBox("NorthPano_Mullion2", floor4.transform, new Vector3(-4.25f, 2.00f, 7.40f), Quaternion.identity, new Vector3(0.10f, 2.24f, 0.14f), pal.DarkSteel, false);
            CreateBox("NorthPano_Mullion3", floor4.transform, new Vector3(-2.65f, 2.00f, 7.40f), Quaternion.identity, new Vector3(0.10f, 2.24f, 0.14f), pal.DarkSteel, false);
            CreateBox("NorthPano_CurtainRod", floor4.transform, new Vector3(-4.25f, 3.16f, 7.18f), Quaternion.identity, new Vector3(5.4f, 0.04f, 0.04f), pal.DarkSteel, false);
            CreateBox("NorthPano_CurtainL", floor4.transform, new Vector3(-6.45f, 1.85f, 7.18f), Quaternion.identity, new Vector3(0.50f, 2.55f, 0.10f), pal.CurtainSheer, false);
            CreateBox("NorthPano_CurtainR", floor4.transform, new Vector3(-2.05f, 1.85f, 7.18f), Quaternion.identity, new Vector3(0.50f, 2.55f, 0.10f), pal.CurtainSheer, false);
            // Exterior decorative planter ledge outside panoramic window
            CreateBox("NorthPano_ExtBalcony", floor4.transform, new Vector3(-4.25f, 0.12f, 8.02f), Quaternion.identity, new Vector3(5.4f, 0.18f, 1.15f), pal.WallCream, false);
            CreateBox("NorthPano_ExtRail", floor4.transform, new Vector3(-4.25f, 0.65f, 8.55f), Quaternion.identity, new Vector3(5.3f, 0.88f, 0.08f), pal.GlassClear, false);

            // North solid wall behind Elevator & Bathroom (X in [-1.7, +7.0])
            CreateBox("NorthWall_ElevAndBath", floor4.transform, new Vector3(2.65f, 1.80f, 7.40f), Quaternion.identity, new Vector3(8.7f, 3.6f, 0.26f), pal.WallPlasterWarm, true);
            CreateBox("F4_BathExtWindow", floor4.transform, new Vector3(4.80f, 2.55f, 7.56f), Quaternion.identity, new Vector3(2.2f, 0.85f, 0.06f), pal.GlassTintBlue, false);

            // Floor 4 ceiling, rooftop parapet, iconic rooftop signboard + Hanoi rooftop water tank & solar heater!
            CreateBox("F4_CeilingSlab", floor4.transform, new Vector3(0f, 3.72f, 0.75f), Quaternion.identity, new Vector3(14.4f, 0.26f, 13.9f), pal.WallCream, true);
            CreateBox("RoofTrimCoral_N", floor4.transform, new Vector3(0f, 4.02f, 7.62f), Quaternion.identity, new Vector3(14.5f, 0.36f, 0.24f), pal.RoofTerracotta, false);
            CreateBox("RoofTrimCoral_S", floor4.transform, new Vector3(0f, 4.02f, -6.12f), Quaternion.identity, new Vector3(14.5f, 0.36f, 0.24f), pal.RoofTerracotta, false);
            CreateBox("RoofParapet_W", floor4.transform, new Vector3(-7.10f, 4.02f, 0.75f), Quaternion.identity, new Vector3(0.24f, 0.36f, 13.9f), pal.RoofTerracotta, false);
            CreateBox("RoofParapet_E", floor4.transform, new Vector3( 7.10f, 4.02f, 0.75f), Quaternion.identity, new Vector3(0.24f, 0.36f, 13.9f), pal.RoofTerracotta, false);
            // Rooftop crown sign visible across Phú Đô & Opening Skyline
            CreateBox("RoofCrownSign_Back", floor4.transform, new Vector3(0f, 4.65f, 7.56f), Quaternion.identity, new Vector3(10.8f, 1.05f, 0.22f), pal.WallGoldmoonNavy, false);
            CreateBox("RoofCrownSign_Gold", floor4.transform, new Vector3(0f, 4.14f, 7.68f), Quaternion.identity, new Vector3(10.8f, 0.10f, 0.08f), pal.GoldGlow, false);
            CreateWorldSignText("RoofCrownSign_Text", floor4.transform, new Vector3(0f, 4.68f, 7.70f), Vector3.forward, "NHÀ TRỌ NGÕ 147 PHÚ ĐÔ", 10.2f, 0.82f, 48, new Color(1.0f, 0.88f, 0.42f, 1f));
            // Classic Hanoi stainless rooftop water tank + stand
            CreateBox("RoofTank_Stand", floor4.transform, new Vector3(-4.2f, 4.25f, -3.5f), Quaternion.identity, new Vector3(1.6f, 0.8f, 1.6f), pal.DarkSteel, false);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "RoofWaterTank", floor4.transform, new Vector3(-4.2f, 5.45f, -3.5f), Quaternion.identity, new Vector3(1.45f, 0.95f, 1.45f), pal.ChromeMetal);
            CreateBox("RoofSolarPanel", floor4.transform, new Vector3(3.4f, 4.45f, -3.0f), Quaternion.Euler(22f, 0f, 0f), new Vector3(2.8f, 0.10f, 1.8f), pal.GlassTintBlue, false);

            // Warm oak baseboards & decorative interior windows + Vietnamese art
            CreateBox("Baseboard_Back", floor4.transform, new Vector3(0f, 0.095f, -5.80f), Quaternion.identity, new Vector3(13.4f, 0.11f, 0.05f), pal.WoodDark, false);
            CreateBox("Baseboard_Left", floor4.transform, new Vector3(-6.74f, 0.095f, 0.75f), Quaternion.identity, new Vector3(0.05f, 0.11f, 13.0f), pal.WoodDark, false);
            CreateBox("Baseboard_Right", floor4.transform, new Vector3(6.74f, 0.095f, -2.1f), Quaternion.identity, new Vector3(0.05f, 0.11f, 7.5f), pal.WoodDark, false);
            BuildWindowWithCurtains("HomeInteriorWindow_Back", floor4.transform, new Vector3(-1.8f, 1.95f, -5.76f), Quaternion.identity, 2.35f, 1.45f, pal);
            BuildWindowWithCurtains("HomeInteriorWindow_Right", floor4.transform, new Vector3(6.72f, 1.95f, -2.4f), Quaternion.Euler(0f, -90f, 0f), 2.00f, 1.40f, pal);
            BuildFramedPainting("Painting_HanoiSunset", floor4.transform, new Vector3(3.6f, 2.02f, -5.78f), Quaternion.identity, 1.65f, 1.05f, pal.ArtCanvasGold, pal.GoldAccent, pal);
            BuildFramedPainting("Painting_WestLake", floor4.transform, new Vector3(-6.72f, 2.28f, -4.6f), Quaternion.Euler(0f, 90f, 0f), 1.25f, 0.88f, pal.ArtCanvasTeal, pal.FabricOchre, pal);

            // Ceiling fixtures + warm bright interior point lights
            BuildPendantLamp("HomeCeilingPendant_Dining", floor4.transform, new Vector3(-2.0f, 3.58f, -2.2f), 0.72f, pal);
            CreateBox("HomeCeilingLightBar_Kitchen", floor4.transform, new Vector3(-4.6f, 3.54f, 1.8f), Quaternion.identity, new Vector3(0.36f, 0.05f, 2.4f), pal.CeilingPanelGlow, false);
            CreatePointLight("HomeWarmLight_Main", floor4.transform, new Vector3(-0.6f, 3.15f, 0.8f), new Color(1f, 0.94f, 0.85f, 1f), 2.6f, 14f);
            CreatePointLight("HomeWarmLight_Bed", floor4.transform, new Vector3(3.4f, 2.95f, -3.0f), new Color(1f, 0.89f, 0.74f, 1f), 2.0f, 10f);
            CreatePointLight("HomeWarmLight_Bath", floor4.transform, new Vector3(4.6f, 3.00f, 4.6f), new Color(0.96f, 0.98f, 1f, 1f), 1.9f, 8.5f);

            // Floor 4 arrival anchor strictly at world (-242, 10.9, -176.5) facing South (-Z) into the room!
            homeFloor4LobbySpawn = CreateAnchor("HomeFloor4LobbySpawn", floor4.transform, new Vector3(0f, 0.10f, 5.5f), Quaternion.Euler(0f, 180f, 0f));

            // Floor 4 Elevator Corridor Bank on North wall (local Z = +6.90, facing South -Z into Floor 4)
            GameObject elev4To1Go = new GameObject("Station_HomeElevator4To1");
            elev4To1Go.transform.SetParent(floor4.transform, false);
            elev4To1Go.transform.localPosition = new Vector3(0f, 0f, 6.80f);
            CreateBox("Elev4_Frame", elev4To1Go.transform, new Vector3(0f, 1.48f, 0.44f), Quaternion.identity, new Vector3(2.40f, 2.96f, 0.16f), pal.WallGoldmoonNavy, false);
            CreateBox("Elev4_DoorL", elev4To1Go.transform, new Vector3(-0.48f, 1.32f, 0.36f), Quaternion.identity, new Vector3(0.92f, 2.60f, 0.08f), pal.ChromeMetal, false);
            CreateBox("Elev4_DoorR", elev4To1Go.transform, new Vector3( 0.48f, 1.32f, 0.36f), Quaternion.identity, new Vector3(0.92f, 2.60f, 0.08f), pal.ChromeMetal, false);
            CreateBox("Elev4_Seam", elev4To1Go.transform, new Vector3(0f, 1.32f, 0.31f), Quaternion.identity, new Vector3(0.03f, 2.58f, 0.02f), pal.DarkSteel, false);
            CreateBox("Elev4_Indicator", elev4To1Go.transform, new Vector3(0f, 3.16f, 0.35f), Quaternion.identity, new Vector3(1.65f, 0.36f, 0.08f), pal.DarkSteel, false);
            CreateBox("Elev4_GoldLine", elev4To1Go.transform, new Vector3(0f, 2.96f, 0.34f), Quaternion.identity, new Vector3(1.58f, 0.05f, 0.05f), pal.GoldGlow, false);
            CreateWorldSignText("Elev4_Label", elev4To1Go.transform, new Vector3(0f, 3.17f, 0.29f), Vector3.back, "TẦNG 4 ▼ TẦNG 1", 1.56f, 0.32f, 28, new Color(1.0f, 0.88f, 0.38f, 1f));
            CreateBox("Elev4_CallBtn", elev4To1Go.transform, new Vector3(-1.38f, 1.18f, 0.36f), Quaternion.identity, new Vector3(0.14f, 0.24f, 0.06f), pal.ScannerGlow, false);

            // Wire BOTH Home Elevator stations cross-linked to their opposite floor arrival anchors!
            ConfigureStation(elev1To4Go, StationType.HomeElevator1To4, "Thang máy Phú Đô — Lên Phòng 401 (Tầng 4)", 3.8f, false, arrivalAnchor: homeFloor4LobbySpawn);
            ConfigureStation(elev4To1Go, StationType.HomeElevator4To1, "Thang máy Phú Đô — Xuống Tầng 1 lấy xe", 3.4f, false, arrivalAnchor: homeFloor1LobbySpawn);

            // Bathroom tiled partition wall (NE corner: X in [+2.6, +6.8], Z in [+1.8, +7.3], open doorway Z in [+1.8, +3.6])
            CreateBox("BathPartition_West", floor4.transform, new Vector3(2.60f, 1.55f, 5.45f), Quaternion.identity, new Vector3(0.16f, 3.1f, 3.70f), pal.WallCream, true);
            CreateBox("BathPartition_Header", floor4.transform, new Vector3(2.60f, 2.95f, 2.70f), Quaternion.identity, new Vector3(0.16f, 0.70f, 1.90f), pal.WallCream, false);
            CreateBox("BathPartition_South", floor4.transform, new Vector3(4.75f, 1.55f, 1.80f), Quaternion.identity, new Vector3(4.25f, 3.1f, 0.16f), pal.WallCream, true);
            CreateBox("BathWallTile_East", floor4.transform, new Vector3(6.74f, 1.25f, 4.55f), Quaternion.identity, new Vector3(0.05f, 2.4f, 5.35f), pal.TileBath, false);
            CreateBox("BathWallTile_North", floor4.transform, new Vector3(4.70f, 1.25f, 7.22f), Quaternion.identity, new Vector3(4.05f, 2.4f, 0.05f), pal.TileBath, false);

            // Cozy Shoe Rack right beside Floor 4 elevator entry
            GameObject shoeRack = new GameObject("EntryShoeRack");
            shoeRack.transform.SetParent(floor4.transform, false);
            shoeRack.transform.localPosition = new Vector3(-2.35f, 0f, 6.85f);
            CreateBox("RackTop", shoeRack.transform, new Vector3(0f, 0.62f, 0f), Quaternion.identity, new Vector3(1.18f, 0.05f, 0.36f), pal.WoodOak, false);
            CreateBox("RackShelfMid", shoeRack.transform, new Vector3(0f, 0.34f, 0f), Quaternion.identity, new Vector3(1.12f, 0.04f, 0.32f), pal.WoodOak, false);
            CreateBox("RackShelfLow", shoeRack.transform, new Vector3(0f, 0.12f, 0f), Quaternion.identity, new Vector3(1.12f, 0.04f, 0.32f), pal.WoodOak, false);
            CreateBox("RackLeg_L", shoeRack.transform, new Vector3(-0.54f, 0.31f, 0f), Quaternion.identity, new Vector3(0.05f, 0.62f, 0.34f), pal.WoodDark, false);
            CreateBox("RackLeg_R", shoeRack.transform, new Vector3( 0.54f, 0.31f, 0f), Quaternion.identity, new Vector3(0.05f, 0.62f, 0.34f), pal.WoodDark, false);
            CreateBox("ShoePair1_L", shoeRack.transform, new Vector3(-0.32f, 0.18f, 0.02f), Quaternion.identity, new Vector3(0.11f, 0.08f, 0.24f), pal.DarkSteel, false);
            CreateBox("ShoePair1_R", shoeRack.transform, new Vector3(-0.18f, 0.18f, 0.02f), Quaternion.identity, new Vector3(0.11f, 0.08f, 0.24f), pal.DarkSteel, false);
            CreateBox("ShoePair2_L", shoeRack.transform, new Vector3( 0.16f, 0.18f, 0.02f), Quaternion.identity, new Vector3(0.10f, 0.07f, 0.22f), pal.FabricCoral, false);
            CreateBox("ShoePair2_R", shoeRack.transform, new Vector3( 0.30f, 0.18f, 0.02f), Quaternion.identity, new Vector3(0.10f, 0.07f, 0.22f), pal.FabricCoral, false);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "KeyTray", shoeRack.transform, new Vector3(0.32f, 0.67f, 0f), Quaternion.identity, new Vector3(0.22f, 0.025f, 0.22f), pal.GoldAccent);

            // Station 1: Kitchen Stove + Upper Cabinets + Tiled Backsplash + Gas Burners + Pan & Golden Sausages
            GameObject kitchenGo = new GameObject("Station_KitchenStove");
            kitchenGo.transform.SetParent(floor4.transform, false);
            kitchenGo.transform.localPosition = new Vector3(-5.55f, 0f, 3.0f);
            CreateBox("KitchenCounter", kitchenGo.transform, new Vector3(0f, 0.45f, 0f), Quaternion.identity, new Vector3(1.1f, 0.90f, 2.2f), pal.WoodOak, true);
            CreateBox("KitchenCounterTop", kitchenGo.transform, new Vector3(0.02f, 0.92f, 0f), Quaternion.identity, new Vector3(1.14f, 0.05f, 2.24f), pal.MarbleFloor, false);
            CreateBox("KitchenCabinetDoor_A", kitchenGo.transform, new Vector3(0.56f, 0.45f, -0.52f), Quaternion.identity, new Vector3(0.03f, 0.76f, 0.96f), pal.WallCream, false);
            CreateBox("KitchenCabinetDoor_B", kitchenGo.transform, new Vector3(0.56f, 0.45f,  0.52f), Quaternion.identity, new Vector3(0.03f, 0.76f, 0.96f), pal.WallCream, false);
            CreateBox("KitchenHandle_A", kitchenGo.transform, new Vector3(0.59f, 0.56f, -0.14f), Quaternion.identity, new Vector3(0.02f, 0.16f, 0.025f), pal.ChromeMetal, false);
            CreateBox("KitchenHandle_B", kitchenGo.transform, new Vector3(0.59f, 0.56f,  0.14f), Quaternion.identity, new Vector3(0.02f, 0.16f, 0.025f), pal.ChromeMetal, false);

            CreateBox("KitchenBacksplash", kitchenGo.transform, new Vector3(-1.18f, 1.44f, -1.5f), Quaternion.identity, new Vector3(0.05f, 0.96f, 5.0f), pal.BacksplashTile, false);
            CreateBox("UpperCabinet_Main", kitchenGo.transform, new Vector3(-0.92f, 2.30f, -1.45f), Quaternion.identity, new Vector3(0.58f, 0.84f, 4.6f), pal.WoodOak, false);
            CreateBox("UpperCabinet_Face1", kitchenGo.transform, new Vector3(-0.62f, 2.30f,  0.15f), Quaternion.identity, new Vector3(0.03f, 0.76f, 1.32f), pal.WallCream, false);
            CreateBox("UpperCabinet_Face2", kitchenGo.transform, new Vector3(-0.62f, 2.30f, -1.45f), Quaternion.identity, new Vector3(0.03f, 0.76f, 1.32f), pal.WallCream, false);
            CreateBox("UpperCabinet_Face3", kitchenGo.transform, new Vector3(-0.62f, 2.30f, -3.05f), Quaternion.identity, new Vector3(0.03f, 0.76f, 1.32f), pal.WallCream, false);
            CreateBox("UnderCabinetLed", kitchenGo.transform, new Vector3(-0.74f, 1.87f, -1.45f), Quaternion.identity, new Vector3(0.06f, 0.025f, 4.2f), pal.BrassGlow, false);
            CreateBox("RangeHood", kitchenGo.transform, new Vector3(-0.84f, 2.02f, 0.10f), Quaternion.identity, new Vector3(0.76f, 0.18f, 0.92f), pal.ChromeMetal, false);

            CreateBox("StoveTop", kitchenGo.transform, new Vector3(0.05f, 0.955f, 0.1f), Quaternion.identity, new Vector3(0.68f, 0.04f, 0.96f), pal.StoveDark, false);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "GasBurner_Front", kitchenGo.transform, new Vector3(0.05f, 0.985f, 0.10f), Quaternion.identity, new Vector3(0.28f, 0.014f, 0.28f), pal.ChromeMetal);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "GasBurner_Back", kitchenGo.transform, new Vector3(0.05f, 0.985f, -0.24f), Quaternion.identity, new Vector3(0.24f, 0.014f, 0.24f), pal.ChromeMetal);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "BurnerFlameGlow", kitchenGo.transform, new Vector3(0.05f, 0.992f, 0.10f), Quaternion.identity, new Vector3(0.22f, 0.008f, 0.22f), pal.LaptopScreenGlow);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "FryingPan", kitchenGo.transform, new Vector3(0.05f, 1.015f, 0.10f), Quaternion.identity, new Vector3(0.42f, 0.03f, 0.42f), pal.DarkSteel);
            CreateBox("PanHandle", kitchenGo.transform, new Vector3(0.32f, 1.03f, 0.10f), Quaternion.identity, new Vector3(0.28f, 0.03f, 0.04f), pal.DarkSteel, false);
            CreateDecorativePrimitive(PrimitiveType.Capsule, "Sausage_1", kitchenGo.transform, new Vector3(-0.02f, 1.045f, 0.02f), Quaternion.Euler(0f, 20f, 90f), new Vector3(0.058f, 0.125f, 0.058f), pal.SausageBrown);
            CreateDecorativePrimitive(PrimitiveType.Capsule, "Sausage_2", kitchenGo.transform, new Vector3(0.06f, 1.045f, 0.12f), Quaternion.Euler(0f, -15f, 90f), new Vector3(0.058f, 0.125f, 0.058f), pal.SausageBrown);
            CreateDecorativePrimitive(PrimitiveType.Capsule, "Sausage_3", kitchenGo.transform, new Vector3(0.11f, 1.045f, 0.21f), Quaternion.Euler(0f, 10f, 90f), new Vector3(0.058f, 0.125f, 0.058f), pal.SausageBrown);
            CreateBox("CuttingBoard", kitchenGo.transform, new Vector3(0.04f, 0.96f, -0.78f), Quaternion.identity, new Vector3(0.34f, 0.025f, 0.44f), pal.WoodFloorWarm, false);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "SpiceJar_A", kitchenGo.transform, new Vector3(-0.34f, 1.02f, -0.72f), Quaternion.identity, new Vector3(0.08f, 0.08f, 0.08f), pal.FabricCoral);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "SpiceJar_B", kitchenGo.transform, new Vector3(-0.34f, 1.02f, -0.88f), Quaternion.identity, new Vector3(0.08f, 0.08f, 0.08f), pal.FabricMint);
            ConfigureStation(kitchenGo, StationType.KitchenStove, "Bếp phòng 401 — Xúc xích & Cơm tối", 2.8f, false);

            // Station 2: Dish Sink
            GameObject sinkGo = new GameObject("Station_DishSink");
            sinkGo.transform.SetParent(floor4.transform, false);
            sinkGo.transform.localPosition = new Vector3(-5.55f, 0f, 0.0f);
            CreateBox("SinkCabinet", sinkGo.transform, new Vector3(0f, 0.45f, 0f), Quaternion.identity, new Vector3(1.1f, 0.90f, 2.0f), pal.WoodOak, true);
            CreateBox("SinkCounterTop", sinkGo.transform, new Vector3(0.02f, 0.92f, 0f), Quaternion.identity, new Vector3(1.14f, 0.05f, 2.04f), pal.MarbleFloor, false);
            CreateBox("SinkBasin", sinkGo.transform, new Vector3(0.05f, 0.945f, 0f), Quaternion.identity, new Vector3(0.65f, 0.04f, 0.90f), pal.ChromeMetal, false);
            CreateBox("FaucetStem", sinkGo.transform, new Vector3(-0.34f, 1.14f, 0f), Quaternion.identity, new Vector3(0.06f, 0.36f, 0.06f), pal.ChromeMetal, false);
            CreateBox("FaucetSpout", sinkGo.transform, new Vector3(-0.20f, 1.30f, 0f), Quaternion.identity, new Vector3(0.28f, 0.05f, 0.05f), pal.ChromeMetal, false);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "DishSoapBottle", sinkGo.transform, new Vector3(-0.28f, 1.04f, 0.56f), Quaternion.identity, new Vector3(0.08f, 0.10f, 0.08f), pal.FabricMint);
            ConfigureStation(sinkGo, StationType.DishSink, "Bồn rửa bát", 2.7f, false);

            // Brushed-silver 2-door Refrigerator beside kitchen
            GameObject fridgeGo = new GameObject("HomeRefrigerator");
            fridgeGo.transform.SetParent(floor4.transform, false);
            fridgeGo.transform.localPosition = new Vector3(-6.15f, 0f, -2.35f);
            CreateBox("FridgeBody", fridgeGo.transform, new Vector3(0f, 0.95f, 0f), Quaternion.identity, new Vector3(0.86f, 1.90f, 0.88f), pal.FridgeSilver, true);
            CreateBox("FridgeSeam", fridgeGo.transform, new Vector3(0.44f, 1.24f, 0f), Quaternion.identity, new Vector3(0.02f, 0.025f, 0.86f), pal.DarkSteel, false);
            CreateBox("FridgeHandle_Upper", fridgeGo.transform, new Vector3(0.46f, 1.50f, -0.30f), Quaternion.identity, new Vector3(0.03f, 0.34f, 0.035f), pal.ChromeMetal, false);
            CreateBox("FridgeHandle_Lower", fridgeGo.transform, new Vector3(0.46f, 0.94f, -0.30f), Quaternion.identity, new Vector3(0.03f, 0.42f, 0.035f), pal.ChromeMetal, false);
            CreateBox("FridgeNote_A", fridgeGo.transform, new Vector3(0.445f, 1.58f, 0.14f), Quaternion.identity, new Vector3(0.01f, 0.14f, 0.14f), pal.FabricOchre, false);
            CreateBox("FridgeNote_B", fridgeGo.transform, new Vector3(0.445f, 1.42f, 0.22f), Quaternion.identity, new Vector3(0.01f, 0.12f, 0.12f), pal.FabricCoral, false);

            // Station 2B: Bình lọc nước uống Phú Đô (StationType.WaterDispenser, radius 3.2m)
            BuildWaterDispenser(
                "Station_HomeWaterDispenser",
                floor4.transform,
                new Vector3(-6.0f, 0f, -4.35f),
                Quaternion.Euler(0f, 90f, 0f),
                "Bình lọc nước uống Phú Đô",
                3.2f,
                pal);

            // Station 3: Dining Table + Plates + Ceramic Cups + 2 Chairs
            GameObject diningGo = new GameObject("Station_DiningTable");
            diningGo.transform.SetParent(floor4.transform, false);
            diningGo.transform.localPosition = new Vector3(-2.0f, 0f, -2.0f);
            CreateBox("TableTop", diningGo.transform, new Vector3(0f, 0.78f, 0f), Quaternion.identity, new Vector3(1.55f, 0.08f, 1.05f), pal.WoodOak, true);
            CreateBox("Leg1", diningGo.transform, new Vector3(-0.68f, 0.39f, -0.42f), Quaternion.identity, new Vector3(0.08f, 0.78f, 0.08f), pal.WoodDark, false);
            CreateBox("Leg2", diningGo.transform, new Vector3( 0.68f, 0.39f, -0.42f), Quaternion.identity, new Vector3(0.08f, 0.78f, 0.08f), pal.WoodDark, false);
            CreateBox("Leg3", diningGo.transform, new Vector3(-0.68f, 0.39f,  0.42f), Quaternion.identity, new Vector3(0.08f, 0.78f, 0.08f), pal.WoodDark, false);
            CreateBox("Leg4", diningGo.transform, new Vector3( 0.68f, 0.39f,  0.42f), Quaternion.identity, new Vector3(0.08f, 0.78f, 0.08f), pal.WoodDark, false);
            CreateSimpleChair("Chair_A", diningGo.transform, new Vector3(0f, 0f, -0.82f), Quaternion.identity, pal.WoodDark, pal.FabricCream);
            CreateSimpleChair("Chair_B", diningGo.transform, new Vector3(0f, 0f,  0.82f), Quaternion.Euler(0f, 180f, 0f), pal.WoodDark, pal.FabricCream);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "Plate_A", diningGo.transform, new Vector3(-0.36f, 0.835f,  0.04f), Quaternion.identity, new Vector3(0.28f, 0.015f, 0.28f), pal.CeramicWhite);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "Plate_B", diningGo.transform, new Vector3( 0.36f, 0.835f, -0.04f), Quaternion.identity, new Vector3(0.28f, 0.015f, 0.28f), pal.CeramicWhite);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "Cup_A", diningGo.transform, new Vector3(-0.16f, 0.875f,  0.24f), Quaternion.identity, new Vector3(0.085f, 0.055f, 0.085f), pal.FabricSky);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "Cup_B", diningGo.transform, new Vector3( 0.16f, 0.875f, -0.24f), Quaternion.identity, new Vector3(0.085f, 0.055f, 0.085f), pal.FabricCoral);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "CenterVase", diningGo.transform, new Vector3(0f, 0.90f, 0f), Quaternion.identity, new Vector3(0.10f, 0.08f, 0.10f), pal.CeramicWhite);
            CreateDecorativePrimitive(PrimitiveType.Sphere, "CenterFlower", diningGo.transform, new Vector3(0f, 1.02f, 0f), Quaternion.identity, new Vector3(0.16f, 0.12f, 0.16f), pal.FoliageB);
            ConfigureStation(diningGo, StationType.DiningTable, "Bàn ăn cùng Linh", 2.8f, false);

            // Station 4: Tiled Bathroom — REAL Working Reflection Mirror + Ceramic Sink + Toothbrush Cup + Shower
            // interactRadius STRICTLY 1.85f so player must walk into the bathroom beside the sink to interact!
            GameObject bathGo = new GameObject("Station_BathroomSink");
            bathGo.transform.SetParent(floor4.transform, false);
            bathGo.transform.localPosition = new Vector3(5.35f, 0f, 4.55f);

            CreateBox("Vanity", bathGo.transform, new Vector3(1.02f, 0.44f, 0f), Quaternion.identity, new Vector3(0.66f, 0.88f, 1.45f), pal.WallOfficeLight, true);
            CreateBox("WashBasin", bathGo.transform, new Vector3(0.96f, 0.91f, 0f), Quaternion.identity, new Vector3(0.48f, 0.07f, 0.72f), pal.CeramicWhite, false);
            CreateBox("BathFaucet", bathGo.transform, new Vector3(1.18f, 1.02f, 0f), Quaternion.identity, new Vector3(0.14f, 0.16f, 0.05f), pal.ChromeMetal, false);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "ToothbrushCup", bathGo.transform, new Vector3(1.10f, 0.96f, 0.48f), Quaternion.identity, new Vector3(0.085f, 0.06f, 0.085f), pal.CeramicWhite);
            CreateBox("Toothbrush_Blue", bathGo.transform, new Vector3(1.09f, 1.05f, 0.46f), Quaternion.Euler(10f, 0f, 8f), new Vector3(0.016f, 0.16f, 0.016f), pal.WaterColdBlue, false);
            CreateBox("Toothbrush_Coral", bathGo.transform, new Vector3(1.11f, 1.05f, 0.50f), Quaternion.Euler(-12f, 0f, -6f), new Vector3(0.016f, 0.16f, 0.016f), pal.FabricCoral, false);

            // Real Working Reflection Mirror right above the sink (front normal faces West -X straight at the player!)
            CreateBox("MirrorFrame", bathGo.transform, new Vector3(1.33f, 1.64f, 0f), Quaternion.identity, new Vector3(0.05f, 1.12f, 1.06f), pal.ChromeMetal, false);
            GameObject mirrorQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            mirrorQuad.name = "BathroomMirror";
            mirrorQuad.transform.SetParent(bathGo.transform, false);
            mirrorQuad.transform.localPosition = new Vector3(1.295f, 1.64f, 0f);
            // Built-in Quad faces local -Z; rotating +90 deg around Y makes local -Z face West (-X) straight toward player!
            mirrorQuad.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            mirrorQuad.transform.localScale = new Vector3(0.96f, 1.02f, 1f);
            mirrorQuad.GetComponent<Renderer>().sharedMaterial = pal.MirrorGlass;
            Collider mirrorCol = mirrorQuad.GetComponent<Collider>();
            if (mirrorCol != null) Object.DestroyImmediate(mirrorCol);
            BathroomMirrorController mirrorCtrl = mirrorQuad.AddComponent<BathroomMirrorController>();
            mirrorCtrl.ConfigureFacingNormal(Vector3.back);
            EditorUtility.SetDirty(mirrorCtrl);
            CreateBox("MirrorLightBar", bathGo.transform, new Vector3(1.24f, 2.28f, 0f), Quaternion.identity, new Vector3(0.12f, 0.06f, 0.88f), pal.CeilingPanelGlow, false);

            // Shower enclosure & towel rack
            CreateBox("ShowerRod", bathGo.transform, new Vector3(-0.30f, 2.24f, 1.55f), Quaternion.identity, new Vector3(2.8f, 0.035f, 0.035f), pal.ChromeMetal, false);
            CreateBox("ShowerGlass", bathGo.transform, new Vector3(0.35f, 1.15f, 1.55f), Quaternion.identity, new Vector3(1.55f, 2.15f, 0.04f), pal.GlassClear, false);
            CreateBox("ShowerCurtain_A", bathGo.transform, new Vector3(-0.85f, 1.15f, 1.55f), Quaternion.identity, new Vector3(0.54f, 2.08f, 0.05f), pal.CurtainSheer, false);
            CreateBox("ShowerCurtain_B", bathGo.transform, new Vector3(-0.55f, 1.15f, 1.52f), Quaternion.identity, new Vector3(0.30f, 2.08f, 0.06f), pal.FabricSky, false);
            CreateBox("ShowerHeadPipe", bathGo.transform, new Vector3(1.22f, 1.80f, 2.20f), Quaternion.identity, new Vector3(0.05f, 1.1f, 0.05f), pal.ChromeMetal, false);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "ShowerHead", bathGo.transform, new Vector3(1.04f, 2.30f, 2.20f), Quaternion.Euler(0f, 0f, 35f), new Vector3(0.18f, 0.03f, 0.18f), pal.ChromeMetal);
            CreateBox("TowelRackBar", bathGo.transform, new Vector3(-2.62f, 1.32f, 0.45f), Quaternion.identity, new Vector3(0.08f, 0.03f, 0.72f), pal.ChromeMetal, false);
            CreateBox("Towel_Coral", bathGo.transform, new Vector3(-2.58f, 1.06f, 0.25f), Quaternion.identity, new Vector3(0.06f, 0.54f, 0.28f), pal.FabricCoral, false);
            CreateBox("Towel_Cream", bathGo.transform, new Vector3(-2.58f, 1.08f, 0.62f), Quaternion.identity, new Vector3(0.06f, 0.50f, 0.26f), pal.FabricCream, false);
            ConfigureStation(bathGo, StationType.BathroomSink, "Phòng tắm — Đánh răng & Tắm rửa", 1.85f, false);

            // Station 5: Cozy Double Bed with Headboard + 2 Pillows + Folded Blanket + Bedside Lamp
            GameObject bedGo = new GameObject("Station_Bed");
            bedGo.transform.SetParent(floor4.transform, false);
            bedGo.transform.localPosition = new Vector3(3.8f, 0f, -3.5f);
            CreateBox("BedFrame", bedGo.transform, new Vector3(0f, 0.22f, 0f), Quaternion.identity, new Vector3(2.15f, 0.44f, 2.35f), pal.WoodOak, true);
            CreateBox("Headboard", bedGo.transform, new Vector3(0f, 0.88f, -1.12f), Quaternion.identity, new Vector3(2.22f, 1.18f, 0.14f), pal.WoodDark, false);
            CreateBox("HeadboardCushion", bedGo.transform, new Vector3(0f, 0.94f, -1.03f), Quaternion.identity, new Vector3(1.96f, 0.62f, 0.08f), pal.RugWarm, false);
            CreateBox("Mattress", bedGo.transform, new Vector3(0f, 0.50f, 0.02f), Quaternion.identity, new Vector3(2.00f, 0.22f, 2.15f), pal.FabricCream, false);
            CreateBox("BlanketCoral", bedGo.transform, new Vector3(0f, 0.56f, 0.38f), Quaternion.identity, new Vector3(2.04f, 0.14f, 1.36f), pal.FabricCoral, false);
            CreateBox("FoldedFootThrow", bedGo.transform, new Vector3(0f, 0.64f, 0.82f), Quaternion.identity, new Vector3(2.06f, 0.07f, 0.44f), pal.FabricOchre, false);
            CreateBox("Pillow_L", bedGo.transform, new Vector3(-0.48f, 0.69f, -0.76f), Quaternion.Euler(10f, 0f, 0f), new Vector3(0.70f, 0.18f, 0.44f), pal.FabricCream, false);
            CreateBox("Pillow_R", bedGo.transform, new Vector3( 0.48f, 0.69f, -0.76f), Quaternion.Euler(10f, 0f, 0f), new Vector3(0.70f, 0.18f, 0.44f), pal.FabricCream, false);
            CreateBox("Nightstand", bedGo.transform, new Vector3(-1.42f, 0.28f, -0.82f), Quaternion.identity, new Vector3(0.55f, 0.56f, 0.55f), pal.WoodDark, false);
            CreateBox("NightstandDrawer", bedGo.transform, new Vector3(-1.42f, 0.36f, -0.53f), Quaternion.identity, new Vector3(0.46f, 0.22f, 0.03f), pal.WoodOak, false);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "LampBase", bedGo.transform, new Vector3(-1.42f, 0.60f, -0.82f), Quaternion.identity, new Vector3(0.16f, 0.04f, 0.16f), pal.GoldAccent);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "LampStem", bedGo.transform, new Vector3(-1.42f, 0.72f, -0.82f), Quaternion.identity, new Vector3(0.03f, 0.10f, 0.03f), pal.GoldAccent);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "LampShade", bedGo.transform, new Vector3(-1.42f, 0.90f, -0.82f), Quaternion.identity, new Vector3(0.30f, 0.22f, 0.30f), pal.BrassGlow);
            ConfigureStation(bedGo, StationType.Bed, "Giường ngủ", 2.9f, false);

            // Indoor cozy plants
            BuildPottedPlant(floor4.transform, "HomeLivingPlant", new Vector3(5.8f, 0.04f, -4.9f), pal);
            BuildPottedPlant(floor4.transform, "HomeWindowPlant", new Vector3(-5.9f, 0.04f, 6.4f), pal);

            // Linh Anchor Transforms on Floor 4 (Y = 10.90m!)
            homeKitchenPoint = CreateAnchor("Linh_HomeKitchenPoint", floor4.transform, new Vector3(-4.2f, 0.10f, 3.0f), Quaternion.Euler(0f, -90f, 0f));
            homeDiningPoint = CreateAnchor("Linh_HomeDiningPoint", floor4.transform, new Vector3(-0.8f, 0.10f, -2.0f), Quaternion.Euler(0f, -90f, 0f));
            homeDoorPoint = CreateAnchor("Linh_HomeDoorPoint", floor4.transform, new Vector3(1.5f, 0.10f, 5.4f), Quaternion.Euler(0f, 180f, 0f));
        }

        private static void BuildAcOutdoorUnit(string name, Transform parent, Vector3 localPos, Quaternion localRot, WorldPalette pal)
        {
            GameObject ac = new GameObject(name);
            ac.transform.SetParent(parent, false);
            ac.transform.localPosition = localPos;
            ac.transform.localRotation = localRot;

            CreateBox("AcHousing", ac.transform, Vector3.zero, Quaternion.identity, new Vector3(0.76f, 0.54f, 0.30f), pal.AcUnitWhite, false);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "AcFanGrille", ac.transform, new Vector3(-0.12f, 0f, 0.155f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.38f, 0.02f, 0.38f), pal.DarkSteel);
            CreateBox("AcBracketL", ac.transform, new Vector3(-0.28f, -0.32f, -0.04f), Quaternion.identity, new Vector3(0.06f, 0.14f, 0.34f), pal.ChromeMetal, false);
            CreateBox("AcBracketR", ac.transform, new Vector3( 0.28f, -0.32f, -0.04f), Quaternion.identity, new Vector3(0.06f, 0.14f, 0.34f), pal.ChromeMetal, false);
        }

        // ------------------------------------------------------------------
        // 3A. Deep Winding Ngõ 147 Phú Đô -> Phố Phú Đô -> Mini Chợ Phú Đô
        // ------------------------------------------------------------------

        private static void BuildNgo147AndPhoPhuDoVillage(Transform parent, WorldPalette pal)
        {
            GameObject alleyRoot = new GameObject("Village_Ngo147_And_PhoPhuDo");
            alleyRoot.transform.SetParent(parent, false);

            Material[] wallMats =
            {
                pal.WallCream,
                pal.WallPlasterWarm,
                pal.FabricOchre,
                pal.FabricMint,
                pal.FabricSky,
                pal.RoofTerracotta
            };
            Material[] shutterMats =
            {
                pal.WallGoldmoonNavy,
                pal.WoodDark,
                pal.PetrolimexBlue,
                pal.PhoRed,
                pal.FoliageA
            };
            Material[] roofMats =
            {
                pal.RoofTerracotta,
                pal.PetrolimexBlue,
                pal.DarkSteel,
                pal.WoodOak
            };

            // 1. Cozy Village Curbs bordering Leg 1, Leg 2, and Leg 3 (visual-only, zero colliders so bikes glide cleanly!)
            CreateBox("Curb_Leg1_N", alleyRoot.transform, new Vector3(-227.5f, 0.032f, -164.45f), Quaternion.identity, new Vector3(44.0f, 0.064f, 0.55f), pal.SidewalkStone, false);
            CreateBox("Curb_Leg1_S", alleyRoot.transform, new Vector3(-215.5f, 0.032f, -171.55f), Quaternion.identity, new Vector3(36.0f, 0.064f, 0.55f), pal.SidewalkStone, false);
            CreateBox("Curb_Leg2_W", alleyRoot.transform, new Vector3(-205.55f, 0.032f, -149.0f), Quaternion.identity, new Vector3(0.55f, 0.064f, 26.0f), pal.SidewalkStone, false);
            CreateBox("Curb_Leg2_E", alleyRoot.transform, new Vector3(-198.45f, 0.032f, -154.5f), Quaternion.identity, new Vector3(0.55f, 0.064f, 30.0f), pal.SidewalkStone, false);
            CreateBox("Curb_Leg3_N", alleyRoot.transform, new Vector3(-181.5f, 0.032f, -130.85f), Quaternion.identity, new Vector3(42.0f, 0.064f, 0.65f), pal.SidewalkStone, false);
            CreateBox("Curb_Leg3_S", alleyRoot.transform, new Vector3(-169.5f, 0.032f, -139.15f), Quaternion.identity, new Vector3(46.0f, 0.064f, 0.65f), pal.SidewalkStone, false);

            // 2. Cozy Village Houses nestling Nhà trọ 4 tầng (-242, 0, -182) & closing West dead-end of Ngõ 147
            BuildNgo147TubeHouse(alleyRoot.transform, "Ngo147_WestEndHouse", new Vector3(-255.0f, 0f, -168.0f), 90f, new Vector3(9.0f, 12.6f, 8.6f), pal.WallPlasterWarm, pal.RoofTerracotta, pal.WoodDark, pal, true);
            BuildNgo147TubeHouse(alleyRoot.transform, "Ngo147_HomeWestFlank", new Vector3(-255.0f, 0f, -180.5f), 90f, new Vector3(10.0f, 11.8f, 8.6f), pal.WallCream, pal.PetrolimexBlue, pal.WallGoldmoonNavy, pal, false);
            BuildNgo147TubeHouse(alleyRoot.transform, "Ngo147_HomeBack_W", new Vector3(-248.0f, 0f, -195.0f), 0f, new Vector3(9.0f, 13.0f, 9.0f), pal.FabricOchre, pal.RoofTerracotta, pal.WoodDark, pal, false);
            BuildNgo147TubeHouse(alleyRoot.transform, "Ngo147_HomeBack_E", new Vector3(-237.0f, 0f, -195.0f), 0f, new Vector3(9.5f, 11.6f, 9.0f), pal.FabricMint, pal.DarkSteel, pal.WallGoldmoonNavy, pal, false);

            // 3. Leg 1 (Ngõ 147 Eastbound: (-246,-168) -> (-202,-168)) tightly flanked on BOTH North & South sides!
            // North row (facing South -Z across from Home & bikes, stopping at X=-223.6 so Corner 1 has generous turn bevel)
            float[] leg1NorthXs = { -246.4f, -238.8f, -231.2f, -223.6f };
            for (int i = 0; i < leg1NorthXs.Length; i++)
            {
                float h = 10.6f + ((i * 5 + 1) % 3) * 1.7f;
                BuildNgo147TubeHouse(
                    alleyRoot.transform,
                    $"Ngo147_Leg1_North_{i + 1}",
                    new Vector3(leg1NorthXs[i], 0f, -158.4f),
                    180f,
                    new Vector3(7.0f, h, 9.0f),
                    wallMats[i % wallMats.Length],
                    roofMats[i % roofMats.Length],
                    shutterMats[i % shutterMats.Length],
                    pal,
                    addCurbPlant: true);
            }

            // South row east of Home (facing North +Z)
            float[] leg1SouthXs = { -230.2f, -222.8f, -215.4f, -208.0f, -200.6f };
            for (int i = 0; i < leg1SouthXs.Length; i++)
            {
                float h = 11.0f + ((i * 7 + 2) % 3) * 1.6f;
                BuildNgo147TubeHouse(
                    alleyRoot.transform,
                    $"Ngo147_Leg1_South_{i + 1}",
                    new Vector3(leg1SouthXs[i], 0f, -177.8f),
                    0f,
                    new Vector3(6.8f, h, 9.0f),
                    wallMats[(i + 2) % wallMats.Length],
                    roofMats[(i + 1) % roofMats.Length],
                    shutterMats[(i + 1) % shutterMats.Length],
                    pal,
                    addCurbPlant: true);
            }

            // 4. Leg 2 (Ngõ 147 Northbound: (-202,-168) -> (-202,-135))
            // West row (facing East +X; leaves 5.7m inside bevel at Corner 1 so turning North is effortless!)
            float[] leg2WestZs = { -155.5f, -147.8f, -140.1f, -132.4f };
            for (int i = 0; i < leg2WestZs.Length; i++)
            {
                float h = 11.2f + ((i * 3 + 1) % 3) * 1.5f;
                BuildNgo147TubeHouse(
                    alleyRoot.transform,
                    $"Ngo147_Leg2_West_{i + 1}",
                    new Vector3(-211.6f, 0f, leg2WestZs[i]),
                    90f,
                    new Vector3(7.1f, h, 8.6f),
                    wallMats[(i + 1) % wallMats.Length],
                    roofMats[(i + 2) % roofMats.Length],
                    shutterMats[(i + 2) % shutterMats.Length],
                    pal,
                    addCurbPlant: true);
            }

            // East row (facing West -X; Z=-168 closes East T-bend of Leg 1 so Cổng Làng is 100% hidden from doorstep!)
            float[] leg2EastZs = { -168.0f, -160.2f, -152.4f, -144.8f };
            for (int i = 0; i < leg2EastZs.Length; i++)
            {
                float h = 11.4f + ((i * 5) % 3) * 1.6f;
                BuildNgo147TubeHouse(
                    alleyRoot.transform,
                    $"Ngo147_Leg2_East_{i + 1}",
                    new Vector3(-192.4f, 0f, leg2EastZs[i]),
                    -90f,
                    new Vector3(7.2f, h, 8.6f),
                    wallMats[(i + 3) % wallMats.Length],
                    roofMats[i % roofMats.Length],
                    shutterMats[(i + 3) % shutterMats.Length],
                    pal,
                    addCurbPlant: i != 0);
            }

            // 5. Leg 3 (Phố Phú Đô Eastbound: (-202,-135) -> (-150,-135)) + Vibrant Mini Chợ Phú Đô!
            // North row (facing South -Z; stops at X=-167.5 leaving generous 8.4m turn bevel into Leg 4!)
            float[] leg3NorthXs = { -201.5f, -193.0f, -184.5f, -176.0f, -167.5f };
            for (int i = 0; i < leg3NorthXs.Length; i++)
            {
                float h = 11.6f + ((i * 4 + 1) % 3) * 1.8f;
                BuildNgo147TubeHouse(
                    alleyRoot.transform,
                    $"PhoPhuDo_Leg3_North_{i + 1}",
                    new Vector3(leg3NorthXs[i], 0f, -124.4f),
                    180f,
                    new Vector3(7.8f, h, 9.0f),
                    wallMats[(i + 4) % wallMats.Length],
                    roofMats[(i + 1) % roofMats.Length],
                    shutterMats[i % shutterMats.Length],
                    pal,
                    addCurbPlant: false);
            }

            // South row (facing North +Z; closes Corner 3 South edge at X=-148.5)
            float[] leg3SouthXs = { -182.5f, -174.0f, -165.5f, -157.0f, -148.5f };
            for (int i = 0; i < leg3SouthXs.Length; i++)
            {
                float h = 11.2f + ((i * 5 + 2) % 3) * 1.7f;
                BuildNgo147TubeHouse(
                    alleyRoot.transform,
                    $"PhoPhuDo_Leg3_South_{i + 1}",
                    new Vector3(leg3SouthXs[i], 0f, -145.8f),
                    0f,
                    new Vector3(7.8f, h, 9.0f),
                    wallMats[(i + 1) % wallMats.Length],
                    roofMats[(i + 2) % roofMats.Length],
                    shutterMats[(i + 2) % shutterMats.Length],
                    pal,
                    addCurbPlant: false);
            }

            // 6. Overhead Alley Lamp Poles & Hanoi Power-Wire Accents (zero colliders!)
            float[] leg1LampXs = { -243.5f, -229.0f, -214.5f };
            for (int i = 0; i < leg1LampXs.Length; i++)
            {
                BuildAlleyLampPole(alleyRoot.transform, $"Ngo147_Leg1_Lamp_{i + 1}", new Vector3(leg1LampXs[i], 0f, -163.7f), 180f, 8.8f, pal);
            }
            float[] leg2LampZs = { -160.5f, -146.5f };
            for (int i = 0; i < leg2LampZs.Length; i++)
            {
                BuildAlleyLampPole(alleyRoot.transform, $"Ngo147_Leg2_Lamp_{i + 1}", new Vector3(-197.5f, 0f, leg2LampZs[i]), -90f, 8.8f, pal);
            }
            float[] leg3LampXs = { -191.5f, -175.5f, -159.5f };
            for (int i = 0; i < leg3LampXs.Length; i++)
            {
                BuildAlleyLampPole(alleyRoot.transform, $"PhoPhuDo_Leg3_Lamp_{i + 1}", new Vector3(leg3LampXs[i], 0f, -129.9f), 180f, 10.2f, pal);
            }

            // 7. Sidewalk Trà Đá Stall along Leg 2 East sidewalk + Corner 1 cozy potted tree (zero colliders!)
            BuildSidewalkTraDaStall(alleyRoot.transform, "Ngo147_TraDaStall_Leg2", new Vector3(-197.5f, 0f, -155.5f), -90f, pal);
            BuildSidewalkTraDaStall(alleyRoot.transform, "Ngo147_TraDaStall_Corner1", new Vector3(-212.0f, 0f, -162.4f), 180f, pal);
            BuildStreetShadeTree(alleyRoot.transform, "Ngo147_Corner1_Tree", new Vector3(-216.0f, 0f, -162.2f), 0.78f, pal);

            // 8. Decorative Parked NPC Scooters tucked tight at alley curbs (zero colliders!)
            BuildCurbNpcScooter(alleyRoot.transform, "AlleyNpcScooter_1", new Vector3(-231.0f, 0f, -163.65f), 85f, pal.FabricSky, pal);
            BuildCurbNpcScooter(alleyRoot.transform, "AlleyNpcScooter_2", new Vector3(-223.8f, 0f, -163.65f), 96f, pal.FabricCoral, pal);
            BuildCurbNpcScooter(alleyRoot.transform, "AlleyNpcScooter_3", new Vector3(-221.5f, 0f, -172.45f), -84f, pal.FabricMint, pal);
            BuildCurbNpcScooter(alleyRoot.transform, "AlleyNpcScooter_4", new Vector3(-206.45f, 0f, -148.5f), 174f, pal.ShopAmber, pal);
            BuildCurbNpcScooter(alleyRoot.transform, "AlleyNpcScooter_5", new Vector3(-197.55f, 0f, -146.0f), -6f, pal.WallCream, pal);

            // 9. Vibrant Mini Chợ Phú Đô Colorful Awnings & Market Stalls lining Leg 3 Phố Phú Đô (zero colliders!)
            Material[] awningMats = { pal.PhoRed, pal.PetrolimexBlue, pal.ShopAmber, pal.FabricMint, pal.FabricCoral };
            float[] marketNorthXs = { -193.0f, -184.5f, -176.0f, -167.5f };
            for (int i = 0; i < marketNorthXs.Length; i++)
            {
                BuildMiniMarketStall(
                    alleyRoot.transform,
                    $"ChoPhuDo_StallN_{i + 1}",
                    new Vector3(marketNorthXs[i], 0f, -130.05f),
                    180f,
                    awningMats[i % awningMats.Length],
                    awningMats[(i + 2) % awningMats.Length],
                    pal);
            }

            float[] marketSouthXs = { -182.5f, -174.0f, -165.5f, -157.0f };
            for (int i = 0; i < marketSouthXs.Length; i++)
            {
                BuildMiniMarketStall(
                    alleyRoot.transform,
                    $"ChoPhuDo_StallS_{i + 1}",
                    new Vector3(marketSouthXs[i], 0f, -139.95f),
                    0f,
                    awningMats[(i + 1) % awningMats.Length],
                    awningMats[(i + 3) % awningMats.Length],
                    pal);
            }

            // Crisp Chợ Phú Đô market entrance banner arch spanning high overhead at X = -188 (Y = 4.6m, zero colliders!)
            GameObject marketBanner = new GameObject("ChoPhuDo_OverheadBanner");
            marketBanner.transform.SetParent(alleyRoot.transform, false);
            marketBanner.transform.position = new Vector3(-188.5f, 0f, -135.0f);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "PoleN", marketBanner.transform, new Vector3(0f, 2.5f,  4.45f), Quaternion.identity, new Vector3(0.12f, 2.5f, 0.12f), pal.DarkSteel);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "PoleS", marketBanner.transform, new Vector3(0f, 2.5f, -4.45f), Quaternion.identity, new Vector3(0.12f, 2.5f, 0.12f), pal.DarkSteel);
            CreateBox("BannerBoard", marketBanner.transform, new Vector3(0f, 4.75f, 0f), Quaternion.identity, new Vector3(0.16f, 0.85f, 9.0f), pal.PhoRed, false);
            CreateBox("BannerGoldTrim", marketBanner.transform, new Vector3(0f, 4.30f, 0f), Quaternion.identity, new Vector3(0.18f, 0.08f, 9.0f), pal.GoldGlow, false);
            CreateWorldSignText("BannerText_W", marketBanner.transform, new Vector3(-0.10f, 4.76f, 0f), Vector3.left, "CHỢ PHÚ ĐÔ — BÚN PHÚ ĐÔ HÀ NỘI", 7.8f, 0.64f, 42, new Color(1.0f, 0.90f, 0.42f, 1f));
            CreateWorldSignText("BannerText_E", marketBanner.transform, new Vector3( 0.10f, 4.76f, 0f), Vector3.right, "CHỢ PHÚ ĐÔ — NGÕ 147 PHÚ ĐÔ", 7.8f, 0.64f, 42, new Color(1.0f, 0.90f, 0.42f, 1f));
        }

        private static void BuildNgo147TubeHouse(
            Transform parent,
            string name,
            Vector3 worldPos,
            float yYaw,
            Vector3 size,
            Material wallMat,
            Material roofMat,
            Material shutterMat,
            WorldPalette pal,
            bool addCurbPlant)
        {
            GameObject house = new GameObject(name);
            house.transform.SetParent(parent, false);
            house.transform.position = worldPos;
            house.transform.rotation = Quaternion.Euler(0f, yYaw, 0f);

            // Single clean BoxCollider strictly on main house body
            CreateBox("Body", house.transform, new Vector3(0f, size.y * 0.5f, 0f), Quaternion.identity, size, wallMat, true);
            CreateBox("RoofCap", house.transform, new Vector3(0f, size.y + 0.28f, 0f), Quaternion.identity, new Vector3(size.x + 0.28f, 0.56f, size.z + 0.28f), roofMat, false);

            float frontZ = size.z * 0.5f;

            // Ground-floor Hanoi rolling metal gate + colorful storefront awning
            CreateBox("GroundShutterDoor", house.transform, new Vector3(0f, 1.42f, frontZ + 0.04f), Quaternion.identity, new Vector3(size.x * 0.64f, 2.76f, 0.08f), pal.GarageConcrete, false);
            CreateBox("GroundDoorHeader", house.transform, new Vector3(0f, 2.86f, frontZ + 0.08f), Quaternion.identity, new Vector3(size.x * 0.72f, 0.20f, 0.14f), shutterMat, false);
            CreateBox("GroundAwning", house.transform, new Vector3(0f, 3.16f, frontZ + 0.55f), Quaternion.Euler(14f, 0f, 0f), new Vector3(size.x * 0.90f, 0.12f, 1.25f), roofMat, false);

            // Upper stories: recessed windows, traditional Vietnamese side shutters, balconies & AC units
            int floors = Mathf.Max(2, Mathf.FloorToInt(size.y / 3.3f));
            for (int f = 1; f < Mathf.Min(floors, 5); f++)
            {
                float by = f * 3.3f;
                if (by + 1.3f >= size.y) break;

                CreateBox($"BalconySlab_{f}", house.transform, new Vector3(0f, by, frontZ + 0.36f), Quaternion.identity, new Vector3(size.x * 0.78f, 0.16f, 0.74f), pal.WallCream, false);
                CreateBox($"BalconyRail_{f}", house.transform, new Vector3(0f, by + 0.44f, frontZ + 0.68f), Quaternion.identity, new Vector3(size.x * 0.76f, 0.72f, 0.06f), pal.DarkSteel, false);
                CreateBox($"WindowGlass_{f}", house.transform, new Vector3(0f, by + 1.15f, frontZ + 0.04f), Quaternion.identity, new Vector3(size.x * 0.42f, 1.45f, 0.06f), pal.GlassTintBlue, false);
                // Flanking wooden/louvre shutters
                float sx = size.x * 0.26f;
                CreateBox($"ShutterL_{f}", house.transform, new Vector3(-sx, by + 1.15f, frontZ + 0.06f), Quaternion.identity, new Vector3(0.42f, 1.45f, 0.07f), shutterMat, false);
                CreateBox($"ShutterR_{f}", house.transform, new Vector3( sx, by + 1.15f, frontZ + 0.06f), Quaternion.identity, new Vector3(0.42f, 1.45f, 0.07f), shutterMat, false);

                if (f == 1)
                {
                    BuildAcOutdoorUnit($"AC_{f}", house.transform, new Vector3(size.x * 0.34f, by + 2.05f, frontZ + 0.18f), Quaternion.identity, pal);
                }
            }

            if (addCurbPlant)
            {
                BuildPottedPlant(house.transform, "FrontPlant", new Vector3(size.x * 0.36f, 0.02f, frontZ + 0.46f), pal);
            }
        }

        private static void BuildAlleyLampPole(Transform parent, string name, Vector3 pos, float yawDeg, float wireSpanMeters, WorldPalette pal)
        {
            GameObject pole = new GameObject(name);
            pole.transform.SetParent(parent, false);
            pole.transform.position = pos;
            pole.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

            // Zero colliders so riders never snag in tight alleys!
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "Pole", pole.transform, new Vector3(0f, 3.1f, 0f), Quaternion.identity, new Vector3(0.11f, 3.1f, 0.11f), pal.DarkSteel);
            CreateBox("CrossArm", pole.transform, new Vector3(0f, 5.75f, 0.55f), Quaternion.Euler(-12f, 0f, 0f), new Vector3(0.08f, 0.08f, 1.25f), pal.DarkSteel, false);
            CreateBox("LampHead", pole.transform, new Vector3(0f, 5.88f, 1.12f), Quaternion.identity, new Vector3(0.24f, 0.09f, 0.42f), pal.ChromeMetal, false);
            CreateBox("LampGlow", pole.transform, new Vector3(0f, 5.82f, 1.12f), Quaternion.identity, new Vector3(0.18f, 0.05f, 0.34f), pal.BrassGlow, false);
            // Iconic Hanoi alley overhead wire accent spanning across the lane at Y = 5.45m
            CreateBox("OverheadWire_A", pole.transform, new Vector3(0f, 5.45f, wireSpanMeters * 0.5f), Quaternion.identity, new Vector3(0.03f, 0.03f, wireSpanMeters), pal.DarkSteel, false);
            CreateBox("OverheadWire_B", pole.transform, new Vector3(0.12f, 5.32f, wireSpanMeters * 0.5f), Quaternion.identity, new Vector3(0.025f, 0.025f, wireSpanMeters), pal.DarkSteel, false);
        }

        private static void BuildSidewalkTraDaStall(Transform parent, string name, Vector3 pos, float yawDeg, WorldPalette pal)
        {
            GameObject stall = new GameObject(name);
            stall.transform.SetParent(parent, false);
            stall.transform.position = pos;
            stall.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

            // Zero colliders: classic Hanoi sidewalk iced-tea stall (table, low blue/red plastic stools, pitcher, umbrella)
            CreateBox("TeaTable", stall.transform, new Vector3(0f, 0.42f, 0f), Quaternion.identity, new Vector3(0.75f, 0.06f, 0.55f), pal.PetrolimexBlue, false);
            CreateBox("TeaLegL", stall.transform, new Vector3(-0.30f, 0.21f, 0f), Quaternion.identity, new Vector3(0.05f, 0.42f, 0.46f), pal.ChromeMetal, false);
            CreateBox("TeaLegR", stall.transform, new Vector3( 0.30f, 0.21f, 0f), Quaternion.identity, new Vector3(0.05f, 0.42f, 0.46f), pal.ChromeMetal, false);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "TeaPitcher", stall.transform, new Vector3(-0.14f, 0.56f, 0f), Quaternion.identity, new Vector3(0.14f, 0.13f, 0.14f), pal.FabricMint);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "SnackJar", stall.transform, new Vector3(0.16f, 0.54f, 0.06f), Quaternion.identity, new Vector3(0.11f, 0.10f, 0.11f), pal.GlassClear);
            CreateBox("Stool_1", stall.transform, new Vector3(-0.62f, 0.16f, 0.12f), Quaternion.identity, new Vector3(0.28f, 0.32f, 0.28f), pal.PhoRed, false);
            CreateBox("Stool_2", stall.transform, new Vector3( 0.62f, 0.16f, 0.10f), Quaternion.identity, new Vector3(0.28f, 0.32f, 0.28f), pal.PetrolimexBlue, false);
            CreateBox("Stool_3", stall.transform, new Vector3( 0.04f, 0.16f, 0.56f), Quaternion.identity, new Vector3(0.28f, 0.32f, 0.28f), pal.PhoRed, false);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "UmbrellaPole", stall.transform, new Vector3(0f, 1.25f, -0.32f), Quaternion.identity, new Vector3(0.05f, 1.25f, 0.05f), pal.ChromeMetal);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "UmbrellaCanopy", stall.transform, new Vector3(0f, 2.48f, -0.32f), Quaternion.identity, new Vector3(1.85f, 0.12f, 1.85f), pal.PetrolimexBlue);
        }

        private static void BuildCurbNpcScooter(Transform parent, string name, Vector3 pos, float yawDeg, Material paintMat, WorldPalette pal)
        {
            GameObject bike = new GameObject(name);
            bike.transform.SetParent(parent, false);
            bike.transform.position = pos;
            bike.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

            // Lightweight visual-only curb scooter (zero colliders, 7 primitives) for authentic Hanoi alley atmosphere
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "WheelF", bike.transform, new Vector3(0f, 0.26f,  0.56f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.50f, 0.08f, 0.50f), pal.DarkSteel);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "WheelR", bike.transform, new Vector3(0f, 0.26f, -0.54f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.50f, 0.08f, 0.50f), pal.DarkSteel);
            CreateBox("BodyRear", bike.transform, new Vector3(0f, 0.56f, -0.30f), Quaternion.identity, new Vector3(0.42f, 0.34f, 0.88f), paintMat, false);
            CreateBox("FrontShield", bike.transform, new Vector3(0f, 0.66f, 0.44f), Quaternion.Euler(-16f, 0f, 0f), new Vector3(0.40f, 0.62f, 0.20f), paintMat, false);
            CreateBox("Seat", bike.transform, new Vector3(0f, 0.77f, -0.26f), Quaternion.identity, new Vector3(0.34f, 0.11f, 0.72f), pal.StoveDark, false);
            CreateBox("Handlebar", bike.transform, new Vector3(0f, 1.00f, 0.38f), Quaternion.identity, new Vector3(0.64f, 0.09f, 0.14f), paintMat, false);
            CreateBox("Floorboard", bike.transform, new Vector3(0f, 0.30f, 0.12f), Quaternion.identity, new Vector3(0.38f, 0.08f, 0.50f), pal.DarkSteel, false);
        }

        private static void BuildMiniMarketStall(Transform parent, string name, Vector3 pos, float yawDeg, Material awningA, Material awningB, WorldPalette pal)
        {
            GameObject stall = new GameObject(name);
            stall.transform.SetParent(parent, false);
            stall.transform.position = pos;
            stall.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

            // Zero colliders: colorful Chợ Phú Đô stall awning + wooden display bench + produce baskets + warm lantern
            CreateBox("PostL", stall.transform, new Vector3(-2.1f, 1.35f, -0.3f), Quaternion.identity, new Vector3(0.08f, 2.70f, 0.08f), pal.DarkSteel, false);
            CreateBox("PostR", stall.transform, new Vector3( 2.1f, 1.35f, -0.3f), Quaternion.identity, new Vector3(0.08f, 2.70f, 0.08f), pal.DarkSteel, false);
            CreateBox("AwningA", stall.transform, new Vector3(-1.1f, 2.68f, 0.35f), Quaternion.Euler(14f, 0f, 0f), new Vector3(2.2f, 0.08f, 1.9f), awningA, false);
            CreateBox("AwningB", stall.transform, new Vector3( 1.1f, 2.68f, 0.35f), Quaternion.Euler(14f, 0f, 0f), new Vector3(2.2f, 0.08f, 1.9f), awningB, false);
            CreateBox("DisplayBench", stall.transform, new Vector3(0f, 0.42f, 0.0f), Quaternion.identity, new Vector3(3.8f, 0.84f, 0.95f), pal.WoodOak, false);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "Basket_1", stall.transform, new Vector3(-1.15f, 0.92f, 0.05f), Quaternion.identity, new Vector3(0.68f, 0.14f, 0.68f), pal.FoliageA);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "Basket_2", stall.transform, new Vector3( 0.00f, 0.92f, 0.05f), Quaternion.identity, new Vector3(0.68f, 0.14f, 0.68f), pal.ShopAmber);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "Basket_3", stall.transform, new Vector3( 1.15f, 0.92f, 0.05f), Quaternion.identity, new Vector3(0.68f, 0.14f, 0.68f), pal.FabricCoral);
            CreateDecorativePrimitive(PrimitiveType.Sphere, "MarketLantern", stall.transform, new Vector3(0f, 2.34f, 0.62f), Quaternion.identity, new Vector3(0.24f, 0.28f, 0.24f), pal.PhoLanternGlow);
        }

        // ------------------------------------------------------------------
        // 3A-2. Spacious Phú Đô Fitness & Gym Commercial Center at (-127, 0, -116)
        // ------------------------------------------------------------------

        private static void BuildPhuDoFitnessGym(Transform parent, WorldPalette pal)
        {
            GameObject gym = new GameObject("PhuDo_FitnessGym_Building");
            gym.transform.SetParent(parent, false);
            gym.transform.position = PhuDoGymPos; // (-127, 0, -116): footprint X [-137..-117], Z [-129..-103], facing West onto Phố Phú Đô Leg 4!

            // 1. Front Sandstone Motorbike Parking Apron connecting Phố Phú Đô Leg 4 curb (X=-144.8 -> local -17.8) to entrance (local -10.0)
            CreateBox("Gym_MotorbikeApron", gym.transform, new Vector3(-13.9f, 0.019f, 0f), Quaternion.identity, new Vector3(8.0f, 0.020f, 26.4f), pal.SidewalkStone, false);
            CreateBox("Gym_EntryCarpetMat", gym.transform, new Vector3(-10.1f, 0.032f, 0f), Quaternion.identity, new Vector3(2.4f, 0.012f, 6.2f), pal.GymTealStripe, false);

            // Painted motorbike parking bay lines on North & South flanks (keeping central Z in [-4.0, +4.0] 100% open!)
            float[] bayZs = { -11.4f, -9.4f, -7.4f, -5.4f, 5.4f, 7.4f, 9.4f, 11.4f };
            for (int i = 0; i < bayZs.Length; i++)
            {
                CreateBox($"Gym_MotoBayLine_{i + 1}", gym.transform, new Vector3(-14.2f, 0.032f, bayZs[i]), Quaternion.identity, new Vector3(3.6f, 0.008f, 0.08f), pal.LaneDashWhite, false);
            }
            // Curb planter boxes & decorative parked motorbikes tucked at far outer bays (zero colliders!)
            BuildPlanterBox("Gym_ApronPlanter_S", gym.transform, new Vector3(-17.1f, 0.028f, -12.3f), Quaternion.identity, 2.2f, pal);
            BuildPlanterBox("Gym_ApronPlanter_N", gym.transform, new Vector3(-17.1f, 0.028f,  12.3f), Quaternion.identity, 2.2f, pal);
            BuildPottedPlant(gym.transform, "Gym_EntryPlant_S", new Vector3(-10.8f, 0.028f, -4.5f), pal);
            BuildPottedPlant(gym.transform, "Gym_EntryPlant_N", new Vector3(-10.8f, 0.028f,  4.5f), pal);
            BuildCurbNpcScooter(gym.transform, "Gym_ParkedBike_S", new Vector3(-14.4f, 0.029f, -10.4f), 90f, pal.FabricSky, pal);
            BuildCurbNpcScooter(gym.transform, "Gym_ParkedBike_N", new Vector3(-14.4f, 0.029f,  10.4f), 90f, pal.FabricCoral, pal);

            // 2. Spacious Open Training Hall Shell (20m deep x 26m wide x 5.2m interior height + 2nd-floor decorative glass facade up to 6.8m)
            // Shock-tile rubber floor (visual-only thin slab matching Pho789/HomeF1 so walking & jumping stay silky smooth at Y=0!)
            CreateBox("Gym_RubberFloorMain", gym.transform, new Vector3(0f, 0.022f, 0f), Quaternion.identity, new Vector3(19.7f, 0.040f, 25.7f), pal.GymRubberFloor, false);
            // Subtle central rubber promenade trim lines guiding eyes from the 6.4m entrance straight through the hall
            CreateBox("Gym_AisleLine_N", gym.transform, new Vector3(0f, 0.044f,  3.1f), Quaternion.identity, new Vector3(19.2f, 0.006f, 0.12f), pal.GymTealStripe, false);
            CreateBox("Gym_AisleLine_S", gym.transform, new Vector3(0f, 0.044f, -3.1f), Quaternion.identity, new Vector3(19.2f, 0.006f, 0.12f), pal.GymTealStripe, false);

            // Exterior Structural Walls (East, North, South solid; West panoramic glass + wide 6.4m open entrance Z in [-3.2, +3.2])
            CreateBox("Gym_WallEast", gym.transform, new Vector3(9.86f, 2.60f, 0f), Quaternion.identity, new Vector3(0.28f, 5.20f, 26.0f), pal.GymWallSlate, true);
            CreateBox("Gym_WallNorth", gym.transform, new Vector3(0f, 2.60f, 12.86f), Quaternion.identity, new Vector3(20.0f, 5.20f, 0.28f), pal.GymWallSlate, true);
            CreateBox("Gym_WallSouth", gym.transform, new Vector3(0f, 2.60f, -12.86f), Quaternion.identity, new Vector3(20.0f, 5.20f, 0.28f), pal.GymWallSlate, true);
            // Exterior charcoal architectural cladding panels on North/South/East outer skins
            CreateBox("Gym_CladEast", gym.transform, new Vector3(10.04f, 2.60f, 0f), Quaternion.identity, new Vector3(0.10f, 5.20f, 26.1f), pal.GymFacadeDark, false);
            CreateBox("Gym_CladNorth", gym.transform, new Vector3(0f, 2.60f, 13.04f), Quaternion.identity, new Vector3(20.1f, 5.20f, 0.10f), pal.GymFacadeDark, false);
            CreateBox("Gym_CladSouth", gym.transform, new Vector3(0f, 2.60f, -13.04f), Quaternion.identity, new Vector3(20.1f, 5.20f, 0.10f), pal.GymFacadeDark, false);

            // West Entrance Portal (100% COLLISION-FREE across Z in [-3.2, +3.2], Y in [0..3.4m]!)
            CreateBox("Gym_PortalCol_S", gym.transform, new Vector3(-9.86f, 2.60f, -3.42f), Quaternion.identity, new Vector3(0.44f, 5.20f, 0.44f), pal.GymFacadeDark, true);
            CreateBox("Gym_PortalCol_N", gym.transform, new Vector3(-9.86f, 2.60f,  3.42f), Quaternion.identity, new Vector3(0.44f, 5.20f, 0.44f), pal.GymFacadeDark, true);
            CreateBox("Gym_PortalHeader", gym.transform, new Vector3(-9.86f, 4.30f, 0f), Quaternion.identity, new Vector3(0.44f, 1.80f, 6.42f), pal.GymFacadeDark, true);
            // Glowing electric-lime & cyan architectural entrance trim
            CreateBox("Gym_PortalLime_S", gym.transform, new Vector3(-10.10f, 1.75f, -3.42f), Quaternion.identity, new Vector3(0.08f, 3.40f, 0.12f), pal.GymAccentLime, false);
            CreateBox("Gym_PortalLime_N", gym.transform, new Vector3(-10.10f, 1.75f,  3.42f), Quaternion.identity, new Vector3(0.08f, 3.40f, 0.12f), pal.GymAccentLime, false);
            CreateBox("Gym_PortalCyan_Top", gym.transform, new Vector3(-10.10f, 3.46f, 0f), Quaternion.identity, new Vector3(0.08f, 0.12f, 6.96f), pal.GymAccentCyan, false);

            // Cantilevered West Entrance Canopy
            CreateBox("Gym_EntryCanopy", gym.transform, new Vector3(-11.35f, 3.66f, 0f), Quaternion.identity, new Vector3(2.85f, 0.24f, 8.8f), pal.GymFacadeDark, false);
            CreateBox("Gym_EntryCanopyLime", gym.transform, new Vector3(-12.78f, 3.66f, 0f), Quaternion.identity, new Vector3(0.08f, 0.12f, 8.86f), pal.GymAccentLime, false);
            CreateBox("Gym_EntryCanopyGlow", gym.transform, new Vector3(-11.35f, 3.52f, 0f), Quaternion.identity, new Vector3(1.80f, 0.04f, 6.2f), pal.CeilingPanelGlow, false);

            // Panoramic Front Glass Curtain Windows on West Wall (Z in [-12.7, -3.64] and [+3.64, +12.7]) so machines shine out to Phố Phú Đô!
            for (int side = -1; side <= 1; side += 2)
            {
                string tag = side < 0 ? "S" : "N";
                float zMid = side * 8.18f;
                CreateBox($"Gym_WestKneeWall_{tag}", gym.transform, new Vector3(-9.86f, 0.24f, zMid), Quaternion.identity, new Vector3(0.32f, 0.48f, 9.08f), pal.GymFacadeDark, true);
                CreateBox($"Gym_WestGlass_{tag}", gym.transform, new Vector3(-9.86f, 2.72f, zMid), Quaternion.identity, new Vector3(0.10f, 4.48f, 9.04f), pal.GlassClear, true);
                CreateBox($"Gym_WestHeader_{tag}", gym.transform, new Vector3(-9.86f, 5.06f, zMid), Quaternion.identity, new Vector3(0.36f, 0.30f, 9.10f), pal.GymFacadeDark, false);
                CreateBox($"Gym_WestCornerCol_{tag}", gym.transform, new Vector3(-9.86f, 2.60f, side * 12.82f), Quaternion.identity, new Vector3(0.46f, 5.20f, 0.46f), pal.GymFacadeDark, true);
                // Vertical charcoal window mullions
                for (int m = 0; m < 3; m++)
                {
                    float mz = side * (5.8f + m * 2.3f);
                    CreateBox($"Gym_WestMullion_{tag}_{m}", gym.transform, new Vector3(-9.86f, 2.72f, mz), Quaternion.identity, new Vector3(0.16f, 4.48f, 0.12f), pal.DarkSteel, false);
                }
            }

            // Ground Hall Ceiling Slab (Y = 5.20m) + 2nd-Floor Decorative Glass Facade (Y = 5.20 .. 6.80m) + Rooftop Sign
            CreateBox("Gym_CeilingSlab", gym.transform, new Vector3(0f, 5.24f, 0f), Quaternion.identity, new Vector3(20.2f, 0.24f, 26.2f), pal.GymFacadeDark, true);
            CreateBox("Gym_SecondFloorCore", gym.transform, new Vector3(0f, 6.04f, 0f), Quaternion.identity, new Vector3(20.1f, 1.52f, 26.1f), pal.GymFacadeDark, false);
            // Decorative 2nd-floor panoramic tinted glass bands on West, North & South facades
            CreateBox("Gym_F2Glass_West", gym.transform, new Vector3(-10.08f, 6.04f, 0f), Quaternion.identity, new Vector3(0.08f, 1.08f, 24.6f), pal.GlassTintBlue, false);
            CreateBox("Gym_F2Glass_North", gym.transform, new Vector3(0f, 6.04f, 13.08f), Quaternion.identity, new Vector3(18.6f, 1.08f, 0.08f), pal.GlassTintBlue, false);
            CreateBox("Gym_F2Glass_South", gym.transform, new Vector3(0f, 6.04f, -13.08f), Quaternion.identity, new Vector3(18.6f, 1.08f, 0.08f), pal.GlassTintBlue, false);
            // Electric-lime roof parapet glow ribbon
            CreateBox("Gym_ParapetLime_W", gym.transform, new Vector3(-10.12f, 6.82f, 0f), Quaternion.identity, new Vector3(0.14f, 0.14f, 26.3f), pal.GymAccentLime, false);
            CreateBox("Gym_ParapetLime_N", gym.transform, new Vector3(0f, 6.82f, 13.12f), Quaternion.identity, new Vector3(20.3f, 0.14f, 0.14f), pal.GymAccentLime, false);
            CreateBox("Gym_ParapetLime_S", gym.transform, new Vector3(0f, 6.82f, -13.12f), Quaternion.identity, new Vector3(20.3f, 0.14f, 0.14f), pal.GymAccentLime, false);

            // Bold Exterior Main Fascia Sign: "PHÚ ĐÔ FITNESS & GYM — THỂ LỰC 24/7" facing West onto Phố Phú Đô!
            CreateBox("Gym_MainSignBack", gym.transform, new Vector3(-10.22f, 5.95f, 0f), Quaternion.identity, new Vector3(0.24f, 1.48f, 17.8f), pal.WallGoldmoonNavy, false);
            CreateBox("Gym_MainSignLimeTop", gym.transform, new Vector3(-10.34f, 6.68f, 0f), Quaternion.identity, new Vector3(0.08f, 0.09f, 17.8f), pal.GymAccentLime, false);
            CreateBox("Gym_MainSignCyanBot", gym.transform, new Vector3(-10.34f, 5.22f, 0f), Quaternion.identity, new Vector3(0.08f, 0.09f, 17.8f), pal.GymAccentCyan, false);
            CreateWorldSignText("Gym_MainSignTitle", gym.transform, new Vector3(-10.38f, 6.12f, 0f), Vector3.left, "PHÚ ĐÔ FITNESS & GYM — THỂ LỰC 24/7", 17.0f, 0.86f, 56, new Color(0.76f, 1.0f, 0.34f, 1f));
            CreateWorldSignText("Gym_MainSignSub", gym.transform, new Vector3(-10.38f, 5.52f, 0f), Vector3.left, "CARDIO · TẠ ĐÒN · TẠ ĐƠN · XÀ ĐƠN · HUẤN LUYỆN VIÊN 1-1", 16.0f, 0.36f, 24, Color.white);

            // Rooftop Landmark Sign Box visible down Phố Phú Đô & from Cổng Làng
            CreateBox("Gym_RoofSignLeg_S", gym.transform, new Vector3(-9.3f, 7.15f, -5.2f), Quaternion.identity, new Vector3(0.24f, 0.70f, 0.24f), pal.DarkSteel, false);
            CreateBox("Gym_RoofSignLeg_N", gym.transform, new Vector3(-9.3f, 7.15f,  5.2f), Quaternion.identity, new Vector3(0.24f, 0.70f, 0.24f), pal.DarkSteel, false);
            CreateBox("Gym_RoofSignBox", gym.transform, new Vector3(-9.3f, 7.82f, 0f), Quaternion.identity, new Vector3(0.42f, 1.25f, 12.6f), pal.WallGoldmoonNavy, false);
            CreateBox("Gym_RoofSignAccent", gym.transform, new Vector3(-9.52f, 7.22f, 0f), Quaternion.identity, new Vector3(0.08f, 0.10f, 12.6f), pal.GymAccentLime, false);
            CreateWorldSignText("Gym_RoofSignText", gym.transform, new Vector3(-9.56f, 7.85f, 0f), Vector3.left, "PHÚ ĐÔ FITNESS & GYM", 12.0f, 0.90f, 64, Color.white);

            // 3. Interior Architectural Ceiling Beams, Teal/Lime Wall Accent Stripes, Wall Mirrors & Bright Studio LED Lighting
            float[] beamXs = { -4.8f, 0f, 4.8f };
            for (int i = 0; i < beamXs.Length; i++)
            {
                CreateBox($"Gym_RoofBeam_{i + 1}", gym.transform, new Vector3(beamXs[i], 5.02f, 0f), Quaternion.identity, new Vector3(0.32f, 0.24f, 25.4f), pal.DarkSteel, false);
            }

            // Bright Linear Ceiling LED Light Strips across the entire ~480 m² hall
            float[] stripXs = { -5.6f, 0f, 5.6f };
            float[] stripZs = { -7.6f, 0f, 7.6f };
            for (int ix = 0; ix < stripXs.Length; ix++)
            {
                for (int iz = 0; iz < stripZs.Length; iz++)
                {
                    CreateBox($"Gym_LedStrip_{ix}_{iz}", gym.transform, new Vector3(stripXs[ix], 5.08f, stripZs[iz]), Quaternion.identity, new Vector3(3.6f, 0.08f, 0.44f), pal.CeilingPanelGlow, false);
                }
            }

            // 6 Bright Cool-White Studio Point Lights (zero dark corners!)
            CreatePointLight("Gym_Light_NW", gym.transform, new Vector3(-5.2f, 4.65f,  7.2f), new Color(0.95f, 0.99f, 1.0f, 1f), 11.0f, 22f);
            CreatePointLight("Gym_Light_SW", gym.transform, new Vector3(-5.2f, 4.65f, -7.2f), new Color(0.95f, 0.99f, 1.0f, 1f), 11.0f, 22f);
            CreatePointLight("Gym_Light_Center", gym.transform, new Vector3(0f, 4.65f, 0f), new Color(0.96f, 1.0f, 0.98f, 1f), 11.5f, 22f);
            CreatePointLight("Gym_Light_NE", gym.transform, new Vector3(5.2f, 4.65f,  7.2f), new Color(0.95f, 0.99f, 1.0f, 1f), 11.0f, 22f);
            CreatePointLight("Gym_Light_SE", gym.transform, new Vector3(5.2f, 4.65f, -7.2f), new Color(0.95f, 0.99f, 1.0f, 1f), 11.0f, 22f);
            CreatePointLight("Gym_Light_Entry", gym.transform, new Vector3(-11.4f, 3.25f, 0f), new Color(0.96f, 0.99f, 1.0f, 1f), 8.5f, 16f);

            // Teal & Glowing Electric-Lime Athletic Wall Accent Stripes wrapping East, North & South walls
            CreateBox("Gym_StripeEast_Teal", gym.transform, new Vector3(9.69f, 3.55f, 0f), Quaternion.identity, new Vector3(0.05f, 0.42f, 25.4f), pal.GymTealStripe, false);
            CreateBox("Gym_StripeEast_Lime", gym.transform, new Vector3(9.68f, 3.84f, 0f), Quaternion.identity, new Vector3(0.06f, 0.10f, 25.4f), pal.GymAccentLime, false);
            CreateBox("Gym_StripeNorth_Teal", gym.transform, new Vector3(0f, 3.55f, 12.69f), Quaternion.identity, new Vector3(19.4f, 0.42f, 0.05f), pal.GymTealStripe, false);
            CreateBox("Gym_StripeNorth_Lime", gym.transform, new Vector3(0f, 3.84f, 12.68f), Quaternion.identity, new Vector3(19.4f, 0.10f, 0.06f), pal.GymAccentLime, false);
            CreateBox("Gym_StripeSouth_Teal", gym.transform, new Vector3(0f, 3.55f, -12.69f), Quaternion.identity, new Vector3(19.4f, 0.42f, 0.05f), pal.GymTealStripe, false);
            CreateBox("Gym_StripeSouth_Lime", gym.transform, new Vector3(0f, 3.84f, -12.68f), Quaternion.identity, new Vector3(19.4f, 0.10f, 0.06f), pal.GymAccentLime, false);

            // Decorative Gym Wall Mirror Panels (Dumbbell Zone East wall & Power Zone North wall) + Back Feature Branding Wall
            CreateBox("Gym_MirrorEast_Frame", gym.transform, new Vector3(9.70f, 1.65f, -7.8f), Quaternion.identity, new Vector3(0.05f, 2.34f, 7.8f), pal.DarkSteel, false);
            CreateBox("Gym_MirrorEast_Glass", gym.transform, new Vector3(9.66f, 1.65f, -7.8f), Quaternion.identity, new Vector3(0.03f, 2.20f, 7.6f), pal.MirrorGlass, false);
            CreateBox("Gym_MirrorNorth_Frame", gym.transform, new Vector3(5.3f, 1.65f, 12.70f), Quaternion.identity, new Vector3(7.6f, 2.34f, 0.05f), pal.DarkSteel, false);
            CreateBox("Gym_MirrorNorth_Glass", gym.transform, new Vector3(5.3f, 1.65f, 12.66f), Quaternion.identity, new Vector3(7.4f, 2.20f, 0.03f), pal.MirrorGlass, false);

            // Center East Feature Wall Banner facing entrance
            CreateBox("Gym_FeatureBoard", gym.transform, new Vector3(9.68f, 2.40f, 0f), Quaternion.identity, new Vector3(0.08f, 2.10f, 6.2f), pal.WallGoldmoonNavy, false);
            CreateBox("Gym_FeatureBoardLime", gym.transform, new Vector3(9.63f, 3.45f, 0f), Quaternion.identity, new Vector3(0.06f, 0.08f, 6.2f), pal.GymAccentLime, false);
            CreateBox("Gym_FeatureBoardCyan", gym.transform, new Vector3(9.63f, 1.35f, 0f), Quaternion.identity, new Vector3(0.06f, 0.08f, 6.2f), pal.GymAccentCyan, false);
            CreateWorldSignText("Gym_FeatureText", gym.transform, new Vector3(9.60f, 2.44f, 0f), Vector3.left, "PHÚ ĐÔ FITNESS & GYM\nRÈN THỂ LỰC — BỨT PHÁ DOANH SỐ", 5.8f, 1.70f, 36, new Color(0.84f, 1.0f, 0.44f, 1f));

            // ------------------------------------------------------------------
            // ZONE A: RECEPTION & LOUNGE (West-South corner)
            // ------------------------------------------------------------------
            GameObject reception = new GameObject("GymZone_ReceptionAndLounge");
            reception.transform.SetParent(gym.transform, false);
            // Modern L-shaped front reception desk
            CreateBox("Reception_MainDesk", reception.transform, new Vector3(-6.2f, 0.56f, -6.5f), Quaternion.identity, new Vector3(2.8f, 1.04f, 0.82f), pal.GymFacadeDark, true);
            CreateBox("Reception_DeskTop", reception.transform, new Vector3(-6.2f, 1.11f, -6.5f), Quaternion.identity, new Vector3(2.96f, 0.07f, 0.96f), pal.WoodOak, false);
            CreateBox("Reception_LimeStrip", reception.transform, new Vector3(-6.2f, 0.24f, -6.07f), Quaternion.identity, new Vector3(2.74f, 0.09f, 0.04f), pal.GymAccentLime, false);
            CreateBox("Reception_SideWing", reception.transform, new Vector3(-7.5f, 0.56f, -7.8f), Quaternion.identity, new Vector3(0.82f, 1.04f, 2.4f), pal.GymFacadeDark, true);
            CreateBox("Reception_SideTop", reception.transform, new Vector3(-7.5f, 1.11f, -7.8f), Quaternion.identity, new Vector3(0.96f, 0.07f, 2.52f), pal.WoodOak, false);
            // Check-in monitor & reception sign
            CreateBox("Reception_MonStand", reception.transform, new Vector3(-5.8f, 1.24f, -6.5f), Quaternion.identity, new Vector3(0.08f, 0.20f, 0.08f), pal.DarkSteel, false);
            CreateBox("Reception_MonBezel", reception.transform, new Vector3(-5.8f, 1.44f, -6.5f), Quaternion.identity, new Vector3(0.56f, 0.34f, 0.04f), pal.DarkSteel, false);
            CreateBox("Reception_MonScreen", reception.transform, new Vector3(-5.8f, 1.44f, -6.53f), Quaternion.identity, new Vector3(0.50f, 0.28f, 0.02f), pal.GymAccentCyan, false);
            CreateWorldSignText("Reception_FrontLabel", reception.transform, new Vector3(-6.2f, 0.72f, -6.06f), Vector3.forward, "LỄ TÂN • CHECK-IN 24/7", 2.4f, 0.36f, 28, Color.white);
            BuildPottedPlant(reception.transform, "Reception_Plant", new Vector3(-4.2f, 0.04f, -6.6f), pal);

            // Gym Trainer NPC standing welcomingly beside Reception greeting members entering the hall!
            BuildStylizedNpc(
                "GymTrainer_NPC",
                reception.transform,
                new Vector3(-3.6f, 0.042f, -4.2f),
                Quaternion.Euler(0f, -52f, 0f),
                CharacterVisualPreset.GymTrainer);

            // Locker Bank along South-West wall + Changing Bench
            BuildGymLockerBank(reception.transform, "Gym_LockerBank_SW", new Vector3(-6.2f, 0.042f, -12.25f), pal);
            CreateBox("Gym_LockerBenchSeat", reception.transform, new Vector3(-6.2f, 0.45f, -10.55f), Quaternion.identity, new Vector3(2.8f, 0.07f, 0.46f), pal.WoodOak, false);
            CreateBox("Gym_LockerBenchLegL", reception.transform, new Vector3(-7.3f, 0.22f, -10.55f), Quaternion.identity, new Vector3(0.08f, 0.44f, 0.40f), pal.DarkSteel, false);
            CreateBox("Gym_LockerBenchLegR", reception.transform, new Vector3(-5.1f, 0.22f, -10.55f), Quaternion.identity, new Vector3(0.08f, 0.44f, 0.40f), pal.DarkSteel, false);

            // Interactive Water Dispenser in Reception & Lounge
            BuildWaterDispenser(
                "Station_GymWaterDispenser",
                reception.transform,
                new Vector3(-2.6f, 0.042f, -12.05f),
                Quaternion.identity,
                "Bình nước lọc Phú Đô Gym",
                2.8f,
                pal);

            // ------------------------------------------------------------------
            // ZONE B: CARDIO ZONE (North-West bay facing street windows)
            // ------------------------------------------------------------------
            GameObject cardioZone = new GameObject("GymZone_Cardio");
            cardioZone.transform.SetParent(gym.transform, false);
            CreateWorldSignText("Cardio_ZoneLabel", cardioZone.transform, new Vector3(-5.5f, 4.35f, 12.66f), Vector3.back, "KHU CARDIO • MÁY CHẠY BỘ & XE ĐẠP", 5.8f, 0.50f, 30, new Color(0.56f, 0.96f, 1.0f, 1f));

            // 3 Commercial Treadmills facing West (-X) out the panoramic street windows
            float[] treadmillZs = { 5.6f, 7.9f, 10.2f };
            for (int i = 0; i < treadmillZs.Length; i++)
            {
                GameObject tm = BuildCommercialTreadmill(
                    cardioZone.transform,
                    $"Gym_Treadmill_{i + 1}",
                    new Vector3(-5.0f, 0.042f, treadmillZs[i]),
                    -90f,
                    pal);

                if (i == 1)
                {
                    ConfigureStation(tm, StationType.GymTreadmill, "Máy chạy bộ — Cardio", 2.6f, false);
                }
            }

            // 2 Stationary Exercise Bikes right behind the treadmills with generous >= 3.2m walkway!
            BuildExerciseBike(cardioZone.transform, "Gym_ExerciseBike_1", new Vector3(-1.5f, 0.042f, 6.2f), -90f, pal);
            BuildExerciseBike(cardioZone.transform, "Gym_ExerciseBike_2", new Vector3(-1.5f, 0.042f, 9.4f), -90f, pal);

            // ------------------------------------------------------------------
            // ZONE C: BENCH PRESS & POWER ZONE (North-East bay on dark shock mat)
            // ------------------------------------------------------------------
            GameObject powerZone = new GameObject("GymZone_BenchPressAndPower");
            powerZone.transform.SetParent(gym.transform, false);
            CreateBox("PowerZone_ShockMat", powerZone.transform, new Vector3(5.3f, 0.049f, 8.1f), Quaternion.identity, new Vector3(7.6f, 0.014f, 8.2f), pal.GymMatHeavy, false);
            CreateWorldSignText("Power_ZoneLabel", powerZone.transform, new Vector3(5.3f, 4.35f, 12.66f), Vector3.back, "KHU ĐẨY TẠ ĐÒN & POWER RACK", 6.2f, 0.50f, 30, new Color(0.76f, 1.0f, 0.34f, 1f));

            // 2 Olympic Flat Bench Press Racks facing West (-X)
            GameObject primaryBench = BuildOlympicBenchPress(powerZone.transform, "Station_GymBenchPress", new Vector3(4.1f, 0.056f, 5.7f), -90f, pal);
            ConfigureStation(primaryBench, StationType.GymBenchPress, "Ghế đẩy tạ đòn — Tập Ngực", 2.6f, false);

            BuildOlympicBenchPress(powerZone.transform, "Gym_BenchPress_2", new Vector3(4.1f, 0.056f, 9.5f), -90f, pal);

            // 1 Olympic Squat / Power Rack beside the bench presses
            BuildOlympicPowerRack(powerZone.transform, "Gym_OlympicSquatRack", new Vector3(7.9f, 0.056f, 8.1f), -90f, pal);

            // ------------------------------------------------------------------
            // ZONE D: DUMBBELL & ARM ZONE (South-East bay)
            // ------------------------------------------------------------------
            GameObject armZone = new GameObject("GymZone_DumbbellAndArms");
            armZone.transform.SetParent(gym.transform, false);
            CreateBox("ArmZone_ShockMat", armZone.transform, new Vector3(6.4f, 0.049f, -7.8f), Quaternion.identity, new Vector3(5.9f, 0.014f, 8.4f), pal.GymMatHeavy, false);
            CreateWorldSignText("Arm_ZoneLabel", armZone.transform, new Vector3(9.64f, 4.35f, -7.8f), Vector3.left, "KHU TẠ ĐƠN & TẬP TAY", 5.8f, 0.50f, 30, new Color(0.76f, 1.0f, 0.34f, 1f));

            // 2-Tier Commercial Dumbbell Rack loaded with 10 pairs of hex dumbbells
            BuildDumbbellRack(armZone.transform, "Gym_DumbbellRack_2Tier", new Vector3(8.55f, 0.056f, -7.8f), -90f, pal);
            GameObject dumbbellStation = new GameObject("Station_GymDumbbellCurl");
            dumbbellStation.transform.SetParent(armZone.transform, false);
            dumbbellStation.transform.localPosition = new Vector3(7.5f, 0.056f, -7.8f);
            ConfigureStation(dumbbellStation, StationType.GymDumbbellCurl, "Kệ tạ đơn — Tập Tay", 2.6f, false);

            // 2 Adjustable Incline/Flat Weight Benches facing East toward the dumbbell rack & wall mirror
            BuildAdjustableWeightBench(armZone.transform, "Gym_WeightBench_1", new Vector3(5.2f, 0.056f, -5.9f), 90f, inclineDeg: 28f, pal);
            BuildAdjustableWeightBench(armZone.transform, "Gym_WeightBench_2", new Vector3(5.2f, 0.056f, -9.7f), 90f, inclineDeg: 0f, pal);

            // ------------------------------------------------------------------
            // ZONE E: PULL-UP & CABLE / CALISTHENICS ZONE (South-Center bay)
            // ------------------------------------------------------------------
            GameObject pullUpZone = new GameObject("GymZone_PullUpAndCalisthenics");
            pullUpZone.transform.SetParent(gym.transform, false);
            CreateWorldSignText("PullUp_ZoneLabel", pullUpZone.transform, new Vector3(0.8f, 4.35f, -12.66f), Vector3.forward, "KHU XÀ ĐƠN • KÉO XÔ • GIÃN CƠ", 6.2f, 0.50f, 30, new Color(0.56f, 0.96f, 1.0f, 1f));

            GameObject pullUpTower = BuildPullUpCableTower(pullUpZone.transform, "Station_GymPullUp", new Vector3(0.8f, 0.042f, -9.4f), 0f, pal);
            ConfigureStation(pullUpTower, StationType.GymPullUp, "Khung xà đơn — Hít xà", 2.6f, false);

            // Blue Foam Stretching Mats & Kettlebells in spacious open floor area (zero colliders!)
            CreateBox("Gym_StretchMat_1", pullUpZone.transform, new Vector3(-0.35f, 0.050f, -5.5f), Quaternion.identity, new Vector3(1.10f, 0.016f, 2.05f), pal.GymFoamBlue, false);
            CreateBox("Gym_StretchMat_2", pullUpZone.transform, new Vector3( 1.95f, 0.050f, -5.5f), Quaternion.identity, new Vector3(1.10f, 0.016f, 2.05f), pal.GymFoamBlue, false);
            BuildGymKettlebell(pullUpZone.transform, "Gym_Kettlebell_1", new Vector3(0.55f, 0.042f, -4.6f), 0.19f, pal.GymBenchRed, pal);
            BuildGymKettlebell(pullUpZone.transform, "Gym_Kettlebell_2", new Vector3(0.92f, 0.042f, -4.6f), 0.22f, pal.GymTealStripe, pal);
            BuildGymKettlebell(pullUpZone.transform, "Gym_Kettlebell_3", new Vector3(1.32f, 0.042f, -4.6f), 0.25f, pal.HazardYellow, pal);

            // Persist all materials cleanly under Assets/Materials/HanoiWorld/ (zero runtime/unpersisted assets!)
            PersistMaterialsOnHierarchy(gym, WorldMaterialsDir);
        }

        private static GameObject BuildCommercialTreadmill(Transform parent, string name, Vector3 localPos, float yawDeg, WorldPalette pal)
        {
            GameObject tm = new GameObject(name);
            tm.transform.SetParent(parent, false);
            tm.transform.localPosition = localPos;
            tm.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

            // Angled dark running belt deck + side safety rails (single compact collider on deck base)
            CreateBox("DeckBase", tm.transform, new Vector3(0f, 0.11f, -0.05f), Quaternion.identity, new Vector3(0.86f, 0.20f, 1.92f), pal.GymFacadeDark, true);
            CreateBox("RunningBelt", tm.transform, new Vector3(0f, 0.22f, -0.10f), Quaternion.Euler(-2.2f, 0f, 0f), new Vector3(0.62f, 0.03f, 1.56f), pal.GymMatHeavy, false);
            CreateBox("SideTrim_L", tm.transform, new Vector3(-0.37f, 0.22f, -0.05f), Quaternion.identity, new Vector3(0.08f, 0.04f, 1.72f), pal.ChromeMetal, false);
            CreateBox("SideTrim_R", tm.transform, new Vector3( 0.37f, 0.22f, -0.05f), Quaternion.identity, new Vector3(0.08f, 0.04f, 1.72f), pal.ChromeMetal, false);
            CreateBox("MotorHood", tm.transform, new Vector3(0f, 0.27f, 0.78f), Quaternion.identity, new Vector3(0.84f, 0.20f, 0.42f), pal.DarkSteel, false);
            CreateBox("MotorHoodAccent", tm.transform, new Vector3(0f, 0.37f, 0.78f), Quaternion.identity, new Vector3(0.68f, 0.03f, 0.08f), pal.GymAccentLime, false);

            // Twin angled upright posts + padded side handrails
            CreateBox("Upright_L", tm.transform, new Vector3(-0.38f, 0.80f, 0.72f), Quaternion.Euler(12f, 0f, 0f), new Vector3(0.08f, 1.18f, 0.10f), pal.DarkSteel, false);
            CreateBox("Upright_R", tm.transform, new Vector3( 0.38f, 0.80f, 0.72f), Quaternion.Euler(12f, 0f, 0f), new Vector3(0.08f, 1.18f, 0.10f), pal.DarkSteel, false);
            CreateBox("Handrail_L", tm.transform, new Vector3(-0.38f, 1.06f, 0.38f), Quaternion.Euler(14f, 0f, 0f), new Vector3(0.06f, 0.06f, 0.72f), pal.GymMatHeavy, false);
            CreateBox("Handrail_R", tm.transform, new Vector3( 0.38f, 1.06f, 0.38f), Quaternion.Euler(14f, 0f, 0f), new Vector3(0.06f, 0.06f, 0.72f), pal.GymMatHeavy, false);

            // Digital Console with glowing cyan screen & red emergency stop button
            CreateBox("ConsoleBody", tm.transform, new Vector3(0f, 1.38f, 0.68f), Quaternion.Euler(34f, 0f, 0f), new Vector3(0.84f, 0.38f, 0.14f), pal.GymFacadeDark, false);
            CreateBox("ConsoleScreen", tm.transform, new Vector3(0f, 1.40f, 0.60f), Quaternion.Euler(34f, 0f, 0f), new Vector3(0.56f, 0.22f, 0.02f), pal.GymAccentCyan, false);
            CreateBox("EmergencyStopKey", tm.transform, new Vector3(0f, 1.24f, 0.56f), Quaternion.Euler(34f, 0f, 0f), new Vector3(0.09f, 0.07f, 0.04f), pal.GymBenchRed, false);
            return tm;
        }

        private static void BuildExerciseBike(Transform parent, string name, Vector3 localPos, float yawDeg, WorldPalette pal)
        {
            GameObject bike = new GameObject(name);
            bike.transform.SetParent(parent, false);
            bike.transform.localPosition = localPos;
            bike.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

            // Compact floor base & stabilizer feet
            CreateBox("BaseRail", bike.transform, new Vector3(0f, 0.06f, 0f), Quaternion.identity, new Vector3(0.42f, 0.10f, 1.18f), pal.DarkSteel, true);
            CreateBox("FootFront", bike.transform, new Vector3(0f, 0.05f,  0.54f), Quaternion.identity, new Vector3(0.56f, 0.08f, 0.10f), pal.GymFacadeDark, false);
            CreateBox("FootRear", bike.transform, new Vector3(0f, 0.05f, -0.54f), Quaternion.identity, new Vector3(0.56f, 0.08f, 0.10f), pal.GymFacadeDark, false);
            // Heavy spin flywheel + frame struts
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "Flywheel", bike.transform, new Vector3(0f, 0.44f, 0.34f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.54f, 0.07f, 0.54f), pal.ChromeMetal);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "FlywheelHub", bike.transform, new Vector3(0f, 0.44f, 0.34f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.24f, 0.09f, 0.24f), pal.GymAccentLime);
            CreateBox("FrameSpine", bike.transform, new Vector3(0f, 0.54f, -0.02f), Quaternion.Euler(-24f, 0f, 0f), new Vector3(0.14f, 0.72f, 0.16f), pal.GymFacadeDark, false);
            // Saddle post & ergonomic seat
            CreateBox("SeatPost", bike.transform, new Vector3(0f, 0.66f, -0.34f), Quaternion.Euler(-10f, 0f, 0f), new Vector3(0.07f, 0.62f, 0.07f), pal.ChromeMetal, false);
            CreateBox("Saddle", bike.transform, new Vector3(0f, 0.98f, -0.36f), Quaternion.identity, new Vector3(0.22f, 0.09f, 0.32f), pal.GymBenchRed, false);
            // Upright handlebar stem + multi-grip handlebars + glowing cyan readout
            CreateBox("HandleStem", bike.transform, new Vector3(0f, 0.76f, 0.36f), Quaternion.Euler(14f, 0f, 0f), new Vector3(0.08f, 0.68f, 0.08f), pal.DarkSteel, false);
            CreateBox("Handlebar", bike.transform, new Vector3(0f, 1.08f, 0.40f), Quaternion.identity, new Vector3(0.54f, 0.06f, 0.12f), pal.GymMatHeavy, false);
            CreateBox("BikeConsole", bike.transform, new Vector3(0f, 1.18f, 0.46f), Quaternion.Euler(35f, 0f, 0f), new Vector3(0.26f, 0.18f, 0.05f), pal.GymAccentCyan, false);
        }

        private static GameObject BuildOlympicBenchPress(Transform parent, string name, Vector3 localPos, float yawDeg, WorldPalette pal)
        {
            GameObject bench = new GameObject(name);
            bench.transform.SetParent(parent, false);
            bench.transform.localPosition = localPos;
            bench.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

            // Heavy steel base + twin J-hook stanchions
            CreateBox("FrameSpine", bench.transform, new Vector3(0f, 0.24f, 0f), Quaternion.identity, new Vector3(0.46f, 0.44f, 1.48f), pal.DarkSteel, true);
            CreateBox("RackFoot_L", bench.transform, new Vector3(-0.56f, 0.06f, -0.52f), Quaternion.identity, new Vector3(0.14f, 0.10f, 0.74f), pal.GymFacadeDark, false);
            CreateBox("RackFoot_R", bench.transform, new Vector3( 0.56f, 0.06f, -0.52f), Quaternion.identity, new Vector3(0.14f, 0.10f, 0.74f), pal.GymFacadeDark, false);
            CreateBox("RackUpright_L", bench.transform, new Vector3(-0.56f, 0.68f, -0.52f), Quaternion.identity, new Vector3(0.10f, 1.24f, 0.10f), pal.GymFacadeDark, false);
            CreateBox("RackUpright_R", bench.transform, new Vector3( 0.56f, 0.68f, -0.52f), Quaternion.identity, new Vector3(0.10f, 1.24f, 0.10f), pal.GymFacadeDark, false);
            CreateBox("JHook_L", bench.transform, new Vector3(-0.56f, 1.14f, -0.45f), Quaternion.identity, new Vector3(0.12f, 0.12f, 0.14f), pal.ChromeMetal, false);
            CreateBox("JHook_R", bench.transform, new Vector3( 0.56f, 1.14f, -0.45f), Quaternion.identity, new Vector3(0.12f, 0.12f, 0.14f), pal.ChromeMetal, false);

            // Cushioned athletic crimson-and-black flat bench pad
            CreateBox("BenchPadBase", bench.transform, new Vector3(0f, 0.46f, 0.08f), Quaternion.identity, new Vector3(0.36f, 0.05f, 1.32f), pal.GymMatHeavy, false);
            CreateBox("BenchPadRed", bench.transform, new Vector3(0f, 0.52f, 0.08f), Quaternion.identity, new Vector3(0.34f, 0.09f, 1.28f), pal.GymBenchRed, false);

            // Loaded Chrome Olympic Barbell resting on J-hooks (2.15m shaft + twin red 20kg & black 15kg/10kg bumper plates!)
            BuildLoadedOlympicBarbell(bench.transform, "OlympicBarbell", new Vector3(0f, 1.18f, -0.46f), pal);
            return bench;
        }

        private static void BuildLoadedOlympicBarbell(Transform parent, string name, Vector3 localPos, WorldPalette pal)
        {
            GameObject bar = new GameObject(name);
            bar.transform.SetParent(parent, false);
            bar.transform.localPosition = localPos;

            CreateDecorativePrimitive(PrimitiveType.Cylinder, "BarShaft", bar.transform, Vector3.zero, Quaternion.Euler(0f, 0f, 90f), new Vector3(0.036f, 1.08f, 0.036f), pal.ChromeMetal);
            for (int side = -1; side <= 1; side += 2)
            {
                string tag = side < 0 ? "L" : "R";
                CreateDecorativePrimitive(PrimitiveType.Cylinder, $"CollarInner_{tag}", bar.transform, new Vector3(side * 0.66f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.08f, 0.025f, 0.08f), pal.ChromeMetal);
                CreateDecorativePrimitive(PrimitiveType.Cylinder, $"Plate20Red_{tag}", bar.transform, new Vector3(side * 0.74f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.45f, 0.038f, 0.45f), pal.GymBenchRed);
                CreateDecorativePrimitive(PrimitiveType.Cylinder, $"Plate15Dark_{tag}", bar.transform, new Vector3(side * 0.83f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.39f, 0.034f, 0.39f), pal.GymMatHeavy);
                CreateDecorativePrimitive(PrimitiveType.Cylinder, $"Plate10Dark_{tag}", bar.transform, new Vector3(side * 0.91f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.33f, 0.028f, 0.33f), pal.DarkSteel);
                CreateDecorativePrimitive(PrimitiveType.Cylinder, $"LockClip_{tag}", bar.transform, new Vector3(side * 0.97f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.07f, 0.022f, 0.07f), pal.HazardYellow);
            }
        }

        private static void BuildOlympicPowerRack(Transform parent, string name, Vector3 localPos, float yawDeg, WorldPalette pal)
        {
            GameObject rack = new GameObject(name);
            rack.transform.SetParent(parent, false);
            rack.transform.localPosition = localPos;
            rack.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

            // Heavy 4-post commercial squat/power cage (1.4m wide x 1.3m deep x 2.3m tall)
            float[] px = { -0.66f, 0.66f };
            float[] pz = { -0.58f, 0.58f };
            for (int ix = 0; ix < 2; ix++)
            {
                for (int iz = 0; iz < 2; iz++)
                {
                    CreateBox($"Post_{ix}_{iz}", rack.transform, new Vector3(px[ix], 1.15f, pz[iz]), Quaternion.identity, new Vector3(0.10f, 2.30f, 0.10f), pal.GymFacadeDark, ix == 0 && iz == 0);
                }
                CreateBox($"BaseRail_{ix}", rack.transform, new Vector3(px[ix], 0.06f, 0f), Quaternion.identity, new Vector3(0.12f, 0.10f, 1.32f), pal.DarkSteel, false);
                CreateBox($"TopRail_{ix}", rack.transform, new Vector3(px[ix], 2.26f, 0f), Quaternion.identity, new Vector3(0.10f, 0.10f, 1.26f), pal.DarkSteel, false);
                CreateBox($"SafetyBar_{ix}", rack.transform, new Vector3(px[ix], 0.84f, 0f), Quaternion.identity, new Vector3(0.07f, 0.07f, 1.16f), pal.HazardYellow, false);
            }
            // Rear top beam + front overhead pull-up bar + loaded squat barbell at shoulder height
            CreateBox("TopCrossRear", rack.transform, new Vector3(0f, 2.26f, -0.58f), Quaternion.identity, new Vector3(1.42f, 0.12f, 0.10f), pal.GymFacadeDark, false);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "TopPullUpBar", rack.transform, new Vector3(0f, 2.22f, 0.58f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.045f, 0.66f, 0.045f), pal.ChromeMetal);
            BuildLoadedOlympicBarbell(rack.transform, "SquatBarbell", new Vector3(0f, 1.44f, 0.44f), pal);

            // Side weight-plate storage horns with spare red/black plates
            for (int side = -1; side <= 1; side += 2)
            {
                CreateDecorativePrimitive(PrimitiveType.Cylinder, $"SparePlateA_{side}", rack.transform, new Vector3(side * 0.80f, 0.48f, -0.58f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.42f, 0.06f, 0.42f), pal.GymBenchRed);
                CreateDecorativePrimitive(PrimitiveType.Cylinder, $"SparePlateB_{side}", rack.transform, new Vector3(side * 0.80f, 1.02f, -0.58f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.34f, 0.05f, 0.34f), pal.GymMatHeavy);
            }

            // Single clean perimeter collider for squat rack footprint
            BoxCollider col = rack.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 1.15f, 0f);
            col.size = new Vector3(1.55f, 2.30f, 1.35f);
        }

        private static void BuildDumbbellRack(Transform parent, string name, Vector3 localPos, float yawDeg, WorldPalette pal)
        {
            GameObject rack = new GameObject(name);
            rack.transform.SetParent(parent, false);
            rack.transform.localPosition = localPos;
            rack.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

            // Heavy 4.8m-long 2-tier commercial steel dumbbell rack
            CreateBox("RackCollider", rack.transform, new Vector3(0f, 0.46f, 0f), Quaternion.identity, new Vector3(4.8f, 0.92f, 0.72f), pal.GymFacadeDark, true);
            // Hide solid inner placeholder renderer so sleek open shelves show cleanly
            Renderer colRend = rack.transform.Find("RackCollider")?.GetComponent<Renderer>();
            if (colRend != null) colRend.enabled = false;

            float[] legXs = { -2.25f, 0f, 2.25f };
            for (int i = 0; i < legXs.Length; i++)
            {
                CreateBox($"Leg_{i}", rack.transform, new Vector3(legXs[i], 0.46f, 0f), Quaternion.identity, new Vector3(0.10f, 0.92f, 0.64f), pal.GymFacadeDark, false);
            }
            // Angled lower & upper steel trays with lime lip trim
            CreateBox("ShelfLower", rack.transform, new Vector3(0f, 0.44f, 0.06f), Quaternion.Euler(14f, 0f, 0f), new Vector3(4.74f, 0.07f, 0.44f), pal.DarkSteel, false);
            CreateBox("ShelfUpper", rack.transform, new Vector3(0f, 0.86f, -0.04f), Quaternion.Euler(14f, 0f, 0f), new Vector3(4.74f, 0.07f, 0.42f), pal.DarkSteel, false);
            CreateBox("ShelfTrimLime", rack.transform, new Vector3(0f, 0.82f, 0.17f), Quaternion.identity, new Vector3(4.74f, 0.04f, 0.03f), pal.GymAccentLime, false);

            // Populate 10 pairs of sculpted hex dumbbells across upper (light-mid) & lower (heavy) tiers
            for (int i = 0; i < 10; i++)
            {
                float x = -2.02f + i * 0.45f;
                float upperHead = 0.11f + i * 0.006f;
                float lowerHead = 0.15f + i * 0.008f;
                BuildRackHexDumbbell(rack.transform, $"DB_Top_{i}", new Vector3(x, 0.94f, -0.02f), upperHead, pal);
                BuildRackHexDumbbell(rack.transform, $"DB_Bot_{i}", new Vector3(x, 0.53f,  0.08f), lowerHead, pal);
            }
        }

        private static void BuildRackHexDumbbell(Transform parent, string name, Vector3 localPos, float headSize, WorldPalette pal)
        {
            GameObject db = new GameObject(name);
            db.transform.SetParent(parent, false);
            db.transform.localPosition = localPos;
            db.transform.localRotation = Quaternion.Euler(14f, 0f, 0f);

            CreateDecorativePrimitive(PrimitiveType.Cylinder, "Handle", db.transform, Vector3.zero, Quaternion.Euler(90f, 0f, 0f), new Vector3(0.032f, 0.15f, 0.032f), pal.ChromeMetal);
            CreateBox("HeadF", db.transform, new Vector3(0f, 0f,  0.14f), Quaternion.Euler(0f, 0f, 30f), new Vector3(headSize, headSize, 0.08f), pal.GymMatHeavy, false);
            CreateBox("HeadB", db.transform, new Vector3(0f, 0f, -0.14f), Quaternion.Euler(0f, 0f, 30f), new Vector3(headSize, headSize, 0.08f), pal.GymMatHeavy, false);
        }

        private static void BuildAdjustableWeightBench(Transform parent, string name, Vector3 localPos, float yawDeg, float inclineDeg, WorldPalette pal)
        {
            GameObject bench = new GameObject(name);
            bench.transform.SetParent(parent, false);
            bench.transform.localPosition = localPos;
            bench.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

            CreateBox("BaseBeam", bench.transform, new Vector3(0f, 0.18f, 0f), Quaternion.identity, new Vector3(0.42f, 0.34f, 1.24f), pal.DarkSteel, true);
            CreateBox("SeatPad", bench.transform, new Vector3(0f, 0.44f, 0.36f), Quaternion.identity, new Vector3(0.34f, 0.09f, 0.42f), pal.GymBenchRed, false);
            float backY = inclineDeg > 5f ? 0.64f : 0.44f;
            float backZ = inclineDeg > 5f ? -0.22f : -0.26f;
            CreateBox("BackPad", bench.transform, new Vector3(0f, backY, backZ), Quaternion.Euler(inclineDeg, 0f, 0f), new Vector3(0.34f, 0.09f, 0.78f), pal.GymBenchRed, false);
        }

        private static GameObject BuildPullUpCableTower(Transform parent, string name, Vector3 localPos, float yawDeg, WorldPalette pal)
        {
            GameObject tower = new GameObject(name);
            tower.transform.SetParent(parent, false);
            tower.transform.localPosition = localPos;
            tower.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

            // Heavy 2.65m tall commercial Multi-Station Pull-Up & Lat Pulldown Cable Tower
            CreateBox("BaseFoot_L", tower.transform, new Vector3(-0.78f, 0.06f, 0.18f), Quaternion.identity, new Vector3(0.14f, 0.10f, 1.75f), pal.GymFacadeDark, false);
            CreateBox("BaseFoot_R", tower.transform, new Vector3( 0.78f, 0.06f, 0.18f), Quaternion.identity, new Vector3(0.14f, 0.10f, 1.75f), pal.GymFacadeDark, false);
            CreateBox("Column_L", tower.transform, new Vector3(-0.78f, 1.32f, -0.20f), Quaternion.identity, new Vector3(0.13f, 2.64f, 0.13f), pal.GymFacadeDark, true);
            CreateBox("Column_R", tower.transform, new Vector3( 0.78f, 1.32f, -0.20f), Quaternion.identity, new Vector3(0.13f, 2.64f, 0.13f), pal.GymFacadeDark, true);
            CreateBox("TopCrossBeam", tower.transform, new Vector3(0f, 2.58f, -0.20f), Quaternion.identity, new Vector3(1.74f, 0.14f, 0.16f), pal.DarkSteel, false);
            CreateBox("TopLimeStripe", tower.transform, new Vector3(0f, 2.58f, -0.11f), Quaternion.identity, new Vector3(1.50f, 0.05f, 0.03f), pal.GymAccentLime, false);

            // Cantilevered Overhead Knurled Pull-Up Bar & Neutral Grip Handles (Y = 2.46m, forward Z = +0.34m)
            CreateBox("PullUpArm_L", tower.transform, new Vector3(-0.62f, 2.52f, 0.08f), Quaternion.identity, new Vector3(0.08f, 0.09f, 0.62f), pal.DarkSteel, false);
            CreateBox("PullUpArm_R", tower.transform, new Vector3( 0.62f, 2.52f, 0.08f), Quaternion.identity, new Vector3(0.08f, 0.09f, 0.62f), pal.DarkSteel, false);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "OverheadPullUpBar", tower.transform, new Vector3(0f, 2.48f, 0.36f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.044f, 0.76f, 0.044f), pal.ChromeMetal);
            CreateBox("NeutralGrip_L", tower.transform, new Vector3(-0.24f, 2.44f, 0.48f), Quaternion.identity, new Vector3(0.04f, 0.04f, 0.24f), pal.GymMatHeavy, false);
            CreateBox("NeutralGrip_R", tower.transform, new Vector3( 0.24f, 2.44f, 0.48f), Quaternion.identity, new Vector3(0.04f, 0.04f, 0.24f), pal.GymMatHeavy, false);

            // Black Weight Stack (12 bricks) + Twin Chrome Guide Rods + Bright Yellow Selector Pin
            CreateBox("StackShroudBack", tower.transform, new Vector3(0f, 1.05f, -0.44f), Quaternion.identity, new Vector3(0.62f, 1.95f, 0.06f), pal.DarkSteel, true);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "GuideRod_L", tower.transform, new Vector3(-0.18f, 1.24f, -0.22f), Quaternion.identity, new Vector3(0.025f, 1.15f, 0.025f), pal.ChromeMetal);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "GuideRod_R", tower.transform, new Vector3( 0.18f, 1.24f, -0.22f), Quaternion.identity, new Vector3(0.025f, 1.15f, 0.025f), pal.ChromeMetal);
            for (int w = 0; w < 12; w++)
            {
                CreateBox($"WeightPlate_{w}", tower.transform, new Vector3(0f, 0.24f + w * 0.105f, -0.22f), Quaternion.identity, new Vector3(0.46f, 0.085f, 0.22f), w % 2 == 0 ? pal.GymMatHeavy : pal.GymFacadeDark, false);
            }
            CreateBox("YellowWeightPin", tower.transform, new Vector3(0f, 0.76f, -0.06f), Quaternion.identity, new Vector3(0.07f, 0.05f, 0.12f), pal.HazardYellow, false);

            // Overhead Pulley Wheel + Cable + Lat Pulldown Handle + Cushioned Lat Seat & Thigh Rollers
            CreateBox("PulleyArm", tower.transform, new Vector3(0f, 2.58f, 0.22f), Quaternion.identity, new Vector3(0.12f, 0.12f, 0.88f), pal.DarkSteel, false);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "PulleyWheel", tower.transform, new Vector3(0f, 2.46f, 0.56f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.18f, 0.04f, 0.18f), pal.GymAccentCyan);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "CableDrop", tower.transform, new Vector3(0f, 2.16f, 0.56f), Quaternion.identity, new Vector3(0.014f, 0.28f, 0.014f), pal.ChromeMetal);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "LatPulldownBar", tower.transform, new Vector3(0f, 1.88f, 0.56f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.036f, 0.56f, 0.036f), pal.ChromeMetal);
            CreateBox("LatSeatPost", tower.transform, new Vector3(0f, 0.24f, 0.62f), Quaternion.identity, new Vector3(0.14f, 0.46f, 0.14f), pal.DarkSteel, false);
            CreateBox("LatSeatPad", tower.transform, new Vector3(0f, 0.50f, 0.62f), Quaternion.identity, new Vector3(0.42f, 0.09f, 0.44f), pal.GymBenchRed, false);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "ThighPad_L", tower.transform, new Vector3(-0.18f, 0.76f, 0.34f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.12f, 0.16f, 0.12f), pal.GymMatHeavy);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "ThighPad_R", tower.transform, new Vector3( 0.18f, 0.76f, 0.34f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.12f, 0.16f, 0.12f), pal.GymMatHeavy);

            return tower;
        }

        private static void BuildGymKettlebell(Transform parent, string name, Vector3 localPos, float bodyDia, Material accentMat, WorldPalette pal)
        {
            GameObject kb = new GameObject(name);
            kb.transform.SetParent(parent, false);
            kb.transform.localPosition = localPos;

            CreateDecorativePrimitive(PrimitiveType.Sphere, "Body", kb.transform, new Vector3(0f, bodyDia * 0.46f, 0f), Quaternion.identity, new Vector3(bodyDia, bodyDia * 0.92f, bodyDia), pal.GymMatHeavy);
            CreateBox("HandleTop", kb.transform, new Vector3(0f, bodyDia * 1.18f, 0f), Quaternion.identity, new Vector3(bodyDia * 0.85f, 0.036f, 0.036f), accentMat, false);
            CreateBox("HandleL", kb.transform, new Vector3(-bodyDia * 0.38f, bodyDia * 0.98f, 0f), Quaternion.identity, new Vector3(0.034f, bodyDia * 0.44f, 0.034f), accentMat, false);
            CreateBox("HandleR", kb.transform, new Vector3( bodyDia * 0.38f, bodyDia * 0.98f, 0f), Quaternion.identity, new Vector3(0.034f, bodyDia * 0.44f, 0.034f), accentMat, false);
        }

        private static void BuildGymLockerBank(Transform parent, string name, Vector3 localPos, WorldPalette pal)
        {
            GameObject bank = new GameObject(name);
            bank.transform.SetParent(parent, false);
            bank.transform.localPosition = localPos;

            CreateBox("LockerBody", bank.transform, new Vector3(0f, 0.98f, 0f), Quaternion.identity, new Vector3(4.0f, 1.96f, 0.54f), pal.GymFacadeDark, true);
            for (int i = 0; i < 8; i++)
            {
                float lx = -1.75f + i * 0.50f;
                Material doorMat = i % 2 == 0 ? pal.GymTealStripe : pal.DarkSteel;
                CreateBox($"LockerDoor_{i}", bank.transform, new Vector3(lx, 0.98f, 0.28f), Quaternion.identity, new Vector3(0.45f, 1.84f, 0.03f), doorMat, false);
                CreateBox($"LockerHandle_{i}", bank.transform, new Vector3(lx + 0.14f, 1.06f, 0.31f), Quaternion.identity, new Vector3(0.03f, 0.16f, 0.03f), pal.ChromeMetal, false);
            }
        }

        // ------------------------------------------------------------------
        // 3B. Cây xăng Petrolimex Lê Quang Đạo at (-131, 0, -56)
        // ------------------------------------------------------------------

        private static void BuildPetrolimexGasStation(Transform parent, WorldPalette pal)
        {
            GameObject gas = new GameObject("GasStation_Petrolimex_LeQuangDao");
            gas.transform.SetParent(parent, false);
            gas.transform.position = GasStationPos; // (-131, 0, -56), East side of Lê Quang Đạo facing West (-X) toward road!

            // Flush concrete refueling apron connecting seamlessly to Đường Lê Quang Đạo (X = -141.5 -> local -10.5)
            CreateBox("GasApron_Concrete", gas.transform, new Vector3(-0.5f, 0.019f, 0f), Quaternion.identity, new Vector3(21.0f, 0.020f, 22.0f), pal.SidewalkStone, false);
            CreateBox("GasApron_LaneStripeN", gas.transform, new Vector3(-3.5f, 0.036f,  7.2f), Quaternion.identity, new Vector3(11.0f, 0.008f, 0.20f), pal.HazardYellow, false);
            CreateBox("GasApron_LaneStripeS", gas.transform, new Vector3(-3.5f, 0.036f, -7.2f), Quaternion.identity, new Vector3(11.0f, 0.008f, 0.20f), pal.HazardYellow, false);

            // Iconic Blue-and-Orange Petrolimex Overhead Canopy (13m x 16.5m at Y = 5.25m) with emissive night-glow accent!
            CreateBox("Canopy_WhiteSoffit", gas.transform, new Vector3(-1.5f, 4.92f, 0f), Quaternion.identity, new Vector3(12.6f, 0.18f, 16.2f), pal.CeramicWhite, false);
            CreateBox("Canopy_BlueFascia", gas.transform, new Vector3(-1.5f, 5.42f, 0f), Quaternion.identity, new Vector3(13.2f, 0.88f, 16.8f), pal.PetrolimexBlue, false);
            CreateBox("Canopy_OrangeBand", gas.transform, new Vector3(-1.5f, 5.98f, 0f), Quaternion.identity, new Vector3(13.3f, 0.30f, 16.9f), pal.PetrolimexOrangeGlow, false);
            CreateBox("Canopy_OrangeLowerStripe", gas.transform, new Vector3(-1.5f, 4.98f, 0f), Quaternion.identity, new Vector3(13.28f, 0.12f, 16.88f), pal.PetrolimexOrangeGlow, false);

            // Crisp canopy signs facing West (toward Lê Quang Đạo) & South (toward riders exiting Làng Phú Đô)
            CreateWorldSignText("GasSign_WestTitle", gas.transform, new Vector3(-8.16f, 5.56f, 0f), Vector3.left, "CÂY XĂNG LÊ QUANG ĐẠO", 11.8f, 0.62f, 54, Color.white);
            CreateWorldSignText("GasSign_WestSub", gas.transform, new Vector3(-8.16f, 5.14f, 0f), Vector3.left, "PETROLIMEX · RON 95-III · E5 RON 92", 10.6f, 0.34f, 24, new Color(1.0f, 0.86f, 0.38f, 1f));
            CreateWorldSignText("GasSign_SouthTitle", gas.transform, new Vector3(-1.5f, 5.48f, -8.46f), Vector3.back, "CÂY XĂNG LÊ QUANG ĐẠO · PETROLIMEX", 11.4f, 0.60f, 44, Color.white);

            // Bright canopy LED ceiling panels + illumination
            for (int l = -1; l <= 1; l++)
            {
                CreateBox($"CanopyLight_{l + 2}", gas.transform, new Vector3(-1.5f, 4.81f, l * 4.4f), Quaternion.identity, new Vector3(2.8f, 0.04f, 1.4f), pal.CeilingPanelGlow, false);
            }
            CreatePointLight("GasCanopyLight_S", gas.transform, new Vector3(-1.5f, 4.4f, -3.5f), new Color(0.98f, 0.99f, 1f, 1f), 9.0f, 18f);
            CreatePointLight("GasCanopyLight_N", gas.transform, new Vector3(-1.5f, 4.4f,  3.5f), new Color(0.98f, 0.99f, 1f, 1f), 9.0f, 18f);

            // 4 Structural Canopy Columns (placed on the 2 dispenser islands so drive-through lanes stay wide open!)
            float[] colXs = { -3.6f, 0.6f };
            float[] colZs = { -4.2f, 4.2f };
            for (int ix = 0; ix < colXs.Length; ix++)
            {
                for (int iz = 0; iz < colZs.Length; iz++)
                {
                    CreateBox($"CanopyPillar_{ix}_{iz}", gas.transform, new Vector3(colXs[ix], 2.50f, colZs[iz]), Quaternion.identity, new Vector3(0.46f, 4.90f, 0.46f), pal.PetrolimexBlue, true);
                    CreateBox($"CanopyPillarStripe_{ix}_{iz}", gas.transform, new Vector3(colXs[ix], 1.15f, colZs[iz]), Quaternion.identity, new Vector3(0.50f, 0.36f, 0.50f), pal.PetrolimexOrange, false);
                }
            }

            // 2 Detailed Fuel Dispenser Islands (North & South) with twin pumps, digital displays, hoses & fire extinguishers
            for (int isl = 0; isl < colZs.Length; isl++)
            {
                float iz = colZs[isl];
                GameObject island = new GameObject($"FuelIsland_{isl + 1}");
                island.transform.SetParent(gas.transform, false);
                island.transform.localPosition = new Vector3(-1.5f, 0f, iz);

                CreateBox("IslandCurb", island.transform, new Vector3(0f, 0.11f, 0f), Quaternion.identity, new Vector3(5.8f, 0.22f, 1.45f), pal.HazardYellow, true);
                CreateBox("IslandDeck", island.transform, new Vector3(0f, 0.23f, 0f), Quaternion.identity, new Vector3(5.6f, 0.04f, 1.32f), pal.GarageConcrete, false);

                float[] pumpXs = { -1.1f, 1.1f };
                for (int p = 0; p < pumpXs.Length; p++)
                {
                    float px = pumpXs[p];
                    CreateBox($"PumpBase_{p}", island.transform, new Vector3(px, 0.72f, 0f), Quaternion.identity, new Vector3(0.76f, 0.96f, 0.52f), pal.PetrolimexBlue, false);
                    CreateBox($"PumpUpper_{p}", island.transform, new Vector3(px, 1.56f, 0f), Quaternion.identity, new Vector3(0.76f, 0.72f, 0.50f), pal.PetrolimexOrange, false);
                    CreateBox($"PumpCap_{p}", island.transform, new Vector3(px, 1.96f, 0f), Quaternion.identity, new Vector3(0.84f, 0.12f, 0.58f), pal.PetrolimexBlue, false);
                    CreateBox($"PumpScreenN_{p}", island.transform, new Vector3(px, 1.54f,  0.26f), Quaternion.identity, new Vector3(0.54f, 0.36f, 0.03f), pal.ScannerGlow, false);
                    CreateBox($"PumpScreenS_{p}", island.transform, new Vector3(px, 1.54f, -0.26f), Quaternion.identity, new Vector3(0.54f, 0.36f, 0.03f), pal.ScannerGlow, false);
                    // Hanging black fuel hose & chrome nozzle
                    CreateBox($"PumpHose_{p}", island.transform, new Vector3(px + 0.42f, 1.18f, 0.08f), Quaternion.Euler(0f, 0f, 8f), new Vector3(0.06f, 0.92f, 0.06f), pal.DarkSteel, false);
                    CreateBox($"PumpNozzle_{p}", island.transform, new Vector3(px + 0.42f, 1.48f, 0.14f), Quaternion.identity, new Vector3(0.10f, 0.16f, 0.16f), pal.ChromeMetal, false);
                }

                // Red safety fire extinguisher on island end
                CreateDecorativePrimitive(PrimitiveType.Cylinder, "FireExtinguisher", island.transform, new Vector3(-2.45f, 0.54f, 0f), Quaternion.identity, new Vector3(0.20f, 0.30f, 0.20f), pal.PhoRed);
            }

            // Roadside Petrolimex Price Totem Sign at NW corner of apron
            GameObject totem = new GameObject("Petrolimex_PriceTotem");
            totem.transform.SetParent(gas.transform, false);
            totem.transform.localPosition = new Vector3(-8.8f, 0f, -8.8f);
            CreateBox("TotemBody", totem.transform, new Vector3(0f, 2.55f, 0f), Quaternion.identity, new Vector3(0.45f, 5.10f, 1.85f), pal.PetrolimexBlue, true);
            CreateBox("TotemTopOrange", totem.transform, new Vector3(0f, 4.75f, 0f), Quaternion.identity, new Vector3(0.50f, 0.85f, 1.92f), pal.PetrolimexOrange, false);
            CreateBox("TotemPricePanel", totem.transform, new Vector3(-0.24f, 2.70f, 0f), Quaternion.identity, new Vector3(0.04f, 2.35f, 1.55f), pal.DarkSteel, false);
            CreateWorldSignText("TotemText_W", totem.transform, new Vector3(-0.28f, 2.75f, 0f), Vector3.left, "PETROLIMEX\nRON 95: 21.500\nE5 92: 20.400", 1.48f, 2.15f, 26, new Color(1.0f, 0.88f, 0.36f, 1f));

            // Small Petrolimex Cashier & Oil Shop Booth on East side of apron
            GameObject booth = new GameObject("Petrolimex_CashierBooth");
            booth.transform.SetParent(gas.transform, false);
            booth.transform.localPosition = new Vector3(7.2f, 0f, 0f);
            CreateBox("BoothBody", booth.transform, new Vector3(0f, 1.65f, 0f), Quaternion.identity, new Vector3(4.2f, 3.3f, 7.6f), pal.WallOfficeLight, true);
            CreateBox("BoothFasciaBlue", booth.transform, new Vector3(0f, 3.45f, 0f), Quaternion.identity, new Vector3(4.5f, 0.45f, 7.9f), pal.PetrolimexBlue, false);
            CreateBox("BoothFasciaOrange", booth.transform, new Vector3(0f, 3.74f, 0f), Quaternion.identity, new Vector3(4.55f, 0.18f, 7.95f), pal.PetrolimexOrange, false);
            CreateBox("BoothGlass", booth.transform, new Vector3(-2.12f, 1.55f, 0f), Quaternion.identity, new Vector3(0.08f, 2.15f, 5.4f), pal.GlassTintBlue, false);
            BuildStylizedNpc("GasAttendant_NPC", gas.transform, new Vector3(3.2f, 0.04f, -1.5f), Quaternion.Euler(0f, -90f, 0f), CharacterVisualPreset.GoldmoonColleague, new Color(0.08f, 0.34f, 0.72f, 1f), isSeated: false);

            // GasStation InteractableStation right at (-131, 0, -56), AllowWhileRiding = true, radius = 7.5f!
            GameObject gasStationNode = new GameObject("Station_GasStation");
            gasStationNode.transform.SetParent(gas.transform, false);
            gasStationNode.transform.localPosition = Vector3.zero;
            ConfigureStation(gasStationNode, StationType.GasStation, "Cây xăng Petrolimex Lê Quang Đạo", 7.5f, true);
        }

        // ------------------------------------------------------------------
        // 4. Zone 3 — Phố Đình Thôn (Chỗ làm của Linh) at (-65, 0, -2)
        // ------------------------------------------------------------------

        private static void BuildDinhThonWorkplace(Transform parent, WorldPalette pal, out Transform dinhThonWaitPoint)
        {
            // Positioned on North side of Mễ Trì / Đình Thôn road (road centerline Z=-15, North curb edge Z=-6.5)
            // Fits cleanly inside BuildDinhThonStreetscape's reserved gap X in [-81, -49]!
            GameObject root = new GameObject("DinhThonWorkplace");
            root.transform.SetParent(parent, false);
            root.transform.position = DinhThonWorkplacePos;

            // Curbside drop-off bay paving flush to road curb edge (world Z in [-6.5, -1.0])
            CreateBox("DropOffBay", root.transform, new Vector3(0f, 0.019f, -2.0f), Quaternion.identity, new Vector3(18f, 0.020f, 5.2f), pal.SidewalkStone, false);

            // Stylized modern office block facing South (-Z) toward Phố Đình Thôn road
            CreateBox("OfficeMainBlock", root.transform, new Vector3(0f, 7.0f, 6.5f), Quaternion.identity, new Vector3(16.5f, 14f, 11.5f), pal.WallOfficeLight, true);
            CreateBox("OfficeAccentBand", root.transform, new Vector3(0f, 10.4f, 0.72f), Quaternion.identity, new Vector3(16.0f, 1.4f, 0.26f), pal.FabricMint, false);
            CreateBox("OfficeGlassCurtain", root.transform, new Vector3(0f, 6.8f, 0.70f), Quaternion.identity, new Vector3(13.2f, 6.4f, 0.22f), pal.GlassTintBlue, false);
            // Ground-floor glass office front with aluminum mullions & warm glowing reception backdrop
            CreateBox("OfficeGroundGlass", root.transform, new Vector3(0f, 1.80f, 0.68f), Quaternion.identity, new Vector3(13.2f, 3.4f, 0.16f), pal.GlassClear, false);
            CreateBox("OfficeLobbyInteriorGlow", root.transform, new Vector3(0f, 1.80f, 0.80f), Quaternion.identity, new Vector3(12.2f, 3.0f, 0.06f), pal.WallPlasterWarm, false);
            CreateBox("OfficeDoorFrame_L", root.transform, new Vector3(-1.35f, 1.45f, 0.62f), Quaternion.identity, new Vector3(0.12f, 2.9f, 0.18f), pal.DarkSteel, false);
            CreateBox("OfficeDoorFrame_R", root.transform, new Vector3( 1.35f, 1.45f, 0.62f), Quaternion.identity, new Vector3(0.12f, 2.9f, 0.18f), pal.DarkSteel, false);
            CreateBox("OfficeDoorHandle_L", root.transform, new Vector3(-0.18f, 1.22f, 0.56f), Quaternion.identity, new Vector3(0.04f, 0.55f, 0.06f), pal.ChromeMetal, false);
            CreateBox("OfficeDoorHandle_R", root.transform, new Vector3( 0.18f, 1.22f, 0.56f), Quaternion.identity, new Vector3(0.04f, 0.55f, 0.06f), pal.ChromeMetal, false);
            for (float mx = -6.0f; mx <= 6.0f; mx += 2.4f)
            {
                CreateBox($"OfficeMullion_{mx:F1}", root.transform, new Vector3(mx, 5.2f, 0.60f), Quaternion.identity, new Vector3(0.12f, 10.0f, 0.14f), pal.DarkSteel, false);
            }
            CreateBox("OfficeRoofCap", root.transform, new Vector3(0f, 14.25f, 6.5f), Quaternion.identity, new Vector3(17.1f, 0.5f, 12.1f), pal.DarkSteel, false);

            // Architectural slatted awning canopy projecting South (-Z) over the waiting bay
            CreateBox("EntranceCanopy", root.transform, new Vector3(0f, 3.65f, -0.8f), Quaternion.identity, new Vector3(8.4f, 0.22f, 3.6f), pal.DarkSteel, false);
            for (int sl = -5; sl <= 5; sl++)
            {
                CreateBox($"CanopySlat_{sl}", root.transform, new Vector3(sl * 0.72f, 3.52f, -0.8f), Quaternion.identity, new Vector3(0.28f, 0.06f, 3.3f), pal.WoodSlatWarm, false);
            }
            CreateBox("CanopyPillar_L", root.transform, new Vector3(-3.6f, 1.82f, -2.3f), Quaternion.identity, new Vector3(0.26f, 3.65f, 0.26f), pal.DarkSteel, true);
            CreateBox("CanopyPillar_R", root.transform, new Vector3( 3.6f, 1.82f, -2.3f), Quaternion.identity, new Vector3(0.26f, 3.65f, 0.26f), pal.DarkSteel, true);
            CreateBox("SignStrip", root.transform, new Vector3(0f, 3.96f, -2.62f), Quaternion.identity, new Vector3(6.4f, 0.62f, 0.16f), pal.WallGoldmoonNavy, false);
            CreateBox("SignStripAccent", root.transform, new Vector3(0f, 3.66f, -2.66f), Quaternion.identity, new Vector3(6.4f, 0.08f, 0.10f), pal.ScannerGlow, false);
            CreateWorldSignText("DinhThonSignText", root.transform, new Vector3(0f, 3.97f, -2.72f), Vector3.back, "PHỐ ĐÌNH THÔN · VĂN PHÒNG LINH", 5.8f, 0.52f, 34, new Color(0.95f, 0.99f, 1f, 1f));

            // Sidewalk benches & planter boxes flanking the drop-off bay (clear of center drop-off!)
            BuildSidewalkBench("DinhThonBench_L", root.transform, new Vector3(-5.8f, 0.02f, -1.5f), Quaternion.Euler(0f, 180f, 0f), pal);
            BuildSidewalkBench("DinhThonBench_R", root.transform, new Vector3( 5.8f, 0.02f, -1.5f), Quaternion.Euler(0f, 180f, 0f), pal);
            BuildPlanterBox("DinhThonPlanter_L", root.transform, new Vector3(-7.6f, 0.02f, -1.6f), Quaternion.identity, 1.5f, pal);
            BuildPlanterBox("DinhThonPlanter_R", root.transform, new Vector3( 7.6f, 0.02f, -1.6f), Quaternion.identity, 1.5f, pal);
            CreatePointLight("DinhThonCanopyLight", root.transform, new Vector3(0f, 3.25f, -1.0f), new Color(1f, 0.95f, 0.86f, 1f), 5.5f, 10f);

            // Station: DinhThonStop at world (-65, 0, -7.5) right beside the curb (AllowWhileRiding=true, radius 6.5m)
            GameObject stopStation = new GameObject("Station_DinhThonStop");
            stopStation.transform.SetParent(root.transform, false);
            stopStation.transform.localPosition = new Vector3(0f, 0f, -5.5f);
            ConfigureStation(stopStation, StationType.DinhThonStop, "Phố Đình Thôn — Chỗ làm của Linh", 6.5f, true);

            // Linh wait point at world (-65, 0.1, -5.5) facing South toward approaching scooter
            dinhThonWaitPoint = CreateAnchor("Linh_DinhThonWaitPoint", root.transform, new Vector3(0f, 0.10f, -3.5f), Quaternion.Euler(0f, 180f, 0f));
        }

        // ------------------------------------------------------------------
        // 5. Zone 5 — Cao ốc 789 (147 Hoàng Quốc Việt) + Sảnh Lễ Tân Tầng 1 + Hầm gửi xe B1
        // ------------------------------------------------------------------

        private static void BuildTower789AndGroundLobby(
            Transform parent,
            WorldPalette pal,
            out Transform groundLobbySpawn,
            out Transform tower789BasementSpawn)
        {
            GameObject towerGroup = new GameObject("Tower789_147HoangQuocViet");
            towerGroup.transform.SetParent(parent, false);

            // Instantiate PF_Tower789_Shell.prefab at (+135, 0, +332) on the South (RIGHT) side of Hoàng Quốc Việt!
            GameObject towerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Tower789PrefabPath);
            if (towerPrefab != null)
            {
                GameObject towerInstance = (GameObject)PrefabUtility.InstantiatePrefab(towerPrefab);
                towerInstance.name = "PF_Tower789_Shell";
                towerInstance.transform.SetParent(towerGroup.transform, true);
                towerInstance.transform.SetPositionAndRotation(Tower789Pos, Quaternion.Euler(0f, 90f, 0f));
            }
            else
            {
                Debug.LogWarning($"[HanoiGoldmoonWorldBuilder] Could not load {Tower789PrefabPath}; creating fallback skyscraper.");
                CreateBox("FallbackTower789", towerGroup.transform, new Vector3(Tower789Pos.x, 45f, Tower789Pos.z), Quaternion.identity, new Vector3(28f, 90f, 28f), pal.GlassTintBlue, true);
            }

            // Sleek glass-and-marble walk-in Sảnh Lễ Tân Tầng 1 at Tower 789 North entrance (+135.5, 0.43, +351.2)
            GameObject lobby = new GameObject("Tower789_GroundLobby");
            lobby.transform.SetParent(towerGroup.transform, false);
            lobby.transform.position = new Vector3(135.5f, 0.43f, 351.2f);

            // Solid polished marble floor slab (world Y = 0.00..0.43) + gold lobby inlay + granite entry steps
            CreateBox("LobbyMarbleFloor", lobby.transform, new Vector3(0f, -0.215f, 0f), Quaternion.identity, new Vector3(14.2f, 0.43f, 6.2f), pal.MarbleFloor, true);
            CreateBox("LobbyInlayBorder_N", lobby.transform, new Vector3(0f, 0.004f,  2.35f), Quaternion.identity, new Vector3(11.4f, 0.008f, 0.08f), pal.GoldAccent, false);
            CreateBox("LobbyInlayBorder_S", lobby.transform, new Vector3(0f, 0.004f, -2.35f), Quaternion.identity, new Vector3(11.4f, 0.008f, 0.08f), pal.GoldAccent, false);
            CreateBox("LobbyEntryStep_Upper", lobby.transform, new Vector3(0f, -0.285f, 3.45f), Quaternion.identity, new Vector3(6.6f, 0.29f, 0.9f), pal.SidewalkStone, true);
            CreateBox("LobbyEntryStep_Lower", lobby.transform, new Vector3(0f, -0.355f, 4.15f), Quaternion.identity, new Vector3(6.6f, 0.15f, 0.9f), pal.SidewalkStone, true);

            // Glass side walls, solid South back wall, wide 5.6m open North entrance facing HQV
            CreateBox("LobbyWall_West", lobby.transform, new Vector3(-7.1f, 2.55f, 0f), Quaternion.identity, new Vector3(0.24f, 5.1f, 6.2f), pal.GlassClear, true);
            CreateBox("LobbyWall_East", lobby.transform, new Vector3( 7.1f, 2.55f, 0f), Quaternion.identity, new Vector3(0.24f, 5.1f, 6.2f), pal.GlassClear, true);
            CreateBox("LobbyWall_South", lobby.transform, new Vector3(0f, 2.55f, -3.0f), Quaternion.identity, new Vector3(14.4f, 5.1f, 0.24f), pal.WallOfficeLight, true);

            // Warm vertical wood-slat accent wall along South lobby feature wall + glowing "789" plaque
            for (float sx = -6.5f; sx <= 6.5f; sx += 0.34f)
            {
                if ((sx > -1.9f && sx < 0.9f) || (sx > 1.0f && sx < 6.4f)) continue;
                CreateBox($"LobbySlat_{sx:F2}", lobby.transform, new Vector3(sx, 2.52f, -2.84f), Quaternion.identity, new Vector3(0.14f, 4.85f, 0.08f), pal.WoodSlatWarm, false);
            }
            CreateBox("LobbyPlaqueBack_Navy", lobby.transform, new Vector3(-0.50f, 2.75f, -2.84f), Quaternion.identity, new Vector3(2.65f, 1.85f, 0.10f), pal.WallGoldmoonNavy, false);
            CreateBox("LobbyPlaqueTrim_Top", lobby.transform, new Vector3(-0.50f, 3.68f, -2.79f), Quaternion.identity, new Vector3(2.70f, 0.09f, 0.06f), pal.GoldGlow, false);
            CreateBox("LobbyPlaqueTrim_Bot", lobby.transform, new Vector3(-0.50f, 1.82f, -2.79f), Quaternion.identity, new Vector3(2.70f, 0.09f, 0.06f), pal.GoldGlow, false);
            CreateWorldSignText("LobbyPlaque789_Num", lobby.transform, new Vector3(-0.50f, 2.94f, -2.76f), Vector3.forward, "789", 2.3f, 1.10f, 128, new Color(1.0f, 0.86f, 0.36f, 1f));
            CreateWorldSignText("LobbyPlaque789_Sub", lobby.transform, new Vector3(-0.50f, 2.18f, -2.76f), Vector3.forward, "CAO ỐC 789 · 147 HOÀNG QUỐC VIỆT", 2.5f, 0.36f, 22, new Color(0.95f, 0.97f, 1.0f, 1f));

            // Front North glass panels leaving wide 5.6m open walk-in entrance
            CreateBox("LobbyFront_Left", lobby.transform, new Vector3(-4.95f, 2.55f, 3.0f), Quaternion.identity, new Vector3(4.3f, 5.1f, 0.20f), pal.GlassClear, true);
            CreateBox("LobbyFront_Right", lobby.transform, new Vector3( 4.95f, 2.55f, 3.0f), Quaternion.identity, new Vector3(4.3f, 5.1f, 0.20f), pal.GlassClear, true);

            // Architectural roof slab, glowing ceiling light strips + Goldmoon navy/gold entrance marquee
            CreateBox("LobbyRoof", lobby.transform, new Vector3(0f, 5.25f, 0f), Quaternion.identity, new Vector3(15.0f, 0.34f, 6.9f), pal.DarkSteel, true);
            CreateBox("LobbyCeilingStrip_L", lobby.transform, new Vector3(-3.2f, 5.04f, 0f), Quaternion.identity, new Vector3(4.2f, 0.06f, 0.36f), pal.CeilingPanelGlow, false);
            CreateBox("LobbyCeilingStrip_R", lobby.transform, new Vector3( 3.2f, 5.04f, 0f), Quaternion.identity, new Vector3(4.2f, 0.06f, 0.36f), pal.CeilingPanelGlow, false);
            CreateBox("LobbyMarquee_Navy", lobby.transform, new Vector3(0f, 4.88f, 3.40f), Quaternion.identity, new Vector3(10.6f, 0.92f, 0.42f), pal.WallGoldmoonNavy, false);
            CreateBox("LobbyMarquee_GoldStrip", lobby.transform, new Vector3(0f, 4.46f, 3.62f), Quaternion.identity, new Vector3(10.4f, 0.14f, 0.10f), pal.GoldGlow, false);
            CreateWorldSignText("LobbyMarqueeText", lobby.transform, new Vector3(0f, 4.92f, 3.64f), Vector3.forward, "SẢNH LỄ TÂN CAO ỐC 789 · GOLDMOON T18", 9.8f, 0.65f, 42, new Color(1.0f, 0.88f, 0.42f, 1f));

            CreatePointLight("LobbyLight_Center", lobby.transform, new Vector3(-0.5f, 4.45f, 0.2f), new Color(1f, 0.97f, 0.90f, 1f), 9.5f, 18f);
            CreatePointLight("LobbyLight_Elevator", lobby.transform, new Vector3( 3.5f, 4.25f, -0.4f), new Color(1f, 0.96f, 0.88f, 1f), 7.2f, 15f);

            // Curved-profile Reception Counter + Dual Monitor + Card Tray + Receptionist NPC (West side of lobby)
            GameObject receptionGo = new GameObject("Station_Tower789Reception");
            receptionGo.transform.SetParent(lobby.transform, false);
            receptionGo.transform.localPosition = new Vector3(-3.8f, 0f, -0.3f);

            CreateBox("ReceptionDesk_Base", receptionGo.transform, new Vector3(-0.70f, 0.56f, 0f), Quaternion.identity, new Vector3(1.05f, 1.12f, 3.1f), pal.WallGoldmoonNavy, true);
            CreateBox("ReceptionDesk_WingN", receptionGo.transform, new Vector3(-0.92f, 0.56f,  1.68f), Quaternion.Euler(0f,  26f, 0f), new Vector3(0.96f, 1.12f, 0.72f), pal.WallGoldmoonNavy, false);
            CreateBox("ReceptionDesk_WingS", receptionGo.transform, new Vector3(-0.92f, 0.56f, -1.68f), Quaternion.Euler(0f, -26f, 0f), new Vector3(0.96f, 1.12f, 0.72f), pal.WallGoldmoonNavy, false);
            CreateBox("ReceptionDesk_Top", receptionGo.transform, new Vector3(-0.70f, 1.15f, 0f), Quaternion.identity, new Vector3(1.22f, 0.08f, 3.35f), pal.MarbleFloor, false);
            CreateBox("ReceptionDesk_TopWingN", receptionGo.transform, new Vector3(-0.92f, 1.15f,  1.72f), Quaternion.Euler(0f,  26f, 0f), new Vector3(1.10f, 0.08f, 0.78f), pal.MarbleFloor, false);
            CreateBox("ReceptionDesk_TopWingS", receptionGo.transform, new Vector3(-0.92f, 1.15f, -1.72f), Quaternion.Euler(0f, -26f, 0f), new Vector3(1.10f, 0.08f, 0.78f), pal.MarbleFloor, false);
            CreateBox("ReceptionDesk_GoldBar", receptionGo.transform, new Vector3(-0.15f, 0.62f, 0f), Quaternion.identity, new Vector3(0.06f, 0.10f, 3.05f), pal.GoldGlow, false);
            CreateBox("ReceptionDesk_WoodRib", receptionGo.transform, new Vector3(-0.17f, 0.30f, 0f), Quaternion.identity, new Vector3(0.04f, 0.42f, 2.95f), pal.WoodSlatWarm, false);

            CreateBox("ReceptionMonitor_Stand", receptionGo.transform, new Vector3(-0.92f, 1.30f, 0.12f), Quaternion.identity, new Vector3(0.08f, 0.24f, 0.16f), pal.DarkSteel, false);
            CreateBox("ReceptionMonitor_L", receptionGo.transform, new Vector3(-0.88f, 1.48f, -0.22f), Quaternion.Euler(0f, -14f, 0f), new Vector3(0.04f, 0.34f, 0.56f), pal.DarkSteel, false);
            CreateBox("ReceptionMonitor_ScreenL", receptionGo.transform, new Vector3(-0.91f, 1.48f, -0.22f), Quaternion.Euler(0f, -14f, 0f), new Vector3(0.01f, 0.30f, 0.50f), pal.LaptopScreenGlow, false);
            CreateBox("ReceptionMonitor_R", receptionGo.transform, new Vector3(-0.88f, 1.48f,  0.46f), Quaternion.Euler(0f,  14f, 0f), new Vector3(0.04f, 0.34f, 0.56f), pal.DarkSteel, false);
            CreateBox("ReceptionMonitor_ScreenR", receptionGo.transform, new Vector3(-0.91f, 1.48f,  0.46f), Quaternion.Euler(0f,  14f, 0f), new Vector3(0.01f, 0.30f, 0.50f), pal.LaptopScreenGlow, false);
            CreateBox("CardTrayBase", receptionGo.transform, new Vector3(-0.36f, 1.21f, -0.82f), Quaternion.identity, new Vector3(0.32f, 0.03f, 0.46f), pal.GoldAccent, false);
            CreateBox("Floor18CardStack", receptionGo.transform, new Vector3(-0.36f, 1.245f, -0.82f), Quaternion.identity, new Vector3(0.14f, 0.04f, 0.22f), pal.ScannerGlow, false);
            CreateBox("ReceptionSignPlate", receptionGo.transform, new Vector3(-0.36f, 1.27f, 0.96f), Quaternion.Euler(0f, 0f, -18f), new Vector3(0.08f, 0.14f, 0.42f), pal.GoldAccent, false);

            BuildStylizedNpc("Receptionist_NPC", receptionGo.transform, new Vector3(-1.72f, 0.02f, 0f), Quaternion.Euler(0f, 90f, 0f), CharacterVisualPreset.Receptionist789, isSeated: false);

            GameObject receptionStationObj = new GameObject("ReceptionInteractAnchor");
            receptionStationObj.transform.SetParent(receptionGo.transform, false);
            receptionStationObj.transform.localPosition = new Vector3(0.70f, 0f, 0f);
            ConfigureStation(receptionStationObj, StationType.Tower789Reception, "Lễ tân 789 — Đổi CCCD lấy thẻ T18", 4.0f, false);

            // GroundLobbySpawn strictly at world (135.8, 0.55, 351.4) facing North (+Z) out toward HQV!
            groundLobbySpawn = CreateAnchor("GroundLobbySpawn", lobby.transform, new Vector3(0.3f, 0.12f, 0.2f), Quaternion.identity);

            // Potted indoor plants tucked neatly in lobby corners (clear of both elevator banks!)
            BuildPottedPlant(lobby.transform, "LobbyPlant_NW", new Vector3(-6.15f, 0.01f, 2.20f), pal);
            BuildPottedPlant(lobby.transform, "LobbyPlant_NE", new Vector3( 6.15f, 0.01f, 2.20f), pal);

            // Elevator Bank 1: Tầng 1 -> Tầng 18 Goldmoon (local X = +2.2, Z = -2.2)
            GameObject elevGroundGo = new GameObject("Station_ElevatorGroundTo18");
            elevGroundGo.transform.SetParent(lobby.transform, false);
            elevGroundGo.transform.localPosition = new Vector3(2.2f, 0f, -2.2f);
            CreateBox("ElevFrame", elevGroundGo.transform, new Vector3(0f, 1.60f, -0.58f), Quaternion.identity, new Vector3(2.50f, 3.20f, 0.24f), pal.WallGoldmoonNavy, false);
            CreateBox("ElevTrimGold_L", elevGroundGo.transform, new Vector3(-1.21f, 1.60f, -0.46f), Quaternion.identity, new Vector3(0.08f, 3.16f, 0.05f), pal.GoldAccent, false);
            CreateBox("ElevTrimGold_R", elevGroundGo.transform, new Vector3( 1.21f, 1.60f, -0.46f), Quaternion.identity, new Vector3(0.08f, 3.16f, 0.05f), pal.GoldAccent, false);
            CreateBox("ElevDoor_L", elevGroundGo.transform, new Vector3(-0.52f, 1.42f, -0.49f), Quaternion.identity, new Vector3(0.98f, 2.82f, 0.10f), pal.ChromeMetal, false);
            CreateBox("ElevDoor_R", elevGroundGo.transform, new Vector3( 0.52f, 1.42f, -0.49f), Quaternion.identity, new Vector3(0.98f, 2.82f, 0.10f), pal.ChromeMetal, false);
            CreateBox("ElevDoorSeam", elevGroundGo.transform, new Vector3(0f, 1.42f, -0.43f), Quaternion.identity, new Vector3(0.03f, 2.80f, 0.02f), pal.DarkSteel, false);
            CreateBox("ElevIndicatorPanel", elevGroundGo.transform, new Vector3(0f, 3.44f, -0.48f), Quaternion.identity, new Vector3(1.36f, 0.44f, 0.10f), pal.DarkSteel, false);
            CreateBox("ElevIndicatorGlow", elevGroundGo.transform, new Vector3(0f, 3.22f, -0.45f), Quaternion.identity, new Vector3(1.28f, 0.07f, 0.06f), pal.GoldGlow, false);
            CreateWorldSignText("ElevFloor18Label", elevGroundGo.transform, new Vector3(0f, 3.45f, -0.41f), Vector3.forward, "18 ▲", 1.24f, 0.38f, 52, new Color(1.0f, 0.86f, 0.34f, 1f));
            CreateBox("ElevCardReader", elevGroundGo.transform, new Vector3(-1.42f, 1.25f, -0.46f), Quaternion.identity, new Vector3(0.18f, 0.28f, 0.08f), pal.DarkSteel, false);
            CreateBox("ElevCardReaderPad", elevGroundGo.transform, new Vector3(-1.42f, 1.28f, -0.41f), Quaternion.identity, new Vector3(0.12f, 0.16f, 0.02f), pal.ScannerGlow, false);
            ConfigureStation(elevGroundGo, StationType.ElevatorGroundTo18, "Thang máy Tầng 1 → Tầng 18 Goldmoon", 3.6f, false, arrivalAnchor: groundLobbySpawn);

            // Build Hầm gửi xe B1 Cao ốc 789 + Drivable Basement Ramp first so tower789BasementSpawn is ready to link!
            BuildTower789BasementB1(towerGroup.transform, pal, groundLobbySpawn, out tower789BasementSpawn);

            // Elevator Bank 2: Tầng 1 -> Hầm gửi xe B1 right beside the Floor 18 elevator (local X = +5.1, Z = -2.2)
            GameObject elevToB1Go = new GameObject("Station_Tower789GroundToBasement");
            elevToB1Go.transform.SetParent(lobby.transform, false);
            elevToB1Go.transform.localPosition = new Vector3(5.1f, 0f, -2.2f);
            CreateBox("ElevB1_Frame", elevToB1Go.transform, new Vector3(0f, 1.60f, -0.58f), Quaternion.identity, new Vector3(2.40f, 3.20f, 0.24f), pal.DarkSteel, false);
            CreateBox("ElevB1_TrimL", elevToB1Go.transform, new Vector3(-1.16f, 1.60f, -0.46f), Quaternion.identity, new Vector3(0.08f, 3.16f, 0.05f), pal.HazardYellow, false);
            CreateBox("ElevB1_TrimR", elevToB1Go.transform, new Vector3( 1.16f, 1.60f, -0.46f), Quaternion.identity, new Vector3(0.08f, 3.16f, 0.05f), pal.HazardYellow, false);
            CreateBox("ElevB1_DoorL", elevToB1Go.transform, new Vector3(-0.50f, 1.42f, -0.49f), Quaternion.identity, new Vector3(0.94f, 2.82f, 0.10f), pal.ChromeMetal, false);
            CreateBox("ElevB1_DoorR", elevToB1Go.transform, new Vector3( 0.50f, 1.42f, -0.49f), Quaternion.identity, new Vector3(0.94f, 2.82f, 0.10f), pal.ChromeMetal, false);
            CreateBox("ElevB1_Seam", elevToB1Go.transform, new Vector3(0f, 1.42f, -0.43f), Quaternion.identity, new Vector3(0.03f, 2.80f, 0.02f), pal.DarkSteel, false);
            CreateBox("ElevB1_Indicator", elevToB1Go.transform, new Vector3(0f, 3.44f, -0.48f), Quaternion.identity, new Vector3(1.52f, 0.44f, 0.10f), pal.DarkSteel, false);
            CreateBox("ElevB1_GlowBar", elevToB1Go.transform, new Vector3(0f, 3.22f, -0.45f), Quaternion.identity, new Vector3(1.44f, 0.07f, 0.06f), pal.HazardYellow, false);
            CreateWorldSignText("ElevB1_Label", elevToB1Go.transform, new Vector3(0f, 3.45f, -0.41f), Vector3.forward, "HẦM B1 ▼", 1.44f, 0.38f, 38, new Color(1.0f, 0.84f, 0.24f, 1f));
            CreateBox("ElevB1_CallBtn", elevToB1Go.transform, new Vector3(1.38f, 1.18f, -0.45f), Quaternion.identity, new Vector3(0.14f, 0.24f, 0.05f), pal.ScannerGlow, false);
            ConfigureStation(elevToB1Go, StationType.Tower789GroundToBasement, "Thang máy Sảnh T1 → Hầm gửi xe B1", 3.0f, false, arrivalAnchor: tower789BasementSpawn);
        }

        private static void BuildTower789BasementB1(
            Transform parent,
            WorldPalette pal,
            Transform groundLobbySpawn,
            out Transform tower789BasementSpawn)
        {
            GameObject b1 = new GameObject("Tower789_BasementB1_Garage");
            b1.transform.SetParent(parent, false);
            b1.transform.position = Vector3.zero; // build in exact world coordinates so ramp aligns 100% with GroundBase cutout!

            // 1. Smooth, Wide Drivable Ramp descending South from (112, 0.0, 354.5) down to (112, -4.2, 336.0)
            //    Horizontal run = 18.5m, Vertical drop = 4.2m -> slope angle = 12.79 deg (normal.y = 0.975, silky smooth for scooters!)
            const float rampTopZ = 354.5f;
            const float rampBotZ = 336.0f;
            const float rampFloorY = -4.2f;
            float runZ = rampTopZ - rampBotZ;
            float dropY = -rampFloorY;
            float rampLen = Mathf.Sqrt(runZ * runZ + dropY * dropY) + 0.6f;
            float slopeDeg = Mathf.Atan2(dropY, runZ) * Mathf.Rad2Deg; // ~12.79 deg
            float midRampZ = (rampTopZ + rampBotZ) * 0.5f;
            float midRampY = rampFloorY * 0.5f;

            // Thick tilted concrete ramp slab whose top surface runs flush from (112, 0.0, 354.5) to (112, -4.2, 336.0)!
            // Offset slab center slightly down along its surface normal so the top surface meets Y=0 at Z=354.5 cleanly.
            const float slabThick = 0.40f;
            Quaternion rampRot = Quaternion.Euler(-slopeDeg, 0f, 0f); // local +Z tilts UP toward North (+Z), local -Z goes DOWN South!
            Vector3 rampNormal = rampRot * Vector3.up;
            Vector3 rampCenter = new Vector3(RampCenterX, midRampY, midRampZ) - rampNormal * (slabThick * 0.5f);
            CreateBox("B1_DrivableRampSlab", b1.transform, rampCenter, rampRot, new Vector3(6.2f, slabThick, rampLen), pal.GarageConcrete, true);

            // Subtle high-traction transverse safety stripes down the ramp surface (visual-only)
            for (int r = 1; r <= 7; r++)
            {
                float t = r / 8f;
                float rz = Mathf.Lerp(rampTopZ, rampBotZ, t);
                float ry = Mathf.Lerp(0f, rampFloorY, t) + 0.012f;
                CreateBox($"RampGroove_{r}", b1.transform, new Vector3(RampCenterX, ry, rz), rampRot, new Vector3(5.2f, 0.015f, 0.16f), pal.HazardYellow, false);
            }

            // Ramp side retaining walls & street-level guardrails framing the opening cleanly (X = 108.7 & X = 115.3)
            // Keep East wall cleanly North of Z = 339.5 below ground so scooters turning East at the bottom of the ramp have a huge 10m wide opening into B1!
            CreateBox("B1_RampWall_West", b1.transform, new Vector3(RampCutoutMinX - 0.18f, -1.70f, midRampZ), Quaternion.identity, new Vector3(0.36f, 5.2f, runZ + 0.8f), pal.GarageConcrete, true);
            CreateBox("B1_RampWall_EastUpper", b1.transform, new Vector3(RampCutoutMaxX + 0.18f, -1.70f, 347.2f), Quaternion.identity, new Vector3(0.36f, 5.2f, 15.2f), pal.GarageConcrete, true);
            CreateBox("B1_RampWall_EastHeader", b1.transform, new Vector3(RampCutoutMaxX + 0.18f, 0.35f, 337.6f), Quaternion.identity, new Vector3(0.36f, 1.15f, 4.2f), pal.GarageConcrete, true);
            CreateBox("B1_RampCurbYellow_W", b1.transform, new Vector3(RampCutoutMinX - 0.18f, 0.96f, midRampZ), Quaternion.identity, new Vector3(0.42f, 0.16f, runZ + 0.8f), pal.HazardYellow, false);
            CreateBox("B1_RampCurbYellow_E", b1.transform, new Vector3(RampCutoutMaxX + 0.18f, 0.96f, midRampZ), Quaternion.identity, new Vector3(0.42f, 0.16f, runZ + 0.8f), pal.HazardYellow, false);

            // Glowing Overhead Ramp Portal Sign at top of ramp (112, 0, 354.5) facing North (+Z) toward HQV!
            GameObject portal = new GameObject("B1_RampEntrancePortal");
            portal.transform.SetParent(b1.transform, false);
            portal.transform.position = new Vector3(RampCenterX, 0f, 354.2f);
            CreateBox("PortalLeg_W", portal.transform, new Vector3(-3.38f, 1.85f, 0f), Quaternion.identity, new Vector3(0.34f, 3.7f, 0.34f), pal.WallGoldmoonNavy, false);
            CreateBox("PortalLeg_E", portal.transform, new Vector3( 3.38f, 1.85f, 0f), Quaternion.identity, new Vector3(0.34f, 3.7f, 0.34f), pal.WallGoldmoonNavy, false);
            CreateBox("PortalHazard_W", portal.transform, new Vector3(-3.38f, 0.95f, 0.02f), Quaternion.identity, new Vector3(0.38f, 0.45f, 0.38f), pal.HazardYellow, false);
            CreateBox("PortalHazard_E", portal.transform, new Vector3( 3.38f, 0.95f, 0.02f), Quaternion.identity, new Vector3(0.38f, 0.45f, 0.38f), pal.HazardYellow, false);
            CreateBox("PortalHeader_Navy", portal.transform, new Vector3(0f, 3.55f, 0f), Quaternion.identity, new Vector3(7.4f, 0.95f, 0.42f), pal.WallGoldmoonNavy, false);
            CreateBox("PortalHeader_Gold", portal.transform, new Vector3(0f, 3.08f, 0.22f), Quaternion.identity, new Vector3(7.3f, 0.12f, 0.08f), pal.GoldGlow, false);
            CreateWorldSignText("PortalSign_Text", portal.transform, new Vector3(0f, 3.60f, 0.24f), Vector3.forward, "HẦM GỬI XE B1 — CAO ỐC 789 ▼", 6.9f, 0.68f, 38, new Color(1.0f, 0.88f, 0.36f, 1f));
            CreatePointLight("B1_RampPortalLight", portal.transform, new Vector3(0f, 2.85f, -3.5f), new Color(1f, 0.95f, 0.85f, 1f), 7.0f, 14f);

            // 2. Spacious Underground Parking Hall (X in [109, 152], Z in [325, 347] -> 43m x 22m, floor top strictly Y = -4.20m!)
            CreateBox("B1_FloorSlab", b1.transform, new Vector3(130.5f, -4.45f, 336.0f), Quaternion.identity, new Vector3(43.5f, 0.50f, 23.0f), pal.GarageFloorDark, true);

            // Garage ceiling slab at Y = -0.35m (split around ramp trench X in [108.8, 115.2], Z in [335.5, 347.5]!)
            CreateBox("B1_Ceiling_MainEast", b1.transform, new Vector3(133.6f, -0.35f, 336.0f), Quaternion.identity, new Vector3(36.8f, 0.32f, 22.8f), pal.GarageConcrete, true);
            CreateBox("B1_Ceiling_RampSouth", b1.transform, new Vector3(112.0f, -0.35f, 330.2f), Quaternion.identity, new Vector3(6.8f, 0.32f, 10.6f), pal.GarageConcrete, true);

            // Perimeter underground concrete walls (leaving ramp opening X in [108.8, 115.2] at North clear!)
            CreateBox("B1_Wall_South", b1.transform, new Vector3(130.5f, -2.25f, 324.8f), Quaternion.identity, new Vector3(43.5f, 4.1f, 0.36f), pal.GarageConcrete, true);
            CreateBox("B1_Wall_East", b1.transform, new Vector3(152.1f, -2.25f, 336.0f), Quaternion.identity, new Vector3(0.36f, 4.1f, 22.8f), pal.GarageConcrete, true);
            CreateBox("B1_Wall_WestLower", b1.transform, new Vector3(108.8f, -2.25f, 330.3f), Quaternion.identity, new Vector3(0.36f, 4.1f, 11.4f), pal.GarageConcrete, true);
            CreateBox("B1_Wall_NorthEast", b1.transform, new Vector3(133.7f, -2.25f, 347.2f), Quaternion.identity, new Vector3(36.8f, 4.1f, 0.36f), pal.GarageConcrete, true);

            // Yellow-black striped concrete structural pillars along North & South bay dividers (clear center aisle Z=336!)
            float[] pillarXs = { 122f, 132f, 143f };
            float[] pillarZs = { 330.5f, 341.5f };
            for (int ix = 0; ix < pillarXs.Length; ix++)
            {
                for (int iz = 0; iz < pillarZs.Length; iz++)
                {
                    // Skip pillar right in front of the B1 Elevator Lobby at (138, 344) -> (143, 341.5) & (132, 341.5) frame it nicely!
                    Vector3 pPos = new Vector3(pillarXs[ix], -2.30f, pillarZs[iz]);
                    CreateBox($"B1_Pillar_{ix}_{iz}", b1.transform, pPos, Quaternion.identity, new Vector3(0.85f, 3.80f, 0.85f), pal.GarageConcrete, true);
                    CreateBox($"B1_PillarYellowA_{ix}_{iz}", b1.transform, new Vector3(pPos.x, -3.50f, pPos.z), Quaternion.identity, new Vector3(0.89f, 0.34f, 0.89f), pal.HazardYellow, false);
                    CreateBox($"B1_PillarDark_{ix}_{iz}", b1.transform, new Vector3(pPos.x, -3.14f, pPos.z), Quaternion.identity, new Vector3(0.89f, 0.28f, 0.89f), pal.DarkSteel, false);
                    CreateBox($"B1_PillarYellowB_{ix}_{iz}", b1.transform, new Vector3(pPos.x, -2.80f, pPos.z), Quaternion.identity, new Vector3(0.89f, 0.34f, 0.89f), pal.HazardYellow, false);
                }
            }

            // Ticket Barrier Gate & Security Kiosk tucked cleanly on South side of ramp exit (116.8, -4.2, 328.2) — wide open entry lane Z in [330..339]!
            GameObject gateBooth = new GameObject("B1_TicketBarrierGate");
            gateBooth.transform.SetParent(b1.transform, false);
            gateBooth.transform.position = new Vector3(116.8f, -4.2f, 328.2f);
            CreateBox("SecurityBooth", gateBooth.transform, new Vector3(0f, 1.25f, 0f), Quaternion.identity, new Vector3(1.85f, 2.50f, 1.85f), pal.PetrolimexBlue, true);
            CreateBox("SecurityGlass", gateBooth.transform, new Vector3(0f, 1.55f, 0.94f), Quaternion.identity, new Vector3(1.45f, 1.05f, 0.05f), pal.GlassTintBlue, false);
            CreateBox("BarrierMotorBox", gateBooth.transform, new Vector3(0.2f, 0.55f, 1.55f), Quaternion.identity, new Vector3(0.42f, 1.10f, 0.42f), pal.HazardYellow, false);
            // Open raised red-white barrier boom arm angled up 72 deg (100% clear of driving lane!)
            CreateBox("BarrierArmOpen", gateBooth.transform, new Vector3(0.2f, 1.92f, 1.92f), Quaternion.Euler(-72f, 0f, 0f), new Vector3(0.08f, 0.10f, 2.55f), pal.PhoRed, false);
            CreateBox("LaneGuideSign", gateBooth.transform, new Vector3(0f, 3.15f, 6.2f), Quaternion.identity, new Vector3(0.10f, 0.55f, 3.8f), pal.WallGoldmoonNavy, false);
            CreateWorldSignText("LaneGuideText", gateBooth.transform, new Vector3(-0.08f, 3.15f, 6.2f), Vector3.left, "KHU GỬI XE MÁY B1", 3.5f, 0.44f, 26, new Color(0.24f, 0.96f, 0.72f, 1f));

            // Painted Motorbike Parking Bays (South row Z = 327.6 & East row X = 148.5) + center aisle arrows
            CreateBox("B1_AisleLine_N", b1.transform, new Vector3(134f, -4.185f, 338.8f), Quaternion.identity, new Vector3(31f, 0.01f, 0.12f), pal.HazardYellow, false);
            CreateBox("B1_AisleLine_S", b1.transform, new Vector3(134f, -4.185f, 333.2f), Quaternion.identity, new Vector3(31f, 0.01f, 0.12f), pal.HazardYellow, false);
            for (int bay = 0; bay < 10; bay++)
            {
                float bx = 121.5f + bay * 2.6f;
                CreateBox($"B1_BayLineS_{bay}", b1.transform, new Vector3(bx, -4.185f, 327.6f), Quaternion.identity, new Vector3(0.08f, 0.01f, 3.8f), pal.LaneDashWhite, false);
            }

            // 6 Parked Minimalist NPC Motorbikes in B1 parking bays (zero colliders, 100% persisted URP Lit materials)
            (Vector3 pos, float yaw, Material paint)[] npcBikes =
            {
                (new Vector3(122.8f, -4.2f, 327.5f), 0f, pal.CeramicWhite),
                (new Vector3(125.4f, -4.2f, 327.5f), 4f, pal.FabricMint),
                (new Vector3(128.0f, -4.2f, 327.5f), -3f, pal.FabricCoral),
                (new Vector3(133.2f, -4.2f, 327.5f), 2f, pal.PetrolimexBlue),
                (new Vector3(138.4f, -4.2f, 327.5f), -4f, pal.ShopAmber),
                (new Vector3(143.6f, -4.2f, 327.5f), 0f, pal.CeramicWhite)
            };
            for (int i = 0; i < npcBikes.Length; i++)
            {
                BuildMinimalistParkedMotorbike(b1.transform, $"B1_ParkedBike_{i + 1}", npcBikes[i].pos, npcBikes[i].yaw, npcBikes[i].paint, pal);
            }

            // Fluorescent Garage Ceiling Light Strips + 5 Bright Cool-White Point Lights
            float[] lightXs = { 118f, 126f, 134f, 142f, 148f };
            for (int l = 0; l < lightXs.Length; l++)
            {
                CreateBox($"B1_FluorescentN_{l}", b1.transform, new Vector3(lightXs[l], -0.54f, 340.5f), Quaternion.identity, new Vector3(3.2f, 0.06f, 0.26f), pal.CeilingPanelGlow, false);
                CreateBox($"B1_FluorescentS_{l}", b1.transform, new Vector3(lightXs[l], -0.54f, 331.5f), Quaternion.identity, new Vector3(3.2f, 0.06f, 0.26f), pal.CeilingPanelGlow, false);
                CreatePointLight($"B1_GarageLight_{l}", b1.transform, new Vector3(lightXs[l], -0.85f, 336.0f), new Color(0.95f, 0.98f, 1.0f, 1f), 9.5f, 18f);
            }

            // Tower789BasementSpawn anchor strictly at world (138, -4.1, 339) facing South (-Z) into garage!
            tower789BasementSpawn = CreateAnchor("Tower789BasementSpawn", b1.transform, new Vector3(138f, -4.1f, 339f), Quaternion.Euler(0f, 180f, 0f));

            // Basement B1 Elevator Lobby Bank on North garage wall at (138, -4.2, 345.2) facing South (-Z)
            GameObject elevB1UpGo = new GameObject("Station_Tower789BasementElevatorUp");
            elevB1UpGo.transform.SetParent(b1.transform, false);
            elevB1UpGo.transform.position = new Vector3(138f, -4.2f, 345.2f);
            CreateBox("B1Elev_Frame", elevB1UpGo.transform, new Vector3(0f, 1.55f, 1.65f), Quaternion.identity, new Vector3(3.2f, 3.10f, 0.28f), pal.WallGoldmoonNavy, false);
            CreateBox("B1Elev_TrimL", elevB1UpGo.transform, new Vector3(-1.54f, 1.55f, 1.50f), Quaternion.identity, new Vector3(0.08f, 3.05f, 0.06f), pal.GoldAccent, false);
            CreateBox("B1Elev_TrimR", elevB1UpGo.transform, new Vector3( 1.54f, 1.55f, 1.50f), Quaternion.identity, new Vector3(0.08f, 3.05f, 0.06f), pal.GoldAccent, false);
            CreateBox("B1Elev_DoorL", elevB1UpGo.transform, new Vector3(-0.62f, 1.38f, 1.53f), Quaternion.identity, new Vector3(1.18f, 2.74f, 0.10f), pal.ChromeMetal, false);
            CreateBox("B1Elev_DoorR", elevB1UpGo.transform, new Vector3( 0.62f, 1.38f, 1.53f), Quaternion.identity, new Vector3(1.18f, 2.74f, 0.10f), pal.ChromeMetal, false);
            CreateBox("B1Elev_Seam", elevB1UpGo.transform, new Vector3(0f, 1.38f, 1.47f), Quaternion.identity, new Vector3(0.03f, 2.72f, 0.02f), pal.DarkSteel, false);
            CreateBox("B1Elev_SignBack", elevB1UpGo.transform, new Vector3(0f, 3.30f, 1.52f), Quaternion.identity, new Vector3(2.80f, 0.48f, 0.10f), pal.DarkSteel, false);
            CreateBox("B1Elev_GoldGlow", elevB1UpGo.transform, new Vector3(0f, 3.06f, 1.50f), Quaternion.identity, new Vector3(2.74f, 0.07f, 0.06f), pal.GoldGlow, false);
            CreateWorldSignText("B1Elev_SignText", elevB1UpGo.transform, new Vector3(0f, 3.32f, 1.45f), Vector3.back, "THANG MÁY B1 ▲ SẢNH T1", 2.65f, 0.38f, 32, new Color(1.0f, 0.88f, 0.36f, 1f));
            CreateBox("B1Elev_CallBtn", elevB1UpGo.transform, new Vector3(-1.82f, 1.22f, 1.52f), Quaternion.identity, new Vector3(0.16f, 0.26f, 0.06f), pal.ScannerGlow, false);
            CreatePointLight("B1Elev_LobbyLight", elevB1UpGo.transform, new Vector3(0f, 3.10f, -0.5f), new Color(1f, 0.96f, 0.88f, 1f), 7.5f, 12f);

            ConfigureStation(elevB1UpGo, StationType.Tower789BasementElevatorUp, "Thang máy Hầm B1 → Sảnh Lễ tân Tầng 1", 4.5f, false, arrivalAnchor: groundLobbySpawn);
        }

        private static void BuildMinimalistParkedMotorbike(Transform parent, string name, Vector3 pos, float yawDeg, Material paintMat, WorldPalette pal)
        {
            GameObject bike = new GameObject(name);
            bike.transform.SetParent(parent, false);
            bike.transform.position = pos;
            bike.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

            CreateDecorativePrimitive(PrimitiveType.Cylinder, "FrontWheel", bike.transform, new Vector3(0f, 0.28f, 0.62f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.54f, 0.06f, 0.54f), pal.DarkSteel);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "RearWheel", bike.transform, new Vector3(0f, 0.28f, -0.60f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.54f, 0.07f, 0.54f), pal.DarkSteel);
            CreateBox("BodyMain", bike.transform, new Vector3(0f, 0.56f, -0.10f), Quaternion.identity, new Vector3(0.42f, 0.34f, 1.18f), paintMat, false);
            CreateBox("FrontShield", bike.transform, new Vector3(0f, 0.78f, 0.50f), Quaternion.Euler(-14f, 0f, 0f), new Vector3(0.40f, 0.62f, 0.22f), paintMat, false);
            CreateBox("Seat", bike.transform, new Vector3(0f, 0.76f, -0.22f), Quaternion.identity, new Vector3(0.36f, 0.11f, 0.74f), pal.DarkSteel, false);
            CreateBox("Handlebar", bike.transform, new Vector3(0f, 1.06f, 0.42f), Quaternion.identity, new Vector3(0.72f, 0.05f, 0.06f), pal.ChromeMetal, false);
        }

        // ------------------------------------------------------------------
        // 5B. Quán Phở Bò 789 (98, 0, 350) & Cửa hàng Tạp hóa 789 (170, 0, 350)
        // ------------------------------------------------------------------

        private static void BuildPhoShop789(Transform parent, WorldPalette pal)
        {
            GameObject pho = new GameObject("PhoBoHaNoi_789");
            pho.transform.SetParent(parent, false);
            pho.transform.position = new Vector3(PhoShop789Pos.x, 0f, 344.5f); // open storefront faces North (+Z) toward HQV & Station at (98, 0, 350)!

            // Tiled dining deck extending flush to Hoàng Quốc Việt curb (local Z in [-4.5, +11.0] -> world Z in [340.0, 355.5])
            CreateBox("Pho_FloorDeck", pho.transform, new Vector3(0f, 0.022f, 3.25f), Quaternion.identity, new Vector3(12.4f, 0.04f, 15.5f), pal.SidewalkStone, false);
            CreateBox("Pho_InteriorTile", pho.transform, new Vector3(0f, 0.032f, -0.2f), Quaternion.identity, new Vector3(11.6f, 0.03f, 8.2f), pal.MarbleFloor, false);

            // Cozy Hanoi shophouse shell (open front facing North +Z!)
            CreateBox("Pho_BackWall", pho.transform, new Vector3(0f, 2.0f, -4.4f), Quaternion.identity, new Vector3(12.2f, 4.0f, 0.28f), pal.WallCream, true);
            CreateBox("Pho_WallWest", pho.transform, new Vector3(-6.0f, 2.0f, -0.2f), Quaternion.identity, new Vector3(0.28f, 4.0f, 8.6f), pal.WallPlasterWarm, true);
            CreateBox("Pho_WallEast", pho.transform, new Vector3( 6.0f, 2.0f, -0.2f), Quaternion.identity, new Vector3(0.28f, 4.0f, 8.6f), pal.WallPlasterWarm, true);
            CreateBox("Pho_RoofSlab", pho.transform, new Vector3(0f, 4.15f, 0.5f), Quaternion.identity, new Vector3(12.8f, 0.30f, 10.4f), pal.PhoRed, true);
            CreateBox("Pho_FrontAwning", pho.transform, new Vector3(0f, 3.65f, 6.2f), Quaternion.Euler(10f, 0f, 0f), new Vector3(12.4f, 0.14f, 2.2f), pal.PhoRed, false);
            CreateBox("Pho_PillarW", pho.transform, new Vector3(-5.8f, 1.95f, 4.2f), Quaternion.identity, new Vector3(0.26f, 3.9f, 0.26f), pal.WoodDark, true);
            CreateBox("Pho_PillarE", pho.transform, new Vector3( 5.8f, 1.95f, 4.2f), Quaternion.identity, new Vector3(0.26f, 3.9f, 0.26f), pal.WoodDark, true);

            // Iconic Red-and-Gold Hanoi Signboard: "PHỞ BÒ HÀ NỘI 789"
            CreateBox("Pho_SignBoard", pho.transform, new Vector3(0f, 4.78f, 5.55f), Quaternion.identity, new Vector3(11.8f, 1.25f, 0.26f), pal.PhoRed, false);
            CreateBox("Pho_SignGoldTop", pho.transform, new Vector3(0f, 5.42f, 5.66f), Quaternion.identity, new Vector3(11.9f, 0.10f, 0.10f), pal.GoldGlow, false);
            CreateBox("Pho_SignGoldBot", pho.transform, new Vector3(0f, 4.14f, 5.66f), Quaternion.identity, new Vector3(11.9f, 0.10f, 0.10f), pal.GoldGlow, false);
            CreateWorldSignText("Pho_SignTitle", pho.transform, new Vector3(0f, 4.94f, 5.71f), Vector3.forward, "PHỞ BÒ HÀ NỘI 789", 11.2f, 0.72f, 58, new Color(1.0f, 0.88f, 0.34f, 1f));
            CreateWorldSignText("Pho_SignSub", pho.transform, new Vector3(0f, 4.40f, 5.71f), Vector3.forward, "TÁI CHÍN · NẠM GẦU · QUẨY NÓNG · 45.000đ", 10.6f, 0.34f, 24, Color.white);

            // Back Menu Board inside shop
            CreateBox("Pho_MenuBoard", pho.transform, new Vector3(0f, 2.55f, -4.18f), Quaternion.identity, new Vector3(5.6f, 1.25f, 0.08f), pal.PhoRed, false);
            CreateWorldSignText("Pho_MenuText", pho.transform, new Vector3(0f, 2.58f, -4.12f), Vector3.forward, "PHỞ BÒ TÁI CHÍN: 45K\nTRÀ ĐÁ: 5K · QUẨY NÓNG: 5K", 5.2f, 1.05f, 30, new Color(1.0f, 0.94f, 0.74f, 1f));

            // Front Stainless-Steel Glass Meat Cabinet & Steaming Broth Pot (West front corner, local X = -3.4, Z = +3.2)
            GameObject counter = new GameObject("Pho_PrepCounter");
            counter.transform.SetParent(pho.transform, false);
            counter.transform.localPosition = new Vector3(-3.3f, 0f, 3.0f);
            CreateBox("CounterBody", counter.transform, new Vector3(0f, 0.48f, 0f), Quaternion.identity, new Vector3(2.8f, 0.96f, 1.05f), pal.ChromeMetal, true);
            CreateBox("GlassCabinet_Frame", counter.transform, new Vector3(-0.62f, 1.42f, 0f), Quaternion.identity, new Vector3(1.38f, 0.92f, 0.88f), pal.GlassClear, false);
            CreateBox("GlassCabinet_Top", counter.transform, new Vector3(-0.62f, 1.90f, 0f), Quaternion.identity, new Vector3(1.42f, 0.06f, 0.92f), pal.ChromeMetal, false);
            // Sliced beef, noodles & green scallions inside the glass cabinet
            CreateBox("BeefTray", counter.transform, new Vector3(-0.90f, 1.04f, 0f), Quaternion.identity, new Vector3(0.45f, 0.12f, 0.45f), pal.SausageBrown, false);
            CreateBox("NoodlePile", counter.transform, new Vector3(-0.34f, 1.06f, 0.10f), Quaternion.identity, new Vector3(0.42f, 0.16f, 0.42f), pal.CeramicWhite, false);
            CreateBox("HerbPile", counter.transform, new Vector3(-0.34f, 1.04f, -0.22f), Quaternion.identity, new Vector3(0.36f, 0.12f, 0.24f), pal.FoliageA, false);
            // Large gleaming stainless-steel boiling Phở broth pot + golden broth + rising steam puffs!
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "BrothPot", counter.transform, new Vector3(0.75f, 1.24f, 0f), Quaternion.identity, new Vector3(0.72f, 0.34f, 0.72f), pal.ChromeMetal);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "BrothSurface", counter.transform, new Vector3(0.75f, 1.56f, 0f), Quaternion.identity, new Vector3(0.64f, 0.02f, 0.64f), pal.PhoBrothGold);
            CreateDecorativePrimitive(PrimitiveType.Sphere, "SteamPuff_1", counter.transform, new Vector3(0.72f, 1.82f, 0.04f), Quaternion.identity, new Vector3(0.34f, 0.30f, 0.34f), pal.SteamWhite);
            CreateDecorativePrimitive(PrimitiveType.Sphere, "SteamPuff_2", counter.transform, new Vector3(0.80f, 2.18f, -0.05f), Quaternion.identity, new Vector3(0.46f, 0.38f, 0.46f), pal.SteamWhite);
            CreateDecorativePrimitive(PrimitiveType.Sphere, "SteamPuff_3", counter.transform, new Vector3(0.68f, 2.58f, 0.06f), Quaternion.identity, new Vector3(0.56f, 0.42f, 0.56f), pal.SteamWhite);
            BuildStylizedNpc("PhoChef_NPC", counter.transform, new Vector3(0f, 0.04f, -1.05f), Quaternion.identity, CharacterVisualPreset.PhoVendor, isSeated: false);

            // Traditional glowing red-gold Hanoi hanging lanterns under front awning
            for (int lan = 0; lan < 4; lan++)
            {
                float lx = -4.2f + lan * 2.8f;
                CreateDecorativePrimitive(PrimitiveType.Cylinder, $"PhoLanternCord_{lan}", pho.transform, new Vector3(lx, 3.55f, 5.5f), Quaternion.identity, new Vector3(0.025f, 0.16f, 0.025f), pal.DarkSteel);
                CreateDecorativePrimitive(PrimitiveType.Sphere, $"PhoLanternBody_{lan}", pho.transform, new Vector3(lx, 3.28f, 5.5f), Quaternion.identity, new Vector3(0.32f, 0.38f, 0.32f), pal.PhoLanternGlow);
                CreateDecorativePrimitive(PrimitiveType.Cylinder, $"PhoLanternCap_{lan}", pho.transform, new Vector3(lx, 3.46f, 5.5f), Quaternion.identity, new Vector3(0.16f, 0.03f, 0.16f), pal.GoldAccent);
            }

            // 4 Authentic Hanoi Stainless-Steel Dining Tables + Colorful Plastic Stools + Condiment Jars!
            Vector3[] tableOffsets =
            {
                new Vector3( 2.4f, 0f,  4.8f),
                new Vector3(-1.4f, 0f,  6.2f),
                new Vector3( 2.6f, 0f,  0.4f),
                new Vector3(-2.6f, 0f, -1.4f)
            };
            for (int t = 0; t < tableOffsets.Length; t++)
            {
                BuildHanoiPhoTableSet(pho.transform, $"PhoTable_{t + 1}", tableOffsets[t], t % 2 == 0 ? pal.PetrolimexBlue : pal.PhoRed, pal);
            }

            CreatePointLight("PhoWarmLight_Main", pho.transform, new Vector3(0f, 3.5f, 2.4f), new Color(1f, 0.92f, 0.76f, 1f), 9.0f, 16f);

            // Station_PhoShop789 at exact world (98, 0, 350), radius 4.0f!
            GameObject phoStation = new GameObject("Station_PhoShop789");
            phoStation.transform.SetParent(parent, false);
            phoStation.transform.position = PhoShop789Pos;
            ConfigureStation(phoStation, StationType.PhoShop789, "Quán Phở Bò Hà Nội 789 (45,000 đ)", 4.0f, false);
        }

        private static void BuildHanoiPhoTableSet(Transform parent, string name, Vector3 localPos, Material stoolMat, WorldPalette pal)
        {
            GameObject tbl = new GameObject(name);
            tbl.transform.SetParent(parent, false);
            tbl.transform.localPosition = localPos;

            // Stainless steel Hanoi table
            CreateBox("TableTop", tbl.transform, new Vector3(0f, 0.72f, 0f), Quaternion.identity, new Vector3(1.15f, 0.05f, 0.75f), pal.ChromeMetal, true);
            CreateBox("Leg1", tbl.transform, new Vector3(-0.50f, 0.36f, -0.30f), Quaternion.identity, new Vector3(0.05f, 0.72f, 0.05f), pal.ChromeMetal, false);
            CreateBox("Leg2", tbl.transform, new Vector3( 0.50f, 0.36f, -0.30f), Quaternion.identity, new Vector3(0.05f, 0.72f, 0.05f), pal.ChromeMetal, false);
            CreateBox("Leg3", tbl.transform, new Vector3(-0.50f, 0.36f,  0.30f), Quaternion.identity, new Vector3(0.05f, 0.72f, 0.05f), pal.ChromeMetal, false);
            CreateBox("Leg4", tbl.transform, new Vector3( 0.50f, 0.36f,  0.30f), Quaternion.identity, new Vector3(0.05f, 0.72f, 0.05f), pal.ChromeMetal, false);

            // Condiment jars (garlic vinegar, red chili sauce, chopstick cup & tissue box)
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "GarlicVinegarJar", tbl.transform, new Vector3(-0.36f, 0.82f, 0.14f), Quaternion.identity, new Vector3(0.09f, 0.08f, 0.09f), pal.GlassClear);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "ChiliBottle", tbl.transform, new Vector3(-0.22f, 0.84f, 0.16f), Quaternion.identity, new Vector3(0.06f, 0.10f, 0.06f), pal.PhoRed);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "ChopstickHolder", tbl.transform, new Vector3(0.36f, 0.85f, -0.14f), Quaternion.identity, new Vector3(0.09f, 0.11f, 0.09f), pal.WoodOak);
            CreateBox("TissueBox", tbl.transform, new Vector3(0.10f, 0.80f, -0.16f), Quaternion.identity, new Vector3(0.18f, 0.10f, 0.12f), pal.FabricSky, false);

            // 4 Plastic Hanoi Stools
            Vector3[] stoolOffsets =
            {
                new Vector3(-0.32f, 0f,  0.62f),
                new Vector3( 0.32f, 0f,  0.62f),
                new Vector3(-0.32f, 0f, -0.62f),
                new Vector3( 0.32f, 0f, -0.62f)
            };
            for (int s = 0; s < stoolOffsets.Length; s++)
            {
                Vector3 sp = stoolOffsets[s];
                CreateBox($"StoolTop_{s}", tbl.transform, sp + new Vector3(0f, 0.44f, 0f), Quaternion.identity, new Vector3(0.30f, 0.05f, 0.30f), stoolMat, false);
                CreateBox($"StoolBase_{s}", tbl.transform, sp + new Vector3(0f, 0.22f, 0f), Quaternion.identity, new Vector3(0.24f, 0.42f, 0.24f), stoolMat, false);
            }
        }

        private static void BuildConvenienceStore789(Transform parent, WorldPalette pal)
        {
            GameObject shop = new GameObject("TapHoa_789");
            shop.transform.SetParent(parent, false);
            shop.transform.position = new Vector3(ConvenienceStore789Pos.x, 0f, 344.5f); // open storefront facing North (+Z) toward HQV!

            // Bright tiled entry apron & store floor extending flush to Hoàng Quốc Việt (world Z in [340.0, 355.5])
            CreateBox("Shop_Apron", shop.transform, new Vector3(0f, 0.022f, 3.25f), Quaternion.identity, new Vector3(13.2f, 0.04f, 15.5f), pal.SidewalkStone, false);
            CreateBox("Shop_FloorTile", shop.transform, new Vector3(0f, 0.032f, -0.2f), Quaternion.identity, new Vector3(12.2f, 0.03f, 8.4f), pal.MarbleFloor, false);

            // Clean bright modern convenience store structure
            CreateBox("Shop_BackWall", shop.transform, new Vector3(0f, 2.0f, -4.4f), Quaternion.identity, new Vector3(12.8f, 4.0f, 0.28f), pal.WallOfficeLight, true);
            CreateBox("Shop_WallWest", shop.transform, new Vector3(-6.3f, 2.0f, -0.2f), Quaternion.identity, new Vector3(0.28f, 4.0f, 8.6f), pal.WallOfficeLight, true);
            CreateBox("Shop_WallEast", shop.transform, new Vector3( 6.3f, 2.0f, -0.2f), Quaternion.identity, new Vector3(0.28f, 4.0f, 8.6f), pal.WallOfficeLight, true);
            CreateBox("Shop_FrontGlassL", shop.transform, new Vector3(-4.2f, 1.85f, 4.0f), Quaternion.identity, new Vector3(4.0f, 3.7f, 0.14f), pal.GlassClear, true);
            CreateBox("Shop_FrontGlassR", shop.transform, new Vector3( 4.2f, 1.85f, 4.0f), Quaternion.identity, new Vector3(4.0f, 3.7f, 0.14f), pal.GlassClear, true);
            CreateBox("Shop_RoofSlab", shop.transform, new Vector3(0f, 4.15f, 0.2f), Quaternion.identity, new Vector3(13.2f, 0.30f, 9.6f), pal.PetrolimexBlue, true);

            // Bright Blue-and-Amber Storefront Fascia with glowing night accent bar: "TẠP HÓA 789 — NƯỚC • CAFE • BÁNH KẸO"
            CreateBox("Shop_SignBlue", shop.transform, new Vector3(0f, 4.78f, 4.85f), Quaternion.identity, new Vector3(12.6f, 1.24f, 0.28f), pal.PetrolimexBlue, false);
            CreateBox("Shop_SignAmberTop", shop.transform, new Vector3(0f, 5.42f, 4.96f), Quaternion.identity, new Vector3(12.7f, 0.18f, 0.14f), pal.GoldGlow, false);
            CreateBox("Shop_SignAmberBot", shop.transform, new Vector3(0f, 4.14f, 4.96f), Quaternion.identity, new Vector3(12.7f, 0.14f, 0.14f), pal.PetrolimexOrangeGlow, false);
            CreateWorldSignText("Shop_SignTitle", shop.transform, new Vector3(0f, 4.94f, 5.02f), Vector3.forward, "TẠP HÓA 789 — NƯỚC • CAFE • BÁNH KẸO", 12.0f, 0.64f, 40, Color.white);
            CreateWorldSignText("Shop_SignSub", shop.transform, new Vector3(0f, 4.42f, 5.02f), Vector3.forward, "NƯỚC SUỐI · CÀ PHÊ SỮA ĐÁ · BÁNH MÌ · TĂNG LỰC · 24/7", 11.4f, 0.32f, 22, new Color(1.0f, 0.90f, 0.42f, 1f));

            // Stocked Merchandise Shelves with colorful bottles, snacks & coffee cans!
            Material[] productMats = { pal.WaterColdBlue, pal.ShopAmber, pal.PhoRed, pal.FabricMint, pal.FabricCoral, pal.GoldAccent };
            float[] shelfXs = { -4.4f, 4.4f };
            for (int side = 0; side < shelfXs.Length; side++)
            {
                float sx = shelfXs[side];
                CreateBox($"ShelfUnit_{side}", shop.transform, new Vector3(sx, 1.05f, -0.6f), Quaternion.identity, new Vector3(0.65f, 2.10f, 5.6f), pal.WallCream, true);
                for (int row = 0; row < 3; row++)
                {
                    float py = 0.56f + row * 0.58f;
                    for (int item = 0; item < 6; item++)
                    {
                        float pz = -2.8f + item * 0.88f;
                        Material pMat = productMats[(row * 3 + item + side) % productMats.Length];
                        CreateBox($"StockItem_{side}_{row}_{item}", shop.transform, new Vector3(sx + (side == 0 ? 0.22f : -0.22f), py, pz), Quaternion.identity, new Vector3(0.24f, 0.30f, 0.46f), pMat, false);
                    }
                }
            }

            // Glowing Cold Beverage Cooler against Back Wall
            CreateBox("DrinkCooler_Body", shop.transform, new Vector3(-2.4f, 1.15f, -3.75f), Quaternion.identity, new Vector3(2.8f, 2.30f, 0.85f), pal.ChromeMetal, true);
            CreateBox("DrinkCooler_Glow", shop.transform, new Vector3(-2.4f, 1.20f, -3.30f), Quaternion.identity, new Vector3(2.45f, 1.85f, 0.05f), pal.ScreenDoohShowcase, false);

            // Checkout Counter + Register + Shopkeeper NPC
            CreateBox("CheckoutCounter", shop.transform, new Vector3(2.2f, 0.52f, -1.8f), Quaternion.identity, new Vector3(2.8f, 1.04f, 0.90f), pal.PetrolimexBlue, true);
            CreateBox("CheckoutTop", shop.transform, new Vector3(2.2f, 1.06f, -1.8f), Quaternion.identity, new Vector3(2.9f, 0.06f, 0.98f), pal.ShopAmber, false);
            CreateBox("CashRegister", shop.transform, new Vector3(1.6f, 1.24f, -1.8f), Quaternion.identity, new Vector3(0.46f, 0.30f, 0.38f), pal.DarkSteel, false);
            CreateBox("CashRegisterScreen", shop.transform, new Vector3(1.6f, 1.32f, -1.58f), Quaternion.identity, new Vector3(0.32f, 0.20f, 0.04f), pal.ScannerGlow, false);
            BuildStylizedNpc("Shopkeeper_NPC", shop.transform, new Vector3(2.4f, 0.04f, -2.85f), Quaternion.identity, CharacterVisualPreset.Shopkeeper, isSeated: false);

            // Bright interior convenience store ceiling strips & lights
            CreateBox("ShopLightStrip_L", shop.transform, new Vector3(-2.2f, 3.94f, 0.4f), Quaternion.identity, new Vector3(0.32f, 0.05f, 5.4f), pal.CeilingPanelGlow, false);
            CreateBox("ShopLightStrip_R", shop.transform, new Vector3( 2.2f, 3.94f, 0.4f), Quaternion.identity, new Vector3(0.32f, 0.05f, 5.4f), pal.CeilingPanelGlow, false);
            CreatePointLight("ShopBrightLight", shop.transform, new Vector3(0f, 3.4f, 1.2f), new Color(0.98f, 0.99f, 1f, 1f), 9.5f, 16f);

            // Station_ConvenienceStore789 at exact world (170, 0, 350), radius 4.0f!
            GameObject shopStation = new GameObject("Station_ConvenienceStore789");
            shopStation.transform.SetParent(parent, false);
            shopStation.transform.position = ConvenienceStore789Pos;
            ConfigureStation(shopStation, StationType.ConvenienceStore789, "Cửa hàng Tạp hóa 789 — Nước • Cafe • Bánh mì", 4.0f, false);
        }

        // ------------------------------------------------------------------
        // 6. Văn phòng Goldmoon Media – Tầng 18 at (+330, 64, +332)
        // ------------------------------------------------------------------

        private static void BuildFloor18GoldmoonOffice(Transform parent, WorldPalette pal, out Transform floor18LobbySpawn)
        {
            GameObject office = new GameObject("GoldmoonMedia_Floor18Office");
            office.transform.SetParent(parent, false);
            office.transform.position = Floor18OfficePos;

            // Grounded 17-story glass-and-concrete skyscraper shaft beneath Floor 18 (local Y = -64..0)
            CreateBox("TowerShaft_Core", office.transform, new Vector3(0f, -32.25f, 0f), Quaternion.identity, new Vector3(18.6f, 63.5f, 14.6f), pal.GlassTintBlue, false);
            CreateBox("TowerShaft_PierNW", office.transform, new Vector3(-9.15f, -30.0f,  7.15f), Quaternion.identity, new Vector3(0.95f, 68.8f, 0.95f), pal.WallOfficeLight, false);
            CreateBox("TowerShaft_PierNE", office.transform, new Vector3( 9.15f, -30.0f,  7.15f), Quaternion.identity, new Vector3(0.95f, 68.8f, 0.95f), pal.WallOfficeLight, false);
            CreateBox("TowerShaft_PierSW", office.transform, new Vector3(-9.15f, -30.0f, -7.15f), Quaternion.identity, new Vector3(0.95f, 68.8f, 0.95f), pal.WallOfficeLight, false);
            CreateBox("TowerShaft_PierSE", office.transform, new Vector3( 9.15f, -30.0f, -7.15f), Quaternion.identity, new Vector3(0.95f, 68.8f, 0.95f), pal.WallOfficeLight, false);
            for (int f = 1; f <= 8; f++)
            {
                float bandY = -64f + f * 7.6f;
                CreateBox($"TowerShaft_Band_{f}", office.transform, new Vector3(0f, bandY, 0f), Quaternion.identity, new Vector3(19.0f, 0.45f, 15.0f), pal.WallOfficeLight, false);
            }
            CreateBox("TowerShaft_RoofCrown", office.transform, new Vector3(0f, 4.9f, 0f), Quaternion.identity, new Vector3(19.2f, 0.85f, 15.2f), pal.WallGoldmoonNavy, false);

            // Solid floor slab (top strictly at world Y = 64.0 -> matches HanoiZoneTracker's Y > 45f check!)
            CreateBox("Floor18_Slab", office.transform, new Vector3(0f, -0.25f, 0f), Quaternion.identity, new Vector3(18.6f, 0.5f, 14.6f), pal.WoodFloorWarm, true);
            CreateBox("Floor18_Ceiling", office.transform, new Vector3(0f, 4.35f, 0f), Quaternion.identity, new Vector3(18.6f, 0.30f, 14.6f), pal.WallOfficeLight, true);

            // North solid corridor wall & East Goldmoon Branding Wall
            CreateBox("Wall_North", office.transform, new Vector3(0f, 2.1f, 7.1f), Quaternion.identity, new Vector3(18.4f, 4.2f, 0.28f), pal.WallOfficeLight, true);
            CreateBox("Wall_East_GoldmoonBrand", office.transform, new Vector3(9.1f, 2.1f, 0f), Quaternion.identity, new Vector3(0.28f, 4.2f, 14.4f), pal.WallGoldmoonNavy, true);
            // Warm architectural wood slats flanking the East Goldmoon brand center
            for (float sz = -6.2f; sz <= 6.2f; sz += 0.44f)
            {
                if (sz > -2.8f && sz < 3.4f) continue;
                if (sz < -2.6f && sz > -5.9f) continue;
                CreateBox($"OfficeBrandSlat_{sz:F2}", office.transform, new Vector3(8.92f, 2.1f, sz), Quaternion.identity, new Vector3(0.06f, 3.85f, 0.14f), pal.WoodSlatWarm, false);
            }

            // Illuminated "GOLDMOON MEDIA" Logo Wall (East wall facing West -X) + KPI Board + North-East DOOH LED Showcase Display
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "GoldmoonLogoMoon", office.transform, new Vector3(8.88f, 2.95f, 0.30f), Quaternion.Euler(0f, 0f, 90f), new Vector3(1.10f, 0.07f, 1.10f), pal.GoldGlow);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "GoldmoonLogoCrescentCut", office.transform, new Vector3(8.84f, 3.04f, 0.06f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.84f, 0.06f, 0.84f), pal.WallGoldmoonNavy);
            CreateBox("GoldmoonBrandBar_Top", office.transform, new Vector3(8.88f, 3.74f, 0.30f), Quaternion.identity, new Vector3(0.08f, 0.10f, 5.8f), pal.GoldAccent, false);
            CreateBox("GoldmoonBrandBar_Bot", office.transform, new Vector3(8.88f, 1.38f, 0.30f), Quaternion.identity, new Vector3(0.08f, 0.10f, 5.8f), pal.GoldGlow, false);
            CreateWorldSignText("GoldmoonLogoTitle", office.transform, new Vector3(8.82f, 2.12f, 0.30f), Vector3.left, "GOLDMOON MEDIA", 5.4f, 0.72f, 68, new Color(1.0f, 0.86f, 0.34f, 1f));
            CreateWorldSignText("GoldmoonLogoSub", office.transform, new Vector3(8.82f, 1.64f, 0.30f), Vector3.left, "DOOH LED ADVERTISING · TẦNG 18 CAO ỐC 789", 5.4f, 0.36f, 24, new Color(0.92f, 0.96f, 1.0f, 1f));

            // KPI Board on East wall (South side)
            CreateBox("KpiBoard_Frame", office.transform, new Vector3(8.90f, 2.25f, -4.3f), Quaternion.identity, new Vector3(0.08f, 1.75f, 2.8f), pal.DarkSteel, false);
            CreateBox("KpiBoard_Glow", office.transform, new Vector3(8.84f, 2.25f, -4.3f), Quaternion.identity, new Vector3(0.04f, 1.55f, 2.6f), pal.LaptopScreenGlow, false);
            CreateWorldSignText("KpiBoardText", office.transform, new Vector3(8.80f, 2.28f, -4.3f), Vector3.left, "KPI THÁNG NÀY\nDOOH LED · 4 MÀN HÌNH\nHÀ NỘI", 2.4f, 1.35f, 30, new Color(0.96f, 0.99f, 1f, 1f));

            // Wall-Mounted DOOH LED Showcase Display on North-East Wall
            CreateBox("DoohShowcase_Frame", office.transform, new Vector3(5.45f, 2.30f, 6.90f), Quaternion.identity, new Vector3(4.20f, 2.15f, 0.12f), pal.DarkSteel, false);
            CreateBox("DoohShowcase_Screen", office.transform, new Vector3(5.45f, 2.30f, 6.82f), Quaternion.identity, new Vector3(3.96f, 1.92f, 0.04f), pal.ScreenDoohShowcase, false);
            CreateBox("DoohShowcase_GoldCrown", office.transform, new Vector3(5.45f, 3.42f, 6.86f), Quaternion.identity, new Vector3(2.40f, 0.10f, 0.08f), pal.GoldGlow, false);
            CreateWorldSignText("DoohShowcase_Text", office.transform, new Vector3(5.45f, 2.32f, 6.78f), Vector3.back, "GOLDMOON DOOH NETWORK\nOCEAN PARK · ROYAL CITY · SMART CITY · HQV", 3.80f, 1.60f, 32, new Color(0.98f, 0.99f, 1f, 1f));

            // Panoramic Glass Curtain Walls looking West toward Tower 789 & West Hanoi skyline, and South!
            CreateBox("PanoramicGlass_West", office.transform, new Vector3(-9.1f, 2.1f, 0f), Quaternion.identity, new Vector3(0.14f, 4.2f, 14.2f), pal.GlassClear, true);
            CreateBox("PanoramicGlass_South", office.transform, new Vector3(0f, 2.1f, -7.1f), Quaternion.identity, new Vector3(18.2f, 4.2f, 0.14f), pal.GlassClear, true);

            for (float z = -6f; z <= 6f; z += 3.0f)
            {
                CreateBox($"Mullion_W_{z:F0}", office.transform, new Vector3(-9.05f, 2.1f, z), Quaternion.identity, new Vector3(0.18f, 4.2f, 0.14f), pal.DarkSteel, false);
            }
            for (float x = -6f; x <= 6f; x += 3.0f)
            {
                CreateBox($"Mullion_S_{x:F0}", office.transform, new Vector3(x, 2.1f, -7.05f), Quaternion.identity, new Vector3(0.14f, 4.2f, 0.18f), pal.DarkSteel, false);
            }
            CreateBox("WindowSill_W", office.transform, new Vector3(-8.95f, 0.35f, 0f), Quaternion.identity, new Vector3(0.32f, 0.70f, 14.2f), pal.WallOfficeLight, false);
            CreateBox("WindowSill_S", office.transform, new Vector3(0f, 0.35f, -6.95f), Quaternion.identity, new Vector3(18.2f, 0.70f, 0.32f), pal.WallOfficeLight, false);

            // Recessed Architectural Ceiling Panel Lights (6 clean LED panels + 3 bright soft interior point lights)
            float[] panelXs = { -5.0f, 0.0f, 5.0f };
            float[] panelZs = { -2.8f, 2.6f };
            int panelIdx = 0;
            for (int ix = 0; ix < panelXs.Length; ix++)
            {
                for (int iz = 0; iz < panelZs.Length; iz++)
                {
                    panelIdx++;
                    CreateBox($"CeilingLightFrame_{panelIdx}", office.transform, new Vector3(panelXs[ix], 4.20f, panelZs[iz]), Quaternion.identity, new Vector3(3.1f, 0.05f, 0.82f), pal.DarkSteel, false);
                    CreateBox($"CeilingLightPanel_{panelIdx}", office.transform, new Vector3(panelXs[ix], 4.17f, panelZs[iz]), Quaternion.identity, new Vector3(2.9f, 0.04f, 0.68f), pal.CeilingPanelGlow, false);
                }
            }
            CreatePointLight("Floor18Light_A", office.transform, new Vector3(-4.2f, 3.65f,  1.6f), new Color(1f, 0.98f, 0.94f, 1f), 8.8f, 20f);
            CreatePointLight("Floor18Light_B", office.transform, new Vector3( 4.2f, 3.65f,  0.5f), new Color(1f, 0.97f, 0.92f, 1f), 9.2f, 20f);
            CreatePointLight("Floor18Light_C", office.transform, new Vector3(-3.5f, 3.65f, -3.5f), new Color(1f, 0.98f, 0.95f, 1f), 7.5f, 18f);

            // Floor18LobbySpawn strictly at world (325.5, 64.1, 336.2) on completely clear floor facing South (-Z) into office!
            floor18LobbySpawn = CreateAnchor("Floor18LobbySpawn", office.transform, new Vector3(-4.5f, 0.10f, 4.2f), Quaternion.Euler(0f, 180f, 0f));

            // Twin Brushed-Steel Elevator 18 -> Ground on North wall
            GameObject elev18Go = new GameObject("Station_Elevator18ToGround");
            elev18Go.transform.SetParent(office.transform, false);
            elev18Go.transform.localPosition = new Vector3(-4.5f, 0f, 6.4f);
            CreateBox("Elev18_Frame", elev18Go.transform, new Vector3(0f, 1.60f, 0.48f), Quaternion.identity, new Vector3(3.0f, 3.20f, 0.24f), pal.WallGoldmoonNavy, false);
            CreateBox("Elev18_DoorL", elev18Go.transform, new Vector3(-0.64f, 1.42f, 0.39f), Quaternion.identity, new Vector3(1.22f, 2.82f, 0.10f), pal.ChromeMetal, false);
            CreateBox("Elev18_DoorR", elev18Go.transform, new Vector3( 0.64f, 1.42f, 0.39f), Quaternion.identity, new Vector3(1.22f, 2.82f, 0.10f), pal.ChromeMetal, false);
            CreateBox("Elev18_Seam", elev18Go.transform, new Vector3(0f, 1.42f, 0.33f), Quaternion.identity, new Vector3(0.03f, 2.80f, 0.02f), pal.DarkSteel, false);
            CreateBox("Elev18_IndicatorBox", elev18Go.transform, new Vector3(0f, 3.44f, 0.38f), Quaternion.identity, new Vector3(1.36f, 0.44f, 0.10f), pal.DarkSteel, false);
            CreateBox("Elev18_GlowSign", elev18Go.transform, new Vector3(0f, 3.22f, 0.36f), Quaternion.identity, new Vector3(1.28f, 0.07f, 0.06f), pal.GoldGlow, false);
            CreateWorldSignText("Elev18_Label", elev18Go.transform, new Vector3(0f, 3.45f, 0.31f), Vector3.back, "18 ▼", 1.24f, 0.38f, 52, new Color(1.0f, 0.86f, 0.34f, 1f));
            ConfigureStation(elev18Go, StationType.Elevator18ToGround, "Thang máy Tầng 18 → Sảnh Tầng 1", 4.2f, false, arrivalAnchor: floor18LobbySpawn);

            // Glowing Green/Cyan Biometric Fingerprint Scanner Pedestal
            GameObject fpGo = new GameObject("Station_FingerprintScanner");
            fpGo.transform.SetParent(office.transform, false);
            fpGo.transform.localPosition = new Vector3(-1.2f, 0f, 6.45f);
            CreateBox("ScannerStandBase", fpGo.transform, new Vector3(0f, 0.04f, 0.36f), Quaternion.identity, new Vector3(0.46f, 0.08f, 0.38f), pal.DarkSteel, false);
            CreateBox("ScannerStandColumn", fpGo.transform, new Vector3(0f, 0.62f, 0.40f), Quaternion.identity, new Vector3(0.18f, 1.12f, 0.14f), pal.ChromeMetal, false);
            CreateBox("ScannerPedestal", fpGo.transform, new Vector3(0f, 1.38f, 0.38f), Quaternion.identity, new Vector3(0.48f, 0.74f, 0.16f), pal.DarkSteel, false);
            CreateBox("ScannerScreenGlow", fpGo.transform, new Vector3(0f, 1.43f, 0.29f), Quaternion.identity, new Vector3(0.36f, 0.26f, 0.04f), pal.ScannerGlow, false);
            CreateBox("ScannerSensorPad", fpGo.transform, new Vector3(0f, 1.16f, 0.28f), Quaternion.Euler(22f, 0f, 0f), new Vector3(0.20f, 0.14f, 0.08f), pal.GoldGlow, false);
            CreateWorldSignText("ScannerLabel", fpGo.transform, new Vector3(0f, 1.65f, 0.29f), Vector3.back, "CHẤM CÔNG", 0.44f, 0.12f, 13, new Color(0.22f, 0.96f, 0.84f, 1f));
            ConfigureStation(fpGo, StationType.FingerprintScanner, "Máy chấm công vân tay Goldmoon", 2.9f, false);

            // Cây nước nóng lạnh Goldmoon Tầng 18 (StationType.WaterDispenser, radius 3.2m)
            BuildWaterDispenser(
                "Station_Floor18WaterDispenser",
                office.transform,
                new Vector3(1.85f, 0f, 6.38f),
                Quaternion.Euler(0f, 180f, 0f),
                "Cây nước nóng lạnh Goldmoon T18",
                3.2f,
                pal);

            // Executive Goldmoon Laptop Desk (dual monitors + glowing laptop + chair + desk lamp + desktop plant)
            // Rotated -90 deg so the glowing screens & executive desk face West (-X) toward the office center & panoramic view!
            GameObject execDeskGo = new GameObject("Station_GoldmoonLaptopDesk");
            execDeskGo.transform.SetParent(office.transform, false);
            execDeskGo.transform.localPosition = new Vector3(4.8f, 0f, -0.5f);
            execDeskGo.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
            BuildWorkstationDesk(execDeskGo.transform, pal, isExecutive: true);
            ConfigureStation(execDeskGo, StationType.GoldmoonLaptopDesk, "Bàn Laptop Sale LED Goldmoon", 3.4f, false);

            // Sleek Glass Conference Zone + Conference Table + 4 Chairs (South-West corner)
            GameObject confZone = new GameObject("GlassConferenceZone");
            confZone.transform.SetParent(office.transform, false);
            confZone.transform.localPosition = new Vector3(-5.2f, 0f, -3.6f);
            // Glass partition wall with steel mullions (wide 2.0m open doorway on East side!)
            CreateBox("ConfGlass_North", confZone.transform, new Vector3(-0.3f, 1.45f, 2.55f), Quaternion.identity, new Vector3(5.6f, 2.9f, 0.08f), pal.GlassClear, false);
            CreateBox("ConfFrame_NorthTop", confZone.transform, new Vector3(-0.3f, 2.92f, 2.55f), Quaternion.identity, new Vector3(5.7f, 0.09f, 0.12f), pal.DarkSteel, false);
            CreateBox("ConfFrame_NorthBot", confZone.transform, new Vector3(-0.3f, 0.05f, 2.55f), Quaternion.identity, new Vector3(5.7f, 0.09f, 0.12f), pal.DarkSteel, false);
            CreateBox("ConfFrame_PostL", confZone.transform, new Vector3(-3.05f, 1.46f, 2.55f), Quaternion.identity, new Vector3(0.10f, 2.94f, 0.12f), pal.DarkSteel, false);
            CreateBox("ConfFrame_PostMid", confZone.transform, new Vector3(-0.30f, 1.46f, 2.55f), Quaternion.identity, new Vector3(0.08f, 2.94f, 0.12f), pal.DarkSteel, false);
            CreateBox("ConfFrame_PostR", confZone.transform, new Vector3( 2.48f, 1.46f, 2.55f), Quaternion.identity, new Vector3(0.10f, 2.94f, 0.12f), pal.DarkSteel, false);
            CreateBox("ConfGlass_EastPartial", confZone.transform, new Vector3(2.48f, 1.45f, -0.75f), Quaternion.identity, new Vector3(0.08f, 2.9f, 3.1f), pal.GlassClear, false);
            CreateBox("ConfFrame_EastTop", confZone.transform, new Vector3(2.48f, 2.92f, -0.75f), Quaternion.identity, new Vector3(0.12f, 0.09f, 3.2f), pal.DarkSteel, false);
            // Conference rug + long oak table + 4 chairs + notebooks/cups
            CreateBox("ConfRug", confZone.transform, new Vector3(-0.3f, 0.012f, -0.1f), Quaternion.identity, new Vector3(4.4f, 0.012f, 3.0f), pal.RugWarm, false);
            CreateBox("ConfTableTop", confZone.transform, new Vector3(-0.3f, 0.76f, -0.1f), Quaternion.identity, new Vector3(3.15f, 0.08f, 1.25f), pal.WoodOak, true);
            CreateBox("ConfTableLeg_L", confZone.transform, new Vector3(-1.45f, 0.38f, -0.1f), Quaternion.identity, new Vector3(0.14f, 0.76f, 0.92f), pal.DarkSteel, false);
            CreateBox("ConfTableLeg_R", confZone.transform, new Vector3( 0.85f, 0.38f, -0.1f), Quaternion.identity, new Vector3(0.14f, 0.76f, 0.92f), pal.DarkSteel, false);
            CreateBox("ConfTablePowerHub", confZone.transform, new Vector3(-0.3f, 0.81f, -0.1f), Quaternion.identity, new Vector3(0.46f, 0.02f, 0.18f), pal.ChromeMetal, false);
            CreateBox("ConfNotebook_1", confZone.transform, new Vector3(-1.15f, 0.815f,  0.25f), Quaternion.Euler(0f,  8f, 0f), new Vector3(0.26f, 0.02f, 0.34f), pal.WallGoldmoonNavy, false);
            CreateBox("ConfNotebook_2", confZone.transform, new Vector3( 0.55f, 0.815f, -0.42f), Quaternion.Euler(0f, -12f, 0f), new Vector3(0.26f, 0.02f, 0.34f), pal.FabricCoral, false);
            CreateSimpleChair("ConfChair_NW", confZone.transform, new Vector3(-1.05f, 0f,  0.92f), Quaternion.Euler(0f, 180f, 0f), pal.DarkSteel, pal.WallGoldmoonNavy);
            CreateSimpleChair("ConfChair_NE", confZone.transform, new Vector3( 0.45f, 0f,  0.92f), Quaternion.Euler(0f, 180f, 0f), pal.DarkSteel, pal.WallGoldmoonNavy);
            CreateSimpleChair("ConfChair_SW", confZone.transform, new Vector3(-1.05f, 0f, -1.12f), Quaternion.identity, pal.DarkSteel, pal.WallGoldmoonNavy);
            CreateSimpleChair("ConfChair_SE", confZone.transform, new Vector3( 0.45f, 0f, -1.12f), Quaternion.identity, pal.DarkSteel, pal.WallGoldmoonNavy);

            // 3 Colleague Workstations arranged cleanly around central aisle with seated stylized Goldmoon colleagues!
            GameObject col1 = new GameObject("ColleagueDesk_1");
            col1.transform.SetParent(office.transform, false);
            col1.transform.localPosition = new Vector3(-0.2f, 0f, -4.1f);
            col1.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            BuildWorkstationDesk(col1.transform, pal, isExecutive: false);
            BuildStylizedNpc("GoldmoonColleague_1", col1.transform, new Vector3(0f, 0.02f, 0.78f), Quaternion.Euler(0f, 180f, 0f), CharacterVisualPreset.GoldmoonColleague, new Color(0.26f, 0.50f, 0.76f, 1f), isSeated: true);

            GameObject col2 = new GameObject("ColleagueDesk_2");
            col2.transform.SetParent(office.transform, false);
            col2.transform.localPosition = new Vector3(-0.2f, 0f, -0.3f);
            col2.transform.localRotation = Quaternion.Euler(0f, 0f, 0f);
            BuildWorkstationDesk(col2.transform, pal, isExecutive: false);
            BuildStylizedNpc("GoldmoonColleague_2", col2.transform, new Vector3(0f, 0.02f, 0.78f), Quaternion.Euler(0f, 180f, 0f), CharacterVisualPreset.GoldmoonColleague, new Color(0.30f, 0.62f, 0.56f, 1f), isSeated: true);

            GameObject col3 = new GameObject("ColleagueDesk_3");
            col3.transform.SetParent(office.transform, false);
            col3.transform.localPosition = new Vector3(4.8f, 0f, 3.6f);
            col3.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
            BuildWorkstationDesk(col3.transform, pal, isExecutive: false);
            BuildStylizedNpc("GoldmoonColleague_3", col3.transform, new Vector3(0f, 0.02f, 0.78f), Quaternion.Euler(0f, 180f, 0f), CharacterVisualPreset.GoldmoonColleague, new Color(0.42f, 0.44f, 0.66f, 1f), isSeated: true);

            BuildPottedPlant(office.transform, "OfficePlant_SW", new Vector3(-7.8f, 0f, -5.8f), pal);
            BuildPottedPlant(office.transform, "OfficePlant_NW", new Vector3(-7.8f, 0f,  5.6f), pal);
            BuildPottedPlant(office.transform, "OfficePlant_NE", new Vector3( 7.8f, 0f,  5.6f), pal);
            BuildPottedPlant(office.transform, "OfficePlant_SE", new Vector3( 7.8f, 0f, -5.8f), pal);
        }

        private static void BuildWorkstationDesk(Transform parent, WorldPalette pal, bool isExecutive)
        {
            float w = isExecutive ? 2.25f : 1.65f;
            float d = isExecutive ? 1.05f : 0.85f;
            Material topMat = isExecutive ? pal.WoodOak : pal.WallOfficeLight;

            CreateBox("DeskTop", parent, new Vector3(0f, 0.76f, 0f), Quaternion.identity, new Vector3(w, 0.07f, d), topMat, true);
            CreateBox("DeskLeg_L", parent, new Vector3(-w * 0.44f, 0.38f, 0f), Quaternion.identity, new Vector3(0.08f, 0.76f, d * 0.88f), pal.DarkSteel, false);
            CreateBox("DeskLeg_R", parent, new Vector3( w * 0.44f, 0.38f, 0f), Quaternion.identity, new Vector3(0.08f, 0.76f, d * 0.88f), pal.DarkSteel, false);

            if (isExecutive)
            {
                // Executive modesty panel + Dual Monitors on chrome stand + Glowing Laptop + Desk Lamp + Potted Plant!
                CreateBox("DeskModestyPanel", parent, new Vector3(0f, 0.46f, -d * 0.42f), Quaternion.identity, new Vector3(w * 0.82f, 0.46f, 0.04f), pal.WallGoldmoonNavy, false);

                // Articulated dual-monitor stand behind laptop
                CreateBox("DualMon_Pole", parent, new Vector3(-0.08f, 0.99f, -0.34f), Quaternion.identity, new Vector3(0.05f, 0.42f, 0.05f), pal.ChromeMetal, false);
                CreateBox("DualMon_Base", parent, new Vector3(-0.08f, 0.805f, -0.34f), Quaternion.identity, new Vector3(0.28f, 0.025f, 0.20f), pal.DarkSteel, false);
                CreateBox("DualMon_BezelL", parent, new Vector3(-0.42f, 1.18f, -0.26f), Quaternion.Euler(0f,  14f, 0f), new Vector3(0.62f, 0.38f, 0.03f), pal.DarkSteel, false);
                CreateBox("DualMon_ScreenL", parent, new Vector3(-0.41f, 1.18f, -0.24f), Quaternion.Euler(0f,  14f, 0f), new Vector3(0.57f, 0.33f, 0.01f), pal.ScreenDoohShowcase, false);
                CreateBox("DualMon_BezelR", parent, new Vector3( 0.24f, 1.18f, -0.26f), Quaternion.Euler(0f, -14f, 0f), new Vector3(0.62f, 0.38f, 0.03f), pal.DarkSteel, false);
                CreateBox("DualMon_ScreenR", parent, new Vector3( 0.23f, 1.18f, -0.24f), Quaternion.Euler(0f, -14f, 0f), new Vector3(0.57f, 0.33f, 0.01f), pal.LaptopScreenGlow, false);

                // Glowing Laptop front-center
                CreateBox("LaptopBase", parent, new Vector3(-0.08f, 0.81f, 0.14f), Quaternion.identity, new Vector3(0.46f, 0.025f, 0.32f), pal.ChromeMetal, false);
                CreateBox("LaptopLid", parent, new Vector3(-0.08f, 0.96f, -0.01f), Quaternion.Euler(-16f, 0f, 0f), new Vector3(0.46f, 0.30f, 0.022f), pal.DarkSteel, false);
                CreateBox("LaptopScreen", parent, new Vector3(-0.08f, 0.96f, 0.005f), Quaternion.Euler(-16f, 0f, 0f), new Vector3(0.42f, 0.26f, 0.01f), pal.LaptopScreenGlow, false);

                // Brass executive desk lamp
                CreateBox("LampBase", parent, new Vector3(0.84f, 0.81f, -0.22f), Quaternion.identity, new Vector3(0.18f, 0.04f, 0.18f), pal.GoldAccent, false);
                CreateBox("LampStem", parent, new Vector3(0.84f, 1.04f, -0.22f), Quaternion.identity, new Vector3(0.035f, 0.44f, 0.035f), pal.GoldAccent, false);
                CreateBox("LampHead", parent, new Vector3(0.74f, 1.24f, -0.18f), Quaternion.Euler(0f, 0f, 18f), new Vector3(0.28f, 0.06f, 0.14f), pal.BrassGlow, false);

                // Desktop mini potted plant + nameplate + coffee mug
                CreateDecorativePrimitive(PrimitiveType.Cylinder, "DeskPlantPot", parent, new Vector3(-0.88f, 0.87f, -0.24f), Quaternion.identity, new Vector3(0.18f, 0.09f, 0.18f), pal.CeramicWhite);
                CreateDecorativePrimitive(PrimitiveType.Sphere, "DeskPlantLeafA", parent, new Vector3(-0.88f, 1.02f, -0.24f), Quaternion.identity, new Vector3(0.24f, 0.20f, 0.24f), pal.FoliageA);
                CreateDecorativePrimitive(PrimitiveType.Sphere, "DeskPlantLeafB", parent, new Vector3(-0.82f, 1.12f, -0.20f), Quaternion.identity, new Vector3(0.16f, 0.15f, 0.16f), pal.FoliageB);
                CreateBox("Nameplate", parent, new Vector3(0.62f, 0.84f, 0.24f), Quaternion.Euler(-20f, 0f, 0f), new Vector3(0.36f, 0.10f, 0.06f), pal.GoldAccent, false);
                CreateDecorativePrimitive(PrimitiveType.Cylinder, "CoffeeMug", parent, new Vector3(-0.62f, 0.86f, 0.22f), Quaternion.identity, new Vector3(0.09f, 0.06f, 0.09f), pal.FabricCoral);
            }
            else
            {
                // Colleague desk: single monitor + laptop
                CreateBox("ColMonitor_Stand", parent, new Vector3(0.24f, 0.92f, -0.26f), Quaternion.identity, new Vector3(0.06f, 0.26f, 0.06f), pal.DarkSteel, false);
                CreateBox("ColMonitor_Frame", parent, new Vector3(0.24f, 1.08f, -0.22f), Quaternion.identity, new Vector3(0.56f, 0.34f, 0.03f), pal.DarkSteel, false);
                CreateBox("ColMonitor_Screen", parent, new Vector3(0.24f, 1.08f, -0.20f), Quaternion.identity, new Vector3(0.51f, 0.29f, 0.01f), pal.LaptopScreenGlow, false);
                CreateBox("LaptopBase", parent, new Vector3(-0.34f, 0.81f, 0.08f), Quaternion.identity, new Vector3(0.42f, 0.025f, 0.28f), pal.ChromeMetal, false);
                CreateBox("LaptopLid", parent, new Vector3(-0.34f, 0.95f, -0.05f), Quaternion.Euler(-16f, 0f, 0f), new Vector3(0.42f, 0.27f, 0.022f), pal.DarkSteel, false);
                CreateBox("LaptopScreen", parent, new Vector3(-0.34f, 0.95f, -0.036f), Quaternion.Euler(-16f, 0f, 0f), new Vector3(0.38f, 0.23f, 0.01f), pal.LaptopScreenGlow, false);
            }

            CreateSimpleChair("OfficeChair", parent, new Vector3(0f, 0f, 0.82f), Quaternion.Euler(0f, 180f, 0f), pal.DarkSteel, isExecutive ? pal.WallGoldmoonNavy : pal.FabricSky);
        }

        // ------------------------------------------------------------------
        // 7. Zone 6 — Quán Café Gặp Khách Hàng on Dương Đình Nghệ feeder (+62, 0, +78)
        // ------------------------------------------------------------------

        private static void BuildClientMeetingCafe(Transform parent, WorldPalette pal)
        {
            // Pavilion sits cleanly on the North frontage of the Z=+78 feeder road (Z in [83.5, 94.5]),
            // facing South (-Z) directly onto the street, while Station_ClientMeetingCafe sits at (+62, 0, +81.5)
            // with radius 6.5m & AllowWhileRiding=true so scooters pulling up at (+62, 0, +78) interact immediately!
            GameObject cafe = new GameObject("ClientMeetingCafe");
            cafe.transform.SetParent(parent, false);
            cafe.transform.position = new Vector3(ClientCafePos.x, 0f, ClientCafePos.z + 10.5f);
            cafe.transform.rotation = Quaternion.Euler(0f, -90f, 0f); // rotates open west front -> South (-Z) toward Z=+78 road!

            CreateBox("CafePatioDeck", cafe.transform, new Vector3(0f, 0.025f, 0f), Quaternion.identity, new Vector3(10.5f, 0.05f, 13.5f), pal.WoodFloorWarm, false);
            CreateBox("CafeBackWall", cafe.transform, new Vector3(4.5f, 2.0f, 0f), Quaternion.identity, new Vector3(0.35f, 4.0f, 12.6f), pal.WallPlasterWarm, true);
            CreateBox("CafeMenuBoard", cafe.transform, new Vector3(4.28f, 2.45f, 2.2f), Quaternion.identity, new Vector3(0.08f, 1.35f, 3.6f), pal.CoffeeDark, false);
            CreateWorldSignText("CafeMenuText", cafe.transform, new Vector3(4.22f, 2.48f, 2.2f), Vector3.left, "HANOI ROASTERY CAFÉ\nCÀ PHÊ SỮA ĐÁ · BẠC XỈU · TRÀ ĐÀO", 3.3f, 1.1f, 28, new Color(1f, 0.93f, 0.78f, 1f));
            CreateBox("CafeRoof", cafe.transform, new Vector3(1.1f, 4.05f, 0f), Quaternion.identity, new Vector3(8.0f, 0.26f, 13.2f), pal.WoodDark, true);
            // Wood-slat café awning + terracotta front overhang
            CreateBox("CafeAwningCoral", cafe.transform, new Vector3(-3.2f, 3.65f, 0f), Quaternion.Euler(0f, 0f, 14f), new Vector3(2.8f, 0.14f, 12.4f), pal.RoofTerracotta, false);
            for (float slz = -5.6f; slz <= 5.6f; slz += 0.70f)
            {
                CreateBox($"CafeAwningSlat_{slz:F1}", cafe.transform, new Vector3(-3.0f, 3.44f, slz), Quaternion.Euler(0f, 0f, 14f), new Vector3(2.5f, 0.07f, 0.24f), pal.WoodSlatWarm, false);
            }

            CreateBox("CafePillar_NW", cafe.transform, new Vector3(-2.5f, 2.0f,  5.6f), Quaternion.identity, new Vector3(0.24f, 4.0f, 0.24f), pal.WoodDark, true);
            CreateBox("CafePillar_SW", cafe.transform, new Vector3(-2.5f, 2.0f, -5.6f), Quaternion.identity, new Vector3(0.24f, 4.0f, 0.24f), pal.WoodDark, true);

            // Espresso Bar + Detailed Espresso Machine + Pastry Display Case + Cups
            CreateBox("BarCounter", cafe.transform, new Vector3(2.9f, 0.55f, 2.2f), Quaternion.identity, new Vector3(1.1f, 1.1f, 5.2f), pal.WoodOak, true);
            CreateBox("BarCounterTop", cafe.transform, new Vector3(2.88f, 1.12f, 2.2f), Quaternion.identity, new Vector3(1.22f, 0.06f, 5.32f), pal.MarbleFloor, false);
            CreateBox("BarFrontSlat", cafe.transform, new Vector3(2.33f, 0.52f, 2.2f), Quaternion.identity, new Vector3(0.04f, 0.90f, 4.95f), pal.WoodSlatWarm, false);
            CreateBox("EspressoMachine", cafe.transform, new Vector3(2.92f, 1.38f, 2.0f), Quaternion.identity, new Vector3(0.55f, 0.48f, 0.92f), pal.ChromeMetal, false);
            CreateBox("EspressoTopTrim", cafe.transform, new Vector3(2.92f, 1.64f, 2.0f), Quaternion.identity, new Vector3(0.50f, 0.05f, 0.86f), pal.DarkSteel, false);
            CreateBox("EspressoGrinder", cafe.transform, new Vector3(2.90f, 1.32f, 2.95f), Quaternion.identity, new Vector3(0.24f, 0.36f, 0.24f), pal.DarkSteel, false);
            CreateBox("PastryCaseGlass", cafe.transform, new Vector3(2.84f, 1.36f, 0.65f), Quaternion.identity, new Vector3(0.62f, 0.42f, 1.15f), pal.GlassClear, false);
            CreateBox("PastryTray", cafe.transform, new Vector3(2.84f, 1.19f, 0.65f), Quaternion.identity, new Vector3(0.54f, 0.04f, 1.02f), pal.WoodFloorWarm, false);
            CreateBox("CafeSignBack", cafe.transform, new Vector3(-2.62f, 4.38f, 0f), Quaternion.identity, new Vector3(0.16f, 0.68f, 5.9f), pal.WallGoldmoonNavy, false);
            CreateBox("CafeSignGold", cafe.transform, new Vector3(-2.66f, 4.06f, 0f), Quaternion.identity, new Vector3(0.10f, 0.08f, 5.8f), pal.GoldGlow, false);
            CreateWorldSignText("CafeSignText", cafe.transform, new Vector3(-2.72f, 4.40f, 0f), Vector3.left, "CAFÉ GẶP KHÁCH · GOLDMOON", 5.4f, 0.52f, 38, new Color(1.0f, 0.88f, 0.42f, 1f));

            // Hanging warm brass pendant lamps over bar & seating
            BuildPendantLamp("CafePendant_1", cafe.transform, new Vector3(2.4f, 3.92f,  3.2f), 1.05f, pal);
            BuildPendantLamp("CafePendant_2", cafe.transform, new Vector3(2.4f, 3.92f,  1.2f), 1.05f, pal);
            BuildPendantLamp("CafePendant_3", cafe.transform, new Vector3(-0.7f, 3.92f, -1.2f), 1.10f, pal);
            BuildPendantLamp("CafePendant_4", cafe.transform, new Vector3(-0.7f, 3.92f,  3.2f), 1.10f, pal);

            // Client meeting table + coffee cups + Client NPC
            CreateBox("MeetingTableTop", cafe.transform, new Vector3(-0.7f, 0.78f, -1.2f), Quaternion.identity, new Vector3(1.5f, 0.08f, 1.1f), pal.WoodOak, true);
            CreateBox("MeetingTableBase", cafe.transform, new Vector3(-0.7f, 0.39f, -1.2f), Quaternion.identity, new Vector3(0.24f, 0.78f, 0.24f), pal.DarkSteel, false);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "CoffeeCup_A", cafe.transform, new Vector3(-0.42f, 0.87f, -1.05f), Quaternion.identity, new Vector3(0.09f, 0.055f, 0.09f), pal.CeramicWhite);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "CoffeeCup_B", cafe.transform, new Vector3(-0.98f, 0.87f, -1.35f), Quaternion.identity, new Vector3(0.09f, 0.055f, 0.09f), pal.CeramicWhite);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "CoffeeLiquid_A", cafe.transform, new Vector3(-0.42f, 0.922f, -1.05f), Quaternion.identity, new Vector3(0.07f, 0.008f, 0.07f), pal.CoffeeDark);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "CoffeeLiquid_B", cafe.transform, new Vector3(-0.98f, 0.922f, -1.35f), Quaternion.identity, new Vector3(0.07f, 0.008f, 0.07f), pal.CoffeeDark);
            CreateSimpleChair("ClientChair_E", cafe.transform, new Vector3( 0.3f, 0f, -1.2f), Quaternion.Euler(0f, -90f, 0f), pal.WoodDark, pal.FabricCream);
            CreateSimpleChair("ClientChair_W", cafe.transform, new Vector3(-1.7f, 0f, -1.2f), Quaternion.Euler(0f,  90f, 0f), pal.WoodDark, pal.FabricCream);

            // Additional cozy lounge table + cushioned lounge seats
            CreateBox("LoungeTableTop", cafe.transform, new Vector3(-0.7f, 0.74f, 3.2f), Quaternion.identity, new Vector3(1.25f, 0.07f, 1.0f), pal.WoodOak, false);
            CreateBox("LoungeTableBase", cafe.transform, new Vector3(-0.7f, 0.37f, 3.2f), Quaternion.identity, new Vector3(0.20f, 0.74f, 0.20f), pal.DarkSteel, false);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "LoungeCup_A", cafe.transform, new Vector3(-0.52f, 0.82f, 3.35f), Quaternion.identity, new Vector3(0.085f, 0.05f, 0.085f), pal.FabricCoral);
            CreateSimpleChair("LoungeChair_A", cafe.transform, new Vector3(-1.55f, 0f, 3.2f), Quaternion.Euler(0f,  90f, 0f), pal.WoodDark, pal.FabricOchre);
            CreateSimpleChair("LoungeChair_B", cafe.transform, new Vector3( 0.15f, 0f, 3.2f), Quaternion.Euler(0f, -90f, 0f), pal.WoodDark, pal.FabricOchre);

            // Wooden planter boxes framing the open café patio
            BuildPlanterBox("CafePlanter_N", cafe.transform, new Vector3(-3.8f, 0.05f,  4.2f), Quaternion.Euler(0f, 90f, 0f), 2.4f, pal);
            BuildPlanterBox("CafePlanter_S", cafe.transform, new Vector3(-3.8f, 0.05f, -4.2f), Quaternion.Euler(0f, 90f, 0f), 2.4f, pal);

            // Water / Café Drink Station (StationType.WaterDispenser, radius 3.2m)
            BuildWaterDispenser(
                "Station_CafeWaterDispenser",
                cafe.transform,
                new Vector3(2.90f, 0.05f, -3.45f),
                Quaternion.Euler(0f, -90f, 0f),
                "Quầy nước mát & Trà đá Café",
                3.2f,
                pal);

            // Seated stylized Café Client on ClientChair_E facing West (-90 deg) toward Mạnh seated on ClientChair_W!
            BuildStylizedNpc("Client_NPC", cafe.transform, new Vector3(0.32f, 0.04f, -1.2f), Quaternion.Euler(0f, -90f, 0f), CharacterVisualPreset.CafeClient, isSeated: true);

            CreatePointLight("CafeWarmLight", cafe.transform, new Vector3(0.2f, 3.3f, 0f), new Color(1f, 0.90f, 0.74f, 1f), 8.2f, 15f);

            // Station placed at world (+62, 0, +81.5) — radius 6.5m covers the patio AND riders on the Z=+78 road!
            GameObject cafeStation = new GameObject("Station_ClientMeetingCafe");
            cafeStation.transform.SetParent(parent, false);
            cafeStation.transform.position = new Vector3(ClientCafePos.x, 0f, ClientCafePos.z + 3.5f);
            ConfigureStation(cafeStation, StationType.ClientMeetingCafe, "Quán Café Gặp Khách Hàng (Dương Đình Nghệ)", 6.5f, true);
        }

        // ------------------------------------------------------------------
        // 8. Zone 7 — 4 Glowing Goldmoon DOOH LED Billboards
        // ------------------------------------------------------------------

        private static void BuildFourLedBillboards(Transform parent, WorldPalette pal)
        {
            GameObject ledsRoot = new GameObject("GoldmoonLedBillboards");
            ledsRoot.transform.SetParent(parent, false);

            // 1. HoangQuocVietJunction at NE corner of PVĐ – HQV (+22.5, 0, +381) facing SW toward the turn!
            // (Clear of HQV_NorthBlock_1 at X in [26,46], Z in [386,400] and clear of PVĐ/HQV curbs!)
            BuildLedBillboardLandmark(
                ledsRoot.transform,
                "LED_HoangQuocVietJunction",
                LedScreenId.HoangQuocVietJunction,
                "Màn LED Ngã tư Hoàng Quốc Việt",
                new Vector3(22.5f, 0f, 381.0f),
                Quaternion.Euler(0f, -138f, 0f),
                screenWidth: 10.6f,
                screenHeight: 5.8f,
                screenCenterY: 7.8f,
                pal.LedFrameDark,
                pal.LedScreenBaseGold,
                pal.GoldGlow,
                pal);

            // 2. VincomSmartCity at (-125, 0, +42) along Lê Quang Đạo / Mỹ Đình corridor facing SW/West toward road + mall facade
            BuildLedBillboardLandmark(
                ledsRoot.transform,
                "LED_VincomSmartCity",
                LedScreenId.VincomSmartCity,
                "Màn LED Vincom Smart City",
                new Vector3(-125f, 0f, 42f),
                Quaternion.Euler(0f, -124f, 0f),
                screenWidth: 12.6f,
                screenHeight: 6.8f,
                screenCenterY: 8.2f,
                pal.LedFrameDark,
                pal.LedScreenBaseEmerald,
                pal.GoldGlow,
                pal);

            GameObject smartMall = new GameObject("Backdrop_VincomSmartCityMall");
            smartMall.transform.SetParent(ledsRoot.transform, false);
            smartMall.transform.position = new Vector3(-106f, 0f, 52f);
            smartMall.transform.rotation = Quaternion.Euler(0f, -34f, 0f);
            CreateBox("SmartMall_Body", smartMall.transform, new Vector3(0f, 7f, 0f), Quaternion.identity, new Vector3(14f, 14f, 26f), pal.WallOfficeLight, true);
            CreateBox("SmartMall_Glass", smartMall.transform, new Vector3(-7.1f, 7.2f, 0f), Quaternion.identity, new Vector3(0.4f, 9.6f, 21f), pal.GlassTintBlue, false);
            CreateBox("SmartMall_Accent", smartMall.transform, new Vector3(-7.2f, 13.0f, 0f), Quaternion.identity, new Vector3(0.5f, 1.2f, 24f), pal.FabricMint, false);

            // 3. VincomRoyalCityIndoor at (+80, 0, +264) on Xuân Thủy – Cầu Giấy East of Mai Dịch facing SW + plaza arch
            BuildLedBillboardLandmark(
                ledsRoot.transform,
                "LED_VincomRoyalCityIndoor",
                LedScreenId.VincomRoyalCityIndoor,
                "Màn LED Vincom Royal City",
                new Vector3(80f, 0f, 264f),
                Quaternion.Euler(0f, -135f, 0f),
                screenWidth: 13.0f,
                screenHeight: 7.0f,
                screenCenterY: 8.2f,
                pal.LedFrameDark,
                pal.LedScreenBaseCrimson,
                pal.GoldGlow,
                pal);

            GameObject royalArch = new GameObject("Backdrop_VincomRoyalCityArch");
            royalArch.transform.SetParent(ledsRoot.transform, false);
            royalArch.transform.position = new Vector3(95f, 0f, 279f);
            royalArch.transform.rotation = Quaternion.Euler(0f, -45f, 0f);
            CreateBox("RoyalArch_PillarL", royalArch.transform, new Vector3(-9.5f, 7.5f, 0f), Quaternion.identity, new Vector3(4.5f, 15f, 5.5f), pal.WallCream, true);
            CreateBox("RoyalArch_PillarR", royalArch.transform, new Vector3( 9.5f, 7.5f, 0f), Quaternion.identity, new Vector3(4.5f, 15f, 5.5f), pal.WallCream, true);
            CreateBox("RoyalArch_Crown", royalArch.transform, new Vector3(0f, 15.8f, 0f), Quaternion.identity, new Vector3(25.5f, 3.2f, 6.0f), pal.WallCream, false);
            CreateBox("RoyalArch_GoldTrim", royalArch.transform, new Vector3(0f, 17.5f, -3.05f), Quaternion.identity, new Vector3(23f, 0.45f, 0.25f), pal.GoldAccent, false);

            // 4. VincomOceanParkOutdoor — iconic wide 300m² screen along Phạm Hùng East (+29, 0, +146) facing SW/West
            // (Positioned cleanly between Office_DuyTan_E2 at Z<=121 and Office_CauGiay_E3 at Z>=157!)
            BuildLedBillboardLandmark(
                ledsRoot.transform,
                "LED_VincomOceanParkOutdoor",
                LedScreenId.VincomOceanParkOutdoor,
                "Màn LED Vincom Ocean Park 300m²",
                new Vector3(29f, 0f, 146f),
                Quaternion.Euler(0f, -108f, 0f),
                screenWidth: 16.8f,
                screenHeight: 8.2f,
                screenCenterY: 9.2f,
                pal.LedFrameDark,
                pal.LedScreenBaseCyan,
                pal.GoldGlow,
                pal);

            GameObject oceanBackdrop = new GameObject("Backdrop_VincomOceanPark");
            oceanBackdrop.transform.SetParent(ledsRoot.transform, false);
            oceanBackdrop.transform.position = new Vector3(49f, 0f, 140f);
            oceanBackdrop.transform.rotation = Quaternion.Euler(0f, -18f, 0f);
            CreateBox("OceanPavilion_Base", oceanBackdrop.transform, new Vector3(0f, 5.5f, 0f), Quaternion.identity, new Vector3(12f, 11f, 22f), pal.FabricSky, true);
            CreateBox("OceanPavilion_Glass", oceanBackdrop.transform, new Vector3(-6.1f, 5.5f, 0f), Quaternion.identity, new Vector3(0.4f, 8.2f, 18f), pal.GlassTintBlue, false);
        }

        private static void BuildLedBillboardLandmark(
            Transform parent,
            string goName,
            LedScreenId screenId,
            string title,
            Vector3 position,
            Quaternion rotation,
            float screenWidth,
            float screenHeight,
            float screenCenterY,
            Material frameMat,
            Material screenMat,
            Material goldGlowMat,
            WorldPalette pal)
        {
            GameObject root = new GameObject(goName);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(position, rotation);

            float bottomY = screenCenterY - screenHeight * 0.5f;
            float pierX = screenWidth * 0.32f;

            CreateBox("BillboardPlinth", root.transform, new Vector3(0f, 0.35f, 0f), Quaternion.identity, new Vector3(screenWidth * 0.85f, 0.7f, 2.4f), pal.SidewalkStone, true);
            CreateBox("SupportPillar_L", root.transform, new Vector3(-pierX, bottomY * 0.5f, 0f), Quaternion.identity, new Vector3(0.75f, bottomY, 0.75f), frameMat, true);
            CreateBox("SupportPillar_R", root.transform, new Vector3( pierX, bottomY * 0.5f, 0f), Quaternion.identity, new Vector3(0.75f, bottomY, 0.75f), frameMat, true);

            CreateBox("BillboardCabinetFrame", root.transform, new Vector3(0f, screenCenterY, -0.18f), Quaternion.identity, new Vector3(screenWidth + 0.9f, screenHeight + 0.9f, 0.75f), frameMat, true);
            CreateBox("GoldmoonCrownBar", root.transform, new Vector3(0f, screenCenterY + screenHeight * 0.5f + 0.62f, 0.08f), Quaternion.identity, new Vector3(screenWidth * 0.55f, 0.32f, 0.24f), goldGlowMat, false);

            // Dedicated emissive LED Screen Face (local +Z faces outward toward the road/camera)
            GameObject screenFace = CreateBox(
                "LedScreenFace",
                root.transform,
                new Vector3(0f, screenCenterY, 0.28f),
                Quaternion.identity,
                new Vector3(screenWidth, screenHeight, 0.14f),
                screenMat,
                false);

            ConfigureStation(
                root,
                StationType.LedBillboard,
                title,
                radius: 16f,
                allowRiding: true,
                screenId: screenId,
                photoTarget: screenFace.transform);
        }

        // ------------------------------------------------------------------
        // 8B. Atmospheric Hanoi Streetlamps & Lush Urban Greenery
        // ------------------------------------------------------------------

        private static void BuildStreetlampsAndGreenery(Transform parent, WorldPalette pal)
        {
            GameObject decoRoot = new GameObject("HanoiStreetlampsAndGreenery");
            decoRoot.transform.SetParent(parent, false);

            // 1. Sleek Hanoi Streetlamps along Đường Lê Quang Đạo (West X=-160.2 & East X=-139.8)
            float[] lqdLampZs = { -96f, -72f, -38f, 4f, 32f, 60f, 84f };
            for (int i = 0; i < lqdLampZs.Length; i++)
            {
                float z = lqdLampZs[i];
                BuildRoadsideStreetlamp(decoRoot.transform, $"LQD_LampW_{i}", new Vector3(-160.2f, 0f, z), 90f, pal);
                // Keep Petrolimex apron (Z in [-68, -44]) completely unobstructed on East side!
                if (z < -68f || z > -44f)
                {
                    BuildRoadsideStreetlamp(decoRoot.transform, $"LQD_LampE_{i}", new Vector3(-139.8f, 0f, z), -90f, pal);
                }
            }

            // Lush urban shade trees along Đường Lê Quang Đạo outer verges (skipping Petrolimex & Mễ Trì junction)
            float[] lqdTreeZs = { -36f, 10f, 46f, 76f };
            for (int i = 0; i < lqdTreeZs.Length; i++)
            {
                float z = lqdTreeZs[i];
                BuildStreetShadeTree(decoRoot.transform, $"LQD_TreeE_{i}", new Vector3(-136.5f, 0f, z), 1.08f, pal);
            }

            // 2. Warm Forecourt Streetlamps & Planters framing Nhà trọ Phú Đô 4F deep inside Ngõ 147 (-242, 0, -182)
            BuildRoadsideStreetlamp(decoRoot.transform, "PhuDo_ForecourtLamp_W", new Vector3(-249.4f, 0f, -172.6f), 90f, pal);
            BuildRoadsideStreetlamp(decoRoot.transform, "PhuDo_ForecourtLamp_E", new Vector3(-234.6f, 0f, -172.6f), -90f, pal);
            BuildPlanterBox("PhuDo_ForecourtPlanter_W", decoRoot.transform, new Vector3(-248.4f, 0.03f, -174.1f), Quaternion.identity, 2.0f, pal);
            BuildPlanterBox("PhuDo_ForecourtPlanter_E", decoRoot.transform, new Vector3(-235.6f, 0.03f, -174.1f), Quaternion.identity, 2.0f, pal);

            // 3. Tower 789 Forecourt, Phở 789 & Tạp Hóa 789 Architectural Streetlamps + Planters
            float[] hqvLampXs = { 91.5f, 107.2f, 125.0f, 146.0f, 161.5f, 178.0f };
            for (int i = 0; i < hqvLampXs.Length; i++)
            {
                BuildRoadsideStreetlamp(decoRoot.transform, $"Tower789_ForecourtLamp_{i}", new Vector3(hqvLampXs[i], 0f, 354.6f), 0f, pal);
            }

            BuildPlanterBox("Pho789_OuterPlanter_W", decoRoot.transform, new Vector3(92.4f, 0.03f, 352.6f), Quaternion.identity, 2.0f, pal);
            BuildPlanterBox("Shop789_OuterPlanter_E", decoRoot.transform, new Vector3(176.2f, 0.03f, 352.6f), Quaternion.identity, 2.0f, pal);
            BuildStreetShadeTree(decoRoot.transform, "GasStation_TreeN", new Vector3(-123.5f, 0f, -43.5f), 1.0f, pal);
            BuildStreetShadeTree(decoRoot.transform, "GasStation_TreeS", new Vector3(-123.5f, 0f, -68.5f), 1.0f, pal);
        }

        private static void BuildRoadsideStreetlamp(Transform parent, string name, Vector3 pos, float yawDeg, WorldPalette pal)
        {
            GameObject lamp = new GameObject(name);
            lamp.transform.SetParent(parent, false);
            lamp.transform.position = pos;
            lamp.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

            // Zero colliders so scooters never snag on curbs!
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "Base", lamp.transform, new Vector3(0f, 0.35f, 0f), Quaternion.identity, new Vector3(0.28f, 0.35f, 0.28f), pal.DarkSteel);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "Pole", lamp.transform, new Vector3(0f, 3.60f, 0f), Quaternion.identity, new Vector3(0.14f, 3.40f, 0.14f), pal.DarkSteel);
            CreateBox("Arm", lamp.transform, new Vector3(0f, 6.95f, 0.85f), Quaternion.Euler(-8f, 0f, 0f), new Vector3(0.10f, 0.10f, 1.80f), pal.DarkSteel, false);
            CreateBox("Housing", lamp.transform, new Vector3(0f, 7.12f, 1.68f), Quaternion.identity, new Vector3(0.32f, 0.10f, 0.62f), pal.ChromeMetal, false);
            CreateBox("WarmLampGlow", lamp.transform, new Vector3(0f, 7.05f, 1.68f), Quaternion.identity, new Vector3(0.26f, 0.06f, 0.50f), pal.BrassGlow, false);
        }

        private static void BuildStreetShadeTree(Transform parent, string name, Vector3 pos, float scale, WorldPalette pal)
        {
            GameObject tree = new GameObject(name);
            tree.transform.SetParent(parent, false);
            tree.transform.position = pos;
            tree.transform.localScale = Vector3.one * scale;

            CreateBox("TreeCurb", tree.transform, new Vector3(0f, 0.09f, 0f), Quaternion.identity, new Vector3(1.4f, 0.18f, 1.4f), pal.MedianCurb, false);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "Trunk", tree.transform, new Vector3(0f, 1.85f, 0f), Quaternion.identity, new Vector3(0.34f, 1.85f, 0.34f), pal.TreeTrunk);
            CreateDecorativePrimitive(PrimitiveType.Sphere, "CanopyA", tree.transform, new Vector3(0f, 4.15f, 0f), Quaternion.identity, new Vector3(2.85f, 2.35f, 2.85f), pal.FoliageA);
            CreateDecorativePrimitive(PrimitiveType.Sphere, "CanopyB", tree.transform, new Vector3(0.55f, 4.85f, -0.35f), Quaternion.identity, new Vector3(1.95f, 1.70f, 1.95f), pal.FoliageB);
            CreateDecorativePrimitive(PrimitiveType.Sphere, "CanopyC", tree.transform, new Vector3(-0.60f, 4.55f, 0.45f), Quaternion.identity, new Vector3(1.85f, 1.60f, 1.85f), pal.FoliageA);
        }

        // ------------------------------------------------------------------
        // 9. Linh Companion NPC
        // ------------------------------------------------------------------

        private static void BuildLinhCompanion(
            Transform parent,
            Transform homeKitchenPoint,
            Transform homeDiningPoint,
            Transform homeDoorPoint,
            Transform dinhThonWaitPoint)
        {
            GameObject linhGo = new GameObject("LinhCompanion");
            linhGo.transform.SetParent(parent, false);
            if (homeKitchenPoint != null)
            {
                linhGo.transform.SetPositionAndRotation(homeKitchenPoint.position, homeKitchenPoint.rotation);
            }

            LinhCompanionController linh = linhGo.AddComponent<LinhCompanionController>();
            linh.ConfigureAnchors(homeKitchenPoint, homeDiningPoint, homeDoorPoint, dinhThonWaitPoint);
            EditorUtility.SetDirty(linh);
        }

        // ------------------------------------------------------------------
        // 10. NetworkManager & 3 Co-op Spawn Points (Phú Đô)
        // ------------------------------------------------------------------

        private static void BuildNetworkManager(GameObject playerPrefab, NetworkPrefabsList prefabsList)
        {
            GameObject nmGo = new GameObject("NetworkManager");
            NetworkManager nm = nmGo.AddComponent<NetworkManager>();
            UnityTransport transport = nmGo.AddComponent<UnityTransport>();
            nmGo.AddComponent<CoopSessionManager>();
            CoopSpawnPoints spawnPointsComp = nmGo.AddComponent<CoopSpawnPoints>();

            // Slot 0 inside Ngõ 147 Phú Đô Floor 4 room (-242, 10.95, -182) facing Linh/Kitchen (-48 deg NW toward stove & panoramic window!)
            // Slots 1 & 2 outside Floor 1 at (-248, 0.1, -173) and (-236, 0.1, -173) beside the 3 parked Honda bikes
            Vector3[] positions =
            {
                new Vector3(-242f, 10.95f, -182f),
                new Vector3(-248f, 0.10f, -173f),
                new Vector3(-236f, 0.10f, -173f)
            };
            Quaternion[] rotations =
            {
                Quaternion.Euler(0f, -48f, 0f),
                Quaternion.identity,
                Quaternion.identity
            };

            Transform[] spawnTransforms = new Transform[positions.Length];
            for (int i = 0; i < positions.Length; i++)
            {
                GameObject sp = new GameObject($"SpawnPoint_{i}");
                sp.transform.SetParent(nmGo.transform, false);
                sp.transform.position = positions[i];
                sp.transform.rotation = rotations[i];
                spawnTransforms[i] = sp.transform;
            }

            SerializedObject spSo = new SerializedObject(spawnPointsComp);
            SerializedProperty spProp = spSo.FindProperty("spawnPoints");
            if (spProp != null)
            {
                spProp.arraySize = spawnTransforms.Length;
                for (int i = 0; i < spawnTransforms.Length; i++)
                {
                    spProp.GetArrayElementAtIndex(i).objectReferenceValue = spawnTransforms[i];
                }
            }
            spSo.ApplyModifiedPropertiesWithoutUndo();

            if (nm.NetworkConfig == null)
            {
                nm.NetworkConfig = new NetworkConfig();
            }

            nm.NetworkConfig.PlayerPrefab = playerPrefab;
            nm.NetworkConfig.NetworkTransport = transport;
            nm.NetworkConfig.TickRate = 30;
            nm.NetworkConfig.ConnectionApproval = true;
            nm.NetworkConfig.Prefabs.NetworkPrefabsLists.Clear();
            if (prefabsList != null)
            {
                nm.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(prefabsList);
            }

            EditorUtility.SetDirty(nm);
        }

        // ------------------------------------------------------------------
        // 11. GameSystems (with HanoiZoneTracker & Multi-Lane West Hanoi Traffic)
        // ------------------------------------------------------------------

        private static void BuildGameSystems()
        {
            GameObject systemsGo = new GameObject("GameSystems");
            systemsGo.AddComponent<GameInputBridge>();
            systemsGo.AddComponent<GameHudBuilder>();
            systemsGo.AddComponent<GoldmoonGameState>();
            systemsGo.AddComponent<HanoiZoneTracker>();
            systemsGo.AddComponent<HanoiWeatherAndDayNight>();
            systemsGo.AddComponent<HanoiTimeOfDayLighting>();
            systemsGo.AddComponent<GoldmoonLaptopUI>();
            systemsGo.AddComponent<SimulatorHudOverlay>();
            systemsGo.AddComponent<PhoneOverlayUI>();
            systemsGo.AddComponent<ShopAndServiceModalsUI>();
            systemsGo.AddComponent<LedPhotoCaptureController>();
            systemsGo.AddComponent<WorldWaypointBeacon>();

            HanoiPoliceController police = systemsGo.AddComponent<HanoiPoliceController>();
            police.ConfigureCheckpoints(new[]
            {
                new Vector3(0f, 0f, -15f),
                new Vector3(0f, 0f, 245f),
                new Vector3(0f, 0f, 365f)
            });
            EditorUtility.SetDirty(police);

            RushHourTrafficController traffic = systemsGo.AddComponent<RushHourTrafficController>();

            // Multi-lane West Hanoi corridor polylines:
            // - Northbound ground: Phạm Hùng (X=+10.5) -> Mai Dịch -> Phạm Văn Đồng -> Hoàng Quốc Việt Eastbound (Z=+360)
            // - Southbound ground: Hoàng Quốc Việt Westbound (Z=+370) -> Phạm Văn Đồng -> Mai Dịch -> Phạm Hùng (X=-10.5) -> Mễ Trì/Đình Thôn
            // - Overhead Vành Đai 3 expressway: centered X=0 at Y=9.55f (controller auto-runs two-way express sedans at X=+-2.65f!)
            // - Secondary avenues: Đường Lê Quang Đạo (X=-150) & Đường Mễ Trì / Phố Đình Thôn / Dương Đình Nghệ (Z=-15)
            Vector3[] northboundLane =
            {
                new Vector3(10.5f, 0f, -75f),
                new Vector3(10.5f, 0f, MeTriZ),
                new Vector3(10.5f, 0f, CafeFeederZ),
                new Vector3(10.5f, 0f, 118f),
                new Vector3(10.5f, 0f, MaiDichZ),
                new Vector3(10.5f, 0f, 360f),
                new Vector3(188f,  0f, 360f)
            };

            Vector3[] southboundLane =
            {
                new Vector3(188f,   0f, 370f),
                new Vector3(-10.5f, 0f, 370f),
                new Vector3(-10.5f, 0f, MaiDichZ),
                new Vector3(-10.5f, 0f, 118f),
                new Vector3(-10.5f, 0f, MeTriZ),
                new Vector3(-10.5f, 0f, -75f)
            };

            Vector3[] overheadViaductLane =
            {
                new Vector3(PhamHungX, 9.55f, -80f),
                new Vector3(PhamHungX, 9.55f, MeTriZ),
                new Vector3(PhamHungX, 9.55f, 118f),
                new Vector3(PhamHungX, 9.55f, MaiDichZ),
                new Vector3(PhamHungX, 9.55f, 405f)
            };

            Vector3[] leQuangDaoLane =
            {
                new Vector3(-150f, 0f, -54f),
                new Vector3(-150f, 0f, MeTriZ),
                new Vector3(-150f, 0f, 15f),
                new Vector3(-150f, 0f, 84f)
            };

            Vector3[] meTriDinhThonLane =
            {
                new Vector3(-142f, 0f, MeTriZ),
                new Vector3(-65f,  0f, MeTriZ),
                new Vector3(0f,    0f, MeTriZ),
                new Vector3(48f,   0f, MeTriZ),
                new Vector3(84f,   0f, MeTriZ)
            };

            traffic.ConfigureHanoiCorridor(northboundLane, southboundLane, overheadViaductLane);
            traffic.ConfigureSecondaryLanes(leQuangDaoLane, meTriDinhThonLane);
            EditorUtility.SetDirty(traffic);
        }

        // ------------------------------------------------------------------
        // 12. 3 Iconic Vietnamese Honda Bikes Parked Outside Ngõ 147 Floor 1 Facing +Z
        // ------------------------------------------------------------------

        private static void BuildSceneScooters(GameObject scooterPrefab)
        {
            GameObject scootersRoot = new GameObject("Scooters");

            (string name, Vector3 pos, BikeModelType modelType, Color color, string ownerLabel, string plate)[] specs =
            {
                ("Bike_Manh_Vision",   new Vector3(-244.5f, 0f, -170.5f), BikeModelType.HondaVision,   new Color(0.95f, 0.95f, 0.93f, 1f), "Honda Vision (Mạnh)",    "29-E2 789.01"),
                ("Bike_Long_AirBlade", new Vector3(-242.0f, 0f, -170.5f), BikeModelType.HondaAirBlade, new Color(0.14f, 0.15f, 0.17f, 1f), "Honda Air Blade (Long)", "29-E2 789.02"),
                ("Bike_Huy_Wave",      new Vector3(-239.5f, 0f, -170.5f), BikeModelType.HondaWave,     new Color(0.76f, 0.14f, 0.14f, 1f), "Honda Wave (Huy)",       "29-E2 789.03")
            };

            for (int i = 0; i < specs.Length; i++)
            {
                var spec = specs[i];
                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(scooterPrefab);
                instance.name = spec.name;
                instance.transform.SetParent(scootersRoot.transform, true);
                instance.transform.SetPositionAndRotation(spec.pos, Quaternion.identity);

                NetworkScooter scooter = instance.GetComponent<NetworkScooter>();
                if (scooter != null)
                {
                    scooter.ConfigureBikeModel(spec.modelType, spec.color, spec.ownerLabel, spec.plate);
                }

                PersistMaterialsOnHierarchy(instance, ScooterMaterialsDir);
            }
        }

        // ------------------------------------------------------------------
        // 13. Dramatic Fallback Main Camera
        // ------------------------------------------------------------------

        private static void BuildFallbackCamera()
        {
            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            Camera cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 58f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 900f;
            camGo.AddComponent<AudioListener>();
            UniversalAdditionalCameraData urpData = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpData.renderPostProcessing = true;

            // Atmospheric West Hanoi sunrise establishing vista behind the Opening Title Screen:
            // frames deep Ngõ 147 Phú Đô 4F apartment & winding tube-house alley in foreground,
            // Cổng Làng Phú Đô & Petrolimex in midground, Sân Mỹ Đình on left, and Landmark 72 / Tower 789 skyline on the horizon!
            camGo.transform.position = new Vector3(-262.0f, 32.0f, -206.0f);
            camGo.transform.LookAt(new Vector3(-145.0f, 12.0f, -55.0f));
        }

        // ------------------------------------------------------------------
        // World Material Palette (100% URP Lit, persisted as .mat assets)
        // ------------------------------------------------------------------

        private static WorldPalette CreateWorldPalette()
        {
            return new WorldPalette
            {
                GroundPlaza = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/GroundSandstone.mat", new Color(0.72f, 0.69f, 0.63f, 1f), 0.0f, 0.16f),
                GrassLawn = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/ParkGrass.mat", new Color(0.46f, 0.68f, 0.42f, 1f), 0.0f, 0.14f),
                RoadAsphalt = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/RoadAsphalt.mat", new Color(0.20f, 0.22f, 0.26f, 1f), 0.02f, 0.22f),
                LaneDashWhite = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/LaneDashWhite.mat", new Color(0.95f, 0.96f, 0.98f, 1f), 0.0f, 0.28f),
                SidewalkStone = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/SidewalkStone.mat", new Color(0.80f, 0.77f, 0.72f, 1f), 0.0f, 0.24f),
                MedianCurb = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/MedianCurb.mat", new Color(0.74f, 0.74f, 0.72f, 1f), 0.0f, 0.20f),
                MarbleFloor = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/LobbyMarble.mat", new Color(0.92f, 0.91f, 0.88f, 1f), 0.04f, 0.68f),
                WoodFloorWarm = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/WoodFloorWarm.mat", new Color(0.74f, 0.56f, 0.39f, 1f), 0.0f, 0.38f),
                WoodOak = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/WoodOak.mat", new Color(0.64f, 0.45f, 0.29f, 1f), 0.0f, 0.35f),
                WoodDark = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/WoodDark.mat", new Color(0.30f, 0.21f, 0.15f, 1f), 0.02f, 0.30f),
                WallCream = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/WallCream.mat", new Color(0.95f, 0.92f, 0.86f, 1f), 0.0f, 0.22f),
                WallPlasterWarm = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/WallPlasterWarm.mat", new Color(0.93f, 0.84f, 0.74f, 1f), 0.0f, 0.22f),
                WallOfficeLight = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/WallOfficeLight.mat", new Color(0.91f, 0.93f, 0.96f, 1f), 0.02f, 0.32f),
                WallGoldmoonNavy = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/GoldmoonNavy.mat", new Color(0.09f, 0.14f, 0.24f, 1f), 0.12f, 0.44f),
                GoldAccent = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/GoldAccent.mat", new Color(0.92f, 0.72f, 0.24f, 1f), 0.75f, 0.78f),
                GoldGlow = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/GoldGlow.mat", new Color(1.0f, 0.82f, 0.32f, 1f), 0.2f, 0.75f, new Color(1.0f, 0.78f, 0.22f, 1f) * 1.9f),
                RoofTerracotta = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/RoofTerracotta.mat", new Color(0.84f, 0.45f, 0.34f, 1f), 0.0f, 0.25f),
                DarkSteel = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/DarkSteel.mat", new Color(0.18f, 0.21f, 0.26f, 1f), 0.45f, 0.55f),
                ChromeMetal = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/ChromeMetal.mat", new Color(0.80f, 0.84f, 0.88f, 1f), 0.85f, 0.82f),
                GlassClear = CreateOrUpdateTransparentLitMaterial(WorldMaterialsDir + "/GlassClear.mat", new Color(0.72f, 0.88f, 0.96f, 0.24f), 0.92f),
                GlassTintBlue = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/GlassTintBlue.mat", new Color(0.28f, 0.46f, 0.62f, 1f), 0.24f, 0.86f),
                FabricCream = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/FabricCream.mat", new Color(0.96f, 0.94f, 0.90f, 1f), 0.0f, 0.18f),
                FabricCoral = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/FabricCoral.mat", new Color(0.90f, 0.52f, 0.44f, 1f), 0.0f, 0.22f),
                FabricMint = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/FabricMint.mat", new Color(0.58f, 0.80f, 0.72f, 1f), 0.0f, 0.26f),
                FabricSky = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/FabricSky.mat", new Color(0.62f, 0.78f, 0.90f, 1f), 0.0f, 0.28f),
                FabricOchre = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/FabricOchre.mat", new Color(0.92f, 0.78f, 0.52f, 1f), 0.0f, 0.26f),
                TileBath = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/TileBath.mat", new Color(0.70f, 0.82f, 0.86f, 1f), 0.04f, 0.48f),
                StoveDark = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/StoveDark.mat", new Color(0.11f, 0.12f, 0.15f, 1f), 0.20f, 0.75f),
                SausageBrown = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/SausageBrown.mat", new Color(0.72f, 0.30f, 0.18f, 1f), 0.0f, 0.45f),
                ScannerGlow = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/ScannerGlow.mat", new Color(0.16f, 0.90f, 0.78f, 1f), 0.1f, 0.80f, new Color(0.14f, 0.92f, 0.82f, 1f) * 2.2f),
                LaptopScreenGlow = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/LaptopScreenGlow.mat", new Color(0.18f, 0.55f, 0.92f, 1f), 0.1f, 0.85f, new Color(0.24f, 0.62f, 0.98f, 1f) * 1.6f),
                TreeTrunk = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/TreeTrunk.mat", new Color(0.45f, 0.33f, 0.24f, 1f), 0.0f, 0.14f),
                FoliageA = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/TreeFoliageA.mat", new Color(0.40f, 0.66f, 0.46f, 1f), 0.0f, 0.20f),
                FoliageB = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/TreeFoliageB.mat", new Color(0.52f, 0.74f, 0.50f, 1f), 0.0f, 0.22f),
                NpcSkin = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/NpcSkin.mat", new Color(0.95f, 0.80f, 0.70f, 1f), 0.0f, 0.20f),
                NpcHair = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/NpcHair.mat", new Color(0.14f, 0.12f, 0.11f, 1f), 0.0f, 0.30f),
                NpcBlazerNavy = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/NpcBlazerNavy.mat", new Color(0.14f, 0.22f, 0.36f, 1f), 0.04f, 0.26f),
                NpcUniformCoral = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/NpcUniformCoral.mat", new Color(0.84f, 0.36f, 0.36f, 1f), 0.02f, 0.26f),
                LedFrameDark = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/LedFrameDark.mat", new Color(0.10f, 0.13f, 0.18f, 1f), 0.40f, 0.52f),
                LedScreenBaseGold = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/LedScreenGold.mat", new Color(1.0f, 0.86f, 0.45f, 1f), 0.05f, 0.75f, new Color(1.0f, 0.76f, 0.18f, 1f) * 1.9f),
                LedScreenBaseCyan = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/LedScreenCyan.mat", new Color(0.45f, 0.88f, 1.0f, 1f), 0.05f, 0.75f, new Color(0.16f, 0.78f, 0.98f, 1f) * 1.9f),
                LedScreenBaseCrimson = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/LedScreenCrimson.mat", new Color(1.0f, 0.55f, 0.58f, 1f), 0.05f, 0.75f, new Color(0.95f, 0.28f, 0.34f, 1f) * 1.9f),
                LedScreenBaseEmerald = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/LedScreenEmerald.mat", new Color(0.55f, 0.95f, 0.78f, 1f), 0.05f, 0.75f, new Color(0.24f, 0.90f, 0.62f, 1f) * 1.9f),
                WoodSlatWarm = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/WoodSlatWarm.mat", new Color(0.56f, 0.37f, 0.22f, 1f), 0.0f, 0.36f),
                CeramicWhite = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/CeramicWhite.mat", new Color(0.96f, 0.96f, 0.95f, 1f), 0.02f, 0.78f),
                WaterBottleBlue = CreateOrUpdateTransparentLitMaterial(WorldMaterialsDir + "/WaterBottleBlue.mat", new Color(0.38f, 0.78f, 0.96f, 0.56f), 0.90f),
                WaterHotRed = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/WaterHotRed.mat", new Color(0.86f, 0.24f, 0.22f, 1f), 0.04f, 0.56f),
                WaterColdBlue = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/WaterColdBlue.mat", new Color(0.18f, 0.60f, 0.92f, 1f), 0.04f, 0.56f),
                BacksplashTile = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/BacksplashTile.mat", new Color(0.88f, 0.93f, 0.91f, 1f), 0.02f, 0.66f),
                FridgeSilver = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/FridgeSilver.mat", new Color(0.78f, 0.81f, 0.84f, 1f), 0.64f, 0.72f),
                CurtainSheer = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/CurtainSheer.mat", new Color(0.96f, 0.92f, 0.84f, 1f), 0.0f, 0.14f),
                ArtCanvasGold = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/ArtCanvasGold.mat", new Color(0.88f, 0.64f, 0.34f, 1f), 0.0f, 0.20f),
                ArtCanvasTeal = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/ArtCanvasTeal.mat", new Color(0.28f, 0.58f, 0.56f, 1f), 0.0f, 0.22f),
                RugWarm = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/RugWarm.mat", new Color(0.82f, 0.72f, 0.58f, 1f), 0.0f, 0.12f),
                BrassGlow = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/BrassGlow.mat", new Color(1.0f, 0.92f, 0.68f, 1f), 0.10f, 0.68f, new Color(1.0f, 0.84f, 0.48f, 1f) * 1.85f),
                CeilingPanelGlow = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/CeilingPanelGlow.mat", new Color(0.96f, 0.98f, 1.0f, 1f), 0.02f, 0.60f, new Color(0.92f, 0.96f, 1.0f, 1f) * 1.45f),
                CoffeeDark = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/CoffeeDark.mat", new Color(0.16f, 0.11f, 0.08f, 1f), 0.0f, 0.36f),
                MirrorGlass = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/MirrorGlass.mat", new Color(0.76f, 0.86f, 0.92f, 1f), 0.90f, 0.96f),
                ScreenDoohShowcase = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/ScreenDoohShowcase.mat", new Color(0.22f, 0.72f, 0.96f, 1f), 0.08f, 0.84f, new Color(0.18f, 0.72f, 0.98f, 1f) * 1.65f),
                PetrolimexBlue = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/PetrolimexBlue.mat", new Color(0.06f, 0.30f, 0.66f, 1f), 0.14f, 0.54f),
                PetrolimexOrange = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/PetrolimexOrange.mat", new Color(0.95f, 0.42f, 0.10f, 1f), 0.08f, 0.56f),
                HazardYellow = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/HazardYellow.mat", new Color(0.96f, 0.78f, 0.12f, 1f), 0.04f, 0.34f),
                PhoRed = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/PhoRed.mat", new Color(0.66f, 0.11f, 0.11f, 1f), 0.06f, 0.40f),
                ShopAmber = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/ShopAmber.mat", new Color(0.96f, 0.62f, 0.08f, 1f), 0.06f, 0.48f),
                GarageConcrete = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/GarageConcrete.mat", new Color(0.36f, 0.39f, 0.43f, 1f), 0.02f, 0.22f),
                GarageFloorDark = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/GarageFloorDark.mat", new Color(0.22f, 0.25f, 0.28f, 1f), 0.04f, 0.36f),
                PhoBrothGold = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/PhoBrothGold.mat", new Color(0.84f, 0.60f, 0.20f, 1f), 0.06f, 0.84f),
                SteamWhite = CreateOrUpdateTransparentLitMaterial(WorldMaterialsDir + "/SteamWhite.mat", new Color(0.98f, 0.99f, 1.0f, 0.34f), 0.10f),
                AcUnitWhite = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/AcUnitWhite.mat", new Color(0.91f, 0.92f, 0.94f, 1f), 0.10f, 0.42f),
                PetrolimexOrangeGlow = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/PetrolimexOrangeGlow.mat", new Color(0.98f, 0.48f, 0.12f, 1f), 0.06f, 0.62f, new Color(1.0f, 0.42f, 0.08f, 1f) * 1.45f),
                PhoLanternGlow = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/PhoLanternGlow.mat", new Color(0.94f, 0.24f, 0.14f, 1f), 0.04f, 0.45f, new Color(1.0f, 0.36f, 0.12f, 1f) * 1.65f),
                GymRubberFloor = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/GymRubberFloor.mat", new Color(0.15f, 0.18f, 0.22f, 1f), 0.02f, 0.24f),
                GymMatHeavy = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/GymMatHeavy.mat", new Color(0.09f, 0.10f, 0.13f, 1f), 0.02f, 0.18f),
                GymWallSlate = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/GymWallSlate.mat", new Color(0.89f, 0.92f, 0.95f, 1f), 0.02f, 0.30f),
                GymFacadeDark = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/GymFacadeDark.mat", new Color(0.11f, 0.14f, 0.19f, 1f), 0.38f, 0.56f),
                GymAccentLime = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/GymAccentLime.mat", new Color(0.56f, 0.96f, 0.22f, 1f), 0.08f, 0.72f, new Color(0.54f, 0.96f, 0.18f, 1f) * 1.55f),
                GymAccentCyan = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/GymAccentCyan.mat", new Color(0.14f, 0.86f, 0.96f, 1f), 0.08f, 0.76f, new Color(0.14f, 0.88f, 0.98f, 1f) * 1.50f),
                GymTealStripe = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/GymTealStripe.mat", new Color(0.07f, 0.44f, 0.48f, 1f), 0.06f, 0.42f),
                GymBenchRed = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/GymBenchRed.mat", new Color(0.76f, 0.13f, 0.16f, 1f), 0.04f, 0.48f),
                GymFoamBlue = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/GymFoamBlue.mat", new Color(0.12f, 0.36f, 0.68f, 1f), 0.0f, 0.22f)
            };
        }

        // ------------------------------------------------------------------
        // Scene Object & Material Helpers
        // ------------------------------------------------------------------

        private static InteractableStation ConfigureStation(
            GameObject target,
            StationType type,
            string title,
            float radius,
            bool allowRiding,
            LedScreenId screenId = LedScreenId.VincomOceanParkOutdoor,
            Transform photoTarget = null,
            Transform arrivalAnchor = null)
        {
            InteractableStation station = target.GetComponent<InteractableStation>();
            if (station == null)
            {
                station = target.AddComponent<InteractableStation>();
            }

            station.Configure(type, title, radius, allowRiding, screenId, photoTarget, arrivalAnchor);
            EditorUtility.SetDirty(station);
            return station;
        }

        private static Transform CreateAnchor(string name, Transform parent, Vector3 localPos, Quaternion localRot)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            return go.transform;
        }

        private static void CreatePointLight(string name, Transform parent, Vector3 localPos, Color color, float intensity, float range)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
        }

        private static void CreateSimpleChair(string name, Transform parent, Vector3 localPos, Quaternion localRot, Material frameMat, Material cushionMat)
        {
            GameObject chair = new GameObject(name);
            chair.transform.SetParent(parent, false);
            chair.transform.localPosition = localPos;
            chair.transform.localRotation = localRot;

            CreateBox("Seat", chair.transform, new Vector3(0f, 0.45f, 0f), Quaternion.identity, new Vector3(0.48f, 0.07f, 0.48f), cushionMat, false);
            CreateBox("Backrest", chair.transform, new Vector3(0f, 0.76f, -0.21f), Quaternion.identity, new Vector3(0.46f, 0.56f, 0.07f), cushionMat, false);
            CreateBox("BaseLeg", chair.transform, new Vector3(0f, 0.22f, 0f), Quaternion.identity, new Vector3(0.10f, 0.44f, 0.10f), frameMat, false);
            CreateBox("BaseFoot", chair.transform, new Vector3(0f, 0.03f, 0f), Quaternion.identity, new Vector3(0.44f, 0.05f, 0.44f), frameMat, false);
        }

        private static void BuildStylizedNpc(
            string name,
            Transform parent,
            Vector3 localPos,
            Quaternion localRot,
            CharacterVisualPreset preset,
            Color? primaryAccent = null,
            bool isSeated = false)
        {
            GameObject npc = new GameObject(name);
            npc.transform.SetParent(parent, false);
            npc.transform.localPosition = localPos;
            npc.transform.localRotation = localRot;

            StylizedCharacterRig rig = StylizedCharacterBuilder.BuildCharacter(npc.transform, preset, primaryAccent, isSeated);
            // StylizedCharacterRig is declared inside StylizedCharacterBuilder.cs (class name != file name),
            // so Unity logs a missing-script warning if serialized into a saved scene. Stripping the component
            // in Edit Mode preserves 100% of the posed character hierarchy, meshes, and persisted materials cleanly.
            if (rig != null)
            {
                Object.DestroyImmediate(rig);
            }
        }

        private static void BuildPottedPlant(Transform parent, string name, Vector3 localPos, WorldPalette pal)
        {
            GameObject plant = new GameObject(name);
            plant.transform.SetParent(parent, false);
            plant.transform.localPosition = localPos;

            CreateDecorativePrimitive(PrimitiveType.Cylinder, "Pot", plant.transform, new Vector3(0f, 0.28f, 0f), Quaternion.identity, new Vector3(0.46f, 0.28f, 0.46f), pal.WallCream);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "Stem", plant.transform, new Vector3(0f, 0.72f, 0f), Quaternion.identity, new Vector3(0.08f, 0.35f, 0.08f), pal.TreeTrunk);
            CreateDecorativePrimitive(PrimitiveType.Sphere, "LeavesA", plant.transform, new Vector3(0f, 1.15f, 0f), Quaternion.identity, new Vector3(0.75f, 0.65f, 0.75f), pal.FoliageA);
            CreateDecorativePrimitive(PrimitiveType.Sphere, "LeavesB", plant.transform, new Vector3(0.12f, 1.45f, -0.08f), Quaternion.identity, new Vector3(0.50f, 0.45f, 0.50f), pal.FoliageB);
        }

        private static void BuildWaterDispenser(
            string name,
            Transform parent,
            Vector3 localPos,
            Quaternion localRot,
            string stationTitle,
            float radius,
            WorldPalette pal)
        {
            GameObject dispenser = new GameObject(name);
            dispenser.transform.SetParent(parent, false);
            dispenser.transform.localPosition = localPos;
            dispenser.transform.localRotation = localRot;

            // Standing ceramic white water cooler cabinet + translucent blue 19L bottle + hot/cold taps + cup stack
            CreateBox("DispenserBody", dispenser.transform, new Vector3(0f, 0.52f, 0f), Quaternion.identity, new Vector3(0.42f, 1.04f, 0.40f), pal.CeramicWhite, true);
            CreateBox("DispenserRecess", dispenser.transform, new Vector3(0f, 0.76f, 0.18f), Quaternion.identity, new Vector3(0.32f, 0.28f, 0.08f), pal.DarkSteel, false);
            CreateBox("DispenserDripTray", dispenser.transform, new Vector3(0f, 0.62f, 0.21f), Quaternion.identity, new Vector3(0.32f, 0.03f, 0.14f), pal.ChromeMetal, false);
            CreateBox("TapHotRed", dispenser.transform, new Vector3(-0.07f, 0.85f, 0.22f), Quaternion.identity, new Vector3(0.05f, 0.07f, 0.05f), pal.WaterHotRed, false);
            CreateBox("TapColdBlue", dispenser.transform, new Vector3( 0.07f, 0.85f, 0.22f), Quaternion.identity, new Vector3(0.05f, 0.07f, 0.05f), pal.WaterColdBlue, false);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "BottleCollar", dispenser.transform, new Vector3(0f, 1.08f, 0f), Quaternion.identity, new Vector3(0.24f, 0.04f, 0.24f), pal.ChromeMetal);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "WaterJug19L", dispenser.transform, new Vector3(0f, 1.34f, 0f), Quaternion.identity, new Vector3(0.30f, 0.24f, 0.30f), pal.WaterBottleBlue);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "PaperCupStack", dispenser.transform, new Vector3(0.26f, 0.82f, 0.04f), Quaternion.identity, new Vector3(0.08f, 0.16f, 0.08f), pal.CeramicWhite);

            ConfigureStation(dispenser, StationType.WaterDispenser, stationTitle, radius, false);
        }

        private static void BuildFramedPainting(
            string name,
            Transform parent,
            Vector3 localPos,
            Quaternion localRot,
            float width,
            float height,
            Material canvasMat,
            Material accentMat,
            WorldPalette pal)
        {
            GameObject art = new GameObject(name);
            art.transform.SetParent(parent, false);
            art.transform.localPosition = localPos;
            art.transform.localRotation = localRot;

            CreateBox("FrameOuter", art.transform, Vector3.zero, Quaternion.identity, new Vector3(width + 0.10f, height + 0.10f, 0.04f), pal.WoodDark, false);
            CreateBox("CanvasBase", art.transform, new Vector3(0f, 0f, 0.022f), Quaternion.identity, new Vector3(width, height, 0.015f), canvasMat, false);
            CreateBox("CanvasHorizon", art.transform, new Vector3(0f, -height * 0.22f, 0.032f), Quaternion.identity, new Vector3(width * 0.92f, height * 0.34f, 0.01f), pal.WallGoldmoonNavy, false);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "CanvasSun", art.transform, new Vector3(width * 0.20f, height * 0.16f, 0.034f), Quaternion.Euler(90f, 0f, 0f), new Vector3(height * 0.26f, 0.01f, height * 0.26f), accentMat);
        }

        private static void BuildWindowWithCurtains(
            string name,
            Transform parent,
            Vector3 localPos,
            Quaternion localRot,
            float width,
            float height,
            WorldPalette pal)
        {
            GameObject win = new GameObject(name);
            win.transform.SetParent(parent, false);
            win.transform.localPosition = localPos;
            win.transform.localRotation = localRot;

            // Bright daylight window pane + wooden casing + curtain rod + soft flanking curtains
            CreateBox("WindowFrame", win.transform, Vector3.zero, Quaternion.identity, new Vector3(width + 0.14f, height + 0.14f, 0.08f), pal.WoodOak, false);
            CreateBox("WindowPaneGlow", win.transform, new Vector3(0f, 0f, 0.02f), Quaternion.identity, new Vector3(width, height, 0.04f), pal.CeilingPanelGlow, false);
            CreateBox("WindowMullionV", win.transform, new Vector3(0f, 0f, 0.048f), Quaternion.identity, new Vector3(0.05f, height, 0.04f), pal.WoodOak, false);
            CreateBox("WindowMullionH", win.transform, new Vector3(0f, 0f, 0.048f), Quaternion.identity, new Vector3(width, 0.05f, 0.04f), pal.WoodOak, false);
            CreateBox("CurtainRod", win.transform, new Vector3(0f, height * 0.5f + 0.16f, 0.14f), Quaternion.identity, new Vector3(width + 0.68f, 0.035f, 0.035f), pal.DarkSteel, false);
            CreateBox("Curtain_Left", win.transform, new Vector3(-(width * 0.5f + 0.12f), -0.08f, 0.12f), Quaternion.identity, new Vector3(0.36f, height + 0.44f, 0.08f), pal.CurtainSheer, false);
            CreateBox("Curtain_Right", win.transform, new Vector3( (width * 0.5f + 0.12f), -0.08f, 0.12f), Quaternion.identity, new Vector3(0.36f, height + 0.44f, 0.08f), pal.CurtainSheer, false);
        }

        private static void BuildPendantLamp(string name, Transform parent, Vector3 ceilingPos, float dropLength, WorldPalette pal)
        {
            GameObject lamp = new GameObject(name);
            lamp.transform.SetParent(parent, false);
            lamp.transform.localPosition = ceilingPos;

            CreateDecorativePrimitive(PrimitiveType.Cylinder, "Cord", lamp.transform, new Vector3(0f, -dropLength * 0.5f, 0f), Quaternion.identity, new Vector3(0.02f, dropLength * 0.5f, 0.02f), pal.DarkSteel);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "Shade", lamp.transform, new Vector3(0f, -dropLength, 0f), Quaternion.identity, new Vector3(0.32f, 0.12f, 0.32f), pal.DarkSteel);
            CreateDecorativePrimitive(PrimitiveType.Sphere, "WarmBulb", lamp.transform, new Vector3(0f, -dropLength - 0.08f, 0f), Quaternion.identity, new Vector3(0.18f, 0.16f, 0.18f), pal.BrassGlow);
        }

        private static void BuildPlanterBox(string name, Transform parent, Vector3 localPos, Quaternion localRot, float length, WorldPalette pal)
        {
            GameObject box = new GameObject(name);
            box.transform.SetParent(parent, false);
            box.transform.localPosition = localPos;
            box.transform.localRotation = localRot;

            CreateBox("PlanterBody", box.transform, new Vector3(0f, 0.26f, 0f), Quaternion.identity, new Vector3(length, 0.52f, 0.54f), pal.WoodSlatWarm, false);
            CreateBox("PlanterTrim", box.transform, new Vector3(0f, 0.53f, 0f), Quaternion.identity, new Vector3(length + 0.06f, 0.05f, 0.60f), pal.WoodDark, false);
            int bushCount = Mathf.Max(2, Mathf.RoundToInt(length / 0.65f));
            for (int i = 0; i < bushCount; i++)
            {
                float t = bushCount == 1 ? 0f : (i / (float)(bushCount - 1)) - 0.5f;
                float bx = t * (length - 0.45f);
                CreateDecorativePrimitive(PrimitiveType.Sphere, $"PlanterBush_{i}", box.transform, new Vector3(bx, 0.72f + (i % 2) * 0.06f, 0f), Quaternion.identity, new Vector3(0.54f, 0.48f, 0.48f), i % 2 == 0 ? pal.FoliageA : pal.FoliageB);
            }
        }

        private static void BuildSidewalkBench(string name, Transform parent, Vector3 localPos, Quaternion localRot, WorldPalette pal)
        {
            GameObject bench = new GameObject(name);
            bench.transform.SetParent(parent, false);
            bench.transform.localPosition = localPos;
            bench.transform.localRotation = localRot;

            CreateBox("BenchSeat", bench.transform, new Vector3(0f, 0.46f, 0f), Quaternion.identity, new Vector3(1.85f, 0.08f, 0.52f), pal.WoodSlatWarm, false);
            CreateBox("BenchBack", bench.transform, new Vector3(0f, 0.80f, -0.22f), Quaternion.Euler(-10f, 0f, 0f), new Vector3(1.85f, 0.34f, 0.07f), pal.WoodSlatWarm, false);
            CreateBox("BenchLeg_L", bench.transform, new Vector3(-0.76f, 0.24f, 0f), Quaternion.identity, new Vector3(0.08f, 0.48f, 0.46f), pal.DarkSteel, false);
            CreateBox("BenchLeg_R", bench.transform, new Vector3( 0.76f, 0.24f, 0f), Quaternion.identity, new Vector3(0.08f, 0.48f, 0.46f), pal.DarkSteel, false);
        }

        private static void CreateWorldSignText(
            string name,
            Transform parent,
            Vector3 localPos,
            Vector3 outwardNormalLocal,
            string content,
            float widthMeters,
            float heightMeters,
            int fontSize,
            Color textColor)
        {
            const float metersPerUnit = 0.005f;
            GameObject canvasGo = new GameObject(name, typeof(RectTransform), typeof(Canvas));
            canvasGo.transform.SetParent(parent, false);
            canvasGo.transform.localPosition = localPos;
            // World-Space uGUI faces along -Z locally (viewer looks along +Z into the text), so +Z points opposite outwardNormalLocal!
            Vector3 lookIntoWall = outwardNormalLocal.sqrMagnitude > 0.0001f ? -outwardNormalLocal.normalized : Vector3.forward;
            canvasGo.transform.localRotation = Quaternion.LookRotation(lookIntoWall, Vector3.up);
            canvasGo.transform.localScale = Vector3.one * metersPerUnit;

            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;

            RectTransform rt = canvasGo.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(widthMeters / metersPerUnit, heightMeters / metersPerUnit);

            GameObject textGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
            textGo.transform.SetParent(canvasGo.transform, false);
            RectTransform trt = textGo.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;

            Text text = textGo.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.text = content;
            text.fontSize = fontSize;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = textColor;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
        }

        private static void PersistMaterialsOnHierarchy(GameObject root, string folderPath)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            Dictionary<Material, Material> persistedMap = new Dictionary<Material, Material>();

            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer rend = renderers[i];
                if (rend == null) continue;

                Material[] mats = rend.sharedMaterials;
                bool changed = false;

                for (int m = 0; m < mats.Length; m++)
                {
                    Material mat = mats[m];
                    if (mat == null || !string.IsNullOrEmpty(AssetDatabase.GetAssetPath(mat)))
                    {
                        continue;
                    }

                    if (!persistedMap.TryGetValue(mat, out Material savedMat))
                    {
                        string safeName = string.IsNullOrWhiteSpace(mat.name) ? $"Material_{i}_{m}" : mat.name.Replace(" (Instance)", "").Trim();
                        string assetPath = $"{folderPath}/{safeName}.mat";
                        Material existing = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
                        if (existing != null)
                        {
                            existing.shader = mat.shader;
                            existing.CopyPropertiesFromMaterial(mat);
                            EditorUtility.SetDirty(existing);
                            savedMat = existing;
                        }
                        else
                        {
                            Material clone = new Material(mat) { name = safeName };
                            AssetDatabase.CreateAsset(clone, assetPath);
                            savedMat = clone;
                        }

                        persistedMap[mat] = savedMat;
                    }

                    mats[m] = savedMat;
                    changed = true;
                }

                if (changed)
                {
                    rend.sharedMaterials = mats;
                }
            }

            AssetDatabase.SaveAssets();
        }

        private static Material CreateOrUpdateLitMaterial(string assetPath, Color color, float metallic, float smoothness, Color? emission = null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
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

            if (mat.HasProperty(BaseColorProp)) mat.SetColor(BaseColorProp, color);
            if (mat.HasProperty(ColorProp)) mat.SetColor(ColorProp, color);
            if (mat.HasProperty(MetallicProp)) mat.SetFloat(MetallicProp, metallic);
            if (mat.HasProperty(SmoothnessProp)) mat.SetFloat(SmoothnessProp, smoothness);
            if (mat.HasProperty(GlossinessProp)) mat.SetFloat(GlossinessProp, smoothness);

            if (emission.HasValue && mat.HasProperty(EmissionColorProp))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor(EmissionColorProp, emission.Value);
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateOrUpdateTransparentLitMaterial(string assetPath, Color rgba, float smoothness)
        {
            Material mat = CreateOrUpdateLitMaterial(assetPath, rgba, 0.08f, smoothness);
            if (mat.HasProperty(SurfaceProp)) mat.SetFloat(SurfaceProp, 1f);
            if (mat.HasProperty(BlendProp)) mat.SetFloat(BlendProp, 0f);
            if (mat.HasProperty(SrcBlendProp)) mat.SetFloat(SrcBlendProp, (float)BlendMode.SrcAlpha);
            if (mat.HasProperty(DstBlendProp)) mat.SetFloat(DstBlendProp, (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty(ZWriteProp)) mat.SetFloat(ZWriteProp, 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static GameObject CreateBox(string name, Transform parent, Vector3 localPos, Quaternion localRot, Vector3 scale, Material mat, bool keepCollider)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;

            if (!keepCollider)
            {
                Collider col = go.GetComponent<Collider>();
                if (col != null)
                {
                    Object.DestroyImmediate(col);
                }
            }

            return go;
        }

        private static GameObject CreateDecorativePrimitive(PrimitiveType type, string name, Transform parent, Vector3 localPos, Quaternion localRot, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;

            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                Object.DestroyImmediate(col);
            }

            return go;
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

        private static void EnsureSceneInBuildSettings(string scenePath)
        {
            List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            bool found = false;
            for (int i = 0; i < scenes.Count; i++)
            {
                if (scenes[i].path == scenePath)
                {
                    scenes[i].enabled = true;
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                scenes.Insert(0, new EditorBuildSettingsScene(scenePath, true));
            }

            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
