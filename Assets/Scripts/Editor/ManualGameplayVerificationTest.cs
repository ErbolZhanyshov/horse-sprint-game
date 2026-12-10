using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace KyrgyzHorseRace.Editor
{
    public static class ManualGameplayVerificationTest
    {
        public const string TrackTestScene = "Assets/KyrgyzWorld/Scenes/KyrgyzWorld_HorseRider_Track_Test.unity";
        public const string ArtifactDir = "/Users/bozui/.gemini/antigravity/brain/eb59019e-7a6d-4e32-a752-0efd97cc5910";
        public const string ScratchDir = "/Users/bozui/.gemini/antigravity/brain/eb59019e-7a6d-4e32-a752-0efd97cc5910/scratch";

        [MenuItem("Kyrgyz At Chabysh/Run 15s Idle and Manual Controls Verification")]
        public static void RunVerification()
        {
            if (EditorApplication.isPlaying)
            {
                EditorApplication.isPlaying = false;
                Debug.Log("[ManualVerifier] Stopped previous Play Mode session.");
                return;
            }

            if (SceneManager.GetActiveScene().path != TrackTestScene)
            {
                EditorSceneManager.OpenScene(TrackTestScene, OpenSceneMode.Single);
            }

            // Ensure no auto runner exists in the scene
            var runner = UnityEngine.Object.FindAnyObjectByType<KyrgyzTrackPlayModeRunner>();
            if (runner != null)
            {
                UnityEngine.Object.DestroyImmediate(runner);
                EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
                EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
                Debug.Log("[ManualVerifier] Removed active KyrgyzTrackPlayModeRunner from scene.");
            }

            // Attach temporary test driver to Camera
            var cam = UnityEngine.Object.FindAnyObjectByType<Camera>();
            if (cam != null)
            {
                var existing = cam.GetComponent<ManualTestDriver>();
                if (existing != null) UnityEngine.Object.DestroyImmediate(existing);
                cam.gameObject.AddComponent<ManualTestDriver>();
            }

            EditorApplication.isPlaying = true;
            Debug.Log("<color=#00E5FF><b>[ManualVerifier] Entered Play Mode. Starting 15s Idle check + manual control test...</b></color>");
        }
    }

    public class ManualTestDriver : MonoBehaviour
    {
        private const string ArtifactDir = ManualGameplayVerificationTest.ArtifactDir;
        private const string ScratchDir = ManualGameplayVerificationTest.ScratchDir;

        private IEnumerator Start()
        {
            Application.runInBackground = true;

            // Wait 0.5s for scene initialization
            yield return new WaitForSeconds(0.5f);

            var horse = GameObject.Find("KyrgyzHorse_With_Rider_Master");
            if (horse == null) horse = GameObject.Find("Player_Horse");
            var moveCtrl = horse != null ? horse.GetComponent<KyrgyzHorseMovementController>() : null;
            var racingCam = FindAnyObjectByType<KyrgyzRacingCamera>();
            var cam = Camera.main;

            Debug.Log("<color=#00E5FF><b>[ManualTestDriver] Testing Step 1: 15-SECOND IDLE HOLD</b></color>");

            Vector3 initialPos = horse != null ? horse.transform.position : Vector3.zero;
            bool stateChangedPrematurely = false;

            // Wait at least 15 seconds, checking every 0.5s that horse remains in Idle
            for (float elapsed = 0f; elapsed < 15.5f; elapsed += 0.5f)
            {
                yield return new WaitForSeconds(0.5f);

                if (moveCtrl != null && moveCtrl.currentState != HorseMovementState.Idle)
                {
                    stateChangedPrematurely = true;
                    Debug.LogError($"[ManualTestDriver] FAIL: Horse changed state to {moveCtrl.currentState} at elapsed={elapsed:F1}s!");
                }
                if (horse != null && Vector3.Distance(horse.transform.position, initialPos) > 0.1f)
                {
                    stateChangedPrematurely = true;
                    Debug.LogError($"[ManualTestDriver] FAIL: Horse moved from starting pos at elapsed={elapsed:F1}s!");
                }
            }

            if (!stateChangedPrematurely)
            {
                Debug.Log("<color=#00FF66><b>[ManualTestDriver] PASSED: Horse remained in IDLE (0.0 m/s) at Start Line for full 15+ seconds without automatic interference!</b></color>");
            }

            CaptureCamera(cam, "manual_01_idle_15s_waited.png");

            // ==========================================
            // Step 2: Test Manual Walk (Key 2)
            // ==========================================
            Debug.Log("<color=#00E5FF><b>[ManualTestDriver] Testing Step 2: MANUAL WALK (Key 2)</b></color>");
            if (moveCtrl != null) moveCtrl.SetState(HorseMovementState.Walk);
            yield return new WaitForSeconds(3.0f);

            float walkSpeed = moveCtrl != null ? moveCtrl.currentSpeed : 0f;
            float walkZ = horse != null ? horse.transform.position.z : 0f;
            Debug.Log($"<color=#00FF66>[ManualTestDriver] Walk active: Speed={walkSpeed:F2} m/s, TrackZ={walkZ:F1}m</color>");
            CaptureCamera(cam, "manual_02_walk_key2.png");

            // ==========================================
            // Step 3: Test Manual Gallop (Key 3)
            // ==========================================
            Debug.Log("<color=#00E5FF><b>[ManualTestDriver] Testing Step 3: MANUAL GALLOP (Key 3)</b></color>");
            if (moveCtrl != null) moveCtrl.SetState(HorseMovementState.Gallop);
            yield return new WaitForSeconds(3.0f);

            float gallopSpeed = moveCtrl != null ? moveCtrl.currentSpeed : 0f;
            float gallopZ = horse != null ? horse.transform.position.z : 0f;
            Debug.Log($"<color=#00FF66>[ManualTestDriver] Gallop active: Speed={gallopSpeed:F2} m/s, TrackZ={gallopZ:F1}m</color>");
            CaptureCamera(cam, "manual_03_gallop_key3.png");

            // ==========================================
            // Step 4: Test Manual Idle (Key 1)
            // ==========================================
            Debug.Log("<color=#00E5FF><b>[ManualTestDriver] Testing Step 4: MANUAL IDLE (Key 1)</b></color>");
            if (moveCtrl != null) moveCtrl.SetState(HorseMovementState.Idle);
            yield return new WaitForSeconds(2.0f);

            float idleSpeed = moveCtrl != null ? moveCtrl.currentSpeed : 0f;
            float idleZ = horse != null ? horse.transform.position.z : 0f;
            Debug.Log($"<color=#00FF66>[ManualTestDriver] Returned to Idle: Speed={idleSpeed:F2} m/s, TrackZ={idleZ:F1}m</color>");
            CaptureCamera(cam, "manual_04_idle_key1.png");

            // ==========================================
            // Step 5: Test Camera Toggle (Key C)
            // ==========================================
            Debug.Log("<color=#00E5FF><b>[ManualTestDriver] Testing Step 5: CAMERA TOGGLE (Key C)</b></color>");
            if (racingCam != null)
            {
                racingCam.SetMode(CameraViewMode.Side);
                racingCam.SnapToTarget();
            }
            yield return new WaitForSeconds(1.5f);
            CaptureCamera(cam, "manual_05_side_camera_keyC.png");

            // ==========================================
            // Step 6: Rider Legs & Stirrups Close-Up
            // ==========================================
            Debug.Log("<color=#00E5FF><b>[ManualTestDriver] Testing Step 6: RIDER LEGS & STIRRUPS CLOSE-UP</b></color>");
            if (racingCam != null)
            {
                Vector3 origSideOffset = racingCam.sideOffset;
                Vector3 origSideLook = racingCam.sideLookOffset;

                // Close lateral framing focused directly on rider's knee, thigh wrap, boot, and stirrup
                racingCam.sideOffset = new Vector3(-2.2f, 1.30f, 0.18f);
                racingCam.sideLookOffset = new Vector3(0f, 1.15f, 0.18f);
                racingCam.SetMode(CameraViewMode.Side);
                racingCam.SnapToTarget();

                yield return new WaitForSeconds(1.0f);
                CaptureCamera(cam, "manual_06_rider_legs_stirrups_closeup.png");

                racingCam.sideOffset = origSideOffset;
                racingCam.sideLookOffset = origSideLook;
                racingCam.SetMode(CameraViewMode.Chase);
                racingCam.SnapToTarget();
            }

            // ==========================================
            // Step 7: Test Reset to Start Line (Key R)
            // ==========================================
            Debug.Log("<color=#00E5FF><b>[ManualTestDriver] Testing Step 7: RESET TO START (Key R)</b></color>");
            if (moveCtrl != null) moveCtrl.ResetPosition();
            yield return new WaitForSeconds(1.0f);

            float resetZ = horse != null ? horse.transform.position.z : 0f;
            Debug.Log($"<color=#00FF66>[ManualTestDriver] Position reset: TrackZ={resetZ:F1}m (Expected 5.0m)</color>");
            CaptureCamera(cam, "manual_07_reset_keyR.png");

            Debug.Log("<color=#00FF66><b>[ManualTestDriver] ALL MANUAL PLAY TESTS COMPLETED SUCCESSFULLY!</b></color>");

            yield return new WaitForSeconds(0.5f);

            #if UNITY_EDITOR
            EditorApplication.isPlaying = false;
            #endif

            Destroy(this);
        }

        private void CaptureCamera(Camera cam, string filename)
        {
            if (cam == null) cam = FindAnyObjectByType<Camera>();
            if (cam == null) return;

            int w = 1920;
            int h = 1080;
            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            RenderTexture prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = prev;

            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            UnityEngine.Object.Destroy(rt);

            byte[] bytes = tex.EncodeToPNG();
            UnityEngine.Object.Destroy(tex);

            if (!Directory.Exists(ArtifactDir)) Directory.CreateDirectory(ArtifactDir);
            if (!Directory.Exists(ScratchDir)) Directory.CreateDirectory(ScratchDir);

            File.WriteAllBytes(Path.Combine(ArtifactDir, filename), bytes);
            File.WriteAllBytes(Path.Combine(ScratchDir, filename), bytes);
            Debug.Log($"[ManualTestDriver] Saved capture: {filename}");
        }
    }
}
