using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Phase 13.2 — Updates Racing Taigan Dog placement to the SAME SIDE (Left Exterior Meadow, OUTSIDE Fence_L)
/// as a synchronized pair and runs a comprehensive 20-check live Unity Play Mode verification & screenshot capture.
/// </summary>
[InitializeOnLoad]
public static class SetupAndVerifyPhase13_2TaiganExterior
{
    private const string ScenePath = "Assets/KyrgyzWorld/Scenes/KyrgyzWorld_10Horse_Lineup_Test.unity";
    private const string ScratchDir = "/Users/bozui/.gemini/antigravity/brain/4306de6b-3087-4034-b5c8-a2283375414a/scratch";
    private const string ShotDir = ScratchDir + "/phase13_2_shots";
    private const string ReportFile = ScratchDir + "/phase13_2_verify_results.txt";
    private const string SessionKeyActive = "Phase13_2_Verify_Active";

    private enum Stage
    {
        Idle,
        Warmup,
        ReadyVerifyAndShot,
        StartCountdown,
        CountdownVerify,
        WaitForGo,
        RunStartVerify,
        PauseTest,
        PauseHoldVerify,
        ResumeVerifyAndRunningShot,
        RunningShotFlush,
        MidRaceDiagonalShot,
        MidRaceFlushAndRestoreChase,
        WaitFinish,
        FinishSettleAndShot,
        FinishFlushBeforeReset,
        ResetVerify,
        Cycle2WaitGoAndRun,
        Cycle2ResetVerify,
        CompleteAndExit
    }

    private static Stage _stage = Stage.Idle;
    private static double _stageStart;

    private static readonly Dictionary<string, (bool passed, string detail)> _checks =
        new Dictionary<string, (bool, string)>();
    private static readonly List<string> _runtimeErrors = new List<string>();
    private static readonly List<float> _frameDts = new List<float>(1024);

    // Runtime refs
    private static RaceTaiganCompanionManager _taigans;
    private static RaceFlowController _flow;
    private static TenHorseRaceManager _race;
    private static RaceParticipantManager _participants;
    private static TenHorseRaceCamera _cam;
    private static KyrgyzCrowdManager _crowd;

    // Continuous telemetry across entire race
    private static float _maxSignedOffsetWhite = float.MinValue; // must stay <= -7.95 (strictly outside Fence_L = -7.60!)
    private static float _minSignedOffsetWhite = float.MaxValue;
    private static float _maxSignedOffsetBlack = float.MinValue; // must stay <= -8.50 (strictly outside Fence_L = -7.60!)
    private static float _minSignedOffsetBlack = float.MaxValue;
    private static float _maxPairDist = 0f;
    private static float _minPairDist = float.MaxValue;
    private static bool _everCrossedFenceOrSwappedSide;
    private static bool _sawCurveFollowing;
    private static string _curveSampleLog = "";
    private static Vector3 _whitePausedPos;
    private static Vector3 _blackPausedPos;
    private static bool _boostsApplied;
    private static bool _bothVisibleInStartCam;
    private static bool _bothVisibleInRaceCam;

    static SetupAndVerifyPhase13_2TaiganExterior()
    {
        EditorApplication.delayCall += OnEditorDelayCall;
    }

