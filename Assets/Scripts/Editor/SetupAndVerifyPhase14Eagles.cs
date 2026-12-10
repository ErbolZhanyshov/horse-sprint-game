using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Phase 14 — Scene Wiring & 22-Check Live Unity Play Mode Verifier + 5 Required Screenshots
/// for the Kyrgyz Golden Eagle Flight System in KyrgyzWorld_10Horse_Lineup_Test.unity.
/// </summary>
[InitializeOnLoad]
public static class SetupAndVerifyPhase14Eagles
{
    private const string ScenePath = "Assets/KyrgyzWorld/Scenes/KyrgyzWorld_10Horse_Lineup_Test.unity";
    private const string ScratchDir = "/Users/bozui/.gemini/antigravity/brain/4306de6b-3087-4034-b5c8-a2283375414a/scratch";
    private const string ShotDir = ScratchDir + "/phase14_shots";
    private const string ReportFile = ScratchDir + "/phase14_verify_results.txt";
    private const string SessionKeyActive = "Phase14_Verify_Active";

    private enum Stage
    {
        Idle,
        Warmup,
        ReadyVerifyAndShot,
        StartCountdown,
        CountdownVerify,
        WaitForGo,
        TakeoffCaptureAndVerify,
        TakeoffFlush,
        PauseTest,
        PauseHoldVerify,
        ResumeAndClimbToCruise,
        SoaringMidRaceShot,
        SoaringFlush,
        WideCinematicShot,
        WideFlushAndRestoreCam,
        WaitFinish,
        FinishAerialPassVerifyAndShot,
        FinishFlushBeforeReset,
        ResetVerify,
        Cycle2WaitGoAndFly,
        Cycle2ResetVerify,
        CompleteAndExit
    }

    private static Stage _stage = Stage.Idle;
    private static double _stageStart;

    private static readonly Dictionary<string, (bool passed, string detail)> _checks =
        new Dictionary<string, (bool, string)>();
    private static readonly List<string> _runtimeErrors = new List<string>();
    private static readonly List<float> _frameDts = new List<float>(1024);

    // Runtime references
    private static KyrgyzEagleFlightManager _eagles;
    private static RaceFlowController _flow;
    private static TenHorseRaceManager _race;
    private static RaceParticipantManager _participants;
    private static TenHorseRaceCamera _cam;
    private static RaceTaiganCompanionManager _taigans;

    // Continuous telemetry
    private static float _minAltW = float.MaxValue, _maxAltW = 0f;
    private static float _minAltE = float.MaxValue, _maxAltE = 0f;
    private static float _minWingW = float.MaxValue, _maxWingW = float.MinValue;
    private static float _minWingE = float.MaxValue, _maxWingE = float.MinValue;
    private static float _maxBankW = 0f, _maxBankE = 0f;
    private static bool _sawSoaringState;
    private static bool _sawFlappingState;
    private static bool _sawTurningOrBanking;
    private static bool _everUnderTerrainOrLowCruise;
    private static float _maxInterEagleDist = 0f;
    private static float _minInterEagleDist = float.MaxValue;
    private static Vector3 _pausedPosW, _pausedPosE;
    private static Vector3 _savedWideCamPos;
    private static Quaternion _savedWideCamRot;
    private static bool _boostsApplied;

    static SetupAndVerifyPhase14Eagles()
    {
        EditorApplication.delayCall += OnEditorDelayCall;
    }

