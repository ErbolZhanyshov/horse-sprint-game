using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace KyrgyzHorseRace.Editor
{
    public static class BakeSocketedMeshes
    {
        private const string ScenePath = "Assets/KyrgyzWorld/Scenes/KyrgyzWorld_HorseRider_Test.unity";
        private const string PrefabPath = "Assets/Characters/KyrgyzRider/MeshyHorse_With_KyrgyzRider.prefab";
        private const string OutputDir = "Assets/Characters/KyrgyzRider/SocketedMeshes";

        [MenuItem("Kyrgyz At Chabysh/Bake Socketed Rider & Tack Meshes", priority = 35)]
        public static void BakeAndApply()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.Log("[BakeSocketedMeshes] Exiting Play Mode first...");
                EditorApplication.isPlaying = false;
                return;
            }

            if (!AssetDatabase.IsValidFolder(OutputDir))
            {
                AssetDatabase.CreateFolder("Assets/Characters/KyrgyzRider", "SocketedMeshes");
            }

            // 1. Load the Prefab
            GameObject prefabRoot = PrefabUtility.LoadPrefabContents(PrefabPath);
            if (prefabRoot == null)
            {
                Debug.LogError($"[BakeSocketedMeshes] Could not load prefab at {PrefabPath}");
                return;
            }

            try
            {
                Transform riderT = FindChild(prefabRoot.transform, "Kyrgyz_Rider");
                Transform equipT = FindChild(prefabRoot.transform, "Kyrgyz_Riding_Equipment");
                Transform bridleT = FindChild(prefabRoot.transform, "Kyrgyz_Bridle");

                if (riderT != null)
                {
                    BakeTransformIntoMesh(riderT, Path.Combine(OutputDir, "Kyrgyz_Rider_SpineSocket.asset"));
                }
                if (equipT != null)
                {
                    BakeTransformIntoMesh(equipT, Path.Combine(OutputDir, "Kyrgyz_Equipment_SpineSocket.asset"));
                }
                if (bridleT != null)
                {
                    BakeTransformIntoMesh(bridleT, Path.Combine(OutputDir, "Kyrgyz_Bridle_HeadSocket.asset"));
                }

                // Save updated prefab
                PrefabUtility.SaveAsPrefabAsset(prefabRoot, PrefabPath);
                Debug.Log("<color=#00FF66><b>[BakeSocketedMeshes] Successfully updated MeshyHorse_With_KyrgyzRider.prefab with socketed meshes!</b></color>");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefabRoot);
            }

            // 2. Also update open scene
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            GameObject horseInScene = GameObject.Find("MeshyHorse_With_KyrgyzRider");
            if (horseInScene != null)
            {
                // Revert any overrides on children to match the new prefab
                PrefabUtility.RevertPrefabInstance(horseInScene, InteractionMode.AutomatedAction);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log("<color=#00FF66><b>[BakeSocketedMeshes] Scene updated and saved!</b></color>");
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static void BakeTransformIntoMesh(Transform targetT, string assetPath)
        {
            MeshFilter mf = targetT.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null)
            {
                Debug.LogWarning($"[BakeSocketedMeshes] No mesh on {targetT.name}");
                return;
            }

            Mesh srcMesh = mf.sharedMesh;
            Matrix4x4 trs = Matrix4x4.TRS(targetT.localPosition, targetT.localRotation, targetT.localScale);

            Mesh newMesh = new Mesh();
            newMesh.name = Path.GetFileNameWithoutExtension(assetPath);

            Vector3[] origVerts = srcMesh.vertices;
            Vector3[] newVerts = new Vector3[origVerts.Length];
            for (int i = 0; i < origVerts.Length; i++)
            {
                newVerts[i] = trs.MultiplyPoint3x4(origVerts[i]);
            }
            newMesh.vertices = newVerts;

            // Transform normals
            if (srcMesh.normals != null && srcMesh.normals.Length == origVerts.Length)
            {
                Vector3[] origNorms = srcMesh.normals;
                Vector3[] newNorms = new Vector3[origNorms.Length];
                for (int i = 0; i < origNorms.Length; i++)
                {
                    newNorms[i] = trs.MultiplyVector(origNorms[i]).normalized;
                }
                newMesh.normals = newNorms;
            }

            // Transform tangents
            if (srcMesh.tangents != null && srcMesh.tangents.Length == origVerts.Length)
            {
                Vector4[] origTans = srcMesh.tangents;
                Vector4[] newTans = new Vector4[origTans.Length];
                for (int i = 0; i < origTans.Length; i++)
                {
                    Vector3 tDir = trs.MultiplyVector(new Vector3(origTans[i].x, origTans[i].y, origTans[i].z)).normalized;
                    newTans[i] = new Vector4(tDir.x, tDir.y, tDir.z, origTans[i].w);
                }
                newMesh.tangents = newTans;
            }

            // Copy UVs
            newMesh.uv = srcMesh.uv;
            newMesh.uv2 = srcMesh.uv2;
            newMesh.colors = srcMesh.colors;

            // Copy submeshes / triangles
            newMesh.subMeshCount = srcMesh.subMeshCount;
            for (int s = 0; s < srcMesh.subMeshCount; s++)
            {
                newMesh.SetTriangles(srcMesh.GetTriangles(s), s);
            }

            newMesh.RecalculateBounds();

            // Save asset
            AssetDatabase.CreateAsset(newMesh, assetPath);
            Debug.Log($"[BakeSocketedMeshes] Created socketed mesh: {assetPath} (bounds={newMesh.bounds})");

            // Apply to Transform
            mf.sharedMesh = newMesh;
            targetT.localPosition = Vector3.zero;
            targetT.localRotation = Quaternion.identity;
            targetT.localScale = Vector3.one;

            Debug.Log($"[BakeSocketedMeshes] Reset {targetT.name} transform to zero offset relative to parent {targetT.parent.name}.");
        }

        private static Transform FindChild(Transform parent, string name)
        {
            if (parent.name == name) return parent;
            foreach (Transform c in parent)
            {
                var f = FindChild(c, name);
                if (f != null) return f;
            }
            return null;
        }
    }
}
