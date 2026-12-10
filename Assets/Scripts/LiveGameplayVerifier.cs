using System.Collections;
using System.IO;
using UnityEngine;

namespace KyrgyzHorseRace
{
    /// <summary>
    /// Executes a live autonomous playmode test of the horse race:
    /// countdown, full gallop sprint down the track with rider, speed/HUD tracking,
    /// finish line victory, and captures live gameplay screenshots.
    /// </summary>
    public class LiveGameplayVerifier : MonoBehaviour
    {
        private const string ArtifactDir = "/Users/bozui/.gemini/antigravity/brain/e7375dc7-05ee-467b-ad44-e6853d0d9efb";

        private HorseRaceManager raceManager;
        private HorseController horse;

        private void Start()
        {
            Application.runInBackground = true;
            Time.timeScale = 1.0f;

            raceManager = FindFirstObjectByType<HorseRaceManager>();
            horse = FindFirstObjectByType<HorseController>();

            if (horse != null)
            {
                horse.autoThrottle = true;
            }

            if (!Directory.Exists(ArtifactDir)) Directory.CreateDirectory(ArtifactDir);

            StartCoroutine(RunVerificationRoutine());
        }

        private IEnumerator RunVerificationRoutine()
        {
            Debug.Log("[LiveVerifier] Starting autonomous gameplay verification with Rider...");

            // 1. Capture during Countdown (Start Line & Rider)
            yield return new WaitForSecondsRealtime(0.8f);
            yield return new WaitForEndOfFrame();
            string path1 = Path.Combine(ArtifactDir, "rider_gameplay_live_start_countdown.png");
            ScreenCapture.CaptureScreenshot(path1);
            ScreenCapture.CaptureScreenshot(Path.Combine(ArtifactDir, "horse_gameplay_live_start_countdown.png"));
            Debug.Log($"[LiveVerifier] 1/4 Captured: {path1}");

            // 2. Wait until Race starts
            while (raceManager != null && raceManager.State == RaceState.Countdown)
            {
                yield return null;
            }

            // 3. Accelerating into full gallop sprint (Z ~ 30-40m)
            yield return new WaitForSecondsRealtime(2.0f);
            yield return new WaitForEndOfFrame();
            string path2 = Path.Combine(ArtifactDir, "rider_gameplay_live_gallop_action.png");
            ScreenCapture.CaptureScreenshot(path2);
            ScreenCapture.CaptureScreenshot(Path.Combine(ArtifactDir, "horse_gameplay_live_gallop_action.png"));
            Debug.Log($"[LiveVerifier] 2/4 Captured: {path2}");

            // 4. Mid-Curve high speed sprint (Z ~ 70-85m)
            yield return new WaitForSecondsRealtime(2.2f);
            yield return new WaitForEndOfFrame();
            string path3 = Path.Combine(ArtifactDir, "rider_gameplay_live_midcurve_speed.png");
            ScreenCapture.CaptureScreenshot(path3);
            ScreenCapture.CaptureScreenshot(Path.Combine(ArtifactDir, "horse_gameplay_live_midcurve_speed.png"));
            Debug.Log($"[LiveVerifier] 3/4 Captured: {path3}");

            // 5. Crossing the Finish Line ("Мара" at Z = 120m)
            while (raceManager != null && raceManager.State != RaceState.Finished)
            {
                yield return null;
            }

            yield return new WaitForSecondsRealtime(0.6f);
            yield return new WaitForEndOfFrame();
            string path4 = Path.Combine(ArtifactDir, "rider_gameplay_live_finish_victory.png");
            ScreenCapture.CaptureScreenshot(path4);
            ScreenCapture.CaptureScreenshot(Path.Combine(ArtifactDir, "horse_gameplay_live_finish_victory.png"));
            Debug.Log($"[LiveVerifier] 4/4 Captured: {path4}");

            yield return new WaitForSecondsRealtime(1.0f);
            Debug.Log("[LiveVerifier] Autonomous gameplay verification with Rider finished successfully! Exiting PlayMode.");

#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }
    }
}
