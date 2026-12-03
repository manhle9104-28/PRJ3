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
    /// Builds the complete sunlit URP 3D Hanoi Goldmoon Media DOOH LED Sales & Life Simulator world
    /// in Assets/Scenes/SampleScene.unity while preserving 3-player NGO co-op, 3 minimalist scooters,
    /// and the existing PF_Tower789_Shell.prefab landmark at 147 Hoàng Quốc Việt.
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

            // 1. Ground & Road Network + Rush-Hour Corridor Waypoints
            BuildGroundAndRoads(worldRoot.transform, pal, out Transform[] trafficWaypoints);

            // 2. Home Apartment & Linh anchor points
            BuildHomeApartment(worldRoot.transform, pal, out Transform homeKitchenPt, out Transform homeDiningPt, out Transform homeDoorPt);

            // 3. Dinh Thon Workplace & drop-off anchor
            BuildDinhThonWorkplace(worldRoot.transform, pal, out Transform dinhThonWaitPt);

            // 4. Tower 789 (147 Hoang Quoc Viet) + Walk-in Ground Floor Reception & Elevator Lobby
            BuildTower789AndGroundLobby(worldRoot.transform, pal, out Transform groundLobbySpawn);

            // 5. Goldmoon Media Floor 18 Panoramic Glass Office (elevated at (200, 64, 152))
            BuildFloor18GoldmoonOffice(worldRoot.transform, pal, out Transform floor18LobbySpawn);

            // 6. Client Meeting Cafe
            BuildClientMeetingCafe(worldRoot.transform, pal);

            // 7. 4 Glowing Goldmoon DOOH LED Billboards
            BuildFourLedBillboards(worldRoot.transform, pal);

            // 8. Hanoi Urban Context (minimalist buildings, trees, streetlamps)
            BuildHanoiCityContext(worldRoot.transform, pal);

            // 9. Linh Companion NPC wired to all 4 daily anchors
            BuildLinhCompanion(worldRoot.transform, homeKitchenPt, homeDiningPt, homeDoorPt, dinhThonWaitPt);

            // 10. NetworkManager, CoopSessionManager, CoopSpawnPoints (slot 0 Home, slots 1-2 outside Home)
            BuildNetworkManager(playerPrefab, prefabsList);

            // 11. GameSystems (Input, HUD, GoldmoonGameState, Laptop UI, Simulator HUD, LED Photo Capture, Waypoint Beacon, Rush Hour Traffic)
            BuildGameSystems(trafficWaypoints);

            // 12. 3 Tinted Minimalist Scooters parked right outside Home facing +Z
            BuildSceneScooters(scooterPrefab);

            // 13. Dramatic Fallback Main Camera framing Home, 3 Scooters, Avenue, and Tower 789
            BuildFallbackCamera();

            // Register Floor 18 anchors right away as well (InteractableStation.OnEnable also registers at runtime)
            Floor18TeleportRegistry.RegisterAnchors(groundLobbySpawn, floor18LobbySpawn);

            EditorSceneManager.MarkSceneDirty(scene);
            EnsureSceneInBuildSettings(ScenePath);
            bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();

            // Re-open the saved scene (now with valid buildIndex & persistent GlobalObjectIds)
            // and run NetworkObject.OnValidate() so each scene-placed scooter gets a unique GlobalObjectIdHash!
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
                ? $"Built Hanoi Goldmoon Simulator World in {ScenePath} | Stations: {stationCount} | Scooters: {scooterCount} | Tower789: (0,0,152) | Floor18: (200,64,152)."
                : $"WARNING: World built, but failed to save {ScenePath}.";
        }

        // ------------------------------------------------------------------
        // Prefabs & NetworkPrefabsList (matching TestArenaSceneBuilder reliability)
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
                if (skyMat.HasProperty("_AtmosphereThickness")) skyMat.SetFloat("_AtmosphereThickness", 0.82f);
                if (skyMat.HasProperty("_SkyTint")) skyMat.SetColor("_SkyTint", new Color(0.50f, 0.74f, 0.97f, 1f));
                if (skyMat.HasProperty("_GroundColor")) skyMat.SetColor("_GroundColor", new Color(0.84f, 0.81f, 0.76f, 1f));
                if (skyMat.HasProperty("_Exposure")) skyMat.SetFloat("_Exposure", 1.18f);
                EditorUtility.SetDirty(skyMat);
                RenderSettings.skybox = skyMat;
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.78f, 0.88f, 0.99f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.90f, 0.86f, 0.80f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.56f, 0.54f, 0.50f, 1f);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.84f, 0.90f, 0.97f, 1f);
            RenderSettings.fogStartDistance = 175f;
            RenderSettings.fogEndDistance = 460f;

            // Warm sunlit Hanoi directional sun
            GameObject lightGo = new GameObject("Directional Light");
            Light sun = lightGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.96f, 0.89f, 1f);
            sun.intensity = 1.15f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.62f;
            lightGo.transform.rotation = Quaternion.Euler(44f, -32f, 0f);
            RenderSettings.sun = sun;

            // URP Global Volume: ACES Tonemapping + Bloom for crisp daylight & glowing LED screens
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
        // 1. Ground & Road Network + Rush Hour Traffic Waypoints
        // ------------------------------------------------------------------

        private static void BuildGroundAndRoads(Transform parent, WorldPalette pal, out Transform[] trafficWaypoints)
        {
            GameObject groundRoot = new GameObject("GroundAndRoads");
            groundRoot.transform.SetParent(parent, false);

            // 340x340 base ground plane (top strictly at Y = 0.000, single smooth BoxCollider)
            CreateBox("GroundBase_340x340", groundRoot.transform, new Vector3(0f, -0.25f, 55f), Quaternion.identity, new Vector3(340f, 0.5f, 340f), pal.GroundPlaza, true);

            // Soft urban green park lawn patches bordering the boulevards (Y = 0.006, visual-only)
            CreateBox("Lawn_SW", groundRoot.transform, new Vector3(-38f, 0.004f, 15f), Quaternion.identity, new Vector3(54f, 0.008f, 52f), pal.GrassLawn, false);
            CreateBox("Lawn_NW", groundRoot.transform, new Vector3(-30f, 0.004f, 74f), Quaternion.identity, new Vector3(34f, 0.008f, 30f), pal.GrassLawn, false);
            CreateBox("Lawn_NE", groundRoot.transform, new Vector3(30f, 0.004f, 74f), Quaternion.identity, new Vector3(34f, 0.008f, 30f), pal.GrassLawn, false);
            CreateBox("Lawn_SE", groundRoot.transform, new Vector3(28f, 0.004f, 28f), Quaternion.identity, new Vector3(36f, 0.008f, 26f), pal.GrassLawn, false);

            GameObject roads = new GameObject("RoadNetwork");
            roads.transform.SetParent(groundRoot.transform, false);

            // Main N-S Avenue: Home Apron (Z=-11) -> Central Crossroads (Z=50) -> Tower 789 Forecourt (Z=124)
            // Width 14m (X in [-7, +7]), Y = 0.014 (top = 0.024)
            CreateBox("Ave_HoangQuocViet_NS", roads.transform, new Vector3(0f, 0.014f, 56.5f), Quaternion.identity, new Vector3(14f, 0.02f, 135f), pal.RoadAsphalt, false);

            // Main E-W Avenue: Dinh Thon (X=-74) -> Central Crossroads (0, 50) -> Client Cafe (X=68)
            // Width 13m (Z in [43.5, 56.5]), Y = 0.011 (top = 0.021, 3mm below N-S to prevent z-fighting!)
            CreateBox("Ave_DinhThonToCafe_EW", roads.transform, new Vector3(-3f, 0.011f, 50f), Quaternion.identity, new Vector3(142f, 0.02f, 13f), pal.RoadAsphalt, false);

            // LED Landmark Loop Connectors:
            // North E-W connector (Smart City X=-52 <-> HQV X=0 <-> Royal City X=58 at Z=96)
            CreateBox("Loop_North_EW", roads.transform, new Vector3(3f, 0.011f, 96f), Quaternion.identity, new Vector3(118f, 0.02f, 10f), pal.RoadAsphalt, false);
            // West N-S connector (Dinh Thon/Crossroads west arm X=-52 from Z=50 to Z=96)
            CreateBox("Loop_West_NS", roads.transform, new Vector3(-52f, 0.014f, 73f), Quaternion.identity, new Vector3(10f, 0.02f, 52f), pal.RoadAsphalt, false);
            // East N-S connector (Ocean Park Z=10 <-> Cafe Z=50 <-> Royal City Z=96 at X=54)
            CreateBox("Loop_East_NS", roads.transform, new Vector3(54f, 0.014f, 53f), Quaternion.identity, new Vector3(10f, 0.02f, 92f), pal.RoadAsphalt, false);
            // South E-W connector (HQV X=0 <-> Ocean Park X=54 at Z=10)
            CreateBox("Loop_South_EW", roads.transform, new Vector3(27f, 0.011f, 10f), Quaternion.identity, new Vector3(58f, 0.02f, 10f), pal.RoadAsphalt, false);

            // Home Scooter Parking Apron (warm sandstone/concrete pavers, Y=0.016, flush before road)
            CreateBox("HomeParkingApron", roads.transform, new Vector3(0f, 0.016f, -15f), Quaternion.identity, new Vector3(18f, 0.02f, 9.5f), pal.SidewalkStone, false);

            // Tower 789 Grand Forecourt Plaza
            CreateBox("Tower789Forecourt", roads.transform, new Vector3(0f, 0.016f, 134f), Quaternion.identity, new Vector3(44f, 0.02f, 24f), pal.SidewalkStone, false);

            // White dashed centerlines & intersection crosswalks (Y = 0.028, cleanly above all asphalt)
            GameObject markings = new GameObject("LaneMarkings");
            markings.transform.SetParent(roads.transform, false);

            // N-S avenue dashes
            for (float z = -6f; z <= 119f; z += 5.0f)
            {
                if (Mathf.Abs(z - 50f) < 8.5f || Mathf.Abs(z - 96f) < 6.5f || Mathf.Abs(z - 10f) < 6.5f)
                {
                    continue;
                }
                CreateBox($"Dash_NS_{z:F0}", markings.transform, new Vector3(0f, 0.028f, z), Quaternion.identity, new Vector3(0.22f, 0.004f, 2.4f), pal.LaneDashWhite, false);
            }

            // E-W avenue dashes
            for (float x = -66f; x <= 60f; x += 5.0f)
            {
                if (Mathf.Abs(x) < 9.5f || Mathf.Abs(x + 52f) < 6.5f || Mathf.Abs(x - 54f) < 6.5f)
                {
                    continue;
                }
                CreateBox($"Dash_EW_{x:F0}", markings.transform, new Vector3(x, 0.028f, 50f), Quaternion.identity, new Vector3(2.4f, 0.004f, 0.22f), pal.LaneDashWhite, false);
            }

            // Loop dashes (North & South E-W, East & West N-S)
            for (float x = -44f; x <= 48f; x += 6.0f)
            {
                if (Mathf.Abs(x) < 9f) continue;
                CreateBox($"Dash_LoopN_{x:F0}", markings.transform, new Vector3(x, 0.028f, 96f), Quaternion.identity, new Vector3(2.4f, 0.004f, 0.18f), pal.LaneDashWhite, false);
            }
            for (float x = 10f; x <= 46f; x += 6.0f)
            {
                CreateBox($"Dash_LoopS_{x:F0}", markings.transform, new Vector3(x, 0.028f, 10f), Quaternion.identity, new Vector3(2.4f, 0.004f, 0.18f), pal.LaneDashWhite, false);
            }
            for (float z = 18f; z <= 88f; z += 6.0f)
            {
                if (Mathf.Abs(z - 50f) < 8.5f) continue;
                CreateBox($"Dash_LoopE_{z:F0}", markings.transform, new Vector3(54f, 0.028f, z), Quaternion.identity, new Vector3(0.18f, 0.004f, 2.4f), pal.LaneDashWhite, false);
            }
            for (float z = 58f; z <= 88f; z += 6.0f)
            {
                CreateBox($"Dash_LoopW_{z:F0}", markings.transform, new Vector3(-52f, 0.028f, z), Quaternion.identity, new Vector3(0.18f, 0.004f, 2.4f), pal.LaneDashWhite, false);
            }

            // Zebra crosswalk stripes at Central Crossroads (0, 50)
            for (int i = -3; i <= 3; i++)
            {
                CreateBox($"Crosswalk_N_{i}", markings.transform, new Vector3(i * 1.6f, 0.028f, 58.2f), Quaternion.identity, new Vector3(0.65f, 0.004f, 2.8f), pal.LaneDashWhite, false);
                CreateBox($"Crosswalk_S_{i}", markings.transform, new Vector3(i * 1.6f, 0.028f, 41.8f), Quaternion.identity, new Vector3(0.65f, 0.004f, 2.8f), pal.LaneDashWhite, false);
                CreateBox($"Crosswalk_W_{i}", markings.transform, new Vector3(-8.8f, 0.028f, 50f + i * 1.5f), Quaternion.identity, new Vector3(2.8f, 0.004f, 0.65f), pal.LaneDashWhite, false);
                CreateBox($"Crosswalk_E_{i}", markings.transform, new Vector3(8.8f, 0.028f, 50f + i * 1.5f), Quaternion.identity, new Vector3(2.8f, 0.004f, 0.65f), pal.LaneDashWhite, false);
            }

            // Raised Sidewalks (visual-only low trim Y = 0.045 so scooters glide over without snagging)
            GameObject sidewalks = new GameObject("Sidewalks");
            sidewalks.transform.SetParent(roads.transform, false);

            // Along N-S Avenue (South leg Z in [-10, 42] & North leg Z in [58, 122])
            CreateBox("Sidewalk_NS_SW", sidewalks.transform, new Vector3(-8.5f, 0.045f, 16f), Quaternion.identity, new Vector3(2.6f, 0.09f, 52f), pal.SidewalkStone, false);
            CreateBox("Sidewalk_NS_SE_S", sidewalks.transform, new Vector3(8.5f, 0.045f, -2f), Quaternion.identity, new Vector3(2.6f, 0.09f, 14f), pal.SidewalkStone, false);
            CreateBox("Sidewalk_NS_SE_N", sidewalks.transform, new Vector3(8.5f, 0.045f, 29f), Quaternion.identity, new Vector3(2.6f, 0.09f, 26f), pal.SidewalkStone, false);
            CreateBox("Sidewalk_NS_NW_S", sidewalks.transform, new Vector3(-8.5f, 0.045f, 74f), Quaternion.identity, new Vector3(2.6f, 0.09f, 32f), pal.SidewalkStone, false);
            CreateBox("Sidewalk_NS_NW_N", sidewalks.transform, new Vector3(-8.5f, 0.045f, 112f), Quaternion.identity, new Vector3(2.6f, 0.09f, 20f), pal.SidewalkStone, false);
            CreateBox("Sidewalk_NS_NE_S", sidewalks.transform, new Vector3(8.5f, 0.045f, 74f), Quaternion.identity, new Vector3(2.6f, 0.09f, 32f), pal.SidewalkStone, false);
            CreateBox("Sidewalk_NS_NE_N", sidewalks.transform, new Vector3(8.5f, 0.045f, 112f), Quaternion.identity, new Vector3(2.6f, 0.09f, 20f), pal.SidewalkStone, false);

            // Along E-W Avenue (West leg X in [-66, -10] & East leg X in [10, 58])
            CreateBox("Sidewalk_EW_WS", sidewalks.transform, new Vector3(-38f, 0.045f, 42.2f), Quaternion.identity, new Vector3(56f, 0.09f, 2.4f), pal.SidewalkStone, false);
            CreateBox("Sidewalk_EW_WN", sidewalks.transform, new Vector3(-28f, 0.045f, 57.8f), Quaternion.identity, new Vector3(36f, 0.09f, 2.4f), pal.SidewalkStone, false);
            CreateBox("Sidewalk_EW_ES", sidewalks.transform, new Vector3(30f, 0.045f, 42.2f), Quaternion.identity, new Vector3(36f, 0.09f, 2.4f), pal.SidewalkStone, false);
            CreateBox("Sidewalk_EW_EN", sidewalks.transform, new Vector3(30f, 0.045f, 57.8f), Quaternion.identity, new Vector3(36f, 0.09f, 2.4f), pal.SidewalkStone, false);

            // Rush-Hour Traffic Corridor Waypoints: Tower 789 <-> Central Crossroads <-> Dinh Thon
            GameObject wpRoot = new GameObject("RushHourCorridorWaypoints");
            wpRoot.transform.SetParent(groundRoot.transform, false);

            Vector3[] wpCoords =
            {
                new Vector3(0f, 0f, 118f),
                new Vector3(0f, 0f, 92f),
                new Vector3(0f, 0f, 66f),
                new Vector3(-4f, 0f, 50f),
                new Vector3(-32f, 0f, 50f),
                new Vector3(-60f, 0f, 50f)
            };

            trafficWaypoints = new Transform[wpCoords.Length];
            for (int i = 0; i < wpCoords.Length; i++)
            {
                GameObject wp = new GameObject($"TrafficWP_{i}");
                wp.transform.SetParent(wpRoot.transform, false);
                wp.transform.position = wpCoords[i];
                trafficWaypoints[i] = wp.transform;
            }
        }

        // ------------------------------------------------------------------
        // 2. Home Apartment at (0, 0, -25)
        // ------------------------------------------------------------------

        private static void BuildHomeApartment(
            Transform parent,
            WorldPalette pal,
            out Transform homeKitchenPoint,
            out Transform homeDiningPoint,
            out Transform homeDoorPoint)
        {
            GameObject home = new GameObject("HomeApartment");
            home.transform.SetParent(parent, false);
            home.transform.position = new Vector3(0f, 0f, -25f);

            // Footprint: X in [-5.6, +5.6] (11.2m), Z local in [-5.2, +5.2] (world Z -30.2 to -19.8), ceiling Y = 3.5m
            // Warm interior oak floor (visual-only at Y=0.025, flush with ground collider)
            CreateBox("InteriorFloor", home.transform, new Vector3(0f, 0.022f, 0f), Quaternion.identity, new Vector3(11.0f, 0.04f, 10.2f), pal.WoodFloorWarm, false);
            // Bathroom tiled floor zone
            CreateBox("BathroomTileFloor", home.transform, new Vector3(3.8f, 0.028f, 2.8f), Quaternion.identity, new Vector3(3.2f, 0.04f, 3.8f), pal.TileBath, false);

            // Outer walls (colliders enabled; wide 3.2m open front entrance facing +Z at local Z = +5.1!)
            CreateBox("Wall_Back", home.transform, new Vector3(0f, 1.75f, -5.1f), Quaternion.identity, new Vector3(11.4f, 3.5f, 0.25f), pal.WallCream, true);
            CreateBox("Wall_Left", home.transform, new Vector3(-5.55f, 1.75f, 0f), Quaternion.identity, new Vector3(0.25f, 3.5f, 10.4f), pal.WallCream, true);
            CreateBox("Wall_Right", home.transform, new Vector3(5.55f, 1.75f, 0f), Quaternion.identity, new Vector3(0.25f, 3.5f, 10.4f), pal.WallCream, true);

            // Front wall left & right of open entrance (opening X in [-1.7, +1.7], height 2.75m!)
            CreateBox("Wall_FrontLeft", home.transform, new Vector3(-3.65f, 1.75f, 5.1f), Quaternion.identity, new Vector3(3.9f, 3.5f, 0.25f), pal.WallPlasterWarm, true);
            CreateBox("Wall_FrontRight", home.transform, new Vector3(3.65f, 1.75f, 5.1f), Quaternion.identity, new Vector3(3.9f, 3.5f, 0.25f), pal.WallPlasterWarm, true);
            CreateBox("Wall_FrontHeader", home.transform, new Vector3(0f, 3.12f, 5.1f), Quaternion.identity, new Vector3(3.6f, 0.76f, 0.28f), pal.WallPlasterWarm, true);

            // Warm wood doorway frame & cozy front porch awning
            CreateBox("DoorFrame_L", home.transform, new Vector3(-1.72f, 1.38f, 5.12f), Quaternion.identity, new Vector3(0.14f, 2.76f, 0.34f), pal.WoodDark, false);
            CreateBox("DoorFrame_R", home.transform, new Vector3(1.72f, 1.38f, 5.12f), Quaternion.identity, new Vector3(0.14f, 2.76f, 0.34f), pal.WoodDark, false);
            CreateBox("DoorFrame_Top", home.transform, new Vector3(0f, 2.74f, 5.12f), Quaternion.identity, new Vector3(3.58f, 0.14f, 0.34f), pal.WoodDark, false);
            CreateBox("PorchAwning", home.transform, new Vector3(0f, 3.05f, 5.95f), Quaternion.Euler(8f, 0f, 0f), new Vector3(5.4f, 0.14f, 1.7f), pal.RoofTerracotta, false);

            // Front decorative windows (left & right)
            CreateBox("FrontWindow_L", home.transform, new Vector3(-3.7f, 1.7f, 5.24f), Quaternion.identity, new Vector3(1.8f, 1.3f, 0.05f), pal.GlassTintBlue, false);
            CreateBox("FrontWindow_R", home.transform, new Vector3(3.7f, 1.7f, 5.24f), Quaternion.identity, new Vector3(1.8f, 1.3f, 0.05f), pal.GlassTintBlue, false);

            // Roof & modern Hanoi townhouse upper facade crown (looks charming from outside!)
            CreateBox("RoofSlab", home.transform, new Vector3(0f, 3.60f, 0f), Quaternion.identity, new Vector3(11.8f, 0.24f, 10.8f), pal.WallCream, true);
            CreateBox("RoofTrimCoral", home.transform, new Vector3(0f, 3.92f, 5.28f), Quaternion.identity, new Vector3(11.8f, 0.42f, 0.22f), pal.RoofTerracotta, false);
            // Stylized 2nd floor decorative block above apartment (visual architectural character)
            CreateBox("UpperStory_Facade", home.transform, new Vector3(0f, 5.4f, -0.4f), Quaternion.identity, new Vector3(10.8f, 3.2f, 9.6f), pal.WallPlasterWarm, false);
            CreateBox("UpperBalcony_Slab", home.transform, new Vector3(0f, 3.85f, 4.9f), Quaternion.identity, new Vector3(7.4f, 0.18f, 1.6f), pal.WallCream, false);
            CreateBox("UpperBalcony_Rail", home.transform, new Vector3(0f, 4.35f, 5.62f), Quaternion.identity, new Vector3(7.4f, 0.85f, 0.08f), pal.GlassClear, false);
            CreateBox("UpperWindow_Center", home.transform, new Vector3(0f, 5.45f, 4.42f), Quaternion.identity, new Vector3(4.6f, 2.0f, 0.08f), pal.GlassTintBlue, false);
            CreateBox("UpperRoofCap", home.transform, new Vector3(0f, 7.12f, -0.4f), Quaternion.identity, new Vector3(11.4f, 0.26f, 10.2f), pal.RoofTerracotta, false);

            // Warm interior ceiling lights
            CreatePointLight("HomeWarmLight_Main", home.transform, new Vector3(-0.5f, 3.1f, 0.5f), new Color(1f, 0.94f, 0.84f, 1f), 7.5f, 14f);
            CreatePointLight("HomeWarmLight_Bed", home.transform, new Vector3(3.2f, 3.0f, -2.5f), new Color(1f, 0.90f, 0.76f, 1f), 5.0f, 10f);

            // Half-height decorative bathroom partition
            CreateBox("BathPartition", home.transform, new Vector3(2.15f, 1.45f, 2.8f), Quaternion.identity, new Vector3(0.14f, 2.9f, 3.4f), pal.WallCream, true);

            // ---- Station 1: Kitchen Stove + Frying Pan + Sausages (local (-4.2, 0, 3.1)) ----
            GameObject kitchenGo = new GameObject("Station_KitchenStove");
            kitchenGo.transform.SetParent(home.transform, false);
            kitchenGo.transform.localPosition = new Vector3(-4.2f, 0f, 3.2f);
            CreateBox("KitchenCounter", kitchenGo.transform, new Vector3(0f, 0.46f, 0f), Quaternion.identity, new Vector3(1.1f, 0.92f, 2.2f), pal.WallOfficeLight, true);
            CreateBox("StoveTop", kitchenGo.transform, new Vector3(0.05f, 0.935f, 0.1f), Quaternion.identity, new Vector3(0.68f, 0.04f, 0.85f), pal.StoveDark, false);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "FryingPan", kitchenGo.transform, new Vector3(0.05f, 0.98f, 0.1f), Quaternion.identity, new Vector3(0.42f, 0.03f, 0.42f), pal.DarkSteel);
            CreateBox("PanHandle", kitchenGo.transform, new Vector3(0.32f, 1.00f, 0.1f), Quaternion.identity, new Vector3(0.28f, 0.03f, 0.04f), pal.DarkSteel, false);
            // 3 sizzling morning sausages!
            CreateDecorativePrimitive(PrimitiveType.Capsule, "Sausage_1", kitchenGo.transform, new Vector3(-0.02f, 1.01f, 0.02f), Quaternion.Euler(0f, 20f, 90f), new Vector3(0.055f, 0.12f, 0.055f), pal.SausageBrown);
            CreateDecorativePrimitive(PrimitiveType.Capsule, "Sausage_2", kitchenGo.transform, new Vector3(0.06f, 1.01f, 0.12f), Quaternion.Euler(0f, -15f, 90f), new Vector3(0.055f, 0.12f, 0.055f), pal.SausageBrown);
            CreateDecorativePrimitive(PrimitiveType.Capsule, "Sausage_3", kitchenGo.transform, new Vector3(0.11f, 1.01f, 0.21f), Quaternion.Euler(0f, 10f, 90f), new Vector3(0.055f, 0.12f, 0.055f), pal.SausageBrown);
            ConfigureStation(kitchenGo, StationType.KitchenStove, "Bếp nhà — Xúc xích & Cơm tối", 2.8f, false);

            // ---- Station 2: Dish Sink (local (-4.2, 0, 0.2)) ----
            GameObject sinkGo = new GameObject("Station_DishSink");
            sinkGo.transform.SetParent(home.transform, false);
            sinkGo.transform.localPosition = new Vector3(-4.2f, 0f, 0.2f);
            CreateBox("SinkCabinet", sinkGo.transform, new Vector3(0f, 0.46f, 0f), Quaternion.identity, new Vector3(1.1f, 0.92f, 2.0f), pal.WoodOak, true);
            CreateBox("SinkBasin", sinkGo.transform, new Vector3(0.05f, 0.93f, 0f), Quaternion.identity, new Vector3(0.65f, 0.04f, 0.90f), pal.ChromeMetal, false);
            CreateBox("FaucetStem", sinkGo.transform, new Vector3(-0.34f, 1.12f, 0f), Quaternion.identity, new Vector3(0.06f, 0.36f, 0.06f), pal.ChromeMetal, false);
            CreateBox("FaucetSpout", sinkGo.transform, new Vector3(-0.20f, 1.28f, 0f), Quaternion.identity, new Vector3(0.28f, 0.05f, 0.05f), pal.ChromeMetal, false);
            ConfigureStation(sinkGo, StationType.DishSink, "Bồn rửa bát", 2.7f, false);

            // ---- Station 3: Dining Table + 2 Chairs (local (-1.8, 0, -1.6)) ----
            GameObject diningGo = new GameObject("Station_DiningTable");
            diningGo.transform.SetParent(home.transform, false);
            diningGo.transform.localPosition = new Vector3(-1.8f, 0f, -1.6f);
            CreateBox("TableTop", diningGo.transform, new Vector3(0f, 0.78f, 0f), Quaternion.identity, new Vector3(1.55f, 0.08f, 1.05f), pal.WoodOak, true);
            CreateBox("Leg1", diningGo.transform, new Vector3(-0.68f, 0.39f, -0.42f), Quaternion.identity, new Vector3(0.08f, 0.78f, 0.08f), pal.WoodDark, false);
            CreateBox("Leg2", diningGo.transform, new Vector3(0.68f, 0.39f, -0.42f), Quaternion.identity, new Vector3(0.08f, 0.78f, 0.08f), pal.WoodDark, false);
            CreateBox("Leg3", diningGo.transform, new Vector3(-0.68f, 0.39f, 0.42f), Quaternion.identity, new Vector3(0.08f, 0.78f, 0.08f), pal.WoodDark, false);
            CreateBox("Leg4", diningGo.transform, new Vector3(0.68f, 0.39f, 0.42f), Quaternion.identity, new Vector3(0.08f, 0.78f, 0.08f), pal.WoodDark, false);
            // 2 dining chairs
            CreateSimpleChair("Chair_A", diningGo.transform, new Vector3(0f, 0f, -0.82f), Quaternion.identity, pal.WoodDark, pal.FabricCream);
            CreateSimpleChair("Chair_B", diningGo.transform, new Vector3(0f, 0f, 0.82f), Quaternion.Euler(0f, 180f, 0f), pal.WoodDark, pal.FabricCream);
            // Plates on table
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "Plate_A", diningGo.transform, new Vector3(-0.35f, 0.835f, 0f), Quaternion.identity, new Vector3(0.28f, 0.015f, 0.28f), pal.FabricCream);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "Plate_B", diningGo.transform, new Vector3(0.35f, 0.835f, 0f), Quaternion.identity, new Vector3(0.28f, 0.015f, 0.28f), pal.FabricCream);
            ConfigureStation(diningGo, StationType.DiningTable, "Bàn ăn cùng Linh", 2.8f, false);

            // ---- Station 4: Bathroom Sink / Shower Nook (local (3.8, 0, 2.8)) ----
            GameObject bathGo = new GameObject("Station_BathroomSink");
            bathGo.transform.SetParent(home.transform, false);
            bathGo.transform.localPosition = new Vector3(3.8f, 0f, 2.8f);
            CreateBox("Vanity", bathGo.transform, new Vector3(1.05f, 0.44f, 0f), Quaternion.identity, new Vector3(0.65f, 0.88f, 1.35f), pal.WallOfficeLight, true);
            CreateBox("WashBasin", bathGo.transform, new Vector3(1.00f, 0.90f, 0f), Quaternion.identity, new Vector3(0.45f, 0.06f, 0.65f), pal.FabricCream, false);
            CreateBox("Mirror", bathGo.transform, new Vector3(1.36f, 1.65f, 0f), Quaternion.identity, new Vector3(0.04f, 0.95f, 0.85f), pal.GlassTintBlue, false);
            CreateBox("ShowerGlass", bathGo.transform, new Vector3(0.2f, 1.15f, 1.15f), Quaternion.identity, new Vector3(1.6f, 2.2f, 0.06f), pal.GlassClear, false);
            CreateBox("ShowerHeadPipe", bathGo.transform, new Vector3(1.25f, 1.8f, 1.6f), Quaternion.identity, new Vector3(0.06f, 1.1f, 0.06f), pal.ChromeMetal, false);
            ConfigureStation(bathGo, StationType.BathroomSink, "Phòng tắm — Đánh răng & Tắm rửa", 2.8f, false);

            // ---- Station 5: Cozy Double Bed (local (3.2, 0, -3.1)) ----
            GameObject bedGo = new GameObject("Station_Bed");
            bedGo.transform.SetParent(home.transform, false);
            bedGo.transform.localPosition = new Vector3(3.2f, 0f, -3.1f);
            CreateBox("BedFrame", bedGo.transform, new Vector3(0f, 0.22f, 0f), Quaternion.identity, new Vector3(2.15f, 0.44f, 2.35f), pal.WoodOak, true);
            CreateBox("Headboard", bedGo.transform, new Vector3(0f, 0.82f, -1.12f), Quaternion.identity, new Vector3(2.20f, 1.10f, 0.14f), pal.WoodDark, false);
            CreateBox("Mattress", bedGo.transform, new Vector3(0f, 0.50f, 0.02f), Quaternion.identity, new Vector3(2.00f, 0.22f, 2.15f), pal.FabricCream, false);
            CreateBox("BlanketCoral", bedGo.transform, new Vector3(0f, 0.56f, 0.40f), Quaternion.identity, new Vector3(2.04f, 0.14f, 1.32f), pal.FabricCoral, false);
            CreateBox("Pillow_L", bedGo.transform, new Vector3(-0.48f, 0.68f, -0.78f), Quaternion.identity, new Vector3(0.68f, 0.16f, 0.42f), pal.FabricCream, false);
            CreateBox("Pillow_R", bedGo.transform, new Vector3(0.48f, 0.68f, -0.78f), Quaternion.identity, new Vector3(0.68f, 0.16f, 0.42f), pal.FabricCream, false);
            // Bedside nightstand & warm lamp
            CreateBox("Nightstand", bedGo.transform, new Vector3(-1.42f, 0.28f, -0.82f), Quaternion.identity, new Vector3(0.55f, 0.56f, 0.55f), pal.WoodDark, false);
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "LampShade", bedGo.transform, new Vector3(-1.42f, 0.80f, -0.82f), Quaternion.identity, new Vector3(0.28f, 0.24f, 0.28f), pal.GoldGlow);
            ConfigureStation(bedGo, StationType.Bed, "Giường ngủ", 2.9f, false);

            // ---- Linh Anchor Transforms ----
            homeKitchenPoint = CreateAnchor("Linh_HomeKitchenPoint", home.transform, new Vector3(-3.0f, 0.03f, 3.2f), Quaternion.Euler(0f, -90f, 0f));
            homeDiningPoint = CreateAnchor("Linh_HomeDiningPoint", home.transform, new Vector3(-0.7f, 0.03f, -1.6f), Quaternion.Euler(0f, -90f, 0f));
            homeDoorPoint = CreateAnchor("Linh_HomeDoorPoint", home.transform, new Vector3(1.6f, 0.03f, 7.6f), Quaternion.identity);
        }

        // ------------------------------------------------------------------
        // 3. Dinh Thon Workplace at (-72, 0, 50)
        // ------------------------------------------------------------------

        private static void BuildDinhThonWorkplace(Transform parent, WorldPalette pal, out Transform dinhThonWaitPoint)
        {
            GameObject root = new GameObject("DinhThonWorkplace");
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(-72f, 0f, 50f);

            // Drop-off concrete bay right beside the E-W avenue
            CreateBox("DropOffBay", root.transform, new Vector3(3.5f, 0.018f, 0f), Quaternion.identity, new Vector3(9f, 0.02f, 16f), pal.SidewalkStone, false);

            // Stylized modern office block (back from road so player pulls straight up)
            CreateBox("OfficeMainBlock", root.transform, new Vector3(-8.5f, 6.5f, 0f), Quaternion.identity, new Vector3(12f, 13f, 18f), pal.WallOfficeLight, true);
            CreateBox("OfficeAccentBand", root.transform, new Vector3(-2.45f, 9.5f, 0f), Quaternion.identity, new Vector3(0.25f, 1.4f, 17.5f), pal.FabricMint, false);
            CreateBox("OfficeGlassCurtain", root.transform, new Vector3(-2.40f, 5.2f, 0f), Quaternion.identity, new Vector3(0.18f, 6.2f, 13.5f), pal.GlassTintBlue, false);
            CreateBox("OfficeRoofCap", root.transform, new Vector3(-8.5f, 13.25f, 0f), Quaternion.identity, new Vector3(12.6f, 0.5f, 18.6f), pal.DarkSteel, false);

            // Entrance canopy facing +X toward drop-off bay
            CreateBox("EntranceCanopy", root.transform, new Vector3(-0.6f, 3.6f, 0f), Quaternion.identity, new Vector3(4.2f, 0.24f, 7.2f), pal.FabricMint, false);
            CreateBox("CanopyPillar_L", root.transform, new Vector3(1.1f, 1.8f, -3.1f), Quaternion.identity, new Vector3(0.28f, 3.6f, 0.28f), pal.DarkSteel, true);
            CreateBox("CanopyPillar_R", root.transform, new Vector3(1.1f, 1.8f, 3.1f), Quaternion.identity, new Vector3(0.28f, 3.6f, 0.28f), pal.DarkSteel, true);

            // Glowing mint signage strip
            CreateBox("SignStrip", root.transform, new Vector3(1.52f, 3.85f, 0f), Quaternion.identity, new Vector3(0.12f, 0.55f, 5.6f), pal.ScannerGlow, false);

            // Station: DinhThonStop (AllowWhileRiding = true, radius 5.5m so player can stop right on scooter!)
            GameObject stopStation = new GameObject("Station_DinhThonStop");
            stopStation.transform.SetParent(root.transform, false);
            stopStation.transform.localPosition = new Vector3(4.8f, 0f, 0f);
            ConfigureStation(stopStation, StationType.DinhThonStop, "Đình Thôn — Chỗ làm của Linh", 5.5f, true);

            // Linh wait point under the canopy facing the drop-off bay
            dinhThonWaitPoint = CreateAnchor("Linh_DinhThonWaitPoint", root.transform, new Vector3(0.2f, 0.03f, -1.6f), Quaternion.Euler(0f, 90f, 0f));
        }

        // ------------------------------------------------------------------
        // 4. Tower 789 (147 Hoang Quoc Viet) + Walk-in Sảnh Lễ Tân Tầng 1
        // ------------------------------------------------------------------

        private static void BuildTower789AndGroundLobby(Transform parent, WorldPalette pal, out Transform groundLobbySpawn)
        {
            GameObject towerGroup = new GameObject("Tower789_147HoangQuocViet");
            towerGroup.transform.SetParent(parent, false);

            // Instantiate existing PF_Tower789_Shell.prefab right at (0, 0, 152)!
            GameObject towerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Tower789PrefabPath);
            if (towerPrefab != null)
            {
                GameObject towerInstance = (GameObject)PrefabUtility.InstantiatePrefab(towerPrefab);
                towerInstance.name = "PF_Tower789_Shell";
                towerInstance.transform.SetParent(towerGroup.transform, true);
                towerInstance.transform.SetPositionAndRotation(new Vector3(0f, 0f, 152f), Quaternion.identity);
            }
            else
            {
                Debug.LogWarning($"[HanoiGoldmoonWorldBuilder] Could not load {Tower789PrefabPath}; creating fallback skyscraper.");
                CreateBox("FallbackTower789", towerGroup.transform, new Vector3(0f, 45f, 152f), Quaternion.identity, new Vector3(28f, 90f, 28f), pal.GlassTintBlue, true);
            }

            // Sleek glass-and-marble walk-in Sảnh Lễ Tân Tầng 1 centered at (0, 0, 130.5)
            // Z spans [125.0, 135.8] — flush against Tower 789 podium south wall (Z = 136.0) with zero collider overlap!
            GameObject lobby = new GameObject("Tower789_GroundLobby");
            lobby.transform.SetParent(towerGroup.transform, false);
            lobby.transform.position = new Vector3(0f, 0f, 130.5f);

            // Polished marble floor (visual at Y=0.025)
            CreateBox("LobbyMarbleFloor", lobby.transform, new Vector3(0f, 0.025f, 0f), Quaternion.identity, new Vector3(15.2f, 0.05f, 10.6f), pal.MarbleFloor, false);

            // Glass side walls & framed grand open entrance facing south (-Z)
            CreateBox("LobbyWall_West", lobby.transform, new Vector3(-7.6f, 2.7f, 0f), Quaternion.identity, new Vector3(0.24f, 5.4f, 10.6f), pal.GlassClear, true);
            CreateBox("LobbyWall_East", lobby.transform, new Vector3(7.6f, 2.7f, 0f), Quaternion.identity, new Vector3(0.24f, 5.4f, 10.6f), pal.GlassClear, true);
            CreateBox("LobbyWall_North", lobby.transform, new Vector3(0f, 2.7f, 5.2f), Quaternion.identity, new Vector3(15.4f, 5.4f, 0.25f), pal.WallOfficeLight, true);

            // Front glass panels leaving wide 6m walk-in entrance (X in [-3.0, +3.0])
            CreateBox("LobbyFront_Left", lobby.transform, new Vector3(-5.3f, 2.7f, -5.2f), Quaternion.identity, new Vector3(4.6f, 5.4f, 0.20f), pal.GlassClear, true);
            CreateBox("LobbyFront_Right", lobby.transform, new Vector3(5.3f, 2.7f, -5.2f), Quaternion.identity, new Vector3(4.6f, 5.4f, 0.20f), pal.GlassClear, true);

            // Sleek architectural roof slab + navy/gold entrance marquee
            CreateBox("LobbyRoof", lobby.transform, new Vector3(0f, 5.55f, 0f), Quaternion.identity, new Vector3(16.0f, 0.34f, 11.4f), pal.DarkSteel, true);
            CreateBox("LobbyMarquee_Navy", lobby.transform, new Vector3(0f, 5.15f, -5.55f), Quaternion.identity, new Vector3(10.8f, 0.95f, 0.45f), pal.WallGoldmoonNavy, false);
            CreateBox("LobbyMarquee_GoldStrip", lobby.transform, new Vector3(0f, 4.72f, -5.78f), Quaternion.identity, new Vector3(10.6f, 0.14f, 0.12f), pal.GoldGlow, false);

            // Warm grand lobby illumination
            CreatePointLight("LobbyLight_Center", lobby.transform, new Vector3(0f, 4.7f, 0f), new Color(1f, 0.97f, 0.90f, 1f), 9.5f, 20f);

            // ---- Reception Counter + NPC Receptionist (West side of lobby) ----
            GameObject receptionGo = new GameObject("Station_Tower789Reception");
            receptionGo.transform.SetParent(lobby.transform, false);
            receptionGo.transform.localPosition = new Vector3(-3.8f, 0f, 0.8f);

            CreateBox("ReceptionDesk_Base", receptionGo.transform, new Vector3(-0.7f, 0.56f, 0f), Quaternion.identity, new Vector3(1.1f, 1.12f, 3.8f), pal.WallGoldmoonNavy, true);
            CreateBox("ReceptionDesk_Top", receptionGo.transform, new Vector3(-0.7f, 1.15f, 0f), Quaternion.identity, new Vector3(1.25f, 0.08f, 4.0f), pal.MarbleFloor, false);
            CreateBox("ReceptionDesk_GoldBar", receptionGo.transform, new Vector3(-0.14f, 0.60f, 0f), Quaternion.identity, new Vector3(0.06f, 0.10f, 3.6f), pal.GoldGlow, false);

            // Procedural NPC Receptionist behind the counter facing +X (into lobby)
            BuildSimpleNpc("Receptionist_NPC", receptionGo.transform, new Vector3(-1.75f, 0.05f, 0f), Quaternion.Euler(0f, 90f, 0f), pal.NpcSkin, pal.NpcHair, pal.NpcUniformCoral, pal.DarkSteel);

            // Place interaction point slightly in front of counter so player walks right up
            GameObject receptionStationObj = new GameObject("ReceptionInteractAnchor");
            receptionStationObj.transform.SetParent(receptionGo.transform, false);
            receptionStationObj.transform.localPosition = new Vector3(0.65f, 0f, 0f);
            ConfigureStation(receptionStationObj, StationType.Tower789Reception, "Lễ tân 789 — Đổi CCCD lấy thẻ T18", 3.6f, false);

            // ---- Elevator Bank (North wall, East side) + GroundLobbySpawn ----
            groundLobbySpawn = CreateAnchor("GroundLobbySpawn", lobby.transform, new Vector3(2.6f, 0.10f, 1.6f), Quaternion.Euler(0f, 180f, 0f));

            GameObject elevGroundGo = new GameObject("Station_ElevatorGroundTo18");
            elevGroundGo.transform.SetParent(lobby.transform, false);
            elevGroundGo.transform.localPosition = new Vector3(2.6f, 0f, 4.4f);

            // Brushed steel & gold elevator doors
            CreateBox("ElevFrame", elevGroundGo.transform, new Vector3(0f, 1.55f, 0.58f), Quaternion.identity, new Vector3(2.8f, 3.1f, 0.24f), pal.WallGoldmoonNavy, false);
            CreateBox("ElevDoor_L", elevGroundGo.transform, new Vector3(-0.62f, 1.40f, 0.50f), Quaternion.identity, new Vector3(1.18f, 2.75f, 0.10f), pal.ChromeMetal, false);
            CreateBox("ElevDoor_R", elevGroundGo.transform, new Vector3(0.62f, 1.40f, 0.50f), Quaternion.identity, new Vector3(1.18f, 2.75f, 0.10f), pal.ChromeMetal, false);
            CreateBox("ElevIndicatorGlow", elevGroundGo.transform, new Vector3(0f, 3.25f, 0.45f), Quaternion.identity, new Vector3(0.85f, 0.24f, 0.08f), pal.GoldGlow, false);
            CreateBox("ElevCardReader", elevGroundGo.transform, new Vector3(-1.55f, 1.25f, 0.46f), Quaternion.identity, new Vector3(0.16f, 0.24f, 0.08f), pal.ScannerGlow, false);

            // CRITICAL: InteractableStation.RegisterElevatorAnchorIfApplicable sets Floor18TeleportRegistry.GroundLobbySpawn
            // from ElevatorGroundTo18.elevatorArrivalAnchor!
            ConfigureStation(elevGroundGo, StationType.ElevatorGroundTo18, "Thang máy Tầng 1 → Tầng 18 Goldmoon", 3.3f, false, arrivalAnchor: groundLobbySpawn);
        }

        // ------------------------------------------------------------------
        // 5. Văn phòng Goldmoon Media – Tầng 18 at (200, 64, 152)
        // ------------------------------------------------------------------

        private static void BuildFloor18GoldmoonOffice(Transform parent, WorldPalette pal, out Transform floor18LobbySpawn)
        {
            GameObject office = new GameObject("GoldmoonMedia_Floor18Office");
            office.transform.SetParent(parent, false);
            office.transform.position = new Vector3(200f, 64f, 152f);

            // 18m (X: -9..+9) x 14m (Z: -7..+7), ceiling at local Y = 4.2m
            // Grounded 17-story glass-and-concrete skyscraper shaft beneath Floor 18 (local Y = -64..0)
            // so the elevated office looks like a real Hanoi office tower on the skyline instead of a floating box!
            CreateBox("TowerShaft_Core", office.transform, new Vector3(0f, -32.25f, 0f), Quaternion.identity, new Vector3(18.6f, 63.5f, 14.6f), pal.GlassTintBlue, false);
            CreateBox("TowerShaft_PierNW", office.transform, new Vector3(-9.15f, -30.0f, 7.15f), Quaternion.identity, new Vector3(0.95f, 68.8f, 0.95f), pal.WallOfficeLight, false);
            CreateBox("TowerShaft_PierNE", office.transform, new Vector3(9.15f, -30.0f, 7.15f), Quaternion.identity, new Vector3(0.95f, 68.8f, 0.95f), pal.WallOfficeLight, false);
            CreateBox("TowerShaft_PierSW", office.transform, new Vector3(-9.15f, -30.0f, -7.15f), Quaternion.identity, new Vector3(0.95f, 68.8f, 0.95f), pal.WallOfficeLight, false);
            CreateBox("TowerShaft_PierSE", office.transform, new Vector3(9.15f, -30.0f, -7.15f), Quaternion.identity, new Vector3(0.95f, 68.8f, 0.95f), pal.WallOfficeLight, false);
            for (int f = 1; f <= 8; f++)
            {
                float bandY = -64f + f * 7.6f;
                CreateBox($"TowerShaft_Band_{f}", office.transform, new Vector3(0f, bandY, 0f), Quaternion.identity, new Vector3(19.0f, 0.45f, 15.0f), pal.WallOfficeLight, false);
            }
            CreateBox("TowerShaft_RoofCrown", office.transform, new Vector3(0f, 4.9f, 0f), Quaternion.identity, new Vector3(19.2f, 0.85f, 15.2f), pal.WallGoldmoonNavy, false);

            // Solid floor slab with top strictly at local Y = 0.0 (world Y = 64.0)
            CreateBox("Floor18_Slab", office.transform, new Vector3(0f, -0.25f, 0f), Quaternion.identity, new Vector3(18.6f, 0.5f, 14.6f), pal.WoodFloorWarm, true);
            CreateBox("Floor18_Ceiling", office.transform, new Vector3(0f, 4.35f, 0f), Quaternion.identity, new Vector3(18.6f, 0.30f, 14.6f), pal.WallOfficeLight, true);

            // North solid corridor wall (elevators + fingerprint scanner) & East Goldmoon Branding Wall
            CreateBox("Wall_North", office.transform, new Vector3(0f, 2.1f, 7.1f), Quaternion.identity, new Vector3(18.4f, 4.2f, 0.28f), pal.WallOfficeLight, true);
            CreateBox("Wall_East_GoldmoonBrand", office.transform, new Vector3(9.1f, 2.1f, 0f), Quaternion.identity, new Vector3(0.28f, 4.2f, 14.4f), pal.WallGoldmoonNavy, true);

            // Goldmoon Media glowing lunar emblem & KPI board on East Branding Wall
            CreateDecorativePrimitive(PrimitiveType.Cylinder, "GoldmoonLogoMoon", office.transform, new Vector3(8.88f, 2.55f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(1.55f, 0.08f, 1.55f), pal.GoldGlow);
            CreateBox("GoldmoonBrandBar_Top", office.transform, new Vector3(8.88f, 3.62f, 0f), Quaternion.identity, new Vector3(0.08f, 0.14f, 6.2f), pal.GoldAccent, false);
            CreateBox("GoldmoonBrandBar_Bot", office.transform, new Vector3(8.88f, 1.48f, 0f), Quaternion.identity, new Vector3(0.08f, 0.14f, 6.2f), pal.GoldAccent, false);
            // Wall KPI Glass Board
            CreateBox("KpiBoard_Frame", office.transform, new Vector3(8.90f, 2.25f, -4.3f), Quaternion.identity, new Vector3(0.08f, 1.75f, 2.8f), pal.DarkSteel, false);
            CreateBox("KpiBoard_Glow", office.transform, new Vector3(8.84f, 2.25f, -4.3f), Quaternion.identity, new Vector3(0.04f, 1.55f, 2.6f), pal.LaptopScreenGlow, false);

            // Panoramic Glass Curtain Walls on WEST (looking out toward Tower 789!) & SOUTH (city view!)
            CreateBox("PanoramicGlass_West", office.transform, new Vector3(-9.1f, 2.1f, 0f), Quaternion.identity, new Vector3(0.14f, 4.2f, 14.2f), pal.GlassClear, true);
            CreateBox("PanoramicGlass_South", office.transform, new Vector3(0f, 2.1f, -7.1f), Quaternion.identity, new Vector3(18.2f, 4.2f, 0.14f), pal.GlassClear, true);

            // Crisp dark aluminum window mullions along panoramic West & South walls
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

            // Bright modern ceiling lighting strips & warm point lights
            CreateBox("CeilingLightPanel_1", office.transform, new Vector3(-3.5f, 4.18f, 1.5f), Quaternion.identity, new Vector3(4.5f, 0.06f, 0.6f), pal.GoldGlow, false);
            CreateBox("CeilingLightPanel_2", office.transform, new Vector3(3.5f, 4.18f, 1.5f), Quaternion.identity, new Vector3(4.5f, 0.06f, 0.6f), pal.GoldGlow, false);
            CreateBox("CeilingLightPanel_3", office.transform, new Vector3(0f, 4.18f, -3.2f), Quaternion.identity, new Vector3(7.0f, 0.06f, 0.6f), pal.GoldGlow, false);
            CreatePointLight("Floor18Light_A", office.transform, new Vector3(-3f, 3.6f, 1f), new Color(1f, 0.98f, 0.94f, 1f), 9.0f, 20f);
            CreatePointLight("Floor18Light_B", office.transform, new Vector3(4f, 3.6f, -1f), new Color(1f, 0.97f, 0.92f, 1f), 9.0f, 20f);

            // ---- Floor18LobbySpawn + Elevator 18 -> Ground (North-West wall) ----
            floor18LobbySpawn = CreateAnchor("Floor18LobbySpawn", office.transform, new Vector3(-4.5f, 0.10f, 4.2f), Quaternion.Euler(0f, 180f, 0f));

            GameObject elev18Go = new GameObject("Station_Elevator18ToGround");
            elev18Go.transform.SetParent(office.transform, false);
            elev18Go.transform.localPosition = new Vector3(-4.5f, 0f, 6.4f);
            CreateBox("Elev18_Frame", elev18Go.transform, new Vector3(0f, 1.55f, 0.48f), Quaternion.identity, new Vector3(2.8f, 3.1f, 0.24f), pal.WallGoldmoonNavy, false);
            CreateBox("Elev18_DoorL", elev18Go.transform, new Vector3(-0.62f, 1.40f, 0.40f), Quaternion.identity, new Vector3(1.18f, 2.75f, 0.10f), pal.ChromeMetal, false);
            CreateBox("Elev18_DoorR", elev18Go.transform, new Vector3(0.62f, 1.40f, 0.40f), Quaternion.identity, new Vector3(1.18f, 2.75f, 0.10f), pal.ChromeMetal, false);
            CreateBox("Elev18_GlowSign", elev18Go.transform, new Vector3(0f, 3.25f, 0.36f), Quaternion.identity, new Vector3(0.90f, 0.24f, 0.08f), pal.GoldGlow, false);

            // CRITICAL: Elevator18ToGround.elevatorArrivalAnchor sets Floor18TeleportRegistry.Floor18LobbySpawn!
            ConfigureStation(elev18Go, StationType.Elevator18ToGround, "Thang máy Tầng 18 → Sảnh Tầng 1", 3.2f, false, arrivalAnchor: floor18LobbySpawn);

            // ---- Station: Fingerprint Scanner (glowing blue/green wall biometric device right beside elevator!) ----
            GameObject fpGo = new GameObject("Station_FingerprintScanner");
            fpGo.transform.SetParent(office.transform, false);
            fpGo.transform.localPosition = new Vector3(-1.2f, 0f, 6.45f);
            CreateBox("ScannerPedestal", fpGo.transform, new Vector3(0f, 1.32f, 0.42f), Quaternion.identity, new Vector3(0.42f, 0.56f, 0.14f), pal.DarkSteel, false);
            CreateBox("ScannerScreenGlow", fpGo.transform, new Vector3(0f, 1.40f, 0.34f), Quaternion.identity, new Vector3(0.30f, 0.24f, 0.04f), pal.ScannerGlow, false);
            CreateBox("ScannerSensorPad", fpGo.transform, new Vector3(0f, 1.15f, 0.34f), Quaternion.identity, new Vector3(0.18f, 0.12f, 0.06f), pal.GoldGlow, false);
            ConfigureStation(fpGo, StationType.FingerprintScanner, "Máy chấm công vân tay Goldmoon", 2.9f, false);

            // ---- Station: Executive Goldmoon Laptop Desk (facing panoramic West window & Tower 789!) ----
            GameObject execDeskGo = new GameObject("Station_GoldmoonLaptopDesk");
            execDeskGo.transform.SetParent(office.transform, false);
            execDeskGo.transform.localPosition = new Vector3(4.2f, 0f, -0.5f);
            BuildWorkstationDesk(execDeskGo.transform, pal, isExecutive: true);
            ConfigureStation(execDeskGo, StationType.GoldmoonLaptopDesk, "Bàn Laptop Sale LED Goldmoon", 3.3f, false);

            // ---- 3 Colleague Workstations + Potted Plants ----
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

            // Office potted ficus plants in corners
            BuildPottedPlant(office.transform, "OfficePlant_SW", new Vector3(-7.6f, 0f, -5.6f), pal);
            BuildPottedPlant(office.transform, "OfficePlant_NW", new Vector3(-7.6f, 0f, 5.6f), pal);
            BuildPottedPlant(office.transform, "OfficePlant_NE", new Vector3(7.6f, 0f, 5.6f), pal);
            BuildPottedPlant(office.transform, "OfficePlant_SE", new Vector3(7.6f, 0f, -5.6f), pal);
        }

        private static void BuildWorkstationDesk(Transform parent, WorldPalette pal, bool isExecutive)
        {
            float w = isExecutive ? 2.1f : 1.65f;
            float d = isExecutive ? 1.0f : 0.85f;
            Material topMat = isExecutive ? pal.WoodOak : pal.WallOfficeLight;

            CreateBox("DeskTop", parent, new Vector3(0f, 0.76f, 0f), Quaternion.identity, new Vector3(w, 0.07f, d), topMat, true);
            CreateBox("DeskLeg_L", parent, new Vector3(-w * 0.44f, 0.38f, 0f), Quaternion.identity, new Vector3(0.08f, 0.76f, d * 0.88f), pal.DarkSteel, false);
            CreateBox("DeskLeg_R", parent, new Vector3(w * 0.44f, 0.38f, 0f), Quaternion.identity, new Vector3(0.08f, 0.76f, d * 0.88f), pal.DarkSteel, false);

            // Procedural 3D Laptop (base + open angled glowing screen!)
            CreateBox("LaptopBase", parent, new Vector3(0f, 0.81f, 0.04f), Quaternion.identity, new Vector3(0.46f, 0.025f, 0.32f), pal.ChromeMetal, false);
            CreateBox("LaptopLid", parent, new Vector3(0f, 0.96f, -0.11f), Quaternion.Euler(-16f, 0f, 0f), new Vector3(0.46f, 0.30f, 0.022f), pal.DarkSteel, false);
            CreateBox("LaptopScreen", parent, new Vector3(0f, 0.96f, -0.096f), Quaternion.Euler(-16f, 0f, 0f), new Vector3(0.42f, 0.26f, 0.01f), pal.LaptopScreenGlow, false);

            // Office Chair
            CreateSimpleChair("OfficeChair", parent, new Vector3(0f, 0f, 0.82f), Quaternion.Euler(0f, 180f, 0f), pal.DarkSteel, isExecutive ? pal.WallGoldmoonNavy : pal.FabricSky);

            if (isExecutive)
            {
                // Executive warm brass desk lamp + Goldmoon nameplate
                CreateBox("LampBase", parent, new Vector3(0.74f, 0.81f, -0.22f), Quaternion.identity, new Vector3(0.18f, 0.04f, 0.18f), pal.GoldAccent, false);
                CreateBox("LampStem", parent, new Vector3(0.74f, 1.04f, -0.22f), Quaternion.identity, new Vector3(0.035f, 0.44f, 0.035f), pal.GoldAccent, false);
                CreateBox("LampHead", parent, new Vector3(0.64f, 1.24f, -0.18f), Quaternion.Euler(0f, 0f, 18f), new Vector3(0.28f, 0.06f, 0.14f), pal.GoldGlow, false);
                CreateBox("Nameplate", parent, new Vector3(-0.62f, 0.84f, -0.26f), Quaternion.Euler(-20f, 0f, 0f), new Vector3(0.36f, 0.10f, 0.06f), pal.GoldAccent, false);
                CreateDecorativePrimitive(PrimitiveType.Cylinder, "CoffeeMug", parent, new Vector3(-0.52f, 0.86f, 0.16f), Quaternion.identity, new Vector3(0.09f, 0.06f, 0.09f), pal.FabricCoral);
            }
        }

        // ------------------------------------------------------------------
        // 6. Quán Café Gặp Khách at (66, 0, 50)
        // ------------------------------------------------------------------

        private static void BuildClientMeetingCafe(Transform parent, WorldPalette pal)
        {
            GameObject cafe = new GameObject("ClientMeetingCafe");
            cafe.transform.SetParent(parent, false);
            cafe.transform.position = new Vector3(66f, 0f, 50f);

            // Warm timber patio deck facing west toward the E-W avenue
            CreateBox("CafePatioDeck", cafe.transform, new Vector3(0f, 0.025f, 0f), Quaternion.identity, new Vector3(11.5f, 0.05f, 13.5f), pal.WoodFloorWarm, false);

            // Open-air cafe pavilion structure (back on east side, open west seating!)
            CreateBox("CafeBackWall", cafe.transform, new Vector3(4.8f, 2.0f, 0f), Quaternion.identity, new Vector3(0.35f, 4.0f, 12.6f), pal.WallPlasterWarm, true);
            CreateBox("CafeRoof", cafe.transform, new Vector3(1.2f, 4.05f, 0f), Quaternion.identity, new Vector3(8.4f, 0.26f, 13.2f), pal.WoodDark, true);
            CreateBox("CafeAwningCoral", cafe.transform, new Vector3(-3.4f, 3.65f, 0f), Quaternion.Euler(0f, 0f, 14f), new Vector3(2.8f, 0.14f, 12.4f), pal.RoofTerracotta, false);

            // Front timber pillars
            CreateBox("CafePillar_NW", cafe.transform, new Vector3(-2.6f, 2.0f, 5.6f), Quaternion.identity, new Vector3(0.24f, 4.0f, 0.24f), pal.WoodDark, true);
            CreateBox("CafePillar_SW", cafe.transform, new Vector3(-2.6f, 2.0f, -5.6f), Quaternion.identity, new Vector3(0.24f, 4.0f, 0.24f), pal.WoodDark, true);

            // Espresso bar counter
            CreateBox("BarCounter", cafe.transform, new Vector3(3.1f, 0.55f, 2.2f), Quaternion.identity, new Vector3(1.1f, 1.1f, 5.2f), pal.WoodOak, true);
            CreateBox("EspressoMachine", cafe.transform, new Vector3(3.1f, 1.32f, 2.0f), Quaternion.identity, new Vector3(0.55f, 0.45f, 0.85f), pal.ChromeMetal, false);
            CreateBox("CafeSignGold", cafe.transform, new Vector3(-2.72f, 4.35f, 0f), Quaternion.identity, new Vector3(0.14f, 0.58f, 5.6f), pal.GoldGlow, false);

            // Client meeting table + 2 chairs + seated/waiting Client NPC!
            CreateBox("MeetingTableTop", cafe.transform, new Vector3(-0.8f, 0.78f, -1.2f), Quaternion.identity, new Vector3(1.5f, 0.08f, 1.1f), pal.WoodOak, true);
            CreateBox("MeetingTableBase", cafe.transform, new Vector3(-0.8f, 0.39f, -1.2f), Quaternion.identity, new Vector3(0.24f, 0.78f, 0.24f), pal.DarkSteel, false);
            CreateSimpleChair("ClientChair_E", cafe.transform, new Vector3(0.2f, 0f, -1.2f), Quaternion.Euler(0f, -90f, 0f), pal.WoodDark, pal.FabricCream);
            CreateSimpleChair("ClientChair_W", cafe.transform, new Vector3(-1.8f, 0f, -1.2f), Quaternion.Euler(0f, 90f, 0f), pal.WoodDark, pal.FabricCream);

            // Client NPC waiting at the meeting table facing west toward approaching player
            BuildSimpleNpc("Client_NPC", cafe.transform, new Vector3(0.4f, 0.05f, -1.2f), Quaternion.Euler(0f, -90f, 0f), pal.NpcSkin, pal.NpcHair, pal.NpcBlazerNavy, pal.DarkSteel);

            // Warm cafe lighting
            CreatePointLight("CafeWarmLight", cafe.transform, new Vector3(0.2f, 3.3f, 0f), new Color(1f, 0.90f, 0.74f, 1f), 7.5f, 14f);

            // Station: ClientMeetingCafe (AllowWhileRiding = true, radius 5.5m)
            GameObject cafeStation = new GameObject("Station_ClientMeetingCafe");
            cafeStation.transform.SetParent(cafe.transform, false);
            cafeStation.transform.localPosition = new Vector3(-2.6f, 0f, -1.0f);
            ConfigureStation(cafeStation, StationType.ClientMeetingCafe, "Quán Café Gặp Khách Hàng", 5.5f, true);
        }

        // ------------------------------------------------------------------
        // 7. 4 Glowing Goldmoon DOOH LED Billboards
        // ------------------------------------------------------------------

        private static void BuildFourLedBillboards(Transform parent, WorldPalette pal)
        {
            GameObject ledsRoot = new GameObject("GoldmoonLedBillboards");
            ledsRoot.transform.SetParent(parent, false);

            // 1. HoangQuocVietJunction at (22, 0, 108) facing SW toward Hoang Quoc Viet Avenue
            BuildLedBillboardLandmark(
                ledsRoot.transform,
                "LED_HoangQuocVietJunction",
                LedScreenId.HoangQuocVietJunction,
                "Màn LED Ngã tư Hoàng Quốc Việt",
                new Vector3(22f, 0f, 108f),
                Quaternion.Euler(0f, -142f, 0f),
                screenWidth: 11.5f,
                screenHeight: 6.2f,
                screenCenterY: 7.8f,
                pal.LedFrameDark,
                pal.LedScreenBaseGold,
                pal.GoldGlow,
                pal);

            // 2. VincomSmartCity at (-52, 0, 92) facing SE toward road + minimalist mall backdrop
            BuildLedBillboardLandmark(
                ledsRoot.transform,
                "LED_VincomSmartCity",
                LedScreenId.VincomSmartCity,
                "Màn LED Vincom Smart City",
                new Vector3(-52f, 0f, 92f),
                Quaternion.Euler(0f, 142f, 0f),
                screenWidth: 12.2f,
                screenHeight: 6.6f,
                screenCenterY: 8.0f,
                pal.LedFrameDark,
                pal.LedScreenBaseEmerald,
                pal.GoldGlow,
                pal);

            // Minimalist Vincom Smart City mall backdrop behind billboard
            GameObject smartMall = new GameObject("Backdrop_VincomSmartCityMall");
            smartMall.transform.SetParent(ledsRoot.transform, false);
            smartMall.transform.position = new Vector3(-68f, 0f, 108f);
            CreateBox("SmartMall_Body", smartMall.transform, new Vector3(0f, 7f, 0f), Quaternion.Euler(0f, 45f, 0f), new Vector3(26f, 14f, 14f), pal.WallOfficeLight, true);
            CreateBox("SmartMall_Glass", smartMall.transform, new Vector3(5.2f, 7.2f, -5.2f), Quaternion.Euler(0f, 45f, 0f), new Vector3(21f, 9.5f, 0.4f), pal.GlassTintBlue, false);
            CreateBox("SmartMall_Accent", smartMall.transform, new Vector3(5.3f, 13.0f, -5.3f), Quaternion.Euler(0f, 45f, 0f), new Vector3(24f, 1.2f, 0.5f), pal.FabricMint, false);

            // 3. VincomRoyalCityIndoor at (58, 0, 102) facing SW toward boulevard + grand plaza arch
            BuildLedBillboardLandmark(
                ledsRoot.transform,
                "LED_VincomRoyalCityIndoor",
                LedScreenId.VincomRoyalCityIndoor,
                "Màn LED Vincom Royal City",
                new Vector3(58f, 0f, 102f),
                Quaternion.Euler(0f, -135f, 0f),
                screenWidth: 13.0f,
                screenHeight: 7.0f,
                screenCenterY: 8.2f,
                pal.LedFrameDark,
                pal.LedScreenBaseCrimson,
                pal.GoldGlow,
                pal);

            // Grand Royal City cream plaza arch backdrop behind billboard
            GameObject royalArch = new GameObject("Backdrop_VincomRoyalCityArch");
            royalArch.transform.SetParent(ledsRoot.transform, false);
            royalArch.transform.position = new Vector3(74f, 0f, 118f);
            royalArch.transform.rotation = Quaternion.Euler(0f, -45f, 0f);
            CreateBox("RoyalArch_PillarL", royalArch.transform, new Vector3(-9.5f, 7.5f, 0f), Quaternion.identity, new Vector3(4.5f, 15f, 5.5f), pal.WallCream, true);
            CreateBox("RoyalArch_PillarR", royalArch.transform, new Vector3(9.5f, 7.5f, 0f), Quaternion.identity, new Vector3(4.5f, 15f, 5.5f), pal.WallCream, true);
            CreateBox("RoyalArch_Crown", royalArch.transform, new Vector3(0f, 15.8f, 0f), Quaternion.identity, new Vector3(25.5f, 3.2f, 6.0f), pal.WallCream, false);
            CreateBox("RoyalArch_GoldTrim", royalArch.transform, new Vector3(0f, 17.5f, -3.05f), Quaternion.identity, new Vector3(23f, 0.45f, 0.25f), pal.GoldAccent, false);

            // 4. VincomOceanParkOutdoor at (46, 0, 10) — wide iconic 300m² screen facing West/NW!
            BuildLedBillboardLandmark(
                ledsRoot.transform,
                "LED_VincomOceanParkOutdoor",
                LedScreenId.VincomOceanParkOutdoor,
                "Màn LED Vincom Ocean Park 300m²",
                new Vector3(46f, 0f, 10f),
                Quaternion.Euler(0f, -108f, 0f),
                screenWidth: 17.5f,
                screenHeight: 8.4f,
                screenCenterY: 9.0f,
                pal.LedFrameDark,
                pal.LedScreenBaseCyan,
                pal.GoldGlow,
                pal);

            // Ocean Park lakeside modern pavilion backdrop behind the mega-LED
            GameObject oceanBackdrop = new GameObject("Backdrop_VincomOceanPark");
            oceanBackdrop.transform.SetParent(ledsRoot.transform, false);
            oceanBackdrop.transform.position = new Vector3(66f, 0f, 6f);
            CreateBox("OceanPavilion_Base", oceanBackdrop.transform, new Vector3(0f, 5.5f, 0f), Quaternion.Euler(0f, -18f, 0f), new Vector3(14f, 11f, 28f), pal.FabricSky, true);
            CreateBox("OceanPavilion_Glass", oceanBackdrop.transform, new Vector3(-7.1f, 5.5f, -2.3f), Quaternion.Euler(0f, -18f, 0f), new Vector3(0.4f, 8.2f, 22f), pal.GlassTintBlue, false);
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

            // Concrete plinth & twin architectural steel support piers
            CreateBox("BillboardPlinth", root.transform, new Vector3(0f, 0.35f, 0f), Quaternion.identity, new Vector3(screenWidth * 0.85f, 0.7f, 2.4f), pal.SidewalkStone, true);
            CreateBox("SupportPillar_L", root.transform, new Vector3(-pierX, bottomY * 0.5f, 0f), Quaternion.identity, new Vector3(0.75f, bottomY, 0.75f), frameMat, true);
            CreateBox("SupportPillar_R", root.transform, new Vector3(pierX, bottomY * 0.5f, 0f), Quaternion.identity, new Vector3(0.75f, bottomY, 0.75f), frameMat, true);

            // Dark-slate LED cabinet housing & sleek Goldmoon header accent
            CreateBox("BillboardCabinetFrame", root.transform, new Vector3(0f, screenCenterY, -0.18f), Quaternion.identity, new Vector3(screenWidth + 0.9f, screenHeight + 0.9f, 0.75f), frameMat, true);
            CreateBox("GoldmoonCrownBar", root.transform, new Vector3(0f, screenCenterY + screenHeight * 0.5f + 0.62f, 0.08f), Quaternion.identity, new Vector3(screenWidth * 0.55f, 0.32f, 0.24f), goldGlowMat, false);

            // Dedicated emissive LED Screen Face (local +Z faces outward toward the road/camera!)
            // Named "LedScreenFace" so LedPhotoCaptureController.FindBestScreenRenderer & LedBillboardVisualAnimator auto-discover it cleanly!
            GameObject screenFace = CreateBox(
                "LedScreenFace",
                root.transform,
                new Vector3(0f, screenCenterY, 0.28f),
                Quaternion.identity,
                new Vector3(screenWidth, screenHeight, 0.14f),
                screenMat,
                false);

            // Configure InteractableStation with AllowWhileRiding = true, radius 14f, and PhotoTargetTransform = screenFace.transform!
            ConfigureStation(
                root,
                StationType.LedBillboard,
                title,
                radius: 14f,
                allowRiding: true,
                screenId: screenId,
                photoTarget: screenFace.transform);
        }

        // ------------------------------------------------------------------
        // 8. Hanoi Urban Context (Mid-rise Blocks, Street Trees, Streetlamps)
        // ------------------------------------------------------------------

        private static void BuildHanoiCityContext(Transform parent, WorldPalette pal)
        {
            GameObject cityRoot = new GameObject("HanoiCityContext");
            cityRoot.transform.SetParent(parent, false);

            // Stylized pastel Hanoi neighborhood buildings framing avenues (well clear of roads & sightlines)
            GameObject buildings = new GameObject("HanoiNeighborhoodBlocks");
            buildings.transform.SetParent(cityRoot.transform, false);

            (string name, Vector3 basePos, Vector3 size, Material mat, float yaw)[] blocks =
            {
                // West side of Hoang Quoc Viet south of Crossroads
                ("HanoiBlock_SW1", new Vector3(-22f, 0f, 4f), new Vector3(11f, 12f, 14f), pal.WallPlasterWarm, 0f),
                ("HanoiBlock_SW2", new Vector3(-24f, 0f, 26f), new Vector3(13f, 16f, 14f), pal.FabricSky, 0f),
                ("HanoiBlock_SW3", new Vector3(-40f, 0f, 24f), new Vector3(12f, 10f, 12f), pal.FabricOchre, 6f),
                // East side of Hoang Quoc Viet south of Crossroads
                ("HanoiBlock_SE1", new Vector3(24f, 0f, 28f), new Vector3(12f, 14f, 12f), pal.WallCream, 0f),
                ("HanoiBlock_SE2", new Vector3(22f, 0f, -6f), new Vector3(10f, 11f, 12f), pal.FabricCoral, 0f),
                // Flanking Hoang Quoc Viet north of Crossroads (keep central corridor wide open so Tower 789 dominates!)
                ("HanoiBlock_NW1", new Vector3(-25f, 0f, 74f), new Vector3(14f, 18f, 16f), pal.WallOfficeLight, 0f),
                ("HanoiBlock_NE1", new Vector3(26f, 0f, 74f), new Vector3(14f, 15f, 16f), pal.FabricMint, 0f),
                ("HanoiBlock_NW2", new Vector3(-28f, 0f, 122f), new Vector3(15f, 22f, 18f), pal.FabricSky, 0f),
                ("HanoiBlock_NE2", new Vector3(32f, 0f, 134f), new Vector3(16f, 24f, 18f), pal.WallCream, 0f),
                // Behind Home apartment (warm cozy neighborhood backdrop)
                ("HanoiBlock_HomeW", new Vector3(-20f, 0f, -26f), new Vector3(10f, 9f, 12f), pal.FabricOchre, 0f),
                ("HanoiBlock_HomeE", new Vector3(20f, 0f, -26f), new Vector3(10f, 10f, 12f), pal.FabricMint, 0f),
                ("HanoiBlock_HomeBack", new Vector3(0f, 0f, -46f), new Vector3(22f, 12f, 10f), pal.WallPlasterWarm, 0f),
                // Flanking Dinh Thon corridor
                ("HanoiBlock_DinhThonN", new Vector3(-34f, 0f, 68f), new Vector3(14f, 13f, 11f), pal.FabricCoral, 0f),
                ("HanoiBlock_DinhThonS", new Vector3(-56f, 0f, 28f), new Vector3(14f, 15f, 12f), pal.WallCream, 0f),
                // Behind Tower 789 skyline
                ("HanoiSkyline_BackW", new Vector3(-42f, 0f, 178f), new Vector3(18f, 36f, 18f), pal.WallOfficeLight, 0f),
                ("HanoiSkyline_BackE", new Vector3(44f, 0f, 178f), new Vector3(18f, 42f, 18f), pal.FabricSky, 0f)
            };

            for (int i = 0; i < blocks.Length; i++)
            {
                var b = blocks[i];
                CreateBox(b.name, buildings.transform, new Vector3(b.basePos.x, b.size.y * 0.5f, b.basePos.z), Quaternion.Euler(0f, b.yaw, 0f), b.size, b.mat, true);
                // Rooftop parapet trim
                CreateBox(b.name + "_Roof", buildings.transform, new Vector3(b.basePos.x, b.size.y + 0.22f, b.basePos.z), Quaternion.Euler(0f, b.yaw, 0f), new Vector3(b.size.x + 0.35f, 0.44f, b.size.z + 0.35f), pal.WallCream, false);
            }

            // Lush Hanoi sidewalk trees
            GameObject trees = new GameObject("HanoiStreetTrees");
            trees.transform.SetParent(cityRoot.transform, false);

            Vector3[] treeSpots =
            {
                // Lining Hoang Quoc Viet avenue (Home -> Crossroads -> Tower 789)
                new Vector3(-10.5f, 0f, -6f), new Vector3(10.5f, 0f, -6f),
                new Vector3(-10.5f, 0f, 12f), new Vector3(-10.5f, 0f, 28f), new Vector3(10.5f, 0f, 28f),
                new Vector3(-10.5f, 0f, 64f), new Vector3(10.5f, 0f, 64f),
                new Vector3(-10.5f, 0f, 82f), new Vector3(10.5f, 0f, 82f),
                new Vector3(-10.5f, 0f, 110f), new Vector3(10.5f, 0f, 114f),
                // Lining E-W avenue (Dinh Thon <-> Crossroads <-> Cafe)
                new Vector3(-22f, 0f, 40.5f), new Vector3(-38f, 0f, 40.5f), new Vector3(-56f, 0f, 40.5f),
                new Vector3(-22f, 0f, 59.5f), new Vector3(-38f, 0f, 59.5f),
                new Vector3(22f, 0f, 40.5f), new Vector3(38f, 0f, 40.5f),
                new Vector3(22f, 0f, 59.5f), new Vector3(38f, 0f, 59.5f),
                // Home garden & Tower 789 plaza accents
                new Vector3(-9.5f, 0f, -20f), new Vector3(9.5f, 0f, -20f),
                new Vector3(-18f, 0f, 128f), new Vector3(18f, 0f, 128f),
                // Around LED plazas (clear of billboard front viewing sightlines!)
                new Vector3(36f, 0f, -8f), new Vector3(64f, 0f, 76f), new Vector3(-42f, 0f, 84f)
            };

            for (int i = 0; i < treeSpots.Length; i++)
            {
                float scale = 0.92f + (i % 3) * 0.14f;
                Material leaf = (i % 2 == 0) ? pal.FoliageA : pal.FoliageB;
                BuildLowPolyTree(trees.transform, $"HanoiTree_{i + 1:00}", treeSpots[i], scale, pal.TreeTrunk, leaf);
            }

            // Minimalist Hanoi streetlamp poles along the main avenues
            GameObject lamps = new GameObject("HanoiStreetLamps");
            lamps.transform.SetParent(cityRoot.transform, false);

            Vector3[] lampSpots =
            {
                new Vector3(-8.4f, 0f, 4f), new Vector3(8.4f, 0f, 20f),
                new Vector3(-8.4f, 0f, 36f), new Vector3(8.4f, 0f, 72f),
                new Vector3(-8.4f, 0f, 88f), new Vector3(8.4f, 0f, 108f),
                new Vector3(-18f, 0f, 42.6f), new Vector3(-46f, 0f, 42.6f),
                new Vector3(20f, 0f, 42.6f), new Vector3(44f, 0f, 57.4f)
            };

            for (int i = 0; i < lampSpots.Length; i++)
            {
                BuildStreetLamp(lamps.transform, $"StreetLamp_{i + 1:00}", lampSpots[i], pal.DarkSteel, pal.GoldGlow);
            }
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
        // 10. NetworkManager & 3 Co-op Spawn Points
        // ------------------------------------------------------------------

        private static void BuildNetworkManager(GameObject playerPrefab, NetworkPrefabsList prefabsList)
        {
            GameObject nmGo = new GameObject("NetworkManager");
            NetworkManager nm = nmGo.AddComponent<NetworkManager>();
            UnityTransport transport = nmGo.AddComponent<UnityTransport>();
            nmGo.AddComponent<CoopSessionManager>();
            CoopSpawnPoints spawnPointsComp = nmGo.AddComponent<CoopSpawnPoints>();

            // Slot 0 at Home (0, 0.1, -24) facing kitchen/Linh & open sunlit doorway (+Z)
            // Slots 1 & 2 outside Home at (-5, 0.1, -18) and (5, 0.1, -18) for co-op friends!
            Vector3[] positions =
            {
                new Vector3(0f, 0.1f, -24f),
                new Vector3(-5f, 0.1f, -18f),
                new Vector3(5f, 0.1f, -18f)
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
        // 11. GameSystems
        // ------------------------------------------------------------------

        private static void BuildGameSystems(Transform[] trafficWaypoints)
        {
            GameObject systemsGo = new GameObject("GameSystems");
            systemsGo.AddComponent<GameInputBridge>();
            systemsGo.AddComponent<GameHudBuilder>();
            systemsGo.AddComponent<GoldmoonGameState>();
            systemsGo.AddComponent<GoldmoonLaptopUI>();
            systemsGo.AddComponent<SimulatorHudOverlay>();

            // LedPhotoCaptureController owns and drives LedBillboardVisualAnimator automatically!
            systemsGo.AddComponent<LedPhotoCaptureController>();
            systemsGo.AddComponent<WorldWaypointBeacon>();

            RushHourTrafficController traffic = systemsGo.AddComponent<RushHourTrafficController>();
            traffic.Waypoints = trafficWaypoints;
            EditorUtility.SetDirty(traffic);
        }

        // ------------------------------------------------------------------
        // 12. 3 Tinted Minimalist Scooters Outside Home
        // ------------------------------------------------------------------

        private static void BuildSceneScooters(GameObject scooterPrefab)
        {
            GameObject scootersRoot = new GameObject("Scooters");

            (string name, Vector3 pos, Color color, string matAssetName)[] specs =
            {
                ("Scooter_PearlWhite", new Vector3(-3.5f, 0f, -13f), new Color(0.95f, 0.95f, 0.93f, 1f), "ScooterPaint_PearlWhite.mat"),
                ("Scooter_SageMint", new Vector3(0f, 0f, -13f), new Color(0.62f, 0.80f, 0.72f, 1f), "ScooterPaint_SageMint.mat"),
                ("Scooter_TerracottaCoral", new Vector3(3.5f, 0f, -13f), new Color(0.88f, 0.46f, 0.36f, 1f), "ScooterPaint_TerracottaCoral.mat")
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
            cam.farClipPlane = 550f;
            camGo.AddComponent<AudioListener>();
            UniversalAdditionalCameraData urpData = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpData.renderPostProcessing = true;

            // Framed outside Home looking across the 3 minimalist scooters & Hoang Quoc Viet avenue straight toward Tower 789!
            camGo.transform.position = new Vector3(-7.4f, 4.2f, -19.2f);
            camGo.transform.LookAt(new Vector3(0.4f, 4.6f, 14f));
        }

        // ------------------------------------------------------------------
        // World Material Palette (100% URP Lit, persisted as .mat assets)
        // ------------------------------------------------------------------

        private static WorldPalette CreateWorldPalette()
        {
            return new WorldPalette
            {
                GroundPlaza = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/GroundSandstone.mat", new Color(0.72f, 0.69f, 0.63f, 1f), 0.0f, 0.16f),
                GrassLawn = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/ParkGrass.mat", new Color(0.52f, 0.72f, 0.48f, 1f), 0.0f, 0.14f),
                RoadAsphalt = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/RoadAsphalt.mat", new Color(0.20f, 0.22f, 0.26f, 1f), 0.02f, 0.22f),
                LaneDashWhite = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/LaneDashWhite.mat", new Color(0.95f, 0.96f, 0.98f, 1f), 0.0f, 0.28f),
                SidewalkStone = CreateOrUpdateLitMaterial(WorldMaterialsDir + "/SidewalkStone.mat", new Color(0.80f, 0.77f, 0.72f, 1f), 0.0f, 0.24f),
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

        private static void BuildLowPolyTree(Transform parent, string name, Vector3 position, float scale, Material trunkMat, Material foliageMat)
        {
            GameObject tree = new GameObject(name);
            tree.transform.SetParent(parent, false);
            tree.transform.position = position;
            tree.transform.localScale = Vector3.one * scale;

            GameObject trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            trunk.name = "Trunk";
            trunk.transform.SetParent(tree.transform, false);
            trunk.transform.localPosition = new Vector3(0f, 1.25f, 0f);
            trunk.transform.localScale = new Vector3(0.32f, 1.25f, 0.32f);
            trunk.GetComponent<Renderer>().sharedMaterial = trunkMat;

            CreateDecorativePrimitive(PrimitiveType.Sphere, "CanopyLower", tree.transform, new Vector3(0f, 3.0f, 0f), Quaternion.identity, new Vector3(2.5f, 2.0f, 2.5f), foliageMat);
            CreateDecorativePrimitive(PrimitiveType.Sphere, "CanopyUpper", tree.transform, new Vector3(0.15f, 4.15f, -0.1f), Quaternion.identity, new Vector3(1.65f, 1.4f, 1.65f), foliageMat);
        }

        private static void BuildStreetLamp(Transform parent, string name, Vector3 position, Material poleMat, Material bulbMat)
        {
            GameObject lamp = new GameObject(name);
            lamp.transform.SetParent(parent, false);
            lamp.transform.position = position;

            float inwardDir = position.x < 0f ? 1f : -1f;
            CreateBox("Pole", lamp.transform, new Vector3(0f, 3.2f, 0f), Quaternion.identity, new Vector3(0.14f, 6.4f, 0.14f), poleMat, true);
            CreateBox("Arm", lamp.transform, new Vector3(inwardDir * 0.75f, 6.25f, 0f), Quaternion.identity, new Vector3(1.6f, 0.12f, 0.12f), poleMat, false);
            CreateBox("LampHead", lamp.transform, new Vector3(inwardDir * 1.45f, 6.14f, 0f), Quaternion.identity, new Vector3(0.45f, 0.10f, 0.22f), bulbMat, false);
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
