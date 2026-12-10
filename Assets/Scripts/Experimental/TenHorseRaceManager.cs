using System;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Phase 4 — Modular 10-horse competitive race manager for KyrgyzWorld_10Horse_Lineup_Test.unity.
///
/// Extends Phase 3 with:
///   - Individual per-horse speeds, multipliers, boost/penalty states, and progress tracking
///   - Extensible IRaceEventReceiver entry point for local simulation (and future Flutter/backend events)
///   - Individual horse finish detection, finish time recording, and duplicate-safe finish ranking
///   - Pack-spread telemetry for dynamic competitive camera framing
///
/// Preserved Phase 3 Controls:
///   SPACE = Start race
///   P     = Pause / Resume
///   R     = Reset race (restores all 10 horses to start line in Idle & clears rankings)
///   V     = Cycle race follow camera views (handled by TenHorseRaceCamera)
/// </summary>
public class TenHorseRaceManager : MonoBehaviour, IRaceEventReceiver
{
    public enum RaceState
    {
        Ready = 0,
        Racing = 1,
        Paused = 2,
        Finished = 3
    }

    [Header("Phase 16 — Dynamic Question-Based Race Balancing")]
    [Tooltip("Enables automatic virtual race distance & speed balancing from configuredQuestionCount (locked before Countdown).")]
    public bool enableDynamicQuestionBalancing = true;
    [Tooltip("Total questions configured for this race session (15 = ideal baseline).")]
    [Range(1, 100)]
    public int configuredQuestionCount = 15;
    [Tooltip("Configurable continuous balancing parameters (baseline 15Q = 800m virtual distance, 12.0 m/s).")]
    public RaceBalancingSettings balancingSettings = new RaceBalancingSettings();
    [Tooltip("Active locked balancing profile computed at race Reset / before Countdown (Read-Only).")]
    [SerializeField] private ResolvedRaceBalance activeBalance;

    public ResolvedRaceBalance ActiveBalance => activeBalance;
    public float PhysicalTrackLength => trackPath != null
        ? trackPath.physicalTrackLength
        : (balancingSettings != null ? balancingSettings.physicalTrackLength : 2000.0f);

    [Header("Configurable Base Race Settings (Auto-Populated When Dynamic Balancing Enabled)")]
    [Tooltip("Effective base virtual forward speed in m/s assigned equally to all 10 horses at race start.")]
    public float raceSpeed = 12.0f;
    [Tooltip("Default forward acceleration in m/s^2.")]
    public float raceAcceleration = 10.0f;
    [Tooltip("Default forward deceleration in m/s^2.")]
    public float raceDeceleration = 12.0f;
    [Tooltip("Effective virtual finish distance in meters (mapped cleanly onto the 225m physical track).")]
    public float finishDistance = 800.0f;
    [Tooltip("Keep horses centered inside the gently curving fenced racetrack while preserving exact lane spacing.")]
    public bool followTrackCurve = true;

    [Header("Configurable Answer Boost & Penalty Settings")]
    [Tooltip("Speed multiplier for a correct answer boost (e.g., 1.32 = +32% speed).")]
    [Range(1.05f, 1.80f)]
    public float correctBoostMultiplier = 1.32f;
    [Tooltip("Duration in seconds of a correct-answer speed boost.")]
    [Range(0.5f, 10.0f)]
    public float correctBoostDuration = 3.0f;
    [Tooltip("Speed multiplier for an incorrect answer penalty (e.g., 0.68 = -32% speed, never stops horse).")]
    [Range(0.35f, 0.95f)]
    public float incorrectSlowMultiplier = 0.68f;
    [Tooltip("Duration in seconds of an incorrect-answer slowdown penalty.")]
    [Range(0.5f, 10.0f)]
    public float incorrectSlowDuration = 2.5f;
    [Tooltip("How fast individual horse speed multipliers blend smoothly toward target (units/sec).")]
    [Range(0.5f, 8.0f)]
    public float multiplierBlendSpeed = 2.4f;

    [Header("Runtime State (Read-Only)")]
    public RaceState currentState = RaceState.Ready;
    public float raceTimer = 0f;
    public float leadDistance = 0f;
    public int finishedCount = 0;

