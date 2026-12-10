using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Phase 22 — Landscape Interactive Board HUD & Teacher Pre-Race Mode Selector.
///
/// Strict Dual-Format Design:
///   - Format 1 (MobileIndividualRace):
///       * In Ready state ONLY: shows a slim, unobtrusive "SWITCH TO TEAM BOARD" toggle pill.
///       * During Countdown / Racing / Paused / Finished: 100% HIDDEN (0 panels, 0 questions, 0 buttons),
///         preserving Format 1 as a pure cinematic racing display!
///   - Format 2 (InteractiveBoardTeamRace):
///       * In Ready state: clean classroom Teacher Setup Card (Mode switch, 2 Teams / 3 Teams, live team horse preview, START TEAM RACE).
///       * During Racing: adaptive 2-team or 3-team simultaneous touchscreen question dock in the bottom ~35% of the screen,
///         keeping the upper ~57% open for the live 3D Kyrgyz race!
///       * During Finished: Team Champion Celebration Ribbon + Final Team Standings Card with PLAY AGAIN & CHANGE MODE.
/// </summary>
[DisallowMultipleComponent]
public class InteractiveBoardHUD : MonoBehaviour
{
    [Header("System References (Auto-Resolved)")]
    public InteractiveBoardSessionController sessionController;
    public RaceGameModeController gameModeController;
    public QuestionRoundManager questionRoundManager;
    public QuestionBankManager questionBankManager;
    public RaceFlowController flowController;
    public TenHorseRaceManager raceManager;
    public RaceCinematicDirector cinematicDirector;
    public HorseColorIdentityConfig colorConfig;

    [Header("Format 1 Ready Mode-Switch Pill (Ready State ONLY)")]
    public GameObject format1SwitchPillRoot;
    public Button switchToTeamBoardButton;

    [Header("Format 2 Teacher Pre-Race Setup Card (Ready State ONLY)")]
    public GameObject teacherSetupRoot;
    public Button modeMobileTabButton;
    public Button modeTeamBoardTabButton;
    public Button twoTeamsButton;
    public Image twoTeamsButtonBg;
    public Button threeTeamsButton;
    public Image threeTeamsButtonBg;
    public Text setupTeamsPreviewText;
    public Button cycleQuestionBankButton;
    public Text setupQuestionBankText;
    public Button startTeamRaceButton;

    [Header("Format 2 Active Racing Question Dock")]
    public GameObject racingBoardRoot;
    public GameObject roundStatusPillRoot;
    public Text roundStatusPillText;
    public RectTransform panelsContainerRect;
    public InteractiveBoardTeamPanel[] teamPanels = new InteractiveBoardTeamPanel[3];

    [Header("Format 2 Winner Spotlight & Final Team Standings")]
    public GameObject teamWinnerRibbonRoot;
    public Image teamWinnerCrestImage;
    public Text teamWinnerTitleText;
    public Text teamWinnerDetailText;
    public Button teamWinnerStandingsButton;
    public Button teamWinnerPlayAgainButton;

    public GameObject teamFinalStandingsRoot;
    public Text teamFinalHeaderText;
    public Text teamFinalRowsText;
    public Button teamFinalPlayAgainButton;
    public Button teamFinalChangeModeButton;

    private static readonly Color ActiveToggleTint   = new Color(0.74f, 0.50f, 0.08f, 0.98f);
    private static readonly Color InactiveToggleTint = new Color(0.12f, 0.16f, 0.25f, 0.94f);

    private bool _listenersBound;
    private bool _eventsSubscribed;
    private int _lastBoundTeamCount = -1;
    private RaceGameMode _lastBoundMode = RaceGameMode.MobileIndividualRace;
    private int _lastAnimatedRound = -1;

    void Awake()
    {
        ResolveReferences();
        BindButtons();
    }

    void OnEnable()
    {
        ResolveReferences();
        BindButtons();
        SubscribeEvents();
    }

    void OnDisable()
    {
        UnsubscribeEvents();
    }

