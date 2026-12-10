using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Phase 18 — Configures mobile-optimized AudioImporter settings for masBotoi.mp3 and all 22
/// verified royalty-free Mixkit audio assets, assigns every clip to KyrgyzRaceAudioConfig.asset
/// and HorseEffectsAudioConfig.asset, wires KyrgyzRaceAudioManager cleanly in the scene, and runs
/// full-lifecycle live Play Mode audio verification:
///   Ready -> Countdown -> Racing -> Paused -> Resumed -> Finish -> Winner Celebration -> Reset -> New Race!
/// </summary>
[InitializeOnLoad]
public static class SetupAndVerifyPhase18Audio
{
    private const string ScenePath       = "Assets/KyrgyzWorld/Scenes/KyrgyzWorld_10Horse_Lineup_Test.unity";
    private const string AudioRoot       = "Assets/KyrgyzWorld/Audio";
    private const string RaceAudioCfg    = "Assets/KyrgyzWorld/Audio/KyrgyzRaceAudioConfig.asset";
    private const string HorseAudioCfg   = "Assets/Characters/Experimental/HorseEffectsAudioConfig.asset";
    private const string ScratchDir      = "/Users/bozui/.gemini/antigravity/brain/4306de6b-3087-4034-b5c8-a2283375414a/scratch";
    private const string ShotDir         = ScratchDir + "/phase18_shots";
    private const string ReportFile      = ScratchDir + "/phase18_verify_results.txt";
    private const string ImportAuditFile = ScratchDir + "/phase18_import_audit.txt";
    private const string TimelineFile    = ScratchDir + "/phase18_timeline_audit.txt";
    private const string SessionKey      = "Phase18_Audio_Verify_Active";

    private enum Stage
    {
        Idle,
        WarmupReady,
        StartCountdown,
        CheckCountdownDuck,
        WaitForGo,
        RacingEarlyCheck,
        WaitShot01,
        TestPause,
        HoldPause,
        ResumeAndVerify,
        RaceToFinish,
        WaitCelebration,
        WaitShot02,
        TestReset,
        VerifyResetAndLaunchNewRace,
        WaitNewRaceGo,
        VerifyNewRaceRunning,
        CompleteAndExit
    }

    private static Stage _stage = Stage.Idle;
    private static double _stageStart;
    private static bool _hooked;

    // Runtime refs
    private static TenHorseRaceManager _race;
    private static RaceFlowController _flow;
    private static RaceParticipantManager _participants;
    private static RaceCinematicDirector _director;
    private static KyrgyzRaceAudioManager _audio;
    private static HorseHoofAudioMixer _hoofMixer;
    private static RaceTaiganCompanionManager _taigans;
    private static KyrgyzEagleFlightManager _eagles;

    // Verification telemetry
    private static readonly Dictionary<string, (bool passed, string detail)> _checks = new Dictionary<string, (bool, string)>();
    private static int _runtimeErrors;
    private static int _runtimeExceptions;
    private static float _musicVolReady;
    private static float _musicVolCountdown;
    private static float _musicVolRacing;
    private static float _musicVolCelebration;
    private static float _crowdVolStart;
    private static float _crowdVolFinish;
    private static bool _pauseAllSilentOk;
    private static bool _resumeRestoredOk;
    private static int _wavesFired;
    private static float _nextWaveLeadZ;
    private static bool _tookPlayShot01, _tookPlayShot02;
    private static readonly HashSet<string> _clipsWindow30to40 = new HashSet<string>();
    private static readonly HashSet<string> _clipsWindow63to73 = new HashSet<string>();
    private static readonly List<string> _timelineLog = new List<string>();
    private static float _nextTimelineSampleRaceTime;

