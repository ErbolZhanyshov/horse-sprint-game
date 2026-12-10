using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Phase 12 — Scene Wiring + 28-Check Live Play Mode Verifier & Media Capture
/// for KyrgyzWorld_10Horse_Lineup_Test.unity.
///
/// Triggered explicitly via menu item or scratch flag file `phase12_run.flag` (auto-deleted on start).
/// </summary>
[InitializeOnLoad]
public static class SetupAndVerifyPhase12Cinematic
{
    private const string ScenePath = "Assets/KyrgyzWorld/Scenes/KyrgyzWorld_10Horse_Lineup_Test.unity";
    private const string ScratchDir = "/Users/bozui/.gemini/antigravity/brain/4306de6b-3087-4034-b5c8-a2283375414a/scratch";
    private const string FlagFile = ScratchDir + "/phase12_run.flag";
    private const string ShotDir = ScratchDir + "/phase12_shots";
    private const string VideoFrameDir = ScratchDir + "/phase12_video_frames";
    private const string ReportFile = ScratchDir + "/phase12_verify_results.txt";
    private const string SessionKeyActive = "Phase12_Verify_Active"; // pass 2

    private enum Stage
    {
        Idle,
        ReadyWarmup,
        ReadyInspectAndShot,
        CountdownStart,
        CountdownCapture3,
        CountdownWaitGo,
        RaceLaunchCaptureGo,
        RacingBoostsAndAtmosphere,
        RacingCaptureCrowdShot,
        RacingSwitchToDiag,
        RacingSwitchDiagAndDustShot,
        RacingRestoreChaseAndFinish,
        FinishWaitAll10,
        FinishSpotlightCapture,
        FinishWaitRankingsFade,
        FinishRankingsCapture,
        FinishRankingsFlushBeforeReset,
        VerifyReset,
        CompleteAndExit
    }

    private static Stage _stage = Stage.Idle;
    private static double _stageStart;
    private static double _lastVideoFrameTime;
    private static int _videoFrameCount;
    private static bool _captureVideoFrames = true;

    private static readonly Dictionary<string, (bool passed, string detail)> _checks =
        new Dictionary<string, (bool, string)>();
    private static readonly List<string> _runtimeErrors = new List<string>();
    private static readonly List<float> _frameDts = new List<float>(1024);

    // Runtime references
    private static RaceCinematicDirector _director;
    private static RaceFlowController _flow;
    private static TenHorseRaceManager _race;
    private static RaceParticipantManager _participants;
    private static TenHorseRaceCamera _cam;
    private static TenHorseCompetitionHUD _hud;
    private static KyrgyzCrowdManager _crowd;
    private static HorseDustEffectController[] _dustControllers;

    // Telemetry captured across lifecycle
    private static float _anticipationAt3;
    private static float _anticipationAt1;
    private static float _maxRacingIntensity;
    private static float _maxBoostDustRate;
    private static float _minSlowDustRate = float.MaxValue;
    private static float _maxDustY = float.MinValue;
    private static int _maxDustParticlesAnyHorse;
    private static int _maxTotalDustParticles;
    private static int _maxActiveCrowdAnimators;
    private static bool _sawCulledCrowdAnimators;
    private static bool _sawFinalStretch;
    private static bool _camCycleWorked;
    private static bool _elderViolation;
    private static string _elderViolationReason = "";
    private static float _elderMinY = float.MaxValue;
    private static float _elderMaxY = float.MinValue;
    private static int _elderCount;
    private static bool _sawSpotlightActive;
    private static float _spotlightStartRankAlpha = 1f;
    private static string _finishCamPhase = "";
    private static float _finishCamY;
    private static int _winnerHorseObserved;
    private static float _winnerTimeObserved;
    private static bool _boostsApplied;

    static SetupAndVerifyPhase12Cinematic()
    {
        EditorApplication.delayCall += OnEditorDelayCall;
    }

