using System;
using UnityEngine;

/// <summary>
/// Phase 13.2 — Lightweight, mobile-optimized Racing Taigan Dog Companion Manager.
///
/// Coordinates BOTH realistic Kyrgyz Taigan dogs (White & Black) running TOGETHER as a close pair
/// on the SAME SIDE of the racetrack, strictly OUTSIDE the left wooden barrier/fence (Fence_L at CenterX - 7.60m),
/// in a SINGLE Update() loop with zero per-frame GC allocations and zero physics/colliders.
///
/// Verified Track Geometry (KyrgyzWorld_10Horse_Lineup_Test.unity):
///   - 10 Horse Lanes:     CenterX - 6.075m .. CenterX + 6.075m
///   - Left Wooden Fence:  CenterX - 7.60m  (outer face ~ CenterX - 7.74m)
///   - White Taigan Pair:  CenterX - 8.12m  (strictly exterior of Fence_L, inner side of pair)
///   - Black Taigan Pair:  CenterX - 8.72m  (strictly exterior of Fence_L, outer side of pair, clear of Track_Flag_L at -9.20m)
///   - Left Spectators:    CenterX - 9.56m and further out
/// </summary>
[DisallowMultipleComponent]
public class RaceTaiganCompanionManager : MonoBehaviour
{
    [Serializable]
    public class TaiganRunnerSlot
    {
        [Header("Identity & Scene References")]
        public string dogId = "WhiteTaigan";
        public string coatLabel = "White";
        public Transform rootTransform;
        public Animator animator;

        [Header("Exterior Track-Side Formation Settings (Same Side, Outside Fence)")]
        [Tooltip("-1 = Left exterior meadow (outside Fence_L at -7.60m). Both dogs share the same sideSign.")]
        public float sideSign = -1f;
        [Tooltip("Base lateral distance from track centerline (must be > 7.74m to stay outside wooden fence).")]
        public float baseLateralOffset = 8.12f;
        [Tooltip("Minimum safe exterior offset (strictly outside wooden fence at 7.60m).")]
        public float minSafeLateralOffset = 8.00f;
        [Tooltip("Maximum safe exterior offset (clear of Track_Flag_L at 9.20m and spectators at 9.56m+).")]
        public float maxSafeLateralOffset = 8.26f;

        [Header("Natural Pair Stagger & Subtle Organic Motion")]
        [Tooltip("Longitudinal offset relative to shared pair center (meters; slight natural stagger).")]
        public float formationLongitudinalOffset = 0.25f;
        public float idleStartPhase = 0.0f;
        public float runPhaseOffset = 0.0f;
        public float surgeFrequency = 0.58f;
        public float surgeAmplitudeMeters = 0.22f;
        public float lateralWeaveFrequency = 0.72f;
        public float lateralWeaveAmplitude = 0.05f;
        public float finishStopExtraMeters = 0.35f;

        [Header("Runtime Telemetry (Read-Only)")]
        [SerializeField] private float distanceTraveled;
        [SerializeField] private float currentSpeed;
        [SerializeField] private float currentLateralOffset;
        [SerializeField] private bool hasFinished;
        [SerializeField] private float finishTime;
        [SerializeField] private string currentAnimState = "RaceIdle";
        [SerializeField] private float currentAnimSpeed = 1f;

        public float DistanceTraveled => distanceTraveled;
        public float CurrentSpeed => currentSpeed;
        public float CurrentLateralOffset => currentLateralOffset;
        public bool HasFinished => hasFinished;
        public float FinishTime => finishTime;
        public string CurrentAnimState => currentAnimState;
        public float CurrentAnimSpeed => currentAnimSpeed;

        internal float _savedSpeedBeforePause;
        internal float _savedAnimSpeedBeforePause = 1f;
        internal bool _isPaused;
        internal bool _isRunningAnim;

        internal void SetTelemetry(float dist, float spd, float latOff, bool fin, float finT, string animSt, float animSpd)
        {
            distanceTraveled = dist;
            currentSpeed = spd;
            currentLateralOffset = latOff;
            hasFinished = fin;
            finishTime = finT;
            currentAnimState = animSt;
            currentAnimSpeed = animSpd;
        }
    }

    [Header("Existing Race Systems (Auto-Discovered)")]
    public RaceFlowController flowController;
    public TenHorseRaceManager raceManager;
    public HorseStartingLineupManager lineupManager;

