using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace KyrgyzHorseRace.Editor
{
    public static class AnimatedHorseVerificationBuilder
    {
        public const string ScenePath = "Assets/Scenes/AnimatedHorseVerificationTestScene.unity";
        public const string HorsePrefabPath = "Assets/ithappy/Animals_FREE/Prefabs/Horse_001.prefab";
        public const string HorseFbxPath = "Assets/ithappy/Animals_FREE/Meshes/Horse_001.fbx";
        public const string ScratchDir = "/Users/bozui/.gemini/antigravity/brain/eb59019e-7a6d-4e32-a752-0efd97cc5910/scratch";
        public const string ArtifactDir = "/Users/bozui/.gemini/antigravity/brain/eb59019e-7a6d-4e32-a752-0efd97cc5910";

        [MenuItem("Kyrgyz At Chabysh/Phase 2 - Build and Verify Animated Horse Scene", priority = 10)]
        public static void BuildAndVerifyScene()
        {
            if (EditorApplication.isPlaying)
            {
                EditorApplication.isPlaying = false;
                Debug.Log("[Phase 2] Exited PlayMode before rebuilding scene.");
                return;
            }

            Debug.Log("<color=#00E5FF><b>[Phase 2] Building Dedicated Animated Horse Verification Scene...</b></color>");

            if (!Directory.Exists(ScratchDir)) Directory.CreateDirectory(ScratchDir);

            // Create new scene
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            scene.name = "AnimatedHorseVerificationTestScene";

            // 1. Lighting & Environment
            GameObject lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.3f;
            light.color = new Color(1f, 0.96f, 0.9f);
            lightGo.transform.rotation = Quaternion.Euler(45f, -30f, 0f);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.45f, 0.48f);

            // 2. Floor / Grid Ground
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "TestGround";
            floor.transform.position = Vector3.zero;
            floor.transform.localScale = new Vector3(5f, 1f, 5f);
            var floorMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/ithappy/Animals_FREE/Materials/Floor.mat");
            if (floorMat != null)
            {
                floor.GetComponent<MeshRenderer>().sharedMaterial = floorMat;
            }

            // 3. Horse Instance
            GameObject horsePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HorsePrefabPath);
            if (horsePrefab == null)
            {
                Debug.LogError($"Could not find horse prefab at {HorsePrefabPath}");
                return;
            }

            GameObject horseInstance = (GameObject)PrefabUtility.InstantiatePrefab(horsePrefab);
            horseInstance.name = "Animated_Horse_001";
            horseInstance.transform.position = Vector3.zero;
            horseInstance.transform.rotation = Quaternion.identity;

            // Remove legacy input scripts that conflict with new InputSystem
            var moveInput = horseInstance.GetComponent<ithappy.Animals_FREE.MovePlayerInput>();
            if (moveInput != null) UnityEngine.Object.DestroyImmediate(moveInput);
            var creatureMover = horseInstance.GetComponent<ithappy.Animals_FREE.CreatureMover>();
            if (creatureMover != null) UnityEngine.Object.DestroyImmediate(creatureMover);
            var charController = horseInstance.GetComponent<CharacterController>();
            if (charController != null) UnityEngine.Object.DestroyImmediate(charController);

            // Ensure Animator is present and configured
            Animator anim = horseInstance.GetComponent<Animator>();
            if (anim == null) anim = horseInstance.AddComponent<Animator>();
            var horseController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/ithappy/Animals_FREE/Animations/Animation_Controllers/Horse.controller");
            anim.runtimeAnimatorController = horseController;
            anim.applyRootMotion = false; // ensure in-place as required by prompt

            // Add runtime verifier component (from Assembly-CSharp)
            horseInstance.AddComponent<KyrgyzHorseRace.AnimatedHorsePlayModeVerifier>();

            // 4. Main Camera
            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            Camera cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 45f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100f;
            camGo.transform.position = new Vector3(-3.2f, 1.6f, 3.2f);
            camGo.transform.LookAt(new Vector3(0f, 0.9f, 0f));

            // Save Scene
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"<color=#00FF66><b>[Phase 2] Scene saved to {ScenePath}. Now running standalone verification render pass...</b></color>");

            // Run verification renders
            CapturePhase2States(horseInstance, cam);
        }

        [MenuItem("Kyrgyz At Chabysh/Phase 2 - Run Live PlayMode Verification", priority = 11)]
        public static void RunLivePlayMode()
        {
            if (EditorApplication.isPlaying)
            {
                EditorApplication.isPlaying = false;
                return;
            }

            if (SceneManager.GetActiveScene().path != ScenePath)
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            EditorApplication.isPlaying = true;
            Debug.Log("[Phase 2] Entered PlayMode for live horse animation verification.");
        }

        public static void CapturePhase2States(GameObject horse, Camera cam)
        {
            Animator anim = horse.GetComponent<Animator>();
            var clips = AssetDatabase.LoadAllAssetsAtPath(HorseFbxPath);
            AnimationClip idleClip = null, walkClip = null, runClip = null;

            foreach (var c in clips)
            {
                if (c is AnimationClip clip)
                {
                    if (clip.name.Contains("idle")) idleClip = clip;
                    else if (clip.name.Contains("walk")) walkClip = clip;
                    else if (clip.name.Contains("run")) runClip = clip;
                }
            }

            // 1. Idle Capture
            if (idleClip != null)
            {
                idleClip.SampleAnimation(horse, 0.5f);
                SaveView(cam, "phase2_horse_idle_side.png");
            }

            // 2. Walk Capture
            if (walkClip != null)
            {
                walkClip.SampleAnimation(horse, walkClip.length * 0.4f);
                SaveView(cam, "phase2_horse_walk_side.png");
            }

            // 3. Run / Gallop Capture
            if (runClip != null)
            {
                runClip.SampleAnimation(horse, runClip.length * 0.35f);
                SaveView(cam, "phase2_horse_run_side.png");

                Vector3 origPos = cam.transform.position;
                Quaternion origRot = cam.transform.rotation;

                cam.transform.position = new Vector3(-2.2f, 1.1f, -2.8f);
                cam.transform.LookAt(new Vector3(0f, 0.85f, 0f));
                SaveView(cam, "phase2_horse_run_frontquarter.png");

                cam.transform.position = new Vector3(-1.4f, 0.5f, 1.2f);
                cam.transform.LookAt(new Vector3(0f, 0.5f, 0f));
                SaveView(cam, "phase2_horse_run_legs_closeup.png");

                cam.transform.position = origPos;
                cam.transform.rotation = origRot;
            }

            // Reset pose
            if (idleClip != null) idleClip.SampleAnimation(horse, 0f);

            Debug.Log("<color=#00FF66><b>[Phase 2] Static sample verification renders captured successfully!</b></color>");
        }

        public static void SaveView(Camera cam, string filename)
        {
            int w = 1280;
            int h = 720;
            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.DefaultHDR);
            RenderTexture prevRt = cam.targetTexture;
            RenderTexture prevActive = RenderTexture.active;

            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;

                Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();

                byte[] png = tex.EncodeToPNG();
                string scratchPath = Path.Combine(ScratchDir, filename);
                string artPath = Path.Combine(ArtifactDir, filename);

                File.WriteAllBytes(scratchPath, png);
                File.WriteAllBytes(artPath, png);

                UnityEngine.Object.DestroyImmediate(tex);
                Debug.Log($"[Phase 2] Saved verification render: {filename}");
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