    public void ResolveReferences()
    {
        if (sessionController == null) sessionController = FindAnyObjectByType<InteractiveBoardSessionController>();
        if (gameModeController == null) gameModeController = FindAnyObjectByType<RaceGameModeController>();
        if (questionRoundManager == null) questionRoundManager = FindAnyObjectByType<QuestionRoundManager>();
        if (questionBankManager == null) questionBankManager = FindAnyObjectByType<QuestionBankManager>();
        if (flowController == null) flowController = FindAnyObjectByType<RaceFlowController>();
        if (raceManager == null) raceManager = FindAnyObjectByType<TenHorseRaceManager>();
        if (cinematicDirector == null) cinematicDirector = FindAnyObjectByType<RaceCinematicDirector>();
        if (colorConfig == null)
        {
            var mobileHud = FindAnyObjectByType<KyrgyzMobileRaceHUD>();
            if (mobileHud != null) colorConfig = mobileHud.colorConfig;
        }
    }

    private void BindButtons()
    {
        if (_listenersBound) return;
        _listenersBound = true;

        if (switchToTeamBoardButton != null)
            switchToTeamBoardButton.onClick.AddListener(() => OnSelectTeamBoardClicked(GetPreferredTeamCount()));
        if (modeMobileTabButton != null)
            modeMobileTabButton.onClick.AddListener(OnSelectMobileModeClicked);
        if (modeTeamBoardTabButton != null)
            modeTeamBoardTabButton.onClick.AddListener(() => OnSelectTeamBoardClicked(GetPreferredTeamCount()));
        if (twoTeamsButton != null)
            twoTeamsButton.onClick.AddListener(() => OnSelectTeamBoardClicked(2));
        if (threeTeamsButton != null)
            threeTeamsButton.onClick.AddListener(() => OnSelectTeamBoardClicked(3));
        if (cycleQuestionBankButton != null)
            cycleQuestionBankButton.onClick.AddListener(OnCycleQuestionBankClicked);
        if (startTeamRaceButton != null)
            startTeamRaceButton.onClick.AddListener(OnStartTeamRaceClicked);

        if (teamWinnerStandingsButton != null)
            teamWinnerStandingsButton.onClick.AddListener(OnSkipToStandingsClicked);
        if (teamWinnerPlayAgainButton != null)
            teamWinnerPlayAgainButton.onClick.AddListener(OnPlayAgainClicked);
        if (teamFinalPlayAgainButton != null)
            teamFinalPlayAgainButton.onClick.AddListener(OnPlayAgainClicked);
        if (teamFinalChangeModeButton != null)
            teamFinalChangeModeButton.onClick.AddListener(OnChangeModeClicked);
    }

    private void SubscribeEvents()
    {
        if (_eventsSubscribed) return;
        _eventsSubscribed = true;

        if (questionRoundManager != null)
        {
            questionRoundManager.OnRoundStarted += HandleRoundStarted;
            questionRoundManager.OnCorrectAnswer += HandleAnyAnswer;
            questionRoundManager.OnIncorrectAnswer += HandleAnyAnswer;
            questionRoundManager.OnAnswerTimedOut += HandleAnyTimeout;
            questionRoundManager.OnRoundEnded += HandleRoundEnded;
            questionRoundManager.OnAllRoundsCompleted += HandleAllRoundsCompleted;
        }
        if (gameModeController != null)
        {
            gameModeController.OnGameModeChanged += HandleGameModeChanged;
        }
    }

    private void UnsubscribeEvents()
    {
        if (!_eventsSubscribed) return;
        _eventsSubscribed = false;

        if (questionRoundManager != null)
        {
            questionRoundManager.OnRoundStarted -= HandleRoundStarted;
            questionRoundManager.OnCorrectAnswer -= HandleAnyAnswer;
            questionRoundManager.OnIncorrectAnswer -= HandleAnyAnswer;
            questionRoundManager.OnAnswerTimedOut -= HandleAnyTimeout;
            questionRoundManager.OnRoundEnded -= HandleRoundEnded;
            questionRoundManager.OnAllRoundsCompleted -= HandleAllRoundsCompleted;
        }
        if (gameModeController != null)
        {
            gameModeController.OnGameModeChanged -= HandleGameModeChanged;
        }
    }

    // ── Button Handlers ──────────────────────────────────────────────────
    private int GetPreferredTeamCount()
    {
        if (gameModeController != null && gameModeController.ActiveConfig != null)
            return Mathf.Clamp(gameModeController.ActiveConfig.teamCount, 2, 3);
        return 2;
    }

    private void OnSelectMobileModeClicked()
    {
        if (sessionController != null)
            sessionController.SelectMobileIndividualMode(10);
        else if (gameModeController != null)
            gameModeController.ConfigureMobileIndividualRace(10);
    }