    [Header("References")]
    public KyrgyzTrackPath trackPath;
    public HorseStartingLineupManager lineupManager;
    public TenHorseRaceCamera raceCamera;
    public TenHorseCompetitionHUD competitionHud;
    [Tooltip("When true, RaceFlowController owns validated SPACE/P/R input so Start initiates the countdown.")]
    public bool externalInputManaged = false;
    public List<RaceHorseLaneMover> horseMovers = new List<RaceHorseLaneMover>();
    public List<HorseFinishRecord> finishOrder = new List<HorseFinishRecord>();

    // Phase 21 — Preserves all 10 scene horses non-destructively when a mode (e.g. 2-3 team race) runs a subset
    private readonly List<RaceHorseLaneMover> _allHorseMovers = new List<RaceHorseLaneMover>(10);
    public IReadOnlyList<RaceHorseLaneMover> AllHorseMovers => _allHorseMovers;

    // Extensible C# events for future UI / analytics / external adapters
    public event Action<RaceAnswerEvent> OnAnswerEventApplied;
    public event Action<HorseFinishRecord> OnHorseFinished;
    public event Action<IReadOnlyList<HorseFinishRecord>> OnRaceCompleted;
    public event Action<IReadOnlyList<RaceHorseLaneMover>> OnActiveHorsesChanged;

    // Duplicate-finish guard
    private readonly HashSet<int> _finishedHorseNumbers = new HashSet<int>();

    // Sorted (Z, CenterX) samples read directly from existing Fence_L_* / Fence_R_* transforms (read-only)
    private readonly List<Vector2> _trackCenterSamples = new List<Vector2>();
    private float _startTrackCenterX = 1.40f;

    // Fallback Phase 3 HUD styles (only used if TenHorseCompetitionHUD is absent)
    private GUIStyle _boxStyle;
    private GUIStyle _titleStyle;
    private GUIStyle _textStyle;
    private GUIStyle _finishBannerStyle;
    private bool _stylesReady;

    void Awake()
    {
        if (trackPath == null) trackPath = FindAnyObjectByType<KyrgyzTrackPath>();
        if (lineupManager == null) lineupManager = GetComponent<HorseStartingLineupManager>();
        if (raceCamera == null) raceCamera = FindAnyObjectByType<TenHorseRaceCamera>();
        if (competitionHud == null) competitionHud = GetComponent<TenHorseCompetitionHUD>();

        BuildTrackCenterlineFromFences();
        RecalculateAndApplyBalancing();
        DiscoverAndInitializeHorses();
    }

    /// <summary>
    /// Sets the total question count for the next race and recalculates balanced virtual distance,
    /// horse speed, and question progression impact. Only takes effect in Ready state (never mid-race!).
    /// </summary>
    public bool ConfigureQuestionCount(int questionCount, bool applyImmediatelyIfReady = true)
    {
        configuredQuestionCount = Mathf.Clamp(questionCount, 1, 100);
        if (applyImmediatelyIfReady && currentState == RaceState.Ready)
        {
            RecalculateAndApplyBalancing();
            return true;
        }
        return false;
    }

    /// <summary>
    /// Computes and locks the active balancing profile before Countdown so pacing remains consistent throughout the race.
    /// </summary>
    public ResolvedRaceBalance RecalculateAndApplyBalancing()
    {
        if (balancingSettings == null)
            balancingSettings = new RaceBalancingSettings();

        activeBalance = balancingSettings.CalculateForQuestionCount(configuredQuestionCount);

        if (enableDynamicQuestionBalancing)
        {
            finishDistance = activeBalance.virtualRaceDistance;
            raceSpeed = activeBalance.effectiveBaseSpeed;
            correctBoostMultiplier = activeBalance.effectiveBoostMultiplier;
            correctBoostDuration = activeBalance.effectiveBoostDuration;
            incorrectSlowMultiplier = activeBalance.effectiveSlowMultiplier;
            incorrectSlowDuration = activeBalance.effectiveSlowDuration;
        }
        else
        {
            activeBalance.virtualRaceDistance = finishDistance;
            activeBalance.effectiveBaseSpeed = raceSpeed;
            activeBalance.correctProgressBonusMeters = 0f;
        }

        for (int i = 0; i < horseMovers.Count; i++)
        {
            if (horseMovers[i] != null)
                horseMovers[i].baseSpeed = raceSpeed;
        }

        Debug.Log($"[TenHorseRace] Balancing locked: {activeBalance}");
        return activeBalance;
    }

