using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Phase 9 — Single Lightweight Shared Environmental Wind Controller for KyrgyzWorld_10Horse_Lineup_Test.unity.
///
/// Drives ALL 28 Kyrgyz flags and ALL 10,186 meadow grass / wildflower objects purely via 3 global GPU shader
/// vectors (ZERO per-object Update loops, ZERO per-frame heap allocations, full GPU instancing preserved)
/// and applies synchronized gentle horizontal wind drift to the 4 kazan smoke particle systems.
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public class KyrgyzEnvironmentWind : MonoBehaviour
{
    private static readonly int WindDirId  = Shader.PropertyToID("_KyrgyzWindDir");
    private static readonly int FlagWindId = Shader.PropertyToID("_KyrgyzFlagWind");
    private static readonly int VegWindId  = Shader.PropertyToID("_KyrgyzVegWind");

    [Header("Global Wind Configuration")]
    [Tooltip("Toggle environmental wind animation on/off cleanly.")]
    public bool enableWind = true;

    [Tooltip("Overall wind strength multiplier (1.0 = gentle natural alpine breeze).")]
    [Range(0.0f, 2.5f)]
    public float windStrength = 1.0f;

    [Tooltip("Horizontal wind direction in degrees (0 = +Z, 90 = +X).")]
    [Range(0.0f, 360.0f)]
    public float windDirectionDegrees = 38.0f;

    [Header("Natural Gust Variation")]
    [Range(0.0f, 0.8f)]
    public float gustStrength = 0.28f;
    [Range(0.1f, 1.5f)]
    public float gustFrequency = 0.42f;

    [Header("Layer Tuning")]
    [Range(0.0f, 2.0f)]
    public float flagWaveStrength = 1.0f;
    [Range(0.5f, 5.0f)]
    public float flagWaveSpeed = 2.65f;

    [Range(0.0f, 2.0f)]
    public float vegetationSwayStrength = 1.0f;
    [Range(0.5f, 4.0f)]
    public float vegetationSwaySpeed = 1.85f;

    [Header("Synchronized Kazan Smoke Drift")]
    [Range(0.0f, 1.5f)]
    public float smokeWindDrift = 0.62f;
    public List<ParticleSystem> kazanSmokeSystems = new List<ParticleSystem>();

    // Cached height-progressive curves (zero per-frame allocations):
    // Lower smoke rises vertically & concentrates above kazan; upper smoke gently bends into the alpine wind.
    private static readonly AnimationCurve SmokeWindHeightCurve = new AnimationCurve(
        new Keyframe(0.00f, 0.05f, 0.0f, 0.2f),
        new Keyframe(0.24f, 0.16f, 0.5f, 0.8f),
        new Keyframe(0.62f, 0.78f, 1.2f, 1.2f),
        new Keyframe(1.00f, 1.25f, 0.6f, 0.0f));

    private static readonly AnimationCurve SmokeBuoyancyCurve = new AnimationCurve(
        new Keyframe(0.00f, 0.42f),
        new Keyframe(0.35f, 0.28f),
        new Keyframe(0.75f, 0.12f),
        new Keyframe(1.00f, 0.02f));

    // Internal accumulated continuous phases (avoids jumps when tuning speed in Inspector)
    private float _flagPhase;
    private float _vegPhase;
    private float _gustClock;

    public Vector3 CurrentWindDirection { get; private set; }
    public float CurrentGustFactor { get; private set; }

    void OnEnable()
    {
        PushWindGlobals(0f);
    }

    void OnValidate()
    {
        PushWindGlobals(0f);
    }

    void Update()
    {
        float dt = Application.isPlaying ? Time.deltaTime : 0f;
        PushWindGlobals(dt);
    }

    void OnDisable()
    {
        // Restore neutral defaults when disabled
        Shader.SetGlobalVector(WindDirId, Vector4.zero);
        Shader.SetGlobalVector(FlagWindId, new Vector4(-1f, 0f, 0f, 1f));
        Shader.SetGlobalVector(VegWindId, new Vector4(-1f, 0f, 0f, 1f));
    }

    private void PushWindGlobals(float dt)
    {
        float rad = windDirectionDegrees * Mathf.Deg2Rad;
        Vector3 dir = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
        CurrentWindDirection = dir;

        if (!enableWind || windStrength <= 0.0001f)
        {
            CurrentGustFactor = 0f;
            Shader.SetGlobalVector(WindDirId, new Vector4(dir.x, 0f, dir.z, 0f));
            Shader.SetGlobalVector(FlagWindId, new Vector4(-1f, 0f, _flagPhase, 0f));
            Shader.SetGlobalVector(VegWindId, new Vector4(-1f, 0f, _vegPhase, 0f));
            UpdateSmokeDrift(Vector3.zero);
            return;
        }

        _gustClock += dt;
        // Organic non-repeating two-harmonic gust envelope
        float gustWave = 0.62f * Mathf.Sin(_gustClock * gustFrequency * 6.28318f)
                       + 0.38f * Mathf.Sin(_gustClock * gustFrequency * 3.89f + 1.4f);
        float gust = 1.0f + gustStrength * gustWave;
        CurrentGustFactor = gust;

        float effStrength = windStrength * gust;
        _flagPhase += dt * flagWaveSpeed * (0.85f + 0.15f * gust);
        _vegPhase  += dt * vegetationSwaySpeed * (0.85f + 0.15f * gust);

        Shader.SetGlobalVector(WindDirId, new Vector4(dir.x, 0f, dir.z, effStrength));
        Shader.SetGlobalVector(FlagWindId, new Vector4(flagWaveStrength * effStrength, flagWaveSpeed, _flagPhase, gust));
        Shader.SetGlobalVector(VegWindId, new Vector4(vegetationSwayStrength * effStrength, vegetationSwaySpeed, _vegPhase, gust));

        UpdateSmokeDrift(dir * (smokeWindDrift * effStrength));
    }

    private void UpdateSmokeDrift(Vector3 driftVelocity)
    {
        if (kazanSmokeSystems == null || kazanSmokeSystems.Count == 0) return;
        for (int i = 0; i < kazanSmokeSystems.Count; i++)
        {
            var ps = kazanSmokeSystems[i];
            if (ps == null) continue;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(driftVelocity.x, SmokeWindHeightCurve);
            vel.y = new ParticleSystem.MinMaxCurve(1.0f, SmokeBuoyancyCurve);
            vel.z = new ParticleSystem.MinMaxCurve(driftVelocity.z, SmokeWindHeightCurve);
        }
    }
}
