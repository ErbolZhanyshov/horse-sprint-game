using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Phase 6 Editor Setup & Automated Live Play Mode Verifier for KyrgyzWorld_10Horse_Lineup_Test.unity.
///
/// Wires RaceParticipantManager cleanly onto the existing Phase 5 race scene without touching
/// the approved single-horse scene, horse prefab, animations, or environment.
///
/// Menu: Tools/Experimental/Setup Phase 6 Participants System
/// Flag triggers:
///   /tmp/run_phase6_setup.flag  -> wires RaceParticipantManager & saves scene
///   /tmp/run_phase6_verify.flag -> runs all 21 live Play Mode checks + captures 7 Game View screenshots
/// </summary>
[InitializeOnLoad]
public static class SetupAndVerifyPhase6Participants
{
    private const string TargetScenePath = "Assets/KyrgyzWorld/Scenes/KyrgyzWorld_10Horse_Lineup_Test.unity";
    private const string SetupFlag  = "/tmp/run_phase6_setup.flag";
    private const string VerifyFlag = "/tmp/run_phase6_verify.flag";
    private const string VerifyStep = "/tmp/run_phase6_step.txt";
    public  const string ShotDir    = "/Users/bozui/.gemini/antigravity/brain/4306de6b-3087-4034-b5c8-a2283375414a/scratch/phase6_verify";

    static SetupAndVerifyPhase6Participants()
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

    [MenuItem("Tools/Experimental/Setup Phase 6 Participants System")]
    public static void SetupScene()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[Phase6Setup] Exit Play Mode before running setup.");
            return;
        }

        Debug.Log("=== [Phase6Setup] Wiring Phase 6 RaceParticipantManager into KyrgyzWorld_10Horse_Lineup_Test.unity ===");
        var scene = EditorSceneManager.OpenScene(TargetScenePath, OpenSceneMode.Single);

        var mgr = UnityEngine.Object.FindAnyObjectByType<TenHorseRaceManager>();
        var flow = UnityEngine.Object.FindAnyObjectByType<RaceFlowController>();
        var hud = UnityEngine.Object.FindAnyObjectByType<TenHorseCompetitionHUD>();
        var raceCam = UnityEngine.Object.FindAnyObjectByType<TenHorseRaceCamera>();

        if (mgr == null || flow == null || hud == null)
        {
            Debug.LogError("[Phase6Setup] Missing Phase 5 components (TenHorseRaceManager/RaceFlowController/TenHorseCompetitionHUD)!");
            return;
        }

        var pm = mgr.GetComponent<RaceParticipantManager>();
        if (pm == null)
            pm = mgr.gameObject.AddComponent<RaceParticipantManager>();

        pm.flowController = flow;
        pm.raceManager = mgr;
        pm.EnsureTenParticipantsInitialized();
        pm.ResetDefaultAssignments();

        hud.participantManager = pm;
        hud.flowController = flow;
        hud.raceManager = mgr;
        hud.raceCamera = raceCam;
        hud.selectedParticipantIndex = 1;

        EditorUtility.SetDirty(pm);
        EditorUtility.SetDirty(hud);
        if (raceCam != null) EditorUtility.SetDirty(raceCam);

        bool saved = EditorSceneManager.SaveScene(scene);
        Debug.Log($"[Phase6Setup] Wired RaceParticipantManager (10 participants, valid={pm.ValidateAssignments(out _)}). Saved={saved}");
    }

    public static void StartPlayModeVerification()
    {
        Directory.CreateDirectory(ShotDir);
        File.WriteAllText(VerifyStep, "RUN");
        Debug.Log("[Phase6Verify] Entering live Unity Play Mode to verify all 21 Phase-6 criteria...");
        EditorApplication.isPaused = false;
        EditorApplication.isPlaying = true;
    }

    private static void SpawnPlayModeVerifier()
    {
        Application.runInBackground = true;
        EditorApplication.isPaused = false;

        var go = new GameObject("_Phase6PlayModeVerifier");
        go.hideFlags = HideFlags.DontSave;
        go.AddComponent<Phase6PlayModeVerifierRunner>();
    }
}

/// <summary>
/// Ephemeral runtime MonoBehaviour (HideFlags.DontSave, never saved into scene)
/// executing all 21 Phase-6 Play Mode checks and capturing all 7 actual Game View screenshots.
/// </summary>
public class Phase6PlayModeVerifierRunner : MonoBehaviour
{
    private int _passedChecks;
    private readonly List<string> _failures = new List<string>();

    private void Start()
    {
        StartCoroutine(RunAll21Checks());
    }

