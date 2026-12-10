using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace KyrgyzHorseRace.Editor
{
    public static class PrintClipCurves
    {
        [MenuItem("KyrgyzHorseRace/Meshy Horse/Print Clip Curves")]
        public static void Run()
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("Assets/Horse/Animation/Horse_Idle.fbx");
            AnimationClip clip = null;
            foreach (var a in assets)
            {
                if (a is AnimationClip c && !c.name.StartsWith("__preview__")) { clip = c; break; }
            }

            if (clip == null) return;
            var bindings = AnimationUtility.GetCurveBindings(clip);
            HashSet<string> propNames = new HashSet<string>();
            foreach (var b in bindings) propNames.Add(b.propertyName);
            Debug.Log($"[PrintClipCurves] Properties in clip: {string.Join(", ", propNames)}");

            // Look specifically at Root, Hips, LeftUpLeg, Spine
            foreach (var b in bindings)
            {
                if (b.path == "Root" || b.path == "Root/Hips" || b.path == "Root/Hips/Spine")
                {
                    var curve = AnimationUtility.GetEditorCurve(clip, b);
                    float val0 = curve != null && curve.length > 0 ? curve.keys[0].value : 0;
                    Debug.Log($"Path='{b.path}', Prop='{b.propertyName}', val[0]={val0}");
                }
            }
        }
    }
}
