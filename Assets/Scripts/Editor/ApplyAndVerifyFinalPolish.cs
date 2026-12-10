using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Final Polish Phase — Audits mobile baseline, wires Dynamic Winner Celebration, complete
/// mobile-pooled Race Audio Architecture, and visual-preserving Mobile Performance Optimizations
/// in KyrgyzWorld_10Horse_Lineup_Test.unity, then runs full-lifecycle live Play Mode verification:
///   Ready -> Countdown -> Racing -> Paused -> Resumed -> Mid-Race -> Finish -> Celebration -> Rankings -> Reset!
/// </summary>
[InitializeOnLoad]
public static class ApplyAndVerifyFinalPolish
{
    private const string ScenePath       = "Assets/KyrgyzWorld/Scenes/KyrgyzWorld_10Horse_Lineup_Test.unity";
    private const string AudioDir        = "Assets/KyrgyzWorld/Audio";
    private const string AudioConfigPath = "Assets/KyrgyzWorld/Audio/KyrgyzRaceAudioConfig.asset";
    private const string ScratchDir      = "/Users/bozui/.gemini/antigravity/brain/4306de6b-3087-4034-b5c8-a2283375414a/scratch";
    private const string ShotDir         = ScratchDir + "/final_polish_shots";
    private const string AuditFile       = ScratchDir + "/final_polish_mobile_audit.txt";
    private const string ReportFile      = ScratchDir + "/final_polish_verify_results.txt";
    private const string SessionKey      = "FinalPolish_Verify_Active";

    private enum Stage
    {
        Idle,
        WarmupReady,
        StartCountdown,
        WaitForGo,
        RacingEarly,
        TestPause,
        HoldPause,
        ResumeAndRace,
        FlushMidShot,
        FlushApproachShot,
        WaitFinishCelebrationSpotlight,
        FlushSpotlightShot,
        WaitFinalRankings,
        FlushRankingsShot,
        TestReset,
        CompleteAndExit
    }

    private static Stage _stage = Stage.Idle;
    private static double _stageStart;
    private static bool _hooked;

    // Runtime refs
    private static TenHorseRaceManager _race;
    private static RaceFlowController _flow;
    private static RaceParticipantManager _participants;
    private static TenHorseRaceCamera _cam;
    private static RaceCinematicDirector _director;
    private static KyrgyzRaceAudioManager _audio;
    private static HorseHoofAudioMixer _hoofMixer;
    private static KyrgyzCrowdManager _crowd;
    private static KyrgyzMobileWorldCuller _culler;
    private static FinishFestivalCampController _festival;
    private static RaceTaiganCompanionManager _taigans;
    private static KyrgyzEagleFlightManager _eagles;

    // Verification state
    private static readonly Dictionary<string, (bool passed, string detail)> _checks = new Dictionary<string, (bool, string)>();
    private static readonly List<float> _dtsStart = new List<float>();
    private static readonly List<float> _dtsMid = new List<float>();
    private static readonly List<float> _dtsFinish = new List<float>();
    private static int _runtimeErrors;
    private static int _runtimeExceptions;

    private static bool _pauseAudioVerified;
    private static bool _resumeAudioVerified;
    private static bool _midCullingVerified;
    private static bool _tookShot01, _tookShot02, _tookShot03, _tookShot04;
    private static float _orbitAngleAtStartOfSpotlight;
    private static float _orbitAngleLaterInSpotlight;
    private static float _maxVictoryPoseBlend;
    private static int _wavesFired;
    private static float _nextWaveLeadZ;
    private static int _hoofStepsDuringRacing;

    static ApplyAndVerifyFinalPolish()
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

