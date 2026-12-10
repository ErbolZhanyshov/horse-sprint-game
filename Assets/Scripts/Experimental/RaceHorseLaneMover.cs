using System;
using UnityEngine;

/// <summary>
/// Controls a single horse's lane-locked forward race movement, individual speed/boost/penalty state,
/// individual finish detection, and sync with the approved ExperimentalHorseAnimator.
/// Does NOT modify the horse prefab or underlying gait animations.
/// </summary>
[DisallowMultipleComponent]
public class RaceHorseLaneMover : MonoBehaviour
{
    [Header("References (Auto-linked)")]
    public HorseLaneIdentity laneIdentity;
    public ExperimentalHorseAnimator horseAnimator;
    public ExperimentalHorseReins horseReins;

    [Header("Individual Speed Parameters")]
    [Tooltip("Individual base forward speed in m/s (initialized from TenHorseRaceManager.raceSpeed).")]
    public float baseSpeed = 12.0f;
    [Tooltip("Forward acceleration in m/s^2 when speeding up.")]
    public float acceleration = 10.0f;
    [Tooltip("Forward deceleration in m/s^2 when slowing down.")]
    public float deceleration = 12.0f;
    [Tooltip("How fast currentSpeedMultiplier smoothly blends toward targetSpeedMultiplier (per second).")]
    public float multiplierBlendSpeed = 2.4f;

    [Header("Cadence Tuning")]
    [Tooltip("Gallop stride cycles/sec at base race speed (12 m/s).")]
    public float gallopFrequencyAtRaceSpeed = 2.0f;

    [Header("Runtime Individual State (Read-Only)")]
    public float distanceTraveled = 0f;
    public float currentSpeed = 0f;
    public float currentSpeedMultiplier = 1.0f;
    public float targetSpeedMultiplier = 1.0f;
    public HorseSpeedState speedState = HorseSpeedState.Normal;
    public float stateTimeRemaining = 0f;
    public float laneOffsetFromCenter = 0f;
    public float pendingBonusDistance = 0f;

    [Header("Individual Finish State (Read-Only)")]
    public bool hasFinished = false;
    public float finishTime = 0f;
    public int finishRank = 0;

    private Vector3 _startPos;
    private Quaternion _startRot;
    private float _idleStaggerPhase;
    private bool _initialized;

    public Vector3 StartPosition => _startPos;
    public int HorseNumber => laneIdentity != null ? laneIdentity.laneIndex + 1 : 0;
    public string LaneLabel => laneIdentity != null && !string.IsNullOrEmpty(laneIdentity.laneLabel)
        ? laneIdentity.laneLabel
        : $"Lane {HorseNumber:00}";

    public float GetProgress01(float finishDistance)
    {
        if (finishDistance <= 0.01f) return 0f;
        return Mathf.Clamp01(distanceTraveled / finishDistance);
    }

    public void InitializeLane(float startTrackCenterX, int indexForVariety, float initialBaseSpeed = 12.0f)
    {
        if (laneIdentity == null) laneIdentity = GetComponent<HorseLaneIdentity>();
        if (horseAnimator == null) horseAnimator = GetComponent<ExperimentalHorseAnimator>();
        if (horseReins == null) horseReins = GetComponentInChildren<ExperimentalHorseReins>(true);

        _startPos = laneIdentity != null ? laneIdentity.startLinePosition : transform.position;
        _startRot = Quaternion.Euler(0f, 0f, 0f);
        laneOffsetFromCenter = _startPos.x - startTrackCenterX;
        _idleStaggerPhase = ((indexForVariety * 0.6180339f) % 1f);
        baseSpeed = initialBaseSpeed;

        if (horseAnimator != null)
        {
            horseAnimator.externalControlMode = true;
            horseAnimator.enableForwardMovement = false;
            horseAnimator.currentGait = ExperimentalHorseAnimator.GaitState.Idle;
        }

        _initialized = true;
        ResetToStart();
    }

    /// <summary>
    /// Applies an individual temporary speed modifier (boost or penalty) to ONLY this horse,
    /// plus an optional smooth momentum surge distance (never teleports!).
    /// </summary>
    public void ApplySpeedModifier(HorseSpeedState newState, float multiplier, float duration, float smoothBonusMeters = 0f)
    {
        if (hasFinished) return;

        speedState = newState;
        targetSpeedMultiplier = Mathf.Max(0.25f, multiplier); // never stops horse completely on penalty
        stateTimeRemaining = Mathf.Max(0.1f, duration);
        if (smoothBonusMeters > 0.01f)
            pendingBonusDistance += smoothBonusMeters;
    }

    public void ClearSpeedModifier()
    {
        speedState = HorseSpeedState.Normal;
        targetSpeedMultiplier = 1.0f;
        stateTimeRemaining = 0f;
    }

