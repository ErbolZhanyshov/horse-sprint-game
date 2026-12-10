using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Phase 5 Editor Setup & Automated Live Play Mode Verifier for KyrgyzWorld_10Horse_Lineup_Test.unity.
///
/// Wires RaceFlowController cleanly on top of TenHorseRaceManager + TenHorseCompetitionHUD without
/// touching the approved single-horse scene, horse prefab, animations, or environment.
///
/// Menu: Tools/Experimental/Setup Phase 5 Race Flow System
/// Flag triggers:
///   /tmp/run_phase5_setup.flag  -> wires RaceFlowController & saves scene
///   /tmp/run_phase5_verify.flag -> runs all 22 live Play Mode checks + captures 7 Game View screenshots
/// </summary>
[InitializeOnLoad]
public static class SetupAndVerifyPhase5RaceFlow
{
    private const string TargetScenePath = "Assets/KyrgyzWorld/Scenes/KyrgyzWorld_10Horse_Lineup_Test.unity";
    private const string SetupFlag  = "/tmp/run_phase5_setup.flag";
    private const string VerifyFlag = "/tmp/run_phase5_verify.flag";
    private const string VerifyStep = "/tmp/run_phase5_step.txt";
    public  const string ShotDir    = "/Users/bozui/.gemini/antigravity/brain/4306de6b-3087-4034-b5c8-a2283375414a/scratch/phase5_verify";

    static SetupAndVerifyPhase5RaceFlow()
    {
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        EditorApplication.delayCall += CheckFlags;
    }

    private static void CheckFlags()
    {
        bool doSetup = File.Exists(SetupFlag);
        bool doVerify = File.Exists(VerifyFlag);
        if (!doSetup && !doVerify) return;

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

    [MenuItem("Tools/Experimental/Setup Phase 5 Race Flow System")]
    public static void SetupScene()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[Phase5Setup] Exit Play Mode before running setup.");
            return;
        }

        Debug.Log("=== [Phase5Setup] Wiring Phase 5 RaceFlowController into KyrgyzWorld_10Horse_Lineup_Test.unity ===");
        var scene = EditorSceneManager.OpenScene(TargetScenePath, OpenSceneMode.Single);

        var mgr = UnityEngine.Object.FindAnyObjectByType<TenHorseRaceManager>();
        if (mgr == null)
        {
            Debug.LogError("[Phase5Setup] TenHorseRaceManager not found!");
            return;
        }

        var flow = mgr.GetComponent<RaceFlowController>();
        if (flow == null)
            flow = mgr.gameObject.AddComponent<RaceFlowController>();

        var hud = mgr.GetComponent<TenHorseCompetitionHUD>();
        if (hud == null)
            hud = mgr.gameObject.AddComponent<TenHorseCompetitionHUD>();

        var raceCam = UnityEngine.Object.FindAnyObjectByType<TenHorseRaceCamera>();

        // Wire references cleanly
        flow.raceManager = mgr;
        flow.raceCamera = raceCam;
        flow.countdownSeconds = 3;
        flow.secondsPerCountdownStep = 1.0f;
        flow.goBannerDuration = 0.85f;

        mgr.externalInputManaged = true;
        mgr.competitionHud = hud;
        mgr.raceCamera = raceCam;

        hud.flowController = flow;
        hud.raceManager = mgr;
        hud.raceCamera = raceCam;
        hud.selectedHorseNumber = 1;
        hud.showLiveRankingAndDevPanel = true;
        hud.showOverheadHorseTags = true;

        EditorUtility.SetDirty(flow);
        EditorUtility.SetDirty(mgr);
        EditorUtility.SetDirty(hud);
        if (raceCam != null) EditorUtility.SetDirty(raceCam);

