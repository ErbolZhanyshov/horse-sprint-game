using System;
using UnityEngine;

public enum EagleFlightState
{
    Perched = 0,
    Takeoff = 1,
    Flapping = 2,
    Soaring = 3,
    Turning = 4,
    FinishingPass = 5
}

/// <summary>
/// Phase 14 — Lightweight, mobile-optimized Kyrgyz Golden Eagle (Bürküt) Flight & Wing Animation System.
///
/// Reuses the two existing rigged Golden Eagle models (GoldenEagle_StartOverlook & GoldenEagle_EastCamp)
/// with their native 58-bone SmartRigArmature in a SINGLE Update()/LateUpdate() loop with ZERO per-frame
/// GC allocations and ZERO physics components.
///
/// Key capabilities:
///   - Leaves each eagle's wooden Tugur perch grounded while the eagle body lifts off & flies freely
///   - 6 natural flight states: Perched -> Takeoff -> Flapping <-> Soaring <-> Turning -> FinishingPass
///   - Articulated 3-segment procedural wing flapping (shoulder + elbow + primary tips), tail trim,
///     perched head scanning, and aerodynamic talon tuck using exact cached bone axes
///   - Two independent, non-synchronized aerial paths complementing the Tien Shan landscape
///   - Full integration with RaceFlowController (Ready, Countdown, GO!, Racing, Paused, Resumed, Finished, Reset)
/// </summary>
[DisallowMultipleComponent]
public class KyrgyzEagleFlightManager : MonoBehaviour
{
    [Serializable]
    public class EagleFlightSlot
    {
        [Header("Identity & Scene References")]
        public string eagleId = "Eagle1_West";
        [Tooltip("Parent root containing Tugur_Post, Tugur_Crossbar, and Kyrgyz_GoldenEagle.")]
        public Transform perchRoot;
        [Tooltip("The child Kyrgyz_GoldenEagle transform that detaches visually into flight.")]
        public Transform eagleBody;

        [Header("Independent Aerial Path Parameters")]
        [Tooltip("-1 = West/Left sky corridor, +1 = East/Right sky corridor.")]
        public float primarySideSign = -1f;
        [Tooltip("Base cruising altitude above terrain (meters).")]
        public float baseCruiseAltitude = 12.2f;
        [Tooltip("Smooth altitude oscillation amplitude (meters).")]
        public float altitudeWaveAmplitude = 2.1f;
        [Tooltip("Seconds of takeoff delay after GO! so the two eagles launch organically.")]
        public float takeoffDelay = 0.05f;
        [Tooltip("Duration (seconds) of smooth takeoff climb from perch to cruise altitude.")]
        public float takeoffDuration = 2.45f;
        [Tooltip("Base forward cruising speed (m/s).")]
        public float baseFlightSpeed = 14.5f;
        [Tooltip("Lateral sweep center offset from TrackCenterX (meters).")]
        public float lateralCenterOffset = -10.5f;
        [Tooltip("Lateral sweeping wave amplitude (meters).")]
        public float lateralSweepAmplitude = 7.5f;
        [Tooltip("Lateral sweep angular frequency (rad/s).")]
        public float lateralSweepFreq = 0.36f;
        [Tooltip("Forward lead offset ahead of horse pack centroid (meters) for clear sky visibility.")]
        public float packLeadBiasMeters = 28.0f;
        [Tooltip("Natural wing flap frequency during active Flapping (Hz).")]
        public float flapFrequencyHz = 2.85f;
        [Tooltip("Phase offset (radians) to keep Eagle 1 and Eagle 2 completely unsynchronized.")]
        public float pathPhaseOffset = 0.0f;

        [Header("Finish Aerial Circle Parameters")]
        public float finishCircleRadius = 17.5f;
        public float finishCircleAngularSpeed = 0.42f;
        public float finishAltitude = 13.5f;

        [Header("Runtime Telemetry (Read-Only)")]
        [SerializeField] private EagleFlightState flightState = EagleFlightState.Perched;
        [SerializeField] private float currentAltitude;
        [SerializeField] private float currentSpeed;
        [SerializeField] private float currentBankAngle;
        [SerializeField] private float currentWingFlapAngle;
        [SerializeField] private bool isFlappingNow;
        [SerializeField] private bool isPaused;
        [SerializeField] private int stateTransitions;

        public EagleFlightState FlightState => flightState;
        public float CurrentAltitude => currentAltitude;
        public float CurrentSpeed => currentSpeed;
        public float CurrentBankAngle => currentBankAngle;
        public float CurrentWingFlapAngle => currentWingFlapAngle;
        public bool IsFlappingNow => isFlappingNow;
        public bool IsPaused => isPaused;
        public int StateTransitions => stateTransitions;

        // Cached perch initial state (for exact Reset)
        internal Vector3 _perchLocalPos;
        internal Quaternion _perchLocalRot;
        internal Vector3 _perchWorldPos;
        internal Quaternion _perchWorldRot;
        internal bool _perchCached;

