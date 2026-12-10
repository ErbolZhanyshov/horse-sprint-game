using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace KyrgyzHorseRace.Editor
{
    public static class KyrgyzHorseRiderMasterPipeline
    {
        public const string RiderFbxPath = "Assets/Characters/KyrgyzRider/NewMixamoRider/Kyrgyz_Rider_Mounted_Riding.fbx";
        public const string RiderTexAlbedo = "Assets/Characters/KyrgyzRider/NewMixamoRider/Meshy_AI_kyrgyz_rider_rigged_20261127_animated_mixamo_All_animation.png";
        public const string RiderTexNormal = "Assets/Characters/KyrgyzRider/NewMixamoRider/Meshy_AI_kyrgyz_rider_rigged_20261127_animated_mixamo_All_animation_normal.png";
        public const string RiderTexRoughness = "Assets/Characters/KyrgyzRider/NewMixamoRider/Meshy_AI_kyrgyz_rider_rigged_20261127_animated_mixamo_All_animation_roughness.png";
        public const string RiderTexMetallic = "Assets/Characters/KyrgyzRider/NewMixamoRider/Meshy_AI_kyrgyz_rider_rigged_20261127_animated_mixamo_All_animation_metallic.png";
        public const string RiderMatPath = "Assets/Characters/KyrgyzRider/NewMixamoRider/M_KyrgyzRider_Master.mat";
        public const string RiderControllerPath = "Assets/Characters/KyrgyzRider/NewMixamoRider/KyrgyzRider_Controller.controller";

        public const string HorsePrefabPath = "Assets/ithappy/Animals_FREE/Prefabs/Horse_001.prefab";
        public const string HorseFbxPath = "Assets/ithappy/Animals_FREE/Meshes/Horse_001.fbx";
        public const string HorseControllerPath = "Assets/ithappy/Animals_FREE/Animations/Animation_Controllers/Horse.controller";
        public const string SaddleFbxPath = "Assets/Horse/Model/Kyrgyz_Saddle_Equipment.fbx";
        public const string BridleFbxPath = "Assets/Horse/Model/Kyrgyz_Bridle_MeshyHorse.fbx";

        public const string MasterPrefabPath = "Assets/Horse/Prefabs/KyrgyzHorse_With_Rider_Master.prefab";
        public const string PlayerHorsePrefabPath = "Assets/Horse/Prefabs/Player_Horse.prefab";

        public const string TestScenePath = "Assets/Scenes/HorseRiderIntegrationTestScene.unity";
        public const string ScratchDir = "/Users/bozui/.gemini/antigravity/brain/eb59019e-7a6d-4e32-a752-0efd97cc5910/scratch";
        public const string ArtifactDir = "/Users/bozui/.gemini/antigravity/brain/eb59019e-7a6d-4e32-a752-0efd97cc5910";

        [MenuItem("Kyrgyz At Chabysh/Phase 4-5 - Execute Complete Master Integration", priority = 20)]
        public static void ExecuteMasterIntegration()
        {
            Debug.Log("<color=#00E5FF><b>[MasterIntegration] Starting Complete Kyrgyz Horse & Rider Assembly...</b></color>");

            if (EditorApplication.isPlaying)
            {
                EditorApplication.isPlaying = false;
                Debug.Log("[MasterIntegration] Exiting PlayMode first...");
                return;
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 1. Configure Rider Asset & Material
            ConfigureRiderAsset();

            // 2. Build or Update Rider Animator Controller
            var riderController = ConfigureRiderController();

            // 3. Assemble Horse + Rider Master Prefab
            GameObject masterPrefab = BuildMasterPrefab(riderController);

            // 4. Setup Test Scene and Capture Verification Views
            SetupTestScene(masterPrefab);

            Debug.Log("<color=#00FF66><b>[MasterIntegration] Successfully completed Phases 4 & 5! Master Prefab created.</b></color>");
        }

        private static void ConfigureRiderAsset()
        {
            // Configure Normal Map
            var normalImp = AssetImporter.GetAtPath(RiderTexNormal) as TextureImporter;
            if (normalImp != null && normalImp.textureType != TextureImporterType.NormalMap)
            {
                normalImp.textureType = TextureImporterType.NormalMap;
                normalImp.SaveAndReimport();
            }

            // Configure Rider FBX Importer
            var fbxImp = AssetImporter.GetAtPath(RiderFbxPath) as ModelImporter;
            if (fbxImp != null)
            {
                bool needSave = false;
                if (fbxImp.animationType != ModelImporterAnimationType.Human)
                {
                    fbxImp.animationType = ModelImporterAnimationType.Human;
                    needSave = true;
                }
                if (!fbxImp.isReadable)
                {
                    fbxImp.isReadable = true;
                    needSave = true;
                }

                // Check clip settings
                var clips = fbxImp.clipAnimations;
                if (clips == null || clips.Length == 0)
                {
                    clips = fbxImp.defaultClipAnimations;
                }
                foreach (var c in clips)
                {
                    c.loopTime = true;
                }
                fbxImp.clipAnimations = clips;
                needSave = true;

                if (needSave)
                {
                    fbxImp.SaveAndReimport();
                    Debug.Log("[MasterIntegration] Configured Rider FBX as Humanoid with looping clips.");
                }
            }

            // Create URP Material
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material riderMat = AssetDatabase.LoadAssetAtPath<Material>(RiderMatPath);
            if (riderMat == null)
            {
                riderMat = new Material(urpLit);
                AssetDatabase.CreateAsset(riderMat, RiderMatPath);
            }
            riderMat.shader = urpLit;

            Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(RiderTexAlbedo);
            Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>(RiderTexNormal);
            Texture2D metallic = AssetDatabase.LoadAssetAtPath<Texture2D>(RiderTexMetallic);
            Texture2D roughness = AssetDatabase.LoadAssetAtPath<Texture2D>(RiderTexRoughness);

            if (albedo != null) riderMat.SetTexture("_BaseMap", albedo);
            if (normal != null)
            {
                riderMat.SetTexture("_BumpMap", normal);
                riderMat.EnableKeyword("_NORMALMAP");
            }
            if (metallic != null) riderMat.SetTexture("_MetallicGlossMap", metallic);
            riderMat.SetFloat("_Smoothness", 0.35f);

            EditorUtility.SetDirty(riderMat);
            AssetDatabase.SaveAssets();
        }

        private static RuntimeAnimatorController ConfigureRiderController()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(RiderControllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(RiderControllerPath);
            }

            // Ensure parameters
            bool hasGallopParam = false;
            foreach (var p in controller.parameters)
            {
                if (p.name == "IsGalloping") hasGallopParam = true;
            }
            if (!hasGallopParam)
            {
                controller.AddParameter("IsGalloping", AnimatorControllerParameterType.Bool);
            }

            // Find rider clips
            AnimationClip idleClip = null;
            AnimationClip gallopClip = null;

            foreach (var a in AssetDatabase.LoadAllAssetsAtPath(RiderFbxPath))
            {
                if (a is AnimationClip c)
                {
                    if (c.name.Contains("Idle") || c.name.Contains("Seated")) idleClip = c;
                    else if (c.name.Contains("Gallop")) gallopClip = c;
                }
            }

            var rootStateMachine = controller.layers[0].stateMachine;
            // Clean states if necessary
            var states = rootStateMachine.states;
            AnimatorState idleState = null;
            AnimatorState gallopState = null;

            foreach (var s in states)
            {
                if (s.state.name == "Seated_Idle") idleState = s.state;
                else if (s.state.name == "Riding_Gallop") gallopState = s.state;
            }

            if (idleState == null)
            {
                idleState = rootStateMachine.AddState("Seated_Idle");
            }
            if (gallopState == null)
            {
                gallopState = rootStateMachine.AddState("Riding_Gallop");
            }

            if (idleClip != null) idleState.motion = idleClip;
            if (gallopClip != null) gallopState.motion = gallopClip;

            rootStateMachine.defaultState = idleState;

            // Transitions
            if (idleState.transitions.Length == 0)
            {
                var t = idleState.AddTransition(gallopState);
                t.hasExitTime = false;
                t.duration = 0.2f;
                t.AddCondition(AnimatorConditionMode.If, 0, "IsGalloping");
            }
            if (gallopState.transitions.Length == 0)
            {
                var t = gallopState.AddTransition(idleState);
                t.hasExitTime = false;
                t.duration = 0.2f;
                t.AddCondition(AnimatorConditionMode.IfNot, 0, "IsGalloping");
            }

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        private static GameObject BuildMasterPrefab(RuntimeAnimatorController riderController)
        {
            // Load base horse prefab
            GameObject horsePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HorsePrefabPath);
            GameObject horseRoot = (GameObject)PrefabUtility.InstantiatePrefab(horsePrefab);
            horseRoot.name = "KyrgyzHorse_With_Rider_Master";

            // Clean any legacy components
            var moveInput = horseRoot.GetComponent<ithappy.Animals_FREE.MovePlayerInput>();
            if (moveInput != null) UnityEngine.Object.DestroyImmediate(moveInput);
            var creatureMover = horseRoot.GetComponent<ithappy.Animals_FREE.CreatureMover>();
            if (creatureMover != null) UnityEngine.Object.DestroyImmediate(creatureMover);
            var charController = horseRoot.GetComponent<CharacterController>();
            if (charController != null) UnityEngine.Object.DestroyImmediate(charController);

            // Configure Horse Animator
            Animator horseAnim = horseRoot.GetComponent<Animator>();
            if (horseAnim == null) horseAnim = horseRoot.AddComponent<Animator>();
            horseAnim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(HorseControllerPath);
            horseAnim.applyRootMotion = false;

            // Find key horse bones
            Transform spine006 = FindChild(horseRoot.transform, "spine.006");
            Transform spine007 = FindChild(horseRoot.transform, "spine.007");
            Transform scull = FindChild(horseRoot.transform, "scull");

            // 1. Mount Kyrgyz Saddle Equipment
            GameObject saddleFbx = AssetDatabase.LoadAssetAtPath<GameObject>(SaddleFbxPath);
            if (saddleFbx != null && spine006 != null)
            {
                GameObject saddleGo = UnityEngine.Object.Instantiate(saddleFbx, spine006);
                saddleGo.name = "Kyrgyz_Saddle_Equipment";
                // Saddle local transform on spine.006
                // In bone space, orient to horse back
                saddleGo.transform.localPosition = new Vector3(0f, 0.05f, 0.08f);
                saddleGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                saddleGo.transform.localScale = new Vector3(0.95f, 0.95f, 0.95f);
            }

            // 2. Mount Kyrgyz Bridle
            GameObject bridleFbx = AssetDatabase.LoadAssetAtPath<GameObject>(BridleFbxPath);
            if (bridleFbx != null && scull != null)
            {
                GameObject bridleGo = UnityEngine.Object.Instantiate(bridleFbx, scull);
                bridleGo.name = "Kyrgyz_Bridle";
                bridleGo.transform.localPosition = new Vector3(0f, 0f, 0f);
                bridleGo.transform.localRotation = Quaternion.Euler(0f, 0f, 0f);
                bridleGo.transform.localScale = Vector3.one;
            }

            // 3. Mount Mixamo Kyrgyz Rider
            GameObject riderFbx = AssetDatabase.LoadAssetAtPath<GameObject>(RiderFbxPath);
            if (riderFbx != null && spine006 != null)
            {
                GameObject riderGo = UnityEngine.Object.Instantiate(riderFbx, spine006);
                riderGo.name = "Kyrgyz_Rider";
                // In bone local space: scale FBX 0.01 to match 1.7m human scale
                riderGo.transform.localScale = new Vector3(0.01f, 0.01f, 0.01f);
                // Position seated firmly on saddle surface
                riderGo.transform.localPosition = new Vector3(0f, 0.12f, 0.06f);
                riderGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

                // Assign rider material
                Material riderMat = AssetDatabase.LoadAssetAtPath<Material>(RiderMatPath);
                if (riderMat != null)
                {
                    var rends = riderGo.GetComponentsInChildren<Renderer>(true);
                    foreach (var r in rends)
                    {
                        r.sharedMaterial = riderMat;
                    }
                }

                // Assign Rider Animator
                Animator riderAnim = riderGo.GetComponent<Animator>();
                if (riderAnim == null) riderAnim = riderGo.AddComponent<Animator>();
                riderAnim.runtimeAnimatorController = riderController;
                riderAnim.applyRootMotion = false;
            }

            // Add HorseController or runtime driver component
            var masterDriver = horseRoot.AddComponent<KyrgyzHorseMasterDriver>();

            // Save Prefab
            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAssetAndConnect(horseRoot, MasterPrefabPath, InteractionMode.AutomatedAction);
            Debug.Log($"[MasterIntegration] Saved Master Prefab to {MasterPrefabPath}");

            // Also update Player_Horse.prefab so the game scene can use it directly
            PrefabUtility.SaveAsPrefabAsset(horseRoot, PlayerHorsePrefabPath);
            Debug.Log($"[MasterIntegration] Updated existing {PlayerHorsePrefabPath}");

            UnityEngine.Object.DestroyImmediate(horseRoot);
            return savedPrefab;
        }

        private static void SetupTestScene(GameObject prefabAsset)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            scene.name = "HorseRiderIntegrationTestScene";

            // Light
            GameObject lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.3f;
            light.color = new Color(1f, 0.96f, 0.9f);
            lightGo.transform.rotation = Quaternion.Euler(45f, -30f, 0f);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.45f, 0.48f);

            // Ground
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "TestGround";
            floor.transform.position = Vector3.zero;
            floor.transform.localScale = new Vector3(5f, 1f, 5f);
            var floorMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/ithappy/Animals_FREE/Materials/Floor.mat");
            if (floorMat != null) floor.GetComponent<MeshRenderer>().sharedMaterial = floorMat;

            // Instantiate Master Prefab
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefabAsset);
            instance.name = "KyrgyzHorse_With_Rider_Master";
            instance.transform.position = Vector3.zero;
            instance.transform.rotation = Quaternion.identity;

            // Camera
            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            Camera cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 45f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100f;
            camGo.transform.position = new Vector3(-3.2f, 1.7f, 3.2f);
            camGo.transform.LookAt(new Vector3(0f, 1.0f, 0.2f));

            EditorSceneManager.SaveScene(scene, TestScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // Capture verification renders
            CaptureMasterViews(instance, cam);
        }

        public static void CaptureMasterViews(GameObject horse, Camera cam)
        {
            Animator anim = horse.GetComponent<Animator>();
            var clips = AssetDatabase.LoadAllAssetsAtPath(HorseFbxPath);
            AnimationClip idleClip = null, walkClip = null, runClip = null;

            foreach (var c in clips)
            {
                if (c is AnimationClip clip)
                {
                    if (clip.name.Contains("idle")) idleClip = clip;
                    else if (clip.name.Contains("walk")) walkClip = clip;
                    else if (clip.name.Contains("run")) runClip = clip;
                }
            }

            // 1. Idle View
            if (idleClip != null) idleClip.SampleAnimation(horse, 0.5f);
            SaveView(cam, "phase4_master_horse_rider_idle.png");

            // 2. Gallop / Run View
            if (runClip != null)
            {
                runClip.SampleAnimation(horse, runClip.length * 0.35f);
                SaveView(cam, "phase4_master_horse_rider_gallop_side.png");

                // Front 3/4 angle
                Vector3 origPos = cam.transform.position;
                Quaternion origRot = cam.transform.rotation;

                cam.transform.position = new Vector3(-2.4f, 1.4f, -2.8f);
                cam.transform.LookAt(new Vector3(0f, 1.0f, 0.2f));
                SaveView(cam, "phase4_master_horse_rider_gallop_frontquarter.png");

                // Close-up on Rider Seating & Saddle
                cam.transform.position = new Vector3(-1.6f, 1.45f, 0.8f);
                cam.transform.LookAt(new Vector3(0f, 1.25f, 0.15f));
                SaveView(cam, "phase4_master_horse_rider_saddle_closeup.png");

                cam.transform.position = origPos;
                cam.transform.rotation = origRot;
            }

            if (idleClip != null) idleClip.SampleAnimation(horse, 0f);
            Debug.Log("<color=#00FF66><b>[MasterIntegration] All Phase 4 verification renders captured!</b></color>");
        }

        public static void SaveView(Camera cam, string filename)
        {
            int w = 1280;
            int h = 720;
            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.DefaultHDR);
            RenderTexture prevRt = cam.targetTexture;
            RenderTexture prevActive = RenderTexture.active;

            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;

                Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();

                byte[] png = tex.EncodeToPNG();
                string scratchPath = Path.Combine(ScratchDir, filename);
                string artPath = Path.Combine(ArtifactDir, filename);

                File.WriteAllBytes(scratchPath, png);
                File.WriteAllBytes(artPath, png);

                UnityEngine.Object.DestroyImmediate(tex);
                Debug.Log($"[MasterIntegration] Saved view: {filename}");
            }
            finally
            {
                cam.targetTexture = prevRt;
                RenderTexture.active = prevActive;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
            }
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
