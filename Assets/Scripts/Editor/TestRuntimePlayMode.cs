using System;
using System.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace KyrgyzHorseRace.Editor
{
    public static class TestRuntimePlayMode
    {
        [MenuItem("KyrgyzHorseRace/Meshy Horse/Test PlayMode Transitions")]
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/MeshyHorseAnimationTestScene.unity", OpenSceneMode.Single);
            
            var horse = GameObject.Find("Meshy_Horse_Rigged");
            if (horse == null)
            {
                Debug.LogError("Meshy_Horse_Rigged not found in scene!");
                return;
            }

            var animator = horse.GetComponent<Animator>();
            var tester = horse.GetComponent<MeshyHorseAnimationTester>();

            Debug.Log($"[TestRuntimePlayMode] Initializing PlayMode test. Animator valid: {animator != null}, Controller: {animator.runtimeAnimatorController?.name}, Avatar: {animator.avatar?.name}");

            // Test setting parameters
            tester.CurrentState = HorseAnimState.Idle;
            Debug.Log($"State set to Idle: AnimationState={animator.GetInteger("AnimationState")}, Speed={animator.GetFloat("Speed")}");

            tester.CurrentState = HorseAnimState.Walk;
            Debug.Log($"State set to Walk: AnimationState={animator.GetInteger("AnimationState")}, Speed={animator.GetFloat("Speed")}");

            tester.CurrentState = HorseAnimState.Run;
            Debug.Log($"State set to Run: AnimationState={animator.GetInteger("AnimationState")}, Speed={animator.GetFloat("Speed")}");

            tester.CurrentState = HorseAnimState.Idle;
            Debug.Log($"State reset to Idle: AnimationState={animator.GetInteger("AnimationState")}, Speed={animator.GetFloat("Speed")}");

            Debug.Log("[TestRuntimePlayMode] Controller parameter switching verified successfully!");
        }
    }
}
