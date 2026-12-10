using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace KyrgyzHorseRace.Editor
{
    public static class InspectSceneDetails
    {
        [MenuItem("KyrgyzHorseRace/Inspect Scene Details")]
        public static void Inspect()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/KyrgyzHorseRace.unity", OpenSceneMode.Single);
            string logPath = "/Users/bozui/.gemini/antigravity/brain/e7375dc7-05ee-467b-ad44-e6853d0d9efb/scratch/scene_objects_dump.txt";

            using (var sw = new StreamWriter(logPath, false))
            {
                sw.WriteLine($"SCENE DUMP: {scene.path}\n");
                var roots = scene.GetRootGameObjects();
                foreach (var r in roots)
                {
                    DumpRecursive(r, 0, sw);
                }
            }
            Debug.Log($"[InspectSceneDetails] Wrote scene dump to {logPath}");
        }

        private static void DumpRecursive(GameObject go, int depth, StreamWriter sw)
        {
            string indent = new string(' ', depth * 2);
            var comps = go.GetComponents<Component>();
            string compStr = "";
            foreach (var c in comps)
            {
                if (c != null) compStr += $"[{c.GetType().Name}] ";
            }
            sw.WriteLine($"{indent}- '{go.name}' active={go.activeSelf} pos={go.transform.position} rot={go.transform.eulerAngles} comps: {compStr}");

            for (int i = 0; i < go.transform.childCount; i++)
            {
                var child = go.transform.GetChild(i);
                // Don't dump all 169 individual spectators to keep log readable
                if (go.name.Contains("SPECTATORS") && depth >= 1)
                {
                    if (i == 0) sw.WriteLine($"{indent}  ... ({go.transform.childCount} spectator instances) ...");
                    break;
                }
                DumpRecursive(child.gameObject, depth + 1, sw);
            }
        }
    }
}
