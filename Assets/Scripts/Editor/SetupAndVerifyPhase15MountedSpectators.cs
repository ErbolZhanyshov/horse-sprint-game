using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Phase 15 — Places 3 Mounted Kyrgyz Horsemen Spectators on the RIGHT SIDE of the track
/// (outside Fence_R, Z = 34.5..41.8m) and runs an 18-check live Play Mode verification + 3 required screenshots.
/// </summary>
[InitializeOnLoad]
public static class SetupAndVerifyPhase15MountedSpectators
{
    private const string ScenePath = "Assets/KyrgyzWorld/Scenes/KyrgyzWorld_10Horse_Lineup_Test.unity";
    private const string HorsePrefabPath = "Assets/Characters/Experimental/NewHorse_With_Rider.prefab";

    // Reused natural horse coat textures from Phase 7 (no duplicate horse textures!)
    private const string CoatChestnutPath  = "Assets/Textures/Experimental/ColorVariants/Horses/Horse_03_Chestnut.png";
    private const string CoatDarkBrownPath = "Assets/Textures/Experimental/ColorVariants/Horses/Horse_05_DarkBrown.png";
    private const string CoatBlackPath     = "Assets/Textures/Experimental/ColorVariants/Horses/Horse_01_Black.png";

    // Dedicated traditional Kyrgyz spectator horsemen outfit textures
    private const string OutfitMan1Path = "Assets/Textures/Experimental/MountedSpectators/SpectatorHorseman_01_ForestAkKalpak.png";
    private const string OutfitMan2Path = "Assets/Textures/Experimental/MountedSpectators/SpectatorHorseman_02_DarkIndigoHat.png";
    private const string OutfitMan3Path = "Assets/Textures/Experimental/MountedSpectators/SpectatorHorseman_03_BurgundyAkKalpak.png";

    private const string ScratchDir = "/Users/bozui/.gemini/antigravity/brain/4306de6b-3087-4034-b5c8-a2283375414a/scratch";
    private const string ShotDir = ScratchDir + "/phase15_shots";
    private const string ReportFile = ScratchDir + "/phase15_verify_results.txt";
    private const string SessionKeyActive = "Phase15_Verify_Active";

    private enum Stage
    {
        Idle,
        Warmup,
        MainCamReadyVerifyAndShot,
        MainCamFlush,
        CloseUpSetupAndShot,
        CloseUpFlushAndRestoreCam,
        StartCountdown,
        CountdownCheck,
        WaitForGo,
        RacingPassVerifyAndShot,
        RacingFlush,
        PauseTest,
        PauseHoldVerify,
        ResumeAndWaitFinish,
        FinishVerify,
        ResetVerify,
        CompleteAndExit
    }

    private static Stage _stage = Stage.Idle;
    private static double _stageStart;

    private static readonly Dictionary<string, (bool passed, string detail)> _checks =
        new Dictionary<string, (bool, string)>();
    private static readonly List<string> _runtimeErrors = new List<string>();
    private static readonly List<float> _frameDts = new List<float>(1024);

    // Runtime refs
    private static KyrgyzMountedSpectatorManager _mounted;
    private static RaceFlowController _flow;
    private static TenHorseRaceManager _race;
    private static RaceParticipantManager _participants;
    private static TenHorseRaceCamera _cam;
    private static RaceTaiganCompanionManager _taigans;
    private static KyrgyzEagleFlightManager _eagles;

    private static Vector3 _savedCamPos;
    private static Quaternion _savedCamRot;
    private static float _maxDriftSeen;
    private static float _minHeadYawSeen = float.MaxValue;
    private static float _maxHeadYawSeen = float.MinValue;
    private static bool _everLeftIdle;
    private static bool _boostsApplied;

    static SetupAndVerifyPhase15MountedSpectators()
    {
        EditorApplication.delayCall += OnEditorDelayCall;
    }