    void Start()
    {
        if (currentState == RaceState.Ready)
            ResetRace();
    }

    void Update()
    {
        if (!externalInputManaged)
            HandleInput();

        if (currentState == RaceState.Racing)
        {
            float dt = Time.deltaTime;
            raceTimer += dt;
            float maxDist = 0f;

            for (int i = 0; i < horseMovers.Count; i++)
            {
                var mover = horseMovers[i];
                if (mover == null) continue;

                // Keep per-horse base tuning synced with Inspector defaults before race modifies individual multipliers
                mover.acceleration = raceAcceleration;
                mover.deceleration = raceDeceleration;
                mover.multiplierBlendSpeed = multiplierBlendSpeed;

                bool justFinished = mover.StepRace(
                    dt,
                    finishDistance,
                    raceTimer,
                    isRacing: true,
                    isPaused: false,
                    followTrackCurve: followTrackCurve,
                    sampleTrackCenterX: SampleTrackCenterX,
                    physicalTrackLength: PhysicalTrackLength);

                if (mover.distanceTraveled > maxDist)
                    maxDist = mover.distanceTraveled;

                if (justFinished)
                {
                    RecordHorseFinish(mover);
                }
            }

            leadDistance = maxDist;

            // Complete race once ALL horses have individually crossed the finish line
            if (horseMovers.Count > 0 && finishedCount >= horseMovers.Count)
            {
                CompleteRace();
            }
        }
        else if (currentState == RaceState.Paused)
        {
            for (int i = 0; i < horseMovers.Count; i++)
            {
                if (horseMovers[i] != null)
                    horseMovers[i].StepRace(0f, finishDistance, raceTimer, isRacing: false, isPaused: true, followTrackCurve, SampleTrackCenterX, PhysicalTrackLength);
            }
        }
        else
        {
            // Ready or Finished — stationary in Idle
            for (int i = 0; i < horseMovers.Count; i++)
            {
                if (horseMovers[i] != null)
                    horseMovers[i].StepRace(Time.deltaTime, finishDistance, raceTimer, isRacing: false, isPaused: false, followTrackCurve, SampleTrackCenterX, PhysicalTrackLength);
            }
        }
    }

    // ── Extensible Answer Event API (Local Sim now; Flutter/Backend later) ──
    public bool SubmitAnswerEvent(RaceAnswerEvent answerEvent)
    {
        if (currentState != RaceState.Racing)
        {
            Debug.Log($"[TenHorseRace] Ignored {answerEvent.outcome} event for Horse {answerEvent.horseNumber} (state={currentState}).");
            return false;
        }

        var mover = GetHorseByNumber(answerEvent.horseNumber);
        if (mover == null)
        {
            Debug.LogWarning($"[TenHorseRace] Horse {answerEvent.horseNumber} not found.");
            return false;
        }

        if (mover.hasFinished)
        {
            Debug.Log($"[TenHorseRace] Ignored {answerEvent.outcome} event for Horse {answerEvent.horseNumber} (already finished #{mover.finishRank}).");
            return false;
        }

        if (answerEvent.outcome == RaceAnswerOutcome.Correct)
        {
            float bonusMeters = enableDynamicQuestionBalancing ? activeBalance.correctProgressBonusMeters : 0f;
            mover.ApplySpeedModifier(HorseSpeedState.Boost, correctBoostMultiplier, correctBoostDuration, bonusMeters);
            Debug.Log($"[TenHorseRace] BOOST -> Horse {answerEvent.horseNumber} ({correctBoostMultiplier:F2}x for {correctBoostDuration:F1}s, +{bonusMeters:F1}m surge, src={answerEvent.sourceId})");
        }
        else
        {
            mover.ApplySpeedModifier(HorseSpeedState.Slow, incorrectSlowMultiplier, incorrectSlowDuration, 0f);
            Debug.Log($"[TenHorseRace] SLOW  -> Horse {answerEvent.horseNumber} ({incorrectSlowMultiplier:F2}x for {incorrectSlowDuration:F1}s, src={answerEvent.sourceId})");
        }

        OnAnswerEventApplied?.Invoke(answerEvent);
        return true;
    }

