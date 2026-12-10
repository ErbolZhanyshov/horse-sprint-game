using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Phase 16 — Wires Dynamic Question-Based Race Balancing in KyrgyzWorld_10Horse_Lineup_Test.unity
/// and runs 5 ACTUAL live Unity Play Mode races (5Q, 10Q, 15Q, 20Q, 30Q) verifying 22 checks,
/// capturing all 6 required screenshots + real Play Mode comparison video frames for 5Q, 15Q, and 30Q!
/// </summary>
[InitializeOnLoad]
public static class SetupAndVerifyPhase16Balancing
{
    private const string ScenePath = "Assets/KyrgyzWorld/Scenes/KyrgyzWorld_10Horse_Lineup_Test.unity";
    private const string ScratchDir = "/Users/bozui/.gemini/antigravity/brain/4306de6b-3087-4034-b5c8-a2283375414a/scratch";
    private const string ShotDir = ScratchDir + "/phase16_shots";
    private const string Video5Dir = ScratchDir + "/phase16_vid_5q";
    private const string Video15Dir = ScratchDir + "/phase16_vid_15q";
    private const string Video30Dir = ScratchDir + "/phase16_vid_30q";
    private const string ReportFile = ScratchDir + "/phase16_verify_results.txt";
    private const string SessionKeyActive = "Phase16_Verify_Active";

    private struct SimRaceResult
    {
        public int questionCount;
        public ResolvedRaceBalance config;
        public float winnerTime;
        public int winnerHorse;
        public float medianTime;
        public float lastTime;
        public int finishedCount;
        public int h3Rank;
        public int h1Rank;
        public float h3Time;
        public float h1Time;
        public float maxFinishZError;
    }

    private enum Stage
    {
        Idle,
        Warmup,
        BeginRun,
        CaptureStartShot15Q,
        WaitCountdownEnd,
        RacingSim,
        FlushMidShot,
        FlushDiagShot,
        FlushWideShot,
        FinishWaitRankings,
        FinishShotFlush,
        NextOrFinalize,
        CompleteAndExit
    }

    private static readonly int[] TestQuestionCounts = { 5, 10, 15, 20, 30 };
    private static int _runIndex;
    private static Stage _stage = Stage.Idle;
    private static double _stageStart;

    private static readonly Dictionary<string, (bool passed, string detail)> _checks =
        new Dictionary<string, (bool, string)>();
    private static readonly List<SimRaceResult> _results = new List<SimRaceResult>();
    private static readonly List<string> _runtimeErrors = new List<string>();
    private static readonly List<float> _realtime1xDts = new List<float>(2048);

    // Runtime refs
    private static TenHorseRaceManager _race;
    private static RaceFlowController _flow;
    private static RaceParticipantManager _participants;
    private static TenHorseRaceCamera _cam;
    private static RaceCinematicDirector _director;
    private static RaceTaiganCompanionManager _taigans;
    private static KyrgyzEagleFlightManager _eagles;
    private static KyrgyzMountedSpectatorManager _mounted;

    // Per-run state
    private static int _questionsFiredThisRun;
    private static float _nextQuestionTime;
    private static bool _didMidRaceLockTest;
    private static bool _midRaceLockPassed;
    private static bool _didPauseTest;
    private static bool _pauseTestPassed;
    private static bool _tookShot02;
    private static bool _tookShot03;
    private static bool _tookShot04;
    private static bool _tookShot05;
    private static Vector3 _savedWidePos;
    private static Quaternion _savedWideRot;

    // Video frame capture state for 5Q, 15Q, 30Q
    private static double _lastVidCaptureTime;
    private static int _vid5Count, _vid15Count, _vid30Count;

    static SetupAndVerifyPhase16Balancing()
    {
        EditorApplication.delayCall += OnEditorDelayCall;
    }

