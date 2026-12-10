using UnityEditor;
using UnityEngine;

namespace KyrgyzHorseRace.Editor
{
    // [InitializeOnLoad]
    public static class AutoEnvironmentRunner
    {
        private const string SessionKey = "KyrgyzSpectator_FullPipeline_v125";

        static AutoEnvironmentRunner()
        {
            EditorApplication.delayCall += RunOnce;
        }

        private static void RunOnce()
        {
            if (!SessionState.GetBool(SessionKey, false))
            {
                SessionState.SetBool(SessionKey, true);
                Debug.Log("<color=#4CAF50><b>[KyrgyzHorseRace] Auto-running CompleteSpectatorWorkflow.RunFullWorkflow() (v125)...</b></color>");
                CompleteSpectatorWorkflow.RunFullWorkflow();
            }
        }
    }
}
