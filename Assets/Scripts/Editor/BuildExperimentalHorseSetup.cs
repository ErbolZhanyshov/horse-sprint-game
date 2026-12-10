using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;

/// <summary>
/// Builds the isolated experimental horse + rider animation test scene:
///   - Assets/Characters/Experimental/NewHorse_With_Rider.prefab
///   - Assets/KyrgyzWorld/Scenes/NewHorseRider_Test.unity
///
/// Wires ExperimentalHorseAnimator (1=Idle, 2=Walk, 3=Gallop, M=Move toggle, R=Reset),
/// ExperimentalHorseReins (lightweight 3D Kyrgyz leather reins),
/// and ExperimentalFollowCamera (C=Cycle camera angle).
///
/// Does NOT touch any existing race scenes, original horse, original rider, or gameplay scripts.
/// </summary>
[InitializeOnLoad]
public static class BuildExperimentalHorseSetup
{
    private const string HORSE_FBX_PATH    = "Assets/Characters/Experimental/Meshy_AI_Remeshed_Horse_10k_20261127_character.fbx";
    private const string RIDER_FBX_PATH    = "Assets/Characters/Experimental/Meshy_AI_kyrgyz_rider_rigged_20261127_animated_mixamo.fbx";
    private const string PREFAB_PATH       = "Assets/Characters/Experimental/NewHorse_With_Rider.prefab";
    private const string SCENE_PATH        = "Assets/KyrgyzWorld/Scenes/NewHorseRider_Test.unity";

    private const string HORSE_ALBEDO_PATH = "Assets/Textures/Experimental/Horse/texture_0.png";
    private const string HORSE_NORMAL_PATH = "Assets/Textures/Experimental/Horse/normal.png";
    private const string RIDER_ALBEDO_PATH = "Assets/Textures/Experimental/Rider/rider_albedo.png";
    private const string RIDER_NORMAL_PATH = "Assets/Textures/Experimental/Rider/rider_normal.png";

    private const string HORSE_MAT_PATH    = "Assets/Characters/Experimental/Mat_NewHorse.mat";
    private const string RIDER_MAT_PATH    = "Assets/Characters/Experimental/Mat_KyrgyzRider.mat";
    private const string GROUND_MAT_PATH   = "Assets/Characters/Experimental/Mat_TestGround.mat";
    private const string REINS_MAT_PATH    = "Assets/Characters/Experimental/Mat_KyrgyzReins_Leather.mat";
    private const string BITRING_MAT_PATH  = "Assets/Characters/Experimental/Mat_KyrgyzBitRing_Iron.mat";
    private const string GROUND_TEX_PATH   = "Assets/Textures/Experimental/TestGroundGrid.png";

    private const string TRIGGER_FLAG      = "/tmp/run_newhorse_test_build.flag";
    private const string SCREENSHOT_DIR    = "/Users/bozui/.gemini/antigravity/brain/4306de6b-3087-4034-b5c8-a2283375414a/scratch/anim_previews_v2";

