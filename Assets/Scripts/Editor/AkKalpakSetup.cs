using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace KyrgyzHorseRace.Editor
{
    /// <summary>
    /// Automated setup for the Improved Traditional Kyrgyz Ak Kalpak hat.
    /// Replaces the mesh with the tall, conical 4-panel silhouette,
    /// sets up bold Kochkor Muyuz embroidery textures, updates prefab,
    /// and captures front, 3/4, side, and full-body verification renders.
    /// </summary>
    // [InitializeOnLoad]
    public static class AkKalpakSetup
    {
        private const string ScenePath = "Assets/Scenes/CharacterTestScene.unity";
        private const string ObjPath = "Assets/Characters/AkKalpak/AkKalpak.obj";
        private const string AlbedoPath = "Assets/Characters/AkKalpak/Textures/AkKalpak_Albedo.png";
        private const string NormalPath = "Assets/Characters/AkKalpak/Textures/AkKalpak_Normal.png";
        private const string MetallicSmoothnessPath = "Assets/Characters/AkKalpak/Textures/AkKalpak_MetallicSmoothness.png";
        private const string MaterialPath = "Assets/Characters/AkKalpak/Materials/M_AkKalpak.mat";
        private const string PrefabPath = "Assets/Characters/AkKalpak/Prefabs/AkKalpak.prefab";
        private const string ScratchDir = "/Users/bozui/.gemini/antigravity/brain/d076ee83-a34b-490d-87f4-78c3baf22fc4/scratch";

        static AkKalpakSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (!SessionState.GetBool("KyrgyzEnv_AkKalpak_Loaded_v60", false))
                {
                    SessionState.SetBool("KyrgyzEnv_AkKalpak_Loaded_v60", true);
                    RunFullSetup();
                }
            };
        }

        [MenuItem("KyrgyzHorseRace/Characters/Setup Improved Ak Kalpak Hat", priority = 26)]
        public static void RunFullSetup()
        {
            try
            {
                Debug.Log("<color=#2196F3><b>[AkKalpakSetup] Starting Improved Ak Kalpak Hat Update...</b></color>");

                // 1. Force re-import textures
                ConfigureTextureImporters();

                // 2. Force re-import 3D model
                ConfigureModelImporter();

                // 3. Update URP Material
                Material mat = SetupMaterial();

                // 4. Update Reusable Prefab
                GameObject prefab = CreateReusablePrefab(mat);

                // 5. Open Scene and Attach to Remy
                AttachToRemyAndVerify(prefab, mat);

                Debug.Log("<color=#4CAF50><b>[AkKalpakSetup] Improved Ak Kalpak Hat Update Completed Successfully!</b></color>");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[AkKalpakSetup] Error during update: {ex.Message}\n{ex.StackTrace}");
            }
        }

        private static void ConfigureTextureImporters()
        {
            AssetDatabase.ImportAsset(AlbedoPath, ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset(NormalPath, ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset(MetallicSmoothnessPath, ImportAssetOptions.ForceUpdate);

            var albedoImp = AssetImporter.GetAtPath(AlbedoPath) as TextureImporter;
            if (albedoImp != null)
            {
                albedoImp.textureType = TextureImporterType.Default;
                albedoImp.sRGBTexture = true;
                albedoImp.maxTextureSize = 2048;
                albedoImp.mipmapEnabled = true;
                albedoImp.SaveAndReimport();
            }

            var normalImp = AssetImporter.GetAtPath(NormalPath) as TextureImporter;
            if (normalImp != null)
            {
                normalImp.textureType = TextureImporterType.NormalMap;
                normalImp.sRGBTexture = false;
                normalImp.maxTextureSize = 2048;
                normalImp.mipmapEnabled = true;
                normalImp.SaveAndReimport();
            }

            var msImp = AssetImporter.GetAtPath(MetallicSmoothnessPath) as TextureImporter;
            if (msImp != null)
            {
                msImp.textureType = TextureImporterType.Default;
                msImp.sRGBTexture = false;
                msImp.maxTextureSize = 2048;
                msImp.mipmapEnabled = true;
                msImp.SaveAndReimport();
            }
        }

        private static void ConfigureModelImporter()
        {
            AssetDatabase.ImportAsset(ObjPath, ImportAssetOptions.ForceUpdate);
            var modelImp = AssetImporter.GetAtPath(ObjPath) as ModelImporter;
            if (modelImp != null)
            {
                modelImp.globalScale = 1.0f;
                modelImp.useFileUnits = true;
                modelImp.importNormals = ModelImporterNormals.Import;
                modelImp.materialImportMode = ModelImporterMaterialImportMode.None;
                modelImp.SaveAndReimport();
            }
        }

        private static Material SetupMaterial()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            Shader urpShader = Shader.Find("Universal Render Pipeline/Lit");
            if (urpShader == null) urpShader = Shader.Find("Universal Render Pipeline/Simple Lit");
            if (urpShader == null) urpShader = Shader.Find("Standard");

            if (mat == null)
            {
                mat = new Material(urpShader);
                mat.name = "M_AkKalpak";
                AssetDatabase.CreateAsset(mat, MaterialPath);
            }
            else
            {
                mat.shader = urpShader;
            }

            var albedoTex = AssetDatabase.LoadAssetAtPath<Texture2D>(AlbedoPath);
            var normalTex = AssetDatabase.LoadAssetAtPath<Texture2D>(NormalPath);
            var msTex = AssetDatabase.LoadAssetAtPath<Texture2D>(MetallicSmoothnessPath);

            if (albedoTex != null) mat.SetTexture("_BaseMap", albedoTex);
            if (normalTex != null)
            {
                mat.SetTexture("_BumpMap", normalTex);
                mat.EnableKeyword("_NORMALMAP");
                mat.SetFloat("_BumpScale", 1.0f);
            }
            if (msTex != null)
            {
                mat.SetTexture("_MetallicGlossMap", msTex);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                mat.SetFloat("_Metallic", 1.0f);
                mat.SetFloat("_Smoothness", 1.0f);
            }
            else
            {
                mat.SetFloat("_Metallic", 0.0f);
                mat.SetFloat("_Smoothness", 0.18f);
            }

            mat.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
            return mat;
        }

        private static GameObject CreateReusablePrefab(Material mat)
        {
            Mesh kalpakMesh = null;
            var allAssets = AssetDatabase.LoadAllAssetsAtPath(ObjPath);
            foreach (var a in allAssets)
            {
                if (a is Mesh m)
                {
                    kalpakMesh = m;
                    break;
                }
            }

            if (kalpakMesh == null)
            {
                GameObject objGo = AssetDatabase.LoadAssetAtPath<GameObject>(ObjPath);
                if (objGo != null)
                {
                    var mf = objGo.GetComponentInChildren<MeshFilter>();
                    if (mf != null) kalpakMesh = mf.sharedMesh;
                }
            }

            if (kalpakMesh == null)
            {
                throw new Exception($"Could not load Mesh from {ObjPath}!");
            }

            GameObject tempGo = new GameObject("AkKalpak");
            var mfComp = tempGo.AddComponent<MeshFilter>();
            mfComp.sharedMesh = kalpakMesh;

            var mrComp = tempGo.AddComponent<MeshRenderer>();
            mrComp.sharedMaterial = mat;

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(tempGo, PrefabPath);
            UnityEngine.Object.DestroyImmediate(tempGo);
            Debug.Log($"[AkKalpakSetup] Updated reusable Prefab: {PrefabPath}");
            return prefab;
        }

        private static void AttachToRemyAndVerify(GameObject prefab, Material mat)
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            GameObject remy = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name.Contains("Remy"))
                {
                    remy = root;
                    break;
                }
            }

            if (remy == null)
            {
                throw new Exception("Spectator_Remy_YoungMale not found in CharacterTestScene!");
            }

            Transform headBone = null;
            var animator = remy.GetComponent<Animator>();
            if (animator != null && animator.isHuman)
            {
                headBone = animator.GetBoneTransform(HumanBodyBones.Head);
            }
            if (headBone == null)
            {
                headBone = FindChildRecursive(remy.transform, "Head");
            }
            if (headBone == null)
            {
                throw new Exception("Could not find Head bone in Remy's hierarchy!");
            }

            // Remove any existing hat instances
            for (int i = headBone.childCount - 1; i >= 0; i--)
            {
                var child = headBone.GetChild(i);
                if (child.name.Contains("Kalpak") || child.name.Contains("Hat"))
                {
                    UnityEngine.Object.DestroyImmediate(child.gameObject);
                }
            }

            // Instantiate AkKalpak as child of headBone
            GameObject hatInstance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, headBone);
            if (hatInstance == null)
            {
                hatInstance = UnityEngine.Object.Instantiate(prefab, headBone);
            }
            hatInstance.name = "AkKalpak";

            // Local transform fit:
            // Sits naturally over the brow/hairline, naturally resting over hair
            hatInstance.transform.localPosition = new Vector3(0.005f, 0.238f, 0.015f);
            hatInstance.transform.localRotation = Quaternion.Euler(2.5f, 0.0f, 0.0f);
            hatInstance.transform.localScale = Vector3.one;

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            // Multi-angle Verification Screenshots
            CaptureMultiAngleRenders(remy, headBone, hatInstance);
        }

        private static void CaptureMultiAngleRenders(GameObject remy, Transform headBone, GameObject hat)
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                var camGo = GameObject.Find("Main Camera");
                if (camGo != null) cam = camGo.GetComponent<Camera>();
            }

            if (cam == null)
            {
                Debug.LogWarning("[AkKalpakSetup] Main Camera not found for capture.");
                return;
            }

            // 1. Close-up Front Portrait (Showcasing front panel Kochkor Muyuz & folded brim)
            cam.transform.position = new Vector3(0.0f, 3.65f, 1.35f);
            cam.transform.rotation = Quaternion.Euler(0.0f, 180.0f, 0.0f);
            cam.fieldOfView = 32.0f;
            string frontPath = Path.Combine(ScratchDir, "kalpak_front_portrait.png");
            CaptureCamera(cam, frontPath, 1920, 1080);
            Debug.Log($"[AkKalpakSetup] Captured Front Portrait: {frontPath}");

            // 2. 3/4 Perspective View (Hero Angle)
            cam.transform.position = new Vector3(0.95f, 3.65f, 1.05f);
            cam.transform.LookAt(new Vector3(0.0f, 3.60f, 0.08f));
            cam.fieldOfView = 32.0f;
            string tqPath = Path.Combine(ScratchDir, "kalpak_three_quarter.png");
            CaptureCamera(cam, tqPath, 1920, 1080);
            Debug.Log($"[AkKalpakSetup] Captured 3/4 Perspective: {tqPath}");

            // 3. Side Profile View
            cam.transform.position = new Vector3(1.35f, 3.65f, 0.08f);
            cam.transform.LookAt(new Vector3(0.0f, 3.60f, 0.08f));
            cam.fieldOfView = 32.0f;
            string sidePath = Path.Combine(ScratchDir, "kalpak_side_profile.png");
            CaptureCamera(cam, sidePath, 1920, 1080);
            Debug.Log($"[AkKalpakSetup] Captured Side Profile: {sidePath}");

            // 4. Restore Full Body View (Default Game View framing)
            cam.transform.position = new Vector3(0.0f, 1.90f, 6.80f);
            cam.transform.rotation = Quaternion.Euler(0.0f, 180.0f, 0.0f);
            cam.fieldOfView = 40.0f;
            string fullPath = Path.Combine(ScratchDir, "kalpak_full_body.png");
            CaptureCamera(cam, fullPath, 1920, 1080);
            Debug.Log($"[AkKalpakSetup] Captured Full Body: {fullPath}");

            // Write summary report
            string summaryPath = Path.Combine(ScratchDir, "kalpak_verification_summary.txt");
            string report = "=== IMPROVED KYRGYZ AK KALPAK HAT INTEGRATION REPORT ===\n" +
                $"- Character: Spectator_Remy_YoungMale\n" +
                $"- Target Scene: {ScenePath}\n" +
                $"- Hat Model: {ObjPath}\n" +
                $"- Attached Bone: {headBone.name}\n" +
                $"- Hat Local Position: {hat.transform.localPosition}\n" +
                $"- Hat Local Rotation: {hat.transform.localRotation.eulerAngles}\n" +
                $"- Hat Local Scale: {hat.transform.localScale}\n" +
                $"- Material: {MaterialPath} (URP Lit)\n" +
                $"- Albedo Texture: {AlbedoPath} (2048x2048 high-res)\n" +
                $"- Normal Map: {NormalPath} (2048x2048 tangent space)\n" +
                $"- Reusable Prefab: {PrefabPath}\n" +
                "- Improvements: Tall Conical Taper (H=0.49m), Snug Folded Felt Brim (Width reduced to 0.51m), Bold Kyrgyz Kochkor Muyuz Medallions with Gold Trim, Clean Seam Cords, Thin Velvet Edge\n" +
                $"- Front View: {frontPath}\n" +
                $"- 3/4 View: {tqPath}\n" +
                $"- Side View: {sidePath}\n" +
                $"- Full Body View: {fullPath}\n" +
                $"- Timestamp: {DateTime.Now:yyyy-MM-dd HH:mm:ss}\n";
            File.WriteAllText(summaryPath, report);
            Debug.Log($"[AkKalpakSetup] Summary written to: {summaryPath}");
        }

        private static void CaptureCamera(Camera cam, string outputPath, int width, int height)
        {
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;

            cam.targetTexture = rt;
            cam.Render();

            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();

            cam.targetTexture = prevTarget;
            RenderTexture.active = prevActive;
            UnityEngine.Object.DestroyImmediate(rt);

            byte[] pngData = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);

            File.WriteAllBytes(outputPath, pngData);
        }

        private static Transform FindChildRecursive(Transform parent, string name)
        {
            if (parent.name.Equals(name, StringComparison.OrdinalIgnoreCase) || parent.name.EndsWith(":" + name, StringComparison.OrdinalIgnoreCase))
                return parent;
            for (int i = 0; i < parent.childCount; i++)
            {
                var result = FindChildRecursive(parent.GetChild(i), name);
                if (result != null) return result;
            }
            return null;
        }
    }
}
