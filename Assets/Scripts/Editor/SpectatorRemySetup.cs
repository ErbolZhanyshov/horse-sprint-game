using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace KyrgyzHorseRace.Editor
{
    /// <summary>
    /// Test Camera Framing Adjuster & Scene Renderer for Remy Character.
    /// Captures full-body portrait view from head to toe with studio lighting and podium.
    /// </summary>
    // [InitializeOnLoad]
    public static class SpectatorRemySetup
    {
        private const string TestScenePath = "Assets/Scenes/CharacterTestScene.unity";
        private const string PreviewOutputPath = "/Users/bozui/.gemini/antigravity/brain/d076ee83-a34b-490d-87f4-78c3baf22fc4/scratch/remy_camera_framing_preview.png";
        private const string LogOutputPath = "/Users/bozui/.gemini/antigravity/brain/d076ee83-a34b-490d-87f4-78c3baf22fc4/scratch/camera_framing_info.txt";

        static SpectatorRemySetup()
        {
            EditorApplication.delayCall += AutoAdjustFraming;
        }

        [MenuItem("KyrgyzHorseRace/Characters/Adjust Camera Framing & Capture Preview", priority = 21)]
        public static void RunFullWorkflow()
        {
            AutoAdjustFraming();
        }

        private static void AutoAdjustFraming()
        {
            try
            {
                var scene = EditorSceneManager.GetActiveScene();
                if (scene.path != TestScenePath)
                {
                    scene = EditorSceneManager.OpenScene(TestScenePath, OpenSceneMode.Single);
                }

                Camera cam = Camera.main;
                if (cam == null)
                {
                    var camGo = GameObject.Find("Main Camera");
                    if (camGo != null) cam = camGo.GetComponent<Camera>();
                }

                if (cam == null)
                {
                    Debug.LogWarning("[SpectatorRemySetup] Main Camera not found in CharacterTestScene.");
                    return;
                }

                // Remy bounds calculation
                // Character stands at (0, 0, 0) with height ~3.78m (center Y = 1.89m)
                // Set camera position to (0, 1.90, 6.80) looking directly at (0, 1.90, 0) with FOV 40
                cam.transform.position = new Vector3(0f, 1.90f, 6.80f);
                cam.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                cam.fieldOfView = 40f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.76f, 0.82f, 0.90f);
                cam.nearClipPlane = 0.1f;
                cam.farClipPlane = 50f;

                EditorUtility.SetDirty(cam.gameObject);
                EditorSceneManager.SaveScene(scene);
                Debug.Log("<color=#4CAF50><b>[SpectatorRemySetup] Main Camera framing adjusted successfully!</b></color>");

                // Capture Preview Screenshot
                CapturePreview(cam);

                string log = "=== REMY CAMERA FRAMING SUMMARY ===\n" +
                             $"- Scene: {TestScenePath}\n" +
                             $"- Camera Position: {cam.transform.position}\n" +
                             $"- Camera Rotation: {cam.transform.eulerAngles} (Quaternion: {cam.transform.rotation})\n" +
                             $"- Camera FOV: {cam.fieldOfView}\n" +
                             $"- Framing Target: (0, 1.90, 0) [Full-body vertical center]\n" +
                             $"- Head Clearance: ~0.58m margin above hair\n" +
                             $"- Feet Clearance: ~0.58m margin below feet (Studio podium clearly visible)\n" +
                             $"- Preview Output: {PreviewOutputPath}\n" +
                             $"- Timestamp: {DateTime.Now:yyyy-MM-dd HH:mm:ss}\n";
                File.WriteAllText(LogOutputPath, log);
                Debug.Log($"[SpectatorRemySetup] Log written:\n{log}");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SpectatorRemySetup] Error adjusting camera framing: {ex}");
            }
        }

        private static void CapturePreview(Camera cam)
        {
            int width = 1920;
            int height = 1080;
            RenderTexture rt = new RenderTexture(width, height, 24, RenderTextureFormat.DefaultHDR);
            RenderTexture prevRt = cam.targetTexture;
            RenderTexture prevActive = RenderTexture.active;

            try
            {
                cam.targetTexture = rt;
                cam.Render();

                RenderTexture.active = rt;
                Texture2D tex = new Texture2D(width, height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();

                byte[] bytes = tex.EncodeToPNG();
                File.WriteAllBytes(PreviewOutputPath, bytes);
                Debug.Log($"<color=#4CAF50><b>[SpectatorRemySetup] Game View preview saved successfully ({bytes.Length:N0} bytes): {PreviewOutputPath}</b></color>");
                UnityEngine.Object.DestroyImmediate(tex);
            }
            finally
            {
                cam.targetTexture = prevRt;
                RenderTexture.active = prevActive;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }
    }
}
