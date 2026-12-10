using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Phase 22 — Interactive Board Team Race Session Coordinator.
///
/// Orchestrates the complete classroom gameplay loop strictly on top of existing Phase 21 systems
/// (RaceGameModeController, QuestionRoundManager, QuestionRaceBridge, RaceFlowController, TenHorseRaceManager):
///   READY -> Teacher picks Format 2 (2 or 3 teams) -> Questions loaded & balanced -> Countdown ->
///   Racing -> Auto-start Round 0 -> Teams answer simultaneously & independently -> Boost/Penalty/Timeout ->
///   Inter-round feedback beat -> Auto-advance next round -> Race Finish -> Team Winner & Final Standings -> Reset.
///
/// Zero duplicated question validation, scoring, or horse speed math!
/// Zero interference when Format 1 (MobileIndividualRace) is active!
/// </summary>
[DisallowMultipleComponent]
public class InteractiveBoardSessionController : MonoBehaviour
{
    public const string DefaultInteractiveBoardBankPath = "Questions/interactive_board_kyrgyz_bank";

    [Header("Phase 21 & Core Race References (Auto-Resolved)")]
    public RaceGameModeController gameModeController;
    public QuestionRoundManager questionRoundManager;
    public QuestionRaceBridge questionRaceBridge;
    public QuestionBankManager questionBankManager;
    public RaceFlowController flowController;
    public TenHorseRaceManager raceManager;

    [Header("Interactive Board Pacing Settings")]
    [Tooltip("Resources path (without .json) for the balanced 2/3-team question bank (falls back to Phase 21 sample bank).")]
    public string teamQuestionBankResourcePath = DefaultInteractiveBoardBankPath;
    [Tooltip("Brief breath (seconds) after GO! before Round 0 appears so students see horses launch from Start Gate.")]
    [Range(0f, 3.0f)]
    public float firstRoundLaunchDelaySeconds = 0.45f;
    [Tooltip("Pause (seconds) after all teams answer or time out so students see feedback before the next round starts.")]
    [Range(0.25f, 6.0f)]
    public float interRoundFeedbackDelaySeconds = 2.0f;
    [Tooltip("Default round time limit (seconds) for Interactive Board Team Race.")]
    [Range(5f, 60f)]
    public float defaultTeamRoundTimeLimitSeconds = 22f;

    [Header("Runtime Session Telemetry (Read-Only)")]
    [SerializeField] private bool isWaitingForFirstRound;
    [SerializeField] private bool isBetweenRounds;
    [SerializeField] private float pendingRoundCountdown;
    [SerializeField] private bool allQuestionsExhaustedMidRace;
    [SerializeField] private int plannedRoundCount = 8;

    public event Action<float> OnInterRoundDelayStarted;
    public event Action OnAllQuestionsExhaustedDuringRace;
    public event Action<RaceGameMode, int> OnTeacherSetupChanged;

    public bool IsInteractiveBoardModeActive =>
        gameModeController != null && gameModeController.ActiveMode == RaceGameMode.InteractiveBoardTeamRace;
    public bool IsWaitingForFirstRound => isWaitingForFirstRound;
    public bool IsBetweenRounds => isBetweenRounds;
    public float PendingRoundCountdown => pendingRoundCountdown;
    public bool AllQuestionsExhaustedMidRace => allQuestionsExhaustedMidRace;
    public int PlannedRoundCount => plannedRoundCount;

    private readonly List<RaceHorseLaneMover> _standingScratch = new List<RaceHorseLaneMover>(10);
    private bool _subscribed;

    void Awake()
    {
        ResolveReferences();
    }

    void OnEnable()
    {
        ResolveReferences();
        Subscribe();
    }

    void OnDisable()
    {
        Unsubscribe();
    }

    public void ResolveReferences()
    {
        if (gameModeController == null) gameModeController = GetComponent<RaceGameModeController>();
        if (gameModeController == null) gameModeController = FindAnyObjectByType<RaceGameModeController>();
        if (questionRoundManager == null) questionRoundManager = GetComponent<QuestionRoundManager>();
        if (questionRoundManager == null) questionRoundManager = FindAnyObjectByType<QuestionRoundManager>();
        if (questionRaceBridge == null) questionRaceBridge = GetComponent<QuestionRaceBridge>();
        if (questionRaceBridge == null) questionRaceBridge = FindAnyObjectByType<QuestionRaceBridge>();
        if (questionBankManager == null) questionBankManager = GetComponent<QuestionBankManager>();
        if (questionBankManager == null) questionBankManager = FindAnyObjectByType<QuestionBankManager>();
        if (flowController == null) flowController = GetComponent<RaceFlowController>();
        if (flowController == null) flowController = FindAnyObjectByType<RaceFlowController>();
        if (raceManager == null) raceManager = GetComponent<TenHorseRaceManager>();
        if (raceManager == null) raceManager = FindAnyObjectByType<TenHorseRaceManager>();
    }