    [Header("Racing Companion Pair (BOTH on Left Exterior Meadow Outside Fence_L)")]
    public TaiganRunnerSlot whiteTaigan = new TaiganRunnerSlot
    {
        dogId = "WhiteTaigan",
        coatLabel = "White",
        sideSign = -1f,
        baseLateralOffset = 8.12f,
        minSafeLateralOffset = 8.00f,
        maxSafeLateralOffset = 8.26f,
        formationLongitudinalOffset = 0.28f,
        idleStartPhase = 0.0f,
        runPhaseOffset = 0.0f,
        surgeFrequency = 0.58f,
        surgeAmplitudeMeters = 0.20f,
        lateralWeaveFrequency = 0.76f,
        lateralWeaveAmplitude = 0.05f,
        finishStopExtraMeters = 0.40f
    };

    public TaiganRunnerSlot blackTaigan = new TaiganRunnerSlot
    {
        dogId = "BlackTaigan",
        coatLabel = "Black",
        sideSign = -1f,
        baseLateralOffset = 8.72f,
        minSafeLateralOffset = 8.58f,
        maxSafeLateralOffset = 8.86f,
        formationLongitudinalOffset = -0.28f,
        idleStartPhase = 0.05f,
        runPhaseOffset = 2.05f,
        surgeFrequency = 0.54f,
        surgeAmplitudeMeters = 0.20f,
        lateralWeaveFrequency = 0.68f,
        lateralWeaveAmplitude = 0.05f,
        finishStopExtraMeters = -0.05f
    };

    [Header("Movement & Stride Tuning")]
    [Tooltip("Ground Y level of the exterior meadow alongside the racetrack.")]
    public float trackGroundY = 0.0f;
    [Tooltip("Forward acceleration (m/s^2) on race launch & surges.")]
    public float acceleration = 15.5f;
    [Tooltip("Deceleration (m/s^2) when settling after finish line.")]
    public float finishDeceleration = 18.0f;
    [Tooltip("Minimum active running speed while accompanying pack (m/s).")]
    public float minRunSpeed = 8.4f;
    [Tooltip("Maximum active running speed during surges/catchup (m/s).")]
    public float maxRunSpeed = 16.8f;
    [Tooltip("Ground speed (m/s) corresponding to 1.0x dog_run animation clip speed.")]
    public float runAnimReferenceSpeed = 9.5f;

    [Header("Animator State Names")]
    public string idleStateName = "RaceIdle";
    public string runStateName = "RaceRun";

    private int _idleHash;
    private int _runHash;
    private float _startLineZ = 5.0f;
    private float _raceElapsed;
    private RaceFlowState _lastObservedState = RaceFlowState.Ready;
    private bool _initialized;

    public float StartLineZ => _startLineZ;
    public RaceFlowState LastObservedState => _lastObservedState;

    void Awake()
    {
        ResolveReferences();
        _idleHash = Animator.StringToHash(idleStateName);
        _runHash = Animator.StringToHash(runStateName);
    }

    void OnEnable()
    {
        ResolveReferences();
        if (flowController != null)
        {
            flowController.OnSessionReset -= HandleSessionReset;
            flowController.OnSessionReset += HandleSessionReset;
            flowController.OnStateChanged -= HandleFlowStateChanged;
            flowController.OnStateChanged += HandleFlowStateChanged;
        }
    }

    void OnDisable()
    {
        if (flowController != null)
        {
            flowController.OnSessionReset -= HandleSessionReset;
            flowController.OnStateChanged -= HandleFlowStateChanged;
        }
    }

    void Start()
    {
        ResolveReferences();
        _startLineZ = lineupManager != null ? lineupManager.startLineZ : 5.0f;
        ResetBothDogsToStart();
        _initialized = true;
    }

    public void ResolveReferences()
    {
        if (flowController == null) flowController = FindAnyObjectByType<RaceFlowController>();
        if (raceManager == null) raceManager = FindAnyObjectByType<TenHorseRaceManager>();
        if (lineupManager == null) lineupManager = FindAnyObjectByType<HorseStartingLineupManager>();

        ResolveSlotAnimator(whiteTaigan);
        ResolveSlotAnimator(blackTaigan);
    }

    private void ResolveSlotAnimator(TaiganRunnerSlot slot)
    {
        if (slot == null || slot.rootTransform == null) return;
        if (slot.animator == null)
            slot.animator = slot.rootTransform.GetComponentInChildren<Animator>(true);
        if (slot.animator != null)
        {
            slot.animator.applyRootMotion = false;
            slot.animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }
    }

