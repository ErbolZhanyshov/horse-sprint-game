using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Phase 21 — Modular, Mode-Aware Question Round Manager.
///
/// Responsibilities:
///   - Load & hold an educational question pool (from JSON or built-in sample bank)
///   - Start a question round using the active format's IQuestionDistributor
///     * Format 1 (MobileIndividualRace): same shared question for all active players
///     * Format 2 (InteractiveBoardTeamRace): distinct balanced question per team (2 or 3 teams)
///   - Accept & validate answers, enforce duplicate-answer prevention, track per-actor status
///   - Handle per-round timeouts cleanly (respecting Pause/Resume)
///   - End rounds and progress cleanly to the next round
///   - Emit decoupled C# events (OnCorrectAnswer, OnIncorrectAnswer, OnAnswerTimedOut)
///     so QuestionRaceBridge drives horse rewards/penalties without coupling to horse internals
/// </summary>
[DisallowMultipleComponent]
public class QuestionRoundManager : MonoBehaviour
{
    [Header("References (Auto-Resolved)")]
    public RaceGameModeController gameModeController;

    [Header("Question Loading & Round Behavior")]
    [Tooltip("Resources path (without .json) loaded automatically when no bank is injected.")]
    public string defaultQuestionResourcePath = QuestionBankLoader.DefaultSampleResourcePath;
    [Tooltip("Automatically ends the active round as soon as every active player/team has answered.")]
    public bool autoEndRoundWhenAllAnswered = true;
    [Tooltip("Automatically tick the active round timer inside Unity Update().")]
    public bool tickTimerInUpdate = true;

    [Header("Runtime Round Telemetry (Read-Only)")]
    [SerializeField] private QuestionRoundState currentState = QuestionRoundState.Idle;
    [SerializeField] private int currentRoundIndex = -1;
    [SerializeField] private int completedRoundsCount = 0;
    [SerializeField] private float roundElapsedSeconds = 0f;
    [SerializeField] private float roundTimeLimitSeconds = 0f;
    [SerializeField] private bool currentRoundStrictlyBalanced = true;

    // Decoupled C# events for UI, analytics, future Flutter/backend sync, and QuestionRaceBridge
    public event Action<int, IReadOnlyList<ActorQuestionAssignment>> OnRoundStarted;
    public event Action<QuestionAnswerResult> OnCorrectAnswer;
    public event Action<QuestionAnswerResult> OnIncorrectAnswer;
    public event Action<QuestionTimeoutResult> OnAnswerTimedOut;
    public event Action<QuestionAnswerResult> OnAnswerRejected;
    public event Action<QuestionRoundSummary> OnRoundEnded;
    public event Action OnAllRoundsCompleted;

    private RaceGameModeConfig _sessionConfig;
    private IQuestionDistributor _distributor;
    private readonly List<RaceCompetitorSlot> _activeActors = new List<RaceCompetitorSlot>(10);
    private readonly List<QuestionData> _questionPool = new List<QuestionData>();
    private readonly HashSet<string> _usedQuestionIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    private readonly List<ActorQuestionAssignment> _currentAssignments = new List<ActorQuestionAssignment>(10);
    private readonly Dictionary<string, ActorQuestionAssignment> _assignmentByActor = new Dictionary<string, ActorQuestionAssignment>(StringComparer.OrdinalIgnoreCase);
    private readonly List<QuestionRoundSummary> _roundHistory = new List<QuestionRoundSummary>();
    private int _nextRoundIndex = 0;
    private int _maxRoundsForSession = 0;
    private string _activeBankId = "";

    // Public read-only properties
    public QuestionRoundState CurrentState => currentState;
    public int CurrentRoundIndex => currentRoundIndex;
    public int CompletedRoundsCount => completedRoundsCount;
    public float RoundElapsedSeconds => roundElapsedSeconds;
    public float RoundTimeLimitSeconds => roundTimeLimitSeconds;
    public float RoundTimeRemainingSeconds => roundTimeLimitSeconds > 0f
        ? Mathf.Max(0f, roundTimeLimitSeconds - roundElapsedSeconds)
        : 0f;
    public bool CurrentRoundStrictlyBalanced => currentRoundStrictlyBalanced;
    public string ActiveBankId => _activeBankId;
    public int LoadedQuestionCount => _questionPool.Count;
    public int UnusedQuestionCount => Mathf.Max(0, _questionPool.Count - _usedQuestionIds.Count);
    public IReadOnlyList<ActorQuestionAssignment> CurrentAssignments => _currentAssignments;
    public IReadOnlyList<QuestionRoundSummary> RoundHistory => _roundHistory;

