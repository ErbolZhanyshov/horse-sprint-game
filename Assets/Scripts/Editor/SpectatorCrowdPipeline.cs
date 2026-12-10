using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace KyrgyzHorseRace.Crowd.Editor
{
    // [InitializeOnLoad]
    public static class SpectatorCrowdPipeline
    {
        private const string LogPath = "/Users/bozui/.gemini/antigravity/brain/e7375dc7-05ee-467b-ad44-e6853d0d9efb/scratch/pipeline_log.txt";
        private const string ScreenshotPanoPath = "/Users/bozui/.gemini/antigravity/brain/e7375dc7-05ee-467b-ad44-e6853d0d9efb/crowd_panoramic_28_spectators.png";
        private const string ScreenshotGroupPath = "/Users/bozui/.gemini/antigravity/brain/e7375dc7-05ee-467b-ad44-e6853d0d9efb/crowd_test_scene_preview.png";
        private const string ScreenshotTrackPath = "/Users/bozui/.gemini/antigravity/brain/e7375dc7-05ee-467b-ad44-e6853d0d9efb/crowd_test_scene_track.png";
        private const string ScenePath = "Assets/Scenes/CrowdTestScene.unity";

        static SpectatorCrowdPipeline()
        {
            EditorApplication.delayCall += () =>
            {
                if (!SessionState.GetBool("KyrgyzSpectatorCrowd_Pipeline_v9", false))
                {
                    SessionState.SetBool("KyrgyzSpectatorCrowd_Pipeline_v9", true);
                    RunFullPipeline();
                }
            };
        }

        [MenuItem("KyrgyzHorseRace/Crowd/Run Full Crowd Pipeline", priority = 10)]
        public static void RunFullPipeline()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath));
            using (var sw = new StreamWriter(LogPath, false))
            {
                sw.WriteLine($"[{DateTime.Now}] Starting Kyrgyz Spectator Crowd Pipeline (v7)...");
                try
                {
                    SetupMaterials(sw);
                    CreatePrefabs(sw);
                    BuildCrowdTestScene(sw);
                    CaptureGameViews(sw);

                    sw.WriteLine($"[{DateTime.Now}] Pipeline v7 completed successfully!");
                    Debug.Log("<color=#4CAF50><b>[SpectatorCrowdPipeline] Completed v7 successfully!</b></color>");
                }
                catch (Exception ex)
                {
                    sw.WriteLine($"ERROR: {ex.Message}\n{ex.StackTrace}");
                    Debug.LogError($"[SpectatorCrowdPipeline] Error: {ex}");
                }
            }
        }

        private static void SetupMaterials(StreamWriter sw)
        {
            sw.WriteLine("\n--- 1. Setting Up URP Materials ---");
            Directory.CreateDirectory("Assets/Crowd/Materials");

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) urpLit = Shader.Find("Standard");

            var colors = new Dictionary<string, Color>
            {
                // Realistic warm skin tones
                { "M_Crowd_Skin_Peach", new Color(0.92f, 0.76f, 0.65f) },
                { "M_Crowd_Skin_Tan", new Color(0.82f, 0.63f, 0.49f) },
                { "M_Crowd_Skin_Olive", new Color(0.70f, 0.52f, 0.38f) },
                { "M_Crowd_Skin_Warm", new Color(0.58f, 0.40f, 0.28f) },

                // Hair colors
                { "M_Crowd_Hair_DarkBrown", new Color(0.12f, 0.08f, 0.06f) },
                { "M_Crowd_Hair_Black", new Color(0.04f, 0.04f, 0.04f) },
                { "M_Crowd_Hair_Chestnut", new Color(0.28f, 0.16f, 0.10f) },
                { "M_Crowd_Hair_Blonde", new Color(0.78f, 0.66f, 0.45f) },

                // Clothing - Shirts/Tops
                { "M_Crowd_Shirt_Navy", new Color(0.10f, 0.18f, 0.35f) },
                { "M_Crowd_Shirt_Crimson", new Color(0.68f, 0.15f, 0.18f) },
                { "M_Crowd_Shirt_Teal", new Color(0.12f, 0.48f, 0.48f) },
                { "M_Crowd_Shirt_White", new Color(0.92f, 0.92f, 0.92f) },
                { "M_Crowd_Shirt_Mustard", new Color(0.85f, 0.65f, 0.18f) },
                { "M_Crowd_Shirt_ForestGreen", new Color(0.15f, 0.38f, 0.20f) },
                { "M_Crowd_Shirt_Coral", new Color(0.82f, 0.35f, 0.28f) },
                { "M_Crowd_Shirt_SkyBlue", new Color(0.32f, 0.58f, 0.82f) },
                { "M_Crowd_Shirt_Gold", new Color(0.88f, 0.72f, 0.15f) },
                { "M_Crowd_Shirt_Maroon", new Color(0.45f, 0.10f, 0.12f) },

                // Pants/Bottoms
                { "M_Crowd_Pants_Denim", new Color(0.15f, 0.22f, 0.38f) },
                { "M_Crowd_Pants_Charcoal", new Color(0.15f, 0.15f, 0.16f) },
                { "M_Crowd_Pants_Khaki", new Color(0.62f, 0.55f, 0.42f) },
                { "M_Crowd_Pants_Brown", new Color(0.32f, 0.22f, 0.16f) },
                { "M_Crowd_Pants_DarkGrey", new Color(0.22f, 0.22f, 0.24f) },

                // Shoes & Accents
                { "M_Crowd_Shoes_DarkBrown", new Color(0.14f, 0.09f, 0.06f) },
                { "M_Crowd_Shoes_Charcoal", new Color(0.12f, 0.12f, 0.12f) },
                { "M_Crowd_Shoes_White", new Color(0.85f, 0.85f, 0.85f) },
                { "M_Crowd_Eyes", new Color(0.08f, 0.08f, 0.08f) }
            };

            foreach (var kvp in colors)
            {
                string matPath = $"Assets/Crowd/Materials/{kvp.Key}.mat";
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null)
                {
                    mat = new Material(urpLit);
                    AssetDatabase.CreateAsset(mat, matPath);
                }
                else
                {
                    mat.shader = urpLit;
                }

                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", kvp.Value);
                else if (mat.HasProperty("_Color")) mat.SetColor("_Color", kvp.Value);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.15f);

                EditorUtility.SetDirty(mat);
            }

            AssetDatabase.SaveAssets();
            sw.WriteLine($"Configured {colors.Count} URP Lit materials.");
        }

        private static void CreatePrefabs(StreamWriter sw)
        {
            sw.WriteLine("\n--- 2. Creating Spectator Prefabs ---");
            Directory.CreateDirectory("Assets/Crowd/Prefabs");

            var skins = new[] { "M_Crowd_Skin_Peach", "M_Crowd_Skin_Tan", "M_Crowd_Skin_Olive", "M_Crowd_Skin_Warm" };
            var hairs = new[] { "M_Crowd_Hair_DarkBrown", "M_Crowd_Hair_Black", "M_Crowd_Hair_Chestnut", "M_Crowd_Hair_Blonde" };
            var shirts = new[] { "M_Crowd_Shirt_Crimson", "M_Crowd_Shirt_Teal", "M_Crowd_Shirt_Mustard", "M_Crowd_Shirt_Navy", "M_Crowd_Shirt_White", "M_Crowd_Shirt_ForestGreen", "M_Crowd_Shirt_Coral", "M_Crowd_Shirt_SkyBlue", "M_Crowd_Shirt_Gold", "M_Crowd_Shirt_Maroon" };
            var pants = new[] { "M_Crowd_Pants_Denim", "M_Crowd_Pants_Charcoal", "M_Crowd_Pants_Khaki", "M_Crowd_Pants_Brown", "M_Crowd_Pants_DarkGrey" };
            var shoes = new[] { "M_Crowd_Shoes_DarkBrown", "M_Crowd_Shoes_Charcoal", "M_Crowd_Shoes_White" };

            var fbxPaths = Directory.GetFiles("Assets/Crowd/Models", "*.fbx", SearchOption.AllDirectories);
            int prefabIndex = 0;

            foreach (var fbxPath in fbxPaths)
            {
                var fbxGo = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
                if (fbxGo == null) continue;

                string baseName = Path.GetFileNameWithoutExtension(fbxPath);

                for (int varIdx = 0; varIdx < 2; varIdx++)
                {
                    string prefabPath = $"Assets/Crowd/Prefabs/Prefab_{baseName}_Var{varIdx + 1}.prefab";
                    GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(fbxGo);
                    instance.name = $"{baseName}_Var{varIdx + 1}";

                    var rnds = instance.GetComponentsInChildren<Renderer>(true);
                    foreach (var rnd in rnds)
                    {
                        var newMats = new Material[rnd.sharedMaterials.Length];
                        for (int s = 0; s < rnd.sharedMaterials.Length; s++)
                        {
                            var oldMat = rnd.sharedMaterials[s];
                            string slotName = oldMat != null ? oldMat.name.ToLowerInvariant() : "";

                            string targetMatName = "M_Crowd_Shirt_Navy";
                            if (slotName.Contains("skin"))
                            {
                                targetMatName = skins[(prefabIndex + varIdx) % skins.Length];
                            }
                            else if (slotName.Contains("hair"))
                            {
                                targetMatName = hairs[(prefabIndex + varIdx * 2) % hairs.Length];
                            }
                            else if (slotName.Contains("eye"))
                            {
                                targetMatName = "M_Crowd_Eyes";
                            }
                            else if (slotName.Contains("pant") || slotName.Contains("trouser") || slotName.Contains("bottom"))
                            {
                                targetMatName = pants[(prefabIndex * 2 + varIdx) % pants.Length];
                            }
                            else if (slotName.Contains("shoe") || slotName.Contains("boot") || slotName.Contains("sock"))
                            {
                                targetMatName = shoes[(prefabIndex + varIdx) % shoes.Length];
                            }
                            else if (slotName.Contains("shirt") || slotName.Contains("top") || slotName.Contains("suit") || slotName.Contains("dress") || slotName.Contains("jacket"))
                            {
                                targetMatName = shirts[(prefabIndex * 3 + varIdx * 2) % shirts.Length];
                            }
                            else
                            {
                                if (s == 0) targetMatName = pants[(prefabIndex) % pants.Length];
                                else if (s == 1) targetMatName = shirts[(prefabIndex) % shirts.Length];
                                else if (s == 2) targetMatName = shoes[(prefabIndex) % shoes.Length];
                                else targetMatName = skins[(prefabIndex) % skins.Length];
                            }

                            newMats[s] = AssetDatabase.LoadAssetAtPath<Material>($"Assets/Crowd/Materials/{targetMatName}.mat");
                        }
                        rnd.sharedMaterials = newMats;
                    }

                    PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
                    GameObject.DestroyImmediate(instance);
                    prefabIndex++;
                }
            }

            AssetDatabase.SaveAssets();
            sw.WriteLine($"Generated {prefabIndex} spectator prefabs.");
        }

        private static void BuildCrowdTestScene(StreamWriter sw)
        {
            sw.WriteLine("\n--- 3. Building CrowdTestScene ---");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Warm Kyrgyz Steppe Sunlight (shining warmly across the track onto the spectators)
            var lightGo = new GameObject("Directional Light (Sun)");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1.0f, 0.96f, 0.88f);
            light.intensity = 1.30f;
            light.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(28f, 165f, 0f);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.50f, 0.54f, 0.60f);

            // 2. Race Track & Spectator Ground
            Material grassMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/M_Steppe_Green.mat") 
                ?? AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Environment/M_Steppe_Grass.mat");
            Material trackMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Environment/M_Dirt_Track.mat");
            Material chalkMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Environment/M_White_Chalk.mat");
            Material woodMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Environment/M_Start_Timber.mat")
                ?? AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Environment/M_Yurt_Wood.mat");
            Material hillMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Environment/M_Mountain_Foothill.mat") ?? grassMat;

            // Main Steppe Ground Plane
            var groundGo = GameObject.CreatePrimitive(PrimitiveType.Plane);
            groundGo.name = "Steppe_Ground";
            groundGo.transform.position = new Vector3(0, 0, 0);
            groundGo.transform.localScale = new Vector3(12, 1, 12);
            if (grassMat != null) groundGo.GetComponent<MeshRenderer>().sharedMaterial = grassMat;

            // Dirt Track Strip (wide straight race track running along X axis at Z = 2m to 14m)
            var trackGo = GameObject.CreatePrimitive(PrimitiveType.Plane);
            trackGo.name = "Dirt_Racing_Track";
            trackGo.transform.position = new Vector3(0, 0.01f, 8f);
            trackGo.transform.localScale = new Vector3(12, 1, 1.2f);
            if (trackMat != null) trackGo.GetComponent<MeshRenderer>().sharedMaterial = trackMat;

            // White chalk track boundary line
            var chalkGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            chalkGo.name = "Track_Boundary_Line";
            chalkGo.transform.position = new Vector3(0, 0.02f, 2.0f);
            chalkGo.transform.localScale = new Vector3(90f, 0.02f, 0.25f);
            if (chalkMat != null) chalkGo.GetComponent<MeshRenderer>().sharedMaterial = chalkMat;

            // Distant Foothills backdrop (behind spectators at Z = -35 to -50)
            var hillsRoot = new GameObject("Distant_Foothills");
            for (int h = 0; h < 5; h++)
            {
                var hill = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                hill.name = $"Foothill_{h + 1}";
                hill.transform.parent = hillsRoot.transform;
                float hx = (h - 2) * 22f;
                hill.transform.position = new Vector3(hx, 6.0f, -42.0f + (h % 2) * 8f);
                hill.transform.localScale = new Vector3(32f, 16f, 22f);
                if (hillMat != null) hill.GetComponent<MeshRenderer>().sharedMaterial = hillMat;
            }

            // Wooden Spectator Fence along track boundary at Z = 1.6m
            var fenceRoot = new GameObject("Spectator_Fence");
            for (float x = -32f; x <= 32f; x += 3.0f)
            {
                var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                post.name = $"Post_{x}";
                post.transform.parent = fenceRoot.transform;
                post.transform.position = new Vector3(x, 0.55f, 1.6f);
                post.transform.localScale = new Vector3(0.12f, 0.55f, 0.12f);
                if (woodMat != null) post.GetComponent<MeshRenderer>().sharedMaterial = woodMat;
            }
            var rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rail.name = "Fence_Rail";
            rail.transform.parent = fenceRoot.transform;
            rail.transform.position = new Vector3(0, 0.95f, 1.6f);
            rail.transform.localScale = new Vector3(70f, 0.08f, 0.12f);
            if (woodMat != null) rail.GetComponent<MeshRenderer>().sharedMaterial = woodMat;

            // 3. Place 28 Curated Spectators
            var crowdRoot = new GameObject("Spectators_Crowd");
            
            var curatedPrefabs = new List<string>
            {
                "Prefab_Male_Standing_Waving_Var1",
                "Prefab_Woman_Standing_Waving_Var1",
                "Prefab_Male_Standing_Hips_Var1",
                "Prefab_Female_Standing_Hips_Var1",
                "Prefab_Male_LookingUp_Var1",
                "Prefab_Female_LookingUp_Var1",
                "Prefab_Male_Shirt_Var1",
                "Prefab_Female_Dress_Var1",
                "Prefab_Male_Standing_CoveringEyes_Var1",
                "Prefab_Female_Standing_CoveringEyes_Var1",
                "Prefab_Male_Casual_Var1",
                "Prefab_Female_Casual_Var1",
                "Prefab_Male_Standing_Waving_Var2",
                "Prefab_Woman_Standing_Waving_Var2",
                "Prefab_Male_LongSleeve_Var1",
                "Prefab_Female_Alternative_Var1",
                "Prefab_Male_Standing_Hips_Var2",
                "Prefab_Female_Standing_Hips_Var2",
                "Prefab_Male_Suit_Var1",
                "Prefab_Female_TankTop_Var1",
                "Prefab_Male_LookingUp_Var2",
                "Prefab_Female_LookingUp_Var2",
                "Prefab_Male_Shirt_Var2",
                "Prefab_Female_Dress_Var2",
                "Prefab_Male_Standing_Var1",
                "Prefab_Female_Standing_Var1",
                "Prefab_Male_Standing_Var2",
                "Prefab_Female_Standing_Var2"
            };

            var rng = new System.Random(7777);
            int count = curatedPrefabs.Count;
            float startX = -13.5f;
            float endX = 13.5f;
            float step = (endX - startX) / count;

            for (int i = 0; i < count; i++)
            {
                string pName = curatedPrefabs[i];
                string pPath = $"Assets/Crowd/Prefabs/{pName}.prefab";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(pPath);
                if (prefab == null) continue;

                var spectator = (GameObject)PrefabUtility.InstantiatePrefab(prefab, crowdRoot.transform);

                float x = startX + i * step + (float)(rng.NextDouble() * 0.25f - 0.12f);
                bool isBackRow = (i % 3 == 0);
                float z = isBackRow ? (float)(0.72f + rng.NextDouble() * 0.18f) : (float)(1.28f + rng.NextDouble() * 0.10f);

                float targetHeight = 1.74f + (float)(rng.NextDouble() * 0.10f);

                bool isPosedModel = pName.Contains("Standing") || pName.Contains("LookingUp") || pName.Contains("Waving");

                float scaleFactor;
                Quaternion baseRot;

                if (isPosedModel)
                {
                    // Scale from FBX units to realistic human height: 41.0f gives ~1.78m
                    scaleFactor = 104.0f * (targetHeight / 1.78f);
                    baseRot = Quaternion.Euler(-90f, 0f, 0f);
                }
                else
                {
                    // Animated models native height is 1.83m
                    scaleFactor = 0.98f * (targetHeight / 1.78f);
                    baseRot = Quaternion.identity;
                }

                spectator.transform.localScale = Vector3.one * scaleFactor;

                // Subtle natural yaw angle facing race track
                float angle = (float)(rng.NextDouble() * 20.0 - 10.0);
                if (x < -3.5f) angle += 8f;
                else if (x > 3.5f) angle -= 8f;

                if (isPosedModel)
                {
                    spectator.transform.rotation = baseRot * Quaternion.Euler(0f, 0f, -angle);
                }
                else
                {
                    spectator.transform.rotation = Quaternion.Euler(0f, angle, 0f);
                }

                // Grounding feet at Y = 0.0f
                spectator.transform.position = new Vector3(x, 0f, z);

                spectator.name = $"Spectator_{i + 1}_{pName}";
                sw.WriteLine($"Placed {spectator.name} at pos=({x:F2}, 0, {z:F2}), scale={scaleFactor:F2}, isPosed={isPosedModel}");
            }

            // 4. Cameras
            // Panoramic Camera: Shows all 28 spectators head-to-toe along the track boundary
            var panoCamGo = new GameObject("Camera_Panoramic");
            var panoCam = panoCamGo.AddComponent<Camera>();
            panoCam.fieldOfView = 58f;
            panoCam.nearClipPlane = 0.1f;
            panoCam.farClipPlane = 400f;
            panoCamGo.transform.position = new Vector3(0.0f, 3.0f, 16.5f);
            panoCamGo.transform.rotation = Quaternion.Euler(7.5f, 180f, 0f);

            // Main Camera: Detailed front-three-quarter group view of spectators cheering
            var mainCamGo = new GameObject("Main Camera");
            mainCamGo.tag = "MainCamera";
            var mainCam = mainCamGo.AddComponent<Camera>();
            mainCam.fieldOfView = 48f;
            mainCam.nearClipPlane = 0.1f;
            mainCam.farClipPlane = 300f;
            mainCamGo.transform.position = new Vector3(-0.5f, 1.9f, 9.5f);
            mainCamGo.transform.rotation = Quaternion.Euler(5.5f, 175f, 0f);

            // Track Perspective Camera: Looking down the rail along the racing track
            var trackCamGo = new GameObject("Camera_TrackView");
            var trackCam = trackCamGo.AddComponent<Camera>();
            trackCam.fieldOfView = 50f;
            trackCam.nearClipPlane = 0.1f;
            trackCam.farClipPlane = 300f;
            trackCamGo.transform.position = new Vector3(-15.5f, 2.1f, -0.8f);
            trackCamGo.transform.rotation = Quaternion.Euler(9.5f, 65f, 0f);

            // Save Scene
            EditorSceneManager.SaveScene(scene, ScenePath);
            sw.WriteLine($"Saved CrowdTestScene with {count} spectators at {ScenePath}");
        }

        private static void CaptureGameViews(StreamWriter sw)
        {
            sw.WriteLine("\n--- 4. Capturing Game View Screenshots ---");

            var panoCamGo = GameObject.Find("Camera_Panoramic");
            if (panoCamGo != null)
            {
                RenderAndSave(panoCamGo.GetComponent<Camera>(), ScreenshotPanoPath, sw, "Wide Panoramic 28 Spectators");
            }

            var mainCamGo = GameObject.Find("Main Camera");
            if (mainCamGo != null)
            {
                RenderAndSave(mainCamGo.GetComponent<Camera>(), ScreenshotGroupPath, sw, "Detailed Front Group View");
            }

            var trackCamGo = GameObject.Find("Camera_TrackView");
            if (trackCamGo != null)
            {
                RenderAndSave(trackCamGo.GetComponent<Camera>(), ScreenshotTrackPath, sw, "Track Perspective Rail View");
            }
        }

        private static void RenderAndSave(Camera cam, string path, StreamWriter sw, string desc)
        {
            if (cam == null) return;

            int width = 1920;
            int height = 1080;
            RenderTexture rt = new RenderTexture(width, height, 24, RenderTextureFormat.DefaultHDR);
            RenderTexture prevRt = cam.targetTexture;
            RenderTexture prevActive = RenderTexture.active;

            try
            {
                cam.targetTexture = rt;
                cam.Render();

                RenderTexture.active = rt;
                Texture2D tex = new Texture2D(width, height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();

                byte[] bytes = tex.EncodeToPNG();
                File.WriteAllBytes(path, bytes);
                UnityEngine.Object.DestroyImmediate(tex);

                sw.WriteLine($"[{desc}] Screenshot saved to: {path} ({bytes.Length} bytes)");
            }
            finally
            {
                cam.targetTexture = prevRt;
                RenderTexture.active = prevActive;
                if (rt != null)
                {
                    rt.Release();
                    UnityEngine.Object.DestroyImmediate(rt);
                }
            }
        }
    }
}
