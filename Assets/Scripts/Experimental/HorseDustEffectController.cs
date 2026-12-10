using UnityEngine;

/// <summary>
/// Phase 10 — Per-horse hoof dirt dust controller attached to each scene horse (RaceHorse_Lane_01..10).
/// Drives a lightweight mobile-friendly world-space ParticleSystem near the horse's hooves strictly from
/// existing movement telemetry (RaceHorseLaneMover + RaceFlowController + KyrgyzEnvironmentWind),
/// without modifying any horse prefab, animation, or race gameplay script.
/// </summary>
[DisallowMultipleComponent]
public class HorseDustEffectController : MonoBehaviour
{
    [Header("Configuration & References")]
    public HorseEffectsAudioConfig config;
    public RaceHorseLaneMover laneMover;
    public RaceFlowController flowController;
    public KyrgyzEnvironmentWind environmentWind;
    public ParticleSystem dustParticles;

    [Header("Runtime Telemetry (Read-Only)")]
    [SerializeField] private float currentEmissionRate;
    [SerializeField] private float currentAlpha;
    [SerializeField] private float currentSizeScale = 1f;
    [SerializeField] private int liveParticleCount;
    [SerializeField] private bool isSuspendedForPause;

    private ParticleSystem.MainModule _mainModule;
    private ParticleSystem.EmissionModule _emissionModule;
    private ParticleSystem.VelocityOverLifetimeModule _velModule;
    private bool _modulesCached;
    private float _smoothedRate;
    private float _smoothedAlpha;
    private float _smoothedSize = 1f;

    // Pre-allocated scratch buffer for verification height queries (zero runtime GC)
    private ParticleSystem.Particle[] _particleSampleBuffer;

    public float CurrentEmissionRate => currentEmissionRate;
    public float CurrentAlpha => currentAlpha;
    public float CurrentSizeScale => currentSizeScale;
    public int LiveParticleCount => dustParticles != null ? dustParticles.particleCount : 0;
    public bool IsSuspendedForPause => isSuspendedForPause;
    public int HorseNumber => laneMover != null ? laneMover.HorseNumber : 0;
    public int LaunchAccentCount { get; private set; }

    void Awake()
    {
        if (laneMover == null) laneMover = GetComponent<RaceHorseLaneMover>();
        if (flowController == null) flowController = FindAnyObjectByType<RaceFlowController>();
        if (environmentWind == null) environmentWind = FindAnyObjectByType<KyrgyzEnvironmentWind>();
        if (dustParticles == null)
        {
            Transform child = transform.Find("Horse_HoofDust_FX");
            if (child != null) dustParticles = child.GetComponent<ParticleSystem>();
        }

        CacheModules();
        ClearDust();
    }

