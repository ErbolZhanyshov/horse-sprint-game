using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

/// <summary>
/// Phase 20.5 — Official Landscape Mode Migration Builder & Multi-Resolution Play Mode Verifier.
///
/// 1. Locks Unity PlayerSettings (Android & iOS) strictly to Landscape Left & Landscape Right
///    (Portrait & Portrait Upside Down disabled).
/// 2. Rebuilds the single existing Canvas_MobileRaceHUD for Landscape Mobile (1920x1080 ref, Match=0.5)
///    reusing our handcrafted 9-sliced Kyrgyz dark-gold UI sprites.
/// 3. Configures TenHorseRaceCamera for refined mobile landscape framing (16:9 & 19.5:9 ultrawide).
/// 4. Executes a full 10-check Play Mode lifecycle test across 2532x1170 (Landscape Left & Right notch)
///    and 1920x1080 (16:9), verifying Start, Countdown, Racing, Camera Transitions, Pause, Resume,
///    Finish, Winner Celebration, 2-Column Final Standings, New Race, Audio, Phase 19 URP & Zero Errors.
/// </summary>
[InitializeOnLoad]
public static class Phase20_5LandscapeMigrationBuilder
{
    private const string ScenePath   = "Assets/KyrgyzWorld/Scenes/KyrgyzWorld_10Horse_Lineup_Test.unity";
    private const string SpriteDir   = "Assets/KyrgyzWorld/UI/Sprites";
    private const string ArtifactDir = "/Users/bozui/.gemini/antigravity/brain/4306de6b-3087-4034-b5c8-a2283375414a";
    private const string ScratchDir  = ArtifactDir + "/scratch";
    private const string ReportFile  = ScratchDir + "/phase20_5_verify_results.txt";
    private const string SessionKey  = "Phase20_5_Landscape_Verify_Active";

    private enum Stage
    {
        Idle,
        WarmupStartLeftNotch,
        CaptureStart2532,
        WaitStartShot,
        StartCountdown,
        WaitRacing,
        SwitchRightNotchAndRace,
        CaptureRacing2532RightNotch,
        WaitRacingShot,
        Switch1920AndTestCameraPause,
        VerifyAndCapturePause1920,
        WaitPauseShot,
        ResumeAndRaceToFinish,
        WaitWinnerCelebration,
        CaptureWinner2532,
        WaitWinnerShot,
        AdvanceToFinalStandings,
        CaptureStandings2532,
        WaitStandingsShot,
        TestNewRaceReset,
        VerifyNewRaceRunning,
        CompleteAndExit
    }

    private static Stage _stage = Stage.Idle;
    private static double _stageStart;
    private static bool _hooked;

    private static TenHorseRaceManager _race;
    private static RaceFlowController _flow;
    private static TenHorseRaceCamera _raceCam;
    private static RaceParticipantManager _participants;
    private static RaceCinematicDirector _director;
    private static KyrgyzMobileRaceHUD _mobileHud;
    private static MobileSafeAreaFitter _safeArea;
    private static KyrgyzRaceAudioManager _audio;
    private static Camera _cam;

    private static readonly Dictionary<string, (bool passed, string detail)> _checks = new Dictionary<string, (bool, string)>();
    private static int _runtimeErrors;
    private static int _runtimeExceptions;
    private static bool _diagOk, _sideOk;
    private static int _wavesFired;
    private static float _nextWaveLeadZ;

