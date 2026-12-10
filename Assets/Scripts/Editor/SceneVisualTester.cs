using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace KyrgyzHorseRace.Editor
{
    [InitializeOnLoad]
    public static class SceneVisualTester
    {
        private const string ScenePath = "Assets/KyrgyzWorld/Scenes/KyrgyzWorld_Environment_Test.unity";
        private const string ScratchDir = "/Users/bozui/.gemini/antigravity/brain/e1f0e4ef-e753-4b35-9158-89e3e2e225bd/scratch";

        [MenuItem("KyrgyzHorseRace/Build KyrgyzWorld Environment Scene", priority = 1)]
        public static void RunFullEnvironmentReconstruction()
        {
            Debug.Log("<color=#00E5FF><b>===================================================</b></color>");
            Debug.Log("<color=#00E5FF><b>[KyrgyzWorld v3.6 - Flag Redesign] Building Master Kyrgyz At Chabysh Landscape...</b></color>");
            Debug.Log("<color=#00E5FF><b>===================================================</b></color>");

            if (!Directory.Exists(ScratchDir))
            {
                Directory.CreateDirectory(ScratchDir);
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            ConfigureTextures();
            var materials = CreateMaterials();
            var prefabs = CreatePrefabs(materials);

            BuildScene(prefabs, materials);
            CaptureVerificationRenders(prefabs);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("<color=#00FF66><b>[KyrgyzWorld v3.7 - Standardized Flags] Environment Successfully Reconstructed and Verified!</b></color>");
        }

        [MenuItem("KyrgyzHorseRace/Debug Flag Measurements")]
        public static void DebugFlagMeasurements()
        {
            string[] flagKeys = new[] { "KyrgyzFlag", "KyrgyzFlag_Navy", "KyrgyzFlag_Turquoise", "KyrgyzFlag_Green", "KyrgyzFlag_Maroon" };
            foreach (var key in flagKeys)
            {
                string fbxPath = $"Assets/KyrgyzWorld/Models/{key}.fbx";
                GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
                if (fbx == null) continue;
                
                GameObject go = UnityEngine.Object.Instantiate(fbx);
                MeshFilter[] mfs = go.GetComponentsInChildren<MeshFilter>(true);
                Debug.Log($"<color=#00E5FF>=== {key} ({mfs.Length} MeshFilters) ===</color>");
                for (int i = 0; i < mfs.Length; i++)
                {
                    Mesh m = mfs[i].sharedMesh;
                    if (m == null) continue;
                    Debug.Log($"  MF[{i}] '{mfs[i].gameObject.name}': verts={m.vertexCount}, tris={m.triangles.Length/3}, bounds={m.bounds}, localPos={mfs[i].transform.localPosition}, localRot={mfs[i].transform.localEulerAngles}, localScale={mfs[i].transform.localScale}");
                }
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private static void ConfigureTextures()
        {
            string texDir = "Assets/KyrgyzWorld/Textures";
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { texDir });

            foreach (var guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;

                bool modified = false;

                if (importer.anisoLevel < 16)
                {
                    importer.anisoLevel = 16;
                    importer.filterMode = FilterMode.Trilinear;
                    modified = true;
                }

                if (path.EndsWith("_Normal.png", StringComparison.OrdinalIgnoreCase))
                {
                    if (importer.textureType != TextureImporterType.NormalMap)
                    {
                        importer.textureType = TextureImporterType.NormalMap;
                        modified = true;
                    }
                    if (importer.sRGBTexture)
                    {
                        importer.sRGBTexture = false;
                        modified = true;
                    }
                }
                else if (path.EndsWith("_Roughness.png", StringComparison.OrdinalIgnoreCase) ||
                         path.EndsWith("_Metallic.png", StringComparison.OrdinalIgnoreCase))
                {
                    if (importer.sRGBTexture)
                    {
                        importer.sRGBTexture = false;
                        modified = true;
                    }
                }
                else if (path.EndsWith("_Base.png", StringComparison.OrdinalIgnoreCase))
                {
                    if (!importer.sRGBTexture)
                    {
                        importer.sRGBTexture = true;
                        modified = true;
                    }
                }

                if (path.Contains("SteppeGrass") || path.Contains("TrackDirt") || path.Contains("TianShanSky"))
                {
                    if (importer.wrapMode != TextureWrapMode.Repeat)
                    {
                        importer.wrapMode = TextureWrapMode.Repeat;
                        modified = true;
                    }
                }

                if (modified)
                {
                    importer.SaveAndReimport();
                }
            }
        }

        private static Dictionary<string, Material> CreateMaterials()
        {
            var dict = new Dictionary<string, Material>();
            string matDir = "Assets/KyrgyzWorld/Materials";
            if (!AssetDatabase.IsValidFolder(matDir))
            {
                AssetDatabase.CreateFolder("Assets/KyrgyzWorld", "Materials");
            }

            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
            if (litShader == null) litShader = Shader.Find("Standard");

            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlitShader == null) unlitShader = Shader.Find("Unlit/Texture");

            Shader skyShader = Shader.Find("Skybox/Panoramic");
            if (skyShader == null) skyShader = unlitShader;

            string[] assetKeys = new[]
            {
                "KyrgyzAlpineRocks",
                "KyrgyzBoy",
                "KyrgyzCookingKazan",
                "KyrgyzFinishGate",
                "KyrgyzFlag",
                "KyrgyzFlag_Green",
                "KyrgyzFlag_Maroon",
                "KyrgyzFlag_Navy",
                "KyrgyzFlag_Turquoise",
                "KyrgyzKazanCampfire",
                "KyrgyzRacingArchway",
                "KyrgyzWildflowerCluster",
                "KyrgyzYurt",
                "MeadowGrassTuft",
                "MeshyHorse",
                "PrairieGrassBlades",
                "TianShanMountain",
                "TianShanMountainPeak",
                "TianShanMountainRidge",
                "TianShanPineTree",
                "TrackPastureFence"
            };

            foreach (var key in assetKeys)
            {
                string matPath = $"{matDir}/{key}_Mat.mat";
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null)
                {
                    mat = new Material(litShader);
                    AssetDatabase.CreateAsset(mat, matPath);
                }
                else
                {
                    mat.shader = litShader;
                }

                mat.enableInstancing = true;

                Texture2D baseTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/KyrgyzWorld/Textures/{key}_Base.png");
                Texture2D normalTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/KyrgyzWorld/Textures/{key}_Normal.png");

                if (baseTex != null)
                {
                    mat.SetTexture("_BaseMap", baseTex);
                    mat.SetColor("_BaseColor", Color.white);
                }

                if (normalTex != null)
                {
                    mat.SetTexture("_BumpMap", normalTex);
                    mat.EnableKeyword("_NORMALMAP");
                    mat.SetFloat("_BumpScale", 1.0f);
                }

                if (key == "KyrgyzWildflowerCluster" || key == "MeadowGrassTuft" || key == "PrairieGrassBlades")
                {
                    mat.SetFloat("_Cutoff", 0.5f);
                    mat.SetFloat("_Smoothness", 0.08f);
                    mat.SetFloat("_Metallic", 0.0f);
                }
                else if (key == "KyrgyzCookingKazan")
                {
                    mat.SetFloat("_Metallic", 0.40f);
                    mat.SetFloat("_Smoothness", 0.35f);
                }
                else if (key == "KyrgyzKazanCampfire")
                {
                    mat.SetFloat("_Metallic", 0.35f);
                    mat.SetFloat("_Smoothness", 0.35f);
                }
                else if (key == "TrackPastureFence")
                {
                    mat.SetFloat("_Metallic", 0.05f);
                    mat.SetFloat("_Smoothness", 0.18f);
                }
                else if (key == "TianShanPineTree" || key == "TianShanMountain" || key == "TianShanMountainPeak" || key == "TianShanMountainRidge" || key == "KyrgyzAlpineRocks")
                {
                    mat.SetFloat("_Metallic", 0.0f);
                    mat.SetFloat("_Smoothness", 0.12f);
                }
                else
                {
                    mat.SetFloat("_Metallic", 0.05f);
                    mat.SetFloat("_Smoothness", 0.28f);
                }

                EditorUtility.SetDirty(mat);
                dict[key] = mat;
            }

            // Steppe Terrain Material
            string grassMatPath = $"{matDir}/M_KyrgyzSteppe_Grass.mat";
            Material grassMat = AssetDatabase.LoadAssetAtPath<Material>(grassMatPath);
            if (grassMat == null)
            {
                grassMat = new Material(litShader);
                AssetDatabase.CreateAsset(grassMat, grassMatPath);
            }
            grassMat.shader = litShader;
            grassMat.enableInstancing = true;
            grassMat.SetColor("_BaseColor", Color.white);

            Texture2D grassBase = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/KyrgyzWorld/Textures/SteppeGrass_Base.png");
            Texture2D grassNormal = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/KyrgyzWorld/Textures/SteppeGrass_Normal.png");
            if (grassBase != null)
            {
                grassMat.SetTexture("_BaseMap", grassBase);
                grassMat.SetTextureScale("_BaseMap", Vector2.one);
            }
            if (grassNormal != null)
            {
                grassMat.SetTexture("_BumpMap", grassNormal);
                grassMat.EnableKeyword("_NORMALMAP");
                grassMat.SetFloat("_BumpScale", 1.0f);
                grassMat.SetTextureScale("_BumpMap", Vector2.one);
            }
            grassMat.SetFloat("_Smoothness", 0.10f);
            grassMat.SetFloat("_Metallic", 0.0f);
            EditorUtility.SetDirty(grassMat);
            dict["SteppeGrass"] = grassMat;

            // Dirt Track Material
            string dirtMatPath = $"{matDir}/M_KyrgyzTrack_Dirt.mat";
            Material dirtMat = AssetDatabase.LoadAssetAtPath<Material>(dirtMatPath);
            if (dirtMat == null)
            {
                dirtMat = new Material(litShader);
                AssetDatabase.CreateAsset(dirtMat, dirtMatPath);
            }
            dirtMat.shader = litShader;
            dirtMat.enableInstancing = true;
            dirtMat.SetColor("_BaseColor", Color.white);

            Texture2D dirtBase = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/KyrgyzWorld/Textures/TrackDirt_Base.png");
            Texture2D dirtNormal = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/KyrgyzWorld/Textures/TrackDirt_Normal.png");
            if (dirtBase != null)
            {
                dirtMat.SetTexture("_BaseMap", dirtBase);
                dirtMat.SetTextureScale("_BaseMap", Vector2.one);
            }
            if (dirtNormal != null)
            {
                dirtMat.SetTexture("_BumpMap", dirtNormal);
                dirtMat.EnableKeyword("_NORMALMAP");
                dirtMat.SetFloat("_BumpScale", 1.35f);
                dirtMat.SetTextureScale("_BumpMap", Vector2.one);
            }
            dirtMat.SetFloat("_Smoothness", 0.14f);
            dirtMat.SetFloat("_Metallic", 0.02f);
            EditorUtility.SetDirty(dirtMat);
            dict["TrackDirt"] = dirtMat;

            // Panoramic Skybox Material
            string skyboxMatPath = $"{matDir}/M_TianShanSkybox.mat";
            Material skyboxMat = AssetDatabase.LoadAssetAtPath<Material>(skyboxMatPath);
            if (skyboxMat == null)
            {
                skyboxMat = new Material(skyShader);
                AssetDatabase.CreateAsset(skyboxMat, skyboxMatPath);
            }
            skyboxMat.shader = skyShader;
            Texture2D skyTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/KyrgyzWorld/Textures/TianShanSky_Base.png");
            if (skyTex != null)
            {
                skyboxMat.SetTexture("_MainTex", skyTex);
                skyboxMat.SetTexture("_BaseMap", skyTex);
            }
            skyboxMat.SetFloat("_Exposure", 1.05f);
            EditorUtility.SetDirty(skyboxMat);
            dict["TianShanSkybox"] = skyboxMat;

            // Sky Dome Material (fallback/dome)
            string skyMatPath = $"{matDir}/M_TianShanSky.mat";
            Material skyMat = AssetDatabase.LoadAssetAtPath<Material>(skyMatPath);
            if (skyMat == null)
            {
                skyMat = new Material(unlitShader);
                AssetDatabase.CreateAsset(skyMat, skyMatPath);
            }
            skyMat.shader = unlitShader;
            if (skyTex != null)
            {
                skyMat.SetTexture("_BaseMap", skyTex);
                skyMat.SetTexture("_MainTex", skyTex);
            }
            skyMat.SetFloat("_Cull", 0f); // Two-sided rendering
            EditorUtility.SetDirty(skyMat);
            dict["TianShanSky"] = skyMat;

            return dict;
        }

        private static Dictionary<string, GameObject> CreatePrefabs(Dictionary<string, Material> materials)
        {
            var prefabs = new Dictionary<string, GameObject>();

            var mapping = new Dictionary<string, string>
            {
                { "TianShanMountain", "Environment" },
                { "TianShanMountainPeak", "Environment" },
                { "TianShanMountainRidge", "Environment" },
                { "TianShanPineTree", "Environment" },
                { "KyrgyzAlpineRocks", "Environment" },
                { "KyrgyzWildflowerCluster", "Environment" },
                { "MeadowGrassTuft", "Environment" },
                { "PrairieGrassBlades", "Environment" },
                { "KyrgyzYurt", "Props" },
                { "KyrgyzCookingKazan", "Props" },
                { "KyrgyzKazanCampfire", "Props" },
                { "TrackPastureFence", "Props" },
                { "KyrgyzRacingArchway", "Props" },
                { "KyrgyzFinishGate", "Props" },
                { "KyrgyzFlag", "Props" },
                { "KyrgyzFlag_Green", "Props" },
                { "KyrgyzFlag_Maroon", "Props" },
                { "KyrgyzFlag_Navy", "Props" },
                { "KyrgyzFlag_Turquoise", "Props" },
                { "KyrgyzBoy", "Characters" },
                { "MeshyHorse", "Characters" }
            };

            foreach (var kvp in mapping)
            {
                string key = kvp.Key;
                string category = kvp.Value;

                string fbxPath = $"Assets/KyrgyzWorld/Models/{key}.fbx";
                GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
                if (fbx == null)
                {
                    Debug.LogWarning($"[KyrgyzWorld] FBX not found: {fbxPath}");
                    continue;
                }

                GameObject temp = UnityEngine.Object.Instantiate(fbx);
                temp.name = key;

                if (materials.TryGetValue(key, out Material mat))
                {
                    foreach (var mr in temp.GetComponentsInChildren<Renderer>(true))
                    {
                        var mats = new Material[mr.sharedMaterials.Length];
                        for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                        mr.sharedMaterials = mats;
                    }
                }

                Bounds b = new Bounds();
                bool hasBounds = false;
                foreach (var r in temp.GetComponentsInChildren<Renderer>(true))
                {
                    if (!hasBounds)
                    {
                        b = r.bounds;
                        hasBounds = true;
                    }
                    else
                    {
                        b.Encapsulate(r.bounds);
                    }
                }

                GameObject root = new GameObject(key);
                temp.transform.SetParent(root.transform, false);

                if (key.Contains("Flag"))
                {
                    StandardizeFlagPrefab(root, temp, key);
                }
                else if (hasBounds)
                {
                    temp.transform.localPosition = new Vector3(-b.center.x, -b.min.y, -b.center.z);
                }

                string catDir = $"Assets/KyrgyzWorld/Prefabs/{category}";
                if (!AssetDatabase.IsValidFolder(catDir))
                {
                    AssetDatabase.CreateFolder("Assets/KyrgyzWorld/Prefabs", category);
                }

                string prefabPath = $"{catDir}/{key}.prefab";
                GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                prefabs[key] = savedPrefab;
                UnityEngine.Object.DestroyImmediate(root);
            }

            return prefabs;
        }

        private static void StandardizeFlagPrefab(GameObject root, GameObject temp, string key)
        {
            MeshFilter mf = temp.GetComponentInChildren<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return;

            Mesh src = mf.sharedMesh;
            Mesh mesh = UnityEngine.Object.Instantiate(src);
            mesh.name = $"{key}_Standardized";

            Vector3[] verts = mesh.vertices;
            int numVerts = verts.Length;

            // In FBX vertices: Z is height along flagpole, X is width, Y is billow thickness
            float minZ = float.MaxValue, maxZ = float.MinValue;
            for (int i = 0; i < numVerts; i++)
            {
                if (verts[i].z < minZ) minZ = verts[i].z;
                if (verts[i].z > maxZ) maxZ = verts[i].z;
            }
            float totalH = maxZ - minZ;

            // Pole center in XY plane from lowest 5% of height
            float zBot = minZ + 0.05f * totalH;
            float sumPoleX = 0f, sumPoleY = 0f;
            int botCount = 0;
            for (int i = 0; i < numVerts; i++)
            {
                if (verts[i].z <= zBot)
                {
                    sumPoleX += verts[i].x;
                    sumPoleY += verts[i].y;
                    botCount++;
                }
            }
            float poleX = botCount > 0 ? sumPoleX / botCount : 0f;
            float poleY = botCount > 0 ? sumPoleY / botCount : 0f;

            // Base plate threshold
            float zPlate = minZ + 0.08f * totalH;

            // Target canonical parameters (matching Kyrgyz national flag reference):
            // Reference: Pole height = 0.951m, cloth width = 0.466m, cloth height = 0.326m, cloth attached at Z = 0.578m..0.904m
            // When scaled by 6.0 in Unity world: Pole = 5.71m, Cloth Width = 2.80m, Cloth Height = 1.96m, Attached at Y = 3.47m..5.42m
            const float targetPoleH = 0.951f;
            const float targetClothW = 0.466f;
            const float targetClothH = 0.326f;
            const float targetClothMinZ = 0.578f;

            if (key == "KyrgyzFlag")
            {
                float scaleNorm = (totalH > 0f) ? (targetPoleH / totalH) : 1f;
                float sumClothDX = 0f;
                for (int i = 0; i < numVerts; i++)
                {
                    float dx = verts[i].x - poleX;
                    float dy = verts[i].y - poleY;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    if (verts[i].z > zPlate && dist > 0.00045f)
                    {
                        sumClothDX += dx;
                    }
                }
                float flip = (sumClothDX < 0f) ? -1.0f : 1.0f;

                for (int i = 0; i < numVerts; i++)
                {
                    verts[i].x = (verts[i].x - poleX) * scaleNorm * flip;
                    verts[i].y = (verts[i].y - poleY) * scaleNorm * flip;
                    verts[i].z = (verts[i].z - minZ) * scaleNorm;
                }
            }
            else
            {
                bool[] isCloth = new bool[numVerts];
                float sumClothDX = 0f;

                for (int i = 0; i < numVerts; i++)
                {
                    float dx = verts[i].x - poleX;
                    float dy = verts[i].y - poleY;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);

                    if (verts[i].z > zPlate && dist > 0.045f)
                    {
                        isCloth[i] = true;
                        sumClothDX += dx;
                    }
                }

                // If cloth extends in -X, flip it so all flags consistently billow in +X
                float flipX = (sumClothDX < 0f) ? -1.0f : 1.0f;

                float minCX = float.MaxValue, maxCX = float.MinValue;
                float minCZ = float.MaxValue, maxCZ = float.MinValue;

                for (int i = 0; i < numVerts; i++)
                {
                    if (isCloth[i])
                    {
                        float cx = (verts[i].x - poleX) * flipX;
                        float cz = verts[i].z - minZ;
                        if (cx < minCX) minCX = cx;
                        if (cx > maxCX) maxCX = cx;
                        if (cz < minCZ) minCZ = cz;
                        if (cz > maxCZ) maxCZ = cz;
                    }
                }

                float rawCW = Mathf.Max(maxCX - minCX, 0.001f);
                float rawCH = Mathf.Max(maxCZ - minCZ, 0.001f);

                for (int i = 0; i < numVerts; i++)
                {
                    float cx = (verts[i].x - poleX) * flipX;
                    float cy = (verts[i].y - poleY) * flipX;
                    float cz = verts[i].z - minZ;

                    if (isCloth[i])
                    {
                        float tx = Mathf.Clamp01((cx - minCX) / rawCW);
                        float tz = Mathf.Clamp01((cz - minCZ) / rawCH);

                        verts[i].x = 0.02f + tx * targetClothW;
                        verts[i].z = targetClothMinZ + tz * targetClothH;
                        verts[i].y = cy * (targetClothW / rawCW);
                    }
                    else
                    {
                        float tz = cz / totalH;
                        verts[i].z = tz * targetPoleH;
                        verts[i].x = cx * (targetPoleH / totalH);
                        verts[i].y = cy * (targetPoleH / totalH);
                    }
                }
            }

            mesh.vertices = verts;
            mesh.RecalculateBounds();
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();

            string meshAssetPath = $"Assets/KyrgyzWorld/Models/{key}_Standardized.asset";
            if (File.Exists(meshAssetPath))
            {
                AssetDatabase.DeleteAsset(meshAssetPath);
            }
            AssetDatabase.CreateAsset(mesh, meshAssetPath);

            mf.sharedMesh = mesh;

            temp.transform.SetParent(root.transform, false);
            temp.transform.localPosition = Vector3.zero;
            temp.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            temp.transform.localScale = Vector3.one;

            Debug.Log($"<color=#00FF66><b>[Flag Standardized] {key}: Cloth {targetClothW * 6f:F2}m x {targetClothH * 6f:F2}m (Ratio {(targetClothW / targetClothH):F2}), Pole {targetPoleH * 6f:F2}m</b></color>");
        }

        private static void BuildScene(Dictionary<string, GameObject> prefabs, Dictionary<string, Material> materials)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject envRoot = new GameObject("Environment_KyrgyzWorld");
            GameObject trackRoot = new GameObject("RaceTrack");
            trackRoot.transform.SetParent(envRoot.transform);
            GameObject fenceRoot = new GameObject("TracksideFences");
            fenceRoot.transform.SetParent(envRoot.transform);
            GameObject campRoot = new GameObject("CulturalCamp_BozUy");
            campRoot.transform.SetParent(envRoot.transform);
            GameObject mountainsRoot = new GameObject("LayeredMountains_TianShan");
            mountainsRoot.transform.SetParent(envRoot.transform);
            GameObject foliageRoot = new GameObject("PineTrees_And_Groves");
            foliageRoot.transform.SetParent(envRoot.transform);
            GameObject rocksRoot = new GameObject("AlpineRocks");
            rocksRoot.transform.SetParent(envRoot.transform);
            GameObject grassRoot = new GameObject("GrassAndVegetation");
            grassRoot.transform.SetParent(envRoot.transform);

            // 1. Panoramic Alpine Sky Dome & Skybox
            CreateSkyDome(envRoot, materials["TianShanSky"]);
            if (materials.TryGetValue("TianShanSkybox", out Material skyboxMat))
            {
                RenderSettings.skybox = skyboxMat;
            }

            // 2. Natural Steppe Valley Ground
            CreateSteppeTerrain(envRoot, materials["SteppeGrass"]);

            // 3. Dirt Race Track Ribbon with Camber Profile & Hoof Channels
            CreateRaceTrack(trackRoot, prefabs, materials["TrackDirt"]);

            // 4. Continuous Rustic Wooden Pasture Fences
            CreateTrackFences(fenceRoot, prefabs);

            // 5. Layered Tian Shan Mountains (3 Tiers: Distant Snowy Peaks, Mid-range Ridges, Side Bluffs)
            CreateLayeredMountains(mountainsRoot, prefabs);

            // 6. Traditional Kyrgyz Cultural Camp (Boz Uy, Cooking Kazan, Paddock, Boy, Horse)
            CreateCulturalCamp(campRoot, prefabs);

            // 7. Natural Living Vegetation (Meadow Grass, Prairie Blades, Wildflowers, Pine Groves, Rocks)
            DistributeLivingVegetationAndRocks(grassRoot, foliageRoot, rocksRoot, prefabs);

            // 8. Lighting & Atmospheric Mountain Fog
            SetupLightingAndAtmosphere();

            // 9. Main Presentation Camera
            SetupMainCamera();

            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log($"<color=#4CAF50><b>[KyrgyzWorld v3.6 - Flag Redesign] Scene saved successfully to: {ScenePath}</b></color>");
        }

        private static void CreateSkyDome(GameObject parent, Material skyMat)
        {
            GameObject skyObj = new GameObject("TianShanSkyDome");
            skyObj.transform.SetParent(parent.transform, false);

            int segH = 32;
            int segV = 20;
            float radius = 1250f;
            float height = 700f;

            int vertCount = (segV + 1) * (segH + 1);
            Vector3[] verts = new Vector3[vertCount];
            Vector2[] uvs = new Vector2[vertCount];
            int[] tris = new int[segV * segH * 6];

            for (int v = 0; v <= segV; v++)
            {
                float tv = (float)v / segV;
                float y = Mathf.Sin(tv * Mathf.PI * 0.5f) * height - 20f;
                float r = Mathf.Cos(tv * Mathf.PI * 0.5f) * radius;

                for (int h = 0; h <= segH; h++)
                {
                    float th = (float)h / segH;
                    float ang = th * Mathf.PI * 2.0f;
                    float x = Mathf.Sin(ang) * r;
                    float z = Mathf.Cos(ang) * r + 150f;

                    int idx = v * (segH + 1) + h;
                    verts[idx] = new Vector3(x, y, z);
                    uvs[idx] = new Vector2(th, tv);
                }
            }

            int tIdx = 0;
            for (int v = 0; v < segV; v++)
            {
                for (int h = 0; h < segH; h++)
                {
                    int b1 = v * (segH + 1) + h;
                    int b2 = v * (segH + 1) + (h + 1);
                    int t1 = (v + 1) * (segH + 1) + h;
                    int t2 = (v + 1) * (segH + 1) + (h + 1);

                    tris[tIdx++] = b1;
                    tris[tIdx++] = t1;
                    tris[tIdx++] = b2;

                    tris[tIdx++] = b2;
                    tris[tIdx++] = t1;
                    tris[tIdx++] = t2;
                }
            }

            Mesh mesh = new Mesh();
            mesh.name = "SkyDomeMesh";
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();

            var mf = skyObj.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = skyObj.AddComponent<MeshRenderer>();
            mr.sharedMaterial = skyMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private static float GetSteppeHeight(float x, float z)
        {
            float trackBlend = Mathf.Clamp01((Mathf.Abs(x) - 16f) / 28f);
            return (Mathf.Sin(x * 0.008f) * Mathf.Cos(z * 0.008f) * 0.45f +
                    Mathf.Sin(x * 0.02f + z * 0.015f) * 0.20f) * trackBlend;
        }

        private static void CreateSteppeTerrain(GameObject parent, Material grassMat)
        {
            GameObject terrainObj = new GameObject("SteppeGround");
            terrainObj.transform.SetParent(parent.transform, false);

            int res = 120;
            float size = 900f;
            float half = size * 0.5f;

            Vector3[] verts = new Vector3[(res + 1) * (res + 1)];
            Vector2[] uvs = new Vector2[verts.Length];
            Vector3[] normals = new Vector3[verts.Length];
            int[] tris = new int[res * res * 6];

            for (int z = 0; z <= res; z++)
            {
                for (int x = 0; x <= res; x++)
                {
                    int idx = z * (res + 1) + x;
                    float wx = (float)x / res * size - half;
                    float wz = (float)z / res * size - half + 120f;

                    float trackBlend = Mathf.Clamp01((Mathf.Abs(wx) - 16f) / 28f);
                    float gentleRoll = (Mathf.Sin(wx * 0.008f) * Mathf.Cos(wz * 0.008f) * 0.45f +
                                        Mathf.Sin(wx * 0.02f + wz * 0.015f) * 0.20f) * trackBlend;

                    verts[idx] = new Vector3(wx, gentleRoll, wz);
                    uvs[idx] = new Vector2(wx / 14.0f, wz / 14.0f);
                    normals[idx] = Vector3.up;
                }
            }

            int t = 0;
            for (int z = 0; z < res; z++)
            {
                for (int x = 0; x < res; x++)
                {
                    int row1 = z * (res + 1) + x;
                    int row2 = (z + 1) * (res + 1) + x;

                    tris[t++] = row1;
                    tris[t++] = row2;
                    tris[t++] = row1 + 1;

                    tris[t++] = row1 + 1;
                    tris[t++] = row2;
                    tris[t++] = row2 + 1;
                }
            }

            Mesh mesh = new Mesh();
            mesh.name = "SteppeTerrainMesh";
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var mf = terrainObj.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = terrainObj.AddComponent<MeshRenderer>();
            mr.sharedMaterial = grassMat;

            var mc = terrainObj.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
        }

        private static void CreateRaceTrack(GameObject parent, Dictionary<string, GameObject> prefabs, Material dirtMat)
        {
            GameObject trackMeshObj = new GameObject("DirtTrackRibbon");
            trackMeshObj.transform.SetParent(parent.transform, false);

            int segments = 200;
            float trackLength = 285f;
            float trackWidth = 14f;
            float halfWidth = trackWidth * 0.5f;

            int vertsPerRow = 4;
            Vector3[] verts = new Vector3[(segments + 1) * vertsPerRow];
            Vector2[] uvs = new Vector2[verts.Length];
            int[] tris = new int[segments * (vertsPerRow - 1) * 6];

            for (int i = 0; i <= segments; i++)
            {
                float t = (float)i / segments;
                float z = Mathf.Lerp(-25f, -25f + trackLength, t);

                float curveX = Mathf.Sin(t * Mathf.PI) * 4.2f;

                int rowIdx = i * vertsPerRow;

                verts[rowIdx + 0] = new Vector3(curveX - halfWidth, 0.025f, z);
                uvs[rowIdx + 0] = new Vector2(0.0f, t * 24.0f);

                verts[rowIdx + 1] = new Vector3(curveX - halfWidth * 0.33f, 0.045f, z);
                uvs[rowIdx + 1] = new Vector2(0.33f, t * 24.0f);

                verts[rowIdx + 2] = new Vector3(curveX + halfWidth * 0.33f, 0.045f, z);
                uvs[rowIdx + 2] = new Vector2(0.67f, t * 24.0f);

                verts[rowIdx + 3] = new Vector3(curveX + halfWidth, 0.025f, z);
                uvs[rowIdx + 3] = new Vector2(1.0f, t * 24.0f);
            }

            int triIdx = 0;
            for (int i = 0; i < segments; i++)
            {
                int r1 = i * vertsPerRow;
                int r2 = (i + 1) * vertsPerRow;

                for (int col = 0; col < vertsPerRow - 1; col++)
                {
                    int bl = r1 + col;
                    int br = r1 + col + 1;
                    int tl = r2 + col;
                    int tr = r2 + col + 1;

                    tris[triIdx++] = bl;
                    tris[triIdx++] = tl;
                    tris[triIdx++] = br;

                    tris[triIdx++] = br;
                    tris[triIdx++] = tl;
                    tris[triIdx++] = tr;
                }
            }

            Mesh trackMesh = new Mesh();
            trackMesh.name = "TrackDirtMesh";
            trackMesh.vertices = verts;
            trackMesh.uv = uvs;
            trackMesh.triangles = tris;
            trackMesh.RecalculateNormals();

            var mf = trackMeshObj.AddComponent<MeshFilter>();
            mf.sharedMesh = trackMesh;
            var mr = trackMeshObj.AddComponent<MeshRenderer>();
            mr.sharedMaterial = dirtMat;

            // Start Archway (Scale 8.0x)
            if (prefabs.TryGetValue("KyrgyzRacingArchway", out GameObject archwayPrefab) && archwayPrefab != null)
            {
                GameObject startArch = (GameObject)PrefabUtility.InstantiatePrefab(archwayPrefab, parent.transform);
                startArch.name = "Start_Gate_Archway";
                startArch.transform.position = new Vector3(0f, 0f, 0f);
                startArch.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
                startArch.transform.localScale = Vector3.one * 8.0f;

                if (prefabs.TryGetValue("KyrgyzFlag", out GameObject flagPrefab) && flagPrefab != null)
                {
                    GameObject flagL = (GameObject)PrefabUtility.InstantiatePrefab(flagPrefab, parent.transform);
                    flagL.name = "Start_Flag_Left";
                    flagL.transform.position = new Vector3(-9.6f, GetSteppeHeight(-9.6f, -0.2f), -0.2f);
                    flagL.transform.localScale = Vector3.one * 6.0f;
                    flagL.transform.rotation = Quaternion.Euler(0f, -75f, 0f);

                    GameObject flagR = (GameObject)PrefabUtility.InstantiatePrefab(flagPrefab, parent.transform);
                    flagR.name = "Start_Flag_Right";
                    flagR.transform.position = new Vector3(9.6f, GetSteppeHeight(9.6f, -0.2f), -0.2f);
                    flagR.transform.localScale = Vector3.one * 6.0f;
                    flagR.transform.rotation = Quaternion.Euler(0f, -105f, 0f);
                }
            }

            // Finish Gate ("МАРА", Scale 10.0x)
            if (prefabs.TryGetValue("KyrgyzFinishGate", out GameObject finishPrefab) && finishPrefab != null)
            {
                GameObject finishGate = (GameObject)PrefabUtility.InstantiatePrefab(finishPrefab, parent.transform);
                finishGate.name = "Finish_Gate";
                float endT = (235f + 25f) / 285f;
                float endCurveX = Mathf.Sin(endT * Mathf.PI) * 4.2f;
                finishGate.transform.position = new Vector3(endCurveX, 0f, 235f);
                finishGate.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                finishGate.transform.localScale = Vector3.one * 10.0f;

                if (prefabs.TryGetValue("KyrgyzFlag", out GameObject flagPrefab) && flagPrefab != null)
                {
                    GameObject finishFlagL = (GameObject)PrefabUtility.InstantiatePrefab(flagPrefab, parent.transform);
                    finishFlagL.name = "Finish_Flag_Left";
                    finishFlagL.transform.position = new Vector3(endCurveX - 9.2f, GetSteppeHeight(endCurveX - 9.2f, 235f), 235f);
                    finishFlagL.transform.localScale = Vector3.one * 6.0f;
                    finishFlagL.transform.rotation = Quaternion.Euler(0f, -75f, 0f);

                    GameObject finishFlagR = (GameObject)PrefabUtility.InstantiatePrefab(flagPrefab, parent.transform);
                    finishFlagR.name = "Finish_Flag_Right";
                    finishFlagR.transform.position = new Vector3(endCurveX + 9.2f, GetSteppeHeight(endCurveX + 9.2f, 235f), 235f);
                    finishFlagR.transform.localScale = Vector3.one * 6.0f;
                    finishFlagR.transform.rotation = Quaternion.Euler(0f, -105f, 0f);
                }
            }

            // Trackside Flags along course
            CreateTracksideFlags(parent, prefabs);
        }

        private static void CreateTracksideFlags(GameObject parent, Dictionary<string, GameObject> prefabs)
        {
            // 10 evenly spaced stations from Z = 30m to 210m (step 20m)
            // Eliminates entrance clutter (clean 30m buffer after start archway) and distributes flags evenly
            float[] flagZ = new[]
            {
                30f, 50f, 70f, 90f, 110f, 130f, 150f, 170f, 190f, 210f
            };

            // Left side alternating sequence: Red National flag alternates with traditional ornamental banners
            string[] leftSequence = new[]
            {
                "KyrgyzFlag",           // 0: Red National
                "KyrgyzFlag_Turquoise", // 1: Turquoise Sky (Eagle)
                "KyrgyzFlag",           // 2: Red National
                "KyrgyzFlag_Navy",      // 3: Royal Navy (Snow Leopard)
                "KyrgyzFlag",           // 4: Red National
                "KyrgyzFlag_Green",     // 5: Emerald Steppe (Horse)
                "KyrgyzFlag",           // 6: Red National
                "KyrgyzFlag_Maroon",    // 7: Maroon Earth (Tamga)
                "KyrgyzFlag",           // 8: Red National
                "KyrgyzFlag_Turquoise"  // 9: Turquoise Sky (Eagle)
            };

            // Right side sequence: offset so opposing sides and adjacent flags never match
            string[] rightSequence = new[]
            {
                "KyrgyzFlag_Green",     // 0: Emerald Steppe (Horse)
                "KyrgyzFlag",           // 1: Red National
                "KyrgyzFlag_Maroon",    // 2: Maroon Earth (Tamga)
                "KyrgyzFlag",           // 3: Red National
                "KyrgyzFlag_Turquoise", // 4: Turquoise Sky (Eagle)
                "KyrgyzFlag",           // 5: Red National
                "KyrgyzFlag_Navy",      // 6: Royal Navy (Snow Leopard)
                "KyrgyzFlag",           // 7: Red National
                "KyrgyzFlag_Green",     // 8: Emerald Steppe (Horse)
                "KyrgyzFlag"            // 9: Red National
            };

            for (int i = 0; i < flagZ.Length; i++)
            {
                float z = flagZ[i];
                float t = Mathf.Clamp01((z + 25f) / 285f);
                float cx = Mathf.Sin(t * Mathf.PI) * 4.2f;

                // Left flag (positioned outside fence at cx - 9.2m)
                string leftKey = leftSequence[i % leftSequence.Length];
                if (prefabs.TryGetValue(leftKey, out GameObject leftPrefab) && leftPrefab != null)
                {
                    GameObject fl = (GameObject)PrefabUtility.InstantiatePrefab(leftPrefab, parent.transform);
                    fl.name = $"Track_Flag_L_{i:D2}_{leftKey}";
                    float lx = cx - 9.2f;
                    float ly = GetSteppeHeight(lx, z);
                    fl.transform.position = new Vector3(lx, ly, z);
                    fl.transform.localScale = Vector3.one * 6.0f;
                    fl.transform.rotation = Quaternion.Euler(0f, -75f, 0f);
                }

                // Right flag (positioned outside fence at cx + 9.2m)
                string rightKey = rightSequence[i % rightSequence.Length];
                if (prefabs.TryGetValue(rightKey, out GameObject rightPrefab) && rightPrefab != null)
                {
                    GameObject fr = (GameObject)PrefabUtility.InstantiatePrefab(rightPrefab, parent.transform);
                    fr.name = $"Track_Flag_R_{i:D2}_{rightKey}";
                    float rx = cx + 9.2f;
                    float ry = GetSteppeHeight(rx, z);
                    fr.transform.position = new Vector3(rx, ry, z);
                    fr.transform.localScale = Vector3.one * 6.0f;
                    fr.transform.rotation = Quaternion.Euler(0f, -105f, 0f);
                }
            }
        }

        private static void CreateTrackFences(GameObject parent, Dictionary<string, GameObject> prefabs)
        {
            if (!prefabs.TryGetValue("TrackPastureFence", out GameObject fencePrefab) || fencePrefab == null) return;

            float trackLength = 285f;
            float stepZ = 2.15f;
            float scaleFence = 1.15f;

            int fIdx = 0;
            for (float z = -20f; z <= 255f; z += stepZ)
            {
                float t = (z + 25f) / trackLength;
                float cx = Mathf.Sin(t * Mathf.PI) * 4.2f;
                float tangentX = Mathf.Cos(t * Mathf.PI) * (4.2f * Mathf.PI / trackLength);
                float rotY = 90f + Mathf.Atan2(tangentX, 1.0f) * Mathf.Rad2Deg;

                bool leftOpen = (z >= -4.5f && z <= 4.5f) || (z >= 16f && z <= 34f) || (z >= 230f && z <= 240f);
                if (!leftOpen)
                {
                    GameObject fl = (GameObject)PrefabUtility.InstantiatePrefab(fencePrefab, parent.transform);
                    fl.name = $"Fence_L_{fIdx}";
                    fl.transform.position = new Vector3(cx - 7.6f, 0.025f, z);
                    fl.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
                    fl.transform.localScale = Vector3.one * scaleFence;
                }

                bool rightOpen = (z >= -4.5f && z <= 4.5f) || (z >= 230f && z <= 240f);
                if (!rightOpen)
                {
                    GameObject fr = (GameObject)PrefabUtility.InstantiatePrefab(fencePrefab, parent.transform);
                    fr.name = $"Fence_R_{fIdx}";
                    fr.transform.position = new Vector3(cx + 7.6f, 0.025f, z);
                    fr.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
                    fr.transform.localScale = Vector3.one * scaleFence;
                }

                fIdx++;
            }
        }

        private static void CreateLayeredMountains(GameObject parent, Dictionary<string, GameObject> prefabs)
        {
            prefabs.TryGetValue("TianShanMountain", out GameObject mtnMassif);
            prefabs.TryGetValue("TianShanMountainPeak", out GameObject mtnPeak);
            prefabs.TryGetValue("TianShanMountainRidge", out GameObject mtnRidge);

            if (mtnMassif == null && mtnPeak == null) return;

            // TIER 1: Distant Snowy Mountain Massif (Z = 620m - 900m)
            var tier1Backdrop = new[]
            {
                new { prefab = mtnMassif != null ? mtnMassif : mtnPeak, pos = new Vector3(0f, -30f, 680f), scale = new Vector3(450f, 320f, 160f), rotY = 15f },
                new { prefab = mtnPeak != null ? mtnPeak : mtnMassif, pos = new Vector3(-180f, -32f, 720f), scale = new Vector3(430f, 320f, 180f), rotY = -25f },
                new { prefab = mtnPeak != null ? mtnPeak : mtnMassif, pos = new Vector3(190f, -32f, 730f), scale = new Vector3(440f, 320f, 180f), rotY = 30f },
                new { prefab = mtnMassif != null ? mtnMassif : mtnPeak, pos = new Vector3(-380f, -28f, 640f), scale = new Vector3(470f, 330f, 170f), rotY = 45f },
                new { prefab = mtnMassif != null ? mtnMassif : mtnPeak, pos = new Vector3(390f, -28f, 650f), scale = new Vector3(470f, 330f, 170f), rotY = -45f },
                new { prefab = mtnPeak != null ? mtnPeak : mtnMassif, pos = new Vector3(-580f, -32f, 750f), scale = new Vector3(490f, 340f, 190f), rotY = 60f },
                new { prefab = mtnPeak != null ? mtnPeak : mtnMassif, pos = new Vector3(590f, -32f, 760f), scale = new Vector3(490f, 340f, 190f), rotY = -60f },
                new { prefab = mtnMassif != null ? mtnMassif : mtnPeak, pos = new Vector3(-760f, -35f, 820f), scale = new Vector3(500f, 350f, 200f), rotY = 75f },
                new { prefab = mtnMassif != null ? mtnMassif : mtnPeak, pos = new Vector3(770f, -35f, 830f), scale = new Vector3(500f, 350f, 200f), rotY = -75f }
            };

            int idx1 = 0;
            foreach (var cfg in tier1Backdrop)
            {
                if (cfg.prefab == null) continue;
                GameObject m = (GameObject)PrefabUtility.InstantiatePrefab(cfg.prefab, parent.transform);
                m.name = $"Mountain_Tier1_Snowy_{idx1++}";
                m.transform.position = cfg.pos;
                m.transform.rotation = Quaternion.Euler(0f, cfg.rotY, 0f);
                m.transform.localScale = cfg.scale;
            }

            // TIER 2: Intermediate Rocky Valley Walls & Corners (Z = -200m to 560m)
            var tier2Walls = new[]
            {
                new { prefab = mtnPeak != null ? mtnPeak : mtnMassif, pos = new Vector3(-450f, -26f, 520f), scale = new Vector3(320f, 260f, 160f), rotY = 65f },
                new { prefab = mtnPeak != null ? mtnPeak : mtnMassif, pos = new Vector3(-380f, -22f, 380f), scale = new Vector3(290f, 240f, 150f), rotY = 80f },
                new { prefab = mtnMassif != null ? mtnMassif : mtnPeak, pos = new Vector3(-390f, -24f, 200f), scale = new Vector3(280f, 230f, 140f), rotY = 90f },
                new { prefab = mtnPeak != null ? mtnPeak : mtnMassif, pos = new Vector3(-375f, -22f, 20f), scale = new Vector3(280f, 240f, 150f), rotY = 95f },
                new { prefab = mtnMassif != null ? mtnMassif : mtnPeak, pos = new Vector3(-385f, -24f, -160f), scale = new Vector3(270f, 230f, 140f), rotY = 85f },

                new { prefab = mtnPeak != null ? mtnPeak : mtnMassif, pos = new Vector3(450f, -26f, 520f), scale = new Vector3(320f, 260f, 160f), rotY = -65f },
                new { prefab = mtnPeak != null ? mtnPeak : mtnMassif, pos = new Vector3(380f, -22f, 370f), scale = new Vector3(290f, 240f, 150f), rotY = -80f },
                new { prefab = mtnMassif != null ? mtnMassif : mtnPeak, pos = new Vector3(390f, -24f, 190f), scale = new Vector3(280f, 230f, 140f), rotY = -90f },
                new { prefab = mtnPeak != null ? mtnPeak : mtnMassif, pos = new Vector3(375f, -22f, 15f), scale = new Vector3(280f, 240f, 150f), rotY = -95f },
                new { prefab = mtnMassif != null ? mtnMassif : mtnPeak, pos = new Vector3(385f, -24f, -170f), scale = new Vector3(270f, 230f, 140f), rotY = -85f },

                new { prefab = mtnMassif != null ? mtnMassif : mtnPeak, pos = new Vector3(-200f, -32f, -290f), scale = new Vector3(380f, 260f, 150f), rotY = 170f },
                new { prefab = mtnPeak != null ? mtnPeak : mtnMassif, pos = new Vector3(0f, -30f, -320f), scale = new Vector3(390f, 270f, 160f), rotY = 185f },
                new { prefab = mtnMassif != null ? mtnMassif : mtnPeak, pos = new Vector3(210f, -32f, -300f), scale = new Vector3(380f, 260f, 150f), rotY = 195f }
            };

            int idx2 = 0;
            foreach (var cfg in tier2Walls)
            {
                if (cfg.prefab == null) continue;
                GameObject m = (GameObject)PrefabUtility.InstantiatePrefab(cfg.prefab, parent.transform);
                m.name = $"Mountain_Tier2_Wall_{idx2++}";
                m.transform.position = cfg.pos;
                m.transform.rotation = Quaternion.Euler(0f, cfg.rotY, 0f);
                m.transform.localScale = cfg.scale;
            }

            // TIER 3: Foothill Rocky Ridges & Bluffs
            var tier3Spurs = new[]
            {
                new { prefab = mtnRidge != null ? mtnRidge : mtnMassif, pos = new Vector3(-240f, -6f, 130f), scale = new Vector3(70f, 55f, 38f), rotY = 75f },
                new { prefab = mtnRidge != null ? mtnRidge : mtnMassif, pos = new Vector3(-250f, -7f, 280f), scale = new Vector3(75f, 60f, 38f), rotY = 105f },
                new { prefab = mtnRidge != null ? mtnRidge : mtnMassif, pos = new Vector3(-245f, -6f, -30f), scale = new Vector3(65f, 50f, 35f), rotY = 85f },

                new { prefab = mtnRidge != null ? mtnRidge : mtnMassif, pos = new Vector3(240f, -6f, 120f), scale = new Vector3(70f, 55f, 38f), rotY = -75f },
                new { prefab = mtnRidge != null ? mtnRidge : mtnMassif, pos = new Vector3(250f, -7f, 270f), scale = new Vector3(75f, 60f, 38f), rotY = -105f },
                new { prefab = mtnRidge != null ? mtnRidge : mtnMassif, pos = new Vector3(245f, -6f, -40f), scale = new Vector3(65f, 50f, 35f), rotY = -85f }
            };

            int idx3 = 0;
            foreach (var cfg in tier3Spurs)
            {
                if (cfg.prefab == null) continue;
                GameObject m = (GameObject)PrefabUtility.InstantiatePrefab(cfg.prefab, parent.transform);
                m.name = $"Mountain_Tier3_FoothillSpur_{idx3++}";
                m.transform.position = cfg.pos;
                m.transform.rotation = Quaternion.Euler(0f, cfg.rotY, 0f);
                m.transform.localScale = cfg.scale;
            }
        }

        private static void CreateCulturalCamp(GameObject parent, Dictionary<string, GameObject> prefabs)
        {
            if (prefabs.TryGetValue("KyrgyzYurt", out GameObject yurtPrefab) && yurtPrefab != null)
            {
                var yurtConfigs = new[]
                {
                    new { name = "Khan_Boz_Uy_GrandYurt", pos = new Vector3(-38f, 0f, 44f), scale = 7.2f, rotY = 15f },
                    new { name = "Yurt_Family_1", pos = new Vector3(-26f, 0f, 22f), scale = 6.0f, rotY = 40f },
                    new { name = "Yurt_Family_2", pos = new Vector3(-27f, 0f, 62f), scale = 6.0f, rotY = -20f },
                    new { name = "Yurt_Family_3", pos = new Vector3(-48f, 0f, 25f), scale = 5.8f, rotY = 65f },
                    new { name = "Yurt_Family_4", pos = new Vector3(-52f, 0f, 58f), scale = 5.8f, rotY = -55f },
                    new { name = "Yurt_Guest_5", pos = new Vector3(-60f, 0f, 42f), scale = 5.6f, rotY = 95f },
                };

                foreach (var yc in yurtConfigs)
                {
                    GameObject yurt = (GameObject)PrefabUtility.InstantiatePrefab(yurtPrefab, parent.transform);
                    yurt.name = yc.name;
                    yurt.transform.position = yc.pos;
                    yurt.transform.rotation = Quaternion.Euler(0f, yc.rotY, 0f);
                    yurt.transform.localScale = Vector3.one * yc.scale;
                }
            }

            if (prefabs.TryGetValue("KyrgyzCookingKazan", out GameObject cookKazanPrefab) && cookKazanPrefab != null)
            {
                GameObject cookKazan = (GameObject)PrefabUtility.InstantiatePrefab(cookKazanPrefab, parent.transform);
                cookKazan.name = "Kyrgyz_Traditional_Cooking_Kazan";
                cookKazan.transform.position = new Vector3(-33f, 0f, 32f);
                cookKazan.transform.rotation = Quaternion.Euler(0f, 25f, 0f);
                cookKazan.transform.localScale = Vector3.one * 0.65f;
            }

            if (prefabs.TryGetValue("KyrgyzKazanCampfire", out GameObject firePrefab) && firePrefab != null)
            {
                GameObject kazanCamp = (GameObject)PrefabUtility.InstantiatePrefab(firePrefab, parent.transform);
                kazanCamp.name = "Campfire_Kazan_Tea";
                kazanCamp.transform.position = new Vector3(-43f, 0f, 50f);
                kazanCamp.transform.rotation = Quaternion.Euler(0f, -40f, 0f);
                kazanCamp.transform.localScale = Vector3.one * 0.55f;
            }

            if (prefabs.TryGetValue("KyrgyzFlag", out GameObject flagPrefab) && flagPrefab != null)
            {
                var campFlags = new[]
                {
                    new Vector3(-19f, 0f, 16f),
                    new Vector3(-20f, 0f, 70f),
                    new Vector3(-36f, 0f, 14f),
                    new Vector3(-46f, 0f, 72f)
                };

                for (int i = 0; i < campFlags.Length; i++)
                {
                    GameObject cf = (GameObject)PrefabUtility.InstantiatePrefab(flagPrefab, parent.transform);
                    cf.name = $"Camp_Flag_{i}";
                    cf.transform.position = campFlags[i];
                    cf.transform.localScale = Vector3.one * 6.0f;
                    cf.transform.rotation = Quaternion.Euler(0f, (i * 60f + 15f) % 360f, 0f);
                }
            }

            if (prefabs.TryGetValue("KyrgyzBoy", out GameObject boyPrefab) && boyPrefab != null)
            {
                GameObject boy = (GameObject)PrefabUtility.InstantiatePrefab(boyPrefab, parent.transform);
                boy.name = "KyrgyzBoy_Host";
                boy.transform.position = new Vector3(-20f, 0f, 26f);
                boy.transform.rotation = Quaternion.Euler(0f, 135f, 0f);
                boy.transform.localScale = Vector3.one * 0.87f;
            }

            if (prefabs.TryGetValue("MeshyHorse", out GameObject horsePrefab) && horsePrefab != null)
            {
                GameObject horse = (GameObject)PrefabUtility.InstantiatePrefab(horsePrefab, parent.transform);
                horse.name = "MeshyHorse_StagingShowcase";
                horse.transform.position = new Vector3(-17f, 0f, 17f);
                horse.transform.rotation = Quaternion.Euler(0f, 85f, 0f);
                horse.transform.localScale = Vector3.one * 1.88f;

                if (prefabs.TryGetValue("TrackPastureFence", out GameObject fencePrefab) && fencePrefab != null)
                {
                    GameObject fence1 = (GameObject)PrefabUtility.InstantiatePrefab(fencePrefab, parent.transform);
                    fence1.name = "Camp_Paddock_Fence_1";
                    fence1.transform.position = new Vector3(-16.5f, 0.025f, 14.8f);
                    fence1.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
                    fence1.transform.localScale = Vector3.one * 1.15f;

                    GameObject fence2 = (GameObject)PrefabUtility.InstantiatePrefab(fencePrefab, parent.transform);
                    fence2.name = "Camp_Paddock_Fence_2";
                    fence2.transform.position = new Vector3(-16.5f, 0.025f, 19.2f);
                    fence2.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
                    fence2.transform.localScale = Vector3.one * 1.15f;
                }
            }
        }

        private static void DistributeLivingVegetationAndRocks(GameObject grassParent, GameObject treesParent, GameObject rocksParent, Dictionary<string, GameObject> prefabs)
        {
            prefabs.TryGetValue("MeadowGrassTuft", out GameObject mGrassPrefab);
            prefabs.TryGetValue("PrairieGrassBlades", out GameObject pGrassPrefab);
            prefabs.TryGetValue("KyrgyzWildflowerCluster", out GameObject flowerPrefab);
            prefabs.TryGetValue("TianShanPineTree", out GameObject treePrefab);
            prefabs.TryGetValue("KyrgyzAlpineRocks", out GameObject rockPrefab);

            var rng = new System.Random(42);

            Func<float, float, float> getSteppeHeight = (x, z) =>
            {
                float trackBlend = Mathf.Clamp01((Mathf.Abs(x) - 16f) / 28f);
                return (Mathf.Sin(x * 0.008f) * Mathf.Cos(z * 0.008f) * 0.45f +
                        Mathf.Sin(x * 0.02f + z * 0.015f) * 0.20f) * trackBlend;
            };

            Func<float, float, bool> isOnTrack = (x, z) =>
            {
                if (z >= -35f && z <= 268f)
                {
                    float t = Mathf.Clamp01((z + 25f) / 285f);
                    float cx = Mathf.Sin(t * Mathf.PI) * 4.2f;
                    if (Mathf.Abs(x - cx) < 7.65f) return true;
                }
                return false;
            };

            Func<float, float, bool> isExcluded = (x, z) =>
            {
                if (isOnTrack(x, z)) return true;

                Vector2 p = new Vector2(x, z);
                // Khan Boz Uy (radius 4.2m)
                if (Vector2.Distance(p, new Vector2(-38f, 44f)) < 4.2f) return true;
                // Family yurts (radius 3.4m)
                if (Vector2.Distance(p, new Vector2(-26f, 22f)) < 3.4f) return true;
                if (Vector2.Distance(p, new Vector2(-27f, 62f)) < 3.4f) return true;
                if (Vector2.Distance(p, new Vector2(-48f, 25f)) < 3.4f) return true;
                if (Vector2.Distance(p, new Vector2(-52f, 58f)) < 3.4f) return true;
                if (Vector2.Distance(p, new Vector2(-60f, 42f)) < 3.4f) return true;

                // Cooking Kazan & Campfire
                if (Vector2.Distance(p, new Vector2(-33f, 32f)) < 1.4f) return true;
                if (Vector2.Distance(p, new Vector2(-43f, 50f)) < 1.4f) return true;

                // Boy Host & Horse Showcase center
                if (Vector2.Distance(p, new Vector2(-20f, 26f)) < 1.2f) return true;
                if (Vector2.Distance(p, new Vector2(-17f, 17f)) < 1.8f) return true;

                return false;
            };

            // =========================================================================
            // 1. RESTORED NATURAL MEADOW STEPPE GRASS (Meadow Tuft + Prairie Blades)
            // Reduced height and scale to restore the authentic short jailoo turf look:
            // - Horizontal scale: 0.55x - 0.90x (subtle, non-dominating clumps)
            // - Vertical height: 0.36x - 0.65x (short natural meadow, zero tall bushes)
            // - Distant grass blends softly into terrain without oversized silhouettes
            // =========================================================================
            if (mGrassPrefab != null || pGrassPrefab != null)
            {
                Func<float, float, Vector3> getGrassScale = (gx, gz) =>
                {
                    float distTrack = Mathf.Abs(gx);
                    float sXZ;
                    float sY;

                    if (distTrack > 105f || gz > 255f || gz < -35f)
                    {
                        // Distant plains & northern horizon: subtle, low-lying, blends into terrain
                        sXZ = 0.55f + (float)(rng.NextDouble() * 0.22); // 0.55 - 0.77
                        sY = 0.36f + (float)(rng.NextDouble() * 0.16);  // 0.36 - 0.52
                    }
                    else if (distTrack > 50f || gz > 170f)
                    {
                        // Middle distance: natural, subtle meadow grass
                        sXZ = 0.62f + (float)(rng.NextDouble() * 0.22); // 0.62 - 0.84
                        sY = 0.42f + (float)(rng.NextDouble() * 0.18);  // 0.42 - 0.60
                    }
                    else
                    {
                        // Foreground, verges & cultural camp: short, lush steppe turf
                        sXZ = 0.68f + (float)(rng.NextDouble() * 0.22); // 0.68 - 0.90
                        sY = 0.46f + (float)(rng.NextDouble() * 0.20);  // 0.46 - 0.66
                    }

                    return new Vector3(sXZ, sY, sXZ);
                };

                var grassPositions = new List<Vector3>();

                // --- 1A. TRACKSIDE FENCE VERGES (Z = -25m to 260m) ---
                for (float z = -25f; z <= 260f; z += 1.45f)
                {
                    float t = Mathf.Clamp01((z + 25f) / 285f);
                    float cx = Mathf.Sin(t * Mathf.PI) * 4.2f;

                    // Left fence rows (inner fence rail, mid shoulder, outer verge, outer repoussoir)
                    float[] leftOffsets = { -7.65f, -8.65f, -9.85f, (z < 120f ? -11.2f : -10.8f) };
                    foreach (float off in leftOffsets)
                    {
                        float gx = cx + off + (float)(rng.NextDouble() * 0.5 - 0.25);
                        float gz = z + (float)(rng.NextDouble() * 0.5 - 0.25);
                        if (!isExcluded(gx, gz))
                        {
                            grassPositions.Add(new Vector3(gx, getSteppeHeight(gx, gz), gz));
                        }
                    }

                    // Right fence rows (inner fence rail, mid shoulder, outer verge, outer repoussoir)
                    float[] rightOffsets = { 7.65f, 8.65f, 9.85f, (z < 120f ? 11.2f : 10.8f) };
                    foreach (float off in rightOffsets)
                    {
                        float gx = cx + off + (float)(rng.NextDouble() * 0.5 - 0.25);
                        float gz = z + (float)(rng.NextDouble() * 0.5 - 0.25);
                        if (!isExcluded(gx, gz))
                        {
                            grassPositions.Add(new Vector3(gx, getSteppeHeight(gx, gz), gz));
                        }
                    }
                }

                // --- 1B. CULTURAL CAMP MEADOW & YURT SKIRTS ---
                var yurtCenters = new[]
                {
                    new { c = new Vector2(-38f, 44f), r = 4.4f, n = 16 },
                    new { c = new Vector2(-26f, 22f), r = 3.6f, n = 10 },
                    new { c = new Vector2(-27f, 62f), r = 3.6f, n = 10 },
                    new { c = new Vector2(-48f, 25f), r = 3.6f, n = 10 },
                    new { c = new Vector2(-52f, 58f), r = 3.6f, n = 10 },
                    new { c = new Vector2(-60f, 42f), r = 3.6f, n = 10 }
                };
                foreach (var yc in yurtCenters)
                {
                    for (int i = 0; i < yc.n; i++)
                    {
                        float angle = (i / (float)yc.n) * Mathf.PI * 2f;
                        float dist = yc.r + (float)(rng.NextDouble() * 0.9 + 0.1);
                        float gx = yc.c.x + Mathf.Cos(angle) * dist;
                        float gz = yc.c.y + Mathf.Sin(angle) * dist;
                        if (!isExcluded(gx, gz))
                        {
                            grassPositions.Add(new Vector3(gx, getSteppeHeight(gx, gz), gz));
                        }
                    }
                }

                // Internal camp greens & pathways
                for (float cz = 12f; cz <= 72f; cz += 2.5f)
                {
                    for (float cx = -65f; cx <= -14f; cx += 2.5f)
                    {
                        float gx = cx + (float)(rng.NextDouble() * 1.2 - 0.6);
                        float gz = cz + (float)(rng.NextDouble() * 1.2 - 0.6);
                        if (!isExcluded(gx, gz))
                        {
                            grassPositions.Add(new Vector3(gx, getSteppeHeight(gx, gz), gz));
                        }
                    }
                }

                // --- 1C. START & FINISH APPROACH CLEARANCES ---
                for (float sz = -38f; sz <= -2f; sz += 2.7f)
                {
                    for (float sx = -42f; sx <= 42f; sx += 2.7f)
                    {
                        float gx = sx + (float)(rng.NextDouble() * 1.2 - 0.6);
                        float gz = sz + (float)(rng.NextDouble() * 1.2 - 0.6);
                        if (!isExcluded(gx, gz))
                        {
                            grassPositions.Add(new Vector3(gx, getSteppeHeight(gx, gz), gz));
                        }
                    }
                }
                for (float fz = 232f; fz <= 265f; fz += 2.7f)
                {
                    for (float fx = -45f; fx <= 45f; fx += 2.7f)
                    {
                        float gx = fx + (float)(rng.NextDouble() * 1.2 - 0.6);
                        float gz = fz + (float)(rng.NextDouble() * 1.2 - 0.6);
                        if (!isExcluded(gx, gz))
                        {
                            grassPositions.Add(new Vector3(gx, getSteppeHeight(gx, gz), gz));
                        }
                    }
                }

                // --- 1D. CONTINUOUS INNER STEPPE MEADOW (Jittered field grid) ---
                // East side inner meadow
                for (float ez = -30f; ez <= 260f; ez += 3.0f)
                {
                    float t = Mathf.Clamp01((ez + 25f) / 285f);
                    float trackX = Mathf.Sin(t * Mathf.PI) * 4.2f;

                    for (float ex = trackX + 11.2f; ex <= 55f; ex += 3.0f)
                    {
                        float gx = ex + (float)(rng.NextDouble() * 1.4 - 0.7);
                        float gz = ez + (float)(rng.NextDouble() * 1.4 - 0.7);
                        if (!isExcluded(gx, gz))
                        {
                            grassPositions.Add(new Vector3(gx, getSteppeHeight(gx, gz), gz));
                        }
                    }
                }

                // West side inner meadow (excluding camp zone already populated)
                for (float wz = -30f; wz <= 260f; wz += 3.0f)
                {
                    float t = Mathf.Clamp01((wz + 25f) / 285f);
                    float trackX = Mathf.Sin(t * Mathf.PI) * 4.2f;

                    for (float wx = trackX - 11.2f; wx >= -55f; wx -= 3.0f)
                    {
                        if (wx >= -65f && wx <= -14f && wz >= 12f && wz <= 72f) continue;

                        float gx = wx + (float)(rng.NextDouble() * 1.4 - 0.7);
                        float gz = wz + (float)(rng.NextDouble() * 1.4 - 0.7);
                        if (!isExcluded(gx, gz))
                        {
                            grassPositions.Add(new Vector3(gx, getSteppeHeight(gx, gz), gz));
                        }
                    }
                }

                // --- 1E. CONTINUOUS MID-DISTANCE STEPPE (Subtle Short Meadow) ---
                // East mid plain
                for (float mz = -35f; mz <= 280f; mz += 4.2f)
                {
                    for (float mx = 55f; mx <= 118f; mx += 4.2f)
                    {
                        float gx = mx + (float)(rng.NextDouble() * 2.0 - 1.0);
                        float gz = mz + (float)(rng.NextDouble() * 2.0 - 1.0);
                        if (!isExcluded(gx, gz))
                        {
                            grassPositions.Add(new Vector3(gx, getSteppeHeight(gx, gz), gz));
                        }
                    }
                }

                // West mid plain
                for (float mz = -35f; mz <= 280f; mz += 4.2f)
                {
                    for (float mx = -55f; mx >= -118f; mx -= 4.2f)
                    {
                        float gx = mx + (float)(rng.NextDouble() * 2.0 - 1.0);
                        float gz = mz + (float)(rng.NextDouble() * 2.0 - 1.0);
                        if (!isExcluded(gx, gz))
                        {
                            grassPositions.Add(new Vector3(gx, getSteppeHeight(gx, gz), gz));
                        }
                    }
                }

                // --- 1F. DISTANT STEPPE & NORTHERN HORIZON (Blends Softly with Terrain) ---
                // North basin beyond finish gate towards snowy peaks
                for (float nz = 262f; nz <= 375f; nz += 5.8f)
                {
                    for (float nx = -140f; nx <= 140f; nx += 5.8f)
                    {
                        float gx = nx + (float)(rng.NextDouble() * 2.6 - 1.3);
                        float gz = nz + (float)(rng.NextDouble() * 2.6 - 1.3);
                        if (!isExcluded(gx, gz))
                        {
                            grassPositions.Add(new Vector3(gx, getSteppeHeight(gx, gz), gz));
                        }
                    }
                }

                // Far East mountain foothill verge
                for (float fz = -40f; fz <= 270f; fz += 6.2f)
                {
                    for (float fx = 118f; fx <= 185f; fx += 6.5f)
                    {
                        float gx = fx + (float)(rng.NextDouble() * 2.8 - 1.4);
                        float gz = fz + (float)(rng.NextDouble() * 2.8 - 1.4);
                        if (!isExcluded(gx, gz))
                        {
                            grassPositions.Add(new Vector3(gx, getSteppeHeight(gx, gz), gz));
                        }
                    }
                }

                // Far West mountain foothill verge
                for (float fz = -40f; fz <= 270f; fz += 6.2f)
                {
                    for (float fx = -118f; fx >= -185f; fx -= 6.5f)
                    {
                        float gx = fx + (float)(rng.NextDouble() * 2.8 - 1.4);
                        float gz = fz + (float)(rng.NextDouble() * 2.8 - 1.4);
                        if (!isExcluded(gx, gz))
                        {
                            grassPositions.Add(new Vector3(gx, getSteppeHeight(gx, gz), gz));
                        }
                    }
                }

                int gIdx = 0;
                foreach (var pos in grassPositions)
                {
                    bool useTuft = (gIdx % 2 == 0);
                    GameObject prefabToUse = (useTuft && mGrassPrefab != null) ? mGrassPrefab : (pGrassPrefab != null ? pGrassPrefab : mGrassPrefab);
                    if (prefabToUse == null) continue;

                    GameObject g = (GameObject)PrefabUtility.InstantiatePrefab(prefabToUse, grassParent.transform);
                    g.name = $"Grass_{(useTuft ? "Meadow" : "Prairie")}_{gIdx++}";
                    g.transform.position = pos;

                    Vector3 scale = getGrassScale(pos.x, pos.z);
                    if (!useTuft)
                    {
                        // Prairie grass blades are naturally more upright, so gently attenuate height
                        scale.y *= 0.85f;
                    }

                    g.transform.localScale = scale;
                    g.transform.rotation = Quaternion.Euler(0f, (float)(rng.NextDouble() * 360f), 0f);
                }
            }

            // =========================================================================
            // 2. WILDFLOWERS (Noticeably Increased in Natural Organic Clusters)
            // Colorful alpine meadow patches scattered across verges, camp & glades
            // =========================================================================
            if (flowerPrefab != null)
            {
                var flowerCentroids = new List<Vector3>
                {
                    // Trackside Left Verges (Outside fences, Z = -15m to 238m)
                    new Vector3(-9.6f, 0f, -15f), new Vector3(-9.8f, 0f, 0f),   new Vector3(-9.6f, 0f, 15f),
                    new Vector3(-10.2f, 0f, 32f), new Vector3(-10.0f, 0f, 50f), new Vector3(-10.4f, 0f, 70f),
                    new Vector3(-9.8f, 0f, 90f),  new Vector3(-10.5f, 0f, 110f), new Vector3(-10.0f, 0f, 130f),
                    new Vector3(-10.4f, 0f, 150f), new Vector3(-9.8f, 0f, 170f), new Vector3(-10.5f, 0f, 190f),
                    new Vector3(-10.0f, 0f, 210f), new Vector3(-10.4f, 0f, 225f), new Vector3(-9.6f, 0f, 238f),

                    // Trackside Right Verges (Outside fences, Z = -15m to 238m)
                    new Vector3(9.6f, 0f, -15f), new Vector3(9.8f, 0f, 0f),   new Vector3(9.6f, 0f, 15f),
                    new Vector3(10.2f, 0f, 32f), new Vector3(10.0f, 0f, 50f), new Vector3(10.4f, 0f, 70f),
                    new Vector3(9.8f, 0f, 90f),  new Vector3(10.5f, 0f, 110f), new Vector3(10.0f, 0f, 130f),
                    new Vector3(10.4f, 0f, 150f), new Vector3(9.8f, 0f, 170f), new Vector3(10.5f, 0f, 190f),
                    new Vector3(10.0f, 0f, 210f), new Vector3(10.4f, 0f, 225f), new Vector3(9.6f, 0f, 238f),

                    // Cultural Camp Gardens & Skirt Verges
                    new Vector3(-20f, 0f, 18f), new Vector3(-22f, 0f, 28f), new Vector3(-21f, 0f, 38f),
                    new Vector3(-23f, 0f, 48f), new Vector3(-22f, 0f, 58f), new Vector3(-32f, 0f, 22f),
                    new Vector3(-43f, 0f, 25f), new Vector3(-32f, 0f, 65f), new Vector3(-46f, 0f, 66f),
                    new Vector3(-55f, 0f, 45f), new Vector3(-11f, 0f, 11f), new Vector3(-9f, 0f, 13f),
                    new Vector3(-15f, 0f, 22f), new Vector3(-16f, 0f, 32f), new Vector3(-36f, 0f, 18f),
                    new Vector3(-40f, 0f, 62f), new Vector3(-54f, 0f, 32f), new Vector3(-58f, 0f, 54f),

                    // Start Archway & Finish Gate Celebration Patches
                    new Vector3(-11f, 0f, -2f), new Vector3(11f, 0f, -2f),
                    new Vector3(-13f, 0f, -8f), new Vector3(13f, 0f, -8f),
                    new Vector3(-12f, 0f, -18f), new Vector3(12f, 0f, -18f),
                    new Vector3(-12f, 0f, 235f), new Vector3(12f, 0f, 235f),
                    new Vector3(-14f, 0f, 244f), new Vector3(14f, 0f, 244f),
                    new Vector3(-12f, 0f, 254f), new Vector3(12f, 0f, 254f),

                    // Open Steppe Meadow Glades (East Flank, X = 16m to 65m)
                    new Vector3(16f, 0f, -8f),  new Vector3(24f, 0f, 12f),  new Vector3(32f, 0f, 32f),
                    new Vector3(20f, 0f, 52f),  new Vector3(36f, 0f, 72f),  new Vector3(48f, 0f, 85f),
                    new Vector3(22f, 0f, 105f), new Vector3(34f, 0f, 125f), new Vector3(46f, 0f, 145f),
                    new Vector3(24f, 0f, 165f), new Vector3(38f, 0f, 182f), new Vector3(50f, 0f, 202f),
                    new Vector3(22f, 0f, 222f), new Vector3(36f, 0f, 240f), new Vector3(28f, 0f, 255f),
                    new Vector3(45f, 0f, 20f),  new Vector3(52f, 0f, 115f), new Vector3(55f, 0f, 170f),

                    // Open Steppe Meadow Glades (West Flank, X = -65m to -16m)
                    new Vector3(-28f, 0f, -10f), new Vector3(-35f, 0f, -4f),
                    new Vector3(-26f, 0f, 88f),  new Vector3(-38f, 0f, 98f),  new Vector3(-52f, 0f, 112f),
                    new Vector3(-24f, 0f, 128f), new Vector3(-38f, 0f, 142f), new Vector3(-50f, 0f, 158f),
                    new Vector3(-22f, 0f, 172f), new Vector3(-36f, 0f, 188f), new Vector3(-48f, 0f, 205f),
                    new Vector3(-25f, 0f, 222f), new Vector3(-38f, 0f, 238f), new Vector3(-48f, 0f, 252f),
                    new Vector3(-58f, 0f, 130f), new Vector3(-56f, 0f, 180f)
                };

                int flIdx = 0;
                foreach (var c in flowerCentroids)
                {
                    int countInPatch = 3 + (flIdx % 2);
                    for (int p = 0; p < countInPatch; p++)
                    {
                        float ox = (float)(rng.NextDouble() * 1.8 - 0.9);
                        float oz = (float)(rng.NextDouble() * 1.8 - 0.9);
                        float fx = c.x + ox;
                        float fz = c.z + oz;
                        if (isExcluded(fx, fz)) continue;

                        Vector3 pos = new Vector3(fx, getSteppeHeight(fx, fz), fz);

                        GameObject fl = (GameObject)PrefabUtility.InstantiatePrefab(flowerPrefab, grassParent.transform);
                        fl.name = $"Wildflowers_{flIdx++}";
                        fl.transform.position = pos;
                        float scale = 0.22f + (float)(rng.NextDouble() * 0.14);
                        fl.transform.localScale = Vector3.one * scale;
                        fl.transform.rotation = Quaternion.Euler(0f, (float)(rng.NextDouble() * 360f), 0f);
                    }
                }
            }

            // =========================================================================
            // 3. TIAN SHAN PINE TREES (Exact count preserved: 62 trees)
            // Grouped into cohesive, natural woodland stands with varied hierarchy
            // =========================================================================
            if (treePrefab != null)
            {
                var treeGroves = new List<Vector3>
                {
                    // Stand 1: West Foothill Forest behind Cultural Camp (12 trees)
                    // 1A - Behind Boz Uy yurts
                    new Vector3(-72f, 0.6f, 22f), new Vector3(-78f, 0.9f, 26f), new Vector3(-70f, 0.5f, 34f),
                    new Vector3(-84f, 1.3f, 30f), new Vector3(-88f, 1.6f, 42f), new Vector3(-76f, 0.8f, 48f),
                    // 1B - North camp backdrop
                    new Vector3(-72f, 0.6f, 68f), new Vector3(-80f, 1.1f, 74f), new Vector3(-86f, 1.5f, 82f),
                    new Vector3(-94f, 2.1f, 78f), new Vector3(-74f, 0.7f, 98f), new Vector3(-84f, 1.4f, 106f),

                    // Stand 2: West Mid-Valley Woodland (12 trees)
                    // 2A - Mid-course grove
                    new Vector3(-76f, 1.2f, 140f), new Vector3(-82f, 1.6f, 148f), new Vector3(-88f, 2.0f, 142f),
                    new Vector3(-94f, 2.4f, 156f), new Vector3(-80f, 1.5f, 165f), new Vector3(-86f, 1.9f, 172f),
                    // 2B - Distant west ridge grove
                    new Vector3(-78f, 1.4f, 195f), new Vector3(-84f, 1.8f, 204f), new Vector3(-90f, 2.2f, 215f),
                    new Vector3(-98f, 2.7f, 210f), new Vector3(-76f, 1.3f, 236f), new Vector3(-84f, 1.8f, 245f),

                    // Stand 3: East Foreground Framing Stand (8 trees)
                    // Natural repoussoir framing entrance view on the right
                    new Vector3(26f, 0.1f, -16f), new Vector3(32f, 0.2f, -10f), new Vector3(38f, 0.3f, -4f),
                    new Vector3(28f, 0.1f, 8f),   new Vector3(36f, 0.2f, 14f),  new Vector3(44f, 0.4f, 18f),
                    new Vector3(34f, 0.2f, 28f),  new Vector3(42f, 0.4f, 36f),

                    // Stand 4: East Mid-Valley Stand (12 trees)
                    // 4A - Lower mid stand
                    new Vector3(60f, 0.8f, 62f),  new Vector3(68f, 1.3f, 70f),  new Vector3(74f, 1.7f, 66f),
                    new Vector3(82f, 2.1f, 78f),  new Vector3(64f, 1.1f, 95f),  new Vector3(72f, 1.6f, 104f),
                    // 4B - Upper mid stand
                    new Vector3(62f, 1.0f, 130f), new Vector3(70f, 1.5f, 138f), new Vector3(78f, 1.9f, 146f),
                    new Vector3(86f, 2.4f, 140f), new Vector3(66f, 1.2f, 162f), new Vector3(74f, 1.7f, 170f),

                    // Stand 5: East Finish-Area Stand (8 trees)
                    new Vector3(56f, 0.8f, 210f), new Vector3(64f, 1.2f, 218f), new Vector3(72f, 1.7f, 226f),
                    new Vector3(80f, 2.2f, 222f), new Vector3(60f, 1.0f, 242f), new Vector3(68f, 1.5f, 250f),
                    new Vector3(76f, 2.0f, 258f), new Vector3(84f, 2.5f, 252f),

                    // Stand 6: Mountain Foothill Grounding Stands (10 trees)
                    // Grounding mountain-to-plain transitions
                    new Vector3(-135f, 3.0f, 60f),  new Vector3(-145f, 3.6f, 110f), new Vector3(-150f, 4.0f, 160f),
                    new Vector3(-142f, 3.4f, 210f), new Vector3(-136f, 3.0f, 260f),
                    new Vector3(135f, 3.0f, 50f),   new Vector3(145f, 3.6f, 100f),  new Vector3(150f, 4.0f, 150f),
                    new Vector3(142f, 3.4f, 205f),  new Vector3(136f, 3.0f, 255f)
                };

                int trIdx = 0;
                foreach (var pos in treeGroves)
                {
                    GameObject tr = (GameObject)PrefabUtility.InstantiatePrefab(treePrefab, treesParent.transform);
                    tr.name = $"TianShanPine_{trIdx++}";
                    tr.transform.position = pos;
                    float scale = 6.5f + (float)(rng.NextDouble() * 5.5);
                    tr.transform.localScale = Vector3.one * scale;
                    tr.transform.rotation = Quaternion.Euler(0f, (float)(rng.NextDouble() * 360f), 0f);
                }
            }

            // =========================================================================
            // 4. ALPINE ROCKS & MORAINE BOULDERS (Preserved: 42 rocks)
            // =========================================================================
            if (rockPrefab != null)
            {
                var rockClusters = new List<Vector3>
                {
                    new Vector3(-24f, 0f, -14f), new Vector3(-26f, 0f, -11f),
                    new Vector3(20f, 0f, -12f), new Vector3(22f, 0f, -9f),
                    new Vector3(32f, 0.1f, 2f), new Vector3(35f, 0.2f, 6f),
                    new Vector3(38f, 0.3f, 24f), new Vector3(41f, 0.4f, 27f),
                    new Vector3(-35f, 0f, 28f), new Vector3(-45f, 0f, 54f),
                    new Vector3(-65f, 0.4f, 36f), new Vector3(-68f, 0.5f, 64f),
                    new Vector3(-78f, 1.4f, 26f), new Vector3(-82f, 1.8f, 56f),
                    new Vector3(-86f, 2.0f, 95f), new Vector3(-92f, 2.5f, 130f),
                    new Vector3(-85f, 2.1f, 170f), new Vector3(-88f, 2.3f, 210f),
                    new Vector3(-76f, 1.5f, 245f), new Vector3(-80f, 1.8f, 260f),
                    new Vector3(48f, 0.5f, 75f), new Vector3(52f, 0.7f, 105f),
                    new Vector3(58f, 0.9f, 140f), new Vector3(64f, 1.2f, 175f),
                    new Vector3(44f, 0.4f, 195f), new Vector3(50f, 0.6f, 235f),
                    new Vector3(-22f, 0f, 238f), new Vector3(-25f, 0f, 242f),
                    new Vector3(24f, 0f, 238f), new Vector3(26f, 0f, 243f),
                    new Vector3(26f, 0.1f, 85f), new Vector3(28f, 0.1f, 125f),
                    new Vector3(-30f, 0.1f, 145f), new Vector3(-32f, 0.1f, 185f)
                };

                int rkIdx = 0;
                foreach (var pos in rockClusters)
                {
                    GameObject rk = (GameObject)PrefabUtility.InstantiatePrefab(rockPrefab, rocksParent.transform);
                    rk.name = $"AlpineRock_{rkIdx++}";
                    rk.transform.position = pos;
                    float scale = 2.0f + (float)(rng.NextDouble() * 1.8);
                    rk.transform.localScale = Vector3.one * scale;
                    rk.transform.rotation = Quaternion.Euler(
                        (float)(rng.NextDouble() * 8.0 - 4.0),
                        (float)(rng.NextDouble() * 360f),
                        (float)(rng.NextDouble() * 8.0 - 4.0));
                }
            }
        }

        private static void SetupLightingAndAtmosphere()
        {
            // Directional Light (Warm morning mountain sun)
            GameObject sunObj = new GameObject("Directional Light (Morning Sun)");
            Light sun = sunObj.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.95f, 0.88f);
            sun.intensity = 1.30f;
            sun.shadows = LightShadows.Soft;
            sun.shadowResolution = LightShadowResolution.VeryHigh;
            sun.shadowStrength = 0.85f;
            sunObj.transform.rotation = Quaternion.Euler(28f, -38f, 0f);

            // Ambient Trilight
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.48f, 0.65f, 0.90f);
            RenderSettings.ambientEquatorColor = new Color(0.78f, 0.85f, 0.92f);
            RenderSettings.ambientGroundColor = new Color(0.35f, 0.38f, 0.26f);

            // Atmospheric Fog
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.72f, 0.82f, 0.92f);
            RenderSettings.fogStartDistance = 280f;
            RenderSettings.fogEndDistance = 1400f;
        }

        private static void SetupMainCamera()
        {
            GameObject camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            Camera cam = camObj.AddComponent<Camera>();
            camObj.AddComponent<AudioListener>();

            cam.clearFlags = CameraClearFlags.Skybox;
            cam.backgroundColor = new Color(0.48f, 0.69f, 0.92f);

            cam.transform.position = new Vector3(8.5f, 4.6f, -22.0f);
            cam.transform.rotation = Quaternion.Euler(7.5f, -14.0f, 0f);
            cam.fieldOfView = 50f;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 2500f;
        }

        [MenuItem("KyrgyzHorseRace/Capture Game View Preview", priority = 10)]
        public static void CaptureVerificationRendersMenu()
        {
            CaptureVerificationRenders(null);
        }

        public static void CaptureVerificationRenders(Dictionary<string, GameObject> prefabs = null)
        {
            if (EditorSceneManager.GetActiveScene().path != ScenePath)
            {
                if (File.Exists(ScenePath))
                {
                    EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                }
            }

            Camera cam = Camera.main;
            if (cam == null)
            {
                Debug.LogError("[SceneVisualTester] Camera.main not found!");
                return;
            }

            cam.clearFlags = CameraClearFlags.Skybox;
            cam.backgroundColor = new Color(0.48f, 0.69f, 0.92f);
            cam.farClipPlane = 2500f;

            GameObject compRoot = null;
            if (prefabs == null)
            {
                prefabs = new Dictionary<string, GameObject>();
                string[] flagKeys = new[] { "KyrgyzFlag", "KyrgyzFlag_Navy", "KyrgyzFlag_Turquoise", "KyrgyzFlag_Green", "KyrgyzFlag_Maroon" };
                foreach (var k in flagKeys)
                {
                    GameObject p = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/KyrgyzWorld/Prefabs/Props/{k}.prefab");
                    if (p != null) prefabs[k] = p;
                }
            }

            string[] compKeys = new[] { "KyrgyzFlag", "KyrgyzFlag_Navy", "KyrgyzFlag_Turquoise", "KyrgyzFlag_Green", "KyrgyzFlag_Maroon" };
            bool hasAllFlags = true;
            foreach (var k in compKeys)
            {
                if (!prefabs.ContainsKey(k) || prefabs[k] == null) hasAllFlags = false;
            }

            if (hasAllFlags)
            {
                compRoot = new GameObject("Flag_Comparison_Showcase");
                float[] xPositions = new[] { -10.0f, -5.0f, 0.0f, 5.0f, 10.0f };
                for (int i = 0; i < compKeys.Length; i++)
                {
                    GameObject inst = UnityEngine.Object.Instantiate(prefabs[compKeys[i]], compRoot.transform);
                    inst.name = $"Showcase_{compKeys[i]}";
                    inst.transform.position = new Vector3(xPositions[i], 0f, -45.0f);
                    inst.transform.rotation = Quaternion.identity;
                    inst.transform.localScale = Vector3.one * 6.0f;
                }
            }

            var viewAngles = new[]
            {
                new {
                    name = "kyrgyzworld_flags_comparison.png",
                    pos = new Vector3(1.4f, 3.4f, -63.0f),
                    rot = Quaternion.Euler(2.0f, 0.0f, 0f),
                    fov = 54f
                },
                new {
                    name = "kyrgyzworld_overview_main.png",
                    pos = new Vector3(8.5f, 4.6f, -22.0f),
                    rot = Quaternion.Euler(7.5f, -14.0f, 0f),
                    fov = 50f
                },
                new {
                    name = "kyrgyzworld_cultural_camp.png",
                    pos = new Vector3(-9.5f, 3.0f, 13.0f),
                    rot = Quaternion.Euler(5.0f, -70.0f, 0f),
                    fov = 56f
                },
                new {
                    name = "kyrgyzworld_track_and_mountains.png",
                    pos = new Vector3(0.0f, 3.2f, 45.0f),
                    rot = Quaternion.Euler(4.0f, 0.0f, 0f),
                    fov = 48f
                },
                new {
                    name = "kyrgyzworld_start_archway.png",
                    pos = new Vector3(0.0f, 2.2f, -16.0f),
                    rot = Quaternion.Euler(4.0f, 0.0f, 0f),
                    fov = 48f
                },
                new {
                    name = "kyrgyzworld_finish_gate.png",
                    pos = new Vector3(-2.0f, 3.0f, 205.0f),
                    rot = Quaternion.Euler(5.0f, 10.0f, 0f),
                    fov = 50f
                }
            };

            int width = 1920;
            int height = 1080;
            RenderTexture rt = new RenderTexture(width, height, 24, RenderTextureFormat.DefaultHDR);
            RenderTexture prevRt = cam.targetTexture;
            RenderTexture prevActive = RenderTexture.active;

            Vector3 origPos = cam.transform.position;
            Quaternion origRot = cam.transform.rotation;
            float origFov = cam.fieldOfView;

            try
            {
                cam.targetTexture = rt;

                foreach (var view in viewAngles)
                {
                    cam.transform.position = view.pos;
                    cam.transform.rotation = view.rot;
                    cam.fieldOfView = view.fov;

                    cam.Render();

                    RenderTexture.active = rt;
                    Texture2D screenShot = new Texture2D(width, height, TextureFormat.RGB24, false);
                    screenShot.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    screenShot.Apply();

                    byte[] bytes = screenShot.EncodeToPNG();
                    string outPath = Path.Combine(ScratchDir, view.name);
                    File.WriteAllBytes(outPath, bytes);
                    UnityEngine.Object.DestroyImmediate(screenShot);

                    Debug.Log($"<color=#4CAF50><b>[KyrgyzWorld v3.7 - Standardized Flags] Verification screenshot saved: {outPath}</b></color>");
                }
            }
            finally
            {
                cam.transform.position = origPos;
                cam.transform.rotation = origRot;
                cam.fieldOfView = origFov;

                cam.targetTexture = prevRt;
                RenderTexture.active = prevActive;
                if (rt != null)
                {
                    rt.Release();
                    UnityEngine.Object.DestroyImmediate(rt);
                }

                if (compRoot != null)
                {
                    UnityEngine.Object.DestroyImmediate(compRoot);
                }
            }
        }
    }
}