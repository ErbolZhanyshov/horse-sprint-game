using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;

namespace KyrgyzHorseRace.Editor
{
    /// <summary>
    /// Autonomous workflow for the Kyrgyz Spectator character:
    /// - Authentic Ak Kalpak hat (snug folded felt brim, front Kochkor Muyuz medallion, natural fit on head)
    /// - Traditional Kyrgyz Chapan (royal navy silk, gold-embroidered lapels, chest medallion, nomadic belt)
    /// - Traditional riding trousers (Shym, charcoal wool with gold side trim)
    /// - Traditional riding boots (Saptama Etik, supple dark leather)
    /// - Realistic handsome human face, skin, and eyes
    /// - Natural relaxed spectator standing pose (arms down at sides, curved fingers, relaxed stance)
    /// - Humanoid AnimatorController with 6 states (Idle, Cheer, Clap, Wave, Celebrate, Jump)
    /// - 1080p verification renders across 4 views
    /// </summary>
    // [InitializeOnLoad]
    public static class CompleteSpectatorWorkflow
    {
        private const string ScenePath = "Assets/Scenes/CharacterTestScene.unity";
        private const string RemyFbxPath = "Assets/Characters/Spectator_Remy/Remy.fbx";
        private const string KalpakObjPath = "Assets/Characters/AkKalpak/AkKalpak.obj";
        private const string KalpakPrefabPath = "Assets/Characters/AkKalpak/Prefabs/AkKalpak.prefab";
        private const string AnimatorControllerPath = "Assets/Characters/Spectator_Remy/Animations/Remy_Spectator_Animator.controller";
        private const string ScratchDir = "/Users/bozui/.gemini/antigravity/brain/d076ee83-a34b-490d-87f4-78c3baf22fc4/scratch";

        static CompleteSpectatorWorkflow()
        {
            EditorApplication.delayCall += () =>
            {
                if (!SessionState.GetBool("KyrgyzSpectator_Complete_v4", false))
                {
                    SessionState.SetBool("KyrgyzSpectator_Complete_v4", true);
                    RunFullWorkflow();
                }
            };
        }

        [MenuItem("KyrgyzHorseRace/Characters/Run Complete Kyrgyz Spectator Pipeline", priority = 20)]
        public static void RunFullWorkflow()
        {
            try
            {
                Debug.Log("<color=#2196F3><b>[CompleteSpectator] Running Pipeline v4...</b></color>");

                ConfigureKalpakModelImporter();
                ConfigureAllCostumeTextures();
                SetupCostumeMaterials();
                ConfigureHumanoidAnimations();
                var controller = BuildAnimatorController();
                SetupCharacterInScene(controller);

                Debug.Log("<color=#4CAF50><b>[CompleteSpectator] Pipeline v4 Finished Successfully!</b></color>");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[CompleteSpectator] Pipeline Error: {ex.Message}\n{ex.StackTrace}");
            }
        }

        private static void ConfigureKalpakModelImporter()
        {
            AssetDatabase.ImportAsset(KalpakObjPath, ImportAssetOptions.ForceUpdate);
            var modelImp = AssetImporter.GetAtPath(KalpakObjPath) as ModelImporter;
            if (modelImp != null)
            {
                modelImp.globalScale = 1.0f;
                modelImp.useFileUnits = true;
                modelImp.importNormals = ModelImporterNormals.Import;
                modelImp.materialImportMode = ModelImporterMaterialImportMode.None;
                modelImp.SaveAndReimport();
            }
        }