    private RaceFlowState GetEffectiveRaceState()
    {
        if (flowController != null) return flowController.CurrentState;
        if (raceManager == null) return RaceFlowState.Ready;
        return raceManager.currentState switch
        {
            TenHorseRaceManager.RaceState.Racing => RaceFlowState.Racing,
            TenHorseRaceManager.RaceState.Paused => RaceFlowState.Paused,
            TenHorseRaceManager.RaceState.Finished => RaceFlowState.Finished,
            _ => RaceFlowState.Ready
        };
    }

    private void HandleSessionReset()
    {
        ResetBothDogsToStart();
    }

    private void HandleFlowStateChanged(RaceFlowState previous, RaceFlowState next)
    {
        if (next == RaceFlowState.Ready)
        {
            ResetBothDogsToStart();
        }
        else if (next == RaceFlowState.Paused)
        {
            PauseDog(whiteTaigan);
            PauseDog(blackTaigan);
        }
        else if (previous == RaceFlowState.Paused && next == RaceFlowState.Racing)
        {
            ResumeDog(whiteTaigan);
            ResumeDog(blackTaigan);
        }
        else if (next == RaceFlowState.Racing && (previous == RaceFlowState.Countdown || previous == RaceFlowState.Ready))
        {
            StartDogRunning(whiteTaigan);
            StartDogRunning(blackTaigan);
        }
        _lastObservedState = next;
    }

    public void ResetBothDogsToStart()
    {
        _startLineZ = lineupManager != null ? lineupManager.startLineZ : 5.0f;
        _raceElapsed = 0f;
        _lastObservedState = RaceFlowState.Ready;
        ResetSingleDog(whiteTaigan);
        ResetSingleDog(blackTaigan);
    }

    private void ResetSingleDog(TaiganRunnerSlot slot)
    {
        if (slot == null || slot.rootTransform == null) return;

        float lat = Mathf.Clamp(slot.baseLateralOffset, slot.minSafeLateralOffset, slot.maxSafeLateralOffset);
        float startZ = _startLineZ + slot.formationLongitudinalOffset;
        Vector3 pos = ComputeExteriorTrackPosition(startZ, slot.sideSign, lat);
        Quaternion rot = ComputeTrackTangentRotation(startZ);

        slot.rootTransform.position = pos;
        slot.rootTransform.rotation = rot;
        slot._isPaused = false;
        slot._isRunningAnim = false;
        slot._savedSpeedBeforePause = 0f;
        slot._savedAnimSpeedBeforePause = 1f;

        // Gentle alert standing breathing during Ready/Countdown (keeps both dogs standing ready on all four paws before GO!)
        float idleSpd = slot.baseLateralOffset < 8.4f ? 0.24f : 0.28f;
        if (slot.animator != null)
        {
            slot.animator.enabled = true;
            slot.animator.speed = idleSpd;
            slot.animator.Play(_idleHash, 0, slot.idleStartPhase);
        }

        slot.SetTelemetry(0f, 0f, slot.sideSign * lat, false, 0f, idleStateName, idleSpd);
    }

    private void StartDogRunning(TaiganRunnerSlot slot)
    {
        if (slot == null || slot.rootTransform == null || slot.HasFinished) return;
        slot._isPaused = false;
        if (slot.animator != null)
        {
            slot.animator.enabled = true;
            slot.animator.speed = 1.05f;
            if (!slot._isRunningAnim)
            {
                slot.animator.CrossFadeInFixedTime(_runHash, 0.12f, 0, (slot.runPhaseOffset * 0.15f) % 1f);
                slot._isRunningAnim = true;
            }
        }
        slot.SetTelemetry(slot.DistanceTraveled, Mathf.Max(slot.CurrentSpeed, 2.5f), slot.CurrentLateralOffset, false, 0f, runStateName, 1.05f);
    }

    private void PauseDog(TaiganRunnerSlot slot)
    {
        if (slot == null || slot._isPaused) return;
        slot._isPaused = true;
        slot._savedSpeedBeforePause = slot.CurrentSpeed;
        slot._savedAnimSpeedBeforePause = slot.animator != null ? slot.animator.speed : 1f;
        if (slot.animator != null)
            slot.animator.speed = 0f;

        slot.SetTelemetry(slot.DistanceTraveled, 0f, slot.CurrentLateralOffset, slot.HasFinished, slot.FinishTime, "Paused", 0f);
    }