    public bool TriggerCorrectAnswer(int horseNumber)
    {
        return SubmitAnswerEvent(new RaceAnswerEvent(horseNumber, RaceAnswerOutcome.Correct, "LocalSim"));
    }

    public bool TriggerIncorrectAnswer(int horseNumber)
    {
        return SubmitAnswerEvent(new RaceAnswerEvent(horseNumber, RaceAnswerOutcome.Incorrect, "LocalSim"));
    }

    public RaceHorseLaneMover GetHorseByNumber(int horseNumber)
    {
        for (int i = 0; i < horseMovers.Count; i++)
        {
            if (horseMovers[i] != null && horseMovers[i].HorseNumber == horseNumber)
                return horseMovers[i];
        }
        // Fallback by 1-based list index only when full roster is active and HorseNumber is unassigned
        if (_allHorseMovers.Count == 0 || horseMovers.Count == _allHorseMovers.Count)
        {
            int idx = horseNumber - 1;
            if (idx >= 0 && idx < horseMovers.Count && horseMovers[idx] != null && horseMovers[idx].HorseNumber <= 0)
                return horseMovers[idx];
        }
        return null;
    }

    /// <summary>
    /// Phase 21 — Non-destructively selects which of the 10 preserved horses participate in the next race
    /// (e.g., 2 or 3 horses for InteractiveBoardTeamRace, or up to 10 for MobileIndividualRace).
    /// Only allowed in Ready state so active races are never disrupted mid-run.
    /// </summary>
    public bool SetActiveHorseNumbers(IReadOnlyCollection<int> activeHorseNumbers)
    {
        if (currentState != RaceState.Ready)
        {
            Debug.LogWarning($"[TenHorseRace] Cannot change active horses in state '{currentState}' (only allowed in Ready).");
            return false;
        }

        if (_allHorseMovers.Count == 0)
            DiscoverAndInitializeHorses();

        if (activeHorseNumbers == null || activeHorseNumbers.Count == 0)
            return RestoreAllHorsesActive();

        var activeSet = new HashSet<int>(activeHorseNumbers);
        horseMovers.Clear();

        for (int i = 0; i < _allHorseMovers.Count; i++)
        {
            var mover = _allHorseMovers[i];
            if (mover == null) continue;

            int hNum = mover.HorseNumber > 0 ? mover.HorseNumber : (i + 1);
            bool shouldBeActive = activeSet.Contains(hNum);

            mover.baseSpeed = raceSpeed;
            mover.acceleration = raceAcceleration;
            mover.deceleration = raceDeceleration;
            mover.multiplierBlendSpeed = multiplierBlendSpeed;
            mover.ResetToStart();

            if (mover.gameObject.activeSelf != shouldBeActive)
                mover.gameObject.SetActive(shouldBeActive);

            if (shouldBeActive)
                horseMovers.Add(mover);
        }

        if (horseMovers.Count == 0)
            return RestoreAllHorsesActive();

        if (raceCamera != null)
            raceCamera.SnapToGroup();

        OnActiveHorsesChanged?.Invoke(horseMovers);
        Debug.Log($"[TenHorseRace] Active horses updated: {horseMovers.Count}/{_allHorseMovers.Count} participating.");
        return true;
    }

    /// <summary>
    /// Restores all 10 preserved horses to active participation in the race (Ready state only).
    /// </summary>
    public bool RestoreAllHorsesActive()
    {
        if (currentState != RaceState.Ready)
            return false;

        if (_allHorseMovers.Count == 0)
            DiscoverAndInitializeHorses();

        horseMovers.Clear();
        for (int i = 0; i < _allHorseMovers.Count; i++)
        {
            var mover = _allHorseMovers[i];
            if (mover == null) continue;
            if (!mover.gameObject.activeSelf)
                mover.gameObject.SetActive(true);
            mover.baseSpeed = raceSpeed;
            mover.ResetToStart();
            horseMovers.Add(mover);
        }

        if (raceCamera != null)
            raceCamera.SnapToGroup();

        OnActiveHorsesChanged?.Invoke(horseMovers);
        return true;
    }

