using System;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace KyrgyzHorseRace.Editor
{
    public static class SceneDiagnostics
    {
        [MenuItem("Kyrgyz At Chabysh/Diagnose Active Track Scene", priority = 1)]
        public static void RunDiagnostic()
        {
            var scene = EditorSceneManager.OpenScene("Assets/KyrgyzWorld/Scenes/KyrgyzWorld_HorseRider_Track_Test.unity", OpenSceneMode.Single);
            Debug.Log("==============================================================");
            Debug.Log("               TRACK SCENE DEEP DIAGNOSTIC                    ");
            Debug.Log("==============================================================");

            GameObject horseGo = GameObject.Find("KyrgyzHorse_With_Rider_Master");
            if (horseGo == null)
            {
                Debug.LogError("KyrgyzHorse_With_Rider_Master NOT FOUND in scene!");
                return;
            }

            Debug.Log($"Horse Root '{horseGo.name}': Pos={horseGo.transform.position}, Rot={horseGo.transform.eulerAngles}, Scale={horseGo.transform.localScale}");

            var rends = horseGo.GetComponentsInChildren<Renderer>(true);
            Debug.Log($"Total Renderers on Horse hierarchy: {rends.Length}");
            foreach (var r in rends)
            {
                Debug.Log($"  Renderer on '{r.name}' (Type: {r.GetType().Name}, Enabled={r.enabled}, GoActive={r.gameObject.activeInHierarchy})");
                Debug.Log($"    World Pos: {r.transform.position}, Scale: {r.transform.lossyScale}, Bounds: Center={r.bounds.center}, Size={r.bounds.size}");
                Debug.Log($"    Materials ({r.sharedMaterials.Length}): {string.Join(", ", Array.ConvertAll(r.sharedMaterials, m => m != null ? m.name : "NULL"))}");
            }

            Camera cam = Camera.main;
            if (cam == null) cam = UnityEngine.Object.FindAnyObjectByType<Camera>();
            if (cam != null)
            {
                float dist = Vector3.Distance(cam.transform.position, horseGo.transform.position);
                Debug.Log($"Camera '{cam.name}': Pos={cam.transform.position}, Rot={cam.transform.eulerAngles}, FOV={cam.fieldOfView}");
                Debug.Log($"  Distance from Camera to Horse: {dist:F2} meters!");
            }
            else
            {
                Debug.LogError("No Camera found in scene!");
            }

            Debug.Log("==============================================================");
        }
    }
}