    private void ResumeDog(TaiganRunnerSlot slot)
    {
        if (slot == null || !slot._isPaused) return;
        slot._isPaused = false;
        float restoredAnim = Mathf.Max(0.8f, slot._savedAnimSpeedBeforePause);
        if (slot.animator != null)
        {
            slot.animator.enabled = true;
            slot.animator.speed = restoredAnim;
        }
        string st = slot.HasFinished ? idleStateName : runStateName;
        slot.SetTelemetry(slot.DistanceTraveled, slot._savedSpeedBeforePause, slot.CurrentLateralOffset, slot.HasFinished, slot.FinishTime, st, restoredAnim);
    }

    void Update()
    {
        if (!_initialized) return;

        RaceFlowState state = GetEffectiveRaceState();
        if (state != _lastObservedState)
        {
            HandleFlowStateChanged(_lastObservedState, state);
        }

        if (state == RaceFlowState.Paused)
            return;

        if (state == RaceFlowState.Ready || state == RaceFlowState.Countdown)
            return;

        float dt = Time.deltaTime;
        if (dt <= 0.00001f) return;

        // Physical world-space track length (225m) so exterior Taigans always pace the horses smoothly from Start Z=5 to Finish Z=230!
        float finishDist = raceManager != null ? raceManager.PhysicalTrackLength : 225.0f;
        float virtualToPhys = raceManager != null && raceManager.finishDistance > 0.01f
            ? (finishDist / raceManager.finishDistance)
            : 1f;
        float baseSpeed = raceManager != null ? Mathf.Max(2.2f, raceManager.raceSpeed * virtualToPhys) : 12.0f;

        // Shared pair progression target accompanying the front-mid horse pack cleanly along the exterior fence
        float sharedPairTargetDist = finishDist;
        if (raceManager != null)
        {
            raceManager.GetPackBounds(out Vector3 center, out _, out float leadZ, out _);
            float refZ = Mathf.Lerp(center.z, leadZ, 0.50f);
            sharedPairTargetDist = Mathf.Clamp(refZ - _startLineZ, 0f, finishDist + 1.0f);
        }

        if (state == RaceFlowState.Racing)
            _raceElapsed += dt;

        // Subtle shared pack pulse so BOTH dogs accelerate & surge naturally together as one tight pair
        float sharedPairPulse = Mathf.Sin(_raceElapsed * 0.42f * Mathf.PI * 2f) * 0.65f;
        bool allowFinishRunout = (state == RaceFlowState.Finished);

        StepSingleDog(whiteTaigan, dt, sharedPairTargetDist + sharedPairPulse, finishDist, baseSpeed, allowFinishRunout);
        StepSingleDog(blackTaigan, dt, sharedPairTargetDist + sharedPairPulse, finishDist, baseSpeed, allowFinishRunout);
    }

