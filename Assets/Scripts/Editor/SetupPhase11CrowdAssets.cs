using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Phase 11 (Step 2) — Configures Unity importers for all 8 Meshy Crowd models (6 Humans + Taigan + Golden Eagle),
/// creates 8 shared mobile-friendly URP Lit materials, inspects exact bounds/rigs/animation clips,
/// and dumps exact safe scene layout geometry from KyrgyzWorld_10Horse_Lineup_Test.unity.
/// </summary>
[InitializeOnLoad]
public static class SetupPhase11CrowdAssets
{
    private const string TargetScenePath = "Assets/KyrgyzWorld/Scenes/KyrgyzWorld_10Horse_Lineup_Test.unity";
    private const string FlagPath        = "/tmp/run_phase11_import.flag";
    private const string ReportOutPath   = "/Users/bozui/.gemini/antigravity/brain/4306de6b-3087-4034-b5c8-a2283375414a/scratch/phase11_import_inspect.txt";

    private struct AssetSpec
    {
        public string key;
        public string fbxPath;
        public string baseTex;
        public string normalTex;
        public string metallicTex;
        public string roughnessTex;
        public string matPath;
        public bool isHuman;
        public float targetHeightMeters;
    }

    private static readonly AssetSpec[] Specs =
    {
        new AssetSpec
        {
            key = "Kyrgyz_Girl",
            fbxPath = "Assets/KyrgyzWorld/Crowd/Characters/Kyrgyz_Girl/Kyrgyz_Girl.fbx",
            baseTex = "Assets/KyrgyzWorld/Crowd/Characters/Kyrgyz_Girl/Kyrgyz_Girl_Base.png",
            matPath = "Assets/KyrgyzWorld/Crowd/Materials/Kyrgyz_Girl_Mat.mat",
            isHuman = true,
            targetHeightMeters = 1.32f
        },
        new AssetSpec
        {
            key = "Kyrgyz_Boy",
            fbxPath = "Assets/KyrgyzWorld/Crowd/Characters/Kyrgyz_Boy/Kyrgyz_Boy.fbx",
            baseTex = "Assets/KyrgyzWorld/Crowd/Characters/Kyrgyz_Boy/Kyrgyz_Boy_Base.png",
            normalTex = "Assets/KyrgyzWorld/Crowd/Characters/Kyrgyz_Boy/Kyrgyz_Boy_Normal.png",
            metallicTex = "Assets/KyrgyzWorld/Crowd/Characters/Kyrgyz_Boy/Kyrgyz_Boy_Metallic.png",
            roughnessTex = "Assets/KyrgyzWorld/Crowd/Characters/Kyrgyz_Boy/Kyrgyz_Boy_Roughness.png",
            matPath = "Assets/KyrgyzWorld/Crowd/Materials/Kyrgyz_Boy_Mat.mat",
            isHuman = true,
            targetHeightMeters = 1.38f
        },
        new AssetSpec
        {
            key = "Kyrgyz_Woman_Young",
            fbxPath = "Assets/KyrgyzWorld/Crowd/Characters/Kyrgyz_Woman_Young/Kyrgyz_Woman_Young.fbx",
            baseTex = "Assets/KyrgyzWorld/Crowd/Characters/Kyrgyz_Woman_Young/Kyrgyz_Woman_Young_Base.png",
            normalTex = "Assets/KyrgyzWorld/Crowd/Characters/Kyrgyz_Woman_Young/Kyrgyz_Woman_Young_Normal.png",
            metallicTex = "Assets/KyrgyzWorld/Crowd/Characters/Kyrgyz_Woman_Young/Kyrgyz_Woman_Young_Metallic.png",
            roughnessTex = "Assets/KyrgyzWorld/Crowd/Characters/Kyrgyz_Woman_Young/Kyrgyz_Woman_Young_Roughness.png",
            matPath = "Assets/KyrgyzWorld/Crowd/Materials/Kyrgyz_Woman_Young_Mat.mat",
            isHuman = true,
            targetHeightMeters = 1.66f
        },
        new AssetSpec
        {
            key = "Kyrgyz_Woman_Traditional",
            fbxPath = "Assets/KyrgyzWorld/Crowd/Characters/Kyrgyz_Woman_Traditional/Kyrgyz_Woman_Traditional.fbx",
            baseTex = "Assets/KyrgyzWorld/Crowd/Characters/Kyrgyz_Woman_Traditional/Kyrgyz_Woman_Traditional_Base.png",
            normalTex = "Assets/KyrgyzWorld/Crowd/Characters/Kyrgyz_Woman_Traditional/Kyrgyz_Woman_Traditional_Normal.png",
            metallicTex = "Assets/KyrgyzWorld/Crowd/Characters/Kyrgyz_Woman_Traditional/Kyrgyz_Woman_Traditional_Metallic.png",
            roughnessTex = "Assets/KyrgyzWorld/Crowd/Characters/Kyrgyz_Woman_Traditional/Kyrgyz_Woman_Traditional_Roughness.png",
            matPath = "Assets/KyrgyzWorld/Crowd/Materials/Kyrgyz_Woman_Traditional_Mat.mat",
            isHuman = true,
            targetHeightMeters = 1.72f // includes tall traditional white elechek headdress
        },
        new AssetSpec
        {
            key = "Kyrgyz_Man",
            fbxPath = "Assets/KyrgyzWorld/Crowd/Characters/Kyrgyz_Man/Kyrgyz_Man.fbx",
            baseTex = "Assets/KyrgyzWorld/Crowd/Characters/Kyrgyz_Man/Kyrgyz_Man_Base.png",
            normalTex = "Assets/KyrgyzWorld/Crowd/Characters/Kyrgyz_Man/Kyrgyz_Man_Normal.png",
            metallicTex = "Assets/KyrgyzWorld/Crowd/Characters/Kyrgyz_Man/Kyrgyz_Man_Metallic.png",
            roughnessTex = "Assets/KyrgyzWorld/Crowd/Characters/Kyrgyz_Man/Kyrgyz_Man_Roughness.png",
            matPath = "Assets/KyrgyzWorld/Crowd/Materials/Kyrgyz_Man_Mat.mat",
            isHuman = true,
            targetHeightMeters = 1.80f // includes ak-kalpak hat
        },
        new AssetSpec
        {
            key = "Kyrgyz_Aksakal",
            fbxPath = "Assets/KyrgyzWorld/Crowd/Characters/Kyrgyz_Aksakal/Kyrgyz_Aksakal.fbx",
            baseTex = "Assets/KyrgyzWorld/Crowd/Characters/Kyrgyz_Aksakal/Kyrgyz_Aksakal_Base.png",
            normalTex = "Assets/KyrgyzWorld/Crowd/Characters/Kyrgyz_Aksakal/Kyrgyz_Aksakal_Normal.png",
            metallicTex = "Assets/KyrgyzWorld/Crowd/Characters/Kyrgyz_Aksakal/Kyrgyz_Aksakal_Metallic.png",
            roughnessTex = "Assets/KyrgyzWorld/Crowd/Characters/Kyrgyz_Aksakal/Kyrgyz_Aksakal_Roughness.png",
            matPath = "Assets/KyrgyzWorld/Crowd/Materials/Kyrgyz_Aksakal_Mat.mat",
            isHuman = true,
            targetHeightMeters = 1.78f
        },
        new AssetSpec
        {
            key = "Kyrgyz_Taigan",
            fbxPath = "Assets/KyrgyzWorld/Crowd/Animals/Kyrgyz_Taigan/Kyrgyz_Taigan.fbx",
            baseTex = "Assets/KyrgyzWorld/Crowd/Animals/Kyrgyz_Taigan/Kyrgyz_Taigan_Base.png",
            normalTex = "Assets/KyrgyzWorld/Crowd/Animals/Kyrgyz_Taigan/Kyrgyz_Taigan_Normal.png",
            metallicTex = "Assets/KyrgyzWorld/Crowd/Animals/Kyrgyz_Taigan/Kyrgyz_Taigan_Metallic.png",
            roughnessTex = "Assets/KyrgyzWorld/Crowd/Animals/Kyrgyz_Taigan/Kyrgyz_Taigan_Roughness.png",
            matPath = "Assets/KyrgyzWorld/Crowd/Materials/Kyrgyz_Taigan_Mat.mat",
            isHuman = false,
            targetHeightMeters = 0.72f
        },
        new AssetSpec
        {
            key = "Kyrgyz_GoldenEagle",
            fbxPath = "Assets/KyrgyzWorld/Crowd/Animals/Kyrgyz_GoldenEagle/Kyrgyz_GoldenEagle.fbx",
            baseTex = "Assets/KyrgyzWorld/Crowd/Animals/Kyrgyz_GoldenEagle/Kyrgyz_GoldenEagle_Base.png",
            normalTex = "Assets/KyrgyzWorld/Crowd/Animals/Kyrgyz_GoldenEagle/Kyrgyz_GoldenEagle_Normal.png",
            matPath = "Assets/KyrgyzWorld/Crowd/Materials/Kyrgyz_GoldenEagle_Mat.mat",
            isHuman = false,
            targetHeightMeters = 0.78f
        }
    };

