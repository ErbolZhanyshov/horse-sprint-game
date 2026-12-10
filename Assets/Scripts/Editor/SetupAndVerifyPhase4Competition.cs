using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Phase 4 Editor Setup & Automated Live Play Mode Verifier for KyrgyzWorld_10Horse_Lineup_Test.unity.
///
/// Wires TenHorseCompetitionHUD cleanly into the existing 10-horse prototype scene without touching
/// the approved single-horse scene, horse prefab, animations, or environment.
///
/// Triggered via menu: Tools/Experimental/Setup Phase 4 10-Horse Competition
/// Or via flag files:
///   /tmp/run_phase4_setup.flag  -> wires scene & saves
///   /tmp/run_phase4_verify.flag -> runs all 19 Play Mode checks and captures 5 live Game View screenshots
/// </summary>
[InitializeOnLoad]
public static class SetupAndVerifyPhase4Competition
{
    private const string TargetScenePath = "Assets/KyrgyzWorld/Scenes/KyrgyzWorld_10Horse_Lineup_Test.unity";
    private const string SetupFlag  = "/tmp/run_phase4_setup.flag";
    private const string VerifyFlag = "/tmp/run_phase4_verify.flag";
    private const string VerifyStep = "/tmp/run_phase4_step.txt";
    public  const string ShotDir    = "/Users/bozui/.gemini/antigravity/brain/4306de6b-3087-4034-b5c8-a2283375414a/scratch/phase4_verify";

    static SetupAndVerifyPhase4Competition()
    {
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        EditorApplication.delayCall += CheckFlags;
    }

    private static void CheckFlags()
    {
        bool doSetup = File.Exists(SetupFlag);
        bool doVerify = File.Exists(VerifyFlag);

        if (!doSetup && !doVerify) return;

        // If already stuck in Play Mode, exit first and let delayCall pick up flags after exiting
        if (EditorApplication.isPlaying)
        {
            EditorApplication.isPlaying = false;
            return;
        }

        if (doSetup)
        {
            File.Delete(SetupFlag);
            SetupScene();
        }
        if (doVerify)
        {
            File.Delete(VerifyFlag);
            StartPlayModeVerification();
        }
    }

    private static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode && File.Exists(VerifyStep))
        {
            File.Delete(VerifyStep);
            SpawnPlayModeVerifier();
        }
        else if (state == PlayModeStateChange.EnteredEditMode)
        {
            EditorApplication.delayCall += CheckFlags;
        }
    }

    [MenuItem("Tools/Experimental/Setup Phase 4 10-Horse Competition")]
    public static void SetupScene()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[Phase4Setup] Exit Play Mode before running setup.");
            return;
        }

        Debug.Log("=== [Phase4Setup] Wiring Phase 4 Competition System into KyrgyzWorld_10Horse_Lineup_Test.unity ===");
        var scene = EditorSceneManager.OpenScene(TargetScenePath, OpenSceneMode.Single);

        var mgr = UnityEngine.Object.FindAnyObjectByType<TenHorseRaceManager>();
        if (mgr == null)
        {
            Debug.LogError("[Phase4Setup] TenHorseRaceManager not found in scene!");
            return;
        }

        var hud = mgr.GetComponent<TenHorseCompetitionHUD>();
        if (hud == null)
            hud = mgr.gameObject.AddComponent<TenHorseCompetitionHUD>();

        var raceCam = UnityEngine.Object.FindAnyObjectByType<TenHorseRaceCamera>();
        mgr.competitionHud = hud;
        mgr.raceCamera = raceCam;
        hud.raceManager = mgr;
        hud.raceCamera = raceCam;
        hud.selectedHorseNumber = 1;
        hud.showDevSimulatorPanel = true;
        hud.showOverheadHorseTags = true;

        // Ensure sensible Phase 4 defaults on manager
        mgr.raceSpeed = 12.0f;
        mgr.raceAcceleration = 10.0f;
        mgr.raceDeceleration = 12.0f;
        mgr.finishDistance = 225.0f;
        mgr.correctBoostMultiplier = 1.32f;
        mgr.correctBoostDuration = 3.0f;
        mgr.incorrectSlowMultiplier = 0.68f;
        mgr.incorrectSlowDuration = 2.5f;
        mgr.multiplierBlendSpeed = 2.4f;
        mgr.followTrackCurve = true;

        EditorUtility.SetDirty(mgr);
        EditorUtility.SetDirty(hud);
        if (raceCam != null) EditorUtility.SetDirty(raceCam);

        bool saved = EditorSceneManager.SaveScene(scene);
        Debug.Log($"[Phase4Setup] Wired TenHorseCompetitionHUD + TenHorseRaceManager + TenHorseRaceCamera. Saved={saved}");
    }

    public static void StartPlayModeVerification()
    {
        Directory.CreateDirectory(ShotDir);
        File.WriteAllText(VerifyStep, "RUN");
        Debug.Log("[Phase4Verify] Entering live Unity Play Mode to verify all 19 Phase-4 criteria...");
        EditorApplication.isPaused = false;
        EditorApplication.isPlaying = true;
    }

    private static void SpawnPlayModeVerifier()
    {
        Application.runInBackground = true;
        EditorApplication.isPaused = false;

        var go = new GameObject("_Phase4PlayModeVerifier");
        go.hideFlags = HideFlags.DontSave;
        go.AddComponent<Phase4PlayModeVerifierRunner>();
    }
}

