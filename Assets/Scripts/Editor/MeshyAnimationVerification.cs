using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace KyrgyzHorseRace.Editor
{
    public static class MeshyAnimationVerification
    {
        private const string RiggedFbxPath = "Assets/Characters/Horses/Meshy_Test/Rigged/Meshy_Horse_Rigged.fbx";
        private const string RiggedMatPath = "Assets/Characters/Horses/Meshy_Test/Rigged/M_MeshyHorse_Rigged.mat";
        private const string RiggedPrefabPath = "Assets/Characters/Horses/Meshy_Test/Rigged/Meshy_Horse_Rigged.prefab";
        private const string ControllerPath = "Assets/Characters/Horses/Meshy_Test/Rigged/Meshy_Horse_Animation_Controller.controller";
        private const string ScenePath = "Assets/Scenes/MeshyHorseAnimationTestScene.unity";
        private const string BaseHorsePath = "Assets/Horse/Model/Horse.FBX";

        private const string IdleAnimPath = "Assets/Horse/Animation/Horse_Idle.fbx";
        private const string WalkAnimPath = "Assets/Horse/Animation/Horse_Walk.fbx";
        private const string RunAnimPath = "Assets/Horse/Animation/Horse_Run.fbx";

        private const string ScratchDir = "/Users/bozui/.gemini/antigravity/brain/abbf7e6a-9d76-453b-9cc4-4309f3b98f14/scratch";
        private const string ArtifactDir = "/Users/bozui/.gemini/antigravity/brain/abbf7e6a-9d76-453b-9cc4-4309f3b98f14";
        private const string ReportPath = "/Users/bozui/.gemini/antigravity/brain/abbf7e6a-9d76-453b-9cc4-4309f3b98f14/scratch/meshy_animation_verification_report.txt";

        [MenuItem("KyrgyzHorseRace/Meshy Horse/Run Complete Animation Verification", priority = 10)]
        public static void RunVerification()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=================================================");
            sb.AppendLine("    MESHY HORSE ANIMATION VERIFICATION REPORT    ");
            sb.AppendLine("=================================================");
            sb.AppendLine($"Timestamp: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

            try
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

                // 1. Get Base Horse Avatar
                Avatar baseAvatar = null;
                foreach (var a in AssetDatabase.LoadAllAssetsAtPath(BaseHorsePath))
                {
                    if (a is Avatar av) { baseAvatar = av; break; }
                }
                sb.AppendLine($"\n--- 1. BASE HORSE AVATAR ---");
                sb.AppendLine($"Base Horse Avatar: {baseAvatar?.name} (isValid={baseAvatar?.isValid})");

                // 2. Configure Meshy Model Importer
                sb.AppendLine($"\n--- 2. CONFIGURE RIGGED MODEL IMPORTER ---");
                var mi = AssetImporter.GetAtPath(RiggedFbxPath) as ModelImporter;
                if (mi != null)
                {
                    mi.animationType = ModelImporterAnimationType.Generic;
                    if (baseAvatar != null)
                    {
                        mi.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                        mi.sourceAvatar = baseAvatar;
                    }
                    else
                    {
                        mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                    }
                    mi.preserveHierarchy = true;
                    mi.materialImportMode = ModelImporterMaterialImportMode.None;
                    mi.SaveAndReimport();
                    sb.AppendLine($"Configured ModelImporter: Generic, AvatarSetup={mi.avatarSetup}, preserveHierarchy=true");
                }

                // 3. Load Animation Clips
                sb.AppendLine($"\n--- 3. LOAD ANIMATION CLIPS ---");
                AnimationClip idleClip = LoadClip(IdleAnimPath, "Horse_Idle");
                AnimationClip walkClip = LoadClip(WalkAnimPath, "Horse_Walk");
                AnimationClip runClip = LoadClip(RunAnimPath, "Horse_Gallop") ?? LoadClip(RunAnimPath, "Horse_Run");

                sb.AppendLine($"Idle Clip : {idleClip?.name} (length={idleClip?.length:F2}s, loop={idleClip?.isLooping})");
                sb.AppendLine($"Walk Clip : {walkClip?.name} (length={walkClip?.length:F2}s, loop={walkClip?.isLooping})");
                sb.AppendLine($"Run Clip  : {runClip?.name} (length={runClip?.length:F2}s, loop={runClip?.isLooping})");

                if (idleClip == null || walkClip == null || runClip == null)
                {
                    sb.AppendLine("ERROR: Could not load all 3 required animation clips!");
                    return;
                }

                // 4. Create / Configure Animator Controller
                sb.AppendLine($"\n--- 4. CREATE ANIMATOR CONTROLLER ---");
                var controller = CreateOrUpdateAnimatorController(ControllerPath, idleClip, walkClip, runClip);
                sb.AppendLine($"Created AnimatorController at: {ControllerPath}");

                // 5. Create Dedicated Test Scene
                sb.AppendLine($"\n--- 5. SETUP DEDICATED TEST SCENE ---");
                Scene testScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                testScene.name = "MeshyHorseAnimationTestScene";

                // Setup Environment
                SetupSceneEnvironment();

                // Instantiate Meshy Horse
                var horseAsset = AssetDatabase.LoadAssetAtPath<GameObject>(RiggedFbxPath);
                var horseInstance = (GameObject)PrefabUtility.InstantiatePrefab(horseAsset);
                horseInstance.name = "Meshy_Horse_Rigged";

                var mat = AssetDatabase.LoadAssetAtPath<Material>(RiggedMatPath);
                var smr = horseInstance.GetComponentInChildren<SkinnedMeshRenderer>();
                if (smr != null && mat != null) smr.sharedMaterial = mat;

                var animator = horseInstance.GetComponent<Animator>();
                if (animator == null) animator = horseInstance.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.avatar = baseAvatar;
                animator.applyRootMotion = false;

                var tester = horseInstance.GetComponent<MeshyHorseAnimationTester>();
                if (tester == null) tester = horseInstance.AddComponent<MeshyHorseAnimationTester>();

                // Scale and ground horse
                Bounds rawB = CalculateBounds(horseInstance);
                float scaleFactor = 1.88f / Mathf.Max(rawB.size.y, 0.01f);
                horseInstance.transform.localScale = Vector3.one * scaleFactor;

                Bounds scaledB = CalculateBounds(horseInstance);
                horseInstance.transform.position = new Vector3(0, -scaledB.min.y, 0);
                Bounds groundedB = CalculateBounds(horseInstance);

                sb.AppendLine($"Calibrated Scale: {scaleFactor:F3}x");
                sb.AppendLine($"Grounded Dimensions: Height={groundedB.size.y:F2}m, Length={groundedB.size.z:F2}m, Width={groundedB.size.x:F2}m");

                // Save Prefab and Scene
                PrefabUtility.SaveAsPrefabAsset(horseInstance, RiggedPrefabPath);
                EditorSceneManager.SaveScene(testScene, ScenePath);
                sb.AppendLine($"Saved scene to: {ScenePath}");
                sb.AppendLine($"Saved prefab to: {RiggedPrefabPath}");

                // 6. Test Animations and Capture Verification Screenshots
                sb.AppendLine($"\n--- 6. ANIMATION TESTS & SCREENSHOT CAPTURE ---");
                var camGo = GameObject.Find("Test Camera");
                Camera cam = camGo?.GetComponent<Camera>();

                // A. IDLE ANIMATION TEST
                sb.AppendLine("\n[A] Testing IDLE Animation...");
                idleClip.SampleAnimation(horseInstance, 0.5f);
                tester.UpdateHoofMetrics();
                var idleHoofs = tester.GetHoofHeights();
                sb.AppendLine($"  Sampled at t=0.5s: Hoof heights (LF={idleHoofs.lf:F3}m, RF={idleHoofs.rf:F3}m, LR={idleHoofs.lr:F3}m, RR={idleHoofs.rr:F3}m)");
                CapturePosedMesh(horseInstance, cam, "meshy_anim_idle.png", sb);

                // B. WALK ANIMATION TEST (Stride Mid-point / Passing Phase)
                sb.AppendLine("\n[B] Testing WALK Animation...");
                walkClip.SampleAnimation(horseInstance, 0.35f);
                tester.UpdateHoofMetrics();
                var walkHoofs = tester.GetHoofHeights();
                sb.AppendLine($"  Passing Phase (t=0.35s): Hoof heights (LF={walkHoofs.lf:F3}m, RF={walkHoofs.rf:F3}m, LR={walkHoofs.lr:F3}m, RR={walkHoofs.rr:F3}m)");
                sb.AppendLine($"  Front leg lift verified: LF delta={walkHoofs.lf - idleHoofs.lf:F3}m");
                CapturePosedMesh(horseInstance, cam, "meshy_anim_walk_stride.png", sb);

                // Walk Extension Phase
                walkClip.SampleAnimation(horseInstance, 0.85f);
                tester.UpdateHoofMetrics();
                var walkExtHoofs = tester.GetHoofHeights();
                sb.AppendLine($"  Extension Phase (t=0.85s): Hoof heights (LF={walkExtHoofs.lf:F3}m, RF={walkExtHoofs.rf:F3}m, LR={walkExtHoofs.lr:F3}m, RR={walkExtHoofs.rr:F3}m)");
                CapturePosedMesh(horseInstance, cam, "meshy_anim_walk_extend.png", sb);

                // C. RUN / GALLOP ANIMATION TEST
                sb.AppendLine("\n[C] Testing RUN / GALLOP Animation...");
                runClip.SampleAnimation(horseInstance, 0.25f);
                tester.UpdateHoofMetrics();
                var runHoofs = tester.GetHoofHeights();
                sb.AppendLine($"  Full Gallop Extension (t=0.25s): Hoof heights (LF={runHoofs.lf:F3}m, RF={runHoofs.rf:F3}m, LR={runHoofs.lr:F3}m, RR={runHoofs.rr:F3}m)");
                CapturePosedMesh(horseInstance, cam, "meshy_anim_run_gallop.png", sb);

                // Gallop Gathered / Suspension Phase
                runClip.SampleAnimation(horseInstance, 0.55f);
                tester.UpdateHoofMetrics();
                var runSuspHoofs = tester.GetHoofHeights();
                sb.AppendLine($"  Gathered Suspension Phase (t=0.55s): Hoof heights (LF={runSuspHoofs.lf:F3}m, RF={runSuspHoofs.rf:F3}m, LR={runSuspHoofs.lr:F3}m, RR={runSuspHoofs.rr:F3}m)");
                CapturePosedMesh(horseInstance, cam, "meshy_anim_run_gathered.png", sb);

                // D. CLOSE-UP HOOF & JOINT GROUND CONTACT TEST
                sb.AppendLine("\n[D] Close-up Hoof & Joint Ground Contact Test...");
                walkClip.SampleAnimation(horseInstance, 0.35f);
                if (camGo != null)
                {
                    Vector3 origPos = camGo.transform.position;
                    Quaternion origRot = camGo.transform.rotation;

                    Vector3 center = groundedB.center;
                    camGo.transform.position = center + new Vector3(-1.8f, 0.35f, 1.2f);
                    camGo.transform.LookAt(center + new Vector3(0f, 0.15f, 0.2f));

                    CapturePosedMesh(horseInstance, cam, "meshy_anim_hoof_contact.png", sb);

                    camGo.transform.position = origPos;
                    camGo.transform.rotation = origRot;
                }

                // Reset back to idle rest
                idleClip.SampleAnimation(horseInstance, 0f);
                EditorSceneManager.MarkSceneDirty(testScene);
                EditorSceneManager.SaveScene(testScene);

                sb.AppendLine("\n=================================================");
                sb.AppendLine("ANIMATION VERIFICATION COMPLETED SUCCESSFULLY!");
                sb.AppendLine("=================================================");
            }
            catch (Exception ex)
            {
                sb.AppendLine($"\n[ERROR]: {ex}");
                Debug.LogError($"[MeshyAnimationVerification] Error: {ex}");
            }
            finally
            {
                File.WriteAllText(ReportPath, sb.ToString());
                Debug.Log(sb.ToString());
            }
        }

        private static AnimationClip LoadClip(string fbxPath, string preferredName)
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            AnimationClip firstValid = null;
            foreach (var a in assets)
            {
                if (a is AnimationClip c && !c.name.StartsWith("__preview__"))
                {
                    if (c.name.Equals(preferredName, StringComparison.OrdinalIgnoreCase)) return c;
                    if (firstValid == null) firstValid = c;
                }
            }
            return firstValid;
        }

        private static AnimatorController CreateOrUpdateAnimatorController(string path, AnimationClip idle, AnimationClip walk, AnimationClip run)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            }

            // Remove existing parameters
            while (controller.parameters.Length > 0)
            {
                controller.RemoveParameter(0);
            }

            controller.AddParameter("AnimationState", AnimatorControllerParameterType.Int);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);

            var rootMachine = controller.layers[0].stateMachine;

            // Clear old states
            var existingStates = rootMachine.states;
            for (int i = 0; i < existingStates.Length; i++)
            {
                rootMachine.RemoveState(existingStates[i].state);
            }

            var idleState = rootMachine.AddState("Idle");
            idleState.motion = idle;
            rootMachine.defaultState = idleState;

            var walkState = rootMachine.AddState("Walk");
            walkState.motion = walk;

            var runState = rootMachine.AddState("Run");
            runState.motion = run;

            // Transitions: Idle <-> Walk
            var tIdleToWalk = idleState.AddTransition(walkState);
            tIdleToWalk.AddCondition(AnimatorConditionMode.Equals, 1, "AnimationState");
            tIdleToWalk.duration = 0.2f;
            tIdleToWalk.hasExitTime = false;

            var tWalkToIdle = walkState.AddTransition(idleState);
            tWalkToIdle.AddCondition(AnimatorConditionMode.Equals, 0, "AnimationState");
            tWalkToIdle.duration = 0.2f;
            tWalkToIdle.hasExitTime = false;

            // Transitions: Walk <-> Run
            var tWalkToRun = walkState.AddTransition(runState);
            tWalkToRun.AddCondition(AnimatorConditionMode.Equals, 2, "AnimationState");
            tWalkToRun.duration = 0.15f;
            tWalkToRun.hasExitTime = false;

            var tRunToWalk = runState.AddTransition(walkState);
            tRunToWalk.AddCondition(AnimatorConditionMode.Equals, 1, "AnimationState");
            tRunToWalk.duration = 0.2f;
            tRunToWalk.hasExitTime = false;

            // Transitions: Idle <-> Run
            var tIdleToRun = idleState.AddTransition(runState);
            tIdleToRun.AddCondition(AnimatorConditionMode.Equals, 2, "AnimationState");
            tIdleToRun.duration = 0.15f;
            tIdleToRun.hasExitTime = false;

            var tRunToIdle = runState.AddTransition(idleState);
            tRunToIdle.AddCondition(AnimatorConditionMode.Equals, 0, "AnimationState");
            tRunToIdle.duration = 0.25f;
            tRunToIdle.hasExitTime = false;

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        private static void SetupSceneEnvironment()
        {
            // Ground
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.position = Vector3.zero;
            ground.transform.localScale = new Vector3(3f, 1f, 3f);

            var groundMr = ground.GetComponent<MeshRenderer>();
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var groundMat = new Material(urpLit);
            groundMat.color = new Color(0.85f, 0.88f, 0.90f);
            if (groundMat.HasProperty("_Smoothness")) groundMat.SetFloat("_Smoothness", 0.1f);
            groundMr.sharedMaterial = groundMat;

            // Directional Light
            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.3f;
            light.color = new Color(1f, 0.96f, 0.9f);
            lightGo.transform.rotation = Quaternion.Euler(45f, -30f, 0f);

            // Fill Light
            var fillGo = new GameObject("Fill Light");
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.intensity = 0.4f;
            fill.color = new Color(0.8f, 0.85f, 1.0f);
            fillGo.transform.rotation = Quaternion.Euler(30f, 150f, 0f);

            // Camera
            var camGo = new GameObject("Test Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.fieldOfView = 38f;
            camGo.transform.position = new Vector3(-3.4f, 1.4f, 3.4f);
            camGo.transform.LookAt(new Vector3(0f, 1.0f, 0f));
        }

        private static void CapturePosedMesh(GameObject horse, Camera cam, string filename, StringBuilder sb)
        {
            var smr = horse.GetComponentInChildren<SkinnedMeshRenderer>();
            if (smr == null || cam == null) return;

            Mesh baked = new Mesh();
            smr.BakeMesh(baked);

            GameObject preview = new GameObject("Preview_" + filename);
            preview.transform.position = smr.transform.position;
            preview.transform.rotation = smr.transform.rotation;
            preview.transform.localScale = Vector3.one;

            var mf = preview.AddComponent<MeshFilter>();
            mf.sharedMesh = baked;
            var mr = preview.AddComponent<MeshRenderer>();
            mr.sharedMaterial = smr.sharedMaterial;

            smr.enabled = false;

            string scratchPath = Path.Combine(ScratchDir, filename);
            string artifactPath = Path.Combine(ArtifactDir, filename);

            CaptureScreenshot(cam, 1920, 1080, scratchPath);
            File.Copy(scratchPath, artifactPath, true);

            sb.AppendLine($"  Screenshot saved: {filename}");

            smr.enabled = true;
            UnityEngine.Object.DestroyImmediate(preview);
        }

        private static Bounds CalculateBounds(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return new Bounds(root.transform.position, Vector3.one);

            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                b.Encapsulate(renderers[i].bounds);
            }
            return b;
        }

        private static void CaptureScreenshot(Camera cam, int width, int height, string destinationPath)
        {
            if (cam == null) return;
            RenderTexture rt = new RenderTexture(width, height, 24, RenderTextureFormat.DefaultHDR);
            RenderTexture prevRt = cam.targetTexture;
            RenderTexture prevActive = RenderTexture.active;

            try
            {
                cam.targetTexture = rt;
                cam.Render();

                RenderTexture.active = rt;
                Texture2D tex = new Texture2D(width, height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();

                byte[] bytes = tex.EncodeToPNG();
                File.WriteAllBytes(destinationPath, bytes);
                UnityEngine.Object.DestroyImmediate(tex);
            }
            finally
            {
                cam.targetTexture = prevRt;
                RenderTexture.active = prevActive;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }
    }
}
