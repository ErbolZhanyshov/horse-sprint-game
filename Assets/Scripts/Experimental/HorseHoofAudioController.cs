using UnityEngine;

/// <summary>
/// Phase 10 — Per-horse velocity-synchronized hoof audio controller attached to RaceHorse_Lane_01..10.
///
/// Advances an asymmetric 4-beat gallop stride clock proportional to RaceHorseLaneMover.currentSpeed
/// and triggers non-repeating dry-dirt hoof strikes with subtle pitch/timing variation when real
/// AudioClips are assigned in HorseEffectsAudioConfig AND when granted a voice slot by HorseHoofAudioMixer.
///
/// If no hoof AudioClips are assigned yet, the rhythm scheduler, speed modulation, voice priority,
/// and Pause/Resume/Finish/Reset lifecycle still run cleanly without fabricating audio or logging errors.
/// </summary>
[DisallowMultipleComponent]
public class HorseHoofAudioController : MonoBehaviour
{
    // Realistic asymmetric 4-beat gallop cadence within each stride cycle [0..1):
    // hind-left, hind-right, fore-left, fore-right, followed by airborne suspension (0.68..1.00)
    private static readonly float[] GallopBeatOffsets = { 0.00f, 0.17f, 0.50f, 0.68f };

    [Header("Configuration & References")]
    public HorseEffectsAudioConfig config;
    public RaceHorseLaneMover laneMover;
    public AudioSource hoofAudioSource;
    public AudioSource dustRustleSource;

    [Header("Runtime Telemetry (Read-Only)")]
    [SerializeField] private bool isActiveVoice;
    [SerializeField] private float mixerAssignedVolume;
    [SerializeField] private float currentStepRateHz;
    [SerializeField] private int scheduledStepCount;
    [SerializeField] private int audibleClipPlayCount;
    [SerializeField] private float lastDistanceToCamera;
    [SerializeField] private bool isPaused;

    private float _stridePhase;
    private int _nextBeatIndex;
    private float _nextBeatJitter;
    private int _lastClipIndex = -1;
    private uint _rngState = 1u;

    public int HorseNumber => laneMover != null ? laneMover.HorseNumber : 0;
    public bool IsActiveVoice => isActiveVoice;
    public float MixerAssignedVolume => mixerAssignedVolume;
    public float CurrentStepRateHz => currentStepRateHz;
    public int ScheduledStepCount => scheduledStepCount;
    public int AudibleClipPlayCount => audibleClipPlayCount;
    public float LastDistanceToCamera => lastDistanceToCamera;
    public bool IsPaused => isPaused;
    public bool HasAudioClips => config != null && config.HasHoofAudioClips;

    public bool IsActivelyGalloping
    {
        get
        {
            if (laneMover == null || config == null) return false;
            return !laneMover.hasFinished && laneMover.currentSpeed >= config.minSpeedForDust;
        }
    }

    void Awake()
    {
        if (laneMover == null) laneMover = GetComponent<RaceHorseLaneMover>();
        if (hoofAudioSource == null)
        {
            Transform child = transform.Find("Horse_HoofAudio_Src");
            if (child != null) hoofAudioSource = child.GetComponent<AudioSource>();
        }
        if (dustRustleSource == null)
        {
            Transform child = transform.Find("Horse_DustAudio_Src");
            if (child != null) dustRustleSource = child.GetComponent<AudioSource>();
        }

        ConfigureAudioSources();
        ResetRhythmState();
    }

