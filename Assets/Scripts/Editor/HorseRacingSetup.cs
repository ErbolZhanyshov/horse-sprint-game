using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace KyrgyzHorseRace.Editor
{
    public static class HorseRacingSetup
    {
        private const string ScenePath = "Assets/Scenes/KyrgyzHorseRace.unity";
        private const string ModelPath = "Assets/Horse/Model/Horse.FBX";
        private const string TexturePath = "Assets/Horse/Textures/Horse_D.png";
        private const string MaterialPath = "Assets/Horse/Materials/M_Horse.mat";
        private const string ControllerPath = "Assets/Horse/Horse_Animator.controller";
        private const string PrefabPath = "Assets/Horse/Prefabs/Player_Horse.prefab";

        private const string IdleFbxPath = "Assets/Horse/Animation/Horse_Idle.fbx";
        private const string WalkFbxPath = "Assets/Horse/Animation/Horse_Walk.fbx";
        private const string RunFbxPath = "Assets/Horse/Animation/Horse_Run.fbx";

        [MenuItem("KyrgyzHorseRace/Setup Horse Racing System")]
        public static void SetupCompleteSystem()
        {
            Debug.Log("[HorseRacingSetup] Starting complete setup of Horse Racing System...");

            // 1. Create or verify Horse Material
            Material horseMat = SetupHorseMaterial();

            // 2. Create or verify Animator Controller with Blend Tree
            AnimatorController animController = SetupAnimatorController();

            // 3. Create or update Player Horse Prefab
            GameObject horsePrefab = SetupPlayerHorsePrefab(horseMat, animController);

            // 4. Setup Scene KyrgyzHorseRace
            SetupScene(horsePrefab);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[HorseRacingSetup] Horse Racing System setup complete successfully!");
        }

        private static Material SetupHorseMaterial()
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");

            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, MaterialPath);
            }
            else
            {
                if (mat.shader != shader) mat.shader = shader;
            }

            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            }

            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.25f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.0f);

            EditorUtility.SetDirty(mat);
            Debug.Log($"[HorseRacingSetup] Material prepared at {MaterialPath}");
            return mat;
        }

        private static AnimationClip ExtractClipFromFbx(string fbxPath)
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            foreach (var a in assets)
            {
                if (a is AnimationClip clip && !clip.name.Contains("__preview__"))
                {
                    return clip;
                }
            }
            return null;
        }

        private static AnimatorController SetupAnimatorController()
        {
            AnimationClip idleClip = ExtractClipFromFbx(IdleFbxPath);
            AnimationClip walkClip = ExtractClipFromFbx(WalkFbxPath);
            AnimationClip runClip = ExtractClipFromFbx(RunFbxPath);

            Debug.Log($"[HorseRacingSetup] Clips loaded: Idle={idleClip?.name}, Walk={walkClip?.name}, Run={runClip?.name}");

            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            }

            // Ensure parameters exist
            if (!controller.parameters.Any(p => p.name == "Speed"))
            {
                controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            }
            if (!controller.parameters.Any(p => p.name == "Horizontal"))
            {
                controller.AddParameter("Horizontal", AnimatorControllerParameterType.Float);
            }

            // Setup Base Layer State Machine
            var rootStateMachine = controller.layers[0].stateMachine;

            // Clear old states
            var states = rootStateMachine.states;
            foreach (var s in states)
            {
                rootStateMachine.RemoveState(s.state);
            }

            // Create Locomotion 1D Blend Tree State
            BlendTree blendTree;
            var locomotionState = controller.CreateBlendTreeInController("Locomotion", out blendTree);
            blendTree.blendType = BlendTreeType.Simple1D;
            blendTree.blendParameter = "Speed";

            if (idleClip != null) blendTree.AddChild(idleClip, 0.0f);
            if (walkClip != null) blendTree.AddChild(walkClip, 1.0f);
            if (runClip != null) blendTree.AddChild(runClip, 2.0f);

            rootStateMachine.defaultState = locomotionState;

            EditorUtility.SetDirty(controller);
            Debug.Log($"[HorseRacingSetup] AnimatorController created with BlendTree at {ControllerPath}");
            return controller;
        }

        private static GameObject SetupPlayerHorsePrefab(Material horseMat, AnimatorController animController)
        {
            GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (modelAsset == null)
            {
                Debug.LogError($"[HorseRacingSetup] Model asset not found at {ModelPath}!");
                return null;
            }

            // Instantiate temporary instance to build the prefab
            GameObject horseGo = Object.Instantiate(modelAsset);
            horseGo.name = "Player_Horse";

            // Uniform scale 1.35x for realistic racehorse proportions
            horseGo.transform.localScale = new Vector3(1.35f, 1.35f, 1.35f);

            // Assign Material to SkinnedMeshRenderer
            var renderers = horseGo.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (var smr in renderers)
            {
                smr.sharedMaterial = horseMat;
                smr.receiveShadows = true;
                smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }

            // Ensure MeshRenderers also have material if any
            var meshRenderers = horseGo.GetComponentsInChildren<MeshRenderer>(true);
            foreach (var mr in meshRenderers)
            {
                mr.sharedMaterial = horseMat;
            }

            // Animator setup
            Avatar horseAvatar = null;
            var subAssets = AssetDatabase.LoadAllAssetsAtPath(ModelPath);
            foreach (var a in subAssets)
            {
                if (a is Avatar av) { horseAvatar = av; break; }
            }

            var animator = horseGo.GetComponent<Animator>();
            if (animator == null) animator = horseGo.AddComponent<Animator>();
            animator.runtimeAnimatorController = animController;
            animator.avatar = horseAvatar;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // Capsule Collider for track collision and bounds
            var collider = horseGo.GetComponent<CapsuleCollider>();
            if (collider == null) collider = horseGo.AddComponent<CapsuleCollider>();
            collider.center = new Vector3(0f, 0.85f, 0.1f);
            collider.radius = 0.45f;
            collider.height = 1.9f;
            collider.direction = 2; // Z-axis

            // Horse Controller
            var controller = horseGo.GetComponent<HorseController>();
            if (controller == null) controller = horseGo.AddComponent<HorseController>();
            controller.maxGallopSpeed = 18.5f;
            controller.walkSpeed = 6.0f;
            controller.acceleration = 8.5f;
            controller.brakeDeceleration = 14.0f;
            controller.coastDeceleration = 3.5f;
            controller.baseTurnRate = 58.0f;
            controller.enforceTrackBounds = true;
            controller.maxTrackLateralDistance = 7.6f;
            controller.groundOffset = 0.02f;

            // Save as Prefab
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(horseGo, PrefabPath);
            Object.DestroyImmediate(horseGo);

            Debug.Log($"[HorseRacingSetup] Player_Horse Prefab saved at {PrefabPath}");
            return prefab;
        }

        private static void SetupScene(GameObject horsePrefab)
        {
            var activeScene = SceneManager.GetActiveScene();
            if (activeScene.path != ScenePath)
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            // 1. Spawn or find Player_Horse
            GameObject horseInstance = GameObject.Find("Player_Horse");
            if (horseInstance != null)
            {
                Object.DestroyImmediate(horseInstance);
            }
            horseInstance = (GameObject)PrefabUtility.InstantiatePrefab(horsePrefab);
            horseInstance.name = "Player_Horse";

            // Position at start box (Z = -6.0m)
            var controller = horseInstance.GetComponent<HorseController>();
            if (controller != null)
            {
                controller.PlaceAtTrackPosition(-6.0f, 0f);
            }
            else
            {
                float xTrack = (-6.0f / 40.0f) * -12.0f; // 1.80m
                float angleTrack = Mathf.Atan2(12.0f, 40.0f) * Mathf.Rad2Deg;
                horseInstance.transform.position = new Vector3(xTrack, 0.05f, -6.0f);
                horseInstance.transform.rotation = Quaternion.Euler(0f, angleTrack, 0f);
            }

            // 2. Setup Main Camera
            Camera mainCam = Camera.main;
            if (mainCam == null)
            {
                var camGo = GameObject.Find("Main Camera");
                if (camGo != null) mainCam = camGo.GetComponent<Camera>();
            }

            if (mainCam != null)
            {
                // Disable CinematicCameraPreview so it doesn't fight the racing camera
                var previewScript = mainCam.GetComponent<CinematicCameraPreview>();
                if (previewScript != null)
                {
                    previewScript.enabled = false;
                }

                var racingCam = mainCam.GetComponent<HorseRacingCamera>();
                if (racingCam == null) racingCam = mainCam.gameObject.AddComponent<HorseRacingCamera>();

                racingCam.target = horseInstance.transform;
                racingCam.horseController = controller;
                racingCam.distance = 5.8f;
                racingCam.height = 2.3f;
                racingCam.lookAtHeightOffset = 1.4f;
                racingCam.lookAheadDistance = 4.0f;
                racingCam.positionSmoothTime = 0.12f;
                racingCam.rotationSmoothSpeed = 6.0f;
                racingCam.baseFOV = 48.0f;
                racingCam.gallopFOV = 58.0f;

                racingCam.SnapToTarget();
                EditorUtility.SetDirty(mainCam.gameObject);
                Debug.Log("[HorseRacingSetup] Main Camera configured with HorseRacingCamera.");
            }

            // 3. Setup Race Manager
            GameObject raceManagerGo = GameObject.Find("RaceManager");
            if (raceManagerGo == null)
            {
                raceManagerGo = new GameObject("RaceManager");
            }

            var raceManager = raceManagerGo.GetComponent<HorseRaceManager>();
            if (raceManager == null) raceManager = raceManagerGo.AddComponent<HorseRaceManager>();

            raceManager.horse = controller;
            raceManager.raceCamera = mainCam;
            raceManager.startLineZ = 0.0f;
            raceManager.finishLineZ = 120.0f;
            raceManager.spawnZ = -6.0f;
            raceManager.countdownDuration = 3.0f;

            EditorUtility.SetDirty(raceManagerGo);
            Debug.Log("[HorseRacingSetup] RaceManager configured in scene.");

            // Mark scene dirty and save
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            Debug.Log("[HorseRacingSetup] KyrgyzHorseRace.unity saved successfully.");
        }
    }
}