    private void OnSelectTeamBoardClicked(int teamCount)
    {
        if (sessionController != null)
            sessionController.SelectInteractiveBoardTeamMode(teamCount);
        else if (gameModeController != null)
            gameModeController.ConfigureInteractiveBoardTeamRace(teamCount);

        RefreshBoundTeamPanels(force: true);
    }

    private void OnCycleQuestionBankClicked()
    {
        if (questionBankManager == null) return;
        if (questionBankManager.CycleActiveBank(+1))
        {
            RefreshBoundTeamPanels(force: true);
        }
    }

    private void OnStartTeamRaceClicked()
    {
        bool started = false;
        if (sessionController != null)
            started = sessionController.StartInteractiveBoardGame();
        else if (flowController != null)
            started = flowController.RequestStartCountdown();

        if (started && teacherSetupRoot != null)
            teacherSetupRoot.SetActive(false);
    }

    private void OnSkipToStandingsClicked()
    {
        if (cinematicDirector != null)
            cinematicDirector.SkipToFinalRankings();
    }

    private void OnPlayAgainClicked()
    {
        int teams = GetPreferredTeamCount();
        if (sessionController != null)
        {
            sessionController.ResetToTeacherSetup();
            sessionController.SelectInteractiveBoardTeamMode(teams);
        }
        else if (flowController != null)
        {
            flowController.RequestReset();
        }
    }

    private void OnChangeModeClicked()
    {
        if (sessionController != null)
            sessionController.ResetToTeacherSetup();
        else if (flowController != null)
            flowController.RequestReset();
    }

    // ── Event Callbacks from Phase 21 QuestionRoundManager ───────────────
    private void HandleGameModeChanged(RaceGameModeConfig config)
    {
        RefreshBoundTeamPanels(force: true);
    }

    private void HandleRoundStarted(int roundIndex, IReadOnlyList<ActorQuestionAssignment> assignments)
    {
        if (!IsTeamBoardVisible()) return;
        RefreshBoundTeamPanels(force: false);
        SyncAllPanelsToRoundState(roundEnded: false);

        if (_lastAnimatedRound != roundIndex)
        {
            _lastAnimatedRound = roundIndex;
            int activeCount = GetActiveTeamCount();
            for (int i = 0; i < activeCount && i < teamPanels.Length; i++)
            {
                if (teamPanels[i] != null && teamPanels[i].gameObject.activeSelf)
                    teamPanels[i].TriggerRoundEntryAnimation();
            }
        }
    }

    private void HandleAnyAnswer(QuestionAnswerResult result)
    {
        if (!IsTeamBoardVisible()) return;
        SyncAllPanelsToRoundState(roundEnded: questionRoundManager != null && questionRoundManager.CurrentState == QuestionRoundState.Ended);
    }

    private void HandleAnyTimeout(QuestionTimeoutResult result)
    {
        if (!IsTeamBoardVisible()) return;
        SyncAllPanelsToRoundState(roundEnded: true);
    }

    private void HandleRoundEnded(QuestionRoundSummary summary)
    {
        if (!IsTeamBoardVisible()) return;
        SyncAllPanelsToRoundState(roundEnded: true);
    }

    private void HandleAllRoundsCompleted()
    {
        if (!IsTeamBoardVisible()) return;
        int activeCount = GetActiveTeamCount();
        for (int i = 0; i < activeCount && i < teamPanels.Length; i++)
        {
            if (teamPanels[i] != null && teamPanels[i].gameObject.activeSelf)
                teamPanels[i].ShowAllQuestionsCompletedState();
        }
    }

