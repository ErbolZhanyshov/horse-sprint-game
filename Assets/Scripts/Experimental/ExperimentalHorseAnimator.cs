using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Procedural skeletal animation & manual test controller for the experimental
/// Meshy_AI_Remeshed_Horse_10k_20261127_character rig (SmartRigArmature, 55 bones)
/// and attached Kyrgyz Rider.
///
/// ISOLATED EXPERIMENTAL SCRIPT — does NOT touch any existing race systems.
///
/// MANUAL CONTROLS (Play Mode):
///   1 = Idle   (stationary)
///   2 = Walk   (4-beat natural walk)
///   3 = Gallop (racing gallop)
///   M = Toggle forward movement ON/OFF during Walk & Gallop (Idle always stationary)
///   R = Reset position to spawn point
///   C = Cycle inspection camera angle (handled by ExperimentalFollowCamera)
/// </summary>
public class ExperimentalHorseAnimator : MonoBehaviour
{
    public enum GaitState
    {
        Idle = 0,
        Walk = 1,
        Gallop = 2
    }

    [Header("State (Manual Control Only)")]
    public GaitState currentGait = GaitState.Idle;
    [Tooltip("When true, Walk and Gallop move the horse forward. Idle is always stationary.")]
    public bool enableForwardMovement = true;
    [Tooltip("When true (used in Main Racing Scene), an external controller (KyrgyzHorseMovementController) handles input, track movement, and HUD.")]
    public bool externalControlMode = false;

    [Header("Gait Tuning")]
    [Tooltip("Walk stride cycles per second")]
    public float walkFrequency = 0.85f;
    [Tooltip("Walk forward speed in m/s (matched to stride length to avoid hoof sliding)")]
    public float walkSpeed = 1.65f;

    [Tooltip("Gallop stride cycles per second")]
    public float gallopFrequency = 1.75f;
    [Tooltip("Gallop forward speed in m/s")]
    public float gallopSpeed = 7.2f;

    [Tooltip("Smooth blend speed between gaits")]
    public float stateBlendSpeed = 5.5f;

    [Header("References (Auto-discovered if null)")]
    public Transform horseModelRoot;
    public Transform riderModelRoot;
    public ExperimentalHorseReins reinsController;

    // ── Internal Rig Cache ───────────────────────────────────────────────
    private bool _rigInitialized;
    private Vector3 _spawnPosition;
    private Quaternion _spawnRotation;

    // Smooth blend weights (sum to 1)
    private float _wIdle = 1f;
    private float _wWalk = 0f;
    private float _wGallop = 0f;

    private float _idleTime;
    private float _walkPhase;   // 0..1 repeating
    private float _gallopPhase; // 0..1 repeating

    // Bind-pose cache for every animated bone
    private readonly Dictionary<Transform, Quaternion> _bindLocalRot = new Dictionary<Transform, Quaternion>();
    private readonly Dictionary<Transform, Vector3> _bindLocalPos = new Dictionary<Transform, Vector3>();

    // Anatomically verified horse bones (from SmartRigArmature 55-bone inspection):
    private Transform _rootPelvis;     // Bone_000 (pelvis root)
    private Transform _spinePelvis;    // Bone_001
    private Transform _spineLumbar;    // Bone_003 (rear back / cantle)
    private Transform _spineSaddle;    // Bone_012 (mid back / saddle center)
    private Transform _spineWithers;   // Bone_010 (chest / withers)
    private Transform _neckBase;       // Bone_024
    private Transform _neckLower;      // Bone_032
    private Transform _neckUpper;      // Bone_031
    private Transform _headPoll;       // Bone_030
    private Transform _headFace;       // Bone_029
    private Transform _earL;           // Bone_050
    private Transform _earR;           // Bone_052

    // Tail chain (6 segments)
    private Transform[] _tailBones;    // Bone_009..Bone_004

    // 4 anatomical leg chains (automatically assigned Left vs Right by actual X position!)
    private struct FrontLeg
    {
        public Transform shoulder;  // Bone_038 or Bone_044
        public Transform forearm;   // Bone_037 or Bone_043
        public Transform knee;      // Bone_036 or Bone_042 (carpus - bends BACKWARD)
        public Transform fetlock;   // Bone_035 or Bone_041
        public Transform hoof;      // Bone_034 or Bone_040
    }

    private struct RearLeg
    {
        public Transform hip;       // Bone_017 or Bone_022
        public Transform stifle;    // Bone_016 or Bone_021 (gaskin - bends BACKWARD)
        public Transform hock;      // Bone_015 or Bone_020 (bends FORWARD)
        public Transform fetlock;   // Bone_014 or Bone_019 (fetlock + hoof)
    }

    private FrontLeg _frontLeft;
    private FrontLeg _frontRight;
    private RearLeg _rearLeft;
    private RearLeg _rearRight;

    // Rider bones for synchronized seat + subtle torso bounce / gallop lean
    private Transform _riderHips;
    private Transform _riderSpine;
    private Transform _riderSpine1;
    private Transform _riderHead;
    private Transform _riderLArm;
    private Transform _riderRArm;

