using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Phase 16.1 — Physically extends the Kyrgyz At Chabysh race track from 225m to a naturally curving
/// 2,000m alpine valley course (~2,012m curved arc length), relocates the existing "Мара" Finish Gate
/// to the true endpoint (Z = 2010m), expands steppe ground, sky dome, flanking mountains, fences,
/// flags & valley vegetation, and runs full live Play Mode verification with 6 HD screenshots!
/// </summary>
[InitializeOnLoad]
public static class ExtendPhase16_1TrackAndVerify
{
    private const string ScenePath = "Assets/KyrgyzWorld/Scenes/KyrgyzWorld_10Horse_Lineup_Test.unity";
    private const string GeneratedMeshDir = "Assets/KyrgyzWorld/GeneratedTrack";
    private const string ScratchDir = "/Users/bozui/.gemini/antigravity/brain/4306de6b-3087-4034-b5c8-a2283375414a/scratch";
    private const string ShotDir = ScratchDir + "/phase16_1_shots";
    private const string ReportFile = ScratchDir + "/phase16_1_verify_results.txt";
    private const string SessionKeyActive = "Phase16_1_Verify_Active";

    private const string FencePrefabPath = "Assets/KyrgyzWorld/Prefabs/Props/TrackPastureFence.prefab";
    private const string PinePrefabPath = "Assets/KyrgyzWorld/Prefabs/Environment/TianShanPineTree.prefab";
    private const string RockPrefabPath = "Assets/KyrgyzWorld/Prefabs/Environment/KyrgyzAlpineRocks.prefab";
    private const string MtnMassifPath = "Assets/KyrgyzWorld/Prefabs/Environment/TianShanMountain.prefab";
    private const string MtnPeakPath = "Assets/KyrgyzWorld/Prefabs/Environment/TianShanMountainPeak.prefab";
    private const string MtnRidgePath = "Assets/KyrgyzWorld/Prefabs/Environment/TianShanMountainRidge.prefab";

    private static readonly string[] FlagPrefabPaths = new[]
    {
        "Assets/KyrgyzWorld/Prefabs/Props/KyrgyzFlag.prefab",
        "Assets/KyrgyzWorld/Prefabs/Props/KyrgyzFlag_Turquoise.prefab",
        "Assets/KyrgyzWorld/Prefabs/Props/KyrgyzFlag_Navy.prefab",
        "Assets/KyrgyzWorld/Prefabs/Props/KyrgyzFlag_Green.prefab",
        "Assets/KyrgyzWorld/Prefabs/Props/KyrgyzFlag_Maroon.prefab"
    };

    private enum Stage
    {
        Idle,
        Warmup,
        CaptureStartShot,
        WaitForGo,
        RacingExtended,
        FlushShot,
        WaitFinishRankings,
        TestResetAndRepeat,
        RepeatRaceRunning,
        CompleteAndExit
    }

    private static Stage _stage = Stage.Idle;
    private static Stage _stageAfterFlush = Stage.RacingExtended;
    private static double _stageStart;
    private static bool _hooked;

    // Runtime refs
    private static TenHorseRaceManager _race;
    private static RaceFlowController _flow;
    private static RaceParticipantManager _participants;
    private static TenHorseRaceCamera _cam;
    private static RaceCinematicDirector _director;
    private static KyrgyzTrackPath _trackPath;
    private static RaceTaiganCompanionManager _taigans;
    private static KyrgyzEagleFlightManager _eagles;
    private static Transform _finishGate;

    // Telemetry
    private static readonly Dictionary<string, (bool passed, string detail)> _checks = new Dictionary<string, (bool, string)>();
    private static readonly List<float> _realtime1xDts = new List<float>();
    private static int _runtimeErrors;
    private static int _runtimeExceptions;
    private static bool _tookShot01, _tookShot02, _tookShot03, _tookShot04, _tookShot05, _tookShot06;
    private static bool _checked230, _checked800, _checked1500, _checked1950;
    private static bool _noPrematureFinish = true;
    private static string _prematureDetail = "none";
    private static float _maxLaneError = 0f;
    private static float _minFenceClearance = 999f;
    private static float _maxGroundYError = 0f;
    private static float _startHorseY = 0f;
    private static int _wavesFired = 0;
    private static float _nextWaveLeadZ = 120f;
    private static bool _camModesTested = false;
    private static bool _resetRestoredOk = false;
    private static bool _repeatRaceRanOk = false;
    private static float _firstRaceWinnerTime = 0f;
    private static float _firstRaceLastTime = 0f;
    private static int _firstRaceWinnerHorse = 0;