    // ── Frame Update (Zero-GC UI Synchronization) ────────────────────────
    void LateUpdate()
    {
        if (gameModeController == null) ResolveReferences();
        if (gameModeController == null) return;

        RaceFlowState state = GetEffectiveRaceState();
        bool isTeamBoard = gameModeController.ShowQuestionsOnMainDisplay
                           && gameModeController.ActiveMode == RaceGameMode.InteractiveBoardTeamRace;

        // 1. Format 1: ONLY show compact mode switch pill during Ready; hide EVERYTHING during Countdown/Racing/Paused/Finished!
        if (format1SwitchPillRoot != null)
            format1SwitchPillRoot.SetActive(!isTeamBoard && state == RaceFlowState.Ready);

        // 2. Format 2: Teacher Setup Card visible ONLY in Ready state
        bool showTeacherSetup = isTeamBoard && state == RaceFlowState.Ready;
        if (teacherSetupRoot != null)
        {
            teacherSetupRoot.SetActive(showTeacherSetup);
            if (showTeacherSetup)
                UpdateTeacherSetupCard();
        }

        // 3. Format 2: Active Racing Team Panels Dock (Racing only; hidden cleanly during Countdown, Pause, Finished)
        bool showRacingBoard = isTeamBoard && state == RaceFlowState.Racing;
        if (racingBoardRoot != null)
        {
            racingBoardRoot.SetActive(showRacingBoard);
            if (showRacingBoard)
                UpdateActiveRacingBoard();
        }

        // 4. Format 2: Winner Spotlight & Final Team Standings
        bool isFinishedTeam = isTeamBoard && state == RaceFlowState.Finished;
        bool showSpotlight = isFinishedTeam
                             && cinematicDirector != null
                             && cinematicDirector.ShowingWinnerSpotlight
                             && cinematicDirector.FinalRankingsAlpha < 0.35f;
        bool showStandings = isFinishedTeam && !showSpotlight;

        if (teamWinnerRibbonRoot != null)
        {
            teamWinnerRibbonRoot.SetActive(showSpotlight);
            if (showSpotlight)
                UpdateTeamWinnerRibbon();
        }

        if (teamFinalStandingsRoot != null)
        {
            teamFinalStandingsRoot.SetActive(showStandings);
            if (showStandings)
                UpdateTeamFinalStandings();
        }
    }

    private void UpdateTeacherSetupCard()
    {
        int count = GetActiveTeamCount();
        if (twoTeamsButtonBg != null)
            twoTeamsButtonBg.color = count == 2 ? ActiveToggleTint : InactiveToggleTint;
        if (threeTeamsButtonBg != null)
            threeTeamsButtonBg.color = count == 3 ? ActiveToggleTint : InactiveToggleTint;

        if (setupTeamsPreviewText != null && gameModeController.ActiveConfig != null && gameModeController.ActiveConfig.teams != null)
        {
            var sb = new StringBuilder(128);
            var teams = gameModeController.ActiveConfig.teams;
            for (int i = 0; i < teams.Count; i++)
            {
                if (i > 0) sb.Append("     |     ");
                var t = teams[i];
                sb.Append($"<color={t.teamColorHex}>●</color> <b>{t.teamName}</b> (Horse {t.assignedHorseNumber:00})");
            }
            setupTeamsPreviewText.text = sb.ToString();
        }

        if (setupQuestionBankText != null && questionBankManager != null)
        {
            var bank = questionBankManager.ActiveBank;
            if (bank != null)
            {
                bool valid = questionBankManager.ValidateActiveBankForMode(RaceGameMode.InteractiveBoardTeamRace, count, out var errs, out _);
                string tag = bank.isBuiltIn ? "BUILT-IN" : "IMPORTED";
                setupQuestionBankText.text = valid
                    ? $"BANK [{tag}]: {bank.title}  ({bank.questionCount} Q)  ▸"
                    : $"BANK INVALID FOR {count} TEAMS: {(errs.Count > 0 ? errs[0] : "Check bank")}";
            }
        }
    }

    private void UpdateActiveRacingBoard()
    {
        RefreshBoundTeamPanels(force: false);

        // Update round status pill
        if (roundStatusPillRoot != null && roundStatusPillText != null && questionRoundManager != null)
        {
            int totalRounds = sessionController != null ? sessionController.PlannedRoundCount : 8;
            if (sessionController != null && sessionController.AllQuestionsExhaustedMidRace)
            {
                roundStatusPillRoot.SetActive(true);
                roundStatusPillText.text = "ALL QUESTIONS COMPLETED  ·  FINAL SPRINT TO МАРА!";
            }
            else if (sessionController != null && sessionController.IsBetweenRounds)
            {
                roundStatusPillRoot.SetActive(true);
                roundStatusPillText.text = $"ROUND {questionRoundManager.CurrentRoundIndex + 1} COMPLETE  ·  NEXT ROUND IN {sessionController.PendingRoundCountdown:0.0}s";
            }
            else if (questionRoundManager.CurrentState == QuestionRoundState.Active)
            {
                roundStatusPillRoot.SetActive(true);
                roundStatusPillText.text = $"INTERACTIVE BOARD  ·  ROUND {questionRoundManager.CurrentRoundIndex + 1} / {totalRounds}  ·  BALANCED TEAM QUESTIONS";
            }
            else
            {
                roundStatusPillRoot.SetActive(true);
                roundStatusPillText.text = "PREPARING BALANCED TEAM QUESTIONS...";
            }
        }

        // Update each active team panel's live horse progress, rank, speed state, and timer
        var cfg = gameModeController.ActiveConfig;
        if (cfg == null || cfg.teams == null) return;

        int activeTeams = Mathf.Min(cfg.teams.Count, teamPanels.Length);
        float timeRem = questionRoundManager != null ? questionRoundManager.RoundTimeRemainingSeconds : 0f;
        float timeLim = questionRoundManager != null ? questionRoundManager.RoundTimeLimitSeconds : 0f;
        bool isPaused = questionRoundManager != null && questionRoundManager.CurrentState == QuestionRoundState.Paused;

        for (int i = 0; i < activeTeams; i++)
        {
            var panel = teamPanels[i];
            var team = cfg.teams[i];
            if (panel == null || team == null) continue;

            var mover = sessionController != null ? sessionController.GetTeamHorseMover(team.teamId) : raceManager?.GetHorseByNumber(team.assignedHorseNumber);
            float prog = sessionController != null ? sessionController.GetTeamProgress01(team.teamId) : (mover != null && raceManager != null ? mover.GetProgress01(raceManager.finishDistance) : 0f);
            int rank = sessionController != null ? sessionController.GetTeamLiveRank(team.teamId) : (i + 1);

            panel.RefreshLiveTelemetry(team, mover, rank, activeTeams, prog, timeRem, timeLim, isPaused);
        }
    }

