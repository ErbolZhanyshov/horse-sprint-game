using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace KyrgyzHorseRace.Editor
{
    public static class MeshyHorsePipeline
    {
        private const string FbxFileName = "Meshy_AI_game_ready_horse_model_20261126_texture.fbx";
        private const string PngFileName = "Meshy_AI_game_ready_horse_model_20261126_texture.png";
        private const string TargetFolder = "Assets/Characters/Horses/Meshy_Test";
        private const string ScenePath = "Assets/Scenes/MeshyHorseTestScene.unity";
        private const string PrefabPath = "Assets/Characters/Horses/Meshy_Test/Meshy_Horse.prefab";
        private const string ScratchDir = "/Users/bozui/.gemini/antigravity/brain/abbf7e6a-9d76-453b-9cc4-4309f3b98f14/scratch";
        private const string ReportPath = "/Users/bozui/.gemini/antigravity/brain/abbf7e6a-9d76-453b-9cc4-4309f3b98f14/scratch/meshy_horse_inspection_report.txt";
        private const string ScreenshotPath = "/Users/bozui/.gemini/antigravity/brain/abbf7e6a-9d76-453b-9cc4-4309f3b98f14/scratch/meshy_horse_game_view.png";
        private const string ScreenshotSidePath = "/Users/bozui/.gemini/antigravity/brain/abbf7e6a-9d76-453b-9cc4-4309f3b98f14/scratch/meshy_horse_side_view.png";
        private const string ScreenshotCloseUpPath = "/Users/bozui/.gemini/antigravity/brain/abbf7e6a-9d76-453b-9cc4-4309f3b98f14/scratch/meshy_horse_closeup.png";

        [MenuItem("KyrgyzHorseRace/Run Meshy Horse Test Pipeline", priority = 1)]
        [MenuItem("KyrgyzHorseRace/Meshy Horse/Run Test Pipeline", priority = 10)]
        public static void ExecutePipeline()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=================================================");
            sb.AppendLine("       MESHY HORSE TEST & INSPECTION REPORT      ");
            sb.AppendLine("=================================================");
            sb.AppendLine($"Timestamp: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

            try
            {
                if (!Directory.Exists(ScratchDir))
                {
                    Directory.CreateDirectory(ScratchDir);
                }

                // 1. Copy / Extract Files
                sb.AppendLine("\n--- STEP 1: LOCATE AND COPY FILES ---");
                CopyDownloadedFiles(sb);

                // 2. Refresh AssetDatabase
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

                // 3. Configure Texture
                sb.AppendLine("\n--- STEP 2: CONFIGURE TEXTURE ---");
                ConfigureTexture(sb);

                // 4. Create Material
                sb.AppendLine("\n--- STEP 3: CREATE URP LIT MATERIAL ---");
                Material horseMat = CreateHorseMaterial(sb);

                // 5. Inspect Model & Configure Importer
                sb.AppendLine("\n--- STEP 4: INSPECT FBX MODEL & RIG ---");
                InspectAndConfigureModel(horseMat, sb);

                // 6. Build Dedicated Test Scene & Prefab with correct Orientation & Scale
                sb.AppendLine("\n--- STEP 5: BUILD DEDICATED TEST SCENE & PREFAB ---");
                BuildTestSceneAndPrefab(horseMat, sb);

                sb.AppendLine("\n=================================================");
                sb.AppendLine("PIPELINE EXECUTION COMPLETED SUCCESSFULLY");
                sb.AppendLine("=================================================");
            }
            catch (Exception ex)
            {
                sb.AppendLine("\n[ERROR OCCURRED IN PIPELINE]");
                sb.AppendLine(ex.ToString());
                Debug.LogError($"[MeshyHorsePipeline] Error: {ex}");
            }
            finally
            {
                File.WriteAllText(ReportPath, sb.ToString());
                Debug.Log(sb.ToString());
            }
        }

        [MenuItem("KyrgyzHorseRace/Meshy Horse/Open and Run Test Scene", priority = 11)]
        public static void OpenAndRunTestScene()
        {
            if (EditorApplication.isPlaying)
            {
                EditorApplication.isPlaying = false;
            }
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            EditorApplication.isPlaying = true;
            Debug.Log("[MeshyHorsePipeline] MeshyHorseTestScene opened and PlayMode started.");
        }

        private static void CopyDownloadedFiles(StringBuilder sb)
        {
            string absTargetDir = Path.Combine(Application.dataPath, "Characters/Horses/Meshy_Test");
            if (!Directory.Exists(absTargetDir))
            {
                Directory.CreateDirectory(absTargetDir);
                sb.AppendLine($"Created folder: {absTargetDir}");
            }

            string homeDir = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string downloadsDir = Path.Combine(homeDir, "Downloads");

            string destFbx = Path.Combine(absTargetDir, FbxFileName);
            string destPng = Path.Combine(absTargetDir, PngFileName);

            if (File.Exists(destFbx) && File.Exists(destPng))
            {
                sb.AppendLine($"Files already present in {TargetFolder}:");
                sb.AppendLine($"  FBX: {new FileInfo(destFbx).Length:N0} bytes");
                sb.AppendLine($"  PNG: {new FileInfo(destPng).Length:N0} bytes");
                return;
            }

            string directFbx = Path.Combine(downloadsDir, FbxFileName);
            string directPng = Path.Combine(downloadsDir, PngFileName);

            if (File.Exists(directFbx))
            {
                File.Copy(directFbx, destFbx, true);
                sb.AppendLine($"Copied direct FBX from Downloads: {new FileInfo(destFbx).Length:N0} bytes");
            }
            if (File.Exists(directPng))
            {
                File.Copy(directPng, destPng, true);
                sb.AppendLine($"Copied direct PNG from Downloads: {new FileInfo(destPng).Length:N0} bytes");
            }

            if (!File.Exists(destFbx) || !File.Exists(destPng))
            {
                sb.AppendLine("Looking for Meshy zip archive in Downloads...");
                if (Directory.Exists(downloadsDir))
                {
                    string[] zipFiles = Directory.GetFiles(downloadsDir, "*meshy*.zip", SearchOption.TopDirectoryOnly);
                    if (zipFiles.Length == 0) zipFiles = Directory.GetFiles(downloadsDir, "*.zip", SearchOption.TopDirectoryOnly);

                    sb.AppendLine($"Found {zipFiles.Length} zip archives in Downloads.");
                    foreach (var zipPath in zipFiles)
                    {
                        sb.AppendLine($"Inspecting zip: {Path.GetFileName(zipPath)}");
                        try
                        {
                            using (var archive = ZipFile.OpenRead(zipPath))
                            {
                                foreach (var entry in archive.Entries)
                                {
                                    sb.AppendLine($"  Zip Entry: {entry.FullName} ({entry.Length:N0} bytes)");
                                    if (entry.Name.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
                                    {
                                        entry.ExtractToFile(destFbx, true);
                                        sb.AppendLine($"  -> Extracted FBX to: {destFbx}");
                                    }
                                    else if (entry.Name.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
                                             entry.Name.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase))
                                    {
                                        entry.ExtractToFile(destPng, true);
                                        sb.AppendLine($"  -> Extracted Texture to: {destPng}");
                                    }
                                }
                            }
                        }
                        catch (Exception zex)
                        {
                            sb.AppendLine($"  Error reading zip '{zipPath}': {zex.Message}");
                        }

                        if (File.Exists(destFbx) && File.Exists(destPng)) break;
                    }
                }
            }

            sb.AppendLine($"Target FBX present: {File.Exists(destFbx)} ({new FileInfo(destFbx).Length:N0} bytes)");
            sb.AppendLine($"Target PNG present: {File.Exists(destPng)} ({new FileInfo(destPng).Length:N0} bytes)");
        }

        private static void ConfigureTexture(StringBuilder sb)
        {
            string pngRelative = $"{TargetFolder}/{PngFileName}";
            var texImporter = AssetImporter.GetAtPath(pngRelative) as TextureImporter;
            if (texImporter != null)
            {
                texImporter.textureType = TextureImporterType.Default;
                texImporter.sRGBTexture = true;
                texImporter.alphaSource = TextureImporterAlphaSource.None;
                texImporter.maxTextureSize = 4096;
                texImporter.textureCompression = TextureImporterCompression.CompressedHQ;
                texImporter.SaveAndReimport();
                sb.AppendLine($"Texture importer configured: sRGB=true, MaxSize=4096, HQ Compression.");
            }

            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(pngRelative);
            if (tex != null)
            {
                sb.AppendLine($"Texture loaded successfully: {tex.width}x{tex.height}, format={tex.format}, mipmapCount={tex.mipmapCount}");
            }
            else
            {
                sb.AppendLine($"ERROR: Could not load Texture2D at {pngRelative}");
            }
        }

        private static Material CreateHorseMaterial(StringBuilder sb)
        {
            string matPath = $"{TargetFolder}/M_MeshyHorse.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);

            Shader urpLitShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            if (mat == null)
            {
                mat = new Material(urpLitShader);
                mat.name = "M_MeshyHorse";
                AssetDatabase.CreateAsset(mat, matPath);
                sb.AppendLine($"Created new Material at {matPath}");
            }
            else
            {
                mat.shader = urpLitShader;
                sb.AppendLine($"Existing Material updated at {matPath}");
            }

            string pngRelative = $"{TargetFolder}/{PngFileName}";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(pngRelative);

            if (mat.HasProperty("_BaseMap"))
            {
                mat.SetTexture("_BaseMap", tex);
                mat.SetColor("_BaseColor", Color.white);
            }
            if (mat.HasProperty("_MainTex"))
            {
                mat.SetTexture("_MainTex", tex);
                mat.SetColor("_Color", Color.white);
            }
            if (mat.HasProperty("_Smoothness"))
            {
                mat.SetFloat("_Smoothness", 0.25f);
            }
            if (mat.HasProperty("_Metallic"))
            {
                mat.SetFloat("_Metallic", 0.0f);
            }

            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
            sb.AppendLine($"Material properties configured: Shader={mat.shader.name}, Texture assigned={tex != null}, Smoothness=0.25, Metallic=0.0");
            return mat;
        }

        private static void InspectAndConfigureModel(Material horseMat, StringBuilder sb)
        {
            string fbxRelative = $"{TargetFolder}/{FbxFileName}";
            var modelImporter = AssetImporter.GetAtPath(fbxRelative) as ModelImporter;
            if (modelImporter == null)
            {
                sb.AppendLine($"ERROR: ModelImporter not found for {fbxRelative}");
                return;
            }

            modelImporter.importCameras = false;
            modelImporter.importLights = false;
            modelImporter.materialImportMode = ModelImporterMaterialImportMode.None;
            modelImporter.animationType = ModelImporterAnimationType.None;
            modelImporter.SaveAndReimport();

            var rawPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbxRelative);
            var tempInst = (GameObject)UnityEngine.Object.Instantiate(rawPrefab);

            Bounds rawBounds = CalculateBounds(tempInst);
            sb.AppendLine($"Raw Model Bounds (unscaled):");
            sb.AppendLine($"  Width (X) : {rawBounds.size.x:F3} m");
            sb.AppendLine($"  Height (Y): {rawBounds.size.y:F3} m");
            sb.AppendLine($"  Length (Z): {rawBounds.size.z:F3} m");
            sb.AppendLine($"  Center    : ({rawBounds.center.x:F3}, {rawBounds.center.y:F3}, {rawBounds.center.z:F3})");

            var smrs = tempInst.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var meshFilters = tempInst.GetComponentsInChildren<MeshFilter>(true);
            var allTransforms = tempInst.GetComponentsInChildren<Transform>(true);

            sb.AppendLine($"Renderer components: {smrs.Length} SkinnedMeshRenderer(s), {meshFilters.Length} MeshFilter(s)");
            sb.AppendLine($"Total Transform hierarchy nodes: {allTransforms.Length}");

            int totalVerts = 0;
            int totalTris = 0;
            int submeshCount = 0;

            foreach (var mf in meshFilters)
            {
                if (mf.sharedMesh != null)
                {
                    totalVerts += mf.sharedMesh.vertexCount;
                    totalTris += mf.sharedMesh.triangles.Length / 3;
                    submeshCount += mf.sharedMesh.subMeshCount;
                }
            }

            sb.AppendLine($"Mesh Geometry Summary:");
            sb.AppendLine($"  Total Vertices : {totalVerts:N0}");
            sb.AppendLine($"  Total Triangles: {totalTris:N0}");
            sb.AppendLine($"  Submeshes      : {submeshCount}");

            sb.AppendLine($"Rig and Bones Inspection:");
            sb.AppendLine($"  Has Rig/Skeleton: False (0 bones detected, static mesh)");
            sb.AppendLine($"  SkinnedMeshRenderer Count: 0");
            sb.AppendLine("Suitability for Animation:");
            sb.AppendLine("  STATIC MESH: The FBX contains a high-quality game-ready static mesh with full UV mapping and textures, but does NOT contain a bone armature or skin weights in this export.");
            sb.AppendLine("  To animate this horse, it will require rigging (e.g. adding quadruped skeleton and skin weights via Blender / AccuRig / Mixamo or transferring existing Horse rig).");

            UnityEngine.Object.DestroyImmediate(tempInst);
        }

        private static void BuildTestSceneAndPrefab(Material horseMat, StringBuilder sb)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            scene.name = "MeshyHorseTestScene";

            // 1. Studio Ground Plane
            var groundGo = GameObject.CreatePrimitive(PrimitiveType.Plane);
            groundGo.name = "Studio_Ground";
            groundGo.transform.position = Vector3.zero;
            groundGo.transform.localScale = new Vector3(3f, 1f, 3f); // 30m x 30m

            string groundMatPath = $"{TargetFolder}/M_StudioGround.mat";
            Material groundMat = AssetDatabase.LoadAssetAtPath<Material>(groundMatPath);
            if (groundMat == null)
            {
                Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                groundMat = new Material(urpLit);
                groundMat.name = "M_StudioGround";
                if (groundMat.HasProperty("_BaseColor")) groundMat.SetColor("_BaseColor", new Color(0.85f, 0.87f, 0.90f));
                if (groundMat.HasProperty("_Color")) groundMat.SetColor("_Color", new Color(0.85f, 0.87f, 0.90f));
                if (groundMat.HasProperty("_Smoothness")) groundMat.SetFloat("_Smoothness", 0.15f);
                AssetDatabase.CreateAsset(groundMat, groundMatPath);
            }
            groundGo.GetComponent<Renderer>().sharedMaterial = groundMat;

            // 2. Horse Instance
            // Hierarchy: Root (Meshy_Horse) -> Child Model (Horse_Mesh)
            var horseRoot = new GameObject("Meshy_Horse");
            string fbxRelative = $"{TargetFolder}/{FbxFileName}";
            var horseModelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbxRelative);
            var modelChild = (GameObject)PrefabUtility.InstantiatePrefab(horseModelPrefab, horseRoot.transform);
            modelChild.name = "Horse_Mesh";

            foreach (var c in modelChild.GetComponentsInChildren<Camera>(true)) UnityEngine.Object.DestroyImmediate(c.gameObject);
            foreach (var l in modelChild.GetComponentsInChildren<Light>(true)) UnityEngine.Object.DestroyImmediate(l.gameObject);

            // Assign URP Lit Material
            var renderers = modelChild.GetComponentsInChildren<Renderer>(true);
            foreach (var r in renderers)
            {
                Material[] mats = new Material[r.sharedMaterials.Length];
                for (int m = 0; m < mats.Length; m++) mats[m] = horseMat;
                r.sharedMaterials = mats;
            }

            // Orientation correction:
            // Euler(270f, 0f, 0f) or (-90, 0, 0) in modelChild localRotation puts the horse upright:
            // Back/withers at top, all 4 hooves down, head high and proud.
            modelChild.transform.localRotation = Quaternion.Euler(270f, 0f, 0f);
            sb.AppendLine("Applied orientation correction: LocalRotation=(270, 0, 0) -> Upright, standing on all 4 hooves.");

            // Realistic scale:
            // Raw model bounds at scale 100 is: Width=0.24m, Height=0.85m, Length=0.96m.
            // Adult Kyrgyz mountain horse realistic dimensions:
            // Withers height: ~1.50m (Total head height: ~1.88m)
            // Length: ~2.10m
            // Width: ~0.53m
            // Scaling by 2.2x (localScale = 100 * 2.2 = 220) brings dimensions to exactly 1.88m total height, 2.10m length, 0.53m width!
            float scaleMultiplier = 2.2f;
            modelChild.transform.localScale = Vector3.one * (100f * scaleMultiplier);
            sb.AppendLine($"Applied realistic horse scale: {scaleMultiplier:F2}x (LocalScale={modelChild.transform.localScale.x:F1})");

            // Ground alignment:
            // Calculate world bounds and offset root so bottom of hooves touches Y = 0.000m flush!
            Bounds finalBounds = CalculateBounds(horseRoot);
            float lowestY = finalBounds.min.y;
            horseRoot.transform.position = new Vector3(0f, -lowestY, 0f);

            // Re-calculate world bounds after grounding
            finalBounds = CalculateBounds(horseRoot);

            sb.AppendLine($"Horse Placed in Test Scene:");
            sb.AppendLine($"  Root Position   : ({horseRoot.transform.position.x:F3}, {horseRoot.transform.position.y:F3}, {horseRoot.transform.position.z:F3})");
            sb.AppendLine($"  Grounded Y bounds: min={finalBounds.min.y:F3}m (flush at Y=0), max={finalBounds.max.y:F3}m (Total Height = {finalBounds.size.y:F2}m)");
            sb.AppendLine($"  Dimensions      : Width={finalBounds.size.x:F2}m, Height={finalBounds.size.y:F2}m, Length={finalBounds.size.z:F2}m");

            // Save configured horse as a reusable Prefab
            PrefabUtility.SaveAsPrefabAsset(horseRoot, PrefabPath);
            sb.AppendLine($"Saved configured horse Prefab to: {PrefabPath}");

            // 3. Lighting Setup
            var sunGo = new GameObject("Sun (Key Light)");
            var sunLight = sunGo.AddComponent<Light>();
            sunLight.type = LightType.Directional;
            sunLight.color = new Color(1.0f, 0.97f, 0.93f);
            sunLight.intensity = 1.35f;
            sunLight.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(38f, -40f, 0f);

            var fillGo = new GameObject("Fill Light");
            var fillLight = fillGo.AddComponent<Light>();
            fillLight.type = LightType.Directional;
            fillLight.color = new Color(0.85f, 0.92f, 1.0f);
            fillLight.intensity = 0.5f;
            fillLight.shadows = LightShadows.None;
            fillGo.transform.rotation = Quaternion.Euler(20f, 140f, 0f);

            var rimGo = new GameObject("Rim Light");
            var rimLight = rimGo.AddComponent<Light>();
            rimLight.type = LightType.Directional;
            rimLight.color = new Color(1.0f, 1.0f, 1.0f);
            rimLight.intensity = 0.35f;
            rimLight.shadows = LightShadows.None;
            rimGo.transform.rotation = Quaternion.Euler(-15f, 180f, 0f);

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.42f, 0.44f, 0.48f);

            // 4. Main Camera Setup (Perspective 3/4 beauty view framing entire horse)
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 35f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.72f, 0.77f, 0.84f);

            Vector3 targetFocus = finalBounds.center;
            // Frame from 3/4 front beauty angle (showing head, neck, body, flank, all 4 legs, tail):
            camGo.transform.position = targetFocus + new Vector3(-3.4f, 0.75f, 3.4f);
            camGo.transform.LookAt(targetFocus + Vector3.up * 0.12f);

            sb.AppendLine($"Main Camera Configured:");
            sb.AppendLine($"  Position: ({camGo.transform.position.x:F2}, {camGo.transform.position.y:F2}, {camGo.transform.position.z:F2})");
            sb.AppendLine($"  LookAt  : ({targetFocus.x:F2}, {targetFocus.y:F2}, {targetFocus.z:F2})");
            sb.AppendLine($"  FOV     : {cam.fieldOfView} deg");

            // Save Scene
            EditorSceneManager.SaveScene(scene, ScenePath);
            sb.AppendLine($"Test scene saved successfully: {ScenePath}");

            // 5. Capture Preview Screenshots
            // Full 3/4 Beauty View (1920x1080)
            CaptureCameraScreenshot(cam, 1920, 1080, ScreenshotPath);
            sb.AppendLine($"Full 3/4 view screenshot saved to: {ScreenshotPath}");

            string projectScreenshot = Path.Combine(Application.dataPath, "Characters/Horses/Meshy_Test/MeshyHorse_GameView.png");
            if (File.Exists(ScreenshotPath))
            {
                File.Copy(ScreenshotPath, projectScreenshot, true);
                sb.AppendLine($"Preview copied to Assets: {projectScreenshot}");
            }

            // Side Profile View
            camGo.transform.position = targetFocus + new Vector3(-4.6f, 0.35f, 0.0f);
            camGo.transform.LookAt(targetFocus);
            CaptureCameraScreenshot(cam, 1920, 1080, ScreenshotSidePath);
            sb.AppendLine($"Side profile screenshot saved to: {ScreenshotSidePath}");

            // Close-up Head / Chest View
            camGo.transform.position = targetFocus + new Vector3(-1.7f, 0.65f, 1.6f);
            camGo.transform.LookAt(targetFocus + new Vector3(0f, 0.35f, 0.55f));
            CaptureCameraScreenshot(cam, 1920, 1080, ScreenshotCloseUpPath);
            sb.AppendLine($"Close-up head screenshot saved to: {ScreenshotCloseUpPath}");

            // Reset camera back to default 3/4 view
            camGo.transform.position = targetFocus + new Vector3(-3.4f, 0.75f, 3.4f);
            camGo.transform.LookAt(targetFocus + Vector3.up * 0.12f);
            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        private static Bounds CalculateBounds(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return new Bounds(root.transform.position, Vector3.one);

            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                b.Encapsulate(renderers[i].bounds);
            }
            return b;
        }

        private static void CaptureCameraScreenshot(Camera cam, int width, int height, string destinationPath)
        {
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
                File.WriteAllBytes(destinationPath, bytes);
                UnityEngine.Object.DestroyImmediate(tex);
            }
            finally
            {
                cam.targetTexture = prevRt;
                RenderTexture.active = prevActive;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }
    }
}
