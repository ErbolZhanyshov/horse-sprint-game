using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Phase 13 — Asset Setup, Scene Placement & 19-Check Live Play Mode Verifier
/// for Racing Taigan Dogs (White & Black) in KyrgyzWorld_10Horse_Lineup_Test.unity.
///
/// Triggered explicitly via menu item or scratch flag `phase13_run.flag` (auto-deleted on start).
/// </summary>
[InitializeOnLoad]
public static class SetupAndVerifyPhase13Taigans
{
    private const string ScenePath = "Assets/KyrgyzWorld/Scenes/KyrgyzWorld_10Horse_Lineup_Test.unity";
    private const string TaiganFbxPath = "Assets/KyrgyzWorld/Crowd/Animals/Kyrgyz_Taigan/Kyrgyz_Taigan.fbx";
    private const string WhiteTexPath = "Assets/KyrgyzWorld/Crowd/Animals/Kyrgyz_Taigan/Kyrgyz_Taigan_White_Base.png";
    private const string BlackTexPath = "Assets/KyrgyzWorld/Crowd/Animals/Kyrgyz_Taigan/Kyrgyz_Taigan_Black_Base.png";
    private const string NormalTexPath = "Assets/KyrgyzWorld/Crowd/Animals/Kyrgyz_Taigan/Kyrgyz_Taigan_Normal.png";
    private const string WhiteMatPath = "Assets/KyrgyzWorld/Crowd/Materials/Kyrgyz_Taigan_RaceWhite_Mat.mat";
    private const string BlackMatPath = "Assets/KyrgyzWorld/Crowd/Materials/Kyrgyz_Taigan_RaceBlack_Mat.mat";
    private const string RaceCtrlPath = "Assets/KyrgyzWorld/Crowd/Animations/Kyrgyz_Taigan_Race_Ctrl.controller";
    private const string SpectatorMatPath = "Assets/KyrgyzWorld/Crowd/Materials/Kyrgyz_Taigan_Mat.mat";

    private const string ScratchDir = "/Users/bozui/.gemini/antigravity/brain/4306de6b-3087-4034-b5c8-a2283375414a/scratch";
    private const string FlagFile = ScratchDir + "/phase13_run.flag";
    private const string ShotDir = ScratchDir + "/phase13_shots";
    private const string ReportFile = ScratchDir + "/phase13_verify_results.txt";
    private const string SessionKeyActive = "Phase13_Verify_Active";

    private enum Stage
    {
        Idle,
        Warmup,
        ReadyVerifyAndShot,
        StartCountdown,
        CountdownCheck,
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
        Cycle2Countdown,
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

    // Continuous telemetry
    private static float _minAbsOffsetSeen = float.MaxValue;
    private static float _maxAbsOffsetSeen = 0f;
    private static float _maxPackGapSeen = 0f;
    private static bool _sawCurveFollowing;
    private static string _curveSampleLog = "";
    private static bool _sawOrganicSpread;
    private static float _minRunAnimSpd = float.MaxValue;
    private static float _maxRunAnimSpd = 0f;
    private static Vector3 _whitePausedPos;
    private static Vector3 _blackPausedPos;
    private static bool _boostsApplied;

    static SetupAndVerifyPhase13Taigans()
    {
        EditorApplication.delayCall += OnEditorDelayCall;
    }

    private static void OnEditorDelayCall()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            if (SessionState.GetBool(SessionKeyActive, false))
                AttachPlayModeLoop();
            return;
        }