    private void UpdateTeamWinnerRibbon()
    {
        if (raceManager == null || sessionController == null) return;
        var sorted = sessionController.GetSortedActiveTeamMovers();
        if (sorted.Count == 0) return;

        int winHorse = (raceManager.finishOrder != null && raceManager.finishOrder.Count > 0)
            ? raceManager.finishOrder[0].horseNumber
            : sorted[0].HorseNumber;
        float winTime = (raceManager.finishOrder != null && raceManager.finishOrder.Count > 0)
            ? raceManager.finishOrder[0].finishTime
            : raceManager.raceTimer;

        RaceTeamDefinition winTeam = FindTeamByHorse(winHorse);
        string teamName = winTeam != null ? winTeam.teamName.ToUpperInvariant() : $"HORSE {winHorse:00}";

        if (teamWinnerCrestImage != null && winTeam != null && ColorUtility.TryParseHtmlString(winTeam.teamColorHex, out Color c))
            teamWinnerCrestImage.color = c;

        if (teamWinnerTitleText != null)
            teamWinnerTitleText.text = $"{teamName}  (HORSE {winHorse:00})";

        if (teamWinnerDetailText != null)
        {
            string scoreStr = winTeam != null
                ? $"{winTeam.totalPoints} PTS  ·  {winTeam.correctAnswers}✓ / {winTeam.incorrectAnswers}✗"
                : "2.0 km";
            teamWinnerDetailText.text = $"CHAMPION TEAM  ·  {winTime:0.00}s  ·  {scoreStr}";
        }
    }

    private void UpdateTeamFinalStandings()
    {
        if (teamFinalRowsText == null || sessionController == null || raceManager == null) return;
        var sorted = sessionController.GetSortedActiveTeamMovers();

        if (teamFinalHeaderText != null)
            teamFinalHeaderText.text = $"★  FINAL TEAM STANDINGS  ({sorted.Count} TEAMS)  ★";

        var sb = new StringBuilder(256);
        for (int i = 0; i < sorted.Count; i++)
        {
            var m = sorted[i];
            var team = FindTeamByHorse(m.HorseNumber);
            string name = team != null ? team.teamName : $"Horse {m.HorseNumber:00}";
            string colorHex = team != null ? team.teamColorHex : "#FFD54F";
            string timeStr = m.hasFinished ? $"{m.finishTime:0.00}s" : $"{Mathf.RoundToInt(m.GetProgress01(raceManager.finishDistance) * 100f)}%";
            string stats = team != null
                ? $"{team.totalPoints,4} pts   ({team.correctAnswers}✓  {team.incorrectAnswers}✗  {team.timeoutCount} TO)"
                : "";
            string crown = i == 0 ? "★ " : "   ";
            sb.AppendLine($"{crown}#{i + 1}   <color={colorHex}>●</color>  <b>{name,-10}</b>   Horse {m.HorseNumber:00}     {timeStr,-8}   {stats}");
        }
        teamFinalRowsText.text = sb.ToString().TrimEnd();
    }