    static BuildExperimentalHorseSetup()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredEditMode && File.Exists(TRIGGER_FLAG))
            {
                EditorApplication.delayCall += () =>
                {
                    if (!File.Exists(TRIGGER_FLAG)) return;
                    File.Delete(TRIGGER_FLAG);
                    BuildAll();
                };
            }
        };

        if (File.Exists(TRIGGER_FLAG))
        {
            EditorApplication.delayCall += () =>
            {
                if (!File.Exists(TRIGGER_FLAG)) return;
                File.Delete(TRIGGER_FLAG);
                BuildAll();
            };
        }
    }

    [MenuItem("Tools/Experimental/Build NewHorseRider Test Scene")]
    public static void BuildAll()
    {
        if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
        {
            File.WriteAllText(TRIGGER_FLAG, "1");
            EditorApplication.isPlaying = false;
            Debug.Log("[NewHorseRiderSetup] Exiting Play Mode before rebuilding...");
            return;
        }

        Debug.Log("=== [NewHorseRiderSetup] Building Isolated Animated Horse + Rider + Reins Test Scene (v2) ===");

        // 1. Ensure normal maps & subtle ground motion-reference grid texture
        EnsureNormalMap(HORSE_NORMAL_PATH);
        EnsureNormalMap(RIDER_NORMAL_PATH);
        EnsureGroundGridTexture();

        // 2. Load both experimental FBX models
        var horseFbx = AssetDatabase.LoadAssetAtPath<GameObject>(HORSE_FBX_PATH);
        var riderFbx = AssetDatabase.LoadAssetAtPath<GameObject>(RIDER_FBX_PATH);
        if (horseFbx == null || riderFbx == null)
        {
            Debug.LogError("[NewHorseRiderSetup] Missing experimental Horse or Rider FBX!");
            return;
        }

        // 3. Build URP Lit materials
        var horseMat   = CreateOrUpdateMaterial(HORSE_MAT_PATH, HORSE_ALBEDO_PATH, HORSE_NORMAL_PATH, Color.white, 0.25f, 0f);
        var riderMat   = CreateOrUpdateMaterial(RIDER_MAT_PATH, RIDER_ALBEDO_PATH, RIDER_NORMAL_PATH, Color.white, 0.20f, 0f);
        var groundMat  = CreateOrUpdateMaterial(GROUND_MAT_PATH, GROUND_TEX_PATH, null, Color.white, 0.12f, 0f);
        var reinsMat   = CreateOrUpdateMaterial(REINS_MAT_PATH, null, null, new Color(0.28f, 0.14f, 0.06f, 1f), 0.22f, 0.0f);
        var bitRingMat = CreateOrUpdateMaterial(BITRING_MAT_PATH, null, null, new Color(0.24f, 0.22f, 0.20f, 1f), 0.50f, 0.75f);

        groundMat.SetTextureScale("_BaseMap", new Vector2(120f, 120f));
        groundMat.SetTextureScale("_MainTex", new Vector2(120f, 120f));
        EditorUtility.SetDirty(groundMat);

        // 4. Open/create clean isolated scene
        Scene activeScene = SceneManager.GetActiveScene();
        bool openDirectly = !activeScene.isDirty || activeScene.path == SCENE_PATH;

        Scene scene = EditorSceneManager.NewScene(
            NewSceneSetup.EmptyScene,
            openDirectly ? NewSceneMode.Single : NewSceneMode.Additive);

        if (!openDirectly)
            SceneManager.SetActiveScene(scene);

        // 5. Large flat ground plane (500m x 500m)
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "GroundPlane";
        ground.transform.position = Vector3.zero;
        ground.transform.rotation = Quaternion.identity;
        ground.transform.localScale = new Vector3(50f, 1f, 50f);
        ground.GetComponent<MeshRenderer>().sharedMaterial = groundMat;

        // 6. Lighting
        var keyLightGo = new GameObject("Directional Light (Key)");
        var keyLight = keyLightGo.AddComponent<Light>();
        keyLight.type = LightType.Directional;
        keyLight.intensity = 1.6f;
        keyLight.color = new Color(1.0f, 0.97f, 0.92f);
        keyLight.shadows = LightShadows.Soft;
        keyLightGo.transform.rotation = Quaternion.Euler(42f, -35f, 0f);

        var fillLightGo = new GameObject("Directional Light (Fill)");
        var fillLight = fillLightGo.AddComponent<Light>();
        fillLight.type = LightType.Directional;
        fillLight.intensity = 0.65f;
        fillLight.color = new Color(0.82f, 0.90f, 1.0f);
        fillLight.shadows = LightShadows.None;
        fillLightGo.transform.rotation = Quaternion.Euler(25f, 145f, 0f);

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor     = new Color(0.60f, 0.72f, 0.88f);
        RenderSettings.ambientEquatorColor = new Color(0.65f, 0.65f, 0.60f);
        RenderSettings.ambientGroundColor  = new Color(0.32f, 0.36f, 0.28f);

        // 7. Assemble NewHorse_With_Rider at world origin (0, 0, 0)
        var root = new GameObject("NewHorse_With_Rider");
        root.transform.position = Vector3.zero;
        root.transform.rotation = Quaternion.identity;
        root.transform.localScale = Vector3.one;

        // --- Horse ---
        const float HORSE_SCALE = 1.15f;
        var horse = (GameObject)PrefabUtility.InstantiatePrefab(horseFbx);
        horse.name = "NewHorse_Model";
        horse.transform.SetParent(root.transform, false);
        horse.transform.localPosition = Vector3.zero;
        horse.transform.localRotation = Quaternion.identity;
        horse.transform.localScale    = Vector3.one * HORSE_SCALE;

        foreach (var anim in horse.GetComponentsInChildren<Animator>(true))
            Object.DestroyImmediate(anim);

        ApplyMaterialToAll(horse, horseMat);
        EnableAlwaysUpdateSkinnedMeshes(horse);

        Bounds exactHorseBounds = ComputeBakedVertexBounds(horse);
        if (Mathf.Abs(exactHorseBounds.min.y) > 0.002f)
        {
            horse.transform.localPosition += new Vector3(0f, -exactHorseBounds.min.y, 0f);
        }

        // --- Rider ---
        const float RIDER_SCALE = 0.92f;
        var rider = (GameObject)PrefabUtility.InstantiatePrefab(riderFbx);
        rider.name = "NewRider_Model";
        rider.transform.SetParent(root.transform, false);
        rider.transform.localPosition = Vector3.zero;
        rider.transform.localRotation = Quaternion.identity;
        rider.transform.localScale    = Vector3.one * RIDER_SCALE;

        foreach (var anim in rider.GetComponentsInChildren<Animator>(true))
            Object.DestroyImmediate(anim);

        ApplyMaterialToAll(rider, riderMat);
        EnableAlwaysUpdateSkinnedMeshes(rider);
        PoseRiderSeatedExact(rider);

        Transform hips = FindChildContains(rider.transform, "Hips");
        Vector3 targetHipsWorld = new Vector3(-0.025f, 1.48f, -0.03f);
        if (hips != null)
            rider.transform.position += (targetHipsWorld - hips.position);

        // --- Lightweight 3D Kyrgyz Leather Reins + Bridle Mouth Anchors ---
        var reins = SetupKyrgyzReins(root, horse, rider, reinsMat, bitRingMat);

        // --- Attach Procedural Horse & Rider Animation Controller ---
        var horseAnim = root.AddComponent<ExperimentalHorseAnimator>();
        horseAnim.horseModelRoot = horse.transform;
        horseAnim.riderModelRoot = rider.transform;
        horseAnim.reinsController = reins;
        horseAnim.currentGait = ExperimentalHorseAnimator.GaitState.Idle;
        horseAnim.enableForwardMovement = true;

        // Build initial bind-pose reins geometry so reins look right immediately in Edit Mode too
        reins.UpdateReinsNow();

        // 8. Save Prefab (clean bind/seated pose)
        Directory.CreateDirectory(Path.GetDirectoryName(PREFAB_PATH));
        PrefabUtility.SaveAsPrefabAssetAndConnect(
            root, PREFAB_PATH, InteractionMode.AutomatedAction, out bool prefabOk);
        Debug.Log($"[NewHorseRiderSetup] Saved Prefab: {PREFAB_PATH} (ok={prefabOk})");

        // 9. Main Camera with ExperimentalFollowCamera
        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.55f, 0.72f, 0.90f, 1f);
        cam.fieldOfView = 38f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 300f;
        camGo.AddComponent<AudioListener>();

        var followCam = camGo.AddComponent<ExperimentalFollowCamera>();
        followCam.target = root.transform;
        followCam.viewIndex = 0;
        followCam.SnapNow();

        // 10. Save Scene in clean default Idle pose
        Directory.CreateDirectory(Path.GetDirectoryName(SCENE_PATH));
        bool sceneSaved = EditorSceneManager.SaveScene(scene, SCENE_PATH);
        AssetDatabase.SaveAssets();
        Debug.Log($"[NewHorseRiderSetup] Saved Scene: {SCENE_PATH} (ok={sceneSaved})");

        // 11. Render full visual verification suite (Idle, Head-Turn, Walk, Gallop, Front Reins, Close-Up)
        RenderAnimationVerificationShots(horseAnim, reins, cam);

        // Restore exact clean prefab pose & camera, rebuild Edit-Mode reins, then re-save clean scene
        PrefabUtility.RevertPrefabInstance(root, InteractionMode.AutomatedAction);
        var cleanReins = root.GetComponentInChildren<ExperimentalHorseReins>(true);
        if (cleanReins != null) cleanReins.UpdateReinsNow();

        followCam.target = root.transform;
        followCam.viewIndex = 0;
        followCam.SnapNow();
        EditorSceneManager.SaveScene(scene, SCENE_PATH);

        // 12. Frame in Scene View
        Selection.activeGameObject = root;
        if (SceneView.lastActiveSceneView != null)
        {
            Bounds totalBounds = ComputeBakedVertexBounds(horse);
            totalBounds.Encapsulate(ComputeBakedVertexBounds(rider));
            SceneView.lastActiveSceneView.Frame(totalBounds, false);
            SceneView.lastActiveSceneView.Repaint();
        }

        if (!openDirectly)
            EditorSceneManager.CloseScene(scene, true);

        Debug.Log("=== [NewHorseRiderSetup] V2 BUILD & VERIFICATION DONE ===");
    }

    /// <summary>
    /// Computes exact left & right horse mouth-corner coordinates from the actual horse mesh
    /// around Bone_054 (muzzle), parents anchors + subtle forged-iron bit rings to Bone_029 (Head),
    /// parents hand anchors to rider's LeftHand & RightHand, and attaches ExperimentalHorseReins.
    /// </summary>
    private static ExperimentalHorseReins SetupKyrgyzReins(
        GameObject root, GameObject horse, GameObject rider, Material reinsMat, Material bitRingMat)
    {
        Transform headBone   = FindChildExactOrSuffix(horse.transform, "Bone_029") ?? horse.transform;
        Transform muzzleBone = FindChildExactOrSuffix(horse.transform, "Bone_054") ?? headBone;

        // Compute exact left/right mouth corner world positions from horse muzzle vertices
        Vector3 muzzlePos = muzzleBone.position;
        Vector3 mouthLeftWorld, mouthRightWorld;
        ComputeExactMouthCorners(horse, muzzlePos, out mouthLeftWorld, out mouthRightWorld);

        Debug.Log($"[NewHorseRiderSetup] Exact Mouth Bit Anchors: L={mouthLeftWorld}, R={mouthRightWorld} (muzzleBone={muzzlePos})");

        // Parent mouth anchors to Bone_029 (Head) so they track head & neck motion with zero drift
        var mouthL = new GameObject("ReinAnchor_MouthLeft");
        mouthL.transform.SetParent(headBone, false);
        mouthL.transform.position = mouthLeftWorld;
        mouthL.transform.rotation = Quaternion.identity;

        var mouthR = new GameObject("ReinAnchor_MouthRight");
        mouthR.transform.SetParent(headBone, false);
        mouthR.transform.position = mouthRightWorld;
        mouthR.transform.rotation = Quaternion.identity;

        // Subtle traditional Kyrgyz forged-iron bit rings at mouth corners
        CreateSubtleBitRing(mouthL.transform, bitRingMat);
        CreateSubtleBitRing(mouthR.transform, bitRingMat);
        // Clean up unused noseband asset if left over from earlier iteration
        string oldNoseband = "Assets/Characters/Experimental/KyrgyzNoseband_Mesh.asset";
        if (AssetDatabase.LoadAssetAtPath<Mesh>(oldNoseband) != null) AssetDatabase.DeleteAsset(oldNoseband);

        // Rider hand anchors parented to LeftHand & RightHand (offset slightly into palm grip center)
        Transform lHand = FindChildExactOrSuffix(rider.transform, "LeftHand")  ?? FindChildContains(rider.transform, "LeftForeArm");
        Transform rHand = FindChildExactOrSuffix(rider.transform, "RightHand") ?? FindChildContains(rider.transform, "RightForeArm");

        var handL = new GameObject("ReinAnchor_HandLeft");
        handL.transform.SetParent(lHand, false);
        handL.transform.position = lHand.position + new Vector3(0.015f, -0.02f, 0.045f);

        var handR = new GameObject("ReinAnchor_HandRight");
        handR.transform.SetParent(rHand, false);
        handR.transform.position = rHand.position + new Vector3(-0.015f, -0.02f, 0.045f);

        Debug.Log($"[NewHorseRiderSetup] Rider Hand Anchors: L={handL.transform.position}, R={handR.transform.position}");

        // Lightweight 3D procedural reins GameObject
        var reinsGo = new GameObject("KyrgyzReins_3D");
        reinsGo.transform.SetParent(root.transform, false);
        reinsGo.transform.localPosition = Vector3.zero;
        reinsGo.transform.localRotation = Quaternion.identity;

        var mf = reinsGo.AddComponent<MeshFilter>();
        var mr = reinsGo.AddComponent<MeshRenderer>();
        mr.sharedMaterial = reinsMat;
        mr.shadowCastingMode = ShadowCastingMode.On;
        mr.receiveShadows = true;

        var reins = reinsGo.AddComponent<ExperimentalHorseReins>();
        reins.mouthLeftAnchor  = mouthL.transform;
        reins.mouthRightAnchor = mouthR.transform;
        reins.handLeftAnchor   = handL.transform;
        reins.handRightAnchor  = handR.transform;
        reins.horseRoot        = root.transform;
        reins.reinRadius       = 0.0075f;
        reins.slackAllowance   = 0.045f;
        reins.minSag           = 0.028f;
        reins.maxSag           = 0.120f;
        reins.neckClearanceOut = 0.045f;
        reins.handLoopSag      = 0.050f;

        return reins;
    }

    private static void ComputeExactMouthCorners(GameObject horse, Vector3 muzzleBoneWorld, out Vector3 mouthLeft, out Vector3 mouthRight)
    {
        // Sample actual horse mesh vertices around the mouth corner slice (slightly behind muzzle tip, lower jaw height)
        float targetZ = muzzleBoneWorld.z - 0.015f;
        float targetY = muzzleBoneWorld.y - 0.035f;

        float minX = float.MaxValue;
        float maxX = float.MinValue;
        int hits = 0;

        foreach (var smr in horse.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            Mesh baked = new Mesh();
            smr.BakeMesh(baked, true);
            var verts = baked.vertices;
            // Apply full world transform (Note: BakeMesh(true) on root scale may not include parent scale; transform properly)
            Matrix4x4 m = smr.transform.localToWorldMatrix;
            // Detect whether BakeMesh already scaled vertices by comparing height to 1.8m
            float maxLocalY = 0f;
            for (int i = 0; i < verts.Length; i++) if (verts[i].y > maxLocalY) maxLocalY = verts[i].y;
            bool alreadyScaled = maxLocalY > 1.85f;
            if (alreadyScaled)
                m = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);

            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 wp = m.MultiplyPoint3x4(verts[i]);
                if (Mathf.Abs(wp.z - targetZ) < 0.035f && Mathf.Abs(wp.y - targetY) < 0.045f)
                {
                    if (wp.x < minX) minX = wp.x;
                    if (wp.x > maxX) maxX = wp.x;
                    hits++;
                }
            }
            Object.DestroyImmediate(baked);
        }

        if (hits >= 4)
        {
            // Place bit rings cleanly right at outer surface of left (-X) and right (+X) lips (+1.2cm clearance)
            mouthLeft  = new Vector3(minX - 0.012f, targetY, targetZ);
            mouthRight = new Vector3(maxX + 0.012f, targetY, targetZ);
        }
        else
        {
            mouthLeft  = muzzleBoneWorld + new Vector3(-0.075f, -0.035f, -0.015f);
            mouthRight = muzzleBoneWorld + new Vector3( 0.075f, -0.035f, -0.015f);
        }
    }

    private static void CreateSubtleBitRing(Transform anchor, Material mat)
    {
        // Tiny flattened dark-iron disc/ring (12 tris, ultra-lightweight) representing a horse snaffle bit ring
        var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        ring.name = "BitRing";
        Object.DestroyImmediate(ring.GetComponent<Collider>());
        ring.transform.SetParent(anchor, false);
        ring.transform.localPosition = Vector3.zero;
        ring.transform.localRotation = Quaternion.Euler(0f, 0f, 90f); // flat against cheek
        ring.transform.localScale    = new Vector3(0.024f, 0.004f, 0.024f);
        ring.GetComponent<MeshRenderer>().sharedMaterial = mat;
    }

    private static void CreateSubtleLeatherNoseband(Transform headBone, Vector3 mouthL, Vector3 mouthR, Material leatherMat)
    {
        // Lightweight curved leather cavesson/noseband wrapping over bridge of muzzle between the two bit rings
        // (Only ~96 triangles, static child of Bone_029 so zero per-frame CPU cost!)
        var go = new GameObject("BridleNoseband_Leather");
        go.transform.SetParent(headBone, false);
        go.transform.position = Vector3.zero;
        go.transform.rotation = Quaternion.identity;

        var mf = go.AddComponent<MeshFilter>();
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = leatherMat;

        const int SEGS = 12;
        const int SIDES = 6;
        float radius = 0.007f;

        Vector3 mid = (mouthL + mouthR) * 0.5f;
        Vector3 halfSpan = (mouthR - mouthL) * 0.5f;
        float width = halfSpan.magnitude;

        // Build closed elliptical strap around the muzzle bridge (slightly above/back of mouth corners)
        Vector3 center = mid + new Vector3(0f, 0.055f, -0.025f);
        Vector3 rightDir = halfSpan.normalized;
        Vector3 upDir = new Vector3(0f, 0.85f, -0.52f).normalized; // angled perpendicular to muzzle bridge
        // Re-orthogonalize
        Vector3 fwdDir = Vector3.Cross(rightDir, upDir).normalized;
        upDir = Vector3.Cross(fwdDir, rightDir).normalized;

        Vector3[] ringPts = new Vector3[SEGS + 1];
        for (int i = 0; i <= SEGS; i++)
        {
            float a = (i / (float)SEGS) * Mathf.PI * 2f;
            Vector3 wp = center
                + rightDir * (Mathf.Cos(a) * (width * 0.96f))
                + upDir    * (Mathf.Sin(a) * 0.072f);
            ringPts[i] = go.transform.InverseTransformPoint(wp);
        }

        int ringV = SIDES + 1;
        Vector3[] verts = new Vector3[(SEGS + 1) * ringV];
        Vector3[] norms = new Vector3[verts.Length];
        int[] tris = new int[SEGS * SIDES * 6];

        int vc = 0;
        for (int i = 0; i <= SEGS; i++)
        {
            Vector3 prevP = ringPts[i == 0 ? SEGS - 1 : i - 1];
            Vector3 nextP = ringPts[i == SEGS ? 1 : i + 1];
            Vector3 tang = (nextP - prevP).normalized;
            Vector3 nrm = Vector3.Cross(tang, go.transform.InverseTransformDirection(fwdDir)).normalized;
            Vector3 bin = Vector3.Cross(tang, nrm).normalized;

            for (int s = 0; s <= SIDES; s++)
            {
                float ang = (s / (float)SIDES) * Mathf.PI * 2f;
                Vector3 dir = Mathf.Cos(ang) * nrm + Mathf.Sin(ang) * bin;
                verts[vc] = ringPts[i] + dir * radius;
                norms[vc] = dir;
                vc++;
            }
        }

        int tc = 0;
        for (int i = 0; i < SEGS; i++)
        {
            int r0 = i * ringV;
            int r1 = (i + 1) * ringV;
            for (int s = 0; s < SIDES; s++)
            {
                tris[tc++] = r0 + s;
                tris[tc++] = r1 + s;
                tris[tc++] = r0 + s + 1;
                tris[tc++] = r0 + s + 1;
                tris[tc++] = r1 + s;
                tris[tc++] = r1 + s + 1;
            }
        }

        var mesh = new Mesh { name = "KyrgyzNoseband_Mesh" };
        mesh.vertices = verts;
        mesh.normals = norms;
        mesh.triangles = tris;
        mesh.RecalculateBounds();
        mf.sharedMesh = mesh;

        // Also save noseband mesh as sub-asset / asset so prefab keeps it cleanly
        string nosebandAssetPath = "Assets/Characters/Experimental/KyrgyzNoseband_Mesh.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(nosebandAssetPath);
        if (existing != null) AssetDatabase.DeleteAsset(nosebandAssetPath);
        AssetDatabase.CreateAsset(mesh, nosebandAssetPath);
        mf.sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(nosebandAssetPath);
    }

    private static void RenderAnimationVerificationShots(ExperimentalHorseAnimator anim, ExperimentalHorseReins reins, Camera cam)
    {
        Directory.CreateDirectory(SCREENSHOT_DIR);
        anim.InitializeRig();
        reins.CaptureRestLengthsIfNeeded();

        // 1. IDLE (3/4 front-left - reins relaxed drape)
        anim.EvaluatePoseAt(ExperimentalHorseAnimator.GaitState.Idle, 0.0f);
        cam.transform.position = new Vector3(-3.6f, 1.75f, 3.2f);
        cam.transform.LookAt(new Vector3(0f, 1.25f, 0.10f));
        SaveCameraShot(cam, Path.Combine(SCREENSHOT_DIR, "01_idle_34.png"));

        // 2. IDLE with head turned (phase 0.85 -> peak head yaw look!) to verify reins track head movement
        anim.EvaluatePoseAt(ExperimentalHorseAnimator.GaitState.Idle, 0.82f);
        cam.transform.position = new Vector3(-2.6f, 1.80f, 2.4f);
        cam.transform.LookAt(new Vector3(0f, 1.50f, 0.45f));
        SaveCameraShot(cam, Path.Combine(SCREENSHOT_DIR, "02_idle_headturn_reins.png"));

        // 3. WALK side profile
        anim.EvaluatePoseAt(ExperimentalHorseAnimator.GaitState.Walk, 0.55f);
        cam.transform.position = new Vector3(-4.5f, 1.25f, 0.0f);
        cam.transform.LookAt(new Vector3(0f, 1.15f, 0.0f));
        SaveCameraShot(cam, Path.Combine(SCREENSHOT_DIR, "03_walk_side.png"));

        // 4. GALLOP side extended (compare rear-leg extension & buttock vs baseline!)
        anim.EvaluatePoseAt(ExperimentalHorseAnimator.GaitState.Gallop, 0.15f);
        cam.transform.position = new Vector3(-4.7f, 1.30f, 0.0f);
        cam.transform.LookAt(new Vector3(0f, 1.20f, 0.0f));
        SaveCameraShot(cam, Path.Combine(SCREENSHOT_DIR, "04_gallop_side_extended.png"));

        // 5. GALLOP side gathered (compare rear-leg gathered & hock vs baseline!)
        anim.EvaluatePoseAt(ExperimentalHorseAnimator.GaitState.Gallop, 0.65f);
        cam.transform.position = new Vector3(-4.7f, 1.30f, 0.0f);
        cam.transform.LookAt(new Vector3(0f, 1.20f, 0.0f));
        SaveCameraShot(cam, Path.Combine(SCREENSHOT_DIR, "05_gallop_side_gathered.png"));

        // 6. GALLOP 3/4 view (checks rear legs, rider crouch, and taut reins!)
        anim.EvaluatePoseAt(ExperimentalHorseAnimator.GaitState.Gallop, 0.40f);
        cam.transform.position = new Vector3(-3.3f, 1.70f, 2.7f);
        cam.transform.LookAt(new Vector3(0f, 1.25f, 0.05f));
        SaveCameraShot(cam, Path.Combine(SCREENSHOT_DIR, "06_gallop_34.png"));

        // 7. FRONT view (checks both reins clear neck/mane symmetrically and meet mouth cleanly)
        anim.EvaluatePoseAt(ExperimentalHorseAnimator.GaitState.Idle, 0.0f);
        cam.transform.position = new Vector3(0.0f, 1.65f, 3.6f);
        cam.transform.LookAt(new Vector3(0f, 1.45f, 0.25f));
        SaveCameraShot(cam, Path.Combine(SCREENSHOT_DIR, "07_reins_front.png"));

        // 8. RIDER & REINS CLOSE-UP (side-3/4 close-up on mouth bit rings -> leather reins -> rider hands)
        anim.EvaluatePoseAt(ExperimentalHorseAnimator.GaitState.Idle, 0.0f);
        cam.transform.position = new Vector3(-1.95f, 1.75f, 1.25f);
        cam.transform.LookAt(new Vector3(0f, 1.55f, 0.45f));
        SaveCameraShot(cam, Path.Combine(SCREENSHOT_DIR, "08_reins_rider_closeup.png"));
    }

    private static void PoseRiderSeatedExact(GameObject rider)
    {
        Transform hips      = FindChildContains(rider.transform, "Hips");
        Transform spine     = FindChildExactOrSuffix(rider.transform, "Spine");
        Transform spine1    = FindChildExactOrSuffix(rider.transform, "Spine1");

        Transform lUpLeg    = FindChildContains(rider.transform, "LeftUpLeg");
        Transform lLeg      = FindChildContains(rider.transform, "LeftLeg");
        Transform lFoot     = FindChildContains(rider.transform, "LeftFoot");
        Transform lToe      = FindChildContains(rider.transform, "LeftToeBase");

        Transform rUpLeg    = FindChildContains(rider.transform, "RightUpLeg");
        Transform rLeg      = FindChildContains(rider.transform, "RightLeg");
        Transform rFoot     = FindChildContains(rider.transform, "RightFoot");
        Transform rToe      = FindChildContains(rider.transform, "RightToeBase");

        Transform lArm      = FindChildExactOrSuffix(rider.transform, "LeftArm");
        Transform lForeArm  = FindChildContains(rider.transform, "LeftForeArm");
        Transform lHand     = FindChildExactOrSuffix(rider.transform, "LeftHand");

        Transform rArm      = FindChildExactOrSuffix(rider.transform, "RightArm");
        Transform rForeArm  = FindChildContains(rider.transform, "RightForeArm");
        Transform rHand     = FindChildExactOrSuffix(rider.transform, "RightHand");

        if (spine != null)  spine.Rotate(Vector3.right, 5f, Space.World);
        if (spine1 != null) spine1.Rotate(Vector3.right, 4f, Space.World);

        float lSide = (lUpLeg != null && hips != null) ? Mathf.Sign(lUpLeg.position.x - hips.position.x) : -1f;
        float rSide = (rUpLeg != null && hips != null) ? Mathf.Sign(rUpLeg.position.x - hips.position.x) :  1f;

        AimBoneSegment(lUpLeg, lLeg, new Vector3(lSide * 0.52f, -0.70f, 0.49f));
        AimBoneSegment(lLeg, lFoot, new Vector3(-lSide * 0.08f, -0.97f, -0.22f));
        AimBoneSegment(lFoot, lToe, new Vector3(lSide * 0.15f, 0.08f, 0.98f));

        AimBoneSegment(rUpLeg, rLeg, new Vector3(rSide * 0.52f, -0.70f, 0.49f));
        AimBoneSegment(rLeg, rFoot, new Vector3(-rSide * 0.08f, -0.97f, -0.22f));
        AimBoneSegment(rFoot, rToe, new Vector3(rSide * 0.15f, 0.08f, 0.98f));

        AimBoneSegment(lArm, lForeArm, new Vector3(lSide * 0.22f, -0.95f, 0.22f));
        AimBoneSegment(lForeArm, lHand, new Vector3(-lSide * 0.28f, -0.45f, 0.85f));

        AimBoneSegment(rArm, rForeArm, new Vector3(rSide * 0.22f, -0.95f, 0.22f));
        AimBoneSegment(rForeArm, rHand, new Vector3(-rSide * 0.28f, -0.45f, 0.85f));
    }

    private static void AimBoneSegment(Transform bone, Transform childBone, Vector3 desiredWorldDir)
    {
        if (bone == null || childBone == null) return;
        Vector3 currentDir = (childBone.position - bone.position).normalized;
        if (currentDir.sqrMagnitude < 1e-6f) return;
        Quaternion delta = Quaternion.FromToRotation(currentDir, desiredWorldDir.normalized);
        bone.rotation = delta * bone.rotation;
    }

    private static void EnsureGroundGridTexture()
    {
        if (File.Exists(GROUND_TEX_PATH)) return;
        Directory.CreateDirectory(Path.GetDirectoryName(GROUND_TEX_PATH));
        int sz = 256;
        var tex = new Texture2D(sz, sz, TextureFormat.RGB24, false);
        Color cLight = new Color(0.41f, 0.53f, 0.32f);
        Color cDark  = new Color(0.36f, 0.48f, 0.28f);
        Color cLine  = new Color(0.32f, 0.43f, 0.24f);
        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                bool checker = ((x < sz / 2) ^ (y < sz / 2));
                bool border = (x < 3 || y < 3 || Mathf.Abs(x - sz / 2) < 2 || Mathf.Abs(y - sz / 2) < 2);
                tex.SetPixel(x, y, border ? cLine : (checker ? cLight : cDark));
            }
        }
        tex.Apply();
        File.WriteAllBytes(GROUND_TEX_PATH, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(GROUND_TEX_PATH, ImportAssetOptions.ForceSynchronousImport);
    }

    private static void SaveCameraShot(Camera cam, string outPath)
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

        File.WriteAllBytes(outPath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        Debug.Log("[NewHorseRiderSetup] Saved v2 preview: " + outPath);
    }

    private static void EnsureNormalMap(string path)
    {
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp != null && imp.textureType != TextureImporterType.NormalMap)
        {
            imp.textureType = TextureImporterType.NormalMap;
            imp.SaveAndReimport();
        }
    }

    private static Material CreateOrUpdateMaterial(string matPath, string albedoPath, string normalPath, Color baseColor, float smoothness, float metallic)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");

        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, matPath);
        }
        else
        {
            mat.shader = shader;
        }

        mat.SetColor("_BaseColor", baseColor);
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetFloat("_Metallic", metallic);

        if (!string.IsNullOrEmpty(albedoPath))
        {
            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
            if (albedo != null)
            {
                mat.SetTexture("_BaseMap", albedo);
                mat.SetTexture("_MainTex", albedo);
            }
        }
        if (!string.IsNullOrEmpty(normalPath))
        {
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
            if (normal != null)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.SetFloat("_BumpScale", 1.0f);
                mat.EnableKeyword("_NORMALMAP");
            }
        }

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void ApplyMaterialToAll(GameObject root, Material mat)
    {
        if (mat == null) return;
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            var mats = new Material[r.sharedMaterials.Length > 0 ? r.sharedMaterials.Length : 1];
            for (int i = 0; i < mats.Length; i++) mats[i] = mat;
            r.sharedMaterials = mats;
        }
    }

    private static void EnableAlwaysUpdateSkinnedMeshes(GameObject root)
    {
        foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            smr.updateWhenOffscreen = true;
            smr.forceMatrixRecalculationPerRender = true;
        }
    }

    private static Bounds ComputeBakedVertexBounds(GameObject go)
    {
        bool hasAny = false;
        Bounds total = new Bounds(go.transform.position, Vector3.zero);

        foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            Mesh baked = new Mesh();
            smr.BakeMesh(baked, true);
            var verts = baked.vertices;
            Matrix4x4 m = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 wp = m.MultiplyPoint3x4(verts[i]);
                if (!hasAny) { total = new Bounds(wp, Vector3.zero); hasAny = true; }
                else total.Encapsulate(wp);
            }
            Object.DestroyImmediate(baked);
        }
        return total;
    }

    private static Transform FindChildContains(Transform root, string part)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name.Contains(part)) return t;
        return null;
    }

    private static Transform FindChildExactOrSuffix(Transform root, string suffix)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == suffix || t.name.EndsWith(":" + suffix)) return t;
        return null;
    }
}
