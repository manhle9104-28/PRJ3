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
        private static readonly Vector3 PhuDoHomePos = new Vector3(-150f, 0f, -135f);
        private static readonly Vector3 MyDinhStadiumPos = new Vector3(-215f, 0f, 15f);
        private static readonly Vector3 DinhThonWorkplacePos = new Vector3(-65f, 0f, -2f);
        private static readonly Vector3 Landmark72Pos = new Vector3(48f, 0f, -34f);
        private static readonly Vector3 MyDinhBusPos = new Vector3(-42f, 0f, 118f);
        private static readonly Vector3 ClientCafePos = new Vector3(62f, 0f, 78f);
        private static readonly Vector3 Tower789Pos = new Vector3(135f, 0f, 332f);
        private static readonly Vector3 Floor18OfficePos = new Vector3(330f, 64f, 332f);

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

            // 1. 840x840 West Hanoi Ground & Road Network (zero z-fighting elevation layers)
            BuildGroundAndRoads(worldRoot.transform, pal);

            // 2. Authentic West Hanoi Landmarks, Viaduct, Streetscape & Blue Highway/Street Signs
            BuildWestHanoiLandmarksAndSigns(worldRoot.transform);

            // 3. Zone 1 — Làng Phú Đô Home Apartment & Linh Anchor Points
            BuildHomeApartment(worldRoot.transform, pal, out Transform homeKitchenPt, out Transform homeDiningPt, out Transform homeDoorPt);

            // 4. Zone 3 — Phố Đình Thôn Workplace & Curbside Drop-off Bay
            BuildDinhThonWorkplace(worldRoot.transform, pal, out Transform dinhThonWaitPt);

            // 5. Zone 5 — Cao ốc 789 (147 Hoàng Quốc Việt) + Walk-in Sảnh Lễ Tân Tầng 1
            BuildTower789AndGroundLobby(worldRoot.transform, pal, out Transform groundLobbySpawn);

            // 6. Goldmoon Media Floor 18 Panoramic Glass Office at (+330, 64, +332)
            BuildFloor18GoldmoonOffice(worldRoot.transform, pal, out Transform floor18LobbySpawn);

            // 7. Zone 6 — Quán Café Gặp Khách Hàng on Dương Đình Nghệ feeder (+62, 0, +78)
            BuildClientMeetingCafe(worldRoot.transform, pal);

            // 8. Zone 7 — 4 Glowing Goldmoon DOOH LED Billboards across West Hanoi
            BuildFourLedBillboards(worldRoot.transform, pal);

            // 9. Linh Companion NPC wired to all 4 daily anchors
            BuildLinhCompanion(worldRoot.transform, homeKitchenPt, homeDiningPt, homeDoorPt, dinhThonWaitPt);

            // 10. NetworkManager, CoopSessionManager, CoopSpawnPoints (slot 0 inside Phú Đô Home, slots 1-2 outside)
            BuildNetworkManager(playerPrefab, prefabsList);

            // 11. GameSystems (+ HanoiZoneTracker + multi-lane RushHourTrafficController corridor)
            BuildGameSystems();

            // 12. 3 Tinted Minimalist Scooters parked outside Phú Đô Home facing +Z
            BuildSceneScooters(scooterPrefab);

            // 13. Dramatic Fallback Main Camera framing Phú Đô Home, 3 Scooters, Village Gate & Mỹ Đình skyline
            BuildFallbackCamera();

            // Register Floor 18 anchors immediately (InteractableStation.OnEnable also registers at runtime)
            Floor18TeleportRegistry.RegisterAnchors(groundLobbySpawn, floor18LobbySpawn);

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
                ? $"Built West Hanoi Goldmoon Simulator World in {ScenePath} | Stations: {stationCount} | Scooters: {scooterCount} | Home: (-150,0,-135) | Stadium: (-215,0,15) | Landmark72: (48,0,-34) | Tower789: (135,0,332) | Floor18: (330,64,332)."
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
                cc.height = 1.75f;
                cc.radius = 0.34f;
                cc.center = new Vector3(0f, 0.875f, 0f);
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

            // Warm sunlit Hanoi directional sun angled to illuminate West/South/North facades nicely
            GameObject lightGo = new GameObject("Directional Light");
            Light sun = lightGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.96f, 0.89f, 1f);
            sun.intensity = 1.18f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.60f;
            lightGo.transform.rotation = Quaternion.Euler(46f, -34f, 0f);
            RenderSettings.sun = sun;

            // URP Global Volume: ACES Tonemapping + subtle Bloom for daylight & glowing LED screens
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
            bloom.threshold.value = 1.05f;
            bloom.intensity.overrideState = true;
            bloom.intensity.value = 0.24f;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = 0.62f;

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

            // 840m x 840m ground terrain centered at (0, 0, 120) -> X in [-420,+420], Z in [-300,+540]
            // Top strictly at Y = 0.000, single smooth BoxCollider!
            CreateBox("GroundBase_840x840", groundRoot.transform, new Vector3(0f, -0.25f, 120f), Quaternion.identity, new Vector3(840f, 0.5f, 840f), pal.GroundPlaza, true);

            // Soft urban green park lawn patches bordering West Hanoi corridors (top at Y = 0.008, visual-only)
            CreateBox("Lawn_MyDinhStadiumPark", groundRoot.transform, new Vector3(-220f, 0.004f, 15f), Quaternion.identity, new Vector3(110f, 0.008f, 130f), pal.GrassLawn, false);
            CreateBox("Lawn_PhuDoWestGreen", groundRoot.transform, new Vector3(-206f, 0.004f, -125f), Quaternion.identity, new Vector3(58f, 0.008f, 82f), pal.GrassLawn, false);
            CreateBox("Lawn_MeTriSouthBelt", groundRoot.transform, new Vector3(-82f, 0.004f, -80f), Quaternion.identity, new Vector3(92f, 0.008f, 68f), pal.GrassLawn, false);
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

            // ---- Road 1A: Ngõ Phú Đô & Đường Lê Quang Đạo (N-S at X = -150) ----
            // Ngõ Phú Đô: Z from -126 to -58 (width 11m -> fits cleanly through Làng Phú Đô gate pillars & tube houses)
            CreateBox("Road_NgoPhuDo", roads.transform, new Vector3(-150f, 0.015f, -92f), Quaternion.identity, new Vector3(11f, 0.020f, 68f), pal.RoadAsphalt, false);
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
            // Phú Đô Home scooter parking apron (between Home front wall Z=-129.9 and Phú Đô lane Z=-126..118)
            CreateBox("Apron_PhuDoHome", roads.transform, new Vector3(-150f, 0.019f, -124.2f), Quaternion.identity, new Vector3(18f, 0.020f, 11.2f), pal.SidewalkStone, false);
            // Mỹ Đình Stadium West-side avenue transition apron connecting Lê Quang Đạo curb (-158.5) to East Plaza (-168.5)
            CreateBox("Apron_MyDinhCurbTransition", roads.transform, new Vector3(-163.5f, 0.019f, 15f), Quaternion.identity, new Vector3(10.5f, 0.020f, 48f), pal.SidewalkStone, false);
            // Tower 789 Grand Entrance Forecourt along South side of Hoàng Quốc Việt (X in [114, 156], Z in [348, 355.5])
            CreateBox("Apron_Tower789Forecourt", roads.transform, new Vector3(135f, 0.019f, 351.8f), Quaternion.identity, new Vector3(44f, 0.020f, 7.8f), pal.SidewalkStone, false);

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

            // Along Lê Quang Đạo (X = -160.2 West & -139.8 East, skipping Mễ Trì intersection Z in [-24, -6])
            CreateBox("SW_LQD_W_S", sidewalks.transform, new Vector3(-160.2f, 0.07f, -42f), Quaternion.identity, new Vector3(3.0f, 0.14f, 32f), pal.SidewalkStone, false);
            CreateBox("SW_LQD_W_N", sidewalks.transform, new Vector3(-160.2f, 0.07f, 43f), Quaternion.identity, new Vector3(3.0f, 0.14f, 96f), pal.SidewalkStone, false);
            CreateBox("SW_LQD_E_S", sidewalks.transform, new Vector3(-139.8f, 0.07f, -42f), Quaternion.identity, new Vector3(3.0f, 0.14f, 32f), pal.SidewalkStone, false);
            CreateBox("SW_LQD_E_N", sidewalks.transform, new Vector3(-139.8f, 0.07f, 43f), Quaternion.identity, new Vector3(3.0f, 0.14f, 96f), pal.SidewalkStone, false);

            // Along Mễ Trì / Phố Đình Thôn (Z = -5.0 North & Z = -25.0 South, skipping Lê Quang Đạo & Phạm Hùng)
            CreateBox("SW_DinhThon_NW", sidewalks.transform, new Vector3(-109f, 0.07f, -5.0f), Quaternion.identity, new Vector3(60f, 0.14f, 2.8f), pal.SidewalkStone, false);
            CreateBox("SW_DinhThon_NE", sidewalks.transform, new Vector3(-37f, 0.07f, -5.0f), Quaternion.identity, new Vector3(34f, 0.14f, 2.8f), pal.SidewalkStone, false);
            CreateBox("SW_DinhThon_S", sidewalks.transform, new Vector3(-80f, 0.07f, -25.0f), Quaternion.identity, new Vector3(120f, 0.14f, 2.8f), pal.SidewalkStone, false);
            CreateBox("SW_DuongDinhNghe_N", sidewalks.transform, new Vector3(49f, 0.07f, -5.0f), Quaternion.identity, new Vector3(60f, 0.14f, 2.8f), pal.SidewalkStone, false);
            CreateBox("SW_DuongDinhNghe_S", sidewalks.transform, new Vector3(54f, 0.07f, -25.0f), Quaternion.identity, new Vector3(70f, 0.14f, 2.8f), pal.SidewalkStone, false);

            // Along Hoàng Quốc Việt (North Z = 376.1, South Z = 353.9 leaving Tower 789 forecourt X in [114, 156] flush!)
            CreateBox("SW_HQV_North", sidewalks.transform, new Vector3(111f, 0.07f, 376.1f), Quaternion.identity, new Vector3(186f, 0.14f, 3.0f), pal.SidewalkStone, false);
            CreateBox("SW_HQV_South_W", sidewalks.transform, new Vector3(66f, 0.07f, 353.9f), Quaternion.identity, new Vector3(96f, 0.14f, 3.0f), pal.SidewalkStone, false);
            CreateBox("SW_HQV_South_E", sidewalks.transform, new Vector3(180f, 0.07f, 353.9f), Quaternion.identity, new Vector3(48f, 0.14f, 3.0f), pal.SidewalkStone, false);

            // ---- Lane Markings, Dashes & Zebra Crosswalks (top strictly Y = 0.045!) ----
            GameObject markings = new GameObject("LaneMarkings");
            markings.transform.SetParent(roads.transform, false);

            // Lê Quang Đạo & Phú Đô dashes
            for (float z = -114f; z <= 86f; z += 7.5f)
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

            // Streetscape Urban Backdrop (Làng Phú Đô village gate & nhà ống, Phố Đình Thôn, Bến xe Mỹ Đình, Phạm Hùng skyline, Hoàng Quốc Việt median/trees)
            HanoiLandmarksBuilder.BuildHanoiUrbanBackdrop(
                landmarksRoot.transform,
                PhuDoHomePos,
                new Vector3(-65f, 0f, MeTriZ),
                MyDinhBusPos,
                PhamHungX,
                HoangQuocVietZ);

            // Authentic Blue Vietnamese Hanoi Street & Overhead Expressway Signs
            // NOTE: BuildHanoiStreetSign front face points along local +Z, so:
            //   - Approaching Northbound (+Z) -> yRotationDeg = 180f (sign faces South toward rider)
            //   - Approaching Eastbound (+X)  -> yRotationDeg = -90f (sign faces West toward rider)
            GameObject signsRoot = new GameObject("HanoiStreetSigns");
            signsRoot.transform.SetParent(landmarksRoot.transform, false);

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

            // 6. Outside Cao ốc 789 on South sidewalk of Hoàng Quốc Việt (Eastbound approach right before Tower 789!)
            HanoiLandmarksBuilder.BuildHanoiStreetSign(
                signsRoot.transform,
                new Vector3(106.0f, 0f, 353.2f),
                -90f,
                "147 HOÀNG QUỐC VIỆT",
                "CAO ỐC 789 - GOLDMOON TẦNG 18",
                overheadGantry: false);
        }

        // ------------------------------------------------------------------
        // 3. Zone 1 — Làng Phú Đô Home Apartment at (-150, 0, -135)
        // ------------------------------------------------------------------

        private static void BuildHomeApartment(
            Transform parent,
            WorldPalette pal,
            out Transform homeKitchenPoint,
            out Transform homeDiningPoint,
            out Transform homeDoorPoint)
        {
            GameObject home = new GameObject("HomeApartment_LangPhuDo");
            home.transform.SetParent(parent, false);
            home.transform.position = PhuDoHomePos;

            // Footprint: X local in [-5.6, +5.6] (11.2m), Z local in [-5.2, +5.2], ceiling Y = 3.5m
            // Open front door faces +Z toward (-150, 0, -123) and the 3 scooters!
            CreateBox("InteriorFloor", home.transform, new Vector3(0f, 0.022f, 0f), Quaternion.identity, new Vector3(11.0f, 0.04f, 10.2f), pal.WoodFloorWarm, false);
            CreateBox("BathroomTileFloor", home.transform, new Vector3(3.8f, 0.028f, 2.8f), Quaternion.identity, new Vector3(3.2f, 0.04f, 3.8f), pal.TileBath, false);

            // Outer walls (wide 3.4m open front entrance facing +Z at local Z = +5.1)
            CreateBox("Wall_Back", home.transform, new Vector3(0f, 1.75f, -5.1f), Quaternion.identity, new Vector3(11.4f, 3.5f, 0.25f), pal.WallCream, true);
            CreateBox("Wall_Left", home.transform, new Vector3(-5.55f, 1.75f, 0f), Quaternion.identity, new Vector3(0.25f, 3.5f, 10.4f), pal.WallCream, true);
            CreateBox("Wall_Right", home.transform, new Vector3(5.55f, 1.75f, 0f), Quaternion.identity, new Vector3(0.25f, 3.5f, 10.4f), pal.WallCream, true);

            CreateBox("Wall_FrontLeft", home.transform, new Vector3(-3.65f, 1.75f, 5.1f), Quaternion.identity, new Vector3(3.9f, 3.5f, 0.25f), pal.WallPlasterWarm, true);
            CreateBox("Wall_FrontRight", home.transform, new Vector3(3.65f, 1.75f, 5.1f), Quaternion.identity, new Vector3(3.9f, 3.5f, 0.25f), pal.WallPlasterWarm, true);
            CreateBox("Wall_FrontHeader", home.transform, new Vector3(0f, 3.12f, 5.1f), Quaternion.identity, new Vector3(3.6f, 0.76f, 0.28f), pal.WallPlasterWarm, true);

            // Warm wood doorway frame & cozy front porch awning
            CreateBox("DoorFrame_L", home.transform, new Vector3(-1.72f, 1.38f, 5.12f), Quaternion.identity, new Vector3(0.14f, 2.76f, 0.34f), pal.WoodDark, false);
            CreateBox("DoorFrame_R", home.transform, new Vector3(1.72f, 1.38f, 5.12f), Quaternion.identity, new Vector3(0.14f, 2.76f, 0.34f), pal.WoodDark, false);
            CreateBox("DoorFrame_Top", home.transform, new Vector3(0f, 2.74f, 5.12f), Quaternion.identity, new Vector3(3.58f, 0.14f, 0.34f), pal.WoodDark, false);
            CreateBox("PorchAwning", home.transform, new Vector3(0f, 3.05f, 5.95f), Quaternion.Euler(8f, 0f, 0f), new Vector3(5.4f, 0.14f, 1.7f), pal.RoofTerracotta, false);

            CreateBox("FrontWindow_L", home.transform, new Vector3(-3.7f, 1.7f, 5.24f), Quaternion.identity, new Vector3(1.8f, 1.3f, 0.05f), pal.GlassTintBlue, false);
            CreateBox("FrontWindow_R", home.transform, new Vector3(3.7f, 1.7f, 5.24f), Quaternion.identity, new Vector3(1.8f, 1.3f, 0.05f), pal.GlassTintBlue, false);

            // Modern Hanoi townhouse 2nd-story facade crown
            CreateBox("RoofSlab", home.transform, new Vector3(0f, 3.60f, 0f), Quaternion.identity, new Vector3(11.8f, 0.24f, 10.8f), pal.WallCream, true);
            CreateBox("RoofTrimCoral", home.transform, new Vector3(0f, 3.92f, 5.28f), Quaternion.identity, new Vector3(11.8f, 0.42f, 0.22f), pal.RoofTerracotta, false);
            CreateBox("UpperStory_Facade", home.transform, new Vector3(0f, 5.4f, -0.4f), Quaternion.identity, new Vector3(10.8f, 3.2f, 9.6f), pal.WallPlasterWarm, false);
            CreateBox("UpperBalcony_Slab", home.transform, new Vector3(0f, 3.85f, 4.9f), Quaternion.identity, new Vector3(7.4f, 0.18f, 1.6f), pal.WallCream, false);
            CreateBox("UpperBalcony_Rail", home.transform, new Vector3(0f, 4.35f, 5.62f), Quaternion.identity, new Vector3(7.4f, 0.85f, 0.08f), pal.GlassClear, false);
            CreateBox("UpperWindow_Center", home.transform, new Vector3(0f, 5.45f, 4.42f), Quaternion.identity, new Vector3(4.6f, 2.0f, 0.08f), pal.GlassTintBlue, false);
            CreateBox("UpperRoofCap", home.transform, new Vector3(0f, 7.12f, -0.4f), Quaternion.identity, new Vector3(11.4f, 0.26f, 10.2f), pal.RoofTerracotta, false);

            CreatePointLight("HomeWarmLight_Main", home.transform, new Vector3(-0.5f, 3.1f, 0.5f), new Color(1f, 0.94f, 0.84f, 1f), 7.5f, 14f);
            CreatePointLight("HomeWarmLight_Bed", home.transform, new Vector3(3.2f, 3.0f, -2.5f), new Color(1f, 0.90f, 0.76f, 1f), 5.0f, 10f);

            CreateBox("BathPartition", home.transform, new Vector3(2.15f, 1.45f, 2.8f), Quaternion.identity, new Vector3(0.14f, 2.9f, 3.4f), pal.WallCream, true);

            // Station 1: Kitchen Stove + Sizzling Sausages
            GameObject kitchenGo = new GameObject("Station_KitchenStove");
            kitchenGo.transform.SetParent(home.transform, false);
            kitchenGo.transform.localPosition = new Vector3(-4.2f, 0f, 3.2f);
            CreateBox("KitchenCounter", kitchenGo.transform, new Vector3(0f, 0.46f, 0f), Quaternion.identity, new Vector3(1.1f, 0.92f, 2.2f), pal.WallOfficeLight, true);
            CreateBox("StoveTop", kitchenGo.transform, new Vector3(0.05f, 0.935f, 0.1f), Quaternion.identity, new Vector3(0.68f, 0.04f, 0.85f), pal.StoveDark, false);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "FryingPan", kitchenGo.transform, new Vector3(0.05f, 0.98f, 0.1f), Quaternion.identity, new Vector3(0.42f, 0.03f, 0.42f), pal.DarkSteel);
            CreateBox("PanHandle", kitchenGo.transform, new Vector3(0.32f, 1.00f, 0.1f), Quaternion.identity, new Vector3(0.28f, 0.03f, 0.04f), pal.DarkSteel, false);
            CreateDecorativePrimitive(PrimitiveType.Capsule, "Sausage_1", kitchenGo.transform, new Vector3(-0.02f, 1.01f, 0.02f), Quaternion.Euler(0f, 20f, 90f), new Vector3(0.055f, 0.12f, 0.055f), pal.SausageBrown);
            CreateDecorativePrimitive(PrimitiveType.Capsule, "Sausage_2", kitchenGo.transform, new Vector3(0.06f, 1.01f, 0.12f), Quaternion.Euler(0f, -15f, 90f), new Vector3(0.055f, 0.12f, 0.055f), pal.SausageBrown);
            CreateDecorativePrimitive(PrimitiveType.Capsule, "Sausage_3", kitchenGo.transform, new Vector3(0.11f, 1.01f, 0.21f), Quaternion.Euler(0f, 10f, 90f), new Vector3(0.055f, 0.12f, 0.055f), pal.SausageBrown);
            ConfigureStation(kitchenGo, StationType.KitchenStove, "Bếp nhà Phú Đô — Xúc xích & Cơm tối", 2.8f, false);

            // Station 2: Dish Sink
            GameObject sinkGo = new GameObject("Station_DishSink");
            sinkGo.transform.SetParent(home.transform, false);
            sinkGo.transform.localPosition = new Vector3(-4.2f, 0f, 0.2f);
            CreateBox("SinkCabinet", sinkGo.transform, new Vector3(0f, 0.46f, 0f), Quaternion.identity, new Vector3(1.1f, 0.92f, 2.0f), pal.WoodOak, true);
            CreateBox("SinkBasin", sinkGo.transform, new Vector3(0.05f, 0.93f, 0f), Quaternion.identity, new Vector3(0.65f, 0.04f, 0.90f), pal.ChromeMetal, false);
            CreateBox("FaucetStem", sinkGo.transform, new Vector3(-0.34f, 1.12f, 0f), Quaternion.identity, new Vector3(0.06f, 0.36f, 0.06f), pal.ChromeMetal, false);
            CreateBox("FaucetSpout", sinkGo.transform, new Vector3(-0.20f, 1.28f, 0f), Quaternion.identity, new Vector3(0.28f, 0.05f, 0.05f), pal.ChromeMetal, false);
            ConfigureStation(sinkGo, StationType.DishSink, "Bồn rửa bát", 2.7f, false);

            // Station 3: Dining Table + 2 Chairs
            GameObject diningGo = new GameObject("Station_DiningTable");
            diningGo.transform.SetParent(home.transform, false);
            diningGo.transform.localPosition = new Vector3(-1.8f, 0f, -1.6f);
            CreateBox("TableTop", diningGo.transform, new Vector3(0f, 0.78f, 0f), Quaternion.identity, new Vector3(1.55f, 0.08f, 1.05f), pal.WoodOak, true);
            CreateBox("Leg1", diningGo.transform, new Vector3(-0.68f, 0.39f, -0.42f), Quaternion.identity, new Vector3(0.08f, 0.78f, 0.08f), pal.WoodDark, false);
            CreateBox("Leg2", diningGo.transform, new Vector3(0.68f, 0.39f, -0.42f), Quaternion.identity, new Vector3(0.08f, 0.78f, 0.08f), pal.WoodDark, false);
            CreateBox("Leg3", diningGo.transform, new Vector3(-0.68f, 0.39f, 0.42f), Quaternion.identity, new Vector3(0.08f, 0.78f, 0.08f), pal.WoodDark, false);
            CreateBox("Leg4", diningGo.transform, new Vector3(0.68f, 0.39f, 0.42f), Quaternion.identity, new Vector3(0.08f, 0.78f, 0.08f), pal.WoodDark, false);
            CreateSimpleChair("Chair_A", diningGo.transform, new Vector3(0f, 0f, -0.82f), Quaternion.identity, pal.WoodDark, pal.FabricCream);
            CreateSimpleChair("Chair_B", diningGo.transform, new Vector3(0f, 0f, 0.82f), Quaternion.Euler(0f, 180f, 0f), pal.WoodDark, pal.FabricCream);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "Plate_A", diningGo.transform, new Vector3(-0.35f, 0.835f, 0f), Quaternion.identity, new Vector3(0.28f, 0.015f, 0.28f), pal.FabricCream);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "Plate_B", diningGo.transform, new Vector3(0.35f, 0.835f, 0f), Quaternion.identity, new Vector3(0.28f, 0.015f, 0.28f), pal.FabricCream);
            ConfigureStation(diningGo, StationType.DiningTable, "Bàn ăn cùng Linh", 2.8f, false);

            // Station 4: Bathroom Sink / Shower Nook
            GameObject bathGo = new GameObject("Station_BathroomSink");
            bathGo.transform.SetParent(home.transform, false);
            bathGo.transform.localPosition = new Vector3(3.8f, 0f, 2.8f);
            CreateBox("Vanity", bathGo.transform, new Vector3(1.05f, 0.44f, 0f), Quaternion.identity, new Vector3(0.65f, 0.88f, 1.35f), pal.WallOfficeLight, true);
            CreateBox("WashBasin", bathGo.transform, new Vector3(1.00f, 0.90f, 0f), Quaternion.identity, new Vector3(0.45f, 0.06f, 0.65f), pal.FabricCream, false);
            CreateBox("Mirror", bathGo.transform, new Vector3(1.36f, 1.65f, 0f), Quaternion.identity, new Vector3(0.04f, 0.95f, 0.85f), pal.GlassTintBlue, false);
            CreateBox("ShowerGlass", bathGo.transform, new Vector3(0.2f, 1.15f, 1.15f), Quaternion.identity, new Vector3(1.6f, 2.2f, 0.06f), pal.GlassClear, false);
            CreateBox("ShowerHeadPipe", bathGo.transform, new Vector3(1.25f, 1.8f, 1.6f), Quaternion.identity, new Vector3(0.06f, 1.1f, 0.06f), pal.ChromeMetal, false);
            ConfigureStation(bathGo, StationType.BathroomSink, "Phòng tắm — Đánh răng & Tắm rửa", 2.8f, false);

            // Station 5: Cozy Double Bed
            GameObject bedGo = new GameObject("Station_Bed");
            bedGo.transform.SetParent(home.transform, false);
            bedGo.transform.localPosition = new Vector3(3.2f, 0f, -3.1f);
            CreateBox("BedFrame", bedGo.transform, new Vector3(0f, 0.22f, 0f), Quaternion.identity, new Vector3(2.15f, 0.44f, 2.35f), pal.WoodOak, true);
            CreateBox("Headboard", bedGo.transform, new Vector3(0f, 0.82f, -1.12f), Quaternion.identity, new Vector3(2.20f, 1.10f, 0.14f), pal.WoodDark, false);
            CreateBox("Mattress", bedGo.transform, new Vector3(0f, 0.50f, 0.02f), Quaternion.identity, new Vector3(2.00f, 0.22f, 2.15f), pal.FabricCream, false);
            CreateBox("BlanketCoral", bedGo.transform, new Vector3(0f, 0.56f, 0.40f), Quaternion.identity, new Vector3(2.04f, 0.14f, 1.32f), pal.FabricCoral, false);
            CreateBox("Pillow_L", bedGo.transform, new Vector3(-0.48f, 0.68f, -0.78f), Quaternion.identity, new Vector3(0.68f, 0.16f, 0.42f), pal.FabricCream, false);
            CreateBox("Pillow_R", bedGo.transform, new Vector3(0.48f, 0.68f, -0.78f), Quaternion.identity, new Vector3(0.68f, 0.16f, 0.42f), pal.FabricCream, false);
            CreateBox("Nightstand", bedGo.transform, new Vector3(-1.42f, 0.28f, -0.82f), Quaternion.identity, new Vector3(0.55f, 0.56f, 0.55f), pal.WoodDark, false);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "LampShade", bedGo.transform, new Vector3(-1.42f, 0.80f, -0.82f), Quaternion.identity, new Vector3(0.28f, 0.24f, 0.28f), pal.GoldGlow);
            ConfigureStation(bedGo, StationType.Bed, "Giường ngủ", 2.9f, false);

            // Linh Anchor Transforms inside & outside Phú Đô Home
            homeKitchenPoint = CreateAnchor("Linh_HomeKitchenPoint", home.transform, new Vector3(-3.0f, 0.03f, 3.2f), Quaternion.Euler(0f, -90f, 0f));
            homeDiningPoint = CreateAnchor("Linh_HomeDiningPoint", home.transform, new Vector3(-0.7f, 0.03f, -1.6f), Quaternion.Euler(0f, -90f, 0f));
            homeDoorPoint = CreateAnchor("Linh_HomeDoorPoint", home.transform, new Vector3(1.8f, 0.03f, 7.6f), Quaternion.identity);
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
            CreateBox("OfficeGlassCurtain", root.transform, new Vector3(0f, 5.6f, 0.70f), Quaternion.identity, new Vector3(12.6f, 6.4f, 0.22f), pal.GlassTintBlue, false);
            CreateBox("OfficeRoofCap", root.transform, new Vector3(0f, 14.25f, 6.5f), Quaternion.identity, new Vector3(17.1f, 0.5f, 12.1f), pal.DarkSteel, false);

            // Entrance canopy projecting South (-Z) over the waiting bay
            CreateBox("EntranceCanopy", root.transform, new Vector3(0f, 3.65f, -0.8f), Quaternion.identity, new Vector3(7.6f, 0.24f, 3.6f), pal.FabricMint, false);
            CreateBox("CanopyPillar_L", root.transform, new Vector3(-3.3f, 1.82f, -2.3f), Quaternion.identity, new Vector3(0.28f, 3.65f, 0.28f), pal.DarkSteel, true);
            CreateBox("CanopyPillar_R", root.transform, new Vector3( 3.3f, 1.82f, -2.3f), Quaternion.identity, new Vector3(0.28f, 3.65f, 0.28f), pal.DarkSteel, true);
            CreateBox("SignStrip", root.transform, new Vector3(0f, 3.92f, -2.62f), Quaternion.identity, new Vector3(5.8f, 0.56f, 0.14f), pal.ScannerGlow, false);

            // Station: DinhThonStop at world (-65, 0, -7.5) right beside the curb (AllowWhileRiding=true, radius 6.5m)
            GameObject stopStation = new GameObject("Station_DinhThonStop");
            stopStation.transform.SetParent(root.transform, false);
            stopStation.transform.localPosition = new Vector3(0f, 0f, -5.5f);
            ConfigureStation(stopStation, StationType.DinhThonStop, "Phố Đình Thôn — Chỗ làm của Linh", 6.5f, true);

            // Linh wait point at world (-65, 0.1, -5.5) facing South toward approaching scooter
            dinhThonWaitPoint = CreateAnchor("Linh_DinhThonWaitPoint", root.transform, new Vector3(0f, 0.10f, -3.5f), Quaternion.Euler(0f, 180f, 0f));
        }

        // ------------------------------------------------------------------
        // 5. Zone 5 — Cao ốc 789 (147 Hoàng Quốc Việt) + Walk-in Sảnh Lễ Tân Tầng 1
        // ------------------------------------------------------------------

        private static void BuildTower789AndGroundLobby(Transform parent, WorldPalette pal, out Transform groundLobbySpawn)
        {
            GameObject towerGroup = new GameObject("Tower789_147HoangQuocViet");
            towerGroup.transform.SetParent(parent, false);

            // Instantiate PF_Tower789_Shell.prefab at (+135, 0, +332) on the South (RIGHT) side of Hoàng Quốc Việt!
            // PF_Tower789_Shell's beveled corner entrance canopy & "789" sign face local (-1, 0, -1).
            // Rotating +90 deg around Y points that corner entrance & "789" sign Northwest (-1, 0, +1) — directly
            // facing Eastbound drivers arriving along Hoàng Quốc Việt AND keeping the 32x32 podium axis-aligned!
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
            // Floor surface at Y = 0.43m sits cleanly 3cm above Tower 789's 0.40m plinth (zero clipping/z-fighting!),
            // Back wall at world Z = 348.2m sits cleanly clear of Tower 789 podium BoxCollider (Z <= 348.0m),
            // and open front entrance faces North (+Z) directly onto Hoàng Quốc Việt forecourt!
            GameObject lobby = new GameObject("Tower789_GroundLobby");
            lobby.transform.SetParent(towerGroup.transform, false);
            lobby.transform.position = new Vector3(135.5f, 0.43f, 351.2f);

            // Solid polished marble floor slab (world Y = 0.00..0.43) + two smooth granite entry steps down to forecourt
            CreateBox("LobbyMarbleFloor", lobby.transform, new Vector3(0f, -0.215f, 0f), Quaternion.identity, new Vector3(13.6f, 0.43f, 6.2f), pal.MarbleFloor, true);
            CreateBox("LobbyEntryStep_Upper", lobby.transform, new Vector3(0f, -0.285f, 3.45f), Quaternion.identity, new Vector3(6.6f, 0.29f, 0.9f), pal.SidewalkStone, true);
            CreateBox("LobbyEntryStep_Lower", lobby.transform, new Vector3(0f, -0.355f, 4.15f), Quaternion.identity, new Vector3(6.6f, 0.15f, 0.9f), pal.SidewalkStone, true);

            // Glass side walls, solid South back wall against Tower 789 podium, wide 5.6m open North entrance facing HQV
            CreateBox("LobbyWall_West", lobby.transform, new Vector3(-6.8f, 2.55f, 0f), Quaternion.identity, new Vector3(0.24f, 5.1f, 6.2f), pal.GlassClear, true);
            CreateBox("LobbyWall_East", lobby.transform, new Vector3( 6.8f, 2.55f, 0f), Quaternion.identity, new Vector3(0.24f, 5.1f, 6.2f), pal.GlassClear, true);
            CreateBox("LobbyWall_South", lobby.transform, new Vector3(0f, 2.55f, -3.0f), Quaternion.identity, new Vector3(13.8f, 5.1f, 0.24f), pal.WallOfficeLight, true);

            // Front North glass panels leaving wide 5.6m open walk-in entrance (local X in [-2.8, +2.8])
            CreateBox("LobbyFront_Left", lobby.transform, new Vector3(-4.8f, 2.55f, 3.0f), Quaternion.identity, new Vector3(4.0f, 5.1f, 0.20f), pal.GlassClear, true);
            CreateBox("LobbyFront_Right", lobby.transform, new Vector3( 4.8f, 2.55f, 3.0f), Quaternion.identity, new Vector3(4.0f, 5.1f, 0.20f), pal.GlassClear, true);

            // Architectural roof slab + Goldmoon navy/gold entrance marquee facing North (+Z) toward Hoàng Quốc Việt
            CreateBox("LobbyRoof", lobby.transform, new Vector3(0f, 5.25f, 0f), Quaternion.identity, new Vector3(14.4f, 0.34f, 6.9f), pal.DarkSteel, true);
            CreateBox("LobbyMarquee_Navy", lobby.transform, new Vector3(0f, 4.88f, 3.40f), Quaternion.identity, new Vector3(10.0f, 0.92f, 0.42f), pal.WallGoldmoonNavy, false);
            CreateBox("LobbyMarquee_GoldStrip", lobby.transform, new Vector3(0f, 4.46f, 3.62f), Quaternion.identity, new Vector3(9.8f, 0.14f, 0.10f), pal.GoldGlow, false);

            CreatePointLight("LobbyLight_Center", lobby.transform, new Vector3(0f, 4.4f, 0f), new Color(1f, 0.97f, 0.90f, 1f), 9.5f, 18f);

            // Reception Counter + Receptionist NPC (West side of lobby)
            GameObject receptionGo = new GameObject("Station_Tower789Reception");
            receptionGo.transform.SetParent(lobby.transform, false);
            receptionGo.transform.localPosition = new Vector3(-3.6f, 0f, -0.3f);

            CreateBox("ReceptionDesk_Base", receptionGo.transform, new Vector3(-0.7f, 0.56f, 0f), Quaternion.identity, new Vector3(1.05f, 1.12f, 3.4f), pal.WallGoldmoonNavy, true);
            CreateBox("ReceptionDesk_Top", receptionGo.transform, new Vector3(-0.7f, 1.15f, 0f), Quaternion.identity, new Vector3(1.20f, 0.08f, 3.6f), pal.MarbleFloor, false);
            CreateBox("ReceptionDesk_GoldBar", receptionGo.transform, new Vector3(-0.16f, 0.60f, 0f), Quaternion.identity, new Vector3(0.06f, 0.10f, 3.2f), pal.GoldGlow, false);

            BuildSimpleNpc("Receptionist_NPC", receptionGo.transform, new Vector3(-1.70f, 0.02f, 0f), Quaternion.Euler(0f, 90f, 0f), pal.NpcSkin, pal.NpcHair, pal.NpcUniformCoral, pal.DarkSteel);

            GameObject receptionStationObj = new GameObject("ReceptionInteractAnchor");
            receptionStationObj.transform.SetParent(receptionGo.transform, false);
            receptionStationObj.transform.localPosition = new Vector3(0.70f, 0f, 0f);
            ConfigureStation(receptionStationObj, StationType.Tower789Reception, "Lễ tân 789 — Đổi CCCD lấy thẻ T18", 3.8f, false);

            // GroundLobbySpawn right inside the grand lobby (~(135.8, 0.53, 351.2)) facing North (+Z) out toward HQV
            groundLobbySpawn = CreateAnchor("GroundLobbySpawn", lobby.transform, new Vector3(0.3f, 0.10f, 0.2f), Quaternion.identity);

            // Elevator Bank on South-East back wall (local Z = -2.2)
            GameObject elevGroundGo = new GameObject("Station_ElevatorGroundTo18");
            elevGroundGo.transform.SetParent(lobby.transform, false);
            elevGroundGo.transform.localPosition = new Vector3(2.8f, 0f, -2.2f);

            CreateBox("ElevFrame", elevGroundGo.transform, new Vector3(0f, 1.55f, -0.58f), Quaternion.identity, new Vector3(2.8f, 3.1f, 0.24f), pal.WallGoldmoonNavy, false);
            CreateBox("ElevDoor_L", elevGroundGo.transform, new Vector3(-0.62f, 1.40f, -0.50f), Quaternion.identity, new Vector3(1.18f, 2.75f, 0.10f), pal.ChromeMetal, false);
            CreateBox("ElevDoor_R", elevGroundGo.transform, new Vector3( 0.62f, 1.40f, -0.50f), Quaternion.identity, new Vector3(1.18f, 2.75f, 0.10f), pal.ChromeMetal, false);
            CreateBox("ElevIndicatorGlow", elevGroundGo.transform, new Vector3(0f, 3.25f, -0.45f), Quaternion.identity, new Vector3(0.85f, 0.24f, 0.08f), pal.GoldGlow, false);
            CreateBox("ElevCardReader", elevGroundGo.transform, new Vector3(-1.55f, 1.25f, -0.46f), Quaternion.identity, new Vector3(0.16f, 0.24f, 0.08f), pal.ScannerGlow, false);

            ConfigureStation(elevGroundGo, StationType.ElevatorGroundTo18, "Thang máy Tầng 1 → Tầng 18 Goldmoon", 3.5f, false, arrivalAnchor: groundLobbySpawn);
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

            // Goldmoon Media glowing lunar emblem & KPI board on East Branding Wall
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "GoldmoonLogoMoon", office.transform, new Vector3(8.88f, 2.55f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(1.55f, 0.08f, 1.55f), pal.GoldGlow);
            CreateBox("GoldmoonBrandBar_Top", office.transform, new Vector3(8.88f, 3.62f, 0f), Quaternion.identity, new Vector3(0.08f, 0.14f, 6.2f), pal.GoldAccent, false);
            CreateBox("GoldmoonBrandBar_Bot", office.transform, new Vector3(8.88f, 1.48f, 0f), Quaternion.identity, new Vector3(0.08f, 0.14f, 6.2f), pal.GoldAccent, false);
            CreateBox("KpiBoard_Frame", office.transform, new Vector3(8.90f, 2.25f, -4.3f), Quaternion.identity, new Vector3(0.08f, 1.75f, 2.8f), pal.DarkSteel, false);
            CreateBox("KpiBoard_Glow", office.transform, new Vector3(8.84f, 2.25f, -4.3f), Quaternion.identity, new Vector3(0.04f, 1.55f, 2.6f), pal.LaptopScreenGlow, false);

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

            CreateBox("CeilingLightPanel_1", office.transform, new Vector3(-3.5f, 4.18f, 1.5f), Quaternion.identity, new Vector3(4.5f, 0.06f, 0.6f), pal.GoldGlow, false);
            CreateBox("CeilingLightPanel_2", office.transform, new Vector3( 3.5f, 4.18f, 1.5f), Quaternion.identity, new Vector3(4.5f, 0.06f, 0.6f), pal.GoldGlow, false);
            CreateBox("CeilingLightPanel_3", office.transform, new Vector3(0f, 4.18f, -3.2f), Quaternion.identity, new Vector3(7.0f, 0.06f, 0.6f), pal.GoldGlow, false);
            CreatePointLight("Floor18Light_A", office.transform, new Vector3(-3f, 3.6f, 1f), new Color(1f, 0.98f, 0.94f, 1f), 9.0f, 20f);
            CreatePointLight("Floor18Light_B", office.transform, new Vector3( 4f, 3.6f, -1f), new Color(1f, 0.97f, 0.92f, 1f), 9.0f, 20f);

            // Floor18LobbySpawn + Elevator 18 -> Ground
            floor18LobbySpawn = CreateAnchor("Floor18LobbySpawn", office.transform, new Vector3(-4.5f, 0.10f, 4.2f), Quaternion.Euler(0f, 180f, 0f));

            GameObject elev18Go = new GameObject("Station_Elevator18ToGround");
            elev18Go.transform.SetParent(office.transform, false);
            elev18Go.transform.localPosition = new Vector3(-4.5f, 0f, 6.4f);
            CreateBox("Elev18_Frame", elev18Go.transform, new Vector3(0f, 1.55f, 0.48f), Quaternion.identity, new Vector3(2.8f, 3.1f, 0.24f), pal.WallGoldmoonNavy, false);
            CreateBox("Elev18_DoorL", elev18Go.transform, new Vector3(-0.62f, 1.40f, 0.40f), Quaternion.identity, new Vector3(1.18f, 2.75f, 0.10f), pal.ChromeMetal, false);
            CreateBox("Elev18_DoorR", elev18Go.transform, new Vector3( 0.62f, 1.40f, 0.40f), Quaternion.identity, new Vector3(1.18f, 2.75f, 0.10f), pal.ChromeMetal, false);
            CreateBox("Elev18_GlowSign", elev18Go.transform, new Vector3(0f, 3.25f, 0.36f), Quaternion.identity, new Vector3(0.90f, 0.24f, 0.08f), pal.GoldGlow, false);
            ConfigureStation(elev18Go, StationType.Elevator18ToGround, "Thang máy Tầng 18 → Sảnh Tầng 1", 3.2f, false, arrivalAnchor: floor18LobbySpawn);

            // Glowing Biometric Fingerprint Scanner
            GameObject fpGo = new GameObject("Station_FingerprintScanner");
            fpGo.transform.SetParent(office.transform, false);
            fpGo.transform.localPosition = new Vector3(-1.2f, 0f, 6.45f);
            CreateBox("ScannerPedestal", fpGo.transform, new Vector3(0f, 1.32f, 0.42f), Quaternion.identity, new Vector3(0.42f, 0.56f, 0.14f), pal.DarkSteel, false);
            CreateBox("ScannerScreenGlow", fpGo.transform, new Vector3(0f, 1.40f, 0.34f), Quaternion.identity, new Vector3(0.30f, 0.24f, 0.04f), pal.ScannerGlow, false);
            CreateBox("ScannerSensorPad", fpGo.transform, new Vector3(0f, 1.15f, 0.34f), Quaternion.identity, new Vector3(0.18f, 0.12f, 0.06f), pal.GoldGlow, false);
            ConfigureStation(fpGo, StationType.FingerprintScanner, "Máy chấm công vân tay Goldmoon", 2.9f, false);

            // Executive Goldmoon Laptop Desk facing panoramic West window & Tower 789
            GameObject execDeskGo = new GameObject("Station_GoldmoonLaptopDesk");
            execDeskGo.transform.SetParent(office.transform, false);
            execDeskGo.transform.localPosition = new Vector3(4.2f, 0f, -0.5f);
            BuildWorkstationDesk(execDeskGo.transform, pal, isExecutive: true);
            ConfigureStation(execDeskGo, StationType.GoldmoonLaptopDesk, "Bàn Laptop Sale LED Goldmoon", 3.3f, false);

            // 3 Colleague Workstations + Potted Plants
            GameObject col1 = new GameObject("ColleagueDesk_1");
            col1.transform.SetParent(office.transform, false);
            col1.transform.localPosition = new Vector3(-3.8f, 0f, -2.5f);
            col1.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            BuildWorkstationDesk(col1.transform, pal, isExecutive: false);

            GameObject col2 = new GameObject("ColleagueDesk_2");
            col2.transform.SetParent(office.transform, false);
            col2.transform.localPosition = new Vector3(0.4f, 0f, -3.5f);
            col2.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            BuildWorkstationDesk(col2.transform, pal, isExecutive: false);

            GameObject col3 = new GameObject("ColleagueDesk_3");
            col3.transform.SetParent(office.transform, false);
            col3.transform.localPosition = new Vector3(4.2f, 0f, 4.0f);
            col3.transform.localRotation = Quaternion.Euler(0f, 0f, 0f);
            BuildWorkstationDesk(col3.transform, pal, isExecutive: false);

            BuildPottedPlant(office.transform, "OfficePlant_SW", new Vector3(-7.6f, 0f, -5.6f), pal);
            BuildPottedPlant(office.transform, "OfficePlant_NW", new Vector3(-7.6f, 0f,  5.6f), pal);
            BuildPottedPlant(office.transform, "OfficePlant_NE", new Vector3( 7.6f, 0f,  5.6f), pal);
            BuildPottedPlant(office.transform, "OfficePlant_SE", new Vector3( 7.6f, 0f, -5.6f), pal);
        }

        private static void BuildWorkstationDesk(Transform parent, WorldPalette pal, bool isExecutive)
        {
            float w = isExecutive ? 2.1f : 1.65f;
            float d = isExecutive ? 1.0f : 0.85f;
            Material topMat = isExecutive ? pal.WoodOak : pal.WallOfficeLight;

            CreateBox("DeskTop", parent, new Vector3(0f, 0.76f, 0f), Quaternion.identity, new Vector3(w, 0.07f, d), topMat, true);
            CreateBox("DeskLeg_L", parent, new Vector3(-w * 0.44f, 0.38f, 0f), Quaternion.identity, new Vector3(0.08f, 0.76f, d * 0.88f), pal.DarkSteel, false);
            CreateBox("DeskLeg_R", parent, new Vector3( w * 0.44f, 0.38f, 0f), Quaternion.identity, new Vector3(0.08f, 0.76f, d * 0.88f), pal.DarkSteel, false);

            CreateBox("LaptopBase", parent, new Vector3(0f, 0.81f, 0.04f), Quaternion.identity, new Vector3(0.46f, 0.025f, 0.32f), pal.ChromeMetal, false);
            CreateBox("LaptopLid", parent, new Vector3(0f, 0.96f, -0.11f), Quaternion.Euler(-16f, 0f, 0f), new Vector3(0.46f, 0.30f, 0.022f), pal.DarkSteel, false);
            CreateBox("LaptopScreen", parent, new Vector3(0f, 0.96f, -0.096f), Quaternion.Euler(-16f, 0f, 0f), new Vector3(0.42f, 0.26f, 0.01f), pal.LaptopScreenGlow, false);

            CreateSimpleChair("OfficeChair", parent, new Vector3(0f, 0f, 0.82f), Quaternion.Euler(0f, 180f, 0f), pal.DarkSteel, isExecutive ? pal.WallGoldmoonNavy : pal.FabricSky);

            if (isExecutive)
            {
                CreateBox("LampBase", parent, new Vector3(0.74f, 0.81f, -0.22f), Quaternion.identity, new Vector3(0.18f, 0.04f, 0.18f), pal.GoldAccent, false);
                CreateBox("LampStem", parent, new Vector3(0.74f, 1.04f, -0.22f), Quaternion.identity, new Vector3(0.035f, 0.44f, 0.035f), pal.GoldAccent, false);
                CreateBox("LampHead", parent, new Vector3(0.64f, 1.24f, -0.18f), Quaternion.Euler(0f, 0f, 18f), new Vector3(0.28f, 0.06f, 0.14f), pal.GoldGlow, false);
                CreateBox("Nameplate", parent, new Vector3(-0.62f, 0.84f, -0.26f), Quaternion.Euler(-20f, 0f, 0f), new Vector3(0.36f, 0.10f, 0.06f), pal.GoldAccent, false);
                CreateDecorativePrimitive(PrimitiveType.Cylinder, "CoffeeMug", parent, new Vector3(-0.52f, 0.86f, 0.16f), Quaternion.identity, new Vector3(0.09f, 0.06f, 0.09f), pal.FabricCoral);
            }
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
            CreateBox("CafeRoof", cafe.transform, new Vector3(1.1f, 4.05f, 0f), Quaternion.identity, new Vector3(8.0f, 0.26f, 13.2f), pal.WoodDark, true);
            CreateBox("CafeAwningCoral", cafe.transform, new Vector3(-3.2f, 3.65f, 0f), Quaternion.Euler(0f, 0f, 14f), new Vector3(2.8f, 0.14f, 12.4f), pal.RoofTerracotta, false);

            CreateBox("CafePillar_NW", cafe.transform, new Vector3(-2.5f, 2.0f,  5.6f), Quaternion.identity, new Vector3(0.24f, 4.0f, 0.24f), pal.WoodDark, true);
            CreateBox("CafePillar_SW", cafe.transform, new Vector3(-2.5f, 2.0f, -5.6f), Quaternion.identity, new Vector3(0.24f, 4.0f, 0.24f), pal.WoodDark, true);

            CreateBox("BarCounter", cafe.transform, new Vector3(2.9f, 0.55f, 2.2f), Quaternion.identity, new Vector3(1.1f, 1.1f, 5.2f), pal.WoodOak, true);
            CreateBox("EspressoMachine", cafe.transform, new Vector3(2.9f, 1.32f, 2.0f), Quaternion.identity, new Vector3(0.55f, 0.45f, 0.85f), pal.ChromeMetal, false);
            CreateBox("CafeSignGold", cafe.transform, new Vector3(-2.62f, 4.35f, 0f), Quaternion.identity, new Vector3(0.14f, 0.58f, 5.6f), pal.GoldGlow, false);

            CreateBox("MeetingTableTop", cafe.transform, new Vector3(-0.7f, 0.78f, -1.2f), Quaternion.identity, new Vector3(1.5f, 0.08f, 1.1f), pal.WoodOak, true);
            CreateBox("MeetingTableBase", cafe.transform, new Vector3(-0.7f, 0.39f, -1.2f), Quaternion.identity, new Vector3(0.24f, 0.78f, 0.24f), pal.DarkSteel, false);
            CreateSimpleChair("ClientChair_E", cafe.transform, new Vector3( 0.3f, 0f, -1.2f), Quaternion.Euler(0f, -90f, 0f), pal.WoodDark, pal.FabricCream);
            CreateSimpleChair("ClientChair_W", cafe.transform, new Vector3(-1.7f, 0f, -1.2f), Quaternion.Euler(0f,  90f, 0f), pal.WoodDark, pal.FabricCream);

            BuildSimpleNpc("Client_NPC", cafe.transform, new Vector3(0.5f, 0.05f, -1.2f), Quaternion.Euler(0f, -90f, 0f), pal.NpcSkin, pal.NpcHair, pal.NpcBlazerNavy, pal.DarkSteel);

            CreatePointLight("CafeWarmLight", cafe.transform, new Vector3(0.2f, 3.3f, 0f), new Color(1f, 0.90f, 0.74f, 1f), 7.5f, 14f);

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

            // Slot 0 inside Phú Đô Home (-150, 0.1, -134) facing kitchen/Linh & front door (+Z)
            // Slots 1 & 2 outside Phú Đô Home at (-156, 0.1, -127) and (-144, 0.1, -127)
            Vector3[] positions =
            {
                new Vector3(-150f, 0.1f, -134f),
                new Vector3(-156f, 0.1f, -127f),
                new Vector3(-144f, 0.1f, -127f)
            };

            Transform[] spawnTransforms = new Transform[positions.Length];
            for (int i = 0; i < positions.Length; i++)
            {
                GameObject sp = new GameObject($"SpawnPoint_{i}");
                sp.transform.SetParent(nmGo.transform, false);
                sp.transform.position = positions[i];
                sp.transform.rotation = Quaternion.identity;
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
            systemsGo.AddComponent<GoldmoonLaptopUI>();
            systemsGo.AddComponent<SimulatorHudOverlay>();
            systemsGo.AddComponent<LedPhotoCaptureController>();
            systemsGo.AddComponent<WorldWaypointBeacon>();

            RushHourTrafficController traffic = systemsGo.AddComponent<RushHourTrafficController>();

            // Multi-lane West Hanoi corridor polylines:
            // - Northbound ground: Phạm Hùng (X=+10.5) -> Mai Dịch -> Phạm Văn Đồng -> Hoàng Quốc Việt Eastbound (Z=+360)
            // - Southbound ground: Hoàng Quốc Việt Westbound (Z=+370) -> Phạm Văn Đồng -> Mai Dịch -> Phạm Hùng (X=-10.5) -> Mễ Trì/Đình Thôn
            // - Overhead Vành Đai 3 expressway: centered X=0 at Y=9.55f (controller auto-runs two-way express sedans at X=+-2.65f!)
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

            traffic.ConfigureHanoiCorridor(northboundLane, southboundLane, overheadViaductLane);
            EditorUtility.SetDirty(traffic);
        }

        // ------------------------------------------------------------------
        // 12. 3 Tinted Minimalist Scooters Outside Phú Đô Home Facing +Z
        // ------------------------------------------------------------------

        private static void BuildSceneScooters(GameObject scooterPrefab)
        {
            GameObject scootersRoot = new GameObject("Scooters");

            (string name, Vector3 pos, Color color, string matAssetName)[] specs =
            {
                ("Scooter_PearlWhite", new Vector3(-153.5f, 0f, -121f), new Color(0.95f, 0.95f, 0.93f, 1f), "ScooterPaint_PearlWhite.mat"),
                ("Scooter_SageMint", new Vector3(-150.0f, 0f, -121f), new Color(0.62f, 0.80f, 0.72f, 1f), "ScooterPaint_SageMint.mat"),
                ("Scooter_TerracottaCoral", new Vector3(-146.5f, 0f, -121f), new Color(0.88f, 0.46f, 0.36f, 1f), "ScooterPaint_TerracottaCoral.mat")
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
                    SerializedObject so = new SerializedObject(scooter);
                    SerializedProperty colorProp = so.FindProperty("bodyColor");
                    if (colorProp != null)
                    {
                        colorProp.colorValue = spec.color;
                    }
                    so.ApplyModifiedPropertiesWithoutUndo();
                }

                Material paintMat = CreateOrUpdateLitMaterial(ScooterMaterialsDir + "/" + spec.matAssetName, spec.color, 0.08f, 0.62f);
                ScooterRigRefs rig = instance.GetComponent<ScooterRigRefs>();
                if (rig != null && rig.AdditionalPaintRenderers != null)
                {
                    for (int r = 0; r < rig.AdditionalPaintRenderers.Length; r++)
                    {
                        if (rig.AdditionalPaintRenderers[r] != null)
                        {
                            rig.AdditionalPaintRenderers[r].sharedMaterial = paintMat;
                        }
                    }
                }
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

            // Framed outside Phú Đô Home showing the cozy porch, all 3 minimalist scooters,
            // Làng Phú Đô village gate, and Sân Mỹ Đình / West Hanoi skyline ahead!
            camGo.transform.position = new Vector3(-158.0f, 4.6f, -128.5f);
            camGo.transform.LookAt(new Vector3(-150.0f, 3.8f, -92.0f));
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
                TileBath = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/TileBath.mat", new Color(0.82f, 0.90f, 0.92f, 1f), 0.04f, 0.58f),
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
                LedScreenBaseEmerald = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/LedScreenEmerald.mat", new Color(0.55f, 0.95f, 0.78f, 1f), 0.05f, 0.75f, new Color(0.24f, 0.90f, 0.62f, 1f) * 1.9f)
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

        private static void BuildSimpleNpc(
            string name,
            Transform parent,
            Vector3 localPos,
            Quaternion localRot,
            Material skinMat,
            Material hairMat,
            Material outfitMat,
            Material pantsMat)
        {
            GameObject npc = new GameObject(name);
            npc.transform.SetParent(parent, false);
            npc.transform.localPosition = localPos;
            npc.transform.localRotation = localRot;

            CreateDecorativePrimitive(PrimitiveType.Capsule, "Legs", npc.transform, new Vector3(0f, 0.45f, 0f), Quaternion.identity, new Vector3(0.32f, 0.44f, 0.28f), pantsMat);
            CreateDecorativePrimitive(PrimitiveType.Capsule, "Torso", npc.transform, new Vector3(0f, 1.02f, 0f), Quaternion.identity, new Vector3(0.40f, 0.38f, 0.30f), outfitMat);
            CreateDecorativePrimitive(PrimitiveType.Sphere, "Head", npc.transform, new Vector3(0f, 1.46f, 0f), Quaternion.identity, new Vector3(0.26f, 0.28f, 0.26f), skinMat);
            CreateDecorativePrimitive(PrimitiveType.Sphere, "Hair", npc.transform, new Vector3(0f, 1.50f, -0.02f), Quaternion.identity, new Vector3(0.28f, 0.26f, 0.28f), hairMat);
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
