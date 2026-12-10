using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Phase 19 — Lightweight, Zero-GC Cinematic Post-Processing Accent Controller.
///
/// Design principles:
///   - Normal gameplay (Ready, Countdown, Racing) stays 100% crisp: Depth of Field OFF,
///     subtle baseline Vignette (0.11), ACES Tonemapping, natural Tian Shan morning color grading.
///   - During the Finish Winner Celebration Spotlight ONLY, gently engages subtle cinema
///     framing (vignette 0.11 -> 0.18 and soft background Bokeh DoF focused precisely on
///     the winning horse & rider), then smoothly releases when Final Rankings appear or on Reset.
///   - Strictly READ-ONLY against RaceFlowController and RaceCinematicDirector; never alters gameplay.
/// </summary>
[DisallowMultipleComponent]
public class KyrgyzCinematicPostFXController : MonoBehaviour
{
    [Header("References")]
    public Volume globalVolume;
    public RaceFlowController flowController;
    public RaceCinematicDirector cinematicDirector;

    [Header("Gameplay vs Celebration Framing")]
    [Range(0f, 0.35f)] public float gameplayVignetteIntensity = 0.11f;
    [Range(0f, 0.35f)] public float celebrationVignetteIntensity = 0.18f;
    public bool enableWinnerSpotlightDoF = true;
    [Range(20f, 65f)] public float celebrationFocalLength = 34f;
    [Range(4.0f, 11.0f)] public float celebrationAperture = 6.2f;
    public float blendSpeed = 2.6f;

    private Vignette _vignette;
    private DepthOfField _dof;
    private float _celebrationBlend;
    private bool _cachedOverrides;

    void Awake()
    {
        ResolveReferences();
        CacheVolumeOverrides();
    }

    void OnEnable()
    {
        ResolveReferences();
        CacheVolumeOverrides();
    }

    public void ResolveReferences()
    {
        if (globalVolume == null) globalVolume = GetComponent<Volume>();
        if (flowController == null) flowController = FindAnyObjectByType<RaceFlowController>();
        if (cinematicDirector == null) cinematicDirector = FindAnyObjectByType<RaceCinematicDirector>();
    }

    private void CacheVolumeOverrides()
    {
        _cachedOverrides = false;
        if (globalVolume == null || globalVolume.sharedProfile == null) return;

        // Access runtime profile safely during Play Mode so we never dirty the shared asset on disk
        VolumeProfile prof = Application.isPlaying ? globalVolume.profile : globalVolume.sharedProfile;
        if (prof == null) return;

        prof.TryGet(out _vignette);
        prof.TryGet(out _dof);
        _cachedOverrides = (_vignette != null || _dof != null);
    }

    void LateUpdate()
    {
        if (!Application.isPlaying) return;
        if (!_cachedOverrides) CacheVolumeOverrides();
        if (!_cachedOverrides) return;

        bool inWinnerSpotlight = flowController != null
            && flowController.CurrentState == RaceFlowState.Finished
            && cinematicDirector != null
            && cinematicDirector.ShowingWinnerSpotlight
            && cinematicDirector.FinalRankingsAlpha < 0.45f;

        float target = inWinnerSpotlight ? 1f : 0f;
        _celebrationBlend = Mathf.MoveTowards(_celebrationBlend, target, Time.unscaledDeltaTime * blendSpeed);

        if (_vignette != null)
        {
            _vignette.intensity.value = Mathf.Lerp(gameplayVignetteIntensity, celebrationVignetteIntensity, _celebrationBlend);
        }

        if (_dof != null)
        {
            bool wantDoF = enableWinnerSpotlightDoF && _celebrationBlend > 0.02f;
            _dof.active = wantDoF;
            if (wantDoF)
            {
                Camera cam = Camera.main;
                float dist = 10.5f;
                if (cam != null && cinematicDirector != null && cinematicDirector.WinnerTransform != null)
                {
                    dist = Mathf.Clamp(Vector3.Distance(cam.transform.position, cinematicDirector.WinnerTransform.position + Vector3.up * 1.4f), 4.5f, 32f);
                }
                _dof.focusDistance.value = dist;
                _dof.focalLength.value = Mathf.Lerp(18f, celebrationFocalLength, _celebrationBlend);
                _dof.aperture.value = Mathf.Lerp(12f, celebrationAperture, _celebrationBlend);
            }
        }
    }

    /// <summary>
    /// Clean runtime quality switcher (0=Low, 1=Medium, 2=High, 3=Ultra) for future mobile settings UI.
    /// </summary>
    public static void ApplyQualityPreset(int levelIndex)
    {
        int clamped = Mathf.Clamp(levelIndex, 0, Mathf.Max(0, QualitySettings.names.Length - 1));
        QualitySettings.SetQualityLevel(clamped, applyExpensiveChanges: true);
    }
}