    private void Subscribe()
    {
        if (_subscribed) return;
        _subscribed = true;

        if (flowController != null)
        {
            flowController.OnStateChanged += HandleRaceStateChanged;
            flowController.OnSessionReset += HandleRaceSessionReset;
        }
        if (questionRoundManager != null)
        {
            questionRoundManager.OnRoundEnded += HandleRoundEnded;
            questionRoundManager.OnAllRoundsCompleted += HandleAllRoundsCompleted;
        }
    }

    private void Unsubscribe()
    {
        if (!_subscribed) return;
        _subscribed = false;

        if (flowController != null)
        {
            flowController.OnStateChanged -= HandleRaceStateChanged;
            flowController.OnSessionReset -= HandleRaceSessionReset;
        }
        if (questionRoundManager != null)
        {
            questionRoundManager.OnRoundEnded -= HandleRoundEnded;
            questionRoundManager.OnAllRoundsCompleted -= HandleAllRoundsCompleted;
        }
    }

    void Update()
    {
        if (!IsInteractiveBoardModeActive) return;
        if (flowController == null || flowController.CurrentState != RaceFlowState.Racing)
            return;

        if (isWaitingForFirstRound)
        {
            pendingRoundCountdown -= Time.deltaTime;
            if (pendingRoundCountdown <= 0f)
            {
                isWaitingForFirstRound = false;
                pendingRoundCountdown = 0f;
                TryAdvanceToNextRound();
            }
        }
        else if (isBetweenRounds)
        {
            pendingRoundCountdown -= Time.deltaTime;
            if (pendingRoundCountdown <= 0f)
            {
                isBetweenRounds = false;
                pendingRoundCountdown = 0f;
                TryAdvanceToNextRound();
            }
        }
    }

    // ── Teacher Pre-Race Setup API (Ready State Only) ────────────────────
    public bool SelectMobileIndividualMode(int playerCount = 10)
    {
        ResolveReferences();
        if (!CanChangeSetup()) return false;

        int qCount = raceManager != null ? raceManager.configuredQuestionCount : 15;
        bool ok = gameModeController.ConfigureMobileIndividualRace(playerCount, qCount, 20f);
        if (ok)
        {
            ClearPendingTimers();
            OnTeacherSetupChanged?.Invoke(RaceGameMode.MobileIndividualRace, playerCount);
        }
        return ok;
    }

    public bool SelectInteractiveBoardTeamMode(int teamCount)
    {
        ResolveReferences();
        if (!CanChangeSetup()) return false;

        int clampedTeams = Mathf.Clamp(teamCount, RaceGameModeConfig.MinTeamCount, RaceGameModeConfig.MaxTeamCount);

        // Load rich balanced 24-question bank (fallback to built-in sample bank if missing)
        QuestionBankPayload bank = LoadInteractiveBoardBank();
        int maxBalancedRounds = bank != null && bank.questions != null
            ? Mathf.Max(1, bank.questions.Count / clampedTeams)
            : 4;
        plannedRoundCount = maxBalancedRounds;

        bool ok = gameModeController.ConfigureInteractiveBoardTeamRace(
            clampedTeams,
            plannedRoundCount,
            defaultTeamRoundTimeLimitSeconds);

        if (!ok) return false;

        if (questionRoundManager != null && bank != null)
        {
            questionRoundManager.SetQuestionBank(bank);
            questionRoundManager.InitializeFromModeController();
        }

        ClearPendingTimers();
        OnTeacherSetupChanged?.Invoke(RaceGameMode.InteractiveBoardTeamRace, clampedTeams);
        Debug.Log($"[InteractiveBoard] Configured Format 2 ({clampedTeams} Teams, {plannedRoundCount} balanced rounds, bank='{bank?.bankId}').");
        return true;
    }

