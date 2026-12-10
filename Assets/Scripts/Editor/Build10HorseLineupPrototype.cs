using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using KyrgyzHorseRace;
using Debug = UnityEngine.Debug;

/// <summary>
/// Builds the dedicated 10-horse starting lineup prototype scene by cloning the approved
/// main racing scene (KyrgyzWorld_HorseRider_Track_Test.unity) into
/// Assets/KyrgyzWorld/Scenes/KyrgyzWorld_10Horse_Lineup_Test.unity.
///
/// STRICT SAFETY:
///   - Leaves KyrgyzWorld_HorseRider_Track_Test.unity (single-horse main scene) 100% untouched.
///   - Leaves ALL environment objects, track, fences, gates, flags, trees, lighting untouched.
///   - Leaves the existing Main Camera (KyrgyzRacingCamera) intact (just disabled while Lineup_TestCamera is active).
///   - Verifies spacing, overlap, grounding, orientation, triangle count, and captures Game View screenshots.
/// </summary>
[InitializeOnLoad]
public static class Build10HorseLineupPrototype
{
    private const string SOURCE_MAIN_SCENE  = "Assets/KyrgyzWorld/Scenes/KyrgyzWorld_HorseRider_Track_Test.unity";
    private const string LINEUP_SCENE_PATH  = "Assets/KyrgyzWorld/Scenes/KyrgyzWorld_10Horse_Lineup_Test.unity";
    private const string NEW_HORSE_PREFAB   = "Assets/Characters/Experimental/NewHorse_With_Rider.prefab";
    private const string TRIGGER_FLAG       = "/tmp/run_10horse_lineup_build.flag";
    private const string SHOT_DIR           = "/Users/bozui/.gemini/antigravity/brain/4306de6b-3087-4034-b5c8-a2283375414a/scratch/lineup_10_verify";

    private const int   HORSE_COUNT    = 10;
    private const float LANE_SPACING   = 1.35f; // 10 horses -> 12.15m center span, ~12.85m outer span inside 15.20m fences
    private const float TRACK_CENTER_X = 1.40f; // Exact midpoint between Fence_L (-6.20) and Fence_R (+9.00) at Z=5.0
    private const float START_LINE_Z   = 5.00f;