    private void ConfigureAudioSources()
    {
        float minDist = config != null ? config.minAudibleDistance : 4f;
        float maxDist = config != null ? config.maxAudibleDistance : 42f;

        if (hoofAudioSource != null)
        {
            hoofAudioSource.playOnAwake = false;
            hoofAudioSource.loop = false;
            hoofAudioSource.spatialBlend = 0.72f;
            hoofAudioSource.rolloffMode = AudioRolloffMode.Linear;
            hoofAudioSource.minDistance = minDist;
            hoofAudioSource.maxDistance = maxDist;
            hoofAudioSource.dopplerLevel = 0f;
            hoofAudioSource.priority = 128;
        }

        if (dustRustleSource != null)
        {
            dustRustleSource.playOnAwake = false;
            dustRustleSource.loop = true;
            dustRustleSource.spatialBlend = 0.72f;
            dustRustleSource.rolloffMode = AudioRolloffMode.Linear;
            dustRustleSource.minDistance = minDist;
            dustRustleSource.maxDistance = maxDist;
            dustRustleSource.dopplerLevel = 0f;
            dustRustleSource.volume = 0f;
            dustRustleSource.priority = 148;
        }
    }

    private void ResetRhythmState()
    {
        int horseNum = Mathf.Max(1, HorseNumber);
        // Stagger initial gallop phase per horse so 10 horses never strike in unnatural robotic unison
        _stridePhase = (horseNum * 0.3713f) % 1.0f;
        _nextBeatIndex = 0;
        for (int i = 0; i < GallopBeatOffsets.Length; i++)
        {
            if (GallopBeatOffsets[i] > _stridePhase)
            {
                _nextBeatIndex = i;
                break;
            }
        }
        _rngState = (uint)(horseNum * 7919 + 1337);
        _nextBeatJitter = 0f;
        _lastClipIndex = -1;
    }

    /// <summary>
    /// Called each frame by HorseHoofAudioMixer during active Racing.
    /// </summary>
    public void TickRacingAudio(float dt, bool grantedVoiceSlot, float assignedVolume, float distanceToCam)
    {
        isPaused = false;
        isActiveVoice = grantedVoiceSlot;
        mixerAssignedVolume = grantedVoiceSlot ? Mathf.Clamp01(assignedVolume) : 0f;
        lastDistanceToCamera = distanceToCam;

        if (config == null || laneMover == null || laneMover.hasFinished || laneMover.currentSpeed < config.minSpeedForDust)
        {
            currentStepRateHz = 0f;
            StopDustRustle();
            return;
        }

        float refSpeed = laneMover.baseSpeed > 0.1f ? laneMover.baseSpeed : Mathf.Max(1f, config.referenceRaceSpeed);
        float speedRatio = Mathf.Clamp(laneMover.currentSpeed / refSpeed, 0.25f, 1.85f);
        float strideCyclesPerSec = config.baseStrideCyclesPerSec * speedRatio;
        currentStepRateHz = strideCyclesPerSec * GallopBeatOffsets.Length;

        // Advance asymmetric 4-beat gallop clock
        float prevPhase = _stridePhase;
        _stridePhase += dt * strideCyclesPerSec;

        int safety = 0;
        while (safety++ < 6)
        {
            float beatTarget = Mathf.Clamp(GallopBeatOffsets[_nextBeatIndex] + _nextBeatJitter, 0.0f, 0.98f);
            bool crossed = false;

            if (_stridePhase >= 1.0f)
            {
                if (beatTarget >= prevPhase)
                    crossed = true;
                else
                {
                    _stridePhase -= 1.0f;
                    prevPhase = 0f;
                    if (_stridePhase >= beatTarget)
                        crossed = true;
                    else
                        break;
                }
            }
            else if (prevPhase <= beatTarget && _stridePhase >= beatTarget)
            {
                crossed = true;
            }
            else
            {
                break;
            }

            if (crossed)
            {
                TriggerHoofBeat(speedRatio);
                _nextBeatIndex = (_nextBeatIndex + 1) % GallopBeatOffsets.Length;
                _nextBeatJitter = (NextFloat01() * 2f - 1f) * config.rhythmJitter;
                if (_nextBeatIndex == 0 && _stridePhase >= 1.0f)
                {
                    _stridePhase -= 1.0f;
                    prevPhase = 0f;
                }
            }
        }

        if (_stridePhase >= 1.0f)
            _stridePhase %= 1.0f;

        UpdateDustRustle(speedRatio);
    }

