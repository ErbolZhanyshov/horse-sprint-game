using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace KyrgyzHorseRace.Editor
{
    public static class HorseRiderSetup
    {
        private const string HorsePrefabPath = "Assets/Horse/Prefabs/Player_Horse.prefab";
        private const string RiderModelPath = "Assets/Crowd/Models/Animated/Male_LongSleeve.fbx";
        private const string KalpakPrefabPath = "Assets/Characters/AkKalpak/Prefabs/AkKalpak.prefab";
        private const string ScenePath = "Assets/Scenes/KyrgyzHorseRace.unity";
        private const string ArtifactDir = "/Users/bozui/.gemini/antigravity/brain/e7375dc7-05ee-467b-ad44-e6853d0d9efb";

        // Materials
        private const string MatShirt = "Assets/Crowd/Materials/M_Crowd_Shirt_Crimson.mat";
        private const string MatPants = "Assets/Crowd/Materials/M_Crowd_Pants_Brown.mat";
        private const string MatShoes = "Assets/Crowd/Materials/M_Crowd_Shoes_DarkBrown.mat";
        private const string MatSkin = "Assets/Crowd/Materials/M_Crowd_Skin_Tan.mat";
        private const string MatHair = "Assets/Crowd/Materials/M_Crowd_Hair_Black.mat";
        private const string MatEyes = "Assets/Crowd/Materials/M_Crowd_Eyes.mat";

        [MenuItem("KyrgyzHorseRace/Rider/Mount Rider on Horse")]
        public static void MountRiderOnHorse()
        {
            Debug.Log("[HorseRiderSetup] === Starting Rider Creation & Mounting ===");

            // 1. Ensure scene is open
            if (SceneManager.GetActiveScene().path != ScenePath)
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            // 2. Load horse prefab
            GameObject horsePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HorsePrefabPath);
            if (horsePrefab == null)
            {
                Debug.LogError($"Cannot find horse prefab at {HorsePrefabPath}");
                return;
            }

            // 3. Instantiate horse for prefab editing
            GameObject horseGo = (GameObject)PrefabUtility.InstantiatePrefab(horsePrefab);
            horseGo.name = "Player_Horse";
            horseGo.transform.position = Vector3.zero;
            horseGo.transform.rotation = Quaternion.identity;

            // Clean up existing rider if any
            var existingRider = horseGo.transform.Find("Player_Rider");
            if (existingRider != null) Object.DestroyImmediate(existingRider.gameObject);

            // 4. Instantiate Rider model
            GameObject riderModel = AssetDatabase.LoadAssetAtPath<GameObject>(RiderModelPath);
            if (riderModel == null)
            {
                Debug.LogError($"Cannot find rider model at {RiderModelPath}");
                Object.DestroyImmediate(horseGo);
                return;
            }

            GameObject riderGo = Object.Instantiate(riderModel);
            riderGo.name = "Player_Rider";
            riderGo.transform.position = Vector3.zero;
            riderGo.transform.rotation = Quaternion.identity;

            // Remove Animator component so manual bone posing is permanent
            var anim = riderGo.GetComponent<Animator>();
            if (anim != null) Object.DestroyImmediate(anim);

            // 5. Configure Rider Materials
            ApplyRiderMaterials(riderGo);

            // 6. Scale rider to athletic jockey proportion
            float riderScale = 0.255f;
            riderGo.transform.localScale = new Vector3(riderScale, riderScale, riderScale);

            // 7. Apply Seated Riding Posture using 3D bone directional vectors
            PoseRiderDirectional(riderGo.transform, horseGo.transform);

            // 8. Mathematically align rider pelvis directly onto horse saddle surface
            Transform riderHips = FindChildRecursive(riderGo.transform, "Hips");
            Transform horseSpine = FindChildRecursive(horseGo.transform, "Spine1") ?? FindChildRecursive(horseGo.transform, "Spine");

            Vector3 targetSaddleWorldPos;
            if (horseSpine != null)
            {
                targetSaddleWorldPos = horseSpine.position + horseGo.transform.up * 0.16f + horseGo.transform.forward * -0.05f;
            }
            else
            {
                targetSaddleWorldPos = horseGo.transform.position + horseGo.transform.up * (1.02f * 1.35f);
            }

            Vector3 hipsWorldOffset = riderHips != null ? (riderHips.position - riderGo.transform.position) : Vector3.zero;
            riderGo.transform.position = targetSaddleWorldPos - hipsWorldOffset;

            // Parent rider to horse preserving world position
            riderGo.transform.SetParent(horseGo.transform, true);

            Debug.Log($"[HorseRiderSetup] Rider seated on saddle. WorldPos: {riderGo.transform.position}, LocalPos: {riderGo.transform.localPosition}, LossyScale: {riderGo.transform.lossyScale}");

            // 9. Attach Ak-Kalpak hat to Head bone
            AttachAkKalpak(riderGo.transform);

            // 10. Add and configure HorseRider component
            var riderComp = riderGo.GetComponent<HorseRider>();
            if (riderComp == null) riderComp = riderGo.AddComponent<HorseRider>();

            riderComp.horseController = horseGo.GetComponent<HorseController>();
            riderComp.horseHeadBone = FindChildRecursive(horseGo.transform, "Head");
            riderComp.showReins = true;

            // 11. Save back to Prefab
            PrefabUtility.SaveAsPrefabAsset(horseGo, HorsePrefabPath);
            Debug.Log($"[HorseRiderSetup] Player_Horse prefab saved with Player_Rider at {HorsePrefabPath}");

            Object.DestroyImmediate(horseGo);
            AssetDatabase.SaveAssets();

            // 12. Update Scene instance
            UpdateSceneInstance();

            // 13. Capture verification views
            CaptureRiderVerificationScreenshots();

            Debug.Log("[HorseRiderSetup] Rider mounting & verification completed successfully!");
        }

        private static void ApplyRiderMaterials(GameObject riderGo)
        {
            Material mShirt = AssetDatabase.LoadAssetAtPath<Material>(MatShirt);
            Material mPants = AssetDatabase.LoadAssetAtPath<Material>(MatPants);
            Material mShoes = AssetDatabase.LoadAssetAtPath<Material>(MatShoes);
            Material mSkin = AssetDatabase.LoadAssetAtPath<Material>(MatSkin);
            Material mHair = AssetDatabase.LoadAssetAtPath<Material>(MatHair);
            Material mEyes = AssetDatabase.LoadAssetAtPath<Material>(MatEyes);

            var rnds = riderGo.GetComponentsInChildren<Renderer>(true);
            foreach (var rnd in rnds)
            {
                var newMats = new Material[rnd.sharedMaterials.Length];
                for (int s = 0; s < rnd.sharedMaterials.Length; s++)
                {
                    var oldMat = rnd.sharedMaterials[s];
                    string slotName = oldMat != null ? oldMat.name.ToLowerInvariant() : "";

                    if (slotName.Contains("skin")) newMats[s] = mSkin;
                    else if (slotName.Contains("hair")) newMats[s] = mHair;
                    else if (slotName.Contains("eye")) newMats[s] = mEyes;
                    else if (slotName.Contains("pant") || slotName.Contains("trouser") || slotName.Contains("bottom")) newMats[s] = mPants;
                    else if (slotName.Contains("shoe") || slotName.Contains("boot") || slotName.Contains("foot")) newMats[s] = mShoes;
                    else if (slotName.Contains("shirt") || slotName.Contains("top") || slotName.Contains("jacket")) newMats[s] = mShirt;
                    else
                    {
                        if (s == 0) newMats[s] = mPants;
                        else if (s == 1) newMats[s] = mShirt;
                        else if (s == 2) newMats[s] = mShoes;
                        else if (s == 3) newMats[s] = mSkin;
                        else if (s == 4) newMats[s] = mHair;
                        else newMats[s] = mEyes;
                    }
                }
                rnd.sharedMaterials = newMats;
                rnd.receiveShadows = true;
                rnd.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
        }

        private static void AttachAkKalpak(Transform riderTransform)
        {
            Transform headBone = FindChildRecursive(riderTransform, "Head");
            if (headBone == null) return;

            GameObject kalpakPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(KalpakPrefabPath);
            if (kalpakPrefab == null)
            {
                Debug.LogError($"Cannot find kalpak prefab at {KalpakPrefabPath}");
                return;
            }

            GameObject kalpakInstance = Object.Instantiate(kalpakPrefab);
            kalpakInstance.name = "AkKalpak_Hat";

            // Adult Ak-Kalpak hat is 0.22m wide. AkKalpak.obj raw mesh width is 0.533m.
            kalpakInstance.transform.localScale = new Vector3(0.412f, 0.412f, 0.412f);

            // Snug fit directly on crown of hair
            kalpakInstance.transform.position = headBone.position + Vector3.up * 0.088f + headBone.forward * 0.015f;
            kalpakInstance.transform.rotation = Quaternion.Euler(-8f, headBone.eulerAngles.y, 0f);

            // Parent to head bone preserving exact world position and scale
            kalpakInstance.transform.SetParent(headBone, true);

            var rnds = kalpakInstance.GetComponentsInChildren<Renderer>(true);
            foreach (var r in rnds)
            {
                r.receiveShadows = true;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }

            Debug.Log($"[AttachAkKalpak] Hat attached snugly. WorldPos: {kalpakInstance.transform.position}, LossyScale: {kalpakInstance.transform.lossyScale}");
        }

        private static void PoseRiderDirectional(Transform riderRoot, Transform horseRoot)
        {
            Transform abdomen = FindChildRecursive(riderRoot, "Abdomen");
            Transform torso = FindChildRecursive(riderRoot, "Torso");
            Transform neck = FindChildRecursive(riderRoot, "Neck");
            Transform head = FindChildRecursive(riderRoot, "Head");

            Transform upperLegL = FindChildRecursive(riderRoot, "UpperLeg.L");
            Transform lowerLegL = FindChildRecursive(riderRoot, "LowerLeg.L");
            Transform footL = FindChildRecursive(riderRoot, "Foot.L");

            Transform upperLegR = FindChildRecursive(riderRoot, "UpperLeg.R");
            Transform lowerLegR = FindChildRecursive(riderRoot, "LowerLeg.R");
            Transform footR = FindChildRecursive(riderRoot, "Foot.R");

            Transform upperArmL = FindChildRecursive(riderRoot, "UpperArm.L");
            Transform lowerArmL = FindChildRecursive(riderRoot, "LowerArm.L");
            Transform palmL = FindChildRecursive(riderRoot, "Palm.L");

            Transform shoulderR = FindChildRecursive(riderRoot, "Shoulder.R");
            Transform upperArmR = FindChildRecursive(riderRoot, "UpperArm.R");
            Transform lowerArmR = FindChildRecursive(riderRoot, "LowerArm.R");
            Transform palmR = FindChildRecursive(riderRoot, "Palm.R");

            // 1. Spine / Torso racing lean
            if (abdomen != null) abdomen.localEulerAngles = new Vector3(18f, 0f, 0f);
            if (torso != null) torso.localEulerAngles = new Vector3(14f, 0f, 0f);
            if (neck != null) neck.localEulerAngles = new Vector3(-8f, 0f, 0f);
            if (head != null) head.localEulerAngles = new Vector3(-14f, 0f, 0f);

            // 2. Thighs: aim forward, outward, and downward hugging the horse barrel
            // Left Thigh: forward, left, down
            if (upperLegL != null && lowerLegL != null)
            {
                Vector3 currentThighL = (lowerLegL.position - upperLegL.position).normalized;
                Vector3 targetThighL = (horseRoot.forward * 0.42f + horseRoot.right * -0.45f + horseRoot.up * -0.45f).normalized;
                upperLegL.rotation = Quaternion.FromToRotation(currentThighL, targetThighL) * upperLegL.rotation;
            }

            // Right Thigh: forward, right, down
            if (upperLegR != null && lowerLegR != null)
            {
                Vector3 currentThighR = (lowerLegR.position - upperLegR.position).normalized;
                Vector3 targetThighR = (horseRoot.forward * 0.42f + horseRoot.right * 0.45f + horseRoot.up * -0.45f).normalized;
                upperLegR.rotation = Quaternion.FromToRotation(currentThighR, targetThighR) * upperLegR.rotation;
            }

            // 3. Calves / Lower Legs: from knee hanging downward along horse flanks into stirrups
            if (lowerLegL != null && footL != null)
            {
                Vector3 currentCalfL = (footL.position - lowerLegL.position).normalized;
                Vector3 targetCalfL = (horseRoot.up * -0.92f + horseRoot.forward * 0.08f + horseRoot.right * -0.12f).normalized;
                lowerLegL.rotation = Quaternion.FromToRotation(currentCalfL, targetCalfL) * lowerLegL.rotation;
                footL.localEulerAngles = new Vector3(275f, 338f, 180f);
            }

            if (lowerLegR != null && footR != null)
            {
                Vector3 currentCalfR = (footR.position - lowerLegR.position).normalized;
                Vector3 targetCalfR = (horseRoot.up * -0.92f + horseRoot.forward * 0.08f + horseRoot.right * 0.12f).normalized;
                lowerLegR.rotation = Quaternion.FromToRotation(currentCalfR, targetCalfR) * lowerLegR.rotation;
                footR.localEulerAngles = new Vector3(275f, 22f, 180f);
            }

            // 4. Arms: reaching forward holding reins near horse withers
            if (upperArmL != null && lowerArmL != null)
            {
                Vector3 currentArmL = (lowerArmL.position - upperArmL.position).normalized;
                Vector3 targetArmL = (horseRoot.forward * 0.50f + horseRoot.up * -0.40f + horseRoot.right * 0.15f).normalized;
                upperArmL.rotation = Quaternion.FromToRotation(currentArmL, targetArmL) * upperArmL.rotation;
            }

            if (lowerArmL != null && palmL != null)
            {
                Vector3 currentForearmL = (palmL.position - lowerArmL.position).normalized;
                Vector3 targetForearmL = (horseRoot.forward * 0.65f + horseRoot.up * -0.20f + horseRoot.right * 0.15f).normalized;
                lowerArmL.rotation = Quaternion.FromToRotation(currentForearmL, targetForearmL) * lowerArmL.rotation;
            }

            if (upperArmR != null && lowerArmR != null)
            {
                Vector3 currentArmR = (lowerArmR.position - upperArmR.position).normalized;
                Vector3 targetArmR = (horseRoot.forward * 0.50f + horseRoot.up * -0.40f + horseRoot.right * -0.15f).normalized;
                upperArmR.rotation = Quaternion.FromToRotation(currentArmR, targetArmR) * upperArmR.rotation;
            }

            if (lowerArmR != null && palmR != null)
            {
                Vector3 currentForearmR = (palmR.position - lowerArmR.position).normalized;
                Vector3 targetForearmR = (horseRoot.forward * 0.65f + horseRoot.up * -0.20f + horseRoot.right * -0.15f).normalized;
                lowerArmR.rotation = Quaternion.FromToRotation(currentForearmR, targetForearmR) * lowerArmR.rotation;
            }
        }

        private static void UpdateSceneInstance()
        {
            GameObject horsePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HorsePrefabPath);
            if (horsePrefab == null)
            {
                Debug.LogError($"Cannot load horse prefab at {HorsePrefabPath}");
                return;
            }

            GameObject sceneHorse = GameObject.Find("Player_Horse");
            Vector3 currentPos = new Vector3(-0.06f, 0.05f, 0f);
            Quaternion currentRot = Quaternion.identity;

            if (sceneHorse != null)
            {
                currentPos = sceneHorse.transform.position;
                currentRot = sceneHorse.transform.rotation;
                Object.DestroyImmediate(sceneHorse);
            }

            GameObject newInstance = (GameObject)PrefabUtility.InstantiatePrefab(horsePrefab);
            newInstance.name = "Player_Horse";
            newInstance.transform.position = currentPos;
            newInstance.transform.rotation = currentRot;

            // Re-link camera target
            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                var racingCam = mainCam.GetComponent<HorseRacingCamera>();
                if (racingCam != null)
                {
                    racingCam.target = newInstance.transform;
                    racingCam.horseController = newInstance.GetComponent<HorseController>();
                    racingCam.SnapToTarget();
                }
            }

            // Re-link RaceManager
            GameObject raceMgr = GameObject.Find("RaceManager");
            if (raceMgr != null)
            {
                var mgr = raceMgr.GetComponent<HorseRaceManager>();
                if (mgr != null)
                {
                    mgr.horse = newInstance.GetComponent<HorseController>();
                }
            }

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            Debug.Log("[HorseRiderSetup] Scene instance Player_Horse replaced with rider attached.");
        }

        [MenuItem("KyrgyzHorseRace/Rider/Capture Rider Verification Views")]
        public static void CaptureRiderVerificationScreenshots()
        {
            Debug.Log("[HorseRiderSetup] === Capturing Rider Verification Views ===");
            if (!Directory.Exists(ArtifactDir)) Directory.CreateDirectory(ArtifactDir);

            if (SceneManager.GetActiveScene().path != ScenePath)
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            GameObject horseGo = GameObject.Find("Player_Horse");
            if (horseGo == null)
            {
                Debug.LogError("Cannot find Player_Horse in scene!");
                return;
            }

            Camera mainCam = Camera.main;
            if (mainCam == null)
            {
                Debug.LogError("No main camera found!");
                return;
            }

            Vector3 origPos = mainCam.transform.position;
            Quaternion origRot = mainCam.transform.rotation;
            float origFov = mainCam.fieldOfView;

            // 1. Start Gate Gameplay Chase Camera View
            CaptureCameraView(mainCam, Path.Combine(ArtifactDir, "rider_gameplay_start_gate.png"));

            // 2. Close-up Side Profile (Saddle, Rider, Ak-Kalpak, Stirrups)
            Vector3 saddlePos = horseGo.transform.position + Vector3.up * 1.35f + horseGo.transform.forward * 0.1f;
            mainCam.transform.position = saddlePos + horseGo.transform.right * 2.5f + horseGo.transform.forward * 0.2f + Vector3.up * 0.15f;
            mainCam.transform.LookAt(saddlePos);
            mainCam.fieldOfView = 36f;
            CaptureCameraView(mainCam, Path.Combine(ArtifactDir, "rider_close_up_profile.png"));

            // 3. Front 3-Quarter View (Ak-Kalpak, Tunic, Hands holding Reins, Horse Head)
            mainCam.transform.position = saddlePos + horseGo.transform.forward * 2.3f + horseGo.transform.right * 1.7f + Vector3.up * 0.25f;
            mainCam.transform.LookAt(saddlePos + Vector3.up * -0.1f);
            mainCam.fieldOfView = 38f;
            CaptureCameraView(mainCam, Path.Combine(ArtifactDir, "rider_front_quarter_reins.png"));

            // 4. Track Panorama View (Spectators, Rider, Track, Fences, Steppe)
            mainCam.transform.position = horseGo.transform.position + horseGo.transform.right * -6.5f + horseGo.transform.forward * -3.0f + Vector3.up * 3.0f;
            mainCam.transform.LookAt(horseGo.transform.position + horseGo.transform.forward * 8.0f + Vector3.up * 1.2f);
            mainCam.fieldOfView = 52f;
            CaptureCameraView(mainCam, Path.Combine(ArtifactDir, "rider_track_action_view.png"));

            // Restore camera
            mainCam.transform.position = origPos;
            mainCam.transform.rotation = origRot;
            mainCam.fieldOfView = origFov;

            Debug.Log("[HorseRiderSetup] All rider verification screenshots captured successfully!");
        }

        private static void CaptureCameraView(Camera cam, string outputPath)
        {
            RenderTexture rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            rt.antiAliasing = 4;
            var prevTarget = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();

            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            tex.Apply();

            byte[] bytes = tex.EncodeToPNG();
            File.WriteAllBytes(outputPath, bytes);

            cam.targetTexture = prevTarget;
            RenderTexture.active = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);

            Debug.Log($"[HorseRiderSetup] Captured: {outputPath}");
        }

        private static Transform FindChildRecursive(Transform parent, string name)
        {
            if (parent.name == name) return parent;
            for (int i = 0; i < parent.childCount; i++)
            {
                var result = FindChildRecursive(parent.GetChild(i), name);
                if (result != null) return result;
            }
            return null;
        }
    }
}
