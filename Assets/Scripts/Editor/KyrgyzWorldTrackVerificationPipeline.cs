using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace KyrgyzHorseRace.Editor
{
    public static class KyrgyzWorldTrackVerificationPipeline
    {
        public const string SourceEnvScene = "Assets/KyrgyzWorld/Scenes/KyrgyzWorld_Environment_Test.unity";
        public const string TrackTestScene = "Assets/KyrgyzWorld/Scenes/KyrgyzWorld_HorseRider_Track_Test.unity";
        public const string MasterPrefabPath = "Assets/Horse/Prefabs/KyrgyzHorse_With_Rider_Master.prefab";
        public const string HorseFbxPath = "Assets/ithappy/Animals_FREE/Meshes/Horse_001.fbx";

        public const string ScratchDir = "/Users/bozui/.gemini/antigravity/brain/eb59019e-7a6d-4e32-a752-0efd97cc5910/scratch";
        public const string ArtifactDir = "/Users/bozui/.gemini/antigravity/brain/eb59019e-7a6d-4e32-a752-0efd97cc5910";

        [MenuItem("Kyrgyz At Chabysh/Phase 6 - Build and Test in KyrgyzWorld Environment", priority = 30)]
        public static void BuildAndTestTrackScene()
        {
            Debug.Log("<color=#00E5FF><b>[Phase 6] Building Separate KyrgyzWorld Track Test Scene...</b></color>");

            if (EditorApplication.isPlaying)
            {
                EditorApplication.isPlaying = false;
                Debug.Log("[Phase 6] Exiting PlayMode first...");
                return;
            }

            if (!Directory.Exists(ScratchDir)) Directory.CreateDirectory(ScratchDir);
            if (!Directory.Exists(ArtifactDir)) Directory.CreateDirectory(ArtifactDir);

            // 1. Open Source Environment scene without modifying it
            if (!File.Exists(SourceEnvScene))
            {
                Debug.LogError($"Source environment scene not found: {SourceEnvScene}");
                return;
            }

            Scene sourceScene = EditorSceneManager.OpenScene(SourceEnvScene, OpenSceneMode.Single);

            // 2. Save As NEW Separate Test Scene
            EditorSceneManager.SaveScene(sourceScene, TrackTestScene, false);
            Scene trackScene = EditorSceneManager.OpenScene(TrackTestScene, OpenSceneMode.Single);
            Debug.Log($"[Phase 6] Saved separate test scene to {TrackTestScene}");

            // 3. Clean any existing horse in scene
            var existingHorse = GameObject.Find("KyrgyzHorse_With_Rider_Master");
            if (existingHorse != null) UnityEngine.Object.DestroyImmediate(existingHorse);
            var existingTestHorse = GameObject.Find("Player_Horse");
            if (existingTestHorse != null) UnityEngine.Object.DestroyImmediate(existingTestHorse);

            // 4. Instantiate Master Horse + Rider Prefab on Dirt Race Track
            GameObject masterPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MasterPrefabPath);
            if (masterPrefab == null)
            {
                Debug.LogError($"Master prefab not found: {MasterPrefabPath}");
                return;
            }

            GameObject horseInstance = (GameObject)PrefabUtility.InstantiatePrefab(masterPrefab);
            horseInstance.name = "KyrgyzHorse_With_Rider_Master";

            // Position directly on dirt race track:
            // X = 0 (center lane of dirt track), Y = 0 (ground level), Z = 12.0 (past the start gate, facing racing direction +Z)
            horseInstance.transform.position = new Vector3(0f, 0f, 12f);
            horseInstance.transform.rotation = Quaternion.Euler(0f, 0f, 0f); // Facing racing direction down the track

            // Ensure Driver component is present
            var driver = horseInstance.GetComponent<KyrgyzHorseMasterDriver>();
            if (driver == null) driver = horseInstance.AddComponent<KyrgyzHorseMasterDriver>();

            // Add runtime PlayMode test component
            var trackVerifier = horseInstance.GetComponent<KyrgyzWorldTrackPlayVerifier>();
            if (trackVerifier == null) trackVerifier = horseInstance.AddComponent<KyrgyzWorldTrackPlayVerifier>();

            // 5. Setup Camera for Verification
            Camera cam = Camera.main;
            if (cam == null) cam = UnityEngine.Object.FindAnyObjectByType<Camera>();
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.Skybox;
                cam.farClipPlane = 2500f;
            }

            EditorSceneManager.MarkSceneDirty(trackScene);
            EditorSceneManager.SaveScene(trackScene);
            AssetDatabase.SaveAssets();

            Debug.Log("<color=#00FF66><b>[Phase 6] Track test scene built and saved. Capturing multi-angle verification renders...</b></color>");

            // 6. Capture Verification Renders
            CaptureAllTrackViews(horseInstance, cam);
        }

        [MenuItem("Kyrgyz At Chabysh/Phase 6 - Run Live Track PlayMode Verification", priority = 31)]
        public static void RunLiveTrackPlayMode()
        {
            if (EditorApplication.isPlaying)
            {
                EditorApplication.isPlaying = false;
                return;
            }

            if (SceneManager.GetActiveScene().path != TrackTestScene)
            {
                EditorSceneManager.OpenScene(TrackTestScene, OpenSceneMode.Single);
            }

            EditorApplication.isPlaying = true;
            Debug.Log("[Phase 6] Entered PlayMode for live KyrgyzWorld track verification.");
        }

        public static void CaptureAllTrackViews(GameObject horse, Camera cam)
        {
            if (cam == null) return;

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

            Vector3 origPos = cam.transform.position;
            Quaternion origRot = cam.transform.rotation;
            float origFov = cam.fieldOfView;

            Vector3 horsePos = horse.transform.position; // ~ (0, 0, 12)

            // VIEW 1: Idle on Track (Environment Overview with Mountains & Cultural Camp)
            if (idleClip != null) idleClip.SampleAnimation(horse, 0.5f);
            cam.transform.position = horsePos + new Vector3(5.5f, 2.8f, -9.0f);
            cam.transform.LookAt(horsePos + new Vector3(0f, 1.1f, 0f));
            cam.fieldOfView = 50f;
            SaveRender(cam, "phase6_track_idle_environment_overview.png");

            // VIEW 2: Walk on Track (Side View showing leg movement & ground contact)
            if (walkClip != null)
            {
                walkClip.SampleAnimation(horse, walkClip.length * 0.45f);
                cam.transform.position = horsePos + new Vector3(-4.8f, 1.4f, 2.0f);
                cam.transform.LookAt(horsePos + new Vector3(0f, 0.9f, 0f));
                cam.fieldOfView = 45f;
                SaveRender(cam, "phase6_track_walk_side_view.png");
            }

            // VIEW 3: Gallop on Track (Full Race Track Perspective facing Tian Shan Mountains)
            if (runClip != null)
            {
                runClip.SampleAnimation(horse, runClip.length * 0.35f);

                // Side cinematic angle
                cam.transform.position = horsePos + new Vector3(-5.2f, 1.8f, 4.0f);
                cam.transform.LookAt(horsePos + new Vector3(0f, 1.0f, 1.0f));
                cam.fieldOfView = 48f;
                SaveRender(cam, "phase6_track_gallop_side_cinematic.png");

                // Front 3/4 racing angle looking down track
                cam.transform.position = horsePos + new Vector3(-3.2f, 1.5f, 7.5f);
                cam.transform.LookAt(horsePos + new Vector3(0f, 1.1f, 0f));
                cam.fieldOfView = 46f;
                SaveRender(cam, "phase6_track_gallop_front_threequarter.png");

                // Rear Jockey Tracking angle (Racing View facing forward down track toward finish archway)
                cam.transform.position = horsePos + new Vector3(0f, 2.1f, -4.8f);
                cam.transform.LookAt(horsePos + new Vector3(0f, 1.3f, 10.0f));
                cam.fieldOfView = 55f;
                SaveRender(cam, "phase6_track_gallop_jockey_rear_tracking.png");

                // Detailed Close-up of Rider Seating, Kyrgyz Saddle, Terdik & Stirrups on Track
                cam.transform.position = horsePos + new Vector3(-1.8f, 1.6f, 1.2f);
                cam.transform.LookAt(horsePos + new Vector3(0f, 1.3f, 0.2f));
                cam.fieldOfView = 40f;
                SaveRender(cam, "phase6_track_rider_saddle_closeup.png");
            }

            // Reset camera & pose
            cam.transform.position = origPos;
            cam.transform.rotation = origRot;
            cam.fieldOfView = origFov;
            if (idleClip != null) idleClip.SampleAnimation(horse, 0f);

            Debug.Log("<color=#00FF66><b>[Phase 6] All KyrgyzWorld track verification views captured!</b></color>");
        }

        private static void SaveRender(Camera cam, string filename)
        {
            int w = 1920;
            int h = 1080;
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
                Debug.Log($"[Phase 6] Saved Track View: {filename}");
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
