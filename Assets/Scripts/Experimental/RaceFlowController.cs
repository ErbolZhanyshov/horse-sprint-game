using System;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Phase 5 — Centralized Race Flow & Game State Controller for KyrgyzWorld_10Horse_Lineup_Test.unity.
///
/// Sits cleanly on top of TenHorseRaceManager (without rewriting movement, lane-locking, or finish math)
/// to enforce validated state transitions, manage the 3-2-1-GO countdown, compute dynamic live rankings,
/// and expose clean IRaceFlowReceiver + IRaceEventReceiver entry points for both local dev controls and
/// future Flutter/backend orchestration.
///
/// Validated State Transitions:
///   Ready     -> Countdown (RequestStartCountdown)
///   Countdown -> Racing    (automatic when countdown completes; duplicate start ignored)
///   Racing    <-> Paused   (RequestPause / RequestResume / RequestTogglePause)
///   Racing    -> Finished  (automatic when all horses finish in TenHorseRaceManager)
///   ANY State -> Ready     (RequestReset)
///   Finished  -> Racing    (FORBIDDEN without RequestReset)
/// </summary>
[DisallowMultipleComponent]
public class RaceFlowController : MonoBehaviour, IRaceFlowReceiver, IRaceEventReceiver
{
    [Header("References")]
    public TenHorseRaceManager raceManager;
    public TenHorseRaceCamera raceCamera;

    [Header("Configurable Countdown Settings")]
    [Tooltip("Number of countdown steps before GO! (default: 3 -> 3, 2, 1, GO!).")]
    [Range(1, 10)]
    public int countdownSeconds = 3;
    [Tooltip("Duration in seconds of each countdown digit (default: 1.0s).")]
    [Range(0.25f, 2.5f)]
    public float secondsPerCountdownStep = 1.0f;
    [Tooltip("How long the 'GO!' banner remains visible after race start.")]
    [Range(0.2f, 2.0f)]
    public float goBannerDuration = 0.85f;

    [Header("Runtime Flow State (Read-Only)")]
    [SerializeField] private RaceFlowState currentState = RaceFlowState.Ready;
    [SerializeField] private string countdownDisplayText = "";
    [SerializeField] private float countdownRemaining = 0f;
    [SerializeField] private float goBannerTimer = 0f;
    [SerializeField] private int completedRacesCount = 0;

    // Events for UI & future external integration
    public event Action<RaceFlowState, RaceFlowState> OnStateChanged;
    public event Action<string> OnCountdownTextChanged;
    public event Action OnSessionReset;

    // Pre-allocated live standings list (zero per-frame GC alloc)
    private readonly List<LiveHorseStanding> _liveStandings = new List<LiveHorseStanding>(10);
    private readonly List<RaceHorseLaneMover> _sortScratch = new List<RaceHorseLaneMover>(10);
    private bool _externalCountdownManaged = false;
    private bool _hasStartedExternalSession = false;

    // Public read-only accessors
    public RaceFlowState CurrentState => currentState;
    public string CountdownDisplayText => countdownDisplayText;
    public float CountdownRemaining => countdownRemaining;
    public bool IsShowingGoBanner => goBannerTimer > 0f;
    public bool IsExternalCountdownManaged => _externalCountdownManaged;
    public int CompletedRacesCount => completedRacesCount;
    public IReadOnlyList<LiveHorseStanding> LiveStandings => _liveStandings;

    /// <summary>
    /// Normalized [0..1] pulse within the current countdown digit for subtle scale/alpha animation.
    /// </summary>
    public float CountdownStepProgress01
    {
        get
        {
            if (currentState == RaceFlowState.Countdown && secondsPerCountdownStep > 0.01f)
            {
                float remInStep = countdownRemaining % secondsPerCountdownStep;
                if (remInStep <= 0.0001f) remInStep = secondsPerCountdownStep;
                return 1f - Mathf.Clamp01(remInStep / secondsPerCountdownStep);
            }
            if (goBannerTimer > 0f && goBannerDuration > 0.01f)
                return 1f - Mathf.Clamp01(goBannerTimer / goBannerDuration);
            return 0f;
        }
    }