    void OnEnable()
    {
        if (flowController == null) flowController = FindAnyObjectByType<RaceFlowController>();
        if (flowController != null)
        {
            flowController.OnSessionReset += HandleSessionReset;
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

    private void HandleFlowStateChanged(RaceFlowState previous, RaceFlowState next)
    {
        if (!_modulesCached) CacheModules();
        if (!_modulesCached || dustParticles == null) return;

        if (next == RaceFlowState.Paused)
        {
            _smoothedRate = 0f;
            currentEmissionRate = 0f;
            _emissionModule.rateOverTime = 0f;
            if (dustParticles.isPlaying)
                dustParticles.Pause(true);
            isSuspendedForPause = true;
        }
        else if (next == RaceFlowState.Finished || next == RaceFlowState.Ready || next == RaceFlowState.Countdown)
        {
            if (isSuspendedForPause)
            {
                dustParticles.Play(true);
                isSuspendedForPause = false;
            }
            _smoothedRate = 0f;
            currentEmissionRate = 0f;
            _emissionModule.rateOverTime = 0f;
        }
    }

    private void CacheModules()
    {
        if (dustParticles == null) return;
        _mainModule = dustParticles.main;
        _emissionModule = dustParticles.emission;
        _velModule = dustParticles.velocityOverLifetime;
        _modulesCached = true;

        int maxP = config != null ? config.maxParticlesPerHorse : 24;
        _mainModule.maxParticles = maxP;
    }

    private void HandleSessionReset()
    {
        ClearDust();
    }

    /// <summary>
    /// Immediately stops emission and clears all residual dust particles (used on Reset / Ready startup).
    /// </summary>
    public void ClearDust()
    {
        if (!_modulesCached) CacheModules();

        _smoothedRate = 0f;
        _smoothedAlpha = 0f;
        _smoothedSize = 1f;
        currentEmissionRate = 0f;
        currentAlpha = 0f;
        currentSizeScale = 1f;
        isSuspendedForPause = false;
        LaunchAccentCount = 0;

        if (_modulesCached && dustParticles != null)
        {
            _emissionModule.rateOverTime = 0f;
            dustParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            dustParticles.Clear(true);
        }

        liveParticleCount = 0;
    }

    /// <summary>
    /// Phase 12 — Emits a subtle, mobile-safe ground-level dirt kick accent on exact Race GO!
    /// Strictly respects existing maxParticles cap and particle architecture.
    /// </summary>
    public void TriggerLaunchDustAccent(int burstParticles = 5)
    {
        if (!_modulesCached) CacheModules();
        if (!_modulesCached || dustParticles == null || config == null)
            return;

        Color cNear = config.dirtDustColorNear;
        Color cFar  = config.dirtDustColorFar;
        cNear.a = Mathf.Clamp01(config.normalDustAlpha * 1.12f);
        cFar.a  = Mathf.Clamp01(config.normalDustAlpha * 0.96f);
        _mainModule.startColor = new ParticleSystem.MinMaxGradient(cNear, cFar);
        _mainModule.startSize  = new ParticleSystem.MinMaxCurve(
            config.baseDustSizeMin * 1.05f,
            config.baseDustSizeMax * 1.15f);

        Vector3 kick = -transform.forward * 1.05f;
        _velModule.enabled = true;
        _velModule.space = ParticleSystemSimulationSpace.World;
        _velModule.x = new ParticleSystem.MinMaxCurve(kick.x - 0.28f, kick.x + 0.28f);
        _velModule.y = new ParticleSystem.MinMaxCurve(0.22f, 0.50f);
        _velModule.z = new ParticleSystem.MinMaxCurve(kick.z - 0.28f, kick.z + 0.28f);

        if (!dustParticles.isPlaying)
            dustParticles.Play(true);

        int safeCount = Mathf.Clamp(burstParticles, 1, 6);
        dustParticles.Emit(safeCount);
        LaunchAccentCount++;
        liveParticleCount = dustParticles.particleCount;
    }

    void LateUpdate()
    {
        if (!_modulesCached || dustParticles == null || config == null)
            return;

        RaceFlowState flowState = flowController != null ? flowController.CurrentState : RaceFlowState.Ready;

        // 1. Pause: cleanly suspend particle simulation in place so dust freezes with horses
        if (flowState == RaceFlowState.Paused)
        {
            if (!isSuspendedForPause)
            {
                _emissionModule.rateOverTime = 0f;
                if (dustParticles.isPlaying)
                    dustParticles.Pause(true);
                isSuspendedForPause = true;
            }
            currentEmissionRate = 0f;
            liveParticleCount = dustParticles.particleCount;
            return;
        }

        // 2. Resume from Pause: restore particle simulation smoothly
        if (isSuspendedForPause)
        {
            dustParticles.Play(true);
            isSuspendedForPause = false;
        }

        // 3. Determine whether this horse is actively moving in Racing state
        float speed = laneMover != null ? laneMover.currentSpeed : 0f;
        bool horseFinished = laneMover != null && laneMover.hasFinished;
        bool shouldEmit = (flowState == RaceFlowState.Racing)
                       && !horseFinished
                       && (speed >= config.minSpeedForDust);

        float targetRate = 0f;
        float targetAlpha = config.slowDustAlpha;
        float targetSize = 0.85f;

        if (shouldEmit)
        {
            float refSpeed = (laneMover != null && laneMover.baseSpeed > 0.1f)
                ? laneMover.baseSpeed
                : Mathf.Max(1f, config.referenceRaceSpeed);
            float ratio = speed / refSpeed;

            if (ratio <= 1.0f)
            {
                // Ramp up smoothly from stationary -> slow/penalty (0.68x) -> normal gallop (1.0x)
                float lowRamp = Mathf.Clamp01((speed - config.minSpeedForDust) / Mathf.Max(0.5f, refSpeed * 0.55f - config.minSpeedForDust));
                float slowToNorm = Mathf.InverseLerp(0.68f, 1.0f, ratio);
                targetRate  = Mathf.Lerp(config.slowDustRate, config.normalDustRate, slowToNorm) * lowRamp;
                targetAlpha = Mathf.Lerp(config.slowDustAlpha, config.normalDustAlpha, slowToNorm);
                targetSize  = Mathf.Lerp(0.76f, 1.00f, slowToNorm);
            }
            else
            {
                // Scale noticeably upward from normal gallop (1.0x) -> boosted gallop (1.32x)
                float normToBoost = Mathf.Clamp(Mathf.InverseLerp(1.0f, 1.32f, ratio), 0f, 1.35f);
                targetRate  = Mathf.Lerp(config.normalDustRate, config.boostDustRate, normToBoost);
                targetAlpha = Mathf.Lerp(config.normalDustAlpha, config.boostDustAlpha, normToBoost);
                targetSize  = Mathf.Lerp(1.00f, 1.34f, normToBoost);
            }
        }

        float dt = Time.deltaTime;
        float rateLerp = shouldEmit ? Mathf.Clamp01(dt * 9.0f) : Mathf.Clamp01(dt * 18.0f);
        _smoothedRate  = shouldEmit ? Mathf.Lerp(_smoothedRate, targetRate, rateLerp) : 0f;
        _smoothedAlpha = Mathf.Lerp(_smoothedAlpha, targetAlpha, Mathf.Clamp01(dt * 8.0f));
        _smoothedSize  = Mathf.Lerp(_smoothedSize, targetSize, Mathf.Clamp01(dt * 8.0f));

        // Ensure emitter stays playing while emitting or while existing particles fade out naturally
        if (shouldEmit && !dustParticles.isPlaying)
        {
            dustParticles.Play(true);
        }

        _emissionModule.rateOverTime = _smoothedRate;

        if (shouldEmit)
        {
            // Apply dynamic dry-dirt alpha & size scaling
            Color cNear = config.dirtDustColorNear;
            Color cFar  = config.dirtDustColorFar;
            cNear.a = _smoothedAlpha;
            cFar.a  = _smoothedAlpha * 0.88f;
            _mainModule.startColor = new ParticleSystem.MinMaxGradient(cNear, cFar);
            _mainModule.startSize  = new ParticleSystem.MinMaxCurve(
                config.baseDustSizeMin * _smoothedSize,
                config.baseDustSizeMax * _smoothedSize);

            // Subtle backward hoof kick + gentle Phase 9 wind drift while keeping dust low near hooves/hocks
            Vector3 wind = (environmentWind != null && environmentWind.enableWind)
                ? environmentWind.CurrentWindDirection * (0.32f * Mathf.Clamp(environmentWind.windStrength, 0f, 1.5f))
                : Vector3.zero;
            Vector3 trailKick = -transform.forward * Mathf.Clamp(speed * 0.11f, 0.35f, 1.85f);

            _velModule.enabled = true;
            _velModule.space = ParticleSystemSimulationSpace.World;
            _velModule.x = new ParticleSystem.MinMaxCurve(trailKick.x + wind.x - 0.22f, trailKick.x + wind.x + 0.22f);
            _velModule.y = new ParticleSystem.MinMaxCurve(0.24f, 0.56f);
            _velModule.z = new ParticleSystem.MinMaxCurve(trailKick.z + wind.z - 0.22f, trailKick.z + wind.z + 0.22f);
        }

        currentEmissionRate = _smoothedRate;
        currentAlpha = _smoothedAlpha;
        currentSizeScale = _smoothedSize;
        liveParticleCount = dustParticles.particleCount;
    }

    /// <summary>
    /// Diagnostic helper used during verification to confirm all dust particles remain low near ground level.
    /// </summary>
    public float GetMaxLiveParticleWorldY()
    {
        if (dustParticles == null) return transform.position.y;
        int count = dustParticles.particleCount;
        if (count <= 0) return transform.position.y;

        if (_particleSampleBuffer == null || _particleSampleBuffer.Length < count)
            _particleSampleBuffer = new ParticleSystem.Particle[Mathf.Max(count, 32)];

        int got = dustParticles.GetParticles(_particleSampleBuffer);
        float maxY = float.MinValue;
        for (int i = 0; i < got; i++)
        {
            if (_particleSampleBuffer[i].position.y > maxY)
                maxY = _particleSampleBuffer[i].position.y;
        }
        return got > 0 ? maxY : transform.position.y;
    }
}