        // Runtime flight kinematics
        internal float _stateElapsed;
        internal float _flightTime;
        internal float _flapPhase;
        internal float _flapBlend01;       // 0 = gliding/soaring wings extended, 1 = full active wing flapping
        internal float _flightPoseBlend01; // 0 = perched upright, 1 = aerodynamic horizontal flight
        internal float _nextFlapToggleTime;
        internal bool _flapBurstActive;
        internal float _finishCircleAngle;
        internal Vector3 _currentVel;
        internal Vector3 _smoothWorldPos;
        internal Quaternion _smoothWorldRot;
        internal float _smoothedBankDeg;
        internal float _prevYawDeg;
        internal Vector3 _takeoffStartPos;
        internal Quaternion _takeoffStartRot;

        // Cached SmartRigArmature wing/head/tail/leg bones (zero per-frame lookup)
        internal bool _bonesCached;
        internal BoneBind _rShoulder, _rElbow, _rPrimaryOut, _rPrimaryMid;
        internal BoneBind _lShoulder, _lElbow, _lPrimaryOut, _lPrimaryMid;
        internal BoneBind _neck, _head, _tail;
        internal BoneBind _lLeg, _rLeg;

        internal void SetState(EagleFlightState next)
        {
            if (flightState != next)
            {
                flightState = next;
                _stateElapsed = 0f;
                stateTransitions++;
            }
        }

        internal void SetTelemetry(float alt, float spd, float bank, float wingDeg, bool flapping, bool paused)
        {
            currentAltitude = alt;
            currentSpeed = spd;
            currentBankAngle = bank;
            currentWingFlapAngle = wingDeg;
            isFlappingNow = flapping;
            isPaused = paused;
        }
    }

    internal struct BoneBind
    {
        public Transform tr;
        public Quaternion restRot;
        public Vector3 flapAxisLocal;   // Eagle +forward expressed in bone.parent local space
        public Vector3 pitchAxisLocal;  // Eagle +right expressed in bone.parent local space
        public Vector3 yawAxisLocal;    // Eagle +up expressed in bone.parent local space
        public bool valid;
    }

    [Header("Existing Race Systems (Auto-Discovered)")]
    public RaceFlowController flowController;
    public TenHorseRaceManager raceManager;
    public TenHorseRaceCamera raceCamera;

    [Header("Two Independent Kyrgyz Golden Eagles")]
    public EagleFlightSlot eagleWest = new EagleFlightSlot
    {
        eagleId = "GoldenEagle_StartOverlook",
        primarySideSign = -1f,
        baseCruiseAltitude = 12.0f,
        altitudeWaveAmplitude = 1.9f,
        takeoffDelay = 0.05f,
        takeoffDuration = 2.40f,
        baseFlightSpeed = 14.5f,
        lateralCenterOffset = -10.5f,
        lateralSweepAmplitude = 5.2f,
        lateralSweepFreq = 0.36f,
        packLeadBiasMeters = 26.0f,
        flapFrequencyHz = 2.85f,
        pathPhaseOffset = 0.20f,
        finishCircleRadius = 13.5f,
        finishCircleAngularSpeed = 0.42f,
        finishAltitude = 11.8f
    };

    public EagleFlightSlot eagleEast = new EagleFlightSlot
    {
        eagleId = "GoldenEagle_EastCamp",
        primarySideSign = 1f,
        baseCruiseAltitude = 15.2f,
        altitudeWaveAmplitude = 2.2f,
        takeoffDelay = 0.35f,
        takeoffDuration = 2.75f,
        baseFlightSpeed = 15.6f,
        lateralCenterOffset = 10.5f,
        lateralSweepAmplitude = 5.6f,
        lateralSweepFreq = 0.29f,
        packLeadBiasMeters = 36.0f,
        flapFrequencyHz = 2.55f,
        pathPhaseOffset = 2.45f,
        finishCircleRadius = 17.5f,
        finishCircleAngularSpeed = -0.35f,
        finishAltitude = 14.4f
    };

    [Header("Flight Visual & Safety Settings")]
    [Tooltip("Minimum safe cruising altitude above terrain (meters) to avoid yurts, trees, flags, and gates.")]
    public float minSafeAirborneAltitude = 9.5f;
    [Tooltip("Forward body pitch (degrees) when transitioning from upright perched stance into level soaring flight.")]
    public float flightLevelPitchDeg = 22.0f;
    [Tooltip("Maximum bank roll angle during smooth turns (degrees).")]
    public float maxBankAngleDeg = 26.0f;
    [Tooltip("Minimum clearance distance from the active race camera so eagles never clip the lens.")]
    public float minCameraClearance = 8.0f;

    private RaceFlowState _lastObservedState = RaceFlowState.Ready;
    private float _globalIdleTime;
    private bool _initialized;

    public RaceFlowState LastObservedState => _lastObservedState;

    void Awake()
    {
        ResolveReferences();
        InitializeSlot(eagleWest);
        InitializeSlot(eagleEast);
    }

    void OnEnable()
    {
        ResolveReferences();
        if (flowController != null)
        {
            flowController.OnStateChanged -= HandleFlowStateChanged;
            flowController.OnStateChanged += HandleFlowStateChanged;
            flowController.OnSessionReset -= HandleSessionReset;
            flowController.OnSessionReset += HandleSessionReset;
        }
    }

    void OnDisable()
    {
        if (flowController != null)
        {
            flowController.OnStateChanged -= HandleFlowStateChanged;
            flowController.OnSessionReset -= HandleSessionReset;
        }
    }