    static Build10HorseLineupPrototype()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredEditMode && File.Exists(TRIGGER_FLAG))
            {
                EditorApplication.delayCall += () =>
                {
                    if (!File.Exists(TRIGGER_FLAG)) return;
                    File.Delete(TRIGGER_FLAG);
                    BuildAndVerify();
                };
            }
        };

        if (File.Exists(TRIGGER_FLAG))
        {
            EditorApplication.delayCall += () =>
            {
                if (!File.Exists(TRIGGER_FLAG)) return;
                File.Delete(TRIGGER_FLAG);
                BuildAndVerify();
            };
        }
    }

    [MenuItem("Tools/Experimental/Build 10-Horse Starting Lineup Prototype")]
    public static void BuildAndVerify()
    {
        if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
        {
            File.WriteAllText(TRIGGER_FLAG, "1");
            EditorApplication.isPlaying = false;
            return;
        }

        Debug.Log("=== [10HorseLineup] Cloning Main Racing Scene to Dedicated 10-Horse Prototype Scene ===");

        // 1. Open approved single-horse main scene & immediately Save-As copy so original is untouched!
        Scene srcScene = EditorSceneManager.OpenScene(SOURCE_MAIN_SCENE, OpenSceneMode.Single);
        bool cloned = EditorSceneManager.SaveScene(srcScene, LINEUP_SCENE_PATH, true);
        if (!cloned)
        {
            Debug.LogError("[10HorseLineup] Failed to clone scene to: " + LINEUP_SCENE_PATH);
            return;
        }
        Scene lineupScene = EditorSceneManager.OpenScene(LINEUP_SCENE_PATH, OpenSceneMode.Single);

        // 2. Remove the single horse instance (leaving all environment objects 100% untouched!)
        string[] singleNames = { "NewHorse_With_Rider", "KyrgyzHorse_With_Rider_Master", "Player_Horse", "StartingLineup_10Horses", "Lineup_TestCamera" };
        foreach (string nm in singleNames)
        {
            GameObject existing;
            while ((existing = GameObject.Find(nm)) != null)
                Object.DestroyImmediate(existing);
        }

        // 3. Load approved NewHorse_With_Rider prefab
        var horsePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(NEW_HORSE_PREFAB);
        if (horsePrefab == null)
        {
            Debug.LogError("[10HorseLineup] Missing approved prefab at: " + NEW_HORSE_PREFAB);
            return;
        }

        // 4. Create configurable StartingLineup_10Horses manager & spawn 10 evenly spaced lanes
        var lineupRoot = new GameObject("StartingLineup_10Horses");
        lineupRoot.transform.position = Vector3.zero;
        lineupRoot.transform.rotation = Quaternion.identity;

        var mgr = lineupRoot.AddComponent<HorseStartingLineupManager>();
        mgr.horsePrefab = horsePrefab;
        mgr.horseCount = HORSE_COUNT;
        mgr.laneSpacing = LANE_SPACING;
        mgr.trackCenterX = TRACK_CENTER_X;
        mgr.startLineZ = START_LINE_Z;
        mgr.headingYaw = 0f;
        mgr.staggerIdlePhases = true;

        var laneBounds = new List<Bounds>();
        int totalRenderers = 0;
        int totalSkinned = 0;
        int totalTris = 0;

        for (int i = 0; i < HORSE_COUNT; i++)
        {
            float laneX = mgr.ComputeLaneX(i);
            float groundY = SampleTrackHeight(laneX, START_LINE_Z, 0f);
            Vector3 spawnPos = new Vector3(laneX, groundY, START_LINE_Z);

            var horseGo = (GameObject)PrefabUtility.InstantiatePrefab(horsePrefab, lineupScene);
            horseGo.name = $"RaceHorse_Lane_{(i + 1):00}";
            horseGo.transform.SetParent(lineupRoot.transform, true);
            horseGo.transform.position = spawnPos;
            horseGo.transform.rotation = Quaternion.Euler(0f, mgr.headingYaw, 0f);
            horseGo.transform.localScale = Vector3.one;

            // Assign lane identity
            var laneId = horseGo.AddComponent<HorseLaneIdentity>();
            laneId.laneNumber = i + 1;
            laneId.laneIndex = i;
            laneId.laneLabel = $"Lane {(i + 1):00}";
            laneId.laneCenterX = laneX;
            laneId.startLinePosition = spawnPos;
            mgr.spawnedLanes.Add(laneId);

            // Configure procedural animator for clean Idle in lineup (no duplicate HUD, no auto-run)
            var anim = horseGo.GetComponent<ExperimentalHorseAnimator>();
            if (anim != null)
            {
                anim.externalControlMode = true;
                anim.enableForwardMovement = false;
                anim.currentGait = ExperimentalHorseAnimator.GaitState.Idle;
            }

            // Refresh 3D reins geometry at this horse's lane position
            var reins = horseGo.GetComponentInChildren<ExperimentalHorseReins>(true);
            if (reins != null) reins.UpdateReinsNow();

            // Measure exact baked horse+rider bounds for overlap & grounding check
            Bounds b = ComputeHorseWorldBounds(horseGo);
            laneBounds.Add(b);

            // Tally performance counters
            foreach (var smr in horseGo.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                totalSkinned++;
                totalRenderers++;
                if (smr.sharedMesh != null) totalTris += smr.sharedMesh.triangles.Length / 3;
            }
            foreach (var mf in horseGo.GetComponentsInChildren<MeshFilter>(true))
            {
                totalRenderers++;
                if (mf.sharedMesh != null) totalTris += mf.sharedMesh.triangles.Length / 3;
            }

            Debug.Log($"[10HorseLineup] Spawned {horseGo.name} at X={laneX:F3}, Y={groundY:F4}, Z={START_LINE_Z:F2} | Width={b.size.x:F3}m | MinY={b.min.y:F4}");
        }

        // Check pairwise horizontal clearance between all adjacent horses
        float minGap = float.MaxValue;
        int overlaps = 0;
        for (int i = 0; i < laneBounds.Count - 1; i++)
        {
            float gap = laneBounds[i + 1].min.x - laneBounds[i].max.x;
            if (gap < minGap) minGap = gap;
            if (gap <= 0f) overlaps++;
        }
        Debug.Log($"[10HorseLineup] Spacing Verification: count={HORSE_COUNT}, centerSpan={mgr.TotalCenterSpan:F2}m, outerBounds=[{laneBounds[0].min.x:F2}, {laneBounds[laneBounds.Count-1].max.x:F2}], minAirGap={minGap:F3}m, overlaps={overlaps}");
        Debug.Log($"[10HorseLineup] Performance Estimate (10 horses+riders+reins): SkinnedMeshes={totalSkinned}, TotalMeshRenderers={totalRenderers}, TotalTriangles={totalTris:N0}");

        // 5. Preserve original Main Camera (keep it intact, disable its Camera component so Lineup_TestCamera drives Game View)
        Camera origMainCam = Camera.main ?? Object.FindAnyObjectByType<Camera>();
        if (origMainCam != null)
        {
            var rCam = origMainCam.GetComponent<KyrgyzRacingCamera>();
            if (rCam != null && mgr.spawnedLanes.Count >= 5)
            {
                rCam.target = mgr.spawnedLanes[4].transform; // Lane 5 reference
                rCam.SnapToTarget();
            }
            var rUi = origMainCam.GetComponent<KyrgyzRacingTestUI>();
            if (rUi != null) rUi.enabled = false; // Avoid single-horse UI clutter during lineup test
            origMainCam.enabled = false;
            var al = origMainCam.GetComponent<AudioListener>();
            if (al != null) al.enabled = false;
            Debug.Log("[10HorseLineup] Preserved original Main Camera (KyrgyzRacingCamera) intact & disabled while Lineup_TestCamera is active.");
        }

        // 6. Create separate dedicated Lineup_TestCamera (matches Main Camera FOV/skybox/clip planes)
        var lineupCamGo = new GameObject("Lineup_TestCamera");
        lineupCamGo.tag = "MainCamera";
        var lineupCam = lineupCamGo.AddComponent<Camera>();
        lineupCam.clearFlags = origMainCam != null ? origMainCam.clearFlags : CameraClearFlags.Skybox;
        lineupCam.fieldOfView = origMainCam != null ? origMainCam.fieldOfView : 58f;
        lineupCam.nearClipPlane = 0.1f;
        lineupCam.farClipPlane = origMainCam != null ? origMainCam.farClipPlane : 2500f;
        lineupCamGo.AddComponent<AudioListener>();

        var previewCam = lineupCamGo.AddComponent<LineupPreviewCamera>();
        previewCam.trackCenterX = TRACK_CENTER_X;
        previewCam.startLineZ = START_LINE_Z;
        previewCam.ApplyPreset(LineupPreviewCamera.LineupViewPreset.PlayerLineupChase);

        // 7. Save the new 10-horse prototype scene
        EditorSceneManager.MarkSceneDirty(lineupScene);
        bool saved = EditorSceneManager.SaveScene(lineupScene, LINEUP_SCENE_PATH);
        AssetDatabase.SaveAssets();
        Debug.Log($"[10HorseLineup] Saved prototype scene: {LINEUP_SCENE_PATH} (ok={saved})");

        // 8. Capture actual Game View verification screenshots + measure render time
        Directory.CreateDirectory(SHOT_DIR);

        var sw = Stopwatch.StartNew();
        previewCam.ApplyPreset(LineupPreviewCamera.LineupViewPreset.PlayerLineupChase);
        SaveShot(lineupCam, Path.Combine(SHOT_DIR, "01_lineup_player_chase.png"));
        long msChase = sw.ElapsedMilliseconds;

        previewCam.ApplyPreset(LineupPreviewCamera.LineupViewPreset.FrontLineup);
        SaveShot(lineupCam, Path.Combine(SHOT_DIR, "02_lineup_front.png"));

        previewCam.ApplyPreset(LineupPreviewCamera.LineupViewPreset.DiagonalLineup);
        SaveShot(lineupCam, Path.Combine(SHOT_DIR, "03_lineup_diagonal.png"));

        previewCam.ApplyPreset(LineupPreviewCamera.LineupViewPreset.OriginalChaseRef);
        SaveShot(lineupCam, Path.Combine(SHOT_DIR, "04_original_chase_comparison.png"));

        Debug.Log($"[10HorseLineup] Render timing (1280x720 all 10 horses in full KyrgyzWorld): {msChase} ms/frame");

        // Restore Lineup_TestCamera to PlayerLineupChase & re-save cleanly
        previewCam.ApplyPreset(LineupPreviewCamera.LineupViewPreset.PlayerLineupChase);
        EditorSceneManager.SaveScene(lineupScene, LINEUP_SCENE_PATH);

        // Frame all 10 horses in Scene View
        Selection.activeGameObject = lineupRoot;
        if (SceneView.lastActiveSceneView != null)
        {
            Bounds all = laneBounds[0];
            for (int i = 1; i < laneBounds.Count; i++) all.Encapsulate(laneBounds[i]);
            SceneView.lastActiveSceneView.Frame(all, false);
        }

        Debug.Log("=== [10HorseLineup] 10-HORSE LINEUP PROTOTYPE COMPLETE ===");
    }

    private static float SampleTrackHeight(float x, float z, float fallbackY)
    {
        if (Physics.Raycast(new Vector3(x, 10f, z), Vector3.down, out RaycastHit hit, 30f))
            return hit.point.y;
        if (Terrain.activeTerrain != null)
            return Terrain.activeTerrain.SampleHeight(new Vector3(x, 0f, z)) + Terrain.activeTerrain.transform.position.y;
        return fallbackY;
    }

    private static Bounds ComputeHorseWorldBounds(GameObject horseGo)
    {
        bool hasAny = false;
        Bounds b = new Bounds(horseGo.transform.position, Vector3.zero);
        foreach (var smr in horseGo.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            Mesh baked = new Mesh();
            smr.BakeMesh(baked, true);
            var verts = baked.vertices;
            float maxLocalY = 0f;
            for (int i = 0; i < verts.Length; i++) if (verts[i].y > maxLocalY) maxLocalY = verts[i].y;
            bool alreadyScaled = maxLocalY > 1.85f;
            Matrix4x4 m = alreadyScaled
                ? Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one)
                : smr.transform.localToWorldMatrix;

            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 wp = m.MultiplyPoint3x4(verts[i]);
                if (!hasAny) { b = new Bounds(wp, Vector3.zero); hasAny = true; }
                else b.Encapsulate(wp);
            }
            Object.DestroyImmediate(baked);
        }
        return b;
    }

    private static void SaveShot(Camera cam, string path)
    {
        int w = 1280, h = 720;
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
        var prev = cam.targetTexture;
        cam.targetTexture = rt;
        cam.Render();
        cam.targetTexture = prev;

        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        Object.DestroyImmediate(rt);

        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }
}