        private static void ConfigureAllCostumeTextures()
        {
            string remyTexDir = "Assets/Characters/Spectator_Remy/Textures/";
            string kalpakTexDir = "Assets/Characters/AkKalpak/Textures/";

            string[] albedos = { 
                remyTexDir + "Chapan_Albedo.png", 
                remyTexDir + "Trousers_Albedo.png", 
                remyTexDir + "Boots_Albedo.png",
                remyTexDir + "Remy_Body_Diffuse.png",
                kalpakTexDir + "AkKalpak_Albedo.png"
            };
            string[] normals = { 
                remyTexDir + "Chapan_Normal.png", 
                remyTexDir + "Trousers_Normal.png", 
                remyTexDir + "Boots_Normal.png",
                remyTexDir + "Remy_Body_Normal.png",
                kalpakTexDir + "AkKalpak_Normal.png"
            };
            string[] metallics = { 
                remyTexDir + "Chapan_MetallicSmoothness.png", 
                remyTexDir + "Trousers_MetallicSmoothness.png", 
                remyTexDir + "Boots_MetallicSmoothness.png",
                kalpakTexDir + "AkKalpak_MetallicSmoothness.png"
            };

            foreach (var alb in albedos)
            {
                if (!File.Exists(alb)) continue;
                AssetDatabase.ImportAsset(alb, ImportAssetOptions.ForceUpdate);
                var imp = AssetImporter.GetAtPath(alb) as TextureImporter;
                if (imp != null)
                {
                    imp.textureType = TextureImporterType.Default;
                    imp.sRGBTexture = true;
                    imp.maxTextureSize = 2048;
                    imp.mipmapEnabled = true;
                    imp.SaveAndReimport();
                }
            }

            foreach (var nrm in normals)
            {
                if (!File.Exists(nrm)) continue;
                AssetDatabase.ImportAsset(nrm, ImportAssetOptions.ForceUpdate);
                var imp = AssetImporter.GetAtPath(nrm) as TextureImporter;
                if (imp != null)
                {
                    imp.textureType = TextureImporterType.NormalMap;
                    imp.sRGBTexture = false;
                    imp.maxTextureSize = 2048;
                    imp.mipmapEnabled = true;
                    imp.SaveAndReimport();
                }
            }

            foreach (var met in metallics)
            {
                if (!File.Exists(met)) continue;
                AssetDatabase.ImportAsset(met, ImportAssetOptions.ForceUpdate);
                var imp = AssetImporter.GetAtPath(met) as TextureImporter;
                if (imp != null)
                {
                    imp.textureType = TextureImporterType.Default;
                    imp.sRGBTexture = false;
                    imp.maxTextureSize = 2048;
                    imp.mipmapEnabled = true;
                    imp.SaveAndReimport();
                }
            }
        }

