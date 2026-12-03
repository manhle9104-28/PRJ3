using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PRJ3.Buildings.Editor
{
    /// <summary>
    /// Builds a mobile-optimized (Android & iOS URP) 3D outer shell for Tower 789
    /// (147 Hoang Quoc Viet, Hanoi): 26 stories (3-story corner podium + 23-story undulating
    /// glass tower), 4 architectural corner piers, curved entrance canopy, "789" signage,
    /// rooftop circular helipad ("H"), LOD0/LOD1 meshes, ASTC mobile textures, and Prefab.
    /// </summary>
    public static class Tower789ShellBuilder
    {
        private const string RootFolder = "Assets/Buildings/Tower789";
        private const string TexturesFolder = RootFolder + "/Textures";
        private const string MaterialsFolder = RootFolder + "/Materials";
        private const string MeshesFolder = RootFolder + "/Meshes";
        private const string PrefabsFolder = RootFolder + "/Prefabs";

        private const string FacadeTexPath = TexturesFolder + "/T_Tower789_FacadeGlass.png";
        private const string HelipadTexPath = TexturesFolder + "/T_Tower789_Helipad.png";
        private const string SignTexPath = TexturesFolder + "/T_Tower789_Sign789.png";

        private const string GlassMatPath = MaterialsFolder + "/M_Tower789_GlassFacade.mat";
        private const string StructureMatPath = MaterialsFolder + "/M_Tower789_Structure.mat";
        private const string CanopyMatPath = MaterialsFolder + "/M_Tower789_CanopyGlass.mat";
        private const string HelipadMatPath = MaterialsFolder + "/M_Tower789_Helipad.mat";
        private const string SignMatPath = MaterialsFolder + "/M_Tower789_Sign789.mat";

        private const string MeshLod0Path = MeshesFolder + "/SM_Tower789_Shell_LOD0.asset";
        private const string MeshLod1Path = MeshesFolder + "/SM_Tower789_Shell_LOD1.asset";
        private const string PrefabPath = PrefabsFolder + "/PF_Tower789_Shell.prefab";

        // Real-world dimensions in meters (1 Unity unit = 1m)
        private const float PlinthHeight = 0.4f;
        private const float PodiumFloors = 3f;
        private const float PodiumFloorHeight = 4.2f;
        private const float PodiumHeight = PodiumFloors * PodiumFloorHeight; // 12.6m
        private const float PodiumTopY = PlinthHeight + PodiumHeight;       // 13.0m
        private const float PodiumHalfWidth = 16.0f;                        // 32m x 32m podium
        private const float PodiumCornerBevel = 5.2f;

        private const int TowerFloors = 23;                                 // 3 + 23 = 26 stories total
        private const float TowerFloorHeight = 3.6f;
        private const float TowerHeight = TowerFloors * TowerFloorHeight;   // 82.8m
        private const float TowerTopY = PodiumTopY + TowerHeight;           // 95.8m
        private const float TowerHalfWidth = 12.2f;                         // ~24.4m core + waves
        private const float WaveAmplitude = 1.55f;

        private const float HelipadPedestalTopY = TowerTopY + 1.8f;
        private const float HelipadDeckTopY = HelipadPedestalTopY + 0.55f;
        private const float HelipadRadius = 8.4f;

        [MenuItem("Tools/PRJ3/Build Tower 789 Outer Shell")]
        public static void BuildAllMenu()
        {
            BuildAll(placeInActiveScene: true);
        }

        public static string BuildAll(bool placeInActiveScene = true)
        {
            EnsureFolders();

            GenerateFacadeTexture();
            GenerateHelipadTexture();
            GenerateSign789Texture();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            ConfigureTextureImport(FacadeTexPath, TextureWrapMode.Repeat);
            ConfigureTextureImport(HelipadTexPath, TextureWrapMode.Clamp);
            ConfigureTextureImport(SignTexPath, TextureWrapMode.Clamp);

            var glassMat = CreateOrUpdateMaterial(GlassMatPath, FacadeTexPath, Color.white, 0.25f, 0.84f);
            var structureMat = CreateOrUpdateMaterial(StructureMatPath, null, new Color(0.84f, 0.86f, 0.89f, 1f), 0.14f, 0.36f);
            var canopyMat = CreateOrUpdateMaterial(CanopyMatPath, null, new Color(0.28f, 0.45f, 0.56f, 1f), 0.22f, 0.90f);
            var helipadMat = CreateOrUpdateMaterial(HelipadMatPath, HelipadTexPath, Color.white, 0.05f, 0.22f);
            var signMat = CreateOrUpdateMaterial(SignMatPath, SignTexPath, Color.white, 0.20f, 0.45f);

            var sharedMaterials = new[] { glassMat, structureMat, canopyMat, helipadMat, signMat };

            Mesh lod0Mesh = BuildShellMesh("SM_Tower789_Shell_LOD0", waveSamplesPerSide: 14, includeExtrudedLedges: true, helipadSegments: 28);
            Mesh lod1Mesh = BuildShellMesh("SM_Tower789_Shell_LOD1", waveSamplesPerSide: 6, includeExtrudedLedges: false, helipadSegments: 14);

            SaveMeshAsset(lod0Mesh, MeshLod0Path);
            SaveMeshAsset(lod1Mesh, MeshLod1Path);

            Mesh savedLod0 = AssetDatabase.LoadAssetAtPath<Mesh>(MeshLod0Path);
            Mesh savedLod1 = AssetDatabase.LoadAssetAtPath<Mesh>(MeshLod1Path);

            GameObject prefab = BuildPrefab(savedLod0, savedLod1, sharedMaterials);

            if (placeInActiveScene && prefab != null)
            {
                PlaceInActiveScene(prefab);
            }

            AssetDatabase.SaveAssets();

            int lod0Tris = savedLod0 != null ? savedLod0.triangles.Length / 3 : 0;
            int lod0Verts = savedLod0 != null ? savedLod0.vertexCount : 0;
            int lod1Tris = savedLod1 != null ? savedLod1.triangles.Length / 3 : 0;
            int lod1Verts = savedLod1 != null ? savedLod1.vertexCount : 0;

            string report = $"Tower789 Built OK | LOD0: {lod0Verts} verts / {lod0Tris} tris | LOD1: {lod1Verts} verts / {lod1Tris} tris | Materials: {sharedMaterials.Length} | Prefab: {PrefabPath}";
            Debug.Log("[Tower789ShellBuilder] " + report);
            return report;
        }

        private static void EnsureFolders()
        {
            string[] dirs = { RootFolder, TexturesFolder, MaterialsFolder, MeshesFolder, PrefabsFolder };
            foreach (string dir in dirs)
            {
                if (!Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
            }
        }

        // =========================================================================
        // Procedural Mobile Textures (512x512 ASTC-friendly)
        // =========================================================================

        private static void GenerateFacadeTexture()
        {
            const int w = 512;
            const int h = 512;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var pixels = new Color32[w * h];

            // 1 vertical repeat = 1 story (bottom 22% aluminum spandrel band, top 78% blue-grey double-glazed curtain wall)
            // 1 horizontal repeat = 4 glass bays
            int spandrelPx = Mathf.RoundToInt(h * 0.22f);
            int bayWidth = w / 4;

            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1);
                bool isSpandrel = y < spandrelPx;
                bool isTopCap = y >= h - 6;

                for (int x = 0; x < w; x++)
                {
                    Color c;
                    if (isSpandrel)
                    {
                        float sv = y / (float)spandrelPx;
                        // Subtle light silver-white spandrel gradient with crisp dark shadow crease at top & bottom
                        float shade = 0.86f + 0.08f * Mathf.Sin(sv * Mathf.PI);
                        if (y < 4 || y > spandrelPx - 4) shade *= 0.72f;
                        c = new Color(shade * 0.94f, shade * 0.96f, shade * 0.99f, 1f);
                    }
                    else if (isTopCap)
                    {
                        c = new Color(0.68f, 0.72f, 0.76f, 1f);
                    }
                    else
                    {
                        int localX = x % bayWidth;
                        bool isVerticalMullion = localX < 4 || localX >= bayWidth - 3;
                        bool isTransom = Mathf.Abs(y - (spandrelPx + (h - spandrelPx) / 2)) < 2;

                        if (isVerticalMullion)
                        {
                            c = new Color(0.24f, 0.31f, 0.38f, 1f);
                        }
                        else if (isTransom)
                        {
                            c = new Color(0.30f, 0.39f, 0.47f, 1f);
                        }
                        else
                        {
                            // Cool blue-grey double-glazed glass with subtle sky reflection gradient & subtle room-blind variation
                            float gv = (y - spandrelPx) / (float)(h - spandrelPx);
                            int bayIdx = x / bayWidth;
                            float bayTint = (bayIdx % 2 == 0) ? 0.025f : -0.02f;
                            float diag = Mathf.Sin((x / (float)w * 3.0f + gv * 1.6f) * Mathf.PI) * 0.03f;

                            float r = Mathf.Clamp01(0.25f + 0.14f * gv + bayTint + diag);
                            float g = Mathf.Clamp01(0.41f + 0.16f * gv + bayTint + diag);
                            float b = Mathf.Clamp01(0.54f + 0.17f * gv + bayTint + diag);
                            c = new Color(r, g, b, 1f);
                        }
                    }

                    pixels[y * w + x] = c;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            File.WriteAllBytes(FacadeTexPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        private static void GenerateHelipadTexture()
        {
            const int size = 512;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            float half = (size - 1) * 0.5f;

            Color deckDark = new Color(0.27f, 0.29f, 0.32f, 1f);
            Color deckRim = new Color(0.55f, 0.58f, 0.61f, 1f);
            Color yellowRing = new Color(0.95f, 0.78f, 0.16f, 1f);
            Color whiteMark = new Color(0.95f, 0.96f, 0.98f, 1f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - half) / half;
                    float ny = (y - half) / half;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);

                    Color c = deckDark;
                    if (r > 0.92f)
                    {
                        c = deckRim;
                    }
                    else if (r > 0.86f && r <= 0.90f)
                    {
                        c = whiteMark;
                    }
                    else if (r >= 0.60f && r <= 0.72f)
                    {
                        c = yellowRing;
                    }
                    else
                    {
                        // Subtle radial shading on asphalt deck
                        float shade = 1.0f - r * 0.10f;
                        c = new Color(deckDark.r * shade, deckDark.g * shade, deckDark.b * shade, 1f);
                    }

                    // Crisp "H" centered inside the yellow ring
                    bool leftBar = nx >= -0.34f && nx <= -0.20f && Mathf.Abs(ny) <= 0.42f;
                    bool rightBar = nx >= 0.20f && nx <= 0.34f && Mathf.Abs(ny) <= 0.42f;
                    bool crossBar = Mathf.Abs(nx) <= 0.34f && Mathf.Abs(ny) <= 0.08f;
                    if (leftBar || rightBar || crossBar)
                    {
                        c = whiteMark;
                    }

                    pixels[y * size + x] = c;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            File.WriteAllBytes(HelipadTexPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        private static void GenerateSign789Texture()
        {
            const int w = 512;
            const int h = 160;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var pixels = new Color32[w * h];

            Color bg = new Color(0.84f, 0.86f, 0.89f, 1f);
            Color border = new Color(0.55f, 0.60f, 0.66f, 1f);
            Color fg = new Color(0.14f, 0.22f, 0.32f, 1f);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool isBorder = x < 6 || x >= w - 6 || y < 6 || y >= h - 6;
                    pixels[y * w + x] = isBorder ? border : bg;
                }
            }

            // Draw clean geometric "7", "8", "9" across the banner
            DrawDigit(pixels, w, h, 7, 92, 26, 94, 108, 16, fg);
            DrawDigit(pixels, w, h, 8, 209, 26, 94, 108, 16, fg);
            DrawDigit(pixels, w, h, 9, 326, 26, 94, 108, 16, fg);

            tex.SetPixels32(pixels);
            tex.Apply();
            File.WriteAllBytes(SignTexPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        private static void DrawDigit(Color32[] pixels, int texW, int texH, int digit, int ox, int oy, int dw, int dh, int thick, Color32 col)
        {
            // 7-segment style clean architectural numerals (y=0 is bottom in Unity Texture2D)
            int midY = oy + dh / 2 - thick / 2;
            int topY = oy + dh - thick;

            void FillRect(int rx, int ry, int rw, int rh)
            {
                for (int y = Mathf.Max(0, ry); y < Mathf.Min(texH, ry + rh); y++)
                {
                    for (int x = Mathf.Max(0, rx); x < Mathf.Min(texW, rx + rw); x++)
                    {
                        pixels[y * texW + x] = col;
                    }
                }
            }

            // Top bar: 7, 8, 9
            FillRect(ox, topY, dw, thick);

            if (digit == 7)
            {
                // Clean diagonal/vertical leg for "7"
                for (int y = oy; y < oy + dh; y++)
                {
                    float t = (y - oy) / (float)dh;
                    int cx = Mathf.RoundToInt(Mathf.Lerp(ox + dw * 0.42f, ox + dw - thick, t));
                    FillRect(cx, y, thick, 2);
                }
            }
            else if (digit == 8)
            {
                FillRect(ox, oy, dw, thick);                // bottom
                FillRect(ox, midY, dw, thick);              // middle
                FillRect(ox, oy, thick, dh);                // left
                FillRect(ox + dw - thick, oy, thick, dh);   // right
            }
            else if (digit == 9)
            {
                FillRect(ox, oy, dw, thick);                // bottom
                FillRect(ox, midY, dw, thick);              // middle
                FillRect(ox, midY, thick, dh - (midY - oy));// upper-left
                FillRect(ox + dw - thick, oy, thick, dh);   // right
            }
        }

        private static void ConfigureTextureImport(string assetPath, TextureWrapMode wrapMode)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return;

            importer.textureType = TextureImporterType.Default;
            importer.wrapMode = wrapMode;
            importer.mipmapEnabled = true;
            importer.anisoLevel = 4;
            importer.maxTextureSize = 512;
            importer.textureCompression = TextureImporterCompression.Compressed;

            var androidSettings = new TextureImporterPlatformSettings
            {
                name = "Android",
                overridden = true,
                maxTextureSize = 512,
                format = TextureImporterFormat.ASTC_6x6,
                compressionQuality = 50
            };
            importer.SetPlatformTextureSettings(androidSettings);

            var iosSettings = new TextureImporterPlatformSettings
            {
                name = "iPhone",
                overridden = true,
                maxTextureSize = 512,
                format = TextureImporterFormat.ASTC_6x6,
                compressionQuality = 50
            };
            importer.SetPlatformTextureSettings(iosSettings);

            importer.SaveAndReimport();
        }

        private static Material CreateOrUpdateMaterial(string matPath, string texPath, Color baseColor, float metallic, float smoothness)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null)
            {
                urpLit = Shader.Find("Universal Render Pipeline/Simple Lit");
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (mat.shader != urpLit)
            {
                mat.shader = urpLit;
            }

            mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);

            if (!string.IsNullOrEmpty(texPath))
            {
                Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
                mat.SetTexture("_BaseMap", tex);
            }
            else
            {
                mat.SetTexture("_BaseMap", null);
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        // =========================================================================
        // Procedural Mobile 3D Shell Mesh Builder (5 Submeshes)
        //   0: Glass Curtain Wall (undulating tower + podium glazing)
        //   1: Architectural Structure (plinth, podium trim, corner piers, spandrel ledges, crown)
        //   2: Entrance Canopy & Lobby Glass
        //   3: Rooftop Helipad Deck
        //   4: "789" Architectural Entrance Sign
        // =========================================================================

        private sealed class MeshBuilder
        {
            public readonly List<Vector3> Verts = new List<Vector3>();
            public readonly List<Vector3> Normals = new List<Vector3>();
            public readonly List<Vector2> UVs = new List<Vector2>();
            public readonly List<int>[] Submeshes =
            {
                new List<int>(),
                new List<int>(),
                new List<int>(),
                new List<int>(),
                new List<int>()
            };

            public void AddQuad(int submesh, Vector3 bl, Vector3 br, Vector3 tr, Vector3 tl, Vector2 uvBl, Vector2 uvBr, Vector2 uvTr, Vector2 uvTl)
            {
                Vector3 n = Vector3.Cross(tl - bl, br - bl).normalized;
                int i = Verts.Count;
                Verts.Add(bl); Verts.Add(br); Verts.Add(tr); Verts.Add(tl);
                Normals.Add(n); Normals.Add(n); Normals.Add(n); Normals.Add(n);
                UVs.Add(uvBl); UVs.Add(uvBr); UVs.Add(uvTr); UVs.Add(uvTl);

                var tris = Submeshes[submesh];
                tris.Add(i); tris.Add(i + 3); tris.Add(i + 2);
                tris.Add(i); tris.Add(i + 2); tris.Add(i + 1);
            }

            public void AddBox(int submesh, Vector3 center, Vector3 size)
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

                Vector2 z = Vector2.zero, rx = Vector2.right, ry = Vector2.up, o = Vector2.one;
                AddQuad(submesh, p000, p100, p110, p010, z, rx, o, ry); // -Z
                AddQuad(submesh, p101, p001, p011, p111, z, rx, o, ry); // +Z
                AddQuad(submesh, p001, p000, p010, p011, z, rx, o, ry); // -X
                AddQuad(submesh, p100, p101, p111, p110, z, rx, o, ry); // +X
                AddQuad(submesh, p010, p110, p111, p011, z, rx, o, ry); // +Y
                AddQuad(submesh, p001, p101, p100, p000, z, rx, o, ry); // -Y
            }

            public void AddCylinder(int submeshSide, int submeshTop, Vector3 bottomCenter, float radius, float height, int segments, bool mapTopFullCircle)
            {
                float topY = bottomCenter.y + height;
                var sideTris = Submeshes[submeshSide];

                for (int s = 0; s < segments; s++)
                {
                    float a0 = (s / (float)segments) * Mathf.PI * 2f;
                    float a1 = ((s + 1) / (float)segments) * Mathf.PI * 2f;

                    Vector3 n0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
                    Vector3 n1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));

                    Vector3 b0 = bottomCenter + n0 * radius;
                    Vector3 b1 = bottomCenter + n1 * radius;
                    Vector3 t0 = b0 + Vector3.up * height;
                    Vector3 t1 = b1 + Vector3.up * height;

                    int idx = Verts.Count;
                    Verts.Add(b0); Verts.Add(b1); Verts.Add(t1); Verts.Add(t0);
                    Normals.Add(n0); Normals.Add(n1); Normals.Add(n1); Normals.Add(n0);
                    float u0 = s / (float)segments;
                    float u1 = (s + 1) / (float)segments;
                    UVs.Add(new Vector2(u0, 0f)); UVs.Add(new Vector2(u1, 0f));
                    UVs.Add(new Vector2(u1, 1f)); UVs.Add(new Vector2(u0, 1f));

                    // Winding for outward normal when angle increases counter-clockwise around +Y
                    sideTris.Add(idx); sideTris.Add(idx + 3); sideTris.Add(idx + 2);
                    sideTris.Add(idx); sideTris.Add(idx + 2); sideTris.Add(idx + 1);
                }

                // Top cap
                int centerIdx = Verts.Count;
                Verts.Add(new Vector3(bottomCenter.x, topY, bottomCenter.z));
                Normals.Add(Vector3.up);
                UVs.Add(new Vector2(0.5f, 0.5f));

                int ringStart = Verts.Count;
                for (int s = 0; s < segments; s++)
                {
                    float a = (s / (float)segments) * Mathf.PI * 2f;
                    float ca = Mathf.Cos(a);
                    float sa = Mathf.Sin(a);
                    Verts.Add(new Vector3(bottomCenter.x + ca * radius, topY, bottomCenter.z + sa * radius));
                    Normals.Add(Vector3.up);
                    if (mapTopFullCircle)
                    {
                        // Rotate UV 45 degrees so the "H" aligns heroically toward the corner entrance (-X, -Z)
                        float rot = a + Mathf.PI * 0.25f;
                        UVs.Add(new Vector2(0.5f + Mathf.Cos(rot) * 0.5f, 0.5f + Mathf.Sin(rot) * 0.5f));
                    }
                    else
                    {
                        UVs.Add(new Vector2(0.5f + ca * 0.5f, 0.5f + sa * 0.5f));
                    }
                }

                var topTris = Submeshes[submeshTop];
                for (int s = 0; s < segments; s++)
                {
                    int i0 = ringStart + s;
                    int i1 = ringStart + ((s + 1) % segments);
                    topTris.Add(centerIdx);
                    topTris.Add(i1);
                    topTris.Add(i0);
                }
            }

            public void AddExtrudedPolygon(int submeshWall, int submeshCap, List<Vector2> ring, float yBottom, float yTop, float uTilePerMeter, float vTileTotal, bool smoothNormals)
            {
                int n = ring.Count;
                float accumDist = 0f;
                var wallTris = Submeshes[submeshWall];

                if (smoothNormals)
                {
                    int baseIdx = Verts.Count;
                    for (int i = 0; i <= n; i++)
                    {
                        Vector2 prev = ring[(i - 1 + n) % n];
                        Vector2 curr = ring[i % n];
                        Vector2 next = ring[(i + 1) % n];

                        if (i > 0) accumDist += Vector2.Distance(prev, curr);

                        // Ring is ordered clockwise in XZ (looking down from +Y) -> outward normal is right-hand perpendicular
                        Vector2 t0 = (curr - prev).normalized;
                        Vector2 t1 = (next - curr).normalized;
                        Vector2 n0 = new Vector2(-t0.y, t0.x);
                        Vector2 n1 = new Vector2(-t1.y, t1.x);
                        Vector2 avg = (n0 + n1).normalized;
                        Vector3 normal = new Vector3(avg.x, 0f, avg.y);

                        Verts.Add(new Vector3(curr.x, yBottom, curr.y));
                        Normals.Add(normal);
                        UVs.Add(new Vector2(accumDist * uTilePerMeter, 0f));

                        Verts.Add(new Vector3(curr.x, yTop, curr.y));
                        Normals.Add(normal);
                        UVs.Add(new Vector2(accumDist * uTilePerMeter, vTileTotal));
                    }

                    for (int i = 0; i < n; i++)
                    {
                        int b0 = baseIdx + i * 2;
                        int t0 = b0 + 1;
                        int b1 = b0 + 2;
                        int t1 = b0 + 3;

                        wallTris.Add(b0); wallTris.Add(b1); wallTris.Add(t1);
                        wallTris.Add(b0); wallTris.Add(t1); wallTris.Add(t0);
                    }
                }
                else
                {
                    for (int i = 0; i < n; i++)
                    {
                        Vector2 a = ring[i];
                        Vector2 b = ring[(i + 1) % n];
                        float segLen = Vector2.Distance(a, b);
                        float u0 = accumDist * uTilePerMeter;
                        float u1 = (accumDist + segLen) * uTilePerMeter;
                        accumDist += segLen;

                        AddQuad(
                            submeshWall,
                            new Vector3(b.x, yBottom, b.y),
                            new Vector3(a.x, yBottom, a.y),
                            new Vector3(a.x, yTop, a.y),
                            new Vector3(b.x, yTop, b.y),
                            new Vector2(u1, 0f),
                            new Vector2(u0, 0f),
                            new Vector2(u0, vTileTotal),
                            new Vector2(u1, vTileTotal)
                        );
                    }
                }

                // Top cap fan from centroid (valid for star-shaped / convex-like footprints around origin)
                if (submeshCap >= 0)
                {
                    int centerIdx = Verts.Count;
                    Verts.Add(new Vector3(0f, yTop, 0f));
                    Normals.Add(Vector3.up);
                    UVs.Add(new Vector2(0.5f, 0.5f));

                    int start = Verts.Count;
                    for (int i = 0; i < n; i++)
                    {
                        Verts.Add(new Vector3(ring[i].x, yTop, ring[i].y));
                        Normals.Add(Vector3.up);
                        UVs.Add(new Vector2(0.5f + ring[i].x * 0.02f, 0.5f + ring[i].y * 0.02f));
                    }

                    var capTris = Submeshes[submeshCap];
                    for (int i = 0; i < n; i++)
                    {
                        int i0 = start + i;
                        int i1 = start + ((i + 1) % n);
                        capTris.Add(centerIdx);
                        capTris.Add(i0);
                        capTris.Add(i1);
                    }
                }
            }

            public Mesh ToMesh(string meshName)
            {
                var mesh = new Mesh
                {
                    name = meshName,
                    indexFormat = Verts.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16
                };

                mesh.SetVertices(Verts);
                mesh.SetNormals(Normals);
                mesh.SetUVs(0, UVs);
                mesh.subMeshCount = Submeshes.Length;
                for (int s = 0; s < Submeshes.Length; s++)
                {
                    mesh.SetTriangles(Submeshes[s], s);
                }

                mesh.RecalculateBounds();
                mesh.RecalculateTangents();
                return mesh;
            }
        }

        /// <summary>
        /// Generates clockwise XZ perimeter points for the Archipel undulating wavy tower facade.
        /// Each side sweeps smoothly inward/outward with a graceful sinusoidal wave.
        /// </summary>
        private static List<Vector2> BuildWavyTowerRing(float halfWidth, float waveAmp, int samplesPerSide)
        {
            var ring = new List<Vector2>(samplesPerSide * 4);

            // Clockwise in XZ looking down from +Y:
            // Side 0: (-W, -W) -> (-W, +W)  [West / -X]
            // Side 1: (-W, +W) -> (+W, +W)  [North / +Z]
            // Side 2: (+W, +W) -> (+W, -W)  [East / +X]
            // Side 3: (+W, -W) -> (-W, -W)  [South / -Z]
            Vector2[] corners =
            {
                new Vector2(-halfWidth, -halfWidth),
                new Vector2(-halfWidth,  halfWidth),
                new Vector2( halfWidth,  halfWidth),
                new Vector2( halfWidth, -halfWidth)
            };

            Vector2[] outwardDirs =
            {
                new Vector2(-1f,  0f),
                new Vector2( 0f,  1f),
                new Vector2( 1f,  0f),
                new Vector2( 0f, -1f)
            };

            for (int side = 0; side < 4; side++)
            {
                Vector2 a = corners[side];
                Vector2 b = corners[(side + 1) % 4];
                Vector2 outDir = outwardDirs[side];

                for (int s = 0; s < samplesPerSide; s++)
                {
                    float u = s / (float)samplesPerSide;
                    Vector2 p = Vector2.Lerp(a, b, u);
                    // Gentle Archipel wave: swells out smoothly toward center with soft inflection near piers
                    float wave = Mathf.Sin(u * Mathf.PI) * waveAmp - Mathf.Sin(u * Mathf.PI * 3f) * (waveAmp * 0.22f);
                    ring.Add(p + outDir * wave);
                }
            }

            return ring;
        }

        /// <summary>
        /// Generates clockwise XZ perimeter for the 3-story corner podium with beveled/curved entrance at (-X, -Z).
        /// </summary>
        private static List<Vector2> BuildPodiumRing(float halfWidth, float bevel)
        {
            float w = halfWidth;
            float b = bevel;
            return new List<Vector2>
            {
                // Beveled corner facing (-X, -Z) (Hoang Quoc Viet - Hoang Sam corner)
                new Vector2(-w, -w + b),
                new Vector2(-w,  w - 2.0f),
                new Vector2(-w + 2.0f, w),
                new Vector2( w - 2.0f, w),
                new Vector2( w,  w - 2.0f),
                new Vector2( w, -w + 2.0f),
                new Vector2( w - 2.0f, -w),
                new Vector2(-w + b, -w)
            };
        }

        private static Mesh BuildShellMesh(string meshName, int waveSamplesPerSide, bool includeExtrudedLedges, int helipadSegments)
        {
            var mb = new MeshBuilder();

            // 1. Clean Sidewalk / Corner Plinth (40m x 40m x 0.4m)
            mb.AddBox(1, new Vector3(0f, PlinthHeight * 0.5f, 0f), new Vector3(40f, PlinthHeight, 40f));

            // 2. 3-Story Corner Podium
            var podiumRing = BuildPodiumRing(PodiumHalfWidth, PodiumCornerBevel);
            mb.AddExtrudedPolygon(submeshWall: 0, submeshCap: 1, podiumRing, PlinthHeight, PodiumTopY - 0.85f, uTilePerMeter: 0.14f, vTileTotal: PodiumFloors, smoothNormals: false);

            // Podium top cornice band & parapet
            var podiumRimRing = BuildPodiumRing(PodiumHalfWidth + 0.45f, PodiumCornerBevel + 0.15f);
            mb.AddExtrudedPolygon(submeshWall: 1, submeshCap: 1, podiumRimRing, PodiumTopY - 0.85f, PodiumTopY + 0.45f, uTilePerMeter: 0.1f, vTileTotal: 1f, smoothNormals: false);

            // Podium corner entrance portal frame + recessed lobby glass + cantilevered canopy
            BuildCornerEntrance(mb);

            // 3. Undulating 23-Story Main Tower Curtain Wall (Submesh 0)
            var towerGlassRing = BuildWavyTowerRing(TowerHalfWidth, WaveAmplitude, waveSamplesPerSide);
            mb.AddExtrudedPolygon(submeshWall: 0, submeshCap: 1, towerGlassRing, PodiumTopY, TowerTopY, uTilePerMeter: 0.15f, vTileTotal: TowerFloors, smoothNormals: true);

            // 4. Optional crisp 3D horizontal aluminum spandrel ledges on LOD0 (every 2 floors for light polycount + bold silhouette)
            if (includeExtrudedLedges)
            {
                var ledgeRing = BuildWavyTowerRing(TowerHalfWidth + 0.22f, WaveAmplitude + 0.08f, waveSamplesPerSide);
                for (int f = 1; f <= TowerFloors; f += 2)
                {
                    float y = PodiumTopY + f * TowerFloorHeight;
                    mb.AddExtrudedPolygon(submeshWall: 1, submeshCap: -1, ledgeRing, y - 0.22f, y + 0.12f, uTilePerMeter: 0.1f, vTileTotal: 1f, smoothNormals: true);
                }
            }

            // 5. Four Signature Vertical Architectural Corner Piers (running from ground podium to rooftop crown)
            float pierPos = TowerHalfWidth - 0.35f;
            float pierHeight = TowerTopY + 1.3f - PlinthHeight;
            float pierCenterY = PlinthHeight + pierHeight * 0.5f;
            Vector3 pierSize = new Vector3(2.2f, pierHeight, 2.2f);
            mb.AddBox(1, new Vector3(-pierPos, pierCenterY, -pierPos), pierSize);
            mb.AddBox(1, new Vector3(-pierPos, pierCenterY,  pierPos), pierSize);
            mb.AddBox(1, new Vector3( pierPos, pierCenterY,  pierPos), pierSize);
            mb.AddBox(1, new Vector3( pierPos, pierCenterY, -pierPos), pierSize);

            // 6. Rooftop Crown Parapet (follows the wavy tower outline)
            var crownRing = BuildWavyTowerRing(TowerHalfWidth + 0.35f, WaveAmplitude + 0.10f, waveSamplesPerSide);
            mb.AddExtrudedPolygon(submeshWall: 1, submeshCap: 1, crownRing, TowerTopY - 0.25f, TowerTopY + 1.45f, uTilePerMeter: 0.1f, vTileTotal: 1f, smoothNormals: true);

            // 7. Iconic Rooftop Circular Helipad ("H")
            mb.AddCylinder(submeshSide: 1, submeshTop: 1, new Vector3(0f, TowerTopY, 0f), HelipadRadius * 0.72f, HelipadPedestalTopY - TowerTopY, helipadSegments, mapTopFullCircle: false);
            mb.AddCylinder(submeshSide: 1, submeshTop: 3, new Vector3(0f, HelipadPedestalTopY, 0f), HelipadRadius, HelipadDeckTopY - HelipadPedestalTopY, helipadSegments, mapTopFullCircle: true);

            // Thin safety perimeter halo ring around helipad
            mb.AddCylinder(submeshSide: 1, submeshTop: 1, new Vector3(0f, HelipadDeckTopY - 0.14f, 0f), HelipadRadius + 0.55f, 0.10f, helipadSegments, mapTopFullCircle: false);

            return mb.ToMesh(meshName);
        }

        private static void BuildCornerEntrance(MeshBuilder mb)
        {
            // Corner entrance faces (-1, 0, -1) normalized at the beveled corner of the podium
            Vector3 dir = new Vector3(-1f, 0f, -1f).normalized;
            Vector3 right = new Vector3(1f, 0f, -1f).normalized; // tangent along the beveled corner
            float cornerDist = (PodiumHalfWidth * 2f - PodiumCornerBevel) * 0.70710678f;

            // Cantilevered glass canopy projecting outward over entrance
            Vector3 canopyInner = dir * (cornerDist - 0.4f) + Vector3.up * 5.0f;
            Vector3 canopyOuter = dir * (cornerDist + 3.6f) + Vector3.up * 4.85f;
            float halfCanopyW = 4.6f;

            Vector3 cBL = canopyInner - right * halfCanopyW;
            Vector3 cBR = canopyInner + right * halfCanopyW;
            Vector3 cTR = canopyOuter + right * halfCanopyW;
            Vector3 cTL = canopyOuter - right * halfCanopyW;
            Vector3 thick = Vector3.up * 0.28f;

            // Top & bottom glass faces of canopy
            mb.AddQuad(2, cTL + thick, cTR + thick, cBR + thick, cBL + thick, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            mb.AddQuad(2, cBL, cBR, cTR, cTL, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            // Front & side metallic fascia of canopy
            mb.AddQuad(1, cTL, cTR, cTR + thick, cTL + thick, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            mb.AddQuad(1, cBL, cTL, cTL + thick, cBL + thick, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            mb.AddQuad(1, cTR, cBR, cBR + thick, cTR + thick, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);

            // Two slim entrance columns supporting canopy
            float colH = 4.5f;
            Vector3 colL = dir * (cornerDist + 2.8f) - right * 3.4f + Vector3.up * (PlinthHeight + colH * 0.5f);
            Vector3 colR = dir * (cornerDist + 2.8f) + right * 3.4f + Vector3.up * (PlinthHeight + colH * 0.5f);
            mb.AddBox(1, colL, new Vector3(0.45f, colH, 0.45f));
            mb.AddBox(1, colR, new Vector3(0.45f, colH, 0.45f));

            // Recessed double-height lobby glazing panel right behind canopy
            Vector3 lobbyCenter = dir * (cornerDist + 0.08f) + Vector3.up * (PlinthHeight + 2.3f);
            float lw = 3.4f;
            float lh = 2.2f;
            mb.AddQuad(
                2,
                lobbyCenter - right * lw - Vector3.up * lh,
                lobbyCenter + right * lw - Vector3.up * lh,
                lobbyCenter + right * lw + Vector3.up * lh,
                lobbyCenter - right * lw + Vector3.up * lh,
                Vector2.zero, Vector2.right, Vector2.one, Vector2.up
            );

            // Crisp "789" architectural sign mounted on the podium fascia above the canopy
            Vector3 signCenter = dir * (cornerDist + 0.25f) + Vector3.up * 7.6f;
            float sw = 3.2f;
            float sh = 1.0f;
            mb.AddQuad(
                4,
                signCenter - right * sw - Vector3.up * sh,
                signCenter + right * sw - Vector3.up * sh,
                signCenter + right * sw + Vector3.up * sh,
                signCenter - right * sw + Vector3.up * sh,
                Vector2.zero, Vector2.right, Vector2.one, Vector2.up
            );
        }

        private static void SaveMeshAsset(Mesh mesh, string assetPath)
        {
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (existing != null)
            {
                EditorUtility.CopySerialized(mesh, existing);
                EditorUtility.SetDirty(existing);
                Object.DestroyImmediate(mesh);
            }
            else
            {
                AssetDatabase.CreateAsset(mesh, assetPath);
            }
        }

        private static GameObject BuildPrefab(Mesh lod0Mesh, Mesh lod1Mesh, Material[] sharedMaterials)
        {
            var root = new GameObject("PF_Tower789_Shell");
            GameObjectUtility.SetStaticEditorFlags(root, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);

            // LOD0 Child
            var lod0Go = new GameObject("Tower789_LOD0");
            lod0Go.transform.SetParent(root.transform, false);
            GameObjectUtility.SetStaticEditorFlags(lod0Go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            lod0Go.AddComponent<MeshFilter>().sharedMesh = lod0Mesh;
            var r0 = lod0Go.AddComponent<MeshRenderer>();
            r0.sharedMaterials = sharedMaterials;

            // LOD1 Child
            var lod1Go = new GameObject("Tower789_LOD1");
            lod1Go.transform.SetParent(root.transform, false);
            GameObjectUtility.SetStaticEditorFlags(lod1Go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            lod1Go.AddComponent<MeshFilter>().sharedMesh = lod1Mesh;
            var r1 = lod1Go.AddComponent<MeshRenderer>();
            r1.sharedMaterials = sharedMaterials;

            // Mobile-tuned LODGroup
            var lodGroup = root.AddComponent<LODGroup>();
            lodGroup.SetLODs(new[]
            {
                new LOD(0.18f, new Renderer[] { r0 }),
                new LOD(0.02f, new Renderer[] { r1 })
            });
            lodGroup.RecalculateBounds();

            // Lightweight BoxColliders (far cheaper than MeshCollider on mobile)
            var podiumCollider = root.AddComponent<BoxCollider>();
            podiumCollider.center = new Vector3(0f, PodiumTopY * 0.5f, 0f);
            podiumCollider.size = new Vector3(PodiumHalfWidth * 2f, PodiumTopY, PodiumHalfWidth * 2f);

            var towerCollider = root.AddComponent<BoxCollider>();
            towerCollider.center = new Vector3(0f, PodiumTopY + TowerHeight * 0.5f, 0f);
            towerCollider.size = new Vector3((TowerHalfWidth + WaveAmplitude) * 2f, TowerHeight, (TowerHalfWidth + WaveAmplitude) * 2f);

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            return savedPrefab;
        }

        private static void PlaceInActiveScene(GameObject prefab)
        {
            var existing = GameObject.Find("PF_Tower789_Shell");
            if (existing != null)
            {
                Object.DestroyImmediate(existing);
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.name = "PF_Tower789_Shell";
            instance.transform.position = Vector3.zero;
            instance.transform.rotation = Quaternion.identity;

            // Frame Main Camera heroically on the corner entrance (-X, -Z), undulating glass facade, and rooftop helipad
            var mainCam = Camera.main;
            if (mainCam != null)
            {
                mainCam.transform.position = new Vector3(-78f, 68f, -78f);
                mainCam.transform.LookAt(new Vector3(0f, 44f, 0f));
                mainCam.farClipPlane = 1000f;
            }

            // Ensure Scene view focuses on the new tower as well
            Selection.activeGameObject = instance;
            if (SceneView.lastActiveSceneView != null)
            {
                SceneView.lastActiveSceneView.LookAt(new Vector3(0f, 44f, 0f), Quaternion.LookRotation(new Vector3(1f, -0.35f, 1f).normalized), 120f);
            }

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
        }
    }
}
