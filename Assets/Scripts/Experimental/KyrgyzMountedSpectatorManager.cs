using System;
using UnityEngine;

/// <summary>
/// Phase 15 — Lightweight, mobile-optimized controller for the 3 Kyrgyz Mounted Horsemen Spectators
/// watching the At Chabysh race from the RIGHT SIDE of the racetrack, outside Fence_R.
///
/// Key guarantees:
///   - Single LateUpdate() loop for all 3 mounted spectators (zero per-horse Update overhead, zero GC)
///   - Reuses existing NewHorse_With_Rider.prefab meshes & shared materials with per-instance MaterialPropertyBlock
///     coat/outfit textures (NEVER modifies Mat_NewHorse.mat or Mat_KyrgyzRider.mat)
///   - Spectator horses remain strictly stationary in calm Idle (never race, never enter track)
///   - Riders subtly turn heads to watch the starting lineup & passing 10-horse race pack,
///     and perform a restrained, dignified finish salute/nod when the race completes
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public class KyrgyzMountedSpectatorManager : MonoBehaviour
{
    private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
    private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
    private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");

    [Serializable]
    public class MountedSpectatorSlot
    {
        [Header("Identity & Scene Root")]
        public string spectatorId = "MountedSpectator_01";
        public string horseCoatLabel = "Chestnut";
        public string outfitLabel = "Forest Chapan + White Ak-Kalpak";
        public Transform rootTransform;

        [Header("Per-Instance Coat & Outfit Textures (MaterialPropertyBlock)")]
        public Texture2D horseCoatTexture;
        public Texture2D riderOutfitTexture;
        [Range(0f, 1f)] public float horseCoatSmoothness = 0.28f;
        [Range(0f, 1f)] public float riderClothSmoothness = 0.18f;

        [Header("Idle & Subtle Spectator Gesture Tuning")]
        public float idlePhaseOffset = 0.0f;
        public bool raiseHandOnFinish = true;
        public float finishGestureDelay = 0.25f;

        [Header("Runtime Telemetry (Read-Only)")]
        [SerializeField] private string currentBehaviorState = "CalmWatching";
        [SerializeField] private float currentHeadYawDeg;
        [SerializeField] private float currentSaluteBlend01;
        [SerializeField] private float driftFromAnchorMeters;

        public string CurrentBehaviorState => currentBehaviorState;
        public float CurrentHeadYawDeg => currentHeadYawDeg;
        public float CurrentSaluteBlend01 => currentSaluteBlend01;
        public float DriftFromAnchorMeters => driftFromAnchorMeters;

        // Cached runtime references (zero per-frame allocations)
        internal ExperimentalHorseAnimator _horseAnim;
        internal Renderer _horseRenderer;
        internal Renderer _riderRenderer;
        internal Transform _riderHead;
        internal Transform _riderNeck;
        internal Transform _riderRightArm;
        internal Transform _riderRightForeArm;
        internal Vector3 _anchorWorldPos;
        internal Quaternion _anchorWorldRot;
        internal bool _anchorCaptured;
        internal float _smoothedHeadYaw;
        internal float _saluteBlend;
        internal float _finishElapsed;

        internal void SetTelemetry(string state, float headYaw, float salute, float drift)
        {
            currentBehaviorState = state;
            currentHeadYawDeg = headYaw;
            currentSaluteBlend01 = salute;
            driftFromAnchorMeters = drift;
        }
    }

    [Header("Existing Race Systems (Read-Only Integration)")]
    public RaceFlowController flowController;
    public TenHorseRaceManager raceManager;

    [Header("3 Mounted Kyrgyz Horsemen Spectators (Right Side, Outside Fence_R)")]
    public MountedSpectatorSlot[] horsemen = new MountedSpectatorSlot[3];

    private MaterialPropertyBlock _mpb;
    private RaceFlowState _lastObservedState = RaceFlowState.Ready;
    private bool _runtimeInitialized;

    void OnEnable()
    {
        ResolveReferences();
        ApplyAllAppearances();
        if (Application.isPlaying)
        {
            InitializeRuntimeSpectators();
            if (flowController != null)
            {
                flowController.OnSessionReset -= HandleSessionReset;
                flowController.OnSessionReset += HandleSessionReset;
            }
        }
    }

    void OnDisable()
    {
        if (Application.isPlaying && flowController != null)
        {
            flowController.OnSessionReset -= HandleSessionReset;
        }
    }

    void Start()
    {
        ResolveReferences();
        ApplyAllAppearances();
        if (Application.isPlaying)
            InitializeRuntimeSpectators();
    }

    void OnValidate()
    {
        ApplyAllAppearances();
    }

    public void ResolveReferences()
    {
        if (flowController == null) flowController = FindAnyObjectByType<RaceFlowController>();
        if (raceManager == null) raceManager = FindAnyObjectByType<TenHorseRaceManager>();

        if (horsemen == null) return;
        for (int i = 0; i < horsemen.Length; i++)
        {
            var slot = horsemen[i];
            if (slot == null || slot.rootTransform == null) continue;
            ResolveSlotInternals(slot);
        }
    }

    private static void ResolveSlotInternals(MountedSpectatorSlot slot)
    {
        if (slot._horseAnim == null)
            slot._horseAnim = slot.rootTransform.GetComponent<ExperimentalHorseAnimator>();

        if (slot._horseRenderer == null || slot._riderRenderer == null)
        {
            var renderers = slot.rootTransform.GetComponentsInChildren<Renderer>(true);
            for (int r = 0; r < renderers.Length; r++)
            {
                var rend = renderers[r];
                if (rend == null) continue;
                string gn = rend.gameObject.name;
                if (gn.Contains("Rein") || gn.Contains("BitRing")) continue;
                string mn = rend.sharedMaterial != null ? rend.sharedMaterial.name : "";
                if (slot._horseRenderer == null && (mn.Contains("NewHorse") || IsUnder(rend.transform, "NewHorse_Model")))
                    slot._horseRenderer = rend;
                else if (slot._riderRenderer == null && (mn.Contains("KyrgyzRider") || IsUnder(rend.transform, "NewRider_Model")))
                    slot._riderRenderer = rend;
            }
        }

        if (slot._riderHead == null)
        {
            Transform riderRoot = slot.rootTransform.Find("NewRider_Model");
            Transform searchRoot = riderRoot != null ? riderRoot : slot.rootTransform;
            slot._riderHead = FindChildContains(searchRoot, "Head");
            slot._riderNeck = FindChildContains(searchRoot, "Neck");
            slot._riderRightArm = FindChildExactOrSuffix(searchRoot, "RightArm");
            slot._riderRightForeArm = FindChildExactOrSuffix(searchRoot, "RightForeArm");
        }
    }

    private static bool IsUnder(Transform t, string ancestorName)
    {
        while (t != null)
        {
            if (t.name == ancestorName) return true;
            t = t.parent;
        }
        return false;
    }

    private static Transform FindChildContains(Transform root, string token)
    {
        if (root == null) return null;
        if (root.name.EndsWith(token, StringComparison.OrdinalIgnoreCase)) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            var found = FindChildContains(root.GetChild(i), token);
            if (found != null) return found;
        }
        return null;
    }

    private static Transform FindChildExactOrSuffix(Transform root, string suffix)
    {
        if (root == null) return null;
        if (root.name.Equals(suffix, StringComparison.OrdinalIgnoreCase) ||
            root.name.EndsWith(":" + suffix, StringComparison.OrdinalIgnoreCase))
            return root;
        for (int i = 0; i < root.childCount; i++)
        {
            var found = FindChildExactOrSuffix(root.GetChild(i), suffix);
            if (found != null) return found;
        }
        return null;
    }

    public void ApplyAllAppearances()
    {
        if (horsemen == null) return;
        if (_mpb == null) _mpb = new MaterialPropertyBlock();

        for (int i = 0; i < horsemen.Length; i++)
        {
            var slot = horsemen[i];
            if (slot == null || slot.rootTransform == null) continue;
            ResolveSlotInternals(slot);

            if (slot._horseRenderer != null && slot.horseCoatTexture != null)
            {
                slot._horseRenderer.GetPropertyBlock(_mpb);
                _mpb.SetTexture(BaseMapId, slot.horseCoatTexture);
                _mpb.SetTexture(MainTexId, slot.horseCoatTexture);
                _mpb.SetFloat(SmoothnessId, slot.horseCoatSmoothness);
                slot._horseRenderer.SetPropertyBlock(_mpb);
            }

            if (slot._riderRenderer != null && slot.riderOutfitTexture != null)
            {
                slot._riderRenderer.GetPropertyBlock(_mpb);
                _mpb.SetTexture(BaseMapId, slot.riderOutfitTexture);
                _mpb.SetTexture(MainTexId, slot.riderOutfitTexture);
                _mpb.SetFloat(SmoothnessId, slot.riderClothSmoothness);
                slot._riderRenderer.SetPropertyBlock(_mpb);
            }
        }
    }

    private void InitializeRuntimeSpectators()
    {
        if (horsemen == null) return;

        for (int i = 0; i < horsemen.Length; i++)
        {
            var slot = horsemen[i];
            if (slot == null || slot.rootTransform == null) continue;
            ResolveSlotInternals(slot);

            if (!slot._anchorCaptured)
            {
                slot._anchorWorldPos = slot.rootTransform.position;
                slot._anchorWorldRot = slot.rootTransform.rotation;
                slot._anchorCaptured = true;
            }

            // Strictly enforce calm stationary Idle spectator mode (NEVER races!)
            if (slot._horseAnim != null)
            {
                slot._horseAnim.externalControlMode = true;
                slot._horseAnim.enableForwardMovement = false;
                slot._horseAnim.currentGait = ExperimentalHorseAnimator.GaitState.Idle;
                slot._horseAnim.enabled = true;
            }

            slot._smoothedHeadYaw = 0f;
            slot._saluteBlend = 0f;
            slot._finishElapsed = 0f;
            slot.SetTelemetry("CalmWatching", 0f, 0f, 0f);
        }

        _runtimeInitialized = true;
    }

    private void HandleSessionReset()
    {
        if (horsemen == null) return;
        for (int i = 0; i < horsemen.Length; i++)
        {
            var slot = horsemen[i];
            if (slot == null || slot.rootTransform == null) continue;
            if (slot._anchorCaptured)
            {
                slot.rootTransform.position = slot._anchorWorldPos;
                slot.rootTransform.rotation = slot._anchorWorldRot;
            }
            if (slot._horseAnim != null)
            {
                slot._horseAnim.enabled = true;
                slot._horseAnim.currentGait = ExperimentalHorseAnimator.GaitState.Idle;
            }
            slot._saluteBlend = 0f;
            slot._finishElapsed = 0f;
            slot.SetTelemetry("CalmWatching", 0f, 0f, 0f);
        }
    }

    private RaceFlowState GetEffectiveState()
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

    // LateUpdate runs cleanly AFTER ExperimentalHorseAnimator applies the base seated Idle pose,
    // layering subtle spectator head tracking and dignified finish gestures cleanly on top!
    void LateUpdate()
    {
        if (!Application.isPlaying || !_runtimeInitialized || horsemen == null) return;

        RaceFlowState state = GetEffectiveState();
        bool isPaused = (state == RaceFlowState.Paused);
        float dt = Time.deltaTime;

        // Compute focal point on the racetrack for natural spectator head-tracking
        Vector3 watchTarget = new Vector3(1.4f, 1.5f, 5.0f); // Start line default
        if (raceManager != null)
        {
            if (state == RaceFlowState.Racing || state == RaceFlowState.Paused)
            {
                raceManager.GetPackBounds(out Vector3 center, out _, out float leadZ, out _);
                watchTarget = new Vector3(center.x, 1.6f, Mathf.Lerp(center.z, leadZ, 0.45f));
            }
            else if (state == RaceFlowState.Finished)
            {
                watchTarget = new Vector3(1.4f, 1.6f, 230.0f);
            }
        }

        for (int i = 0; i < horsemen.Length; i++)
        {
            var slot = horsemen[i];
            if (slot == null || slot.rootTransform == null) continue;

            // Hard guarantee: spectator horses NEVER move off their anchor or leave Idle gait
            if (slot._anchorCaptured)
            {
                slot.rootTransform.position = slot._anchorWorldPos;
                slot.rootTransform.rotation = slot._anchorWorldRot;
            }

            if (slot._horseAnim != null)
            {
                slot._horseAnim.externalControlMode = true;
                slot._horseAnim.enableForwardMovement = false;
                slot._horseAnim.currentGait = ExperimentalHorseAnimator.GaitState.Idle;
                slot._horseAnim.enabled = !isPaused;
            }

            if (isPaused)
            {
                ApplyRiderPostureOverlay(slot);
                slot.SetTelemetry("PausedCalm", slot._smoothedHeadYaw, slot._saluteBlend, 0f);
                continue;
            }

            // Compute desired natural head yaw toward the horses (clamped to realistic human neck range [-44, +44] deg)
            Vector3 toTarget = watchTarget - slot.rootTransform.position;
            toTarget.y = 0f;
            float targetYaw = 0f;
            if (toTarget.sqrMagnitude > 0.25f)
            {
                Vector3 localDir = slot.rootTransform.InverseTransformDirection(toTarget.normalized);
                float angleDeg = Mathf.Atan2(localDir.x, localDir.z) * Mathf.Rad2Deg;
                // Subtle occasional natural glance variation
                float glance = Mathf.Sin(Time.time * 0.55f + slot.idlePhaseOffset * 6.28f) * 4.0f;
                targetYaw = Mathf.Clamp(angleDeg * 0.68f + glance, -42f, 42f);
            }

            slot._smoothedHeadYaw = Mathf.Lerp(slot._smoothedHeadYaw, targetYaw, Mathf.Clamp01(dt * 2.8f));

            // Restrained dignified finish gesture (only on Finish, settles gently back down after ~4.5s)
            float targetSalute = 0f;
            string behaviorLabel = state switch
            {
                RaceFlowState.Countdown => "CountdownWatching",
                RaceFlowState.Racing => "WatchingRace",
                RaceFlowState.Finished => "FinishAppreciation",
                _ => "CalmWatching"
            };

            if (state == RaceFlowState.Finished)
            {
                slot._finishElapsed += dt;
                if (slot.raiseHandOnFinish && slot._finishElapsed >= slot.finishGestureDelay && slot._finishElapsed <= 5.0f)
                    targetSalute = 1.0f;
            }
            else
            {
                slot._finishElapsed = 0f;
            }

            slot._saluteBlend = Mathf.Lerp(slot._saluteBlend, targetSalute, Mathf.Clamp01(dt * 3.0f));
            ApplyRiderPostureOverlay(slot);

            float drift = slot._anchorCaptured ? Vector3.Distance(slot.rootTransform.position, slot._anchorWorldPos) : 0f;
            slot.SetTelemetry(behaviorLabel, slot._smoothedHeadYaw, slot._saluteBlend, drift);
        }

        _lastObservedState = state;
    }

    private static void ApplyRiderPostureOverlay(MountedSpectatorSlot slot)
    {
        if (slot._riderNeck != null)
            slot._riderNeck.localRotation *= Quaternion.Euler(0f, slot._smoothedHeadYaw * 0.35f, 0f);
        if (slot._riderHead != null)
            slot._riderHead.localRotation *= Quaternion.Euler(0f, slot._smoothedHeadYaw * 0.65f, 0f);

        // Restrained respectful right-arm raise salute on Finish (only when saluteBlend > 0.01)
        if (slot._saluteBlend > 0.01f && slot._riderRightArm != null)
        {
            float wave = Mathf.Sin(Time.time * 4.0f + slot.idlePhaseOffset * 6.28f) * 6.0f * slot._saluteBlend;
            slot._riderRightArm.localRotation *= Quaternion.Euler(-38.0f * slot._saluteBlend, 0f, -18.0f * slot._saluteBlend + wave);
            if (slot._riderRightForeArm != null)
                slot._riderRightForeArm.localRotation *= Quaternion.Euler(0f, 0f, -24.0f * slot._saluteBlend);
        }
    }
}
