using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace KyrgyzHorseRace.Editor
{
    public static class InspectHorseAssets
    {
        private const string ScratchDir = "/Users/bozui/.gemini/antigravity/brain/e1f0e4ef-e753-4b35-9158-89e3e2e225bd/scratch";

        [MenuItem("KyrgyzHorseRace/Inspect Horse Assets")]
        public static void Inspect()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=====================================================================");
            sb.AppendLine("      KYRGYZ HORSE & RIDER COMPREHENSIVE ASSET AUDIT REPORT          ");
            sb.AppendLine("=====================================================================");
            sb.AppendLine($"Timestamp: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 1. AUDIT HORSE MODEL (Assets/Horse/Model/Horse.FBX)
            sb.AppendLine("\n--- 1. HORSE MODEL AUDIT (Assets/Horse/Model/Horse.FBX) ---");
            string horseModelPath = "Assets/Horse/Model/Horse.FBX";
            GameObject horseFbx = AssetDatabase.LoadAssetAtPath<GameObject>(horseModelPath);
            if (horseFbx != null)
            {
                sb.AppendLine($"Loaded FBX: {horseModelPath}");
                GameObject inst = UnityEngine.Object.Instantiate(horseFbx);
                try
                {
                    var rends = inst.GetComponentsInChildren<Renderer>(true);
                    sb.AppendLine($"Renderer count: {rends.Length}");
                    Bounds totalBounds = new Bounds(inst.transform.position, Vector3.zero);
                    bool hasB = false;
                    foreach (var r in rends)
                    {
                        sb.AppendLine($"  Renderer '{r.name}' Type={r.GetType().Name}, Enabled={r.enabled}");
                        if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null)
                        {
                            Mesh m = smr.sharedMesh;
                            sb.AppendLine($"    Mesh: '{m.name}', Verts={m.vertexCount}, Tris={m.triangles.Length/3}, Submeshes={m.subMeshCount}, Bones={smr.bones.Length}, RootBone='{smr.rootBone?.name}'");
                            sb.AppendLine($"    Mesh Bounds Local: Center={m.bounds.center}, Size={m.bounds.size}");
                            sb.AppendLine($"    Materials: {r.sharedMaterials.Length}");
                            for (int mi = 0; mi < r.sharedMaterials.Length; mi++)
                            {
                                sb.AppendLine($"      Mat[{mi}] = '{r.sharedMaterials[mi]?.name}'");
                            }
                        }
                        if (!hasB) { totalBounds = r.bounds; hasB = true; }
                        else { totalBounds.Encapsulate(r.bounds); }
                    }
                    sb.AppendLine($"World Bounds at (0,0,0) scale 1: Center={totalBounds.center}, Size={totalBounds.size} (W={totalBounds.size.x:F3}m, H={totalBounds.size.y:F3}m, L={totalBounds.size.z:F3}m)");

                    // Bone hierarchy
                    sb.AppendLine("\n  Horse Bone Hierarchy:");
                    ListBoneHierarchy(inst.transform, 0, sb);

                    // Check for existing equipment (saddle, bridle, etc.)
                    sb.AppendLine("\n  Equipment Inspection:");
                    bool hasSaddle = false;
                    bool hasBridle = false;
                    bool hasReins = false;
                    foreach (var t in inst.GetComponentsInChildren<Transform>(true))
                    {
                        string n = t.name.ToLower();
                        if (n.Contains("saddle")) hasSaddle = true;
                        if (n.Contains("bridle") || n.Contains("bit")) hasBridle = true;
                        if (n.Contains("rein")) hasReins = true;
                    }
                    sb.AppendLine($"    Has Saddle bone/mesh: {hasSaddle}");
                    sb.AppendLine($"    Has Bridle bone/mesh: {hasBridle}");
                    sb.AppendLine($"    Has Reins bone/mesh: {hasReins}");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(inst);
                }
            }
            else
            {
                sb.AppendLine($"ERROR: Could not load {horseModelPath}");
            }

            // 2. AUDIT HORSE ANIMATIONS
            sb.AppendLine("\n--- 2. HORSE ANIMATION CLIPS AUDIT ---");
            string[] animFiles = new string[]
            {
                "Assets/Horse/Animation/Horse_Idle.fbx",
                "Assets/Horse/Animation/Horse_Walk.fbx",
                "Assets/Horse/Animation/Horse_Run.fbx"
            };

            foreach (var af in animFiles)
            {
                sb.AppendLine($"\nAnimation File: {af}");
                var assets = AssetDatabase.LoadAllAssetsAtPath(af);
                foreach (var a in assets)
                {
                    if (a is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                    {
                        sb.AppendLine($"  Clip Name: '{clip.name}', Length: {clip.length:F3}s, FrameRate: {clip.frameRate}, IsLooping: {clip.isLooping}, WrapMode: {clip.wrapMode}");
                    }
                    if (a is Avatar av)
                    {
                        sb.AppendLine($"  Avatar: '{av.name}' (isValid={av.isValid}, isHuman={av.isHuman})");
                    }
                }
            }

            // 3. AUDIT RIDER MODEL
            sb.AppendLine("\n--- 3. KYRGYZ RIDER MODEL AUDIT ---");
            string riderPath = "Assets/Characters/KyrgyzRider/Meshy_AI_Kyrgyz_Man_30k_20261127_texture_remesh_tri.fbx";
            GameObject riderFbx = AssetDatabase.LoadAssetAtPath<GameObject>(riderPath);
            if (riderFbx != null)
            {
                sb.AppendLine($"Loaded Rider FBX: {riderPath}");
                GameObject inst = UnityEngine.Object.Instantiate(riderFbx);
                try
                {
                    var rends = inst.GetComponentsInChildren<Renderer>(true);
                    sb.AppendLine($"Renderer count: {rends.Length}");
                    Bounds totalBounds = new Bounds(inst.transform.position, Vector3.zero);
                    bool hasB = false;
                    foreach (var r in rends)
                    {
                        sb.AppendLine($"  Renderer '{r.name}' Type={r.GetType().Name}, Enabled={r.enabled}");
                        Mesh m = null;
                        if (r is MeshRenderer mr)
                        {
                            var mf = r.GetComponent<MeshFilter>();
                            m = mf?.sharedMesh;
                        }
                        else if (r is SkinnedMeshRenderer smr)
                        {
                            m = smr.sharedMesh;
                            sb.AppendLine($"    Bones count: {smr.bones.Length}, RootBone: '{smr.rootBone?.name}'");
                        }

                        if (m != null)
                        {
                            sb.AppendLine($"    Mesh: '{m.name}', Verts={m.vertexCount}, Tris={m.triangles.Length/3}, Submeshes={m.subMeshCount}");
                            sb.AppendLine($"    Mesh Bounds Local: Center={m.bounds.center}, Size={m.bounds.size}");
                            AnalyzeRiderGeometry(m, sb);
                        }

                        if (!hasB) { totalBounds = r.bounds; hasB = true; }
                        else { totalBounds.Encapsulate(r.bounds); }
                    }
                    sb.AppendLine($"Rider Bounds at (0,0,0) scale 1: Center={totalBounds.center}, Size={totalBounds.size} (W={totalBounds.size.x:F3}m, H={totalBounds.size.y:F3}m, D={totalBounds.size.z:F3}m)");

                    // Hierarchy
                    sb.AppendLine("\n  Rider Hierarchy:");
                    ListBoneHierarchy(inst.transform, 0, sb);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(inst);
                }
            }
            else
            {
                sb.AppendLine($"ERROR: Could not load rider FBX at {riderPath}");
            }

            // 4. AUDIT EXISTING PLAYER_HORSE PREFAB
            sb.AppendLine("\n--- 4. EXISTING PLAYER_HORSE PREFAB AUDIT ---");
            string horsePrefabPath = "Assets/Horse/Prefabs/Player_Horse.prefab";
            GameObject horsePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(horsePrefabPath);
            if (horsePrefab != null)
            {
                sb.AppendLine($"Loaded Prefab: {horsePrefabPath}");
                GameObject inst = UnityEngine.Object.Instantiate(horsePrefab);
                try
                {
                    sb.AppendLine("Components on Root:");
                    foreach (var c in inst.GetComponents<Component>())
                    {
                        sb.AppendLine($"  {c?.GetType().FullName}");
                    }
                    sb.AppendLine("\nChildren of Player_Horse:");
                    for (int i = 0; i < inst.transform.childCount; i++)
                    {
                        var child = inst.transform.GetChild(i);
                        sb.AppendLine($"  Child[{i}] '{child.name}', Active={child.gameObject.activeSelf}, LocalPos={child.localPosition}, LocalRot={child.localEulerAngles}, LocalScale={child.localScale}");
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(inst);
                }
            }

            string reportText = sb.ToString();
            string outPath = Path.Combine(ScratchDir, "horse_rider_audit_report.txt");
            if (!Directory.Exists(ScratchDir)) Directory.CreateDirectory(ScratchDir);
            File.WriteAllText(outPath, reportText);

            Debug.Log($"<color=#00FF66><b>[InspectHorseAssets] Audit Completed! Report saved to {outPath}</b></color>");
            Debug.Log(reportText);
        }

        private static void ListBoneHierarchy(Transform t, int depth, StringBuilder sb)
        {
            if (depth > 6) return;
            string indent = new string(' ', depth * 2);
            sb.AppendLine($"{indent}- '{t.name}' (LocalPos={t.localPosition:F3}, LocalRot={t.localEulerAngles:F1}, LocalScale={t.localScale:F3})");
            for (int i = 0; i < t.childCount; i++)
            {
                ListBoneHierarchy(t.GetChild(i), depth + 1, sb);
            }
        }

        private static void AnalyzeRiderGeometry(Mesh m, StringBuilder sb)
        {
            Vector3[] verts = m.vertices;
            if (verts == null || verts.Length == 0) return;

            float minX = float.MaxValue, maxX = float.MinValue;
            float minY = float.MaxValue, maxY = float.MinValue;
            float minZ = float.MaxValue, maxZ = float.MinValue;

            for (int i = 0; i < verts.Length; i++)
            {
                var v = verts[i];
                if (v.x < minX) minX = v.x; if (v.x > maxX) maxX = v.x;
                if (v.y < minY) minY = v.y; if (v.y > maxY) maxY = v.y;
                if (v.z < minZ) minZ = v.z; if (v.z > maxZ) maxZ = v.z;
            }

            float height = maxY - minY;
            float width = maxX - minX;
            float depth = maxZ - minZ;

            sb.AppendLine($"    Geometric Vertex Extents:");
            sb.AppendLine($"      X (Width): [{minX:F4}, {maxX:F4}] = {width:F4}m");
            sb.AppendLine($"      Y (Height): [{minY:F4}, {maxY:F4}] = {height:F4}m");
            sb.AppendLine($"      Z (Depth): [{minZ:F4}, {maxZ:F4}] = {depth:F4}m");

            float kneeY = minY + 0.25f * height;
            float footY = minY + 0.05f * height;
            float shoulderY = minY + 0.8f * height;

            float minKneeX = float.MaxValue, maxKneeX = float.MinValue;
            float minFootX = float.MaxValue, maxFootX = float.MinValue;
            float minHandX = float.MaxValue, maxHandX = float.MinValue;

            for (int i = 0; i < verts.Length; i++)
            {
                var v = verts[i];
                if (Mathf.Abs(v.y - kneeY) < 0.05f * height)
                {
                    if (v.x < minKneeX) minKneeX = v.x; if (v.x > maxKneeX) maxKneeX = v.x;
                }
                if (v.y <= footY)
                {
                    if (v.x < minFootX) minFootX = v.x; if (v.x > maxFootX) maxFootX = v.x;
                }
                if (v.y >= shoulderY - 0.1f * height && v.y <= shoulderY + 0.1f * height)
                {
                    if (v.x < minHandX) minHandX = v.x; if (v.x > maxHandX) maxHandX = v.x;
                }
            }

            sb.AppendLine($"    Pose Characteristics:");
            sb.AppendLine($"      Foot Span X: {maxFootX - minFootX:F3}m");
            sb.AppendLine($"      Knee Span X: {maxKneeX - minKneeX:F3}m");
            sb.AppendLine($"      Shoulder/Arm Span X: {maxHandX - minHandX:F3}m");
            sb.AppendLine($"      Aspect Ratio Width/Height: {(width / height):F3}");
        }
    }
}
