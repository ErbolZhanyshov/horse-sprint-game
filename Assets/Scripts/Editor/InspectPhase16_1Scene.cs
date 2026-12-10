using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class InspectPhase16_1Scene
{
    private const string ScenePath = "Assets/KyrgyzWorld/Scenes/KyrgyzWorld_10Horse_Lineup_Test.unity";
    private const string OutPath = "/Users/bozui/.gemini/antigravity/brain/4306de6b-3087-4034-b5c8-a2283375414a/scratch/phase16_1_scene_inspect.txt";

    [MenuItem("KyrgyzWorld/Phase 16.1/1. Inspect Current Track & Environment (Read-Only)")]
    public static void RunInspect()
    {
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var sb = new StringBuilder();
        sb.AppendLine("=== PHASE 16.1 READ-ONLY SCENE INSPECTION ===");

        // Camera & RenderSettings
        var mainCam = Camera.main;
        if (mainCam != null)
            sb.AppendLine($"MainCamera: pos={mainCam.transform.position:F2}, fov={mainCam.fieldOfView:F1}, near={mainCam.nearClipPlane:F2}, far={mainCam.farClipPlane:F1}");
        sb.AppendLine($"Fog: enabled={RenderSettings.fog}, mode={RenderSettings.fogMode}, density={RenderSettings.fogDensity:F5}, start={RenderSettings.fogStartDistance:F1}, end={RenderSettings.fogEndDistance:F1}, color={RenderSettings.fogColor}");

        // Key environment objects
        DumpObject(sb, "Environment_KyrgyzWorld/TianShanSkyDome");
        DumpObject(sb, "Environment_KyrgyzWorld/SteppeGround");
        DumpObject(sb, "Environment_KyrgyzWorld/RaceTrack/DirtTrackRibbon");
        DumpObject(sb, "Environment_KyrgyzWorld/RaceTrack/Start_Gate_Archway");
        DumpObject(sb, "Environment_KyrgyzWorld/RaceTrack/Finish_Gate");
        DumpObject(sb, "Environment_KyrgyzWorld/RaceTrack/Finish_Flag_Left");
        DumpObject(sb, "Environment_KyrgyzWorld/RaceTrack/Finish_Flag_Right");

        // Fences exact coordinates
        var fencesParent = GameObject.Find("Environment_KyrgyzWorld/TracksideFences");
        if (fencesParent != null)
        {
            var fl = new List<Transform>();
            var fr = new List<Transform>();
            foreach (Transform c in fencesParent.transform)
            {
                if (c.name.StartsWith("Fence_L_")) fl.Add(c);
                else if (c.name.StartsWith("Fence_R_")) fr.Add(c);
            }
            fl.Sort((a, b) => a.position.z.CompareTo(b.position.z));
            fr.Sort((a, b) => a.position.z.CompareTo(b.position.z));
            sb.AppendLine($"\nTracksideFences: L={fl.Count}, R={fr.Count}");
            if (fl.Count > 0)
            {
                sb.AppendLine($"  L first: {fl[0].name} pos={fl[0].position:F2} rotY={fl[0].eulerAngles.y:F1} scale={fl[0].localScale:F2}");
                sb.AppendLine($"  L last : {fl[fl.Count-1].name} pos={fl[fl.Count-1].position:F2} rotY={fl[fl.Count-1].eulerAngles.y:F1}");
                var prefab = PrefabUtility.GetCorrespondingObjectFromOriginalSource(fl[0].gameObject);
                sb.AppendLine($"  Fence Prefab Asset: {(prefab != null ? AssetDatabase.GetAssetPath(prefab) : "null")}");
                // Sample L & R centerline at key Zs
                for (int i = 0; i < fl.Count; i += Mathf.Max(1, fl.Count / 10))
                {
                    Transform tL = fl[i];
                    Transform tR = fr[Mathf.Min(i, fr.Count - 1)];
                    sb.AppendLine($"    Sample Z={tL.position.z:F1}: L.x={tL.position.x:F2}, R.x={tR.position.x:F2}, center={0.5f*(tL.position.x+tR.position.x):F2}, span={tR.position.x-tL.position.x:F2}");
                }
            }
        }

        // Mountains bounds
        var mtns = GameObject.Find("Environment_KyrgyzWorld/LayeredMountains_TianShan");
        if (mtns != null)
        {
            sb.AppendLine($"\nLayeredMountains_TianShan children={mtns.transform.childCount}:");
            float minZ = 1e9f, maxZ = -1e9f, minX = 1e9f, maxX = -1e9f;
            foreach (Transform c in mtns.transform)
            {
                if (c.position.z < minZ) minZ = c.position.z;
                if (c.position.z > maxZ) maxZ = c.position.z;
                if (c.position.x < minX) minX = c.position.x;
                if (c.position.x > maxX) maxX = c.position.x;
            }
            sb.AppendLine($"  Positions X=[{minX:F1}..{maxX:F1}], Z=[{minZ:F1}..{maxZ:F1}]");
            for (int i = 0; i < Mathf.Min(10, mtns.transform.childCount); i++)
            {
                var c = mtns.transform.GetChild(i);
                var p = PrefabUtility.GetCorrespondingObjectFromOriginalSource(c.gameObject);
                sb.AppendLine($"  [{i}] {c.name} pos={c.position:F1} scale={c.localScale:F1} prefab={(p != null ? AssetDatabase.GetAssetPath(p) : "none")}");
            }
        }

        // Environment children summary
        var env = GameObject.Find("Environment_KyrgyzWorld");
        if (env != null)
        {
            sb.AppendLine("\nEnvironment_KyrgyzWorld direct children:");
            foreach (Transform c in env.transform)
                sb.AppendLine($"  {c.name} (children={c.childCount})");
        }

        // Finish spectators
        var crowd = GameObject.Find("KyrgyzCrowd_System/Spectators");
        if (crowd != null)
        {
            sb.AppendLine("\nCrowd Spectator Groups:");
            foreach (Transform g in crowd.transform)
            {
                if (g.childCount == 0) continue;
                Vector3 avg = Vector3.zero;
                float minZ = 1e9f, maxZ = -1e9f;
                foreach (Transform c in g)
                {
                    avg += c.position;
                    if (c.position.z < minZ) minZ = c.position.z;
                    if (c.position.z > maxZ) maxZ = c.position.z;
                }
                avg /= g.childCount;
                sb.AppendLine($"  {g.name}: count={g.childCount}, avgPos={avg:F1}, Z=[{minZ:F1}..{maxZ:F1}]");
            }
        }

        // Track flags
        var raceTrack = GameObject.Find("Environment_KyrgyzWorld/RaceTrack");
        if (raceTrack != null)
        {
            sb.AppendLine($"\nRaceTrack children ({raceTrack.transform.childCount}):");
            foreach (Transform c in raceTrack.transform)
            {
                var p = PrefabUtility.GetCorrespondingObjectFromOriginalSource(c.gameObject);
                sb.AppendLine($"  {c.name,-34} pos={c.position:F2} rotY={c.eulerAngles.y:F1} scale={c.localScale:F2} prefab={(p != null ? Path.GetFileName(AssetDatabase.GetAssetPath(p)) : "mesh")}");
            }
        }

        // Horses & Manager
        var rm = Object.FindAnyObjectByType<TenHorseRaceManager>();
        if (rm != null)
        {
            sb.AppendLine($"\nTenHorseRaceManager: finishDistance={rm.finishDistance}, raceSpeed={rm.raceSpeed}, PhysicalTrackLength={rm.PhysicalTrackLength}, dynamicBal={rm.enableDynamicQuestionBalancing}, Q={rm.configuredQuestionCount}");
        }

        // Prefab paths for pines, rocks, grass, flowers
        foreach (string groupName in new[] { "PineTrees_And_Groves", "AlpineRocks", "GrassAndVegetation" })
        {
            var go = GameObject.Find("Environment_KyrgyzWorld/" + groupName);
            if (go != null)
            {
                var prefabsSeen = new HashSet<string>();
                float minZ = 1e9f, maxZ = -1e9f;
                foreach (Transform c in go.transform)
                {
                    if (c.position.z < minZ) minZ = c.position.z;
                    if (c.position.z > maxZ) maxZ = c.position.z;
                    var p = PrefabUtility.GetCorrespondingObjectFromOriginalSource(c.gameObject);
                    if (p != null) prefabsSeen.Add(AssetDatabase.GetAssetPath(p));
                }
                sb.AppendLine($"\n{groupName}: count={go.transform.childCount}, Z=[{minZ:F1}..{maxZ:F1}], prefabs={string.Join(", ", prefabsSeen)}");
            }
        }

        File.WriteAllText(OutPath, sb.ToString());
        Debug.Log("[Phase16.1 Inspect] Wrote " + OutPath);
    }

    private static void DumpObject(StringBuilder sb, string path)
    {
        var go = GameObject.Find(path);
        if (go == null) { sb.AppendLine($"MISSING: {path}"); return; }
        var r = go.GetComponentInChildren<Renderer>();
        var mf = go.GetComponentInChildren<MeshFilter>();
        string matName = r != null && r.sharedMaterial != null ? AssetDatabase.GetAssetPath(r.sharedMaterial) : "none";
        string bStr = r != null ? $"boundsCenter={r.bounds.center:F1} size={r.bounds.size:F1} min={r.bounds.min:F1} max={r.bounds.max:F1}" : "no-renderer";
        int verts = mf != null && mf.sharedMesh != null ? mf.sharedMesh.vertexCount : 0;
        sb.AppendLine($"{go.name}: pos={go.transform.position:F2} rotY={go.transform.eulerAngles.y:F1} scale={go.transform.localScale:F2} verts={verts} mat={matName} | {bStr}");
    }
}