    // ── Public Race Controls (Phase 3 Compatible) ────────────────────────
    public void StartRace()
    {
        if (currentState == RaceState.Ready)
        {
            // Ensure every horse starts with identical base speed
            for (int i = 0; i < horseMovers.Count; i++)
            {
                if (horseMovers[i] != null)
                {
                    horseMovers[i].baseSpeed = raceSpeed;
                    horseMovers[i].acceleration = raceAcceleration;
                    horseMovers[i].deceleration = raceDeceleration;
                    horseMovers[i].multiplierBlendSpeed = multiplierBlendSpeed;
                }
            }
            currentState = RaceState.Racing;
            Debug.Log("[TenHorseRace] Race STARTED! All " + horseMovers.Count + " horses entering Gallop at base speed " + raceSpeed.ToString("F1") + " m/s.");
        }
        else if (currentState == RaceState.Paused)
        {
            currentState = RaceState.Racing;
            Debug.Log("[TenHorseRace] Race RESUMED.");
        }
    }

    public void TogglePause()
    {
        if (currentState == RaceState.Racing)
        {
            currentState = RaceState.Paused;
            Debug.Log("[TenHorseRace] Race PAUSED at " + leadDistance.ToString("F1") + "m.");
        }
        else if (currentState == RaceState.Paused)
        {
            currentState = RaceState.Racing;
            Debug.Log("[TenHorseRace] Race RESUMED.");
        }
    }

    private void RecordHorseFinish(RaceHorseLaneMover mover)
    {
        int num = mover.HorseNumber;
        if (_finishedHorseNumbers.Contains(num))
            return; // strict guard against duplicate finish entries

        _finishedHorseNumbers.Add(num);
        int rank = finishOrder.Count + 1;
        mover.finishRank = rank;

        var record = new HorseFinishRecord
        {
            rank = rank,
            horseNumber = num,
            laneLabel = mover.LaneLabel,
            finishTime = mover.finishTime,
            finalDistance = mover.distanceTraveled
        };

        finishOrder.Add(record);
        finishedCount = finishOrder.Count;

        Debug.Log($"[TenHorseRace] FINISH #{rank}: Horse {num} ({mover.LaneLabel}) at {record.finishTime:F2}s ({record.finalDistance:F1}m)");
        OnHorseFinished?.Invoke(record);
    }

    private void CompleteRace()
    {
        currentState = RaceState.Finished;
        for (int i = 0; i < horseMovers.Count; i++)
        {
            if (horseMovers[i] != null)
                horseMovers[i].StopAtFinish();
        }
        Debug.Log($"[TenHorseRace] RACE COMPLETED! All {finishedCount} horses finished. Winner: Horse {(finishOrder.Count > 0 ? finishOrder[0].horseNumber : 0)} ({(finishOrder.Count > 0 ? finishOrder[0].finishTime : 0f):F2}s).");
        OnRaceCompleted?.Invoke(finishOrder);
    }

    public void ResetRace()
    {
        currentState = RaceState.Ready;
        raceTimer = 0f;
        leadDistance = 0f;
        finishedCount = 0;
        finishOrder.Clear();
        _finishedHorseNumbers.Clear();

        RecalculateAndApplyBalancing();

        for (int i = 0; i < horseMovers.Count; i++)
        {
            if (horseMovers[i] != null)
            {
                horseMovers[i].baseSpeed = raceSpeed;
                horseMovers[i].acceleration = raceAcceleration;
                horseMovers[i].deceleration = raceDeceleration;
                horseMovers[i].multiplierBlendSpeed = multiplierBlendSpeed;
                horseMovers[i].ResetToStart();
            }
        }

        if (raceCamera != null)
            raceCamera.SnapToGroup();

        Debug.Log("[TenHorseRace] Race RESET to Start Line (Ready / Idle).");
    }

    /// <summary>
    /// Computes the horizontal & forward center of the 10-horse racing pack for camera tracking.
    /// </summary>
    public Vector3 GetGroupCenter()
    {
        GetPackBounds(out Vector3 center, out _, out _, out _);
        return center;
    }