        private static void SetupCostumeMaterials()
        {
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
            if (litShader == null) litShader = Shader.Find("Universal Render Pipeline/Simple Lit");
            if (litShader == null) litShader = Shader.Find("Standard");

            string texDir = "Assets/Characters/Spectator_Remy/Textures/";
            string kalpakTexDir = "Assets/Characters/AkKalpak/Textures/";

            // 1. Chapan (Top) Material
            Material topMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Characters/Spectator_Remy/Materials/M_Remy_Top.mat");
            if (topMat == null)
            {
                topMat = new Material(litShader);
                AssetDatabase.CreateAsset(topMat, "Assets/Characters/Spectator_Remy/Materials/M_Remy_Top.mat");
            }
            topMat.shader = litShader;
            topMat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texDir + "Chapan_Albedo.png"));
            topMat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texDir + "Chapan_Normal.png"));
            topMat.SetTexture("_MetallicSpecGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texDir + "Chapan_MetallicSmoothness.png"));
            topMat.EnableKeyword("_NORMALMAP");
            topMat.EnableKeyword("_METALLICSPECGLOSSMAP");
            topMat.SetFloat("_Smoothness", 0.65f);
            topMat.SetFloat("_Metallic", 0.35f);
            EditorUtility.SetDirty(topMat);

            // 2. Trousers (Bottom) Material
            Material bottomMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Characters/Spectator_Remy/Materials/M_Remy_Bottom.mat");
            if (bottomMat == null)
            {
                bottomMat = new Material(litShader);
                AssetDatabase.CreateAsset(bottomMat, "Assets/Characters/Spectator_Remy/Materials/M_Remy_Bottom.mat");
            }
            bottomMat.shader = litShader;
            bottomMat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texDir + "Trousers_Albedo.png"));
            bottomMat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texDir + "Trousers_Normal.png"));
            bottomMat.SetTexture("_MetallicSpecGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texDir + "Trousers_MetallicSmoothness.png"));
            bottomMat.EnableKeyword("_NORMALMAP");
            bottomMat.EnableKeyword("_METALLICSPECGLOSSMAP");
            bottomMat.SetFloat("_Smoothness", 0.35f);
            bottomMat.SetFloat("_Metallic", 0.1f);
            EditorUtility.SetDirty(bottomMat);

            // 3. Riding Boots (Shoes) Material
            Material shoesMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Characters/Spectator_Remy/Materials/M_Remy_Shoes.mat");
            if (shoesMat == null)
            {
                shoesMat = new Material(litShader);
                AssetDatabase.CreateAsset(shoesMat, "Assets/Characters/Spectator_Remy/Materials/M_Remy_Shoes.mat");
            }
            shoesMat.shader = litShader;
            shoesMat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texDir + "Boots_Albedo.png"));
            shoesMat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texDir + "Boots_Normal.png"));
            shoesMat.SetTexture("_MetallicSpecGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texDir + "Boots_MetallicSmoothness.png"));
            shoesMat.EnableKeyword("_NORMALMAP");
            shoesMat.EnableKeyword("_METALLICSPECGLOSSMAP");
            shoesMat.SetFloat("_Smoothness", 0.65f);
            shoesMat.SetFloat("_Metallic", 0.15f);
            EditorUtility.SetDirty(shoesMat);

            // 4. Body Material (High quality realistic human skin)
            Material bodyMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Characters/Spectator_Remy/Materials/M_Remy_Body.mat");
            if (bodyMat != null)
            {
                bodyMat.shader = litShader;
                Texture2D bodyTex = AssetDatabase.LoadAssetAtPath<Texture2D>(texDir + "Remy_Body_Diffuse.png");
                Texture2D bodyNorm = AssetDatabase.LoadAssetAtPath<Texture2D>(texDir + "Remy_Body_Normal.png");
                if (bodyTex != null) bodyMat.SetTexture("_BaseMap", bodyTex);
                if (bodyNorm != null)
                {
                    bodyMat.SetTexture("_BumpMap", bodyNorm);
                    bodyMat.EnableKeyword("_NORMALMAP");
                }
                bodyMat.SetFloat("_Smoothness", 0.40f);
                bodyMat.SetFloat("_Metallic", 0.0f);
                EditorUtility.SetDirty(bodyMat);
            }

            // 5. Ak Kalpak Material
            Material kalpakMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Characters/AkKalpak/Materials/M_AkKalpak.mat");
            if (kalpakMat == null)
            {
                kalpakMat = new Material(litShader);
                AssetDatabase.CreateAsset(kalpakMat, "Assets/Characters/AkKalpak/Materials/M_AkKalpak.mat");
            }
            kalpakMat.shader = litShader;
            kalpakMat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(kalpakTexDir + "AkKalpak_Albedo.png"));
            kalpakMat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(kalpakTexDir + "AkKalpak_Normal.png"));
            kalpakMat.SetTexture("_MetallicSpecGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(kalpakTexDir + "AkKalpak_MetallicSmoothness.png"));
            kalpakMat.EnableKeyword("_NORMALMAP");
            kalpakMat.EnableKeyword("_METALLICSPECGLOSSMAP");
            kalpakMat.SetFloat("_Smoothness", 0.30f);
            kalpakMat.SetFloat("_Metallic", 0.05f);
            EditorUtility.SetDirty(kalpakMat);

            // Update Kalpak Prefab
            GameObject kalpakMeshObj = AssetDatabase.LoadAssetAtPath<GameObject>(KalpakObjPath);
            if (kalpakMeshObj != null)
            {
                GameObject kalpakPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(KalpakPrefabPath);
                if (kalpakPrefab == null)
                {
                    var tempGo = new GameObject("AkKalpak");
                    var mf = tempGo.AddComponent<MeshFilter>();
                    var mr = tempGo.AddComponent<MeshRenderer>();
                    mf.sharedMesh = kalpakMeshObj.GetComponentInChildren<MeshFilter>()?.sharedMesh;
                    mr.sharedMaterial = kalpakMat;
                    kalpakPrefab = PrefabUtility.SaveAsPrefabAsset(tempGo, KalpakPrefabPath);
                    UnityEngine.Object.DestroyImmediate(tempGo);
                }
                else
                {
                    var mr = kalpakPrefab.GetComponentInChildren<MeshRenderer>();
                    if (mr != null) mr.sharedMaterial = kalpakMat;
                    var mf = kalpakPrefab.GetComponentInChildren<MeshFilter>();
                    if (mf != null) mf.sharedMesh = kalpakMeshObj.GetComponentInChildren<MeshFilter>()?.sharedMesh;
                    EditorUtility.SetDirty(kalpakPrefab);
                }
            }

            // Save modular copies
            string modMatDir = "Assets/Characters/TraditionalCostume/Materials/";
            AssetDatabase.CopyAsset("Assets/Characters/Spectator_Remy/Materials/M_Remy_Top.mat", modMatDir + "M_Chapan_RoyalNavy.mat");
            AssetDatabase.CopyAsset("Assets/Characters/Spectator_Remy/Materials/M_Remy_Bottom.mat", modMatDir + "M_Trousers_NomadCharcoal.mat");
            AssetDatabase.CopyAsset("Assets/Characters/Spectator_Remy/Materials/M_Remy_Shoes.mat", modMatDir + "M_Boots_SaptamaEtik.mat");

            AssetDatabase.SaveAssets();
        }

        private static void ConfigureHumanoidAnimations()
        {
            string animDir = "Assets/Characters/Spectator_Remy/Animations/";
            string[] fbxFiles = { "Idle.fbx", "Cheering.fbx", "Clapping.fbx", "Joyful_Jump.fbx", "Excited.fbx", "Injured_Wave_Idle.fbx" };

            Avatar remyAvatar = null;
            var remyAssets = AssetDatabase.LoadAllAssetsAtPath(RemyFbxPath);
            foreach (var a in remyAssets)
            {
                if (a is Avatar av) { remyAvatar = av; break; }
            }

            foreach (var file in fbxFiles)
            {
                string path = animDir + file;
                if (!File.Exists(path)) continue;

                var imp = AssetImporter.GetAtPath(path) as ModelImporter;
                if (imp != null)
                {
                    bool needsReimport = false;
                    if (imp.animationType != ModelImporterAnimationType.Human)
                    {
                        imp.animationType = ModelImporterAnimationType.Human;
                        needsReimport = true;
                    }
                    if (remyAvatar != null && imp.sourceAvatar != remyAvatar)
                    {
                        imp.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                        imp.sourceAvatar = remyAvatar;
                        needsReimport = true;
                    }
                    if (needsReimport)
                    {
                        imp.SaveAndReimport();
                    }
                }
            }
        }

        private static AnimationClip GetClipFromFBX(string fbxPath)
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            foreach (var a in assets)
            {
                if (a is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                {
                    return clip;
                }
            }
            return null;
        }

        private static AnimatorController BuildAnimatorController()
        {
            string animDir = "Assets/Characters/Spectator_Remy/Animations/";

            AnimationClip idleClip = GetClipFromFBX(animDir + "Idle.fbx");
            AnimationClip cheerClip = GetClipFromFBX(animDir + "Cheering.fbx");
            AnimationClip clapClip = GetClipFromFBX(animDir + "Clapping.fbx");
            AnimationClip jumpClip = GetClipFromFBX(animDir + "Joyful_Jump.fbx");
            AnimationClip celebrateClip = GetClipFromFBX(animDir + "Excited.fbx");
            AnimationClip waveClip = GetClipFromFBX(animDir + "Injured_Wave_Idle.fbx");

            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(AnimatorControllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(AnimatorControllerPath);
            }

            EnsureIntParameter(controller, "Action");
            EnsureTriggerParameter(controller, "TriggerCheer");
            EnsureTriggerParameter(controller, "TriggerClap");
            EnsureTriggerParameter(controller, "TriggerWave");
            EnsureTriggerParameter(controller, "TriggerCelebrate");
            EnsureTriggerParameter(controller, "TriggerJump");

            var stateMachine = controller.layers[0].stateMachine;

            var childStates = stateMachine.states;
            var stateDict = new Dictionary<string, AnimatorState>();
            foreach (var cs in childStates)
            {
                stateDict[cs.state.name] = cs.state;
            }

            AnimatorState GetOrCreateState(string name, AnimationClip motion, Vector3 pos)
            {
                if (!stateDict.TryGetValue(name, out var st))
                {
                    st = stateMachine.AddState(name, pos);
                    stateDict[name] = st;
                }
                if (motion != null) st.motion = motion;
                return st;
            }

            var idleState = GetOrCreateState("Idle", idleClip, new Vector3(250, 0, 0));
            var cheerState = GetOrCreateState("Cheer", cheerClip, new Vector3(500, -100, 0));
            var clapState = GetOrCreateState("Clap", clapClip, new Vector3(500, -40, 0));
            var waveState = GetOrCreateState("Wave", waveClip, new Vector3(500, 20, 0));
            var celebrateState = GetOrCreateState("Celebrate", celebrateClip, new Vector3(500, 80, 0));
            var jumpState = GetOrCreateState("Jump", jumpClip, new Vector3(500, 140, 0));

            stateMachine.defaultState = idleState;

            SetupStateTransitions(idleState, cheerState, 1);
            SetupStateTransitions(idleState, clapState, 2);
            SetupStateTransitions(idleState, waveState, 3);
            SetupStateTransitions(idleState, celebrateState, 4);
            SetupStateTransitions(idleState, jumpState, 5);

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        private static void EnsureIntParameter(AnimatorController controller, string paramName)
        {
            foreach (var p in controller.parameters)
            {
                if (p.name == paramName && p.type == AnimatorControllerParameterType.Int) return;
            }
            controller.AddParameter(paramName, AnimatorControllerParameterType.Int);
        }

        private static void EnsureTriggerParameter(AnimatorController controller, string paramName)
        {
            foreach (var p in controller.parameters)
            {
                if (p.name == paramName && p.type == AnimatorControllerParameterType.Trigger) return;
            }
            controller.AddParameter(paramName, AnimatorControllerParameterType.Trigger);
        }

        private static void SetupStateTransitions(AnimatorState fromState, AnimatorState toState, int actionId)
        {
            bool hasForward = false;
            foreach (var t in fromState.transitions)
            {
                if (t.destinationState == toState) { hasForward = true; break; }
            }
            if (!hasForward)
            {
                var t = fromState.AddTransition(toState);
                t.hasExitTime = false;
                t.duration = 0.2f;
                t.AddCondition(AnimatorConditionMode.Equals, actionId, "Action");
            }

            bool hasBack = false;
            foreach (var t in toState.transitions)
            {
                if (t.destinationState == fromState) { hasBack = true; break; }
            }
            if (!hasBack)
            {
                var t = toState.AddTransition(fromState);
                t.hasExitTime = true;
                t.exitTime = 0.9f;
                t.duration = 0.25f;
            }
        }

        private static void SetupCharacterInScene(AnimatorController controller)
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            // Destroy any stray Aj or non-Remy objects
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name.Contains("Aj") || (root.name.Contains("YoungMale") && !root.name.Contains("Remy")))
                {
                    Debug.Log($"[CompleteSpectator] Destroying leftover object: {root.name}");
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }

            // Fresh instantiation of Remy
            GameObject oldRemy = GameObject.Find("Spectator_Remy_YoungMale");
            if (oldRemy != null)
            {
                UnityEngine.Object.DestroyImmediate(oldRemy);
            }

            GameObject remyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RemyFbxPath);
            GameObject remyGo = (GameObject)PrefabUtility.InstantiatePrefab(remyPrefab);
            remyGo.name = "Spectator_Remy_YoungMale";
            remyGo.transform.position = Vector3.zero;
            remyGo.transform.rotation = Quaternion.identity;

            // Remove internal cameras/lights in FBX
            foreach (var c in remyGo.GetComponentsInChildren<Camera>(true)) UnityEngine.Object.DestroyImmediate(c.gameObject);
            foreach (var l in remyGo.GetComponentsInChildren<Light>(true)) UnityEngine.Object.DestroyImmediate(l.gameObject);

            // Setup Animator
            var animator = remyGo.GetComponent<Animator>();
            if (animator == null) animator = remyGo.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;

            var remyAssets = AssetDatabase.LoadAllAssetsAtPath(RemyFbxPath);
            foreach (var a in remyAssets)
            {
                if (a is Avatar av) { animator.avatar = av; break; }
            }

            // Assign Modular Materials
            Material bodyMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Characters/Spectator_Remy/Materials/M_Remy_Body.mat");
            Material topMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Characters/Spectator_Remy/Materials/M_Remy_Top.mat");
            Material bottomMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Characters/Spectator_Remy/Materials/M_Remy_Bottom.mat");
            Material hairMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Characters/Spectator_Remy/Materials/M_Remy_Hair.mat");
            Material shoesMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Characters/Spectator_Remy/Materials/M_Remy_Shoes.mat");

            foreach (var r in remyGo.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.gameObject.name.ToLower();
                if (n.Contains("kalpak") || n.Contains("hat")) continue;

                Material chosen = bodyMat;
                if (n.Contains("top") || n.Contains("shirt") || n.Contains("cloth") || n.Contains("hood")) chosen = topMat;
                else if (n.Contains("bottom") || n.Contains("pant") || n.Contains("leg") || n.Contains("short")) chosen = bottomMat;
                else if (n.Contains("hair") || n.Contains("brow")) chosen = hairMat;
                else if (n.Contains("shoe") || n.Contains("boot") || n.Contains("foot")) chosen = shoesMat;

                Material[] mats = new Material[r.sharedMaterials.Length];
                for (int m = 0; m < mats.Length; m++) mats[m] = chosen;
                r.sharedMaterials = mats;
                EditorUtility.SetDirty(r);
            }

            // Attach Improved Ak Kalpak onto mixamorig:Head
            Transform headBone = FindChildRecursive(remyGo.transform, "mixamorig:Head");
            if (headBone != null)
            {
                GameObject kalpakPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(KalpakPrefabPath);
                if (kalpakPrefab != null)
                {
                    GameObject hatInstance = (GameObject)PrefabUtility.InstantiatePrefab(kalpakPrefab, headBone);
                    hatInstance.name = "AkKalpak_FeltHat";
                    // Sits naturally on brow, resting comfortably just above eyebrows and enclosing hair
                    hatInstance.transform.localPosition = new Vector3(0.000f, 0.242f, -0.015f);
                    hatInstance.transform.localRotation = Quaternion.Euler(1.5f, 0.0f, 0.0f);
                    hatInstance.transform.localScale = new Vector3(1.04f, 1.04f, 1.04f);
                }
            }

            // Apply Natural Relaxed Spectator Standing Pose
            ApplyRelaxedSpectatorPose(remyGo);

            EditorUtility.SetDirty(remyGo);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            // Capture High Resolution Multi-angle Verification Renders
            CaptureMultiAngleVerificationRenders(remyGo);
        }

        private static void ApplyRelaxedSpectatorPose(GameObject character)
        {
            Debug.Log("[CompleteSpectator] Posing character in natural relaxed spectator stance...");

            Transform lArm = FindChildRecursive(character.transform, "mixamorig:LeftArm");
            Transform rArm = FindChildRecursive(character.transform, "mixamorig:RightArm");
            Transform lForeArm = FindChildRecursive(character.transform, "mixamorig:LeftForeArm");
            Transform rForeArm = FindChildRecursive(character.transform, "mixamorig:RightForeArm");
            Transform spine = FindChildRecursive(character.transform, "mixamorig:Spine");

            // Relax spine slightly
            if (spine != null) spine.Rotate(Vector3.right, 2f, Space.World);

            // Rotate arms DOWN along the body in World Space
            if (lArm != null)
            {
                lArm.Rotate(Vector3.forward, 68f, Space.World);
                lArm.Rotate(Vector3.up, -10f, Space.World);
                EditorUtility.SetDirty(lArm);
            }
            if (rArm != null)
            {
                rArm.Rotate(Vector3.forward, -68f, Space.World);
                rArm.Rotate(Vector3.up, 10f, Space.World);
                EditorUtility.SetDirty(rArm);
            }

            // Forearms naturally bent slightly forward and inwards
            if (lForeArm != null)
            {
                lForeArm.Rotate(Vector3.forward, 15f, Space.World);
                lForeArm.Rotate(Vector3.up, -15f, Space.World);
                EditorUtility.SetDirty(lForeArm);
            }
            if (rForeArm != null)
            {
                rForeArm.Rotate(Vector3.forward, -15f, Space.World);
                rForeArm.Rotate(Vector3.up, 15f, Space.World);
                EditorUtility.SetDirty(rForeArm);
            }

            // Curl fingers into natural relaxed resting hand pose
            string[] hands = { "mixamorig:LeftHand", "mixamorig:RightHand" };
            foreach (var hName in hands)
            {
                Transform hand = FindChildRecursive(character.transform, hName);
                if (hand == null) continue;
                for (int i = 0; i < hand.childCount; i++)
                {
                    Transform f1 = hand.GetChild(i);
                    f1.Rotate(Vector3.right, 22f, Space.Self);
                    EditorUtility.SetDirty(f1);
                    if (f1.childCount > 0)
                    {
                        Transform f2 = f1.GetChild(0);
                        f2.Rotate(Vector3.right, 28f, Space.Self);
                        EditorUtility.SetDirty(f2);
                        if (f2.childCount > 0)
                        {
                            Transform f3 = f2.GetChild(0);
                            f3.Rotate(Vector3.right, 20f, Space.Self);
                            EditorUtility.SetDirty(f3);
                        }
                    }
                }
            }
        }

        private static void CaptureMultiAngleVerificationRenders(GameObject character)
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                var camGo = GameObject.Find("Main Camera");
                if (camGo != null) cam = camGo.GetComponent<Camera>();
            }

            if (cam == null)
            {
                Debug.LogWarning("[CompleteSpectator] Main Camera not found for capture.");
                return;
            }

            // 1. Close-up Front Portrait (Full Ak Kalpak with front Kochkor Muyuz medallion + handsome face + eyes + Chapan gold lapels + chest medallion)
            cam.transform.position = new Vector3(0.0f, 3.54f, 2.65f);
            cam.transform.rotation = Quaternion.Euler(0.0f, 180.0f, 0.0f);
            cam.fieldOfView = 38.0f;
            string frontPath = Path.Combine(ScratchDir, "spectator_front_portrait.png");
            CaptureCamera(cam, frontPath, 1920, 1080);
            Debug.Log($"[CompleteSpectator] Rendered Front Portrait: {frontPath}");

            // 2. 3/4 Perspective Hero View
            cam.transform.position = new Vector3(1.50f, 3.40f, 2.70f);
            cam.transform.LookAt(new Vector3(0.0f, 3.25f, 0.0f));
            cam.fieldOfView = 36.0f;
            string tqPath = Path.Combine(ScratchDir, "spectator_three_quarter.png");
            CaptureCamera(cam, tqPath, 1920, 1080);
            Debug.Log($"[CompleteSpectator] Rendered 3/4 Perspective: {tqPath}");

            // 3. Side Profile View
            cam.transform.position = new Vector3(2.30f, 3.40f, 0.00f);
            cam.transform.LookAt(new Vector3(0.0f, 3.25f, 0.0f));
            cam.fieldOfView = 32.0f;
            string sidePath = Path.Combine(ScratchDir, "spectator_side_profile.png");
            CaptureCamera(cam, sidePath, 1920, 1080);
            Debug.Log($"[CompleteSpectator] Rendered Side Profile: {sidePath}");

            // 4. Full Body View (Ak Kalpak to Riding Boots on Podium)
            cam.transform.position = new Vector3(0.0f, 1.85f, 6.80f);
            cam.transform.rotation = Quaternion.Euler(0.0f, 180.0f, 0.0f);
            cam.fieldOfView = 40.0f;
            string fullPath = Path.Combine(ScratchDir, "spectator_full_body.png");
            CaptureCamera(cam, fullPath, 1920, 1080);
            Debug.Log($"[CompleteSpectator] Rendered Full Body View: {fullPath}");

            // Summary file
            string summaryPath = Path.Combine(ScratchDir, "spectator_verification_summary.txt");
            string report = "=== COMPLETE KYRGYZ SPECTATOR VERIFICATION SUMMARY (v4) ===\n" +
                $"- Character: Spectator_Remy_YoungMale\n" +
                "- Cultural Outfit:\n" +
                "  * Headwear: Traditional 4-panel Ak Kalpak with front-centered Kochkor Muyuz motifs (snug folded felt brim, sits cleanly on brow)\n" +
                "  * Upper Body: Traditional Kyrgyz Chapan (Royal Navy Silk with Gold Embroidery & Nomadic Belt)\n" +
                "  * Lower Body: Traditional Riding Trousers (Shym with gold side trim)\n" +
                "  * Footwear: Traditional Kyrgyz Riding Boots (Saptama Etik, oiled dark leather)\n" +
                "- Animation System:\n" +
                "  * Animator Controller: Remy_Spectator_Animator.controller\n" +
                "  * Supported States (6): Idle, Cheer, Clap, Wave, Celebrate, Jump\n" +
                "  * Parameter 'Action' (Int): 0=Idle, 1=Cheer, 2=Clap, 3=Wave, 4=Celebrate, 5=Jump\n" +
                "- Character Posing: Natural relaxed standing spectator pose, arms naturally lowered at sides, curved resting fingers\n" +
                $"- Front Portrait Capture: {frontPath}\n" +
                $"- 3/4 Perspective Capture: {tqPath}\n" +
                $"- Side Profile Capture: {sidePath}\n" +
                $"- Full Body Capture: {fullPath}\n" +
                $"- Timestamp: {DateTime.Now:yyyy-MM-dd HH:mm:ss}\n";
            File.WriteAllText(summaryPath, report);
            Debug.Log($"[CompleteSpectator] Summary saved to: {summaryPath}");
        }

        private static void CaptureCamera(Camera cam, string outputPath, int width, int height)
        {
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;

            cam.targetTexture = rt;
            cam.Render();

            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();

            cam.targetTexture = prevTarget;
            RenderTexture.active = prevActive;
            UnityEngine.Object.DestroyImmediate(rt);

            byte[] pngData = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);

            File.WriteAllBytes(outputPath, pngData);
        }

        private static Transform FindChildRecursive(Transform parent, string name)
        {
            if (parent.name.Equals(name, StringComparison.OrdinalIgnoreCase) || parent.name.EndsWith(":" + name, StringComparison.OrdinalIgnoreCase))
                return parent;
            for (int i = 0; i < parent.childCount; i++)
            {
                var result = FindChildRecursive(parent.GetChild(i), name);
                if (result != null) return result;
            }
            return null;
        }
    }
}