    void Awake()
    {
        if (raceManager == null) raceManager = GetComponent<TenHorseRaceManager>();
        if (raceManager == null) raceManager = FindAnyObjectByType<TenHorseRaceManager>();
        if (raceCamera == null) raceCamera = FindAnyObjectByType<TenHorseRaceCamera>();

        if (raceManager != null)
        {
            // RaceFlowController owns validated SPACE/P/R input so Start goes through Countdown
            raceManager.externalInputManaged = true;
        }
    }

    void OnEnable()
    {
        if (raceManager != null)
            raceManager.OnRaceCompleted += HandleManagerRaceCompleted;
    }

    void OnDisable()
    {
        if (raceManager != null)
            raceManager.OnRaceCompleted -= HandleManagerRaceCompleted;
    }

    void Start()
    {
        // Guarantee clean Ready state on Play Mode startup without wiping an active external bridge session
        if (!_hasStartedExternalSession && currentState == RaceFlowState.Ready)
            RequestReset();
    }

    void Update()
    {
        HandleFlowInput();

        if (currentState == RaceFlowState.Countdown)
        {
            if (!_externalCountdownManaged)
                StepCountdown(Time.deltaTime);
        }
        else if (currentState == RaceFlowState.Racing)
        {
            if (goBannerTimer > 0f)
            {
                goBannerTimer = Mathf.Max(0f, goBannerTimer - Time.deltaTime);
                if (goBannerTimer <= 0f)
                    SetCountdownText("");
            }
        }

        RefreshLiveStandings();
    }

    // ── Centralized Input (No Conflicts with Phase 3/4) ──────────────────
    private void HandleFlowInput()
    {
        bool startKey = false;
        bool pauseKey = false;
        bool resetKey = false;

#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.spaceKey.wasPressedThisFrame) startKey = true;
            if (kb.pKey.wasPressedThisFrame)     pauseKey = true;
            if (kb.rKey.wasPressedThisFrame)     resetKey = true;
        }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.Space)) startKey = true;
        if (Input.GetKeyDown(KeyCode.P))     pauseKey = true;
        if (Input.GetKeyDown(KeyCode.R))     resetKey = true;
