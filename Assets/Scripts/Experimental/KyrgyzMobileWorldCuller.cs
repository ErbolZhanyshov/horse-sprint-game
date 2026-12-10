using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Final Polish — Single zero-GC mobile world distance culler for the 2,000m Kyrgyz At Chabysh valley.
///
/// Preserves 100% visual fidelity near the camera while eliminating wasted CPU/GPU culling & particle work
/// for off-horizon regions during the 2 km race:
///   1. Start-area GrassAndVegetation (10,186 tufts, Z <= 374m): deactivated cleanly when camera Z > 435m,
///      instantly reactivated when camera Z <= 415m (e.g. on Reset).
///   2. Start-area 4 Kazan Fire/Smoke ParticleSystems: paused when camera Z > 290m, resumed when Z <= 270m.
///   3. Start-area KyrgyzMountedSpectatorManager: paused when camera Z > 250m, resumed when Z <= 230m.
///   4. Mid-course 62 wind-animated trackside flags (Z = 265..1965m): distance-gated within +-360m of camera Z.
///   5. Checks every 0.35s (never every frame!) with ZERO heap allocations.
/// </summary>
[DisallowMultipleComponent]
public class KyrgyzMobileWorldCuller : MonoBehaviour
{
    [Header("Tracked Start-Area Systems (Auto-Wired)")]
    public GameObject startGrassAndVegetationRoot;
    public List<GameObject> grassZBands = new List<GameObject>();
    public List<Vector2> grassZBandRanges = new List<Vector2>();
    public KyrgyzMountedSpectatorManager startMountedSpectators;
    public List<ParticleSystem> startKazanParticles = new List<ParticleSystem>();

    [Header("Tracked Mid-Track Wind Flags (Auto-Wired)")]
    public List<GameObject> midTrackFlags = new List<GameObject>();

    [Header("Mobile Culling Thresholds (Hysteresis Prevents Pop-In)")]
    public float startGrassHideZ = 435f;
    public float startGrassShowZ = 415f;
    public float grassBandBehindWindow = 45f;
    public float grassBandAheadWindow = 135f;
    public float startKazanHideZ = 290f;
    public float startKazanShowZ = 270f;
    public float startMountedHideZ = 250f;
    public float startMountedShowZ = 230f;
    public float midFlagVisibleHalfWindowZ = 360f;
    public float cullCheckIntervalSeconds = 0.35f;

    [Header("Runtime Mobile Culling Telemetry (Read-Only)")]
    [SerializeField] private bool startGrassActive = true;
    [SerializeField] private bool startKazansActive = true;
    [SerializeField] private bool startMountedActive = true;
    [SerializeField] private int visibleMidFlags;
    [SerializeField] private int culledMidFlags;

    public bool StartGrassActive => startGrassActive;
    public bool StartKazansActive => startKazansActive;
    public bool StartMountedActive => startMountedActive;
    public int VisibleMidFlags => visibleMidFlags;
    public int CulledMidFlags => culledMidFlags;

    private float[] _midFlagZs;
    private float _nextCheckTime;

    void Awake()
    {
        CacheFlagZs();
    }

    void OnEnable()
    {
        CacheFlagZs();
        _nextCheckTime = 0f;
        RefreshAllCulling(force: true);
    }

    void OnDisable()
    {
        // Always restore roots cleanly on disable/scene unload
        if (startGrassAndVegetationRoot != null) startGrassAndVegetationRoot.SetActive(true);
        for (int i = 0; i < grassZBands.Count; i++)
            if (grassZBands[i] != null) grassZBands[i].SetActive(true);
        if (startMountedSpectators != null) startMountedSpectators.enabled = true;
    }

    public void CacheFlagZs()
    {
        int n = midTrackFlags != null ? midTrackFlags.Count : 0;
        if (_midFlagZs == null || _midFlagZs.Length != n)
            _midFlagZs = new float[n];
        for (int i = 0; i < n; i++)
            _midFlagZs[i] = midTrackFlags[i] != null ? midTrackFlags[i].transform.position.z : 0f;
    }

    void Update()
    {
        if (Time.time < _nextCheckTime) return;
        _nextCheckTime = Time.time + cullCheckIntervalSeconds;
        RefreshAllCulling(force: false);
    }

    public void RefreshAllCulling(bool force)
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        float camZ = cam.transform.position.z;

        // 1. Start-area 10,186 grass/wildflower tufts (Z <= 374m) — root + spatial Z-bands!
        if (startGrassAndVegetationRoot != null)
        {
            bool wantGrass = startGrassActive ? (camZ <= startGrassHideZ) : (camZ <= startGrassShowZ);
            if (force || wantGrass != startGrassActive)
            {
                startGrassActive = wantGrass;
                if (startGrassAndVegetationRoot.activeSelf != wantGrass)
                    startGrassAndVegetationRoot.SetActive(wantGrass);
            }

            if (wantGrass && grassZBands.Count > 0 && grassZBands.Count == grassZBandRanges.Count)
            {
                float minVisZ = camZ - grassBandBehindWindow;
                float maxVisZ = camZ + grassBandAheadWindow;
                for (int b = 0; b < grassZBands.Count; b++)
                {
                    var band = grassZBands[b];
                    if (band == null) continue;
                    Vector2 r = grassZBandRanges[b];
                    bool wantBand = (r.y >= minVisZ && r.x <= maxVisZ);
                    if (band.activeSelf != wantBand) band.SetActive(wantBand);
                }
            }
        }

        // 2. Start-area 4 Kazan Fire & Volumetric Smoke systems
        bool wantKazans = startKazansActive ? (camZ <= startKazanHideZ) : (camZ <= startKazanShowZ);
        if (force || wantKazans != startKazansActive)
        {
            startKazansActive = wantKazans;
            for (int i = 0; i < startKazanParticles.Count; i++)
            {
                var ps = startKazanParticles[i];
                if (ps == null) continue;
                if (wantKazans) { if (!ps.isPlaying) ps.Play(true); }
                else { if (ps.isPlaying) ps.Pause(true); }
            }
        }

        // 3. Start-area 3 Mounted Horsemen Spectators
        if (startMountedSpectators != null)
        {
            bool wantMounted = startMountedActive ? (camZ <= startMountedHideZ) : (camZ <= startMountedShowZ);
            if (force || wantMounted != startMountedActive)
            {
                startMountedActive = wantMounted;
                startMountedSpectators.enabled = wantMounted;
            }
        }

        // 4. Mid-track wind-animated flags (only active within +-360m of camera Z)
        int vis = 0, culled = 0;
        if (midTrackFlags != null && _midFlagZs != null)
        {
            int n = Mathf.Min(midTrackFlags.Count, _midFlagZs.Length);
            for (int i = 0; i < n; i++)
            {
                var go = midTrackFlags[i];
                if (go == null) continue;
                bool want = Mathf.Abs(_midFlagZs[i] - camZ) <= midFlagVisibleHalfWindowZ;
                if (go.activeSelf != want) go.SetActive(want);
                if (want) vis++; else culled++;
            }
        }
        visibleMidFlags = vis;
        culledMidFlags = culled;
    }
}