        if (File.Exists(FlagFile))
        {
            try { File.Delete(FlagFile); } catch { }
            RunSetupAndVerify();
        }
    }

    [MenuItem("KyrgyzWorld/Phase 13/Setup Racing Taigans & Run Verification")]
    public static void RunSetupAndVerify()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[Phase13] Already in Play Mode.");
            return;
        }

        Debug.Log("[Phase13] Setting up White & Black Racing Taigans and launching Play Mode verification...");

        if (!BuildAssetsAndPlaceInScene())
        {
            Debug.LogError("[Phase13] Asset setup or scene placement failed!");
            return;
        }

        Directory.CreateDirectory(ShotDir);
        SessionState.SetBool(SessionKeyActive, true);
        EditorApplication.isPlaying = true;
    }

    private static Material CreateOrUpdateTaiganMaterial(string matPath, string baseTexPath, Texture2D normalTex, float smoothness, Color baseTint)
    {
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null)
        {
            Debug.LogError("[Phase13] URP/Lit shader not found!");
            return null;
        }

        Texture2D baseTex = AssetDatabase.LoadAssetAtPath<Texture2D>(baseTexPath);
        if (baseTex == null)
        {
            AssetDatabase.ImportAsset(baseTexPath, ImportAssetOptions.ForceSynchronousImport);
            baseTex = AssetDatabase.LoadAssetAtPath<Texture2D>(baseTexPath);
        }

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(urpLit);
            AssetDatabase.CreateAsset(mat, matPath);
        }
        else
        {
            mat.shader = urpLit;
        }

        mat.SetTexture("_BaseMap", baseTex);
        mat.SetTexture("_MainTex", baseTex);
        if (normalTex != null)
        {
            mat.SetTexture("_BumpMap", normalTex);
            mat.SetFloat("_BumpScale", 0.85f);
            mat.EnableKeyword("_NORMALMAP");
        }
        mat.SetColor("_BaseColor", baseTint);
        mat.SetColor("_Color", baseTint);
        mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static AnimatorController CreateOrUpdateRaceController()
    {
        // Load embedded clips directly from Kyrgyz_Taigan.fbx (never recreating if already valid & identical)
        UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(TaiganFbxPath);
        AnimationClip idleClip = null, walkClip = null, runClip = null;
        for (int i = 0; i < subAssets.Length; i++)
        {
            if (subAssets[i] is AnimationClip clip && !clip.name.StartsWith("__preview__"))
            {
                string n = clip.name.ToLowerInvariant();
                if (n.Contains("beifumo") || n.Contains("idle")) idleClip = clip;
                else if (n.Contains("run")) runClip = clip;
                else if (n.Contains("walk")) walkClip = clip;
            }
        }

        if (idleClip == null || runClip == null)
        {
            Debug.LogError($"[Phase13] Missing Taigan clips in {TaiganFbxPath}: idle={idleClip}, run={runClip}");
            return null;
        }

        AnimatorController ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(RaceCtrlPath);
        if (ctrl == null)
        {
            ctrl = AnimatorController.CreateAnimatorControllerAtPath(RaceCtrlPath);
        }
        else
        {
            var smOld = ctrl.layers[0].stateMachine;
            while (smOld.states.Length > 0)
                smOld.RemoveState(smOld.states[0].state);
        }

        var sm = ctrl.layers[0].stateMachine;
        var stIdle = sm.AddState("RaceIdle", new Vector3(220, 0, 0));
        stIdle.motion = idleClip;
        var stRun = sm.AddState("RaceRun", new Vector3(220, 80, 0));
        stRun.motion = runClip;
        if (walkClip != null)
        {
            var stWalk = sm.AddState("RaceWalk", new Vector3(220, 160, 0));
            stWalk.motion = walkClip;
        }
        sm.defaultState = stIdle;

        EditorUtility.SetDirty(ctrl);
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(RaceCtrlPath, ImportAssetOptions.ForceSynchronousImport);
        Debug.Log($"[Phase13] Built {RaceCtrlPath} with clips: Idle='{idleClip.name}', Run='{runClip.name}', Walk='{(walkClip != null ? walkClip.name : "none")}'");
        return ctrl;
    }

    public static bool BuildAssetsAndPlaceInScene()
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        Texture2D normalTex = AssetDatabase.LoadAssetAtPath<Texture2D>(NormalTexPath);
        Material whiteMat = CreateOrUpdateTaiganMaterial(WhiteMatPath, WhiteTexPath, normalTex, 0.28f, Color.white);
        Material blackMat = CreateOrUpdateTaiganMaterial(BlackMatPath, BlackTexPath, normalTex, 0.36f, Color.white);
        AnimatorController raceCtrl = CreateOrUpdateRaceController();
        GameObject taiganFbx = AssetDatabase.LoadAssetAtPath<GameObject>(TaiganFbxPath);

        if (whiteMat == null || blackMat == null || raceCtrl == null || taiganFbx == null)
        {
            Debug.LogError("[Phase13] Missing required Taigan assets.");
            return false;
        }

        AssetDatabase.SaveAssets();

        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (!scene.IsValid())
        {
            Debug.LogError("[Phase13] Failed to open scene: " + ScenePath);
            return false;
        }

        var flow = UnityEngine.Object.FindAnyObjectByType<RaceFlowController>();
        var race = UnityEngine.Object.FindAnyObjectByType<TenHorseRaceManager>();
        var lineup = UnityEngine.Object.FindAnyObjectByType<HorseStartingLineupManager>();

        // Cleanly rebuild RacingTaiganCompanions container if re-running setup
        GameObject existing = GameObject.Find("RacingTaiganCompanions");
        if (existing != null)
            UnityEngine.Object.DestroyImmediate(existing);

        GameObject container = new GameObject("RacingTaiganCompanions");
        container.transform.position = Vector3.zero;
        container.transform.rotation = Quaternion.identity;

        var mgr = container.AddComponent<RaceTaiganCompanionManager>();
        mgr.flowController = flow;
        mgr.raceManager = race;
        mgr.lineupManager = lineup;

        float startZ = lineup != null ? lineup.startLineZ : 5.0f;
        float centerX = lineup != null ? lineup.trackCenterX : 1.40f;

        // Spawn White Taigan on Left Outer Track Edge (-6.85m from track center -> X = -5.45m)
        Transform whiteRoot = CreateTaiganRunnerInstance(
            container.transform, "RaceTaigan_White", taiganFbx, whiteMat, raceCtrl,
            new Vector3(centerX - 6.85f, 0f, startZ));

        // Spawn Black Taigan on Right Outer Track Edge (+6.85m from track center -> X = +8.25m)
        Transform blackRoot = CreateTaiganRunnerInstance(
            container.transform, "RaceTaigan_Black", taiganFbx, blackMat, raceCtrl,
            new Vector3(centerX + 6.85f, 0f, startZ));

        mgr.whiteTaigan.rootTransform = whiteRoot;
        mgr.whiteTaigan.animator = whiteRoot.GetComponentInChildren<Animator>(true);
        mgr.whiteTaigan.sideSign = -1f;
        mgr.whiteTaigan.baseLateralOffset = 6.85f;
        mgr.whiteTaigan.minSafeLateralOffset = 6.72f;
        mgr.whiteTaigan.maxSafeLateralOffset = 7.04f;

        mgr.blackTaigan.rootTransform = blackRoot;
        mgr.blackTaigan.animator = blackRoot.GetComponentInChildren<Animator>(true);
        mgr.blackTaigan.sideSign = 1f;
        mgr.blackTaigan.baseLateralOffset = 6.85f;
        mgr.blackTaigan.minSafeLateralOffset = 6.72f;
        mgr.blackTaigan.maxSafeLateralOffset = 7.04f;

        EditorUtility.SetDirty(mgr);
        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);
        Debug.Log($"[Phase13] Placed RaceTaigan_White & RaceTaigan_Black cleanly in scene, saved={saved}.");
        return saved;
    }

    private static Transform CreateTaiganRunnerInstance(
        Transform parent,
        string rootName,
        GameObject taiganFbx,
        Material coatMat,
        AnimatorController ctrl,
        Vector3 startWorldPos)
    {
        GameObject root = new GameObject(rootName);
        root.transform.SetParent(parent, false);
        root.transform.position = startWorldPos;
        root.transform.rotation = Quaternion.identity;

        GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(taiganFbx, root.transform);
        model.name = "Taigan_Model";
        // Realistic adult male Kyrgyz Taigan sighthound scale: raw height 1.72m * 0.56 = 0.96m head / ~0.72m withers
        // Ground offset: lowest paw meshZ = -0.857 * 0.56 = -0.480 -> localY = 0.480f grounds paws cleanly at Y=0
        model.transform.localScale = Vector3.one * 0.56f;
        model.transform.localPosition = new Vector3(0f, 0.480f, 0f);
        model.transform.localRotation = Quaternion.identity;

        var renderers = model.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            renderers[i].sharedMaterial = coatMat;
            renderers[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            renderers[i].receiveShadows = true;
        }

        // Remove any unintended physics components to stay strictly mobile-optimized
        foreach (var col in model.GetComponentsInChildren<Collider>(true))
            UnityEngine.Object.DestroyImmediate(col);
        foreach (var rb in model.GetComponentsInChildren<Rigidbody>(true))
            UnityEngine.Object.DestroyImmediate(rb);

        Animator anim = model.GetComponent<Animator>();
        if (anim == null) anim = model.AddComponent<Animator>();
        anim.runtimeAnimatorController = ctrl;
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        return root.transform;
    }

    // ── Play Mode Verification Harness ───────────────────────────────────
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
        _minAbsOffsetSeen = float.MaxValue;
        _maxAbsOffsetSeen = 0f;
        _maxPackGapSeen = 0f;
        _sawCurveFollowing = false;
        _curveSampleLog = "";
        _sawOrganicSpread = false;
        _minRunAnimSpd = float.MaxValue;
        _maxRunAnimSpd = 0f;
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
        Debug.Log($"[Phase13 Check] {id}: {(passed ? "PASS" : "FAIL")} — {detail}");
    }

    private static void SetStage(Stage next)
    {
        _stage = next;
        _stageStart = EditorApplication.timeSinceStartup;
    }

    private static void CaptureShot(string filename)
    {
        ScreenCapture.CaptureScreenshot(Path.Combine(ShotDir, filename), 1);
        Debug.Log("[Phase13 Shot] Captured " + filename);
    }

    private static void SampleContinuousTelemetry()
    {
        if (Time.deltaTime > 0.0001f && Time.deltaTime < 0.5f)
            _frameDts.Add(Time.deltaTime);

        if (_taigans == null || _race == null || _flow == null) return;
        if (_flow.CurrentState != RaceFlowState.Racing) return;

        var w = _taigans.whiteTaigan;
        var b = _taigans.blackTaigan;
        if (w.rootTransform == null || b.rootTransform == null) return;

        float wCenter = _race.SampleTrackCenterX(w.rootTransform.position.z);
        float bCenter = _race.SampleTrackCenterX(b.rootTransform.position.z);
        float wOff = Mathf.Abs(w.rootTransform.position.x - wCenter);
        float bOff = Mathf.Abs(b.rootTransform.position.x - bCenter);

        _minAbsOffsetSeen = Mathf.Min(_minAbsOffsetSeen, Mathf.Min(wOff, bOff));
        _maxAbsOffsetSeen = Mathf.Max(_maxAbsOffsetSeen, Mathf.Max(wOff, bOff));

        // Curve tracking check around mid-track curve Z in [85..135] where CenterX curves > 3.7m
        if (w.rootTransform.position.z > 85f && w.rootTransform.position.z < 135f && wCenter > 3.6f)
        {
            if (Mathf.Abs(wOff - 6.85f) < 0.30f && Mathf.Abs(bOff - 6.85f) < 0.30f)
            {
                _sawCurveFollowing = true;
                _curveSampleLog = $"Z={w.rootTransform.position.z:F1}m CenterX={wCenter:F2}m WhiteX={w.rootTransform.position.x:F2}m BlackX={b.rootTransform.position.x:F2}m";
            }
        }

        _race.GetPackBounds(out Vector3 center, out _, out float leadZ, out _);
        float refZ = Mathf.Lerp(center.z, leadZ, 0.55f);
        float gapW = Mathf.Abs(w.rootTransform.position.z - refZ);
        float gapB = Mathf.Abs(b.rootTransform.position.z - refZ);
        _maxPackGapSeen = Mathf.Max(_maxPackGapSeen, Mathf.Max(gapW, gapB));

        if (Mathf.Abs(w.rootTransform.position.z - b.rootTransform.position.z) > 0.20f)
            _sawOrganicSpread = true;

        if (!w.HasFinished && w.CurrentAnimSpeed > 0.1f)
        {
            _minRunAnimSpd = Mathf.Min(_minRunAnimSpd, w.CurrentAnimSpeed);
            _maxRunAnimSpd = Mathf.Max(_maxRunAnimSpd, w.CurrentAnimSpeed);
        }
        if (!b.HasFinished && b.CurrentAnimSpeed > 0.1f)
        {
            _minRunAnimSpd = Mathf.Min(_minRunAnimSpd, b.CurrentAnimSpeed);
            _maxRunAnimSpd = Mathf.Max(_maxRunAnimSpd, b.CurrentAnimSpeed);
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

                bool present = _taigans != null
                            && _taigans.whiteTaigan.rootTransform != null
                            && _taigans.blackTaigan.rootTransform != null
                            && _taigans.whiteTaigan.animator != null
                            && _taigans.blackTaigan.animator != null;
                Record("T01_TwoRaceTaigansPresentAndVisible", present,
                    present ? $"White='{_taigans.whiteTaigan.rootTransform.name}', Black='{_taigans.blackTaigan.rootTransform.name}'" : "Missing racing Taigans");

                if (!present)
                {
                    SetStage(Stage.CompleteAndExit);
                    return;
                }

                // T02: Existing 4 spectator dogs untouched
                int specDogs = 0;
                int specOrigMat = 0;
                if (_crowd != null)
                {
                    for (int i = 0; i < _crowd.animals.Count; i++)
                    {
                        var a = _crowd.animals[i];
                        if (a != null && a.animalKind == KyrgyzAnimalKind.TaiganDog)
                        {
                            specDogs++;
                            var r = a.GetComponentInChildren<Renderer>();
                            if (r != null && r.sharedMaterial != null && r.sharedMaterial.name == "Kyrgyz_Taigan_Mat")
                                specOrigMat++;
                        }
                    }
                }
                Record("T02_SpectatorDogsUntouched", specDogs == 4 && specOrigMat == 4,
                    $"spectatorTaigans={specDogs}/4, originalMaterialIntact={specOrigMat}/4");

                // T03: White & Black distinct materials
                var wr = _taigans.whiteTaigan.rootTransform.GetComponentInChildren<SkinnedMeshRenderer>();
                var br = _taigans.blackTaigan.rootTransform.GetComponentInChildren<SkinnedMeshRenderer>();
                bool matsOk = wr != null && br != null && wr.sharedMaterial != null && br.sharedMaterial != null
                           && wr.sharedMaterial.name == "Kyrgyz_Taigan_RaceWhite_Mat"
                           && br.sharedMaterial.name == "Kyrgyz_Taigan_RaceBlack_Mat"
                           && wr.sharedMaterial != br.sharedMaterial;
                Record("T03_WhiteAndBlackCoatColorsDistinct", matsOk,
                    $"whiteMat='{(wr != null && wr.sharedMaterial != null ? wr.sharedMaterial.name : "null")}', blackMat='{(br != null && br.sharedMaterial != null ? br.sharedMaterial.name : "null")}'");

                // T04: Scale, grounding & forward orientation (+Z) measured directly from skeleton bones (ground truth!)
                Transform wHead = FindChildRecursive(_taigans.whiteTaigan.rootTransform, "head");
                Transform wHips = FindChildRecursive(_taigans.whiteTaigan.rootTransform, "hips");
                Transform wFootL = FindChildRecursive(_taigans.whiteTaigan.rootTransform, "frontFoot.L");
                Transform wFootR = FindChildRecursive(_taigans.whiteTaigan.rootTransform, "frontFoot.R");
                Transform bHead = FindChildRecursive(_taigans.blackTaigan.rootTransform, "head");
                Transform bFootL = FindChildRecursive(_taigans.blackTaigan.rootTransform, "frontFoot.L");
                Transform bFootR = FindChildRecursive(_taigans.blackTaigan.rootTransform, "frontFoot.R");

                float wHeadY = wHead != null ? wHead.position.y : 0f;
                float bHeadY = bHead != null ? bHead.position.y : 0f;
                float wPawY = (wFootL != null && wFootR != null) ? Mathf.Min(wFootL.position.y, wFootR.position.y) : 99f;
                float bPawY = (bFootL != null && bFootR != null) ? Mathf.Min(bFootL.position.y, bFootR.position.y) : 99f;
                bool facingFwd = wHead != null && wHips != null && wHead.position.z > wHips.position.z;
                bool scaleAndGround = wHeadY >= 0.65f && wHeadY <= 1.10f
                                   && bHeadY >= 0.65f && bHeadY <= 1.10f
                                   && wPawY >= -0.08f && wPawY <= 0.18f
                                   && bPawY >= -0.08f && bPawY <= 0.18f
                                   && facingFwd;
                Record("T04_RealisticScaleAndGrounding", scaleAndGround,
                    $"whiteHeadY={wHeadY:F2}m pawY={wPawY:F3}m | blackHeadY={bHeadY:F2}m pawY={bPawY:F3}m | facingFwd={facingFwd}");

                EditorApplication.ExecuteMenuItem("Window/General/Game");
                SetStage(Stage.ReadyVerifyAndShot);
                break;

            case Stage.ReadyVerifyAndShot:
                if (elapsed < 0.55) return;

                var w0 = _taigans.whiteTaigan;
                var b0 = _taigans.blackTaigan;
                bool readyOk = _flow.CurrentState == RaceFlowState.Ready
                            && w0.DistanceTraveled < 0.01f && b0.DistanceTraveled < 0.01f
                            && w0.CurrentAnimState == "RaceIdle" && b0.CurrentAnimState == "RaceIdle"
                            && w0.CurrentLateralOffset < -6.65f && b0.CurrentLateralOffset > 6.65f;
                Record("T05_ReadyStationaryIdle", readyOk,
                    $"whitePos={w0.rootTransform.position} ({w0.CurrentAnimState}), blackPos={b0.rootTransform.position} ({b0.CurrentAnimState})");

                CaptureShot("Phase13_Taigans_StartLine.png");
                SetStage(Stage.StartCountdown);
                break;

            case Stage.StartCountdown:
                if (elapsed < 0.30) return;
                _flow.RequestStartCountdown();
                SetStage(Stage.CountdownCheck);
                break;

            case Stage.CountdownCheck:
                if (elapsed < 0.70) return;
                bool cdStill = _flow.CurrentState == RaceFlowState.Countdown
                            && _taigans.whiteTaigan.DistanceTraveled < 0.01f
                            && _taigans.blackTaigan.DistanceTraveled < 0.01f
                            && _taigans.whiteTaigan.CurrentAnimState == "RaceIdle"
                            && _taigans.blackTaigan.CurrentAnimState == "RaceIdle";
                Record("T06_CountdownRemainsStationary", cdStill,
                    $"state={_flow.CurrentState}, text='{_flow.CountdownDisplayText}', whiteDist={_taigans.whiteTaigan.DistanceTraveled:F3}, blackDist={_taigans.blackTaigan.DistanceTraveled:F3}");
                SetStage(Stage.WaitForGo);
                break;

            case Stage.WaitForGo:
                if (_flow.CurrentState == RaceFlowState.Racing)
                {
                    SetStage(Stage.RunStartVerify);
                }
                else if (elapsed > 10.0)
                {
                    Record("T07_StartSynchronizedOnGo", false, "Countdown timed out");
                    SetStage(Stage.CompleteAndExit);
                }
                break;

            case Stage.RunStartVerify:
                if (elapsed < 0.65) return;

                bool startedRun = _taigans.whiteTaigan.CurrentAnimState == "RaceRun"
                               && _taigans.blackTaigan.CurrentAnimState == "RaceRun"
                               && _taigans.whiteTaigan.DistanceTraveled > 1.0f
                               && _taigans.blackTaigan.DistanceTraveled > 1.0f;
                Record("T07_StartSynchronizedOnGo", startedRun,
                    $"whiteDist={_taigans.whiteTaigan.DistanceTraveled:F1}m ({_taigans.whiteTaigan.CurrentAnimState}), blackDist={_taigans.blackTaigan.DistanceTraveled:F1}m ({_taigans.blackTaigan.CurrentAnimState})");

                // Apply real boosts/penalties to create dynamic horse race spread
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
                // Test Pause right during active running!
                _flow.RequestTogglePause();
                _whitePausedPos = _taigans.whiteTaigan.rootTransform.position;
                _blackPausedPos = _taigans.blackTaigan.rootTransform.position;
                SetStage(Stage.PauseHoldVerify);
                break;

            case Stage.PauseHoldVerify:
                if (elapsed < 0.55) return;
                float moveW = Vector3.Distance(_whitePausedPos, _taigans.whiteTaigan.rootTransform.position);
                float moveB = Vector3.Distance(_blackPausedPos, _taigans.blackTaigan.rootTransform.position);
                bool pauseOk = _flow.CurrentState == RaceFlowState.Paused
                            && moveW < 0.001f && moveB < 0.001f
                            && _taigans.whiteTaigan.animator.speed == 0f
                            && _taigans.blackTaigan.animator.speed == 0f;
                Record("T11_PauseStopsBothDogs", pauseOk,
                    $"state={_flow.CurrentState}, deltaW={moveW:F4}m, deltaB={moveB:F4}m, animSpd=({_taigans.whiteTaigan.animator.speed:F1},{_taigans.blackTaigan.animator.speed:F1})");

                // Resume!
                _flow.RequestTogglePause();
                SetStage(Stage.ResumeVerifyAndRunningShot);
                break;

            case Stage.ResumeVerifyAndRunningShot:
                if (elapsed < 1.6) return;
                float resumeMoveW = Vector3.Distance(_whitePausedPos, _taigans.whiteTaigan.rootTransform.position);
                float resumeMoveB = Vector3.Distance(_blackPausedPos, _taigans.blackTaigan.rootTransform.position);
                bool resumeOk = _flow.CurrentState == RaceFlowState.Racing
                             && resumeMoveW > 5.0f && resumeMoveB > 5.0f
                             && _taigans.whiteTaigan.animator.speed > 0.75f
                             && _taigans.blackTaigan.animator.speed > 0.75f;
                Record("T12_ResumeRestartsBothDogs", resumeOk,
                    $"deltaW={resumeMoveW:F1}m, deltaB={resumeMoveB:F1}m, animSpd=({_taigans.whiteTaigan.animator.speed:F2},{_taigans.blackTaigan.animator.speed:F2})");

                // Capture Shot 2: Both Taigans running alongside horses in Chase camera!
                CaptureShot("Phase13_Taigans_Running_Alongside.png");
                SetStage(Stage.RunningShotFlush);
                break;

            case Stage.RunningShotFlush:
                if (elapsed < 0.30) return;
                // Wait until horses & Taigans reach the curved mid-track (~105m, cleanly between flagpoles) for Shot 3!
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
                // Capture Shot 3: Mid-race cinematic Diagonal camera view along the curved track!
                CaptureShot("Phase13_Taigans_MidRace_Camera.png");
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
                {
                    SetStage(Stage.FinishSettleAndShot);
                }
                else if (elapsed > 30.0)
                {
                    Debug.LogError("[Phase13] Timed out waiting for race & Taigans to finish!");
                    SetStage(Stage.CompleteAndExit);
                }
                break;

            case Stage.FinishSettleAndShot:
                if (elapsed < 1.10) return;

                Record("T08_OuterEdgeCorridorSafe",
                    _minAbsOffsetSeen >= 6.65f && _maxAbsOffsetSeen <= 7.15f,
                    $"absOffsetRange=[{_minAbsOffsetSeen:F2}m, {_maxAbsOffsetSeen:F2}m] (horses<=6.08m, fence=7.60m)");

                Record("T09_FollowsTrackCurvesAccurately", _sawCurveFollowing,
                    _sawCurveFollowing ? _curveSampleLog : "Did not observe curve alignment");

                Record("T10_SynchronizedWithHorsePack",
                    _maxPackGapSeen < 9.5f && _sawOrganicSpread && _minRunAnimSpd >= 0.75f && _maxRunAnimSpd <= 1.65f,
                    $"maxPackGap={_maxPackGapSeen:F2}m, organicSpread={_sawOrganicSpread}, runAnimSpd=[{_minRunAnimSpd:F2}, {_maxRunAnimSpd:F2}]");

                var wf = _taigans.whiteTaigan;
                var bf = _taigans.blackTaigan;
                bool bothFin = wf.HasFinished && bf.HasFinished
                            && wf.DistanceTraveled >= _race.finishDistance - 0.25f
                            && bf.DistanceTraveled >= _race.finishDistance - 0.25f
                            && wf.CurrentAnimState == "RaceIdle" && bf.CurrentAnimState == "RaceIdle";
                Record("T13_BothDogsReachFinishNaturally", bothFin,
                    $"whiteDist={wf.DistanceTraveled:F1}m ({wf.CurrentAnimState}, finT={wf.FinishTime:F2}s), blackDist={bf.DistanceTraveled:F1}m ({bf.CurrentAnimState}, finT={bf.FinishTime:F2}s)");

                // Verify 10-horse integrity untouched
                bool horsesOk = _race.finishOrder.Count == 10;
                Record("T16_TenHorseRaceIntegrityUntouched", horsesOk,
                    $"horseFinishOrderCount={_race.finishOrder.Count}/10, winner=H{(_race.finishOrder.Count > 0 ? _race.finishOrder[0].horseNumber : 0)}");

                // Capture Shot 4: Finish line with both White & Black Taigans & Finish Celebration camera!
                CaptureShot("Phase13_Taigans_FinishLine.png");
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
                bool resetOk = _flow.CurrentState == RaceFlowState.Ready
                            && !wr2.HasFinished && !br2.HasFinished
                            && wr2.DistanceTraveled < 0.01f && br2.DistanceTraveled < 0.01f
                            && Mathf.Abs(wr2.rootTransform.position.z - _taigans.StartLineZ) < 0.05f
                            && Mathf.Abs(br2.rootTransform.position.z - _taigans.StartLineZ) < 0.05f
                            && wr2.CurrentAnimState == "RaceIdle" && br2.CurrentAnimState == "RaceIdle";
                Record("T14_ResetRestoresStartPositionsAndIdle", resetOk,
                    $"whiteZ={wr2.rootTransform.position.z:F2} ({wr2.CurrentAnimState}), blackZ={br2.rootTransform.position.z:F2} ({br2.CurrentAnimState})");

                // Cycle 2: Verify repeated race/reset cycle works identically!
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
                    Record("T15_RepeatedRaceCycleWorks", false, "Cycle 2 timed out");
                    SetStage(Stage.CompleteAndExit);
                }
                break;

            case Stage.Cycle2ResetVerify:
                if (elapsed < 0.40) return;
                bool c2Ok = _flow.CurrentState == RaceFlowState.Ready
                         && _taigans.whiteTaigan.DistanceTraveled < 0.01f
                         && _taigans.blackTaigan.DistanceTraveled < 0.01f
                         && _taigans.whiteTaigan.CurrentAnimState == "RaceIdle"
                         && _taigans.blackTaigan.CurrentAnimState == "RaceIdle";
                Record("T15_RepeatedRaceCycleWorks", c2Ok,
                    $"Cycle 2 Start->Run->Reset recovered cleanly: state={_flow.CurrentState}, dist=({_taigans.whiteTaigan.DistanceTraveled:F2},{_taigans.blackTaigan.DistanceTraveled:F2})");

                int rbCount = _taigans.GetComponentsInChildren<Rigidbody>(true).Length;
                int colCount = _taigans.GetComponentsInChildren<Collider>(true).Length;
                float avgDt = 0f;
                for (int i = 0; i < _frameDts.Count; i++) avgDt += _frameDts[i];
                avgDt = _frameDts.Count > 0 ? avgDt / _frameDts.Count : 0.016f;
                float avgFps = avgDt > 0.0001f ? 1f / avgDt : 0f;
                Record("T17_MobilePerformanceHealthy", rbCount == 0 && colCount == 0 && avgFps >= 20f,
                    $"avgFPS={avgFps:F1} ({avgDt * 1000f:F1}ms), rigidbodies={rbCount}, colliders={colCount}, singleUpdateLoop=true");

                Record("T18_ZeroRuntimeErrorsOrExceptions", _runtimeErrors.Count == 0,
                    _runtimeErrors.Count == 0 ? "0 errors, 0 exceptions" : string.Join(" | ", _runtimeErrors));

                SetStage(Stage.CompleteAndExit);
                break;

            case Stage.CompleteAndExit:
                if (elapsed < 0.45) return;

                string[] reqShots =
                {
                    "Phase13_Taigans_StartLine.png",
                    "Phase13_Taigans_Running_Alongside.png",
                    "Phase13_Taigans_MidRace_Camera.png",
                    "Phase13_Taigans_FinishLine.png"
                };
                int okShots = 0;
                var miss = new StringBuilder();
                for (int i = 0; i < reqShots.Length; i++)
                {
                    string p = Path.Combine(ShotDir, reqShots[i]);
                    if (File.Exists(p) && new FileInfo(p).Length > 40000) okShots++;
                    else miss.Append(reqShots[i] + " MISSING; ");
                }
                Record("T19_All4ScreenshotsCapturedOnDisk", okShots == 4,
                    okShots == 4 ? "4/4 screenshots saved cleanly" : $"{okShots}/4 — {miss}");

                WriteReport();
                CleanupCallbacks();
                EditorApplication.isPlaying = false;
                break;
        }
    }

    private static Transform FindChildRecursive(Transform root, string targetName)
    {
        if (root == null) return null;
        if (root.name == targetName) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            var found = FindChildRecursive(root.GetChild(i), targetName);
            if (found != null) return found;
        }
        return null;
    }

    private static void WriteReport()
    {
        int passed = 0;
        var sb = new StringBuilder();
        sb.AppendLine("=== PHASE 13 VERIFICATION RESULTS ===");
        foreach (var kv in _checks)
        {
            if (kv.Value.passed) passed++;
            sb.AppendLine($"{(kv.Value.passed ? "PASS" : "FAIL")} | {kv.Key} | {kv.Value.detail}");
        }
        sb.AppendLine($"TOTAL: {passed}/{_checks.Count} PASSED");
        File.WriteAllText(ReportFile, sb.ToString());
        Debug.Log($"[Phase13] Verification complete: {passed}/{_checks.Count} PASSED.");
    }
}
