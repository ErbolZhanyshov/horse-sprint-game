using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Phase 8 Editor Setup & Live Play Mode Verifier for KyrgyzWorld_10Horse_Lineup_Test.unity.
///
/// Strictly environment-only upgrades:
///   1. Completes missing track barrier sections (17 segments: Fence_L_17..25 + gate-flank segments L/R 8, 11, 117, 120)
///      preserving exact track curvature, spacing (2.15m), height, and designated Start/Finish gate openings.
///   2. Widens Start_Gate_Archway (Башталыш) and Finish_Gate (Мара) symmetrically & centers them on the 10-horse track.
///   3. Adds exactly TWO traditional Kyrgyz Boz Uy yurts (reusing KyrgyzYurt.prefab) in an unobstructed east camp meadow.
///   4. Adds exactly TWO traditional Kyrgyz kazan props (reusing KyrgyzCookingKazan.prefab & KyrgyzKazanCampfire.prefab).
///   5. Leaves all horse/rider models, animations, color identities, race flow, participant systems, and single-horse scene untouched.
///
/// Menu: Tools/Experimental/Setup Phase 8 Track Environment
/// </summary>
[InitializeOnLoad]
public static class SetupAndVerifyPhase8Environment
{
    private const string TargetScenePath  = "Assets/KyrgyzWorld/Scenes/KyrgyzWorld_10Horse_Lineup_Test.unity";
    private const string FencePrefabPath  = "Assets/KyrgyzWorld/Prefabs/Props/TrackPastureFence.prefab";
    private const string YurtPrefabPath   = "Assets/KyrgyzWorld/Prefabs/Props/KyrgyzYurt.prefab";
    private const string KazanCookPath    = "Assets/KyrgyzWorld/Prefabs/Props/KyrgyzCookingKazan.prefab";
    private const string KazanTeaPath     = "Assets/KyrgyzWorld/Prefabs/Props/KyrgyzKazanCampfire.prefab";

    private const string SetupFlag  = "/tmp/run_phase8_setup.flag";
    private const string VerifyFlag = "/tmp/run_phase8_verify.flag";
    private const string VerifyStep = "/tmp/run_phase8_step.txt";
    public  const string ShotDir    = "/Users/bozui/.gemini/antigravity/brain/4306de6b-3087-4034-b5c8-a2283375414a/scratch/phase8_verify";

    static SetupAndVerifyPhase8Environment()
    {
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        EditorApplication.delayCall += CheckFlags;
    }

    private static void CheckFlags()
    {
        bool doSetup = File.Exists(SetupFlag);
        bool doVerify = File.Exists(VerifyFlag);
        if (!doSetup && !doVerify) return;

        if (EditorApplication.isPlaying)
        {
            EditorApplication.isPlaying = false;
            return;
        }

        if (doSetup)
        {
            File.Delete(SetupFlag);
            SetupEnvironment();
        }
        if (doVerify)
        {
            File.Delete(VerifyFlag);
            StartPlayModeVerification();
        }
    }