    private void TriggerHoofBeat(float speedRatio)
    {
        scheduledStepCount++;

        if (!isActiveVoice || mixerAssignedVolume <= 0.001f || hoofAudioSource == null || !HasAudioClips)
            return;

        AudioClip[] clips = config.dirtHoofStepClips;
        int clipIdx = 0;
        if (clips.Length > 1)
        {
            clipIdx = (int)(NextFloat01() * clips.Length) % clips.Length;
            if (clipIdx == _lastClipIndex)
                clipIdx = (clipIdx + 1) % clips.Length;
        }
        _lastClipIndex = clipIdx;

        AudioClip clip = clips[clipIdx];
        if (clip == null) return;

        // Subtle speed-correlated pitch + natural per-strike randomness
        float basePitch = Mathf.Lerp(config.minPitch, config.maxPitch, Mathf.Clamp01((speedRatio - 0.65f) / 0.70f));
        float randomPitch = (NextFloat01() * 2f - 1f) * 0.045f;
        hoofAudioSource.pitch = Mathf.Clamp(basePitch + randomPitch, 0.75f, 1.35f);
        hoofAudioSource.PlayOneShot(clip, mixerAssignedVolume);
        audibleClipPlayCount++;
    }

    private void UpdateDustRustle(float speedRatio)
    {
        if (dustRustleSource == null || config == null || config.dustRustleLoopClip == null || !isActiveVoice)
        {
            StopDustRustle();
            return;
        }

        if (dustRustleSource.clip != config.dustRustleLoopClip)
            dustRustleSource.clip = config.dustRustleLoopClip;

        float targetVol = mixerAssignedVolume * config.dustSoundVolume * Mathf.Clamp01(speedRatio);
        dustRustleSource.volume = targetVol;
        dustRustleSource.pitch = Mathf.Clamp(0.85f + 0.15f * speedRatio, 0.75f, 1.25f);

        if (targetVol > 0.002f && !dustRustleSource.isPlaying)
            dustRustleSource.Play();
        else if (targetVol <= 0.002f && dustRustleSource.isPlaying)
            dustRustleSource.Stop();
    }

    private void StopDustRustle()
    {
        if (dustRustleSource != null && dustRustleSource.isPlaying)
            dustRustleSource.Stop();
    }

    public void SetPaused(bool paused)
    {
        if (isPaused == paused) return;
        isPaused = paused;

        if (paused)
        {
            isActiveVoice = false;
            mixerAssignedVolume = 0f;
            currentStepRateHz = 0f;
            if (hoofAudioSource != null && hoofAudioSource.isPlaying) hoofAudioSource.Pause();
            if (dustRustleSource != null && dustRustleSource.isPlaying) dustRustleSource.Pause();
        }
        else
        {
            if (hoofAudioSource != null) hoofAudioSource.UnPause();
            if (dustRustleSource != null) dustRustleSource.UnPause();
        }
    }

    public void StopNonRacing()
    {
        isPaused = false;
        isActiveVoice = false;
        mixerAssignedVolume = 0f;
        currentStepRateHz = 0f;
        StopDustRustle();
        if (hoofAudioSource != null && hoofAudioSource.isPlaying)
            hoofAudioSource.Stop();
    }

    public void StopAndReset()
    {
        StopNonRacing();
        scheduledStepCount = 0;
        audibleClipPlayCount = 0;
        lastDistanceToCamera = 0f;
        ResetRhythmState();
    }

    // Zero-allocation deterministic LCG random [0..1)
    private float NextFloat01()
    {
        _rngState = _rngState * 1664525u + 1013904223u;
        return (_rngState & 0x00FFFFFFu) / 16777216f;
    }
}