    /// <summary>
    /// Advances this individual horse for one frame in virtual extended race meters,
    /// mapped cleanly onto the physical curved track length so lanes, gates, cameras,
    /// Taigans, eagles, and spectators stay 100% aligned.
    /// </summary>
    public bool StepRace(
        float dt,
        float finishDistance,
        float raceTimer,
        bool isRacing,
        bool isPaused,
        bool followTrackCurve,
        Func<float, float> sampleTrackCenterX,
        float physicalTrackLength = 225.0f)
    {
        if (!_initialized) return false;

        // Pause freezes position, animation frame, and boost/penalty timers cleanly
        if (isPaused)
        {
            if (horseAnimator != null && horseAnimator.enabled)
                horseAnimator.enabled = false;
            return false;
        }

        if (horseAnimator != null && !horseAnimator.enabled)
            horseAnimator.enabled = true;

        // Already finished: stay completely stationary in Idle while other horses keep racing
        if (hasFinished)
        {
            currentSpeed = 0f;
            if (horseAnimator != null)
                horseAnimator.currentGait = ExperimentalHorseAnimator.GaitState.Idle;
            return false;
        }

        if (isRacing)
        {
            // 1. Update individual boost/slow timer (smoothly return to Normal on expiry)
            if (speedState != HorseSpeedState.Normal)
            {
                stateTimeRemaining -= dt;
                if (stateTimeRemaining <= 0f)
                {
                    stateTimeRemaining = 0f;
                    speedState = HorseSpeedState.Normal;
                    targetSpeedMultiplier = 1.0f;
                }
            }

            // 2. Smooth multiplier & speed interpolation (no abrupt velocity jumps)
            currentSpeedMultiplier = Mathf.MoveTowards(
                currentSpeedMultiplier,
                targetSpeedMultiplier,
                multiplierBlendSpeed * dt);

            float desiredSpeed = Mathf.Max(0.5f, baseSpeed * currentSpeedMultiplier);
            float rate = desiredSpeed >= currentSpeed ? acceleration : deceleration;
            currentSpeed = Mathf.MoveTowards(currentSpeed, desiredSpeed, rate * dt);

            // 3. Advance virtual distance along lane + smoothly bleed any question momentum bonus (zero teleporting)
            float bonusStep = 0f;
            if (pendingBonusDistance > 0.001f)
            {
                float drainRate = Mathf.Max(baseSpeed * 0.85f, pendingBonusDistance * 1.4f);
                bonusStep = Mathf.Min(pendingBonusDistance, drainRate * dt);
                pendingBonusDistance -= bonusStep;
            }

            distanceTraveled += currentSpeed * dt + bonusStep;
            bool justFinished = false;
            if (distanceTraveled >= finishDistance)
            {
                distanceTraveled = finishDistance;
                pendingBonusDistance = 0f;
                justFinished = true;
            }

            // 4. Map normalized race progress [0..1] cleanly onto the physical curved track (Start Z=5m -> Finish Z=230m)
            float progress01 = finishDistance > 0.01f ? Mathf.Clamp01(distanceTraveled / finishDistance) : 0f;
            float effPhysicalLen = physicalTrackLength > 1.0f ? physicalTrackLength : finishDistance;
            float newZ = _startPos.z + progress01 * effPhysicalLen;
            float newX = _startPos.x;
            float yawDeg = 0f;

            if (followTrackCurve && sampleTrackCenterX != null)
            {
                float cNow = sampleTrackCenterX(newZ);
                float cAhead = sampleTrackCenterX(newZ + 1.5f);
                newX = cNow + laneOffsetFromCenter;
                yawDeg = Mathf.Atan2(cAhead - cNow, 1.5f) * Mathf.Rad2Deg;
            }

            transform.position = new Vector3(newX, _startPos.y, newZ);
            transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

            // 5. Handle individual finish on exact crossing frame
            if (justFinished)
            {
                hasFinished = true;
                finishTime = raceTimer;
                ClearSpeedModifier();
                currentSpeedMultiplier = 1.0f;
                StopAtFinish();
                return true;
            }

            // 6. Keep horse in natural energetic Gallop with biomechanically safe cadence scaling across all question counts
            if (horseAnimator != null)
            {
                horseAnimator.currentGait = ExperimentalHorseAnimator.GaitState.Gallop;
                float normSpeed = currentSpeed / 12.0f;
                float cadenceScale = Mathf.Lerp(0.76f, 1.12f, Mathf.InverseLerp(0.55f, 1.45f, normSpeed));
                horseAnimator.gallopFrequency = gallopFrequencyAtRaceSpeed * Mathf.Clamp(cadenceScale, 0.74f, 1.16f);
            }

            return false;
        }
        else
        {
            // Ready or Finished — stationary in Idle
            currentSpeed = 0f;
            if (horseAnimator != null)
                horseAnimator.currentGait = ExperimentalHorseAnimator.GaitState.Idle;
            return false;
        }
    }

    public void StopAtFinish()
    {
        currentSpeed = 0f;
        if (horseAnimator != null)
        {
            horseAnimator.enabled = true;
            horseAnimator.currentGait = ExperimentalHorseAnimator.GaitState.Idle;
        }
    }

    public void ResetToStart()
    {
        distanceTraveled = 0f;
        pendingBonusDistance = 0f;
        currentSpeed = 0f;
        currentSpeedMultiplier = 1.0f;
        targetSpeedMultiplier = 1.0f;
        speedState = HorseSpeedState.Normal;
        stateTimeRemaining = 0f;
        hasFinished = false;
        finishTime = 0f;
        finishRank = 0;

        transform.position = _startPos;
        transform.rotation = _startRot;

        if (horseAnimator != null)
        {
            horseAnimator.enabled = true;
            horseAnimator.externalControlMode = true;
            horseAnimator.enableForwardMovement = false;
            horseAnimator.gallopFrequency = gallopFrequencyAtRaceSpeed;
            horseAnimator.EvaluatePoseAt(ExperimentalHorseAnimator.GaitState.Idle, _idleStaggerPhase);
        }
        if (horseReins != null)
            horseReins.UpdateReinsNow();
    }
}