    private Vector3 _saddleBindLocalToRoot;
    private Vector3 _riderBindLocalPos;
    private Quaternion _riderBindLocalRot;

    // ── Lifecycle ────────────────────────────────────────────────────────
    void Awake()
    {
        _spawnPosition = transform.position;
        _spawnRotation = transform.rotation;
        InitializeRig();
    }

    public void InitializeRig()
    {
        if (_rigInitialized) return;

        if (horseModelRoot == null)
            horseModelRoot = transform.Find("NewHorse_Model") ?? transform;
        if (riderModelRoot == null)
            riderModelRoot = transform.Find("NewRider_Model");
        if (reinsController == null)
            reinsController = GetComponentInChildren<ExperimentalHorseReins>(true);

        // Map spine / neck / head / ears
        _rootPelvis   = FindBone(horseModelRoot, "Bone_000");
        _spinePelvis  = FindBone(horseModelRoot, "Bone_001");
        _spineLumbar  = FindBone(horseModelRoot, "Bone_003");
        _spineSaddle  = FindBone(horseModelRoot, "Bone_012");
        _spineWithers = FindBone(horseModelRoot, "Bone_010");
        _neckBase     = FindBone(horseModelRoot, "Bone_024");
        _neckLower    = FindBone(horseModelRoot, "Bone_032");
        _neckUpper    = FindBone(horseModelRoot, "Bone_031");
        _headPoll     = FindBone(horseModelRoot, "Bone_030");
        _headFace     = FindBone(horseModelRoot, "Bone_029");
        _earL         = FindBone(horseModelRoot, "Bone_050");
        _earR         = FindBone(horseModelRoot, "Bone_052");

        _tailBones = new[]
        {
            FindBone(horseModelRoot, "Bone_009"),
            FindBone(horseModelRoot, "Bone_008"),
            FindBone(horseModelRoot, "Bone_007"),
            FindBone(horseModelRoot, "Bone_006"),
            FindBone(horseModelRoot, "Bone_005"),
            FindBone(horseModelRoot, "Bone_004"),
        };

        // Determine actual Left (-X) vs Right (+X) legs in horse-root local space
        var frontA = new FrontLeg
        {
            shoulder = FindBone(horseModelRoot, "Bone_038"),
            forearm  = FindBone(horseModelRoot, "Bone_037"),
            knee     = FindBone(horseModelRoot, "Bone_036"),
            fetlock  = FindBone(horseModelRoot, "Bone_035"),
            hoof     = FindBone(horseModelRoot, "Bone_034"),
        };
        var frontB = new FrontLeg
        {
            shoulder = FindBone(horseModelRoot, "Bone_044"),
            forearm  = FindBone(horseModelRoot, "Bone_043"),
            knee     = FindBone(horseModelRoot, "Bone_042"),
            fetlock  = FindBone(horseModelRoot, "Bone_041"),
            hoof     = FindBone(horseModelRoot, "Bone_040"),
        };

        if (frontA.shoulder != null && frontB.shoulder != null)
        {
            float ax = transform.InverseTransformPoint(frontA.shoulder.position).x;
            float bx = transform.InverseTransformPoint(frontB.shoulder.position).x;
            if (ax < bx) { _frontLeft = frontA; _frontRight = frontB; }
            else         { _frontLeft = frontB; _frontRight = frontA; }
        }

        var rearA = new RearLeg
        {
            hip     = FindBone(horseModelRoot, "Bone_017"),
            stifle  = FindBone(horseModelRoot, "Bone_016"),
            hock    = FindBone(horseModelRoot, "Bone_015"),
            fetlock = FindBone(horseModelRoot, "Bone_014"),
        };
        var rearB = new RearLeg
        {
            hip     = FindBone(horseModelRoot, "Bone_022"),
            stifle  = FindBone(horseModelRoot, "Bone_021"),
            hock    = FindBone(horseModelRoot, "Bone_020"),
            fetlock = FindBone(horseModelRoot, "Bone_019"),
        };

        if (rearA.hip != null && rearB.hip != null)
        {
            float ax = transform.InverseTransformPoint(rearA.hip.position).x;
            float bx = transform.InverseTransformPoint(rearB.hip.position).x;
            if (ax < bx) { _rearLeft = rearA; _rearRight = rearB; }
            else         { _rearLeft = rearB; _rearRight = rearA; }
        }

        // Cache bind pose of every horse bone
        CacheBindPose(_rootPelvis);
        CacheBindPose(_spinePelvis);
        CacheBindPose(_spineLumbar);
        CacheBindPose(_spineSaddle);
        CacheBindPose(_spineWithers);
        CacheBindPose(_neckBase);
        CacheBindPose(_neckLower);
        CacheBindPose(_neckUpper);
        CacheBindPose(_headPoll);
        CacheBindPose(_headFace);
        CacheBindPose(_earL);
        CacheBindPose(_earR);
        foreach (var t in _tailBones) CacheBindPose(t);

        CacheFrontLeg(_frontLeft);
        CacheFrontLeg(_frontRight);
        CacheRearLeg(_rearLeft);
        CacheRearLeg(_rearRight);

        if (_spineSaddle != null)
            _saddleBindLocalToRoot = transform.InverseTransformPoint(_spineSaddle.position);

        // Cache rider references & seated bind pose
        if (riderModelRoot != null)
        {
            _riderBindLocalPos = riderModelRoot.localPosition;
            _riderBindLocalRot = riderModelRoot.localRotation;

            _riderHips   = FindBoneContains(riderModelRoot, "Hips");
            _riderSpine  = FindBoneExactOrSuffix(riderModelRoot, "Spine");
            _riderSpine1 = FindBoneExactOrSuffix(riderModelRoot, "Spine1");
            _riderHead   = FindBoneExactOrSuffix(riderModelRoot, "Head");
            _riderLArm   = FindBoneExactOrSuffix(riderModelRoot, "LeftArm");
            _riderRArm   = FindBoneExactOrSuffix(riderModelRoot, "RightArm");

            CacheBindPose(_riderHips);
            CacheBindPose(_riderSpine);
            CacheBindPose(_riderSpine1);
            CacheBindPose(_riderHead);
            CacheBindPose(_riderLArm);
            CacheBindPose(_riderRArm);
        }

        _rigInitialized = true;
        Debug.Log($"[ExperimentalHorseAnimator] InitRig: horseRoot={horseModelRoot?.name}, riderRoot={riderModelRoot?.name}, " +
                  $"rootPelvis={_rootPelvis?.name}, saddle={_spineSaddle?.name}, " +
                  $"FL={_frontLeft.shoulder?.name}/{_frontLeft.knee?.name}, FR={_frontRight.shoulder?.name}/{_frontRight.knee?.name}, " +
                  $"RL={_rearLeft.hip?.name}/{_rearLeft.hock?.name}, RR={_rearRight.hip?.name}/{_rearRight.hock?.name}, " +
                  $"riderSpine={_riderSpine?.name}, bindCount={_bindLocalRot.Count}");
    }

