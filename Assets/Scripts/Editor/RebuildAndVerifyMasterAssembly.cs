using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace KyrgyzHorseRace.Editor
{
    public static class RebuildAndVerifyMasterAssembly
    {
        public const string HorsePrefabPath = "Assets/ithappy/Animals_FREE/Prefabs/Horse_001.prefab";
        public const string HorseFbxPath = "Assets/ithappy/Animals_FREE/Meshes/Horse_001.fbx";
        public const string HorseControllerPath = "Assets/ithappy/Animals_FREE/Animations/Animation_Controllers/Horse.controller";
        
        public const string SaddleFbxPath = "Assets/Horse/Model/Kyrgyz_Saddle_Equipment.fbx";
        public const string BridleFbxPath = "Assets/Horse/Model/Kyrgyz_Bridle_MeshyHorse.fbx";
        
        public const string RiderFbxPath = "Assets/Characters/KyrgyzRider/NewMixamoRider/Kyrgyz_Rider_Mounted_Riding.fbx";
        public const string RiderMatPath = "Assets/Characters/KyrgyzRider/NewMixamoRider/M_KyrgyzRider_Master.mat";
        public const string RiderControllerPath = "Assets/Characters/KyrgyzRider/NewMixamoRider/KyrgyzRider_Controller.controller";

        public const string MasterPrefabPath = "Assets/Horse/Prefabs/KyrgyzHorse_With_Rider_Master.prefab";
        public const string PlayerHorsePrefabPath = "Assets/Horse/Prefabs/Player_Horse.prefab";
        public const string TrackTestScene = "Assets/KyrgyzWorld/Scenes/KyrgyzWorld_HorseRider_Track_Test.unity";
        public const string SourceEnvScene = "Assets/KyrgyzWorld/Scenes/KyrgyzWorld_Environment_Test.unity";

        public const string ScratchDir = "/Users/bozui/.gemini/antigravity/brain/eb59019e-7a6d-4e32-a752-0efd97cc5910/scratch";
        public const string ArtifactDir = "/Users/bozui/.gemini/antigravity/brain/eb59019e-7a6d-4e32-a752-0efd97cc5910";

        [MenuItem("Kyrgyz At Chabysh/Launch Manual Play Mode on Track")]
        public static void LaunchPlayModeTest()
        {
            if (EditorApplication.isPlaying)
            {
                EditorApplication.isPlaying = false;
                return;
            }

            if (SceneManager.GetActiveScene().path != TrackTestScene)
            {
                EditorSceneManager.OpenScene(TrackTestScene, OpenSceneMode.Single);
            }

            EditorApplication.isPlaying = true;
            Debug.Log("<color=#00E5FF><b>[Rebuilder] Launched Manual Play Mode on KyrgyzWorld Track Test Scene. Automatic testing is OFF. Horse starts in IDLE.</b></color>");
        }

        [MenuItem("Kyrgyz At Chabysh/Rebuild Master Prefab & Test Scene")]
        public static void RebuildAll()
        {
            Debug.Log("<color=#00E5FF><b>[Rebuilder] Starting Rebuild of Master Horse Prefab & Test Scene...</b></color>");

            if (EditorApplication.isPlaying)
            {
                EditorApplication.isPlaying = false;
                Debug.Log("[Rebuilder] Stopping PlayMode first.");
                return;
            }

            if (!Directory.Exists(ScratchDir)) Directory.CreateDirectory(ScratchDir);
            if (!Directory.Exists(ArtifactDir)) Directory.CreateDirectory(ArtifactDir);

            // 1. Load Assets
            GameObject horsePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HorsePrefabPath);
            GameObject saddleFbx = AssetDatabase.LoadAssetAtPath<GameObject>(SaddleFbxPath);
            GameObject bridleFbx = AssetDatabase.LoadAssetAtPath<GameObject>(BridleFbxPath);
            GameObject riderFbx = AssetDatabase.LoadAssetAtPath<GameObject>(RiderFbxPath);
            Material riderMat = AssetDatabase.LoadAssetAtPath<Material>(RiderMatPath);
            RuntimeAnimatorController horseController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(HorseControllerPath);
            RuntimeAnimatorController riderController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(RiderControllerPath);

            // Bind animation clips to Rider Controller
            AnimationClip riderIdleClip = null;
            AnimationClip riderGallopClip = null;
            foreach (var c in AssetDatabase.LoadAllAssetsAtPath(RiderFbxPath))
            {
                if (c is AnimationClip clip)
                {
                    if (clip.name.Contains("Idle") || clip.name.Contains("idle")) riderIdleClip = clip;
                    if (clip.name.Contains("Gallop") || clip.name.Contains("gallop")) riderGallopClip = clip;
                }
            }
            Debug.Log($"[Rebuilder] Rider clips found: Idle='{riderIdleClip?.name}', Gallop='{riderGallopClip?.name}'");

            var riderAnimCtrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(RiderControllerPath);
            if (riderAnimCtrl != null)
            {
                foreach (var layer in riderAnimCtrl.layers)
                {
                    foreach (var cs in layer.stateMachine.states)
                    {
                        if (cs.state.name == "Seated_Idle" && riderIdleClip != null) cs.state.motion = riderIdleClip;
                        if (cs.state.name == "Riding_Gallop" && riderGallopClip != null) cs.state.motion = riderGallopClip;
                    }
                }
                EditorUtility.SetDirty(riderAnimCtrl);
                AssetDatabase.SaveAssets();
            }

            // Materials for saddle and bridle
            Material mWood = AssetDatabase.LoadAssetAtPath<Material>("Assets/Horse/Materials/M_KyrgyzSaddle_WoodLeather.mat");
            Material mTerdik = AssetDatabase.LoadAssetAtPath<Material>("Assets/Horse/Materials/M_KyrgyzSaddle_Terdik.mat");
            Material mIron = AssetDatabase.LoadAssetAtPath<Material>("Assets/Horse/Materials/M_KyrgyzStirrups_Iron.mat");
            Material mLeather = AssetDatabase.LoadAssetAtPath<Material>("Assets/Horse/Materials/M_KyrgyzBridle_Leather.mat");

            // 2. Instantiate and assemble
            GameObject horseRoot = (GameObject)PrefabUtility.InstantiatePrefab(horsePrefab);
            horseRoot.name = "KyrgyzHorse_With_Rider_Master";
            horseRoot.transform.position = Vector3.zero;
            horseRoot.transform.rotation = Quaternion.identity;
            horseRoot.transform.localScale = Vector3.one;

            // Remove legacy / conflicting components
            var moveInput = horseRoot.GetComponent<ithappy.Animals_FREE.MovePlayerInput>();
            if (moveInput != null) UnityEngine.Object.DestroyImmediate(moveInput);
            var creatureMover = horseRoot.GetComponent<ithappy.Animals_FREE.CreatureMover>();
            if (creatureMover != null) UnityEngine.Object.DestroyImmediate(creatureMover);
            var charController = horseRoot.GetComponent<CharacterController>();
            if (charController != null) UnityEngine.Object.DestroyImmediate(charController);
            var oldDriver = horseRoot.GetComponent<KyrgyzHorseMasterDriver>();
            if (oldDriver != null) UnityEngine.Object.DestroyImmediate(oldDriver);
            var oldRunner = horseRoot.GetComponent<KyrgyzTrackPlayModeRunner>();
            if (oldRunner != null) UnityEngine.Object.DestroyImmediate(oldRunner);

            // Configure Horse Animator
            Animator horseAnim = horseRoot.GetComponent<Animator>();
            if (horseAnim == null) horseAnim = horseRoot.AddComponent<Animator>();
            horseAnim.runtimeAnimatorController = horseController;
            horseAnim.applyRootMotion = false;

            // Find key Bones
            Transform spine006 = FindChild(horseRoot.transform, "spine.006");
            Transform scull = FindChild(horseRoot.transform, "scull");
            Debug.Log($"[Rebuilder] spine.006 worldPos: {spine006?.position}, scull worldPos: {scull?.position}");

            // Clean any existing equipment / rider children
            for (int i = horseRoot.transform.childCount - 1; i >= 0; i--)
            {
                var c = horseRoot.transform.GetChild(i);
                if (c.name.Contains("Saddle") || c.name.Contains("Bridle") || c.name.Contains("Rider") || c.name.Contains("Equipment"))
                {
                    UnityEngine.Object.DestroyImmediate(c.gameObject);
                }
            }
            if (spine006 != null)
            {
                for (int i = spine006.childCount - 1; i >= 0; i--)
                {
                    var c = spine006.GetChild(i);
                    if (c.name.Contains("Saddle") || c.name.Contains("Rider") || c.name.Contains("Bridle") || c.name.Contains("Equipment"))
                    {
                        UnityEngine.Object.DestroyImmediate(c.gameObject);
                    }
                }
            }
            if (scull != null)
            {
                for (int i = scull.childCount - 1; i >= 0; i--)
                {
                    var c = scull.GetChild(i);
                    if (c.name.Contains("Bridle") || c.name.Contains("Saddle") || c.name.Contains("Rider") || c.name.Contains("Equipment"))
                    {
                        UnityEngine.Object.DestroyImmediate(c.gameObject);
                    }
                }
            }

            // A. Kyrgyz Saddle & Equipment
            if (saddleFbx != null && spine006 != null)
            {
                GameObject saddleGo = UnityEngine.Object.Instantiate(saddleFbx);
                saddleGo.name = "Kyrgyz_Saddle_Equipment";
                // Offset mesh so it fits over horse withers/back right under rider
                saddleGo.transform.position = horseRoot.transform.position + new Vector3(0f, 1.25f, -0.46f);
                saddleGo.transform.rotation = horseRoot.transform.rotation;
                saddleGo.transform.localScale = Vector3.one;

                var sr = saddleGo.GetComponentInChildren<Renderer>();
                if (sr != null)
                {
                    sr.sharedMaterials = new Material[] { mWood, mTerdik, mIron, mLeather };
                    sr.receiveShadows = true;
                    sr.shadowCastingMode = ShadowCastingMode.On;
                }

                saddleGo.transform.SetParent(spine006, true);
            }

            // B. Clean any legacy bridle
            // Note: The base Horse_001 has a clean natural head model. The Meshy bridle mesh was shaped for a different head and created floating strap artifacts.
            // Keeping the Kyrgyz saddle and terdik blanket creates a pristine, culturally accurate presentation without visual clutter.

            // C. Rider (scale 0.85, seated on saddle, parented to spine.006)
            GameObject riderGo = UnityEngine.Object.Instantiate(riderFbx);
            riderGo.name = "Kyrgyz_Rider";
            riderGo.transform.localScale = new Vector3(0.85f, 0.85f, 0.85f);
            riderGo.transform.position = horseRoot.transform.position + new Vector3(0f, 0.62f, 0.18f);
            riderGo.transform.rotation = horseRoot.transform.rotation;

            if (riderMat != null)
            {
                foreach (var r in riderGo.GetComponentsInChildren<Renderer>(true))
                {
                    r.sharedMaterial = riderMat;
                    r.receiveShadows = true;
                    r.shadowCastingMode = ShadowCastingMode.On;
                }
            }

            Animator riderAnim = riderGo.GetComponent<Animator>();
            if (riderAnim == null) riderAnim = riderGo.AddComponent<Animator>();
            riderAnim.runtimeAnimatorController = riderController;
            riderAnim.applyRootMotion = false;

            if (spine006 != null) riderGo.transform.SetParent(spine006, true);

            // D. Add Movement Controller
            var moveCtrl = horseRoot.GetComponent<KyrgyzHorseMovementController>();
            if (moveCtrl == null) moveCtrl = horseRoot.AddComponent<KyrgyzHorseMovementController>();
            moveCtrl.horseAnimator = horseAnim;
            moveCtrl.riderAnimator = riderAnim;
            moveCtrl.trackStartX = 0f;
            moveCtrl.trackStartZ = 5.0f;
            moveCtrl.trackFinishZ = 230.0f;
            moveCtrl.minX = -3.0f;
            moveCtrl.maxX = 3.0f;

            // E. Ensure Automated PlayMode Runner is removed from Master Prefab for manual play
            var playRunner = horseRoot.GetComponent<KyrgyzTrackPlayModeRunner>();
            if (playRunner != null) UnityEngine.Object.DestroyImmediate(playRunner);

            // Log bounds for verification
            foreach (var r in horseRoot.GetComponentsInChildren<Renderer>(true))
            {
                Debug.Log($"[Rebuilder] Renderer '{r.name}': worldPos={r.transform.position}, localPos={r.transform.localPosition}, bounds Center={r.bounds.center}, Size={r.bounds.size}");
            }

            // Save Prefabs
            PrefabUtility.SaveAsPrefabAsset(horseRoot, MasterPrefabPath);
            PrefabUtility.SaveAsPrefabAsset(horseRoot, PlayerHorsePrefabPath);
            Debug.Log($"[Rebuilder] Successfully saved {MasterPrefabPath} and {PlayerHorsePrefabPath}");

            // Clean up temporary hierarchy
            UnityEngine.Object.DestroyImmediate(horseRoot);

            // 3. Setup Test Scene
            SetupTrackScene();
        }

        private static void SetupTrackScene()
        {
            Scene scene;
            if (File.Exists(TrackTestScene))
            {
                scene = EditorSceneManager.OpenScene(TrackTestScene, OpenSceneMode.Single);
            }
            else
            {
                var src = EditorSceneManager.OpenScene(SourceEnvScene, OpenSceneMode.Single);
                EditorSceneManager.SaveScene(src, TrackTestScene, false);
                scene = EditorSceneManager.OpenScene(TrackTestScene, OpenSceneMode.Single);
            }

            // Clean existing horses
            var oldMaster = GameObject.Find("KyrgyzHorse_With_Rider_Master");
            if (oldMaster != null) UnityEngine.Object.DestroyImmediate(oldMaster);
            var oldPlayer = GameObject.Find("Player_Horse");
            if (oldPlayer != null) UnityEngine.Object.DestroyImmediate(oldPlayer);

            // Instantiate Master Prefab at Start Line
            GameObject masterPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MasterPrefabPath);
            GameObject horseInstance = (GameObject)PrefabUtility.InstantiatePrefab(masterPrefab);
            horseInstance.name = "KyrgyzHorse_With_Rider_Master";
            horseInstance.transform.position = new Vector3(0f, 0f, 5.0f);
            horseInstance.transform.rotation = Quaternion.Euler(0f, 0f, 0f);

            var moveCtrl = horseInstance.GetComponent<KyrgyzHorseMovementController>();
            var playRunner = horseInstance.GetComponent<KyrgyzTrackPlayModeRunner>();
            if (playRunner != null) UnityEngine.Object.DestroyImmediate(playRunner);

            // Setup Camera
            Camera cam = Camera.main;
            if (cam == null) cam = UnityEngine.Object.FindAnyObjectByType<Camera>();
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.Skybox;
                cam.farClipPlane = 2500f;
                cam.fieldOfView = 58f;

                var racingCam = cam.GetComponent<KyrgyzRacingCamera>();
                if (racingCam == null) racingCam = cam.gameObject.AddComponent<KyrgyzRacingCamera>();
                racingCam.target = horseInstance.transform;
                racingCam.currentMode = CameraViewMode.Chase;
                racingCam.chaseOffset = new Vector3(0f, 2.0f, -4.5f);
                racingCam.chaseLookOffset = new Vector3(0f, 1.3f, 2.5f);
                racingCam.sideOffset = new Vector3(-3.2f, 1.35f, 0.8f);
                racingCam.sideLookOffset = new Vector3(0f, 1.1f, 0.2f);
                racingCam.SnapToTarget();

                // UI component on Camera
                var ui = cam.GetComponent<KyrgyzRacingTestUI>();
                if (ui == null) ui = cam.gameObject.AddComponent<KyrgyzRacingTestUI>();
                ui.horseController = moveCtrl;
                ui.racingCamera = racingCam;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();

            Debug.Log("<color=#00FF66><b>[Rebuilder] Track test scene completely configured and saved!</b></color>");

            // Capture initial editor validation renders
            CaptureEditorPreviews(horseInstance, cam);
        }

        private static void CaptureEditorPreviews(GameObject horse, Camera cam)
        {
            if (cam == null || horse == null) return;

            Vector3 origPos = cam.transform.position;
            Quaternion origRot = cam.transform.rotation;

            Vector3 horsePos = horse.transform.position;

            // Sample Idle animation clip on horse so neck & head are up
            var clips = AssetDatabase.LoadAllAssetsAtPath(HorseFbxPath);
            foreach (var c in clips)
            {
                if (c is AnimationClip clip && clip.name.Contains("idle"))
                {
                    clip.SampleAnimation(horse, 0.5f);
                    break;
                }
            }

            // Sample Seated Idle clip on rider so rider is seated in saddle with feet in stirrups
            var riderClips = AssetDatabase.LoadAllAssetsAtPath(RiderFbxPath);
            Transform riderT = FindChild(horse.transform, "Kyrgyz_Rider");
            if (riderT != null)
            {
                foreach (var c in riderClips)
                {
                    if (c is AnimationClip clip && (clip.name.Contains("Idle") || clip.name.Contains("idle")))
                    {
                        clip.SampleAnimation(riderT.gameObject, 0.5f);
                        break;
                    }
                }
            }

            // 1. Chase View Preview
            cam.transform.position = horsePos + new Vector3(0f, 2.2f, -5.2f);
            cam.transform.LookAt(horsePos + new Vector3(0f, 1.3f, 2.5f));
            RenderCameraToFile(cam, "editor_check_chase.png");

            // 2. Side View Preview
            cam.transform.position = horsePos + new Vector3(-3.2f, 1.4f, 1.0f);
            cam.transform.LookAt(horsePos + new Vector3(0f, 1.1f, 0.2f));
            RenderCameraToFile(cam, "editor_check_side.png");

            // 3. Close-up Rider & Saddle
            cam.transform.position = horsePos + new Vector3(-1.8f, 1.7f, 0.4f);
            cam.transform.LookAt(horsePos + new Vector3(0f, 1.3f, 0.2f));
            RenderCameraToFile(cam, "editor_check_closeup.png");

            // Restore camera to chase
            cam.transform.position = origPos;
            cam.transform.rotation = origRot;
        }

        private static void RenderCameraToFile(Camera cam, string filename)
        {
            int w = 1920;
            int h = 1080;
            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            RenderTexture prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = prev;

            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            UnityEngine.Object.DestroyImmediate(rt);

            byte[] bytes = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);

            File.WriteAllBytes(Path.Combine(ScratchDir, filename), bytes);
            File.WriteAllBytes(Path.Combine(ArtifactDir, filename), bytes);
            Debug.Log($"[Rebuilder] Saved preview render: {filename}");
        }

        private static Transform FindChild(Transform parent, string name)
        {
            if (parent.name == name) return parent;
            foreach (Transform c in parent)
            {
                var r = FindChild(c, name);
                if (r != null) return r;
            }
            return null;
        }
    }
}
