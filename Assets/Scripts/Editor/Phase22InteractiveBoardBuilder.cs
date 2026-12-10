using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

/// <summary>
/// Phase 22 — Interactive Board Team Race UI Builder, Scene Integrator, Automated PlayMode
/// Verifier & 1920x1080 Screenshot Capturer for KyrgyzWorld_10Horse_Lineup_Test.unity.
///
/// Builds Canvas_InteractiveBoardHUD reusing the handcrafted Kyrgyz dark-gold 9-sliced UI sprites,
/// wires InteractiveBoardSessionController + InteractiveBoardHUD onto the existing scene (preserving
/// Format 1 as default on startup, all 10 horses, 2 km track, Phase 18 audio, Phase 19 URP, Phase 20.5 HUD),
/// and verifies all 14+ automated checks across 2-Team, 3-Team, and Format 1 modes.
///
/// Menu:
///   KyrgyzWorld/Phase 22/1. Build & Wire Interactive Board Team Race UI
///   KyrgyzWorld/Phase 22/2. Build, Wire & Run Full Phase 22 Verification + Screenshots
///
/// Flag trigger:
///   /tmp/run_phase22_verify.flag
/// </summary>
[InitializeOnLoad]
public static class Phase22InteractiveBoardBuilder
{
    private const string ScenePath   = "Assets/KyrgyzWorld/Scenes/KyrgyzWorld_10Horse_Lineup_Test.unity";
    private const string SpriteDir   = "Assets/KyrgyzWorld/UI/Sprites";
    private const string FlagFile    = "/tmp/run_phase22_verify.flag";
    private const string ArtifactDir = "/Users/bozui/.gemini/antigravity/brain/a39ee040-45f8-4440-b290-b71c2c8ae14c";
    private const string ScratchDir  = ArtifactDir + "/scratch";
    private const string ReportFile  = ScratchDir + "/phase22_verify_results.txt";
    private const string SessionKey  = "Phase22_Board_Verify_Active";

    private enum Stage
    {
        Idle,
        Warmup,
        VerifyPreservedAndFormat1Ready,
        SwitchToTwoTeamsSetup,
        CaptureSetup2Teams,
        WaitSetup2Shot,
        StartTwoTeamRace,
        WaitTwoTeamRacingAndRound0,
        TwoTeamAnswerInteractionAndCapture,
        WaitTwoTeamActiveShot,
        TwoTeamFinishRoundAndProgress,
        ResetAndSwitchToThreeTeams,
        StartThreeTeamRace,
        WaitThreeTeamRacingAndRound0,
        ThreeTeamAnswerTimeoutAndCapture,
        WaitThreeTeamActiveShot,
        ThreeTeamRaceToFinish,
        CaptureThreeTeamFinalStandings,
        WaitStandingsShot,
        RestoreFormat1AndRaceVerify,
        WaitFormat1Racing,
        CaptureFormat1Intact,
        WaitFormat1Shot,
        CompleteAndExit
    }

    private static Stage _stage = Stage.Idle;
    private static double _stageStart;
    private static bool _hooked;
    private static int _runtimeErrors;
    private static int _runtimeExceptions;
    private static readonly List<(string name, bool passed, string detail)> _checks =
        new List<(string, bool, string)>();

    // Runtime scene refs
    private static TenHorseRaceManager _race;
    private static RaceFlowController _flow;
    private static RaceParticipantManager _participants;
    private static RaceGameModeController _modeCtrl;
    private static QuestionRoundManager _roundMgr;
    private static QuestionRaceBridge _bridge;
    private static InteractiveBoardSessionController _session;
    private static InteractiveBoardHUD _boardHud;
    private static KyrgyzMobileRaceHUD _mobileHud;
    private static RaceCinematicDirector _director;
    private static TenHorseRaceCamera _raceCam;
    private static KyrgyzRaceAudioManager _audio;
    private static HorseHoofAudioMixer _hoofMixer;

    private static string _twoTeamR0Ids = "";
    private static string _threeTeamR0Ids = "";

    static Phase22InteractiveBoardBuilder()
    {
        EditorApplication.delayCall += OnEditorDelayCall;
    }