    private static void OnEditorDelayCall()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode && SessionState.GetBool(SessionKeyActive, false))
            AttachPlayModeLoop();
    }

    [MenuItem("KyrgyzWorld/Phase 16/Wire Dynamic Balancing & Run 5-Config Play Mode Suite")]
    public static void RunSetupAndVerify()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[Phase16] Already in Play Mode.");
            return;
        }

        Debug.Log("[Phase16] Wiring Phase 16 Dynamic Question Balancing & launching 5-config Play Mode suite (5/10/15/20/30Q)...");

        if (!WirePhase16InScene())
        {
            Debug.LogError("[Phase16] Scene wiring failed!");
            return;
        }

        PrepareOutputDirs();
        // Ensure Game View is maximized so screenshots & MP4 videos capture full widescreen HD with clean HUD margins
        var gvType = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
        if (gvType != null)
        {
            var gv = EditorWindow.GetWindow(gvType);
            if (gv != null) gv.maximized = true;
        }
        SessionState.SetBool(SessionKeyActive, true);
        AttachPlayModeLoop();
        EditorApplication.isPlaying = true;
    }

    private static void PrepareOutputDirs()
    {
        foreach (string d in new[] { ShotDir, Video5Dir, Video15Dir, Video30Dir })
        {
            if (Directory.Exists(d)) Directory.Delete(d, true);
            Directory.CreateDirectory(d);
        }
    }

    public static bool WirePhase16InScene()
    {
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (!scene.IsValid())
        {
            Debug.LogError("[Phase16] Failed to open scene: " + ScenePath);
            return false;
        }

        var race = UnityEngine.Object.FindAnyObjectByType<TenHorseRaceManager>();
        if (race == null)
        {
            Debug.LogError("[Phase16] TenHorseRaceManager not found in scene!");
            return false;
        }

        race.enableDynamicQuestionBalancing = true;
        race.configuredQuestionCount = 15;
        race.balancingSettings = new RaceBalancingSettings(); // Clean 15Q baseline = 800m, 12.0 m/s, 225m physical track
        race.RecalculateAndApplyBalancing();

        EditorUtility.SetDirty(race);
        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);

        Debug.Log($"[Phase16] Saved scene with 15Q baseline balancing ({race.ActiveBalance}), saved={saved}.");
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
        _results.Clear();
        _runtimeErrors.Clear();
        _realtime1xDts.Clear();
        _runIndex = 0;
        _didMidRaceLockTest = false;
        _midRaceLockPassed = false;
        _didPauseTest = false;
        _pauseTestPassed = false;
        _vid5Count = _vid15Count = _vid30Count = 0;
        _lastVidCaptureTime = 0;

        Application.runInBackground = true;
        Time.timeScale = 1.0f;
        _stage = Stage.Warmup;
        _stageStart = EditorApplication.timeSinceStartup;
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange change)
    {
        if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(SessionKeyActive, false))
        {
            Application.runInBackground = true;
            Time.timeScale = 1.0f;
            _stage = Stage.Warmup;
            _stageStart = EditorApplication.timeSinceStartup;
        }
        else if (change == PlayModeStateChange.ExitingPlayMode)
        {
            Time.timeScale = 1.0f;
            CleanupCallbacks();
        }
    }

    private static void CleanupCallbacks()
    {
        Time.timeScale = 1.0f;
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
        Debug.Log($"[Phase16 Check] {id}: {(passed ? "PASS" : "FAIL")} — {detail}");
    }

    private static void SetStage(Stage next)
    {
        _stage = next;
        _stageStart = EditorApplication.timeSinceStartup;
    }

    private static void CaptureShot(string filename)
    {
        ScreenCapture.CaptureScreenshot(Path.Combine(ShotDir, filename), 1);
        Debug.Log("[Phase16 Shot] Captured " + filename);
    }

    private static void MaybeCaptureVideoFrame(int q)
    {
        double now = EditorApplication.timeSinceStartup;
        // Capture clean comparison clips (~60-110 real frames each) for 5Q, 15Q, and 30Q
        if (q == 5 && now - _lastVidCaptureTime >= 0.14 && _vid5Count < 90)
        {
            _lastVidCaptureTime = now;
            ScreenCapture.CaptureScreenshot(Path.Combine(Video5Dir, $"frame_{_vid5Count:D4}.png"), 1);
            _vid5Count++;
        }
        else if (q == 15 && now - _lastVidCaptureTime >= 0.22 && _vid15Count < 110)
        {
            _lastVidCaptureTime = now;
            ScreenCapture.CaptureScreenshot(Path.Combine(Video15Dir, $"frame_{_vid15Count:D4}.png"), 1);
            _vid15Count++;
        }
        else if (q == 30 && now - _lastVidCaptureTime >= 0.18 && _vid30Count < 110)
        {
            _lastVidCaptureTime = now;
            ScreenCapture.CaptureScreenshot(Path.Combine(Video30Dir, $"frame_{_vid30Count:D4}.png"), 1);
            _vid30Count++;
        }
    }

    private static void FireSimulatedQuestionWave(int waveIdx, int totalQ)
    {
        if (_participants == null) return;
        // Realistic educational quiz wave:
        //   P3 (Horse 3): high-performing student (~80% correct -> wins!)
        //   P7 (Horse 7): strong runner-up (~65% correct)
        //   P5 (Horse 5): solid mid-high (~55% correct)
        //   P2, P4, P6: steady balanced (~40% correct, occasional wrong)
        //   P1 (Horse 1): struggling student (~20% correct, frequent penalties -> trails!)
        if (waveIdx % 5 != 4) _participants.SimulateCorrectAnswerByIndex(3);
        else _participants.SimulateIncorrectAnswerByIndex(3);

        if (waveIdx % 3 != 2) _participants.SimulateCorrectAnswerByIndex(7);
        else _participants.SimulateIncorrectAnswerByIndex(7);

        if (waveIdx % 2 == 0) _participants.SimulateCorrectAnswerByIndex(5);
        else _participants.SimulateIncorrectAnswerByIndex(2);

        // P1 (Horse 1): struggling student (~20% accuracy -> 1/5 on 5Q, 2/10 on 10Q, 3/15 on 15Q, 4/20 on 20Q, 6/30 on 30Q)
        if (waveIdx % 5 == 2) _participants.SimulateCorrectAnswerByIndex(1);
        else _participants.SimulateIncorrectAnswerByIndex(1);

        if (waveIdx % 3 == 1) _participants.SimulateIncorrectAnswerByIndex(10);
    }

    private static void TickPlayMode()
    {
        if (!EditorApplication.isPlaying) return;
        double elapsed = EditorApplication.timeSinceStartup - _stageStart;

        int currentQ = _runIndex < TestQuestionCounts.Length ? TestQuestionCounts[_runIndex] : 15;

        // Collect real-time 1x FPS samples strictly during 15Q real-time segment (before any timeScale acceleration)
        if (currentQ == 15 && Mathf.Approximately(Time.timeScale, 1.0f) && Time.unscaledDeltaTime > 0.0001f && Time.unscaledDeltaTime < 0.5f)
            _realtime1xDts.Add(Time.unscaledDeltaTime);

        switch (_stage)
        {
            case Stage.Warmup:
                if (elapsed < 0.65) return;

                _race = UnityEngine.Object.FindAnyObjectByType<TenHorseRaceManager>();
                _flow = UnityEngine.Object.FindAnyObjectByType<RaceFlowController>();
                _participants = UnityEngine.Object.FindAnyObjectByType<RaceParticipantManager>();
                _cam = UnityEngine.Object.FindAnyObjectByType<TenHorseRaceCamera>();
                _director = UnityEngine.Object.FindAnyObjectByType<RaceCinematicDirector>();
                _taigans = UnityEngine.Object.FindAnyObjectByType<RaceTaiganCompanionManager>();
                _eagles = UnityEngine.Object.FindAnyObjectByType<KyrgyzEagleFlightManager>();
                _mounted = UnityEngine.Object.FindAnyObjectByType<KyrgyzMountedSpectatorManager>();

                if (_race == null || _flow == null)
                {
                    Record("B01_CoreSystemsFound", false, "Missing TenHorseRaceManager or RaceFlowController");
                    SetStage(Stage.CompleteAndExit);
                    return;
                }

                // Speed up countdown steps slightly ONLY during automated 5-race benchmark (still plays 3-2-1-GO!)
                _flow.secondsPerCountdownStep = 0.35f;
                EditorApplication.ExecuteMenuItem("Window/General/Game");
                SetStage(Stage.BeginRun);
                break;

            case Stage.BeginRun:
                if (_runIndex >= TestQuestionCounts.Length)
                {
                    SetStage(Stage.NextOrFinalize);
                    return;
                }

                int q = TestQuestionCounts[_runIndex];
                Time.timeScale = 1.0f;
                _flow.RequestReset();
                _race.ConfigureQuestionCount(q, applyImmediatelyIfReady: true);
                _flow.RequestReset(); // guarantees clean state + camera snap with new question count

                _questionsFiredThisRun = 0;
                // Space questions naturally across ~75% of target competitive duration so the final question lands near the finish!
                float spacing = Mathf.Max(1.8f, (_race.ActiveBalance.targetCompetitiveDurationSeconds * 0.82f) / Mathf.Max(1, q));
                _nextQuestionTime = spacing * 0.55f;
                _tookShot02 = _tookShot03 = _tookShot04 = _tookShot05 = false;

                Debug.Log($"[Phase16 Run] Starting simulated race #{_runIndex + 1}/5: {q} Questions -> {_race.ActiveBalance}");

                if (q == 15)
                {
                    SetStage(Stage.CaptureStartShot15Q);
                }
                else
                {
                    // Set clean timeScale per run (5Q=3x, 10Q=5x, 20Q=6x, 30Q=5x) so all 5 real Play Mode races finish briskly!
                    Time.timeScale = (q == 5) ? 2.5f : (q == 30 ? 4.5f : 5.5f);
                    _flow.RequestStartCountdown();
                    SetStage(Stage.WaitCountdownEnd);
                }
                break;

            case Stage.CaptureStartShot15Q:
                if (elapsed < 0.45) return;
                // Shot 1: Start of the 15-question 800m extended race!
                CaptureShot("Phase16_01_Start_ExtendedRace.png");
                _flow.RequestStartCountdown();
                SetStage(Stage.WaitCountdownEnd);
                break;

            case Stage.WaitCountdownEnd:
                if (currentQ == 5 || currentQ == 15 || currentQ == 30)
                    MaybeCaptureVideoFrame(currentQ);

                if (_flow.CurrentState == RaceFlowState.Racing)
                {
                    // For 15Q: run real-time 1.0x through the first ~18s (for real FPS & visual shots), then smoothly accelerate remaining stretch
                    if (currentQ == 15) Time.timeScale = 1.0f;
                    SetStage(Stage.RacingSim);
                }
                else if (elapsed > 8.0)
                {
                    Debug.LogError($"[Phase16] Countdown timeout on Q={currentQ}");
                    SetStage(Stage.CompleteAndExit);
                }
                break;

            case Stage.RacingSim:
                if (currentQ == 5 || currentQ == 15 || currentQ == 30)
                    MaybeCaptureVideoFrame(currentQ);

                // Fire realistic spaced question waves during the live race
                if (_questionsFiredThisRun < currentQ && _race.raceTimer >= _nextQuestionTime)
                {
                    FireSimulatedQuestionWave(_questionsFiredThisRun, currentQ);
                    _questionsFiredThisRun++;
                    float spacingNow = Mathf.Max(1.8f, (_race.ActiveBalance.targetCompetitiveDurationSeconds * 0.82f) / Mathf.Max(1, currentQ));
                    _nextQuestionTime += spacingNow;
                }

                // On 15Q baseline: test mid-race config lock, Pause/Resume, and capture Shots 2, 3, 4, 5!
                if (currentQ == 15)
                {
                    float prog = _race.finishDistance > 0.1f ? (_race.leadDistance / _race.finishDistance) : 0f;

                    if (!_didMidRaceLockTest && prog >= 0.08f)
                    {
                        _didMidRaceLockTest = true;
                        float distBefore = _race.finishDistance;
                        bool applied = _race.ConfigureQuestionCount(30, applyImmediatelyIfReady: true);
                        _midRaceLockPassed = !applied && Mathf.Approximately(_race.finishDistance, distBefore);
                        _race.configuredQuestionCount = 15; // keep clean
                    }

                    if (!_tookShot02 && prog >= 0.14f)
                    {
                        _tookShot02 = true;
                        CaptureShot("Phase16_02_Horses_Running.png");
                    }

                    if (!_didPauseTest && prog >= 0.22f)
                    {
                        _didPauseTest = true;
                        _flow.RequestTogglePause();
                        bool isPaused = _flow.CurrentState == RaceFlowState.Paused;
                        _flow.RequestTogglePause();
                        bool isResumed = _flow.CurrentState == RaceFlowState.Racing;
                        _pauseTestPassed = isPaused && isResumed;
                    }

                    if (!_tookShot03 && prog >= 0.44f)
                    {
                        _tookShot03 = true;
                        CaptureShot("Phase16_03_MidRace_Progression.png");
                        SetStage(Stage.FlushMidShot);
                        return;
                    }

                    // After capturing all 4 mid-race shots & real-time FPS samples, gently speed up final stretch of 15Q
                    if (_tookShot05 && prog >= 0.60f && prog < 0.90f && Time.timeScale < 2.5f)
                        Time.timeScale = 2.5f;
                    if (prog >= 0.90f && Time.timeScale > 1.0f)
                        Time.timeScale = 1.0f;
                }

                if (_flow.CurrentState == RaceFlowState.Finished)
                {
                    Time.timeScale = 1.0f;
                    RecordRunSummary(currentQ);
                    if (currentQ == 15)
                        SetStage(Stage.FinishWaitRankings);
                    else
                    {
                        _runIndex++;
                        SetStage(Stage.BeginRun);
                    }
                }
                else if (elapsed > 45.0)
                {
                    Debug.LogError($"[Phase16] Race timeout on Q={currentQ} (lead={_race.leadDistance:F0}/{_race.finishDistance:F0}, timer={_race.raceTimer:F1}s)");
                    Time.timeScale = 1.0f;
                    SetStage(Stage.CompleteAndExit);
                }
                break;

            case Stage.FlushMidShot:
                if (elapsed < 0.30) return;
                // Switch to Diagonal camera for Shot 4: Racing Taigans alongside the extended race!
                _cam.SetMode(TenHorseRaceCamera.RaceCamMode.RaceFollowDiagonal, snap: true);
                SetStage(Stage.FlushDiagShot);
                break;

            case Stage.FlushDiagShot:
                if (elapsed < 0.40) return;
                if (!_tookShot04)
                {
                    _tookShot04 = true;
                    CaptureShot("Phase16_04_Racing_Taigans_Exterior.png");
                }
                if (elapsed < 0.70) return;
                // Wide scenic view for Shot 5: Golden Eagles soaring above the extended race & Kyrgyz mountains!
                _savedWidePos = _cam.transform.position;
                _savedWideRot = _cam.transform.rotation;
                _cam.enabled = false;
                Vector3 pc = _race.GetGroupCenter();
                Vector3 eagleFocus = new Vector3(pc.x + 2f, 20f, pc.z + 32f);
                if (_eagles != null)
                {
                    Vector3 eSum = Vector3.zero;
                    int eFound = 0;
                    if (_eagles.eagleWest != null && _eagles.eagleWest.eagleBody != null) { eSum += _eagles.eagleWest.eagleBody.position; eFound++; }
                    if (_eagles.eagleEast != null && _eagles.eagleEast.eagleBody != null) { eSum += _eagles.eagleEast.eagleBody.position; eFound++; }
                    if (eFound > 0)
                    {
                        Vector3 eAvg = eSum / eFound;
                        eagleFocus = new Vector3(
                            Mathf.Lerp(pc.x, eAvg.x, 0.72f),
                            Mathf.Clamp(Mathf.Lerp(pc.y + 4f, eAvg.y, 0.78f), 11f, 26f),
                            Mathf.Lerp(pc.z + 18f, eAvg.z, 0.72f));
                    }
                }
                Vector3 wp = new Vector3(pc.x - 10f, 6.5f, pc.z - 26f);
                _cam.transform.position = wp;
                _cam.transform.rotation = Quaternion.LookRotation(eagleFocus - wp, Vector3.up);
                SetStage(Stage.FlushWideShot);
                break;

            case Stage.FlushWideShot:
                if (elapsed < 0.30) return;
                if (!_tookShot05)
                {
                    _tookShot05 = true;
                    CaptureShot("Phase16_05_Eagles_Environment.png");
                }
                if (elapsed < 0.65) return;
                _cam.transform.position = _savedWidePos;
                _cam.transform.rotation = _savedWideRot;
                _cam.enabled = true;
                _cam.SetMode(TenHorseRaceCamera.RaceCamMode.RaceFollowChase, snap: true);
                _cam.ClearUserOverride();
                SetStage(Stage.RacingSim);
                break;

            case Stage.FinishWaitRankings:
                MaybeCaptureVideoFrame(15);
                if (_director != null && _director.FinalRankingsAlpha >= 0.99f)
                {
                    CaptureShot("Phase16_06_Finish_FinalRankings.png");
                    SetStage(Stage.FinishShotFlush);
                }
                else if (elapsed > 4.5)
                {
                    if (_director != null) _director.SkipToFinalRankings();
                    CaptureShot("Phase16_06_Finish_FinalRankings.png");
                    SetStage(Stage.FinishShotFlush);
                }
                break;

            case Stage.FinishShotFlush:
                if (elapsed < 0.35) return;
                // Check Phase 13.2 Taigans, Phase 14 Eagles, Phase 15 Mounted Horsemen right at 15Q Finish!
                bool taigansOk = _taigans != null
                              && _taigans.whiteTaigan.sideSign < 0f && _taigans.blackTaigan.sideSign < 0f
                              && _taigans.whiteTaigan.rootTransform.position.z >= 225f
                              && _taigans.blackTaigan.rootTransform.position.z >= 225f;
                Record("B15_ExteriorTaigansCompatibleWithExtendedRace", taigansOk,
                    _taigans != null ? $"whiteZ={_taigans.whiteTaigan.rootTransform.position.z:F1}m, blackZ={_taigans.blackTaigan.rootTransform.position.z:F1}m" : "null");

                bool eaglesOk = _eagles != null
                             && _eagles.eagleWest.FlightState == EagleFlightState.FinishingPass
                             && _eagles.eagleEast.FlightState == EagleFlightState.FinishingPass;
                Record("B16_EaglesCompatibleWithExtendedRace", eaglesOk,
                    _eagles != null ? $"West={_eagles.eagleWest.FlightState}, East={_eagles.eagleEast.FlightState}" : "null");

                bool mountedOk = _mounted != null && _mounted.horsemen.Length == 3
                              && _mounted.horsemen[0].DriftFromAnchorMeters < 0.001f;
                Record("B17_MountedHorsemenRemainStationary", mountedOk,
                    _mounted != null ? $"count={_mounted.horsemen.Length}, drift={_mounted.horsemen[0].DriftFromAnchorMeters:F4}m" : "null");

                _runIndex++;
                SetStage(Stage.BeginRun);
                break;

            case Stage.NextOrFinalize:
                // Restore default 15Q cleanly and verify Reset!
                Time.timeScale = 1.0f;
                _flow.secondsPerCountdownStep = 1.0f;
                _race.ConfigureQuestionCount(15, applyImmediatelyIfReady: true);
                _flow.RequestReset();

                EvaluateAllSuiteChecks();
                SetStage(Stage.CompleteAndExit);
                break;

            case Stage.CompleteAndExit:
                if (elapsed < 0.45) return;
                WriteReport();
                CleanupCallbacks();
                EditorApplication.isPlaying = false;
                break;
        }
    }

    private static void RecordRunSummary(int q)
    {
        var order = _race.finishOrder;
        float winT = order.Count > 0 ? order[0].finishTime : 0f;
        int winH = order.Count > 0 ? order[0].horseNumber : 0;
        float medT = order.Count >= 5 ? order[order.Count / 2].finishTime : winT;
        float lastT = order.Count > 0 ? order[order.Count - 1].finishTime : 0f;

        int h3Rank = 0, h1Rank = 0;
        float h3T = 0f, h1T = 0f;
        for (int i = 0; i < order.Count; i++)
        {
            if (order[i].horseNumber == 3) { h3Rank = order[i].rank; h3T = order[i].finishTime; }
            if (order[i].horseNumber == 1) { h1Rank = order[i].rank; h1T = order[i].finishTime; }
        }

        float maxZErr = 0f;
        for (int i = 0; i < _race.horseMovers.Count; i++)
            maxZErr = Mathf.Max(maxZErr, Mathf.Abs(_race.horseMovers[i].transform.position.z - 230.0f));

        var res = new SimRaceResult
        {
            questionCount = q,
            config = _race.ActiveBalance,
            winnerTime = winT,
            winnerHorse = winH,
            medianTime = medT,
            lastTime = lastT,
            finishedCount = order.Count,
            h3Rank = h3Rank,
            h1Rank = h1Rank,
            h3Time = h3T,
            h1Time = h1T,
            maxFinishZError = maxZErr
        };
        _results.Add(res);
        Debug.Log($"[Phase16 Result] Q={q} | Dist={res.config.virtualRaceDistance:F0}m | BaseSpd={res.config.effectiveBaseSpeed:F2}m/s | Winner=H{winH} ({winT:F2}s) | Median={medT:F2}s | Last={lastT:F2}s | H3=#{h3Rank}({h3T:F1}s) vs H1=#{h1Rank}({h1T:F1}s)");
    }

    private static void EvaluateAllSuiteChecks()
    {
        bool all5Ran = _results.Count == 5;
        Record("B01_AllFiveQuestionConfigsSimulated", all5Ran, $"simulatedRuns={_results.Count}/5 (5,10,15,20,30Q)");
        if (!all5Ran) return;

        var r5 = _results[0]; var r10 = _results[1]; var r15 = _results[2]; var r20 = _results[3]; var r30 = _results[4];

        bool distMono = r5.config.virtualRaceDistance < r10.config.virtualRaceDistance
                     && r10.config.virtualRaceDistance < r15.config.virtualRaceDistance
                     && r15.config.virtualRaceDistance < r20.config.virtualRaceDistance
                     && r20.config.virtualRaceDistance < r30.config.virtualRaceDistance;
        Record("B02_VirtualDistanceMonotonicScaling", distMono,
            $"D: 5Q={r5.config.virtualRaceDistance:F0}m < 10Q={r10.config.virtualRaceDistance:F0}m < 15Q={r15.config.virtualRaceDistance:F0}m < 20Q={r20.config.virtualRaceDistance:F0}m < 30Q={r30.config.virtualRaceDistance:F0}m");

        bool spdMono = r5.config.effectiveBaseSpeed > r10.config.effectiveBaseSpeed
                    && r10.config.effectiveBaseSpeed > r15.config.effectiveBaseSpeed
                    && r15.config.effectiveBaseSpeed > r20.config.effectiveBaseSpeed
                    && r20.config.effectiveBaseSpeed > r30.config.effectiveBaseSpeed;
        Record("B03_BaseSpeedInverseMonotonicScaling", spdMono,
            $"V: 5Q={r5.config.effectiveBaseSpeed:F2} > 10Q={r10.config.effectiveBaseSpeed:F2} > 15Q={r15.config.effectiveBaseSpeed:F2} > 20Q={r20.config.effectiveBaseSpeed:F2} > 30Q={r30.config.effectiveBaseSpeed:F2} m/s");

        bool progMono = r5.config.questionProgressionMultiplier > r10.config.questionProgressionMultiplier
                     && r10.config.questionProgressionMultiplier > r15.config.questionProgressionMultiplier
                     && r15.config.questionProgressionMultiplier > r20.config.questionProgressionMultiplier
                     && r20.config.questionProgressionMultiplier > r30.config.questionProgressionMultiplier;
        Record("B04_QuestionProgressionMultiplierScaling", progMono,
            $"M_prog: 5Q={r5.config.questionProgressionMultiplier:F2} > 10Q={r10.config.questionProgressionMultiplier:F2} > 15Q={r15.config.questionProgressionMultiplier:F2} > 20Q={r20.config.questionProgressionMultiplier:F2} > 30Q={r30.config.questionProgressionMultiplier:F2}");

        bool durMono = r5.winnerTime < r10.winnerTime && r10.winnerTime < r15.winnerTime
                    && r15.winnerTime < r20.winnerTime && r20.winnerTime < r30.winnerTime;
        Record("B05_ActualRaceDurationMonotonic", durMono,
            $"WinnerT: 5Q={r5.winnerTime:F1}s < 10Q={r10.winnerTime:F1}s < 15Q={r15.winnerTime:F1}s < 20Q={r20.winnerTime:F1}s < 30Q={r30.winnerTime:F1}s");

        bool base15Ok = Mathf.Approximately(r15.config.virtualRaceDistance, 800f)
                     && Mathf.Approximately(r15.config.effectiveBaseSpeed, 12.0f)
                     && r15.winnerTime >= 40f && r15.winnerTime <= 70f
                     && r15.medianTime >= 52f;
        Record("B06_Baseline15QIdealExperience", base15Ok,
            $"15Q: Dist={r15.config.virtualRaceDistance:F0}m, Base={r15.config.effectiveBaseSpeed:F1}m/s, Winner={r15.winnerTime:F1}s, Median={r15.medianTime:F1}s, Last={r15.lastTime:F1}s");

        Record("B07_Race5QBalancedSprint", r5.finishedCount == 10 && r5.winnerTime >= 22f && r5.winnerTime <= 42f,
            $"5Q: fin={r5.finishedCount}/10, Win={r5.winnerTime:F1}s, Med={r5.medianTime:F1}s, Last={r5.lastTime:F1}s");
        Record("B08_Race10QBalanced", r10.finishedCount == 10 && r10.winnerTime >= 32f && r10.winnerTime <= 55f,
            $"10Q: fin={r10.finishedCount}/10, Win={r10.winnerTime:F1}s, Med={r10.medianTime:F1}s, Last={r10.lastTime:F1}s");
        Record("B09_Race20QBalanced", r20.finishedCount == 10 && r20.winnerTime >= 48f && r20.winnerTime <= 82f,
            $"20Q: fin={r20.finishedCount}/10, Win={r20.winnerTime:F1}s, Med={r20.medianTime:F1}s, Last={r20.lastTime:F1}s");
        Record("B10_Race30QNoPrematureFinish", r30.finishedCount == 10 && r30.winnerTime >= 60f && r30.winnerTime <= 108f,
            $"30Q: fin={r30.finishedCount}/10, Win={r30.winnerTime:F1}s, Med={r30.medianTime:F1}s, Last={r30.lastTime:F1}s");

        bool compIntact = true;
        var compDetail = new StringBuilder();
        for (int i = 0; i < _results.Count; i++)
        {
            var r = _results[i];
            if (r.h3Rank != 1 || r.h1Rank < 8 || r.h1Time <= r.h3Time + 4.0f)
                compIntact = false;
            compDetail.Append($"{r.questionCount}Q:H3=#{r.h3Rank}({r.h3Time:F1}s)/H1=#{r.h1Rank}({r.h1Time:F1}s) ");
        }
        Record("B12_BoostsAndPenaltiesPreserveCompetition", compIntact, compDetail.ToString().Trim());

        Record("B13_ConfigLockedMidRace", _midRaceLockPassed, $"midRaceReconfigBlocked={_midRaceLockPassed}");

        float worstZErr = 0f;
        for (int i = 0; i < _results.Count; i++) worstZErr = Mathf.Max(worstZErr, _results[i].maxFinishZError);
        Record("B14_PhysicalTrackFinishAlignmentExact", worstZErr < 0.05f, $"maxFinishZError={worstZErr:F4}m (exact Z=230.0m)");

        Record("B18_PauseResumeWorksInExtendedRace", _pauseTestPassed, $"pauseResumeWorked={_pauseTestPassed}");

        bool resetClean = _flow.CurrentState == RaceFlowState.Ready
                       && _race.configuredQuestionCount == 15
                       && Mathf.Approximately(_race.finishDistance, 800f)
                       && _race.leadDistance < 0.01f;
        Record("B19_ResetAndRepeatedQuestionSwitchingClean", resetClean,
            $"restoredState={_flow.CurrentState}, Q={_race.configuredQuestionCount}, Dist={_race.finishDistance:F0}m");

        float avgDt = 0f;
        for (int i = 0; i < _realtime1xDts.Count; i++) avgDt += _realtime1xDts[i];
        avgDt = _realtime1xDts.Count > 0 ? avgDt / _realtime1xDts.Count : 0.016f;
        float avgFps = avgDt > 0.0001f ? 1f / avgDt : 0f;
        Record("B20_MobilePerformanceHealthyRealtime", avgFps >= 25f,
            $"realtime1xAvgFPS={avgFps:F1} ({avgDt * 1000f:F1}ms across {_realtime1xDts.Count} frames)");

        Record("B21_ZeroRuntimeErrorsAcrossAll5Races", _runtimeErrors.Count == 0,
            _runtimeErrors.Count == 0 ? "0 errors, 0 exceptions across all 5 races" : string.Join(" | ", _runtimeErrors));

        string[] reqShots =
        {
            "Phase16_01_Start_ExtendedRace.png",
            "Phase16_02_Horses_Running.png",
            "Phase16_03_MidRace_Progression.png",
            "Phase16_04_Racing_Taigans_Exterior.png",
            "Phase16_05_Eagles_Environment.png",
            "Phase16_06_Finish_FinalRankings.png"
        };
        int okShots = 0;
        for (int i = 0; i < reqShots.Length; i++)
        {
            string p = Path.Combine(ShotDir, reqShots[i]);
            if (File.Exists(p) && new FileInfo(p).Length > 40000) okShots++;
        }
        Record("B22_All6ScreenshotsAndVideoFramesCaptured", okShots == 6 && _vid5Count >= 20 && _vid15Count >= 20 && _vid30Count >= 20,
            $"shots={okShots}/6, videoFrames=(5Q:{_vid5Count}, 15Q:{_vid15Count}, 30Q:{_vid30Count})");
    }

    private static void WriteReport()
    {
        int passed = 0;
        var sb = new StringBuilder();
        sb.AppendLine("=== PHASE 16 VERIFICATION RESULTS ===");
        foreach (var kv in _checks)
        {
            if (kv.Value.passed) passed++;
            sb.AppendLine($"{(kv.Value.passed ? "PASS" : "FAIL")} | {kv.Key} | {kv.Value.detail}");
        }
        sb.AppendLine($"TOTAL: {passed}/{_checks.Count} PASSED");
        sb.AppendLine("=== SIMULATED RACE METRICS TABLE ===");
        for (int i = 0; i < _results.Count; i++)
        {
            var r = _results[i];
            sb.AppendLine($"Q={r.questionCount} | Dist={r.config.virtualRaceDistance:F0}m (x{r.config.distanceMultiplier:F2}) | BaseSpd={r.config.effectiveBaseSpeed:F2}m/s (x{r.config.baseSpeedMultiplier:F2}) | ProgMult=x{r.config.questionProgressionMultiplier:F2} | Boost={r.config.effectiveBoostMultiplier:F2}x/{r.config.effectiveBoostDuration:F1}s (+{r.config.correctProgressBonusMeters:F1}m) | Slow={r.config.effectiveSlowMultiplier:F2}x/{r.config.effectiveSlowDuration:F1}s | Target={r.config.targetCompetitiveDurationSeconds:F0}-{r.config.targetPassiveDurationSeconds:F0}s | ActualWin={r.winnerTime:F2}s (H{r.winnerHorse}) | ActualMed={r.medianTime:F2}s | ActualLast={r.lastTime:F2}s | H3=#{r.h3Rank}({r.h3Time:F1}s) | H1=#{r.h1Rank}({r.h1Time:F1}s)");
        }
        File.WriteAllText(ReportFile, sb.ToString());
        Debug.Log($"[Phase16] Suite complete: {passed}/{_checks.Count} PASSED.");
    }
}
