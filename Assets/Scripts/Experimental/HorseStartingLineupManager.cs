using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Configurable multi-horse starting lineup prototype manager.
/// Distributes N instances of the approved NewHorse_With_Rider prefab evenly across
/// the Kyrgyz racing track starting line with clean spacing, ground contact, lane identity,
/// and staggered natural Idle animation phases.
///
/// Prototype scope only — no race mechanics, AI, networking, or student logic.
/// </summary>
public class HorseStartingLineupManager : MonoBehaviour
{
    [Header("Prefab & Formation")]
    public GameObject horsePrefab;
    [Range(1, 20)]
    public int horseCount = 10;
    [Tooltip("Center-to-center distance between adjacent lanes (meters). Horse width is ~0.70m.")]
    public float laneSpacing = 1.35f;
    [Tooltip("Exact horizontal center of the dirt track at the starting line (midpoint of Fence_L=-6.20 and Fence_R=+9.00).")]
    public float trackCenterX = 1.40f;
    [Tooltip("Z coordinate of the starting line in front of Start_Gate_Archway.")]
    public float startLineZ = 5.0f;
    [Tooltip("Facing yaw in degrees (0 = +Z along the racing track).")]
    public float headingYaw = 0f;

    [Header("Idle Variety")]
    [Tooltip("Subtle per-horse Idle phase offset so all 10 horses breathe/swish tails naturally instead of in unison.")]
    public bool staggerIdlePhases = true;

    [Header("Runtime Tracking (Read-Only)")]
    public List<HorseLaneIdentity> spawnedLanes = new List<HorseLaneIdentity>();

    void Start()
    {
        // Collect already-placed horses from the scene (if built in Edit Mode)
        if (spawnedLanes.Count == 0)
            RefreshExistingLanes();

        // Ensure all horses start calmly in Idle with staggered organic timing
        for (int i = 0; i < spawnedLanes.Count; i++)
        {
            if (spawnedLanes[i] == null) continue;
            var anim = spawnedLanes[i].GetComponent<ExperimentalHorseAnimator>();
            if (anim != null)
            {
                anim.externalControlMode = true;
                anim.enableForwardMovement = false;
                anim.currentGait = ExperimentalHorseAnimator.GaitState.Idle;
                if (staggerIdlePhases)
                {
                    // Deterministic golden-ratio phase spread for natural idle variety
                    float phaseOffset = ((i * 0.6180339f) % 1f);
                    anim.EvaluatePoseAt(ExperimentalHorseAnimator.GaitState.Idle, phaseOffset);
                }
            }
        }
    }

    public void RefreshExistingLanes()
    {
        spawnedLanes.Clear();
        spawnedLanes.AddRange(GetComponentsInChildren<HorseLaneIdentity>(true));
        spawnedLanes.Sort((a, b) => a.laneIndex.CompareTo(b.laneIndex));
    }

    /// <summary>
    /// Computes the exact world X position for a 0-based lane index centered around trackCenterX.
    /// </summary>
    public float ComputeLaneX(int laneIndex)
    {
        float halfSpan = (horseCount - 1) * laneSpacing * 0.5f;
        return trackCenterX - halfSpan + laneIndex * laneSpacing;
    }

    /// <summary>
    /// Computes total center-to-center width across all lanes.
    /// </summary>
    public float TotalCenterSpan => Mathf.Max(0, horseCount - 1) * laneSpacing;
}
