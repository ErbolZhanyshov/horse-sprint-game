using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

/// <summary>
/// Read-only Editor visual capture helper for comparing OLD vs NEW Gallop
/// in Assets/KyrgyzWorld/Scenes/NewHorseRider_Test.unity.
/// Steps one shot per Editor frame so Unity 6 updates native SkinnedMeshRenderer skinning cleanly.
/// Does NOT modify the scene or any prefabs.
/// </summary>
[InitializeOnLoad]
public static class CaptureExperimentalGallopComparison
{
    private const string SCENE_PATH   = "Assets/KyrgyzWorld/Scenes/NewHorseRider_Test.unity";
    private const string TRIGGER_FILE = "/tmp/run_gallop_compare.txt";

    private struct ShotSpec
    {
        public string fileName;
        public ExperimentalHorseAnimator.GaitState gait;
        public float phase;
        public Vector3 camPos;
        public Vector3 camLook;
    }

    private static readonly ShotSpec[] Shots =
    {
        new ShotSpec { fileName = "side_gallop_drive.png",       gait = ExperimentalHorseAnimator.GaitState.Gallop, phase = 0.22f, camPos = new Vector3(-4.6f, 1.25f,  0.0f), camLook = new Vector3(0f, 1.15f, -0.05f) },
        new ShotSpec { fileName = "side_gallop_recovery.png",    gait = ExperimentalHorseAnimator.GaitState.Gallop, phase = 0.58f, camPos = new Vector3(-4.6f, 1.25f,  0.0f), camLook = new Vector3(0f, 1.15f, -0.05f) },
        new ShotSpec { fileName = "threequarter_gallop.png",     gait = ExperimentalHorseAnimator.GaitState.Gallop, phase = 0.38f, camPos = new Vector3(-3.3f, 1.65f,  2.7f), camLook = new Vector3(0f, 1.20f,  0.00f) },
        new ShotSpec { fileName = "rearside_gallop_drive.png",   gait = ExperimentalHorseAnimator.GaitState.Gallop, phase = 0.22f, camPos = new Vector3(-2.8f, 1.40f, -2.9f), camLook = new Vector3(0f, 1.05f, -0.25f) },
        new ShotSpec { fileName = "rearside_gallop_recovery.png",gait = ExperimentalHorseAnimator.GaitState.Gallop, phase = 0.65f, camPos = new Vector3(-2.8f, 1.40f, -2.9f), camLook = new Vector3(0f, 1.05f, -0.25f) },
        new ShotSpec { fileName = "sanity_idle.png",             gait = ExperimentalHorseAnimator.GaitState.Idle,   phase = 0.00f, camPos = new Vector3(-3.6f, 1.75f,  3.2f), camLook = new Vector3(0f, 1.20f,  0.05f) },
        new ShotSpec { fileName = "sanity_walk.png",             gait = ExperimentalHorseAnimator.GaitState.Walk,   phase = 0.55f, camPos = new Vector3(-4.5f, 1.25f,  0.0f), camLook = new Vector3(0f, 1.15f,  0.00f) },
    };

    private static string _outDir;
    private static int _shotIndex = -1;
    private static int _waitTicks;
    private static GameObject _origGo;
    private static GameObject _previewGo;
    private static ExperimentalHorseAnimator _previewAnim;
    private static Camera _cam;
    private static Vector3 _origCamPos;
    private static Quaternion _origCamRot;

    static CaptureExperimentalGallopComparison()
    {
        if (File.Exists(TRIGGER_FILE))
        {
            EditorApplication.delayCall += () =>
            {
                if (!File.Exists(TRIGGER_FILE)) return;
                string outDir = File.ReadAllText(TRIGGER_FILE).Trim();
                File.Delete(TRIGGER_FILE);
                if (!string.IsNullOrEmpty(outDir))
                    StartCapture(outDir);
            };
        }
    }

    public static void StartCapture(string outDir)
    {
        if (EditorApplication.isPlaying)
        {
            EditorApplication.isPlaying = false;
            return;
        }

        if (SceneManager.GetActiveScene().path != SCENE_PATH)
        {
            if (SceneManager.GetActiveScene().isDirty)
            {
                Debug.LogWarning("[GallopCompare] Active scene is dirty; aborting capture.");
                return;
            }
            EditorSceneManager.OpenScene(SCENE_PATH, OpenSceneMode.Single);
        }

        var anim = Object.FindAnyObjectByType<ExperimentalHorseAnimator>();
        _cam = Camera.main ?? Object.FindAnyObjectByType<Camera>();
        if (anim == null || _cam == null)
        {
            Debug.LogError("[GallopCompare] Missing ExperimentalHorseAnimator or Camera.");
            return;
        }

        _outDir = outDir;
        Directory.CreateDirectory(_outDir);

        _origCamPos = _cam.transform.position;
        _origCamRot = _cam.transform.rotation;

        _origGo = anim.gameObject;
        _origGo.SetActive(false);

        var prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Experimental/NewHorse_With_Rider.prefab");
        _previewGo = (GameObject)PrefabUtility.InstantiatePrefab(prefabAsset);
        _previewGo.transform.position = Vector3.zero;
        _previewGo.transform.rotation = Quaternion.identity;
        _previewAnim = _previewGo.GetComponent<ExperimentalHorseAnimator>();

        foreach (var smr in _previewGo.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            smr.updateWhenOffscreen = true;
            smr.forceMatrixRecalculationPerRender = true;
        }
        _previewAnim.InitializeRig();

        _shotIndex = 0;
        _waitTicks = 0;
        ApplyShotPose(Shots[0]);
        EditorApplication.update += StepCapture;
    }

    private static void ApplyShotPose(ShotSpec s)
    {
        _previewAnim.EvaluatePoseAt(s.gait, s.phase);
        _cam.transform.position = s.camPos;
        _cam.transform.LookAt(s.camLook);
        SceneView.RepaintAll();
    }

    private static void StepCapture()
    {
        // Wait 2 editor ticks so Unity's native skinning pipeline flushes bone transforms cleanly
        _waitTicks++;
        if (_waitTicks < 2)
        {
            EditorApplication.QueuePlayerLoopUpdate();
            return;
        }

        SaveShot(_cam, Path.Combine(_outDir, Shots[_shotIndex].fileName));
        _shotIndex++;
        _waitTicks = 0;

        if (_shotIndex < Shots.Length)
        {
            ApplyShotPose(Shots[_shotIndex]);
            EditorApplication.QueuePlayerLoopUpdate();
        }
        else
        {
            EditorApplication.update -= StepCapture;
            if (_previewGo != null) Object.DestroyImmediate(_previewGo);
            if (_origGo != null) _origGo.SetActive(true);
            if (_cam != null)
            {
                _cam.transform.position = _origCamPos;
                _cam.transform.rotation = _origCamRot;
            }
            Debug.Log("[GallopCompare] Captured all " + Shots.Length + " native-skinned comparison shots to: " + _outDir);
        }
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