    private static void OnEditorDelayCall()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            if (SessionState.GetBool(SessionKeyActive, false))
                AttachPlayModeLoop();
        }
    }

    [MenuItem("KyrgyzWorld/Phase 13.2/Apply Exterior Pair Positioning & Run Verification")]
    public static void RunSetupAndVerify()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[Phase13.2] Already in Play Mode.");
            return;
        }

        Debug.Log("[Phase13.2] Updating Racing Taigan pair to Left Exterior outside Fence_L and launching Play Mode verification...");

        if (!UpdateScenePlacement())
        {
            Debug.LogError("[Phase13.2] Scene placement update failed!");
            return;
        }

        Directory.CreateDirectory(ShotDir);
        SessionState.SetBool(SessionKeyActive, true);
        AttachPlayModeLoop();
        EditorApplication.isPlaying = true;
    }

    public static bool UpdateScenePlacement()
    {
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (!scene.IsValid())
        {
            Debug.LogError("[Phase13.2] Failed to open scene: " + ScenePath);
            return false;
        }

        var mgr = UnityEngine.Object.FindAnyObjectByType<RaceTaiganCompanionManager>();
        var lineup = UnityEngine.Object.FindAnyObjectByType<HorseStartingLineupManager>();
        if (mgr == null || mgr.whiteTaigan.rootTransform == null || mgr.blackTaigan.rootTransform == null)
        {
            Debug.LogError("[Phase13.2] RaceTaiganCompanionManager or Taigan transforms missing in scene!");
            return false;
        }

        float startZ = lineup != null ? lineup.startLineZ : 5.0f;
        float centerX = lineup != null ? lineup.trackCenterX : 1.40f;

        // BOTH dogs strictly on LEFT EXTERIOR (sideSign = -1), OUTSIDE wooden Fence_L (CenterX - 7.60m),
        // and cleanly INSIDE Track_Flag_L (CenterX - 9.20m) & Left Spectators (CenterX - 9.56m+)!
        mgr.whiteTaigan.sideSign = -1f;
        mgr.whiteTaigan.baseLateralOffset = 8.12f;
        mgr.whiteTaigan.minSafeLateralOffset = 8.00f;
        mgr.whiteTaigan.maxSafeLateralOffset = 8.26f;
        mgr.whiteTaigan.formationLongitudinalOffset = 0.28f;
        mgr.whiteTaigan.surgeFrequency = 0.58f;
        mgr.whiteTaigan.surgeAmplitudeMeters = 0.20f;
        mgr.whiteTaigan.lateralWeaveFrequency = 0.76f;
        mgr.whiteTaigan.lateralWeaveAmplitude = 0.05f;
        mgr.whiteTaigan.finishStopExtraMeters = 0.40f;

        mgr.blackTaigan.sideSign = -1f;
        mgr.blackTaigan.baseLateralOffset = 8.72f;
        mgr.blackTaigan.minSafeLateralOffset = 8.58f;
        mgr.blackTaigan.maxSafeLateralOffset = 8.86f;
        mgr.blackTaigan.formationLongitudinalOffset = -0.28f;
        mgr.blackTaigan.surgeFrequency = 0.54f;
        mgr.blackTaigan.surgeAmplitudeMeters = 0.20f;
        mgr.blackTaigan.lateralWeaveFrequency = 0.68f;
        mgr.blackTaigan.lateralWeaveAmplitude = 0.05f;
        mgr.blackTaigan.finishStopExtraMeters = -0.05f;

        // Apply exact serialized start positions in Edit Mode too so scene opens cleanly at exact exterior positions
        mgr.whiteTaigan.rootTransform.position = new Vector3(centerX - 8.12f, 0f, startZ + 0.28f);
        mgr.whiteTaigan.rootTransform.rotation = Quaternion.identity;
        mgr.blackTaigan.rootTransform.position = new Vector3(centerX - 8.72f, 0f, startZ - 0.28f);
        mgr.blackTaigan.rootTransform.rotation = Quaternion.identity;

        EditorUtility.SetDirty(mgr);
        EditorUtility.SetDirty(mgr.whiteTaigan.rootTransform);
        EditorUtility.SetDirty(mgr.blackTaigan.rootTransform);
        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);

        Debug.Log($"[Phase13.2] Updated BOTH Taigans to Left Exterior outside Fence_L: White={mgr.whiteTaigan.rootTransform.position}, Black={mgr.blackTaigan.rootTransform.position}, saved={saved}");
        return saved;
    }

    private static void AttachPlayModeLoop()
    {
        EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        EditorApplication.update -= TickPlayMode;
        EditorApplication.update += TickPlayMode;
        Application.logMessageReceived -= OnLogMessage;
        Application.logMessageReceived += OnLogMessage;

        _checks.Clear();
        _runtimeErrors.Clear();
        _frameDts.Clear();
        _maxSignedOffsetWhite = float.MinValue;
        _minSignedOffsetWhite = float.MaxValue;
        _maxSignedOffsetBlack = float.MinValue;
        _minSignedOffsetBlack = float.MaxValue;
        _maxPairDist = 0f;
        _minPairDist = float.MaxValue;
        _everCrossedFenceOrSwappedSide = false;
        _sawCurveFollowing = false;
        _curveSampleLog = "";
        _boostsApplied = false;
        _bothVisibleInStartCam = false;
        _bothVisibleInRaceCam = false;

        Application.runInBackground = true;
        _stage = Stage.Warmup;
        _stageStart = EditorApplication.timeSinceStartup;
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange change)
    {
        if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(SessionKeyActive, false))
        {
            Application.runInBackground = true;
            _stage = Stage.Warmup;
            _stageStart = EditorApplication.timeSinceStartup;
        }
        else if (change == PlayModeStateChange.ExitingPlayMode)
        {
            CleanupCallbacks();
        }
    }

    private static void CleanupCallbacks()
    {
        EditorApplication.update -= TickPlayMode;
        EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
        Application.logMessageReceived -= OnLogMessage;
        SessionState.SetBool(SessionKeyActive, false);
    }

    private static void OnLogMessage(string condition, string stackTrace, LogType type)
    {
        if (type == LogType.Error || type == LogType.Exception)
            _runtimeErrors.Add($"[{type}] {condition}");
    }

    private static void Record(string id, bool passed, string detail)
    {
        _checks[id] = (passed, detail);
        Debug.Log($"[Phase13.2 Check] {id}: {(passed ? "PASS" : "FAIL")} — {detail}");
    }

    private static void SetStage(Stage next)
    {
        _stage = next;
        _stageStart = EditorApplication.timeSinceStartup;
    }

    private static void CaptureShot(string filename)
    {
        ScreenCapture.CaptureScreenshot(Path.Combine(ShotDir, filename), 1);
        Debug.Log("[Phase13.2 Shot] Captured " + filename);
    }

    private static bool AreBothVisibleInCamera(Camera cam, out string detail)
    {
        detail = "";
        if (cam == null || _taigans == null) return false;
        Vector3 vw = cam.WorldToViewportPoint(_taigans.whiteTaigan.rootTransform.position + Vector3.up * 0.45f);
        Vector3 vb = cam.WorldToViewportPoint(_taigans.blackTaigan.rootTransform.position + Vector3.up * 0.45f);
        bool wVis = vw.z > 0.5f && vw.x >= 0.01f && vw.x <= 0.75f && vw.y >= 0.02f && vw.y <= 0.95f;
        bool bVis = vb.z > 0.5f && vb.x >= 0.01f && vb.x <= 0.75f && vb.y >= 0.02f && vb.y <= 0.95f;
        detail = $"whiteVP=({vw.x:F2},{vw.y:F2}), blackVP=({vb.x:F2},{vb.y:F2})";
        return wVis && bVis;
    }

    private static void SampleContinuousTelemetry()
    {
        if (Time.deltaTime > 0.0001f && Time.deltaTime < 0.5f)
            _frameDts.Add(Time.deltaTime);

        if (_taigans == null || _race == null || _flow == null) return;
        var w = _taigans.whiteTaigan;
        var b = _taigans.blackTaigan;
        if (w.rootTransform == null || b.rootTransform == null) return;

        float wCenter = _race.SampleTrackCenterX(w.rootTransform.position.z);
        float bCenter = _race.SampleTrackCenterX(b.rootTransform.position.z);
        float wSigned = w.rootTransform.position.x - wCenter;
        float bSigned = b.rootTransform.position.x - bCenter;

        _maxSignedOffsetWhite = Mathf.Max(_maxSignedOffsetWhite, wSigned);
        _minSignedOffsetWhite = Mathf.Min(_minSignedOffsetWhite, wSigned);
        _maxSignedOffsetBlack = Mathf.Max(_maxSignedOffsetBlack, bSigned);
        _minSignedOffsetBlack = Mathf.Min(_minSignedOffsetBlack, bSigned);

        // Fence_L is at -7.60m (outer face -7.74m). Both must remain strictly <= -7.90m (never inside track or on +X side!)
        if (wSigned > -7.85f || bSigned > -7.85f)
            _everCrossedFenceOrSwappedSide = true;

        float pairDist = Vector3.Distance(w.rootTransform.position, b.rootTransform.position);
        _maxPairDist = Mathf.Max(_maxPairDist, pairDist);
        _minPairDist = Mathf.Min(_minPairDist, pairDist);

        // Curve tracking verification around mid-track curve Z in [90..135] where CenterX curves > 3.7m
        if (_flow.CurrentState == RaceFlowState.Racing && w.rootTransform.position.z > 90f && w.rootTransform.position.z < 135f && wCenter > 3.6f)
        {
            if (wSigned < -7.90f && bSigned < -8.45f && pairDist < 1.8f)
            {
                _sawCurveFollowing = true;
                _curveSampleLog = $"Z={w.rootTransform.position.z:F1}m CenterX={wCenter:F2}m FenceL={wCenter - 7.60f:F2}m WhiteX={w.rootTransform.position.x:F2}m BlackX={b.rootTransform.position.x:F2}m pairDist={pairDist:F2}m";
            }
        }
    }

    private static void TickPlayMode()
    {
        if (!EditorApplication.isPlaying) return;
        double elapsed = EditorApplication.timeSinceStartup - _stageStart;

        if (_stage > Stage.Warmup && _stage < Stage.CompleteAndExit)
            SampleContinuousTelemetry();

        switch (_stage)
        {
            case Stage.Warmup:
                if (elapsed < 0.75) return;

                _taigans = UnityEngine.Object.FindAnyObjectByType<RaceTaiganCompanionManager>();
                _flow = UnityEngine.Object.FindAnyObjectByType<RaceFlowController>();
                _race = UnityEngine.Object.FindAnyObjectByType<TenHorseRaceManager>();
                _participants = UnityEngine.Object.FindAnyObjectByType<RaceParticipantManager>();
                _cam = UnityEngine.Object.FindAnyObjectByType<TenHorseRaceCamera>();
                _crowd = UnityEngine.Object.FindAnyObjectByType<KyrgyzCrowdManager>();

                bool ok = _taigans != null && _flow != null && _race != null && _cam != null;
                if (!ok)
                {
                    Record("E01_SceneSetupValid", false, "Missing core managers");
                    SetStage(Stage.CompleteAndExit);
                    return;
                }

                // E01: Same side configuration & initial exterior coordinates
                var w = _taigans.whiteTaigan;
                var b = _taigans.blackTaigan;
                float c0 = _race.SampleTrackCenterX(w.rootTransform.position.z);
                float wOff0 = w.rootTransform.position.x - c0;
                float bOff0 = b.rootTransform.position.x - c0;
                float startPairD = Vector3.Distance(w.rootTransform.position, b.rootTransform.position);

                Record("E01_BothOnSameSideOutsideFenceAtStart",
                    w.sideSign < 0f && b.sideSign < 0f && wOff0 <= -7.95f && bOff0 <= -8.50f,
                    $"FenceL={c0 - 7.60f:F2}m | WhiteX={w.rootTransform.position.x:F2}m (off={wOff0:F2}m) | BlackX={b.rootTransform.position.x:F2}m (off={bOff0:F2}m)");

                Record("E02_PairFormationTightAtStart",
                    startPairD >= 0.45f && startPairD <= 1.35f,
                    $"startPairDistance={startPairD:F2}m (White inner -8.12m, Black outer -8.72m, stagger=±0.28m)");

                // Verify all 4 spectator dogs still untouched
                int specDogs = 0;
                if (_crowd != null)
                {
                    for (int i = 0; i < _crowd.animals.Count; i++)
                        if (_crowd.animals[i] != null && _crowd.animals[i].animalKind == KyrgyzAnimalKind.TaiganDog) specDogs++;
                }
                Record("E03_ExistingSpectatorDogsUntouched", specDogs == 4, $"spectatorTaigans={specDogs}/4");

                EditorApplication.ExecuteMenuItem("Window/General/Game");
                SetStage(Stage.ReadyVerifyAndShot);
                break;

            case Stage.ReadyVerifyAndShot:
                if (elapsed < 0.55) return;

                Camera mainCam = _cam.GetComponent<Camera>();
                _bothVisibleInStartCam = AreBothVisibleInCamera(mainCam, out string startVisDetail);
                Record("E04_BothVisibleInStartCamera", _bothVisibleInStartCam, startVisDetail);

                Record("E05_ReadyStationaryIdle",
                    _flow.CurrentState == RaceFlowState.Ready
                    && _taigans.whiteTaigan.DistanceTraveled < 0.01f
                    && _taigans.blackTaigan.DistanceTraveled < 0.01f
                    && _taigans.whiteTaigan.CurrentAnimState == "RaceIdle"
                    && _taigans.blackTaigan.CurrentAnimState == "RaceIdle",
                    $"state={_flow.CurrentState}, anim=({_taigans.whiteTaigan.CurrentAnimState},{_taigans.blackTaigan.CurrentAnimState})");

                CaptureShot("Phase13_2_Taigans_Exterior_StartLine.png");
                SetStage(Stage.StartCountdown);
                break;

            case Stage.StartCountdown:
                if (elapsed < 0.30) return;
                _flow.RequestStartCountdown();
                SetStage(Stage.CountdownVerify);
                break;

            case Stage.CountdownVerify:
                if (elapsed < 0.70) return;
                Record("E06_CountdownRemainsStationary",
                    _flow.CurrentState == RaceFlowState.Countdown
                    && _taigans.whiteTaigan.DistanceTraveled < 0.01f
                    && _taigans.blackTaigan.DistanceTraveled < 0.01f,
                    $"state={_flow.CurrentState}, dist=({_taigans.whiteTaigan.DistanceTraveled:F3},{_taigans.blackTaigan.DistanceTraveled:F3})");
                SetStage(Stage.WaitForGo);
                break;

            case Stage.WaitForGo:
                if (_flow.CurrentState == RaceFlowState.Racing)
                    SetStage(Stage.RunStartVerify);
                else if (elapsed > 10.0)
                {
                    Record("E07_StartTogetherOnGo", false, "Countdown timed out");
                    SetStage(Stage.CompleteAndExit);
                }
                break;

            case Stage.RunStartVerify:
                if (elapsed < 0.65) return;
                Record("E07_StartTogetherOnGo",
                    _taigans.whiteTaigan.CurrentAnimState == "RaceRun"
                    && _taigans.blackTaigan.CurrentAnimState == "RaceRun"
                    && _taigans.whiteTaigan.DistanceTraveled > 1.0f
                    && _taigans.blackTaigan.DistanceTraveled > 1.0f,
                    $"whiteDist={_taigans.whiteTaigan.DistanceTraveled:F1}m, blackDist={_taigans.blackTaigan.DistanceTraveled:F1}m");

                if (!_boostsApplied && _participants != null)
                {
                    _boostsApplied = true;
                    _participants.SimulateCorrectAnswerByIndex(3);
                    _participants.SimulateCorrectAnswerByIndex(7);
                    _participants.SimulateIncorrectAnswerByIndex(1);
                }
                SetStage(Stage.PauseTest);
                break;

            case Stage.PauseTest:
                if (elapsed < 1.2) return;
                _flow.RequestTogglePause();
                _whitePausedPos = _taigans.whiteTaigan.rootTransform.position;
                _blackPausedPos = _taigans.blackTaigan.rootTransform.position;
                SetStage(Stage.PauseHoldVerify);
                break;

            case Stage.PauseHoldVerify:
                if (elapsed < 0.55) return;
                float dW = Vector3.Distance(_whitePausedPos, _taigans.whiteTaigan.rootTransform.position);
                float dB = Vector3.Distance(_blackPausedPos, _taigans.blackTaigan.rootTransform.position);
                Record("E08_PauseStopsBothDogs",
                    _flow.CurrentState == RaceFlowState.Paused && dW < 0.001f && dB < 0.001f
                    && _taigans.whiteTaigan.animator.speed == 0f && _taigans.blackTaigan.animator.speed == 0f,
                    $"deltaW={dW:F4}m, deltaB={dB:F4}m, animSpd=({_taigans.whiteTaigan.animator.speed:F1},{_taigans.blackTaigan.animator.speed:F1})");

                _flow.RequestTogglePause();
                SetStage(Stage.ResumeVerifyAndRunningShot);
                break;

            case Stage.ResumeVerifyAndRunningShot:
                if (elapsed < 1.65) return;
                float rW = Vector3.Distance(_whitePausedPos, _taigans.whiteTaigan.rootTransform.position);
                float rB = Vector3.Distance(_blackPausedPos, _taigans.blackTaigan.rootTransform.position);
                Record("E09_ResumeRestartsBothDogs",
                    _flow.CurrentState == RaceFlowState.Racing && rW > 5.0f && rB > 5.0f
                    && _taigans.whiteTaigan.animator.speed > 0.75f && _taigans.blackTaigan.animator.speed > 0.75f,
                    $"deltaW={rW:F1}m, deltaB={rB:F1}m");

                _bothVisibleInRaceCam = AreBothVisibleInCamera(_cam.GetComponent<Camera>(), out string raceVisDetail);
                Record("E10_BothVisibleInRaceChaseCamera", _bothVisibleInRaceCam, raceVisDetail);

                CaptureShot("Phase13_2_Taigans_Exterior_Racing_Chase.png");
                SetStage(Stage.RunningShotFlush);
                break;

            case Stage.RunningShotFlush:
                if (elapsed < 0.30) return;
                if (_race.leadDistance >= 103f)
                {
                    if (_participants != null)
                    {
                        _participants.SimulateCorrectAnswerByIndex(3);
                        _participants.SimulateCorrectAnswerByIndex(5);
                    }
                    _cam.SetMode(TenHorseRaceCamera.RaceCamMode.RaceFollowDiagonal, snap: true);
                    SetStage(Stage.MidRaceDiagonalShot);
                }
                else if (elapsed > 15.0)
                {
                    SetStage(Stage.MidRaceDiagonalShot);
                }
                break;

            case Stage.MidRaceDiagonalShot:
                if (elapsed < 0.75) return;
                CaptureShot("Phase13_2_Taigans_Exterior_MidRace_Diagonal.png");
                SetStage(Stage.MidRaceFlushAndRestoreChase);
                break;

            case Stage.MidRaceFlushAndRestoreChase:
                if (elapsed < 0.30) return;
                _cam.SetMode(TenHorseRaceCamera.RaceCamMode.RaceFollowChase, snap: true);
                _cam.ClearUserOverride();
                SetStage(Stage.WaitFinish);
                break;

            case Stage.WaitFinish:
                if (_flow.CurrentState == RaceFlowState.Finished && _taigans.whiteTaigan.HasFinished && _taigans.blackTaigan.HasFinished)
                    SetStage(Stage.FinishSettleAndShot);
                else if (elapsed > 30.0)
                {
                    Debug.LogError("[Phase13.2] Timed out waiting for Finish!");
                    SetStage(Stage.CompleteAndExit);
                }
                break;

            case Stage.FinishSettleAndShot:
                if (elapsed < 1.15) return;

                Record("E11_StrictlyOutsideFenceEntireRace",
                    !_everCrossedFenceOrSwappedSide && _maxSignedOffsetWhite <= -7.95f && _maxSignedOffsetBlack <= -8.50f,
                    $"FenceL=-7.60m | WhiteSigned=[{_minSignedOffsetWhite:F2}, {_maxSignedOffsetWhite:F2}]m | BlackSigned=[{_minSignedOffsetBlack:F2}, {_maxSignedOffsetBlack:F2}]m");

                Record("E12_ClearOfFlagpolesAndSpectators",
                    _minSignedOffsetBlack >= -8.92f && _minSignedOffsetWhite >= -8.35f,
                    $"BlackMinSigned={_minSignedOffsetBlack:F2}m (Track_Flag_L=-9.20m, Spectators<=-9.56m)");

                Record("E13_PairFormationConsistentEntireRace",
                    _minPairDist >= 0.45f && _maxPairDist <= 1.85f,
                    $"pairDistRange=[{_minPairDist:F2}m, {_maxPairDist:F2}m]");

                Record("E14_FollowsTrackCurvesOutsideFence", _sawCurveFollowing,
                    _sawCurveFollowing ? _curveSampleLog : "Curve tracking not observed");

                var wf = _taigans.whiteTaigan;
                var bf = _taigans.blackTaigan;
                Record("E15_BothReachFinishTogetherAndIdle",
                    wf.HasFinished && bf.HasFinished
                    && wf.DistanceTraveled >= _race.finishDistance - 0.25f
                    && bf.DistanceTraveled >= _race.finishDistance - 0.25f
                    && wf.CurrentAnimState == "RaceIdle" && bf.CurrentAnimState == "RaceIdle",
                    $"whiteDist={wf.DistanceTraveled:F1}m ({wf.CurrentAnimState}, {wf.FinishTime:F2}s), blackDist={bf.DistanceTraveled:F1}m ({bf.CurrentAnimState}, {bf.FinishTime:F2}s)");

                Record("E16_TenHorsesAndRankingsUntouched", _race.finishOrder.Count == 10,
                    $"finishOrderCount={_race.finishOrder.Count}/10, winner=H{(_race.finishOrder.Count > 0 ? _race.finishOrder[0].horseNumber : 0)}");

                CaptureShot("Phase13_2_Taigans_Exterior_FinishLine.png");
                SetStage(Stage.FinishFlushBeforeReset);
                break;

            case Stage.FinishFlushBeforeReset:
                if (elapsed < 0.35) return;
                _flow.RequestReset();
                SetStage(Stage.ResetVerify);
                break;

            case Stage.ResetVerify:
                if (elapsed < 0.45) return;
                var wr2 = _taigans.whiteTaigan;
                var br2 = _taigans.blackTaigan;
                float cR = _race.SampleTrackCenterX(wr2.rootTransform.position.z);
                Record("E17_ResetReturnsPairToExteriorStart",
                    _flow.CurrentState == RaceFlowState.Ready
                    && !wr2.HasFinished && !br2.HasFinished
                    && wr2.DistanceTraveled < 0.01f && br2.DistanceTraveled < 0.01f
                    && (wr2.rootTransform.position.x - cR) <= -7.95f
                    && (br2.rootTransform.position.x - cR) <= -8.50f,
                    $"whitePos={wr2.rootTransform.position}, blackPos={br2.rootTransform.position}");

                _flow.RequestStartCountdown();
                SetStage(Stage.Cycle2WaitGoAndRun);
                break;

            case Stage.Cycle2WaitGoAndRun:
                if (_flow.CurrentState == RaceFlowState.Racing && _taigans.whiteTaigan.DistanceTraveled > 6.0f && _taigans.blackTaigan.DistanceTraveled > 6.0f)
                {
                    _flow.RequestReset();
                    SetStage(Stage.Cycle2ResetVerify);
                }
                else if (elapsed > 12.0)
                {
                    Record("E18_RepeatedRaceCycleWorks", false, "Cycle 2 timed out");
                    SetStage(Stage.CompleteAndExit);
                }
                break;

            case Stage.Cycle2ResetVerify:
                if (elapsed < 0.40) return;
                Record("E18_RepeatedRaceCycleWorks",
                    _flow.CurrentState == RaceFlowState.Ready
                    && _taigans.whiteTaigan.DistanceTraveled < 0.01f
                    && _taigans.blackTaigan.DistanceTraveled < 0.01f,
                    $"Cycle 2 Start->Run->Reset clean: state={_flow.CurrentState}");

                float avgDt = 0f;
                for (int i = 0; i < _frameDts.Count; i++) avgDt += _frameDts[i];
                avgDt = _frameDts.Count > 0 ? avgDt / _frameDts.Count : 0.016f;
                float avgFps = avgDt > 0.0001f ? 1f / avgDt : 0f;

                Record("E19_ZeroErrorsAndHealthyMobilePerf",
                    _runtimeErrors.Count == 0 && avgFps >= 20f,
                    $"errors={_runtimeErrors.Count}, avgFPS={avgFps:F1} ({avgDt * 1000f:F1}ms)");

                SetStage(Stage.CompleteAndExit);
                break;

            case Stage.CompleteAndExit:
                if (elapsed < 0.45) return;
                string[] shots =
                {
                    "Phase13_2_Taigans_Exterior_StartLine.png",
                    "Phase13_2_Taigans_Exterior_Racing_Chase.png",
                    "Phase13_2_Taigans_Exterior_MidRace_Diagonal.png",
                    "Phase13_2_Taigans_Exterior_FinishLine.png"
                };
                int okShots = 0;
                for (int i = 0; i < shots.Length; i++)
                {
                    string p = Path.Combine(ShotDir, shots[i]);
                    if (File.Exists(p) && new FileInfo(p).Length > 40000) okShots++;
                }
                Record("E20_All4ScreenshotsCapturedOnDisk", okShots == 4, $"{okShots}/4 screenshots saved");

                WriteReport();
                CleanupCallbacks();
                EditorApplication.isPlaying = false;
                break;
        }
    }

    private static void WriteReport()
    {
        int passed = 0;
        var sb = new StringBuilder();
        sb.AppendLine("=== PHASE 13.2 VERIFICATION RESULTS ===");
        foreach (var kv in _checks)
        {
            if (kv.Value.passed) passed++;
            sb.AppendLine($"{(kv.Value.passed ? "PASS" : "FAIL")} | {kv.Key} | {kv.Value.detail}");
        }
        sb.AppendLine($"TOTAL: {passed}/{_checks.Count} PASSED");
        File.WriteAllText(ReportFile, sb.ToString());
        Debug.Log($"[Phase13.2] Verification complete: {passed}/{_checks.Count} PASSED.");
    }
}