    private void StepSingleDog(
        TaiganRunnerSlot slot,
        float dt,
        float pairAnchorDist,
        float finishDist,
        float baseRaceSpeed,
        bool allowFinishRunout)
    {
        if (slot == null || slot.rootTransform == null) return;

        float targetFinishDist = finishDist + slot.finishStopExtraMeters;

        if (slot.HasFinished)
        {
            float spd = slot.CurrentSpeed;
            if (spd > 0.05f)
            {
                spd = Mathf.MoveTowards(spd, 0f, finishDeceleration * dt);
                float nextDist = slot.DistanceTraveled + spd * dt;
                float lat = Mathf.Abs(slot.CurrentLateralOffset);
                float z = _startLineZ + slot.formationLongitudinalOffset + nextDist;
                slot.rootTransform.position = ComputeExteriorTrackPosition(z, slot.sideSign, lat);
                slot.rootTransform.rotation = Quaternion.Slerp(slot.rootTransform.rotation, ComputeTrackTangentRotation(z), Mathf.Clamp01(dt * 8f));
                slot.SetTelemetry(nextDist, spd, slot.sideSign * lat, true, slot.FinishTime, idleStateName, 0.90f);
            }
            return;
        }

        if (!slot._isRunningAnim && slot.animator != null)
        {
            slot.animator.enabled = true;
            slot.animator.CrossFadeInFixedTime(_runHash, 0.12f, 0, (slot.runPhaseOffset * 0.15f) % 1f);
            slot._isRunningAnim = true;
        }

        float dist = slot.DistanceTraveled;
        float speed = slot.CurrentSpeed;

        // Subtle organic micro-variation keeping the pair tightly together throughout Start -> Finish
        float startFade = Mathf.Clamp01(dist / 10.0f);
        float finishFade = Mathf.Clamp01((targetFinishDist - dist) / 12.0f);
        float microWave = Mathf.Sin(_raceElapsed * slot.surgeFrequency * Mathf.PI * 2f + slot.runPhaseOffset)
                        * slot.surgeAmplitudeMeters * startFade * finishFade;

        float desiredDist = allowFinishRunout
            ? targetFinishDist
            : Mathf.Clamp(pairAnchorDist + microWave, 0f, targetFinishDist);
        float gap = desiredDist - dist;

        float desiredSpeed = allowFinishRunout
            ? Mathf.Clamp(baseRaceSpeed * 1.35f, 2.2f, maxRunSpeed)
            : Mathf.Clamp(baseRaceSpeed + gap * 1.85f, 1.8f, maxRunSpeed);

        speed = Mathf.MoveTowards(speed, desiredSpeed, acceleration * dt);
        dist += speed * dt;

        // Subtle lateral breathing strictly clamped outside Fence_L (7.60m) and inside Track_Flag_L (9.20m)
        float latWave = Mathf.Sin(_raceElapsed * slot.lateralWeaveFrequency * Mathf.PI * 2f + slot.runPhaseOffset)
                      * slot.lateralWeaveAmplitude * startFade * finishFade;
        float latMag = Mathf.Clamp(slot.baseLateralOffset + latWave, slot.minSafeLateralOffset, slot.maxSafeLateralOffset);

        bool crossedFinish = dist >= targetFinishDist;
        if (crossedFinish)
        {
            dist = targetFinishDist;
        }

        float worldZ = _startLineZ + slot.formationLongitudinalOffset + dist;
        Vector3 targetPos = ComputeExteriorTrackPosition(worldZ, slot.sideSign, latMag);
        Quaternion targetRot = ComputeTrackTangentRotation(worldZ);

        slot.rootTransform.position = targetPos;
        slot.rootTransform.rotation = Quaternion.Slerp(slot.rootTransform.rotation, targetRot, Mathf.Clamp01(dt * 10.0f));

        if (crossedFinish)
        {
            float idleSpd = slot.baseLateralOffset < 8.4f ? 0.85f : 0.92f;
            if (slot.animator != null)
            {
                slot.animator.speed = idleSpd;
                slot.animator.CrossFadeInFixedTime(_idleHash, 0.24f, 0);
                slot._isRunningAnim = false;
            }
            float finT = raceManager != null ? raceManager.raceTimer : _raceElapsed;
            slot.SetTelemetry(dist, 0f, slot.sideSign * latMag, true, finT, idleStateName, idleSpd);
        }
        else
        {
            // Natural sighthound gallop cadence scaled gently to physical pack speed (keeps energetic run stride!)
            float animSpd = Mathf.Clamp(0.82f + (speed / Mathf.Max(1f, runAnimReferenceSpeed)) * 0.55f, 0.85f, 1.45f);
            if (slot.animator != null)
                slot.animator.speed = animSpd;

            slot.SetTelemetry(dist, speed, slot.sideSign * latMag, false, 0f, runStateName, animSpd);
        }
    }

    /// <summary>
    /// Computes exterior world position along the curved track fence using TenHorseRaceManager's exact fence centerline.
    /// </summary>
    public Vector3 ComputeExteriorTrackPosition(float worldZ, float sideSign, float lateralMagnitude)
    {
        float centerX = raceManager != null ? raceManager.SampleTrackCenterX(worldZ) : 1.40f;
        float x = centerX + sideSign * lateralMagnitude;
        return new Vector3(x, trackGroundY, worldZ);
    }

    public Quaternion ComputeTrackTangentRotation(float worldZ)
    {
        if (raceManager == null)
            return Quaternion.identity;

        float xBack = raceManager.SampleTrackCenterX(worldZ - 2.0f);
        float xFwd = raceManager.SampleTrackCenterX(worldZ + 2.0f);
        Vector3 tangent = new Vector3(xFwd - xBack, 0f, 4.0f);
        if (tangent.sqrMagnitude < 0.0001f)
            return Quaternion.identity;
        return Quaternion.LookRotation(tangent.normalized, Vector3.up);
    }
}