    static SetupPhase11CrowdAssets()
    {
        EditorApplication.delayCall += CheckFlag;
    }

    private static void CheckFlag()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!File.Exists(FlagPath)) return;
        File.Delete(FlagPath);
        ImportAndInspectAll();
    }

    [MenuItem("Tools/Experimental/Phase 11 - Step 2 Import & Inspect Crowd Assets")]
    public static void ImportAndInspectAll()
    {
        var lines = new List<string>();
        lines.Add("=== PHASE 11 CROWD ASSET IMPORT & SCENE LAYOUT INSPECTION ===");
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null) urpLit = Shader.Find("Standard");

        foreach (var s in Specs)
        {
            lines.Add($"\n--- {s.key} ({s.fbxPath}) ---");

            // 1. Mobile-optimized texture import settings (1024 Base/Normal, 512 Metallic/Roughness)
            ConfigureTex(s.baseTex, false, 1024);
            ConfigureTex(s.normalTex, true, 1024);
            ConfigureTex(s.metallicTex, false, 512);
            ConfigureTex(s.roughnessTex, false, 512);

            // 2. Create/update 1 clean shared URP Lit material
            Material mat = CreateOrUpdateMat(s, urpLit);

            // 3. Configure FBX ModelImporter
            ModelImporter mi = AssetImporter.GetAtPath(s.fbxPath) as ModelImporter;
            if (mi == null)
            {
                lines.Add("  ERROR: ModelImporter not found!");
                continue;
            }

            bool needReimport = false;
            var desiredRig = s.isHuman ? ModelImporterAnimationType.Human : ModelImporterAnimationType.Generic;
            if (mi.animationType != desiredRig)
            {
                mi.animationType = desiredRig;
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                needReimport = true;
            }
            if (mi.importCameras) { mi.importCameras = false; needReimport = true; }
            if (mi.importLights)  { mi.importLights = false;  needReimport = true; }
            if (mi.materialImportMode != ModelImporterMaterialImportMode.None)
            {
                mi.materialImportMode = ModelImporterMaterialImportMode.None;
                needReimport = true;
            }
            if (!mi.isReadable) { mi.isReadable = false; } // keep GPU-only for mobile RAM savings

            if (needReimport)
                mi.SaveAndReimport();

            // Check avatar validity; if Humanoid failed, cleanly fall back to Generic
            Avatar avatar = AssetDatabase.LoadAssetAtPath<Avatar>(s.fbxPath);
            if (s.isHuman && (avatar == null || !avatar.isValid || !avatar.isHuman))
            {
                lines.Add($"  WARN: Humanoid Avatar invalid/non-human ({avatar}), falling back to Generic.");
                mi.animationType = ModelImporterAnimationType.Generic;
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                mi.SaveAndReimport();
                avatar = AssetDatabase.LoadAssetAtPath<Avatar>(s.fbxPath);
            }

            // Configure loopTime & root-motion baking on every clip
            ModelImporterClipAnimation[] clips = mi.clipAnimations;
            if (clips == null || clips.Length == 0)
                clips = mi.defaultClipAnimations;

            if (clips != null && clips.Length > 0)
            {
                bool clipChanged = false;
                for (int i = 0; i < clips.Length; i++)
                {
                    var c = clips[i];
                    if (!c.loopTime) { c.loopTime = true; clipChanged = true; }
                    if (mi.animationType == ModelImporterAnimationType.Human)
                    {
                        if (!c.lockRootRotation) { c.lockRootRotation = true; clipChanged = true; }
                        if (!c.lockRootHeightY)  { c.lockRootHeightY = true;  clipChanged = true; }
                        if (!c.lockRootPositionXZ) { c.lockRootPositionXZ = true; clipChanged = true; }
                        if (c.keepOriginalPositionY) { c.keepOriginalPositionY = false; clipChanged = true; }
                        if (!c.heightFromFeet) { c.heightFromFeet = true; clipChanged = true; } // CRITICAL: grounds FEET at Y=0, not waist!
                    }
                    clips[i] = c;
                }
                if (clipChanged || mi.clipAnimations == null || mi.clipAnimations.Length == 0)
                {
                    mi.clipAnimations = clips;
                    mi.SaveAndReimport();
                }
            }

            // Inspect all loaded AnimationClips & model bounds
            var allObjs = AssetDatabase.LoadAllAssetsAtPath(s.fbxPath);
            var loadedClips = new List<AnimationClip>();
            int totalTris = 0;
            foreach (var o in allObjs)
            {
                if (o is AnimationClip ac && !ac.name.StartsWith("__preview__"))
                    loadedClips.Add(ac);
                if (o is Mesh m)
                    totalTris += m.triangles.Length / 3;
            }

            GameObject modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(s.fbxPath);
            Bounds rawBounds = new Bounds(Vector3.zero, Vector3.zero);
            if (modelPrefab != null)
            {
                GameObject temp = UnityEngine.Object.Instantiate(modelPrefab);
                temp.transform.position = Vector3.zero;
                temp.transform.rotation = Quaternion.identity;
                var renderers = temp.GetComponentsInChildren<Renderer>(true);
                bool first = true;
                foreach (var r in renderers)
                {
                    if (first) { rawBounds = r.bounds; first = false; }
                    else rawBounds.Encapsulate(r.bounds);
                }
                UnityEngine.Object.DestroyImmediate(temp);
            }

            lines.Add($"  Rig: {mi.animationType}, AvatarValid={(avatar != null && avatar.isValid)}, IsHuman={(avatar != null && avatar.isHuman)}");
            lines.Add($"  Triangles: {totalTris}, RawBoundsSize: ({rawBounds.size.x:F3}, {rawBounds.size.y:F3}, {rawBounds.size.z:F3}), MinY={rawBounds.min.y:F3}");
            lines.Add($"  Material: {mat.name} (BaseTex={(mat.GetTexture("_BaseMap") != null)}, Normal={(mat.GetTexture("_BumpMap") != null)})");
            lines.Add($"  AnimationClips ({loadedClips.Count}):");
            foreach (var ac in loadedClips)
                lines.Add($"    * {ac.name} (len={ac.length:F2}s, loop={ac.isLooping}, human={ac.humanMotion})");
        }

        // 4. Inspect target scene safe geometry (fences, gates, yurts, kazans, ground Y)
        Scene scene = EditorSceneManager.GetActiveScene();
        if (!string.Equals(scene.path, TargetScenePath, StringComparison.OrdinalIgnoreCase))
            scene = EditorSceneManager.OpenScene(TargetScenePath, OpenSceneMode.Single);

        lines.Add("\n=== SCENE SAFE GEOMETRY MAP ===");
        InspectBounds(lines, "StartGate", "Environment_KyrgyzWorld/StartGate_Archway");
        InspectBounds(lines, "FinishGate", "Environment_KyrgyzWorld/FinishGate_Archway");
        InspectBounds(lines, "WestCamp_Root", "Environment_KyrgyzWorld/CulturalCamp_BozUy");
        InspectBounds(lines, "EastCamp_Root", "Environment_KyrgyzWorld/CulturalCamp_BozUy_East");

        // Sample Left & Right fence X along Z slices every 25m
        var fencesL = new List<Transform>();
        var fencesR = new List<Transform>();
        foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>())
        {
            if (t.name.StartsWith("Fence_L_")) fencesL.Add(t);
            else if (t.name.StartsWith("Fence_R_")) fencesR.Add(t);
        }
        fencesL.Sort((a, b) => a.position.z.CompareTo(b.position.z));
        fencesR.Sort((a, b) => a.position.z.CompareTo(b.position.z));
        lines.Add($"  Fences: Left={fencesL.Count}, Right={fencesR.Count}");
        for (float z = -10f; z <= 240f; z += 25f)
        {
            float lx = FindClosestFenceX(fencesL, z);
            float rx = FindClosestFenceX(fencesR, z);
            lines.Add($"    Z={z,5:F0}m -> FenceL X={lx:F2}m, FenceR X={rx:F2}m");
        }

        // List all Yurts & Kazans exact centers + radii
        foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>())
        {
            if (t.name.Contains("Yurt") || t.name.Contains("BozUy") || t.name.Contains("Kazan"))
            {
                if (t.parent != null && (t.parent.name == "CulturalCamp_BozUy" || t.parent.name == "CulturalCamp_BozUy_East"))
                {
                    Bounds b = CalcBounds(t.gameObject);
                    lines.Add($"  CampProp: {t.parent.name}/{t.name} center=({b.center.x:F2}, {b.center.y:F2}, {b.center.z:F2}) size=({b.size.x:F2}, {b.size.y:F2}, {b.size.z:F2}) minY={b.min.y:F2}");
                }
            }
        }

        // Check ground plane / terrain height
        var terrain = UnityEngine.Object.FindAnyObjectByType<Terrain>();
        lines.Add($"  Terrain present: {terrain != null}");
        var groundGo = GameObject.Find("Environment_KyrgyzWorld/Ground") ?? GameObject.Find("Environment_KyrgyzWorld/MeadowGround");
        if (groundGo != null)
        {
            Bounds gb = CalcBounds(groundGo);
            lines.Add($"  GroundObj: {groundGo.name} maxY={gb.max.y:F3}, center={gb.center}, size={gb.size}");
        }

        AssetDatabase.SaveAssets();
        File.WriteAllLines(ReportOutPath, lines);
        Debug.Log($"[Phase11Import] Wrote inspection report to {ReportOutPath}");
    }

    private static void ConfigureTex(string path, bool isNormal, int maxSize)
    {
        if (string.IsNullOrEmpty(path)) return;
        TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) return;
        bool dirty = false;
        var desiredType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        if (ti.textureType != desiredType) { ti.textureType = desiredType; dirty = true; }
        if (ti.maxTextureSize != maxSize) { ti.maxTextureSize = maxSize; dirty = true; }
        if (ti.textureCompression != TextureImporterCompression.Compressed) { ti.textureCompression = TextureImporterCompression.Compressed; dirty = true; }
        if (dirty) ti.SaveAndReimport();
    }

    private static Material CreateOrUpdateMat(AssetSpec s, Shader shader)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(s.matPath);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, s.matPath);
        }
        else if (shader != null && mat.shader != shader)
        {
            mat.shader = shader;
        }

        Texture2D baseT = AssetDatabase.LoadAssetAtPath<Texture2D>(s.baseTex);
        Texture2D normT = !string.IsNullOrEmpty(s.normalTex) ? AssetDatabase.LoadAssetAtPath<Texture2D>(s.normalTex) : null;

        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", baseT);
        if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", baseT);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);

        if (normT != null && mat.HasProperty("_BumpMap"))
        {
            mat.SetTexture("_BumpMap", normT);
            mat.SetFloat("_BumpScale", 0.85f);
            mat.EnableKeyword("_NORMALMAP");
        }
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.0f);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.25f); // Natural matte traditional fabric/fur/feathers

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void InspectBounds(List<string> lines, string label, string path)
    {
        var go = GameObject.Find(path);
        if (go == null) { lines.Add($"  {label}: NOT FOUND ({path})"); return; }
        Bounds b = CalcBounds(go);
        lines.Add($"  {label}: center=({b.center.x:F2}, {b.center.y:F2}, {b.center.z:F2}) size=({b.size.x:F2}, {b.size.y:F2}, {b.size.z:F2}) minY={b.min.y:F2}");
    }

    private static Bounds CalcBounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>(true);
        Bounds b = new Bounds(go.transform.position, Vector3.zero);
        bool first = true;
        foreach (var r in rs)
        {
            if (r is ParticleSystemRenderer) continue;
            if (first) { b = r.bounds; first = false; }
            else b.Encapsulate(r.bounds);
        }
        return b;
    }

    private static float FindClosestFenceX(List<Transform> fences, float targetZ)
    {
        float bestD = float.MaxValue;
        float bestX = 0f;
        foreach (var f in fences)
        {
            float d = Mathf.Abs(f.position.z - targetZ);
            if (d < bestD) { bestD = d; bestX = f.position.x; }
        }
        return bestX;
    }
}
