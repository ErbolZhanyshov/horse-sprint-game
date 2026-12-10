using System;
using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;

namespace KyrgyzHorseRace.Editor
{
    public static class InspectWalkAndRiderPose
    {
        [MenuItem("Kyrgyz At Chabysh/Inspect Walk And Rider Pose")]
        public static void Inspect()
        {
            Debug.Log("<b><color=#00E5FF>=== INSPECTING HORSE ANIMATOR & RIDER CLIPS ===</color></b>");

            // 1. Inspect Horse Animator Controller
            string horseCtrlPath = "Assets/ithappy/Animals_FREE/Animations/Animation_Controllers/Horse.controller";
            var horseCtrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(horseCtrlPath);
            if (horseCtrl != null)
            {
                Debug.Log($"[HorseController] Layers: {horseCtrl.layers.Length}, Parameters: {horseCtrl.parameters.Length}");
                foreach (var p in horseCtrl.parameters)
                {
                    Debug.Log($"[HorseController Parameter] Name: '{p.name}', Type: {p.type}, DefaultFloat: {p.defaultFloat}, DefaultInt: {p.defaultInt}");
                }

                foreach (var layer in horseCtrl.layers)
                {
                    Debug.Log($"[HorseController Layer] Name: '{layer.name}'");
                    DumpStateMachine(layer.stateMachine, "  ");
                }
            }
            else
            {
                Debug.LogError("Could not find Horse.controller at " + horseCtrlPath);
            }

            // 2. Inspect Horse_001.fbx Clips
            string horseFbxPath = "Assets/ithappy/Animals_FREE/Meshes/Horse_001.fbx";
            var horseAssets = AssetDatabase.LoadAllAssetsAtPath(horseFbxPath);
            Debug.Log($"[Horse_001.fbx] Total sub-assets: {horseAssets.Length}");
            foreach (var a in horseAssets)
            {
                if (a is AnimationClip clip)
                {
                    Debug.Log($"[Horse Clip] Name: '{clip.name}', Length: {clip.length}s, isLooping: {clip.isLooping}, wrapMode: {clip.wrapMode}");
                }
            }

            // 3. Inspect Rider FBX Clips
            string riderFbxPath = "Assets/Characters/KyrgyzRider/NewMixamoRider/Meshy_AI_kyrgyz_rider_rigged_20261127_animated_mixamo_All_animation.fbx";
            var riderAssets = AssetDatabase.LoadAllAssetsAtPath(riderFbxPath);
            Debug.Log($"[Rider All_animation.fbx] Total sub-assets: {riderAssets.Length}");
            foreach (var a in riderAssets)
            {
                if (a is AnimationClip clip)
                {
                    Debug.Log($"[Rider Clip] Name: '{clip.name}', Length: {clip.length}s, isLooping: {clip.isLooping}");
                }
            }

            // 4. Inspect Rider Mounted Riding FBX
            string mountedPath = "Assets/Characters/KyrgyzRider/NewMixamoRider/Kyrgyz_Rider_Mounted_Riding.fbx";
            var mountedAssets = AssetDatabase.LoadAllAssetsAtPath(mountedPath);
            Debug.Log($"[Rider Mounted_Riding.fbx] Total sub-assets: {mountedAssets.Length}");
            foreach (var a in mountedAssets)
            {
                if (a is AnimationClip clip)
                {
                    Debug.Log($"[Mounted Clip] Name: '{clip.name}', Length: {clip.length}s, isLooping: {clip.isLooping}");
                }
            }

            // 5. Inspect KyrgyzRider_Controller.controller
            string riderCtrlPath = "Assets/Characters/KyrgyzRider/NewMixamoRider/KyrgyzRider_Controller.controller";
            var riderCtrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(riderCtrlPath);
            if (riderCtrl != null)
            {
                Debug.Log($"[RiderController] Layers: {riderCtrl.layers.Length}, Parameters: {riderCtrl.parameters.Length}");
                foreach (var p in riderCtrl.parameters)
                {
                    Debug.Log($"[RiderController Parameter] Name: '{p.name}', Type: {p.type}");
                }
                foreach (var layer in riderCtrl.layers)
                {
                    Debug.Log($"[RiderController Layer] Name: '{layer.name}'");
                    DumpStateMachine(layer.stateMachine, "  ");
                }
            }
        }

        private static void DumpStateMachine(AnimatorStateMachine sm, string indent)
        {
            Debug.Log($"{indent}StateMachine: '{sm.name}', DefaultState: '{sm.defaultState?.name}'");
            foreach (var childState in sm.states)
            {
                var state = childState.state;
                string motionName = state.motion != null ? state.motion.name : "NULL";
                string motionType = state.motion != null ? state.motion.GetType().Name : "None";
                Debug.Log($"{indent}  State: '{state.name}', Motion: '{motionName}' ({motionType}), Speed: {state.speed}");

                if (state.motion is BlendTree bt)
                {
                    Debug.Log($"{indent}    BlendTree: '{bt.name}', BlendType: {bt.blendType}, Parameter: '{bt.blendParameter}', ParameterY: '{bt.blendParameterY}', Children: {bt.children.Length}");
                    foreach (var child in bt.children)
                    {
                        Debug.Log($"{indent}      Child Motion: '{child.motion?.name}', Pos: {child.position}, Threshold: {child.threshold}, Speed: {child.timeScale}");
                    }
                }

                foreach (var trans in state.transitions)
                {
                    string target = trans.destinationState != null ? trans.destinationState.name : (trans.destinationStateMachine != null ? trans.destinationStateMachine.name : "Exit");
                    string conds = "";
                    foreach (var c in trans.conditions)
                    {
                        conds += $"[{c.parameter} {c.mode} {c.threshold}] ";
                    }
                    Debug.Log($"{indent}    Transition -> '{target}', HasExitTime: {trans.hasExitTime}, Duration: {trans.duration}, Conditions: {conds}");
                }
            }

            foreach (var anyTrans in sm.anyStateTransitions)
            {
                string target = anyTrans.destinationState != null ? anyTrans.destinationState.name : "Exit";
                string conds = "";
                foreach (var c in anyTrans.conditions)
                {
                    conds += $"[{c.parameter} {c.mode} {c.threshold}] ";
                }
                Debug.Log($"{indent}  AnyState Transition -> '{target}', Conditions: {conds}");
            }
        }
    }
}
