using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace KyrgyzHorseRace.Editor
{
    public static class LiveGameplayTestRunner
    {
        private const string ScenePath = "Assets/Scenes/KyrgyzHorseRace.unity";

        [MenuItem("KyrgyzHorseRace/Run Live PlayMode Race Test")]
        public static void RunLiveTest()
        {
            if (EditorApplication.isPlaying)
            {
                EditorApplication.isPlaying = false;
                Debug.Log("[LiveGameplayTestRunner] Stopped existing playmode.");
                return;
            }

            var activeScene = SceneManager.GetActiveScene();
            if (activeScene.path != ScenePath)
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            GameObject raceManagerGo = GameObject.Find("RaceManager");
            if (raceManagerGo != null)
            {
                var verifier = raceManagerGo.GetComponent<LiveGameplayVerifier>();
                if (verifier == null) raceManagerGo.AddComponent<LiveGameplayVerifier>();
            }

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();

            Debug.Log("[LiveGameplayTestRunner] Scene configured for live test. Entering PlayMode...");
            EditorApplication.isPlaying = true;
        }

        [MenuItem("KyrgyzHorseRace/Restore Player Manual Control")]
        public static void RestoreManualControl()
        {
            var activeScene = SceneManager.GetActiveScene();
            if (activeScene.path != ScenePath)
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            GameObject raceManagerGo = GameObject.Find("RaceManager");
            if (raceManagerGo != null)
            {
                var verifier = raceManagerGo.GetComponent<LiveGameplayVerifier>();
                if (verifier != null) Object.DestroyImmediate(verifier);
            }

            GameObject horseGo = GameObject.Find("Player_Horse");
            if (horseGo != null)
            {
                var controller = horseGo.GetComponent<HorseController>();
                if (controller != null)
                {
                    controller.autoThrottle = false;
                    controller.PlaceAtTrackPosition(-6.0f, 0f);
                }
            }

            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                var racingCam = mainCam.GetComponent<HorseRacingCamera>();
                if (racingCam != null) racingCam.SnapToTarget();
            }

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();

            Debug.Log("[LiveGameplayTestRunner] Scene restored for interactive player control (W/A/S/D / touch).");
        }
    }
}
