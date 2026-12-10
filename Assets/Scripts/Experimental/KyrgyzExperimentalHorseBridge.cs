using UnityEngine;
using KyrgyzHorseRace;

/// <summary>
/// Lightweight adapter connecting the existing main-race KyrgyzHorseMovementController
/// (keys 1/2/3/R, KyrgyzRacingTestUI buttons, track bounds & speed) to our approved
/// ExperimentalHorseAnimator + ExperimentalHorseReins without modifying any legacy scripts.
/// </summary>
[DefaultExecutionOrder(-10)]
[RequireComponent(typeof(ExperimentalHorseAnimator))]
public class KyrgyzExperimentalHorseBridge : MonoBehaviour
{
    public KyrgyzHorseMovementController movementController;
    public ExperimentalHorseAnimator proceduralAnimator;

    [Header("Stride Frequency Matched to Race Track Speed")]
    public float baseWalkFreq = 0.95f;
    public float baseGallopFreq = 2.05f;

    void Awake()
    {
        if (movementController == null)
            movementController = GetComponent<KyrgyzHorseMovementController>();
        if (proceduralAnimator == null)
            proceduralAnimator = GetComponent<ExperimentalHorseAnimator>();

        if (proceduralAnimator != null)
        {
            proceduralAnimator.externalControlMode = true;
            proceduralAnimator.enableForwardMovement = false;
            proceduralAnimator.currentGait = ExperimentalHorseAnimator.GaitState.Idle;
            proceduralAnimator.walkFrequency = baseWalkFreq;
            proceduralAnimator.gallopFrequency = baseGallopFreq;
        }
    }

    void Update()
    {
        if (movementController == null || proceduralAnimator == null) return;

        // Map main race movement state directly to our procedural horse gait
        switch (movementController.currentState)
        {
            case HorseMovementState.Idle:
                proceduralAnimator.currentGait = ExperimentalHorseAnimator.GaitState.Idle;
                break;
            case HorseMovementState.Walk:
                proceduralAnimator.currentGait = ExperimentalHorseAnimator.GaitState.Walk;
                break;
            case HorseMovementState.Gallop:
                proceduralAnimator.currentGait = ExperimentalHorseAnimator.GaitState.Gallop;
                break;
        }

        // Smoothly scale gallop cadence slightly during acceleration so hooves feel grounded
        if (movementController.currentState == HorseMovementState.Gallop && movementController.gallopSpeed > 0.1f)
        {
            float ratio = Mathf.Clamp(movementController.currentSpeed / movementController.gallopSpeed, 0.55f, 1.15f);
            proceduralAnimator.gallopFrequency = baseGallopFreq * Mathf.Lerp(0.75f, 1.0f, ratio);
        }
        else
        {
            proceduralAnimator.gallopFrequency = baseGallopFreq;
        }
    }
}
