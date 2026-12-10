using System;
using UnityEngine;

/// <summary>
/// Immutable snapshot of calculated race parameters locked at the beginning of a race
/// (before Countdown) so pacing stays 100% consistent throughout a single race session.
/// </summary>
[Serializable]
public struct ResolvedRaceBalance
{
    public int questionCount;
    public float virtualRaceDistance;
    public float physicalTrackLength;
    public float distanceMultiplier;
    public float baseSpeedMultiplier;
    public float effectiveBaseSpeed;
    public float questionProgressionMultiplier;
    public float effectiveBoostMultiplier;
    public float effectiveBoostDuration;
    public float effectiveSlowMultiplier;
    public float effectiveSlowDuration;
    public float correctProgressBonusMeters;
    public float maxProgressPerQuestion01;
    public float targetPassiveDurationSeconds;
    public float targetCompetitiveDurationSeconds;

    /// <summary>
    /// Ratio converting virtual meters to physical world-Z meters along the fenced track.
    /// </summary>
    public float VirtualToPhysicalScale => virtualRaceDistance > 0.01f
        ? (physicalTrackLength / virtualRaceDistance)
        : 1f;

    public override string ToString()
    {
        return $"Q={questionCount} | VirtualDist={virtualRaceDistance:F0}m (x{distanceMultiplier:F2}) | " +
               $"BaseSpd={effectiveBaseSpeed:F2}m/s (x{baseSpeedMultiplier:F2}) | ProgMult=x{questionProgressionMultiplier:F2} | " +
               $"Boost={effectiveBoostMultiplier:F2}x/{effectiveBoostDuration:F1}s (+{correctProgressBonusMeters:F1}m surge) | " +
               $"Slow={effectiveSlowMultiplier:F2}x/{effectiveSlowDuration:F1}s | " +
               $"TargetDur={targetCompetitiveDurationSeconds:F0}-{targetPassiveDurationSeconds:F0}s";
    }
}

/// <summary>
/// Phase 16 — Clean, transparent, configurable Question-Based Dynamic Race Balancing calculator.
///
/// Core Design Philosophy:
///   - Baseline = 15 questions -> 800m virtual distance, 12.0 m/s base speed (~54-67s balanced race)
///   - Fewer questions (< 15)  -> moderately shorter virtual distance (min 550m), moderately faster base speed (up to 1.24x),
///                                stronger per-question progression impact (up to 1.65x, capped <= 4.5% distance/question)
///   - More questions (> 15)   -> longer virtual distance (up to 1050m), moderately gentler base speed (down to 0.78x),
///                                more gradual per-question progression (down to 0.60x) so horses never finish prematurely
///   - Strictly continuous power curves: ZERO abrupt cliffs between question-count ranges.
/// </summary>
[Serializable]
public class RaceBalancingSettings
{
    [Header("Baseline Reference (15 Questions)")]
    [Tooltip("Ideal baseline question count where all multipliers equal 1.00.")]
    [Range(5, 30)]
    public int baselineQuestionCount = 15;

    [Tooltip("Baseline extended race distance in meters at 15 questions (Phase 16.1 extended physical track = 2000m).")]
    [Range(400f, 3500f)]
    public float baselineVirtualDistance = 2000f;

    [Tooltip("Physical fenced racetrack length in Unity world meters (Start Z=5m to Finish Z=2005m).")]
    public float physicalTrackLength = 2000f;

    [Tooltip("Baseline virtual horse speed in m/s at 15 questions (preserves approved 12.0 m/s reference).")]
    [Range(6f, 20f)]
    public float baselineBaseSpeed = 12.0f;

    [Header("Continuous Scaling Exponents & Safe Bounds")]
    [Tooltip("Exponent for virtual distance scaling: D(Q) = baselineDist * (Q / Q0)^distanceExponent.")]
    [Range(0.10f, 0.70f)]
    public float distanceExponent = 0.35f;
    public float minVirtualDistance = 1400f;
    public float maxVirtualDistance = 2600f;

    [Tooltip("Inverse exponent for speed scaling: M_speed(Q) = (Q / Q0)^(-speedExponent).")]
    [Range(0.05f, 0.45f)]
    public float speedExponent = 0.22f;
    public float minSpeedMultiplier = 0.78f;
    public float maxSpeedMultiplier = 1.24f;

    [Tooltip("Inverse exponent for question progression scaling: M_prog(Q) = (Q0 / Q)^progressionExponent.")]
    [Range(0.20f, 0.85f)]
    public float progressionExponent = 0.55f;
    public float minProgressionMultiplier = 0.60f;
    public float maxProgressionMultiplier = 1.65f;