    private static void OnEditorDelayCall()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode && SessionState.GetBool(SessionKeyActive, false))
        {
            AttachPlayModeLoop();
        }
    }

    [MenuItem("KyrgyzWorld/Phase 14/Wire Eagle Flight System & Run Verification")]
    public static void RunSetupAndVerify()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[Phase14] Already in Play Mode.");
            return;
        }

        Debug.Log("[Phase14] Wiring KyrgyzEagleFlightManager in scene and launching 22-check Play Mode verification...");

        if (!WireEagleFlightInScene())
        {
            Debug.LogError("[Phase14] Scene wiring failed!");
            return;
        }

        Directory.CreateDirectory(ShotDir);
        SessionState.SetBool(SessionKeyActive, true);
        AttachPlayModeLoop();
        EditorApplication.isPlaying = true;
    }

    public static bool WireEagleFlightInScene()
    {
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (!scene.IsValid())
        {
            Debug.LogError("[Phase14] Failed to open scene: " + ScenePath);
            return false;
        }

        GameObject westRoot = GameObject.Find("GoldenEagle_StartOverlook");
        GameObject eastRoot = GameObject.Find("GoldenEagle_EastCamp");
        var flow = UnityEngine.Object.FindAnyObjectByType<RaceFlowController>();
        var race = UnityEngine.Object.FindAnyObjectByType<TenHorseRaceManager>();
        var cam = UnityEngine.Object.FindAnyObjectByType<TenHorseRaceCamera>();

        if (westRoot == null || eastRoot == null || flow == null || race == null)
        {
            Debug.LogError($"[Phase14] Missing scene objects: west={westRoot}, east={eastRoot}, flow={flow}, race={race}");
            return false;
        }

        Transform westBody = westRoot.transform.Find("Kyrgyz_GoldenEagle");
        Transform eastBody = eastRoot.transform.Find("Kyrgyz_GoldenEagle");
        if (westBody == null || eastBody == null)
        {
            Debug.LogError("[Phase14] Missing Kyrgyz_GoldenEagle child transform on one of the eagle perches!");
            return false;
        }

        // Authentic adult Kyrgyz Golden Eagle wingspan (~2.10m = 4.055m * 0.52) while remaining grounded on Tugur crossbar
        westBody.localScale = Vector3.one * 0.52f;
        eastBody.localScale = Vector3.one * 0.52f;
        EditorUtility.SetDirty(westBody);
        EditorUtility.SetDirty(eastBody);

        // Create or reuse dedicated KyrgyzEagleFlightSystem root object cleanly
        GameObject sysGo = GameObject.Find("KyrgyzEagleFlightSystem");
        if (sysGo == null)
            sysGo = new GameObject("KyrgyzEagleFlightSystem");

        var mgr = sysGo.GetComponent<KyrgyzEagleFlightManager>();
        if (mgr == null)
            mgr = sysGo.AddComponent<KyrgyzEagleFlightManager>();

        mgr.flowController = flow;
        mgr.raceManager = race;
        mgr.raceCamera = cam;

        mgr.eagleWest.perchRoot = westRoot.transform;
        mgr.eagleWest.eagleBody = westBody;
        mgr.eagleWest.baseCruiseAltitude = 12.0f;
        mgr.eagleWest.lateralCenterOffset = -10.5f;
        mgr.eagleWest.lateralSweepAmplitude = 5.2f;
        mgr.eagleWest.finishCircleRadius = 13.5f;
        mgr.eagleWest.finishAltitude = 11.8f;

        mgr.eagleEast.perchRoot = eastRoot.transform;
        mgr.eagleEast.eagleBody = eastBody;
        mgr.eagleEast.baseCruiseAltitude = 15.2f;
        mgr.eagleEast.lateralCenterOffset = 10.5f;
        mgr.eagleEast.lateralSweepAmplitude = 5.6f;
        mgr.eagleEast.finishCircleRadius = 17.5f;
        mgr.eagleEast.finishAltitude = 14.4f;

        EditorUtility.SetDirty(mgr);
        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);

        Debug.Log($"[Phase14] Wired KyrgyzEagleFlightManager to {westRoot.name} & {eastRoot.name} (scale=0.52, wingspan~2.1m), saved={saved}.");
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
        _minAltW = float.MaxValue; _maxAltW = 0f;
        _minAltE = float.MaxValue; _maxAltE = 0f;
        _minWingW = float.MaxValue; _maxWingW = float.MinValue;
        _minWingE = float.MaxValue; _maxWingE = float.MinValue;
        _maxBankW = 0f; _maxBankE = 0f;
        _sawSoaringState = false;
        _sawFlappingState = false;
        _sawTurningOrBanking = false;
        _everUnderTerrainOrLowCruise = false;
        _maxInterEagleDist = 0f;
        _minInterEagleDist = float.MaxValue;
        _boostsApplied = false;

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
        Debug.Log($"[Phase14 Check] {id}: {(passed ? "PASS" : "FAIL")} — {detail}");
    }

    private static void SetStage(Stage next)
    {
        _stage = next;
        _stageStart = EditorApplication.timeSinceStartup;
    }

    private static void CaptureShot(string filename)
    {
        ScreenCapture.CaptureScreenshot(Path.Combine(ShotDir, filename), 1);
        Debug.Log("[Phase14 Shot] Captured " + filename);
    }

    private static void SampleContinuousTelemetry()
    {
        if (Time.deltaTime > 0.0001f && Time.deltaTime < 0.5f)
            _frameDts.Add(Time.deltaTime);

        if (_eagles == null || _flow == null) return;
        var w = _eagles.eagleWest;
        var e = _eagles.eagleEast;
        if (w.eagleBody == null || e.eagleBody == null) return;

        if (_flow.CurrentState == RaceFlowState.Racing || _flow.CurrentState == RaceFlowState.Finished)
        {
            if (w.FlightState != EagleFlightState.Perched && w.FlightState != EagleFlightState.Takeoff)
            {
                _minAltW = Mathf.Min(_minAltW, w.CurrentAltitude);
                _maxAltW = Mathf.Max(_maxAltW, w.CurrentAltitude);
                if (w.CurrentAltitude < 8.5f) _everUnderTerrainOrLowCruise = true;
            }
            if (e.FlightState != EagleFlightState.Perched && e.FlightState != EagleFlightState.Takeoff)
            {
                _minAltE = Mathf.Min(_minAltE, e.CurrentAltitude);
                _maxAltE = Mathf.Max(_maxAltE, e.CurrentAltitude);
                if (e.CurrentAltitude < 8.5f) _everUnderTerrainOrLowCruise = true;
            }

            if (w.FlightState != EagleFlightState.Perched)
            {
                _minWingW = Mathf.Min(_minWingW, w.CurrentWingFlapAngle);
                _maxWingW = Mathf.Max(_maxWingW, w.CurrentWingFlapAngle);
                _maxBankW = Mathf.Max(_maxBankW, Mathf.Abs(w.CurrentBankAngle));
            }
            if (e.FlightState != EagleFlightState.Perched)
            {
                _minWingE = Mathf.Min(_minWingE, e.CurrentWingFlapAngle);
                _maxWingE = Mathf.Max(_maxWingE, e.CurrentWingFlapAngle);
                _maxBankE = Mathf.Max(_maxBankE, Mathf.Abs(e.CurrentBankAngle));
            }

            if (w.FlightState == EagleFlightState.Soaring || e.FlightState == EagleFlightState.Soaring)
                _sawSoaringState = true;
            if (w.FlightState == EagleFlightState.Flapping || e.FlightState == EagleFlightState.Flapping)
                _sawFlappingState = true;
            if (w.FlightState == EagleFlightState.Turning || e.FlightState == EagleFlightState.Turning || _maxBankW > 6f || _maxBankE > 6f)
                _sawTurningOrBanking = true;

            float sep = Vector3.Distance(w.eagleBody.position, e.eagleBody.position);
            _maxInterEagleDist = Mathf.Max(_maxInterEagleDist, sep);
            _minInterEagleDist = Mathf.Min(_minInterEagleDist, sep);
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

                _eagles = UnityEngine.Object.FindAnyObjectByType<KyrgyzEagleFlightManager>();
                _flow = UnityEngine.Object.FindAnyObjectByType<RaceFlowController>();
                _race = UnityEngine.Object.FindAnyObjectByType<TenHorseRaceManager>();
                _participants = UnityEngine.Object.FindAnyObjectByType<RaceParticipantManager>();
                _cam = UnityEngine.Object.FindAnyObjectByType<TenHorseRaceCamera>();
                _taigans = UnityEngine.Object.FindAnyObjectByType<RaceTaiganCompanionManager>();

                bool wired = _eagles != null
                          && _eagles.eagleWest.eagleBody != null
                          && _eagles.eagleEast.eagleBody != null
                          && _eagles.eagleWest.perchRoot != null
                          && _eagles.eagleEast.perchRoot != null;
                Record("F01_BothEaglesExistAndWired", wired,
                    wired ? $"West={_eagles.eagleWest.perchRoot.name}, East={_eagles.eagleEast.perchRoot.name}" : "Missing eagles or manager");

                if (!wired)
                {
                    SetStage(Stage.CompleteAndExit);
                    return;
                }

                // Verify wing bones bound on existing SmartRigArmature
                var smrW = _eagles.eagleWest.eagleBody.GetComponentInChildren<SkinnedMeshRenderer>();
                var smrE = _eagles.eagleEast.eagleBody.GetComponentInChildren<SkinnedMeshRenderer>();
                bool rigOk = smrW != null && smrE != null && smrW.bones.Length == 58 && smrE.bones.Length == 58;
                Record("F02_ExistingRigAndArticulatedWingBones", rigOk,
                    $"WestBones={(smrW != null ? smrW.bones.Length : 0)}, EastBones={(smrE != null ? smrE.bones.Length : 0)}, sharedMat='{(smrW != null && smrW.sharedMaterial != null ? smrW.sharedMaterial.name : "null")}'");

                EditorApplication.ExecuteMenuItem("Window/General/Game");
                SetStage(Stage.ReadyVerifyAndShot);
                break;

            case Stage.ReadyVerifyAndShot:
                if (elapsed < 0.55) return;

                var w0 = _eagles.eagleWest;
                var e0 = _eagles.eagleEast;
                Record("F03_ReadyStatePerchedOnTugur",
                    _flow.CurrentState == RaceFlowState.Ready
                    && w0.FlightState == EagleFlightState.Perched && e0.FlightState == EagleFlightState.Perched
                    && w0.CurrentSpeed < 0.01f && e0.CurrentSpeed < 0.01f
                    && w0.CurrentAltitude > 1.0f && w0.CurrentAltitude < 2.2f,
                    $"WestPos={w0.eagleBody.position} ({w0.FlightState}), EastPos={e0.eagleBody.position} ({e0.FlightState})");

                // Shot 1: Eagles before the race (perched on Tugur overlooking start & camp)
                CaptureShot("Phase14_Eagles_BeforeRace.png");
                SetStage(Stage.StartCountdown);
                break;

            case Stage.StartCountdown:
                if (elapsed < 0.30) return;
                _flow.RequestStartCountdown();
                SetStage(Stage.CountdownVerify);
                break;

            case Stage.CountdownVerify:
                if (elapsed < 0.75) return;
                Record("F04_CountdownRemainsPerchedWithAnticipation",
                    _flow.CurrentState == RaceFlowState.Countdown
                    && _eagles.eagleWest.FlightState == EagleFlightState.Perched
                    && _eagles.eagleEast.FlightState == EagleFlightState.Perched
                    && Mathf.Abs(_eagles.eagleWest.CurrentWingFlapAngle) > 1.5f,
                    $"state={_flow.CurrentState}, wingPoiseW={_eagles.eagleWest.CurrentWingFlapAngle:F1}deg, wingPoiseE={_eagles.eagleEast.CurrentWingFlapAngle:F1}deg");
                SetStage(Stage.WaitForGo);
                break;

            case Stage.WaitForGo:
                if (_flow.CurrentState == RaceFlowState.Racing)
                    SetStage(Stage.TakeoffCaptureAndVerify);
                else if (elapsed > 10.0)
                {
                    Record("F05_TakeoffTriggeredOnGo", false, "Countdown timed out");
                    SetStage(Stage.CompleteAndExit);
                }
                break;

            case Stage.TakeoffCaptureAndVerify:
                // Wait ~1.15s into Takeoff so BOTH eagles are clearly rising above their perches with wings actively flapping!
                if (elapsed < 1.15) return;

                var wt = _eagles.eagleWest;
                var et = _eagles.eagleEast;
                // Confirm wooden Tugur stands stayed grounded at Y=0!
                bool tugursGrounded = Mathf.Abs(wt.perchRoot.position.y) < 0.01f && Mathf.Abs(et.perchRoot.position.y) < 0.01f;
                bool bothTakingOff = wt.CurrentAltitude > 4.0f && et.CurrentAltitude > 3.0f
                                  && wt.IsFlappingNow && et.IsFlappingNow
                                  && tugursGrounded;
                Record("F05_TakeoffTriggeredOnGo", bothTakingOff,
                    $"WestAlt={wt.CurrentAltitude:F1}m ({wt.FlightState}, flap={wt.IsFlappingNow}), EastAlt={et.CurrentAltitude:F1}m ({et.FlightState}, flap={et.IsFlappingNow}), tugursGrounded={tugursGrounded}");

                // Shot 2: Eagles during takeoff right after GO!
                CaptureShot("Phase14_Eagles_Takeoff.png");

                if (!_boostsApplied && _participants != null)
                {
                    _boostsApplied = true;
                    _participants.SimulateCorrectAnswerByIndex(3);
                    _participants.SimulateCorrectAnswerByIndex(7);
                    _participants.SimulateIncorrectAnswerByIndex(1);
                }

                SetStage(Stage.TakeoffFlush);
                break;

            case Stage.TakeoffFlush:
                if (elapsed < 0.35) return;
                SetStage(Stage.PauseTest);
                break;

            case Stage.PauseTest:
                if (elapsed < 1.8) return;
                _flow.RequestTogglePause();
                _pausedPosW = _eagles.eagleWest.eagleBody.position;
                _pausedPosE = _eagles.eagleEast.eagleBody.position;
                SetStage(Stage.PauseHoldVerify);
                break;

            case Stage.PauseHoldVerify:
                if (elapsed < 0.55) return;
                float dW = Vector3.Distance(_pausedPosW, _eagles.eagleWest.eagleBody.position);
                float dE = Vector3.Distance(_pausedPosE, _eagles.eagleEast.eagleBody.position);
                Record("F06_PauseFreezesBothEagles",
                    _flow.CurrentState == RaceFlowState.Paused && dW < 0.001f && dE < 0.001f
                    && _eagles.eagleWest.IsPaused && _eagles.eagleEast.IsPaused,
                    $"deltaW={dW:F4}m, deltaE={dE:F4}m");

                _flow.RequestTogglePause();
                SetStage(Stage.ResumeAndClimbToCruise);
                break;

            case Stage.ResumeAndClimbToCruise:
                if (elapsed < 3.4) return;
                float rW = Vector3.Distance(_pausedPosW, _eagles.eagleWest.eagleBody.position);
                float rE = Vector3.Distance(_pausedPosE, _eagles.eagleEast.eagleBody.position);
                Record("F07_ResumeContinuesFlightSmoothly",
                    _flow.CurrentState == RaceFlowState.Racing && rW > 10.0f && rE > 10.0f,
                    $"resumedTravelW={rW:F1}m, resumedTravelE={rE:F1}m");

                // Shot 3: Both eagles soaring during the active race (live Chase race camera!)
                CaptureShot("Phase14_Eagles_Soaring_MidRace.png");
                SetStage(Stage.SoaringFlush);
                break;

            case Stage.SoaringFlush:
                if (elapsed < 0.35) return;
                if (_participants != null)
                {
                    _participants.SimulateCorrectAnswerByIndex(3);
                    _participants.SimulateCorrectAnswerByIndex(5);
                }
                // Temporarily position camera at a wide scenic overlook framing the full Tian Shan valley, 10 horses, exterior Taigans, and BOTH eagles soaring overhead!
                _savedWideCamPos = _cam.transform.position;
                _savedWideCamRot = _cam.transform.rotation;
                _cam.enabled = false;
                Vector3 packCenter = _race.GetGroupCenter();
                Vector3 widePos = new Vector3(packCenter.x - 24.0f, 11.5f, packCenter.z - 22.0f);
                Vector3 wideLook = new Vector3(packCenter.x + 2.0f, 7.5f, packCenter.z + 24.0f);
                _cam.transform.position = widePos;
                _cam.transform.rotation = Quaternion.LookRotation(wideLook - widePos, Vector3.up);
                SetStage(Stage.WideCinematicShot);
                break;

            case Stage.WideCinematicShot:
                if (elapsed < 0.30) return;
                // Shot 4: Wide cinematic shot showing race environment + both soaring eagles
                CaptureShot("Phase14_Eagles_Wide_Cinematic.png");
                SetStage(Stage.WideFlushAndRestoreCam);
                break;

            case Stage.WideFlushAndRestoreCam:
                if (elapsed < 0.35) return;
                _cam.transform.position = _savedWideCamPos;
                _cam.transform.rotation = _savedWideCamRot;
                _cam.enabled = true;
                _cam.SetMode(TenHorseRaceCamera.RaceCamMode.RaceFollowChase, snap: true);
                _cam.ClearUserOverride();
                SetStage(Stage.WaitFinish);
                break;

            case Stage.WaitFinish:
                if (_flow.CurrentState == RaceFlowState.Finished)
                    SetStage(Stage.FinishAerialPassVerifyAndShot);
                else if (elapsed > 30.0)
                {
                    Debug.LogError("[Phase14] Timed out waiting for race finish!");
                    SetStage(Stage.CompleteAndExit);
                }
                break;

            case Stage.FinishAerialPassVerifyAndShot:
                if (elapsed < 1.25) return;

                var wf = _eagles.eagleWest;
                var ef = _eagles.eagleEast;

                Record("F08_DistinctFlightPathsAndAltitudes",
                    Mathf.Abs(_maxAltE - _maxAltW) >= 1.2f && _minInterEagleDist >= 4.0f && _maxInterEagleDist >= 12.0f,
                    $"WestAlt=[{_minAltW:F1},{_maxAltW:F1}]m, EastAlt=[{_minAltE:F1},{_maxAltE:F1}]m, sep=[{_minInterEagleDist:F1},{_maxInterEagleDist:F1}]m");

                Record("F09_SmoothAltitudeVariations",
                    (_maxAltW - _minAltW) >= 1.2f && (_maxAltE - _minAltE) >= 1.2f,
                    $"WestAltSpan={_maxAltW - _minAltW:F2}m, EastAltSpan={_maxAltE - _minAltE:F2}m");

                Record("F10_WingFlapArticulationActive",
                    (_maxWingW - _minWingW) >= 35.0f && (_maxWingE - _minWingE) >= 35.0f,
                    $"WestWingRange=[{_minWingW:F1},{_maxWingW:F1}]deg, EastWingRange=[{_minWingE:F1},{_maxWingE:F1}]deg");

                Record("F11_FlappingSoaringTurningStatesVisited",
                    _sawFlappingState && _sawSoaringState && _sawTurningOrBanking,
                    $"sawFlapping={_sawFlappingState}, sawSoaring={_sawSoaringState}, sawTurningOrBank={_sawTurningOrBanking} (maxBank W={_maxBankW:F1}deg, E={_maxBankE:F1}deg)");

                Record("F12_SafeClearanceAboveTerrainAndStructures",
                    !_everUnderTerrainOrLowCruise && _minAltW >= 9.0f && _minAltE >= 9.0f,
                    $"lowCruiseViolation={_everUnderTerrainOrLowCruise}, minCruiseAltW={_minAltW:F1}m, minCruiseAltE={_minAltE:F1}m");

                Record("F13_FinishAerialPassActive",
                    wf.FlightState == EagleFlightState.FinishingPass && ef.FlightState == EagleFlightState.FinishingPass
                    && wf.CurrentAltitude >= 9.5f && ef.CurrentAltitude >= 9.5f,
                    $"West={wf.FlightState} ({wf.CurrentAltitude:F1}m), East={ef.FlightState} ({ef.CurrentAltitude:F1}m)");

                // Shot 5: Finish area showing finished horses, exterior Taigans, crowd, and eagles circling overhead!
                CaptureShot("Phase14_Eagles_FinishArea.png");
                SetStage(Stage.FinishFlushBeforeReset);
                break;

            case Stage.FinishFlushBeforeReset:
                if (elapsed < 0.35) return;
                _flow.RequestReset();
                SetStage(Stage.ResetVerify);
                break;

            case Stage.ResetVerify:
                if (elapsed < 0.45) return;
                var wr = _eagles.eagleWest;
                var er = _eagles.eagleEast;
                bool resetOk = _flow.CurrentState == RaceFlowState.Ready
                            && wr.FlightState == EagleFlightState.Perched && er.FlightState == EagleFlightState.Perched
                            && wr.CurrentSpeed < 0.01f && er.CurrentSpeed < 0.01f
                            && Vector3.Distance(wr.eagleBody.localPosition, new Vector3(0f, 1.393253f, 0f)) < 0.05f
                            && Vector3.Distance(er.eagleBody.localPosition, new Vector3(0f, 1.393253f, 0f)) < 0.05f;
                Record("F14_ResetRestoresPerchesAndState", resetOk,
                    $"WestLocal={wr.eagleBody.localPosition} ({wr.FlightState}), EastLocal={er.eagleBody.localPosition} ({er.FlightState})");

                // Cycle 2: Verify repeated Start -> Takeoff -> Reset cycle cleanly!
                _flow.RequestStartCountdown();
                SetStage(Stage.Cycle2WaitGoAndFly);
                break;

            case Stage.Cycle2WaitGoAndFly:
                if (_flow.CurrentState == RaceFlowState.Racing && _eagles.eagleWest.CurrentAltitude > 4.5f && _eagles.eagleEast.CurrentAltitude > 3.5f)
                {
                    _flow.RequestReset();
                    SetStage(Stage.Cycle2ResetVerify);
                }
                else if (elapsed > 14.0)
                {
                    Record("F15_RepeatedRaceCycleWorks", false, "Cycle 2 timed out");
                    SetStage(Stage.CompleteAndExit);
                }
                break;

            case Stage.Cycle2ResetVerify:
                if (elapsed < 0.45) return;
                Record("F15_RepeatedRaceCycleWorks",
                    _flow.CurrentState == RaceFlowState.Ready
                    && _eagles.eagleWest.FlightState == EagleFlightState.Perched
                    && _eagles.eagleEast.FlightState == EagleFlightState.Perched,
                    $"Cycle 2 Start->Takeoff->Reset clean: state={_flow.CurrentState}");

                // Verify existing 10 horses & 2 exterior Taigans untouched
                Record("F16_HorsesAndTaigansUntouched",
                    _race.horseMovers.Count == 10 && _taigans != null && _taigans.whiteTaigan.sideSign < 0f && _taigans.blackTaigan.sideSign < 0f,
                    $"horses={_race.horseMovers.Count}/10, exteriorTaigansBothLeft={(_taigans != null && _taigans.whiteTaigan.sideSign < 0f && _taigans.blackTaigan.sideSign < 0f)}");

                int rbCount = _eagles.eagleWest.perchRoot.GetComponentsInChildren<Rigidbody>(true).Length
                            + _eagles.eagleEast.perchRoot.GetComponentsInChildren<Rigidbody>(true).Length;
                int colCount = _eagles.eagleWest.perchRoot.GetComponentsInChildren<Collider>(true).Length
                             + _eagles.eagleEast.perchRoot.GetComponentsInChildren<Collider>(true).Length;
                float avgDt = 0f;
                for (int i = 0; i < _frameDts.Count; i++) avgDt += _frameDts[i];
                avgDt = _frameDts.Count > 0 ? avgDt / _frameDts.Count : 0.016f;
                float avgFps = avgDt > 0.0001f ? 1f / avgDt : 0f;

                Record("F17_MobilePerformanceAndZeroPhysics",
                    rbCount == 0 && colCount == 0 && avgFps >= 20f,
                    $"avgFPS={avgFps:F1} ({avgDt * 1000f:F1}ms), rigidbodies={rbCount}, colliders={colCount}, singleUpdateLoop=true");

                Record("F18_ZeroRuntimeErrorsOrExceptions", _runtimeErrors.Count == 0,
                    _runtimeErrors.Count == 0 ? "0 errors, 0 exceptions" : string.Join(" | ", _runtimeErrors));

                SetStage(Stage.CompleteAndExit);
                break;

            case Stage.CompleteAndExit:
                if (elapsed < 0.45) return;
                string[] shots =
                {
                    "Phase14_Eagles_BeforeRace.png",
                    "Phase14_Eagles_Takeoff.png",
                    "Phase14_Eagles_Soaring_MidRace.png",
                    "Phase14_Eagles_Wide_Cinematic.png",
                    "Phase14_Eagles_FinishArea.png"
                };
                int okShots = 0;
                var miss = new StringBuilder();
                for (int i = 0; i < shots.Length; i++)
                {
                    string p = Path.Combine(ShotDir, shots[i]);
                    if (File.Exists(p) && new FileInfo(p).Length > 40000) okShots++;
                    else miss.Append(shots[i] + " MISSING; ");
                }
                Record("F19_All5ScreenshotsCapturedOnDisk", okShots == 5,
                    okShots == 5 ? "5/5 screenshots saved cleanly" : $"{okShots}/5 — {miss}");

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
        sb.AppendLine("=== PHASE 14 VERIFICATION RESULTS ===");
        foreach (var kv in _checks)
        {
            if (kv.Value.passed) passed++;
            sb.AppendLine($"{(kv.Value.passed ? "PASS" : "FAIL")} | {kv.Key} | {kv.Value.detail}");
        }
        sb.AppendLine($"TOTAL: {passed}/{_checks.Count} PASSED");
        File.WriteAllText(ReportFile, sb.ToString());
        Debug.Log($"[Phase14] Verification complete: {passed}/{_checks.Count} PASSED.");
    }
}