    static SetupAndVerifyPhase18Audio()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode && SessionState.GetBool(SessionKey, false))
            {
                AttachPlayModeLoop();
                if (EditorApplication.isPlaying && _stage == Stage.Idle)
                    BeginPlayModeRun();
            }
        };
    }

    [MenuItem("KyrgyzWorld/Phase 18/1. Configure Mobile Audio Imports, Wire Clips & Run Full Lifecycle Verification")]
    public static void RunSetupAndVerify()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[Phase18] Already in Play Mode.");
            return;
        }

        if (!ConfigureImportAndWireAudio())
        {
            Debug.LogError("[Phase18] Failed to configure and wire audio!");
            return;
        }

        LaunchPlayModeVerification();
    }

    [MenuItem("KyrgyzWorld/Phase 18/2. Run Audio Lifecycle Play Mode Verification Only")]
    public static void RunVerifyOnly()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[Phase18] Already in Play Mode.");
            return;
        }
        LaunchPlayModeVerification();
    }

    private static void RestoreInspectorLayout()
    {
        foreach (var w in Resources.FindObjectsOfTypeAll<EditorWindow>())
        {
            if (w != null && w.maximized)
                w.maximized = false;
        }
        var inspType = typeof(EditorWindow).Assembly.GetType("UnityEditor.InspectorWindow");
        if (inspType != null)
        {
            var insp = EditorWindow.GetWindow(inspType);
            if (insp != null) insp.Focus();
        }
    }

    [MenuItem("KyrgyzWorld/Phase 18/3. Select KyrgyzRaceAudioConfig in Inspector")]
    public static void SelectRaceAudioConfig()
    {
        RestoreInspectorLayout();
        var cfg = AssetDatabase.LoadAssetAtPath<KyrgyzRaceAudioConfig>(RaceAudioCfg);
        if (cfg != null)
        {
            Selection.activeObject = cfg;
            EditorGUIUtility.PingObject(cfg);
        }
    }

    [MenuItem("KyrgyzWorld/Phase 18/4. Select HorseEffectsAudioConfig in Inspector")]
    public static void SelectHorseAudioConfig()
    {
        RestoreInspectorLayout();
        var cfg = AssetDatabase.LoadAssetAtPath<HorseEffectsAudioConfig>(HorseAudioCfg);
        if (cfg != null)
        {
            Selection.activeObject = cfg;
            EditorGUIUtility.PingObject(cfg);
        }
    }

    private static void LaunchPlayModeVerification()
    {
        if (Directory.Exists(ShotDir)) Directory.Delete(ShotDir, true);
        Directory.CreateDirectory(ShotDir);

        var gvType = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
        if (gvType != null)
        {
            var gv = EditorWindow.GetWindow(gvType);
            if (gv != null) gv.maximized = true;
        }

        SessionState.SetBool(SessionKey, true);
        AttachPlayModeLoop();
        EditorApplication.isPlaying = true;
    }

    // ═══════════════════════════════════════════════════════════════════════
    // PART 1: MOBILE AUDIO IMPORT SETTINGS + CLIP WIRING
    // ═══════════════════════════════════════════════════════════════════════
    public static bool ConfigureImportAndWireAudio()
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        var audit = new StringBuilder();
        audit.AppendLine("=== PHASE 18 MOBILE AUDIO IMPORT SETTINGS AUDIT ===");

        // 1. Main Music: Streaming + Vorbis 65% + Stereo + LoadInBackground (virtually 0 RAM!)
        ConfigureAudioImporter($"{AudioRoot}/Music/masBotoi.mp3",
            AudioClipLoadType.Streaming, AudioCompressionFormat.Vorbis, 0.65f, forceToMono: false, loadInBg: true, audit);

        // 2. Long 2D Stereo Ambience Loops: CompressedInMemory + Vorbis 55%
        ConfigureAudioImporter($"{AudioRoot}/Ambience/Mixkit_1267_MountainSteppeWind.mp3",
            AudioClipLoadType.CompressedInMemory, AudioCompressionFormat.Vorbis, 0.55f, forceToMono: false, loadInBg: true, audit);

        // 3. Long 3D Spatial Loops: CompressedInMemory + Vorbis 55% + ForceMono (halves RAM & accurate 3D panning!)
        ConfigureAudioImporter($"{AudioRoot}/Ambience/Mixkit_1330_KazanCampfireCrackles.mp3",
            AudioClipLoadType.CompressedInMemory, AudioCompressionFormat.Vorbis, 0.55f, forceToMono: true, loadInBg: true, audit);
        ConfigureAudioImporter($"{AudioRoot}/Horses/Mixkit_0077_HorseFastGallopDirt.mp3",
            AudioClipLoadType.CompressedInMemory, AudioCompressionFormat.Vorbis, 0.55f, forceToMono: true, loadInBg: true, audit);
        ConfigureAudioImporter($"{AudioRoot}/Horses/Mixkit_0078_HorseDirtHoovesWalk.mp3",
            AudioClipLoadType.CompressedInMemory, AudioCompressionFormat.Vorbis, 0.55f, forceToMono: true, loadInBg: true, audit);

        // 4. Ultra-Short Frequent Hoof Strikes (0.24s): DecompressOnLoad + ADPCM + Mono (zero CPU spike on mobile!)
        for (int i = 1; i <= 4; i++)
        {
            ConfigureAudioImporter($"{AudioRoot}/Horses/Mixkit_0078_HoofDirt_Step_{i:D2}.wav",
                AudioClipLoadType.DecompressOnLoad, AudioCompressionFormat.ADPCM, 0.70f, forceToMono: true, loadInBg: false, audit);
        }

        // 5. Short Race & Wildlife One-Shots: DecompressOnLoad + Vorbis 65%
        string[] monoOneShots =
        {
            $"{AudioRoot}/Horses/Mixkit_1762_StallionHorseNeigh.mp3",
            $"{AudioRoot}/Animals/Mixkit_0070_GoldenEagleCall.mp3",
            $"{AudioRoot}/RaceEvents/Mixkit_2299_CountdownDrumTick.mp3",
            $"{AudioRoot}/RaceEvents/Mixkit_2289_RaceStartKerneyHorn.mp3",
            $"{AudioRoot}/RaceEvents/Mixkit_1474_RaceTransitionSwoosh.mp3",
            $"{AudioRoot}/RaceEvents/Mixkit_0600_FinishLineBell.mp3",
        };
        foreach (string p in monoOneShots)
            ConfigureAudioImporter(p, AudioClipLoadType.DecompressOnLoad, AudioCompressionFormat.Vorbis, 0.65f, forceToMono: true, loadInBg: false, audit);

        string[] stereoOneShots =
        {
            $"{AudioRoot}/RaceEvents/Mixkit_0722_WinnerCelebrationFanfare.mp3",
            $"{AudioRoot}/Crowd/Mixkit_0462_CrowdCheeringVictory.mp3",
            $"{AudioRoot}/Crowd/Mixkit_0476_CrowdClappingStrongly.mp3",
            $"{AudioRoot}/Crowd/Mixkit_0485_CrowdMediumApplause.mp3",
        };
        foreach (string p in stereoOneShots)
            ConfigureAudioImporter(p, AudioClipLoadType.DecompressOnLoad, AudioCompressionFormat.Vorbis, 0.65f, forceToMono: false, loadInBg: false, audit);

        File.WriteAllText(ImportAuditFile, audit.ToString());
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        // 6. Populate KyrgyzRaceAudioConfig.asset with ALL 15 real verified clips!
        var raceCfg = AssetDatabase.LoadAssetAtPath<KyrgyzRaceAudioConfig>(RaceAudioCfg);
        if (raceCfg == null)
        {
            raceCfg = ScriptableObject.CreateInstance<KyrgyzRaceAudioConfig>();
            AssetDatabase.CreateAsset(raceCfg, RaceAudioCfg);
        }

        raceCfg.mainMusicClip              = LoadClip($"{AudioRoot}/Music/masBotoi.mp3");
        raceCfg.countdownTickClips         = new[] { LoadClip($"{AudioRoot}/RaceEvents/Mixkit_2299_CountdownDrumTick.mp3") };
        raceCfg.raceStartSignalClip        = LoadClip($"{AudioRoot}/RaceEvents/Mixkit_2289_RaceStartKerneyHorn.mp3");
        raceCfg.raceTransitionClip         = LoadClip($"{AudioRoot}/RaceEvents/Mixkit_1474_RaceTransitionSwoosh.mp3");
        raceCfg.horseLaunchNeighClip       = LoadClip($"{AudioRoot}/Horses/Mixkit_1762_StallionHorseNeigh.mp3");
        raceCfg.finishLineSignalClip       = LoadClip($"{AudioRoot}/RaceEvents/Mixkit_0600_FinishLineBell.mp3");
        raceCfg.winnerCelebrationFanfareClip = LoadClip($"{AudioRoot}/RaceEvents/Mixkit_0722_WinnerCelebrationFanfare.mp3");
        raceCfg.steppeWindLoopClip         = LoadClip($"{AudioRoot}/Ambience/Mixkit_1267_MountainSteppeWind.mp3");
        raceCfg.crowdAmbienceLoopClip      = null; // Removed Mixkit_0364 (indoor cafeteria vocal talking/murmuring loop)
        raceCfg.crowdCheerBurstClips       = new[]
        {
            LoadClip($"{AudioRoot}/Crowd/Mixkit_0462_CrowdCheeringVictory.mp3"),
            LoadClip($"{AudioRoot}/Crowd/Mixkit_0476_CrowdClappingStrongly.mp3"),
            LoadClip($"{AudioRoot}/Crowd/Mixkit_0485_CrowdMediumApplause.mp3"),
        };
        raceCfg.kazanFireLoopClip          = LoadClip($"{AudioRoot}/Ambience/Mixkit_1330_KazanCampfireCrackles.mp3");
        raceCfg.taiganBarkClip             = null; // Removed Mixkit_0001 (34s periodic muffled bark at 00:35 / 01:08)
        raceCfg.taiganRunningPantClip      = null; // Removed Mixkit_0058 (close-mic panting + low grunt/moan)
        raceCfg.eagleWingFlapClip          = null; // Removed Mixkit_1461 (mislabeled vocal grunt sound)
        raceCfg.eagleCallClip              = LoadClip($"{AudioRoot}/Animals/Mixkit_0070_GoldenEagleCall.mp3");

        // Balanced cinematic mobile mix (music vibrant without overpowering hooves/crowd/wind)
        raceCfg.masterVolume               = 0.88f;
        raceCfg.musicReadyVolume           = 0.24f;
        raceCfg.musicCountdownVolume       = 0.14f;
        raceCfg.musicRacingVolume          = 0.34f;
        raceCfg.musicCelebrationDuckVolume = 0.18f;
        raceCfg.musicFinalRankingsVolume   = 0.30f;
        raceCfg.pauseMusicOnGamePause      = true;
        raceCfg.musicFadeSpeed             = 0.85f;
        raceCfg.sfxCueVolume               = 0.78f;
        raceCfg.windBaseVolume             = 0.14f;
        raceCfg.windGustBoost              = 0.12f;
        raceCfg.crowdBaseVolume            = 0.10f;
        raceCfg.crowdMaxIntensityVolume    = 0.44f;
        raceCfg.crowdBurstVolume           = 0.56f;
        raceCfg.kazanMaxVolume             = 0.34f;
        raceCfg.taiganBarkVolume           = 0.34f;
        raceCfg.taiganPantMaxVolume        = 0.12f;
        raceCfg.eagleFlapMaxVolume         = 0.24f;
        raceCfg.eagleCallVolume            = 0.22f;
        raceCfg.oneShotPoolSize            = 5;
        EditorUtility.SetDirty(raceCfg);

        // 7. Populate HorseEffectsAudioConfig.asset with 4 extracted dry-dirt hoof strikes + dirt gallop bed!
        var horseCfg = AssetDatabase.LoadAssetAtPath<HorseEffectsAudioConfig>(HorseAudioCfg);
        if (horseCfg != null)
        {
            horseCfg.dirtHoofStepClips = new[]
            {
                LoadClip($"{AudioRoot}/Horses/Mixkit_0078_HoofDirt_Step_01.wav"),
                LoadClip($"{AudioRoot}/Horses/Mixkit_0078_HoofDirt_Step_02.wav"),
                LoadClip($"{AudioRoot}/Horses/Mixkit_0078_HoofDirt_Step_03.wav"),
                LoadClip($"{AudioRoot}/Horses/Mixkit_0078_HoofDirt_Step_04.wav"),
            };
            horseCfg.dustRustleLoopClip = LoadClip($"{AudioRoot}/Horses/Mixkit_0077_HorseFastGallopDirt.mp3");
            horseCfg.masterHoofVolume = 0.62f;
            horseCfg.dustSoundVolume  = 0.24f;
            horseCfg.maxSimultaneousHorseAudio = 4;
            EditorUtility.SetDirty(horseCfg);
        }

        // 8. Wire KyrgyzRaceAudioManager cleanly in the scene & ensure zero duplicate cue playback!
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (!scene.IsValid())
        {
            Debug.LogError("[Phase18] Failed to open scene: " + ScenePath);
            return false;
        }

        var audioMgr = UnityEngine.Object.FindAnyObjectByType<KyrgyzRaceAudioManager>();
        var director = UnityEngine.Object.FindAnyObjectByType<RaceCinematicDirector>();
        var taigans  = UnityEngine.Object.FindAnyObjectByType<RaceTaiganCompanionManager>();
        var eagles   = UnityEngine.Object.FindAnyObjectByType<KyrgyzEagleFlightManager>();

        if (audioMgr != null)
        {
            audioMgr.audioConfig = raceCfg;
            audioMgr.taiganManager = taigans;
            audioMgr.eagleManager = eagles;
            audioMgr.ResolveReferences();
            audioMgr.trackedKazanTransforms.Clear();
            audioMgr.DiscoverKazanTransforms();
            audioMgr.RefreshAssetCounts();
            EditorUtility.SetDirty(audioMgr);
        }

        // Keep RaceCinematicDirector's optional clip slots null so KyrgyzRaceAudioManager is the single authoritative player!
        if (director != null)
        {
            director.countdownTickClip = null;
            director.raceStartSignalClip = null;
            director.finishWinnerCueClip = null;
            director.crowdCheerClip = null;
            EditorUtility.SetDirty(director);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();

        Debug.Log($"[Phase18] Audio import & wiring complete (saved={saved}): RaceAudioCategories={raceCfg.CountAssignedClips()}/{raceCfg.TotalAudioSlotCategories}, HoofClips={(horseCfg != null && horseCfg.HasHoofAudioClips ? horseCfg.dirtHoofStepClips.Length : 0)}.");
        return saved;
    }

    private static void ConfigureAudioImporter(
        string assetPath,
        AudioClipLoadType loadType,
        AudioCompressionFormat format,
        float quality,
        bool forceToMono,
        bool loadInBg,
        StringBuilder audit)
    {
        var imp = AssetImporter.GetAtPath(assetPath) as AudioImporter;
        if (imp == null)
        {
            audit.AppendLine($"MISSING_IMPORTER | {assetPath}");
            return;
        }

        imp.forceToMono = forceToMono;
        imp.loadInBackground = loadInBg;
        imp.ambisonic = false;

        var settings = imp.defaultSampleSettings;
        settings.loadType = loadType;
        settings.compressionFormat = format;
        settings.quality = quality;
        settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
        imp.defaultSampleSettings = settings;

        // Also mirror cleanly onto Android & iOS mobile overrides
        imp.SetOverrideSampleSettings("Android", settings);
        imp.SetOverrideSampleSettings("iOS", settings);
        imp.SaveAndReimport();

        audit.AppendLine($"OK | {Path.GetFileName(assetPath),-42} | Load={loadType,-18} | Fmt={format,-6} | Q={quality:F2} | Mono={forceToMono,-5} | Bg={loadInBg}");
    }

    private static AudioClip LoadClip(string path)
    {
        var c = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        if (c == null) Debug.LogWarning("[Phase18] AudioClip not found: " + path);
        return c;
    }

    // ═══════════════════════════════════════════════════════════════════════
    // PART 2: FULL LIFECYCLE PLAY MODE AUDIO VERIFICATION
    // Ready -> Countdown -> Racing -> Paused -> Resumed -> Finish -> Celebration -> Reset -> New Race
    // ═══════════════════════════════════════════════════════════════════════
    private static void AttachPlayModeLoop()
    {
        if (_hooked) return;
        _hooked = true;
        EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        EditorApplication.update -= TickPlayMode;
        EditorApplication.update += TickPlayMode;
        Application.logMessageReceived -= OnLogMessage;
        Application.logMessageReceived += OnLogMessage;
    }

    private static void DetachPlayModeLoop()
    {
        _hooked = false;
        EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
        EditorApplication.update -= TickPlayMode;
        Application.logMessageReceived -= OnLogMessage;
    }

    private static void OnLogMessage(string condition, string stackTrace, LogType type)
    {
        if (!EditorApplication.isPlaying) return;
        if (type == LogType.Error) _runtimeErrors++;
        else if (type == LogType.Exception) _runtimeExceptions++;
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange change)
    {
        if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(SessionKey, false))
            BeginPlayModeRun();
        else if (change == PlayModeStateChange.EnteredEditMode)
        {
            Time.timeScale = 1.0f;
            SessionState.SetBool(SessionKey, false);
            DetachPlayModeLoop();
            _stage = Stage.Idle;
        }
    }

    private static void BeginPlayModeRun()
    {
        if (_stage != Stage.Idle) return;
        _checks.Clear();
        _runtimeErrors = 0;
        _runtimeExceptions = 0;
        _musicVolReady = _musicVolCountdown = _musicVolRacing = _musicVolCelebration = 0f;
        _crowdVolStart = _crowdVolFinish = 0f;
        _pauseAllSilentOk = _resumeRestoredOk = false;
        _wavesFired = 0;
        _nextWaveLeadZ = 140f;
        _tookPlayShot01 = _tookPlayShot02 = false;
        _clipsWindow30to40.Clear();
        _clipsWindow63to73.Clear();
        _timelineLog.Clear();
        _nextTimelineSampleRaceTime = 0f;
        Time.timeScale = 1.0f;
        SetStage(Stage.WarmupReady);
    }

    private static void SetStage(Stage next)
    {
        _stage = next;
        _stageStart = EditorApplication.timeSinceStartup;
    }

    private static void Record(string id, bool passed, string detail)
    {
        _checks[id] = (passed, detail);
        Debug.Log($"[Phase18 Audio Check] {id}: {(passed ? "PASS" : "FAIL")} — {detail}");
    }

    private static void TickPlayMode()
    {
        if (!EditorApplication.isPlaying) return;
        double elapsed = EditorApplication.timeSinceStartup - _stageStart;

        switch (_stage)
        {
            case Stage.WarmupReady:
                if (elapsed < 1.15) return;
                _race         = UnityEngine.Object.FindAnyObjectByType<TenHorseRaceManager>();
                _flow         = UnityEngine.Object.FindAnyObjectByType<RaceFlowController>();
                _participants = UnityEngine.Object.FindAnyObjectByType<RaceParticipantManager>();
                _director     = UnityEngine.Object.FindAnyObjectByType<RaceCinematicDirector>();
                _audio        = UnityEngine.Object.FindAnyObjectByType<KyrgyzRaceAudioManager>();
                _hoofMixer    = UnityEngine.Object.FindAnyObjectByType<HorseHoofAudioMixer>();
                _taigans      = UnityEngine.Object.FindAnyObjectByType<RaceTaiganCompanionManager>();
                _eagles       = UnityEngine.Object.FindAnyObjectByType<KyrgyzEagleFlightManager>();

                if (_race == null || _flow == null || _audio == null || _hoofMixer == null)
                {
                    Record("A00_CoreAudioRefsFound", false, "Missing core audio or race refs!");
                    SetStage(Stage.CompleteAndExit);
                    return;
                }

                _musicVolReady = _audio.CurrentMusicVolume;
                _crowdVolStart = _audio.CurrentCrowdVolume;

                int enabledListeners = 0;
                foreach (var l in UnityEngine.Object.FindObjectsByType<AudioListener>())
                    if (l.enabled) enabledListeners++;
                int audioMgrs = UnityEngine.Object.FindObjectsByType<KyrgyzRaceAudioManager>().Length;

                Record("A01_AllRealAudioAssetsLoaded",
                    _audio.AssignedRealClipCategories == 11
                    && _audio.audioConfig.eagleWingFlapClip == null
                    && _audio.audioConfig.taiganBarkClip == null
                    && _audio.audioConfig.taiganRunningPantClip == null
                    && _audio.audioConfig.crowdAmbienceLoopClip == null
                    && _hoofMixer.HasHoofAudioAssets,
                    $"RaceAudioCategories={_audio.AssignedRealClipCategories}/15 (all 4 vocal/grunt/chatter clips removed), HoofClipsLoaded={_hoofMixer.HasHoofAudioAssets}");

                Record("A02_MainMusicMasBotoiPlayingAndLooping",
                    _audio.IsMainMusicPlaying && _musicVolReady >= 0.15f && enabledListeners == 1 && audioMgrs == 1,
                    $"musicPlaying={_audio.IsMainMusicPlaying}, readyVol={_musicVolReady:F2}, clip={(_audio.audioConfig.mainMusicClip != null ? _audio.audioConfig.mainMusicClip.name : "null")}, listeners={enabledListeners}, managers={audioMgrs}");

                Record("A03_WindAndCampFireAmbienceAtStart",
                    _audio.CurrentWindVolume > 0.08f && _audio.NearestKazanDistance < 65f && _audio.ActivePlayingSources >= 2,
                    $"windVol={_audio.CurrentWindVolume:F2}, nearestKazan={_audio.NearestKazanDistance:F1}m, activeSources={_audio.ActivePlayingSources}");

                SetStage(Stage.StartCountdown);
                break;

            case Stage.StartCountdown:
                _flow.RequestStartCountdown();
                SetStage(Stage.CheckCountdownDuck);
                break;

            case Stage.CheckCountdownDuck:
                if (elapsed < 1.50) return;
                _musicVolCountdown = _audio.CurrentMusicVolume;
                SetStage(Stage.WaitForGo);
                break;

            case Stage.WaitForGo:
                if (_flow.CurrentState == RaceFlowState.Racing)
                {
                    Record("A04_CountdownAndStartSignalWithMusicDuck",
                        _audio.CountdownEventsRouted >= 3 && _audio.StartEventsRouted == 1 && _musicVolCountdown < _musicVolReady,
                        $"countdownTicks={_audio.CountdownEventsRouted}, startSignals={_audio.StartEventsRouted}, readyVol={_musicVolReady:F2} -> countdownDuck={_musicVolCountdown:F2}");
                    SetStage(Stage.RacingEarlyCheck);
                }
                else if (elapsed > 7.5)
                {
                    Record("A04_CountdownAndStartSignalWithMusicDuck", false, "Countdown timeout");
                    SetStage(Stage.CompleteAndExit);
                }
                break;

            case Stage.RacingEarlyCheck:
                if (elapsed < 3.60) return;
                _musicVolRacing = _audio.CurrentMusicVolume;

                int audibleHoofPlays = 0;
                foreach (var hc in _hoofMixer.horseAudioControllers)
                    if (hc != null) audibleHoofPlays += hc.AudibleClipPlayCount;

                Record("A05_RacingMusicSwellAndAudibleSynchronizedHooves",
                    _musicVolRacing > _musicVolCountdown && _hoofMixer.ActiveVoiceCount <= _hoofMixer.MaxAllowedVoices && audibleHoofPlays >= 15,
                    $"racingMusicVol={_musicVolRacing:F2}, activeHoofVoices={_hoofMixer.ActiveVoiceCount}/{_hoofMixer.MaxAllowedVoices}, audibleHoofPlays={audibleHoofPlays}");

                if (!_tookPlayShot01)
                {
                    _tookPlayShot01 = true;
                    ScreenCapture.CaptureScreenshot(Path.Combine(ShotDir, "Phase18_01_Racing_AudioActive.png"), 1);
                }

                SetStage(Stage.WaitShot01);
                break;

            case Stage.WaitShot01:
                if (elapsed < 0.25) return;
                // Test Pause!
                _flow.RequestPause();
                SetStage(Stage.TestPause);
                break;

            case Stage.TestPause:
                if (elapsed < 0.35) return;
                _pauseAllSilentOk = (_flow.CurrentState == RaceFlowState.Paused && _audio.IsAudioPaused && !_audio.IsMainMusicPlaying && _audio.ActivePlayingSources == 0 && _hoofMixer.ActiveVoiceCount == 0);
                SetStage(Stage.HoldPause);
                break;

            case Stage.HoldPause:
                if (elapsed < 0.45) return;
                _flow.RequestResume();
                SetStage(Stage.ResumeAndVerify);
                break;

            case Stage.ResumeAndVerify:
                if (elapsed < 0.50) return;
                _resumeRestoredOk = (_flow.CurrentState == RaceFlowState.Racing && !_audio.IsAudioPaused && _audio.IsMainMusicPlaying);
                Record("A06_PauseAndResumeSilenceAndRestoreAudio", _pauseAllSilentOk && _resumeRestoredOk,
                    $"pausedSilentOk={_pauseAllSilentOk}, resumedMusicAndSfxOk={_resumeRestoredOk}");
                SetStage(Stage.RaceToFinish);
                break;

            case Stage.RaceToFinish:
                _race.GetPackBounds(out _, out _, out float leadZ, out _);
                float raceT = _race.raceTimer;

                // Monitor EVERY active AudioSource in the entire scene during 00:30-00:40 and 01:03-01:13 at 1x speed!
                bool inWatchWindow = (raceT >= 29.5f && raceT <= 40.5f) || (raceT >= 62.5f && raceT <= 73.5f);
                if (raceT >= _nextTimelineSampleRaceTime)
                {
                    _nextTimelineSampleRaceTime = raceT + (inWatchWindow ? 0.50f : 5.0f);
                    SampleAllSceneAudioSources(raceT);
                }

                if (_participants != null && _wavesFired < 15 && leadZ >= _nextWaveLeadZ)
                {
                    int w = _wavesFired;
                    if (w % 5 != 4) _participants.SimulateCorrectAnswerByIndex(3); else _participants.SimulateIncorrectAnswerByIndex(3);
                    if (w % 3 != 2) _participants.SimulateCorrectAnswerByIndex(7); else _participants.SimulateIncorrectAnswerByIndex(7);
                    if (w % 2 == 0) _participants.SimulateCorrectAnswerByIndex(5); else _participants.SimulateIncorrectAnswerByIndex(2);
                    if (w % 5 == 2) _participants.SimulateCorrectAnswerByIndex(1); else _participants.SimulateIncorrectAnswerByIndex(1);
                    _wavesFired++;
                    _nextWaveLeadZ += 125f;
                }

                if (inWatchWindow)
                    Time.timeScale = 1.0f;
                else if (leadZ >= 90f && leadZ < 1820f)
                    Time.timeScale = 6.0f;
                else if (leadZ >= 1820f && _race.finishedCount == 0)
                    Time.timeScale = 1.0f;
                else if (_race.finishedCount >= 1 && _flow.CurrentState == RaceFlowState.Racing)
                    Time.timeScale = 3.5f;

                if (_flow.CurrentState == RaceFlowState.Finished)
                {
                    Time.timeScale = 1.0f;
                    SetStage(Stage.WaitCelebration);
                }
                else if (elapsed > 110.0)
                {
                    Time.timeScale = 1.0f;
                    SetStage(Stage.CompleteAndExit);
                }
                break;

            case Stage.WaitCelebration:
                if (elapsed < 1.85) return;
                _musicVolCelebration = _audio.CurrentMusicVolume;
                _crowdVolFinish = _audio.CurrentCrowdVolume;

                if (!_tookPlayShot02)
                {
                    _tookPlayShot02 = true;
                    ScreenCapture.CaptureScreenshot(Path.Combine(ShotDir, "Phase18_02_WinnerCelebration_AudioActive.png"), 1);
                }

                string w1List = string.Join(", ", _clipsWindow30to40);
                string w2List = string.Join(", ", _clipsWindow63to73);
                bool noVocalWindows = _clipsWindow30to40.Count > 0 && _clipsWindow63to73.Count > 0
                    && !ContainsUnwantedClip(_clipsWindow30to40) && !ContainsUnwantedClip(_clipsWindow63to73);

                Record("A07_NoVocalHummingClipsIn0030_0040_And_0103_0113",
                    noVocalWindows && _audio.TaiganBarksTriggered == 0 && _audio.EagleFlapsTriggered == 0 && _audio.EagleCallsTriggered >= 1,
                    $"00:30-00:40=[{w1List}] | 01:03-01:13=[{w2List}] | taiganBarks={_audio.TaiganBarksTriggered}, eagleFlaps={_audio.EagleFlapsTriggered}, eagleCalls={_audio.EagleCallsTriggered}");

                Record("A08_FinishWinnerCelebrationAudioAndMusicDuck",
                    _audio.FinishEventsRouted == 1 && _audio.CelebrationEventsRouted == 1 && _audio.CrowdBurstsRouted >= 2 && _musicVolCelebration < _musicVolRacing,
                    $"finishSignals={_audio.FinishEventsRouted}, fanfares={_audio.CelebrationEventsRouted}, bursts={_audio.CrowdBurstsRouted}, musicDuck={_musicVolRacing:F2}->{_musicVolCelebration:F2}, finishKazanDist={_audio.NearestKazanDistance:F1}m");

                SetStage(Stage.WaitShot02);
                break;

            case Stage.WaitShot02:
                if (elapsed < 0.25) return;
                _flow.RequestReset();
                SetStage(Stage.TestReset);
                break;

            case Stage.TestReset:
                if (elapsed < 0.70) return;
                int sourcesAfterReset = _audio.TotalManagedAudioSources;
                int mgrCountAfterReset = UnityEngine.Object.FindObjectsByType<KyrgyzRaceAudioManager>().Length;

                Record("A09_ResetNoDuplicateAudioAndMusicPersists",
                    _flow.CurrentState == RaceFlowState.Ready && _audio.IsMainMusicPlaying && sourcesAfterReset == 10 && mgrCountAfterReset == 1,
                    $"state={_flow.CurrentState}, musicContinuous={_audio.IsMainMusicPlaying}, managedSources={sourcesAfterReset}, managers={mgrCountAfterReset}");

                // Launch a NEW RACE after Reset to test complete Ready -> ... -> Reset -> New Race lifecycle!
                _flow.RequestStartCountdown();
                SetStage(Stage.WaitNewRaceGo);
                break;

            case Stage.WaitNewRaceGo:
                if (_flow.CurrentState == RaceFlowState.Racing)
                    SetStage(Stage.VerifyNewRaceRunning);
                else if (elapsed > 8.0)
                {
                    Record("A10_NewRaceAfterResetAudioWorks", false, "New race countdown timeout");
                    SetStage(Stage.CompleteAndExit);
                }
                break;

            case Stage.VerifyNewRaceRunning:
                if (elapsed < 1.50) return;
                Record("A10_NewRaceAfterResetAudioWorks",
                    _flow.CurrentState == RaceFlowState.Racing && _audio.StartEventsRouted == 2 && _audio.IsMainMusicPlaying && _hoofMixer.ActiveVoiceCount > 0,
                    $"newRaceState={_flow.CurrentState}, startSignalsTotal={_audio.StartEventsRouted}, musicPlaying={_audio.IsMainMusicPlaying}, activeHoofVoices={_hoofMixer.ActiveVoiceCount}");

                _flow.RequestReset();
                SetStage(Stage.CompleteAndExit);
                break;

            case Stage.CompleteAndExit:
                Time.timeScale = 1.0f;
                FinalizeAndWriteReport();
                SessionState.SetBool(SessionKey, false);
                EditorApplication.isPlaying = false;
                break;
        }
    }

    private static void SampleAllSceneAudioSources(float raceT)
    {
        var allSources = UnityEngine.Object.FindObjectsByType<AudioSource>();
        var activeDesc = new List<string>();
        foreach (var src in allSources)
        {
            if (src == null || !src.isPlaying || src.volume <= 0.001f) continue;
            string clipName = src.clip != null ? src.clip.name : "(OneShot/Hoof)";
            activeDesc.Add($"{src.gameObject.name}:{clipName}@{src.volume:F2}");
            if (raceT >= 29.5f && raceT <= 40.5f) _clipsWindow30to40.Add(clipName);
            if (raceT >= 62.5f && raceT <= 73.5f) _clipsWindow63to73.Add(clipName);
        }
        int mins = (int)(raceT / 60f);
        float secs = raceT - mins * 60f;
        _timelineLog.Add($"[{mins:D2}:{secs:00.00}] Active({activeDesc.Count}): {string.Join(" | ", activeDesc)}");
    }

    private static bool ContainsUnwantedClip(HashSet<string> clips)
    {
        foreach (var c in clips)
        {
            if (c.Contains("1461") || c.Contains("0001") || c.Contains("0058") || c.Contains("0364") || c.Contains("Pool_OneShot"))
                return true;
        }
        return false;
    }

    private static void FinalizeAndWriteReport()
    {
        Record("A11_ZeroRuntimeErrorsOrExceptions",
            _runtimeErrors == 0 && _runtimeExceptions == 0,
            $"errors={_runtimeErrors}, exceptions={_runtimeExceptions}");

        int passed = 0;
        var sb = new StringBuilder();
        sb.AppendLine("=== PHASE 18 FINAL AUDIO IMPLEMENTATION VERIFICATION RESULTS ===");
        foreach (var kv in _checks)
        {
            if (kv.Value.passed) passed++;
            sb.AppendLine($"{(kv.Value.passed ? "PASS" : "FAIL")} | {kv.Key} | {kv.Value.detail}");
        }
        sb.AppendLine($"TOTAL: {passed}/{_checks.Count} PASSED");
        File.WriteAllText(ReportFile, sb.ToString());
        File.WriteAllLines(TimelineFile, _timelineLog);
        Debug.Log($"[Phase18] Verification complete: {passed}/{_checks.Count} PASSED. Report: {ReportFile}");
    }
}