    private static void OnEditorDelayCall()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode && SessionState.GetBool(SessionKey, false))
        {
            AttachLoop();
            if (EditorApplication.isPlaying && _stage == Stage.Idle)
                BeginVerifyRun();
            return;
        }

        // Re-run Phase 22 Interactive Board regression verification
        if (File.Exists(FlagFile) && !EditorApplication.isPlayingOrWillChangePlaymode)
        {
            File.Delete(FlagFile);
            BuildWireAndVerify();
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    // 1. SCENE BUILDER & NON-DESTRUCTIVE WIRING
    // ═══════════════════════════════════════════════════════════════════════
    [MenuItem("KyrgyzWorld/Phase 22/1. Build & Wire Interactive Board Team Race UI")]
    public static void BuildAndWireScene()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[Phase22] Exit Play Mode first.");
            return;
        }

        // First ensure Phase 21 core components are present
        SetupAndVerifyPhase21Questions.WireScene();

        var scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        EnsureEventSystem();

        var race         = UnityEngine.Object.FindAnyObjectByType<TenHorseRaceManager>();
        var flow         = UnityEngine.Object.FindAnyObjectByType<RaceFlowController>();
        var modeCtrl     = UnityEngine.Object.FindAnyObjectByType<RaceGameModeController>();
        var roundMgr     = UnityEngine.Object.FindAnyObjectByType<QuestionRoundManager>();
        var bridge       = UnityEngine.Object.FindAnyObjectByType<QuestionRaceBridge>();
        var mobileHud    = UnityEngine.Object.FindAnyObjectByType<KyrgyzMobileRaceHUD>();
        var raceCam      = UnityEngine.Object.FindAnyObjectByType<TenHorseRaceCamera>();
        var director     = UnityEngine.Object.FindAnyObjectByType<RaceCinematicDirector>();

        if (race == null || modeCtrl == null || roundMgr == null)
        {
            Debug.LogError("[Phase22] Missing Phase 21 components in scene.");
            return;
        }

        // Wire InteractiveBoardSessionController onto the existing race manager host
        var host = race.gameObject;
        var session = host.GetComponent<InteractiveBoardSessionController>() ?? host.AddComponent<InteractiveBoardSessionController>();
        session.gameModeController = modeCtrl;
        session.questionRoundManager = roundMgr;
        session.questionRaceBridge = bridge;
        session.flowController = flow;
        session.raceManager = race;
        session.teamQuestionBankResourcePath = InteractiveBoardSessionController.DefaultInteractiveBoardBankPath;
        session.firstRoundLaunchDelaySeconds = 0.45f;
        session.interRoundFeedbackDelaySeconds = 2.0f;
        session.defaultTeamRoundTimeLimitSeconds = 22f;

        // Ensure default scene startup remains Format 1 (10 horses preserved, Format 1 intact)
        modeCtrl.activeConfig = RaceGameModeConfig.CreateMobileIndividualPreset(10, race.configuredQuestionCount, 20f);
        if (raceCam != null)
        {
            raceCam.gameModeController = modeCtrl;
            EditorUtility.SetDirty(raceCam);
        }
        if (mobileHud != null)
        {
            mobileHud.gameModeController = modeCtrl;
            EditorUtility.SetDirty(mobileHud);
        }

        // Build clean Landscape Canvas_InteractiveBoardHUD (replaces existing if rebuilding — zero duplicates!)
        var boardHud = BuildInteractiveBoardCanvas(session, modeCtrl, roundMgr, flow, race, director, mobileHud != null ? mobileHud.colorConfig : null);

        EditorUtility.SetDirty(session);
        EditorUtility.SetDirty(modeCtrl);
        EditorUtility.SetDirty(boardHud.gameObject);
        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();

        Debug.Log($"[Phase22] Built Canvas_InteractiveBoardHUD and wired InteractiveBoardSessionController cleanly (saved={saved}).");
    }

    [MenuItem("KyrgyzWorld/Phase 22/2. Build, Wire & Run Full Phase 22 Verification + Screenshots")]
    public static void BuildWireAndVerify()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[Phase22] Already in Play Mode.");
            return;
        }

        BuildAndWireScene();
        // Also re-run Phase 21 EditMode unit tests to guarantee zero regressions!
        bool phase21UnitsOk = SetupAndVerifyPhase21Questions.RunAllUnitTests();
        SessionState.SetBool("Phase22_P21UnitOk", phase21UnitsOk);

        var scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        SetGameViewFixedResolution(1920, 1080, "Interactive Board 1920x1080");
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
    // 2. CANVAS_INTERACTIVEBOARDHUD CONSTRUCTION (1920x1080 LANDSCAPE)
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

    private static InteractiveBoardHUD BuildInteractiveBoardCanvas(
        InteractiveBoardSessionController session,
        RaceGameModeController modeCtrl,
        QuestionRoundManager roundMgr,
        RaceFlowController flow,
        TenHorseRaceManager race,
        RaceCinematicDirector director,
        HorseColorIdentityConfig colorConfig)
    {
        var old = GameObject.Find("Canvas_InteractiveBoardHUD");
        if (old != null) UnityEngine.Object.DestroyImmediate(old);

        Sprite sprCard   = AssetDatabase.LoadAssetAtPath<Sprite>($"{SpriteDir}/UI_Card_DarkGold.png");
        Sprite sprPill   = AssetDatabase.LoadAssetAtPath<Sprite>($"{SpriteDir}/UI_Pill_DarkGlass.png");
        Sprite sprCta    = AssetDatabase.LoadAssetAtPath<Sprite>($"{SpriteDir}/UI_Pill_GoldCTA.png");
        Sprite sprTrack  = AssetDatabase.LoadAssetAtPath<Sprite>($"{SpriteDir}/UI_Progress_Track.png");
        Sprite sprFill   = AssetDatabase.LoadAssetAtPath<Sprite>($"{SpriteDir}/UI_Progress_Fill.png");
        Sprite sprCircle = AssetDatabase.LoadAssetAtPath<Sprite>($"{SpriteDir}/UI_Circle_Swatch.png");
        Font uiFont      = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        Color goldText   = new Color(0.97f, 0.82f, 0.38f, 1f);
        Color warmWhite  = new Color(0.97f, 0.96f, 0.93f, 1f);
        Color mutedLight = new Color(0.78f, 0.82f, 0.88f, 1f);
        Color crimsonAcc = new Color(0.74f, 0.14f, 0.16f, 0.96f);

        var canvasGo = new GameObject("Canvas_InteractiveBoardHUD");
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 15;

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        canvasGo.AddComponent<GraphicRaycaster>();
        var hud = canvasGo.AddComponent<InteractiveBoardHUD>();
        hud.sessionController = session;
        hud.gameModeController = modeCtrl;
        hud.questionRoundManager = roundMgr;
        hud.flowController = flow;
        hud.raceManager = race;
        hud.cinematicDirector = director;
        hud.colorConfig = colorConfig;

        var safeGo = CreateUI("SafeAreaRoot", canvasGo.transform);
        StretchFull(safeGo.GetComponent<RectTransform>());
        var safeFitter = safeGo.AddComponent<MobileSafeAreaFitter>();
        safeFitter.applyRealSafeArea = true;
        safeFitter.editorSimulatedNotch = MobileSafeAreaFitter.SimulatedNotchSide.None;

        // ── A. FORMAT 1 READY MODE-SWITCH PILL (Bottom-Center, Ready State ONLY!) ──
        var f1Pill = CreatePanel("Format1ModeSwitchPill", safeGo.transform, sprCard, new Color(1f, 1f, 1f, 0.95f));
        var f1Rt = f1Pill.GetComponent<RectTransform>();
        f1Rt.anchorMin = new Vector2(0.5f, 0f);
        f1Rt.anchorMax = new Vector2(0.5f, 0f);
        f1Rt.pivot     = new Vector2(0.5f, 0f);
        f1Rt.anchoredPosition = new Vector2(0f, 22f);
        f1Rt.sizeDelta = new Vector2(540f, 76f);

        hud.switchToTeamBoardButton = CreateButton("Btn_SwitchToTeamBoard", f1Pill.transform, sprPill, uiFont,
            "SWITCH TO INTERACTIVE BOARD (2–3 TEAMS)", 19, goldText, out _);
        StretchFull(hud.switchToTeamBoardButton.GetComponent<RectTransform>(), 8f, 8f, 8f, 8f);
        hud.format1SwitchPillRoot = f1Pill;

        // ── B. FORMAT 2 TEACHER PRE-RACE SETUP CARD (Bottom-Center, Ready State ONLY!) ──
        var setupCard = CreatePanel("TeacherSetupCard", safeGo.transform, sprCard, new Color(0.96f, 0.97f, 1f, 0.96f));
        var scRt = setupCard.GetComponent<RectTransform>();
        scRt.anchorMin = new Vector2(0.5f, 0f);
        scRt.anchorMax = new Vector2(0.5f, 0f);
        scRt.pivot     = new Vector2(0.5f, 0f);
        scRt.anchoredPosition = new Vector2(0f, 20f);
        scRt.sizeDelta = new Vector2(1180f, 374f);

        // Subtle Kyrgyz crimson + gold ornamental top border
        CreateSolidBar("AccentCrimson", setupCard.transform, crimsonAcc, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(6f, -9f), new Vector2(-6f, -4f));
        CreateSolidBar("AccentGold", setupCard.transform, goldText, new Vector2(0.28f, 1f), new Vector2(0.72f, 1f), new Vector2(0f, -12f), new Vector2(0f, -9f));

        CreateText("SetupHeader", setupCard.transform, uiFont, "★  INTERACTIVE BOARD TEAM RACE — CLASSROOM SETUP  ★",
            22, FontStyle.Bold, goldText, TextAnchor.UpperCenter,
            new Vector2(0f, 0.82f), new Vector2(1f, 1f), new Vector2(20f, 0f), new Vector2(-20f, -18f), wrap: false);

        // Mode Switcher Tabs (Row 1)
        hud.modeMobileTabButton = CreateButton("Btn_TabMobile", setupCard.transform, sprPill, uiFont,
            "FORMAT 1 · MOBILE INDIVIDUAL (1–10)", 17, mutedLight, out _);
        var tab1Rt = hud.modeMobileTabButton.GetComponent<RectTransform>();
        tab1Rt.anchorMin = new Vector2(0.5f, 1f);
        tab1Rt.anchorMax = new Vector2(0.5f, 1f);
        tab1Rt.pivot     = new Vector2(1f, 1f);
        tab1Rt.anchoredPosition = new Vector2(-12f, -56f);
        tab1Rt.sizeDelta = new Vector2(440f, 44f);
        hud.modeMobileTabButton.GetComponent<Image>().color = new Color(0.14f, 0.19f, 0.28f, 0.90f);

        hud.modeTeamBoardTabButton = CreateButton("Btn_TabTeamBoard", setupCard.transform, sprPill, uiFont,
            "★  FORMAT 2 · INTERACTIVE BOARD TEAM RACE", 17, warmWhite, out _);
        var tab2Rt = hud.modeTeamBoardTabButton.GetComponent<RectTransform>();
        tab2Rt.anchorMin = new Vector2(0.5f, 1f);
        tab2Rt.anchorMax = new Vector2(0.5f, 1f);
        tab2Rt.pivot     = new Vector2(0f, 1f);
        tab2Rt.anchoredPosition = new Vector2(12f, -56f);
        tab2Rt.sizeDelta = new Vector2(460f, 44f);
        hud.modeTeamBoardTabButton.GetComponent<Image>().color = new Color(0.76f, 0.56f, 0.14f, 0.96f);

        // Team Count Big Touch Toggles (Row 2 — clean solid tintable pills so active selection glows clearly!)
        hud.twoTeamsButton = CreateButton("Btn_2Teams", setupCard.transform, null, uiFont,
            "2 TEAMS  (AK BARS  vs  TULPAR)", 22, warmWhite, out _);
        var t2Rt = hud.twoTeamsButton.GetComponent<RectTransform>();
        t2Rt.anchorMin = new Vector2(0.5f, 1f);
        t2Rt.anchorMax = new Vector2(0.5f, 1f);
        t2Rt.pivot     = new Vector2(1f, 1f);
        t2Rt.anchoredPosition = new Vector2(-14f, -114f);
        t2Rt.sizeDelta = new Vector2(530f, 66f);
        hud.twoTeamsButtonBg = hud.twoTeamsButton.GetComponent<Image>();

        hud.threeTeamsButton = CreateButton("Btn_3Teams", setupCard.transform, null, uiFont,
            "3 TEAMS  (AK BARS · TULPAR · SHUMKAR)", 21, warmWhite, out _);
        var t3Rt = hud.threeTeamsButton.GetComponent<RectTransform>();
        t3Rt.anchorMin = new Vector2(0.5f, 1f);
        t3Rt.anchorMax = new Vector2(0.5f, 1f);
        t3Rt.pivot     = new Vector2(0f, 1f);
        t3Rt.anchoredPosition = new Vector2(14f, -114f);
        t3Rt.sizeDelta = new Vector2(530f, 66f);
        hud.threeTeamsButtonBg = hud.threeTeamsButton.GetComponent<Image>();

        // Live Team-Horse Assignment Preview (Row 3)
        hud.setupTeamsPreviewText = CreateText("TeamsPreview", setupCard.transform, uiFont,
            "● Ak Bars (Horse 04)     |     ● Tulpar (Horse 07)", 20, FontStyle.Normal, warmWhite, TextAnchor.MiddleCenter,
            new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(28f, 146f), new Vector2(-28f, 184f), wrap: false);
        hud.setupTeamsPreviewText.supportRichText = true;

        // Compact Question Bank Preview & Selector Pill (Phase 23 — Row 3B)
        hud.cycleQuestionBankButton = CreateButton("Btn_CycleQuestionBank", setupCard.transform, sprPill, uiFont,
            "BANK [BUILT-IN]: Kyrgyz Board Bank (24 Q)  ▸", 17, goldText, out hud.setupQuestionBankText);
        var bkRt = hud.cycleQuestionBankButton.GetComponent<RectTransform>();
        bkRt.anchorMin = new Vector2(0.5f, 0f);
        bkRt.anchorMax = new Vector2(0.5f, 0f);
        bkRt.pivot     = new Vector2(0.5f, 0f);
        bkRt.anchoredPosition = new Vector2(0f, 98f);
        bkRt.sizeDelta = new Vector2(860f, 42f);

        // Big Golden START TEAM RACE CTA (Row 4)
        hud.startTeamRaceButton = CreateButton("Btn_StartTeamRace", setupCard.transform, sprCta, uiFont,
            "START TEAM RACE", 28, warmWhite, out _);
        var goRt = hud.startTeamRaceButton.GetComponent<RectTransform>();
        goRt.anchorMin = new Vector2(0.5f, 0f);
        goRt.anchorMax = new Vector2(0.5f, 0f);
        goRt.pivot     = new Vector2(0.5f, 0f);
        goRt.anchoredPosition = new Vector2(0f, 16f);
        goRt.sizeDelta = new Vector2(430f, 70f);

        setupCard.SetActive(false);
        hud.teacherSetupRoot = setupCard;

        // ── C. FORMAT 2 ACTIVE RACING QUESTION DOCK (Bottom ~36% -> Upper 56%+ Open 3D Race!) ──
        var racingRoot = CreateUI("InteractiveBoardRacingDock", safeGo.transform);
        StretchFull(racingRoot.GetComponent<RectTransform>());

        // Slim Floating Round Status Pill just above the dock
        var statusPill = CreatePanel("RoundStatusPill", racingRoot.transform, sprPill, new Color(0.06f, 0.09f, 0.15f, 0.88f));
        var spRt = statusPill.GetComponent<RectTransform>();
        spRt.anchorMin = new Vector2(0.5f, 0f);
        spRt.anchorMax = new Vector2(0.5f, 0f);
        spRt.pivot     = new Vector2(0.5f, 0f);
        spRt.anchoredPosition = new Vector2(0f, 412f);
        spRt.sizeDelta = new Vector2(880f, 36f);
        hud.roundStatusPillText = CreateText("RoundStatusText", statusPill.transform, uiFont,
            "INTERACTIVE BOARD · ROUND 1 / 8 · BALANCED TEAM QUESTIONS", 17, FontStyle.Bold, goldText, TextAnchor.MiddleCenter,
            Vector2.zero, Vector2.one, new Vector2(18f, 2f), new Vector2(-18f, -2f), wrap: false);
        hud.roundStatusPillRoot = statusPill;

        // Adaptive Horizontal Container for 2 or 3 Team Panels (y = 14..404 -> height = 390px)
        var panelsBox = CreateUI("TeamPanelsContainer", racingRoot.transform);
        var pbRt = panelsBox.GetComponent<RectTransform>();
        pbRt.anchorMin = new Vector2(0f, 0f);
        pbRt.anchorMax = new Vector2(1f, 0f);
        pbRt.pivot     = new Vector2(0.5f, 0f);
        pbRt.offsetMin = new Vector2(22f, 14f);
        pbRt.offsetMax = new Vector2(-22f, 404f);
        hud.panelsContainerRect = pbRt;

        hud.teamPanels = new InteractiveBoardTeamPanel[3];
        for (int i = 0; i < 3; i++)
        {
            hud.teamPanels[i] = BuildSingleTeamPanel(
                $"TeamPanel_{i}", panelsBox.transform, sprCard, sprPill, sprTrack, sprFill, sprCircle, uiFont, goldText, warmWhite, mutedLight);
        }

        racingRoot.SetActive(false);
        hud.racingBoardRoot = racingRoot;

        // ── D. FORMAT 2 TEAM WINNER SPOTLIGHT RIBBON (Bottom 136px -> Upper 86% Champion Celebration!) ──
        var winRibbon = CreatePanel("TeamWinnerRibbon", safeGo.transform, sprCard, Color.white);
        var wrRt = winRibbon.GetComponent<RectTransform>();
        wrRt.anchorMin = new Vector2(0.5f, 0f);
        wrRt.anchorMax = new Vector2(0.5f, 0f);
        wrRt.pivot     = new Vector2(0.5f, 0f);
        wrRt.anchoredPosition = new Vector2(0f, 18f);
        wrRt.sizeDelta = new Vector2(1220f, 136f);

        var crestGo = CreateUI("WinnerTeamCrest", winRibbon.transform);
        var crestRt = crestGo.GetComponent<RectTransform>();
        crestRt.anchorMin = new Vector2(0f, 0.5f);
        crestRt.anchorMax = new Vector2(0f, 0.5f);
        crestRt.anchoredPosition = new Vector2(54f, 0f);
        crestRt.sizeDelta = new Vector2(56f, 56f);
        hud.teamWinnerCrestImage = crestGo.AddComponent<Image>();
        hud.teamWinnerCrestImage.sprite = sprCircle;
        hud.teamWinnerCrestImage.color = crimsonAcc;

        CreateText("TeamWinEyebrow", winRibbon.transform, uiFont, "★  АТ ЧАБЫШ — CHAMPION TEAM!  ★",
            19, FontStyle.Bold, goldText, TextAnchor.UpperLeft,
            new Vector2(0f, 0.64f), new Vector2(0.60f, 1f), new Vector2(102f, 0f), new Vector2(0f, -14f), wrap: false);
        hud.teamWinnerTitleText = CreateText("TeamWinTitle", winRibbon.transform, uiFont, "AK BARS (HORSE 04)",
            36, FontStyle.Bold, warmWhite, TextAnchor.MiddleLeft,
            new Vector2(0f, 0.28f), new Vector2(0.60f, 0.72f), new Vector2(102f, 0f), Vector2.zero, wrap: false);
        hud.teamWinnerDetailText = CreateText("TeamWinDetail", winRibbon.transform, uiFont, "CHAMPION TEAM · 120.0s · 400 PTS",
            19, FontStyle.Normal, mutedLight, TextAnchor.LowerLeft,
            new Vector2(0f, 0f), new Vector2(0.60f, 0.34f), new Vector2(102f, 14f), Vector2.zero, wrap: false);

        hud.teamWinnerStandingsButton = CreateButton("Btn_TeamStandings", winRibbon.transform, sprPill, uiFont, "STANDINGS", 22, goldText, out _);
        var wsRt = hud.teamWinnerStandingsButton.GetComponent<RectTransform>();
        wsRt.anchorMin = new Vector2(1f, 0.5f);
        wsRt.anchorMax = new Vector2(1f, 0.5f);
        wsRt.pivot     = new Vector2(1f, 0.5f);
        wsRt.anchoredPosition = new Vector2(-264f, 0f);
        wsRt.sizeDelta = new Vector2(218f, 76f);

        hud.teamWinnerPlayAgainButton = CreateButton("Btn_TeamWinPlayAgain", winRibbon.transform, sprCta, uiFont, "PLAY AGAIN", 24, warmWhite, out _);
        var wpRt = hud.teamWinnerPlayAgainButton.GetComponent<RectTransform>();
        wpRt.anchorMin = new Vector2(1f, 0.5f);
        wpRt.anchorMax = new Vector2(1f, 0.5f);
        wpRt.pivot     = new Vector2(1f, 0.5f);
        wpRt.anchoredPosition = new Vector2(-24f, 0f);
        wpRt.sizeDelta = new Vector2(224f, 76f);

        winRibbon.SetActive(false);
        hud.teamWinnerRibbonRoot = winRibbon;

        // ── E. FORMAT 2 FINAL TEAM STANDINGS CARD ──
        var standingsCard = CreatePanel("TeamFinalStandingsCard", safeGo.transform, sprCard, Color.white);
        var fsRt = standingsCard.GetComponent<RectTransform>();
        fsRt.anchorMin = new Vector2(0.5f, 0.50f);
        fsRt.anchorMax = new Vector2(0.5f, 0.50f);
        fsRt.sizeDelta = new Vector2(1080f, 430f);

        CreateSolidBar("StandingsCrimson", standingsCard.transform, crimsonAcc, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(6f, -9f), new Vector2(-6f, -4f));

        hud.teamFinalHeaderText = CreateText("TeamFinalHeader", standingsCard.transform, uiFont,
            "★  FINAL TEAM STANDINGS  ★", 32, FontStyle.Bold, goldText, TextAnchor.UpperCenter,
            new Vector2(0f, 0.78f), new Vector2(1f, 1f), new Vector2(24f, 0f), new Vector2(-24f, -24f), wrap: false);

        hud.teamFinalRowsText = CreateText("TeamFinalRows", standingsCard.transform, uiFont,
            "#1 Ak Bars", 27, FontStyle.Normal, warmWhite, TextAnchor.MiddleLeft,
            new Vector2(0f, 0.28f), new Vector2(1f, 0.78f), new Vector2(56f, 8f), new Vector2(-48f, -8f), wrap: true);
        hud.teamFinalRowsText.supportRichText = true;
        hud.teamFinalRowsText.lineSpacing = 1.65f;

        hud.teamFinalPlayAgainButton = CreateButton("Btn_TeamFinalPlayAgain", standingsCard.transform, sprCta, uiFont, "PLAY AGAIN", 26, warmWhite, out _);
        var paRt = hud.teamFinalPlayAgainButton.GetComponent<RectTransform>();
        paRt.anchorMin = new Vector2(0.5f, 0f);
        paRt.anchorMax = new Vector2(0.5f, 0f);
        paRt.pivot     = new Vector2(1f, 0f);
        paRt.anchoredPosition = new Vector2(-16f, 26f);
        paRt.sizeDelta = new Vector2(310f, 78f);

        hud.teamFinalChangeModeButton = CreateButton("Btn_TeamFinalChangeMode", standingsCard.transform, sprPill, uiFont, "CHANGE MODE", 23, goldText, out _);
        var cmRt = hud.teamFinalChangeModeButton.GetComponent<RectTransform>();
        cmRt.anchorMin = new Vector2(0.5f, 0f);
        cmRt.anchorMax = new Vector2(0.5f, 0f);
        cmRt.pivot     = new Vector2(0f, 0f);
        cmRt.anchoredPosition = new Vector2(16f, 26f);
        cmRt.sizeDelta = new Vector2(310f, 78f);

        standingsCard.SetActive(false);
        hud.teamFinalStandingsRoot = standingsCard;

        return hud;
    }

    private static InteractiveBoardTeamPanel BuildSingleTeamPanel(
        string name,
        Transform parent,
        Sprite sprCard,
        Sprite sprPill,
        Sprite sprTrack,
        Sprite sprFill,
        Sprite sprCircle,
        Font font,
        Color goldText,
        Color warmWhite,
        Color mutedLight)
    {
        var panelGo = CreatePanel(name, parent, sprCard, new Color(0.95f, 0.96f, 1f, 0.95f));
        var cg = panelGo.AddComponent<CanvasGroup>();
        var panel = panelGo.AddComponent<InteractiveBoardTeamPanel>();
        panel.canvasGroup = cg;
        panel.panelRect = panelGo.GetComponent<RectTransform>();

        // 1. Top Team Color Accent Strip + Subtle Gold Hairline
        panel.teamAccentStripImage = CreateSolidBar("TeamAccentStrip", panelGo.transform, new Color(0.83f, 0.18f, 0.18f, 1f),
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(6f, -10f), new Vector2(-6f, -3f));
        CreateSolidBar("GoldHairline", panelGo.transform, new Color(0.96f, 0.80f, 0.30f, 0.65f),
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(6f, -12f), new Vector2(-6f, -10f));

        // 2. Team Header Bar (top 14..68px)
        var crestGo = CreateUI("TeamCrest", panelGo.transform);
        var crestRt = crestGo.GetComponent<RectTransform>();
        crestRt.anchorMin = new Vector2(0f, 1f);
        crestRt.anchorMax = new Vector2(0f, 1f);
        crestRt.pivot     = new Vector2(0f, 1f);
        crestRt.anchoredPosition = new Vector2(16f, -18f);
        crestRt.sizeDelta = new Vector2(44f, 44f);
        panel.teamColorCrestImage = crestGo.AddComponent<Image>();
        panel.teamColorCrestImage.sprite = sprCircle;

        var swatchGo = CreateUI("HorseSwatch", crestGo.transform);
        var swRt = swatchGo.GetComponent<RectTransform>();
        swRt.anchorMin = new Vector2(1f, 0f);
        swRt.anchorMax = new Vector2(1f, 0f);
        swRt.pivot     = new Vector2(1f, 0f);
        swRt.anchoredPosition = new Vector2(4f, -2f);
        swRt.sizeDelta = new Vector2(20f, 20f);
        panel.horseCoatSwatchImage = swatchGo.AddComponent<Image>();
        panel.horseCoatSwatchImage.sprite = sprCircle;

        panel.teamNameText = CreateText("TeamName", panelGo.transform, font, "AK BARS", 26, FontStyle.Bold, warmWhite, TextAnchor.UpperLeft,
            new Vector2(0f, 1f), new Vector2(0.62f, 1f), new Vector2(70f, -46f), new Vector2(0f, -16f), wrap: false);
        panel.horseIdentityText = CreateText("HorseIdentity", panelGo.transform, font, "#1/2 · HORSE 04 · 0%", 15, FontStyle.Bold, goldText, TextAnchor.LowerLeft,
            new Vector2(0f, 1f), new Vector2(0.64f, 1f), new Vector2(70f, -66f), new Vector2(0f, -42f), wrap: false);

        // Score Pill (top-right)
        var scorePill = CreatePanel("ScorePill", panelGo.transform, sprPill, new Color(0.10f, 0.14f, 0.22f, 0.94f));
        var scPillRt = scorePill.GetComponent<RectTransform>();
        scPillRt.anchorMin = new Vector2(1f, 1f);
        scPillRt.anchorMax = new Vector2(1f, 1f);
        scPillRt.pivot     = new Vector2(1f, 1f);
        scPillRt.anchoredPosition = new Vector2(-126f, -20f);
        scPillRt.sizeDelta = new Vector2(142f, 38f);
        panel.scoreBadgeText = CreateText("ScoreText", scorePill.transform, font, "0 PTS · 0✓", 15, FontStyle.Bold, goldText, TextAnchor.MiddleCenter,
            Vector2.zero, Vector2.one, new Vector2(6f, 2f), new Vector2(-6f, -2f), wrap: false);

        // Speed State Pill (far top-right — solid tintable fill so BOOST green / SLOW red pop clearly!)
        var spdPill = CreatePanel("SpeedBadge", panelGo.transform, null, new Color(0.16f, 0.22f, 0.34f, 0.94f));
        var spdRt = spdPill.GetComponent<RectTransform>();
        spdRt.anchorMin = new Vector2(1f, 1f);
        spdRt.anchorMax = new Vector2(1f, 1f);
        spdRt.pivot     = new Vector2(1f, 1f);
        spdRt.anchoredPosition = new Vector2(-16f, -20f);
        spdRt.sizeDelta = new Vector2(104f, 38f);
        panel.speedStateBg = spdPill.GetComponent<Image>();
        panel.speedStateText = CreateText("SpeedText", spdPill.transform, font, "GALLOP", 14, FontStyle.Bold, warmWhite, TextAnchor.MiddleCenter,
            Vector2.zero, Vector2.one, new Vector2(4f, 2f), new Vector2(-4f, -2f), wrap: false);

        // 3. Mini Horse Progress Bar (left) + Countdown Timer Bar (right) (top 70..94px)
        var hpTrack = CreatePanel("HorseMiniTrack", panelGo.transform, sprTrack, new Color(0.16f, 0.20f, 0.28f, 0.90f));
        var hptRt = hpTrack.GetComponent<RectTransform>();
        hptRt.anchorMin = new Vector2(0f, 1f);
        hptRt.anchorMax = new Vector2(0.52f, 1f);
        hptRt.offsetMin = new Vector2(16f, -86f);
        hptRt.offsetMax = new Vector2(-8f, -74f);
        var hpFillGo = CreateUI("HorseMiniFill", hpTrack.transform);
        StretchFull(hpFillGo.GetComponent<RectTransform>(), 2f, 2f, 2f, 2f);
        panel.horseMiniProgressFill = hpFillGo.AddComponent<Image>();
        panel.horseMiniProgressFill.sprite = sprFill;
        panel.horseMiniProgressFill.type = Image.Type.Filled;
        panel.horseMiniProgressFill.fillMethod = Image.FillMethod.Horizontal;
        panel.horseMiniProgressFill.fillAmount = 0f;

        var tmTrack = CreatePanel("TimerTrack", panelGo.transform, sprTrack, new Color(0.16f, 0.20f, 0.28f, 0.90f));
        var tmtRt = tmTrack.GetComponent<RectTransform>();
        tmtRt.anchorMin = new Vector2(0.54f, 1f);
        tmtRt.anchorMax = new Vector2(1f, 1f);
        tmtRt.offsetMin = new Vector2(0f, -86f);
        tmtRt.offsetMax = new Vector2(-68f, -74f);
        var tmFillGo = CreateUI("TimerFill", tmTrack.transform);
        StretchFull(tmFillGo.GetComponent<RectTransform>(), 2f, 2f, 2f, 2f);
        panel.timerFillImage = tmFillGo.AddComponent<Image>();
        panel.timerFillImage.sprite = sprFill;
        panel.timerFillImage.type = Image.Type.Filled;
        panel.timerFillImage.fillMethod = Image.FillMethod.Horizontal;
        panel.timerFillImage.fillAmount = 1f;

        panel.timerSecondsText = CreateText("TimerSeconds", panelGo.transform, font, "22s", 17, FontStyle.Bold, goldText, TextAnchor.MiddleRight,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-64f, -92f), new Vector2(-16f, -68f), wrap: false);

        // 4. Question Text Box (top 94..184px)
        var qBox = CreatePanel("QuestionBox", panelGo.transform, sprPill, new Color(0.05f, 0.08f, 0.13f, 0.86f));
        var qbRt = qBox.GetComponent<RectTransform>();
        qbRt.anchorMin = new Vector2(0f, 1f);
        qbRt.anchorMax = new Vector2(1f, 1f);
        qbRt.offsetMin = new Vector2(14f, -184f);
        qbRt.offsetMax = new Vector2(-14f, -94f);

        panel.metaEyebrowText = CreateText("MetaEyebrow", qBox.transform, font, "R1 · GEOGRAPHY · EASY · +100 PTS",
            13, FontStyle.Bold, goldText, TextAnchor.UpperLeft,
            new Vector2(0f, 0.72f), new Vector2(1f, 1f), new Vector2(14f, 0f), new Vector2(-14f, -6f), wrap: false);

        panel.questionText = CreateText("QuestionText", qBox.transform, font, "Question text appears here...",
            22, FontStyle.Bold, warmWhite, TextAnchor.MiddleLeft,
            new Vector2(0f, 0f), new Vector2(1f, 0.78f), new Vector2(14f, 4f), new Vector2(-14f, -2f), wrap: true);
        panel.questionText.resizeTextForBestFit = true;
        panel.questionText.resizeTextMinSize = 15;
        panel.questionText.resizeTextMaxSize = 24;

        // 5. Touchscreen Answer Buttons Container (top 190..338px -> height 148px)
        var optsGo = CreateUI("OptionsContainer", panelGo.transform);
        var optsRt = optsGo.GetComponent<RectTransform>();
        optsRt.anchorMin = new Vector2(0f, 0f);
        optsRt.anchorMax = new Vector2(1f, 1f);
        optsRt.offsetMin = new Vector2(14f, 52f);
        optsRt.offsetMax = new Vector2(-14f, -190f);
        panel.optionsContainer = optsRt;

        panel.optionButtons = new Button[4];
        panel.optionBackgrounds = new Image[4];
        panel.optionLabels = new Text[4];

        for (int i = 0; i < 4; i++)
        {
            // Clean white-tintable surface so emerald correct / crimson incorrect states are unmistakable from classroom distance!
            var btn = CreateButton($"Btn_Option_{i}", optsGo.transform, null, font, $"Option {i + 1}", 20, warmWhite, out Text lbl);
            lbl.alignment = TextAnchor.MiddleLeft;
            var lblRt = lbl.GetComponent<RectTransform>();
            lblRt.offsetMin = new Vector2(16f, 4f);
            lblRt.offsetMax = new Vector2(-12f, -4f);
            lbl.horizontalOverflow = HorizontalWrapMode.Wrap;
            lbl.verticalOverflow = VerticalWrapMode.Truncate;
            lbl.resizeTextForBestFit = true;
            lbl.resizeTextMinSize = 14;
            lbl.resizeTextMaxSize = 21;

            panel.optionButtons[i] = btn;
            panel.optionBackgrounds[i] = btn.GetComponent<Image>();
            panel.optionBackgrounds[i].color = new Color(0.11f, 0.15f, 0.23f, 0.94f);
            panel.optionLabels[i] = lbl;
        }

        // 6. Feedback Banner (bottom 10..44px — vivid semantic green/red/amber fill)
        var fbGo = CreatePanel("FeedbackBanner", panelGo.transform, null, new Color(0.13f, 0.17f, 0.25f, 0.94f));
        var fbRt = fbGo.GetComponent<RectTransform>();
        fbRt.anchorMin = new Vector2(0f, 0f);
        fbRt.anchorMax = new Vector2(1f, 0f);
        fbRt.offsetMin = new Vector2(14f, 10f);
        fbRt.offsetMax = new Vector2(-14f, 44f);
        panel.feedbackBannerBg = fbGo.GetComponent<Image>();
        panel.feedbackBannerText = CreateText("FeedbackText", fbGo.transform, font, "TAP AN ANSWER TO BOOST YOUR HORSE",
            15, FontStyle.Bold, warmWhite, TextAnchor.MiddleCenter,
            Vector2.zero, Vector2.one, new Vector2(16f, 2f), new Vector2(-16f, -2f), wrap: false);
        panel.feedbackBannerText.resizeTextForBestFit = true;
        panel.feedbackBannerText.resizeTextMinSize = 11;
        panel.feedbackBannerText.resizeTextMaxSize = 16;

        return panel;
    }

    // ═══════════════════════════════════════════════════════════════════════
    // 3. LIVE PLAY MODE VERIFICATION & SCREENSHOT CAPTURE
    // ═══════════════════════════════════════════════════════════════════════
    private static void AttachLoop()
    {
        if (_hooked) return;
        _hooked = true;
        EditorApplication.update += OnEditorUpdate;
        Application.logMessageReceived += OnLogMessage;
    }

    private static void DetachLoop()
    {
        if (!_hooked) return;
        _hooked = false;
        EditorApplication.update -= OnEditorUpdate;
        Application.logMessageReceived -= OnLogMessage;
    }

    private static void OnLogMessage(string condition, string stackTrace, LogType type)
    {
        if (type == LogType.Exception) _runtimeExceptions++;
        else if (type == LogType.Error && !condition.StartsWith("[Phase22")) _runtimeErrors++;
    }

    private static void BeginVerifyRun()
    {
        _checks.Clear();
        _runtimeErrors = 0;
        _runtimeExceptions = 0;
        _twoTeamR0Ids = "";
        _threeTeamR0Ids = "";

        _race         = UnityEngine.Object.FindAnyObjectByType<TenHorseRaceManager>();
        _flow         = UnityEngine.Object.FindAnyObjectByType<RaceFlowController>();
        _participants = UnityEngine.Object.FindAnyObjectByType<RaceParticipantManager>();
        _modeCtrl     = UnityEngine.Object.FindAnyObjectByType<RaceGameModeController>();
        _roundMgr     = UnityEngine.Object.FindAnyObjectByType<QuestionRoundManager>();
        _bridge       = UnityEngine.Object.FindAnyObjectByType<QuestionRaceBridge>();
        _session      = UnityEngine.Object.FindAnyObjectByType<InteractiveBoardSessionController>();
        _boardHud     = UnityEngine.Object.FindAnyObjectByType<InteractiveBoardHUD>();
        _mobileHud    = UnityEngine.Object.FindAnyObjectByType<KyrgyzMobileRaceHUD>();
        _director     = UnityEngine.Object.FindAnyObjectByType<RaceCinematicDirector>();
        _raceCam      = UnityEngine.Object.FindAnyObjectByType<TenHorseRaceCamera>();
        _audio        = UnityEngine.Object.FindAnyObjectByType<KyrgyzRaceAudioManager>();
        _hoofMixer    = UnityEngine.Object.FindAnyObjectByType<HorseHoofAudioMixer>();

        AdvanceTo(Stage.Warmup);
    }

    private static void AdvanceTo(Stage next)
    {
        _stage = next;
        _stageStart = EditorApplication.timeSinceStartup;
    }

    private static void Record(string name, bool passed, string detail)
    {
        _checks.Add((name, passed, detail));
        Debug.Log($"[Phase22 {(passed ? "PASS" : "FAIL")}] {name}: {detail}");
    }

    private static void OnEditorUpdate()
    {
        if (!EditorApplication.isPlaying)
        {
            if (_stage != Stage.Idle && _stage != Stage.CompleteAndExit)
            {
                SessionState.SetBool(SessionKey, false);
                DetachLoop();
                _stage = Stage.Idle;
            }
            return;
        }

        if (_stage == Stage.Idle)
        {
            BeginVerifyRun();
            return;
        }

        double elapsed = EditorApplication.timeSinceStartup - _stageStart;

        switch (_stage)
        {
            case Stage.Warmup:
                if (elapsed < 0.45) return;
                AdvanceTo(Stage.VerifyPreservedAndFormat1Ready);
                break;

            case Stage.VerifyPreservedAndFormat1Ready:
            {
                bool p21Units = SessionState.GetBool("Phase22_P21UnitOk", true);
                Record("C01_Phase21UnitTestsRegressionFree", p21Units, $"phase21UnitsPassed={p21Units}");

                bool refsOk = _race != null && _flow != null && _modeCtrl != null && _roundMgr != null
                              && _bridge != null && _session != null && _boardHud != null && _mobileHud != null;
                bool preserved = refsOk
                                 && _race.AllHorseMovers.Count == 10
                                 && _race.horseMovers.Count == 10
                                 && Mathf.Abs(_race.PhysicalTrackLength - 2000f) < 1f
                                 && _audio != null && _hoofMixer != null
                                 && GraphicsSettings.currentRenderPipeline != null
                                 && !PlayerSettings.allowedAutorotateToPortrait
                                 && PlayerSettings.allowedAutorotateToLandscapeLeft;
                Record("C02_ExistingRaceAudioGraphicsLandscapePreserved", preserved,
                    $"horses={_race?.AllHorseMovers.Count}/10, track={_race?.PhysicalTrackLength:F0}m, audio={_audio != null}, urp={GraphicsSettings.currentRenderPipeline != null}");

                bool f1Clean = _modeCtrl.ActiveMode == RaceGameMode.MobileIndividualRace
                               && !_modeCtrl.ShowQuestionsOnMainDisplay
                               && _boardHud.format1SwitchPillRoot.activeSelf
                               && !_boardHud.teacherSetupRoot.activeSelf
                               && !_boardHud.racingBoardRoot.activeSelf;
                Record("C03_Format1DefaultReadyStateClean", f1Clean,
                    $"mode={_modeCtrl.ActiveMode}, switchPill={_boardHud.format1SwitchPillRoot.activeSelf}, racingDock={_boardHud.racingBoardRoot.activeSelf}");

                // Crisp countdown & fast inter-round beat for verification
                _flow.countdownSeconds = 1;
                _flow.secondsPerCountdownStep = 0.25f;
                _session.firstRoundLaunchDelaySeconds = 0.30f;
                _session.interRoundFeedbackDelaySeconds = 0.45f;

                AdvanceTo(Stage.SwitchToTwoTeamsSetup);
                break;
            }

            case Stage.SwitchToTwoTeamsSetup:
            {
                // Click the Format 1 -> Interactive Board switch button via UI Button.onClick!
                _boardHud.switchToTeamBoardButton.onClick.Invoke();
                _boardHud.twoTeamsButton.onClick.Invoke();
                if (_raceCam != null) _raceCam.SnapToGroup();
                AdvanceTo(Stage.CaptureSetup2Teams);
                break;
            }

            case Stage.CaptureSetup2Teams:
            {
                if (elapsed < 0.35) return;

                bool setupOk = _modeCtrl.ActiveMode == RaceGameMode.InteractiveBoardTeamRace
                               && _modeCtrl.ActiveConfig.teamCount == 2
                               && _race.horseMovers.Count == 2
                               && _race.AllHorseMovers.Count == 10
                               && _boardHud.teacherSetupRoot.activeSelf
                               && !_mobileHud.readyStartRoot.activeSelf;
                Record("C04_TwoTeamTeacherSetupAndHorseMapping", setupOk,
                    $"activeHorses={_race.horseMovers.Count}, preserved={_race.AllHorseMovers.Count}, teacherSetup={_boardHud.teacherSetupRoot.activeSelf}, H=[{_race.horseMovers[0].HorseNumber},{_race.horseMovers[1].HorseNumber}]");

                ScreenCapture.CaptureScreenshot($"{ArtifactDir}/phase22_01_teacher_setup_2teams.png");
                AdvanceTo(Stage.WaitSetup2Shot);
                break;
            }

            case Stage.WaitSetup2Shot:
                if (elapsed < 0.30) return;
                AdvanceTo(Stage.StartTwoTeamRace);
                break;

            case Stage.StartTwoTeamRace:
            {
                // Trigger Start Game through the actual Teacher UI Start button!
                _boardHud.startTeamRaceButton.onClick.Invoke();
                bool started = _flow.CurrentState == RaceFlowState.Countdown
                               && !_boardHud.teacherSetupRoot.activeSelf;
                Record("C05_TeacherStartGameHidesSetupAndStartsCountdown", started,
                    $"flowState={_flow.CurrentState}, setupVisible={_boardHud.teacherSetupRoot.activeSelf}");
                AdvanceTo(Stage.WaitTwoTeamRacingAndRound0);
                break;
            }

            case Stage.WaitTwoTeamRacingAndRound0:
            {
                if (_flow.CurrentState != RaceFlowState.Racing || _roundMgr.CurrentState != QuestionRoundState.Active)
                {
                    if (elapsed > 5.0)
                    {
                        Record("C06_TwoTeamActiveRoundAndDistinctBalanced", false, $"Timed out waiting for 2-team Round 0 (flow={_flow.CurrentState}, round={_roundMgr.CurrentState})");
                        AdvanceTo(Stage.CompleteAndExit);
                    }
                    return;
                }
                AdvanceTo(Stage.TwoTeamAnswerInteractionAndCapture);
                break;
            }

            case Stage.TwoTeamAnswerInteractionAndCapture:
            {
                if (elapsed < 1.25) return;

                var p0 = _boardHud.teamPanels[0];
                var p1 = _boardHud.teamPanels[1];
                var p2 = _boardHud.teamPanels[2];
                var q0 = _roundMgr.GetAssignedQuestion("TEAM-01");
                var q1 = _roundMgr.GetAssignedQuestion("TEAM-02");

                bool distinct = q0 != null && q1 != null && q0.questionId != q1.questionId;
                bool balanced = distinct && BalancedTeamQuestionDistributor.AreQuestionsBalanced(
                    new List<QuestionData> { q0, q1 }, 2.0f, requireSameTopic: true);
                bool panelsLayoutOk = _boardHud.racingBoardRoot.activeSelf
                                      && p0.gameObject.activeSelf && p1.gameObject.activeSelf && !p2.gameObject.activeSelf
                                      && !RectsOverlap(p0.panelRect, p1.panelRect);
                _twoTeamR0Ids = $"{q0?.questionId},{q1?.questionId}";

                Record("C06_TwoTeamActiveRoundAndDistinctBalanced",
                    distinct && balanced && panelsLayoutOk,
                    $"Q=[{_twoTeamR0Ids}], balanced={balanced}, panels=2(noOverlap={panelsLayoutOk})");

                // Team 1 clicks its CORRECT UI button -> locks Team 1 ONLY; Team 2 stays interactive!
                p0.optionButtons[q0.correctOptionIndex].onClick.Invoke();
                // Attempt duplicate submission for Team 1 via session controller -> must be rejected!
                var dupRes = _session.SubmitTeamAnswer("TEAM-01", (q0.correctOptionIndex + 1) % q0.options.Count);

                var hT1 = _race.GetHorseByNumber(4);
                var hT2 = _race.GetHorseByNumber(7);
                bool team1Locked = !p0.optionButtons[0].interactable;
                bool team2StillOpen = p1.optionButtons[0].interactable;
                bool indepOk = team1Locked && team2StillOpen
                               && !dupRes.accepted && dupRes.rejectionReason == AnswerRejectionReason.DuplicateAnswer
                               && hT1.speedState == HorseSpeedState.Boost
                               && hT2.speedState == HorseSpeedState.Normal
                               && _roundMgr.CurrentState == QuestionRoundState.Active;

                Record("C07_TwoTeamIndependentAnswerLockBoostAndDupGuard", indepOk,
                    $"T1Locked={team1Locked}, T2Open={team2StillOpen}, dup={dupRes.rejectionReason}, H4={hT1.speedState}, H7={hT2.speedState}");

                // Capture 2-Team live racing screenshot showing Team 1 green CORRECT + WAITING and Team 2 active!
                ScreenCapture.CaptureScreenshot($"{ArtifactDir}/phase22_02_active_2teams_race.png");
                AdvanceTo(Stage.WaitTwoTeamActiveShot);
                break;
            }

            case Stage.WaitTwoTeamActiveShot:
                if (elapsed < 0.30) return;
                AdvanceTo(Stage.TwoTeamFinishRoundAndProgress);
                break;

            case Stage.TwoTeamFinishRoundAndProgress:
            {
                // Team 2 clicks an INCORRECT button -> Horse 7 slows, Round 0 ends -> auto-advances to Round 1!
                var q1 = _roundMgr.GetAssignedQuestion("TEAM-02");
                if (q1 != null && !_roundMgr.HasActorAnswered("TEAM-02"))
                {
                    int wrongIdx = (q1.correctOptionIndex + 1) % q1.options.Count;
                    _boardHud.teamPanels[1].optionButtons[wrongIdx].onClick.Invoke();
                }

                // Wait for inter-round delay to auto-start Round 1
                if (_roundMgr.CurrentRoundIndex < 1 || _roundMgr.CurrentState != QuestionRoundState.Active)
                {
                    if (elapsed > 3.5)
                    {
                        Record("C08_TwoTeamIncorrectPenaltyAndAutoProgression", false,
                            $"Failed to advance to R1 (round={_roundMgr.CurrentRoundIndex}, state={_roundMgr.CurrentState})");
                        AdvanceTo(Stage.ResetAndSwitchToThreeTeams);
                    }
                    return;
                }

                var hT2 = _race.GetHorseByNumber(7);
                var r1q0 = _roundMgr.GetAssignedQuestion("TEAM-01");
                var r1q1 = _roundMgr.GetAssignedQuestion("TEAM-02");
                bool progressed = r1q0 != null && r1q1 != null
                                  && !_twoTeamR0Ids.Contains(r1q0.questionId)
                                  && !_twoTeamR0Ids.Contains(r1q1.questionId)
                                  && hT2.speedState == HorseSpeedState.Slow;

                Record("C08_TwoTeamIncorrectPenaltyAndAutoProgression", progressed,
                    $"R1=[{r1q0?.questionId},{r1q1?.questionId}], H7={hT2.speedState}, T1Pts={_modeCtrl.GetTeamById("TEAM-01").totalPoints}");

                AdvanceTo(Stage.ResetAndSwitchToThreeTeams);
                break;
            }

            case Stage.ResetAndSwitchToThreeTeams:
            {
                _session.ResetToTeacherSetup();
                _boardHud.threeTeamsButton.onClick.Invoke();
                if (_raceCam != null) _raceCam.SnapToGroup();

                bool ok3 = _flow.CurrentState == RaceFlowState.Ready
                           && _modeCtrl.ActiveConfig.teamCount == 3
                           && _race.horseMovers.Count == 3
                           && _race.AllHorseMovers.Count == 10;
                Record("C09_ResetAndSwitchToThreeTeamMode", ok3,
                    $"state={_flow.CurrentState}, activeHorses={_race.horseMovers.Count}, preserved={_race.AllHorseMovers.Count}");

                AdvanceTo(Stage.StartThreeTeamRace);
                break;
            }

            case Stage.StartThreeTeamRace:
                _boardHud.startTeamRaceButton.onClick.Invoke();
                AdvanceTo(Stage.WaitThreeTeamRacingAndRound0);
                break;

            case Stage.WaitThreeTeamRacingAndRound0:
                if (_flow.CurrentState != RaceFlowState.Racing || _roundMgr.CurrentState != QuestionRoundState.Active)
                {
                    if (elapsed > 5.0)
                    {
                        Record("C10_ThreeTeamDistinctBalancedNonOverlappingPanels", false, $"Timed out waiting for 3-team Round 0");
                        AdvanceTo(Stage.CompleteAndExit);
                    }
                    return;
                }
                AdvanceTo(Stage.ThreeTeamAnswerTimeoutAndCapture);
                break;

            case Stage.ThreeTeamAnswerTimeoutAndCapture:
            {
                if (elapsed < 1.25) return;

                var p0 = _boardHud.teamPanels[0];
                var p1 = _boardHud.teamPanels[1];
                var p2 = _boardHud.teamPanels[2];
                var q0 = _roundMgr.GetAssignedQuestion("TEAM-01");
                var q1 = _roundMgr.GetAssignedQuestion("TEAM-02");
                var q2 = _roundMgr.GetAssignedQuestion("TEAM-03");

                bool distinct3 = q0 != null && q1 != null && q2 != null
                                 && q0.questionId != q1.questionId
                                 && q1.questionId != q2.questionId
                                 && q0.questionId != q2.questionId;
                bool balanced3 = distinct3 && BalancedTeamQuestionDistributor.AreQuestionsBalanced(
                    new List<QuestionData> { q0, q1, q2 }, 2.0f, requireSameTopic: true);
                bool noOverlap3 = p0.gameObject.activeSelf && p1.gameObject.activeSelf && p2.gameObject.activeSelf
                                  && !RectsOverlap(p0.panelRect, p1.panelRect)
                                  && !RectsOverlap(p1.panelRect, p2.panelRect)
                                  && !RectsOverlap(p0.panelRect, p2.panelRect);
                _threeTeamR0Ids = $"{q0?.questionId},{q1?.questionId},{q2?.questionId}";

                Record("C10_ThreeTeamDistinctBalancedNonOverlappingPanels",
                    distinct3 && balanced3 && noOverlap3,
                    $"Q=[{_threeTeamR0Ids}], balanced={balanced3}, noOverlap={noOverlap3}");

                // Team 1 answers CORRECT (Horse 3 Boost), Team 2 answers INCORRECT (Horse 5 Slow), Team 3 left pending for screenshot & timeout test!
                p0.optionButtons[q0.correctOptionIndex].onClick.Invoke();
                p1.optionButtons[(q1.correctOptionIndex + 1) % q1.options.Count].onClick.Invoke();

                // Capture live 3-Team racing screenshot (Team 1 Correct, Team 2 Incorrect, Team 3 Active!)
                ScreenCapture.CaptureScreenshot($"{ArtifactDir}/phase22_03_active_3teams_race.png");
                AdvanceTo(Stage.WaitThreeTeamActiveShot);
                break;
            }

            case Stage.WaitThreeTeamActiveShot:
            {
                if (elapsed < 0.30) return;

                // Now trigger deterministic timeout for Team 3
                _roundMgr.TickTimer(_roundMgr.RoundTimeLimitSeconds + 0.5f);
                var h3 = _race.GetHorseByNumber(3);
                var h5 = _race.GetHorseByNumber(5);
                var h8 = _race.GetHorseByNumber(8);
                var t3 = _modeCtrl.GetTeamById("TEAM-03");

                bool timeout3Ok = _roundMgr.GetActorStatus("TEAM-03") == ActorAnswerStatus.TimedOut
                                  && t3 != null && t3.timeoutCount == 1
                                  && h3.speedState == HorseSpeedState.Boost
                                  && h5.speedState == HorseSpeedState.Slow
                                  && h8.speedState == HorseSpeedState.Slow;

                Record("C11_ThreeTeamMixedCorrectIncorrectAndTimeout", timeout3Ok,
                    $"H3={h3.speedState}, H5={h5.speedState}, H8={h8.speedState}, T3Timeout={t3?.timeoutCount}");

                // Advance all 3 team horses near the finish line (Team 1 leads so Ak Bars wins cleanly!)
                _race.GetHorseByNumber(3).distanceTraveled = _race.finishDistance - 3.0f;
                _race.GetHorseByNumber(5).distanceTraveled = _race.finishDistance - 10.0f;
                _race.GetHorseByNumber(8).distanceTraveled = _race.finishDistance - 16.0f;

                AdvanceTo(Stage.ThreeTeamRaceToFinish);
                break;
            }

            case Stage.ThreeTeamRaceToFinish:
            {
                if (_flow.CurrentState != RaceFlowState.Finished)
                {
                    if (elapsed > 6.0)
                    {
                        Record("C12_ThreeTeamRaceFinishAndWinnerStandings", false,
                            $"Timed out waiting for finish (state={_flow.CurrentState}, fin={_race.finishedCount}/{_race.horseMovers.Count})");
                        AdvanceTo(Stage.RestoreFormat1AndRaceVerify);
                    }
                    return;
                }

                // Skip spotlight smoothly to verify Final Team Standings card
                if (_director != null) _director.SkipToFinalRankings();
                AdvanceTo(Stage.CaptureThreeTeamFinalStandings);
                break;
            }

            case Stage.CaptureThreeTeamFinalStandings:
            {
                if (elapsed < 0.30) return;

                bool finOk = _race.finishedCount == 3
                             && _race.finishOrder.Count == 3
                             && _race.finishOrder[0].horseNumber == 3
                             && _boardHud.teamFinalStandingsRoot.activeSelf
                             && !_boardHud.racingBoardRoot.activeSelf
                             && _boardHud.teamFinalRowsText.text.Contains("Ak Bars");
                Record("C12_ThreeTeamRaceFinishAndWinnerStandings", finOk,
                    $"winner=H{_race.finishOrder[0].horseNumber}, standingsVisible={_boardHud.teamFinalStandingsRoot.activeSelf}, rowsContainAkBars={_boardHud.teamFinalRowsText.text.Contains("Ak Bars")}");

                ScreenCapture.CaptureScreenshot($"{ArtifactDir}/phase22_04_team_final_standings.png");
                AdvanceTo(Stage.WaitStandingsShot);
                break;
            }

            case Stage.WaitStandingsShot:
                if (elapsed < 0.30) return;
                AdvanceTo(Stage.RestoreFormat1AndRaceVerify);
                break;

            case Stage.RestoreFormat1AndRaceVerify:
            {
                // Click CHANGE MODE -> returns to Ready -> switch back to Format 1 Mobile Individual (all 10 horses!)
                _boardHud.teamFinalChangeModeButton.onClick.Invoke();
                _boardHud.modeMobileTabButton.onClick.Invoke();
                if (_raceCam != null) _raceCam.SnapToGroup();

                bool restored10 = _flow.CurrentState == RaceFlowState.Ready
                                  && _modeCtrl.ActiveMode == RaceGameMode.MobileIndividualRace
                                  && !_modeCtrl.ShowQuestionsOnMainDisplay
                                  && _race.horseMovers.Count == 10
                                  && _race.AllHorseMovers.Count == 10;
                Record("C13_RestoreFormat1AllTenHorsesIntact", restored10,
                    $"mode={_modeCtrl.ActiveMode}, activeHorses={_race.horseMovers.Count}/10");

                // Start Format 1 race and confirm ZERO question panels/buttons appear on the cinematic display!
                _flow.RequestStartCountdown();
                AdvanceTo(Stage.WaitFormat1Racing);
                break;
            }

            case Stage.WaitFormat1Racing:
                if (_flow.CurrentState != RaceFlowState.Racing)
                {
                    if (elapsed > 4.0)
                    {
                        Record("C14_Format1CinematicDisplayZeroQuestionPanels", false, "Timed out waiting for Format 1 Racing");
                        AdvanceTo(Stage.CompleteAndExit);
                    }
                    return;
                }
                AdvanceTo(Stage.CaptureFormat1Intact);
                break;

            case Stage.CaptureFormat1Intact:
            {
                if (elapsed < 1.35) return;

                bool pureCinema = !_boardHud.format1SwitchPillRoot.activeSelf
                                  && !_boardHud.teacherSetupRoot.activeSelf
                                  && !_boardHud.racingBoardRoot.activeSelf
                                  && !_boardHud.teamWinnerRibbonRoot.activeSelf
                                  && !_boardHud.teamFinalStandingsRoot.activeSelf
                                  && _mobileHud.playerStripRoot.activeSelf;
                Record("C14_Format1CinematicDisplayZeroQuestionPanels", pureCinema,
                    $"boardPanelsHidden={pureCinema}, mobileHudPlayerStrip={_mobileHud.playerStripRoot.activeSelf}, horses={_race.horseMovers.Count}");

                ScreenCapture.CaptureScreenshot($"{ArtifactDir}/phase22_05_format1_intact_racing.png");
                AdvanceTo(Stage.WaitFormat1Shot);
                break;
            }

            case Stage.WaitFormat1Shot:
            {
                if (elapsed < 0.30) return;
                Record("C15_ZeroRuntimeErrorsOrExceptions",
                    _runtimeErrors == 0 && _runtimeExceptions == 0,
                    $"errors={_runtimeErrors}, exceptions={_runtimeExceptions}");
                AdvanceTo(Stage.CompleteAndExit);
                break;
            }

            case Stage.CompleteAndExit:
                WriteReport();
                SessionState.SetBool(SessionKey, false);
                DetachLoop();
                _stage = Stage.Idle;
                EditorApplication.isPlaying = false;
                break;
        }
    }

    private static bool RectsOverlap(RectTransform a, RectTransform b)
    {
        if (a == null || b == null) return false;
        Vector3[] ca = new Vector3[4];
        Vector3[] cb = new Vector3[4];
        a.GetWorldCorners(ca);
        b.GetWorldCorners(cb);
        Rect ra = new Rect(ca[0].x, ca[0].y, ca[2].x - ca[0].x, ca[2].y - ca[0].y);
        Rect rb = new Rect(cb[0].x, cb[0].y, cb[2].x - cb[0].x, cb[2].y - cb[0].y);
        // Shrink by 1px to ignore exact shared edge rounding
        ra.xMin += 1f; ra.xMax -= 1f; ra.yMin += 1f; ra.yMax -= 1f;
        return ra.Overlaps(rb);
    }

    private static void WriteReport()
    {
        Directory.CreateDirectory(ScratchDir);
        var sb = new StringBuilder();
        sb.AppendLine("=== PHASE 22 INTERACTIVE BOARD VERIFICATION REPORT ===");
        int passed = 0;
        for (int i = 0; i < _checks.Count; i++)
        {
            var c = _checks[i];
            if (c.passed) passed++;
            sb.AppendLine($"[{(c.passed ? "PASS" : "FAIL")}] {c.name} :: {c.detail}");
        }
        sb.AppendLine($"SUMMARY: {passed}/{_checks.Count} PASSED");
        File.WriteAllText(ReportFile, sb.ToString());
        Debug.Log($"[Phase22] Verification complete ({passed}/{_checks.Count} passed) -> {ReportFile}");
    }

    // ═══════════════════════════════════════════════════════════════════════
    // UI & GAMEVIEW HELPERS
    // ═══════════════════════════════════════════════════════════════════════
    private static GameObject CreateUI(string name, Transform parent)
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
        var go = CreateUI(name, parent);
        var img = go.AddComponent<Image>();
        img.sprite = sprite;
        img.type = sprite != null ? Image.Type.Sliced : Image.Type.Simple;
        img.color = tint;
        return go;
    }

    private static Image CreateSolidBar(string name, Transform parent, Color color, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
    {
        var go = CreateUI(name, parent);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = aMin;
        rt.anchorMax = aMax;
        rt.offsetMin = oMin;
        rt.offsetMax = oMax;
        var img = go.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static Text CreateText(
        string name, Transform parent, Font font, string content, int size, FontStyle style,
        Color color, TextAnchor align, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax, bool wrap)
    {
        var go = CreateUI(name, parent);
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
        txt.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
        txt.verticalOverflow = wrap ? VerticalWrapMode.Truncate : VerticalWrapMode.Overflow;
        txt.raycastTarget = false;

        var sh = go.AddComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.65f);
        sh.effectDistance = new Vector2(1.5f, -1.5f);
        return txt;
    }

    private static Button CreateButton(
        string name, Transform parent, Sprite sprite, Font font, string label, int fontSize, Color textColor, out Text labelText)
    {
        var go = CreatePanel(name, parent, sprite, Color.white);
        var btn = go.AddComponent<Button>();
        var cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.06f, 1.04f, 0.98f, 1f);
        cb.pressedColor = new Color(0.84f, 0.80f, 0.72f, 1f);
        cb.disabledColor = new Color(0.75f, 0.75f, 0.78f, 0.88f);
        btn.colors = cb;

        labelText = CreateText("Label", go.transform, font, label, fontSize, FontStyle.Bold, textColor, TextAnchor.MiddleCenter,
            Vector2.zero, Vector2.one, new Vector2(10f, 4f), new Vector2(-10f, -4f), wrap: false);
        return btn;
    }

    private static void SetGameViewFixedResolution(int width, int height, string label)
    {
        var sizesType = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameViewSizes");
        var singleType = typeof(ScriptableSingleton<>).MakeGenericType(sizesType);
        var instance = singleType.GetProperty("instance").GetValue(null, null);
        var groupType = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameViewSizeGroupType");
        object currentGroupType = Enum.ToObject(groupType, 0); // Standalone
        var getGroup = sizesType.GetMethod("GetGroup");
        var group = getGroup.Invoke(instance, new[] { currentGroupType });
        var getBuiltin = group.GetType().GetMethod("GetBuiltinCount");
        var getCustom = group.GetType().GetMethod("GetCustomCount");
        int total = (int)getBuiltin.Invoke(group, null) + (int)getCustom.Invoke(group, null);

        var getSize = group.GetType().GetMethod("GetGameViewSize");
        int matchIdx = -1;
        for (int i = 0; i < total; i++)
        {
            var sz = getSize.Invoke(group, new object[] { i });
            int w = (int)sz.GetType().GetProperty("width").GetValue(sz, null);
            int h = (int)sz.GetType().GetProperty("height").GetValue(sz, null);
            if (w == width && h == height)
            {
                matchIdx = i;
                break;
            }
        }

        if (matchIdx < 0)
        {
            var sizeType = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameViewSize");
            var sizeKindType = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameViewSizeType");
            object fixedRes = Enum.Parse(sizeKindType, "FixedResolution");
            var ctor = sizeType.GetConstructor(new[] { sizeKindType, typeof(int), typeof(int), typeof(string) });
            var newSize = ctor.Invoke(new[] { fixedRes, width, height, label });
            group.GetType().GetMethod("AddCustomSize").Invoke(group, new[] { newSize });
            matchIdx = total;
        }

        var gvType = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
        var gv = EditorWindow.GetWindow(gvType);
        var prop = gvType.GetProperty("selectedSizeIndex", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (prop != null && gv != null)
            prop.SetValue(gv, matchIdx, null);
    }
}