    /// <summary>
    /// Prepares the balanced team session and starts the countdown via existing RaceFlowController.
    /// </summary>
    public bool StartInteractiveBoardGame()
    {
        ResolveReferences();
        if (!CanChangeSetup()) return false;

        int activeTeams = gameModeController != null && gameModeController.ActiveConfig != null
            ? Mathf.Clamp(gameModeController.ActiveConfig.teamCount, RaceGameModeConfig.MinTeamCount, RaceGameModeConfig.MaxTeamCount)
            : 2;

        if (!IsInteractiveBoardModeActive)
        {
            if (!SelectInteractiveBoardTeamMode(activeTeams))
                return false;
        }

        // Pre-start validation of the active selected question bank (Phase 23)
        if (questionBankManager != null)
        {
            if (!questionBankManager.ValidateActiveBankForMode(RaceGameMode.InteractiveBoardTeamRace, activeTeams, out var errs, out _))
            {
                Debug.LogWarning($"[InteractiveBoard] Active bank '{questionBankManager.ActiveBankId}' failed pre-start validation for {activeTeams} teams: {(errs.Count > 0 ? errs[0] : "Invalid")}");
                return false;
            }
        }

        var bank = LoadInteractiveBoardBank();
        if (bank != null && bank.questions != null)
        {
            plannedRoundCount = Mathf.Max(1, bank.questions.Count / activeTeams);
            if (gameModeController != null && gameModeController.ActiveConfig != null)
                gameModeController.ActiveConfig.configuredQuestionCount = plannedRoundCount;
            if (questionRoundManager != null)
                questionRoundManager.SetQuestionBank(bank);
        }

        if (questionRoundManager != null)
            questionRoundManager.InitializeFromModeController();

        ClearPendingTimers();
        return flowController != null && flowController.RequestStartCountdown();
    }

    /// <summary>
    /// Safely resets the race & question state back to Ready so the teacher can replay or switch modes.
    /// </summary>
    public void ResetToTeacherSetup()
    {
        ResolveReferences();
        ClearPendingTimers();
        if (flowController != null)
            flowController.RequestReset();
        else if (raceManager != null)
            raceManager.ResetRace();
    }

    // ── Live Team Answer Submission (Delegates Directly to Phase 21) ─────
    public QuestionAnswerResult SubmitTeamAnswer(string teamId, int selectedOptionIndex)
    {
        if (questionRoundManager == null)
        {
            return new QuestionAnswerResult
            {
                accepted = false,
                rejectionReason = AnswerRejectionReason.NoActiveRound,
                actorId = teamId ?? string.Empty
            };
        }

        var assigned = questionRoundManager.GetAssignedQuestion(teamId);
        string qId = assigned != null ? assigned.questionId : null;
        return questionRoundManager.SubmitAnswer(teamId, selectedOptionIndex, qId, "InteractiveBoardTouch");
    }

    /// <summary>
    /// Deterministic stepping helper for automated tests to advance launch / inter-round timers without waiting.
    /// </summary>
    public void AdvancePendingDelay(float seconds)
    {
        if (!IsInteractiveBoardModeActive) return;
        if (flowController != null && flowController.CurrentState != RaceFlowState.Racing) return;

        if (isWaitingForFirstRound)
        {
            pendingRoundCountdown -= seconds;
            if (pendingRoundCountdown <= 0f)
            {
                isWaitingForFirstRound = false;
                pendingRoundCountdown = 0f;
                TryAdvanceToNextRound();
            }
        }
        else if (isBetweenRounds)
        {
            pendingRoundCountdown -= seconds;
            if (pendingRoundCountdown <= 0f)
            {
                isBetweenRounds = false;
                pendingRoundCountdown = 0f;
                TryAdvanceToNextRound();
            }
        }
    }

    // ── Race Lifecycle Synchronization ───────────────────────────────────
    private void HandleRaceStateChanged(RaceFlowState previous, RaceFlowState next)
    {
        if (!IsInteractiveBoardModeActive) return;

        if (next == RaceFlowState.Racing && (previous == RaceFlowState.Countdown || previous == RaceFlowState.Ready))
        {
            allQuestionsExhaustedMidRace = false;
            isBetweenRounds = false;

            if (questionRoundManager != null && questionRoundManager.CurrentState == QuestionRoundState.Idle)
            {
                if (questionRoundManager.LoadedQuestionCount == 0)
                {
                    var bank = LoadInteractiveBoardBank();
                    if (bank != null) questionRoundManager.SetQuestionBank(bank);
                }
                questionRoundManager.InitializeFromModeController();
            }

            if (firstRoundLaunchDelaySeconds <= 0.01f)
            {
                isWaitingForFirstRound = false;
                TryAdvanceToNextRound();
            }
            else
            {
                isWaitingForFirstRound = true;
                pendingRoundCountdown = firstRoundLaunchDelaySeconds;
            }
        }
        else if (next == RaceFlowState.Finished)
        {
            ClearPendingTimers();
        }
    }

    private void HandleRaceSessionReset()
    {
        ClearPendingTimers();
    }