    [MenuItem("KyrgyzWorld/Final Polish/1. Audit, Apply Polish & Run Full Lifecycle Play Mode Verification")]
    public static void RunApplyAndVerify()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[FinalPolish] Already in Play Mode.");
            return;
        }

        if (!ApplyFinalPolishToScene())
        {
            Debug.LogError("[FinalPolish] Failed to apply final polish to scene!");
            return;
        }

        LaunchPlayModeVerification();
    }

    [MenuItem("KyrgyzWorld/Final Polish/2. Run Full Lifecycle Play Mode Verification Only")]
    public static void RunVerifyOnly()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[FinalPolish] Already in Play Mode.");
            return;
        }
        LaunchPlayModeVerification();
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
    // PART 1: MOBILE AUDIT + AUDIO WIRING + OPTIMIZATION PASS
    // ═══════════════════════════════════════════════════════════════════════
    public static bool ApplyFinalPolishToScene()
    {
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (!scene.IsValid())
        {
            Debug.LogError("[FinalPolish] Failed to open scene: " + ScenePath);
            return false;
        }

        var auditSb = new StringBuilder();
        auditSb.AppendLine("=== FINAL POLISH MOBILE PERFORMANCE AUDIT ===");
        CaptureSceneAudit(auditSb, "BEFORE OPTIMIZATION");

        // 1. Ensure KyrgyzRaceAudioConfig ScriptableObject exists
        if (!Directory.Exists(AudioDir))
        {
            Directory.CreateDirectory(AudioDir);
            AssetDatabase.Refresh();
        }
        var audioCfg = AssetDatabase.LoadAssetAtPath<KyrgyzRaceAudioConfig>(AudioConfigPath);
        if (audioCfg == null)
        {
            audioCfg = ScriptableObject.CreateInstance<KyrgyzRaceAudioConfig>();
            AssetDatabase.CreateAsset(audioCfg, AudioConfigPath);
            AssetDatabase.SaveAssets();
        }

        // 2. Wire Dynamic Winner Celebration settings on RaceCinematicDirector
        var director = UnityEngine.Object.FindAnyObjectByType<RaceCinematicDirector>();
        if (director != null)
        {
            director.winnerSpotlightDuration = 3.40f;
            director.finalRankingsFadeDuration = 0.60f;
            director.enableWinnerVictoryPose = true;
            director.winnerCameraOrbitArcDeg = 38.0f;
            EditorUtility.SetDirty(director);
        }

        // 3. Attach / wire single centralized KyrgyzRaceAudioManager on StartingLineup_10Horses
        var raceMgr = UnityEngine.Object.FindAnyObjectByType<TenHorseRaceManager>();
        var flowCtrl = UnityEngine.Object.FindAnyObjectByType<RaceFlowController>();
        var hoofMixer = UnityEngine.Object.FindAnyObjectByType<HorseHoofAudioMixer>();
        var windCtrl = UnityEngine.Object.FindAnyObjectByType<KyrgyzEnvironmentWind>();

        GameObject hostGo = raceMgr != null ? raceMgr.gameObject : GameObject.Find("StartingLineup_10Horses");
        if (hostGo != null)
        {
            // Remove any stray duplicate audio managers elsewhere in scene
            var allAudioMgrs = UnityEngine.Object.FindObjectsByType<KyrgyzRaceAudioManager>();
            foreach (var m in allAudioMgrs)
            {
                if (m.gameObject != hostGo) UnityEngine.Object.DestroyImmediate(m);
            }

            var audioMgr = hostGo.GetComponent<KyrgyzRaceAudioManager>();
            if (audioMgr == null) audioMgr = hostGo.AddComponent<KyrgyzRaceAudioManager>();
            audioMgr.audioConfig = audioCfg;
            audioMgr.flowController = flowCtrl;
            audioMgr.raceManager = raceMgr;
            audioMgr.cinematicDirector = director;
            audioMgr.hoofAudioMixer = hoofMixer;
            audioMgr.environmentWind = windCtrl;
            audioMgr.trackedKazanTransforms.Clear();
            audioMgr.DiscoverKazanTransforms();
            audioMgr.RefreshAssetCounts();
            EditorUtility.SetDirty(audioMgr);
        }

        // Enforce strictly 1 enabled AudioListener (on Main Camera)
        var listeners = UnityEngine.Object.FindObjectsByType<AudioListener>();
        var mainCam = Camera.main;
        AudioListener keeper = mainCam != null ? mainCam.GetComponent<AudioListener>() : (listeners.Length > 0 ? listeners[0] : null);
        if (keeper == null && mainCam != null) keeper = mainCam.gameObject.AddComponent<AudioListener>();
        foreach (var l in listeners)
        {
            if (l != null && l != keeper)
            {
                l.enabled = false;
                EditorUtility.SetDirty(l);
            }
        }

        // 4. Visual-Preserving Mobile Optimizations
        int shadowsDisabled = 0;
        int staticBatched = 0;

        // 4a. Disable Shadow Casting on 10,186 grass/wildflowers, distant mountains, ground/track/sky & particles!
        shadowsDisabled += DisableShadowsUnder("Environment_KyrgyzWorld/GrassAndVegetation", disableReceive: false);
        shadowsDisabled += DisableShadowsUnder("Environment_KyrgyzWorld/LayeredMountains_TianShan", disableReceive: true);
        shadowsDisabled += DisableShadowsOnObject("Environment_KyrgyzWorld/SteppeGround", disableReceive: false);
        shadowsDisabled += DisableShadowsOnObject("Environment_KyrgyzWorld/RaceTrack/DirtTrackRibbon", disableReceive: false);
        shadowsDisabled += DisableShadowsOnObject("Environment_KyrgyzWorld/TianShanSkyDome", disableReceive: true);
        shadowsDisabled += DisableShadowsUnder("Environment_KyrgyzWorld/FinishFestival_AtChabysh/FestivalFlagsAndDetails", disableReceive: false, nameFilter: "Wildflower");
        shadowsDisabled += DisableShadowsUnder("Environment_KyrgyzWorld/AlpineRocks", disableReceive: false);

        // Ensure ALL ParticleSystemRenderers never cast shadows (transparent particles waste shadow-map passes!)
        foreach (var psr in UnityEngine.Object.FindObjectsByType<ParticleSystemRenderer>())
        {
            if (psr.shadowCastingMode != ShadowCastingMode.Off)
            {
                psr.shadowCastingMode = ShadowCastingMode.Off;
                psr.receiveShadows = false;
                EditorUtility.SetDirty(psr);
                shadowsDisabled++;
            }
        }

        // 4b. Mark non-moving structural environment meshes BatchingStatic (NEVER wind-animated flags/grass or moving characters!)
        string[] staticPaths =
        {
            "Environment_KyrgyzWorld/SteppeGround",
            "Environment_KyrgyzWorld/RaceTrack/DirtTrackRibbon",
            "Environment_KyrgyzWorld/RaceTrack/Start_Gate_Archway",
            "Environment_KyrgyzWorld/RaceTrack/Finish_Gate",
            "Environment_KyrgyzWorld/LayeredMountains_TianShan",
            "Environment_KyrgyzWorld/PineTrees_And_Groves",
            "Environment_KyrgyzWorld/AlpineRocks",
            "Environment_KyrgyzWorld/CulturalCamp_BozUy",
            "Environment_KyrgyzWorld/CulturalCamp_BozUy_East",
            "Environment_KyrgyzWorld/FinishFestival_AtChabysh/WestCelebrationVillage",
            "Environment_KyrgyzWorld/FinishFestival_AtChabysh/EastCelebrationVillage",
            "Environment_KyrgyzWorld/TracksideFences"
        };
        foreach (string sp in staticPaths)
        {
            var go = GameObject.Find(sp);
            if (go == null) continue;
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
            {
                // Skip wind-animated flags, kazans/particles, staging horse, boy host, or anything with Animator/ParticleSystem
                string nm = t.name;
                if (nm.Contains("Flag") || nm.Contains("Kazan") || nm.Contains("FX") || nm.Contains("Smoke")
                    || nm.Contains("Fire") || nm.Contains("Boy") || nm.Contains("Horse") || nm.Contains("Wildflower"))
                    continue;
                if (t.GetComponent<Animator>() != null || t.GetComponent<ParticleSystem>() != null)
                    continue;
                if (t.GetComponent<MeshFilter>() != null)
                {
                    var flags = GameObjectUtility.GetStaticEditorFlags(t.gameObject);
                    if ((flags & StaticEditorFlags.BatchingStatic) == 0)
                    {
                        GameObjectUtility.SetStaticEditorFlags(t.gameObject, flags | StaticEditorFlags.BatchingStatic);
                        EditorUtility.SetDirty(t.gameObject);
                        staticBatched++;
                    }
                }
            }
        }

        // 4c. Organize GrassAndVegetation into 5 spatial Z-bands (zero blades removed!) & enable GPU Instancing on shared vegetation/environment mats
        int instancedMatsEnabled = EnableGpuInstancingOnEnvironmentMaterials();
        var grassRoot = GameObject.Find("Environment_KyrgyzWorld/GrassAndVegetation");
        var bandGos = new List<GameObject>();
        var bandRanges = new List<Vector2>();
        if (grassRoot != null)
            BuildGrassZBands(grassRoot.transform, bandGos, bandRanges);

        // 4d. Attach & wire KyrgyzMobileWorldCuller on Environment_KyrgyzWorld
        var envRoot = GameObject.Find("Environment_KyrgyzWorld");
        if (envRoot != null)
        {
            var culler = envRoot.GetComponent<KyrgyzMobileWorldCuller>();
            if (culler == null) culler = envRoot.AddComponent<KyrgyzMobileWorldCuller>();

            culler.startGrassAndVegetationRoot = grassRoot;
            culler.grassZBands = bandGos;
            culler.grassZBandRanges = bandRanges;
            culler.startMountedSpectators = UnityEngine.Object.FindAnyObjectByType<KyrgyzMountedSpectatorManager>();
            culler.startKazanParticles.Clear();
            culler.midTrackFlags.Clear();

            string[] startKazans =
            {
                "Environment_KyrgyzWorld/CulturalCamp_BozUy/Kyrgyz_Traditional_Cooking_Kazan",
                "Environment_KyrgyzWorld/CulturalCamp_BozUy/Campfire_Kazan_Tea",
                "Environment_KyrgyzWorld/CulturalCamp_BozUy_East/Kazan_EastCamp_Cooking",
                "Environment_KyrgyzWorld/CulturalCamp_BozUy_East/Kazan_EastCamp_Tea"
            };
            foreach (string kp in startKazans)
            {
                var kgo = GameObject.Find(kp);
                if (kgo == null) continue;
                foreach (var ps in kgo.GetComponentsInChildren<ParticleSystem>(true))
                    culler.startKazanParticles.Add(ps);
            }

            var raceTrack = GameObject.Find("Environment_KyrgyzWorld/RaceTrack");
            if (raceTrack != null)
            {
                foreach (Transform c in raceTrack.transform)
                {
                    if (c.name.StartsWith("Phase16_1_TrackFlag_"))
                        culler.midTrackFlags.Add(c.gameObject);
                }
            }
            culler.CacheFlagZs();
            EditorUtility.SetDirty(culler);
            Debug.Log($"[FinalPolish] Wired KyrgyzMobileWorldCuller: startKazanPS={culler.startKazanParticles.Count}, midFlags={culler.midTrackFlags.Count}, startGrass={(culler.startGrassAndVegetationRoot != null)}, startMounted={(culler.startMountedSpectators != null)}");
        }

        auditSb.AppendLine($"\nOptimization Actions Applied: shadowsDisabledOnRenderers={shadowsDisabled}, staticBatchedMeshes={staticBatched}, gpuInstancedMaterialsEnabled={instancedMatsEnabled}, grassSpatialZBands={bandGos.Count}");
        CaptureSceneAudit(auditSb, "AFTER OPTIMIZATION");
        File.WriteAllText(AuditFile, auditSb.ToString());
        Debug.Log("[FinalPolish] Wrote mobile audit report: " + AuditFile);

        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log($"[FinalPolish] Scene saved cleanly (saved={saved}).");
        return saved;
    }

    private static int EnableGpuInstancingOnEnvironmentMaterials()
    {
        int enabledCount = 0;
        var seen = new HashSet<Material>();
        string[] roots =
        {
            "Environment_KyrgyzWorld/GrassAndVegetation",
            "Environment_KyrgyzWorld/PineTrees_And_Groves",
            "Environment_KyrgyzWorld/AlpineRocks",
            "Environment_KyrgyzWorld/TracksideFences",
            "Environment_KyrgyzWorld/RaceTrack",
            "Environment_KyrgyzWorld/FinishFestival_AtChabysh"
        };
        foreach (string path in roots)
        {
            var go = GameObject.Find(path);
            if (go == null) continue;
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                foreach (var m in r.sharedMaterials)
                {
                    if (m != null && seen.Add(m) && !m.enableInstancing)
                    {
                        m.enableInstancing = true;
                        EditorUtility.SetDirty(m);
                        enabledCount++;
                    }
                }
            }
        }
        return enabledCount;
    }

    private static void BuildGrassZBands(Transform grassRoot, List<GameObject> outBands, List<Vector2> outRanges)
    {
        // Idempotent: collect all leaf grass tufts even if already organized into bands
        var leaves = new List<Transform>();
        var existingBands = new List<GameObject>();
        foreach (Transform c in grassRoot)
        {
            if (c.name.StartsWith("GrassZBand_"))
            {
                existingBands.Add(c.gameObject);
                foreach (Transform gc in c) leaves.Add(gc);
            }
            else
            {
                leaves.Add(c);
            }
        }

        Vector2[] ranges = new[]
        {
            new Vector2(-60f,  45f),
            new Vector2( 45f, 125f),
            new Vector2(125f, 205f),
            new Vector2(205f, 290f),
            new Vector2(290f, 400f),
        };

        var newBands = new Transform[ranges.Length];
        for (int i = 0; i < ranges.Length; i++)
        {
            var bgo = new GameObject($"GrassZBand_{i:D2}_{ranges[i].x:F0}_to_{ranges[i].y:F0}");
            bgo.transform.SetParent(grassRoot, false);
            newBands[i] = bgo.transform;
            outBands.Add(bgo);
            outRanges.Add(ranges[i]);
        }

        for (int i = 0; i < leaves.Count; i++)
        {
            var leaf = leaves[i];
            float z = leaf.position.z;
            int idx = ranges.Length - 1;
            for (int r = 0; r < ranges.Length; r++)
            {
                if (z < ranges[r].y) { idx = r; break; }
            }
            leaf.SetParent(newBands[idx], true);
        }

        foreach (var old in existingBands)
            UnityEngine.Object.DestroyImmediate(old);

        Debug.Log($"[FinalPolish] Grouped {leaves.Count} GrassAndVegetation tufts into {ranges.Length} spatial Z-bands (0 tufts removed).");
    }

    private static int DisableShadowsUnder(string path, bool disableReceive, string nameFilter = null)
    {
        var go = GameObject.Find(path);
        if (go == null) return 0;
        int changed = 0;
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (nameFilter != null && !r.gameObject.name.Contains(nameFilter)) continue;
            bool dirty = false;
            if (r.shadowCastingMode != ShadowCastingMode.Off)
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                dirty = true;
            }
            if (disableReceive && r.receiveShadows)
            {
                r.receiveShadows = false;
                dirty = true;
            }
            if (dirty) { EditorUtility.SetDirty(r); changed++; }
        }
        return changed;
    }

    private static int DisableShadowsOnObject(string path, bool disableReceive)
    {
        var go = GameObject.Find(path);
        if (go == null) return 0;
        int changed = 0;
        foreach (var r in go.GetComponents<Renderer>())
        {
            bool dirty = false;
            if (r.shadowCastingMode != ShadowCastingMode.Off) { r.shadowCastingMode = ShadowCastingMode.Off; dirty = true; }
            if (disableReceive && r.receiveShadows) { r.receiveShadows = false; dirty = true; }
            if (dirty) { EditorUtility.SetDirty(r); changed++; }
        }
        return changed;
    }

    private static void CaptureSceneAudit(StringBuilder sb, string label)
    {
        var allGos = UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include);
        var meshRends = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include);
        var skinRends = UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Include);
        var animators = UnityEngine.Object.FindObjectsByType<Animator>(FindObjectsInactive.Include);
        var particles = UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Include);
        var lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include);
        var audioSrcs = UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include);
        var audioListeners = UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Include);

        int shadowCasters = 0;
        int staticBatchFlagged = 0;
        var uniqueMats = new HashSet<Material>();
        int transparentMats = 0;

        foreach (var r in meshRends)
        {
            if (r.shadowCastingMode != ShadowCastingMode.Off) shadowCasters++;
            if ((GameObjectUtility.GetStaticEditorFlags(r.gameObject) & StaticEditorFlags.BatchingStatic) != 0) staticBatchFlagged++;
            foreach (var m in r.sharedMaterials)
                if (m != null && uniqueMats.Add(m) && m.renderQueue >= 3000) transparentMats++;
        }
        foreach (var r in skinRends)
        {
            if (r.shadowCastingMode != ShadowCastingMode.Off) shadowCasters++;
            foreach (var m in r.sharedMaterials)
                if (m != null && uniqueMats.Add(m) && m.renderQueue >= 3000) transparentMats++;
        }

        int enabledListeners = 0;
        foreach (var l in audioListeners) if (l.enabled) enabledListeners++;

        sb.AppendLine($"\n--- {label} ---");
        sb.AppendLine($"GameObjects: {allGos.Length}");
        sb.AppendLine($"MeshRenderers: {meshRends.Length} | SkinnedMeshRenderers: {skinRends.Length}");
        sb.AppendLine($"Shadow-Casting Renderers: {shadowCasters}");
        sb.AppendLine($"BatchingStatic MeshRenderers: {staticBatchFlagged}");
        sb.AppendLine($"Unique Shared Materials: {uniqueMats.Count} (Transparent Queue>=3000: {transparentMats})");
        sb.AppendLine($"Total Animators: {animators.Length} (Crowd runtime cap: 26)");
        sb.AppendLine($"Total ParticleSystems: {particles.Length}");
        sb.AppendLine($"Active Lights: {lights.Length}");
        sb.AppendLine($"AudioSources: {audioSrcs.Length} | Enabled AudioListeners: {enabledListeners}/{audioListeners.Length}");
    }

    // ═══════════════════════════════════════════════════════════════════════
    // PART 2: FULL LIFECYCLE PLAY MODE VERIFICATION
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
        {
            BeginPlayModeRun();
        }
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
        _dtsStart.Clear();
        _dtsMid.Clear();
        _dtsFinish.Clear();
        _runtimeErrors = 0;
        _runtimeExceptions = 0;
        _pauseAudioVerified = false;
        _resumeAudioVerified = false;
        _midCullingVerified = false;
        _tookShot01 = _tookShot02 = _tookShot03 = _tookShot04 = false;
        _orbitAngleAtStartOfSpotlight = 0f;
        _orbitAngleLaterInSpotlight = 0f;
        _maxVictoryPoseBlend = 0f;
        _wavesFired = 0;
        _nextWaveLeadZ = 140f;
        _hoofStepsDuringRacing = 0;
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
        Debug.Log($"[FinalPolish Check] {id}: {(passed ? "PASS" : "FAIL")} — {detail}");
    }

    private static void CaptureShot(string filename)
    {
        ScreenCapture.CaptureScreenshot(Path.Combine(ShotDir, filename), 1);
        Debug.Log("[FinalPolish Shot] Captured " + filename);
    }

    private static void TickPlayMode()
    {
        if (!EditorApplication.isPlaying) return;
        double elapsed = EditorApplication.timeSinceStartup - _stageStart;

        // Collect clean real-time 1x FPS samples per zone
        if (Mathf.Approximately(Time.timeScale, 1.0f) && _cam != null && Time.unscaledDeltaTime > 0.0001f && Time.unscaledDeltaTime < 0.5f)
        {
            float cz = _cam.transform.position.z;
            if (cz < 120f) _dtsStart.Add(Time.unscaledDeltaTime);
            else if (cz > 850f && cz < 1200f) _dtsMid.Add(Time.unscaledDeltaTime);
            else if (cz > 1800f) _dtsFinish.Add(Time.unscaledDeltaTime);
        }

        switch (_stage)
        {
            case Stage.WarmupReady:
                if (elapsed < 0.90) return;
                _race         = UnityEngine.Object.FindAnyObjectByType<TenHorseRaceManager>();
                _flow         = UnityEngine.Object.FindAnyObjectByType<RaceFlowController>();
                _participants = UnityEngine.Object.FindAnyObjectByType<RaceParticipantManager>();
                _cam          = UnityEngine.Object.FindAnyObjectByType<TenHorseRaceCamera>();
                _director     = UnityEngine.Object.FindAnyObjectByType<RaceCinematicDirector>();
                _audio        = UnityEngine.Object.FindAnyObjectByType<KyrgyzRaceAudioManager>();
                _hoofMixer    = UnityEngine.Object.FindAnyObjectByType<HorseHoofAudioMixer>();
                _crowd        = UnityEngine.Object.FindAnyObjectByType<KyrgyzCrowdManager>();
                _culler       = UnityEngine.Object.FindAnyObjectByType<KyrgyzMobileWorldCuller>();
                _festival     = UnityEngine.Object.FindAnyObjectByType<FinishFestivalCampController>();
                _taigans      = UnityEngine.Object.FindAnyObjectByType<RaceTaiganCompanionManager>();
                _eagles       = UnityEngine.Object.FindAnyObjectByType<KyrgyzEagleFlightManager>();

                if (_race == null || _flow == null || _director == null || _audio == null || _culler == null)
                {
                    Record("P00_CorePolishSystemsPresent", false, "Missing required Final Polish runtime component!");
                    SetStage(Stage.CompleteAndExit);
                    return;
                }

                // Check single AudioListener & single AudioManager (no duplicates!)
                int enabledListeners = 0;
                foreach (var l in UnityEngine.Object.FindObjectsByType<AudioListener>())
                    if (l.enabled) enabledListeners++;
                int mgrCount = UnityEngine.Object.FindObjectsByType<KyrgyzRaceAudioManager>().Length;

                Record("P01_AudioSystemNoDuplicatesAndHonestAudit",
                    enabledListeners == 1 && mgrCount == 1 && _audio.TotalManagedAudioSources == 7,
                    $"AudioListeners={enabledListeners}, AudioManagers={mgrCount}, ManagedSources={_audio.TotalManagedAudioSources}, AssignedRealClips={_audio.AssignedRealClipCategories}/8, MissingRealClips={_audio.MissingRealClipCategories}/8");

                Record("P02_ReadyStateAmbientAndCullingHealthy",
                    _audio.CurrentWindVolume > 0.05f && _audio.NearestKazanDistance < 65f && _culler.StartGrassActive && _culler.StartKazansActive && !_festival.FinishKazanFxActiveNow,
                    $"windVol={_audio.CurrentWindVolume:F2}, nearestKazan={_audio.NearestKazanDistance:F1}m, startGrass={_culler.StartGrassActive}, startKazans={_culler.StartKazansActive}, finishKazans={_festival.FinishKazanFxActiveNow}");

                SetStage(Stage.StartCountdown);
                break;

            case Stage.StartCountdown:
                _flow.RequestStartCountdown();
                SetStage(Stage.WaitForGo);
                break;

            case Stage.WaitForGo:
                if (_flow.CurrentState == RaceFlowState.Racing)
                {
                    Record("P03_CountdownAndStartAudioRouted",
                        _audio.CountdownEventsRouted >= 3 && _audio.StartEventsRouted == 1 && _audio.CrowdBurstsRouted >= 1,
                        $"countdownTicks={_audio.CountdownEventsRouted}, startSignals={_audio.StartEventsRouted}, crowdBursts={_audio.CrowdBurstsRouted}");
                    SetStage(Stage.RacingEarly);
                }
                else if (elapsed > 8.0)
                {
                    Record("P03_CountdownAndStartAudioRouted", false, "Countdown timeout!");
                    SetStage(Stage.CompleteAndExit);
                }
                break;

            case Stage.RacingEarly:
                if (elapsed < 2.2) return;
                _hoofStepsDuringRacing = _hoofMixer != null ? _hoofMixer.TotalScheduledStepsAcrossPack : 0;
                Record("P04_HoofAudioMixerSynchronizedAndVoiceCapped",
                    _hoofMixer != null && _hoofMixer.ActiveVoiceCount <= _hoofMixer.MaxAllowedVoices && _hoofStepsDuringRacing > 10,
                    $"activeHoofVoices={(_hoofMixer != null ? _hoofMixer.ActiveVoiceCount : 0)}/{(_hoofMixer != null ? _hoofMixer.MaxAllowedVoices : 0)}, scheduledSteps={_hoofStepsDuringRacing}, realHoofClips={(_hoofMixer != null && _hoofMixer.HasHoofAudioAssets)}");

                // Test Pause -> Audio Pause -> Resume lifecycle!
                _flow.RequestPause();
                SetStage(Stage.TestPause);
                break;

            case Stage.TestPause:
                if (elapsed < 0.35) return;
                _pauseAudioVerified = (_flow.CurrentState == RaceFlowState.Paused && _audio.IsAudioPaused && (_hoofMixer == null || _hoofMixer.ActiveVoiceCount == 0));
                SetStage(Stage.HoldPause);
                break;

            case Stage.HoldPause:
                if (elapsed < 0.40) return;
                _flow.RequestResume();
                SetStage(Stage.ResumeAndRace);
                break;

            case Stage.ResumeAndRace:
                if (!_resumeAudioVerified && elapsed >= 0.35)
                {
                    _resumeAudioVerified = (_flow.CurrentState == RaceFlowState.Racing && !_audio.IsAudioPaused);
                    Record("P05_PauseAndResumeAudioLifecycle", _pauseAudioVerified && _resumeAudioVerified,
                        $"pausedAudioOk={_pauseAudioVerified}, resumedAudioOk={_resumeAudioVerified}");
                }

                _race.GetPackBounds(out _, out _, out float leadZ, out _);

                // Fire competitive quiz waves across the 2,000m race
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

                // Traverse smoothly to Mid-Race (1000m), drop to 1.0x for real-time mid-race FPS + culling check + Shot 1!
                if (!_tookShot01 && leadZ >= 60f && leadZ < 950f)
                    Time.timeScale = 6.5f;
                else if (!_tookShot01 && leadZ >= 950f)
                    Time.timeScale = 1.0f;

                if (!_tookShot01 && leadZ >= 1020f)
                {
                    Time.timeScale = 1.0f;
                    _culler.RefreshAllCulling(force: true);
                    _midCullingVerified = !_culler.StartGrassActive && !_culler.StartKazansActive && !_culler.StartMountedActive && _culler.CulledMidFlags > 20;
                    Record("P06_MidRaceMobileCullingActive", _midCullingVerified,
                        $"startGrassActive={_culler.StartGrassActive}, startKazansActive={_culler.StartKazansActive}, startMountedActive={_culler.StartMountedActive}, midFlagsVis={_culler.VisibleMidFlags}/culled={_culler.CulledMidFlags}");
                    _tookShot01 = true;
                    CaptureShot("FinalPolish_01_Race_MidValley_Optimized.png");
                    SetStage(Stage.FlushMidShot);
                    return;
                }

                // Traverse smoothly from 1050m to 1800m, then real-time 1.0x for full Finish Festival approach & celebration!
                if (_tookShot01 && !_tookShot02 && leadZ >= 1060f && leadZ < 1790f)
                    Time.timeScale = 6.5f;
                else if (_tookShot01 && leadZ >= 1790f)
                    Time.timeScale = 1.0f;

                if (_tookShot01 && !_tookShot02 && leadZ >= 1972f)
                {
                    Time.timeScale = 1.0f;
                    _tookShot02 = true;
                    CaptureShot("FinalPolish_02_Finish_Approach_Festival.png");
                    SetStage(Stage.FlushApproachShot);
                    return;
                }

                // Once winner crosses & remaining horses trail, accelerate gently until all 10 finish so Celebration triggers!
                if (_tookShot02 && _race.finishedCount >= 1 && _flow.CurrentState == RaceFlowState.Racing)
                    Time.timeScale = 3.5f;

                if (_flow.CurrentState == RaceFlowState.Finished)
                {
                    Time.timeScale = 1.0f;
                    _orbitAngleAtStartOfSpotlight = _director.WinnerCameraOrbitAngleDeg;
                    SetStage(Stage.WaitFinishCelebrationSpotlight);
                }
                else if (elapsed > 90.0)
                {
                    Time.timeScale = 1.0f;
                    SetStage(Stage.CompleteAndExit);
                }
                break;

            case Stage.FlushMidShot:
                if (elapsed < 0.45) return;
                SetStage(Stage.ResumeAndRace);
                break;

            case Stage.FlushApproachShot:
                if (elapsed < 0.35) return;
                SetStage(Stage.ResumeAndRace);
                break;

            case Stage.WaitFinishCelebrationSpotlight:
                if (_director.WinnerCelebrationBlend01 > _maxVictoryPoseBlend)
                    _maxVictoryPoseBlend = _director.WinnerCelebrationBlend01;

                // Capture Shot 3 right in the peak of the Dynamic Winner Celebration (around 1.9s into 3.4s spotlight!)
                if (elapsed >= 1.90 && !_tookShot03)
                {
                    _orbitAngleLaterInSpotlight = _director.WinnerCameraOrbitAngleDeg;
                    _tookShot03 = true;
                    CaptureShot("FinalPolish_03_Dynamic_Winner_Celebration.png");
                    SetStage(Stage.FlushSpotlightShot);
                }
                break;

            case Stage.FlushSpotlightShot:
                if (_director.WinnerCelebrationBlend01 > _maxVictoryPoseBlend)
                    _maxVictoryPoseBlend = _director.WinnerCelebrationBlend01;
                if (elapsed < 0.45) return;
                SetStage(Stage.WaitFinalRankings);
                break;

            case Stage.WaitFinalRankings:
                if (_director.WinnerCelebrationBlend01 > _maxVictoryPoseBlend)
                    _maxVictoryPoseBlend = _director.WinnerCelebrationBlend01;

                if (_director.FinalRankingsAlpha >= 0.99f && !_tookShot04)
                {
                    _tookShot04 = true;
                    CaptureShot("FinalPolish_04_Winner_FinalRankings_Restart.png");
                    SetStage(Stage.FlushRankingsShot);
                }
                else if (elapsed > 6.0)
                {
                    SetStage(Stage.FlushRankingsShot);
                }
                break;

            case Stage.FlushRankingsShot:
                if (elapsed < 0.45) return;

                // Record Dynamic Winner Celebration, Audio Finish/Celebration & Crowd/Taigan/Eagle checks!
                float orbitSweep = Mathf.Abs(_orbitAngleLaterInSpotlight - _orbitAngleAtStartOfSpotlight);
                Record("P07_DynamicWinnerCelebrationCameraAndPose",
                    _director.HasWinner && _director.WinnerHorseNumber > 0 && orbitSweep > 4.0f && _maxVictoryPoseBlend >= 0.75f && _cam.ActiveCinematicCameraPhase == "FinishWinnerCelebration",
                    $"winner=H{_director.WinnerHorseNumber} ({_director.WinnerParticipantName}), orbitSweep={orbitSweep:F1}deg, victoryPoseBlend={_maxVictoryPoseBlend:F2}, camPhase={_cam.ActiveCinematicCameraPhase}");

                Record("P08_FinishAndCelebrationAudioRouted",
                    _audio.FinishEventsRouted == 1 && _audio.CelebrationEventsRouted == 1 && _audio.CrowdBurstsRouted >= 2,
                    $"finishSignals={_audio.FinishEventsRouted}, celebrationFanfares={_audio.CelebrationEventsRouted}, totalCrowdBursts={_audio.CrowdBurstsRouted}, crowdVol={_audio.CurrentCrowdVolume:F2}");

                Record("P09_ProtectedRaceFinishCrowdTaigansEagles",
                    _race.finishedCount == 10 && _crowd.ActiveSpectatorAnimators > 0 && _crowd.ActiveSpectatorAnimators <= 26 && _crowd.FinishWavesTriggered >= 1
                    && _taigans != null && _taigans.whiteTaigan.rootTransform.position.z >= 1995f
                    && _eagles != null && _eagles.eagleWest.FlightState == EagleFlightState.FinishingPass,
                    $"fin={_race.finishedCount}/10, crowdActive={_crowd.ActiveSpectatorAnimators}/26, waves={_crowd.FinishWavesTriggered}, taiganZ={(_taigans != null ? _taigans.whiteTaigan.rootTransform.position.z : 0):F1}m");

                // Test Reset after Celebration!
                _flow.RequestReset();
                SetStage(Stage.TestReset);
                break;

            case Stage.TestReset:
                if (elapsed < 0.65) return;
                _culler.RefreshAllCulling(force: true);
                _festival.RefreshDistanceGates(force: true);

                float maxResetZErr = 0f;
                foreach (var m in _race.horseMovers)
                    maxResetZErr = Mathf.Max(maxResetZErr, Mathf.Abs(m.transform.position.z - 5.0f));

                Record("P10_ResetRestoresRaceCelebrationAudioAndCulling",
                    _flow.CurrentState == RaceFlowState.Ready && !_director.HasWinner && maxResetZErr < 0.05f
                    && _culler.StartGrassActive && _culler.StartKazansActive && !_festival.FinishKazanFxActiveNow,
                    $"state={_flow.CurrentState}, hasWinner={_director.HasWinner}, maxResetZErr={maxResetZErr:F4}m, startGrassRestored={_culler.StartGrassActive}, finishKazansCulled={!_festival.FinishKazanFxActiveNow}");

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

    private static float CalcAvgFps(List<float> dts, out float avgMs)
    {
        if (dts.Count == 0) { avgMs = 0f; return 0f; }
        float sum = 0f;
        for (int i = 0; i < dts.Count; i++) sum += dts[i];
        float avg = sum / dts.Count;
        avgMs = avg * 1000f;
        return 1f / Mathf.Max(0.0001f, avg);
    }

    private static void FinalizeAndWriteReport()
    {
        float fpsStart  = CalcAvgFps(_dtsStart,  out float msStart);
        float fpsMid    = CalcAvgFps(_dtsMid,    out float msMid);
        float fpsFinish = CalcAvgFps(_dtsFinish, out float msFinish);

        Record("P11_MeasuredRealtimeFPSAllZones",
            fpsStart >= 30f && fpsMid >= 40f && fpsFinish >= 35f,
            $"Start={fpsStart:F1}FPS ({msStart:F1}ms, n={_dtsStart.Count}) | Mid1000m={fpsMid:F1}FPS ({msMid:F1}ms, n={_dtsMid.Count}) | FinishFest={fpsFinish:F1}FPS ({msFinish:F1}ms, n={_dtsFinish.Count})");

        Record("P12_ZeroRuntimeErrorsAndExceptions",
            _runtimeErrors == 0 && _runtimeExceptions == 0,
            $"errors={_runtimeErrors}, exceptions={_runtimeExceptions}");

        int shotCount = Directory.Exists(ShotDir) ? Directory.GetFiles(ShotDir, "FinalPolish_*.png").Length : 0;
        Record("P13_All4FinalPolishHDScreenshotsCaptured", shotCount == 4, $"shots={shotCount}/4");

        int passed = 0;
        var sb = new StringBuilder();
        sb.AppendLine("=== FINAL POLISH PLAY MODE VERIFICATION RESULTS ===");
        foreach (var kv in _checks)
        {
            if (kv.Value.passed) passed++;
            sb.AppendLine($"{(kv.Value.passed ? "PASS" : "FAIL")} | {kv.Key} | {kv.Value.detail}");
        }
        sb.AppendLine($"TOTAL: {passed}/{_checks.Count} PASSED");
        File.WriteAllText(ReportFile, sb.ToString());
        Debug.Log($"[FinalPolish] Verification complete: {passed}/{_checks.Count} PASSED. Report: {ReportFile}");
    }
}
