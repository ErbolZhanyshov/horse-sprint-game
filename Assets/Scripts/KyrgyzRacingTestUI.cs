using System;
using UnityEngine;

namespace KyrgyzHorseRace
{
    [DisallowMultipleComponent]
    public class KyrgyzRacingTestUI : MonoBehaviour
    {
        public KyrgyzHorseMovementController horseController;
        public KyrgyzRacingCamera racingCamera;

        private GUIStyle titleStyle;
        private GUIStyle buttonStyle;
        private GUIStyle labelStyle;
        private GUIStyle boxStyle;
        private bool stylesInitialized = false;

        private void Awake()
        {
            if (horseController == null)
            {
                horseController = FindAnyObjectByType<KyrgyzHorseMovementController>();
            }
            if (racingCamera == null)
            {
                racingCamera = FindAnyObjectByType<KyrgyzRacingCamera>();
            }
        }

        private void InitStyles()
        {
            if (stylesInitialized) return;

            boxStyle = new GUIStyle(GUI.skin.box);
            Texture2D bgTex = new Texture2D(1, 1);
            bgTex.SetPixel(0, 0, new Color(0.05f, 0.08f, 0.12f, 0.88f));
            bgTex.Apply();
            boxStyle.normal.background = bgTex;

            titleStyle = new GUIStyle(GUI.skin.label);
            titleStyle.fontSize = 15;
            titleStyle.fontStyle = FontStyle.Bold;
            titleStyle.normal.textColor = new Color(0.0f, 0.95f, 1.0f);

            labelStyle = new GUIStyle(GUI.skin.label);
            labelStyle.fontSize = 13;
            labelStyle.normal.textColor = Color.white;

            buttonStyle = new GUIStyle(GUI.skin.button);
            buttonStyle.fontSize = 13;
            buttonStyle.fontStyle = FontStyle.Bold;
            buttonStyle.normal.textColor = Color.white;

            stylesInitialized = true;
        }

        private void OnGUI()
        {
            InitStyles();

            // Control panel in top-left
            float panelWidth = 260f;
            float panelHeight = 240f;
            GUILayout.BeginArea(new Rect(18f, 18f, panelWidth, panelHeight), boxStyle);
            GUILayout.Space(6f);

            GUILayout.Label(" Kyrgyz Horse Race — Controls", titleStyle);
            GUILayout.Space(4f);

            if (horseController != null)
            {
                string stateStr = horseController.currentState.ToString().ToUpper();
                float spd = horseController.currentSpeed;
                float zPos = horseController.transform.position.z;
                GUILayout.Label($"State: <b>{stateStr}</b> ({spd:F1} m/s) | Track Z: {zPos:F1}m", labelStyle);
            }
            else
            {
                GUILayout.Label("State: No Horse Controller", labelStyle);
            }

            if (racingCamera != null)
            {
                GUILayout.Label($"Camera: <b>{racingCamera.currentMode.ToString().ToUpper()}</b> [Key C]", labelStyle);
            }

            GUILayout.Space(8f);

            // Movement Buttons
            GUILayout.BeginHorizontal();
            GUI.backgroundColor = (horseController != null && horseController.currentState == HorseMovementState.Idle) 
                ? new Color(0.2f, 0.8f, 0.3f) : new Color(0.3f, 0.3f, 0.35f);
            if (GUILayout.Button("[1] Idle", buttonStyle, GUILayout.Height(32f)))
            {
                if (horseController != null) horseController.SetState(HorseMovementState.Idle);
            }

            GUI.backgroundColor = (horseController != null && horseController.currentState == HorseMovementState.Walk) 
                ? new Color(0.2f, 0.7f, 1.0f) : new Color(0.3f, 0.3f, 0.35f);
            if (GUILayout.Button("[2] Walk", buttonStyle, GUILayout.Height(32f)))
            {
                if (horseController != null) horseController.SetState(HorseMovementState.Walk);
            }

            GUI.backgroundColor = (horseController != null && horseController.currentState == HorseMovementState.Gallop) 
                ? new Color(1.0f, 0.4f, 0.2f) : new Color(0.3f, 0.3f, 0.35f);
            if (GUILayout.Button("[3] Gallop", buttonStyle, GUILayout.Height(32f)))
            {
                if (horseController != null) horseController.SetState(HorseMovementState.Gallop);
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);

            // Camera Toggle Button
            GUI.backgroundColor = new Color(0.4f, 0.35f, 0.7f);
            string camBtnText = (racingCamera != null && racingCamera.currentMode == CameraViewMode.Chase)
                ? "Switch to Side Camera [C]" : "Switch to Chase Camera [C]";
            if (GUILayout.Button(camBtnText, buttonStyle, GUILayout.Height(30f)))
            {
                if (racingCamera != null) racingCamera.ToggleCameraMode();
            }

            GUILayout.Space(4f);

            // Reset Button
            GUI.backgroundColor = new Color(0.5f, 0.2f, 0.2f);
            if (GUILayout.Button("Reset to Start [R]", buttonStyle, GUILayout.Height(26f)))
            {
                if (horseController != null) horseController.ResetPosition();
            }

            GUI.backgroundColor = Color.white;
            GUILayout.EndArea();
        }
    }
}