    private void HandleRoundEnded(QuestionRoundSummary summary)
    {
        if (!IsInteractiveBoardModeActive) return;
        if (flowController == null || flowController.CurrentState != RaceFlowState.Racing) return;
        if (summary != null && summary.endReason == RoundEndReason.RaceEnded) return;

        if (questionRoundManager != null && questionRoundManager.CurrentState == QuestionRoundState.Completed)
        {
            MarkQuestionsExhaustedMidRace();
            return;
        }

        // Schedule smooth inter-round feedback beat before activating the next round
        isBetweenRounds = true;
        pendingRoundCountdown = Mathf.Max(0.25f, interRoundFeedbackDelaySeconds);
        OnInterRoundDelayStarted?.Invoke(pendingRoundCountdown);
    }

    private void HandleAllRoundsCompleted()
    {
        if (!IsInteractiveBoardModeActive) return;
        if (flowController != null && flowController.CurrentState == RaceFlowState.Racing)
            MarkQuestionsExhaustedMidRace();
    }

    private void TryAdvanceToNextRound()
    {
        if (questionRoundManager == null) return;
        if (flowController != null && flowController.CurrentState != RaceFlowState.Racing) return;

        bool started = questionRoundManager.StartNextRound();
        if (!started)
            MarkQuestionsExhaustedMidRace();
    }

    private void MarkQuestionsExhaustedMidRace()
    {
        isWaitingForFirstRound = false;
        isBetweenRounds = false;
        pendingRoundCountdown = 0f;
        if (!allQuestionsExhaustedMidRace)
        {
            allQuestionsExhaustedMidRace = true;
            OnAllQuestionsExhaustedDuringRace?.Invoke();
        }
    }

    private void ClearPendingTimers()
    {
        isWaitingForFirstRound = false;
        isBetweenRounds = false;
        pendingRoundCountdown = 0f;
        allQuestionsExhaustedMidRace = false;
    }

    private bool CanChangeSetup()
    {
        if (gameModeController == null) return false;
        if (flowController != null) return flowController.CurrentState == RaceFlowState.Ready;
        return raceManager == null || raceManager.currentState == TenHorseRaceManager.RaceState.Ready;
    }

    private QuestionBankPayload LoadInteractiveBoardBank()
    {
        if (questionBankManager != null)
        {
            var selected = questionBankManager.GetActivePayload();
            if (selected != null && selected.questions != null && selected.questions.Count > 0)
                return selected;
        }

        if (QuestionBankLoader.TryLoadFromResources(teamQuestionBankResourcePath, out var bank, out _))
            return bank;
        if (QuestionBankLoader.TryLoadFromResources(QuestionBankLoader.DefaultSampleResourcePath, out var fallback, out _))
            return fallback;
        return QuestionBankLoader.CreateBuiltInSampleBank();
    }

    // ── Read-Only Standings & Progress Helpers (Zero Duplicated Math) ────
    public RaceHorseLaneMover GetTeamHorseMover(string teamId)
    {
        if (gameModeController == null || raceManager == null) return null;
        if (!gameModeController.TryGetHorseNumberForActor(teamId, out int horseNum)) return null;
        return raceManager.GetHorseByNumber(horseNum);
    }

    public float GetTeamProgress01(string teamId)
    {
        var mover = GetTeamHorseMover(teamId);
        if (mover == null || raceManager == null) return 0f;
        return mover.GetProgress01(raceManager.finishDistance);
    }

    public int GetTeamLiveRank(string teamId)
    {
        if (gameModeController == null || !gameModeController.TryGetHorseNumberForActor(teamId, out int horseNum))
            return 1;
        if (flowController != null)
            return flowController.GetLiveRankForHorse(horseNum);
        return 1;
    }

    public List<RaceHorseLaneMover> GetSortedActiveTeamMovers()
    {
        _standingScratch.Clear();
        if (raceManager == null || raceManager.horseMovers == null) return _standingScratch;

        for (int i = 0; i < raceManager.horseMovers.Count; i++)
        {
            if (raceManager.horseMovers[i] != null)
                _standingScratch.Add(raceManager.horseMovers[i]);
        }

        _standingScratch.Sort((a, b) =>
        {
            if (a.hasFinished && b.hasFinished) return a.finishRank.CompareTo(b.finishRank);
            if (a.hasFinished) return -1;
            if (b.hasFinished) return 1;
            int cmp = b.distanceTraveled.CompareTo(a.distanceTraveled);
            return cmp != 0 ? cmp : a.HorseNumber.CompareTo(b.HorseNumber);
        });

        return _standingScratch;
    }
}
