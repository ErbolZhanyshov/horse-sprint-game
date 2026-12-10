using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace KyrgyzHorseRace.Editor
{
    // [InitializeOnLoad]
    public static class CharacterDiagnostic
    {
        private const string DiagnosticKey = "CharacterDiagnostic_Run_v4";
        private const string OutputLog = "/Users/bozui/.gemini/antigravity/brain/d076ee83-a34b-490d-87f4-78c3baf22fc4/scratch/diagnostic_result.txt";

        static CharacterDiagnostic()
        {
            EditorApplication.delayCall += RunDiagnostic;
        }

        [MenuItem("KyrgyzHorseRace/Characters/Run Diagnostic", priority = 25)]
        public static void RunDiagnostic()
        {
            StringWriter sw = new StringWriter();
            sw.WriteLine("=== CHARACTER & SCENE DIAGNOSTIC REPORT ===");

            // 1. Check Scene
            var scene = EditorSceneManager.GetActiveScene();
            sw.WriteLine($"Active Scene: {scene.path} (isLoaded: {scene.isLoaded})");

            var roots = scene.GetRootGameObjects();
            sw.WriteLine($"Root GameObjects count: {roots.Length}");
            foreach (var r in roots)
            {
                sw.WriteLine($"\n--- Root GameObject: '{r.name}' (Active: {r.activeSelf}) ---");
                sw.WriteLine($"  Position: {r.transform.position}, Rotation: {r.transform.eulerAngles}, Scale: {r.transform.localScale}");
                
                var allRenderers = r.GetComponentsInChildren<Renderer>(true);
                sw.WriteLine($"  Child Renderers count: {allRenderers.Length}");
                foreach (var rnd in allRenderers)
                {
                    sw.WriteLine($"    Renderer: '{rnd.gameObject.name}' ({rnd.GetType().Name}) Enabled: {rnd.enabled}");
                    sw.WriteLine($"      World Bounds: center={rnd.bounds.center}, extents={rnd.bounds.extents}, size={rnd.bounds.size}");
                    if (rnd is SkinnedMeshRenderer smr)
                    {
                        sw.WriteLine($"      SMR Mesh: {(smr.sharedMesh != null ? smr.sharedMesh.name : "NULL")}");
                        if (smr.sharedMesh != null)
                        {
                            sw.WriteLine($"        Mesh Vertices: {smr.sharedMesh.vertexCount}, Submeshes: {smr.sharedMesh.subMeshCount}");
                            sw.WriteLine($"        Mesh Bounds: center={smr.sharedMesh.bounds.center}, size={smr.sharedMesh.bounds.size}");
                        }
                        sw.WriteLine($"      Bones count: {(smr.bones != null ? smr.bones.Length : 0)}, RootBone: {(smr.rootBone != null ? smr.rootBone.name : "NULL")}");
                    }
                    else if (rnd is MeshRenderer mr)
                    {
                        var mf = rnd.GetComponent<MeshFilter>();
                        sw.WriteLine($"      MF Mesh: {(mf != null && mf.sharedMesh != null ? mf.sharedMesh.name : "NULL")}");
                    }

                    // Materials
                    for (int m = 0; m < rnd.sharedMaterials.Length; m++)
                    {
                        var mat = rnd.sharedMaterials[m];
                        if (mat != null)
                        {
                            sw.WriteLine($"      Material [{m}]: '{mat.name}', Shader: '{mat.shader.name}'");
                            if (mat.HasProperty("_BaseColor")) sw.WriteLine($"        _BaseColor: {mat.GetColor("_BaseColor")}");
                            if (mat.HasProperty("_BaseMap")) sw.WriteLine($"        _BaseMap: {(mat.GetTexture("_BaseMap") != null ? mat.GetTexture("_BaseMap").name : "NULL")}");
                        }
                        else
                        {
                            sw.WriteLine($"      Material [{m}]: NULL");
                        }
                    }
                }

                // Check Camera
                var cam = r.GetComponentInChildren<Camera>(true);
                if (cam != null)
                {
                    sw.WriteLine($"  Camera: FOV={cam.fieldOfView}, Near={cam.nearClipPlane}, Far={cam.farClipPlane}");
                    sw.WriteLine($"    ClearFlags: {cam.clearFlags}, BG Color: {cam.backgroundColor}");
                    sw.WriteLine($"    Cam Pos: {cam.transform.position}, Cam Forward: {cam.transform.forward}");
                }
            }

            // 2. Check FBX Asset directly
            sw.WriteLine("\n=== FBX ASSET INSPECTION ===");
            string fbxPath = "Assets/Characters/Spectator_YoungMale/Aj.fbx";
            var fbxGo = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbxGo == null)
            {
                sw.WriteLine($"ERROR: FBX not found at {fbxPath}");
            }
            else
            {
                sw.WriteLine($"FBX loaded successfully: '{fbxGo.name}'");
                var importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
                if (importer != null)
                {
                    sw.WriteLine($"  Importer: animType={importer.animationType}, avatarSetup={importer.avatarSetup}");
                    sw.WriteLine($"  globalScale={importer.globalScale}, useFileUnits={importer.useFileUnits}, useFileScale={importer.useFileScale}");
                }
                var anim = fbxGo.GetComponent<Animator>();
                if (anim != null)
                {
                    sw.WriteLine($"  Animator: avatar={anim.avatar != null}, isHuman={anim.avatar?.isHuman}, isValid={anim.avatar?.isValid}");
                }
            }

            File.WriteAllText(OutputLog, sw.ToString());
            Debug.Log($"<color=#4CAF50><b>[CharacterDiagnostic] Report saved to {OutputLog}</b></color>");
        }
    }
}