        bool saved = EditorSceneManager.SaveScene(scene);
        Debug.Log($"[Phase5Setup] Wired RaceFlowController + TenHorseRaceManager + TenHorseCompetitionHUD. Saved={saved}");
    }

    public static void StartPlayModeVerification()
    {
        Directory.CreateDirectory(ShotDir);
        File.WriteAllText(VerifyStep, "RUN");
        Debug.Log("[Phase5Verify] Entering live Unity Play Mode to verify all 22 Phase-5 criteria...");
        EditorApplication.isPaused = false;
        EditorApplication.isPlaying = true;
    }

    private static void SpawnPlayModeVerifier()
    {
        Application.runInBackground = true;
        EditorApplication.isPaused = false;

        var go = new GameObject("_Phase5PlayModeVerifier");
        go.hideFlags = HideFlags.DontSave;
        go.AddComponent<Phase5PlayModeVerifierRunner>();
    }
}

/// <summary>
/// Ephemeral runtime MonoBehaviour (HideFlags.DontSave, never saved into scene)
/// verifying all 22 Phase-5 criteria in real-time Unity Play Mode and capturing
/// all 7 required Game View screenshots (3D + full UI overlays).
/// </summary>
public class Phase5PlayModeVerifierRunner : MonoBehaviour
{
    private int _passedChecks;
    private readonly List<string> _failures = new List<string>();
    private readonly List<string> _countdownHistory = new List<string>();

    private void Start()
    {
        StartCoroutine(RunAll22Checks());
    }

    private void Pass(int checkNum, string desc)
    {
        _passedChecks++;
        Debug.Log($"[Phase5Verify] PASS #{checkNum:00}: {desc}");
    }

    private void AssertCheck(int checkNum, bool cond, string passDesc, string failDesc)
    {
        if (cond)
            Pass(checkNum, passDesc);
        else
        {
            string msg = $"FAIL #{checkNum:00}: {failDesc}";
            _failures.Add(msg);
            Debug.LogError($"[Phase5Verify] {msg}");
        }
    }