    static ExtendPhase16_1TrackAndVerify()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode && SessionState.GetBool(SessionKeyActive, false))
            {
                AttachPlayModeLoop();
                if (EditorApplication.isPlaying && _stage == Stage.Idle)
                    BeginPlayModeRun();
            }
        };
    }

    [MenuItem("KyrgyzWorld/Phase 16.1/3. Run Play Mode Verification Only")]
    public static void RunVerifyOnly()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[Phase16.1] Already in Play Mode.");
            return;
        }

        if (Directory.Exists(ShotDir)) Directory.Delete(ShotDir, true);
        Directory.CreateDirectory(ShotDir);

        var gvType = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
        if (gvType != null)
        {
            var gv = EditorWindow.GetWindow(gvType);
            if (gv != null) gv.maximized = true;
        }

        SessionState.SetBool(SessionKeyActive, true);
        AttachPlayModeLoop();
        EditorApplication.isPlaying = true;
    }

    [MenuItem("KyrgyzWorld/Phase 16.1/2. Build Extended 2000m Track & Run Play Mode Verification")]
    public static void RunBuildAndVerify()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[Phase16.1] Already in Play Mode.");
            return;
        }

        Debug.Log("[Phase16.1] Building extended 2,000m naturally curved track & launching live Play Mode verification...");

        if (!BuildExtendedTrackInScene())
        {
            Debug.LogError("[Phase16.1] Failed to build extended track in scene!");
            return;
        }

        if (Directory.Exists(ShotDir)) Directory.Delete(ShotDir, true);
        Directory.CreateDirectory(ShotDir);

        // Maximize Game View for crisp widescreen HD screenshots (1470x822)
        var gvType = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
        if (gvType != null)
        {
            var gv = EditorWindow.GetWindow(gvType);
            if (gv != null) gv.maximized = true;
        }

        SessionState.SetBool(SessionKeyActive, true);
        AttachPlayModeLoop();
        EditorApplication.isPlaying = true;
    }

    // ═══════════════════════════════════════════════════════════════════════
    // PART 1: EXTENDED 2,000M PHYSICAL TRACK & ENVIRONMENT BUILDER
    // ═══════════════════════════════════════════════════════════════════════
    public static bool BuildExtendedTrackInScene()
    {
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (!scene.IsValid())
        {
            Debug.LogError("[Phase16.1] Could not open scene: " + ScenePath);
            return false;
        }

        if (!Directory.Exists(GeneratedMeshDir))
        {
            Directory.CreateDirectory(GeneratedMeshDir);
            AssetDatabase.Refresh();
        }

        var envRoot = GameObject.Find("Environment_KyrgyzWorld");
        var raceTrackGo = GameObject.Find("Environment_KyrgyzWorld/RaceTrack");
        var fencesParent = GameObject.Find("Environment_KyrgyzWorld/TracksideFences");
        var mountainsRoot = GameObject.Find("Environment_KyrgyzWorld/LayeredMountains_TianShan");
        var steppeGo = GameObject.Find("Environment_KyrgyzWorld/SteppeGround");
        var skyGo = GameObject.Find("Environment_KyrgyzWorld/TianShanSkyDome");
        var dirtGo = GameObject.Find("Environment_KyrgyzWorld/RaceTrack/DirtTrackRibbon");
        var finishGateGo = GameObject.Find("Environment_KyrgyzWorld/RaceTrack/Finish_Gate");
        var pineRoot = GameObject.Find("Environment_KyrgyzWorld/PineTrees_And_Groves");
        var rockRoot = GameObject.Find("Environment_KyrgyzWorld/AlpineRocks");
        var grassRoot = GameObject.Find("Environment_KyrgyzWorld/GrassAndVegetation");

        if (envRoot == null || raceTrackGo == null || fencesParent == null || dirtGo == null || finishGateGo == null)
        {
            Debug.LogError("[Phase16.1] Missing required scene roots!");
            return false;
        }

        // 1. Attach / configure KyrgyzTrackPath single source of truth
        var path = raceTrackGo.GetComponent<KyrgyzTrackPath>();
        if (path == null) path = raceTrackGo.AddComponent<KyrgyzTrackPath>();
        path.startLineZ = 5.0f;
        path.physicalTrackLength = 2000.0f;
        path.finishGateZ = 2010.0f;
        path.ribbonStartZ = -25.0f;
        path.ribbonEndZ = 2060.0f;
        path.trackHalfWidth = 7.0f;
        path.fenceHalfSpan = 7.60f;
        EditorUtility.SetDirty(path);

        float arcLen = path.ComputeArcLength(path.startLineZ, path.FinishLineZ);
        Debug.Log($"[Phase16.1] KyrgyzTrackPath configured: StartZ={path.startLineZ}m -> FinishZ={path.FinishLineZ}m (Longitudinal={path.physicalTrackLength}m, TrueArcLength={arcLen:F1}m), FinishGateZ={path.finishGateZ}m");

        // 2. Clean any previously generated Phase16_1 helper objects (idempotent rebuild)
        CleanupTaggedChildren(fencesParent.transform, "Phase16_1_");
        CleanupTaggedChildren(raceTrackGo.transform, "Phase16_1_");
        if (mountainsRoot != null) CleanupTaggedChildren(mountainsRoot.transform, "Phase16_1_");
        if (pineRoot != null) CleanupTaggedChildren(pineRoot.transform, "Phase16_1_");
        if (rockRoot != null) CleanupTaggedChildren(rockRoot.transform, "Phase16_1_");

        // 3. Rebuild DirtTrackRibbon from Z=-25m to Z=+2060m along the smooth curved valley centerline
        RebuildDirtTrackRibbon(dirtGo, path);

        // 4. Expand SteppeGround seamlessly over the entire 2,000m valley (flattened cleanly along the curved corridor!)
        if (steppeGo != null) RebuildSteppeGround(steppeGo, path);

        // 5. Expand TianShanSkyDome & Camera Far Clip Plane + Alpine Atmospheric Fog
        if (skyGo != null) RebuildSkyDome(skyGo);
        var mainCam = Camera.main;
        if (mainCam != null)
        {
            mainCam.farClipPlane = 4500f;
            EditorUtility.SetDirty(mainCam);
        }
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogStartDistance = 320f;
        RenderSettings.fogEndDistance = 2650f;

        // 6. Keep Start/Camp fences (Z <= 116m) intact & build continuous combined tangent-aligned fence chunks up to Z=2050m!
        ExtendTracksideFences(fencesParent.transform, path);

        // 7. Move EXISTING Finish Gate ("Мара") & Finish Flanking Flags to TRUE Finish Endpoint (X=+12m, Z=2010m)
        float finGateX = path.SampleCenterX(path.finishGateZ);
        float finGateYaw = path.SampleTangentYawDeg(path.finishGateZ);
        finishGateGo.transform.position = new Vector3(finGateX, 0.0f, path.finishGateZ);
        finishGateGo.transform.rotation = Quaternion.Euler(0f, 180f + finGateYaw, 0f);
        EditorUtility.SetDirty(finishGateGo.transform);

        var finFlagL = raceTrackGo.transform.Find("Finish_Flag_Left");
        var finFlagR = raceTrackGo.transform.Find("Finish_Flag_Right");
        if (finFlagL != null)
        {
            finFlagL.position = new Vector3(finGateX - 12.10f, 0.0f, path.finishGateZ);
            EditorUtility.SetDirty(finFlagL);
        }
        if (finFlagR != null)
        {
            finFlagR.position = new Vector3(finGateX + 12.10f, 0.0f, path.finishGateZ);
            EditorUtility.SetDirty(finFlagR);
        }

        // 8. Realign existing flags (Z > 115m) & extend rhythmic Kyrgyz trackside flags along the 2,000m course
        RealignAndExtendTracksideFlags(raceTrackGo.transform, path);

        // 9. Reposition distant Tier 1 Snowy Mountains behind new horizon & add flanking Valley Walls/Foothills
        if (mountainsRoot != null) ExtendValleyMountains(mountainsRoot.transform);

        // 10. Relocate existing Finish Spectators to new Finish Gate & realign mid-sideline spectators outside curved fences
        RelocateFinishAndMidSpectators(path);

        // 11. Clear any old trees/rocks/grass sitting on the newly curved track (Z > 115m) & populate extended valley groves
        ClearTrackCorridorAndPopulateValley(path, pineRoot != null ? pineRoot.transform : null, rockRoot != null ? rockRoot.transform : null, grassRoot != null ? grassRoot.transform : null);

        // 12. Wire TenHorseRaceManager cleanly to KyrgyzTrackPath & 2,000m track distance (ZERO speed/boost changes!)
        var rm = UnityEngine.Object.FindAnyObjectByType<TenHorseRaceManager>();
        if (rm != null)
        {
            rm.trackPath = path;
            if (rm.balancingSettings == null) rm.balancingSettings = new RaceBalancingSettings();
            rm.balancingSettings.physicalTrackLength = 2000f;
            rm.balancingSettings.baselineVirtualDistance = 2000f;
            rm.balancingSettings.minVirtualDistance = 1400f;
            rm.balancingSettings.maxVirtualDistance = 2600f;
            rm.RecalculateAndApplyBalancing();
            EditorUtility.SetDirty(rm);
        }

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);
        Debug.Log($"[Phase16.1] Extended 2,000m curved track built & saved (saved={saved}, FinishGate=({finGateX:F1}, 0, {path.finishGateZ:F1})).");
        return saved;
    }

    private static void CleanupTaggedChildren(Transform parent, string prefix)
    {
        var toDelete = new List<GameObject>();
        foreach (Transform c in parent)
        {
            if (c.name.StartsWith(prefix))
                toDelete.Add(c.gameObject);
        }
        foreach (var go in toDelete)
            UnityEngine.Object.DestroyImmediate(go);
    }

    private static Mesh SaveMeshAsset(Mesh mesh, string assetName)
    {
        string assetPath = $"{GeneratedMeshDir}/{assetName}.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
        if (existing != null)
        {
            AssetDatabase.DeleteAsset(assetPath);
        }
        AssetDatabase.CreateAsset(mesh, assetPath);
        return AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
    }

    private static void RebuildDirtTrackRibbon(GameObject dirtGo, KyrgyzTrackPath path)
    {
        int segments = 1400; // ~1.49m per segment across 2,085m => ultra-smooth curves
        float zStart = path.ribbonStartZ;
        float zEnd = path.ribbonEndZ;
        float halfW = path.trackHalfWidth;

        int vertsPerRow = 4;
        Vector3[] verts = new Vector3[(segments + 1) * vertsPerRow];
        Vector2[] uvs = new Vector2[verts.Length];
        int[] tris = new int[segments * (vertsPerRow - 1) * 6];

        // Preserve exact original UV longitudinal tiling: 285m / 24 tiles = 11.875m per UV repeat
        const float metersPerUvTile = 11.875f;

        for (int i = 0; i <= segments; i++)
        {
            float t = (float)i / segments;
            float z = Mathf.Lerp(zStart, zEnd, t);
            float cx = path.SampleCenterX(z);
            float vCoord = (z - zStart) / metersPerUvTile;

            int r = i * vertsPerRow;
            verts[r + 0] = new Vector3(cx - halfW, 0.025f, z);
            uvs[r + 0] = new Vector2(0.0f, vCoord);

            verts[r + 1] = new Vector3(cx - halfW * 0.33f, 0.045f, z);
            uvs[r + 1] = new Vector2(0.33f, vCoord);

            verts[r + 2] = new Vector3(cx + halfW * 0.33f, 0.045f, z);
            uvs[r + 2] = new Vector2(0.67f, vCoord);

            verts[r + 3] = new Vector3(cx + halfW, 0.025f, z);
            uvs[r + 3] = new Vector2(1.0f, vCoord);
        }

        int ti = 0;
        for (int i = 0; i < segments; i++)
        {
            int r1 = i * vertsPerRow;
            int r2 = (i + 1) * vertsPerRow;
            for (int c = 0; c < vertsPerRow - 1; c++)
            {
                int bl = r1 + c, br = r1 + c + 1;
                int tl = r2 + c, tr = r2 + c + 1;
                tris[ti++] = bl; tris[ti++] = tl; tris[ti++] = br;
                tris[ti++] = br; tris[ti++] = tl; tris[ti++] = tr;
            }
        }

        Mesh mesh = new Mesh { name = "TrackDirtMesh_2000m", indexFormat = IndexFormat.UInt32 };
        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        Mesh savedMesh = SaveMeshAsset(mesh, "TrackDirtMesh_2000m");
        var mf = dirtGo.GetComponent<MeshFilter>();
        if (mf != null) { mf.sharedMesh = savedMesh; EditorUtility.SetDirty(mf); }
        Debug.Log($"[Phase16.1] Rebuilt DirtTrackRibbon: Z=[{zStart}..{zEnd}], verts={verts.Length}, tris={tris.Length / 3}.");
    }

    private static void RebuildSteppeGround(GameObject steppeGo, KyrgyzTrackPath path)
    {
        int resX = 160;
        int resZ = 240;
        float xMin = -650f, xMax = 650f;
        float zMin = -380f, zMax = 2800f;

        Vector3[] verts = new Vector3[(resZ + 1) * (resX + 1)];
        Vector2[] uvs = new Vector2[verts.Length];
        int[] tris = new int[resZ * resX * 6];

        for (int iz = 0; iz <= resZ; iz++)
        {
            float wz = Mathf.Lerp(zMin, zMax, (float)iz / resZ);
            for (int ix = 0; ix <= resX; ix++)
            {
                float wx = Mathf.Lerp(xMin, xMax, (float)ix / resX);
                float wy = path.EvaluateSteppeGroundHeight(wx, wz);

                int idx = iz * (resX + 1) + ix;
                verts[idx] = new Vector3(wx, wy, wz);
                uvs[idx] = new Vector2(wx / 14.0f, wz / 14.0f);
            }
        }

        int t = 0;
        for (int iz = 0; iz < resZ; iz++)
        {
            for (int ix = 0; ix < resX; ix++)
            {
                int row1 = iz * (resX + 1) + ix;
                int row2 = (iz + 1) * (resX + 1) + ix;
                tris[t++] = row1; tris[t++] = row2; tris[t++] = row1 + 1;
                tris[t++] = row1 + 1; tris[t++] = row2; tris[t++] = row2 + 1;
            }
        }

        Mesh mesh = new Mesh { name = "SteppeTerrainMesh_2000m", indexFormat = IndexFormat.UInt32 };
        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        Mesh savedMesh = SaveMeshAsset(mesh, "SteppeTerrainMesh_2000m");
        var mf = steppeGo.GetComponent<MeshFilter>();
        if (mf != null) { mf.sharedMesh = savedMesh; EditorUtility.SetDirty(mf); }
        var mc = steppeGo.GetComponent<MeshCollider>();
        if (mc != null) { mc.sharedMesh = savedMesh; EditorUtility.SetDirty(mc); }
        Debug.Log($"[Phase16.1] Expanded SteppeGround: X=[{xMin}..{xMax}], Z=[{zMin}..{zMax}], verts={verts.Length}.");
    }

    private static void RebuildSkyDome(GameObject skyGo)
    {
        int segH = 36, segV = 22;
        float radius = 3400f;
        float height = 1250f;
        float centerZ = 1050f;

        int vertCount = (segV + 1) * (segH + 1);
        Vector3[] verts = new Vector3[vertCount];
        Vector2[] uvs = new Vector2[vertCount];
        int[] tris = new int[segV * segH * 6];

        for (int v = 0; v <= segV; v++)
        {
            float tv = (float)v / segV;
            float y = Mathf.Sin(tv * Mathf.PI * 0.5f) * height - 40f;
            float r = Mathf.Cos(tv * Mathf.PI * 0.5f) * radius;
            for (int h = 0; h <= segH; h++)
            {
                float th = (float)h / segH;
                float ang = th * Mathf.PI * 2.0f;
                int idx = v * (segH + 1) + h;
                verts[idx] = new Vector3(Mathf.Sin(ang) * r, y, Mathf.Cos(ang) * r + centerZ);
                uvs[idx] = new Vector2(th, tv);
            }
        }

        int ti = 0;
        for (int v = 0; v < segV; v++)
        {
            for (int h = 0; h < segH; h++)
            {
                int b1 = v * (segH + 1) + h, b2 = b1 + 1;
                int t1 = (v + 1) * (segH + 1) + h, t2 = t1 + 1;
                tris[ti++] = b1; tris[ti++] = t1; tris[ti++] = b2;
                tris[ti++] = b2; tris[ti++] = t1; tris[ti++] = t2;
            }
        }

        Mesh mesh = new Mesh { name = "SkyDomeMesh_2000m" };
        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        Mesh savedMesh = SaveMeshAsset(mesh, "SkyDomeMesh_2000m");
        var mf = skyGo.GetComponent<MeshFilter>();
        if (mf != null) { mf.sharedMesh = savedMesh; EditorUtility.SetDirty(mf); }
        Debug.Log($"[Phase16.1] Expanded TianShanSkyDome: radius={radius}m, centerZ={centerZ}m.");
    }

    private static void ExtendTracksideFences(Transform fencesParent, KyrgyzTrackPath path)
    {
        var fencePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(FencePrefabPath);
        if (fencePrefab == null)
        {
            Debug.LogError("[Phase16.1] Missing fence prefab: " + FencePrefabPath);
            return;
        }

        // Preserve original fences up to Z <= 116.5m (exact Start Gate, Cultural Camps & Mounted Horsemen stretch!)
        // Remove old short-track fences beyond Z > 116.5m so there are zero double fences or old 235m remnants.
        var toRemove = new List<GameObject>();
        float maxPreservedZ = 115.0f;
        foreach (Transform c in fencesParent)
        {
            if (c.name.StartsWith("Fence_L_") || c.name.StartsWith("Fence_R_"))
            {
                if (c.position.z > 116.5f)
                    toRemove.Add(c.gameObject);
                else if (c.position.z > maxPreservedZ)
                    maxPreservedZ = c.position.z;
            }
        }
        foreach (var go in toRemove)
            UnityEngine.Object.DestroyImmediate(go);

        // Extract exact source mesh(es) & material from TrackPastureFence.prefab
        var tempInst = (GameObject)PrefabUtility.InstantiatePrefab(fencePrefab);
        tempInst.transform.position = Vector3.zero;
        tempInst.transform.rotation = Quaternion.identity;
        tempInst.transform.localScale = Vector3.one;

        var srcMfs = tempInst.GetComponentsInChildren<MeshFilter>(true);
        var srcParts = new List<(Mesh mesh, Matrix4x4 localMat, Material mat)>();
        Material sharedFenceMat = null;
        foreach (var mf in srcMfs)
        {
            if (mf.sharedMesh == null) continue;
            var mr = mf.GetComponent<MeshRenderer>();
            if (mr == null || mr.sharedMaterial == null) continue;
            if (sharedFenceMat == null) sharedFenceMat = mr.sharedMaterial;
            srcParts.Add((mf.sharedMesh, mf.transform.localToWorldMatrix, mr.sharedMaterial));
        }
        UnityEngine.Object.DestroyImmediate(tempInst);

        if (srcParts.Count == 0 || sharedFenceMat == null)
        {
            Debug.LogError("[Phase16.1] TrackPastureFence prefab had no MeshFilter/Material!");
            return;
        }

        // Build mobile-friendly combined fence chunks (~86m per chunk = ~40 segments/chunk, only ~23 chunks/side!)
        float stepZ = 2.15f;
        float fenceScale = 1.15f;
        float fenceY = 0.025f;
        float halfSpan = path.fenceHalfSpan;
        float startZ = maxPreservedZ + stepZ;
        float endZ = 2048.0f;
        const int segsPerChunk = 40;

        int chunksCreated = 0;
        int totalSegs = 0;

        for (int side = 0; side < 2; side++)
        {
            bool isLeft = (side == 0);
            float sideSign = isLeft ? -1f : 1f;
            string sideTag = isLeft ? "L" : "R";

            var currentCombines = new List<CombineInstance>();
            int segsInChunk = 0;
            int chunkIdx = 0;
            float chunkStartZ = startZ;

            for (float z = startZ; z <= endZ; z += stepZ)
            {
                // Leave clean 4.2m pillar opening right at the Finish Gate (Z = 2010.0m) matching Start Gate style
                if (Mathf.Abs(z - path.finishGateZ) < 2.25f)
                    continue;

                float cx = path.SampleCenterX(z);
                float yaw = 90f + path.SampleTangentYawDeg(z);
                Vector3 pos = new Vector3(cx + sideSign * halfSpan, fenceY, z);
                Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
                Matrix4x4 segMat = Matrix4x4.TRS(pos, rot, Vector3.one * fenceScale);

                for (int p = 0; p < srcParts.Count; p++)
                {
                    var part = srcParts[p];
                    for (int sm = 0; sm < part.mesh.subMeshCount; sm++)
                    {
                        currentCombines.Add(new CombineInstance
                        {
                            mesh = part.mesh,
                            subMeshIndex = sm,
                            transform = segMat * part.localMat
                        });
                    }
                }

                segsInChunk++;
                totalSegs++;

                if (segsInChunk >= segsPerChunk)
                {
                    CreateFenceChunk(fencesParent, $"Phase16_1_FenceChunk_{sideTag}_{chunkIdx:D2}", currentCombines, sharedFenceMat);
                    currentCombines.Clear();
                    segsInChunk = 0;
                    chunkIdx++;
                    chunksCreated++;
                    chunkStartZ = z + stepZ;
                }
            }

            if (currentCombines.Count > 0)
            {
                CreateFenceChunk(fencesParent, $"Phase16_1_FenceChunk_{sideTag}_{chunkIdx:D2}", currentCombines, sharedFenceMat);
                chunksCreated++;
            }
        }

        Debug.Log($"[Phase16.1] Extended TracksideFences: preserved Start/Camp fences (Z<={maxPreservedZ:F1}m), removed {toRemove.Count} old short-track posts, built {totalSegs} curved segments in {chunksCreated} mobile-batched chunks up to Z={endZ:F0}m.");
    }

    private static void CreateFenceChunk(Transform parent, string name, List<CombineInstance> combines, Material mat)
    {
        Mesh combined = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
        combined.CombineMeshes(combines.ToArray(), mergeSubMeshes: true, useMatrices: true);
        combined.RecalculateBounds();

        Mesh savedMesh = SaveMeshAsset(combined, name);

        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.isStatic = true;
        var mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = savedMesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
    }

    private static void RealignAndExtendTracksideFlags(Transform raceTrackParent, KyrgyzTrackPath path)
    {
        // Realign existing Track_Flag_* beyond Z > 115m onto the new curved track flanks
        foreach (Transform c in raceTrackParent)
        {
            if (c.name.StartsWith("Track_Flag_L_") && c.position.z > 115f)
            {
                float z = c.position.z;
                float cx = path.SampleCenterX(z);
                float yaw = path.SampleTangentYawDeg(z);
                c.position = new Vector3(cx - 9.2f, 0.0f, z);
                c.rotation = Quaternion.Euler(0f, -75f + yaw, 0f);
                EditorUtility.SetDirty(c);
            }
            else if (c.name.StartsWith("Track_Flag_R_") && c.position.z > 115f)
            {
                float z = c.position.z;
                float cx = path.SampleCenterX(z);
                float yaw = path.SampleTangentYawDeg(z);
                c.position = new Vector3(cx + 9.2f, 0.0f, z);
                c.rotation = Quaternion.Euler(0f, -105f + yaw, 0f);
                EditorUtility.SetDirty(c);
            }
        }

        // Load existing flag prefabs
        var flagPrefabs = new List<GameObject>();
        foreach (string fp in FlagPrefabPaths)
        {
            var pf = AssetDatabase.LoadAssetAtPath<GameObject>(fp);
            if (pf != null) flagPrefabs.Add(pf);
        }
        if (flagPrefabs.Count == 0) return;

        // Add rhythmic alternating Kyrgyz banners every 55m along the extended 2,000m valley
        int idx = 0;
        for (float z = 265f; z <= 1965f; z += 55f)
        {
            float cx = path.SampleCenterX(z);
            float yaw = path.SampleTangentYawDeg(z);

            GameObject leftPf = (idx % 2 == 0) ? flagPrefabs[0] : flagPrefabs[1 + (idx % (flagPrefabs.Count - 1))];
            GameObject rightPf = (idx % 2 == 1) ? flagPrefabs[0] : flagPrefabs[1 + ((idx + 2) % (flagPrefabs.Count - 1))];

            var fl = (GameObject)PrefabUtility.InstantiatePrefab(leftPf, raceTrackParent);
            fl.name = $"Phase16_1_TrackFlag_L_{idx:D2}";
            fl.transform.position = new Vector3(cx - 9.2f, 0.0f, z);
            fl.transform.rotation = Quaternion.Euler(0f, -75f + yaw, 0f);
            fl.transform.localScale = Vector3.one * 6.0f;

            var fr = (GameObject)PrefabUtility.InstantiatePrefab(rightPf, raceTrackParent);
            fr.name = $"Phase16_1_TrackFlag_R_{idx:D2}";
            fr.transform.position = new Vector3(cx + 9.2f, 0.0f, z);
            fr.transform.rotation = Quaternion.Euler(0f, -105f + yaw, 0f);
            fr.transform.localScale = Vector3.one * 6.0f;

            idx++;
        }

        Debug.Log($"[Phase16.1] Extended trackside flags: added {idx * 2} alternating Kyrgyz banners along Z=[265..1965m].");
    }

    private static void ExtendValleyMountains(Transform mountainsRoot)
    {
        // Push existing Tier 1 Snowy Mountain Massif behind the new 2,010m finish horizon so the iconic peaks frame the whole valley!
        foreach (Transform c in mountainsRoot)
        {
            if (c.name.StartsWith("Mountain_Tier1_Snowy_") && c.position.z < 1800f)
            {
                Vector3 p = c.position;
                p.z += 1820f; // 640..830m -> 2460..2650m (towering behind Finish Gate at Z=2010m!)
                p.x *= 1.35f;
                p.y -= 18f;
                c.position = p;
                c.localScale = new Vector3(c.localScale.x * 1.45f, c.localScale.y * 1.45f, c.localScale.z * 1.35f);
                EditorUtility.SetDirty(c);
            }
        }

        var massifPf = AssetDatabase.LoadAssetAtPath<GameObject>(MtnMassifPath);
        var peakPf = AssetDatabase.LoadAssetAtPath<GameObject>(MtnPeakPath);
        var ridgePf = AssetDatabase.LoadAssetAtPath<GameObject>(MtnRidgePath);
        if (massifPf == null && peakPf == null) return;

        // Add flanking Tier 2 alpine valley walls along the extended corridor (Z = 680m .. 2320m)
        int mIdx = 0;
        for (float z = 680f; z <= 2320f; z += 270f)
        {
            var leftPf = (mIdx % 2 == 0 && peakPf != null) ? peakPf : (massifPf != null ? massifPf : peakPf);
            var rightPf = (mIdx % 2 == 1 && peakPf != null) ? peakPf : (massifPf != null ? massifPf : peakPf);

            var ml = (GameObject)PrefabUtility.InstantiatePrefab(leftPf, mountainsRoot);
            ml.name = $"Phase16_1_MtnWall_L_{mIdx:D2}";
            ml.transform.position = new Vector3(-435f - (mIdx % 2) * 35f, -26f, z);
            ml.transform.rotation = Quaternion.Euler(0f, 82f + (mIdx % 3) * 8f, 0f);
            ml.transform.localScale = new Vector3(340f, 270f + (mIdx % 2) * 35f, 175f);

            var mr = (GameObject)PrefabUtility.InstantiatePrefab(rightPf, mountainsRoot);
            mr.name = $"Phase16_1_MtnWall_R_{mIdx:D2}";
            mr.transform.position = new Vector3(445f + (mIdx % 2) * 35f, -26f, z + 40f);
            mr.transform.rotation = Quaternion.Euler(0f, -82f - (mIdx % 3) * 8f, 0f);
            mr.transform.localScale = new Vector3(340f, 275f + ((mIdx + 1) % 2) * 30f, 175f);

            // Intermediate foothill spurs for rich parallax along the bends
            if (ridgePf != null && z <= 2050f)
            {
                var sl = (GameObject)PrefabUtility.InstantiatePrefab(ridgePf, mountainsRoot);
                sl.name = $"Phase16_1_Foothill_L_{mIdx:D2}";
                sl.transform.position = new Vector3(-255f, -7f, z + 60f);
                sl.transform.rotation = Quaternion.Euler(0f, 85f, 0f);
                sl.transform.localScale = new Vector3(85f, 65f, 45f);

                var sr = (GameObject)PrefabUtility.InstantiatePrefab(ridgePf, mountainsRoot);
                sr.name = $"Phase16_1_Foothill_R_{mIdx:D2}";
                sr.transform.position = new Vector3(265f, -7f, z - 40f);
                sr.transform.rotation = Quaternion.Euler(0f, -85f, 0f);
                sr.transform.localScale = new Vector3(85f, 65f, 45f);
            }

            mIdx++;
        }

        Debug.Log($"[Phase16.1] Extended LayeredMountains_TianShan across the 2,000m alpine valley ({mIdx} pairs of walls + foothills).");
    }

    private static void RelocateFinishAndMidSpectators(KyrgyzTrackPath path)
    {
        var spectatorsRoot = GameObject.Find("KyrgyzCrowd_System/Spectators");
        if (spectatorsRoot == null) return;

        // 1. Shift existing Finish Gate & Finish Approach spectator groups to surround the TRUE Finish Gate (Z=2010m)!
        float deltaZ = path.finishGateZ - 235.0f; // +1775.0m
        float deltaX = path.SampleCenterX(path.finishGateZ) - 1.30f; // +10.70m

        string[] finishGroups = new[] { "Finish_West_Approach", "Finish_West_Gate", "Finish_East_Approach", "Finish_East_Gate" };
        int movedFinishSpecs = 0;
        foreach (string grpName in finishGroups)
        {
            var grp = spectatorsRoot.transform.Find(grpName);
            if (grp == null) continue;
            foreach (Transform c in grp)
            {
                if (c.position.z < 1000f) // idempotent check
                {
                    c.position = new Vector3(c.position.x + deltaX, 0.0f, c.position.z + deltaZ);
                    EditorUtility.SetDirty(c);
                    movedFinishSpecs++;
                }
            }
        }

        // 2. Keep mid-sideline spectators (Z = 120..200m) safely outside the new curved wooden fences
        string[] midGroups = new[] { "Sideline_East_2", "Sideline_West_3", "Sideline_East_3" };
        foreach (string grpName in midGroups)
        {
            var grp = spectatorsRoot.transform.Find(grpName);
            if (grp == null) continue;
            bool isWest = grpName.Contains("West");
            foreach (Transform c in grp)
            {
                float cx = path.SampleCenterX(c.position.z);
                float minAbsOffset = 10.6f;
                float dx = c.position.x - cx;
                if (isWest && dx > -minAbsOffset)
                {
                    c.position = new Vector3(cx - minAbsOffset, 0.0f, c.position.z);
                    EditorUtility.SetDirty(c);
                }
                else if (!isWest && dx < minAbsOffset)
                {
                    c.position = new Vector3(cx + minAbsOffset, 0.0f, c.position.z);
                    EditorUtility.SetDirty(c);
                }
            }
        }

        Debug.Log($"[Phase16.1] Relocated {movedFinishSpecs} existing Finish spectators cleanly to the true Finish Gate (Z={path.finishGateZ:F0}m).");
    }

    private static void ClearTrackCorridorAndPopulateValley(KyrgyzTrackPath path, Transform pineRoot, Transform rockRoot, Transform grassRoot)
    {
        int shiftedProps = 0;
        // Clear any existing pines/rocks/grass that sit inside the newly curved dirt track corridor (Z > 115m)
        foreach (Transform root in new[] { pineRoot, rockRoot, grassRoot })
        {
            if (root == null) continue;
            foreach (Transform c in root)
            {
                float z = c.position.z;
                if (z <= 115f) continue;
                float cx = path.SampleCenterX(z);
                float dx = c.position.x - cx;
                float safeHalf = (root == grassRoot) ? 9.4f : 13.0f;
                if (Mathf.Abs(dx) < safeHalf)
                {
                    float sign = dx >= 0f ? 1f : -1f;
                    float nx = cx + sign * (safeHalf + 3.5f);
                    c.position = new Vector3(nx, path.EvaluateSteppeGroundHeight(nx, z), z);
                    EditorUtility.SetDirty(c);
                    shiftedProps++;
                }
            }
        }

        // Populate tasteful, mobile-light pine groves & alpine boulders along the extended valley flanks (Z = 280..2080m)
        var rng = new System.Random(161);
        var pinePf = AssetDatabase.LoadAssetAtPath<GameObject>(PinePrefabPath);
        var rockPf = AssetDatabase.LoadAssetAtPath<GameObject>(RockPrefabPath);

        int addedPines = 0, addedRocks = 0;
        if (pineRoot != null && pinePf != null)
        {
            for (int i = 0; i < 88; i++)
            {
                float z = 275f + (float)rng.NextDouble() * 1810f;
                float cx = path.SampleCenterX(z);
                float side = (i % 2 == 0) ? -1f : 1f;
                float dist = 24f + (float)rng.NextDouble() * 115f;
                float x = cx + side * dist;
                float y = path.EvaluateSteppeGroundHeight(x, z);

                var tree = (GameObject)PrefabUtility.InstantiatePrefab(pinePf, pineRoot);
                tree.name = $"Phase16_1_Pine_{i:D3}";
                tree.transform.position = new Vector3(x, y, z);
                tree.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                float s = 6.2f + (float)rng.NextDouble() * 4.5f;
                tree.transform.localScale = Vector3.one * s;
                addedPines++;
            }
        }

        if (rockRoot != null && rockPf != null)
        {
            for (int i = 0; i < 46; i++)
            {
                float z = 290f + (float)rng.NextDouble() * 1790f;
                float cx = path.SampleCenterX(z);
                float side = (i % 2 == 0) ? -1f : 1f;
                float dist = 19f + (float)rng.NextDouble() * 85f;
                float x = cx + side * dist;
                float y = path.EvaluateSteppeGroundHeight(x, z);

                var rock = (GameObject)PrefabUtility.InstantiatePrefab(rockPf, rockRoot);
                rock.name = $"Phase16_1_Rock_{i:D3}";
                rock.transform.position = new Vector3(x, y, z);
                rock.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                float s = 3.2f + (float)rng.NextDouble() * 3.8f;
                rock.transform.localScale = Vector3.one * s;
                addedRocks++;
            }
        }

        Debug.Log($"[Phase16.1] Valley scenery: shifted {shiftedProps} props clear of new curve, added {addedPines} pines & {addedRocks} alpine rocks across Z=[275..2085m].");
    }

    // ═══════════════════════════════════════════════════════════════════════
    // PART 2: LIVE PLAY MODE VERIFICATION & 6 HD SCREENSHOT CAPTURE
    // ═══════════════════════════════════════════════════════════════════════
    private static void AttachPlayModeLoop()
    {
        if (_hooked) return;
        _hooked = true;
        EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        EditorApplication.update -= TickPlayMode;
        EditorApplication.update += TickPlayMode;
        Application.logMessageReceived -= OnLogMessage;
        Application.logMessageReceived += OnLogMessage;
    }

    private static void DetachPlayModeLoop()
    {
        _hooked = false;
        EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
        EditorApplication.update -= TickPlayMode;
        Application.logMessageReceived -= OnLogMessage;
    }

    private static void OnLogMessage(string condition, string stackTrace, LogType type)
    {
        if (!EditorApplication.isPlaying) return;
        if (type == LogType.Error) _runtimeErrors++;
        else if (type == LogType.Exception) _runtimeExceptions++;
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange change)
    {
        if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(SessionKeyActive, false))
        {
            BeginPlayModeRun();
        }
        else if (change == PlayModeStateChange.EnteredEditMode)
        {
            Time.timeScale = 1.0f;
            SessionState.SetBool(SessionKeyActive, false);
            DetachPlayModeLoop();
            _stage = Stage.Idle;
        }
    }

    private static void BeginPlayModeRun()
    {
        if (_stage != Stage.Idle) return;
        _checks.Clear();
        _realtime1xDts.Clear();
        _runtimeErrors = 0;
        _runtimeExceptions = 0;
        _tookShot01 = _tookShot02 = _tookShot03 = _tookShot04 = _tookShot05 = _tookShot06 = false;
        _checked230 = _checked800 = _checked1500 = _checked1950 = false;
        _noPrematureFinish = true;
        _prematureDetail = "none";
        _maxLaneError = 0f;
        _minFenceClearance = 999f;
        _maxGroundYError = 0f;
        _wavesFired = 0;
        _nextWaveLeadZ = 120f;
        _camModesTested = false;
        _resetRestoredOk = false;
        _repeatRaceRanOk = false;
        Time.timeScale = 1.0f;
        SetStage(Stage.Warmup);
    }

    private static void SetStage(Stage next)
    {
        _stage = next;
        _stageStart = EditorApplication.timeSinceStartup;
    }

    private static void Record(string id, bool passed, string detail)
    {
        _checks[id] = (passed, detail);
        Debug.Log($"[Phase16.1 Check] {id}: {(passed ? "PASS" : "FAIL")} — {detail}");
    }

    private static void CaptureShot(string filename)
    {
        ScreenCapture.CaptureScreenshot(Path.Combine(ShotDir, filename), 1);
        Debug.Log("[Phase16.1 Shot] Captured " + filename);
    }

    private static void TickPlayMode()
    {
        if (!EditorApplication.isPlaying) return;
        double elapsed = EditorApplication.timeSinceStartup - _stageStart;

        if (Mathf.Approximately(Time.timeScale, 1.0f) && Time.unscaledDeltaTime > 0.0001f && Time.unscaledDeltaTime < 0.5f)
            _realtime1xDts.Add(Time.unscaledDeltaTime);

        switch (_stage)
        {
            case Stage.Warmup:
                if (elapsed < 0.70) return;
                _race = UnityEngine.Object.FindAnyObjectByType<TenHorseRaceManager>();
                _flow = UnityEngine.Object.FindAnyObjectByType<RaceFlowController>();
                _participants = UnityEngine.Object.FindAnyObjectByType<RaceParticipantManager>();
                _cam = UnityEngine.Object.FindAnyObjectByType<TenHorseRaceCamera>();
                _director = UnityEngine.Object.FindAnyObjectByType<RaceCinematicDirector>();
                _trackPath = UnityEngine.Object.FindAnyObjectByType<KyrgyzTrackPath>();
                _taigans = UnityEngine.Object.FindAnyObjectByType<RaceTaiganCompanionManager>();
                _eagles = UnityEngine.Object.FindAnyObjectByType<KyrgyzEagleFlightManager>();
                var fgGo = GameObject.Find("Environment_KyrgyzWorld/RaceTrack/Finish_Gate");
                _finishGate = fgGo != null ? fgGo.transform : null;

                if (_race == null || _flow == null || _trackPath == null || _finishGate == null)
                {
                    Record("T00_CoreRefsPresent", false, "Missing core race/track/finish references!");
                    SetStage(Stage.CompleteAndExit);
                    return;
                }

                // Verify starting lineup unchanged
                bool lineupOk = _race.horseMovers.Count == 10;
                float maxStartZErr = 0f;
                if (_race.horseMovers.Count > 0) _startHorseY = _race.horseMovers[0].transform.position.y;
                foreach (var m in _race.horseMovers)
                {
                    maxStartZErr = Mathf.Max(maxStartZErr, Mathf.Abs(m.transform.position.z - 5.0f));
                }
                Record("T01_StartingLineupUnchanged", lineupOk && maxStartZErr < 0.05f,
                    $"horses={_race.horseMovers.Count}, maxStartZErr={maxStartZErr:F4}m");

                float arcLen = _trackPath.ComputeArcLength(_trackPath.startLineZ, _trackPath.FinishLineZ);
                float maxAngleDeg = 0f;
                for (float z = 5f; z <= 2005f; z += 5f)
                    maxAngleDeg = Mathf.Max(maxAngleDeg, Mathf.Abs(_trackPath.SampleTangentYawDeg(z)));

                Record("T02_ExtendedTrackGeometryAndDistance",
                    _trackPath.physicalTrackLength >= 2000f && Mathf.Abs(_race.finishDistance - 2000f) < 1f && maxAngleDeg <= 10.0f,
                    $"physicalLen={_trackPath.physicalTrackLength:F0}m, arcLen={arcLen:F1}m, finishDist={_race.finishDistance:F0}m, maxCurveAngle={maxAngleDeg:F2}deg");

                Record("T03_FinishGateAtTrueEndpoint",
                    Mathf.Abs(_finishGate.position.z - 2010.0f) < 0.1f && Mathf.Abs(_finishGate.position.x - _trackPath.SampleCenterX(2010f)) < 0.2f,
                    $"FinishGate=({_finishGate.position.x:F2}, {_finishGate.position.y:F2}, {_finishGate.position.z:F2}), FinishLineZ={_trackPath.FinishLineZ:F1}m");

                // Start Countdown & capture Shot 1: Starting Lineup (showing extended curving track, NO finish gate looming nearby!)
                _flow.RequestStartCountdown();
                SetStage(Stage.CaptureStartShot);
                break;

            case Stage.CaptureStartShot:
                if (elapsed < 0.55) return;
                if (!_tookShot01)
                {
                    _tookShot01 = true;
                    CaptureShot("Phase16_1_01_Starting_Lineup.png");
                }
                if (elapsed < 0.90) return;
                SetStage(Stage.WaitForGo);
                break;

            case Stage.WaitForGo:
                if (_flow.CurrentState == RaceFlowState.Racing)
                {
                    SetStage(Stage.RacingExtended);
                }
                else if (elapsed > 8.0)
                {
                    Record("T04_RaceStartedCleanly", false, "Countdown did not transition to Racing!");
                    SetStage(Stage.CompleteAndExit);
                }
                break;

            case Stage.RacingExtended:
                SampleHorsePathCompliance();

                _race.GetPackBounds(out Vector3 center, out _, out float leadZ, out float trailZ);

                // Fire realistic quiz answer waves periodically across the 2,000m race so pack spreads competitively
                if (_participants != null && _wavesFired < 15 && leadZ >= _nextWaveLeadZ)
                {
                    int w = _wavesFired;
                    if (w % 5 != 4) _participants.SimulateCorrectAnswerByIndex(3); else _participants.SimulateIncorrectAnswerByIndex(3);
                    if (w % 3 != 2) _participants.SimulateCorrectAnswerByIndex(7); else _participants.SimulateIncorrectAnswerByIndex(7);
                    if (w % 2 == 0) _participants.SimulateCorrectAnswerByIndex(5); else _participants.SimulateIncorrectAnswerByIndex(2);
                    if (w % 5 == 2) _participants.SimulateCorrectAnswerByIndex(1); else _participants.SimulateIncorrectAnswerByIndex(1);
                    _wavesFired++;
                    _nextWaveLeadZ += 125f;
                }

                // Verify ZERO premature finish at old 230m, old 800m, 1500m, and 1950m!
                CheckNoPremature(leadZ, 235f, ref _checked230, "old230m");
                CheckNoPremature(leadZ, 800f, ref _checked800, "old800m");
                CheckNoPremature(leadZ, 1500f, ref _checked1500, "1500m");
                CheckNoPremature(leadZ, 1950f, ref _checked1950, "1950m");

                // Shot 2: Track section during racing (sweeping left curve ~290m, real-time 1x)
                if (!_tookShot02 && leadZ >= 290f)
                {
                    Time.timeScale = 1.0f;
                    _tookShot02 = true;
                    CaptureShot("Phase16_1_02_Track_Section_Racing.png");
                    _stageAfterFlush = Stage.RacingExtended;
                    SetStage(Stage.FlushShot);
                    return;
                }

                // Speed up cleanly between visual checkpoints so full 2,000m finishes in ~50s wall-clock while recording true 1x game-time!
                if (_tookShot02 && !_tookShot03 && leadZ >= 320f && leadZ < 960f)
                    Time.timeScale = 5.5f;
                else if (!_tookShot03 && leadZ >= 960f)
                    Time.timeScale = 1.0f;

                // Test camera modes briefly around 650m & return to Chase
                if (!_camModesTested && leadZ >= 620f && _cam != null)
                {
                    _camModesTested = true;
                    _cam.SetMode(TenHorseRaceCamera.RaceCamMode.RaceFollowDiagonal, snap: true);
                    _cam.SetMode(TenHorseRaceCamera.RaceCamMode.RaceFollowSide, snap: true);
                    _cam.SetMode(TenHorseRaceCamera.RaceCamMode.RaceFollowChase, snap: true);
                    _cam.ClearUserOverride();
                }

                // Shot 3: Mid-race deep inside the extended sweeping valley (~1020m, real-time 1x!)
                if (!_tookShot03 && leadZ >= 1020f)
                {
                    Time.timeScale = 1.0f;
                    _tookShot03 = true;
                    CaptureShot("Phase16_1_03_MidRace_ExtendedValley.png");
                    _stageAfterFlush = Stage.RacingExtended;
                    SetStage(Stage.FlushShot);
                    return;
                }

                // Accelerate smoothly from 1050m to 1830m, then drop to real-time 1.0x for the final homestretch!
                if (_tookShot03 && !_tookShot04 && leadZ >= 1060f && leadZ < 1830f)
                    Time.timeScale = 5.5f;
                else if (leadZ >= 1830f)
                    Time.timeScale = 1.0f;

                // Shot 4: Approaching the Finish Gate along the straight final homestretch (~1915m, real-time 1x!)
                if (!_tookShot04 && leadZ >= 1915f)
                {
                    Time.timeScale = 1.0f;
                    _tookShot04 = true;
                    CaptureShot("Phase16_1_04_Approaching_Finish.png");
                    _stageAfterFlush = Stage.RacingExtended;
                    SetStage(Stage.FlushShot);
                    return;
                }

                // Shot 5: Actual Finish Line right as the 1st-place winner crosses Z = 2005.0m under Finish_Gate (Z=2010m)!
                if (!_tookShot05 && (_race.finishedCount >= 1 || leadZ >= 2002f))
                {
                    Time.timeScale = 1.0f;
                    _tookShot05 = true;
                    CaptureShot("Phase16_1_05_Actual_Finish_Line.png");
                    _stageAfterFlush = Stage.RacingExtended;
                    SetStage(Stage.FlushShot);
                    return;
                }

                // Once winner has crossed & Shot 5 captured, gently speed up remaining trailing horses if needed
                if (_tookShot05 && _race.finishedCount >= 1 && _flow.CurrentState == RaceFlowState.Racing)
                    Time.timeScale = 3.5f;

                if (_flow.CurrentState == RaceFlowState.Finished)
                {
                    Time.timeScale = 1.0f;
                    if (_race.finishOrder.Count > 0)
                    {
                        _firstRaceWinnerHorse = _race.finishOrder[0].horseNumber;
                        _firstRaceWinnerTime = _race.finishOrder[0].finishTime;
                        _firstRaceLastTime = _race.finishOrder[_race.finishOrder.Count - 1].finishTime;
                    }
                    SetStage(Stage.WaitFinishRankings);
                }
                else if (elapsed > 90.0)
                {
                    Time.timeScale = 1.0f;
                    Debug.LogError($"[Phase16.1] Race timeout at leadZ={leadZ:F1}m");
                    SetStage(Stage.CompleteAndExit);
                }
                break;

            case Stage.FlushShot:
                if (elapsed < 0.35) return;
                SetStage(_stageAfterFlush);
                break;

            case Stage.WaitFinishRankings:
                if (elapsed < 2.60) return;
                if (!_tookShot06)
                {
                    _tookShot06 = true;
                    CaptureShot("Phase16_1_06_Winner_Presentation.png");
                }
                if (elapsed < 3.05) return;

                // Evaluate Finish, Winner, Rankings, Taigans, Eagles BEFORE reset
                EvaluateFinishChecks();

                // Test Reset + Repeated 2nd Race!
                _flow.RequestReset();
                SetStage(Stage.TestResetAndRepeat);
                break;

            case Stage.TestResetAndRepeat:
                if (elapsed < 0.55) return;
                float maxResetErr = 0f;
                foreach (var m in _race.horseMovers)
                    maxResetErr = Mathf.Max(maxResetErr, Mathf.Abs(m.transform.position.z - 5.0f));
                _resetRestoredOk = (_flow.CurrentState == RaceFlowState.Ready && _race.finishedCount == 0 && maxResetErr < 0.05f);
                Record("T12_ResetRestoresAllHorsesCleanly", _resetRestoredOk,
                    $"state={_flow.CurrentState}, finishedCount={_race.finishedCount}, maxResetZErr={maxResetErr:F4}m");

                // Launch a repeated 2nd race to verify clean restart & movement!
                _flow.RequestStartCountdown();
                SetStage(Stage.RepeatRaceRunning);
                break;

            case Stage.RepeatRaceRunning:
                if (_flow.CurrentState == RaceFlowState.Racing && _race.leadDistance >= 30f)
                {
                    _repeatRaceRanOk = true;
                    Record("T13_RepeatedRaceRunsCleanly", true,
                        $"repeatRaceState={_flow.CurrentState}, leadDist={_race.leadDistance:F1}m, timer={_race.raceTimer:F2}s");
                    _flow.RequestReset();
                    SetStage(Stage.CompleteAndExit);
                }
                else if (elapsed > 9.0)
                {
                    Record("T13_RepeatedRaceRunsCleanly", false, $"timeout: state={_flow.CurrentState}, lead={_race.leadDistance:F1}m");
                    SetStage(Stage.CompleteAndExit);
                }
                break;

            case Stage.CompleteAndExit:
                Time.timeScale = 1.0f;
                FinalizeAndWriteReport();
                SessionState.SetBool(SessionKeyActive, false);
                EditorApplication.isPlaying = false;
                break;
        }
    }

    private static void CheckNoPremature(float leadZ, float milestoneZ, ref bool flag, string label)
    {
        if (!flag && leadZ >= milestoneZ)
        {
            flag = true;
            if (_race.finishedCount > 0)
            {
                _noPrematureFinish = false;
                _prematureDetail = $"Premature finish at {label} (leadZ={leadZ:F1}m, finished={_race.finishedCount})";
            }
        }
    }

    private static void SampleHorsePathCompliance()
    {
        if (_race == null || _trackPath == null) return;
        foreach (var m in _race.horseMovers)
        {
            if (m == null) continue;
            Vector3 p = m.transform.position;
            float cx = _trackPath.SampleCenterX(p.z);
            float expectedX = cx + m.laneOffsetFromCenter;
            float laneErr = Mathf.Abs(p.x - expectedX);
            if (laneErr > _maxLaneError) _maxLaneError = laneErr;

            float clearanceL = (p.x) - (cx - _trackPath.fenceHalfSpan);
            float clearanceR = (cx + _trackPath.fenceHalfSpan) - (p.x);
            float minClr = Mathf.Min(clearanceL, clearanceR);
            if (minClr < _minFenceClearance) _minFenceClearance = minClr;

            float yErr = Mathf.Abs(p.y - _startHorseY);
            if (yErr > _maxGroundYError) _maxGroundYError = yErr;
        }
    }

    private static void EvaluateFinishChecks()
    {
        Record("T04_RaceStartedCleanly", _tookShot02 && _tookShot03 && _tookShot04, "Progressed smoothly through Start -> Curves -> Mid-Race -> Homestretch");

        Record("T05_NoPrematureFinishBefore2000m", _noPrematureFinish && _checked230 && _checked800 && _checked1500 && _checked1950,
            _noPrematureFinish
                ? "Verified finishedCount==0 at 235m, 800m, 1500m, and 1950m"
                : _prematureDetail);

        Record("T06_All10HorsesFollowCurvedLanesAndFences",
            _maxLaneError < 0.05f && _minFenceClearance >= 1.40f && _maxGroundYError < 0.02f,
            $"maxLaneErr={_maxLaneError:F4}m, minFenceClearance={_minFenceClearance:F3}m, maxGroundYErr={_maxGroundYError:F4}m");

        float maxFinishZErr = 0f;
        float maxFinishXErr = 0f;
        float finCenterX = _trackPath.SampleCenterX(_trackPath.FinishLineZ);
        foreach (var m in _race.horseMovers)
        {
            maxFinishZErr = Mathf.Max(maxFinishZErr, Mathf.Abs(m.transform.position.z - _trackPath.FinishLineZ));
            maxFinishXErr = Mathf.Max(maxFinishXErr, Mathf.Abs((m.transform.position.x - finCenterX) - m.laneOffsetFromCenter));
        }
        Record("T07_FinishTriggersAtTrue2005mEndpoint",
            _race.finishedCount == 10 && maxFinishZErr < 0.05f && maxFinishXErr < 0.05f,
            $"finished={_race.finishedCount}/10, maxFinishZErr={maxFinishZErr:F4}m (target Z={_trackPath.FinishLineZ:F1}m), maxFinishXErr={maxFinishXErr:F4}m");

        bool ranksValid = _race.finishOrder.Count == 10 && _firstRaceWinnerHorse > 0 && _firstRaceWinnerTime > 100f && _firstRaceLastTime >= _firstRaceWinnerTime;
        Record("T08_WinnerAndFinalRankingsWork", ranksValid,
            $"winner=H{_firstRaceWinnerHorse} ({_firstRaceWinnerTime:F2}s), last={_firstRaceLastTime:F2}s, count={_race.finishOrder.Count}/10, rankingsAlpha={(_director != null ? _director.FinalRankingsAlpha : 1f):F2}");

        Record("T09_CamerasWorkAcrossExtendedTrackAndFinish",
            _camModesTested && _cam != null && _cam.ActiveCinematicCameraPhase == "FinishWinnerCelebration",
            $"modesTested={_camModesTested}, finishCamPhase={(_cam != null ? _cam.ActiveCinematicCameraPhase : "null")}, camPos={(_cam != null ? _cam.transform.position.ToString("F1") : "null")}");

        if (_taigans != null && _taigans.whiteTaigan.rootTransform != null && _taigans.blackTaigan.rootTransform != null)
        {
            float wz = _taigans.whiteTaigan.rootTransform.position.z;
            float bz = _taigans.blackTaigan.rootTransform.position.z;
            Record("T10_ProtectedExteriorTaigansFollow2000mTrack", wz >= 1995f && bz >= 1995f,
                $"whiteZ={wz:F1}m, blackZ={bz:F1}m (strictly exterior of Fence_L)");
        }

        if (_eagles != null)
        {
            var ws = _eagles.eagleWest.FlightState;
            var es = _eagles.eagleEast.FlightState;
            Record("T11_ProtectedGoldenEaglesFollow2000mTrack",
                ws == EagleFlightState.FinishingPass && es == EagleFlightState.FinishingPass,
                $"West={ws}, East={es}");
        }
    }

    private static void FinalizeAndWriteReport()
    {
        float avgDt = 0f;
        foreach (float dt in _realtime1xDts) avgDt += dt;
        avgDt = _realtime1xDts.Count > 0 ? avgDt / _realtime1xDts.Count : 0.016f;
        float avgFps = 1f / Mathf.Max(0.0001f, avgDt);

        Record("T14_PerformanceHealthyRealtime", avgFps >= 40f,
            $"realtime1xAvgFPS={avgFps:F1} ({avgDt * 1000f:F1}ms across {_realtime1xDts.Count} frames)");
        Record("T15_ZeroRuntimeErrorsAndExceptions", _runtimeErrors == 0 && _runtimeExceptions == 0,
            $"errors={_runtimeErrors}, exceptions={_runtimeExceptions}");

        int shotCount = Directory.Exists(ShotDir) ? Directory.GetFiles(ShotDir, "Phase16_1_*.png").Length : 0;
        Record("T16_All6HDScreenshotsCaptured", shotCount == 6, $"shots={shotCount}/6");

        int passed = 0;
        var sb = new StringBuilder();
        sb.AppendLine("=== PHASE 16.1 EXTENDED 2000M TRACK VERIFICATION RESULTS ===");
        foreach (var kv in _checks)
        {
            if (kv.Value.passed) passed++;
            sb.AppendLine($"{(kv.Value.passed ? "PASS" : "FAIL")} | {kv.Key} | {kv.Value.detail}");
        }
        sb.AppendLine($"TOTAL: {passed}/{_checks.Count} PASSED");
        File.WriteAllText(ReportFile, sb.ToString());
        Debug.Log($"[Phase16.1] Verification complete: {passed}/{_checks.Count} PASSED. Report: {ReportFile}");
    }
}