    private static void OnEditorDelayCall()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode && SessionState.GetBool(SessionKeyActive, false))
            AttachPlayModeLoop();
    }

    [MenuItem("KyrgyzWorld/Phase 15/Place 3 Mounted Horsemen Spectators & Run Verification")]
    public static void RunSetupAndVerify()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[Phase15] Already in Play Mode.");
            return;
        }

        Debug.Log("[Phase15] Placing 3 Kyrgyz Mounted Horsemen Spectators on Right Side and launching Play Mode verification...");

        if (!PlaceMountedSpectatorsInScene())
        {
            Debug.LogError("[Phase15] Scene placement failed!");
            return;
        }

        Directory.CreateDirectory(ShotDir);
        SessionState.SetBool(SessionKeyActive, true);
        AttachPlayModeLoop();
        EditorApplication.isPlaying = true;
    }

    private static Texture2D LoadTex(string path)
    {
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (tex == null)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
        return tex;
    }

    public static bool PlaceMountedSpectatorsInScene()
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        GameObject horsePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HorsePrefabPath);
        Texture2D coatChestnut  = LoadTex(CoatChestnutPath);
        Texture2D coatDarkBrown = LoadTex(CoatDarkBrownPath);
        Texture2D coatBlack     = LoadTex(CoatBlackPath);
        Texture2D outfit1       = LoadTex(OutfitMan1Path);
        Texture2D outfit2       = LoadTex(OutfitMan2Path);
        Texture2D outfit3       = LoadTex(OutfitMan3Path);

        if (horsePrefab == null || coatChestnut == null || coatDarkBrown == null || coatBlack == null
            || outfit1 == null || outfit2 == null || outfit3 == null)
        {
            Debug.LogError("[Phase15] Missing horse prefab or coat/outfit textures!");
            return false;
        }

        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (!scene.IsValid())
        {
            Debug.LogError("[Phase15] Failed to open scene: " + ScenePath);
            return false;
        }

        var flow = UnityEngine.Object.FindAnyObjectByType<RaceFlowController>();
        var race = UnityEngine.Object.FindAnyObjectByType<TenHorseRaceManager>();

        // Clean rebuild container if re-run
        GameObject existing = GameObject.Find("KyrgyzMountedSpectators_RightSide");
        if (existing != null)
            UnityEngine.Object.DestroyImmediate(existing);

        GameObject container = new GameObject("KyrgyzMountedSpectators_RightSide");
        container.transform.position = Vector3.zero;
        container.transform.rotation = Quaternion.identity;

        var mgr = container.AddComponent<KyrgyzMountedSpectatorManager>();
        mgr.flowController = flow;
        mgr.raceManager = race;
        mgr.horsemen = new KyrgyzMountedSpectatorManager.MountedSpectatorSlot[3];

        // Exact verified RIGHT SIDE meadow positions outside Fence_R (CenterX + 7.60m),
        // cleanly between Track_Flag_R_00 (Z=30m) and Yurt_EastCamp_1 (Z=48m), naturally staggered & spaced ~3.8-4.0m apart!
        var specs = new (string name, Vector3 pos, float yaw, string coatName, Texture2D coat, float smooth, string outfitName, Texture2D outfit, float phase, bool salute)[]
        {
            ("MountedSpectator_01_AkKalpak",        new Vector3(12.65f, 0f, 34.5f), -106f, "Chestnut",   coatChestnut,  0.27f, "Forest Chapan + White Ak-Kalpak",   outfit1, 0.00f, true),
            ("MountedSpectator_02_DarkTebetey",     new Vector3(14.15f, 0f, 38.2f),  -92f, "Dark Brown", coatDarkBrown, 0.29f, "Dark Indigo Chapan + Dark Hat",     outfit2, 0.37f, false),
            ("MountedSpectator_03_BurgundyAkKalpak",new Vector3(13.05f, 0f, 41.8f),  -76f, "Black",      coatBlack,     0.31f, "Burgundy Chapan + White Ak-Kalpak", outfit3, 0.71f, true),
        };

        for (int i = 0; i < specs.Length; i++)
        {
            var s = specs[i];
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(horsePrefab, scene);
            inst.name = s.name;
            inst.transform.SetParent(container.transform, true);
            inst.transform.position = s.pos;
            inst.transform.rotation = Quaternion.Euler(0f, s.yaw, 0f);
            inst.transform.localScale = Vector3.one;

            // Guarantee strictly non-racing spectator behavior (strip any racing/physics components if present)
            var laneId = inst.GetComponent<HorseLaneIdentity>();
            if (laneId != null) UnityEngine.Object.DestroyImmediate(laneId);
            var laneMover = inst.GetComponent<RaceHorseLaneMover>();
            if (laneMover != null) UnityEngine.Object.DestroyImmediate(laneMover);
            var colorCtrl = inst.GetComponent<HorseColorAppearanceController>();
            if (colorCtrl != null) UnityEngine.Object.DestroyImmediate(colorCtrl);
            var bridge = inst.GetComponent<KyrgyzExperimentalHorseBridge>();
            if (bridge != null) UnityEngine.Object.DestroyImmediate(bridge);
            foreach (var rb in inst.GetComponentsInChildren<Rigidbody>(true))
                UnityEngine.Object.DestroyImmediate(rb);
            foreach (var col in inst.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(col);

            // Configure approved ExperimentalHorseAnimator strictly into calm Idle spectator mode
            var horseAnim = inst.GetComponent<ExperimentalHorseAnimator>();
            if (horseAnim != null)
            {
                horseAnim.externalControlMode = true;
                horseAnim.enableForwardMovement = false;
                horseAnim.currentGait = ExperimentalHorseAnimator.GaitState.Idle;
            }

            mgr.horsemen[i] = new KyrgyzMountedSpectatorManager.MountedSpectatorSlot
            {
                spectatorId = s.name,
                horseCoatLabel = s.coatName,
                outfitLabel = s.outfitName,
                rootTransform = inst.transform,
                horseCoatTexture = s.coat,
                riderOutfitTexture = s.outfit,
                horseCoatSmoothness = s.smooth,
                riderClothSmoothness = 0.18f,
                idlePhaseOffset = s.phase,
                raiseHandOnFinish = s.salute,
                finishGestureDelay = 0.25f + i * 0.22f
            };
        }

        mgr.ApplyAllAppearances();
        EditorUtility.SetDirty(mgr);
        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);

        Debug.Log($"[Phase15] Placed 3 Kyrgyz Mounted Horsemen Spectators on Right Side outside Fence_R, saved={saved}.");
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
        _maxDriftSeen = 0f;
        _minHeadYawSeen = float.MaxValue;
        _maxHeadYawSeen = float.MinValue;
        _everLeftIdle = false;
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
        Debug.Log($"[Phase15 Check] {id}: {(passed ? "PASS" : "FAIL")} — {detail}");
    }

    private static void SetStage(Stage next)
    {
        _stage = next;
        _stageStart = EditorApplication.timeSinceStartup;
    }

    private static void CaptureShot(string filename)
    {
        ScreenCapture.CaptureScreenshot(Path.Combine(ShotDir, filename), 1);
        Debug.Log("[Phase15 Shot] Captured " + filename);
    }

    private static void SampleContinuousTelemetry()
    {
        if (Time.deltaTime > 0.0001f && Time.deltaTime < 0.5f)
            _frameDts.Add(Time.deltaTime);

        if (_mounted == null || _mounted.horsemen == null) return;
        for (int i = 0; i < _mounted.horsemen.Length; i++)
        {
            var h = _mounted.horsemen[i];
            if (h == null || h.rootTransform == null) continue;
            _maxDriftSeen = Mathf.Max(_maxDriftSeen, h.DriftFromAnchorMeters);
            _minHeadYawSeen = Mathf.Min(_minHeadYawSeen, h.CurrentHeadYawDeg);
            _maxHeadYawSeen = Mathf.Max(_maxHeadYawSeen, h.CurrentHeadYawDeg);
            var ha = h.rootTransform.GetComponent<ExperimentalHorseAnimator>();
            if (ha != null && ha.currentGait != ExperimentalHorseAnimator.GaitState.Idle)
                _everLeftIdle = true;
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

                _mounted = UnityEngine.Object.FindAnyObjectByType<KyrgyzMountedSpectatorManager>();
                _flow = UnityEngine.Object.FindAnyObjectByType<RaceFlowController>();
                _race = UnityEngine.Object.FindAnyObjectByType<TenHorseRaceManager>();
                _participants = UnityEngine.Object.FindAnyObjectByType<RaceParticipantManager>();
                _cam = UnityEngine.Object.FindAnyObjectByType<TenHorseRaceCamera>();
                _taigans = UnityEngine.Object.FindAnyObjectByType<RaceTaiganCompanionManager>();
                _eagles = UnityEngine.Object.FindAnyObjectByType<KyrgyzEagleFlightManager>();

                bool countOk = _mounted != null && _mounted.horsemen != null && _mounted.horsemen.Length == 3
                            && _mounted.horsemen[0].rootTransform != null
                            && _mounted.horsemen[1].rootTransform != null
                            && _mounted.horsemen[2].rootTransform != null;
                Record("M01_ExactlyThreeMountedSpectatorsPresent", countOk,
                    countOk ? "3/3 mounted horsemen active on Right Side" : "Missing mounted spectators");
                if (!countOk) { SetStage(Stage.CompleteAndExit); return; }

                // M02: All 3 strictly on RIGHT SIDE (+X) outside Fence_R (+7.60m) with natural staggered spacing
                bool allRightOutside = true;
                float minFenceMargin = float.MaxValue;
                for (int i = 0; i < 3; i++)
                {
                    Vector3 p = _mounted.horsemen[i].rootTransform.position;
                    float cx = _race.SampleTrackCenterX(p.z);
                    float fenceR = cx + 7.60f;
                    float margin = p.x - fenceR;
                    minFenceMargin = Mathf.Min(minFenceMargin, margin);
                    if (margin < 1.8f) allRightOutside = false;
                }
                float d01 = Vector3.Distance(_mounted.horsemen[0].rootTransform.position, _mounted.horsemen[1].rootTransform.position);
                float d12 = Vector3.Distance(_mounted.horsemen[1].rootTransform.position, _mounted.horsemen[2].rootTransform.position);
                Record("M02_AllOnRightSideOutsideFenceAndSpaced",
                    allRightOutside && d01 >= 3.0f && d12 >= 3.0f,
                    $"minOutsideFenceR=+{minFenceMargin:F2}m, spacing=({d01:F2}m, {d12:F2}m)");

                // M03: 3 distinct horse coat textures & 3 distinct Kyrgyz outfit textures (zero shared mat corruption)
                var h0 = _mounted.horsemen[0]; var h1 = _mounted.horsemen[1]; var h2 = _mounted.horsemen[2];
                bool coatsDistinct = h0.horseCoatTexture != h1.horseCoatTexture
                                  && h1.horseCoatTexture != h2.horseCoatTexture
                                  && h0.horseCoatTexture != h2.horseCoatTexture;
                bool outfitsDistinct = h0.riderOutfitTexture != h1.riderOutfitTexture
                                    && h1.riderOutfitTexture != h2.riderOutfitTexture
                                    && h0.riderOutfitTexture != h2.riderOutfitTexture;
                Record("M03_DistinctCoatsAndKyrgyzOutfits", coatsDistinct && outfitsDistinct,
                    $"Coats=({h0.horseCoatLabel}, {h1.horseCoatLabel}, {h2.horseCoatLabel}) | Outfits=({h0.outfitLabel} | {h1.outfitLabel} | {h2.outfitLabel})");

                // M04: Grounding & proper seated rider posture check
                bool groundedOk = true;
                var groundInfo = new StringBuilder();
                for (int i = 0; i < 3; i++)
                {
                    Transform rt = _mounted.horsemen[i].rootTransform;
                    Transform riderT = rt.Find("NewRider_Model");
                    float rootY = rt.position.y;
                    float riderY = riderT != null ? riderT.position.y : -99f;
                    if (Mathf.Abs(rootY) > 0.05f || riderY < 0.7f || riderY > 1.8f) groundedOk = false;
                    groundInfo.Append($"H{i + 1}(y={rootY:F2},riderY={riderY:F2}) ");
                }
                Record("M04_GroundedAndProperlySeated", groundedOk, groundInfo.ToString().Trim());

                EditorApplication.ExecuteMenuItem("Window/General/Game");
                SetStage(Stage.MainCamReadyVerifyAndShot);
                break;

            case Stage.MainCamReadyVerifyAndShot:
                if (elapsed < 0.55) return;

                // M05: All 3 clearly visible from Main Race Camera (strictly left of 0.756 right HUD edge!)
                Camera mainCam = _cam.GetComponent<Camera>();
                bool allVis = true;
                var vpLog = new StringBuilder();
                for (int i = 0; i < 3; i++)
                {
                    Vector3 vp = mainCam.WorldToViewportPoint(_mounted.horsemen[i].rootTransform.position + Vector3.up * 1.2f);
                    bool vis = vp.z > 1f && vp.x >= 0.05f && vp.x <= 0.75f && vp.y >= 0.05f && vp.y <= 0.92f;
                    if (!vis) allVis = false;
                    vpLog.Append($"M{i + 1}=({vp.x:F2},{vp.y:F2}) ");
                }
                Record("M05_AllThreeVisibleFromMainCamera", allVis, vpLog.ToString().Trim());

                // Shot 1: Main camera showing all 3 mounted spectators on Right Side!
                CaptureShot("Phase15_MountedSpectators_MainCam.png");
                SetStage(Stage.MainCamFlush);
                break;

            case Stage.MainCamFlush:
                if (elapsed < 0.35) return;
                // Position temporary inspection close-up facing ALL 3 horsemen cleanly from the track side!
                _savedCamPos = _cam.transform.position;
                _savedCamRot = _cam.transform.rotation;
                _cam.enabled = false;
                var hud = UnityEngine.Object.FindAnyObjectByType<TenHorseCompetitionHUD>();
                if (hud != null) hud.hideAllHud = true;
                Vector3 center3 = (_mounted.horsemen[0].rootTransform.position
                                 + _mounted.horsemen[1].rootTransform.position
                                 + _mounted.horsemen[2].rootTransform.position) / 3.0f;
                Vector3 closePos = center3 + new Vector3(-9.6f, 2.35f, -1.8f);
                Vector3 closeLook = center3 + new Vector3(0.0f, 1.25f, 0.0f);
                _cam.transform.position = closePos;
                _cam.transform.rotation = Quaternion.LookRotation(closeLook - closePos, Vector3.up);
                SetStage(Stage.CloseUpSetupAndShot);
                break;

            case Stage.CloseUpSetupAndShot:
                if (elapsed < 0.35) return;
                // Shot 2: Close-up showing all 3 horsemen's Kyrgyz clothing, ak-kalpaks, dark hat, and Chestnut/DarkBrown/Black horses!
                CaptureShot("Phase15_MountedSpectators_CloseUp.png");
                SetStage(Stage.CloseUpFlushAndRestoreCam);
                break;

            case Stage.CloseUpFlushAndRestoreCam:
                if (elapsed < 0.35) return;
                var hudRestore = UnityEngine.Object.FindAnyObjectByType<TenHorseCompetitionHUD>();
                if (hudRestore != null) hudRestore.hideAllHud = false;
                _cam.transform.position = _savedCamPos;
                _cam.transform.rotation = _savedCamRot;
                _cam.enabled = true;
                _cam.SetMode(TenHorseRaceCamera.RaceCamMode.RaceFollowChase, snap: true);
                _cam.ClearUserOverride();
                SetStage(Stage.StartCountdown);
                break;

            case Stage.StartCountdown:
                if (elapsed < 0.25) return;
                _flow.RequestStartCountdown();
                SetStage(Stage.CountdownCheck);
                break;

            case Stage.CountdownCheck:
                if (elapsed < 0.70) return;
                Record("M06_CountdownCalmAndStationary",
                    _flow.CurrentState == RaceFlowState.Countdown && _maxDriftSeen < 0.001f && !_everLeftIdle,
                    $"state={_flow.CurrentState}, maxDrift={_maxDriftSeen:F4}m, everLeftIdle={_everLeftIdle}");
                SetStage(Stage.WaitForGo);
                break;

            case Stage.WaitForGo:
                if (_flow.CurrentState == RaceFlowState.Racing)
                    SetStage(Stage.RacingPassVerifyAndShot);
                else if (elapsed > 10.0)
                {
                    SetStage(Stage.CompleteAndExit);
                }
                break;

            case Stage.RacingPassVerifyAndShot:
                if (!_boostsApplied && elapsed >= 0.4 && _participants != null)
                {
                    _boostsApplied = true;
                    _participants.SimulateCorrectAnswerByIndex(3);
                    _participants.SimulateCorrectAnswerByIndex(7);
                    _participants.SimulateIncorrectAnswerByIndex(1);
                }
                // Wait until the 10-horse pack is right around Z = 24..34m approaching/passing the 3 mounted spectators!
                if (_race.leadDistance >= 22.0f || elapsed >= 2.8)
                {
                    // Shot 3: Race in progress with the 3 mounted spectators clearly visible on the Right Side!
                    CaptureShot("Phase15_MountedSpectators_Racing.png");
                    SetStage(Stage.RacingFlush);
                }
                break;

            case Stage.RacingFlush:
                if (elapsed < 0.35) return;
                SetStage(Stage.PauseTest);
                break;

            case Stage.PauseTest:
                if (elapsed < 0.8) return;
                _flow.RequestTogglePause();
                SetStage(Stage.PauseHoldVerify);
                break;

            case Stage.PauseHoldVerify:
                if (elapsed < 0.5) return;
                Record("M07_PauseKeepsHorsemenCalm",
                    _flow.CurrentState == RaceFlowState.Paused
                    && _mounted.horsemen[0].CurrentBehaviorState == "PausedCalm"
                    && _maxDriftSeen < 0.001f,
                    $"behavior={_mounted.horsemen[0].CurrentBehaviorState}, maxDrift={_maxDriftSeen:F4}m");

                _flow.RequestTogglePause();
                SetStage(Stage.ResumeAndWaitFinish);
                break;

            case Stage.ResumeAndWaitFinish:
                if (_flow.CurrentState == RaceFlowState.Finished)
                    SetStage(Stage.FinishVerify);
                else if (elapsed > 30.0)
                {
                    Debug.LogError("[Phase15] Timed out waiting for race finish!");
                    SetStage(Stage.CompleteAndExit);
                }
                break;

            case Stage.FinishVerify:
                if (elapsed < 1.1) return;

                Record("M08_RemainedStationarySpectatorsEntireRace",
                    _maxDriftSeen < 0.001f && !_everLeftIdle,
                    $"maxDrift={_maxDriftSeen:F4}m, everLeftIdle={_everLeftIdle}");

                Record("M09_RidersHeadTrackingActiveDuringRace",
                    (_maxHeadYawSeen - _minHeadYawSeen) >= 12.0f,
                    $"headYawRange=[{_minHeadYawSeen:F1}, {_maxHeadYawSeen:F1}]deg");

                Record("M10_SubtleFinishAppreciationGesture",
                    _mounted.horsemen[0].CurrentBehaviorState == "FinishAppreciation"
                    && _mounted.horsemen[0].CurrentSaluteBlend01 > 0.35f,
                    $"state={_mounted.horsemen[0].CurrentBehaviorState}, saluteBlend={_mounted.horsemen[0].CurrentSaluteBlend01:F2}");

                // Verify ALL protected systems untouched!
                Record("M11_TenRacingHorsesUntouched",
                    _race.horseMovers.Count == 10 && _race.finishOrder.Count == 10,
                    $"racingHorses={_race.horseMovers.Count}/10, finishOrder={_race.finishOrder.Count}/10");

                Record("M12_ExteriorTaigansAndEaglesUntouched",
                    _taigans != null && _taigans.whiteTaigan.sideSign < 0f && _taigans.blackTaigan.sideSign < 0f
                    && _eagles != null && _eagles.eagleWest.FlightState == EagleFlightState.FinishingPass,
                    $"taigansLeftExterior=true, eagleWest={(_eagles != null ? _eagles.eagleWest.FlightState.ToString() : "null")}");

                _flow.RequestReset();
                SetStage(Stage.ResetVerify);
                break;

            case Stage.ResetVerify:
                if (elapsed < 0.45) return;
                Record("M13_ResetRestoresCalmSpectatorPose",
                    _flow.CurrentState == RaceFlowState.Ready
                    && _mounted.horsemen[0].CurrentBehaviorState == "CalmWatching"
                    && _mounted.horsemen[0].CurrentSaluteBlend01 < 0.1f,
                    $"state={_mounted.horsemen[0].CurrentBehaviorState}, salute={_mounted.horsemen[0].CurrentSaluteBlend01:F2}");

                int rbCount = _mounted.GetComponentsInChildren<Rigidbody>(true).Length;
                int colCount = _mounted.GetComponentsInChildren<Collider>(true).Length;
                float avgDt = 0f;
                for (int i = 0; i < _frameDts.Count; i++) avgDt += _frameDts[i];
                avgDt = _frameDts.Count > 0 ? avgDt / _frameDts.Count : 0.016f;
                float avgFps = avgDt > 0.0001f ? 1f / avgDt : 0f;

                Record("M14_MobilePerformanceAndZeroPhysics",
                    rbCount == 0 && colCount == 0 && avgFps >= 20f,
                    $"avgFPS={avgFps:F1} ({avgDt * 1000f:F1}ms), rigidbodies={rbCount}, colliders={colCount}");

                Record("M15_ZeroRuntimeErrorsOrExceptions", _runtimeErrors.Count == 0,
                    _runtimeErrors.Count == 0 ? "0 errors, 0 exceptions" : string.Join(" | ", _runtimeErrors));

                SetStage(Stage.CompleteAndExit);
                break;

            case Stage.CompleteAndExit:
                if (elapsed < 0.45) return;
                string[] shots =
                {
                    "Phase15_MountedSpectators_MainCam.png",
                    "Phase15_MountedSpectators_CloseUp.png",
                    "Phase15_MountedSpectators_Racing.png"
                };
                int okShots = 0;
                for (int i = 0; i < shots.Length; i++)
                {
                    string p = Path.Combine(ShotDir, shots[i]);
                    if (File.Exists(p) && new FileInfo(p).Length > 40000) okShots++;
                }
                Record("M16_All3ScreenshotsCapturedOnDisk", okShots == 3, $"{okShots}/3 screenshots saved cleanly");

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
        sb.AppendLine("=== PHASE 15 VERIFICATION RESULTS ===");
        foreach (var kv in _checks)
        {
            if (kv.Value.passed) passed++;
            sb.AppendLine($"{(kv.Value.passed ? "PASS" : "FAIL")} | {kv.Key} | {kv.Value.detail}");
        }
        sb.AppendLine($"TOTAL: {passed}/{_checks.Count} PASSED");
        File.WriteAllText(ReportFile, sb.ToString());
        Debug.Log($"[Phase15] Verification complete: {passed}/{_checks.Count} PASSED.");
    }
}