    void Start()
    {
        ResolveReferences();
        InitializeSlot(eagleWest);
        InitializeSlot(eagleEast);
        ResetBothEaglesToPerch();
        _initialized = true;
    }

    public void ResolveReferences()
    {
        if (flowController == null) flowController = FindAnyObjectByType<RaceFlowController>();
        if (raceManager == null) raceManager = FindAnyObjectByType<TenHorseRaceManager>();
        if (raceCamera == null) raceCamera = FindAnyObjectByType<TenHorseRaceCamera>();

        AutoFindEagleSlot(eagleWest, "GoldenEagle_StartOverlook");
        AutoFindEagleSlot(eagleEast, "GoldenEagle_EastCamp");
    }

    private static void AutoFindEagleSlot(EagleFlightSlot slot, string rootName)
    {
        if (slot == null) return;
        if (slot.perchRoot == null)
        {
            GameObject go = GameObject.Find(rootName);
            if (go != null) slot.perchRoot = go.transform;
        }
        if (slot.eagleBody == null && slot.perchRoot != null)
        {
            Transform child = slot.perchRoot.Find("Kyrgyz_GoldenEagle");
            if (child != null) slot.eagleBody = child;
        }
    }

    private void InitializeSlot(EagleFlightSlot slot)
    {
        if (slot == null || slot.eagleBody == null) return;

        if (!slot._perchCached)
        {
            slot._perchLocalPos = slot.eagleBody.localPosition;
            slot._perchLocalRot = slot.eagleBody.localRotation;
            slot._perchWorldPos = slot.eagleBody.position;
            slot._perchWorldRot = slot.eagleBody.rotation;
            slot._perchCached = true;
        }

        if (!slot._bonesCached)
        {
            CacheEagleBones(slot);
        }

        // Ensure SkinnedMeshRenderer updates reliably even when flying far above perch origin
        var smr = slot.eagleBody.GetComponentInChildren<SkinnedMeshRenderer>(true);
        if (smr != null)
            smr.updateWhenOffscreen = true;
    }

    private void CacheEagleBones(EagleFlightSlot slot)
    {
        Transform root = slot.eagleBody;
        if (root == null) return;

        // Verified SmartRigArmature bone mapping from Kyrgyz_GoldenEagle.fbx
        slot._rShoulder   = BindBone(root, "Bone_024");
        slot._rElbow      = BindBone(root, "Bone_023");
        slot._rPrimaryOut = BindBone(root, "Bone_051");
        slot._rPrimaryMid = BindBone(root, "Bone_049");

        slot._lShoulder   = BindBone(root, "Bone_027");
        slot._lElbow      = BindBone(root, "Bone_026");
        slot._lPrimaryOut = BindBone(root, "Bone_057");
        slot._lPrimaryMid = BindBone(root, "Bone_055");

        slot._neck        = BindBone(root, "Bone_020");
        slot._head        = BindBone(root, "Bone_019");
        slot._tail        = BindBone(root, "Bone_003");
        slot._lLeg        = BindBone(root, "Bone_012");
        slot._rLeg        = BindBone(root, "Bone_017");

        slot._bonesCached = slot._rShoulder.valid && slot._lShoulder.valid;
    }

    private static BoneBind BindBone(Transform eagleRoot, string boneName)
    {
        Transform t = FindChildRecursive(eagleRoot, boneName);
        if (t == null || t.parent == null)
            return default;

        // Compute exact anatomical flap (+forward), pitch (+right), and yaw (+up) axes in parent bone local space!
        Vector3 flapAxis  = t.parent.InverseTransformDirection(eagleRoot.forward).normalized;
        Vector3 pitchAxis = t.parent.InverseTransformDirection(eagleRoot.right).normalized;
        Vector3 yawAxis   = t.parent.InverseTransformDirection(eagleRoot.up).normalized;

        return new BoneBind
        {
            tr = t,
            restRot = t.localRotation,
            flapAxisLocal = flapAxis,
            pitchAxisLocal = pitchAxis,
            yawAxisLocal = yawAxis,
            valid = true
        };
    }