    public void RefreshBoundTeamPanels(bool force)
    {
        if (gameModeController == null || gameModeController.ActiveConfig == null) return;

        var cfg = gameModeController.ActiveConfig;
        int count = cfg.gameMode == RaceGameMode.InteractiveBoardTeamRace ? Mathf.Clamp(cfg.teamCount, 2, 3) : 0;

        if (!force && count == _lastBoundTeamCount && cfg.gameMode == _lastBoundMode)
            return;

        _lastBoundTeamCount = count;
        _lastBoundMode = cfg.gameMode;
        _lastAnimatedRound = -1;

        if (count == 0)
        {
            for (int i = 0; i < teamPanels.Length; i++)
                if (teamPanels[i] != null) teamPanels[i].gameObject.SetActive(false);
            return;
        }

        bool isThree = count == 3;
        float gap = isThree ? 18f : 28f;

        for (int i = 0; i < teamPanels.Length; i++)
        {
            var panel = teamPanels[i];
            if (panel == null) continue;

            bool active = i < count && cfg.teams != null && i < cfg.teams.Count;
            panel.gameObject.SetActive(active);
            if (!active) continue;

            // Adaptive horizontal anchors: 2 equal halves (50% each) or 3 equal thirds (33.33% each), ZERO overlap!
            var rt = panel.GetComponent<RectTransform>();
            float frac = 1f / count;
            rt.anchorMin = new Vector2(i * frac, 0f);
            rt.anchorMax = new Vector2((i + 1) * frac, 1f);
            float leftPad = i == 0 ? 0f : gap * 0.5f;
            float rightPad = i == count - 1 ? 0f : gap * 0.5f;
            rt.offsetMin = new Vector2(leftPad, 0f);
            rt.offsetMax = new Vector2(-rightPad, 0f);

            var team = cfg.teams[i];
            HorseColorProfile hc = colorConfig != null ? colorConfig.GetProfileForHorse(team.assignedHorseNumber) : null;
            panel.BindTeam(sessionController, team, hc, compactThreeTeamLayout: isThree);
        }
    }

    private void SyncAllPanelsToRoundState(bool roundEnded)
    {
        if (questionRoundManager == null) return;
        int activeCount = GetActiveTeamCount();

        bool anyPending = false;
        for (int i = 0; i < activeCount && i < teamPanels.Length; i++)
        {
            var p = teamPanels[i];
            if (p == null || string.IsNullOrEmpty(p.BoundTeamId)) continue;
            var a = questionRoundManager.GetAssignment(p.BoundTeamId);
            if (a != null && !a.HasCompleted)
            {
                anyPending = true;
                break;
            }
        }

        for (int i = 0; i < activeCount && i < teamPanels.Length; i++)
        {
            var p = teamPanels[i];
            if (p == null || !p.gameObject.activeSelf) continue;
            var a = questionRoundManager.GetAssignment(p.BoundTeamId);
            bool otherPending = anyPending && (a == null || a.HasCompleted);
            p.ApplyQuestionAssignment(a, roundEnded, otherPending);
        }
    }

    private RaceTeamDefinition FindTeamByHorse(int horseNumber)
    {
        if (gameModeController == null || gameModeController.ActiveConfig == null || gameModeController.ActiveConfig.teams == null)
            return null;
        var teams = gameModeController.ActiveConfig.teams;
        for (int i = 0; i < teams.Count; i++)
            if (teams[i] != null && teams[i].assignedHorseNumber == horseNumber)
                return teams[i];
        return null;
    }

    private int GetActiveTeamCount()
    {
        if (gameModeController == null || gameModeController.ActiveConfig == null) return 2;
        return Mathf.Clamp(gameModeController.ActiveConfig.teamCount, 2, 3);
    }

    private bool IsTeamBoardVisible()
    {
        return gameModeController != null
               && gameModeController.ShowQuestionsOnMainDisplay
               && gameModeController.ActiveMode == RaceGameMode.InteractiveBoardTeamRace;
    }

    private RaceFlowState GetEffectiveRaceState()
    {
        if (flowController != null) return flowController.CurrentState;
        if (raceManager == null) return RaceFlowState.Ready;
        return raceManager.currentState switch
        {
            TenHorseRaceManager.RaceState.Racing   => RaceFlowState.Racing,
            TenHorseRaceManager.RaceState.Paused   => RaceFlowState.Paused,
            TenHorseRaceManager.RaceState.Finished => RaceFlowState.Finished,
            _                                      => RaceFlowState.Ready
        };
    }
}
