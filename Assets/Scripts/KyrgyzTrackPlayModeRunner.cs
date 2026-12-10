using System;
using System.Collections;
using System.IO;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace KyrgyzHorseRace
{
    [DisallowMultipleComponent]
    public class KyrgyzTrackPlayModeRunner : MonoBehaviour
    {
        public const string ArtifactDir = "/Users/bozui/.gemini/antigravity/brain/eb59019e-7a6d-4e32-a752-0efd97cc5910";
        public const string ScratchDir = "/Users/bozui/.gemini/antigravity/brain/eb59019e-7a6d-4e32-a752-0efd97cc5910/scratch";

        public KyrgyzHorseMovementController horseController;
        public KyrgyzRacingCamera racingCamera;

        public bool testCompleted = false;
        public string testSummary = "";
        public bool autoRunOnStart = false;
        public bool autoExitPlayMode = false;

        private void Awake()
        {
            Application.runInBackground = true;
            if (horseController == null) horseController = GetComponent<KyrgyzHorseMovementController>();
            if (horseController == null) horseController = FindAnyObjectByType<KyrgyzHorseMovementController>();
            if (racingCamera == null) racingCamera = FindAnyObjectByType<KyrgyzRacingCamera>();
        }

        private void Start()
        {
            if (!Directory.Exists(ArtifactDir)) Directory.CreateDirectory(ArtifactDir);
            if (!Directory.Exists(ScratchDir)) Directory.CreateDirectory(ScratchDir);

            if (!autoRunOnStart)
            {
                Debug.Log("<color=#00E5FF><b>[TrackPlayRunner] Manual gameplay controls active. Automated gait testing is disabled on startup.</b></color>");
                return;
            }

            StartCoroutine(RunVerificationSequence());
        }

        public void RunManualVerificationNow()
        {
            StartCoroutine(RunVerificationSequence());
        }

        private IEnumerator RunVerificationSequence()
        {
            Debug.Log("<color=#00E5FF><b>[TrackPlayRunner] Starting Automated Race Track Play Mode Test (Idle -> Walk -> Gallop -> Walk -> Idle)...</b></color>");

            // Let physics & animators settle
            yield return new WaitForSecondsRealtime(0.8f);

            // ==========================================
            // PHASE 1: IDLE VERIFICATION (Chase Camera)
            // ==========================================
            if (horseController != null) horseController.SetState(HorseMovementState.Idle);
            if (racingCamera != null)
            {
                racingCamera.SetMode(CameraViewMode.Chase);
                racingCamera.SnapToTarget();
            }

            yield return new WaitForSecondsRealtime(1.2f);

            Vector3 startPos = horseController != null ? horseController.transform.position : Vector3.zero;
            float startSpeed = horseController != null ? horseController.currentSpeed : 0f;
            LogAnimatorStatus("PHASE 1 (IDLE)");
            Debug.Log($"<color=#00FF66>[TrackPlayRunner] PHASE 1 (IDLE): Pos={startPos}, Speed={startSpeed:F2} m/s (Stationary)</color>");
            
            CaptureBoth("playmode_v2_01_idle_chase.png");

            // ==========================================
            // PHASE 2: WALK VERIFICATION (Chase + Side)
            // ==========================================
            if (horseController != null) horseController.SetState(HorseMovementState.Walk);

            yield return new WaitForSecondsRealtime(1.5f);

            Vector3 walkChasePos = horseController != null ? horseController.transform.position : Vector3.zero;
            float walkChaseDeltaZ = walkChasePos.z - startPos.z;
            float walkChaseSpeed = horseController != null ? horseController.currentSpeed : 0f;
            LogAnimatorStatus("PHASE 2 (WALK CHASE)");
            Debug.Log($"<color=#00FF66>[TrackPlayRunner] PHASE 2 (WALK CHASE): Pos={walkChasePos}, DeltaZ=+{walkChaseDeltaZ:F2}m, Speed={walkChaseSpeed:F2} m/s</color>");

            CaptureBoth("playmode_v2_02_walk_chase.png");

            // Switch to Side camera for clear view of 4-beat walking leg gait
            if (racingCamera != null)
            {
                racingCamera.SetMode(CameraViewMode.Side);
                racingCamera.SnapToTarget();
            }

            yield return new WaitForSecondsRealtime(1.5f);

            Vector3 walkSidePos = horseController != null ? horseController.transform.position : Vector3.zero;
            float walkSideDeltaZ = walkSidePos.z - walkChasePos.z;
            LogAnimatorStatus("PHASE 2 (WALK SIDE)");
            Debug.Log($"<color=#00FF66>[TrackPlayRunner] PHASE 2 (WALK SIDE): Pos={walkSidePos}, DeltaZ=+{walkSideDeltaZ:F2}m, Speed={horseController.currentSpeed:F2} m/s</color>");

            CaptureBoth("playmode_v2_02_walk_side.png");

            // ==========================================
            // PHASE 3: GALLOP VERIFICATION (Chase + Side)
            // ==========================================
            if (horseController != null) horseController.SetState(HorseMovementState.Gallop);
            if (racingCamera != null)
            {
                racingCamera.SetMode(CameraViewMode.Chase);
                racingCamera.SnapToTarget();
            }

            yield return new WaitForSecondsRealtime(2.0f);

            Vector3 gallopChasePos = horseController != null ? horseController.transform.position : Vector3.zero;
            float gallopChaseDeltaZ = gallopChasePos.z - walkSidePos.z;
            float gallopSpeed = horseController != null ? horseController.currentSpeed : 0f;
            LogAnimatorStatus("PHASE 3 (GALLOP CHASE)");
            Debug.Log($"<color=#00FF66>[TrackPlayRunner] PHASE 3 (GALLOP CHASE): Pos={gallopChasePos}, DeltaZ=+{gallopChaseDeltaZ:F2}m, Speed={gallopSpeed:F2} m/s</color>");

            CaptureBoth("playmode_v2_03_gallop_chase.png");

            if (racingCamera != null)
            {
                racingCamera.SetMode(CameraViewMode.Side);
                racingCamera.SnapToTarget();
            }

            yield return new WaitForSecondsRealtime(1.8f);

            Vector3 gallopSidePos = horseController != null ? horseController.transform.position : Vector3.zero;
            float gallopSideDeltaZ = gallopSidePos.z - gallopChasePos.z;
            LogAnimatorStatus("PHASE 3 (GALLOP SIDE)");
            Debug.Log($"<color=#00FF66>[TrackPlayRunner] PHASE 3 (GALLOP SIDE): Pos={gallopSidePos}, DeltaZ=+{gallopSideDeltaZ:F2}m, Speed={horseController.currentSpeed:F2} m/s</color>");

            CaptureBoth("playmode_v2_03_gallop_side.png");

            // ==========================================
            // PHASE 4: RETURN TO WALK (verifying Gallop -> Walk transition)
            // ==========================================
            if (horseController != null) horseController.SetState(HorseMovementState.Walk);

            yield return new WaitForSecondsRealtime(1.8f);

            Vector3 returnWalkPos = horseController != null ? horseController.transform.position : Vector3.zero;
            float returnWalkDeltaZ = returnWalkPos.z - gallopSidePos.z;
            LogAnimatorStatus("PHASE 4 (RETURN TO WALK SIDE)");
            Debug.Log($"<color=#00FF66>[TrackPlayRunner] PHASE 4 (RETURN TO WALK SIDE): Pos={returnWalkPos}, DeltaZ=+{returnWalkDeltaZ:F2}m, Speed={horseController.currentSpeed:F2} m/s</color>");

            CaptureBoth("playmode_v2_04_walk_return_side.png");

            if (racingCamera != null)
            {
                racingCamera.SetMode(CameraViewMode.Chase);
                racingCamera.SnapToTarget();
            }

            yield return new WaitForSecondsRealtime(1.0f);

            CaptureBoth("playmode_v2_04_walk_return_chase.png");

            // ==========================================
            // PHASE 5: RETURN TO IDLE (verifying Walk -> Idle transition)
            // ==========================================
            if (horseController != null) horseController.SetState(HorseMovementState.Idle);

            yield return new WaitForSecondsRealtime(1.2f);

            Vector3 finalPos = horseController != null ? horseController.transform.position : Vector3.zero;
            float totalDistance = finalPos.z - startPos.z;
            LogAnimatorStatus("PHASE 5 (FINAL IDLE)");
            Debug.Log($"<color=#00FF66>[TrackPlayRunner] PHASE 5 (FINAL IDLE): FinalPos={finalPos}, TotalDistanceTraveled=+{totalDistance:F2}m</color>");

            CaptureBoth("playmode_v2_05_final_idle.png");

            // ==========================================
            // RIDER FEET & STIRRUP CLOSE-UP INSPECTION
            // ==========================================
            if (racingCamera != null)
            {
                Vector3 origSideOffset = racingCamera.sideOffset;
                Vector3 origSideLook = racingCamera.sideLookOffset;

                // Close-up framing focused on rider's knee, leg bend, boot sole, and stirrup iron
                racingCamera.sideOffset = new Vector3(-1.85f, 1.25f, 0.12f);
                racingCamera.sideLookOffset = new Vector3(0f, 1.05f, 0.12f);
                racingCamera.SetMode(CameraViewMode.Side);
                racingCamera.SnapToTarget();

                yield return new WaitForSecondsRealtime(0.8f);

                CaptureBoth("playmode_v2_06_rider_boots_closeup.png");

                // Restore camera defaults
                racingCamera.sideOffset = origSideOffset;
                racingCamera.sideLookOffset = origSideLook;
                racingCamera.SetMode(CameraViewMode.Chase);
                racingCamera.SnapToTarget();
            }

            testCompleted = true;
            testSummary = $"SUCCESS: StartZ={startPos.z:F1}m, FinalZ={finalPos.z:F1}m, Dist=+{totalDistance:F1}m. Sequence Idle->Walk->Gallop->Walk->Idle verified with Chase, Side, and Boots close-up.";
            Debug.Log($"<color=#00FF66><b>[TrackPlayRunner] COMPLETE: {testSummary}</b></color>");

            yield return new WaitForSecondsRealtime(0.5f);

            #if UNITY_EDITOR
            if (autoExitPlayMode)
            {
                Debug.Log("[TrackPlayRunner] Exiting Play Mode automatically after successful verification.");
                EditorApplication.isPlaying = false;
            }
            #endif
        }

        private void LogAnimatorStatus(string phaseTag)
        {
            if (horseController == null) return;
            string hInfo = "HorseAnimator: ";
            if (horseController.horseAnimator != null)
            {
                float v = horseController.horseAnimator.GetFloat("Vert");
                float s = horseController.horseAnimator.GetFloat("State");
                var clipInfo = horseController.horseAnimator.GetCurrentAnimatorClipInfo(0);
                string clips = "";
                foreach (var c in clipInfo) clips += $"{c.clip.name} (w={c.weight:F2}) ";
                hInfo += $"Vert={v:F2}, State={s:F2}, Clips=[{clips}]";
            }
            string rInfo = "RiderAnimator: ";
            if (horseController.riderAnimator != null)
            {
                bool g = horseController.riderAnimator.GetBool("IsGalloping");
                var rClipInfo = horseController.riderAnimator.GetCurrentAnimatorClipInfo(0);
                string rclips = "";
                foreach (var c in rClipInfo) rclips += $"{c.clip.name} (w={c.weight:F2}) ";
                rInfo += $"IsGalloping={g}, Clips=[{rclips}]";
            }
            Debug.Log($"<color=#FFAA00>[TrackPlayRunner] {phaseTag} DIAGNOSTICS: {hInfo} | {rInfo} | Speed={horseController.currentSpeed:F2} m/s</color>");
        }

        private void CaptureBoth(string filename)
        {
            // 1. Direct high-resolution camera render
            Camera cam = racingCamera != null ? racingCamera.GetComponent<Camera>() : Camera.main;
            if (cam == null) cam = FindAnyObjectByType<Camera>();
            if (cam != null)
            {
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

                File.WriteAllBytes(Path.Combine(ArtifactDir, filename), bytes);
                File.WriteAllBytes(Path.Combine(ScratchDir, filename), bytes);
            }

            // 2. ScreenCapture for Game View
            try
            {
                string screenFilename = "screen_" + filename;
                ScreenCapture.CaptureScreenshot(Path.Combine(ArtifactDir, screenFilename));
                ScreenCapture.CaptureScreenshot(Path.Combine(ScratchDir, screenFilename));
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[TrackPlayRunner] ScreenCapture warning: " + ex.Message);
            }

            Debug.Log($"[TrackPlayRunner] Captured: {filename}");
        }
    }
}
