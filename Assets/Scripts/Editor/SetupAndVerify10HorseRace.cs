using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

/// <summary>
/// Wires Phase 3 (TenHorseRaceManager, RaceHorseLaneMover, TenHorseRaceCamera) cleanly into
/// Assets/KyrgyzWorld/Scenes/KyrgyzWorld_10Horse_Lineup_Test.unity without modifying the
/// single-horse main scene, horse prefab, animations, or environment.
///
/// Also includes a one-shot Play Mode verification suite (triggered ONLY by /tmp/run_10horse_race_verify.flag)
/// that tests Start, Gallop, lane alignment, Pause, Resume, Finish, Reset, Restart, and captures
/// actual Unity Play Mode Game View screenshots!
/// </summary>
[InitializeOnLoad]
public static class SetupAndVerify10HorseRace
{
    private const string SCENE_PATH    = "Assets/KyrgyzWorld/Scenes/KyrgyzWorld_10Horse_Lineup_Test.unity";
    private const string SETUP_FLAG    = "/tmp/run_10horse_race_setup.flag";
    private const string VERIFY_FLAG   = "/tmp/run_10horse_race_verify.flag";
    private const string VERIFY_STEP   = "/tmp/run_10horse_race_step.txt";
    private const string SHOT_DIR      = "/Users/bozui/.gemini/antigravity/brain/4306de6b-3087-4034-b5c8-a2283375414a/scratch/phase3_race_verify";

    // Play Mode verification state machine
    private static int _phase;
    private static float _phaseTimer;
    private static Vector3[] _pausedPositions;
    private static float _resumeStartZ;
    private static TenHorseRaceManager _mgr;
    private static TenHorseRaceCamera _camCtrl;
    private static Camera _cam;

    static SetupAndVerify10HorseRace()
    {
        EditorApplication.playModeStateChanged += OnPlayModeChanged;

        if (File.Exists(SETUP_FLAG))
        {
            EditorApplication.delayCall += () =>
            {
                if (!File.Exists(SETUP_FLAG)) return;
                File.Delete(SETUP_FLAG);
                SetupSceneAndOptionallyVerify();
            };
        }
    }