    [Header("Question Answer Impact (Preserves Competitive Advantage)")]
    [Tooltip("Baseline correct-answer speed boost delta (+0.32 -> 1.32x at 15Q).")]
    public float baselineBoostDelta = 0.32f;
    [Tooltip("Baseline boost duration in seconds.")]
    public float baselineBoostDuration = 3.0f;
    [Tooltip("Baseline incorrect-answer speed slow delta (-0.32 -> 0.68x at 15Q).")]
    public float baselineSlowDelta = 0.32f;
    [Tooltip("Baseline slowdown duration in seconds.")]
    public float baselineSlowDuration = 2.9f;
    [Tooltip("Baseline smooth forward momentum surge per correct answer at 15Q (virtual meters, blended smoothly over ~1.2s).")]
    public float baselineCorrectProgressBonus = 8.0f;
    [Tooltip("Hard safety cap: maximum fraction of total virtual distance one question's direct surge can grant.")]
    [Range(0.01f, 0.08f)]
    public float maxProgressPerQuestion01 = 0.045f;

    /// <summary>
    /// Deterministically calculates a complete, locked race balancing profile for the given question count.
    /// Call once at race reset / before Countdown — never mid-race.
    /// </summary>
    public ResolvedRaceBalance CalculateForQuestionCount(int rawQuestionCount)
    {
        int q = Mathf.Clamp(rawQuestionCount, 1, 100);
        float q0 = Mathf.Max(1, baselineQuestionCount);
        float ratio = q / q0;

        // 1. Virtual Race Distance (smooth power curve, clamped [550m..1050m])
        float rawDist = baselineVirtualDistance * Mathf.Pow(ratio, distanceExponent);
        float virtualDist = Mathf.Clamp(rawDist, minVirtualDistance, maxVirtualDistance);
        float distMult = virtualDist / Mathf.Max(1f, baselineVirtualDistance);

        // 2. Base Horse Speed (smooth inverse power curve, clamped [0.78x..1.24x])
        float speedMult = Mathf.Clamp(Mathf.Pow(ratio, -speedExponent), minSpeedMultiplier, maxSpeedMultiplier);
        float effBaseSpeed = baselineBaseSpeed * speedMult;

        // 3. Question Progression Multiplier (smooth inverse power curve, clamped [0.60x..1.65x])
        float progMult = Mathf.Clamp(Mathf.Pow(q0 / q, progressionExponent), minProgressionMultiplier, maxProgressionMultiplier);

        // 4. Answer Boost & Penalty Scaling (gradual & bounded so answers always feel impactful & fair)
        float boostScale = Mathf.Clamp(Mathf.Lerp(1.0f, progMult, 0.45f), 0.78f, 1.32f);
        float slowScale  = Mathf.Clamp(Mathf.Lerp(1.0f, progMult, 0.45f), 0.78f, 1.25f);
        float durScale   = Mathf.Clamp(Mathf.Lerp(1.0f, progMult, 0.25f), 0.85f, 1.20f);

        float effBoostMult = Mathf.Clamp(1.0f + baselineBoostDelta * boostScale, 1.18f, 1.48f);
        float effBoostDur  = Mathf.Clamp(baselineBoostDuration * durScale, 2.2f, 4.0f);
        float effSlowMult  = Mathf.Clamp(1.0f - baselineSlowDelta * slowScale, 0.56f, 0.78f);
        float effSlowDur   = Mathf.Clamp(baselineSlowDuration * durScale, 2.2f, 3.6f);

        // 5. Direct smooth progress surge per correct answer (strictly capped by maxProgressPerQuestion01)
        float uncappedBonus = baselineCorrectProgressBonus * progMult;
        float maxAllowedBonus = virtualDist * maxProgressPerQuestion01;
        float effBonusMeters = Mathf.Min(uncappedBonus, maxAllowedBonus);

        // 6. Analytical target duration estimates (passive vs active ~75% accuracy competitive winner)
        float passiveDur = virtualDist / Mathf.Max(0.5f, effBaseSpeed);
        float estWinnerExtraMeters = q * 0.75f * (effBonusMeters + effBaseSpeed * (effBoostMult - 1.0f) * effBoostDur * 0.65f);
        float compDur = Mathf.Max(10f, (virtualDist - Mathf.Min(virtualDist * 0.42f, estWinnerExtraMeters)) / Mathf.Max(0.5f, effBaseSpeed));

        return new ResolvedRaceBalance
        {
            questionCount = q,
            virtualRaceDistance = virtualDist,
            physicalTrackLength = physicalTrackLength,
            distanceMultiplier = distMult,
            baseSpeedMultiplier = speedMult,
            effectiveBaseSpeed = effBaseSpeed,
            questionProgressionMultiplier = progMult,
            effectiveBoostMultiplier = effBoostMult,
            effectiveBoostDuration = effBoostDur,
            effectiveSlowMultiplier = effSlowMult,
            effectiveSlowDuration = effSlowDur,
            correctProgressBonusMeters = effBonusMeters,
            maxProgressPerQuestion01 = maxProgressPerQuestion01,
            targetPassiveDurationSeconds = passiveDur,
            targetCompetitiveDurationSeconds = compDur
        };
    }
}
