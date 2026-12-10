using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace KyrgyzHorseRace.Editor
{
    public static class TestSkinDeformation
    {
        private const string ScratchDir = "/Users/bozui/.gemini/antigravity/brain/abbf7e6a-9d76-453b-9cc4-4309f3b98f14/scratch";
        private const string ArtifactDir = "/Users/bozui/.gemini/antigravity/brain/abbf7e6a-9d76-453b-9cc4-4309f3b98f14";

        [MenuItem("KyrgyzHorseRace/Meshy Horse/Test Skin Deformation", priority = 3)]
        public static void Run()
        {
            try
            {
                var scene = EditorSceneManager.OpenScene("Assets/Scenes/MeshyHorseTestScene.unity", OpenSceneMode.Single);
                var horse = GameObject.Find("Meshy_Horse_Rigged");
                if (horse == null)
                {
                    Debug.LogError("Meshy_Horse_Rigged not found in scene!");
                    return;
                }

                var smr = horse.GetComponentInChildren<SkinnedMeshRenderer>();
                var camGo = GameObject.Find("Main Camera");
                var cam = camGo?.GetComponent<Camera>();

                var leftArm = FindChild(horse.transform, "LeftArm");
                var leftForeArm = FindChild(horse.transform, "LeftForeArm");
                var neck = FindChild(horse.transform, "Neck1");
                var head = FindChild(horse.transform, "Head");
                var tail = FindChild(horse.transform, "Tail1");

                // Rotate joints noticeably to showcase skin deformation
                // Left front leg: raise forward and bend knee
                if (leftArm != null) leftArm.localRotation = Quaternion.Euler(30f, 0f, 10f);
                if (leftForeArm != null) leftForeArm.localRotation = Quaternion.Euler(-60f, 0f, 0f);
                // Neck and head: turn to the left and tilt down
                if (neck != null) neck.localRotation = Quaternion.Euler(15f, 35f, 5f);
                if (head != null) head.localRotation = Quaternion.Euler(10f, 20f, -10f);
                // Tail: swish to the side
                if (tail != null) tail.localRotation = Quaternion.Euler(-25f, 30f, 0f);

                Mesh bakedPosed = new Mesh();
                smr.BakeMesh(bakedPosed);

                Debug.Log($"[TestSkinDeformation] bakedPosed bounds: center={bakedPosed.bounds.center}, size={bakedPosed.bounds.size}");

                // Create preview object at origin with scale (1,1,1) because baked vertices are already in SMR local space
                GameObject preview = new GameObject("Posed_Preview");
                preview.transform.position = smr.transform.position;
                preview.transform.rotation = smr.transform.rotation;
                preview.transform.localScale = Vector3.one;

                var mf = preview.AddComponent<MeshFilter>();
                mf.sharedMesh = bakedPosed;
                var mr = preview.AddComponent<MeshRenderer>();
                mr.sharedMaterial = smr.sharedMaterial;

                // Hide original SMR for clean screenshot
                smr.enabled = false;

                // 1. Full body posed screenshot (same camera angle as rest view)
                string defPath = Path.Combine(ScratchDir, "meshy_rigged_posed_deformation.png");
                string defArt = Path.Combine(ArtifactDir, "meshy_rigged_posed_deformation.png");
                CaptureScreenshot(cam, 1920, 1080, defPath);
                File.Copy(defPath, defArt, true);

                // 2. Close-up view of front leg and neck/head deformation
                Vector3 originalCamPos = camGo.transform.position;
                Quaternion originalCamRot = camGo.transform.rotation;

                // Position camera focused closely on the bent leg and curved neck
                Vector3 horseCenter = mr.bounds.center;
                camGo.transform.position = horseCenter + new Vector3(-1.75f, 0.45f, 1.75f);
                camGo.transform.LookAt(horseCenter + new Vector3(-0.1f, 0.25f, 0.35f));

                string closePath = Path.Combine(ScratchDir, "meshy_rigged_joint_closeup.png");
                string closeArt = Path.Combine(ArtifactDir, "meshy_rigged_joint_closeup.png");
                CaptureScreenshot(cam, 1920, 1080, closePath);
                File.Copy(closePath, closeArt, true);

                // Restore camera and scene
                camGo.transform.position = originalCamPos;
                camGo.transform.rotation = originalCamRot;
                smr.enabled = true;
                UnityEngine.Object.DestroyImmediate(preview);

                // Reset bone rotations
                if (leftArm != null) leftArm.localRotation = Quaternion.identity;
                if (leftForeArm != null) leftForeArm.localRotation = Quaternion.identity;
                if (neck != null) neck.localRotation = Quaternion.identity;
                if (head != null) head.localRotation = Quaternion.identity;
                if (tail != null) tail.localRotation = Quaternion.identity;

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);

                Debug.Log("[TestSkinDeformation] Posed deformation and close-up screenshots successfully updated!");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[TestSkinDeformation] Exception: {ex}");
            }
        }

        private static Transform FindChild(Transform p, string n)
        {
            if (p.name == n) return p;
            foreach (Transform c in p)
            {
                var r = FindChild(c, n);
                if (r != null) return r;
            }
            return null;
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