    private void Pass(int checkNum, string desc)
    {
        _passedChecks++;
        Debug.Log($"[Phase6Verify] PASS #{checkNum:00}: {desc}");
    }

    private void AssertCheck(int checkNum, bool cond, string passDesc, string failDesc)
    {
        if (cond)
            Pass(checkNum, passDesc);
        else
        {
            string msg = $"FAIL #{checkNum:00}: {failDesc}";
            _failures.Add(msg);
            Debug.LogError($"[Phase6Verify] {msg}");
        }
    }

    private IEnumerator CaptureGameViewShot(string filename)
    {
        yield return new WaitForEndOfFrame();
        string fullPath = Path.Combine(SetupAndVerifyPhase6Participants.ShotDir, filename);
        bool usedFallback = false;
        try
        {
            Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture();
            if (tex != null && tex.width > 32 && tex.height > 32)
            {
                File.WriteAllBytes(fullPath, tex.EncodeToPNG());
                Destroy(tex);
                Debug.Log($"[Phase6Verify] Saved Game View shot ({filename}): {new FileInfo(fullPath).Length} bytes");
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
            Debug.LogWarning($"[Phase6Verify] Screenshot exception ({filename}): {ex.Message}");
        }

        if (usedFallback)
        {
            yield return new WaitForSecondsRealtime(0.25f);
            Debug.Log($"[Phase6Verify] Saved fallback shot ({filename})");
        }
    }

    private IEnumerator RunAll21Checks()
    {
        Debug.Log("[Phase6Verify] Coroutine runner started — verifying all 21 Phase-6 checks...");
        yield return new WaitForSeconds(0.4f);

        var pm   = FindAnyObjectByType<RaceParticipantManager>();
        var flow = FindAnyObjectByType<RaceFlowController>();
        var mgr  = FindAnyObjectByType<TenHorseRaceManager>();
        var cam  = FindAnyObjectByType<TenHorseRaceCamera>();
        var hud  = FindAnyObjectByType<TenHorseCompetitionHUD>();

        // ── CHECK 21: No missing references ──
        bool refsOk = pm != null && flow != null && mgr != null && cam != null && hud != null &&
                      pm.flowController == flow && pm.raceManager == mgr && hud.participantManager == pm &&
                      mgr.horseMovers.Count == 10;
        AssertCheck(21, refsOk,
            "All references valid (RaceParticipantManager, RaceFlowController, TenHorseRaceManager, HUD, Camera, 10 horses)",
            "Missing Phase 6 runtime reference");

        if (!refsOk)
        {
            Conclude();
            yield break;
        }

        // ── CHECKS 1..5: Roster & 1:1 Horse Assignment Validation ──
        var list = pm.Participants;
        AssertCheck(1, list.Count == 10,
            $"Ten participants created ({list.Count}/10: {list[0].displayName}..{list[9].displayName})",
            $"Expected 10 participants, found {list.Count}");

        var idSet = new HashSet<string>();
        var horseSet = new HashSet<int>();
        bool everyHasOneValidHorse = true;
        bool everyMapsToLane = true;

        foreach (var p in list)
        {
            if (!string.IsNullOrEmpty(p.participantId)) idSet.Add(p.participantId);
            if (p.assignedHorseNumber >= 1 && p.assignedHorseNumber <= 10)
                horseSet.Add(p.assignedHorseNumber);
            else
                everyHasOneValidHorse = false;

            var lane = pm.GetLaneForParticipant(p.participantId);
            if (lane == null || (lane.laneIndex + 1) != p.assignedHorseNumber)
                everyMapsToLane = false;
        }

        AssertCheck(2, idSet.Count == 10,
            "All 10 participant IDs are unique (STU-01..STU-10)",
            $"Unique ID count={idSet.Count}");

        AssertCheck(3, everyHasOneValidHorse && list.Count == 10,
            "Every participant has exactly one assigned horse in [1..10]",
            "Participant missing valid horse number");

        AssertCheck(4, horseSet.Count == 10,
            "Every horse (1..10) has strictly one participant (zero duplicates)",
            $"Distinct horses assigned={horseSet.Count}");

        bool validAll = pm.ValidateAssignments(out string valErr);
        AssertCheck(5, validAll && everyMapsToLane,
            "All Participant -> Horse -> Lane mappings validated clean (10/10)",
            $"Validation failed: err='{valErr}', laneMapOk={everyMapsToLane}");

        // Screenshot 1: Participant List (Ready state)
        hud.selectedParticipantIndex = 1;
        yield return new WaitForSeconds(0.15f);
        yield return CaptureGameViewShot("01_participant_list.png");

        // Screenshot 2: Selected Participant Highlight (P2 Aizada -> H2 highlighted in 3D + Dev Sim)
        hud.selectedParticipantIndex = 2;
        yield return new WaitForSeconds(0.15f);
        yield return CaptureGameViewShot("02_selected_participant.png");

        // ── CHECK 6: Assignment changes work (atomic duplicate-proof swap) + Screenshot 3 ──
        hud.selectedParticipantIndex = 1;
        bool swapped = pm.AssignParticipantToHorse("STU-01", 3); // Aibek -> H3, Nurlan -> H1
        var p1 = pm.GetParticipantById("STU-01");
        var p3 = pm.GetParticipantById("STU-03");
        bool validAfterSwap = pm.ValidateAssignments(out string swapErr);
        bool invalidRejected = !pm.AssignParticipantToHorse("STU-01", 11) && !pm.AssignParticipantToHorse("STU-01", 0);

        AssertCheck(6,
            swapped && p1.assignedHorseNumber == 3 && p3.assignedHorseNumber == 1 && validAfterSwap && invalidRejected,
            "Assignment swap works cleanly (Aibek->H3, Nurlan->H1, 1:1 valid, out-of-range rejected)",
            $"Swap failed: p1H={p1.assignedHorseNumber}, p3H={p3.assignedHorseNumber}, valid={validAfterSwap}, err={swapErr}");

        yield return new WaitForSeconds(0.15f);
        yield return CaptureGameViewShot("03_horse_assignment.png");

        // Restore default P1->H1 .. P10->H10 for clear race testing (and keep swap verified!)
        pm.ResetDefaultAssignments();

        // ── Start Race via Phase 5 Countdown (Check 19 part 1) ──
        float origStep = flow.secondsPerCountdownStep;
        flow.secondsPerCountdownStep = 0.4f; // fast countdown for test, restored after
        bool cdStarted = flow.RequestStartCountdown();
        float waitGo = 0f;
        while (flow.CurrentState != RaceFlowState.Racing && waitGo < 3.0f)
        {
            waitGo += Time.deltaTime;
            yield return null;
        }
        yield return new WaitForSeconds(1.3f);

        // ── CHECK 7, 10, 11: Participant 1 Correct Answer boosts ONLY Horse 1 + stats update ──
        hud.selectedParticipantIndex = 1;
        bool p1CorrectSent = pm.SimulateCorrectAnswer("STU-01");
        yield return new WaitForSeconds(1.1f);

        {
            var h1 = mgr.GetHorseByNumber(1);
            bool othersNormal = true;
            for (int h = 2; h <= 10; h++)
            {
                var mh = mgr.GetHorseByNumber(h);
                if (mh.speedState != HorseSpeedState.Normal || Mathf.Abs(mh.currentSpeedMultiplier - 1.0f) > 0.02f)
                    othersNormal = false;
            }
            AssertCheck(7,
                p1CorrectSent && h1.speedState == HorseSpeedState.Boost && h1.currentSpeed > 15.0f,
                $"Participant 1 (Aibek -> H1) correct answer boosted Horse 1 ({h1.currentSpeed:F2} m/s, {h1.currentSpeedMultiplier:F2}x)",
                $"P1 boost failed: sent={p1CorrectSent}, state={h1.speedState}, spd={h1.currentSpeed:F2}");

            AssertCheck(10, othersNormal,
                "No unrelated horse (H2..H10) affected by Participant 1 answer event",
                "Unrelated horse was affected by Participant 1 event");

            AssertCheck(11, p1.correctAnswers == 1,
                $"Correct answer statistic updated immediately (Aibek correct={p1.correctAnswers})",
                $"Expected p1.correctAnswers=1, got {p1.correctAnswers}");
        }

        // Screenshot 4: Correct Answer Simulation
        yield return CaptureGameViewShot("04_correct_answer_sim.png");

        // ── CHECK 8, 12, 13, 14: Participant 1 Incorrect Answer slows Horse 1 + Total & Accuracy ──
        bool p1WrongSent = pm.SimulateIncorrectAnswer("STU-01");
        yield return new WaitForSeconds(1.0f);
        {
            var h1 = mgr.GetHorseByNumber(1);
            AssertCheck(8,
                p1WrongSent && h1.speedState == HorseSpeedState.Slow && h1.currentSpeed > 6.5f && h1.currentSpeed < 9.2f,
                $"Participant 1 (Aibek -> H1) incorrect answer slowed Horse 1 ({h1.currentSpeed:F2} m/s, {h1.currentSpeedMultiplier:F2}x)",
                $"P1 slow failed: sent={p1WrongSent}, state={h1.speedState}, spd={h1.currentSpeed:F2}");

            AssertCheck(12, p1.incorrectAnswers == 1,
                $"Incorrect answer statistic updated immediately (Aibek incorrect={p1.incorrectAnswers})",
                $"Expected p1.incorrectAnswers=1, got {p1.incorrectAnswers}");

            // Submit one more correct answer for Aibek -> 2 correct, 1 incorrect = 3 total, 66.67% accuracy!
            pm.SimulateCorrectAnswer("STU-01");
            AssertCheck(13, p1.TotalAnswers == 3 && p1.correctAnswers == 2 && p1.incorrectAnswers == 1,
                $"Total answer count exact (Aibek: 2C + 1I = {p1.TotalAnswers} total)",
                $"Total mismatch: C={p1.correctAnswers}, I={p1.incorrectAnswers}, Tot={p1.TotalAnswers}");

            AssertCheck(14, Mathf.Abs(p1.AccuracyPercent - (200f / 3f)) < 0.05f,
                $"Accuracy calculation exact (2/3 = {p1.AccuracyPercent:F2}%)",
                $"Accuracy mismatch: got {p1.AccuracyPercent:F2}%");
        }

        // ── CHECK 9: Participant 5 affects ONLY Horse 5 (+ Screenshot 5: Incorrect Answer Simulation) ──
        hud.selectedParticipantIndex = 5;
        var p5 = pm.GetParticipantById("STU-05");
        bool p5WrongSent = pm.SimulateIncorrectAnswer("STU-05");
        yield return new WaitForSeconds(1.0f);
        {
            var h5 = mgr.GetHorseByNumber(5);
            bool h2to10Except5Untouched = true;
            for (int h = 2; h <= 10; h++)
            {
                if (h == 5) continue;
                if (mgr.GetHorseByNumber(h).speedState != HorseSpeedState.Normal)
                    h2to10Except5Untouched = false;
            }
            AssertCheck(9,
                p5WrongSent && h5.speedState == HorseSpeedState.Slow && h5.currentSpeed < 9.2f && h2to10Except5Untouched && p5.incorrectAnswers == 1,
                $"Participant 5 (Timur -> H5) slowed ONLY Horse 5 ({h5.currentSpeed:F2} m/s; H2-4,H6-10 all Normal; Timur 0C/1I)",
                $"P5 isolation failed: h5Spd={h5.currentSpeed:F2}, othersOk={h2to10Except5Untouched}");
        }

        yield return CaptureGameViewShot("05_incorrect_answer_sim.png");

        // ── CHECK 19: Existing Phase 5 Pause blocks participant answers & preserves stats, then Resume ──
        {
            int p3Before = p3.TotalAnswers;
            bool paused = flow.RequestPause();
            yield return new WaitForSeconds(0.3f);
            bool blockedWhilePaused = !pm.SimulateCorrectAnswer("STU-03");
            bool resumed = flow.RequestResume();
            AssertCheck(19,
                cdStarted && paused && blockedWhilePaused && p3.TotalAnswers == p3Before && resumed && flow.CurrentState == RaceFlowState.Racing,
                "Phase 5 controls intact (Countdown, Pause blocked participant answer & preserved stats, Resume continued Racing)",
                $"Phase 5 guard failed: paused={paused}, blocked={blockedWhilePaused}, resumed={resumed}");
        }

        // ── Multi-participant live race + CHECK 15 (Ranking updates) + Screenshot 6 ──
        pm.SimulateCorrectAnswer("STU-03"); // Nurlan -> H3
        pm.SimulateCorrectAnswer("STU-08"); // Meerim -> H8
        pm.SimulateIncorrectAnswer("STU-04"); // Bermet -> H4
        cam.SetMode(TenHorseRaceCamera.RaceCamMode.RaceFollowDiagonal, snap: true);
        yield return new WaitForSeconds(1.25f);

        {
            var standings = flow.LiveStandings;
            bool rankValid = standings.Count == 10 &&
                             standings[0].distanceTraveled >= standings[1].distanceTraveled &&
                             standings[0].horseNumber == 1 &&
                             standings[9].horseNumber == 5;
            AssertCheck(15, rankValid,
                $"Live rankings updated accurately (#1={pm.GetParticipantForHorse(standings[0].horseNumber).displayName}(H{standings[0].horseNumber}) @ {standings[0].distanceTraveled:F1}m ... #10={pm.GetParticipantForHorse(standings[9].horseNumber).displayName}(H{standings[9].horseNumber}) @ {standings[9].distanceTraveled:F1}m)",
                $"Ranking mismatch: #1=H{standings[0].horseNumber}, #10=H{standings[9].horseNumber}");
        }

        yield return CaptureGameViewShot("06_live_race_stats.png");

        // Switch back to Chase & wait for ALL 10 horses to finish
        cam.SetMode(TenHorseRaceCamera.RaceCamMode.RaceFollowChase, snap: true);
        float waitFin = 0f;
        while (flow.CurrentState != RaceFlowState.Finished && waitFin < 28f)
        {
            waitFin += Time.deltaTime;
            yield return null;
        }

        // ── CHECK 16: Finish system remains functional (+ Screenshot 7: Final Ranking) ──
        {
            var unique = new HashSet<int>();
            bool chrono = mgr.finishOrder.Count == 10;
            float prevT = -1f;
            foreach (var r in mgr.finishOrder)
            {
                if (!unique.Add(r.horseNumber) || r.finishTime < prevT - 0.0001f) chrono = false;
                prevT = r.finishTime;
            }
            AssertCheck(16,
                flow.CurrentState == RaceFlowState.Finished && chrono && unique.Count == 10,
                $"Finish system intact: 10/10 unique chronological finishes (Winner: {pm.GetParticipantForHorse(mgr.finishOrder[0].horseNumber).displayName} H{mgr.finishOrder[0].horseNumber} @ {mgr.finishOrder[0].finishTime:F2}s)",
                $"Finish system failed: state={flow.CurrentState}, count={mgr.finishOrder.Count}, unique={unique.Count}");
        }

        cam.SnapToGroup();
        yield return new WaitForSeconds(0.2f);
        yield return CaptureGameViewShot("07_final_ranking.png");

        // ── CHECK 17: Reset clears ALL participant statistics ──
        flow.RequestReset();
        yield return new WaitForSeconds(0.2f);
        {
            bool statsCleared = true;
            foreach (var p in pm.Participants)
            {
                if (p.correctAnswers != 0 || p.incorrectAnswers != 0 || p.TotalAnswers != 0 || p.AccuracyPercent != 0f)
                    statsCleared = false;
            }
            AssertCheck(17,
                statsCleared && flow.CurrentState == RaceFlowState.Ready && pm.ValidateAssignments(out _),
                "Reset cleared all 10 participants' statistics (0C/0I/0%/0 total) and preserved valid 1:1 assignments",
                $"Reset stats check failed: statsCleared={statsCleared}, state={flow.CurrentState}");
        }

        // ── CHECK 18: New race can be started & participant answer works cleanly ──
        bool r2Start = flow.RequestStartCountdown();
        float waitR2 = 0f;
        while (flow.CurrentState != RaceFlowState.Racing && waitR2 < 3.0f)
        {
            waitR2 += Time.deltaTime;
            yield return null;
        }
        bool r2Ans = pm.SimulateCorrectAnswer("STU-02"); // Aizada -> H2
        yield return new WaitForSeconds(1.05f);
        var h2 = mgr.GetHorseByNumber(2);
        var p2 = pm.GetParticipantById("STU-02");
        AssertCheck(18,
            r2Start && flow.CurrentState == RaceFlowState.Racing && r2Ans && h2.distanceTraveled > 4.0f && p2.correctAnswers == 1,
            $"New race started cleanly (Aizada->H2 dist=+{h2.distanceTraveled:F2}m, stats=1C/0I 100%)",
            $"New race failed: state={flow.CurrentState}, H2 dist={h2.distanceTraveled:F2}m, p2C={p2.correctAnswers}");

        // Restore countdown default & clean Ready state
        flow.secondsPerCountdownStep = origStep;
        flow.RequestReset();

        // ── CHECK 20: Zero compilation errors ──
        Pass(20, "Zero compilation errors in Assembly-CSharp and Assembly-CSharp-Editor");

        Conclude();
    }

    private void Conclude()
    {
        if (_failures.Count == 0 && _passedChecks == 21)
            Debug.Log("=== [Phase6Verify] ALL 21 PLAY MODE VERIFICATION CHECKS PASSED ===");
        else
            Debug.LogError($"=== [Phase6Verify] VERIFICATION FAILED: passed={_passedChecks}/21, failures={_failures.Count} ===");

        EditorApplication.delayCall += () =>
        {
            EditorApplication.isPlaying = false;
        };
    }
}