    void Update()
    {
        if (!externalControlMode)
            HandleManualInput();

        float dt = Time.deltaTime;

        // Smooth blend toward manually selected gait
        float tIdle   = currentGait == GaitState.Idle   ? 1f : 0f;
        float tWalk   = currentGait == GaitState.Walk   ? 1f : 0f;
        float tGallop = currentGait == GaitState.Gallop ? 1f : 0f;

        float k = 1f - Mathf.Exp(-stateBlendSpeed * dt);
        _wIdle   = Mathf.Lerp(_wIdle,   tIdle,   k);
        _wWalk   = Mathf.Lerp(_wWalk,   tWalk,   k);
        _wGallop = Mathf.Lerp(_wGallop, tGallop, k);

        // Advance gait clocks
        _idleTime += dt;
        if (_wWalk > 0.001f)
            _walkPhase = (_walkPhase + dt * walkFrequency) % 1f;
        if (_wGallop > 0.001f)
            _gallopPhase = (_gallopPhase + dt * gallopFrequency) % 1f;

        // Forward movement ONLY when self-controlled (in Main Racing Scene, KyrgyzHorseMovementController moves the horse)
        if (!externalControlMode && enableForwardMovement)
        {
            float speed = _wWalk * walkSpeed + _wGallop * gallopSpeed;
            if (speed > 0.001f)
            {
                transform.position += transform.forward * (speed * dt);
            }
        }
    }

    void LateUpdate()
    {
        if (!_rigInitialized) InitializeRig();
        ApplyCurrentPose();
        if (reinsController != null) reinsController.UpdateReinsNow();
    }

    /// <summary>
    /// Allows Editor verification scripts to sample any exact gait & phase cleanly.
    /// </summary>
    public void EvaluatePoseAt(GaitState gait, float normalizedPhase)
    {
        if (!_rigInitialized) InitializeRig();
        currentGait = gait;
        _wIdle   = gait == GaitState.Idle   ? 1f : 0f;
        _wWalk   = gait == GaitState.Walk   ? 1f : 0f;
        _wGallop = gait == GaitState.Gallop ? 1f : 0f;
        _idleTime    = normalizedPhase * 3.5f;
        _walkPhase   = normalizedPhase % 1f;
        _gallopPhase = normalizedPhase % 1f;
        ApplyCurrentPose();
        if (reinsController != null) reinsController.UpdateReinsNow();
    }

    // ── Manual Keyboard Controls (New Input System + Legacy Input compatible) ─
    private void HandleManualInput()
    {
        if (WasKeyPressed(KeyCode.Alpha1, KeyCode.Keypad1, "1"))
        {
            SetGait(GaitState.Idle);
        }
        else if (WasKeyPressed(KeyCode.Alpha2, KeyCode.Keypad2, "2"))
        {
            SetGait(GaitState.Walk);
        }
        else if (WasKeyPressed(KeyCode.Alpha3, KeyCode.Keypad3, "3"))
        {
            SetGait(GaitState.Gallop);
        }
        else if (WasKeyPressed(KeyCode.M, KeyCode.None, "m"))
        {
            enableForwardMovement = !enableForwardMovement;
            Debug.Log($"[ExperimentalHorse] Forward Movement: {(enableForwardMovement ? "ON" : "OFF (in-place)")}");
        }
        else if (WasKeyPressed(KeyCode.R, KeyCode.None, "r"))
        {
            ResetHorse();
        }
    }

