using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Phase 17 — Single lightweight, mobile-optimized controller for the Finish Festival camp life:
///   - Applies per-instance MaterialPropertyBlock coat/outfit appearances to non-racing Finish camp horses
///     (3 unmounted resting paddock horses + 2 honored mounted Kyrgyz guests strictly outside Fence_R)
///   - Drives subtle organic idle breathing/head-sway for paddock horses and calm Idle animation for
///     mounted guest horses ONLY when the active camera is within finishActiveDistance (zero CPU at Start!)
///   - Distance-gates Finish Festival Kazan fire & smoke ParticleSystems so they prewarm cleanly
///     as the race approaches (~280m out) while consuming zero GPU/CPU when horses are far away at Start
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public class FinishFestivalCampController : MonoBehaviour
{
    private static readonly int BaseColorId  = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId      = Shader.PropertyToID("_Color");
    private static readonly int BaseMapId    = Shader.PropertyToID("_BaseMap");
    private static readonly int MainTexId    = Shader.PropertyToID("_MainTex");
    private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");

    [Serializable]
    public class PaddockHorseSlot
    {
        public string horseId = "FinishCampHorse";
        public string coatLabel = "Bay";
        public Transform rootTransform;
        public Color coatTint = Color.white;
        public float idlePhaseOffset = 0f;

        internal Vector3 _baseLocalPos;
        internal Quaternion _baseLocalRot;
        internal Vector3 _baseLocalScale;
        internal bool _cached;
    }

    [Serializable]
    public class HonoredGuestHorseSlot
    {
        public string guestId = "FinishHonoredGuest";
        public string coatLabel = "Palomino";
        public string outfitLabel = "Forest Chapan + White Ak-Kalpak";
        public Transform rootTransform;
        public Texture2D horseCoatTexture;
        public Texture2D riderOutfitTexture;
        [Range(0f, 1f)] public float horseCoatSmoothness = 0.28f;
        [Range(0f, 1f)] public float riderClothSmoothness = 0.18f;
        public float idlePhaseOffset = 0f;

        internal ExperimentalHorseAnimator _horseAnim;
        internal bool _cached;
    }

    [Header("Finish Area Reference & Mobile Culling Distances")]
    public Vector3 finishFestivalCenter = new Vector3(12.0f, 0.0f, 2005.0f);
    [Tooltip("Distance from finish center within which camp horse animations stay active.")]
    public float campHorseActiveDistance = 175.0f;
    [Tooltip("Distance from finish center within which Finish Kazan fire & smoke emit (prewarms well before arrival).")]
    public float kazanFxActiveDistance = 300.0f;

    [Header("Non-Racing Finish Camp Horses (Strictly Outside Track & Fences)")]
    public List<PaddockHorseSlot> paddockHorses = new List<PaddockHorseSlot>();
    public List<HonoredGuestHorseSlot> honoredGuests = new List<HonoredGuestHorseSlot>();

    [Header("Finish Festival Kazan Particle Systems (Auto-Distance-Gated)")]
    public List<ParticleSystem> finishKazanParticles = new List<ParticleSystem>();

    [Header("Runtime Telemetry (Read-Only)")]
    [SerializeField] private bool campHorsesActiveNow;
    [SerializeField] private bool finishKazanFxActiveNow;
    [SerializeField] private float lastCameraDistToFinish;

    public bool CampHorsesActiveNow => campHorsesActiveNow;
    public bool FinishKazanFxActiveNow => finishKazanFxActiveNow;
    public float LastCameraDistToFinish => lastCameraDistToFinish;

    private MaterialPropertyBlock _mpb;
    private float _nextCullCheckTime;
    private float _idleClock;

    void OnEnable()
    {
        ApplyAllAppearances();
        CacheBaselines();
        if (Application.isPlaying)
        {
            _nextCullCheckTime = 0f;
            RefreshDistanceGates(force: true);
        }
    }

    public void ApplyAllAppearances()
    {
        if (_mpb == null) _mpb = new MaterialPropertyBlock();

        for (int i = 0; i < paddockHorses.Count; i++)
        {
            var slot = paddockHorses[i];
            if (slot == null || slot.rootTransform == null) continue;
            var rs = slot.rootTransform.GetComponentsInChildren<Renderer>(true);
            for (int r = 0; r < rs.Length; r++)
            {
                if (rs[r] == null) continue;
                rs[r].GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorId, slot.coatTint);
                _mpb.SetColor(ColorId, slot.coatTint);
                rs[r].SetPropertyBlock(_mpb);
            }
        }

        for (int i = 0; i < honoredGuests.Count; i++)
        {
            var slot = honoredGuests[i];
            if (slot == null || slot.rootTransform == null) continue;
            var rs = slot.rootTransform.GetComponentsInChildren<Renderer>(true);
            for (int r = 0; r < rs.Length; r++)
            {
                var ren = rs[r];
                if (ren == null) continue;
                string gn = ren.gameObject.name;
                if (gn.Contains("Rein") || gn.Contains("BitRing")) continue;
                string mn = ren.sharedMaterial != null ? ren.sharedMaterial.name : "";
                bool isRider = mn.Contains("KyrgyzRider") || IsUnder(ren.transform, "NewRider_Model");
                bool isHorse = mn.Contains("NewHorse") || IsUnder(ren.transform, "NewHorse_Model");

                if (isRider && slot.riderOutfitTexture != null)
                {
                    ren.GetPropertyBlock(_mpb);
                    _mpb.SetTexture(BaseMapId, slot.riderOutfitTexture);
                    _mpb.SetTexture(MainTexId, slot.riderOutfitTexture);
                    _mpb.SetColor(BaseColorId, Color.white);
                    _mpb.SetFloat(SmoothnessId, slot.riderClothSmoothness);
                    ren.SetPropertyBlock(_mpb);
                }
                else if (isHorse && !isRider && slot.horseCoatTexture != null)
                {
                    ren.GetPropertyBlock(_mpb);
                    _mpb.SetTexture(BaseMapId, slot.horseCoatTexture);
                    _mpb.SetTexture(MainTexId, slot.horseCoatTexture);
                    _mpb.SetColor(BaseColorId, Color.white);
                    _mpb.SetFloat(SmoothnessId, slot.horseCoatSmoothness);
                    ren.SetPropertyBlock(_mpb);
                }
            }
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

    private void CacheBaselines()
    {
        for (int i = 0; i < paddockHorses.Count; i++)
        {
            var slot = paddockHorses[i];
            if (slot == null || slot.rootTransform == null || slot._cached) continue;
            slot._baseLocalPos = slot.rootTransform.localPosition;
            slot._baseLocalRot = slot.rootTransform.localRotation;
            slot._baseLocalScale = slot.rootTransform.localScale;
            slot._cached = true;
        }

        for (int i = 0; i < honoredGuests.Count; i++)
        {
            var slot = honoredGuests[i];
            if (slot == null || slot.rootTransform == null) continue;
            if (slot._horseAnim == null)
                slot._horseAnim = slot.rootTransform.GetComponent<ExperimentalHorseAnimator>();
            if (slot._horseAnim != null)
            {
                slot._horseAnim.externalControlMode = true;
                slot._horseAnim.enableForwardMovement = false;
                slot._horseAnim.currentGait = ExperimentalHorseAnimator.GaitState.Idle;
            }
            slot._cached = true;
        }
    }

    void Update()
    {
        if (!Application.isPlaying) return;

        float now = Time.time;
        if (now >= _nextCullCheckTime)
        {
            RefreshDistanceGates(force: false);
            _nextCullCheckTime = now + 0.35f;
        }

        if (!campHorsesActiveNow) return;

        _idleClock += Time.deltaTime;

        // Subtle, natural resting breathing & gentle head-turn sway for unmounted paddock horses
        for (int i = 0; i < paddockHorses.Count; i++)
        {
            var slot = paddockHorses[i];
            if (slot == null || slot.rootTransform == null || !slot._cached) continue;

            float ph = _idleClock * 1.15f + slot.idlePhaseOffset * 6.283f;
            float breath = 1.0f + Mathf.Sin(ph) * 0.009f;
            float pitch = Mathf.Sin(ph * 0.55f) * 1.15f;
            float yaw = Mathf.Sin(ph * 0.32f + 1.1f) * 1.60f;

            slot.rootTransform.localScale = new Vector3(
                slot._baseLocalScale.x,
                slot._baseLocalScale.y * breath,
                slot._baseLocalScale.z);
            slot.rootTransform.localRotation = slot._baseLocalRot * Quaternion.Euler(pitch, yaw, 0f);
        }
    }

    public void RefreshDistanceGates(bool force)
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        float dist = Vector3.Distance(cam.transform.position, finishFestivalCenter);
        lastCameraDistToFinish = dist;

        bool wantHorses = dist <= campHorseActiveDistance;
        if (force || wantHorses != campHorsesActiveNow)
        {
            campHorsesActiveNow = wantHorses;
            for (int i = 0; i < honoredGuests.Count; i++)
            {
                var slot = honoredGuests[i];
                if (slot == null || slot._horseAnim == null) continue;
                slot._horseAnim.enabled = wantHorses;
                if (wantHorses)
                {
                    slot._horseAnim.currentGait = ExperimentalHorseAnimator.GaitState.Idle;
                    slot._horseAnim.EvaluatePoseAt(ExperimentalHorseAnimator.GaitState.Idle, slot.idlePhaseOffset);
                }
            }
        }

        bool wantKazan = dist <= kazanFxActiveDistance;
        if (force || wantKazan != finishKazanFxActiveNow)
        {
            finishKazanFxActiveNow = wantKazan;
            for (int i = 0; i < finishKazanParticles.Count; i++)
            {
                var ps = finishKazanParticles[i];
                if (ps == null) continue;
                if (wantKazan)
                {
                    if (!ps.isPlaying)
                        ps.Play(true);
                }
                else
                {
                    if (ps.isPlaying)
                        ps.Pause(true);
                }
            }
        }
    }
}
