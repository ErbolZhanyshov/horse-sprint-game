using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace KyrgyzHorseRace.Editor
{
    public static class InspectMainRaceScene
    {
        [MenuItem("KyrgyzHorseRace/Inspect Main Scene")]
        public static void Inspect()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/KyrgyzHorseRace.unity", OpenSceneMode.Single);
            Debug.Log($"Loaded Scene: {scene.path}");

            var roots = scene.GetRootGameObjects();
            Debug.Log($"Root GameObject count: {roots.Length}");
            foreach (var r in roots)
            {
                Debug.Log($"Root: '{r.name}' (children: {r.transform.childCount})");
                if (r.name.Contains("SPECTATOR"))
                {
                    DumpChildren(r, "  ");
                }
                else if (r.name.Contains("RACING"))
                {
                    DumpChildren(r, "  ");
                }
            }
        }

        private static void DumpChildren(GameObject go, string indent)
        {
            for (int i = 0; i < go.transform.childCount; i++)
            {
                var child = go.transform.GetChild(i);
                var rends = child.GetComponentsInChildren<Renderer>();
                Debug.Log($"{indent}- '{child.name}' pos={child.position}, renderers={rends.Length}");
            }
        }
    }
}
