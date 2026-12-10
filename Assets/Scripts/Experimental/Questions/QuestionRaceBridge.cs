using System;
using UnityEngine;

/// <summary>
/// Clean integration contract translating question round outcomes into race performance events
/// without coupling the question system to horse movement internals.
/// </summary>
public interface IQuestionRaceOutcomeHandler
{
    bool HandleCorrectAnswer(QuestionAnswerResult result);
    bool HandleIncorrectAnswer(QuestionAnswerResult result);
    bool HandleTimeout(QuestionTimeoutResult result);
}

/// <summary>
/// Phase 21 — Decoupled Integration Bridge connecting QuestionRoundManager to the existing
/// horse racing boost/penalty infrastructure (RaceParticipantManager -> RaceFlowController -> TenHorseRaceManager).
///
/// Architectural guarantees:
///   - ZERO direct manipulation of RaceHorseLaneMover velocity, multipliers, or physics
///   - ZERO duplication of boost/penalty math or Phase 16 balancing formulas
///   - Clean handling of Correct Answer, Incorrect Answer, and Timeout events for BOTH formats:
///       * MobileIndividualRace (routes via RaceParticipantManager -> RaceFlowController -> TenHorseRaceManager)
///       * InteractiveBoardTeamRace (updates team stats + routes via RaceFlowController -> TenHorseRaceManager)
///   - Synchronizes Pause / Resume / Finish / Reset lifecycle with RaceFlowController
/// </summary>
[DisallowMultipleComponent]
public class QuestionRaceBridge : MonoBehaviour, IQuestionRaceOutcomeHandler
{
    [Header("Question & Mode Systems (Auto-Resolved)")]
    public RaceGameModeController gameModeController;
    public QuestionRoundManager questionRoundManager;

    [Header("Existing Race Systems (Auto-Resolved)")]
    public RaceFlowController flowController;
    public TenHorseRaceManager raceManager;
    public RaceParticipantManager participantManager;

    [Header("Lifecycle Sync Options")]
    [Tooltip("Automatically sync QuestionRoundManager Pause/Resume/Finish/Reset with RaceFlowController.")]
    public bool syncWithRaceFlowLifecycle = true;

    [Tooltip("When true, automatically starts Round 0 as soon as the race transitions from Countdown to Racing.")]
    public bool autoStartFirstRoundOnRaceStart = false;

    [Header("Runtime Integration Telemetry (Read-Only)")]
    [SerializeField] private int correctEventsApplied;
    [SerializeField] private int incorrectEventsApplied;
    [SerializeField] private int timeoutEventsProcessed;
    [SerializeField] private int timeoutPenaltiesApplied;
    [SerializeField] private int eventsIgnoredByRaceState;

    // Downstream telemetry events (for future HUD feedback, audio cues, or analytics)
    public event Action<QuestionAnswerResult, bool> OnCorrectOutcomeProcessed;
    public event Action<QuestionAnswerResult, bool> OnIncorrectOutcomeProcessed;
    public event Action<QuestionTimeoutResult, bool> OnTimeoutOutcomeProcessed;

