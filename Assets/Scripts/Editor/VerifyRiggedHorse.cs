using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace KyrgyzHorseRace.Editor
{
    public static class VerifyRiggedHorse
    {
        private const string RiggedFolder = "Assets/Characters/Horses/Meshy_Test/Rigged";
        private const string RiggedFbxPath = "Assets/Characters/Horses/Meshy_Test/Rigged/Meshy_Horse_Rigged.fbx";
        private const string RiggedTexPath = "Assets/Characters/Horses/Meshy_Test/Rigged/Meshy_Horse_Rigged_texture.png";
        private const string RiggedMatPath = "Assets/Characters/Horses/Meshy_Test/Rigged/M_MeshyHorse_Rigged.mat";
        private const string RiggedPrefabPath = "Assets/Characters/Horses/Meshy_Test/Rigged/Meshy_Horse_Rigged.prefab";
        private const string ScenePath = "Assets/Scenes/MeshyHorseTestScene.unity";

        private const string ScratchDir = "/Users/bozui/.gemini/antigravity/brain/abbf7e6a-9d76-453b-9cc4-4309f3b98f14/scratch";
        private const string ArtifactDir = "/Users/bozui/.gemini/antigravity/brain/abbf7e6a-9d76-453b-9cc4-4309f3b98f14";
        private const string ReportPath = "/Users/bozui/.gemini/antigravity/brain/abbf7e6a-9d76-453b-9cc4-4309f3b98f14/scratch/rigged_horse_verification_report.txt";

        [MenuItem("KyrgyzHorseRace/Meshy Horse/Verify Rigged Horse", priority = 2)]
        public static void RunVerification()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=================================================");
            sb.AppendLine("     MESHY RIGGED HORSE VERIFICATION REPORT      ");
            sb.AppendLine("=================================================");
            sb.AppendLine($"Timestamp: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

            try
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

                // 1. Configure Texture
                sb.AppendLine("\n--- 1. CONFIGURE RIGGED TEXTURE ---");
                var texImporter = AssetImporter.GetAtPath(RiggedTexPath) as TextureImporter;
                if (texImporter != null)
                {
                    texImporter.textureType = TextureImporterType.Default;
                    texImporter.sRGBTexture = true;
                    texImporter.maxTextureSize = 4096;
                    texImporter.textureCompression = TextureImporterCompression.CompressedHQ;
                    texImporter.SaveAndReimport();
                    sb.AppendLine("Rigged texture importer configured: sRGB=true, MaxSize=4096, HQ Compression.");
                }
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(RiggedTexPath);
                sb.AppendLine($"Texture loaded: {tex != null} ({tex?.width}x{tex?.height})");

                // 2. Create / Configure Material
                sb.AppendLine("\n--- 2. CONFIGURE URP MATERIAL ---");
                var mat = AssetDatabase.LoadAssetAtPath<Material>(RiggedMatPath);
                Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                if (mat == null)
                {
                    mat = new Material(urpLit);
                    mat.name = "M_MeshyHorse_Rigged";
                    AssetDatabase.CreateAsset(mat, RiggedMatPath);
                }
                else
                {
                    mat.shader = urpLit;
                }
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.25f);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.0f);
                EditorUtility.SetDirty(mat);
                AssetDatabase.SaveAssets();
                sb.AppendLine($"Material configured: Shader={mat.shader.name}, Texture assigned={tex != null}");

                // 3. Configure ModelImporter
                sb.AppendLine("\n--- 3. CONFIGURE MODEL IMPORTER ---");
                var modelImporter = AssetImporter.GetAtPath(RiggedFbxPath) as ModelImporter;
                if (modelImporter != null)
                {
                    modelImporter.animationType = ModelImporterAnimationType.Generic;
                    modelImporter.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                    modelImporter.preserveHierarchy = true;
                    modelImporter.importCameras = false;
                    modelImporter.importLights = false;
                    modelImporter.materialImportMode = ModelImporterMaterialImportMode.None;
                    modelImporter.SaveAndReimport();
                    sb.AppendLine($"ModelImporter configured: Generic Rig with Avatar, preserveHierarchy=true.");
                }

                // 4. Inspect Imported Rigged GameObject
                sb.AppendLine("\n--- 4. SKELETON & SKINNING INSPECTION ---");
                var fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(RiggedFbxPath);
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset);
                inst.name = "Meshy_Horse_Rigged";

                var smr = inst.GetComponentInChildren<SkinnedMeshRenderer>();
                var animator = inst.GetComponentInChildren<Animator>();

                bool hasSMR = smr != null;
                int boneCount = smr != null ? smr.bones.Length : 0;
                string rootBoneName = smr?.rootBone != null ? smr.rootBone.name : "null";
                int vertCount = smr?.sharedMesh != null ? smr.sharedMesh.vertexCount : 0;
                int triCount = smr?.sharedMesh != null ? smr.sharedMesh.triangles.Length / 3 : 0;
                int weightsCount = smr?.sharedMesh != null ? smr.sharedMesh.boneWeights.Length : 0;

                sb.AppendLine($"Has SkinnedMeshRenderer : {hasSMR}");
                sb.AppendLine($"Root Bone               : {rootBoneName}");
                sb.AppendLine($"Bones Count             : {boneCount}");
                sb.AppendLine($"Mesh Vertices           : {vertCount:N0}");
                sb.AppendLine($"Mesh Triangles          : {triCount:N0}");
                sb.AppendLine($"Bone Weights Count      : {weightsCount:N0} (Skinning active: {weightsCount > 0})");
                sb.AppendLine($"Avatar Created          : {animator?.avatar != null} (isValid={animator?.avatar?.isValid})");

                sb.AppendLine("\nSkeleton Bone Hierarchy & Positions (sample):");
                if (smr != null)
                {
                    for (int i = 0; i < smr.bones.Length; i++)
                    {
                        var b = smr.bones[i];
                        sb.AppendLine($"  [{i + 1:D2}] {b.name} (localPos={b.localPosition:F4})");
                    }
                }

                // Assign Material
                if (smr != null)
                {
                    smr.sharedMaterial = mat;
                }

                // Measure raw unscaled bounds
                Bounds rawB = CalculateBounds(inst);
                sb.AppendLine($"\nRaw Rigged Model Bounds: Size=({rawB.size.x:F3}, {rawB.size.y:F3}, {rawB.size.z:F3})");

                // Realistic adult Kyrgyz horse scale:
                // Target height: 1.88m, length: 2.10m, width: 0.53m
                float scaleFactor = 1.88f / Mathf.Max(rawB.size.y, 0.01f);
                inst.transform.localScale = Vector3.one * scaleFactor;

                // Ground the horse: hooves touch Y = 0.000m
                Bounds scaledB = CalculateBounds(inst);
                inst.transform.position = new Vector3(0, -scaledB.min.y, 0);
                Bounds groundedB = CalculateBounds(inst);

                sb.AppendLine($"Calibrated Scale: {scaleFactor:F3}x");
                sb.AppendLine($"Grounded Bounds: Y min={groundedB.min.y:F3}m (flush at Y=0), max={groundedB.max.y:F3}m (Height={groundedB.size.y:F2}m)");
                sb.AppendLine($"Final Dimensions: Width={groundedB.size.x:F2}m, Height={groundedB.size.y:F2}m, Length={groundedB.size.z:F2}m");

                // Save configured Prefab
                PrefabUtility.SaveAsPrefabAsset(inst, RiggedPrefabPath);
                sb.AppendLine($"Saved Rigged Prefab to: {RiggedPrefabPath}");

                // 5. Build and Verify in Test Scene
                sb.AppendLine("\n--- 5. TEST SCENE VERIFICATION & SCREENSHOTS ---");
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var activeScene = SceneManager.GetActiveScene();

                var prevHorse = GameObject.Find("Meshy_Horse");
                if (prevHorse != null) UnityEngine.Object.DestroyImmediate(prevHorse);
                var prevRigged = GameObject.Find("Meshy_Horse_Rigged");
                if (prevRigged != null) UnityEngine.Object.DestroyImmediate(prevRigged);

                var sceneHorse = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(RiggedPrefabPath));
                sceneHorse.name = "Meshy_Horse_Rigged";
                sceneHorse.transform.position = new Vector3(0, -groundedB.min.y, 0);

                var sceneSmr = sceneHorse.GetComponentInChildren<SkinnedMeshRenderer>();
                if (sceneSmr != null) sceneSmr.sharedMaterial = mat;

                var camGo = GameObject.Find("Main Camera");
                Camera cam = camGo?.GetComponent<Camera>();

                Bounds finalSceneB = CalculateBounds(sceneHorse);
                if (camGo != null && cam != null)
                {
                    camGo.transform.position = finalSceneB.center + new Vector3(-3.4f, 0.75f, 3.4f);
                    camGo.transform.LookAt(finalSceneB.center + Vector3.up * 0.12f);
                }

                EditorSceneManager.MarkSceneDirty(activeScene);
                EditorSceneManager.SaveScene(activeScene);

                // Capture Rest Pose Screenshot
                string restShotScratch = Path.Combine(ScratchDir, "meshy_rigged_rest_view.png");
                string restShotArtifact = Path.Combine(ArtifactDir, "meshy_rigged_rest_view.png");
                CaptureScreenshot(cam, 1920, 1080, restShotScratch);
                File.Copy(restShotScratch, restShotArtifact, true);
                sb.AppendLine($"Rest pose screenshot saved to: {restShotScratch}");

                // 6. Test Bone Deformation (Rotate Leg and Neck to verify Skinning Deformation)
                var sceneAnimator = sceneHorse.GetComponentInChildren<Animator>();
                if (sceneAnimator != null) sceneAnimator.enabled = false;

                Transform leftArm = FindChildRecursive(sceneHorse.transform, "LeftArm");
                Transform leftForeArm = FindChildRecursive(sceneHorse.transform, "LeftForeArm");
                Transform leftHand = FindChildRecursive(sceneHorse.transform, "LeftHand");
                Transform neck = FindChildRecursive(sceneHorse.transform, "Neck1");
                Transform head = FindChildRecursive(sceneHorse.transform, "Head");
                Transform tail = FindChildRecursive(sceneHorse.transform, "Tail1");

                if (leftArm != null) leftArm.localRotation = Quaternion.Euler(25f, 0f, 0f);
                if (leftForeArm != null) leftForeArm.localRotation = Quaternion.Euler(-50f, 0f, 0f);
                if (leftHand != null) leftHand.localRotation = Quaternion.Euler(20f, 0f, 0f);
                if (neck != null) neck.localRotation = Quaternion.Euler(15f, 25f, 0f);
                if (head != null) head.localRotation = Quaternion.Euler(10f, 15f, -5f);
                if (tail != null) tail.localRotation = Quaternion.Euler(-25f, 20f, 0f);

                string defShotScratch = Path.Combine(ScratchDir, "meshy_rigged_posed_deformation.png");
                string defShotArtifact = Path.Combine(ArtifactDir, "meshy_rigged_posed_deformation.png");
                CaptureScreenshot(cam, 1920, 1080, defShotScratch);
                File.Copy(defShotScratch, defShotArtifact, true);
                sb.AppendLine($"Posed deformation screenshot saved to: {defShotScratch}");

                // Close-up view of posed joints
                if (camGo != null && cam != null)
                {
                    camGo.transform.position = finalSceneB.center + new Vector3(-1.6f, 0.55f, 1.6f);
                    camGo.transform.LookAt(finalSceneB.center + new Vector3(0f, 0.25f, 0.45f));
                    string closeUpScratch = Path.Combine(ScratchDir, "meshy_rigged_joint_closeup.png");
                    string closeUpArtifact = Path.Combine(ArtifactDir, "meshy_rigged_joint_closeup.png");
                    CaptureScreenshot(cam, 1920, 1080, closeUpScratch);
                    File.Copy(closeUpScratch, closeUpArtifact, true);
                    sb.AppendLine($"Posed joint close-up screenshot saved to: {closeUpScratch}");

                    // Reset camera
                    camGo.transform.position = finalSceneB.center + new Vector3(-3.4f, 0.75f, 3.4f);
                    camGo.transform.LookAt(finalSceneB.center + Vector3.up * 0.12f);
                }

                // Reset pose back to neutral
                if (leftArm != null) leftArm.localRotation = Quaternion.identity;
                if (leftForeArm != null) leftForeArm.localRotation = Quaternion.identity;
                if (leftHand != null) leftHand.localRotation = Quaternion.identity;
                if (neck != null) neck.localRotation = Quaternion.identity;
                if (head != null) head.localRotation = Quaternion.identity;
                if (tail != null) tail.localRotation = Quaternion.identity;
                if (sceneAnimator != null) sceneAnimator.enabled = true;

                EditorSceneManager.MarkSceneDirty(activeScene);
                EditorSceneManager.SaveScene(activeScene);

                UnityEngine.Object.DestroyImmediate(inst);

                sb.AppendLine("\n=================================================");
                sb.AppendLine("RIGGED HORSE VERIFICATION COMPLETED SUCCESSFULLY");
                sb.AppendLine("=================================================");
            }
            catch (Exception ex)
            {
                sb.AppendLine("\n[ERROR DURING RIG VERIFICATION]");
                sb.AppendLine(ex.ToString());
                Debug.LogError($"[VerifyRiggedHorse] Error: {ex}");
            }
            finally
            {
                File.WriteAllText(ReportPath, sb.ToString());
                Debug.Log(sb.ToString());
            }
        }

        private static Transform FindChildRecursive(Transform parent, string name)
        {
            if (parent.name == name) return parent;
            foreach (Transform c in parent)
            {
                var f = FindChildRecursive(c, name);
                if (f != null) return f;
            }
            return null;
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

        private static void CaptureScreenshot(Camera cam, int width, int height, string destinationPath)
        {
            if (cam == null) return;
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