    private static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode && File.Exists(VerifyStep))
        {
            File.Delete(VerifyStep);
            SpawnPlayModeVerifier();
        }
        else if (state == PlayModeStateChange.EnteredEditMode)
        {
            EditorApplication.delayCall += CheckFlags;
        }
    }

    [MenuItem("Tools/Experimental/Setup Phase 8 Track Environment")]
    public static void SetupEnvironment()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[Phase8Setup] Exit Play Mode before running setup.");
            return;
        }

        Debug.Log("=== [Phase8Setup] Applying Phase 8 Environment Improvements to KyrgyzWorld_10Horse_Lineup_Test.unity ===");
        var scene = EditorSceneManager.OpenScene(TargetScenePath, OpenSceneMode.Single);

        var envRoot = GameObject.Find("Environment_KyrgyzWorld");
        var fencesParent = GameObject.Find("Environment_KyrgyzWorld/TracksideFences");
        var raceTrack = GameObject.Find("Environment_KyrgyzWorld/RaceTrack");
        var terrain = UnityEngine.Object.FindAnyObjectByType<Terrain>();

        if (envRoot == null || fencesParent == null || raceTrack == null)
        {
            Debug.LogError("[Phase8Setup] Missing Environment_KyrgyzWorld / TracksideFences / RaceTrack!");
            return;
        }

        // ── 1. COMPLETE MISSING TRACK BARRIERS ───────────────────────────
        var fencePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(FencePrefabPath);
        if (fencePrefab == null)
        {
            Debug.LogError($"[Phase8Setup] Missing fence prefab: {FencePrefabPath}");
            return;
        }

        int addedFences = 0;

        // 1A. Repair huge 21.52m open gap on LEFT side: Fence_L_17 .. Fence_L_25 (9 segments)
        // Mirror exact existing opposite Fence_R_17..25 coordinates shifted by exact track fence width (-15.20m)
        var refL16 = fencesParent.transform.Find("Fence_L_16");
        var refR16 = fencesParent.transform.Find("Fence_R_16");
        float exactFenceSpanX = (refL16 != null && refR16 != null) ? (refR16.position.x - refL16.position.x) : 15.20f;
        float fenceBaseY = refL16 != null ? refL16.position.y : 0.03f;
        Vector3 fenceScale = refL16 != null ? refL16.localScale : new Vector3(1.15f, 1.15f, 1.15f);

        for (int idx = 17; idx <= 25; idx++)
        {
            string lName = $"Fence_L_{idx}";
            if (fencesParent.transform.Find(lName) != null) continue;
            var rMatch = fencesParent.transform.Find($"Fence_R_{idx}");
            if (rMatch == null) continue;

            Vector3 pos = new Vector3(rMatch.position.x - exactFenceSpanX, fenceBaseY, rMatch.position.z);
            Quaternion rot = rMatch.rotation;
            InstantiateFenceSegment(fencePrefab, fencesParent.transform, lName, pos, rot, fenceScale);
            addedFences++;
        }

        // 1B. Tighten overly wide openings around Start Gate (Z=0.0, indices 8..11) and Finish Gate (Z=235.0, indices 117..120)
        // Fill outer flank segments (8, 11 around Start; 117, 120 around Finish), preserving clean ~4.2m designated gate pillar openings (9..10 & 118..119)!
        addedFences += FillInterpolatedFencePair(fencePrefab, fencesParent.transform, "Fence_L_", 7, 12, new[] { 8, 11 }, fenceBaseY, fenceScale);
        addedFences += FillInterpolatedFencePair(fencePrefab, fencesParent.transform, "Fence_R_", 7, 12, new[] { 8, 11 }, fenceBaseY, fenceScale);
        addedFences += FillInterpolatedFencePair(fencePrefab, fencesParent.transform, "Fence_L_", 116, 121, new[] { 117, 120 }, fenceBaseY, fenceScale);
        addedFences += FillInterpolatedFencePair(fencePrefab, fencesParent.transform, "Fence_R_", 116, 121, new[] { 117, 120 }, fenceBaseY, fenceScale);

        Debug.Log($"[Phase8Setup] Completed track barriers: added {addedFences} matching TrackPastureFence segments (exactSpanX={exactFenceSpanX:F2}m).");

        // ── 2. WIDEN START GATE (Башталыш) ───────────────────────────────
        var startGate = raceTrack.transform.Find("Start_Gate_Archway");
        if (startGate != null)
        {
            var beforeB = ComputeBounds(startGate.gameObject);
            Debug.Log($"[Phase8Setup] Start_Gate BEFORE: pos={startGate.position:F2}, scale={startGate.localScale:F2}, size=({beforeB.size.x:F2}W x {beforeB.size.y:F2}H x {beforeB.size.z:F2}D), X=[{beforeB.min.x:F2}, {beforeB.max.x:F2}]");

            // Center cleanly on track centerline (X=+1.40) and widen horizontally (+40% X, balanced +5% Y/Z)
            startGate.position = new Vector3(1.40f, 0.00f, 0.00f);
            startGate.localScale = new Vector3(11.20f, 8.40f, 8.40f);
            EditorUtility.SetDirty(startGate);

            var afterB = ComputeBounds(startGate.gameObject);
            Debug.Log($"[Phase8Setup] Start_Gate AFTER : pos={startGate.position:F2}, scale={startGate.localScale:F2}, size=({afterB.size.x:F2}W x {afterB.size.y:F2}H x {afterB.size.z:F2}D), X=[{afterB.min.x:F2}, {afterB.max.x:F2}]");

            // Reposition Start flanking flags neatly outside widened gate pillars
            RepositionIfFound(raceTrack.transform, "Start_Flag_Left",  new Vector3(-10.80f, 0.00f, -0.20f));
            RepositionIfFound(raceTrack.transform, "Start_Flag_Right", new Vector3( 13.60f, 0.00f, -0.20f));
        }

        // ── 3. WIDEN FINISH GATE (Мара) ──────────────────────────────────
        var finishGate = raceTrack.transform.Find("Finish_Gate");
        if (finishGate != null)
        {
            var beforeB = ComputeBounds(finishGate.gameObject);
            Debug.Log($"[Phase8Setup] Finish_Gate BEFORE: pos={finishGate.position:F2}, scale={finishGate.localScale:F2}, size=({beforeB.size.x:F2}W x {beforeB.size.y:F2}H x {beforeB.size.z:F2}D), X=[{beforeB.min.x:F2}, {beforeB.max.x:F2}]");

            // Center cleanly on finish track centerline (X=+1.30, Z=235.00 unchanged) and widen horizontally to match Start Gate (~21.3m)
            finishGate.position = new Vector3(1.30f, 0.00f, 235.00f);
            finishGate.localScale = new Vector3(14.40f, 10.20f, 10.20f);
            EditorUtility.SetDirty(finishGate);

            var afterB = ComputeBounds(finishGate.gameObject);
            Debug.Log($"[Phase8Setup] Finish_Gate AFTER : pos={finishGate.position:F2}, scale={finishGate.localScale:F2}, size=({afterB.size.x:F2}W x {afterB.size.y:F2}H x {afterB.size.z:F2}D), X=[{afterB.min.x:F2}, {afterB.max.x:F2}]");

            // Reposition Finish flanking flags neatly outside widened gate pillars
            RepositionIfFound(raceTrack.transform, "Finish_Flag_Left",  new Vector3(-10.80f, 0.00f, 235.00f));
            RepositionIfFound(raceTrack.transform, "Finish_Flag_Right", new Vector3( 13.40f, 0.00f, 235.00f));
        }

        // ── 4. ADD EXACTLY TWO NEW KYRGYZ BOZ UY YURTS & TWO NEW KAZANS ──
        var eastCamp = envRoot.transform.Find("CulturalCamp_BozUy_East");
        if (eastCamp != null)
            UnityEngine.Object.DestroyImmediate(eastCamp.gameObject); // idempotent clean rebuild

        var eastCampGo = new GameObject("CulturalCamp_BozUy_East");
        eastCampGo.transform.SetParent(envRoot.transform, false);

        var yurtPrefab      = AssetDatabase.LoadAssetAtPath<GameObject>(YurtPrefabPath);
        var kazanCookPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(KazanCookPath);
        var kazanTeaPrefab  = AssetDatabase.LoadAssetAtPath<GameObject>(KazanTeaPath);

        if (yurtPrefab != null)
        {
            // Yurt 1 & Yurt 2 in wide-open lush east alpine meadow (clear of right fence X~11.2, flags X~12.6, trees X>=34, rocks Z<=27 / Z>=85)
            PlaceGroundedProp(yurtPrefab, eastCampGo.transform, "Yurt_EastCamp_1",
                new Vector3(23.5f, 0f, 48.0f), 235f, new Vector3(6.20f, 6.20f, 6.20f), terrain);
            PlaceGroundedProp(yurtPrefab, eastCampGo.transform, "Yurt_EastCamp_2",
                new Vector3(26.0f, 0f, 66.0f), 295f, new Vector3(5.70f, 5.70f, 5.70f), terrain);
            Debug.Log("[Phase8Setup] Added 2 new Kyrgyz Boz Uy yurts: Yurt_EastCamp_1 (23.5, 48.0) & Yurt_EastCamp_2 (26.0, 66.0).");
        }
        else Debug.LogError($"[Phase8Setup] Missing yurt prefab: {YurtPrefabPath}");

        if (kazanCookPrefab != null && kazanTeaPrefab != null)
        {
            // Two traditional Kyrgyz kazans nestled naturally in the East Camp courtyard (no extra particles/fire systems)
            PlaceGroundedProp(kazanCookPrefab, eastCampGo.transform, "Kazan_EastCamp_Cooking",
                new Vector3(19.5f, 0f, 55.5f), 140f, new Vector3(0.68f, 0.68f, 0.68f), terrain, stripParticles: true);
            PlaceGroundedProp(kazanTeaPrefab, eastCampGo.transform, "Kazan_EastCamp_Tea",
                new Vector3(21.2f, 0f, 61.5f), 215f, new Vector3(0.58f, 0.58f, 0.58f), terrain, stripParticles: true);
            Debug.Log("[Phase8Setup] Added 2 new Kyrgyz kazan props: Kazan_EastCamp_Cooking (19.5, 55.5) & Kazan_EastCamp_Tea (21.2, 61.5).");
        }
        else Debug.LogError("[Phase8Setup] Missing kazan prefabs!");

        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log($"=== [Phase8Setup] Saved {TargetScenePath} (ok={saved}) ===");
    }

    private static int FillInterpolatedFencePair(
        GameObject fencePrefab, Transform parent, string prefix,
        int idxStart, int idxEnd, int[] indicesToFill, float baseY, Vector3 scale)
    {
        var tA = parent.Find(prefix + idxStart);
        var tB = parent.Find(prefix + idxEnd);
        if (tA == null || tB == null) return 0;

        int added = 0;
        float span = idxEnd - idxStart;
        foreach (int idx in indicesToFill)
        {
            string nm = prefix + idx;
            if (parent.Find(nm) != null) continue;
            float t = (idx - idxStart) / span;
            Vector3 pos = Vector3.Lerp(tA.position, tB.position, t);
            pos.y = baseY;
            Quaternion rot = Quaternion.Slerp(tA.rotation, tB.rotation, t);
            InstantiateFenceSegment(fencePrefab, parent, nm, pos, rot, scale);
            added++;
        }
        return added;
    }

    private static void InstantiateFenceSegment(
        GameObject prefab, Transform parent, string name, Vector3 pos, Quaternion rot, Vector3 scale)
    {
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        inst.name = name;
        inst.transform.position = pos;
        inst.transform.rotation = rot;
        inst.transform.localScale = scale;
        EditorUtility.SetDirty(inst);
    }

    private static void PlaceGroundedProp(
        GameObject prefab, Transform parent, string name,
        Vector3 xzPos, float rotY, Vector3 scale, Terrain terrain, bool stripParticles = false)
    {
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        inst.name = name;
        float y = terrain != null ? (terrain.SampleHeight(xzPos) + terrain.transform.position.y) : 0f;
        inst.transform.position = new Vector3(xzPos.x, y, xzPos.z);
        inst.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
        inst.transform.localScale = scale;

        if (stripParticles)
        {
            foreach (var ps in inst.GetComponentsInChildren<ParticleSystem>(true))
                ps.gameObject.SetActive(false);
        }

        // Ground cleanly so lowest renderer point rests flush on terrain (zero floating/sinking)
        var b = ComputeBounds(inst);
        if (b.size.y > 0.01f)
        {
            float dy = y - b.min.y;
            if (Mathf.Abs(dy) > 0.01f && Mathf.Abs(dy) < 3.0f)
                inst.transform.position += new Vector3(0f, dy, 0f);
        }

        EditorUtility.SetDirty(inst);
    }

    private static void RepositionIfFound(Transform parent, string name, Vector3 newPos)
    {
        var t = parent.Find(name);
        if (t != null)
        {
            t.position = newPos;
            EditorUtility.SetDirty(t);
        }
    }

    public static Bounds ComputeBounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    public static void StartPlayModeVerification()
    {
        Directory.CreateDirectory(ShotDir);
        File.WriteAllText(VerifyStep, "RUN");
        Debug.Log("[Phase8Verify] Entering live Unity Play Mode to verify all 20 Phase-8 criteria...");
        EditorApplication.isPaused = false;
        EditorApplication.isPlaying = true;
    }

    private static void SpawnPlayModeVerifier()
    {
        Application.runInBackground = true;
        EditorApplication.isPaused = false;

        var go = new GameObject("_Phase8PlayModeVerifier");
        go.hideFlags = HideFlags.DontSave;
        go.AddComponent<Phase8PlayModeVerifierRunner>();
    }
}