    public void SetGait(GaitState gait)
    {
        currentGait = gait;
        Debug.Log($"[ExperimentalHorse] Switched to {gait}");
    }

    public void ResetHorse()
    {
        transform.position = _spawnPosition;
        transform.rotation = _spawnRotation;
        currentGait = GaitState.Idle;
        Debug.Log("[ExperimentalHorse] Reset to origin (Idle).");
    }

    private bool WasKeyPressed(KeyCode legacy1, KeyCode legacy2, string keyName)
    {
#if ENABLE_INPUT_SYSTEM
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null)
        {
            switch (keyName)
            {
                case "1": if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) return true; break;
                case "2": if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) return true; break;
                case "3": if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) return true; break;
                case "m": if (kb.mKey.wasPressedThisFrame) return true; break;
                case "r": if (kb.rKey.wasPressedThisFrame) return true; break;
            }
        }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (legacy1 != KeyCode.None && Input.GetKeyDown(legacy1)) return true;
        if (legacy2 != KeyCode.None && Input.GetKeyDown(legacy2)) return true;
#endif
        return false;
    }

    // ── Core Equine Pose Evaluation ──────────────────────────────────────
    private void ApplyCurrentPose()
    {
        // 1. Reset every animated bone back to its exact bind pose first
        foreach (var kv in _bindLocalRot)
            if (kv.Key != null) kv.Key.localRotation = kv.Value;
        foreach (var kv in _bindLocalPos)
            if (kv.Key != null) kv.Key.localPosition = kv.Value;

        // 2. Compute body / spine / neck / head / tail motions across all 3 gaits
        float breath = Mathf.Sin(_idleTime * 1.8f);
        float idleLook = Mathf.Sin(_idleTime * 0.55f);
        float idleNod = Mathf.Sin(_idleTime * 1.1f);

        // Vertical body heave & pitch (positive pitch = front end tips down)
        float walkCycle2 = _walkPhase * Mathf.PI * 4f; // 2 beats per stride
        float walkCycle1 = _walkPhase * Mathf.PI * 2f;
        float gallopCycle = _gallopPhase * Mathf.PI * 2f;

        // Sleek, forward-driven body heave (reduced vertical bounce to eliminate "hopping" feel)
        float bodyLiftY =
            _wIdle   * (breath * 0.004f) +
            _wWalk   * (Mathf.Sin(walkCycle2) * 0.018f) +
            _wGallop * (Mathf.Sin(gallopCycle - 0.85f) * 0.032f + 0.006f);

        // Subtle forward propulsion surge during hind-leg drive (makes gallop feel forward-driven)
        float bodySurgeZ =
            _wGallop * (Mathf.Sin(gallopCycle - 1.35f) * 0.022f);

        float bodyPitch =
            _wWalk   * (Mathf.Sin(walkCycle2 - 0.4f) * 1.4f) +
            _wGallop * (Mathf.Sin(gallopCycle + 0.35f) * 3.8f);

        float bodyRoll =
            _wWalk   * (Mathf.Sin(walkCycle1) * 1.6f) +
            _wGallop * (Mathf.Sin(gallopCycle - 0.3f) * 1.8f);

        // Apply root pelvis vertical + subtle forward propulsion offset in horse-root space
        if (_rootPelvis != null && _rootPelvis.parent != null && _bindLocalPos.TryGetValue(_rootPelvis, out Vector3 rootBindPos))
        {
            Vector3 worldOffset = transform.up * bodyLiftY + transform.forward * bodySurgeZ;
            Vector3 localOffset = _rootPelvis.parent.InverseTransformVector(worldOffset);
            _rootPelvis.localPosition = rootBindPos + localOffset;
            ApplyHorseSpaceRotation(_rootPelvis, bodyPitch * 0.52f, 0f, bodyRoll);
        }

        // Restrained pelvic & lumbar flexion + subtle staggered-hip yaw flow (never rubbery or creased)
        float spineFlex =
            _wIdle   * (breath * 0.6f) +
            _wWalk   * (Mathf.Sin(walkCycle2) * 0.8f) +
            _wGallop * (Mathf.Sin(gallopCycle - 1.05f) * 1.8f);

        float spineYaw =
            _wWalk   * (Mathf.Sin(walkCycle1) * 2.2f) +
            _wGallop * (Mathf.Sin(gallopCycle - 0.4f) * 1.6f);

        ApplyHorseSpaceRotation(_spinePelvis,  spineFlex * 0.25f,  spineYaw * 0.35f, 0f);
        ApplyHorseSpaceRotation(_spineLumbar,  spineFlex * 0.45f,  spineYaw * 0.45f, 0f);
        ApplyHorseSpaceRotation(_spineSaddle,  spineFlex * 0.30f, -spineYaw * 0.45f, 0f);
        ApplyHorseSpaceRotation(_spineWithers, -spineFlex * 0.35f + bodyPitch * 0.28f, -spineYaw * 0.35f, 0f);

        // Neck & Head:
        //   Idle: gentle breathing nod + subtle look left/right
        //   Walk: natural 2-beat rhythmic head nod
        //   Gallop: balanced forward-stretched racing poise synced smoothly with body flow
        float neckPitch =
            _wIdle   * (idleNod * 2.2f + breath * 1.0f) +
            _wWalk   * (3.5f + Mathf.Sin(walkCycle2 - 0.8f) * 4.5f) +
            _wGallop * (12.0f + Mathf.Sin(gallopCycle + 0.15f) * 5.8f);

        float neckYaw =
            _wIdle * (idleLook * 4.5f) +
            _wWalk * (Mathf.Sin(walkCycle1) * 1.8f);

        float headCounterPitch =
            _wIdle   * (-idleNod * 1.0f) +
            _wWalk   * (-2.0f - Mathf.Sin(walkCycle2 - 0.8f) * 2.0f) +
            _wGallop * (-6.8f - Mathf.Sin(gallopCycle + 0.15f) * 3.0f);

        ApplyHorseSpaceRotation(_neckBase,  neckPitch * 0.25f, neckYaw * 0.25f, 0f);
        ApplyHorseSpaceRotation(_neckLower, neckPitch * 0.40f, neckYaw * 0.35f, 0f);
        ApplyHorseSpaceRotation(_neckUpper, neckPitch * 0.35f, neckYaw * 0.40f, 0f);
        ApplyHorseSpaceRotation(_headPoll,  headCounterPitch * 0.6f, 0f, 0f);
        ApplyHorseSpaceRotation(_headFace,  headCounterPitch * 0.4f, 0f, 0f);

        // Subtle ear movement in Idle & Gallop (ears slightly pinned back during fast gallop)
        float earTwitch = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(_idleTime * 1.3f)), 6f) * 8f;
        float earGallopPin = _wGallop * 10f;
        ApplyHorseSpaceRotation(_earL, earGallopPin, -earTwitch * _wIdle, 0f);
        ApplyHorseSpaceRotation(_earR, earGallopPin,  earTwitch * _wIdle * 0.6f, 0f);

        // Tail: keep upper dock bones (Bone_009/008) very gentle so they never shear the upper buttock,
        // and carry the flowing gallop lift along the free-hanging tail hair (Bone_007..004)!
        if (_tailBones != null)
        {
            float tailLiftBase = _wIdle * 2f + _wWalk * 5f + _wGallop * 22f;
            float tailSwishAmp = _wIdle * 4.5f + _wWalk * 5.5f + _wGallop * 4.0f;
            float tClock = _wIdle * _idleTime * 1.6f + _wWalk * walkCycle1 + _wGallop * gallopCycle;

            // Distribution weights: Bone_009/008 sit inside upper rump; Bone_007..004 are free-hanging tail
            float[] liftShares = { 0.22f, 0.22f, 0.45f, 0.28f, 0.12f, 0.05f };

            for (int i = 0; i < _tailBones.Length; i++)
            {
                if (_tailBones[i] == null) continue;
                float phaseDelay = i * 0.55f;
                float share = i < liftShares.Length ? liftShares[i] : 0.05f;
                float lift = tailLiftBase * share;
                float wavePitch = _wGallop * Mathf.Sin(gallopCycle - phaseDelay) * (i < 2 ? 1.2f : 3.5f);
                float swishRoll = Mathf.Sin(tClock - phaseDelay) * tailSwishAmp * (i < 2 ? 0.2f : (0.4f + i * 0.18f));
                ApplyHorseSpaceRotation(_tailBones[i], lift + wavePitch, 0f, swishRoll);
            }
        }

        // 3. Evaluate ALL 4 LEGS with true anatomical gait phases!
        //    Walk 4-beat lateral sequence:    RL(0.00) -> FL(0.25) -> RR(0.50) -> FR(0.75)
        //    Gallop 4-beat racing sequence:   RR(0.00) -> RL(0.24) -> FR(0.50) -> FL(0.72)
        //    (Distinct 24% hind-leg stagger prevents synchronized "hopping piston" look!)
        ApplyFrontLeg(_frontLeft,  (_walkPhase + 0.25f) % 1f, (_gallopPhase + 0.72f) % 1f);
        ApplyFrontLeg(_frontRight, (_walkPhase + 0.75f) % 1f, (_gallopPhase + 0.50f) % 1f);
        ApplyRearLeg(_rearLeft,    (_walkPhase + 0.00f) % 1f, (_gallopPhase + 0.24f) % 1f, isLeadLeg: true);
        ApplyRearLeg(_rearRight,   (_walkPhase + 0.50f) % 1f, (_gallopPhase + 0.00f) % 1f, isLeadLeg: false);

        // 4. Synchronize Rider with Horse Saddle Motion
        SyncRiderWithHorse(bodyLiftY, bodyPitch, gallopCycle, walkCycle2, breath);
    }

    /// <summary>
    /// Front leg kinematics (all pitch rotations strictly in horse sagittal plane!):
    ///   - Negative pitch = swing leg FORWARD (+Z)
    ///   - Positive pitch = push leg BACKWARD (-Z) / bend knee BACKWARD
    /// </summary>
    private void ApplyFrontLeg(FrontLeg leg, float walkP, float gallopP)
    {
        if (leg.shoulder == null) return;

        // ── WALK FRONT LEG (62% stance, 38% swing) ──
        EvalFrontWalk(walkP, out float wSh, out float wFa, out float wKn, out float wFe);

        // ── GALLOP FRONT LEG (38% stance, 62% swing/airborne) ──
        EvalFrontGallop(gallopP, out float gSh, out float gFa, out float gKn, out float gFe);

        // Blend Idle (0°) + Walk + Gallop
        float shoulder = _wWalk * wSh + _wGallop * gSh;
        float forearm  = _wWalk * wFa + _wGallop * gFa;
        float knee     = _wWalk * wKn + _wGallop * gKn; // always >= 0 (front knee only bends back)
        float fetlock  = _wWalk * wFe + _wGallop * gFe;

        ApplyHorseSpaceRotation(leg.shoulder, shoulder, 0f, 0f);
        ApplyHorseSpaceRotation(leg.forearm,  forearm,  0f, 0f);
        ApplyHorseSpaceRotation(leg.knee,     knee,     0f, 0f);
        ApplyHorseSpaceRotation(leg.fetlock,  fetlock,  0f, 0f);
        ApplyHorseSpaceRotation(leg.hoof,     fetlock * 0.35f, 0f, 0f);
    }

    private static void EvalFrontWalk(float p, out float sh, out float fa, out float kn, out float fe)
    {
        // p in [0.00, 0.62]: STANCE (hoof planted, leg sweeps smoothly from forward to back)
        // p in [0.62, 1.00]: SWING  (knee bends backward to clear ground, forearm swings forward, extends to plant)
        if (p < 0.62f)
        {
            float s = p / 0.62f; // 0 = heel strike (forward), 1 = toe-off (back)
            float swing = Mathf.Lerp(-14f, 15f, s);
            sh = swing * 0.55f;
            fa = swing * 0.45f;
            // Straight leg during weight-bearing stance, slight breakover at very end
            kn = Mathf.Pow(Mathf.Clamp01((s - 0.80f) / 0.20f), 2f) * 14f;
            fe = Mathf.Sin(s * Mathf.PI) * -6f; // slight weight-bearing spring
        }
        else
        {
            float s = (p - 0.62f) / 0.38f; // 0 = lift-off, 0.5 = mid-swing, 1 = touch-down
            float smooth = s * s * (3f - 2f * s);
            float swing = Mathf.Lerp(15f, -14f, smooth);
            sh = swing * 0.55f;
            fa = swing * 0.45f;
            // Peak knee bend early-mid swing for natural hoof clearance, then extends cleanly before landing
            float kneeBell = Mathf.Sin(Mathf.Pow(s, 0.85f) * Mathf.PI);
            kn = 12f * (1f - s) + kneeBell * 28f;
            fe = kneeBell * 14f;
        }
    }

    private static void EvalFrontGallop(float p, out float sh, out float fa, out float kn, out float fe)
    {
        // p in [0.00, 0.36]: STANCE (fast powerful pull from extended reach to push-off)
        // p in [0.36, 1.00]: SWING  (high knee tuck under chest -> full forward reach)
        if (p < 0.36f)
        {
            float s = p / 0.36f;
            float swing = Mathf.Lerp(-24f, 25f, s);
            sh = swing * 0.55f;
            fa = swing * 0.45f;
            kn = Mathf.Pow(Mathf.Clamp01((s - 0.72f) / 0.28f), 2f) * 18f;
            fe = Mathf.Sin(s * Mathf.PI) * -10f;
        }
        else
        {
            float s = (p - 0.36f) / 0.64f;
            // Smooth forward acceleration into reach
            float smooth = s * s * (3f - 2f * s);
            float swing = Mathf.Lerp(25f, -24f, smooth);
            sh = swing * 0.52f;
            fa = swing * 0.48f - Mathf.Sin(s * Mathf.PI) * 8f; // smooth forearm lift
            // Clean knee tuck with zero mesh pinching
            float kneeBell = Mathf.Sin(Mathf.Pow(s, 0.75f) * Mathf.PI);
            kn = 18f * (1f - s) + kneeBell * 48f;
            fe = kneeBell * 20f;
        }
    }

    /// <summary>
    /// Rear leg kinematics (sagittal plane):
    ///   - Hip/Thigh: negative = reach forward under belly, positive = drive backward
    ///   - Stifle:    positive = bend back
    ///   - Hock:      NEGATIVE = flex hock forward (anatomical horse hock!)
    /// </summary>
    private void ApplyRearLeg(RearLeg leg, float walkP, float gallopP, bool isLeadLeg)
    {
        if (leg.hip == null) return;

        EvalRearWalk(walkP, out float wHip, out float wSti, out float wHck, out float wFet);
        EvalRearGallop(gallopP, isLeadLeg, out float gHip, out float gSti, out float gHck, out float gFet);

        float hip     = _wWalk * wHip + _wGallop * gHip;
        float stifle  = _wWalk * wSti + _wGallop * gSti;
        float hock    = _wWalk * wHck + _wGallop * gHck;
        float fetlock = _wWalk * wFet + _wGallop * gFet;

        ApplyHorseSpaceRotation(leg.hip,     hip,     0f, 0f);
        ApplyHorseSpaceRotation(leg.stifle,  stifle,  0f, 0f);
        ApplyHorseSpaceRotation(leg.hock,    hock,    0f, 0f);
        ApplyHorseSpaceRotation(leg.fetlock, fetlock, 0f, 0f);
    }

    private static void EvalRearWalk(float p, out float hip, out float sti, out float hck, out float fet)
    {
        if (p < 0.62f)
        {
            float s = p / 0.62f;
            // Stance: sweep smoothly from forward under belly to rear push-off
            hip = Mathf.Lerp(-14f, 15f, s);
            sti = Mathf.Lerp(4f, -3f, s);
            hck = Mathf.Lerp(-4f, 5f, s);
            fet = Mathf.Sin(s * Mathf.PI) * -5f;
        }
        else
        {
            float s = (p - 0.62f) / 0.38f;
            float smooth = s * s * (3f - 2f * s);
            hip = Mathf.Lerp(15f, -14f, smooth);
            float bell = Mathf.Sin(s * Mathf.PI);
            // Smooth, pinch-free hock lift
            sti = Mathf.Lerp(-3f, 4f, smooth) + bell * 8f;
            hck = Mathf.Lerp(5f, -4f, smooth) - bell * 14f;
            fet = bell * 12f;
        }
    }

    // Periodic 5-keyframe equine gallop hind-leg curves (C1-smooth Catmull-Rom, zero velocity stalls!)
    // Phases: 0.00 Touchdown -> 0.20 Mid-Stance Load -> 0.40 Forward Propulsion Push-Off -> 0.60 Early-Swing Follow-Through -> 0.80 Mid-Swing Recovery
    private static readonly float[] RearGallopHipKeys     = { -17.5f,  -2.5f, +19.5f,  +9.5f, -11.5f };
    private static readonly float[] RearGallopStifleKeys  = {  +3.5f,  +6.5f,  -7.5f, +13.5f, +17.5f };
    private static readonly float[] RearGallopHockKeys    = {  -3.0f,  -7.5f, +16.5f,  -8.5f, -22.5f };
    private static readonly float[] RearGallopFetlockKeys = {  -4.0f, -14.0f,  +6.0f, +21.0f, +13.0f };

    private static void EvalRearGallop(float p, bool isLeadLeg, out float hip, out float sti, out float hck, out float fet)
    {
        hip = EvalPeriodicCatmullRom(p, RearGallopHipKeys);
        sti = EvalPeriodicCatmullRom(p, RearGallopStifleKeys);
        hck = EvalPeriodicCatmullRom(p, RearGallopHockKeys);
        fet = EvalPeriodicCatmullRom(p, RearGallopFetlockKeys);

        // Subtle natural asymmetry between leading hind (reaches slightly further under barrel)
        // and trailing hind (drives slightly stronger behind)
        if (isLeadLeg)
        {
            hip -= 1.8f;
            hck -= 1.5f;
        }
        else
        {
            hip += 1.5f;
            hck += 1.5f;
        }
    }

    private static float EvalPeriodicCatmullRom(float p, float[] keys)
    {
        int n = keys.Length;
        float scaled = ((p % 1f) + 1f) % 1f * n;
        int i1 = Mathf.FloorToInt(scaled) % n;
        float t = scaled - Mathf.Floor(scaled);

        float p0 = keys[(i1 - 1 + n) % n];
        float p1 = keys[i1];
        float p2 = keys[(i1 + 1) % n];
        float p3 = keys[(i1 + 2) % n];

        float t2 = t * t;
        float t3 = t2 * t;
        return 0.5f * (
            (2f * p1) +
            (-p0 + p2) * t +
            (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
            (-p0 + 3f * p1 - 3f * p2 + p3) * t3
        );
    }

    // ── Synchronized Rider Motion ────────────────────────────────────────
    private void SyncRiderWithHorse(float bodyLiftY, float bodyPitch, float gallopCycle, float walkCycle2, float breath)
    {
        if (riderModelRoot == null) return;

        // Track actual mid-saddle bone displacement (Bone_012) so rider NEVER detaches or sinks!
        Vector3 saddleDelta = Vector3.zero;
        if (_spineSaddle != null)
        {
            Vector3 currSaddleLocal = transform.InverseTransformPoint(_spineSaddle.position);
            saddleDelta = currSaddleLocal - _saddleBindLocalToRoot;
        }
        else
        {
            saddleDelta = new Vector3(0f, bodyLiftY, 0f);
        }

        // In gallop, rider glides smoothly in a light racing seat absorbing the horse's sleek forward drive
        float gallopSeatLift = _wGallop * (0.015f - Mathf.Sin(gallopCycle - 0.85f) * 0.011f);
        float gallopSeatFwd  = _wGallop * (0.025f + Mathf.Sin(gallopCycle - 1.2f) * 0.010f);

        riderModelRoot.localPosition = _riderBindLocalPos + saddleDelta + new Vector3(0f, gallopSeatLift, gallopSeatFwd);
        // Rider stays mostly upright with subtle follow of horse pitch (real riders absorb pitch with hips!)
        riderModelRoot.localRotation = _riderBindLocalRot * Quaternion.Euler(bodyPitch * 0.22f, 0f, 0f);

        // Rider upper body posture:
        //   Idle: calm subtle breath
        //   Walk: gentle rhythmic hip/back absorption
        //   Gallop: forward Kyrgyz racing crouch (+15.5 deg lean) flowing smoothly with the stride
        float torsoForwardLean =
            _wIdle   * (breath * 0.8f) +
            _wWalk   * (2.5f + Mathf.Sin(walkCycle2 - 0.5f) * 1.8f) +
            _wGallop * (15.5f + Mathf.Sin(gallopCycle - 0.55f) * 3.5f);

        ApplyHorseSpaceRotation(_riderSpine,  torsoForwardLean * 0.55f, 0f, 0f);
        ApplyHorseSpaceRotation(_riderSpine1, torsoForwardLean * 0.45f, 0f, 0f);
        // Head stays level looking ahead on the track!
        ApplyHorseSpaceRotation(_riderHead,   -torsoForwardLean * 0.75f, 0f, 0f);
        // Hands stay steady near horse's neck/pommel during forward lean
        ApplyHorseSpaceRotation(_riderLArm,   -torsoForwardLean * 0.35f, 0f, 0f);
        ApplyHorseSpaceRotation(_riderRArm,   -torsoForwardLean * 0.35f, 0f, 0f);
    }

    // ── Rotation Helper (100% Immune to Arbitrary Bone Roll Axes!) ───────
    private void ApplyHorseSpaceRotation(Transform bone, float pitchDeg, float yawDeg, float rollDeg)
    {
        if (bone == null) return;
        if (Mathf.Abs(pitchDeg) < 0.001f && Mathf.Abs(yawDeg) < 0.001f && Mathf.Abs(rollDeg) < 0.001f)
            return;

        // Build delta rotation strictly around the horse root's world axes (Right=X, Up=Y, Forward=Z)
        Quaternion deltaWorld = Quaternion.identity;
        if (Mathf.Abs(yawDeg)   > 0.001f) deltaWorld = Quaternion.AngleAxis(yawDeg,   transform.up)      * deltaWorld;
        if (Mathf.Abs(pitchDeg) > 0.001f) deltaWorld = Quaternion.AngleAxis(pitchDeg, transform.right)   * deltaWorld;
        if (Mathf.Abs(rollDeg)  > 0.001f) deltaWorld = Quaternion.AngleAxis(rollDeg,  transform.forward) * deltaWorld;

        bone.rotation = deltaWorld * bone.rotation;
    }

    // ── On-Screen Manual Controls HUD ────────────────────────────────────
    void OnGUI()
    {
        if (externalControlMode) return;
        GUIStyle boxStyle = new GUIStyle(GUI.skin.box)
        {
            alignment = TextAnchor.UpperLeft,
            fontSize = 14,
            richText = true,
            padding = new RectOffset(12, 12, 10, 10)
        };

        string moveLabel = enableForwardMovement ? "ON" : "OFF (in-place)";
        string text =
            $"<b>New Horse Animation Experiment</b>\n" +
            $"Gait: <b><color=#FFD54F>{currentGait}</color></b>  |  Move: <b>{moveLabel}</b>\n" +
            $"───────────────────────────\n" +
            $"<b>1</b> = Idle (Stationary)\n" +
            $"<b>2</b> = Walk (4-Beat)\n" +
            $"<b>3</b> = Gallop (Racing)\n" +
            $"<b>M</b> = Toggle Forward Motion\n" +
            $"<b>R</b> = Reset Position  |  <b>C</b> = Camera";

        GUI.Box(new Rect(14, 14, 290, 152), text, boxStyle);
    }

    // ── Utilities ────────────────────────────────────────────────────────
    private void CacheBindPose(Transform t)
    {
        if (t == null) return;
        if (!_bindLocalRot.ContainsKey(t)) _bindLocalRot[t] = t.localRotation;
        if (!_bindLocalPos.ContainsKey(t)) _bindLocalPos[t] = t.localPosition;
    }

    private void CacheFrontLeg(FrontLeg leg)
    {
        CacheBindPose(leg.shoulder);
        CacheBindPose(leg.forearm);
        CacheBindPose(leg.knee);
        CacheBindPose(leg.fetlock);
        CacheBindPose(leg.hoof);
    }

    private void CacheRearLeg(RearLeg leg)
    {
        CacheBindPose(leg.hip);
        CacheBindPose(leg.stifle);
        CacheBindPose(leg.hock);
        CacheBindPose(leg.fetlock);
    }

    private static Transform FindBone(Transform root, string exactName)
    {
        if (root == null) return null;
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == exactName) return t;
        return null;
    }

    private static Transform FindBoneContains(Transform root, string part)
    {
        if (root == null) return null;
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name.Contains(part)) return t;
        return null;
    }

    private static Transform FindBoneExactOrSuffix(Transform root, string suffix)
    {
        if (root == null) return null;
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == suffix || t.name.EndsWith(":" + suffix)) return t;
        return null;
    }
}
