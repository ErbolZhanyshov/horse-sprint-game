using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace KyrgyzHorseRace.Editor
{
    public static class TestHorseGameplay
    {
        private const string ArtifactDir = "/Users/bozui/.gemini/antigravity/brain/e7375dc7-05ee-467b-ad44-e6853d0d9efb";
        private const string ScenePath = "Assets/Scenes/KyrgyzHorseRace.unity";
        private const string IdleFbxPath = "Assets/Horse/Animation/Horse_Idle.fbx";
        private const string RunFbxPath = "Assets/Horse/Animation/Horse_Run.fbx";

        private static AnimationClip ExtractClip(string fbxPath)
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            foreach (var a in assets)
            {
                if (a is AnimationClip clip && !clip.name.Contains("__preview__"))
                {
                    return clip;
                }
            }
            return null;
        }

        [MenuItem("KyrgyzHorseRace/Test and Capture Gameplay")]
        public static void RunTestAndCapture()
        {
            Debug.Log("[TestHorseGameplay] Starting gameplay test and camera capture...");

            var activeScene = SceneManager.GetActiveScene();
            if (activeScene.path != ScenePath)
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            GameObject horseGo = GameObject.Find("Player_Horse");
            if (horseGo == null)
            {
                Debug.LogError("[TestHorseGameplay] Player_Horse not found in scene! Run 'KyrgyzHorseRace/Setup Horse Racing System' first.");
                return;
            }

            var controller = horseGo.GetComponent<HorseController>();
            Camera mainCam = Camera.main;
            if (mainCam == null)
            {
                var camGo = GameObject.Find("Main Camera");
                if (camGo != null) mainCam = camGo.GetComponent<Camera>();
            }

            if (mainCam == null)
            {
                Debug.LogError("[TestHorseGameplay] Main Camera not found in scene!");
                return;
            }

            var racingCam = mainCam.GetComponent<HorseRacingCamera>();
            if (racingCam == null) racingCam = mainCam.gameObject.AddComponent<HorseRacingCamera>();
            racingCam.target = horseGo.transform;
            racingCam.horseController = controller;

            AnimationClip idleClip = ExtractClip(IdleFbxPath);
            AnimationClip runClip = ExtractClip(RunFbxPath);

            if (runClip != null)
            {
                var bindings = AnimationUtility.GetCurveBindings(runClip);
                Debug.Log($"[TestHorseGameplay] runClip binding count: {bindings.Length}");
                for (int i = 0; i < Mathf.Min(5, bindings.Length); i++)
                {
                    Debug.Log($"[TestHorseGameplay] Binding {i}: path='{bindings[i].path}', prop='{bindings[i].propertyName}'");
                }
            }

            if (!Directory.Exists(ArtifactDir)) Directory.CreateDirectory(ArtifactDir);

            var anim = horseGo.GetComponent<Animator>();

            // ==========================================
            // CAPTURE 1: Start Gate (Z = -6.0m) - Pre-race / Ready to Sprint
            // ==========================================
            controller.PlaceAtTrackPosition(-6.0f, 0f);
            if (anim != null)
            {
                anim.Rebind();
                anim.SetFloat("Speed", 0.0f);
                anim.Play("Locomotion", 0, 0.0f);
                anim.Update(0.05f);
            }
            racingCam.distance = 5.6f;
            racingCam.height = 2.5f;
            racingCam.lateralOffset = 0.0f;
            racingCam.lookAtHeightOffset = 1.35f;
            racingCam.lookAheadDistance = 5.0f;
            mainCam.fieldOfView = 50f;
            racingCam.SnapToTarget();
            CaptureCamera(mainCam, Path.Combine(ArtifactDir, "horse_gameplay_start_gate.png"));
            Debug.Log("[TestHorseGameplay] 1/5 Captured Start Gate screenshot.");

            // ==========================================
            // CAPTURE 2: Dynamic Action Gallop (Z = 28.0m) - Powerful sprint stride
            // ==========================================
            controller.PlaceAtTrackPosition(28.0f, 0.4f);
            if (anim != null)
            {
                anim.SetFloat("Speed", 1.0f);
                anim.Play("Locomotion", 0, 0.35f);
                anim.Update(0.05f);
            }
            racingCam.distance = 5.5f;
            racingCam.height = 2.4f;
            racingCam.lateralOffset = 0.25f; // subtle shoulder angle showing the horse's full motion
            racingCam.lookAtHeightOffset = 1.3f;
            racingCam.lookAheadDistance = 6.0f;
            mainCam.fieldOfView = 56f;
            racingCam.SnapToTarget();
            CaptureCamera(mainCam, Path.Combine(ArtifactDir, "horse_gameplay_chase_action.png"));
            Debug.Log("[TestHorseGameplay] 2/5 Captured Action Gallop screenshot.");

            // ==========================================
            // CAPTURE 3: Mid-Curve Gallop (Z = 65.0m) - Fast Curve with crowd on rails
            // ==========================================
            controller.PlaceAtTrackPosition(65.0f, -0.6f);
            if (anim != null)
            {
                anim.SetFloat("Speed", 1.0f);
                anim.Play("Locomotion", 0, 0.65f);
                anim.Update(0.05f);
            }
            racingCam.distance = 5.8f;
            racingCam.height = 2.5f;
            racingCam.lateralOffset = -0.2f;
            racingCam.lookAtHeightOffset = 1.3f;
            racingCam.lookAheadDistance = 5.5f;
            mainCam.fieldOfView = 55f;
            racingCam.SnapToTarget();
            CaptureCamera(mainCam, Path.Combine(ArtifactDir, "horse_gameplay_gallop_midcurve.png"));
            Debug.Log("[TestHorseGameplay] 3/5 Captured Mid-Curve screenshot.");

            // ==========================================
            // CAPTURE 4: Finish Gate "Мара" (Z = 118.0m) - Sprinting across the line
            // ==========================================
            controller.PlaceAtTrackPosition(118.0f, 0.0f);
            if (anim != null)
            {
                anim.SetFloat("Speed", 1.0f);
                anim.Play("Locomotion", 0, 0.2f);
                anim.Update(0.05f);
            }
            racingCam.distance = 5.4f;
            racingCam.height = 2.4f;
            racingCam.lateralOffset = 0.0f;
            racingCam.lookAtHeightOffset = 1.3f;
            racingCam.lookAheadDistance = 5.0f;
            mainCam.fieldOfView = 52f;
            racingCam.SnapToTarget();
            CaptureCamera(mainCam, Path.Combine(ArtifactDir, "horse_gameplay_finish_gate.png"));
            Debug.Log("[TestHorseGameplay] 4/5 Captured Finish Gate screenshot.");

            // ==========================================
            // CAPTURE 5: Cinematic Dynamic Action Side / 3-Quarter Angle (Z = 45.0m)
            // ==========================================
            controller.PlaceAtTrackPosition(45.0f, 0.0f);
            if (anim != null)
            {
                anim.SetFloat("Speed", 1.0f);
                anim.Play("Locomotion", 0, 0.45f);
                anim.Update(0.05f);
            }
            // Dynamic side 3/4 chase camera
            Vector3 horseFwd = horseGo.transform.forward;
            Vector3 horseRight = horseGo.transform.right;
            Vector3 sideCamPos = horseGo.transform.position - horseFwd * 4.2f + horseRight * 2.8f + Vector3.up * 2.0f;
            mainCam.transform.position = sideCamPos;
            mainCam.transform.rotation = Quaternion.LookRotation((horseGo.transform.position + Vector3.up * 1.3f + horseFwd * 1.5f - sideCamPos).normalized, Vector3.up);
            mainCam.fieldOfView = 48f;
            CaptureCamera(mainCam, Path.Combine(ArtifactDir, "horse_gameplay_side_sprint.png"));
            Debug.Log("[TestHorseGameplay] 5/5 Captured Cinematic Side Action screenshot.");

            // Reset horse back to start line
            controller.PlaceAtTrackPosition(-6.0f, 0f);
            if (idleClip != null) idleClip.SampleAnimation(horseGo, 0.0f);
            racingCam.distance = 5.8f;
            racingCam.height = 2.5f;
            racingCam.lateralOffset = 0.0f;
            racingCam.lookAtHeightOffset = 1.35f;
            racingCam.lookAheadDistance = 5.0f;
            mainCam.fieldOfView = 50f;
            racingCam.SnapToTarget();

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();

            Debug.Log("[TestHorseGameplay] All gameplay verification captures completed successfully!");
        }

        private static void CaptureCamera(Camera cam, string outputPath)
        {
            int width = 1920;
            int height = 1080;
            RenderTexture rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
            {
                antiAliasing = 4
            };

            RenderTexture prevRt = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();

            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();

            byte[] bytes = tex.EncodeToPNG();
            File.WriteAllBytes(outputPath, bytes);

            cam.targetTexture = prevRt;
            RenderTexture.active = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
        }
    }
}