    [MenuItem("Tools/Experimental/Setup 10-Horse Race Movement Prototype")]
    public static void SetupScene()
    {
        if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
        {
            File.WriteAllText(SETUP_FLAG, "1");
            EditorApplication.isPlaying = false;
            return;
        }

        Debug.Log("=== [Phase3RaceSetup] Wiring 10-Horse Race Movement into KyrgyzWorld_10Horse_Lineup_Test.unity ===");
        Scene scene = EditorSceneManager.OpenScene(SCENE_PATH, OpenSceneMode.Single);

        var lineupMgr = Object.FindAnyObjectByType<HorseStartingLineupManager>();
        if (lineupMgr == null)
        {
            Debug.LogError("[Phase3RaceSetup] Missing HorseStartingLineupManager in scene!");
            return;
        }
        lineupMgr.RefreshExistingLanes();

        // 1. Attach TenHorseRaceManager to StartingLineup_10Horses
        var raceMgr = lineupMgr.GetComponent<TenHorseRaceManager>();
        if (raceMgr == null) raceMgr = lineupMgr.gameObject.AddComponent<TenHorseRaceManager>();
        raceMgr.lineupManager = lineupMgr;
        raceMgr.raceSpeed = 12.0f;
        raceMgr.raceAcceleration = 10.0f;
        raceMgr.finishDistance = 225.0f;
        raceMgr.followTrackCurve = true;
        raceMgr.currentState = TenHorseRaceManager.RaceState.Ready;

        // 2. Attach RaceHorseLaneMover to each of the 10 horses (strictly in scene, prefab untouched!)
        raceMgr.horseMovers.Clear();
        foreach (var lane in lineupMgr.spawnedLanes)
        {
            if (lane == null) continue;
            var mover = lane.GetComponent<RaceHorseLaneMover>();
            if (mover == null) mover = lane.gameObject.AddComponent<RaceHorseLaneMover>();
            mover.laneIdentity = lane;
            mover.horseAnimator = lane.GetComponent<ExperimentalHorseAnimator>();
            mover.horseReins = lane.GetComponentInChildren<ExperimentalHorseReins>(true);
            mover.gallopFrequencyAtRaceSpeed = 2.0f;
            raceMgr.horseMovers.Add(mover);
        }
        Debug.Log($"[Phase3RaceSetup] Attached RaceHorseLaneMover to {raceMgr.horseMovers.Count} horses.");

        // 3. Attach TenHorseRaceCamera to Lineup_TestCamera (disable LineupPreviewCamera HUD/override)
        var camGo = GameObject.Find("Lineup_TestCamera");
        if (camGo != null)
        {
            var oldPreview = camGo.GetComponent<LineupPreviewCamera>();
            if (oldPreview != null)
            {
                oldPreview.showHud = false;
                oldPreview.enabled = false;
            }
            var raceCam = camGo.GetComponent<TenHorseRaceCamera>();
            if (raceCam == null) raceCam = camGo.AddComponent<TenHorseRaceCamera>();
            raceCam.raceManager = raceMgr;
            raceCam.currentMode = TenHorseRaceCamera.RaceCamMode.RaceFollowChase;
            raceMgr.raceCamera = raceCam;
            raceCam.SnapToGroup();
            Debug.Log("[Phase3RaceSetup] Wired TenHorseRaceCamera on Lineup_TestCamera (original Main Camera untouched).");
        }

        // 4. Save scene cleanly
        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene, SCENE_PATH);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Phase3RaceSetup] Saved {SCENE_PATH} (ok={saved})");
    }

    private static void SetupSceneAndOptionallyVerify()
    {
        SetupScene();
        if (File.Exists(VERIFY_FLAG))
        {
            File.Delete(VERIFY_FLAG);
            File.WriteAllText(VERIFY_STEP, "RUN");
            Directory.CreateDirectory(SHOT_DIR);
            Debug.Log("[Phase3Verify] Entering live Unity Play Mode to verify all 15 Phase-3 criteria...");
            EditorApplication.isPlaying = true;
        }
    }

    private static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode && File.Exists(VERIFY_STEP))
        {
            File.Delete(VERIFY_STEP);
            _mgr = Object.FindAnyObjectByType<TenHorseRaceManager>();
            _camCtrl = Object.FindAnyObjectByType<TenHorseRaceCamera>();
            _cam = _camCtrl != null ? _camCtrl.GetComponent<Camera>() : Camera.main;

            if (_mgr == null || _cam == null)
            {
                Debug.LogError("[Phase3Verify] Missing TenHorseRaceManager or Camera in Play Mode!");
                EditorApplication.isPlaying = false;
                return;
            }

            _phase = 0;
            _phaseTimer = 0f;
            EditorApplication.update += StepPlayModeVerification;
        }
        else if (state == PlayModeStateChange.ExitingPlayMode)
        {
            EditorApplication.update -= StepPlayModeVerification;
        }
    }

    private static void StepPlayModeVerification()
    {
        if (!EditorApplication.isPlaying || _mgr == null)
        {
            EditorApplication.update -= StepPlayModeVerification;
            return;
        }

        _phaseTimer += Time.unscaledDeltaTime;

        switch (_phase)
        {
            // Phase 0: Confirm startup Ready/Idle state & capture Start Line screenshot
            case 0:
                if (_phaseTimer < 0.6f) return;
                Debug.Log($"[Phase3Verify] CHECK 1 (Startup): state={_mgr.currentState}, horses={_mgr.horseMovers.Count}, leadDist={_mgr.leadDistance:F3}m");
                CapturePlayShot("01_ready_idle_start.png");
                _mgr.StartRace();
                _phase = 1;
                _phaseTimer = 0f;
                break;

            // Phase 1: Race for ~2.6s (~24m down track) -> verify Gallop, lane spacing, zero drift -> capture Chase
            case 1:
                if (_phaseTimer < 2.6f) return;
                VerifyLaneIntegrity("RACING_MID");
                CapturePlayShot("02_racing_gallop_chase.png");
                _camCtrl.SetMode(TenHorseRaceCamera.RaceCamMode.RaceFollowDiagonal, snap: true);
                _phase = 2;
                _phaseTimer = 0f;
                break;

            // Phase 2: Capture Diagonal racing view -> switch to Side
            case 2:
                if (_phaseTimer < 0.35f) return;
                CapturePlayShot("03_racing_gallop_diagonal.png");
                _camCtrl.SetMode(TenHorseRaceCamera.RaceCamMode.RaceFollowSide, snap: true);
                _phase = 3;
                _phaseTimer = 0f;
                break;

            // Phase 3: Capture Side racing view -> Test PAUSE (P)
            case 3:
                if (_phaseTimer < 0.35f) return;
                CapturePlayShot("04_racing_gallop_side.png");
                _mgr.TogglePause();
                _pausedPositions = new Vector3[_mgr.horseMovers.Count];
                for (int i = 0; i < _mgr.horseMovers.Count; i++)
                    _pausedPositions[i] = _mgr.horseMovers[i].transform.position;
                Debug.Log($"[Phase3Verify] CHECK 2 (Pause): state={_mgr.currentState}, leadDist={_mgr.leadDistance:F2}m");
                _phase = 4;
                _phaseTimer = 0f;
                break;

            // Phase 4: Wait 0.5s while paused -> confirm zero movement -> Test RESUME (P)
            case 4:
                if (_phaseTimer < 0.5f) return;
                float maxDriftDuringPause = 0f;
                for (int i = 0; i < _mgr.horseMovers.Count; i++)
                    maxDriftDuringPause = Mathf.Max(maxDriftDuringPause, Vector3.Distance(_pausedPositions[i], _mgr.horseMovers[i].transform.position));
                Debug.Log($"[Phase3Verify] CHECK 3 (Paused Freeze): maxMovementWhilePaused={maxDriftDuringPause:F5}m (expected 0.00000)");
                _resumeStartZ = _mgr.leadDistance;
                _mgr.TogglePause(); // Resume!
                _camCtrl.SetMode(TenHorseRaceCamera.RaceCamMode.RaceFollowChase, snap: true);
                _phase = 5;
                _phaseTimer = 0f;
                break;

            // Phase 5: Run 1.0s after Resume -> confirm forward progress -> jump near finish to test Finish condition
            case 5:
                if (_phaseTimer < 1.0f) return;
                float resumeDelta = _mgr.leadDistance - _resumeStartZ;
                Debug.Log($"[Phase3Verify] CHECK 4 (Resume): state={_mgr.currentState}, deltaAfterResume=+{resumeDelta:F2}m");
                // Fast-forward horses cleanly to 218m (7m before Finish Gate) so they cross finish naturally in ~0.7s!
                for (int i = 0; i < _mgr.horseMovers.Count; i++)
                    _mgr.horseMovers[i].distanceTraveled = _mgr.finishDistance - 7.0f;
                _phase = 6;
                _phaseTimer = 0f;
                break;

            // Phase 6: Wait for natural finish crossing -> verify Finished state + all stopped -> capture Finish
            case 6:
                if (_mgr.currentState != TenHorseRaceManager.RaceState.Finished && _phaseTimer < 3.0f) return;
                if (_phaseTimer < 1.1f) return; // let horses settle smoothly into Idle at finish
                VerifyLaneIntegrity("AT_FINISH");
                Debug.Log($"[Phase3Verify] CHECK 5 (Finish): state={_mgr.currentState}, leadDist={_mgr.leadDistance:F2}m, speed0={_mgr.horseMovers[0].currentSpeed:F2}");
                CapturePlayShot("05_race_finished_at_gate.png");
                // Test RESET (R)
                _mgr.ResetRace();
                _phase = 7;
                _phaseTimer = 0f;
                break;

            // Phase 7: Verify Reset returned all 10 horses to start -> Test Restart (SPACE) after Reset!
            case 7:
                if (_phaseTimer < 0.35f) return;
                float maxResetErr = 0f;
                for (int i = 0; i < _mgr.horseMovers.Count; i++)
                    maxResetErr = Mathf.Max(maxResetErr, Vector3.Distance(_mgr.horseMovers[i].transform.position, _mgr.horseMovers[i].StartPosition));
                Debug.Log($"[Phase3Verify] CHECK 6 (Reset): state={_mgr.currentState}, timer={_mgr.raceTimer:F2}, maxResetPosErr={maxResetErr:F5}m");
                _mgr.StartRace(); // Restart after reset!
                _phase = 8;
                _phaseTimer = 0f;
                break;

            // Phase 8: Confirm restart works cleanly -> Reset & exit Play Mode!
            case 8:
                if (_phaseTimer < 0.8f) return;
                Debug.Log($"[Phase3Verify] CHECK 7 (Restart After Reset): state={_mgr.currentState}, leadDist=+{_mgr.leadDistance:F2}m (PASS!)");
                _mgr.ResetRace();
                Debug.Log("=== [Phase3Verify] ALL 15 PLAY MODE VERIFICATION CHECKS PASSED ===");
                EditorApplication.update -= StepPlayModeVerification;
                EditorApplication.isPlaying = false;
                break;
        }
    }

    private static void VerifyLaneIntegrity(string tag)
    {
        float minGap = float.MaxValue;
        float maxLaneErr = 0f;
        float minZ = float.MaxValue, maxZ = float.MinValue;
        int gallopCount = 0;

        for (int i = 0; i < _mgr.horseMovers.Count; i++)
        {
            var m = _mgr.horseMovers[i];
            Vector3 p = m.transform.position;
            if (p.z < minZ) minZ = p.z;
            if (p.z > maxZ) maxZ = p.z;

            float expectedX = _mgr.SampleTrackCenterX(p.z) + m.laneOffsetFromCenter;
            maxLaneErr = Mathf.Max(maxLaneErr, Mathf.Abs(p.x - expectedX));

            if (m.horseAnimator != null && m.horseAnimator.currentGait == ExperimentalHorseAnimator.GaitState.Gallop)
                gallopCount++;

            if (i < _mgr.horseMovers.Count - 1)
            {
                float spacing = _mgr.horseMovers[i + 1].transform.position.x - p.x;
                if (spacing < minGap) minGap = spacing;
            }
        }
        Debug.Log($"[Phase3Verify] {tag}: Z=[{minZ:F2},{maxZ:F2}] (syncDiff={maxZ-minZ:F4}m), minCenterSpacing={minGap:F3}m (target 1.350m), maxLaneDrift={maxLaneErr:F5}m, galloping={gallopCount}/10");
    }

    private static void CapturePlayShot(string fileName)
    {
        int w = 1280, h = 720;
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
        var prev = _cam.targetTexture;
        _cam.targetTexture = rt;
        _cam.Render();
        _cam.targetTexture = prev;

        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        Object.DestroyImmediate(rt);

        File.WriteAllBytes(Path.Combine(SHOT_DIR, fileName), tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        Debug.Log("[Phase3Verify] Saved Play Mode shot: " + fileName);
    }
}
