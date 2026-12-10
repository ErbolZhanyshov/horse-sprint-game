using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using KyrgyzHorseRace;

/// <summary>
/// Cleanly replaces the old horse/rider instance in the Main Racing Scene
/// (Assets/KyrgyzWorld/Scenes/KyrgyzWorld_HorseRider_Track_Test.unity) with our
/// approved Assets/Characters/Experimental/NewHorse_With_Rider.prefab.
///
/// STRICTLY PRESERVES:
///   - All environment objects (mountains, terrain, racetrack, gates, flags, trees, grass, lighting, sky)
///   - Existing Main Camera (KyrgyzRacingCamera settings preserved!)
///   - Existing UI & Controls (KyrgyzRacingTestUI + KyrgyzHorseMovementController keys 1/2/3/C/R)
///   - Original horse prefab asset (untouched!)
/// </summary>
[InitializeOnLoad]
public static class IntegrateNewHorseIntoMainRace
{
    private const string MAIN_RACE_SCENE = "Assets/KyrgyzWorld/Scenes/KyrgyzWorld_HorseRider_Track_Test.unity";
    private const string NEW_HORSE_PREFAB = "Assets/Characters/Experimental/NewHorse_With_Rider.prefab";
    private const string TRIGGER_FLAG = "/tmp/run_main_race_integrate.flag";
    private const string VERIFY_DIR = "/Users/bozui/.gemini/antigravity/brain/4306de6b-3087-4034-b5c8-a2283375414a/scratch/main_race_verify";

    private struct VerifyShot
    {
        public string fileName;
        public ExperimentalHorseAnimator.GaitState gait;
        public float phase;
        public CameraViewMode camMode;
        public bool useCustomCam;
        public Vector3 customOffset;
        public Vector3 customLookOffset;
    }

    private static readonly VerifyShot[] Shots =
    {
        // 1. Exact Main Race Game View (Chase Camera) — IDLE at Start Line
        new VerifyShot { fileName = "01_mainrace_idle_chase.png",   gait = ExperimentalHorseAnimator.GaitState.Idle,   phase = 0.00f, camMode = CameraViewMode.Chase, useCustomCam = false },
        // 2. Exact Main Race Game View (Side Camera) — IDLE at Start Line (ground contact & reins)
        new VerifyShot { fileName = "02_mainrace_idle_side.png",    gait = ExperimentalHorseAnimator.GaitState.Idle,   phase = 0.00f, camMode = CameraViewMode.Side,  useCustomCam = false },
        // 3. Exact Main Race Game View (Side Camera) — WALK
        new VerifyShot { fileName = "03_mainrace_walk_side.png",    gait = ExperimentalHorseAnimator.GaitState.Walk,   phase = 0.55f, camMode = CameraViewMode.Side,  useCustomCam = false },
        // 4. Exact Main Race Game View (Chase Camera) — GALLOP
        new VerifyShot { fileName = "04_mainrace_gallop_chase.png", gait = ExperimentalHorseAnimator.GaitState.Gallop, phase = 0.22f, camMode = CameraViewMode.Chase, useCustomCam = false },
        // 5. Exact Main Race Game View (Side Camera) — GALLOP (hind legs + reins + track)
        new VerifyShot { fileName = "05_mainrace_gallop_side.png",  gait = ExperimentalHorseAnimator.GaitState.Gallop, phase = 0.22f, camMode = CameraViewMode.Side,  useCustomCam = false },
        // 6. Close-Up of Rider, Saddle, and Reins inside Main Racing Scene
        new VerifyShot { fileName = "06_mainrace_closeup_reins.png",gait = ExperimentalHorseAnimator.GaitState.Idle,   phase = 0.00f, camMode = CameraViewMode.Side,  useCustomCam = true, customOffset = new Vector3(-2.1f, 1.75f, 1.35f), customLookOffset = new Vector3(0f, 1.50f, 0.40f) },
    };

