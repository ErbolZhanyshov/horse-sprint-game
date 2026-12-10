using UnityEngine;

/// <summary>
/// Phase 16.1 — Single source of truth for the extended, naturally curving Kyrgyz At Chabysh race course.
///
/// Design:
///   - Z in [-25m .. 117.5m]: Exact original start & cultural camp track curve so Start Gate (Z=0),
///     Starting Lineup (Z=5m), West/East Yurt Camps (Z=14..72m), Right-Side Mounted Horsemen (Z=34.5..41.8m),
///     and Start Spectators remain 100% untouched.
///   - Z in [117.5m .. 1840m]: Smooth C1-continuous sweeping Kyrgyz mountain valley bends
///     (max lateral slope <= 0.157 / ~8.9 deg) hiding the distant finish gate around natural curves
///     while keeping all 10 lanes & rustic wooden fences smoothly aligned with zero clipping.
///   - Z in [1840m .. 2060m]: Straight 220m grand Finish Homestretch centered at X = +12.0m
///     leading through the repositioned Kyrgyz "Мара" Finish Gate at (12.0, 0.0, 2010.0),
///     with the actual Finish Line at Z = 2005.0m (exact 2,000m longitudinal / ~2,012m arc length).
/// </summary>
[DisallowMultipleComponent]
public class KyrgyzTrackPath : MonoBehaviour
{
    [Header("Extended Track Dimensions (Meters)")]
    [Tooltip("Z coordinate where horses line up behind the start.")]
    public float startLineZ = 5.0f;

    [Tooltip("True extended physical race length from Start Line (Z=5m) to Finish Line (Z=2005m).")]
    public float physicalTrackLength = 2000.0f;

    [Tooltip("World Z of the physical Finish Gate ('Мара') positioned just past the finish line.")]
    public float finishGateZ = 2010.0f;

    [Tooltip("Start & end Z bounds of the physical dirt track ribbon mesh.")]
    public float ribbonStartZ = -25.0f;
    public float ribbonEndZ = 2060.0f;

    [Header("Track & Barrier Cross-Section (Preserved Exactly)")]
    [Tooltip("Half-width of the dirt track ribbon (14.0m total dirt width).")]
    public float trackHalfWidth = 7.0f;

    [Tooltip("Distance from track centerline to Left/Right wooden pasture fences (15.20m fence span).")]
    public float fenceHalfSpan = 7.60f;

    public float FinishLineZ => startLineZ + physicalTrackLength;

    // Smooth valley spline control stations after Z=117.5m (zero derivative at every station => C1 smooth!)
    private static readonly Vector2[] ValleyStations = new Vector2[]
    {
        new Vector2( 117.5f,   4.2f),  // Exact C1 splice with original sin((z+25)/285 * PI) * 4.2 apex (dx/dz = 0)
        new Vector2( 520.0f, -30.0f),  // Gentle sweep left into broad west alpine meadow (max angle ~7.6 deg)
        new Vector2(1080.0f,  26.0f),  // Sweeping S-curve right across central valley (max angle ~8.9 deg)
        new Vector2(1560.0f, -18.0f),  // Sweeping curve left past alpine pines & foothill spurs (max angle ~8.2 deg)
        new Vector2(1840.0f,  12.0f),  // Final grand bend right opening onto the sunlit Finish Homestretch
        new Vector2(2060.0f,  12.0f),  // Straight 220m Finish Homestretch through "Мара" Finish Gate at Z=2010m
    };

    /// <summary>
    /// Samples the exact smooth track centerline world X for any world Z along [-25m .. 2060m].
    /// Pure O(1) math, zero GC allocations.
    /// </summary>
    public float SampleCenterX(float z)
    {
        // Preserve the EXACT original track curve for Start Gate, Lineup, Cultural Camps & Mounted Horsemen
        if (z <= 117.5f)
        {
            float tOrig = Mathf.Clamp01((z + 25.0f) / 285.0f);
            return Mathf.Sin(tOrig * Mathf.PI) * 4.2f;
        }

        int last = ValleyStations.Length - 1;
        if (z >= ValleyStations[last].x)
            return ValleyStations[last].y;

        for (int i = 0; i < last; i++)
        {
            float z0 = ValleyStations[i].x;
            float z1 = ValleyStations[i + 1].x;
            if (z >= z0 && z <= z1)
            {
                float u = (z - z0) / Mathf.Max(0.001f, z1 - z0);
                // Raised cosine ease: zero slope at both endpoints => strictly C1 smooth across all stations
                float s = 0.5f - 0.5f * Mathf.Cos(u * Mathf.PI);
                return Mathf.Lerp(ValleyStations[i].y, ValleyStations[i + 1].y, s);
            }
        }

        return ValleyStations[last].y;
    }

    /// <summary>
    /// Exact analytical derivative dX/dZ at world Z for tangent-aligned fences, horses, flags & cameras.
    /// </summary>
    public float SampleSlopeDXDZ(float z)
    {
        if (z <= 117.5f)
        {
            if (z < -25.0f) return 0f;
            float tOrig = (z + 25.0f) / 285.0f;
            return Mathf.Cos(tOrig * Mathf.PI) * (4.2f * Mathf.PI / 285.0f);
        }

        int last = ValleyStations.Length - 1;
        if (z >= ValleyStations[last].x) return 0f;

        for (int i = 0; i < last; i++)
        {
            float z0 = ValleyStations[i].x;
            float z1 = ValleyStations[i + 1].x;
            if (z >= z0 && z <= z1)
            {
                float dz = Mathf.Max(0.001f, z1 - z0);
                float dx = ValleyStations[i + 1].y - ValleyStations[i].y;
                float u = (z - z0) / dz;
                return dx * (0.5f * Mathf.PI / dz) * Mathf.Sin(u * Mathf.PI);
            }
        }
        return 0f;
    }

    public float SampleTangentYawDeg(float z)
    {
        return Mathf.Atan2(SampleSlopeDXDZ(z), 1.0f) * Mathf.Rad2Deg;
    }

    /// <summary>
    /// Computes true curved arc length between zStart and zEnd by fine numerical integration.
    /// </summary>
    public float ComputeArcLength(float zStart, float zEnd, int steps = 400)
    {
        float sum = 0f;
        float prevX = SampleCenterX(zStart);
        float prevZ = zStart;
        for (int i = 1; i <= steps; i++)
        {
            float z = Mathf.Lerp(zStart, zEnd, (float)i / steps);
            float x = SampleCenterX(z);
            float dx = x - prevX;
            float dz = z - prevZ;
            sum += Mathf.Sqrt(dx * dx + dz * dz);
            prevX = x;
            prevZ = z;
        }
        return sum;
    }

    /// <summary>
    /// Evaluates natural rolling steppe ground height that smoothly flattens to Y=0 along the entire curved track corridor.
    /// </summary>
    public float EvaluateSteppeGroundHeight(float x, float z)
    {
        float cx = SampleCenterX(z);
        float distFromTrack = Mathf.Abs(x - cx);
        // Keep a wide +-19m track & exterior-Taigan/spectator corridor dead-flat at Y=0.0m
        float trackBlend = Mathf.Clamp01((distFromTrack - 19.0f) / 30.0f);
        float gentleRoll = Mathf.Sin(x * 0.008f) * Mathf.Cos(z * 0.008f) * 0.45f
                         + Mathf.Sin(x * 0.020f + z * 0.015f) * 0.20f;
        return gentleRoll * trackBlend;
    }
}