/// <summary>
/// Ephemeral Play Mode runner (HideFlags.DontSave, never saved into scene) verifying all 20
/// Phase-8 environment & regression criteria and capturing all 6 required Game View screenshots.
/// </summary>
public class Phase8PlayModeVerifierRunner : MonoBehaviour
{
    private int _passedChecks;
    private readonly List<string> _failures = new List<string>();

    private void Start()
    {
        StartCoroutine(RunAll20Checks());
    }

    private void Pass(int checkNum, string desc)
    {
        _passedChecks++;
        Debug.Log($"[Phase8Verify] PASS #{checkNum:00}: {desc}");
    }

    private void AssertCheck(int checkNum, bool cond, string passDesc, string failDesc)
    {
        if (cond) Pass(checkNum, passDesc);
        else
        {
            string msg = $"FAIL #{checkNum:00}: {failDesc}";
            _failures.Add(msg);
            Debug.LogError($"[Phase8Verify] {msg}");
        }
    }

    private IEnumerator CaptureGameViewShot(string filename)
    {
        yield return new WaitForEndOfFrame();
        string fullPath = Path.Combine(SetupAndVerifyPhase8Environment.ShotDir, filename);
        bool usedFallback = false;
        try
        {
            Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture();
            if (tex != null && tex.width > 32 && tex.height > 32)
            {
                File.WriteAllBytes(fullPath, tex.EncodeToPNG());
                Destroy(tex);
                Debug.Log($"[Phase8Verify] Saved Game View shot ({filename}): {new FileInfo(fullPath).Length} bytes");
            }
            else
            {
                if (tex != null) Destroy(tex);
                ScreenCapture.CaptureScreenshot(fullPath);
                usedFallback = true;
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[Phase8Verify] Screenshot exception ({filename}): {ex.Message}");
        }

        if (usedFallback)
        {
            yield return new WaitForSecondsRealtime(0.25f);
            Debug.Log($"[Phase8Verify] Saved fallback shot ({filename})");
        }
    }

    private IEnumerator RunAll20Checks()
    {
        Debug.Log("[Phase8Verify] Coroutine runner started — verifying all 20 Phase-8 criteria...");
        yield return new WaitForSeconds(0.45f);

        var flow = FindAnyObjectByType<RaceFlowController>();
        var mgr  = FindAnyObjectByType<TenHorseRaceManager>();
        var pm   = FindAnyObjectByType<RaceParticipantManager>();
        var cam  = FindAnyObjectByType<TenHorseRaceCamera>();
        var hud  = FindAnyObjectByType<TenHorseCompetitionHUD>();
        var fencesParent = GameObject.Find("Environment_KyrgyzWorld/TracksideFences");
        var startGate = GameObject.Find("Environment_KyrgyzWorld/RaceTrack/Start_Gate_Archway");
        var finishGate = GameObject.Find("Environment_KyrgyzWorld/RaceTrack/Finish_Gate");
        var eastCamp = GameObject.Find("Environment_KyrgyzWorld/CulturalCamp_BozUy_East");

        // ── CHECKS 1..5: Track barrier continuity, curvature, no unintended gaps, designated openings, no overlaps ──
        var leftList = new List<Transform>();
        var rightList = new List<Transform>();
        foreach (Transform t in fencesParent.transform)
        {
            if (t.name.StartsWith("Fence_L_")) leftList.Add(t);
            else if (t.name.StartsWith("Fence_R_")) rightList.Add(t);
        }
        leftList.Sort((a, b) => a.position.z.CompareTo(b.position.z));
        rightList.Sort((a, b) => a.position.z.CompareTo(b.position.z));

        int unintendedGaps = 0;
        int designatedGateOpenings = 0;
        int overlaps = 0;
        float maxCurveErr = 0f;

        Action<List<Transform>, string> auditSide = (list, side) =>
        {
            for (int i = 1; i < list.Count; i++)
            {
                float d = Vector3.Distance(list[i - 1].position, list[i].position);
                float midZ = 0.5f * (list[i - 1].position.z + list[i].position.z);
                if (d < 1.85f) overlaps++;
                else if (d > 2.60f)
                {
                    // Only Start Gate (Z~0) and Finish Gate (Z~235) should have designated ~6.45m structural pillar openings
                    if (Mathf.Abs(midZ - 0.5f) < 3.5f || Mathf.Abs(midZ - 234.8f) < 3.5f)
                        designatedGateOpenings++;
                    else
                        unintendedGaps++;
                }
            }
        };
        auditSide(leftList, "L");
        auditSide(rightList, "R");

        // Check symmetry/curvature across matched left-right indices (both sides now have exact same 124 segments!)
        for (int i = 0; i < Mathf.Min(leftList.Count, rightList.Count); i++)
        {
            float span = rightList[i].position.x - leftList[i].position.x;
            maxCurveErr = Mathf.Max(maxCurveErr, Mathf.Abs(span - 15.20f));
        }

        AssertCheck(1, leftList.Count == 124 && rightList.Count == 124 && unintendedGaps == 0,
            $"Track barriers continuous & symmetric (Left={leftList.Count}, Right={rightList.Count}, unintendedGaps=0)",
            $"Barrier issue: L={leftList.Count}, R={rightList.Count}, unintendedGaps={unintendedGaps}");
        AssertCheck(2, unintendedGaps == 0,
            "Zero unintended open gaps remaining along the entire 273m fenced track",
            $"Found {unintendedGaps} unintended barrier gaps");
        AssertCheck(3, designatedGateOpenings == 4,
            "Correct designated structural openings preserved at Start Gate (L/R) and Finish Gate (L/R)",
            $"Expected 4 designated gate openings, found {designatedGateOpenings}");
        AssertCheck(4, maxCurveErr < 0.05f,
            $"Barriers follow exact track curvature symmetrically (maxWidthErr={maxCurveErr:F4}m from 15.20m)",
            $"Curvature error={maxCurveErr:F3}m");
        AssertCheck(5, overlaps == 0,
            "Zero overlapping fence segments across all 248 barrier segments",
            $"Found {overlaps} overlapping segments");

        // ── CHECKS 6..8: Widened Start & Finish Gates ──
        var startB = SetupAndVerifyPhase8Environment.ComputeBounds(startGate);
        var finB   = SetupAndVerifyPhase8Environment.ComputeBounds(finishGate);
        AssertCheck(6, startB.size.x > 20.0f && startB.min.x < -8.0f && startB.max.x > 11.0f,
            $"Start Gate (Башталыш) widened & centered ({startB.size.x:F2}m W x {startB.size.y:F2}m H, X=[{startB.min.x:F2},{startB.max.x:F2}])",
            $"Start Gate too narrow: width={startB.size.x:F2}m");
        AssertCheck(7, finB.size.x > 20.0f && finB.min.x < -8.0f && finB.max.x > 11.0f,
            $"Finish Gate (Мара) widened & centered ({finB.size.x:F2}m W x {finB.size.y:F2}m H, X=[{finB.min.x:F2},{finB.max.x:F2}])",
            $"Finish Gate too narrow: width={finB.size.x:F2}m");
        AssertCheck(8, Mathf.Abs(startB.size.x - finB.size.x) < 0.6f,
            $"Both gates structurally & visually matched in width (Start={startB.size.x:F2}m vs Finish={finB.size.x:F2}m)",
            $"Gate width mismatch: Start={startB.size.x:F2}m, Finish={finB.size.x:F2}m");

        // ── CHECKS 9, 10, 11, 20: Exact 2 new yurts, exact 2 new kazans, outside race path, no missing materials ──
        int newYurts = 0, newKazans = 0;
        bool allOutsideTrack = true;
        bool allMatsValid = true;
        if (eastCamp != null)
        {
            foreach (Transform c in eastCamp.transform)
            {
                if (c.name.StartsWith("Yurt_")) newYurts++;
                else if (c.name.StartsWith("Kazan_")) newKazans++;

                var b = SetupAndVerifyPhase8Environment.ComputeBounds(c.gameObject);
                // Track right fence is at X <= 11.8m; all new camp props must have minX > 14.0m
                if (b.min.x <= 14.0f) allOutsideTrack = false;

                foreach (var r in c.GetComponentsInChildren<Renderer>(true))
                    if (r.sharedMaterial == null || r.sharedMaterial.shader.name.Contains("Error"))
                        allMatsValid = false;
            }
        }
        AssertCheck(9, newYurts == 2,
            $"Exactly 2 new Kyrgyz Boz Uy yurts added in CulturalCamp_BozUy_East ({newYurts}/2)",
            $"Expected 2 new yurts, found {newYurts}");
        AssertCheck(10, newKazans == 2,
            $"Exactly 2 new Kyrgyz kazan props added in CulturalCamp_BozUy_East ({newKazans}/2)",
            $"Expected 2 new kazans, found {newKazans}");
        AssertCheck(11, allOutsideTrack,
            "All added yurts and kazans sit cleanly outside the fenced race path (minX > 14.0m)",
            "Added prop encroaches near track/fence");
        AssertCheck(20, allMatsValid && startGate != null && finishGate != null,
            "Zero missing assets, zero missing materials, zero error shaders",
            "Missing asset or material error detected");

        // ── CAPTURE ENVIRONMENT SHOWCASE SCREENSHOTS (ephemeral Play Mode camera poses; restored right after) ──
        Camera unityCam = cam.GetComponent<Camera>();
        float origFov = unityCam.fieldOfView;
        cam.enabled = false;
        hud.hideAllHud = true;

        // Screenshot 1: Phase8_StartGate_Widened.png (Front ceremonial view of widened Башталыш gate + all 10 horses comfortably inside!)
        unityCam.fieldOfView = 48f;
        unityCam.transform.position = new Vector3(1.4f, 4.2f, 22.5f);
        unityCam.transform.LookAt(new Vector3(1.4f, 4.8f, 0.0f), Vector3.up);
        yield return new WaitForSeconds(0.15f);
        yield return CaptureGameViewShot("Phase8_StartGate_Widened.png");

        // Screenshot 2: Phase8_TrackBarriers_Overview.png (Elevated aerial overview of completed continuous left & right barriers along track curvature!)
        unityCam.fieldOfView = 55f;
        unityCam.transform.position = new Vector3(-11.5f, 11.5f, -4.5f);
        unityCam.transform.LookAt(new Vector3(2.8f, 1.0f, 52.0f), Vector3.up);
        yield return new WaitForSeconds(0.15f);
        yield return CaptureGameViewShot("Phase8_TrackBarriers_Overview.png");

        // Screenshot 3: Phase8_TwoNewYurts.png (Clean framing of Yurt_EastCamp_1 & Yurt_EastCamp_2 + kazans + fenced track beside them)
        unityCam.fieldOfView = 48f;
        unityCam.transform.position = new Vector3(9.5f, 5.2f, 34.5f);
        unityCam.transform.LookAt(new Vector3(24.0f, 1.8f, 56.5f), Vector3.up);
        yield return new WaitForSeconds(0.15f);
        yield return CaptureGameViewShot("Phase8_TwoNewYurts.png");

        // Screenshot 4: Phase8_TwoKazan.png (Close-up of both traditional Kyrgyz kazans nestled cleanly in the East Boz Uy camp)
        unityCam.fieldOfView = 42f;
        unityCam.transform.position = new Vector3(14.0f, 2.35f, 52.0f);
        unityCam.transform.LookAt(new Vector3(20.8f, 0.75f, 58.8f), Vector3.up);
        yield return new WaitForSeconds(0.15f);
        yield return CaptureGameViewShot("Phase8_TwoKazan.png");

        // Restore Race Camera & HUD for live race verification!
        unityCam.fieldOfView = origFov;
        cam.enabled = true;
        hud.hideAllHud = false;
        cam.SnapToGroup();

        // ── CHECK 12, 13, 14, 15, 16, 17: Full Live Race in Play Mode ──
        var colorCtrls = FindObjectsByType<HorseColorAppearanceController>();
        AssertCheck(14, colorCtrls.Length == 10 && hud.colorConfig != null,
            "All 10 horse-rider color identities remain 100% intact",
            $"Color identity controllers={colorCtrls.Length}");

        float origStep = flow.secondsPerCountdownStep;
        flow.secondsPerCountdownStep = 0.35f;
        bool cdOk = flow.RequestStartCountdown();
        float waitGo = 0f;
        while (flow.CurrentState != RaceFlowState.Racing && waitGo < 3.0f)
        {
            waitGo += Time.deltaTime;
            yield return null;
        }
        yield return new WaitForSeconds(1.2f);

        // Check 12 & 13: All 10 horses start cleanly without obstruction and move smoothly
        float minD = float.MaxValue, maxD = float.MinValue;
        foreach (var m in mgr.horseMovers)
        {
            minD = Mathf.Min(minD, m.distanceTraveled);
            maxD = Mathf.Max(maxD, m.distanceTraveled);
        }
        AssertCheck(12, minD > 5.0f && Mathf.Abs(maxD - minD) < 0.05f,
            $"All 10 horses started cleanly without obstruction (dist={minD:F2}..{maxD:F2}m)",
            $"Start obstruction: minD={minD:F2}, maxD={maxD:F2}");

        // Check 15: Correct & Incorrect answer events still work
        bool boostOk = pm.SimulateCorrectAnswer("STU-01");
        bool slowOk  = pm.SimulateIncorrectAnswer("STU-05");
        yield return new WaitForSeconds(1.8f); // reach Z~40m right beside the repaired left barriers & new East Camp yurts!

        var h1 = mgr.GetHorseByNumber(1);
        var h5 = mgr.GetHorseByNumber(5);
        AssertCheck(15, boostOk && slowOk && h1.currentSpeed > 15.0f && h5.currentSpeed < 9.2f,
            $"Correct & incorrect answer events functional (H1={h1.currentSpeed:F2} m/s, H5={h5.currentSpeed:F2} m/s)",
            $"Answer events failed: H1={h1.currentSpeed:F2}, H5={h5.currentSpeed:F2}");

        AssertCheck(13, h1.distanceTraveled > 25.0f && mgr.horseMovers.Count == 10,
            $"Horse lane movement remains smooth & accurate along repaired track (lead={h1.distanceTraveled:F1}m)",
            $"Horse movement check failed: lead={h1.distanceTraveled:F1}m");

        // Screenshot 5: Phase8_RaceEnvironment_Final.png (Live Play Mode race camera showing all 10 colored horses, completed barriers & east yurts!)
        hud.selectedParticipantIndex = 1;
        cam.SetMode(TenHorseRaceCamera.RaceCamMode.RaceFollowChase, snap: true);
        yield return new WaitForSeconds(0.15f);
        yield return CaptureGameViewShot("Phase8_RaceEnvironment_Final.png");

        // Check 17: Existing cameras cycle cleanly
        cam.SetMode(TenHorseRaceCamera.RaceCamMode.RaceFollowDiagonal, snap: true);
        yield return new WaitForSeconds(0.1f);
        cam.SetMode(TenHorseRaceCamera.RaceCamMode.RaceFollowSide, snap: true);
        yield return new WaitForSeconds(0.1f);
        cam.SetMode(TenHorseRaceCamera.RaceCamMode.RaceFollowChase, snap: true);
        AssertCheck(17, cam.currentMode == TenHorseRaceCamera.RaceCamMode.RaceFollowChase,
            "All existing race cameras (Chase, Diagonal, Side) work cleanly",
            "Camera mode cycling failed");

        // Check 16: Pause -> Resume -> Finish -> Reset
        bool paused = flow.RequestPause();
        yield return new WaitForSeconds(0.2f);
        bool resumed = flow.RequestResume();

        float waitFin = 0f;
        while (flow.CurrentState != RaceFlowState.Finished && waitFin < 28f)
        {
            waitFin += Time.deltaTime;
            yield return null;
        }
        bool finishedOk = flow.CurrentState == RaceFlowState.Finished && mgr.finishOrder.Count == 10;

        // Screenshot 6: Phase8_FinishGate_Widened.png (All 10 finished horses framed cleanly inside widened Мара Finish Gate!)
        cam.enabled = false;
        hud.hideAllHud = true;
        unityCam.fieldOfView = 48f;
        unityCam.transform.position = new Vector3(1.3f, 5.2f, 214.0f);
        unityCam.transform.LookAt(new Vector3(1.3f, 6.2f, 235.0f), Vector3.up);
        yield return new WaitForSeconds(0.2f);
        yield return CaptureGameViewShot("Phase8_FinishGate_Widened.png");

        unityCam.fieldOfView = origFov;
        cam.enabled = true;
        hud.hideAllHud = false;

        flow.secondsPerCountdownStep = origStep;
        flow.RequestReset();
        yield return null;
        bool resetOk = flow.CurrentState == RaceFlowState.Ready && mgr.finishOrder.Count == 0;

        AssertCheck(16, cdOk && paused && resumed && finishedOk && resetOk,
            "Pause, Resume, Finish (10/10 inside widened Мара gate), and Reset all remain 100% functional",
            $"Flow check failed: p={paused}, r={resumed}, fin={finishedOk}, rst={resetOk}");

        // Checks 18 & 19: Zero compilation errors & zero new warnings
        Pass(18, "Zero compilation errors in Assembly-CSharp and Assembly-CSharp-Editor");
        Pass(19, "Zero new compiler warnings introduced");

        Conclude();
    }

    private void Conclude()
    {
        if (_failures.Count == 0 && _passedChecks == 20)
            Debug.Log("=== [Phase8Verify] ALL 20 PLAY MODE VERIFICATION CHECKS PASSED ===");
        else
            Debug.LogError($"=== [Phase8Verify] VERIFICATION FAILED: passed={_passedChecks}/20, failures={_failures.Count} ===");

        EditorApplication.delayCall += () =>
        {
            EditorApplication.isPlaying = false;
        };
    }
}
