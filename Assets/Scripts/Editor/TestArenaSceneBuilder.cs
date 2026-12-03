using System.Collections.Generic;
using System.IO;
using System.Reflection;
using PRJ3.Input;
using PRJ3.Networking;
using PRJ3.Player;
using PRJ3.Scooter;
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
    /// Builds NetworkPlayer.prefab, MinimalistScooter.prefab, DefaultNetworkPrefabs.asset,
    /// and the sunlit minimalist URP 3D test arena in Assets/Scenes/SampleScene.unity.
    /// </summary>
    public static class TestArenaSceneBuilder
    {
        private const string PrefabsDir = "Assets/Prefabs";
        private const string ArenaMaterialsDir = "Assets/Materials/Arena";
        private const string ScooterMaterialsDir = "Assets/Materials/Scooter";
        private const string ScenePath = "Assets/Scenes/SampleScene.unity";
        private const string VolumeProfilePath = "Assets/Settings/SampleSceneProfile.asset";

        private const string PlayerPrefabPath = PrefabsDir + "/NetworkPlayer.prefab";
        private const string ScooterPrefabPath = PrefabsDir + "/MinimalistScooter.prefab";
        private const string NetworkPrefabsListPath = PrefabsDir + "/DefaultNetworkPrefabs.asset";

        private static readonly int BaseColorProp = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorProp = Shader.PropertyToID("_Color");
        private static readonly int MetallicProp = Shader.PropertyToID("_Metallic");
        private static readonly int SmoothnessProp = Shader.PropertyToID("_Smoothness");
        private static readonly int GlossinessProp = Shader.PropertyToID("_Glossiness");
        private static readonly int EmissionColorProp = Shader.PropertyToID("_EmissionColor");

        [MenuItem("PRJ3/Build Test Arena Scene")]
        public static void BuildMenuItem()
        {
            string summary = BuildAndSaveScene();
            Debug.Log("[TestArenaSceneBuilder] " + summary);
        }

        public static string BuildAndSaveScene()
        {
            EnsureFolder(PrefabsDir);
            EnsureFolder("Assets/Materials");
            EnsureFolder(ArenaMaterialsDir);
            EnsureFolder(ScooterMaterialsDir);
            EnsureFolder("Assets/Scenes");

            GameObject playerPrefab = BuildNetworkPlayerPrefab();
            GameObject scooterPrefab = BuildMinimalistScooterPrefab();
            NetworkPrefabsList prefabsList = BuildNetworkPrefabsList(playerPrefab, scooterPrefab);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            BuildLightingAndEnvironment();
            BuildArenaGeometry();
            BuildNetworkManager(playerPrefab, prefabsList);
            BuildGameSystems();
            BuildFallbackCamera();
            BuildSceneScooters(scooterPrefab);

            EditorSceneManager.MarkSceneDirty(scene);
            EnsureSceneInBuildSettings(ScenePath);
            bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();

            // Re-open the saved scene (now with valid buildIndex & persistent GlobalObjectIds)
            // and run NetworkObject.OnValidate() so each scene-placed scooter gets its own unique GlobalObjectIdHash!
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

            return saved
                ? $"Built prefabs ({PlayerPrefabPath}, {ScooterPrefabPath}, {NetworkPrefabsListPath}) and saved {ScenePath}."
                : $"WARNING: Prefabs built, but failed to save {ScenePath}.";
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
                cc.height = 1.8f;
                cc.radius = 0.35f;
                cc.center = new Vector3(0f, 0.9f, 0f);
                cc.stepOffset = 0.35f;
                cc.slopeLimit = 45f;
                cc.skinWidth = 0.04f;

                NetworkTransform nt = temp.AddComponent<NetworkTransform>();
                nt.AuthorityMode = NetworkTransform.AuthorityModes.Owner;

                temp.AddComponent<NetworkPlayerController>();

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(temp, PlayerPrefabPath);
                return saved;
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

                // Persist every procedurally created material on the scooter into Assets/Materials/Scooter/
                // so the saved .prefab never loses material references across domain reloads or builds.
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

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(temp, ScooterPrefabPath);
                return saved;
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

            // Rebuild cleanly to avoid duplicate entries across repeated builds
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
        // Scene Construction
        // ------------------------------------------------------------------

        private static void BuildLightingAndEnvironment()
        {
            // Clean procedural bright daytime skybox saved as asset
            Shader skyShader = Shader.Find("Skybox/Procedural");
            if (skyShader != null)
            {
                string skyPath = ArenaMaterialsDir + "/MinimalistSky.mat";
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

                if (skyMat.HasProperty("_SunSize")) skyMat.SetFloat("_SunSize", 0.04f);
                if (skyMat.HasProperty("_AtmosphereThickness")) skyMat.SetFloat("_AtmosphereThickness", 0.85f);
                if (skyMat.HasProperty("_SkyTint")) skyMat.SetColor("_SkyTint", new Color(0.54f, 0.74f, 0.96f, 1f));
                if (skyMat.HasProperty("_GroundColor")) skyMat.SetColor("_GroundColor", new Color(0.86f, 0.83f, 0.78f, 1f));
                if (skyMat.HasProperty("_Exposure")) skyMat.SetFloat("_Exposure", 1.15f);
                EditorUtility.SetDirty(skyMat);
                RenderSettings.skybox = skyMat;
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.76f, 0.87f, 0.98f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.88f, 0.85f, 0.80f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.58f, 0.55f, 0.50f, 1f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.84f, 0.90f, 0.96f, 1f);
            RenderSettings.fogStartDistance = 95f;
            RenderSettings.fogEndDistance = 240f;

            // Sunlit Directional Light
            GameObject lightGo = new GameObject("Directional Light");
            Light sun = lightGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.96f, 0.89f, 1f);
            sun.intensity = 1.08f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.68f;
            lightGo.transform.rotation = Quaternion.Euler(46f, -34f, 0f);
            RenderSettings.sun = sun;

            // Subtle URP Global Volume (ACES Tonemapping + light Bloom)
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
            bloom.intensity.value = 0.22f;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = 0.62f;

            EditorUtility.SetDirty(profile);
            volume.sharedProfile = profile;
        }

        private static void BuildArenaGeometry()
        {
            GameObject arenaRoot = new GameObject("TestArena");

            Material plazaMat = CreateOrUpdateLitMaterial(ArenaMaterialsDir + "/PlazaSandstone.mat", new Color(0.68f, 0.65f, 0.59f, 1f), 0.0f, 0.16f);
            Material asphaltMat = CreateOrUpdateLitMaterial(ArenaMaterialsDir + "/RoadAsphalt.mat", new Color(0.21f, 0.23f, 0.27f, 1f), 0.02f, 0.20f);
            Material dashMat = CreateOrUpdateLitMaterial(ArenaMaterialsDir + "/LaneDashWhite.mat", new Color(0.95f, 0.96f, 0.97f, 1f), 0.0f, 0.28f);
            Material curbMat = CreateOrUpdateLitMaterial(ArenaMaterialsDir + "/CurbStone.mat", new Color(0.76f, 0.73f, 0.68f, 1f), 0.0f, 0.22f);
            Material rampMat = CreateOrUpdateLitMaterial(ArenaMaterialsDir + "/RampConcrete.mat", new Color(0.72f, 0.75f, 0.78f, 1f), 0.0f, 0.24f);

            Material pastelCoral = CreateOrUpdateLitMaterial(ArenaMaterialsDir + "/PastelCoral.mat", new Color(0.91f, 0.56f, 0.48f, 1f), 0.02f, 0.30f);
            Material pastelMint = CreateOrUpdateLitMaterial(ArenaMaterialsDir + "/PastelMint.mat", new Color(0.62f, 0.82f, 0.75f, 1f), 0.02f, 0.30f);
            Material pastelSky = CreateOrUpdateLitMaterial(ArenaMaterialsDir + "/PastelSky.mat", new Color(0.64f, 0.78f, 0.90f, 1f), 0.02f, 0.30f);
            Material pastelCream = CreateOrUpdateLitMaterial(ArenaMaterialsDir + "/PastelCream.mat", new Color(0.95f, 0.92f, 0.86f, 1f), 0.02f, 0.26f);
            Material pastelOchre = CreateOrUpdateLitMaterial(ArenaMaterialsDir + "/PastelOchre.mat", new Color(0.92f, 0.78f, 0.52f, 1f), 0.02f, 0.28f);

            Material trunkMat = CreateOrUpdateLitMaterial(ArenaMaterialsDir + "/TreeTrunk.mat", new Color(0.45f, 0.34f, 0.26f, 1f), 0.0f, 0.14f);
            Material foliageA = CreateOrUpdateLitMaterial(ArenaMaterialsDir + "/TreeFoliageA.mat", new Color(0.44f, 0.68f, 0.49f, 1f), 0.0f, 0.20f);
            Material foliageB = CreateOrUpdateLitMaterial(ArenaMaterialsDir + "/TreeFoliageB.mat", new Color(0.55f, 0.76f, 0.54f, 1f), 0.0f, 0.22f);

            // 1. 140x140 warm concrete/sandstone ground plaza (top surface strictly at Y = 0)
            CreateBox("GroundPlaza", arenaRoot.transform, new Vector3(14f, -0.2f, 20f), Quaternion.identity, new Vector3(140f, 0.4f, 140f), plazaMat, true);

            // 2. Oval asphalt road loop (~70m long along Z, ~40m wide along X)
            // West straight runs along X = 0 from Z = 0 to Z = 34 so spawn (-6) and scooters (+1.5) look straight down the clean boulevard!
            // East straight runs along X = 36 from Z = 0 to Z = 34. Semicircular turns have centerline radius = 18m (total length = 70m, total width = 36m centerline / ~45m outer).
            GameObject roadRoot = new GameObject("OvalTrack");
            roadRoot.transform.SetParent(arenaRoot.transform, false);

            const float roadWidth = 9.6f;
            const float curbWidth = 0.55f;
            const float straightLen = 34f;
            const float turnRadius = 18f;
            const float westX = 0f;
            const float eastX = turnRadius * 2f; // 36m
            const float southZ = 0f;
            const float northZ = straightLen;    // 34m

            // West & East straights (slightly above curved segments to eliminate overlap z-fighting)
            CreateBox("RoadStraight_West", roadRoot.transform, new Vector3(westX, 0.014f, straightLen * 0.5f), Quaternion.identity, new Vector3(roadWidth, 0.02f, straightLen), asphaltMat, false);
            CreateBox("RoadStraight_East", roadRoot.transform, new Vector3(eastX, 0.014f, straightLen * 0.5f), Quaternion.identity, new Vector3(roadWidth, 0.02f, straightLen), asphaltMat, false);

            // Straight curbs (visual-only low trim so scooters glide over without snagging)
            float curbOffset = roadWidth * 0.5f + curbWidth * 0.5f;
            CreateBox("Curb_WestOuter", roadRoot.transform, new Vector3(westX - curbOffset, 0.040f, straightLen * 0.5f), Quaternion.identity, new Vector3(curbWidth, 0.07f, straightLen), curbMat, false);
            CreateBox("Curb_WestInner", roadRoot.transform, new Vector3(westX + curbOffset, 0.040f, straightLen * 0.5f), Quaternion.identity, new Vector3(curbWidth, 0.07f, straightLen), curbMat, false);
            CreateBox("Curb_EastInner", roadRoot.transform, new Vector3(eastX - curbOffset, 0.040f, straightLen * 0.5f), Quaternion.identity, new Vector3(curbWidth, 0.07f, straightLen), curbMat, false);
            CreateBox("Curb_EastOuter", roadRoot.transform, new Vector3(eastX + curbOffset, 0.040f, straightLen * 0.5f), Quaternion.identity, new Vector3(curbWidth, 0.07f, straightLen), curbMat, false);

            // White dashed centerlines along both straights + crisp start line
            CreateBox("StartLineStripe", roadRoot.transform, new Vector3(0f, 0.026f, 3.2f), Quaternion.identity, new Vector3(roadWidth - 0.8f, 0.004f, 0.35f), dashMat, false);
            for (float z = 5.5f; z <= straightLen - 1.5f; z += 4.2f)
            {
                CreateBox($"Dash_W_{z:F0}", roadRoot.transform, new Vector3(westX, 0.026f, z), Quaternion.identity, new Vector3(0.20f, 0.004f, 2.0f), dashMat, false);
                CreateBox($"Dash_E_{z:F0}", roadRoot.transform, new Vector3(eastX, 0.026f, z), Quaternion.identity, new Vector3(0.20f, 0.004f, 2.0f), dashMat, false);
            }

            // North semicircle (center at (18, 0, 34), angles from PI to 0)
            BuildCurvedRoadArc(roadRoot.transform, "NorthTurn", new Vector3(turnRadius, 0f, northZ), turnRadius, roadWidth, curbWidth, 180f, 0f, 24, asphaltMat, curbMat, dashMat);
            // South semicircle (center at (18, 0, 0), angles from 0 to -180)
            BuildCurvedRoadArc(roadRoot.transform, "SouthTurn", new Vector3(turnRadius, 0f, southZ), turnRadius, roadWidth, curbWidth, 0f, -180f, 24, asphaltMat, curbMat, dashMat);

            // 3. Gentle low test ramp in the infield (8 deg slope, smooth collider)
            BuildGentleTestRamp(arenaRoot.transform, new Vector3(18f, 0f, 17f), rampMat, pastelOchre);

            // 4. Minimalist pastel architectural reference cubes/pillars around perimeter & infield
            GameObject archRoot = new GameObject("MinimalistArchitecture");
            archRoot.transform.SetParent(arenaRoot.transform, false);

            // Sightline landmarks visible straight ahead from spawn + around track
            CreateArchitectureBlock(archRoot.transform, "ArchTower_NW", new Vector3(-11f, 0f, 26f), new Vector3(4.5f, 8.5f, 4.5f), pastelCoral, 12f);
            CreateArchitectureBlock(archRoot.transform, "ArchPavilion_NW", new Vector3(-13f, 0f, 14f), new Vector3(5.5f, 4.2f, 7.0f), pastelCream, 0f);
            CreateArchitectureBlock(archRoot.transform, "ArchPillar_N1", new Vector3(8f, 0f, 59f), new Vector3(5.0f, 9.0f, 4.0f), pastelSky, 0f);
            CreateArchitectureBlock(archRoot.transform, "ArchPillar_N2", new Vector3(18f, 0f, 61f), new Vector3(8.5f, 5.2f, 4.5f), pastelMint, 0f);
            CreateArchitectureBlock(archRoot.transform, "ArchPillar_N3", new Vector3(29f, 0f, 59f), new Vector3(4.2f, 10.5f, 4.2f), pastelCoral, -8f);

            // Infield minimalist plinths (leave generous space around the ramp at (18,0,17))
            CreateArchitectureBlock(archRoot.transform, "InfieldMonolith_A", new Vector3(11.5f, 0f, 28f), new Vector3(3.2f, 5.8f, 3.2f), pastelSky, 15f);
            CreateArchitectureBlock(archRoot.transform, "InfieldMonolith_B", new Vector3(24.5f, 0f, 6f), new Vector3(3.6f, 4.8f, 3.6f), pastelOchre, -15f);
            CreateArchitectureBlock(archRoot.transform, "InfieldBench_C", new Vector3(11f, 0f, 6f), new Vector3(4.0f, 1.8f, 2.2f), pastelMint, 0f);

            // East & South perimeter blocks
            CreateArchitectureBlock(archRoot.transform, "ArchTower_East1", new Vector3(49f, 0f, 24f), new Vector3(5.5f, 9.5f, 5.5f), pastelCream, 0f);
            CreateArchitectureBlock(archRoot.transform, "ArchTower_East2", new Vector3(48f, 0f, 10f), new Vector3(4.5f, 6.2f, 6.5f), pastelMint, 6f);
            CreateArchitectureBlock(archRoot.transform, "ArchTower_South", new Vector3(22f, 0f, -26f), new Vector3(7.0f, 6.8f, 4.2f), pastelSky, 0f);
            CreateArchitectureBlock(archRoot.transform, "ArchTower_SW", new Vector3(-13f, 0f, -6f), new Vector3(4.0f, 5.5f, 4.0f), pastelOchre, 0f);

            // Overhead minimalist start arch frame (high clearance Y = 4.6m so players/scooters cruise right under!)
            CreateBox("StartGate_PillarL", archRoot.transform, new Vector3(-6.2f, 2.3f, 8.5f), Quaternion.identity, new Vector3(0.55f, 4.6f, 0.55f), pastelCream, true);
            CreateBox("StartGate_PillarR", archRoot.transform, new Vector3(6.2f, 2.3f, 8.5f), Quaternion.identity, new Vector3(0.55f, 4.6f, 0.55f), pastelCream, true);
            CreateBox("StartGate_Beam", archRoot.transform, new Vector3(0f, 4.6f, 8.5f), Quaternion.identity, new Vector3(13.0f, 0.55f, 0.65f), pastelCoral, false);

            // 5. Minimalist low-poly trees lining track & plaza
            GameObject treesRoot = new GameObject("MinimalistTrees");
            treesRoot.transform.SetParent(arenaRoot.transform, false);

            Vector3[] treePositions =
            {
                new Vector3(-9.5f, 0f, 3.5f),
                new Vector3(-9.5f, 0f, 19.5f),
                new Vector3(-9.5f, 0f, 33.0f),
                new Vector3(-3.5f, 0f, 46.5f),
                new Vector3(18.0f, 0f, 55.5f),
                new Vector3(39.0f, 0f, 47.0f),
                new Vector3(45.5f, 0f, 31.0f),
                new Vector3(45.5f, 0f, 16.5f),
                new Vector3(45.5f, 0f, 1.5f),
                new Vector3(33.5f, 0f, -21.5f),
                new Vector3(10.0f, 0f, -23.0f),
                new Vector3(-9.5f, 0f, -13.0f),
                new Vector3(9.5f, 0f, 18.0f),
                new Vector3(26.5f, 0f, 25.0f),
                new Vector3(18.0f, 0f, 35.0f)
            };

            for (int i = 0; i < treePositions.Length; i++)
            {
                float scale = 0.88f + (i % 3) * 0.16f;
                Material leaf = (i % 2 == 0) ? foliageA : foliageB;
                BuildLowPolyTree(treesRoot.transform, $"Tree_{i + 1:00}", treePositions[i], scale, trunkMat, leaf);
            }
        }

        private static void BuildCurvedRoadArc(
            Transform parent,
            string prefix,
            Vector3 center,
            float radius,
            float roadWidth,
            float curbWidth,
            float startDeg,
            float endDeg,
            int segments,
            Material asphaltMat,
            Material curbMat,
            Material dashMat)
        {
            float stepDeg = (endDeg - startDeg) / segments;
            float outerRadius = radius + roadWidth * 0.5f + curbWidth * 0.5f;
            float innerRadius = radius - roadWidth * 0.5f - curbWidth * 0.5f;

            for (int i = 0; i < segments; i++)
            {
                float a0 = (startDeg + stepDeg * i) * Mathf.Deg2Rad;
                float a1 = (startDeg + stepDeg * (i + 1)) * Mathf.Deg2Rad;
                float aMid = (a0 + a1) * 0.5f;

                Vector3 p0 = center + new Vector3(Mathf.Cos(a0) * radius, 0f, Mathf.Sin(a0) * radius);
                Vector3 p1 = center + new Vector3(Mathf.Cos(a1) * radius, 0f, Mathf.Sin(a1) * radius);
                Vector3 mid = (p0 + p1) * 0.5f;
                Vector3 tangent = (p1 - p0).normalized;
                float chordLen = Vector3.Distance(p0, p1) + 0.45f; // slight overlap avoids hairline cracks
                Quaternion rot = Quaternion.LookRotation(tangent, Vector3.up);

                float yJitter = (i % 2) * 0.0012f;
                CreateBox($"{prefix}_Seg_{i:00}", parent, new Vector3(mid.x, 0.008f + yJitter, mid.z), rot, new Vector3(roadWidth, 0.02f, chordLen), asphaltMat, false);

                // Outer & inner curbs
                Vector3 outerPos = center + new Vector3(Mathf.Cos(aMid) * outerRadius, 0.034f + yJitter, Mathf.Sin(aMid) * outerRadius);
                float outerChord = Mathf.Abs(stepDeg * Mathf.Deg2Rad) * outerRadius + 0.25f;
                CreateBox($"{prefix}_CurbOut_{i:00}", parent, outerPos, rot, new Vector3(curbWidth, 0.07f, outerChord), curbMat, false);

                Vector3 innerPos = center + new Vector3(Mathf.Cos(aMid) * innerRadius, 0.034f + yJitter, Mathf.Sin(aMid) * innerRadius);
                float innerChord = Mathf.Abs(stepDeg * Mathf.Deg2Rad) * innerRadius + 0.20f;
                CreateBox($"{prefix}_CurbIn_{i:00}", parent, innerPos, rot, new Vector3(curbWidth, 0.07f, innerChord), curbMat, false);

                // Dashed centerline on every second segment
                if (i % 2 == 0)
                {
                    CreateBox($"{prefix}_Dash_{i:00}", parent, new Vector3(mid.x, 0.023f, mid.z), rot, new Vector3(0.20f, 0.004f, chordLen * 0.65f), dashMat, false);
                }
            }
        }

        private static void BuildGentleTestRamp(Transform parent, Vector3 center, Material rampMat, Material accentMat)
        {
            GameObject rampRoot = new GameObject("GentleTestRamp");
            rampRoot.transform.SetParent(parent, false);
            rampRoot.transform.position = center;

            // Smooth low-angle ramp: 8 deg up, flat deck at Y = 0.70m, 8 deg down
            const float width = 4.6f;
            const float slopeLen = 5.2f;
            const float deckHeight = 0.68f;
            const float slopeAngle = 7.6f;

            CreateBox("RampUp", rampRoot.transform, new Vector3(0f, deckHeight * 0.5f - 0.09f, -4.1f), Quaternion.Euler(-slopeAngle, 0f, 0f), new Vector3(width, 0.20f, slopeLen), rampMat, true);
            CreateBox("RampDeck", rampRoot.transform, new Vector3(0f, deckHeight - 0.10f, 0f), Quaternion.identity, new Vector3(width, 0.20f, 3.2f), rampMat, true);
            CreateBox("RampDown", rampRoot.transform, new Vector3(0f, deckHeight * 0.5f - 0.09f, 4.1f), Quaternion.Euler(slopeAngle, 0f, 0f), new Vector3(width, 0.20f, slopeLen), rampMat, true);

            // Subtle accent side rails along the flat deck
            CreateBox("RampTrimL", rampRoot.transform, new Vector3(-width * 0.5f - 0.12f, deckHeight + 0.05f, 0f), Quaternion.identity, new Vector3(0.18f, 0.22f, 3.2f), accentMat, false);
            CreateBox("RampTrimR", rampRoot.transform, new Vector3(width * 0.5f + 0.12f, deckHeight + 0.05f, 0f), Quaternion.identity, new Vector3(0.18f, 0.22f, 3.2f), accentMat, false);
        }

        private static void CreateArchitectureBlock(Transform parent, string name, Vector3 basePos, Vector3 size, Material mat, float yawDeg)
        {
            CreateBox(name, parent, new Vector3(basePos.x, size.y * 0.5f, basePos.z), Quaternion.Euler(0f, yawDeg, 0f), size, mat, true);
        }

        private static void BuildLowPolyTree(Transform parent, string name, Vector3 position, float scale, Material trunkMat, Material foliageMat)
        {
            GameObject tree = new GameObject(name);
            tree.transform.SetParent(parent, false);
            tree.transform.position = position;
            tree.transform.localScale = Vector3.one * scale;

            // Trunk with collider
            GameObject trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            trunk.name = "Trunk";
            trunk.transform.SetParent(tree.transform, false);
            trunk.transform.localPosition = new Vector3(0f, 1.1f, 0f);
            trunk.transform.localScale = new Vector3(0.32f, 1.1f, 0.32f);
            trunk.GetComponent<Renderer>().sharedMaterial = trunkMat;

            // Two-tier minimalist rounded canopy (visual-only)
            CreateDecorativePrimitive(PrimitiveType.Sphere, "CanopyLower", tree.transform, new Vector3(0f, 2.75f, 0f), Quaternion.identity, new Vector3(2.3f, 1.9f, 2.3f), foliageMat);
            CreateDecorativePrimitive(PrimitiveType.Sphere, "CanopyUpper", tree.transform, new Vector3(0.15f, 3.85f, -0.1f), Quaternion.identity, new Vector3(1.55f, 1.35f, 1.55f), foliageMat);
        }

        private static void BuildNetworkManager(GameObject playerPrefab, NetworkPrefabsList prefabsList)
        {
            GameObject nmGo = new GameObject("NetworkManager");
            NetworkManager nm = nmGo.AddComponent<NetworkManager>();
            UnityTransport transport = nmGo.AddComponent<UnityTransport>();
            nmGo.AddComponent<CoopSessionManager>();
            CoopSpawnPoints spawnPointsComp = nmGo.AddComponent<CoopSpawnPoints>();

            // 3 deterministic spawn points facing +Z toward the 3 parked scooters
            Vector3[] positions =
            {
                new Vector3(-4f, 0.1f, -6f),
                new Vector3(0f, 0.1f, -6f),
                new Vector3(4f, 0.1f, -6f)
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

        private static void BuildGameSystems()
        {
            GameObject systemsGo = new GameObject("GameSystems");
            systemsGo.AddComponent<GameInputBridge>();
            systemsGo.AddComponent<GameHudBuilder>();
        }

        private static void BuildFallbackCamera()
        {
            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            Camera cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 60f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 300f;
            camGo.AddComponent<AudioListener>();
            UniversalAdditionalCameraData urpData = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpData.renderPostProcessing = true;

            camGo.transform.position = new Vector3(0f, 4.5f, -11f);
            camGo.transform.LookAt(new Vector3(0f, 1.0f, 2f));
        }

        private static void BuildSceneScooters(GameObject scooterPrefab)
        {
            GameObject scootersRoot = new GameObject("Scooters");

            (string name, Vector3 pos, Color color, string matAssetName)[] specs =
            {
                ("Scooter_PearlWhite", new Vector3(-3.5f, 0f, 1.5f), new Color(0.95f, 0.95f, 0.93f, 1f), "ScooterPaint_PearlWhite.mat"),
                ("Scooter_SageMint", new Vector3(0f, 0f, 1.5f), new Color(0.62f, 0.80f, 0.72f, 1f), "ScooterPaint_SageMint.mat"),
                ("Scooter_TerracottaCoral", new Vector3(3.5f, 0f, 1.5f), new Color(0.88f, 0.46f, 0.36f, 1f), "ScooterPaint_TerracottaCoral.mat")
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

                // Assign distinct persistent paint material asset so all 3 scooters show distinct colors in Edit Mode too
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
        // Asset & Geometry Helpers
        // ------------------------------------------------------------------

        private static void PersistMaterialsOnHierarchy(GameObject root, string folderPath)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            Dictionary<Material, Material> persistedMap = new Dictionary<Material, Material>();

            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer rend = renderers[i];
                if (rend == null)
                {
                    continue;
                }

                Material[] mats = rend.sharedMaterials;
                bool changed = false;

                for (int m = 0; m < mats.Length; m++)
                {
                    Material mat = mats[m];
                    if (mat == null)
                    {
                        continue;
                    }

                    // Already saved as an asset on disk
                    if (!string.IsNullOrEmpty(AssetDatabase.GetAssetPath(mat)))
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
