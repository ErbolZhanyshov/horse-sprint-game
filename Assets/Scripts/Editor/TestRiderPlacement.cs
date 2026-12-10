using System;
using System.IO;
using UnityEngine;
using UnityEditor;

namespace KyrgyzHorseRace.Editor
{
    public static class TestRiderPlacement
    {
        private const string HorsePrefabPath = "Assets/ithappy/Animals_FREE/Prefabs/Horse_001.prefab";
        private const string SaddleFbxPath = "Assets/Horse/Model/Kyrgyz_Saddle_Equipment.fbx";
        private const string BridleFbxPath = "Assets/Horse/Model/Kyrgyz_Bridle_MeshyHorse.fbx";
        private const string RiderFbxPath = "Assets/Characters/KyrgyzRider/NewMixamoRider/Kyrgyz_Rider_Mounted_Riding.fbx";
        private const string RiderMatPath = "Assets/Characters/KyrgyzRider/NewMixamoRider/M_KyrgyzRider_Master.mat";

        private const string ScratchDir = "/Users/bozui/.gemini/antigravity/brain/eb59019e-7a6d-4e32-a752-0efd97cc5910/scratch";

        [MenuItem("Kyrgyz At Chabysh/Test Rider Placement Alignment")]
        public static void RunTest()
        {
            GameObject horsePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HorsePrefabPath);
            GameObject saddlePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SaddleFbxPath);
            GameObject bridlePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BridleFbxPath);
            GameObject riderFbx = AssetDatabase.LoadAssetAtPath<GameObject>(RiderFbxPath);
            Material riderMat = AssetDatabase.LoadAssetAtPath<Material>(RiderMatPath);

            GameObject root = new GameObject("Test_Assembly_Root");
            try
            {
                // 1. Horse
                GameObject horse = (GameObject)PrefabUtility.InstantiatePrefab(horsePrefab, root.transform);
                horse.name = "Horse_001";
                horse.transform.localPosition = Vector3.zero;
                horse.transform.localRotation = Quaternion.identity;

                Transform spine006 = FindChild(horse.transform, "spine.006");
                Transform scull = FindChild(horse.transform, "scull");

                Debug.Log($"spine.006 worldPos: {spine006?.position}, scull worldPos: {scull?.position}");

                // 2. Saddle
                GameObject saddle = UnityEngine.Object.Instantiate(saddlePrefab);
                saddle.name = "Kyrgyz_Saddle";
                // Place saddle on horse back in world space
                saddle.transform.position = new Vector3(0f, 1.25f, 0.20f);
                saddle.transform.rotation = Quaternion.identity;
                saddle.transform.localScale = new Vector3(0.95f, 0.95f, 0.95f);
                if (spine006 != null) saddle.transform.SetParent(spine006, true);

                // 3. Bridle
                GameObject bridle = UnityEngine.Object.Instantiate(bridlePrefab);
                bridle.name = "Kyrgyz_Bridle";
                bridle.transform.position = scull != null ? scull.position : new Vector3(0f, 1.7f, 1.05f);
                bridle.transform.rotation = Quaternion.identity;
                if (scull != null) bridle.transform.SetParent(scull, true);

                // 4. Rider
                GameObject rider = UnityEngine.Object.Instantiate(riderFbx);
                rider.name = "Kyrgyz_Rider";
                // Human height ~1.65m jockey scale
                rider.transform.localScale = new Vector3(0.85f, 0.85f, 0.85f);
                // Position rider hips in saddle seat
                rider.transform.position = new Vector3(0f, 0.52f, 0.15f); // adjust so hips land at ~1.32m
                rider.transform.rotation = Quaternion.identity;

                if (riderMat != null)
                {
                    foreach (var r in rider.GetComponentsInChildren<Renderer>(true))
                    {
                        r.sharedMaterial = riderMat;
                    }
                }

                if (spine006 != null) rider.transform.SetParent(spine006, true);

                // Measure renderers
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    Debug.Log($"Renderer '{r.name}': WorldPos={r.transform.position}, BoundsCenter={r.bounds.center}, BoundsSize={r.bounds.size}");
                }

                // Render test screenshot from camera
                GameObject camGo = new GameObject("DiagCam");
                Camera cam = camGo.AddComponent<Camera>();
                camGo.transform.position = new Vector3(-2.2f, 1.6f, 1.2f);
                camGo.transform.LookAt(new Vector3(0f, 1.2f, 0.2f));

                RenderTexture rt = new RenderTexture(1280, 720, 24);
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                Texture2D tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(ScratchDir, "diag_rider_placement_test.png"), tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(camGo);

                Debug.Log("<color=#00FF66>[TestRiderPlacement] diag_rider_placement_test.png saved!</color>");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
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
