using UnityEngine;

/// <summary>
/// Phase 10 — Shared mobile-friendly configuration for all 10 horses' hoof dust effects
/// and velocity-synchronized hoof audio mixing.
/// Adjust dust curves, particle caps, and audio mixing in one Inspector asset without touching race logic.
/// </summary>
[CreateAssetMenu(fileName = "HorseEffectsAudioConfig", menuName = "KyrgyzHorseRacing/Horse Dust & Audio Config")]
public class HorseEffectsAudioConfig : ScriptableObject
{
    [Header("Hoof Dust — Speed-to-Intensity Curve")]
    [Tooltip("Minimum horse speed (m/s) before any dust emits.")]
    public float minSpeedForDust = 0.5f;
    [Tooltip("Reference normal gallop speed (m/s) used to normalize dust intensity.")]
    public float referenceRaceSpeed = 12.0f;
    [Tooltip("Emission rate (particles/sec) at slow/penalty speed (~0.68x base).")]
    [Range(1f, 20f)]
    public float slowDustRate = 7.0f;
    [Tooltip("Emission rate (particles/sec) at normal gallop speed (1.0x base).")]
    [Range(5f, 35f)]
    public float normalDustRate = 16.0f;
    [Tooltip("Emission rate (particles/sec) at boosted speed (1.32x base).")]
    [Range(10f, 50f)]
    public float boostDustRate = 29.0f;

    [Header("Hoof Dust — Size, Lifetime & Dry Dirt Color")]
    [Range(10, 40)]
    public int maxParticlesPerHorse = 24;
    public float dustLifetimeMin = 0.65f;
    public float dustLifetimeMax = 1.05f;
    public float baseDustSizeMin = 0.30f;
    public float baseDustSizeMax = 0.48f;
    [Range(0.1f, 0.7f)]
    public float slowDustAlpha = 0.25f;
    [Range(0.15f, 0.8f)]
    public float normalDustAlpha = 0.38f;
    [Range(0.2f, 0.85f)]
    public float boostDustAlpha = 0.50f;
    public Color dirtDustColorNear = new Color(0.64f, 0.49f, 0.32f, 1.0f);
    public Color dirtDustColorFar  = new Color(0.76f, 0.63f, 0.46f, 1.0f);

    [Header("Hoof Audio Assets (Assign Realistic Dry-Dirt Hoof Clips Here)")]
    [Tooltip("Dry-dirt single hoof strike clips for rhythmic gallop variation. Leave empty if audio files are pending.")]
    public AudioClip[] dirtHoofStepClips;
    [Tooltip("Optional subtle dry-dirt dust kick/rustle loop clip.")]
    public AudioClip dustRustleLoopClip;

    [Header("Hoof Audio Mixing (Mobile-Friendly)")]
    [Range(0.0f, 1.0f)]
    public float masterHoofVolume = 0.70f;
    [Range(0.0f, 1.0f)]
    public float dustSoundVolume = 0.22f;
    [Tooltip("Distance (m) from camera at which a horse plays at full voice weight.")]
    public float minAudibleDistance = 4.0f;
    [Tooltip("Distance (m) from camera beyond which a horse's hoof audio fades to silence.")]
    public float maxAudibleDistance = 42.0f;
    [Tooltip("Maximum number of horses allowed to emit simultaneous hoof audio (prevents wall-of-noise & clipping).")]
    [Range(1, 10)]
    public int maxSimultaneousHorseAudio = 4;
    [Tooltip("Subtle clarity weight for the currently selected participant's horse.")]
    [Range(1.0f, 1.6f)]
    public float selectedHorsePriorityBoost = 1.25f;

    [Header("Hoof Rhythm Timing")]
    [Tooltip("Gallop stride cycles per second at normal race speed (4 beats per stride cycle).")]
    public float baseStrideCyclesPerSec = 2.0f;
    [Range(0.8f, 1.0f)]
    public float minPitch = 0.91f;
    [Range(1.0f, 1.25f)]
    public float maxPitch = 1.12f;
    [Range(0.0f, 0.12f)]
    public float rhythmJitter = 0.05f;

    public bool HasHoofAudioClips => dirtHoofStepClips != null && dirtHoofStepClips.Length > 0 && dirtHoofStepClips[0] != null;
}