    public int CorrectEventsApplied => correctEventsApplied;
    public int IncorrectEventsApplied => incorrectEventsApplied;
    public int TimeoutEventsProcessed => timeoutEventsProcessed;
    public int TimeoutPenaltiesApplied => timeoutPenaltiesApplied;
    public int EventsIgnoredByRaceState => eventsIgnoredByRaceState;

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
        if (flowController == null) flowController = GetComponent<RaceFlowController>();
        if (flowController == null) flowController = FindAnyObjectByType<RaceFlowController>();
        if (raceManager == null) raceManager = GetComponent<TenHorseRaceManager>();
        if (raceManager == null) raceManager = FindAnyObjectByType<TenHorseRaceManager>();
        if (participantManager == null) participantManager = GetComponent<RaceParticipantManager>();
        if (participantManager == null) participantManager = FindAnyObjectByType<RaceParticipantManager>();
    }

    public void Subscribe()
    {
        if (_subscribed) return;
        _subscribed = true;

        if (questionRoundManager != null)
        {
            questionRoundManager.OnCorrectAnswer += HandleCorrectAnswerEvent;
            questionRoundManager.OnIncorrectAnswer += HandleIncorrectAnswerEvent;
            questionRoundManager.OnAnswerTimedOut += HandleTimeoutEvent;
        }

        if (flowController != null)
        {
            flowController.OnStateChanged += HandleRaceStateChanged;
            flowController.OnSessionReset += HandleRaceSessionReset;
        }
    }

    public void Unsubscribe()
    {
        if (!_subscribed) return;
        _subscribed = false;

        if (questionRoundManager != null)
        {
            questionRoundManager.OnCorrectAnswer -= HandleCorrectAnswerEvent;
            questionRoundManager.OnIncorrectAnswer -= HandleIncorrectAnswerEvent;
            questionRoundManager.OnAnswerTimedOut -= HandleTimeoutEvent;
        }

        if (flowController != null)
        {
            flowController.OnStateChanged -= HandleRaceStateChanged;
            flowController.OnSessionReset -= HandleRaceSessionReset;
        }
    }

    private void HandleCorrectAnswerEvent(QuestionAnswerResult result) => HandleCorrectAnswer(result);
    private void HandleIncorrectAnswerEvent(QuestionAnswerResult result) => HandleIncorrectAnswer(result);
    private void HandleTimeoutEvent(QuestionTimeoutResult result) => HandleTimeout(result);

    // ── IQuestionRaceOutcomeHandler Implementation ───────────────────────
    public bool HandleCorrectAnswer(QuestionAnswerResult result)
    {
        if (!result.accepted) return false;

        bool applied = RouteOutcomeToExistingRaceSystem(
            result.actorId,
            result.horseNumber,
            result.isTeam,
            RaceAnswerOutcome.Correct,
            isTimeout: false,
            pointsAwarded: result.pointsAwarded,
            sourceTag: $"Question:{result.questionId}:{result.actorId}");

        if (applied) correctEventsApplied++;
        else eventsIgnoredByRaceState++;

        OnCorrectOutcomeProcessed?.Invoke(result, applied);
        return applied;
    }

    public bool HandleIncorrectAnswer(QuestionAnswerResult result)
    {
        if (!result.accepted) return false;

        bool applied = RouteOutcomeToExistingRaceSystem(
            result.actorId,
            result.horseNumber,
            result.isTeam,
            RaceAnswerOutcome.Incorrect,
            isTimeout: false,
            pointsAwarded: 0,
            sourceTag: $"Question:{result.questionId}:{result.actorId}");

        if (applied) incorrectEventsApplied++;
        else eventsIgnoredByRaceState++;

        OnIncorrectOutcomeProcessed?.Invoke(result, applied);
        return applied;
    }

    public bool HandleTimeout(QuestionTimeoutResult result)
    {
        timeoutEventsProcessed++;

        bool shouldPenalize = gameModeController == null
            || gameModeController.ActiveConfig == null
            || gameModeController.ActiveConfig.timeoutAppliesPenalty;

        bool appliedPenalty = false;
        if (shouldPenalize)
        {
            appliedPenalty = RouteOutcomeToExistingRaceSystem(
                result.actorId,
                result.horseNumber,
                result.isTeam,
                RaceAnswerOutcome.Incorrect,
                isTimeout: true,
                pointsAwarded: 0,
                sourceTag: $"Timeout:{result.questionId}:{result.actorId}");

            if (appliedPenalty) timeoutPenaltiesApplied++;
            else eventsIgnoredByRaceState++;
        }
        else if (result.isTeam && gameModeController != null)
        {
            gameModeController.RecordTeamOutcome(result.actorId, isCorrect: false, isTimeout: true, pointsAwarded: 0);
        }

        OnTimeoutOutcomeProcessed?.Invoke(result, appliedPenalty);
        return appliedPenalty;
    }

    /// <summary>
    /// Reuses existing RaceParticipantManager / RaceFlowController / TenHorseRaceManager boost & penalty pipeline.
    /// </summary>
    private bool RouteOutcomeToExistingRaceSystem(
        string actorId,
        int horseNumber,
        bool isTeam,
        RaceAnswerOutcome outcome,
        bool isTimeout,
        int pointsAwarded,
        string sourceTag)
    {
        // Format 1 (Individual student): reuse RaceParticipantManager so participant stats & boost/penalty stay synced
        if (!isTeam && participantManager != null && participantManager.GetParticipantById(actorId) != null)
        {
            var submission = new ParticipantAnswerSubmission(actorId, outcome, assignedHorseNumber: horseNumber);
            return participantManager.SubmitParticipantAnswer(submission);
        }

        // Resolve horse number from mode controller if not already specified
        if (horseNumber <= 0 && gameModeController != null)
            gameModeController.TryGetHorseNumberForActor(actorId, out horseNumber);

        if (horseNumber <= 0)
        {
            Debug.LogWarning($"[QuestionRaceBridge] Could not resolve valid horseNumber for actor '{actorId}'.");
            return false;
        }

        // Route strictly through existing IRaceEventReceiver (RaceFlowController -> TenHorseRaceManager)
        var raceEvent = new RaceAnswerEvent(horseNumber, outcome, sourceTag);
        bool accepted = false;

        if (flowController != null)
            accepted = flowController.SubmitAnswerEvent(raceEvent);
        else if (raceManager != null)
            accepted = raceManager.SubmitAnswerEvent(raceEvent);

        if (accepted && isTeam && gameModeController != null)
        {
            gameModeController.RecordTeamOutcome(
                actorId,
                isCorrect: !isTimeout && outcome == RaceAnswerOutcome.Correct,
                isTimeout: isTimeout,
                pointsAwarded: pointsAwarded);
        }

        return accepted;
    }

    // ── Race Lifecycle Synchronization ───────────────────────────────────
    private void HandleRaceStateChanged(RaceFlowState previous, RaceFlowState next)
    {
        if (!syncWithRaceFlowLifecycle || questionRoundManager == null)
            return;

        if (next == RaceFlowState.Paused)
        {
            questionRoundManager.PauseRound();
        }
        else if (previous == RaceFlowState.Paused && next == RaceFlowState.Racing)
        {
            questionRoundManager.ResumeRound();
        }
        else if (next == RaceFlowState.Finished)
        {
            if (questionRoundManager.CurrentState == QuestionRoundState.Active ||
                questionRoundManager.CurrentState == QuestionRoundState.Paused)
            {
                questionRoundManager.EndCurrentRound(RoundEndReason.RaceEnded);
            }
        }
        else if (next == RaceFlowState.Racing && (previous == RaceFlowState.Countdown || previous == RaceFlowState.Ready))
        {
            if (autoStartFirstRoundOnRaceStart && questionRoundManager.CurrentState == QuestionRoundState.Idle)
            {
                if (questionRoundManager.InitializeFromModeController())
                    questionRoundManager.StartNextRound();
            }
        }
    }

    private void HandleRaceSessionReset()
    {
        ResetTelemetry();
        if (syncWithRaceFlowLifecycle && questionRoundManager != null)
            questionRoundManager.ResetSession();
    }

    public void ResetTelemetry()
    {
        correctEventsApplied = 0;
        incorrectEventsApplied = 0;
        timeoutEventsProcessed = 0;
        timeoutPenaltiesApplied = 0;
        eventsIgnoredByRaceState = 0;
    }
}