    static Phase20_5LandscapeMigrationBuilder()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode && SessionState.GetBool(SessionKey, false))
            {
                AttachLoop();
                if (EditorApplication.isPlaying && _stage == Stage.Idle)
                    BeginVerifyRun();
            }
        };
    }

    [MenuItem("KyrgyzWorld/Phase 20.5/1. Apply Landscape Orientation, Camera & Landscape HUD")]
    public static void ApplyLandscapeMigration()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[Phase20.5] Exit Play Mode first.");
            return;
        }

        // 1. Force Landscape Left & Landscape Right ONLY in Unity PlayerSettings (Android & iOS)
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        PlayerSettings.useAnimatedAutorotation = true;
        PlayerSettings.statusBarHidden = true;

        // 2. Open target race scene
        var scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        // 3. Ensure EventSystem exists (zero duplicates)
        EnsureEventSystem();

        // 4. Rebuild existing Canvas_MobileRaceHUD specifically for sleek Landscape Mobile
        BuildLandscapeMobileHudCanvas();

        // 5. Configure TenHorseRaceCamera for refined Mobile Landscape composition
        var raceCam = UnityEngine.Object.FindAnyObjectByType<TenHorseRaceCamera>();
        if (raceCam != null)
        {
            raceCam.landscape16x9Fov = 58f;
            raceCam.landscapeUltrawideFov = 55.5f;
            raceCam.landscapeReadyOffset = new Vector3(0.0f, 3.55f, -10.4f);
            raceCam.landscapeReadyLookOffset = new Vector3(0.0f, 0.90f, 9.5f);
            raceCam.landscapeChaseOffset = new Vector3(0.0f, 4.35f, -11.5f);
            raceCam.landscapeChaseLookOffset = new Vector3(0.0f, 1.15f, 10.5f);
            raceCam.landscapePlayerHorizontalWeight = 0.24f;
            raceCam.landscapePlayerForwardWeight = 0.36f;
            raceCam.spreadPullbackFactor = 0.42f;
            raceCam.maxSpreadPullback = 10.5f;
            raceCam.maxSpreadElevation = 3.6f;
            raceCam.competitionHud = UnityEngine.Object.FindAnyObjectByType<TenHorseCompetitionHUD>();
            EditorUtility.SetDirty(raceCam);
        }

        var legacyHud = UnityEngine.Object.FindAnyObjectByType<TenHorseCompetitionHUD>();
        if (legacyHud != null)
        {
            legacyHud.suppressLegacyGuiWhenMobileHudActive = true;
            EditorUtility.SetDirty(legacyHud);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Phase20.5] Landscape orientation, camera & mobile HUD applied and saved cleanly (saved={saved}).");
    }

    [MenuItem("KyrgyzWorld/Phase 20.5/2. Apply & Run Full Landscape Validation (2532x1170 + 1920x1080)")]
    public static void ApplyAndRunLandscapeValidation()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[Phase20.5] Already in Play Mode.");
            return;
        }
        ApplyLandscapeMigration();
        RunLandscapeValidationOnly();
    }

    [MenuItem("KyrgyzWorld/Phase 20.5/3. Run Landscape Play Mode Validation Only")]
    public static void RunLandscapeValidationOnly()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[Phase20.5] Already in Play Mode.");
            return;
        }

        var scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        // Start in iPhone 14/15 Landscape (2532x1170, 19.5:9)
        SetGameViewFixedResolution(2532, 1170, "Mobile Landscape 2532x1170");

        var gvType = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
        if (gvType != null)
        {
            var gv = EditorWindow.GetWindow(gvType);
            if (gv != null) gv.maximized = true;
        }

        SessionState.SetBool(SessionKey, true);
        AttachLoop();
        EditorApplication.isPlaying = true;
    }

    // ═══════════════════════════════════════════════════════════════════════
    // PART A: SLEEK LANDSCAPE MOBILE HUD BUILDER (1920x1080 REF, ZERO CLUTTER)
    // ═══════════════════════════════════════════════════════════════════════
    private static void EnsureEventSystem()
    {
        if (UnityEngine.Object.FindAnyObjectByType<EventSystem>() != null) return;
        var go = new GameObject("EventSystem");
        go.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
        go.AddComponent<InputSystemUIInputModule>();
#else
        go.AddComponent<StandaloneInputModule>();
#endif
    }

    private static void BuildLandscapeMobileHudCanvas()
    {
        // Reuse single Canvas_MobileRaceHUD slot cleanly (never duplicates!)
        var old = GameObject.Find("Canvas_MobileRaceHUD");
        if (old != null) UnityEngine.Object.DestroyImmediate(old);

        Sprite sprCard   = AssetDatabase.LoadAssetAtPath<Sprite>($"{SpriteDir}/UI_Card_DarkGold.png");
        Sprite sprPill   = AssetDatabase.LoadAssetAtPath<Sprite>($"{SpriteDir}/UI_Pill_DarkGlass.png");
        Sprite sprCta    = AssetDatabase.LoadAssetAtPath<Sprite>($"{SpriteDir}/UI_Pill_GoldCTA.png");
        Sprite sprTrack  = AssetDatabase.LoadAssetAtPath<Sprite>($"{SpriteDir}/UI_Progress_Track.png");
        Sprite sprFill   = AssetDatabase.LoadAssetAtPath<Sprite>($"{SpriteDir}/UI_Progress_Fill.png");
        Sprite sprDiam   = AssetDatabase.LoadAssetAtPath<Sprite>($"{SpriteDir}/UI_Diamond_Crest.png");
        Sprite sprCircle = AssetDatabase.LoadAssetAtPath<Sprite>($"{SpriteDir}/UI_Circle_Swatch.png");
        Font uiFont      = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        Color goldText   = new Color(0.97f, 0.82f, 0.38f, 1f);
        Color warmWhite  = new Color(0.97f, 0.96f, 0.93f, 1f);
        Color mutedLight = new Color(0.76f, 0.80f, 0.86f, 1f);

        // Landscape Reference Resolution 1920x1080, Match=0.5 scales gracefully to 2532x1170 & tablets!
        var canvasGo = new GameObject("Canvas_MobileRaceHUD");
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        canvasGo.AddComponent<GraphicRaycaster>();
        var hud = canvasGo.AddComponent<KyrgyzMobileRaceHUD>();

        // SafeAreaRoot (handles real Screen.safeArea for Landscape Left & Landscape Right notches + home bar)
        var safeGo = CreateUIObject("SafeAreaRoot", canvasGo.transform);
        StretchFull(safeGo.GetComponent<RectTransform>());
        var safeFitter = safeGo.AddComponent<MobileSafeAreaFitter>();
        safeFitter.applyRealSafeArea = true;
        safeFitter.editorSimulatedNotch = MobileSafeAreaFitter.SimulatedNotchSide.None;

        // ── 1. ULTRA-COMPACT HORIZONTAL TOP HUD (84px tall = 7.8% of 1080p height -> 92% pure 3D racing!) ──
        var topHud = CreateUIObject("TopHUD_Landscape", safeGo.transform);
        var topRt = topHud.GetComponent<RectTransform>();
        topRt.anchorMin = new Vector2(0f, 1f);
        topRt.anchorMax = new Vector2(1f, 1f);
        topRt.pivot     = new Vector2(0.5f, 1f);
        topRt.offsetMin = new Vector2(28f, -100f);
        topRt.offsetMax = new Vector2(-28f, -16f);

        // 1A. Position Pill (Top-Left, compact W=176 H=84)
        var posCard = CreatePanel("PositionCard", topHud.transform, sprCard, Color.white);
        var posRt = posCard.GetComponent<RectTransform>();
        posRt.anchorMin = new Vector2(0f, 0f);
        posRt.anchorMax = new Vector2(0f, 1f);
        posRt.pivot     = new Vector2(0f, 0.5f);
        posRt.anchoredPosition = Vector2.zero;
        posRt.sizeDelta = new Vector2(176f, 0f);

        CreateText("PosCaption", posCard.transform, uiFont, "POS", 16, FontStyle.Bold, goldText, TextAnchor.UpperLeft,
            new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(18f, 6f), new Vector2(-12f, -8f));
        hud.positionValueText = CreateText("PosValue", posCard.transform, uiFont, "1", 40, FontStyle.Bold, warmWhite, TextAnchor.MiddleLeft,
            new Vector2(0f, 0f), new Vector2(0.54f, 1f), new Vector2(18f, 2f), new Vector2(0f, -16f));
        hud.positionTotalText = CreateText("PosTotal", posCard.transform, uiFont, "/10", 22, FontStyle.Bold, mutedLight, TextAnchor.MiddleLeft,
            new Vector2(0.46f, 0f), new Vector2(1f, 1f), new Vector2(2f, 6f), new Vector2(-12f, -20f));

        // 1B. Integrated Center Timer + 2 km Race Progress Pill (W=880 H=84 — clean horizontal unity!)
        var centerPill = CreatePanel("CenterTimerAndProgressPill", topHud.transform, sprCard, Color.white);
        var cpRt = centerPill.GetComponent<RectTransform>();
        cpRt.anchorMin = new Vector2(0.5f, 0f);
        cpRt.anchorMax = new Vector2(0.5f, 1f);
        cpRt.pivot     = new Vector2(0.5f, 0.5f);
        cpRt.anchoredPosition = Vector2.zero;
        cpRt.sizeDelta = new Vector2(880f, 0f);

        // Top info row inside Center Pill: [STATE]  [00:00.0]  [0 m / 2.0 km]
        hud.stateTagText = CreateText("StateTag", centerPill.transform, uiFont, "START GATE", 17, FontStyle.Bold, goldText, TextAnchor.UpperLeft,
            new Vector2(0f, 0.44f), new Vector2(0.32f, 1f), new Vector2(24f, 0f), new Vector2(0f, -10f));
        hud.timerValueText = CreateText("TimerValue", centerPill.transform, uiFont, "00:00.0", 30, FontStyle.Bold, warmWhite, TextAnchor.UpperCenter,
            new Vector2(0.30f, 0.42f), new Vector2(0.70f, 1f), Vector2.zero, new Vector2(0f, -6f));
        hud.progressDistanceText = CreateText("LblDistance", centerPill.transform, uiFont, "0 m  /  2.0 km", 19, FontStyle.Bold, warmWhite, TextAnchor.UpperRight,
            new Vector2(0.64f, 0.44f), new Vector2(1f, 1f), Vector2.zero, new Vector2(-24f, -10f));

        // Bottom 2 km Progress Track inside Center Pill: START [=========◆=========] МАРА
        CreateText("LblStart", centerPill.transform, uiFont, "START", 14, FontStyle.Bold, mutedLight, TextAnchor.LowerLeft,
            new Vector2(0f, 0f), new Vector2(0.12f, 0.46f), new Vector2(22f, 13f), Vector2.zero);
        CreateText("LblFinish", centerPill.transform, uiFont, "МАРА", 15, FontStyle.Bold, goldText, TextAnchor.LowerRight,
            new Vector2(0.88f, 0f), new Vector2(1f, 0.46f), new Vector2(0f, 13f), new Vector2(-22f, 0f));

        var trackGo = CreatePanel("ProgressTrack", centerPill.transform, sprTrack, Color.white);
        var trackRt = trackGo.GetComponent<RectTransform>();
        trackRt.anchorMin = new Vector2(0f, 0f);
        trackRt.anchorMax = new Vector2(1f, 0f);
        trackRt.pivot     = new Vector2(0.5f, 0f);
        trackRt.offsetMin = new Vector2(92f, 14f);
        trackRt.offsetMax = new Vector2(-92f, 30f);
        hud.progressTrackRect = trackRt;

        var fillGo = CreateUIObject("ProgressFill", trackGo.transform);
        StretchFull(fillGo.GetComponent<RectTransform>(), 2f, 2f, 2f, 2f);
        var fillImg = fillGo.AddComponent<Image>();
        fillImg.sprite = sprFill;
        fillImg.type = Image.Type.Filled;
        fillImg.fillMethod = Image.FillMethod.Horizontal;
        fillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
        fillImg.fillAmount = 0f;
        hud.progressFillImage = fillImg;

        var leaderPipGo = CreateUIObject("LeaderPip", trackGo.transform);
        var lpRt = leaderPipGo.GetComponent<RectTransform>();
        lpRt.anchorMin = new Vector2(0f, 0.5f);
        lpRt.anchorMax = new Vector2(0f, 0.5f);
        lpRt.sizeDelta = new Vector2(20f, 20f);
        var lpImg = leaderPipGo.AddComponent<Image>();
        lpImg.sprite = sprDiam;
        lpImg.color = new Color(0.86f, 0.92f, 0.98f, 0.85f);
        leaderPipGo.SetActive(false);
        hud.leaderProgressPip = lpRt;

        var playerPipGo = CreateUIObject("PlayerPip", trackGo.transform);
        var ppRt = playerPipGo.GetComponent<RectTransform>();
        ppRt.anchorMin = new Vector2(0f, 0.5f);
        ppRt.anchorMax = new Vector2(0f, 0.5f);
        ppRt.sizeDelta = new Vector2(28f, 28f);
        var ppImg = playerPipGo.AddComponent<Image>();
        ppImg.sprite = sprDiam;
        ppImg.color = Color.white;
        hud.playerProgressPip = ppRt;

        // 1C. Right Ergonomic Touch Controls (CAM + PAUSE, comfortable >=84px touch targets!)
        hud.pauseButton = CreateButton("Btn_Pause", topHud.transform, sprPill, uiFont, "II", 28, warmWhite, out hud.pauseButtonLabel);
        var pBtnRt = hud.pauseButton.GetComponent<RectTransform>();
        pBtnRt.anchorMin = new Vector2(1f, 0.5f);
        pBtnRt.anchorMax = new Vector2(1f, 0.5f);
        pBtnRt.pivot     = new Vector2(1f, 0.5f);
        pBtnRt.anchoredPosition = Vector2.zero;
        pBtnRt.sizeDelta = new Vector2(88f, 84f);

        hud.cameraButton = CreateButton("Btn_Camera", topHud.transform, sprPill, uiFont, "CAM", 21, goldText, out hud.cameraButtonLabel);
        var cBtnRt = hud.cameraButton.GetComponent<RectTransform>();
        cBtnRt.anchorMin = new Vector2(1f, 0.5f);
        cBtnRt.anchorMax = new Vector2(1f, 0.5f);
        cBtnRt.pivot     = new Vector2(1f, 0.5f);
        cBtnRt.anchoredPosition = new Vector2(-100f, 0f);
        cBtnRt.sizeDelta = new Vector2(96f, 84f);

        // ── 2. COUNTDOWN FLOATING TYPOGRAPHY (Open sky above horses, zero box!) ──
        var cdGo = CreateUIObject("CountdownOverlay", safeGo.transform);
        var cdRt = cdGo.GetComponent<RectTransform>();
        cdRt.anchorMin = new Vector2(0.5f, 0.64f);
        cdRt.anchorMax = new Vector2(0.5f, 0.64f);
        cdRt.sizeDelta = new Vector2(760f, 200f);
        hud.countdownBigText = CreateText("CountdownNumber", cdGo.transform, uiFont, "3", 118, FontStyle.Bold, goldText, TextAnchor.MiddleCenter,
            new Vector2(0f, 0.22f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero, addOutline: true);
        hud.countdownSubText = CreateText("CountdownSub", cdGo.transform, uiFont, "БАШТАЛЫШ — GET READY", 26, FontStyle.Bold, warmWhite, TextAnchor.LowerCenter,
            new Vector2(0f, 0f), new Vector2(1f, 0.30f), Vector2.zero, Vector2.zero, addOutline: true);
        cdGo.SetActive(false);
        hud.countdownRoot = cdGo;

        // ── 3. COMPACT LANDSCAPE PAUSE MODAL (Centered, side-by-side large touch buttons!) ──
        var pauseModal = CreatePanel("PauseModal", safeGo.transform, sprCard, Color.white);
        var pmRt = pauseModal.GetComponent<RectTransform>();
        pmRt.anchorMin = new Vector2(0.5f, 0.52f);
        pmRt.anchorMax = new Vector2(0.5f, 0.52f);
        pmRt.sizeDelta = new Vector2(680f, 280f);

        CreateText("PauseTitle", pauseModal.transform, uiFont, "RACE PAUSED", 38, FontStyle.Bold, goldText, TextAnchor.UpperCenter,
            new Vector2(0f, 0.62f), new Vector2(1f, 1f), new Vector2(20f, 0f), new Vector2(-20f, -26f));
        hud.pauseModalDetailText = CreateText("PauseDetail", pauseModal.transform, uiFont, "Time 00:00.0", 22, FontStyle.Normal, mutedLight, TextAnchor.MiddleCenter,
            new Vector2(0f, 0.44f), new Vector2(1f, 0.68f), new Vector2(20f, 0f), new Vector2(-20f, 0f));

        hud.resumeButton = CreateButton("Btn_Resume", pauseModal.transform, sprCta, uiFont, "RESUME", 26, warmWhite, out _);
        var resRt = hud.resumeButton.GetComponent<RectTransform>();
        resRt.anchorMin = new Vector2(0.5f, 0f);
        resRt.anchorMax = new Vector2(0.5f, 0f);
        resRt.pivot     = new Vector2(1f, 0f);
        resRt.anchoredPosition = new Vector2(-14f, 28f);
        resRt.sizeDelta = new Vector2(280f, 82f);

        hud.restartFromPauseButton = CreateButton("Btn_RestartFromPause", pauseModal.transform, sprPill, uiFont, "RESTART", 24, goldText, out _);
        var rstRt = hud.restartFromPauseButton.GetComponent<RectTransform>();
        rstRt.anchorMin = new Vector2(0.5f, 0f);
        rstRt.anchorMax = new Vector2(0.5f, 0f);
        rstRt.pivot     = new Vector2(0f, 0f);
        rstRt.anchoredPosition = new Vector2(14f, 28f);
        rstRt.sizeDelta = new Vector2(280f, 82f);
        pauseModal.SetActive(false);
        hud.pauseModalRoot = pauseModal;

        // ── 4. LANDSCAPE WINNER CELEBRATION RIBBON (Slim 136px bottom bar -> upper 86% showcases Champion!) ──
        var winBanner = CreatePanel("WinnerSpotlightBanner", safeGo.transform, sprCard, Color.white);
        var wbRt = winBanner.GetComponent<RectTransform>();
        wbRt.anchorMin = new Vector2(0.5f, 0f);
        wbRt.anchorMax = new Vector2(0.5f, 0f);
        wbRt.pivot     = new Vector2(0.5f, 0f);
        wbRt.anchoredPosition = new Vector2(0f, 18f);
        wbRt.sizeDelta = new Vector2(1180f, 134f);

        CreateText("WinEyebrow", winBanner.transform, uiFont, "★  АТ ЧАБЫШ ЖЕҢҮҮЧҮСҮ  ★", 19, FontStyle.Bold, goldText, TextAnchor.UpperLeft,
            new Vector2(0f, 0.64f), new Vector2(0.56f, 1f), new Vector2(30f, 0f), new Vector2(0f, -14f));
        hud.winnerNameText = CreateText("WinName", winBanner.transform, uiFont, "AIBEK (H01)", 36, FontStyle.Bold, warmWhite, TextAnchor.MiddleLeft,
            new Vector2(0f, 0.28f), new Vector2(0.56f, 0.72f), new Vector2(30f, 0f), Vector2.zero);
        hud.winnerDetailText = CreateText("WinDetail", winBanner.transform, uiFont, "CHAMPION · 145.0 s · 2.0 km", 19, FontStyle.Normal, mutedLight, TextAnchor.LowerLeft,
            new Vector2(0f, 0f), new Vector2(0.56f, 0.34f), new Vector2(30f, 14f), Vector2.zero);

        hud.winnerRankingsButton = CreateButton("Btn_WinRankings", winBanner.transform, sprPill, uiFont, "STANDINGS", 22, goldText, out _);
        var wrRt = hud.winnerRankingsButton.GetComponent<RectTransform>();
        wrRt.anchorMin = new Vector2(1f, 0.5f);
        wrRt.anchorMax = new Vector2(1f, 0.5f);
        wrRt.pivot     = new Vector2(1f, 0.5f);
        wrRt.anchoredPosition = new Vector2(-260f, 0f);
        wrRt.sizeDelta = new Vector2(216f, 76f);

        hud.winnerNewRaceButton = CreateButton("Btn_WinNewRace", winBanner.transform, sprCta, uiFont, "NEW RACE", 24, warmWhite, out _);
        var wnRt = hud.winnerNewRaceButton.GetComponent<RectTransform>();
        wnRt.anchorMin = new Vector2(1f, 0.5f);
        wnRt.anchorMax = new Vector2(1f, 0.5f);
        wnRt.pivot     = new Vector2(1f, 0.5f);
        wnRt.anchoredPosition = new Vector2(-24f, 0f);
        wnRt.sizeDelta = new Vector2(220f, 76f);
        winBanner.SetActive(false);
        hud.winnerSpotlightRoot = winBanner;

        // ── 5. LANDSCAPE 2-COLUMN FINAL STANDINGS CARD (All 10 racers cleanly readable without scrolling!) ──
        var rankCard = CreatePanel("FinalRankingsCard", safeGo.transform, sprCard, Color.white);
        var rkRt = rankCard.GetComponent<RectTransform>();
        rkRt.anchorMin = new Vector2(0.5f, 0.50f);
        rkRt.anchorMax = new Vector2(0.5f, 0.50f);
        rkRt.sizeDelta = new Vector2(1140f, 480f);

        hud.finalRankingsHeaderText = CreateText("RankHeader", rankCard.transform, uiFont, "★  FINAL STANDINGS  —  АТ ЧАБЫШ  ★", 30, FontStyle.Bold, goldText, TextAnchor.UpperCenter,
            new Vector2(0f, 0.80f), new Vector2(1f, 1f), new Vector2(24f, 0f), new Vector2(-24f, -22f));

        hud.finalRankingsBodyText = CreateText("RankBodyLeft", rankCard.transform, uiFont, "#1 Aibek", 24, FontStyle.Bold, warmWhite, TextAnchor.UpperLeft,
            new Vector2(0f, 0.24f), new Vector2(0.50f, 0.80f), new Vector2(46f, 8f), new Vector2(-16f, -8f));
        hud.finalRankingsBodyText.lineSpacing = 1.38f;

        hud.finalRankingsRightColumnText = CreateText("RankBodyRight", rankCard.transform, uiFont, "#6 Aiperi", 24, FontStyle.Bold, warmWhite, TextAnchor.UpperLeft,
            new Vector2(0.50f, 0.24f), new Vector2(1f, 0.80f), new Vector2(24f, 8f), new Vector2(-40f, -8f));
        hud.finalRankingsRightColumnText.lineSpacing = 1.38f;

        hud.finalNewRaceButton = CreateButton("Btn_FinalNewRace", rankCard.transform, sprCta, uiFont, "NEW RACE", 28, warmWhite, out _);
        var fnRt = hud.finalNewRaceButton.GetComponent<RectTransform>();
        fnRt.anchorMin = new Vector2(0.5f, 0f);
        fnRt.anchorMax = new Vector2(0.5f, 0f);
        fnRt.pivot     = new Vector2(0.5f, 0f);
        fnRt.anchoredPosition = new Vector2(0f, 24f);
        fnRt.sizeDelta = new Vector2(360f, 80f);
        rankCard.SetActive(false);
        hud.finalRankingsRoot = rankCard;

        // ── 6. BOTTOM-LEFT COMPACT PLAYER / HORSE IDENTITY PILL (Leaves center & right track 100% open!) ──
        var pStrip = CreatePanel("PlayerIdentityStrip", safeGo.transform, sprCard, Color.white);
        var psRt = pStrip.GetComponent<RectTransform>();
        psRt.anchorMin = new Vector2(0f, 0f);
        psRt.anchorMax = new Vector2(0f, 0f);
        psRt.pivot     = new Vector2(0f, 0f);
        psRt.anchoredPosition = new Vector2(28f, 18f);
        psRt.sizeDelta = new Vector2(520f, 88f);
        hud.playerStripRoot = pStrip;

        hud.prevHorseButton = CreateButton("Btn_PrevHorse", pStrip.transform, sprPill, uiFont, "◀", 20, goldText, out _);
        var prRt = hud.prevHorseButton.GetComponent<RectTransform>();
        prRt.anchorMin = new Vector2(0f, 0.5f);
        prRt.anchorMax = new Vector2(0f, 0.5f);
        prRt.pivot     = new Vector2(0f, 0.5f);
        prRt.anchoredPosition = new Vector2(10f, 0f);
        prRt.sizeDelta = new Vector2(54f, 58f);

        var swRing = CreateUIObject("HorseCoatRing", pStrip.transform);
        var ringRt = swRing.GetComponent<RectTransform>();
        ringRt.anchorMin = new Vector2(0f, 0.5f);
        ringRt.anchorMax = new Vector2(0f, 0.5f);
        ringRt.anchoredPosition = new Vector2(102f, 0f);
        ringRt.sizeDelta = new Vector2(54f, 54f);
        var ringImg = swRing.AddComponent<Image>();
        ringImg.sprite = sprCircle;
        ringImg.color = new Color(0.92f, 0.76f, 0.36f, 0.90f);

        var swHorse = CreateUIObject("HorseCoatSwatch", pStrip.transform);
        var shRt = swHorse.GetComponent<RectTransform>();
        shRt.anchorMin = new Vector2(0f, 0.5f);
        shRt.anchorMax = new Vector2(0f, 0.5f);
        shRt.anchoredPosition = new Vector2(102f, 0f);
        shRt.sizeDelta = new Vector2(48f, 48f);
        hud.horseCoatSwatchImage = swHorse.AddComponent<Image>();
        hud.horseCoatSwatchImage.sprite = sprCircle;
        hud.horseCoatSwatchImage.color = new Color(0.14f, 0.14f, 0.16f, 1f);

        var swRider = CreateUIObject("RiderOutfitSwatch", pStrip.transform);
        var srRt = swRider.GetComponent<RectTransform>();
        srRt.anchorMin = new Vector2(0f, 0.5f);
        srRt.anchorMax = new Vector2(0f, 0.5f);
        srRt.anchoredPosition = new Vector2(126f, -14f);
        srRt.sizeDelta = new Vector2(26f, 26f);
        hud.riderOutfitSwatchImage = swRider.AddComponent<Image>();
        hud.riderOutfitSwatchImage.sprite = sprCircle;
        hud.riderOutfitSwatchImage.color = new Color(0.86f, 0.15f, 0.20f, 1f);

        hud.playerNameText = CreateText("PlayerName", pStrip.transform, uiFont, "AIBEK", 25, FontStyle.Bold, warmWhite, TextAnchor.UpperLeft,
            new Vector2(0f, 0.44f), new Vector2(0.68f, 1f), new Vector2(150f, 0f), new Vector2(0f, -12f));
        hud.playerHorseSubText = CreateText("PlayerHorseSub", pStrip.transform, uiFont, "H01 · Black", 18, FontStyle.Normal, goldText, TextAnchor.LowerLeft,
            new Vector2(0f, 0f), new Vector2(0.68f, 0.52f), new Vector2(150f, 12f), Vector2.zero);

        var badgeGo = CreatePanel("SpeedBadge", pStrip.transform, sprPill, new Color(0.16f, 0.22f, 0.34f, 0.90f));
        var bgRt = badgeGo.GetComponent<RectTransform>();
        bgRt.anchorMin = new Vector2(1f, 0.5f);
        bgRt.anchorMax = new Vector2(1f, 0.5f);
        bgRt.pivot     = new Vector2(1f, 0.5f);
        bgRt.anchoredPosition = new Vector2(-72f, 0f);
        bgRt.sizeDelta = new Vector2(138f, 52f);
        hud.playerSpeedBadgeBg = badgeGo.GetComponent<Image>();
        hud.playerSpeedBadgeText = CreateText("SpeedBadgeText", badgeGo.transform, uiFont, "READY", 19, FontStyle.Bold, warmWhite, TextAnchor.MiddleCenter,
            Vector2.zero, Vector2.one, new Vector2(6f, 2f), new Vector2(-6f, -2f));

        hud.nextHorseButton = CreateButton("Btn_NextHorse", pStrip.transform, sprPill, uiFont, "▶", 20, goldText, out _);
        var nxRt = hud.nextHorseButton.GetComponent<RectTransform>();
        nxRt.anchorMin = new Vector2(1f, 0.5f);
        nxRt.anchorMax = new Vector2(1f, 0.5f);
        nxRt.pivot     = new Vector2(1f, 0.5f);
        nxRt.anchoredPosition = new Vector2(-10f, 0f);
        nxRt.sizeDelta = new Vector2(54f, 58f);

        // ── 7. BOTTOM-RIGHT READY START CTA (Ergonomic right-thumb placement; hidden during active racing!) ──
        var readyGrp = CreateUIObject("ReadyStartGroup_Landscape", safeGo.transform);
        var rgRt = readyGrp.GetComponent<RectTransform>();
        rgRt.anchorMin = new Vector2(1f, 0f);
        rgRt.anchorMax = new Vector2(1f, 0f);
        rgRt.pivot     = new Vector2(1f, 0f);
        rgRt.anchoredPosition = new Vector2(-28f, 18f);
        rgRt.sizeDelta = new Vector2(360f, 146f);

        hud.questionCountButton = CreateButton("Btn_QuestionCount", readyGrp.transform, sprPill, uiFont, "15 QUESTIONS", 18, goldText, out hud.questionCountButtonText);
        var qRt = hud.questionCountButton.GetComponent<RectTransform>();
        qRt.anchorMin = new Vector2(1f, 1f);
        qRt.anchorMax = new Vector2(1f, 1f);
        qRt.pivot     = new Vector2(1f, 1f);
        qRt.anchoredPosition = Vector2.zero;
        qRt.sizeDelta = new Vector2(220f, 44f);

        hud.startRaceButton = CreateButton("Btn_StartRace", readyGrp.transform, sprCta, uiFont, "START RACE", 30, warmWhite, out _);
        var stRt = hud.startRaceButton.GetComponent<RectTransform>();
        stRt.anchorMin = new Vector2(1f, 0f);
        stRt.anchorMax = new Vector2(1f, 0f);
        stRt.pivot     = new Vector2(1f, 0f);
        stRt.anchoredPosition = Vector2.zero;
        stRt.sizeDelta = new Vector2(356f, 88f);
        hud.readyStartRoot = readyGrp;

        hud.ResolveReferences();
        EditorUtility.SetDirty(canvasGo);
        EditorUtility.SetDirty(hud);
    }

    // ═══════════════════════════════════════════════════════════════════════
    // UI FACTORY HELPERS
    // ═══════════════════════════════════════════════════════════════════════
    private static GameObject CreateUIObject(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }

    private static void StretchFull(RectTransform rt, float l = 0f, float b = 0f, float r = 0f, float t = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(l, b);
        rt.offsetMax = new Vector2(-r, -t);
    }

    private static GameObject CreatePanel(string name, Transform parent, Sprite sprite, Color tint)
    {
        var go = CreateUIObject(name, parent);
        var img = go.AddComponent<Image>();
        img.sprite = sprite;
        img.type = Image.Type.Sliced;
        img.color = tint;
        return go;
    }

    private static Text CreateText(
        string name, Transform parent, Font font, string content, int size, FontStyle style,
        Color color, TextAnchor align, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax, bool addOutline = false)
    {
        var go = CreateUIObject(name, parent);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = aMin;
        rt.anchorMax = aMax;
        rt.offsetMin = oMin;
        rt.offsetMax = oMax;

        var txt = go.AddComponent<Text>();
        txt.font = font;
        txt.text = content;
        txt.fontSize = size;
        txt.fontStyle = style;
        txt.color = color;
        txt.alignment = align;
        txt.horizontalOverflow = HorizontalWrapMode.Overflow;
        txt.verticalOverflow = VerticalWrapMode.Overflow;
        txt.raycastTarget = false;

        var sh = go.AddComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.65f);
        sh.effectDistance = new Vector2(1.5f, -1.5f);

        if (addOutline)
        {
            var ol = go.AddComponent<Outline>();
            ol.effectColor = new Color(0.05f, 0.04f, 0.03f, 0.85f);
            ol.effectDistance = new Vector2(2.5f, -2.5f);
        }
        return txt;
    }

    private static Button CreateButton(
        string name, Transform parent, Sprite sprite, Font font, string label, int fontSize, Color textCol, out Text outText)
    {
        var go = CreatePanel(name, parent, sprite, Color.white);
        var btn = go.AddComponent<Button>();
        var cols = btn.colors;
        cols.normalColor = Color.white;
        cols.highlightedColor = new Color(1.08f, 1.05f, 0.98f, 1f);
        cols.pressedColor = new Color(0.84f, 0.82f, 0.78f, 1f);
        cols.disabledColor = new Color(0.55f, 0.55f, 0.58f, 0.55f);
        btn.colors = cols;

        outText = CreateText("Label", go.transform, font, label, fontSize, FontStyle.Bold, textCol, TextAnchor.MiddleCenter,
            Vector2.zero, Vector2.one, new Vector2(8f, 4f), new Vector2(-8f, -4f));
        return btn;
    }

    // ═══════════════════════════════════════════════════════════════════════
    // PART B: FULL LANDSCAPE PLAY MODE VALIDATION (2532x1170 & 1920x1080)
    // ═══════════════════════════════════════════════════════════════════════
    private static void AttachLoop()
    {
        if (_hooked) return;
        _hooked = true;
        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        EditorApplication.update -= TickVerify;
        EditorApplication.update += TickVerify;
        Application.logMessageReceived -= OnLog;
        Application.logMessageReceived += OnLog;
    }

    private static void DetachLoop()
    {
        _hooked = false;
        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        EditorApplication.update -= TickVerify;
        Application.logMessageReceived -= OnLog;
    }

    private static void OnLog(string cond, string stack, LogType type)
    {
        if (!EditorApplication.isPlaying) return;
        if (type == LogType.Error) _runtimeErrors++;
        else if (type == LogType.Exception) _runtimeExceptions++;
    }

    private static void OnPlayModeChanged(PlayModeStateChange change)
    {
        if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(SessionKey, false))
            BeginVerifyRun();
        else if (change == PlayModeStateChange.EnteredEditMode)
        {
            Time.timeScale = 1.0f;
            SessionState.SetBool(SessionKey, false);
            DetachLoop();
            _stage = Stage.Idle;
            foreach (var w in Resources.FindObjectsOfTypeAll<EditorWindow>())
                if (w != null && w.maximized) w.maximized = false;
        }
    }

    private static void BeginVerifyRun()
    {
        if (_stage != Stage.Idle) return;
        _checks.Clear();
        _runtimeErrors = 0;
        _runtimeExceptions = 0;
        _wavesFired = 0;
        _nextWaveLeadZ = 160f;
        _diagOk = _sideOk = false;
        Time.timeScale = 1.0f;
        SetStage(Stage.WarmupStartLeftNotch);
    }

    private static void SetStage(Stage next)
    {
        _stage = next;
        _stageStart = EditorApplication.timeSinceStartup;
    }

    private static void Record(string id, bool pass, string detail)
    {
        _checks[id] = (pass, detail);
        Debug.Log($"[Phase20.5 Landscape Check] {id}: {(pass ? "PASS" : "FAIL")} — {detail}");
    }

    private static void TickVerify()
    {
        if (!EditorApplication.isPlaying) return;
        double elapsed = EditorApplication.timeSinceStartup - _stageStart;

        switch (_stage)
        {
            case Stage.WarmupStartLeftNotch:
                if (elapsed < 1.25) return;
                _race         = UnityEngine.Object.FindAnyObjectByType<TenHorseRaceManager>();
                _flow         = UnityEngine.Object.FindAnyObjectByType<RaceFlowController>();
                _raceCam      = UnityEngine.Object.FindAnyObjectByType<TenHorseRaceCamera>();
                _participants = UnityEngine.Object.FindAnyObjectByType<RaceParticipantManager>();
                _director     = UnityEngine.Object.FindAnyObjectByType<RaceCinematicDirector>();
                _mobileHud    = UnityEngine.Object.FindAnyObjectByType<KyrgyzMobileRaceHUD>();
                _safeArea     = UnityEngine.Object.FindAnyObjectByType<MobileSafeAreaFitter>();
                _audio        = UnityEngine.Object.FindAnyObjectByType<KyrgyzRaceAudioManager>();
                _cam          = _raceCam != null ? _raceCam.GetComponent<Camera>() : Camera.main;

                if (_safeArea != null)
                {
                    _safeArea.editorSimulatedNotch = MobileSafeAreaFitter.SimulatedNotchSide.LandscapeLeftNotch;
                    _safeArea.Refresh(force: true);
                }
                if (_raceCam != null) _raceCam.SnapToGroup();

                bool psLockOk = !PlayerSettings.allowedAutorotateToPortrait
                    && !PlayerSettings.allowedAutorotateToPortraitUpsideDown
                    && PlayerSettings.allowedAutorotateToLandscapeLeft
                    && PlayerSettings.allowedAutorotateToLandscapeRight
                    && !Screen.autorotateToPortrait
                    && !Screen.autorotateToPortraitUpsideDown
                    && Screen.autorotateToLandscapeLeft
                    && Screen.autorotateToLandscapeRight;
                Record("L01_PlayerSettingsAndRuntimeLandscapeLock", psLockOk,
                    $"Portrait={PlayerSettings.allowedAutorotateToPortrait}, PortraitDown={PlayerSettings.allowedAutorotateToPortraitUpsideDown}, LandLeft={PlayerSettings.allowedAutorotateToLandscapeLeft}, LandRight={PlayerSettings.allowedAutorotateToLandscapeRight}, RuntimeAutoLeft={Screen.autorotateToLandscapeLeft}");

                SetStage(Stage.CaptureStart2532);
                break;

            case Stage.CaptureStart2532:
                if (elapsed < 0.30) return;
                int startHorses = CountHorsesInsideViewport(out Vector3 startPlayerVp);
                var saRt = _safeArea != null ? _safeArea.GetComponent<RectTransform>() : null;
                bool leftNotchOk = saRt != null && saRt.anchorMin.x > 0.04f && saRt.anchorMin.y > 0.02f;
                int cw = _cam != null ? _cam.pixelWidth : 0;
                int ch = _cam != null ? _cam.pixelHeight : 0;

                float aspectNow = ch > 0 ? (float)cw / ch : 0f;
                bool isIphoneLandscapeAspect = Mathf.Abs(aspectNow - (2532f / 1170f)) < 0.03f && cw >= 1920;

                Record("L02_LandscapeStartLineup_2532x1170_LeftNotch",
                    isIphoneLandscapeAspect && startHorses == 10 && leftNotchOk
                    && startPlayerVp.x >= 0.08f && startPlayerVp.x <= 0.92f && startPlayerVp.y >= 0.22f && startPlayerVp.y <= 0.58f,
                    $"viewport={cw}x{ch} (aspect={aspectNow:F3}), horsesInFrame={startHorses}/10, playerVp=({startPlayerVp.x:F2},{startPlayerVp.y:F2}), leftNotchAnchorsX=[{(saRt != null ? saRt.anchorMin.x : 0f):F3}..{(saRt != null ? saRt.anchorMax.x : 1f):F3}], fov={(_cam != null ? _cam.fieldOfView : 0f):F1}");

                ScreenCapture.CaptureScreenshot(Path.Combine(ArtifactDir, "Phase20_5_01_StartLineup_2532x1170_LeftNotch.png"), 1);
                SetStage(Stage.WaitStartShot);
                break;

            case Stage.WaitStartShot:
                if (elapsed < 0.35) return;
                SetStage(Stage.StartCountdown);
                break;

            case Stage.StartCountdown:
                _flow.RequestStartCountdown();
                SetStage(Stage.WaitRacing);
                break;

            case Stage.WaitRacing:
                if (_flow.CurrentState == RaceFlowState.Racing)
                    SetStage(Stage.SwitchRightNotchAndRace);
                else if (elapsed > 8.0)
                    SetStage(Stage.CompleteAndExit);
                break;

            case Stage.SwitchRightNotchAndRace:
                // Test Landscape RIGHT notch rotation dynamically mid-race + trigger player boost!
                if (_safeArea != null && _safeArea.editorSimulatedNotch != MobileSafeAreaFitter.SimulatedNotchSide.LandscapeRightNotch)
                {
                    _safeArea.editorSimulatedNotch = MobileSafeAreaFitter.SimulatedNotchSide.LandscapeRightNotch;
                    _safeArea.Refresh(force: true);
                }
                if (elapsed >= 3.8 && _wavesFired == 0 && _participants != null)
                {
                    _participants.SimulateCorrectAnswerByIndex(1);
                    _wavesFired = 1;
                }
                if (elapsed < 5.0) return;

                int racingHorses = CountHorsesInsideViewport(out Vector3 racePlayerVp);
                var saRt2 = _safeArea != null ? _safeArea.GetComponent<RectTransform>() : null;
                bool rightNotchOk = saRt2 != null && saRt2.anchorMax.x < 0.96f;
                float fill = _mobileHud != null && _mobileHud.progressFillImage != null ? _mobileHud.progressFillImage.fillAmount : 0f;

                Record("L03_ActiveRacing_2532x1170_RightNotchAndLiveHUD",
                    racingHorses >= 8 && rightNotchOk && fill > 0.01f && _mobileHud.progressDistanceText.text.Contains("2.0 km"),
                    $"horsesInFrame={racingHorses}/10, playerVp=({racePlayerVp.x:F2},{racePlayerVp.y:F2}), rightNotchMaxX={(saRt2 != null ? saRt2.anchorMax.x : 1f):F3}, fill={fill:F3}, dist='{_mobileHud.progressDistanceText.text}', badge='{_mobileHud.playerSpeedBadgeText.text}'");

                SetStage(Stage.CaptureRacing2532RightNotch);
                break;

            case Stage.CaptureRacing2532RightNotch:
                ScreenCapture.CaptureScreenshot(Path.Combine(ArtifactDir, "Phase20_5_02_ActiveRacing_2532x1170_RightNotch.png"), 1);
                SetStage(Stage.WaitRacingShot);
                break;

            case Stage.WaitRacingShot:
                if (elapsed < 0.35) return;
                // Switch to 1920x1080 (16:9 standard landscape), test camera cycle & Pause!
                SetGameViewFixedResolution(1920, 1080, "Mobile Landscape 1920x1080");
                if (_safeArea != null)
                {
                    _safeArea.editorSimulatedNotch = MobileSafeAreaFitter.SimulatedNotchSide.None;
                    _safeArea.Refresh(force: true);
                }
                _raceCam.CycleMode();
                _diagOk = _raceCam.currentMode == TenHorseRaceCamera.RaceCamMode.RaceFollowDiagonal;
                _raceCam.CycleMode();
                _sideOk = _raceCam.currentMode == TenHorseRaceCamera.RaceCamMode.RaceFollowSide;
                _raceCam.CycleMode();
                _raceCam.ClearUserOverride();
                _raceCam.SnapToGroup();
                _flow.RequestPause();
                SetStage(Stage.Switch1920AndTestCameraPause);
                break;

            case Stage.Switch1920AndTestCameraPause:
                if (elapsed < 0.55) return;
                int pw = _cam != null ? _cam.pixelWidth : 0;
                int ph = _cam != null ? _cam.pixelHeight : 0;
                Record("L04_1920x1080_CameraTransitionsAndPauseModal",
                    pw == 1920 && ph == 1080 && _diagOk && _sideOk
                    && _flow.CurrentState == RaceFlowState.Paused && _mobileHud.pauseModalRoot.activeSelf,
                    $"viewport={pw}x{ph}, diagOk={_diagOk}, sideOk={_sideOk}, pauseModalActive={_mobileHud.pauseModalRoot.activeSelf}, fov={(_cam != null ? _cam.fieldOfView : 0f):F1}");
                SetStage(Stage.VerifyAndCapturePause1920);
                break;

            case Stage.VerifyAndCapturePause1920:
                ScreenCapture.CaptureScreenshot(Path.Combine(ArtifactDir, "Phase20_5_03_PauseModal_1920x1080.png"), 1);
                SetStage(Stage.WaitPauseShot);
                break;

            case Stage.WaitPauseShot:
                if (elapsed < 0.35) return;
                SetGameViewFixedResolution(2532, 1170, "Mobile Landscape 2532x1170");
                if (_safeArea != null)
                {
                    _safeArea.editorSimulatedNotch = MobileSafeAreaFitter.SimulatedNotchSide.LandscapeLeftNotch;
                    _safeArea.Refresh(force: true);
                }
                _flow.RequestResume();
                SetStage(Stage.ResumeAndRaceToFinish);
                break;

            case Stage.ResumeAndRaceToFinish:
                _race.GetPackBounds(out _, out _, out float leadZ, out _);
                if (_participants != null && _wavesFired < 14 && leadZ >= _nextWaveLeadZ)
                {
                    _participants.SimulateCorrectAnswerByIndex(1);
                    _participants.SimulateCorrectAnswerByIndex(3);
                    _participants.SimulateCorrectAnswerByIndex(5);
                    _wavesFired++;
                    _nextWaveLeadZ += 135f;
                }

                if (leadZ >= 90f && leadZ < 1850f) Time.timeScale = 7.0f;
                else if (leadZ >= 1850f && _race.finishedCount == 0) Time.timeScale = 1.0f;
                else if (_race.finishedCount >= 1 && _flow.CurrentState == RaceFlowState.Racing) Time.timeScale = 3.5f;

                if (_flow.CurrentState == RaceFlowState.Finished)
                {
                    Time.timeScale = 1.0f;
                    Record("L05_ResumeAndComplete2kmFinish", true, $"finishedCount={_race.finishedCount}, raceTimer={_race.raceTimer:F1}s");
                    SetStage(Stage.WaitWinnerCelebration);
                }
                else if (elapsed > 85.0)
                {
                    Time.timeScale = 1.0f;
                    SetStage(Stage.CompleteAndExit);
                }
                break;

            case Stage.WaitWinnerCelebration:
                if (elapsed < 1.80) return;
                Record("L06_LandscapeWinnerCelebration_2532x1170",
                    _raceCam.ActiveCinematicCameraPhase == "FinishWinnerCelebration" && _mobileHud.winnerSpotlightRoot.activeSelf,
                    $"camPhase={_raceCam.ActiveCinematicCameraPhase}, winner='{_mobileHud.winnerNameText.text}', viewport={(_cam != null ? _cam.pixelWidth : 0)}x{(_cam != null ? _cam.pixelHeight : 0)}");
                SetStage(Stage.CaptureWinner2532);
                break;

            case Stage.CaptureWinner2532:
                ScreenCapture.CaptureScreenshot(Path.Combine(ArtifactDir, "Phase20_5_04_WinnerCelebration_2532x1170.png"), 1);
                SetStage(Stage.WaitWinnerShot);
                break;

            case Stage.WaitWinnerShot:
                if (elapsed < 0.35) return;
                if (_director != null) _director.SkipToFinalRankings();
                SetStage(Stage.AdvanceToFinalStandings);
                break;

            case Stage.AdvanceToFinalStandings:
                if (elapsed < 0.85) return;
                bool bothCols = _mobileHud.finalRankingsRoot.activeSelf
                    && !string.IsNullOrEmpty(_mobileHud.finalRankingsBodyText.text)
                    && _mobileHud.finalRankingsRightColumnText != null
                    && !string.IsNullOrEmpty(_mobileHud.finalRankingsRightColumnText.text);
                Record("L07_LandscapeTwoColumnFinalStandings_2532x1170", bothCols,
                    $"finalCardActive={_mobileHud.finalRankingsRoot.activeSelf}, leftRows={_mobileHud.finalRankingsBodyText.text.Split('\n').Length}, rightRows={(_mobileHud.finalRankingsRightColumnText != null ? _mobileHud.finalRankingsRightColumnText.text.Split('\n').Length : 0)}");
                SetStage(Stage.CaptureStandings2532);
                break;

            case Stage.CaptureStandings2532:
                ScreenCapture.CaptureScreenshot(Path.Combine(ArtifactDir, "Phase20_5_05_FinalStandings_2532x1170.png"), 1);
                SetStage(Stage.WaitStandingsShot);
                break;

            case Stage.WaitStandingsShot:
                if (elapsed < 0.35) return;
                _flow.RequestReset();
                SetStage(Stage.TestNewRaceReset);
                break;

            case Stage.TestNewRaceReset:
                if (elapsed < 0.70) return;
                bool resetOk = _flow.CurrentState == RaceFlowState.Ready
                    && _mobileHud.readyStartRoot.activeSelf
                    && !_mobileHud.finalRankingsRoot.activeSelf
                    && _mobileHud.progressFillImage.fillAmount <= 0.01f;
                Record("L08_NewRaceResetClean", resetOk, $"state={_flow.CurrentState}, readyCTA={_mobileHud.readyStartRoot.activeSelf}");

                var rp = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
                var camData = _cam != null ? _cam.GetUniversalAdditionalCameraData() : null;
                bool audioVisualOk = _audio != null && _audio.IsMainMusicPlaying
                    && rp != null && rp.supportsHDR && rp.msaaSampleCount == 4 && rp.shadowDistance >= 150f
                    && camData != null && camData.renderPostProcessing;
                Record("L09_Phase18AudioAndPhase19VisualsPreserved", audioVisualOk,
                    $"musicPlaying={(_audio != null && _audio.IsMainMusicPlaying)}, urp={(rp != null ? rp.name : "null")}, msaa={(rp != null ? rp.msaaSampleCount : 0)}x, shadowDist={(rp != null ? rp.shadowDistance : 0f):F0}m, postFX={(camData != null && camData.renderPostProcessing)}");

                _flow.RequestStartCountdown();
                SetStage(Stage.VerifyNewRaceRunning);
                break;

            case Stage.VerifyNewRaceRunning:
                if (_flow.CurrentState == RaceFlowState.Racing)
                {
                    _flow.RequestReset();
                    SetStage(Stage.CompleteAndExit);
                }
                else if (elapsed > 8.0)
                    SetStage(Stage.CompleteAndExit);
                break;

            case Stage.CompleteAndExit:
                Time.timeScale = 1.0f;
                Record("L10_ZeroConsoleErrorsOrExceptions", _runtimeErrors == 0 && _runtimeExceptions == 0,
                    $"errors={_runtimeErrors}, exceptions={_runtimeExceptions}");
                WriteReport();
                SessionState.SetBool(SessionKey, false);
                EditorApplication.isPlaying = false;
                break;
        }
    }

    private static int CountHorsesInsideViewport(out Vector3 playerViewport)
    {
        playerViewport = new Vector3(0.5f, 0.5f, 10f);
        if (_cam == null || _race == null || _race.horseMovers == null) return 0;

        int playerNum = _raceCam != null ? _raceCam.TrackedPlayerHorseNumber : 1;
        int visible = 0;
        for (int i = 0; i < _race.horseMovers.Count; i++)
        {
            var m = _race.horseMovers[i];
            if (m == null) continue;
            Vector3 vp = _cam.WorldToViewportPoint(m.transform.position + Vector3.up * 1.1f);
            if (m.HorseNumber == playerNum) playerViewport = vp;
            if (vp.z > 0f && vp.x >= 0.03f && vp.x <= 0.97f && vp.y >= 0.08f && vp.y <= 0.92f)
                visible++;
        }
        return visible;
    }

    private static void WriteReport()
    {
        int passed = 0;
        var sb = new StringBuilder();
        sb.AppendLine("=== PHASE 20.5 LANDSCAPE MOBILE MIGRATION VERIFICATION RESULTS ===");
        foreach (var kv in _checks)
        {
            if (kv.Value.passed) passed++;
            sb.AppendLine($"{(kv.Value.passed ? "PASS" : "FAIL")} | {kv.Key} | {kv.Value.detail}");
        }
        sb.AppendLine($"TOTAL: {passed}/{_checks.Count} PASSED");
        File.WriteAllText(ReportFile, sb.ToString());
        Debug.Log($"[Phase20.5] Verification complete: {passed}/{_checks.Count} PASSED. Report: {ReportFile}");
    }

    public static void SetGameViewFixedResolution(int width, int height, string label)
    {
        var asm = typeof(EditorWindow).Assembly;
        var gvSizesType = asm.GetType("UnityEditor.GameViewSizes");
        var singleType  = typeof(ScriptableSingleton<>).MakeGenericType(gvSizesType);
        var instance    = singleType.GetProperty("instance").GetValue(null);
        var curGroup    = gvSizesType.GetProperty("currentGroup").GetValue(instance);
        var groupType   = curGroup.GetType();

        int total = (int)groupType.GetMethod("GetTotalCount").Invoke(curGroup, null);
        var getSizeMethod = groupType.GetMethod("GetGameViewSize");
        int foundIdx = -1;

        for (int i = 0; i < total; i++)
        {
            var sz = getSizeMethod.Invoke(curGroup, new object[] { i });
            int sw = (int)sz.GetType().GetProperty("width").GetValue(sz);
            int sh = (int)sz.GetType().GetProperty("height").GetValue(sz);
            if (sw == width && sh == height) { foundIdx = i; break; }
        }

        if (foundIdx < 0)
        {
            var sizeType = asm.GetType("UnityEditor.GameViewSize");
            var sizeTypeEnum = asm.GetType("UnityEditor.GameViewSizeType");
            object fixedRes = Enum.ToObject(sizeTypeEnum, 1);
            var newSize = Activator.CreateInstance(sizeType, new object[] { fixedRes, width, height, label });
            groupType.GetMethod("AddCustomSize").Invoke(curGroup, new object[] { newSize });
            foundIdx = (int)groupType.GetMethod("GetTotalCount").Invoke(curGroup, null) - 1;
        }

        var gvType = asm.GetType("UnityEditor.GameView");
        var gv = EditorWindow.GetWindow(gvType);
        var selProp = gvType.GetProperty("selectedSizeIndex", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (gv != null && selProp != null)
        {
            selProp.SetValue(gv, foundIdx);
            gv.Repaint();
        }
    }
}
