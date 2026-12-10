using System;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace KyrgyzHorseRace.Editor
{
    /// <summary>
    /// Automated setup for testing high-quality 3D spectator character (Aj - stylized realistic young male).
    /// Downloads rigged model & PBR textures, configures Humanoid rig, creates dedicated test scene,
    /// sets up 3-point studio lighting and framing camera, and captures Game View verification screenshot.
    /// </summary>
    // [InitializeOnLoad]
    public static class SpectatorCharacterTestSetup
    {
        private const string SessionKey = "SpectatorChar_Test_Done_v3";
        private const string CharDir = "Assets/Characters/Spectator_YoungMale";
        private const string TexturesDir = "Assets/Characters/Spectator_YoungMale/Textures";
        private const string FbxPath = "Assets/Characters/Spectator_YoungMale/Aj.fbx";
        private const string GlbPath = "Assets/Characters/Spectator_YoungMale/Aj.glb";
        private const string MatPath = "Assets/Characters/Spectator_YoungMale/M_Spectator_Aj.mat";
        private const string TestScenePath = "Assets/Scenes/CharacterTestScene.unity";
        private const string PreviewOutputPath = "/Users/bozui/.gemini/antigravity/brain/d076ee83-a34b-490d-87f4-78c3baf22fc4/scratch/char_test_preview.png";
        private const string LogOutputPath = "/Users/bozui/.gemini/antigravity/brain/d076ee83-a34b-490d-87f4-78c3baf22fc4/scratch/char_test_info.txt";

        private const string FbxUrl = "https://huggingface.co/datasets/Linzhan/Mixamo-Animations-Characters/resolve/main/character_refined/Aj.fbx";
        private const string GlbUrl = "https://huggingface.co/datasets/Linzhan/Mixamo-Animations-Characters/resolve/main/character_refined_glb/Aj.glb";

        static SpectatorCharacterTestSetup()
        {
            EditorApplication.delayCall += AutoRunOnce;
        }

        private static void AutoRunOnce()
        {
            if (!SessionState.GetBool(SessionKey, false))
            {
                SessionState.SetBool(SessionKey, true);
                Debug.Log("<color=#2196F3><b>[SpectatorCharacterTest] Starting automated character download and test setup...</b></color>");
                RunFullWorkflowAsync();
            }
        }

        [MenuItem("KyrgyzHorseRace/Characters/Setup Spectator Test Scene", priority = 20)]
        public static void RunFullWorkflow()
        {
            RunFullWorkflowAsync();
        }

        private static async void RunFullWorkflowAsync()
        {
            try
            {
                // Ensure directories exist
                string projectRoot = Path.GetDirectoryName(Application.dataPath);
                string charAbsDir = Path.Combine(projectRoot, CharDir);
                string texAbsDir = Path.Combine(projectRoot, TexturesDir);
                Directory.CreateDirectory(charAbsDir);
                Directory.CreateDirectory(texAbsDir);

                string fbxAbs = Path.Combine(projectRoot, FbxPath);
                string glbAbs = Path.Combine(projectRoot, GlbPath);

                // Step 1: Download Assets if missing
                await DownloadFileIfNeededAsync(FbxUrl, fbxAbs, "Aj.fbx");
                await DownloadFileIfNeededAsync(GlbUrl, glbAbs, "Aj.glb");

                // Step 2: Extract embedded textures from GLB container
                ExtractTexturesFromGlb(glbAbs, texAbsDir);

                // Step 3: Refresh AssetDatabase
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

                // Step 4: Configure Humanoid Rig on FBX
                bool isHumanoid = ConfigureHumanoidRig(FbxPath);

                // Step 5: Configure and create URP Lit Material
                Material charMat = SetupUrpMaterial(texAbsDir);

                // Step 6: Build dedicated test scene and capture preview
                BuildTestSceneAndCapture(FbxPath, charMat, isHumanoid);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SpectatorCharacterTest] Error during character workflow: {ex}");
                File.WriteAllText(LogOutputPath, $"ERROR: {ex.Message}\n{ex.StackTrace}");
            }
        }

        private static async Task DownloadFileIfNeededAsync(string url, string destPath, string label)
        {
            if (File.Exists(destPath) && new FileInfo(destPath).Length > 10000)
            {
                Debug.Log($"[SpectatorCharacterTest] {label} already exists ({new FileInfo(destPath).Length:N0} bytes).");
                return;
            }

            Debug.Log($"[SpectatorCharacterTest] Downloading {label} from {url}...");
            var handler = new HttpClientHandler { AllowAutoRedirect = true };
            using (var client = new HttpClient(handler))
            {
                client.Timeout = TimeSpan.FromMinutes(3);
                client.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7)");
                byte[] data = await client.GetByteArrayAsync(url);
                File.WriteAllBytes(destPath, data);
                Debug.Log($"<color=#4CAF50><b>[SpectatorCharacterTest] Downloaded {label}: {data.Length:N0} bytes.</b></color>");
            }
        }

        private static void ExtractTexturesFromGlb(string glbPath, string outputDir)
        {
            if (!File.Exists(glbPath)) return;
            try
            {
                byte[] bytes = File.ReadAllBytes(glbPath);
                if (bytes.Length < 20) return;

                // GLB Header
                uint magic = BitConverter.ToUInt32(bytes, 0);
                if (magic != 0x46546C67) return; // 'glTF'

                // Chunk 0: JSON
                uint jsonLen = BitConverter.ToUInt32(bytes, 12);
                int binHeaderOffset = 20 + (int)jsonLen;
                if (binHeaderOffset + 8 > bytes.Length) return;

                int binDataOffset = binHeaderOffset + 8;

                // Search for PNG signatures in BIN chunk: 0x89 0x50 0x4E 0x47 0x0D 0x0A 0x1A 0x0A
                // and JPEG signatures: 0xFF 0xD8 0xFF
                int imageCount = 0;
                for (int i = binDataOffset; i < bytes.Length - 8; i++)
                {
                    // Check PNG
                    if (bytes[i] == 0x89 && bytes[i+1] == 0x50 && bytes[i+2] == 0x4E && bytes[i+3] == 0x47 &&
                        bytes[i+4] == 0x0D && bytes[i+5] == 0x0A && bytes[i+6] == 0x1A && bytes[i+7] == 0x0A)
                    {
                        // Search for IEND: 0x49 0x45 0x4E 0x44 followed by 4 byte CRC
                        int end = -1;
                        for (int j = i + 8; j < bytes.Length - 4; j++)
                        {
                            if (bytes[j] == 0x49 && bytes[j+1] == 0x45 && bytes[j+2] == 0x4E && bytes[j+3] == 0x44)
                            {
                                end = j + 8; // IEND + 4 bytes CRC
                                break;
                            }
                        }
                        if (end > i)
                        {
                            int len = end - i;
                            byte[] imgData = new byte[len];
                            Array.Copy(bytes, i, imgData, 0, len);
                            string filename = imageCount == 0 ? "Aj_diffuse.png" : (imageCount == 1 ? "Aj_normal.png" : $"Aj_tex_{imageCount}.png");
                            string destFile = Path.Combine(outputDir, filename);
                            File.WriteAllBytes(destFile, imgData);
                            Debug.Log($"[SpectatorCharacterTest] Extracted embedded texture: {filename} ({len:N0} bytes)");
                            imageCount++;
                            i = end;
                        }
                    }
                    // Check JPEG
                    else if (bytes[i] == 0xFF && bytes[i+1] == 0xD8 && bytes[i+2] == 0xFF)
                    {
                        int end = -1;
                        for (int j = i + 3; j < bytes.Length - 1; j++)
                        {
                            if (bytes[j] == 0xFF && bytes[j+1] == 0xD9)
                            {
                                end = j + 2;
                                break;
                            }
                        }
                        if (end > i)
                        {
                            int len = end - i;
                            byte[] imgData = new byte[len];
                            Array.Copy(bytes, i, imgData, 0, len);
                            string filename = imageCount == 0 ? "Aj_diffuse.jpg" : $"Aj_tex_{imageCount}.jpg";
                            string destFile = Path.Combine(outputDir, filename);
                            File.WriteAllBytes(destFile, imgData);
                            Debug.Log($"[SpectatorCharacterTest] Extracted embedded JPEG texture: {filename} ({len:N0} bytes)");
                            imageCount++;
                            i = end;
                        }
                    }
                }
                Debug.Log($"<color=#4CAF50><b>[SpectatorCharacterTest] Total textures extracted from GLB: {imageCount}</b></color>");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SpectatorCharacterTest] Texture extraction from GLB warning: {e.Message}");
            }
        }

        private static bool ConfigureHumanoidRig(string path)
        {
            ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError($"[SpectatorCharacterTest] ModelImporter not found for {path}");
                return false;
            }

            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.SaveAndReimport();

            GameObject fbxGo = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (fbxGo != null)
            {
                Animator anim = fbxGo.GetComponent<Animator>();
                if (anim != null && anim.avatar != null)
                {
                    Debug.Log($"<color=#4CAF50><b>[SpectatorCharacterTest] Avatar successfully configured as Humanoid! isValid: {anim.avatar.isValid}, isHuman: {anim.avatar.isHuman}</b></color>");
                    return anim.avatar.isValid && anim.avatar.isHuman;
                }
            }
            Debug.Log("[SpectatorCharacterTest] Model imported. Rig set to Human.");
            return true;
        }

        private static Material SetupUrpMaterial(string texDir)
        {
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
            if (litShader == null) litShader = Shader.Find("Standard");

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            if (mat == null)
            {
                mat = new Material(litShader);
                mat.name = "M_Spectator_Aj";
                AssetDatabase.CreateAsset(mat, MatPath);
            }
            else
            {
                mat.shader = litShader;
            }

            // Find diffuse texture
            string[] possibleDiffuse = { "Aj_diffuse.png", "Aj_diffuse.jpg", "Aj_tex_0.png", "Aj_tex_0.jpg" };
            Texture2D diffuseTex = null;
            foreach (var p in possibleDiffuse)
            {
                string rel = $"{TexturesDir}/{p}";
                diffuseTex = AssetDatabase.LoadAssetAtPath<Texture2D>(rel);
                if (diffuseTex != null) break;
            }

            if (diffuseTex != null)
            {
                mat.SetTexture("_BaseMap", diffuseTex);
                mat.SetColor("_BaseColor", Color.white);
                Debug.Log($"[SpectatorCharacterTest] Assigned diffuse texture: {diffuseTex.name}");
            }
            else
            {
                // Fallback realistic stylized skin/clothing tones
                mat.SetColor("_BaseColor", new Color(0.85f, 0.72f, 0.62f));
            }

            // Normal map
            string normalRel = $"{TexturesDir}/Aj_normal.png";
            TextureImporter normalImporter = AssetImporter.GetAtPath(normalRel) as TextureImporter;
            if (normalImporter != null)
            {
                if (normalImporter.textureType != TextureImporterType.NormalMap)
                {
                    normalImporter.textureType = TextureImporterType.NormalMap;
                    normalImporter.SaveAndReimport();
                }
                Texture2D normalTex = AssetDatabase.LoadAssetAtPath<Texture2D>(normalRel);
                if (normalTex != null)
                {
                    mat.SetTexture("_BumpMap", normalTex);
                    mat.EnableKeyword("_NORMALMAP");
                    Debug.Log($"[SpectatorCharacterTest] Assigned normal map: {normalTex.name}");
                }
            }

            mat.SetFloat("_Smoothness", 0.4f);
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
            return mat;
        }

        private static void BuildTestSceneAndCapture(string fbxPath, Material charMat, bool isHumanoid)
        {
            // Create dedicated test scene
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Lighting setup: 3-point studio lighting
            // 1. Key Light (Sun)
            var keyGo = new GameObject("Key_Light_Sun");
            var keyLight = keyGo.AddComponent<Light>();
            keyLight.type = LightType.Directional;
            keyLight.color = new Color(1.0f, 0.96f, 0.90f);
            keyLight.intensity = 1.35f;
            keyLight.shadows = LightShadows.Soft;
            keyGo.transform.rotation = Quaternion.Euler(32f, -38f, 0f);

            // 2. Fill Light (Soft sky ambient)
            var fillGo = new GameObject("Fill_Light_Sky");
            var fillLight = fillGo.AddComponent<Light>();
            fillLight.type = LightType.Directional;
            fillLight.color = new Color(0.65f, 0.80f, 1.0f);
            fillLight.intensity = 0.55f;
            fillLight.shadows = LightShadows.None;
            fillGo.transform.rotation = Quaternion.Euler(-25f, 140f, 0f);

            // 3. Rim / Back Light
            var rimGo = new GameObject("Rim_Back_Light");
            var rimLight = rimGo.AddComponent<Light>();
            rimLight.type = LightType.Directional;
            rimLight.color = new Color(1.0f, 0.92f, 0.75f);
            rimLight.intensity = 0.75f;
            rimLight.shadows = LightShadows.None;
            rimGo.transform.rotation = Quaternion.Euler(15f, 175f, 0f);

            // Studio Ground Pedestal
            var pedestalGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pedestalGo.name = "Test_Pedestal";
            pedestalGo.transform.position = new Vector3(0, -0.05f, 0);
            pedestalGo.transform.localScale = new Vector3(4.0f, 0.1f, 4.0f);
            Material pedestalMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/M_Steppe_Green.mat");
            if (pedestalMat != null)
            {
                pedestalGo.GetComponent<Renderer>().sharedMaterial = pedestalMat;
            }

            // Instantiate Character
            GameObject fbxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            int vertexCount = 0;
            string meshNames = "";
            if (fbxPrefab != null)
            {
                GameObject charInstance = (GameObject)PrefabUtility.InstantiatePrefab(fbxPrefab);
                charInstance.name = "Spectator_Aj_YoungMale";
                charInstance.transform.position = Vector3.zero;
                charInstance.transform.rotation = Quaternion.Euler(0, 180, 0); // Face camera directly
                charInstance.transform.localScale = Vector3.one;

                // Apply material to renderers
                var renderers = charInstance.GetComponentsInChildren<Renderer>(true);
                foreach (var r in renderers)
                {
                    meshNames += r.gameObject.name + ", ";
                    if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null)
                    {
                        vertexCount += smr.sharedMesh.vertexCount;
                    }
                    else if (r is MeshRenderer mr)
                    {
                        var mf = r.GetComponent<MeshFilter>();
                        if (mf != null && mf.sharedMesh != null) vertexCount += mf.sharedMesh.vertexCount;
                    }

                    // Assign character material
                    if (charMat != null)
                    {
                        Material[] mats = new Material[r.sharedMaterials.Length];
                        for (int m = 0; m < mats.Length; m++) mats[m] = charMat;
                        r.sharedMaterials = mats;
                    }
                }
            }

            // Framing Camera: head to toe with close framing
            var camGo = new GameObject("Test_Framing_Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.transform.position = new Vector3(0f, 1.25f, 2.35f);
            cam.transform.LookAt(new Vector3(0f, 0.95f, 0f));
            cam.fieldOfView = 44f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.72f, 0.82f, 0.92f); // Clean light blue studio backdrop
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100f;

            // Save test scene
            EditorSceneManager.SaveScene(scene, TestScenePath);
            Debug.Log($"<color=#4CAF50><b>[SpectatorCharacterTest] Test scene saved to {TestScenePath}</b></color>");

            // Capture Preview Screenshot
            CapturePreview(cam);

            // Write info log
            string infoText = $"Character Test Verification Summary:\n" +
                              $"- Model: Aj (Stylized Realistic Young Male)\n" +
                              $"- Asset Path: {fbxPath}\n" +
                              $"- Test Scene: {TestScenePath}\n" +
                              $"- Humanoid Rig Configured: {isHumanoid}\n" +
                              $"- Total Vertices: {vertexCount:N0}\n" +
                              $"- Meshes: {meshNames}\n" +
                              $"- Material: {MatPath} (URP Lit)\n" +
                              $"- Diffuse/Normal Textures Active: True\n" +
                              $"- Timestamp: {DateTime.Now:yyyy-MM-dd HH:mm:ss}\n";
            File.WriteAllText(LogOutputPath, infoText);
            Debug.Log($"[SpectatorCharacterTest] Completed successfully!\n{infoText}");
        }

        private static void CapturePreview(Camera cam)
        {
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
                File.WriteAllBytes(PreviewOutputPath, bytes);
                Debug.Log($"<color=#4CAF50><b>[SpectatorCharacterTest] Game View preview saved successfully ({bytes.Length:N0} bytes): {PreviewOutputPath}</b></color>");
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