    void Awake()
    {
        if (gameModeController == null) gameModeController = GetComponent<RaceGameModeController>();
        if (gameModeController == null) gameModeController = FindAnyObjectByType<RaceGameModeController>();
    }

    void Update()
    {
        if (!tickTimerInUpdate) return;
        if (currentState == QuestionRoundState.Active)
            TickTimer(Time.deltaTime);
    }

    /// <summary>
    /// Loads questions from a Flutter-compatible JSON string into this manager's pool.
    /// </summary>
    public bool LoadQuestionsFromJson(string json, out List<string> errors, bool skipInvalidQuestions = false)
    {
        if (!QuestionBankLoader.TryLoadFromJson(json, out var bank, out errors, skipInvalidQuestions))
            return false;

        SetQuestionBank(bank);
        return true;
    }

    /// <summary>
    /// Loads the default Resources JSON sample bank (falling back to the built-in bank if needed).
    /// </summary>
    public bool LoadDefaultQuestionBank()
    {
        if (QuestionBankLoader.TryLoadFromResources(defaultQuestionResourcePath, out var bank, out _))
        {
            SetQuestionBank(bank);
            return true;
        }

        SetQuestionBank(QuestionBankLoader.CreateBuiltInSampleBank());
        return true;
    }

    public void SetQuestionBank(QuestionBankPayload bank)
    {
        _questionPool.Clear();
        _usedQuestionIds.Clear();
        _activeBankId = bank != null ? bank.bankId : "";

        if (bank == null || bank.questions == null)
            return;

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < bank.questions.Count; i++)
        {
            var q = bank.questions[i];
            if (q == null) continue;
            var copy = q.Clone();
            copy.Normalize();
            if (copy.IsValid(out _) && seen.Add(copy.questionId))
                _questionPool.Add(copy);
        }
    }

    /// <summary>
    /// Initializes a fresh question session for the given game mode config, active competitors, and optional question list.
    /// </summary>
    public bool InitializeSession(
        RaceGameModeConfig config,
        IReadOnlyList<RaceCompetitorSlot> actors,
        IReadOnlyList<QuestionData> questions = null,
        IQuestionDistributor customDistributor = null)
    {
        if (config == null)
        {
            Debug.LogError("[QuestionRounds] Cannot initialize session with null RaceGameModeConfig.");
            return false;
        }

        _sessionConfig = config.Clone();
        _sessionConfig.ValidateAndNormalize(out _);

        _activeActors.Clear();
        if (actors != null)
        {
            for (int i = 0; i < actors.Count; i++)
                _activeActors.Add(actors[i]);
        }

        if (_activeActors.Count == 0)
        {
            Debug.LogError("[QuestionRounds] Cannot initialize session with zero active actors.");
            return false;
        }

        if (questions != null)
        {
            var payload = new QuestionBankPayload
            {
                bankId = "INJECTED-SESSION-BANK",
                title = "Injected Question Bank",
                questions = new List<QuestionData>(questions)
            };
            SetQuestionBank(payload);
        }
        else if (_questionPool.Count == 0)
        {
            LoadDefaultQuestionBank();
        }

        _distributor = customDistributor ?? QuestionDistributorFactory.CreateForMode(_sessionConfig);
        _maxRoundsForSession = Mathf.Max(1, _sessionConfig.configuredQuestionCount);

        ResetSessionProgressOnly();
        return _questionPool.Count > 0;
    }

    /// <summary>
    /// Convenience initializer pulling active config & competitors directly from RaceGameModeController.
    /// </summary>
    public bool InitializeFromModeController(IReadOnlyList<QuestionData> questions = null)
    {
        if (gameModeController == null) gameModeController = GetComponent<RaceGameModeController>();
        if (gameModeController == null) gameModeController = FindAnyObjectByType<RaceGameModeController>();
        if (gameModeController == null)
        {
            Debug.LogError("[QuestionRounds] No RaceGameModeController found to initialize session.");
            return false;
        }

        gameModeController.RebuildCompetitorCache();
        return InitializeSession(gameModeController.ActiveConfig, gameModeController.ActiveCompetitors, questions);
    }

    /// <summary>
    /// Starts the next sequential question round. Returns false if all rounds are completed or pool is exhausted.
    /// </summary>
    public bool StartNextRound()
    {
        return StartRound(_nextRoundIndex);
    }

    /// <summary>
    /// Starts a specific round index (0-based), distributing questions according to the active game format.
    /// </summary>
    public bool StartRound(int roundIndex)
    {
        if (currentState == QuestionRoundState.Active || currentState == QuestionRoundState.Paused)
        {
            Debug.LogWarning($"[QuestionRounds] Cannot start round {roundIndex} while round {currentRoundIndex} is still {currentState}.");
            return false;
        }

        if (_sessionConfig == null || _distributor == null || _activeActors.Count == 0)
        {
            if (gameModeController != null)
                InitializeFromModeController();

            if (_sessionConfig == null || _distributor == null || _activeActors.Count == 0)
            {
                Debug.LogWarning("[QuestionRounds] Session is not initialized.");
                return false;
            }
        }

        if (_maxRoundsForSession > 0 && completedRoundsCount >= _maxRoundsForSession)
        {
            MarkAllRoundsCompleted();
            return false;
        }

        if (!_distributor.TryCreateRoundPlan(
                roundIndex,
                _activeActors,
                _questionPool,
                _usedQuestionIds,
                _sessionConfig,
                out RoundDistributionPlan plan,
                out string failureReason))
        {
            Debug.Log($"[QuestionRounds] No more rounds available: {failureReason}");
            MarkAllRoundsCompleted();
            return false;
        }

        _currentAssignments.Clear();
        _assignmentByActor.Clear();

        float resolvedLimit = 0f;
        for (int i = 0; i < plan.assignments.Count; i++)
        {
            var a = plan.assignments[i];
            _currentAssignments.Add(a);
            _assignmentByActor[a.actorId] = a;

            if (a.question != null && a.question.timeLimitSeconds > 0.01f)
            {
                resolvedLimit = resolvedLimit <= 0.01f
                    ? a.question.timeLimitSeconds
                    : Mathf.Min(resolvedLimit, a.question.timeLimitSeconds);
            }
        }

        if (resolvedLimit <= 0.01f)
            resolvedLimit = Mathf.Max(0f, _sessionConfig.defaultRoundTimeLimitSeconds);

        currentRoundIndex = roundIndex;
        _nextRoundIndex = roundIndex + 1;
        roundElapsedSeconds = 0f;
        roundTimeLimitSeconds = resolvedLimit;
        currentRoundStrictlyBalanced = plan.isStrictlyBalanced;
        currentState = QuestionRoundState.Active;

        Debug.Log($"[QuestionRounds] Round {currentRoundIndex} STARTED ({_sessionConfig.gameMode}, actors={_currentAssignments.Count}, limit={roundTimeLimitSeconds:F1}s, balanced={currentRoundStrictlyBalanced}).");
        OnRoundStarted?.Invoke(currentRoundIndex, _currentAssignments);
        return true;
    }

    public QuestionData GetAssignedQuestion(string actorId)
    {
        if (string.IsNullOrEmpty(actorId)) return null;
        return _assignmentByActor.TryGetValue(actorId, out var a) ? a.question : null;
    }

    public ActorQuestionAssignment GetAssignment(string actorId)
    {
        if (string.IsNullOrEmpty(actorId)) return null;
        return _assignmentByActor.TryGetValue(actorId, out var a) ? a : null;
    }

    public bool HasActorAnswered(string actorId)
    {
        var a = GetAssignment(actorId);
        return a != null && a.HasCompleted;
    }

    public ActorAnswerStatus GetActorStatus(string actorId)
    {
        var a = GetAssignment(actorId);
        return a != null ? a.status : ActorAnswerStatus.Pending;
    }

    public bool HaveAllActorsCompletedCurrentRound()
    {
        if (_currentAssignments.Count == 0) return false;
        for (int i = 0; i < _currentAssignments.Count; i++)
        {
            if (!_currentAssignments[i].HasCompleted)
                return false;
        }
        return true;
    }

    /// <summary>
    /// Accepts and validates an answer for an individual player or team in the active round.
    /// Prevents duplicate answers, validates option bounds and optional questionId, tracks status,
    /// and emits OnCorrectAnswer / OnIncorrectAnswer cleanly.
    /// </summary>
    public QuestionAnswerResult SubmitAnswer(
        string actorId,
        int selectedOptionIndex,
        string questionId = null,
        string sourceId = "Local")
    {
        if (currentState == QuestionRoundState.Paused)
            return Reject(actorId, selectedOptionIndex, questionId, sourceId, AnswerRejectionReason.RoundPaused);

        if (currentState != QuestionRoundState.Active)
            return Reject(actorId, selectedOptionIndex, questionId, sourceId, AnswerRejectionReason.NoActiveRound);

        if (string.IsNullOrEmpty(actorId) || !_assignmentByActor.TryGetValue(actorId, out var assignment) || assignment.question == null)
            return Reject(actorId, selectedOptionIndex, questionId, sourceId, AnswerRejectionReason.UnknownActor);

        if (assignment.HasCompleted)
            return Reject(actorId, selectedOptionIndex, assignment.question.questionId, sourceId, AnswerRejectionReason.DuplicateAnswer, assignment);

        if (!string.IsNullOrEmpty(questionId) &&
            !string.Equals(questionId.Trim(), assignment.question.questionId, StringComparison.OrdinalIgnoreCase))
        {
            return Reject(actorId, selectedOptionIndex, questionId, sourceId, AnswerRejectionReason.QuestionMismatch, assignment);
        }

        if (!assignment.question.IsValidOptionIndex(selectedOptionIndex))
            return Reject(actorId, selectedOptionIndex, assignment.question.questionId, sourceId, AnswerRejectionReason.InvalidOptionIndex, assignment);

        bool isCorrect = assignment.question.IsCorrectOption(selectedOptionIndex);
        assignment.selectedOptionIndex = selectedOptionIndex;
        assignment.responseTimeSeconds = roundElapsedSeconds;
        assignment.status = isCorrect ? ActorAnswerStatus.AnsweredCorrect : ActorAnswerStatus.AnsweredIncorrect;
        assignment.pointsAwarded = isCorrect ? assignment.question.pointValue : 0;

        var result = new QuestionAnswerResult
        {
            accepted = true,
            rejectionReason = AnswerRejectionReason.None,
            roundIndex = currentRoundIndex,
            actorId = assignment.actorId,
            displayName = assignment.displayName,
            horseNumber = assignment.horseNumber,
            isTeam = assignment.isTeam,
            questionId = assignment.question.questionId,
            selectedOptionIndex = selectedOptionIndex,
            correctOptionIndex = assignment.question.correctOptionIndex,
            status = assignment.status,
            pointsAwarded = assignment.pointsAwarded,
            responseTimeSeconds = assignment.responseTimeSeconds,
            sourceId = string.IsNullOrEmpty(sourceId) ? "Local" : sourceId
        };

        if (isCorrect)
            OnCorrectAnswer?.Invoke(result);
        else
            OnIncorrectAnswer?.Invoke(result);

        if (autoEndRoundWhenAllAnswered && currentState == QuestionRoundState.Active && HaveAllActorsCompletedCurrentRound())
        {
            EndCurrentRound(RoundEndReason.AllActorsAnswered);
        }

        return result;
    }

    /// <summary>
    /// Advances the active round timer by deltaTime seconds and processes timeout if the limit is reached.
    /// Deterministic and callable directly in unit tests.
    /// </summary>
    public void TickTimer(float deltaTime)
    {
        if (currentState != QuestionRoundState.Active) return;
        if (deltaTime <= 0f) return;

        roundElapsedSeconds += deltaTime;

        if (roundTimeLimitSeconds > 0f && roundElapsedSeconds >= roundTimeLimitSeconds)
        {
            roundElapsedSeconds = roundTimeLimitSeconds;
            HandleRoundTimeout();
        }
    }

    private void HandleRoundTimeout()
    {
        if (currentState != QuestionRoundState.Active) return;

        for (int i = 0; i < _currentAssignments.Count; i++)
        {
            var a = _currentAssignments[i];
            if (a.HasCompleted) continue;

            a.status = ActorAnswerStatus.TimedOut;
            a.responseTimeSeconds = roundTimeLimitSeconds;
            a.pointsAwarded = 0;

            var timeoutEvent = new QuestionTimeoutResult
            {
                roundIndex = currentRoundIndex,
                actorId = a.actorId,
                displayName = a.displayName,
                horseNumber = a.horseNumber,
                isTeam = a.isTeam,
                questionId = a.question != null ? a.question.questionId : string.Empty,
                timeLimitSeconds = roundTimeLimitSeconds
            };

            OnAnswerTimedOut?.Invoke(timeoutEvent);
        }

        EndCurrentRound(RoundEndReason.TimedOut);
    }

    public void PauseRound()
    {
        if (currentState == QuestionRoundState.Active)
            currentState = QuestionRoundState.Paused;
    }

    public void ResumeRound()
    {
        if (currentState == QuestionRoundState.Paused)
            currentState = QuestionRoundState.Active;
    }

    /// <summary>
    /// Ends the currently active or paused round cleanly and records a summary snapshot.
    /// </summary>
    public QuestionRoundSummary EndCurrentRound(RoundEndReason reason = RoundEndReason.ManualEnd)
    {
        if (currentState != QuestionRoundState.Active && currentState != QuestionRoundState.Paused)
            return null;

        var summary = new QuestionRoundSummary
        {
            roundIndex = currentRoundIndex,
            endReason = reason,
            elapsedSeconds = roundElapsedSeconds,
            timeLimitSeconds = roundTimeLimitSeconds,
            isStrictlyBalanced = currentRoundStrictlyBalanced
        };

        for (int i = 0; i < _currentAssignments.Count; i++)
            summary.assignments.Add(_currentAssignments[i]);

        _roundHistory.Add(summary);
        completedRoundsCount++;
        currentState = QuestionRoundState.Ended;

        Debug.Log($"[QuestionRounds] Round {currentRoundIndex} ENDED ({reason}) | Correct={summary.CorrectCount}, Incorrect={summary.IncorrectCount}, TimedOut={summary.TimedOutCount}");
        OnRoundEnded?.Invoke(summary);

        if (_maxRoundsForSession > 0 && completedRoundsCount >= _maxRoundsForSession)
        {
            MarkAllRoundsCompleted();
        }

        return summary;
    }

    /// <summary>
    /// Resets session round history and used-question tracking while retaining the loaded question bank and config.
    /// </summary>
    public void ResetSession()
    {
        ResetSessionProgressOnly();
    }

    private void ResetSessionProgressOnly()
    {
        _usedQuestionIds.Clear();
        _currentAssignments.Clear();
        _assignmentByActor.Clear();
        _roundHistory.Clear();
        currentRoundIndex = -1;
        _nextRoundIndex = 0;
        completedRoundsCount = 0;
        roundElapsedSeconds = 0f;
        roundTimeLimitSeconds = 0f;
        currentRoundStrictlyBalanced = true;
        currentState = QuestionRoundState.Idle;
    }

    private void MarkAllRoundsCompleted()
    {
        if (currentState == QuestionRoundState.Completed) return;
        currentState = QuestionRoundState.Completed;
        OnAllRoundsCompleted?.Invoke();
    }

    private QuestionAnswerResult Reject(
        string actorId,
        int selectedOptionIndex,
        string questionId,
        string sourceId,
        AnswerRejectionReason reason,
        ActorQuestionAssignment assignment = null)
    {
        var rejected = new QuestionAnswerResult
        {
            accepted = false,
            rejectionReason = reason,
            roundIndex = currentRoundIndex,
            actorId = actorId ?? string.Empty,
            displayName = assignment != null ? assignment.displayName : string.Empty,
            horseNumber = assignment != null ? assignment.horseNumber : 0,
            isTeam = assignment != null && assignment.isTeam,
            questionId = questionId ?? (assignment?.question != null ? assignment.question.questionId : string.Empty),
            selectedOptionIndex = selectedOptionIndex,
            correctOptionIndex = assignment?.question != null ? assignment.question.correctOptionIndex : -1,
            status = assignment != null ? assignment.status : ActorAnswerStatus.Pending,
            pointsAwarded = 0,
            responseTimeSeconds = roundElapsedSeconds,
            sourceId = sourceId ?? string.Empty
        };

        OnAnswerRejected?.Invoke(rejected);
        return rejected;
    }
}