    private static int _shotIdx;
    private static int _ticks;
    private static GameObject _realHorse;
    private static GameObject _previewHorse;
    private static ExperimentalHorseAnimator _previewAnim;
    private static Camera _mainCam;
    private static KyrgyzRacingCamera _racingCam;

    static IntegrateNewHorseIntoMainRace()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredEditMode && File.Exists(TRIGGER_FLAG))
            {
                EditorApplication.delayCall += () =>
                {
                    if (!File.Exists(TRIGGER_FLAG)) return;
                    File.Delete(TRIGGER_FLAG);
                    ReplaceHorseAndVerify();
                };
            }
        };

        if (File.Exists(TRIGGER_FLAG))
        {
            EditorApplication.delayCall += () =>
            {
                if (!File.Exists(TRIGGER_FLAG)) return;
                File.Delete(TRIGGER_FLAG);
                ReplaceHorseAndVerify();
            };
        }
    }

    [MenuItem("Tools/Experimental/Integrate New Horse Into Main Race Scene")]
    public static void ReplaceHorseAndVerify()
    {
        if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
        {
            File.WriteAllText(TRIGGER_FLAG, "1");
            EditorApplication.isPlaying = false;
            return;
        }

        Debug.Log("=== [MainRaceIntegrate] Opening Main Racing Scene ===");
        Scene scene = EditorSceneManager.OpenScene(MAIN_RACE_SCENE, OpenSceneMode.Single);

        // 1. Locate & record old horse transform, then remove old horse(s) cleanly
        Vector3 targetPos = new Vector3(0f, 0f, 5.0f);
        Quaternion targetRot = Quaternion.identity;

        string[] oldNames = { "KyrgyzHorse_With_Rider_Master", "Player_Horse", "NewHorse_With_Rider" };
        int removedCount = 0;
        foreach (string nm in oldNames)
        {
            GameObject existing;
            while ((existing = GameObject.Find(nm)) != null)
            {
                if (nm == "KyrgyzHorse_With_Rider_Master")
                {
                    targetPos = existing.transform.position;
                    targetRot = existing.transform.rotation;
                    Debug.Log($"[MainRaceIntegrate] Found old horse '{nm}' at pos={targetPos}, rot={targetRot.eulerAngles}, scale={existing.transform.localScale}");
                }
                Object.DestroyImmediate(existing);
                removedCount++;
                Debug.Log($"[MainRaceIntegrate] Removed old instance: {nm}");
            }
        }
        Debug.Log($"[MainRaceIntegrate] Removed {removedCount} old horse instance(s).");

        // 2. Sample exact track ground height at (targetPos.x, targetPos.z) so hooves rest flush on track
        float trackY = SampleTrackHeight(targetPos.x, targetPos.z, targetPos.y);
        targetPos.y = trackY;
        Debug.Log($"[MainRaceIntegrate] Track surface height at ({targetPos.x:F2}, {targetPos.z:F2}) = {trackY:F4}");

        // 3. Instantiate our approved NewHorse_With_Rider prefab at the exact start line position
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(NEW_HORSE_PREFAB);
        if (prefab == null)
        {
            Debug.LogError("[MainRaceIntegrate] Missing approved prefab at: " + NEW_HORSE_PREFAB);
            return;
        }

        GameObject newHorse = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        newHorse.name = "NewHorse_With_Rider";
        newHorse.transform.position = targetPos;
        newHorse.transform.rotation = targetRot;
        newHorse.transform.localScale = Vector3.one;

        // Ensure procedural animator is in external control mode (driven by main-race controller, starts in Idle)
        var procAnim = newHorse.GetComponent<ExperimentalHorseAnimator>();
        if (procAnim != null)
        {
            procAnim.externalControlMode = true;
            procAnim.enableForwardMovement = false;
            procAnim.currentGait = ExperimentalHorseAnimator.GaitState.Idle;
        }

        // Ensure reins geometry is up to date in Edit Mode at start position
        var reins = newHorse.GetComponentInChildren<ExperimentalHorseReins>(true);
        if (reins != null)
        {
            reins.UpdateReinsNow();
        }

        // 4. Attach existing Main Race KyrgyzHorseMovementController (exact main-race settings, starts Idle)
        var moveCtrl = newHorse.GetComponent<KyrgyzHorseMovementController>();
        if (moveCtrl == null) moveCtrl = newHorse.AddComponent<KyrgyzHorseMovementController>();
        moveCtrl.currentState = HorseMovementState.Idle;
        moveCtrl.currentSpeed = 0f;
        moveCtrl.walkSpeed = 2.4f;
        moveCtrl.gallopSpeed = 14.0f;
        moveCtrl.acceleration = 8.0f;
        moveCtrl.gaitBlendSpeed = 7.0f;
        moveCtrl.trackStartX = targetPos.x;
        moveCtrl.trackStartZ = targetPos.z;
        moveCtrl.trackFinishZ = 230.0f;
        moveCtrl.minX = -3.0f;
        moveCtrl.maxX = 3.0f;
        moveCtrl.horseAnimator = null;
        moveCtrl.riderAnimator = null;

        // 5. Attach lightweight bridge connecting KyrgyzHorseMovementController -> ExperimentalHorseAnimator
        var bridge = newHorse.GetComponent<KyrgyzExperimentalHorseBridge>();
        if (bridge == null) bridge = newHorse.AddComponent<KyrgyzExperimentalHorseBridge>();
        bridge.movementController = moveCtrl;
        bridge.proceduralAnimator = procAnim;

        // 6. Wire existing Main Camera (KyrgyzRacingCamera) & UI (KyrgyzRacingTestUI) — preserve ALL settings!
        _mainCam = Camera.main ?? Object.FindAnyObjectByType<Camera>();
        if (_mainCam != null)
        {
            _racingCam = _mainCam.GetComponent<KyrgyzRacingCamera>();
            if (_racingCam != null)
            {
                _racingCam.target = newHorse.transform;
                _racingCam.currentMode = CameraViewMode.Chase;
                _racingCam.SnapToTarget();
                Debug.Log($"[MainRaceIntegrate] Preserved Main KyrgyzRacingCamera (chaseOffset={_racingCam.chaseOffset}, sideOffset={_racingCam.sideOffset}) -> target=NewHorse_With_Rider");
            }

            var testUi = _mainCam.GetComponent<KyrgyzRacingTestUI>();
            if (testUi != null)
            {
                testUi.horseController = moveCtrl;
                testUi.racingCamera = _racingCam;
                Debug.Log("[MainRaceIntegrate] Wired KyrgyzRacingTestUI -> NewHorse_With_Rider's KyrgyzHorseMovementController");
            }
        }

        // Ensure no auto-running playmode runner exists in scene
        foreach (var runner in Object.FindObjectsByType<KyrgyzTrackPlayModeRunner>(FindObjectsSortMode.None))
        {
            runner.autoRunOnStart = false;
        }

        // 7. Save Main Racing Scene cleanly
        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene, MAIN_RACE_SCENE);
        AssetDatabase.SaveAssets();
        Debug.Log($"[MainRaceIntegrate] Saved Main Racing Scene: {MAIN_RACE_SCENE} (ok={saved})");

        // 8. Select & frame in Scene View
        Selection.activeGameObject = newHorse;
        if (SceneView.lastActiveSceneView != null)
        {
            SceneView.lastActiveSceneView.Frame(new Bounds(targetPos + new Vector3(0f, 1.25f, 0f), new Vector3(2.2f, 2.5f, 2.5f)), false);
        }

        // 9. Capture native-skinned Game View verification screenshots inside the actual Main Racing Scene!
        BeginVerificationCapture(newHorse, prefab, targetPos, targetRot);
    }

    private static float SampleTrackHeight(float x, float z, float fallbackY)
    {
        // Check physics colliders (track mesh / terrain collider) downward from y=10
        if (Physics.Raycast(new Vector3(x, 10f, z), Vector3.down, out RaycastHit hit, 30f))
        {
            Debug.Log($"[MainRaceIntegrate] Raycast hit '{hit.collider.name}' at y={hit.point.y:F4}");
            return hit.point.y;
        }
        // Fallback to active terrain height
        if (Terrain.activeTerrain != null)
        {
            float th = Terrain.activeTerrain.SampleHeight(new Vector3(x, 0f, z)) + Terrain.activeTerrain.transform.position.y;
            Debug.Log($"[MainRaceIntegrate] Terrain.SampleHeight = {th:F4}");
            return th;
        }
        return fallbackY;
    }

    private static void BeginVerificationCapture(GameObject realHorse, GameObject prefab, Vector3 pos, Quaternion rot)
    {
        if (_mainCam == null) return;
        Directory.CreateDirectory(VERIFY_DIR);

        _realHorse = realHorse;
        _realHorse.SetActive(false);

        _previewHorse = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        _previewHorse.transform.position = pos;
        _previewHorse.transform.rotation = rot;
        _previewHorse.transform.localScale = Vector3.one;
        _previewAnim = _previewHorse.GetComponent<ExperimentalHorseAnimator>();
        foreach (var smr in _previewHorse.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            smr.updateWhenOffscreen = true;
            smr.forceMatrixRecalculationPerRender = true;
        }
        _previewAnim.InitializeRig();

        _shotIdx = 0;
        _ticks = 0;
        ApplyVerifyShot(Shots[0]);
        EditorApplication.update += StepVerifyCapture;
    }

    private static void ApplyVerifyShot(VerifyShot s)
    {
        _previewAnim.EvaluatePoseAt(s.gait, s.phase);
        if (s.useCustomCam)
        {
            Vector3 p = _previewHorse.transform.position + _previewHorse.transform.TransformDirection(s.customOffset);
            Vector3 l = _previewHorse.transform.position + _previewHorse.transform.TransformDirection(s.customLookOffset);
            _mainCam.transform.position = p;
            _mainCam.transform.LookAt(l);
        }
        else if (_racingCam != null)
        {
            _racingCam.target = _previewHorse.transform;
            _racingCam.SetMode(s.camMode);
            _racingCam.SnapToTarget();
        }
        SceneView.RepaintAll();
    }

    private static void StepVerifyCapture()
    {
        _ticks++;
        if (_ticks < 2)
        {
            EditorApplication.QueuePlayerLoopUpdate();
            return;
        }

        SaveCamShot(_mainCam, Path.Combine(VERIFY_DIR, Shots[_shotIdx].fileName));
        _shotIdx++;
        _ticks = 0;

        if (_shotIdx < Shots.Length)
        {
            ApplyVerifyShot(Shots[_shotIdx]);
            EditorApplication.QueuePlayerLoopUpdate();
        }
        else
        {
            EditorApplication.update -= StepVerifyCapture;
            if (_previewHorse != null) Object.DestroyImmediate(_previewHorse);
            if (_realHorse != null)
            {
                _realHorse.SetActive(true);
                if (_racingCam != null)
                {
                    _racingCam.target = _realHorse.transform;
                    _racingCam.SetMode(CameraViewMode.Chase);
                    _racingCam.SnapToTarget();
                }
                Selection.activeGameObject = _realHorse;
            }
            // Re-save cleanly so camera is snapped to real horse in Chase mode
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), MAIN_RACE_SCENE);
            Debug.Log("[MainRaceIntegrate] ALL 6 MAIN-RACE GAME VIEW VERIFICATION SHOTS CAPTURED!");
        }
    }

    private static void SaveCamShot(Camera cam, string path)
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