    private static void OnEditorDelayCall()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            if (SessionState.GetBool(SessionKeyActive, false))
            {
                AttachPlayModeLoop();
            }
            return;
        }

        if (File.Exists(FlagFile))
        {
            try { File.Delete(FlagFile); } catch { }
            RunWireAndVerify();
        }
    }

    [MenuItem("KyrgyzWorld/Phase 12/Wire Scene & Run 28-Check Verification")]
    public static void RunWireAndVerify()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[Phase12] Already in Play Mode.");
            return;
        }

        Debug.Log("[Phase12] Starting Scene Wiring + 28-Check Live Play Mode Verification...");

        if (!WirePhase12InScene())
        {
            Debug.LogError("[Phase12] Scene wiring failed! Aborting verification.");
            return;
        }

        Directory.CreateDirectory(ShotDir);
        if (Directory.Exists(VideoFrameDir))
            Directory.Delete(VideoFrameDir, true);
        Directory.CreateDirectory(VideoFrameDir);

        SessionState.SetBool(SessionKeyActive, true);
        EditorApplication.isPlaying = true;
    }

    public static bool WirePhase12InScene()
    {
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (!scene.IsValid())
        {
            Debug.LogError("[Phase12] Could not open scene: " + ScenePath);
            return false;
        }

        var flow = UnityEngine.Object.FindAnyObjectByType<RaceFlowController>();
        var race = UnityEngine.Object.FindAnyObjectByType<TenHorseRaceManager>();
        var participants = UnityEngine.Object.FindAnyObjectByType<RaceParticipantManager>();
        var cam = UnityEngine.Object.FindAnyObjectByType<TenHorseRaceCamera>();
        var hud = UnityEngine.Object.FindAnyObjectByType<TenHorseCompetitionHUD>();
        var crowd = UnityEngine.Object.FindAnyObjectByType<KyrgyzCrowdManager>();

        if (flow == null || race == null || cam == null || hud == null || crowd == null)
        {
            Debug.LogError("[Phase12] Missing required scene components for wiring.");
            return false;
        }

        GameObject host = flow.gameObject;
        var director = host.GetComponent<RaceCinematicDirector>();
        if (director == null)
            director = host.AddComponent<RaceCinematicDirector>();

        // Ensure optional silent AudioSource exists on host for future real AudioClip slots (never plays without clip)
        AudioSource cueSrc = host.GetComponent<AudioSource>();
        if (cueSrc == null)
            cueSrc = host.AddComponent<AudioSource>();
        cueSrc.playOnAwake = false;
        cueSrc.loop = false;
        cueSrc.spatialBlend = 0f;
        cueSrc.clip = null;

        director.flowController = flow;
        director.raceManager = race;
        director.participantManager = participants;
        director.raceCamera = cam;
        director.competitionHud = hud;
        director.crowdManager = crowd;
        director.colorConfig = hud.colorConfig;
        director.cueAudioSource = cueSrc;
        director.launchPulseDuration = 0.95f;
        director.winnerSpotlightDuration = 1.85f;
        director.finalRankingsFadeDuration = 0.55f;
        director.finalStretchThreshold01 = 0.70f;

        cam.flowController = flow;
        cam.cinematicDirector = director;
        cam.enableCinematicFraming = true;

        hud.cinematicDirector = director;

        EditorUtility.SetDirty(director);
        EditorUtility.SetDirty(cam);
        EditorUtility.SetDirty(hud);
        EditorUtility.SetDirty(host);
        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);

        Debug.Log($"[Phase12] Wired RaceCinematicDirector onto '{host.name}', saved={saved}.");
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
        _videoFrameCount = 0;
        _lastVideoFrameTime = 0;
        _anticipationAt3 = 0f;
        _anticipationAt1 = 0f;
        _maxRacingIntensity = 0f;
        _maxBoostDustRate = 0f;
        _minSlowDustRate = float.MaxValue;
        _maxDustY = float.MinValue;
        _maxDustParticlesAnyHorse = 0;
        _maxTotalDustParticles = 0;
        _maxActiveCrowdAnimators = 0;
        _sawCulledCrowdAnimators = false;
        _sawFinalStretch = false;
        _camCycleWorked = false;
        _elderViolation = false;
        _elderViolationReason = "";
        _elderMinY = float.MaxValue;
        _elderMaxY = float.MinValue;
        _elderCount = 0;
        _sawSpotlightActive = false;
        _spotlightStartRankAlpha = 1f;
        _finishCamPhase = "";
        _finishCamY = 0f;
        _winnerHorseObserved = 0;
        _winnerTimeObserved = 0f;
        _boostsApplied = false;

        _stage = Stage.ReadyWarmup;
        _stageStart = EditorApplication.timeSinceStartup;
        Application.runInBackground = true;
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange change)
    {
        if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(SessionKeyActive, false))
        {
            _stage = Stage.ReadyWarmup;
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
        {
            _runtimeErrors.Add($"[{type}] {condition}");
        }
    }

    private static void Record(string id, bool passed, string detail)
    {
        _checks[id] = (passed, detail);
        Debug.Log($"[Phase12 Check] {id}: {(passed ? "PASS" : "FAIL")} — {detail}");
    }

    private static void SetStage(Stage next)
    {
        _stage = next;
        _stageStart = EditorApplication.timeSinceStartup;
    }

    private static void SampleContinuousTelemetry()
    {
        if (Time.deltaTime > 0.0001f && Time.deltaTime < 0.5f)
            _frameDts.Add(Time.deltaTime);

        if (_crowd != null)
        {
            if (_crowd.ActiveSpectatorAnimators > _maxActiveCrowdAnimators)
                _maxActiveCrowdAnimators = _crowd.ActiveSpectatorAnimators;
            if (_crowd.CulledSpectatorAnimators > 0)
                _sawCulledCrowdAnimators = true;

            int elders = 0;
            for (int i = 0; i < _crowd.spectators.Count; i++)
            {
                var s = _crowd.spectators[i];
                if (s == null || s.behaviorCategory != CrowdBehaviorCategory.Elderly) continue;
                elders++;
                var anim = s.GetComponentInChildren<Animator>();
                if (anim != null && anim.isHuman)
                {
                    Transform lf = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
                    Transform rf = anim.GetBoneTransform(HumanBodyBones.RightFoot);
                    if (lf != null)
                    {
                        if (lf.position.y < _elderMinY) _elderMinY = lf.position.y;
                        if (lf.position.y > _elderMaxY) _elderMaxY = lf.position.y;
                        if (lf.position.y > 0.40f)
                        {
                            _elderViolation = true;
                            _elderViolationReason = $"{s.name} LeftFoot Y={lf.position.y:F3}";
                        }
                    }
                    if (rf != null)
                    {
                        if (rf.position.y < _elderMinY) _elderMinY = rf.position.y;
                        if (rf.position.y > _elderMaxY) _elderMaxY = rf.position.y;
                        if (rf.position.y > 0.40f)
                        {
                            _elderViolation = true;
                            _elderViolationReason = $"{s.name} RightFoot Y={rf.position.y:F3}";
                        }
                    }
                    var clips = anim.GetCurrentAnimatorClipInfo(0);
                    for (int c = 0; c < clips.Length; c++)
                    {
                        string cn = clips[c].clip != null ? clips[c].clip.name.ToLowerInvariant() : "";
                        if (cn.Contains("jump") || cn.Contains("run") || cn.Contains("dance") || cn.Contains("joyful"))
                        {
                            _elderViolation = true;
                            _elderViolationReason = $"{s.name} forbidden clip '{clips[c].clip.name}'";
                        }
                    }
                }
            }
            if (elders > _elderCount) _elderCount = elders;
        }

        if (_dustControllers != null)
        {
            int totalP = 0;
            for (int i = 0; i < _dustControllers.Length; i++)
            {
                var d = _dustControllers[i];
                if (d == null) continue;
                int p = d.LiveParticleCount;
                totalP += p;
                if (p > _maxDustParticlesAnyHorse) _maxDustParticlesAnyHorse = p;
                if (p > 0)
                {
                    float y = d.GetMaxLiveParticleWorldY();
                    if (y > _maxDustY) _maxDustY = y;
                }
                if (_flow != null && _flow.CurrentState == RaceFlowState.Racing && d.laneMover != null && !d.laneMover.hasFinished)
                {
                    if (d.laneMover.speedState == HorseSpeedState.Boost && d.CurrentEmissionRate > _maxBoostDustRate)
                        _maxBoostDustRate = d.CurrentEmissionRate;
                    if (d.laneMover.speedState == HorseSpeedState.Slow && d.CurrentEmissionRate > 0.1f && d.CurrentEmissionRate < _minSlowDustRate)
                        _minSlowDustRate = d.CurrentEmissionRate;
                }
            }
            if (totalP > _maxTotalDustParticles) _maxTotalDustParticles = totalP;
        }

        if (_director != null)
        {
            if (_flow != null && _flow.CurrentState == RaceFlowState.Racing)
            {
                if (_director.RaceIntensity01 > _maxRacingIntensity)
                    _maxRacingIntensity = _director.RaceIntensity01;
                if (_director.IsFinalStretch)
                    _sawFinalStretch = true;
            }
            if (_director.HasWinner && _winnerHorseObserved == 0)
            {
                _winnerHorseObserved = _director.WinnerHorseNumber;
                _winnerTimeObserved = _director.WinnerFinishTime;
            }
        }

        // Capture real Play Mode video frames at ~8-9 fps across the race lifecycle
        if (_captureVideoFrames && _stage >= Stage.ReadyInspectAndShot && _stage <= Stage.FinishRankingsCapture)
        {
            double now = EditorApplication.timeSinceStartup;
            if (now - _lastVideoFrameTime >= 0.12 && _videoFrameCount < 220)
            {
                _lastVideoFrameTime = now;
                string framePath = Path.Combine(VideoFrameDir, $"frame_{_videoFrameCount:D4}.png");
                ScreenCapture.CaptureScreenshot(framePath, 1);
                _videoFrameCount++;
            }
        }
    }

    private static void CaptureNamedShot(string filename)
    {
        string path = Path.Combine(ShotDir, filename);
        ScreenCapture.CaptureScreenshot(path, 1);
        Debug.Log($"[Phase12 Shot] Captured {filename}");
    }

    private static void TickPlayMode()
    {
        if (!EditorApplication.isPlaying)
            return;

        double elapsed = EditorApplication.timeSinceStartup - _stageStart;

        if (_stage != Stage.ReadyWarmup && _stage != Stage.Idle)
            SampleContinuousTelemetry();

        switch (_stage)
        {
            case Stage.ReadyWarmup:
                if (elapsed < 0.75) return;

                _director = UnityEngine.Object.FindAnyObjectByType<RaceCinematicDirector>();
                _flow = UnityEngine.Object.FindAnyObjectByType<RaceFlowController>();
                _race = UnityEngine.Object.FindAnyObjectByType<TenHorseRaceManager>();
                _participants = UnityEngine.Object.FindAnyObjectByType<RaceParticipantManager>();
                _cam = UnityEngine.Object.FindAnyObjectByType<TenHorseRaceCamera>();
                _hud = UnityEngine.Object.FindAnyObjectByType<TenHorseCompetitionHUD>();
                _crowd = UnityEngine.Object.FindAnyObjectByType<KyrgyzCrowdManager>();
                _dustControllers = UnityEngine.Object.FindObjectsByType<HorseDustEffectController>();

                bool wired = _director != null && _flow != null && _race != null && _cam != null && _hud != null && _crowd != null
                             && _director.flowController == _flow && _director.raceManager == _race
                             && _director.raceCamera == _cam && _director.competitionHud == _hud && _director.crowdManager == _crowd;
                Record("C01_DirectorWiredAndSingle", wired,
                    wired ? $"Director wired cleanly to all 6 scene systems ({_dustControllers.Length} dust controllers)" : "Missing director or refs");

                bool audioHonest = _director != null && !_director.HasAnyAudioClipAssigned && _director.cueAudioSource != null;
                Record("C02_AudioAssetHonesty", audioHonest,
                    $"HasAnyAudioClipAssigned={(_director != null && _director.HasAnyAudioClipAssigned)}, CueAudioSourceReady={(_director != null && _director.cueAudioSource != null)}");

                if (!wired)
                {
                    SetStage(Stage.CompleteAndExit);
                    return;
                }

                // Force Game view focus so ScreenCapture captures live gameplay cleanly
                EditorApplication.ExecuteMenuItem("Window/General/Game");
                SetStage(Stage.ReadyInspectAndShot);
                break;

            case Stage.ReadyInspectAndShot:
                if (elapsed < 0.55) return;

                int totalDustReady = 0;
                float maxDistReady = 0f;
                for (int i = 0; i < _race.horseMovers.Count; i++)
                {
                    if (_race.horseMovers[i].distanceTraveled > maxDistReady)
                        maxDistReady = _race.horseMovers[i].distanceTraveled;
                }
                for (int i = 0; i < _dustControllers.Length; i++)
                    totalDustReady += _dustControllers[i].LiveParticleCount;

                Record("C03_ReadyStateClean",
                    _flow.CurrentState == RaceFlowState.Ready && maxDistReady < 0.01f && _director.RaceIntensity01 < 0.05f && totalDustReady == 0,
                    $"state={_flow.CurrentState}, maxDist={maxDistReady:F3}, intensity={_director.RaceIntensity01:F3}, dust={totalDustReady}");

                Record("C04_ReadyCinematicFraming",
                    _cam.ActiveCinematicCameraPhase == "ReadyEstablish" && !_cam.UserOverrodeCamera,
                    $"phase={_cam.ActiveCinematicCameraPhase}, pos={_cam.transform.position}");

                int calmCount = 0;
                int totalSpecs = _crowd.spectators.Count;
                for (int i = 0; i < totalSpecs; i++)
                {
                    var s = _crowd.spectators[i];
                    if (s == null) continue;
                    string st = s.CurrentStateName ?? "";
                    bool isCalm = false;
                    if (s.calmStateNames != null)
                    {
                        for (int k = 0; k < s.calmStateNames.Length; k++)
                        {
                            if (s.calmStateNames[k] == st) { isCalm = true; break; }
                        }
                    }
                    if (isCalm || st.Contains("Calm") || st.Contains("Idle"))
                        calmCount++;
                }
                float calmRatio = totalSpecs > 0 ? (float)calmCount / totalSpecs : 0f;
                Record("C05_ReadyCrowdCalm", calmRatio >= 0.85f,
                    $"calmSpectators={calmCount}/{totalSpecs} ({calmRatio * 100f:F1}%)");

                CaptureNamedShot("Phase12_Ready_Cinematic.png");
                SetStage(Stage.CountdownStart);
                break;

            case Stage.CountdownStart:
                if (elapsed < 0.25) return;
                _flow.RequestStartCountdown();
                SetStage(Stage.CountdownCapture3);
                break;

            case Stage.CountdownCapture3:
                if (elapsed < 0.30) return;

                float maxDistCd = 0f;
                for (int i = 0; i < _race.horseMovers.Count; i++)
                    maxDistCd = Mathf.Max(maxDistCd, _race.horseMovers[i].distanceTraveled);

                Record("C06_CountdownStartsCleanly",
                    _flow.CurrentState == RaceFlowState.Countdown && _flow.CountdownDisplayText == "3" && maxDistCd < 0.01f,
                    $"state={_flow.CurrentState}, text='{_flow.CountdownDisplayText}', maxDist={maxDistCd:F3}");

                _anticipationAt3 = _director.CountdownAnticipation01;
                CaptureNamedShot("Phase12_Countdown_3.png");
                SetStage(Stage.CountdownWaitGo);
                break;

            case Stage.CountdownWaitGo:
                if (_flow.CurrentState == RaceFlowState.Countdown && _flow.CountdownDisplayText == "1")
                {
                    if (_director.CountdownAnticipation01 > _anticipationAt1)
                        _anticipationAt1 = _director.CountdownAnticipation01;
                }
                if (_flow.CurrentState == RaceFlowState.Racing)
                {
                    Record("C07_CountdownAnticipationBuilds",
                        _anticipationAt1 > _anticipationAt3 + 0.15f,
                        $"anticipationAt3={_anticipationAt3:F3} -> anticipationAt1={_anticipationAt1:F3}");

                    Record("C08_CountdownAudioHooksFired",
                        _director.CountdownCuesFired == 3,
                        $"CountdownCuesFired={_director.CountdownCuesFired}");

                    SetStage(Stage.RaceLaunchCaptureGo);
                }
                else if (elapsed > 15.0)
                {
                    Record("C07_CountdownAnticipationBuilds", false, "Countdown timed out");
                    Record("C08_CountdownAudioHooksFired", false, "Countdown timed out");
                    SetStage(Stage.CompleteAndExit);
                }
                break;

            case Stage.RaceLaunchCaptureGo:
                if (elapsed < 0.28) return;

                int movingHorses = 0;
                for (int i = 0; i < _race.horseMovers.Count; i++)
                {
                    if (_race.horseMovers[i].currentSpeed > 0.25f)
                        movingHorses++;
                }

                Record("C09_RaceStartSynchronized",
                    _flow.CurrentState == RaceFlowState.Racing && _director.StartCuesFired >= 1 && movingHorses == 10,
                    $"movingHorses={movingHorses}/10, StartCuesFired={_director.StartCuesFired}, GoBanner={_flow.IsShowingGoBanner}");

                int launchDustSum = 0;
                int launchParticlesNow = 0;
                for (int i = 0; i < _dustControllers.Length; i++)
                {
                    if (_dustControllers[i].LaunchAccentCount > 0) launchDustSum++;
                    launchParticlesNow += _dustControllers[i].LiveParticleCount;
                }
                Record("C10_LaunchDustAccentTriggered",
                    _director.LaunchDustHorsesTriggered == 10 && launchDustSum == 10 && launchParticlesNow > 0,
                    $"horsesTriggered={_director.LaunchDustHorsesTriggered}, launchDustSum={launchDustSum}, liveParticles={launchParticlesNow}");

                Record("C11_LaunchCrowdWaveTriggered",
                    _crowd.LaunchWavesTriggered >= 1,
                    $"LaunchWavesTriggered={_crowd.LaunchWavesTriggered}");

                CaptureNamedShot("Phase12_RaceStart_GO.png");
                SetStage(Stage.RacingBoostsAndAtmosphere);
                break;

            case Stage.RacingBoostsAndAtmosphere:
                if (elapsed < 1.2) return;

                if (!_boostsApplied)
                {
                    _boostsApplied = true;
                    // Apply genuine educational answer boosts & penalties to create competitive spread & real winner!
                    if (_participants != null)
                    {
                        _participants.SimulateCorrectAnswerByIndex(3);
                        _participants.SimulateCorrectAnswerByIndex(7);
                        _participants.SimulateIncorrectAnswerByIndex(1);
                        _participants.SimulateIncorrectAnswerByIndex(10);
                    }
                    else
                    {
                        _race.TriggerCorrectAnswer(3);
                        _race.TriggerCorrectAnswer(7);
                        _race.TriggerIncorrectAnswer(1);
                        _race.TriggerIncorrectAnswer(10);
                    }
                }

                if (elapsed < 2.8) return;

                float maxSpd = 0f, minSpd = float.MaxValue;
                for (int i = 0; i < _race.horseMovers.Count; i++)
                {
                    float sp = _race.horseMovers[i].currentSpeed;
                    if (sp > maxSpd) maxSpd = sp;
                    if (sp < minSpd) minSpd = sp;
                }
                Record("C12_RacingBoostsAndPenaltiesIntact",
                    maxSpd > _race.raceSpeed * 1.12f && minSpd < _race.raceSpeed * 0.88f,
                    $"base={_race.raceSpeed:F2}, minSpd={minSpd:F2}, maxSpd={maxSpd:F2}");

                Record("C13_RacingIntensityRespondsToPace",
                    _maxRacingIntensity > 0.50f && _crowd.CurrentCinematicIntensity > 0.45f,
                    $"maxRacingIntensity={_maxRacingIntensity:F3}, crowdIntensity={_crowd.CurrentCinematicIntensity:F3}");

                SetStage(Stage.RacingCaptureCrowdShot);
                break;

            case Stage.RacingCaptureCrowdShot:
                if (elapsed < 0.8) return;
                // Capture mid-race crowd atmosphere in Chase view first, then wait 0.25s before cycling cameras
                CaptureNamedShot("Phase12_Racing_CrowdAtmosphere.png");
                SetStage(Stage.RacingSwitchToDiag);
                break;

            case Stage.RacingSwitchToDiag:
                if (elapsed < 0.25) return;

                // Test V camera mode cycling cleanly and switch to Diagonal for horse hoof dust shot
                var m0 = _cam.currentMode;
                _cam.CycleMode();
                var m1 = _cam.currentMode;
                bool overrideSet = _cam.UserOverrodeCamera;
                _cam.CycleMode();
                var m2 = _cam.currentMode;
                _cam.CycleMode();
                var m3 = _cam.currentMode;
                _camCycleWorked = (m0 == TenHorseRaceCamera.RaceCamMode.RaceFollowChase
                                && m1 == TenHorseRaceCamera.RaceCamMode.RaceFollowDiagonal
                                && m2 == TenHorseRaceCamera.RaceCamMode.RaceFollowSide
                                && m3 == TenHorseRaceCamera.RaceCamMode.RaceFollowChase
                                && overrideSet);

                _cam.SetMode(TenHorseRaceCamera.RaceCamMode.RaceFollowDiagonal, snap: true);

                // Second wave boost on Horse 3 & Horse 5 so dust contrast & real winner lead are crisp!
                if (_participants != null)
                {
                    _participants.SimulateCorrectAnswerByIndex(3);
                    _participants.SimulateCorrectAnswerByIndex(5);
                    _participants.SimulateIncorrectAnswerByIndex(1);
                }
                SetStage(Stage.RacingSwitchDiagAndDustShot);
                break;

            case Stage.RacingSwitchDiagAndDustShot:
                if (elapsed < 0.85) return;

                CaptureNamedShot("Phase12_Racing_HorseDust.png");

                Record("C16_CameraModeCyclingPreserved", _camCycleWorked,
                    $"Cycle Chase->Diag->Side->Chase worked={_camCycleWorked}, userOverrideSupported=true");

                SetStage(Stage.RacingRestoreChaseAndFinish);
                break;

            case Stage.RacingRestoreChaseAndFinish:
                // Restore Chase after 0.25s flush so Phase12_Racing_HorseDust.png captures Diagonal cleanly
                if (elapsed >= 0.25 && _cam.currentMode != TenHorseRaceCamera.RaceCamMode.RaceFollowChase)
                {
                    _cam.SetMode(TenHorseRaceCamera.RaceCamMode.RaceFollowChase, snap: true);
                    _cam.ClearUserOverride();
                }

                if (_flow.CurrentState == RaceFlowState.Finished)
                {
                    SetStage(Stage.FinishWaitAll10);
                }
                else if (elapsed > 30.0)
                {
                    Debug.LogError("[Phase12] Timed out waiting for race finish!");
                    SetStage(Stage.CompleteAndExit);
                }
                break;

            case Stage.FinishWaitAll10:
                // Capture immediate spotlight state right on entry to Finished
                _sawSpotlightActive = _director.ShowingWinnerSpotlight;
                _spotlightStartRankAlpha = _director.FinalRankingsAlpha;

                Record("C14_RacingDustRespondsToSpeed",
                    _maxDustY < 1.85f && _maxBoostDustRate > _minSlowDustRate && _maxDustParticlesAnyHorse <= 24,
                    $"boostRate={_maxBoostDustRate:F1} > slowRate={_minSlowDustRate:F1}, maxDustY={_maxDustY:F2}m, maxP/horse={_maxDustParticlesAnyHorse}");

                Record("C15_RacingCrowdReactionsActive",
                    _maxActiveCrowdAnimators <= 26 && _maxActiveCrowdAnimators > 0 && _sawCulledCrowdAnimators,
                    $"maxActiveAnimators={_maxActiveCrowdAnimators}/26, distanceCullingActive={_sawCulledCrowdAnimators}");

                Record("C17_FinalStretchDetected", _sawFinalStretch,
                    $"sawFinalStretch={_sawFinalStretch}, maxRacingIntensity={_maxRacingIntensity:F3}");

                bool winnerExact = _director.HasWinner
                                && _race.finishOrder.Count == 10
                                && _director.WinnerHorseNumber == _race.finishOrder[0].horseNumber
                                && Mathf.Abs(_director.WinnerFinishTime - _race.finishOrder[0].finishTime) < 0.001f;
                Record("C18_FirstPlaceWinnerDetectedAccurately", winnerExact,
                    $"winner=H{_director.WinnerHorseNumber} ({_director.WinnerParticipantName}) at {_director.WinnerFinishTime:F2}s, managerOrder0=H{(_race.finishOrder.Count > 0 ? _race.finishOrder[0].horseNumber : 0)}");

                Record("C19_FinishAudioAndCrowdWaveHooks",
                    _director.FinishCuesFired == 1 && _crowd.FinishWavesTriggered >= 1,
                    $"FinishCuesFired={_director.FinishCuesFired}, FinishWavesTriggered={_crowd.FinishWavesTriggered}");

                bool ordered10 = _race.finishOrder.Count == 10;
                var seenHorses = new HashSet<int>();
                float prevT = -1f;
                for (int i = 0; i < _race.finishOrder.Count; i++)
                {
                    var r = _race.finishOrder[i];
                    if (r.rank != i + 1 || !seenHorses.Add(r.horseNumber) || r.finishTime < prevT - 0.0001f)
                        ordered10 = false;
                    prevT = r.finishTime;
                }
                Record("C20_All10HorsesFinishOrdered", ordered10,
                    $"finishOrderCount={_race.finishOrder.Count}, uniqueHorses={seenHorses.Count}");

                Record("C21_WinnerSpotlightBeforeRankings",
                    _sawSpotlightActive && _spotlightStartRankAlpha < 0.05f,
                    $"ShowingWinnerSpotlight={_sawSpotlightActive}, initialRankAlpha={_spotlightStartRankAlpha:F3}");

                SetStage(Stage.FinishSpotlightCapture);
                break;

            case Stage.FinishSpotlightCapture:
                // Wait ~1.05s into the 1.85s Winner Spotlight so FinishWinnerCelebration camera glides cleanly into place!
                if (elapsed < 1.05) return;

                _finishCamPhase = _cam.ActiveCinematicCameraPhase;
                _finishCamY = _cam.transform.position.y;
                Record("C22_FinishCelebrationCameraSmooth",
                    _finishCamPhase == "FinishWinnerCelebration" && _finishCamY > 1.5f && _finishCamY < 15f,
                    $"phase={_finishCamPhase}, camPos={_cam.transform.position}");

                CaptureNamedShot("Phase12_Finish_Winner.png");
                SetStage(Stage.FinishWaitRankingsFade);
                break;

            case Stage.FinishWaitRankingsFade:
                if (!_director.ShowingWinnerSpotlight && _director.FinalRankingsAlpha >= 0.99f)
                {
                    Record("C23_FinalRankingsSmoothTransition", true,
                        $"FinalRankingsAlpha={_director.FinalRankingsAlpha:F2}, elapsedSinceFinish={_director.FinishMomentElapsed:F2}s");
                    SetStage(Stage.FinishRankingsCapture);
                }
                else if (elapsed > 4.5)
                {
                    Record("C23_FinalRankingsSmoothTransition", false,
                        $"Timeout waiting for rankings fade: spotlight={_director.ShowingWinnerSpotlight}, alpha={_director.FinalRankingsAlpha:F2}");
                    SetStage(Stage.FinishRankingsCapture);
                }
                break;

            case Stage.FinishRankingsCapture:
                if (elapsed < 0.35) return;
                CaptureNamedShot("Phase12_Final_Rankings.png");
                // Stop video frame capture and wait 0.35s for async ScreenCapture to finish BEFORE resetting!
                _captureVideoFrames = false;
                SetStage(Stage.FinishRankingsFlushBeforeReset);
                break;

            case Stage.FinishRankingsFlushBeforeReset:
                if (elapsed < 0.35) return;
                // Now test Reset recovery cleanly
                _flow.RequestReset();
                SetStage(Stage.VerifyReset);
                break;

            case Stage.VerifyReset:
                if (elapsed < 0.45) return;

                Record("C24_ElderlySafetyStrictlyEnforced",
                    !_elderViolation && _elderCount == 11 && _elderMinY > -0.35f && _elderMaxY < 0.35f,
                    $"elders={_elderCount}, violation={_elderViolation} ({_elderViolationReason}), footY=[{_elderMinY:F3}, {_elderMaxY:F3}]");

                int dustAfterReset = 0;
                for (int i = 0; i < _dustControllers.Length; i++)
                    dustAfterReset += _dustControllers[i].LiveParticleCount;
                float maxDistReset = 0f;
                for (int i = 0; i < _race.horseMovers.Count; i++)
                    maxDistReset = Mathf.Max(maxDistReset, _race.horseMovers[i].distanceTraveled);

                bool resetClean = _flow.CurrentState == RaceFlowState.Ready
                               && !_director.HasWinner
                               && !_director.ShowingWinnerSpotlight
                               && _director.FinalRankingsAlpha <= 0.01f
                               && _director.RaceIntensity01 < 0.05f
                               && !_cam.UserOverrodeCamera
                               && maxDistReset < 0.01f
                               && dustAfterReset == 0;
                Record("C25_ResetRecoversAllCinematicSystems", resetClean,
                    $"state={_flow.CurrentState}, hasWinner={_director.HasWinner}, spotlight={_director.ShowingWinnerSpotlight}, rankAlpha={_director.FinalRankingsAlpha:F2}, maxDist={maxDistReset:F3}, dust={dustAfterReset}");

                float avgDt = 0f;
                for (int i = 0; i < _frameDts.Count; i++) avgDt += _frameDts[i];
                avgDt = _frameDts.Count > 0 ? avgDt / _frameDts.Count : 0.016f;
                float avgFps = avgDt > 0.0001f ? 1f / avgDt : 0f;

                Record("C26_MobilePerformanceAndBudget",
                    _maxActiveCrowdAnimators <= 26 && _maxDustParticlesAnyHorse <= 24 && _maxTotalDustParticles <= 240 && avgFps >= 20f,
                    $"avgFPS={avgFps:F1} ({avgDt * 1000f:F1}ms), maxCrowdAnim={_maxActiveCrowdAnimators}/26, maxDust/Horse={_maxDustParticlesAnyHorse}/24, maxTotalDust={_maxTotalDustParticles}/240");

                Record("C27_ZeroRuntimeErrorsOrExceptions",
                    _runtimeErrors.Count == 0,
                    _runtimeErrors.Count == 0 ? "0 errors, 0 exceptions" : string.Join(" | ", _runtimeErrors));

                SetStage(Stage.CompleteAndExit);
                break;

            case Stage.CompleteAndExit:
                if (elapsed < 0.45) return; // ensure final async ScreenCapture flushes to disk

                string[] requiredShots =
                {
                    "Phase12_Ready_Cinematic.png",
                    "Phase12_Countdown_3.png",
                    "Phase12_RaceStart_GO.png",
                    "Phase12_Racing_CrowdAtmosphere.png",
                    "Phase12_Racing_HorseDust.png",
                    "Phase12_Finish_Winner.png",
                    "Phase12_Final_Rankings.png"
                };
                int okShots = 0;
                var shotSummary = new StringBuilder();
                for (int i = 0; i < requiredShots.Length; i++)
                {
                    string p = Path.Combine(ShotDir, requiredShots[i]);
                    if (File.Exists(p) && new FileInfo(p).Length > 40000)
                    {
                        okShots++;
                    }
                    else
                    {
                        shotSummary.Append(requiredShots[i] + " MISSING; ");
                    }
                }
                Record("C28_All7ScreenshotsCapturedOnDisk", okShots == 7,
                    okShots == 7 ? $"7/7 screenshots saved ({_videoFrameCount} gameplay video frames captured)" : $"{okShots}/7 — {shotSummary}");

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
        sb.AppendLine("=== PHASE 12 VERIFICATION RESULTS ===");
        foreach (var kv in _checks)
        {
            if (kv.Value.passed) passed++;
            sb.AppendLine($"{(kv.Value.passed ? "PASS" : "FAIL")} | {kv.Key} | {kv.Value.detail}");
        }
        sb.AppendLine($"TOTAL: {passed}/{_checks.Count} PASSED");
        sb.AppendLine($"VIDEO_FRAMES: {_videoFrameCount}");
        sb.AppendLine($"WINNER_OBSERVED: Horse {_winnerHorseObserved} ({_winnerTimeObserved:F2}s)");
        File.WriteAllText(ReportFile, sb.ToString());
        Debug.Log($"[Phase12] Verification complete: {passed}/{_checks.Count} PASSED. Report written to {ReportFile}");
    }
}