    /// <summary>
    /// Computes pack centroid plus longitudinal spread (leadZ - trailZ) so the competitive
    /// camera can frame leaders and chasers cleanly as horses separate during the race.
    /// </summary>
    public void GetPackBounds(out Vector3 center, out float zSpread, out float leadZ, out float trailZ)
    {
        if (horseMovers.Count == 0)
        {
            center = new Vector3(_startTrackCenterX, 0f, 5f);
            zSpread = 0f;
            leadZ = 5f;
            trailZ = 5f;
            return;
        }

        Vector3 sum = Vector3.zero;
        int valid = 0;
        float minZ = float.MaxValue;
        float maxZ = float.MinValue;

        for (int i = 0; i < horseMovers.Count; i++)
        {
            if (horseMovers[i] != null)
            {
                Vector3 p = horseMovers[i].transform.position;
                sum += p;
                if (p.z < minZ) minZ = p.z;
                if (p.z > maxZ) maxZ = p.z;
                valid++;
            }
        }

        if (valid == 0)
        {
            center = new Vector3(_startTrackCenterX, 0f, 5f);
            zSpread = 0f;
            leadZ = 5f;
            trailZ = 5f;
            return;
        }

        center = sum / valid;
        leadZ = maxZ;
        trailZ = minZ;
        zSpread = Mathf.Max(0f, maxZ - minZ);
    }

    public float SampleTrackCenterX(float z)
    {
        if (trackPath != null)
            return trackPath.SampleCenterX(z);

        if (_trackCenterSamples.Count == 0) return _startTrackCenterX;
        if (z <= _trackCenterSamples[0].x) return _trackCenterSamples[0].y;
        int last = _trackCenterSamples.Count - 1;
        if (z >= _trackCenterSamples[last].x) return _trackCenterSamples[last].y;

        for (int i = 0; i < last; i++)
        {
            if (z >= _trackCenterSamples[i].x && z <= _trackCenterSamples[i + 1].x)
            {
                float t = Mathf.InverseLerp(_trackCenterSamples[i].x, _trackCenterSamples[i + 1].x, z);
                return Mathf.Lerp(_trackCenterSamples[i].y, _trackCenterSamples[i + 1].y, t);
            }
        }
        return _startTrackCenterX;
    }

    // ── Input (Phase 3 Core Keys Preserved) ──────────────────────────────
    private void HandleInput()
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

