using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace KyrgyzHorseRace.Editor
{
    public static class InspectHorseAnimations
    {
        [MenuItem("KyrgyzHorseRace/Meshy Horse/Inspect Animation Compatibility")]
        public static void Run()
        {
            Debug.Log("=================================================");
            Debug.Log("    INSPECTING HORSE ANIMATION COMPATIBILITY     ");
            Debug.Log("=================================================");

            string[] animPaths = new string[]
            {
                "Assets/Horse/Animation/Horse_Idle.fbx",
                "Assets/Horse/Animation/Horse_Walk.fbx",
                "Assets/Horse/Animation/Horse_Run.fbx"
            };

            string meshyRiggedPath = "Assets/Characters/Horses/Meshy_Test/Rigged/Meshy_Horse_Rigged.fbx";
            string baseHorsePath = "Assets/Horse/Model/Horse.FBX";

            // 1. Check Avatars
            Avatar baseAvatar = null;
            foreach (var a in AssetDatabase.LoadAllAssetsAtPath(baseHorsePath))
            {
                if (a is Avatar av) { baseAvatar = av; break; }
            }
            Debug.Log($"Base Horse Avatar: {baseAvatar?.name} (isValid={baseAvatar?.isValid})");

            Avatar meshyAvatar = null;
            foreach (var a in AssetDatabase.LoadAllAssetsAtPath(meshyRiggedPath))
            {
                if (a is Avatar av) { meshyAvatar = av; break; }
            }
            Debug.Log($"Meshy Horse Avatar: {meshyAvatar?.name} (isValid={meshyAvatar?.isValid})");

            // 2. Load Meshy Horse GameObject to check bone hierarchy paths
            GameObject meshyGo = AssetDatabase.LoadAssetAtPath<GameObject>(meshyRiggedPath);
            HashSet<string> meshyBonePaths = new HashSet<string>();
            CollectBonePaths(meshyGo.transform, "", meshyBonePaths);
            Debug.Log($"Meshy Horse total hierarchy nodes: {meshyBonePaths.Count}");

            // 3. Inspect each animation clip and compare curve bindings
            foreach (var p in animPaths)
            {
                var subAssets = AssetDatabase.LoadAllAssetsAtPath(p);
                AnimationClip clip = null;
                Avatar animAvatar = null;
                foreach (var s in subAssets)
                {
                    if (s is AnimationClip c && !c.name.StartsWith("__preview__")) clip = c;
                    if (s is Avatar av) animAvatar = av;
                }

                Debug.Log($"\n--- Animation Asset: {p} ---");
                Debug.Log($"Avatar in asset: {animAvatar?.name} (isValid={animAvatar?.isValid})");
                if (clip == null)
                {
                    Debug.LogError($"No AnimationClip found in {p}!");
                    continue;
                }

                Debug.Log($"Clip Name: {clip.name}, Length: {clip.length:F2}s, FrameRate: {clip.frameRate}, Loop: {clip.isLooping}");

                var bindings = AnimationUtility.GetCurveBindings(clip);
                Debug.Log($"Total curve bindings: {bindings.Length}");

                HashSet<string> clipPaths = new HashSet<string>();
                int matchedBindings = 0;
                int unmatchedBindings = 0;

                foreach (var b in bindings)
                {
                    clipPaths.Add(b.path);
                    if (meshyBonePaths.Contains(b.path))
                    {
                        matchedBindings++;
                    }
                    else
                    {
                        unmatchedBindings++;
                        if (unmatchedBindings <= 5)
                        {
                            Debug.LogWarning($"Unmatched binding path: '{b.path}' in {clip.name}");
                        }
                    }
                }

                Debug.Log($"Unique bone paths in clip: {clipPaths.Count}");
                Debug.Log($"Binding match rate: {matchedBindings}/{bindings.Length} ({matchedBindings * 100f / Mathf.Max(bindings.Length, 1):F1}%)");
            }

            Debug.Log("\n=================================================");
        }

        private static void CollectBonePaths(Transform t, string currentPath, HashSet<string> paths)
        {
            if (!string.IsNullOrEmpty(currentPath))
            {
                paths.Add(currentPath);
            }

            for (int i = 0; i < t.childCount; i++)
            {
                var c = t.GetChild(i);
                string nextPath = string.IsNullOrEmpty(currentPath) ? c.name : currentPath + "/" + c.name;
                CollectBonePaths(c, nextPath, paths);
            }
        }
    }
}