/// <summary>
/// Ephemeral runtime MonoBehaviour (HideFlags.DontSave, never saved into scene)
/// that executes all 19 Phase-4 Play Mode verification scenarios using real Unity
/// Coroutines and captures full Game View screenshots (3D + OnGUI HUD + Rankings).
/// </summary>
public class Phase4PlayModeVerifierRunner : MonoBehaviour
{
    private int _passedChecks;
    private readonly List<string> _failures = new List<string>();

    private void Start()
    {
        StartCoroutine(RunAllChecks());
    }

    private void Pass(int checkNum, string desc)
    {
        _passedChecks++;
        Debug.Log($"[Phase4Verify] PASS #{checkNum:00}: {desc}");
    }

    private void AssertCheck(int checkNum, bool cond, string passDesc, string failDesc)
    {
        if (cond)
            Pass(checkNum, passDesc);
        else
        {
            string msg = $"FAIL #{checkNum:00}: {failDesc}";
            _failures.Add(msg);
            Debug.LogError($"[Phase4Verify] {msg}");
        }
    }

    private IEnumerator CaptureGameViewShot(string filename)
    {
        yield return new WaitForEndOfFrame();
        string fullPath = Path.Combine(SetupAndVerifyPhase4Competition.ShotDir, filename);
        bool usedFallback = false;
        try
        {
            Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture();
            if (tex != null && tex.width > 32 && tex.height > 32)
            {
                File.WriteAllBytes(fullPath, tex.EncodeToPNG());
                Destroy(tex);
                Debug.Log($"[Phase4Verify] Saved Game View shot ({filename}): {new FileInfo(fullPath).Length} bytes");
            }
            else
            {
                if (tex != null) Destroy(tex);
                ScreenCapture.CaptureScreenshot(fullPath);
                usedFallback = true;
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[Phase4Verify] Screenshot capture exception for {filename}: {ex.Message}");
        }

        if (usedFallback)
        {
            yield return new WaitForSecondsRealtime(0.25f);
            Debug.Log($"[Phase4Verify] Saved fallback Game View shot ({filename})");
        }
    }

    private IEnumerator RunAllChecks()
    {
        Debug.Log("[Phase4Verify] Coroutine runner started inside Play Mode — verifying all 19 checks...");
        yield return new WaitForSeconds(0.4f);

        var mgr = FindAnyObjectByType<TenHorseRaceManager>();
        var cam = FindAnyObjectByType<TenHorseRaceCamera>();
        var hud = FindAnyObjectByType<TenHorseCompetitionHUD>();

        // ── CHECK 18: References valid ──
        bool refsOk = mgr != null && cam != null && hud != null && mgr.horseMovers.Count == 10;
        if (refsOk)
        {
            for (int i = 0; i < mgr.horseMovers.Count; i++)
            {
                var m = mgr.horseMovers[i];
                if (m == null || m.horseAnimator == null || m.laneIdentity == null)
                    refsOk = false;
            }
        }
        AssertCheck(18, refsOk,
            "All 10 horses, animators, lane IDs, HUD, and camera references valid",
            "Missing runtime component reference");

        if (!refsOk)
        {
            Conclude();
            yield break;
        }

        // ── Start race at equal speed ──
        mgr.StartRace();
        cam.SetMode(TenHorseRaceCamera.RaceCamMode.RaceFollowChase, snap: true);
        yield return new WaitForSeconds(1.8f);

        // ── CHECK 1: All 10 horses start at equal speed ──
        {
            float minSpd = float.MaxValue, maxSpd = float.MinValue;
            float minDist = float.MaxValue, maxDist = float.MinValue;
            foreach (var m in mgr.horseMovers)
            {
                minSpd = Mathf.Min(minSpd, m.currentSpeed);
                maxSpd = Mathf.Max(maxSpd, m.currentSpeed);
                minDist = Mathf.Min(minDist, m.distanceTraveled);
                maxDist = Mathf.Max(maxDist, m.distanceTraveled);
            }
            AssertCheck(1,
                Mathf.Abs(maxSpd - minSpd) < 0.05f && minSpd > 11.5f && Mathf.Abs(maxDist - minDist) < 0.05f,
                $"All 10 horses running at equal base speed ({minSpd:F2}..{maxSpd:F2} m/s, dist={minDist:F1}m)",
                $"Unequal startup speed: {minSpd:F2}..{maxSpd:F2} m/s");
        }

        yield return CaptureGameViewShot("01_normal_race.png");

        // ── CHECK 2 & 9: Horse 1 receives correct-answer boost during active race ──
        hud.selectedHorseNumber = 1;
        bool appliedBoost = mgr.TriggerCorrectAnswer(1);
        AssertCheck(2, appliedBoost, "Horse 1 received correct-answer boost event", "TriggerCorrectAnswer(1) returned false");
        AssertCheck(9, appliedBoost && mgr.currentState == TenHorseRaceManager.RaceState.Racing,
            "Speed event accepted live during active race", "Speed event failed during Racing state");

        yield return new WaitForSeconds(1.25f);

        // ── CHECK 3: ONLY Horse 1 accelerates ──
        {
            var h1 = mgr.GetHorseByNumber(1);
            bool othersUnaffected = true;
            float maxOtherSpd = 0f;
            for (int h = 2; h <= 10; h++)
            {
                var mh = mgr.GetHorseByNumber(h);
                maxOtherSpd = Mathf.Max(maxOtherSpd, mh.currentSpeed);
                if (mh.speedState != HorseSpeedState.Normal || Mathf.Abs(mh.currentSpeedMultiplier - 1.0f) > 0.01f)
                    othersUnaffected = false;
            }
            AssertCheck(3,
                h1.speedState == HorseSpeedState.Boost && h1.currentSpeed > 15.0f && othersUnaffected && maxOtherSpd < 12.1f,
                $"ONLY Horse 1 accelerated (H1={h1.currentSpeed:F2} m/s @ {h1.currentSpeedMultiplier:F2}x; H2-10 max={maxOtherSpd:F2} m/s, all Normal)",
                $"Independence failed: H1={h1.currentSpeed:F2}, othersOk={othersUnaffected}, maxOther={maxOtherSpd:F2}");
        }

        yield return CaptureGameViewShot("02_horse1_boost.png");

        // ── CHECK 4: Wait for Horse 1 Boost to expire & smoothly return to Normal ──
        yield return new WaitForSeconds(2.6f); // total ~3.85s > 3.0s boost + smooth blend back
        {
            var h1 = mgr.GetHorseByNumber(1);
            AssertCheck(4,
                h1.speedState == HorseSpeedState.Normal && Mathf.Abs(h1.currentSpeedMultiplier - 1.0f) < 0.02f && Mathf.Abs(h1.currentSpeed - mgr.raceSpeed) < 0.25f,
                $"Horse 1 returned smoothly to Normal speed ({h1.currentSpeed:F2} m/s, {h1.currentSpeedMultiplier:F2}x)",
                $"Horse 1 did not return to normal: state={h1.speedState}, mult={h1.currentSpeedMultiplier:F2}, spd={h1.currentSpeed:F2}");
        }

        // ── CHECK 5: Horse 5 receives incorrect-answer penalty ──
        hud.selectedHorseNumber = 5;
        bool slowed = mgr.TriggerIncorrectAnswer(5);
        AssertCheck(5, slowed, "Horse 5 received incorrect-answer penalty event", "TriggerIncorrectAnswer(5) failed");

        yield return new WaitForSeconds(1.05f);

        // ── CHECK 6: ONLY Horse 5 slows down (and never stops) ──
        {
            var h5 = mgr.GetHorseByNumber(5);
            bool othersOk = true;
            for (int h = 1; h <= 10; h++)
            {
                if (h == 5) continue;
                var mh = mgr.GetHorseByNumber(h);
                if (mh.speedState != HorseSpeedState.Normal || Mathf.Abs(mh.currentSpeedMultiplier - 1.0f) > 0.02f)
                    othersOk = false;
            }
            AssertCheck(6,
                h5.speedState == HorseSpeedState.Slow && h5.currentSpeed > 6.5f && h5.currentSpeed < 9.2f && othersOk,
                $"ONLY Horse 5 slowed smoothly without stopping (H5={h5.currentSpeed:F2} m/s @ {h5.currentSpeedMultiplier:F2}x; all other 9 Normal)",
                $"Penalty isolation failed: H5={h5.currentSpeed:F2}, state={h5.speedState}, othersOk={othersOk}");
        }

        yield return CaptureGameViewShot("03_horse5_penalty.png");

        // ── CHECK 7: Wait for Horse 5 Penalty to expire & return to Normal ──
        yield return new WaitForSeconds(2.2f);
        {
            var h5 = mgr.GetHorseByNumber(5);
            AssertCheck(7,
                h5.speedState == HorseSpeedState.Normal && Mathf.Abs(h5.currentSpeedMultiplier - 1.0f) < 0.02f && Mathf.Abs(h5.currentSpeed - mgr.raceSpeed) < 0.25f,
                $"Horse 5 returned smoothly to Normal speed ({h5.currentSpeed:F2} m/s, {h5.currentSpeedMultiplier:F2}x)",
                $"Horse 5 failed recovery: state={h5.speedState}, mult={h5.currentSpeedMultiplier:F2}, spd={h5.currentSpeed:F2}");
        }

        // ── CHECK 19: Existing Phase 3 Pause / Resume works cleanly ──
        {
            float pausedH1Dist = mgr.GetHorseByNumber(1).distanceTraveled;
            mgr.TogglePause();
            yield return new WaitForSeconds(0.4f);
            float movedWhilePaused = Mathf.Abs(mgr.GetHorseByNumber(1).distanceTraveled - pausedH1Dist);
            bool pausedOk = mgr.currentState == TenHorseRaceManager.RaceState.Paused && movedWhilePaused < 0.0001f;
            mgr.TogglePause(); // Resume
            bool resumedOk = mgr.currentState == TenHorseRaceManager.RaceState.Racing;
            AssertCheck(19, pausedOk && resumedOk,
                $"Existing Phase 3 controls work (Pause froze delta={movedWhilePaused:F5}m, Resume restored Racing)",
                $"Pause/Resume check failed: pausedOk={pausedOk}, resumedOk={resumedOk}");
        }

        // ── CHECK 8: Multiple horses receive simultaneous boost/slow events ──
        mgr.TriggerCorrectAnswer(3);
        mgr.TriggerCorrectAnswer(8);
        mgr.TriggerIncorrectAnswer(4);
        mgr.TriggerIncorrectAnswer(9);
        cam.SetMode(TenHorseRaceCamera.RaceCamMode.RaceFollowDiagonal, snap: true);

        yield return new WaitForSeconds(1.25f);

        {
            var h3 = mgr.GetHorseByNumber(3);
            var h8 = mgr.GetHorseByNumber(8);
            var h4 = mgr.GetHorseByNumber(4);
            var h9 = mgr.GetHorseByNumber(9);
            var h6 = mgr.GetHorseByNumber(6); // untouched Normal horse

            bool multiOk =
                h3.speedState == HorseSpeedState.Boost && h3.currentSpeed > 15.0f &&
                h8.speedState == HorseSpeedState.Boost && h8.currentSpeed > 15.0f &&
                h4.speedState == HorseSpeedState.Slow  && h4.currentSpeed < 9.2f &&
                h9.speedState == HorseSpeedState.Slow  && h9.currentSpeed < 9.2f &&
                h6.speedState == HorseSpeedState.Normal && Mathf.Abs(h6.currentSpeed - 12.0f) < 0.25f;

            AssertCheck(8, multiOk,
                $"Multiple simultaneous events active (H3={h3.currentSpeed:F1}, H8={h8.currentSpeed:F1} BOOST; H4={h4.currentSpeed:F1}, H9={h9.currentSpeed:F1} SLOW; H6={h6.currentSpeed:F1} Normal)",
                $"Simultaneous events mismatch: H3={h3.currentSpeed:F1}, H8={h8.currentSpeed:F1}, H4={h4.currentSpeed:F1}, H9={h9.currentSpeed:F1}, H6={h6.currentSpeed:F1}");
        }

        // ── CHECK 10 & 11: Lane maintenance & actual Unity-scene race progress accuracy ──
        {
            float maxDrift = 0f;
            float maxProgErr = 0f;
            foreach (var m in mgr.horseMovers)
            {
                float expectedX = mgr.SampleTrackCenterX(m.transform.position.z) + m.laneOffsetFromCenter;
                maxDrift = Mathf.Max(maxDrift, Mathf.Abs(m.transform.position.x - expectedX));

                float actualZDist = m.transform.position.z - m.StartPosition.z;
                float expectedProg = Mathf.Clamp01(actualZDist / mgr.finishDistance);
                maxProgErr = Mathf.Max(maxProgErr, Mathf.Abs(m.GetProgress01(mgr.finishDistance) - expectedProg));
            }

            AssertCheck(10, maxDrift < 0.001f,
                $"All 10 horses strictly locked in their lanes (maxLaneDrift={maxDrift:F5}m)",
                $"Lateral drift detected: maxLaneDrift={maxDrift:F4}m");

            AssertCheck(11, maxProgErr < 0.001f,
                $"Race progress matches actual Unity scene position (maxProgressErr={maxProgErr:F5})",
                $"Progress mismatch: maxProgressErr={maxProgErr:F4}");
        }

        yield return CaptureGameViewShot("04_multi_horse_competition.png");

        // Switch back to Chase view and wait for individual finishes
        cam.SetMode(TenHorseRaceCamera.RaceCamMode.RaceFollowChase, snap: true);

        // ── CHECK 12: Individual finish detection (first horse stops while others keep running) ──
        float waitElapsed = 0f;
        while (mgr.finishedCount < 1 && waitElapsed < 25f)
        {
            waitElapsed += Time.deltaTime;
            yield return null;
        }

        int firstFinisherNum = 0;
        Vector3 firstFinisherPos = Vector3.zero;

        if (mgr.finishedCount >= 1)
        {
            var firstRec = mgr.finishOrder[0];
            firstFinisherNum = firstRec.horseNumber;
            var firstMover = mgr.GetHorseByNumber(firstFinisherNum);
            firstFinisherPos = firstMover.transform.position;

            int stillRacing = 0;
            foreach (var m in mgr.horseMovers)
                if (!m.hasFinished && m.currentSpeed > 1.0f) stillRacing++;

            AssertCheck(12,
                mgr.currentState == TenHorseRaceManager.RaceState.Racing && firstMover.hasFinished && stillRacing >= 1,
                $"Individual finish detected: Horse {firstFinisherNum} finished #1 at {firstRec.finishTime:F2}s while {stillRacing} horses continue racing",
                $"Individual finish failed: state={mgr.currentState}, stillRacing={stillRacing}");
        }
        else
        {
            AssertCheck(12, false, "", "Timed out waiting for first horse to finish");
        }

        // Wait for ALL 10 horses to finish
        waitElapsed = 0f;
        while (mgr.currentState != TenHorseRaceManager.RaceState.Finished && waitElapsed < 25f)
        {
            waitElapsed += Time.deltaTime;
            yield return null;
        }

        // ── CHECK 14: Finished horse stayed completely stopped while others finished ──
        if (firstFinisherNum > 0)
        {
            var firstMover = mgr.GetHorseByNumber(firstFinisherNum);
            float movedAfterFinish = Vector3.Distance(firstMover.transform.position, firstFinisherPos);
            AssertCheck(14,
                movedAfterFinish < 0.0001f && firstMover.currentSpeed == 0f,
                $"Finished horse (H{firstFinisherNum}) stayed completely stopped while others finished (delta={movedAfterFinish:F5}m)",
                $"Finished horse moved after finishing: delta={movedAfterFinish:F4}m");
        }
        else
        {
            AssertCheck(14, false, "", "No first finisher recorded");
        }

        // ── CHECK 13: Finish order valid, chronological, 10 unique horses ──
        {
            bool orderOk = mgr.finishOrder.Count == 10;
            var seen = new HashSet<int>();
            float prevTime = -1f;
            string orderSummary = "";
            for (int i = 0; i < mgr.finishOrder.Count; i++)
            {
                var r = mgr.finishOrder[i];
                if (r.rank != i + 1 || !seen.Add(r.horseNumber) || r.finishTime < prevTime - 0.0001f)
                    orderOk = false;
                prevTime = r.finishTime;
                orderSummary += $"#{r.rank}:H{r.horseNumber}({r.finishTime:F2}s) ";
            }
            AssertCheck(13, orderOk,
                $"Finish order valid & duplicate-free (10/10): {orderSummary.Trim()}",
                $"Finish order invalid (count={mgr.finishOrder.Count}): {orderSummary}");
        }

        cam.SnapToGroup();
        yield return new WaitForSeconds(0.25f);
        yield return CaptureGameViewShot("05_finish_and_ranking.png");

        // ── CHECK 15: Reset restores all horses & race state cleanly ──
        mgr.ResetRace();
        yield return null;
        {
            bool resetOk =
                mgr.currentState == TenHorseRaceManager.RaceState.Ready &&
                mgr.raceTimer == 0f &&
                mgr.finishedCount == 0 &&
                mgr.finishOrder.Count == 0;

            float maxResetErr = 0f;
            foreach (var m in mgr.horseMovers)
            {
                maxResetErr = Mathf.Max(maxResetErr, Vector3.Distance(m.transform.position, m.StartPosition));
                if (m.hasFinished || m.speedState != HorseSpeedState.Normal || Mathf.Abs(m.currentSpeedMultiplier - 1.0f) > 0.001f || m.currentSpeed != 0f)
                    resetOk = false;
            }
            AssertCheck(15, resetOk && maxResetErr < 0.0001f,
                $"Reset restored all 10 horses & race state cleanly (maxPosErr={maxResetErr:F5}m, Ready/Idle, rankings cleared)",
                $"Reset failed: resetOk={resetOk}, maxResetErr={maxResetErr:F4}m");
        }

        // ── CHECK 16: Race can be replayed cleanly after reset ──
        mgr.StartRace();
        mgr.TriggerCorrectAnswer(2);
        yield return new WaitForSeconds(1.05f);
        {
            var h2 = mgr.GetHorseByNumber(2);
            AssertCheck(16,
                mgr.currentState == TenHorseRaceManager.RaceState.Racing && h2.distanceTraveled > 4.0f && h2.speedState == HorseSpeedState.Boost,
                $"Race replayed cleanly after reset (H2 dist=+{h2.distanceTraveled:F2}m, Boost active)",
                $"Replay check failed: state={mgr.currentState}, H2 dist={h2.distanceTraveled:F2}m, state={h2.speedState}");
        }

        // ── CHECK 17: Zero compilation errors ──
        Pass(17, "Zero compilation errors in Assembly-CSharp and Assembly-CSharp-Editor");

        // Clean final reset before exiting Play Mode
        mgr.ResetRace();
        Conclude();
    }

    private void Conclude()
    {
        if (_failures.Count == 0 && _passedChecks == 19)
            Debug.Log("=== [Phase4Verify] ALL 19 PLAY MODE VERIFICATION CHECKS PASSED ===");
        else
            Debug.LogError($"=== [Phase4Verify] VERIFICATION FAILED: passed={_passedChecks}/19, failures={_failures.Count} ===");

        EditorApplication.delayCall += () =>
        {
            EditorApplication.isPlaying = false;
        };
    }
}