        if (startKey) StartRace();
        else if (pauseKey) TogglePause();
        else if (resetKey) ResetRace();
    }

    // ── Discovery & Read-Only Fence Centerline Sampling ──────────────────
    private void DiscoverAndInitializeHorses()
    {
        horseMovers.Clear();
        _allHorseMovers.Clear();
        var ids = GetComponentsInChildren<HorseLaneIdentity>(true);
        Array.Sort(ids, (a, b) => a.laneIndex.CompareTo(b.laneIndex));

        float startZ = lineupManager != null ? lineupManager.startLineZ : 5.0f;
        _startTrackCenterX = SampleTrackCenterX(startZ);

        for (int i = 0; i < ids.Length; i++)
        {
            var mover = ids[i].GetComponent<RaceHorseLaneMover>();
            if (mover == null) mover = ids[i].gameObject.AddComponent<RaceHorseLaneMover>();
            mover.InitializeLane(_startTrackCenterX, i, raceSpeed);
            _allHorseMovers.Add(mover);
            horseMovers.Add(mover);
        }
    }

    private void BuildTrackCenterlineFromFences()
    {
        _trackCenterSamples.Clear();
        if (trackPath != null)
        {
            _startTrackCenterX = trackPath.SampleCenterX(lineupManager != null ? lineupManager.startLineZ : 5.0f);
            return;
        }

        var leftFences  = new List<Vector2>();
        var rightFences = new List<Vector2>();

        var allTransforms = FindObjectsByType<Transform>();
        foreach (var t in allTransforms)
        {
            string nm = t.name;
            if (nm.StartsWith("Fence_L_"))
                leftFences.Add(new Vector2(t.position.z, t.position.x));
            else if (nm.StartsWith("Fence_R_"))
                rightFences.Add(new Vector2(t.position.z, t.position.x));
        }

        if (leftFences.Count >= 2 && rightFences.Count >= 2)
        {
            leftFences.Sort((a, b) => a.x.CompareTo(b.x));
            rightFences.Sort((a, b) => a.x.CompareTo(b.x));

            float maxFenceZ = Mathf.Max(leftFences[leftFences.Count - 1].x, rightFences[rightFences.Count - 1].x);
            for (float z = -5f; z <= maxFenceZ + 10f; z += 5f)
            {
                float lx = SampleSortedList(leftFences, z);
                float rx = SampleSortedList(rightFences, z);
                _trackCenterSamples.Add(new Vector2(z, 0.5f * (lx + rx)));
            }
            _startTrackCenterX = SampleTrackCenterX(lineupManager != null ? lineupManager.startLineZ : 5.0f);
        }
        else
        {
            _startTrackCenterX = lineupManager != null ? lineupManager.trackCenterX : 1.40f;
        }
    }

    private static float SampleSortedList(List<Vector2> pts, float z)
    {
        if (z <= pts[0].x) return pts[0].y;
        int last = pts.Count - 1;
        if (z >= pts[last].x) return pts[last].y;
        for (int i = 0; i < last; i++)
        {
            if (z >= pts[i].x && z <= pts[i + 1].x)
            {
                float t = Mathf.InverseLerp(pts[i].x, pts[i + 1].x, z);
                return Mathf.Lerp(pts[i].y, pts[i + 1].y, t);
            }
        }
        return pts[last].y;
    }

    // ── Fallback Minimal HUD (Deferred to TenHorseCompetitionHUD when present) ──
    private void InitStyles()
    {
        if (_stylesReady) return;

        Texture2D bg = new Texture2D(1, 1);
        bg.SetPixel(0, 0, new Color(0.06f, 0.09f, 0.13f, 0.85f));
        bg.Apply();

        _boxStyle = new GUIStyle(GUI.skin.box);
        _boxStyle.normal.background = bg;
        _boxStyle.padding = new RectOffset(12, 12, 10, 10);

        _titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, richText = true };
        _titleStyle.normal.textColor = Color.white;

        _textStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, richText = true };
        _textStyle.normal.textColor = new Color(0.92f, 0.94f, 0.96f);

        _finishBannerStyle = new GUIStyle(GUI.skin.box)
        {
            fontSize = 24,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            richText = true
        };
        _finishBannerStyle.normal.background = bg;
        _finishBannerStyle.normal.textColor = new Color(1.0f, 0.85f, 0.25f);

        _stylesReady = true;
    }

    void OnGUI()
    {
        // When the modular Phase 4 TenHorseCompetitionHUD is attached and enabled, let it draw the unified UI.
        if (competitionHud != null && competitionHud.enabled)
            return;

        InitStyles();

        string stateColor = currentState switch
        {
            RaceState.Ready    => "#80CBC4",
            RaceState.Racing   => "#66BB6A",
            RaceState.Paused   => "#FFD54F",
            RaceState.Finished => "#FF8A65",
            _ => "#FFFFFF"
        };

        GUILayout.BeginArea(new Rect(16, 16, 285, 200), _boxStyle);
        GUILayout.Label("<b>10-Horse Race Prototype</b>", _titleStyle);
        GUILayout.Label($"Status: <b><color={stateColor}>{currentState}</color></b>  |  {leadDistance:F0}m / {finishDistance:F0}m", _textStyle);
        GUILayout.Label($"Time: {raceTimer:F1}s  |  Finished: {finishedCount}/{horseMovers.Count}", _textStyle);
        GUILayout.Space(4);
        GUILayout.Label("<b>SPACE</b> = Start  |  <b>P</b> = Pause/Resume", _textStyle);
        GUILayout.Label("<b>R</b> = Reset  |  <b>V</b> = Camera View", _textStyle);
        GUILayout.Space(6);

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Start [Space]", GUILayout.Height(26))) StartRace();
        if (GUILayout.Button(currentState == RaceState.Paused ? "Resume [P]" : "Pause [P]", GUILayout.Height(26))) TogglePause();
        if (GUILayout.Button("Reset [R]", GUILayout.Height(26))) ResetRace();
        GUILayout.EndHorizontal();

        GUILayout.EndArea();
    }
}