    private static Transform FindChildRecursive(Transform root, string targetName)
    {
        if (root == null) return null;
        if (root.name == targetName) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            var found = FindChildRecursive(root.GetChild(i), targetName);
            if (found != null) return found;
        }
        return null;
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
        ResetBothEaglesToPerch();
    }

    private void HandleFlowStateChanged(RaceFlowState previous, RaceFlowState next)
    {
        if (next == RaceFlowState.Ready)
        {
            ResetBothEaglesToPerch();
        }
        else if (next == RaceFlowState.Racing && (previous == RaceFlowState.Countdown || previous == RaceFlowState.Ready))
        {
            TriggerTakeoff(eagleWest);
            TriggerTakeoff(eagleEast);
        }
        else if (next == RaceFlowState.Finished)
        {
            EnterFinishPass(eagleWest);
            EnterFinishPass(eagleEast);
        }
        _lastObservedState = next;
    }

    public void ResetBothEaglesToPerch()
    {
        _lastObservedState = RaceFlowState.Ready;
        ResetSingleEagle(eagleWest);
        ResetSingleEagle(eagleEast);
    }

    private void ResetSingleEagle(EagleFlightSlot slot)
    {
        if (slot == null || slot.eagleBody == null) return;
        InitializeSlot(slot);

        slot.eagleBody.localPosition = slot._perchLocalPos;
        slot.eagleBody.localRotation = slot._perchLocalRot;
        slot._smoothWorldPos = slot.eagleBody.position;
        slot._smoothWorldRot = slot.eagleBody.rotation;
        slot._currentVel = Vector3.zero;
        slot._flightTime = 0f;
        slot._stateElapsed = 0f;
        slot._flapPhase = slot.pathPhaseOffset;
        slot._flapBlend01 = 0f;
        slot._flightPoseBlend01 = 0f;
        slot._flapBurstActive = false;
        slot._smoothedBankDeg = 0f;
        slot._prevYawDeg = slot._smoothWorldRot.eulerAngles.y;

        RestoreRestBones(slot);
        slot.SetState(EagleFlightState.Perched);
        slot.SetTelemetry(slot._smoothWorldPos.y, 0f, 0f, 0f, false, false);
    }

    private void TriggerTakeoff(EagleFlightSlot slot)
    {
        if (slot == null || slot.eagleBody == null) return;
        InitializeSlot(slot);

        slot._takeoffStartPos = slot.eagleBody.position;
        slot._takeoffStartRot = slot.eagleBody.rotation;
        slot._smoothWorldPos = slot._takeoffStartPos;
        slot._smoothWorldRot = slot._takeoffStartRot;
        slot._flightTime = 0f;
        slot._flapBurstActive = true;
        slot._nextFlapToggleTime = 3.2f + (slot.primarySideSign > 0f ? 0.8f : 0f);
        slot._prevYawDeg = slot._takeoffStartRot.eulerAngles.y;
        slot.SetState(EagleFlightState.Takeoff);
    }

    private void EnterFinishPass(EagleFlightSlot slot)
    {
        if (slot == null || slot.eagleBody == null) return;
        if (slot.FlightState == EagleFlightState.Perched)
        {
            TriggerTakeoff(slot);
            return;
        }
        float finZ = raceManager != null ? (5.0f + raceManager.PhysicalTrackLength) : 230.0f;
        float finX = raceManager != null ? raceManager.SampleTrackCenterX(finZ - 32.0f) : 1.40f;
        Vector3 rel = slot._smoothWorldPos - new Vector3(finX, slot.finishAltitude, finZ - 32.0f);
        slot._finishCircleAngle = Mathf.Atan2(rel.z, rel.x);
        slot.SetState(EagleFlightState.FinishingPass);
    }

    void Update()
    {
        if (!_initialized) return;

        RaceFlowState raceState = GetEffectiveRaceState();
        if (raceState != _lastObservedState)
            HandleFlowStateChanged(_lastObservedState, raceState);

        if (raceState == RaceFlowState.Paused)
        {
            eagleWest.SetTelemetry(eagleWest.CurrentAltitude, 0f, eagleWest.CurrentBankAngle, eagleWest.CurrentWingFlapAngle, false, true);
            eagleEast.SetTelemetry(eagleEast.CurrentAltitude, 0f, eagleEast.CurrentBankAngle, eagleEast.CurrentWingFlapAngle, false, true);
            return;
        }

        float dt = Time.deltaTime;
        if (dt <= 0.00001f) return;
        _globalIdleTime += dt;

        // Gather read-only pack reference & camera position once per frame (zero GC)
        float packZ = 5.0f;
        float leadZ = 5.0f;
        float finishZ = 230.0f;
        if (raceManager != null)
        {
            raceManager.GetPackBounds(out Vector3 center, out _, out leadZ, out _);
            packZ = center.z;
            finishZ = 5.0f + raceManager.PhysicalTrackLength;
        }
        Vector3 camPos = raceCamera != null
            ? raceCamera.transform.position
            : (Camera.main != null ? Camera.main.transform.position : new Vector3(0f, 4f, -10f));

        StepSingleEagle(eagleWest, dt, raceState, packZ, leadZ, finishZ, camPos);
        StepSingleEagle(eagleEast, dt, raceState, packZ, leadZ, finishZ, camPos);

        // Gentle pairwise airborne separation so the two eagles never cross closely in midair
        if (eagleWest.FlightState != EagleFlightState.Perched && eagleEast.FlightState != EagleFlightState.Perched
            && eagleWest.eagleBody != null && eagleEast.eagleBody != null)
        {
            Vector3 diff = eagleEast._smoothWorldPos - eagleWest._smoothWorldPos;
            float dist = diff.magnitude;
            if (dist > 0.01f && dist < 7.5f)
            {
                Vector3 push = (diff / dist) * ((7.5f - dist) * 0.5f);
                eagleEast._smoothWorldPos += push;
                eagleWest._smoothWorldPos -= push;
                eagleEast.eagleBody.position = eagleEast._smoothWorldPos;
                eagleWest.eagleBody.position = eagleWest._smoothWorldPos;
            }
        }
    }

    private void StepSingleEagle(
        EagleFlightSlot slot,
        float dt,
        RaceFlowState raceState,
        float packZ,
        float leadZ,
        float finishZ,
        Vector3 camPos)
    {
        if (slot == null || slot.eagleBody == null) return;

        slot._stateElapsed += dt;

        // 1. READY / COUNTDOWN: Stay naturally perched on wooden Tugur with subtle idle/anticipation
        if (slot.FlightState == EagleFlightState.Perched)
        {
            bool isCountdown = (raceState == RaceFlowState.Countdown);
            slot._flightPoseBlend01 = Mathf.Lerp(slot._flightPoseBlend01, isCountdown ? 0.14f : 0f, Mathf.Clamp01(dt * 4f));
            slot._flapBlend01 = Mathf.Lerp(slot._flapBlend01, 0f, Mathf.Clamp01(dt * 4f));

            slot.eagleBody.localPosition = slot._perchLocalPos;
            // Subtle alert poise during Countdown without leaving perch
            float breathePitch = isCountdown ? (4.5f + Mathf.Sin(_globalIdleTime * 4.2f + slot.pathPhaseOffset) * 1.8f)
                                             : (Mathf.Sin(_globalIdleTime * 1.6f + slot.pathPhaseOffset) * 1.0f);
            slot.eagleBody.localRotation = slot._perchLocalRot * Quaternion.Euler(breathePitch, 0f, 0f);
            slot._smoothWorldPos = slot.eagleBody.position;
            slot._smoothWorldRot = slot.eagleBody.rotation;

            ApplyArticulatedBones(slot, dt, isPerched: true, isCountdown: isCountdown, bankDeg: 0f, out float wingDeg);
            slot.SetTelemetry(slot._smoothWorldPos.y, 0f, 0f, wingDeg, false, false);
            return;
        }

        // 2. AIRBORNE STATES (Takeoff, Flapping, Soaring, Turning, FinishingPass)
        slot._flightTime += dt;

        Vector3 desiredTarget;
        float desiredSpeed = slot.baseFlightSpeed;

        if (slot.FlightState == EagleFlightState.Takeoff)
        {
            if (slot._flightTime < slot.takeoffDelay)
            {
                // Brief natural stagger before second eagle lifts off
                ApplyArticulatedBones(slot, dt, isPerched: true, isCountdown: true, bankDeg: 0f, out float wd0);
                slot.SetTelemetry(slot._smoothWorldPos.y, 0f, 0f, wd0, false, false);
                return;
            }

            float tNorm = Mathf.Clamp01((slot._flightTime - slot.takeoffDelay) / Mathf.Max(0.5f, slot.takeoffDuration));
            // Smooth cubic ease-in-out climb off the Tugur perch into clear open sky
            float ease = tNorm * tNorm * (3f - 2f * tNorm);
            float climbArc = Mathf.Pow(tNorm, 0.85f);

            float targetZ = slot._takeoffStartPos.z + Mathf.Lerp(0f, 24.0f, ease);
            float centerAtZ = raceManager != null ? raceManager.SampleTrackCenterX(targetZ) : 1.40f;
            float cruiseEntryX = centerAtZ + slot.lateralCenterOffset + Mathf.Sin(slot.pathPhaseOffset) * (slot.lateralSweepAmplitude * 0.45f);
            float targetX = Mathf.Lerp(slot._takeoffStartPos.x, cruiseEntryX, ease);
            float targetY = Mathf.Lerp(slot._takeoffStartPos.y, slot.baseCruiseAltitude, climbArc);

            Vector3 prevPos = slot._smoothWorldPos;
            slot._smoothWorldPos = new Vector3(targetX, targetY, targetZ);
            Vector3 vel = (slot._smoothWorldPos - prevPos) / dt;
            if (vel.sqrMagnitude > 0.04f)
                slot._currentVel = Vector3.Lerp(slot._currentVel, vel, Mathf.Clamp01(dt * 6f));

            slot._flightPoseBlend01 = Mathf.Lerp(slot._flightPoseBlend01, 1.0f, Mathf.Clamp01(dt * 3.5f));
            slot._flapBlend01 = Mathf.Lerp(slot._flapBlend01, 1.0f, Mathf.Clamp01(dt * 6.0f));
            desiredSpeed = slot._currentVel.magnitude;

            if (tNorm >= 1.0f)
            {
                slot._flapBurstActive = true;
                slot._nextFlapToggleTime = slot._flightTime + (slot.primarySideSign < 0f ? 1.8f : 2.3f);
                slot.SetState(EagleFlightState.Flapping);
            }
        }
        else if (slot.FlightState == EagleFlightState.FinishingPass)
        {
            // Majestic wide thermal circle in the Tian Shan sky cleanly visible above the Finish line & horses!
            slot._finishCircleAngle += slot.finishCircleAngularSpeed * dt;
            float circleCenterZ = finishZ - 42.0f;
            float finCenterX = raceManager != null ? raceManager.SampleTrackCenterX(circleCenterZ) : 1.40f;
            float sideBiasX = slot.primarySideSign * 8.5f;
            float cx = finCenterX + sideBiasX + Mathf.Cos(slot._finishCircleAngle) * (slot.finishCircleRadius * 0.50f);
            float cz = circleCenterZ + Mathf.Sin(slot._finishCircleAngle) * (slot.finishCircleRadius * 0.50f);
            float cy = Mathf.Max(minSafeAirborneAltitude,
                slot.finishAltitude + Mathf.Sin(slot._flightTime * 0.55f + slot.pathPhaseOffset) * 1.2f);

            desiredTarget = new Vector3(cx, cy, cz);
            desiredSpeed = slot.baseFlightSpeed * 0.92f;
            SteerSmoothlyToward(slot, desiredTarget, desiredSpeed, dt, camPos);

            // Mostly graceful soaring with occasional lazy wingbeats during Finish circle
            UpdateFlapSoarCycle(slot, dt, preferSoaring: true);
        }
        else
        {
            // Active Racing Cruise: independent sweeping aerial corridor ahead & alongside the advancing pack!
            float t = slot._flightTime;
            float sweepAngle = t * slot.lateralSweepFreq + slot.pathPhaseOffset;

            // Smooth forward advance anchored to the race pack, naturally circling back over the Finish valley as horses finish
            float targetZ = Mathf.Clamp(
                Mathf.Lerp(packZ, leadZ, 0.55f) + slot.packLeadBiasMeters + Mathf.Sin(t * 0.42f + slot.pathPhaseOffset) * 10.0f,
                slot._takeoffStartPos.z + 16.0f,
                finishZ - 26.0f);

            float centerX = raceManager != null ? raceManager.SampleTrackCenterX(targetZ) : 1.40f;
            // Broad sweeping curve + subtle secondary harmonic for authentic soaring eagle path
            float latOffset = slot.lateralCenterOffset
                            + Mathf.Sin(sweepAngle) * slot.lateralSweepAmplitude
                            + Mathf.Cos(sweepAngle * 0.53f + 0.7f) * (slot.lateralSweepAmplitude * 0.25f);
            float targetX = centerX + latOffset;

            // Natural smooth altitude undulation (thermal lift + gentle swoops), strictly above obstacles/terrain
            float targetY = Mathf.Max(minSafeAirborneAltitude,
                slot.baseCruiseAltitude
                + Mathf.Sin(t * 0.52f + slot.pathPhaseOffset) * slot.altitudeWaveAmplitude
                + Mathf.Cos(t * 0.27f) * 0.85f);

            desiredTarget = new Vector3(targetX, targetY, targetZ);
            // Subtle speed modulation (faster on gentle swoops, slightly slower on climbs)
            desiredSpeed = slot.baseFlightSpeed + Mathf.Sin(t * 0.65f + slot.pathPhaseOffset) * 1.6f;

            SteerSmoothlyToward(slot, desiredTarget, desiredSpeed, dt, camPos);
            UpdateFlapSoarCycle(slot, dt, preferSoaring: false);
        }

        // Compute smooth natural orientation & realistic banking roll proportional to turn rate
        Vector3 moveDir = slot._currentVel.sqrMagnitude > 0.09f ? slot._currentVel.normalized : Vector3.forward;
        float curYawDeg = Mathf.Atan2(moveDir.x, moveDir.z) * Mathf.Rad2Deg;
        float yawRateDeg = Mathf.DeltaAngle(slot._prevYawDeg, curYawDeg) / Mathf.Max(0.001f, dt);
        slot._prevYawDeg = curYawDeg;

        float targetBank = Mathf.Clamp(-yawRateDeg * 0.62f, -maxBankAngleDeg, maxBankAngleDeg);
        if (slot.FlightState == EagleFlightState.Takeoff) targetBank *= 0.25f;
        slot._smoothedBankDeg = Mathf.Lerp(slot._smoothedBankDeg, targetBank, Mathf.Clamp01(dt * 3.8f));

        // Update Turning vs Flapping vs Soaring state cleanly without rapid oscillation
        if (slot.FlightState == EagleFlightState.Flapping || slot.FlightState == EagleFlightState.Soaring || slot.FlightState == EagleFlightState.Turning)
        {
            if (Mathf.Abs(slot._smoothedBankDeg) >= 10.5f && slot._stateElapsed >= 0.45f)
            {
                if (slot.FlightState != EagleFlightState.Turning)
                    slot.SetState(EagleFlightState.Turning);
            }
            else if (slot.FlightState == EagleFlightState.Turning && Mathf.Abs(slot._smoothedBankDeg) < 7.5f && slot._stateElapsed >= 0.65f)
            {
                slot.SetState(slot._flapBurstActive ? EagleFlightState.Flapping : EagleFlightState.Soaring);
            }
        }

        // Level the eagle's perched spine smoothly into aerodynamic flight + subtle climb/dive pitch + banking roll
        float climbPitch = -Mathf.Asin(Mathf.Clamp(moveDir.y, -0.45f, 0.45f)) * Mathf.Rad2Deg * 0.65f;
        Quaternion headingRot = Quaternion.LookRotation(new Vector3(moveDir.x, 0f, moveDir.z).normalized, Vector3.up);
        Quaternion aeroAttitude = headingRot * Quaternion.Euler(flightLevelPitchDeg * slot._flightPoseBlend01 + climbPitch, 0f, slot._smoothedBankDeg);
        slot._smoothWorldRot = Quaternion.Slerp(slot._smoothWorldRot, aeroAttitude, Mathf.Clamp01(dt * 5.2f));

        // Apply final world transform to the eagle child (wooden Tugur perch stays untouched on the ground!)
        slot.eagleBody.position = slot._smoothWorldPos;
        slot.eagleBody.rotation = slot._smoothWorldRot;

        ApplyArticulatedBones(slot, dt, isPerched: false, isCountdown: false, bankDeg: slot._smoothedBankDeg, out float liveWingDeg);
        slot.SetTelemetry(slot._smoothWorldPos.y, slot._currentVel.magnitude, slot._smoothedBankDeg, liveWingDeg, slot._flapBlend01 > 0.35f, false);
    }

    private void SteerSmoothlyToward(EagleFlightSlot slot, Vector3 desiredTarget, float desiredSpeed, float dt, Vector3 camPos)
    {
        Vector3 toTarget = desiredTarget - slot._smoothWorldPos;
        float dist = toTarget.magnitude;
        Vector3 desiredDir = dist > 0.25f ? (toTarget / dist) : (slot._currentVel.sqrMagnitude > 0.01f ? slot._currentVel.normalized : Vector3.forward);

        // Smooth speed modulation (slightly accelerates if target is ahead, slows gently if near)
        float speed = Mathf.Clamp(desiredSpeed * Mathf.Clamp(dist / 9.0f, 0.72f, 1.32f), 9.5f, 21.0f);
        Vector3 desiredVel = desiredDir * speed;

        // Smooth curved steering (prevents sudden 180-degree snaps!)
        if (slot._currentVel.sqrMagnitude < 0.25f)
            slot._currentVel = desiredVel;
        else
            slot._currentVel = Vector3.RotateTowards(slot._currentVel, desiredVel, 1.55f * dt, 9.5f * dt);

        slot._smoothWorldPos += slot._currentVel * dt;

        // Safety floor: hard-guaranteed safe airborne altitude above terrain, yurts, trees, flags, and gates
        if (slot._smoothWorldPos.y < minSafeAirborneAltitude)
        {
            slot._smoothWorldPos.y = minSafeAirborneAltitude;
            if (slot._currentVel.y < 0f) slot._currentVel.y = 0.5f;
        }

        // Camera lens safety: gently lift above camera if ever passing close to active camera
        Vector3 fromCam = slot._smoothWorldPos - camPos;
        if (fromCam.magnitude < minCameraClearance)
        {
            slot._smoothWorldPos.y += (minCameraClearance - fromCam.magnitude) * 0.45f;
        }
    }

    private void UpdateFlapSoarCycle(EagleFlightSlot slot, float dt, bool preferSoaring)
    {
        slot._flightPoseBlend01 = Mathf.Lerp(slot._flightPoseBlend01, 1.0f, Mathf.Clamp01(dt * 4f));

        // Periodic natural switching between active Flapping bursts (2.2..3.2s) and extended Soaring glides (4.0..6.2s)
        if (slot._flightTime >= slot._nextFlapToggleTime)
        {
            slot._flapBurstActive = !slot._flapBurstActive;
            float dur;
            if (slot._flapBurstActive)
                dur = preferSoaring ? 1.8f : (2.3f + (slot.primarySideSign > 0f ? 0.45f : 0f));
            else
                dur = preferSoaring ? 5.8f : (4.2f + (slot.primarySideSign > 0f ? 0.9f : 0f));

            slot._nextFlapToggleTime = slot._flightTime + dur;

            if (slot.FlightState == EagleFlightState.Flapping || slot.FlightState == EagleFlightState.Soaring)
                slot.SetState(slot._flapBurstActive ? EagleFlightState.Flapping : EagleFlightState.Soaring);
        }

        // Climbing gently encourages flapping; gliding reduces wing motion smoothly
        bool climbing = slot._currentVel.y > 0.75f;
        float targetFlapBlend = (slot._flapBurstActive || climbing) ? 1.0f : 0.0f;
        slot._flapBlend01 = Mathf.Lerp(slot._flapBlend01, targetFlapBlend, Mathf.Clamp01(dt * 2.8f));
    }

    private void ApplyArticulatedBones(
        EagleFlightSlot slot,
        float dt,
        bool isPerched,
        bool isCountdown,
        float bankDeg,
        out float currentShoulderDeg)
    {
        currentShoulderDeg = 0f;
        if (!slot._bonesCached) return;

        if (isPerched)
        {
            // Subtle natural perched breathing + alert head scan + slight wing-poise on Countdown
            float breath = Mathf.Sin(_globalIdleTime * 1.9f + slot.pathPhaseOffset);
            float headYaw = isCountdown
                ? Mathf.Sin(_globalIdleTime * 2.6f + slot.pathPhaseOffset) * 16.0f
                : Mathf.Sin(_globalIdleTime * 0.75f + slot.pathPhaseOffset) * 11.0f;
            float wingPoise = isCountdown ? (5.5f + breath * 2.5f) : (breath * 1.2f);

            RotateBone(slot._rShoulder, wingPoise, 0f, 0f);
            RotateBone(slot._lShoulder, -wingPoise, 0f, 0f);
            RotateBone(slot._rElbow, 0f, 0f, 0f);
            RotateBone(slot._lElbow, 0f, 0f, 0f);
            RotateBone(slot._rPrimaryOut, 0f, 0f, 0f);
            RotateBone(slot._lPrimaryOut, 0f, 0f, 0f);
            RotateBone(slot._rPrimaryMid, 0f, 0f, 0f);
            RotateBone(slot._lPrimaryMid, 0f, 0f, 0f);
            RotateBone(slot._neck, 0f, 0f, headYaw * 0.45f);
            RotateBone(slot._head, 0f, isCountdown ? 6.0f : 0f, headYaw * 0.55f);
            RotateBone(slot._tail, 0f, breath * 1.5f, 0f);
            RotateBone(slot._lLeg, 0f, 0f, 0f);
            RotateBone(slot._rLeg, 0f, 0f, 0f);
            currentShoulderDeg = wingPoise;
            return;
        }

        // Advance wing stroke phase smoothly (slightly faster on powerful Takeoff climb!)
        float hz = slot.FlightState == EagleFlightState.Takeoff ? (slot.flapFrequencyHz * 1.18f) : slot.flapFrequencyHz;
        slot._flapPhase += dt * hz * Mathf.PI * 2.0f;

        float fBlend = slot._flapBlend01;
        // Asymmetric avian downstroke (sharper power stroke down, smooth recovery up)
        float rawWave = Mathf.Sin(slot._flapPhase) + 0.18f * Mathf.Sin(slot._flapPhase * 2.0f);
        float elbowWave = Mathf.Sin(slot._flapPhase - 0.60f);
        float tipWave = Mathf.Sin(slot._flapPhase - 1.15f);

        // During Soaring (fBlend ~ 0): steady extended wings with subtle thermal dihedral (+6 deg) & upturned primary tips (+10 deg)
        float glideMicroSway = Mathf.Sin(_globalIdleTime * 1.1f + slot.pathPhaseOffset) * 1.8f;
        float shoulderFlap = Mathf.Lerp(6.0f + glideMicroSway, rawWave * 33.0f, fBlend);
        float elbowFlap    = Mathf.Lerp(2.5f, elbowWave * 16.0f, fBlend);
        float tipFlap      = Mathf.Lerp(10.0f, tipWave * 15.0f, fBlend);
        float midFlap      = Mathf.Lerp(5.0f, elbowWave * 11.0f, fBlend);

        // Apply symmetric opposite signs for Right (+X) and Left (-X) wings around eagle +forward axis
        RotateBone(slot._rShoulder,  shoulderFlap, 0f, 0f);
        RotateBone(slot._lShoulder, -shoulderFlap, 0f, 0f);

        RotateBone(slot._rElbow,  elbowFlap, 0f, 0f);
        RotateBone(slot._lElbow, -elbowFlap, 0f, 0f);

        RotateBone(slot._rPrimaryOut,  tipFlap, 0f, 0f);
        RotateBone(slot._lPrimaryOut, -tipFlap, 0f, 0f);

        RotateBone(slot._rPrimaryMid,  midFlap, 0f, 0f);
        RotateBone(slot._lPrimaryMid, -midFlap, 0f, 0f);

        // Aerodynamic head look slightly into turn + gentle tail pitch trim + talons neatly tucked backward
        float headTurn = Mathf.Clamp(-bankDeg * 0.45f, -14f, 14f);
        RotateBone(slot._neck, 0f, -6.0f * slot._flightPoseBlend01, headTurn * 0.45f);
        RotateBone(slot._head, 0f, -8.0f * slot._flightPoseBlend01, headTurn * 0.55f);
        RotateBone(slot._tail, 0f, Mathf.Lerp(4.0f, -rawWave * 6.0f, fBlend), bankDeg * 0.25f);

        float legTuck = -42.0f * slot._flightPoseBlend01;
        RotateBone(slot._lLeg, 0f, legTuck, 0f);
        RotateBone(slot._rLeg, 0f, legTuck, 0f);

        currentShoulderDeg = shoulderFlap;
    }

    private static void RotateBone(BoneBind b, float flapDeg, float pitchDeg, float yawDeg)
    {
        if (!b.valid || b.tr == null) return;
        Quaternion delta = Quaternion.identity;
        if (Mathf.Abs(flapDeg) > 0.01f)
            delta = Quaternion.AngleAxis(flapDeg, b.flapAxisLocal) * delta;
        if (Mathf.Abs(pitchDeg) > 0.01f)
            delta = Quaternion.AngleAxis(pitchDeg, b.pitchAxisLocal) * delta;
        if (Mathf.Abs(yawDeg) > 0.01f)
            delta = Quaternion.AngleAxis(yawDeg, b.yawAxisLocal) * delta;
        b.tr.localRotation = delta * b.restRot;
    }

    private static void RestoreRestBones(EagleFlightSlot slot)
    {
        if (!slot._bonesCached) return;
        ResetBone(slot._rShoulder);
        ResetBone(slot._rElbow);
        ResetBone(slot._rPrimaryOut);
        ResetBone(slot._rPrimaryMid);
        ResetBone(slot._lShoulder);
        ResetBone(slot._lElbow);
        ResetBone(slot._lPrimaryOut);
        ResetBone(slot._lPrimaryMid);
        ResetBone(slot._neck);
        ResetBone(slot._head);
        ResetBone(slot._tail);
        ResetBone(slot._lLeg);
        ResetBone(slot._rLeg);
    }

    private static void ResetBone(BoneBind b)
    {
        if (b.valid && b.tr != null)
            b.tr.localRotation = b.restRot;
    }
}