#endif

        if (resetKey)
            RequestReset();
        else if (startKey)
            RequestStartCountdown();
        else if (pauseKey)
            RequestTogglePause();
    }

    // ── Validated State Transitions (IRaceFlowReceiver) ──────────────────
    public bool RequestStartCountdown()
    {
        if (currentState != RaceFlowState.Ready)
        {
            Debug.Log($"[RaceFlow] Ignored Start request in state '{currentState}' (only allowed from Ready).");
            return false;
        }

        _externalCountdownManaged = false;

        // Lock dynamic question-based race configuration right before Countdown begins
        if (raceManager != null)
            raceManager.RecalculateAndApplyBalancing();

        countdownRemaining = Mathf.Max(1, countdownSeconds) * Mathf.Max(0.25f, secondsPerCountdownStep);
        goBannerTimer = 0f;
        TransitionTo(RaceFlowState.Countdown);
        UpdateCountdownLabelFromRemaining();
        Debug.Log($"[RaceFlow] Countdown STARTED ({countdownSeconds}..1..GO!). Horses held in Idle.");
        return true;
    }

    /// <summary>
    /// Phase 25 — Synchronizes Unity's Countdown HUD/camera/audio with the authoritative backend
    /// countdown in Individual Mobile Race mode without letting Unity drift independently.
    /// </summary>
    public bool SyncExternalCountdown(int remainingSeconds, int totalSeconds)
    {
        if (currentState == RaceFlowState.Racing || currentState == RaceFlowState.Finished)
            return false;

        _hasStartedExternalSession = true;
        _externalCountdownManaged = true;
        int safeTotal = Mathf.Clamp(totalSeconds > 0 ? totalSeconds : 3, 1, 10);
        int safeRem = Mathf.Clamp(remainingSeconds, 0, safeTotal);

        if (currentState == RaceFlowState.Ready)
        {
            if (raceManager != null)
                raceManager.RecalculateAndApplyBalancing();

            countdownSeconds = safeTotal;
            goBannerTimer = 0f;
            TransitionTo(RaceFlowState.Countdown);
        }

        countdownRemaining = safeRem * Mathf.Max(0.25f, secondsPerCountdownStep);
        SetCountdownText(safeRem > 0 ? safeRem.ToString() : "GO!");
        Debug.Log($"[RaceFlow] External synchronized countdown tick: {safeRem}/{safeTotal}");
        return true;
    }

    /// <summary>
    /// Phase 25 — Programmatically launches the actual 3D horse race immediately when the
    /// authoritative backend synchronized countdown hits GO! (No manual Unity Start button press needed.)
    /// </summary>
    public bool StartRaceImmediatelyFromAuthoritativeSignal()
    {
        if (currentState == RaceFlowState.Racing)
            return true;
        if (currentState != RaceFlowState.Ready && currentState != RaceFlowState.Countdown)
        {
            Debug.Log($"[RaceFlow] Ignored authoritative start in state '{currentState}'.");
            return false;
        }

        _hasStartedExternalSession = true;
        _externalCountdownManaged = false;

        if (currentState == RaceFlowState.Ready && raceManager != null)
            raceManager.RecalculateAndApplyBalancing();

        countdownRemaining = 0f;
        SetCountdownText("GO!");
        goBannerTimer = goBannerDuration;

        TransitionTo(RaceFlowState.Racing);
        if (raceManager != null)
            raceManager.StartRace();

        Debug.Log("[RaceFlow] Authoritative GO! Individual mobile race started automatically without manual Unity button.");
        return true;
    }

    public bool RequestPause()
    {
        if (currentState != RaceFlowState.Racing)
        {
            Debug.Log($"[RaceFlow] Ignored Pause request in state '{currentState}' (only allowed during Racing).");
            return false;
        }

        if (raceManager != null)
            raceManager.TogglePause();

        TransitionTo(RaceFlowState.Paused);
        Debug.Log($"[RaceFlow] Race PAUSED at {(raceManager != null ? raceManager.raceTimer : 0f):F2}s.");
        return true;
    }

    public bool RequestResume()
    {
        if (currentState != RaceFlowState.Paused)
        {
            Debug.Log($"[RaceFlow] Ignored Resume request in state '{currentState}' (only allowed from Paused).");
            return false;
        }

        if (raceManager != null)
            raceManager.TogglePause();

        TransitionTo(RaceFlowState.Racing);
        Debug.Log($"[RaceFlow] Race RESUMED at {(raceManager != null ? raceManager.raceTimer : 0f):F2}s.");
        return true;
    }

    public bool RequestTogglePause()
    {
        if (currentState == RaceFlowState.Racing) return RequestPause();
        if (currentState == RaceFlowState.Paused) return RequestResume();

        Debug.Log($"[RaceFlow] Ignored Pause/Resume toggle in state '{currentState}'.");
        return false;
    }

    public void RequestReset()
    {
        _externalCountdownManaged = false;
        countdownRemaining = 0f;
        goBannerTimer = 0f;
        SetCountdownText("");

        if (raceManager != null)
            raceManager.ResetRace();

        if (raceCamera != null)
            raceCamera.SnapToGroup();

        TransitionTo(RaceFlowState.Ready);
        RefreshLiveStandings();
        OnSessionReset?.Invoke();
        Debug.Log("[RaceFlow] Session RESET -> Ready (all 10 horses Idle at start line).");
    }

    // ── Validated Answer Event Forwarding (IRaceEventReceiver) ───────────
    public bool SubmitAnswerEvent(RaceAnswerEvent answerEvent)
    {
        if (currentState != RaceFlowState.Racing)
        {
            Debug.Log($"[RaceFlow] Blocked {answerEvent.outcome} event for Horse {answerEvent.horseNumber} (flow state={currentState}).");
            return false;
        }
        return raceManager != null && raceManager.SubmitAnswerEvent(answerEvent);
    }

    public bool TriggerCorrectAnswer(int horseNumber)
    {
        return SubmitAnswerEvent(new RaceAnswerEvent(horseNumber, RaceAnswerOutcome.Correct, "LocalSim"));
    }

    public bool TriggerIncorrectAnswer(int horseNumber)
    {
        return SubmitAnswerEvent(new RaceAnswerEvent(horseNumber, RaceAnswerOutcome.Incorrect, "LocalSim"));
    }

    // ── Countdown Stepping ───────────────────────────────────────────────
    private void StepCountdown(float dt)
    {
        countdownRemaining -= dt;

        if (countdownRemaining <= 0f)
        {
            countdownRemaining = 0f;
            SetCountdownText("GO!");
            goBannerTimer = goBannerDuration;

            TransitionTo(RaceFlowState.Racing);
            if (raceManager != null)
                raceManager.StartRace();

            Debug.Log("[RaceFlow] GO! All 10 horses launched simultaneously into Racing.");
        }
        else
        {
            UpdateCountdownLabelFromRemaining();
        }
    }

    private void UpdateCountdownLabelFromRemaining()
    {
        float step = Mathf.Max(0.25f, secondsPerCountdownStep);
        int digit = Mathf.Clamp(Mathf.CeilToInt(countdownRemaining / step), 1, Mathf.Max(1, countdownSeconds));
        SetCountdownText(digit.ToString());
    }

    private void SetCountdownText(string text)
    {
        if (countdownDisplayText == text) return;
        countdownDisplayText = text;
        if (!string.IsNullOrEmpty(text))
            Debug.Log($"[RaceFlow] Countdown: {text}");
        OnCountdownTextChanged?.Invoke(text);
    }

    private void HandleManagerRaceCompleted(IReadOnlyList<HorseFinishRecord> finalOrder)
    {
        if (currentState != RaceFlowState.Racing) return;

        goBannerTimer = 0f;
        SetCountdownText("");
        completedRacesCount++;
        TransitionTo(RaceFlowState.Finished);
        RefreshLiveStandings();
        Debug.Log($"[RaceFlow] Session FINISHED (Completed Races: {completedRacesCount}). Press R or Reset for New Race.");
    }

    private void TransitionTo(RaceFlowState next)
    {
        if (currentState == next) return;
        var prev = currentState;
        currentState = next;
        OnStateChanged?.Invoke(prev, next);
    }

    // ── Dynamic Live Ranking Calculation ─────────────────────────────────
    public void RefreshLiveStandings()
    {
        _liveStandings.Clear();
        _sortScratch.Clear();

        if (raceManager == null || raceManager.horseMovers == null) return;

        for (int i = 0; i < raceManager.horseMovers.Count; i++)
        {
            var m = raceManager.horseMovers[i];
            if (m != null) _sortScratch.Add(m);
        }

        _sortScratch.Sort((a, b) =>
        {
            // Finished horses always lead in exact recorded finishRank order
            if (a.hasFinished && b.hasFinished)
                return a.finishRank.CompareTo(b.finishRank);
            if (a.hasFinished) return -1;
            if (b.hasFinished) return 1;

            // Active horses sorted by actual scene distance traveled (descending)
            int distCmp = b.distanceTraveled.CompareTo(a.distanceTraveled);
            if (distCmp != 0) return distCmp;

            // Deterministic tie-break by horse number
            return a.HorseNumber.CompareTo(b.HorseNumber);
        });

        float finDist = raceManager.finishDistance;
        for (int i = 0; i < _sortScratch.Count; i++)
        {
            var m = _sortScratch[i];
            _liveStandings.Add(new LiveHorseStanding
            {
                liveRank = m.hasFinished ? m.finishRank : (i + 1),
                horseNumber = m.HorseNumber,
                laneLabel = m.LaneLabel,
                distanceTraveled = m.distanceTraveled,
                progress01 = m.GetProgress01(finDist),
                currentSpeed = m.currentSpeed,
                speedMultiplier = m.currentSpeedMultiplier,
                speedState = m.speedState,
                stateTimeRemaining = m.stateTimeRemaining,
                hasFinished = m.hasFinished,
                finishTime = m.finishTime
            });
        }
    }

    /// <summary>
    /// Helper for UI to quickly look up a horse's current dynamic rank (1..10).
    /// </summary>
    public int GetLiveRankForHorse(int horseNumber)
    {
        for (int i = 0; i < _liveStandings.Count; i++)
        {
            if (_liveStandings[i].horseNumber == horseNumber)
                return _liveStandings[i].liveRank;
        }
        return horseNumber;
    }

    public static string FormatRaceTime(float seconds)
    {
        if (seconds < 0f) seconds = 0f;
        int mins = Mathf.FloorToInt(seconds / 60f);
        float secs = seconds - mins * 60f;
        return $"{mins:00}:{secs:00.00}";
    }
}