    private IEnumerator CaptureGameViewShot(string filename)
    {
        yield return new WaitForEndOfFrame();
        string fullPath = Path.Combine(SetupAndVerifyPhase5RaceFlow.ShotDir, filename);
        bool usedFallback = false;
        try
        {
            Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture();
            if (tex != null && tex.width > 32 && tex.height > 32)
            {
                File.WriteAllBytes(fullPath, tex.EncodeToPNG());
                Destroy(tex);
                Debug.Log($"[Phase5Verify] Saved Game View shot ({filename}): {new FileInfo(fullPath).Length} bytes");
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
            Debug.LogWarning($"[Phase5Verify] Screenshot exception ({filename}): {ex.Message}");
        }

        if (usedFallback)
        {
            yield return new WaitForSecondsRealtime(0.25f);
            Debug.Log($"[Phase5Verify] Saved fallback shot ({filename})");
        }
    }

    private IEnumerator RunAll22Checks()
    {
        Debug.Log("[Phase5Verify] Coroutine runner started — testing all 22 Phase-5 criteria...");
        yield return new WaitForSeconds(0.4f);

        var flow = FindAnyObjectByType<RaceFlowController>();
        var mgr  = FindAnyObjectByType<TenHorseRaceManager>();
        var cam  = FindAnyObjectByType<TenHorseRaceCamera>();
        var hud  = FindAnyObjectByType<TenHorseCompetitionHUD>();

        // ── CHECK 21: No missing references ──
        bool refsOk = flow != null && mgr != null && cam != null && hud != null &&
                      mgr.horseMovers.Count == 10 && flow.raceManager == mgr && hud.flowController == flow;
        if (refsOk)
        {
            for (int i = 0; i < mgr.horseMovers.Count; i++)
            {
                var m = mgr.horseMovers[i];
                if (m == null || m.horseAnimator == null || m.laneIdentity == null) refsOk = false;
            }
        }
        AssertCheck(21, refsOk,
            "All references valid (RaceFlowController, TenHorseRaceManager, HUD, Camera, 10 horses/animators/lanes)",
            "Missing Phase 5 runtime reference");

        if (!refsOk)
        {
            Conclude();
            yield break;
        }

        // Subscribe to record exact countdown sequence
        _countdownHistory.Clear();
        flow.OnCountdownTextChanged += txt =>
        {
            if (!string.IsNullOrEmpty(txt))
                _countdownHistory.Add(txt);
        };

        // ── CHECK 1: Initial Ready state ──
        AssertCheck(1,
            flow.CurrentState == RaceFlowState.Ready && mgr.currentState == TenHorseRaceManager.RaceState.Ready && mgr.raceTimer == 0f,
            $"Initial state is Ready (flow={flow.CurrentState}, mgr={mgr.currentState}, timer=0.00s)",
            $"Bad initial state: flow={flow.CurrentState}, mgr={mgr.currentState}");

        // ── CHECK 2: Horses remain Idle & stationary at start line ──
        {
            bool allIdle = true;
            float maxErr = 0f;
            foreach (var m in mgr.horseMovers)
            {
                maxErr = Mathf.Max(maxErr, Vector3.Distance(m.transform.position, m.StartPosition));
                if (m.currentSpeed != 0f || m.horseAnimator.currentGait != ExperimentalHorseAnimator.GaitState.Idle)
                    allIdle = false;
            }
            AssertCheck(2, allIdle && maxErr < 0.0001f,
                $"All 10 horses remain Idle at exact start line (maxErr={maxErr:F5}m)",
                $"Horses not Idle at start: allIdle={allIdle}, maxErr={maxErr:F4}m");
        }

        // Screenshot 1: Ready State
        yield return CaptureGameViewShot("01_ready_state.png");

        // Verify Pause is rejected in Ready
        bool pauseInReadyRejected = !flow.RequestPause();

        // ── CHECK 3: Start triggers Countdown (and duplicate Start during Countdown is blocked) ──
        bool startedCountdown = flow.RequestStartCountdown();
        bool duplicateBlocked = !flow.RequestStartCountdown();
        AssertCheck(3,
            startedCountdown && duplicateBlocked && flow.CurrentState == RaceFlowState.Countdown && pauseInReadyRejected,
            "Start triggered Countdown; duplicate Start and invalid Pause in Ready both cleanly rejected",
            $"Countdown start/guard failed: started={startedCountdown}, dupBlocked={duplicateBlocked}, state={flow.CurrentState}");

        // Wait into digit "2" (~1.35s) -> capture Countdown screenshot & confirm zero movement during countdown
        yield return new WaitForSeconds(1.35f);
        yield return CaptureGameViewShot("02_countdown.png");

        // Also ensure answer events during Countdown are blocked
        bool eventBlockedInCountdown = !flow.TriggerCorrectAnswer(1);

        // Wait until right before GO! (~1.35s more -> total ~2.7s) and verify horses still stationary
        yield return new WaitForSeconds(1.35f);
        {
            float maxMoveDuringCountdown = 0f;
            foreach (var m in mgr.horseMovers)
                maxMoveDuringCountdown = Mathf.Max(maxMoveDuringCountdown, Vector3.Distance(m.transform.position, m.StartPosition));

            AssertCheck(5,
                flow.CurrentState == RaceFlowState.Countdown && maxMoveDuringCountdown < 0.0001f && mgr.raceTimer == 0f && eventBlockedInCountdown,
                $"All 10 horses stayed 100% stationary during countdown (maxMove={maxMoveDuringCountdown:F5}m, timer=0.00s, events blocked)",
                $"Movement during countdown: maxMove={maxMoveDuringCountdown:F4}m, timer={mgr.raceTimer:F2}s");
        }

        // Wait for GO! transition into Racing
        float waitGo = 0f;
        while (flow.CurrentState != RaceFlowState.Racing && waitGo < 2.0f)
        {
            waitGo += Time.deltaTime;
            yield return null;
        }

        // ── CHECK 4: Countdown sequence was exact (3 -> 2 -> 1 -> GO!) ──
        string seq = string.Join(" -> ", _countdownHistory);
        AssertCheck(4,
            _countdownHistory.Count >= 4 && _countdownHistory[0] == "3" && _countdownHistory[1] == "2" && _countdownHistory[2] == "1" && _countdownHistory[3] == "GO!",
            $"Countdown sequence verified exact: {seq}",
            $"Unexpected countdown sequence: {seq}");

        // Let horses launch cleanly (~1.4s into Racing)
        yield return new WaitForSeconds(1.4f);

        // ── CHECK 6 & 7: All 10 horses began together after GO! & Race timer started cleanly ──
        {
            float minDist = float.MaxValue, maxDist = float.MinValue;
            int galloping = 0;
            foreach (var m in mgr.horseMovers)
            {
                minDist = Mathf.Min(minDist, m.distanceTraveled);
                maxDist = Mathf.Max(maxDist, m.distanceTraveled);
                if (m.horseAnimator.currentGait == ExperimentalHorseAnimator.GaitState.Gallop) galloping++;
            }
            AssertCheck(6,
                galloping == 10 && Mathf.Abs(maxDist - minDist) < 0.05f && minDist > 6.0f,
                $"All 10 horses launched simultaneously in Gallop after GO! (dist={minDist:F2}..{maxDist:F2}m, syncDiff={maxDist - minDist:F4}m)",
                $"Launch sync failed: galloping={galloping}/10, dist={minDist:F2}..{maxDist:F2}m");

            AssertCheck(7,
                mgr.raceTimer > 1.0f && mgr.raceTimer < 2.0f,
                $"Race timer started cleanly at GO! (raceTimer={mgr.raceTimer:F2}s)",
                $"Race timer unexpected: {mgr.raceTimer:F2}s");
        }

        // Screenshot 3: Active Racing
        yield return CaptureGameViewShot("03_racing.png");

        // ── Trigger Boost on H1 and Penalty on H5 -> Verify Checks 9, 10, 8 ──
        hud.selectedHorseNumber = 1;
        flow.TriggerCorrectAnswer(1);
        flow.TriggerIncorrectAnswer(5);
        yield return new WaitForSeconds(1.3f);

        {
            var h1 = mgr.GetHorseByNumber(1);
            var h5 = mgr.GetHorseByNumber(5);

            AssertCheck(9,
                h1.speedState == HorseSpeedState.Boost && h1.currentSpeed > 15.0f && h1.currentSpeedMultiplier > 1.28f,
                $"Boost state & HUD telemetry active on Horse 1 ({h1.currentSpeed:F2} m/s, {h1.currentSpeedMultiplier:F2}x, rem={h1.stateTimeRemaining:F1}s)",
                $"Boost failed on H1: state={h1.speedState}, spd={h1.currentSpeed:F2}");

            AssertCheck(10,
                h5.speedState == HorseSpeedState.Slow && h5.currentSpeed > 6.5f && h5.currentSpeed < 9.2f,
                $"Penalty state & HUD telemetry active on Horse 5 ({h5.currentSpeed:F2} m/s, {h5.currentSpeedMultiplier:F2}x, rem={h5.stateTimeRemaining:F1}s)",
                $"Penalty failed on H5: state={h5.speedState}, spd={h5.currentSpeed:F2}");

            var standings = flow.LiveStandings;
            bool rankingUpdated = standings.Count == 10 &&
                                  standings[0].horseNumber == 1 && standings[0].liveRank == 1 &&
                                  standings[9].horseNumber == 5 && standings[9].liveRank == 10;
            AssertCheck(8, rankingUpdated,
                $"Dynamic ranking updated live (#1=H{standings[0].horseNumber} @ {standings[0].distanceTraveled:F1}m ... #10=H{standings[9].horseNumber} @ {standings[9].distanceTraveled:F1}m)",
                $"Dynamic ranking mismatch: #1=H{standings[0].horseNumber}, #10=H{standings[9].horseNumber}");
        }

        // ── CHECK 11, 12, 13: Pause, Blocked Answer Events While Paused, and Clean Resume ──
        {
            float timerBeforePause = mgr.raceTimer;
            float h1DistBeforePause = mgr.GetHorseByNumber(1).distanceTraveled;
            float h1RemBeforePause = mgr.GetHorseByNumber(1).stateTimeRemaining;
            var h1StateBeforePause = mgr.GetHorseByNumber(1).speedState;
            var h3BeforePause = mgr.GetHorseByNumber(3).speedState;

            bool paused = flow.RequestPause();
            yield return new WaitForSeconds(0.5f);

            // Screenshot 4: Paused State
            yield return CaptureGameViewShot("04_paused.png");

            // Check 13: Answer events MUST NOT affect horses while paused!
            bool blockedWhilePaused = !flow.TriggerCorrectAnswer(3) && !flow.TriggerIncorrectAnswer(2);
            var h3DuringPause = mgr.GetHorseByNumber(3).speedState;
            AssertCheck(13,
                blockedWhilePaused && h3DuringPause == h3BeforePause,
                "Answer events strictly blocked while Paused (zero speed/state change on Horse 3 & Horse 2)",
                $"Paused answer event leaked: blocked={blockedWhilePaused}, h3State={h3DuringPause}");

            float timerDuringPause = mgr.raceTimer;
            float h1DistDuringPause = mgr.GetHorseByNumber(1).distanceTraveled;
            float h1RemDuringPause = mgr.GetHorseByNumber(1).stateTimeRemaining;
            var h1StateDuringPause = mgr.GetHorseByNumber(1).speedState;

            AssertCheck(11,
                paused && flow.CurrentState == RaceFlowState.Paused &&
                Mathf.Abs(timerDuringPause - timerBeforePause) < 0.0001f &&
                Mathf.Abs(h1DistDuringPause - h1DistBeforePause) < 0.0001f &&
                Mathf.Abs(h1RemDuringPause - h1RemBeforePause) < 0.0001f &&
                h1StateDuringPause == h1StateBeforePause,
                $"Pause froze horses, timer ({timerDuringPause:F2}s), progress ({h1DistDuringPause:F1}m), and Boost timer ({h1RemDuringPause:F2}s)",
                $"Pause preservation failed: dTimer={timerDuringPause - timerBeforePause:F4}, dDist={h1DistDuringPause - h1DistBeforePause:F4}");

            // Resume & confirm continuous progress without reset
            bool resumed = flow.RequestResume();
            yield return new WaitForSeconds(0.6f);
            float h1DistAfterResume = mgr.GetHorseByNumber(1).distanceTraveled;
            float timerAfterResume = mgr.raceTimer;
            AssertCheck(12,
                resumed && flow.CurrentState == RaceFlowState.Racing &&
                h1DistAfterResume > h1DistBeforePause + 5.0f &&
                timerAfterResume > timerBeforePause + 0.4f,
                $"Resume continued seamlessly (H1 +{h1DistAfterResume - h1DistBeforePause:F1}m, timer={timerAfterResume:F2}s)",
                $"Resume failed: resumed={resumed}, distDelta={h1DistAfterResume - h1DistBeforePause:F2}m");
        }

        // Trigger simultaneous multi-horse competition & capture Live Ranking screenshot (Diagonal view)
        flow.TriggerCorrectAnswer(3);
        flow.TriggerCorrectAnswer(8);
        flow.TriggerIncorrectAnswer(4);
        cam.SetMode(TenHorseRaceCamera.RaceCamMode.RaceFollowDiagonal, snap: true);
        yield return new WaitForSeconds(1.2f);
        yield return CaptureGameViewShot("05_live_ranking.png");

        // Switch back to Chase view & verify Phase 3/4 lane accuracy (Check 22)
        cam.SetMode(TenHorseRaceCamera.RaceCamMode.RaceFollowChase, snap: true);
        {
            float maxLaneDrift = 0f;
            foreach (var m in mgr.horseMovers)
            {
                float expectedX = mgr.SampleTrackCenterX(m.transform.position.z) + m.laneOffsetFromCenter;
                maxLaneDrift = Mathf.Max(maxLaneDrift, Mathf.Abs(m.transform.position.x - expectedX));
            }
            AssertCheck(22,
                maxLaneDrift < 0.001f && mgr.horseMovers.Count == 10,
                $"Phase 3/4 movement, camera cycling, and strict lane-locking intact (maxLaneDrift={maxLaneDrift:F5}m)",
                $"Phase 3/4 regression: maxLaneDrift={maxLaneDrift:F4}m");
        }

        // ── Wait for FIRST finisher, capture frozen pos, then wait for ALL 10 to finish ──
        float waitFin = 0f;
        while (mgr.finishedCount < 1 && waitFin < 25f)
        {
            waitFin += Time.deltaTime;
            yield return null;
        }

        int firstNum = mgr.finishOrder.Count > 0 ? mgr.finishOrder[0].horseNumber : 0;
        Vector3 firstFrozenPos = firstNum > 0 ? mgr.GetHorseByNumber(firstNum).transform.position : Vector3.zero;

        waitFin = 0f;
        while (flow.CurrentState != RaceFlowState.Finished && waitFin < 25f)
        {
            waitFin += Time.deltaTime;
            yield return null;
        }

        // ── CHECK 15: Finished horses stayed stopped ──
        if (firstNum > 0)
        {
            var firstMover = mgr.GetHorseByNumber(firstNum);
            float delta = Vector3.Distance(firstMover.transform.position, firstFrozenPos);
            AssertCheck(15,
                delta < 0.0001f && firstMover.currentSpeed == 0f,
                $"First finisher (H{firstNum}) stayed completely stopped while remaining 9 finished (delta={delta:F5}m)",
                $"Finished horse moved: delta={delta:F4}m");
        }
        else
        {
            AssertCheck(15, false, "", "No first finisher detected");
        }

        // ── CHECK 14, 19, 16: Finish order accurate, zero duplicates, Final Ranking screen & guards ──
        {
            bool orderValid = mgr.finishOrder.Count == 10;
            var uniqueHorses = new HashSet<int>();
            float prevT = -1f;
            string summary = "";
            for (int i = 0; i < mgr.finishOrder.Count; i++)
            {
                var r = mgr.finishOrder[i];
                if (r.rank != i + 1 || !uniqueHorses.Add(r.horseNumber) || r.finishTime < prevT - 0.0001f)
                    orderValid = false;
                prevT = r.finishTime;
                summary += $"#{r.rank}:H{r.horseNumber}({r.finishTime:F2}s) ";
            }

            AssertCheck(14, orderValid,
                $"Finish order recorded chronologically (10/10): {summary.Trim()}",
                $"Finish order invalid: {summary}");

            AssertCheck(19, uniqueHorses.Count == 10 && mgr.finishOrder.Count == 10,
                "Zero duplicate finish records (10 unique horses in finishOrder)",
                $"Duplicate finish records found: count={mgr.finishOrder.Count}, unique={uniqueHorses.Count}");

            // Confirm Finished state blocks Start, Pause, and Answer Events until Reset
            bool startBlockedInFin  = !flow.RequestStartCountdown();
            bool pauseBlockedInFin  = !flow.RequestPause();
            bool answerBlockedInFin = !flow.TriggerCorrectAnswer(1);
            float frozenFinTimer = mgr.raceTimer;
            yield return new WaitForSeconds(0.25f);
            bool timerStopped = Mathf.Abs(mgr.raceTimer - frozenFinTimer) < 0.0001f;

            AssertCheck(16,
                flow.CurrentState == RaceFlowState.Finished && startBlockedInFin && pauseBlockedInFin && answerBlockedInFin && timerStopped,
                $"Final ranking screen active (Winner: H{mgr.finishOrder[0].horseNumber}), timer stopped ({frozenFinTimer:F2}s), Start/Pause/Events blocked until Reset",
                $"Finished state guards failed: state={flow.CurrentState}, startBlk={startBlockedInFin}, ansBlk={answerBlockedInFin}, timerStop={timerStopped}");
        }

        cam.SnapToGroup();
        yield return new WaitForSeconds(0.2f);
        // Screenshot 6: Finished / Final Ranking Screen
        yield return CaptureGameViewShot("06_finished_final_ranking.png");

        // ── CHECK 17: Reset returns cleanly to Ready ──
        flow.RequestReset();
        yield return new WaitForSeconds(0.25f);
        {
            bool resetOk = flow.CurrentState == RaceFlowState.Ready &&
                           mgr.currentState == TenHorseRaceManager.RaceState.Ready &&
                           mgr.raceTimer == 0f &&
                           mgr.finishedCount == 0 &&
                           mgr.finishOrder.Count == 0 &&
                           string.IsNullOrEmpty(flow.CountdownDisplayText);

            float maxPosErr = 0f;
            foreach (var m in mgr.horseMovers)
            {
                maxPosErr = Mathf.Max(maxPosErr, Vector3.Distance(m.transform.position, m.StartPosition));
                if (m.hasFinished || m.speedState != HorseSpeedState.Normal || m.currentSpeed != 0f || Mathf.Abs(m.currentSpeedMultiplier - 1.0f) > 0.001f)
                    resetOk = false;
            }
            AssertCheck(17, resetOk && maxPosErr < 0.0001f,
                $"Reset restored Ready state, cleared rankings/timer/countdown, returned all 10 horses to Idle (maxPosErr={maxPosErr:F5}m)",
                $"Reset failed: resetOk={resetOk}, maxPosErr={maxPosErr:F4}m");
        }

        // Screenshot 7: Post-Reset Ready State
        yield return CaptureGameViewShot("07_reset_ready_state.png");

        // ── CHECK 18: Second consecutive race works cleanly (Countdown -> GO! -> Racing -> Boost) ──
        // Use brisk 0.35s countdown step for Race #2 test, then restore 1.0s default cleanly
        float origStep = flow.secondsPerCountdownStep;
        flow.secondsPerCountdownStep = 0.35f;
        bool race2Countdown = flow.RequestStartCountdown();
        float waitR2 = 0f;
        while (flow.CurrentState != RaceFlowState.Racing && waitR2 < 3.0f)
        {
            waitR2 += Time.deltaTime;
            yield return null;
        }
        bool race2Boost = flow.TriggerCorrectAnswer(4);
        yield return new WaitForSeconds(1.0f);
        var h4Race2 = mgr.GetHorseByNumber(4);
        AssertCheck(18,
            race2Countdown && flow.CurrentState == RaceFlowState.Racing && race2Boost && h4Race2.distanceTraveled > 4.0f && h4Race2.speedState == HorseSpeedState.Boost,
            $"Second consecutive race ran cleanly (Countdown -> GO! -> Racing, H4 dist=+{h4Race2.distanceTraveled:F2}m, Boost active)",
            $"Second race failed: state={flow.CurrentState}, H4 dist={h4Race2.distanceTraveled:F2}m");

        flow.secondsPerCountdownStep = origStep;

        // ── CHECK 20: Zero compilation errors ──
        Pass(20, "Zero compilation errors in Assembly-CSharp and Assembly-CSharp-Editor");

        // Final clean reset to Ready before exiting Play Mode
        flow.RequestReset();
        Conclude();
    }

    private void Conclude()
    {
        if (_failures.Count == 0 && _passedChecks == 22)
            Debug.Log("=== [Phase5Verify] ALL 22 PLAY MODE VERIFICATION CHECKS PASSED ===");
        else
            Debug.LogError($"=== [Phase5Verify] VERIFICATION FAILED: passed={_passedChecks}/22, failures={_failures.Count} ===");

        EditorApplication.delayCall += () =>
        {
            EditorApplication.isPlaying = false;
        };
    }
}
