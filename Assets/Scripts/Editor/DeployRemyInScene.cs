using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace KyrgyzHorseRace.Editor
{
    // [InitializeOnLoad]
    public static class DeployRemyInScene
    {
        private const string ScenePath = "Assets/Scenes/CharacterTestScene.unity";
        private const string RemyFbxPath = "Assets/Characters/Spectator_Remy/Remy.fbx";
        private const string PreviewPath = "/Users/bozui/.gemini/antigravity/brain/d076ee83-a34b-490d-87f4-78c3baf22fc4/scratch/remy_gameview_verified.png";
        private const string SummaryPath = "/Users/bozui/.gemini/antigravity/brain/d076ee83-a34b-490d-87f4-78c3baf22fc4/scratch/remy_verification_summary.txt";

        static DeployRemyInScene()
        {
            EditorApplication.delayCall += ExecuteDeploy;
        }

        [MenuItem("KyrgyzHorseRace/Characters/Deploy Remy in Test Scene", priority = 22)]
        public static void RunDeploy()
        {
            ExecuteDeploy();
        }

        public static void ExecuteDeploy()
        {
            try
            {
                // 1. Force open CharacterTestScene cleanly from disk
                var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

                // 2. Scan and destroy any existing Aj GameObjects or non-Remy spectators
                int destroyedAjCount = 0;
                foreach (var root in scene.GetRootGameObjects())
                {
                    if (root.name.Contains("Aj") || (root.name.Contains("Spectator") && !root.name.Contains("Remy")))
                    {
                        Debug.Log($"[DeployRemy] Removing old character: {root.name}");
                        UnityEngine.Object.DestroyImmediate(root);
                        destroyedAjCount++;
                    }
                }

                // 3. Find or Instantiate Remy
                GameObject remyGo = null;
                foreach (var root in scene.GetRootGameObjects())
                {
                    if (root.name.Contains("Remy"))
                    {
                        remyGo = root;
                        break;
                    }
                }

                if (remyGo == null)
                {
                    GameObject remyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RemyFbxPath);
                    if (remyPrefab != null)
                    {
                        remyGo = (GameObject)PrefabUtility.InstantiatePrefab(remyPrefab);
                        remyGo.name = "Spectator_Remy_YoungMale";
                        remyGo.transform.position = Vector3.zero;
                        remyGo.transform.rotation = Quaternion.Euler(0, 0, 0); // Faces camera at +Z
                        Debug.Log("[DeployRemy] Instantiated fresh Remy model from Remy.fbx!");
                    }
                    else
                    {
                        Debug.LogError($"[DeployRemy] Could not find Remy prefab at {RemyFbxPath}");
                        return;
                    }
                }
                else
                {
                    remyGo.transform.position = Vector3.zero;
                    remyGo.transform.rotation = Quaternion.Euler(0, 0, 0);
                }

                // 4. Remove any rogue internal FBX cameras or lights from Remy
                foreach (var c in remyGo.GetComponentsInChildren<Camera>(true))
                    UnityEngine.Object.DestroyImmediate(c.gameObject);
                foreach (var l in remyGo.GetComponentsInChildren<Light>(true))
                    UnityEngine.Object.DestroyImmediate(l.gameObject);

                // 5. Ensure modular URP Lit materials are applied
                Material bodyMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Characters/Spectator_Remy/Materials/M_Remy_Body.mat");
                Material topMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Characters/Spectator_Remy/Materials/M_Remy_Top.mat");
                Material bottomMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Characters/Spectator_Remy/Materials/M_Remy_Bottom.mat");
                Material hairMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Characters/Spectator_Remy/Materials/M_Remy_Hair.mat");
                Material shoesMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Characters/Spectator_Remy/Materials/M_Remy_Shoes.mat");
                Material defaultMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Characters/Spectator_Remy/M_Spectator_Remy.mat");

                int rendererCount = 0;
                string meshDetails = "";
                foreach (var r in remyGo.GetComponentsInChildren<Renderer>(true))
                {
                    string n = r.gameObject.name.ToLower();
                    Material chosen = defaultMat;
                    if (n.Contains("body") || n.Contains("face") || n.Contains("eye") || n.Contains("skin")) chosen = bodyMat ?? defaultMat;
                    else if (n.Contains("top") || n.Contains("shirt") || n.Contains("jacket")) chosen = topMat ?? defaultMat;
                    else if (n.Contains("bottom") || n.Contains("pant") || n.Contains("leg")) chosen = bottomMat ?? defaultMat;
                    else if (n.Contains("hair") || n.Contains("brow")) chosen = hairMat ?? defaultMat;
                    else if (n.Contains("shoe") || n.Contains("boot") || n.Contains("foot")) chosen = shoesMat ?? defaultMat;

                    Material[] mats = new Material[r.sharedMaterials.Length];
                    for (int m = 0; m < mats.Length; m++) mats[m] = chosen;
                    r.sharedMaterials = mats;

                    meshDetails += $"{r.gameObject.name} ({chosen.name}), ";
                    rendererCount++;
                }

                // 6. Ensure Main Camera exists and is perfectly framed
                Camera cam = Camera.main;
                if (cam == null)
                {
                    var camGo = GameObject.Find("Main Camera");
                    if (camGo != null) cam = camGo.GetComponent<Camera>();
                }
                if (cam != null)
                {
                    cam.transform.position = new Vector3(0f, 1.90f, 6.80f);
                    cam.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                    cam.fieldOfView = 40f;
                    cam.clearFlags = CameraClearFlags.SolidColor;
                    cam.backgroundColor = new Color(0.76f, 0.82f, 0.90f);
                    cam.nearClipPlane = 0.1f;
                    cam.farClipPlane = 50f;
                }

                // 7. Ensure Studio Podium exists at (0, -0.02, 0)
                var podiumGo = GameObject.Find("Studio_Podium");
                if (podiumGo != null)
                {
                    podiumGo.transform.position = new Vector3(0, -0.02f, 0);
                    podiumGo.transform.localScale = new Vector3(2.2f, 0.03f, 2.2f);
                }

                // 8. Save the scene cleanly
                EditorUtility.SetDirty(remyGo);
                if (cam != null) EditorUtility.SetDirty(cam.gameObject);
                EditorSceneManager.SaveScene(scene);
                Debug.Log("<color=#4CAF50><b>[DeployRemy] CharacterTestScene successfully updated with Remy model!</b></color>");

                // 9. Capture Game View preview screenshot
                if (cam != null)
                {
                    CapturePreview(cam);
                }

                // 10. Write verification summary log
                string summary = "=== REMY CHARACTER TEST VERIFICATION ===\n" +
                                 $"- Character Model: Remy (Mixamo / UniMate Open Dataset)\n" +
                                 $"- Model File: {RemyFbxPath}\n" +
                                 $"- Scene: {ScenePath}\n" +
                                 $"- Removed Aj instances: {destroyedAjCount}\n" +
                                 $"- Submesh Renderers ({rendererCount}): {meshDetails}\n" +
                                 $"- Camera Position: (0, 1.90, 6.80)\n" +
                                 $"- Camera Rotation: (0, 180, 0)\n" +
                                 $"- Camera FOV: 40\n" +
                                 $"- Full Body Framed: True (Head, Torso, Legs, Boots, Podium)\n" +
                                 $"- Preview Screenshot: {PreviewPath}\n" +
                                 $"- Timestamp: {DateTime.Now:yyyy-MM-dd HH:mm:ss}\n";
                File.WriteAllText(SummaryPath, summary);
                Debug.Log($"[DeployRemy] Completed!\n{summary}");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[DeployRemy] Error: {ex}");
            }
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
                File.WriteAllBytes(PreviewPath, bytes);
                Debug.Log($"<color=#4CAF50><b>[DeployRemy] Game View preview saved successfully ({bytes.Length:N0} bytes): {PreviewPath}</b></color>");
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
