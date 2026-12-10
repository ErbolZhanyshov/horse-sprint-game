using System;
using UnityEngine;

namespace KyrgyzHorseRace
{
    public enum HorseAnimationState
    {
        Idle = 0,
        Walk = 1,
        Run = 2
    }

    /// <summary>
    /// Interactive animation test viewer for Kyrgyz Horse & Rider inside KyrgyzWorld.
    /// Provides keyboard controls [1, 2, 3], on-screen UI buttons, multi-angle camera switching [V],
    /// and right-click orbit controls in Play Mode.
    /// </summary>
    [ExecuteAlways]
    public class HorseAnimationTestViewer : MonoBehaviour
    {
        public enum CameraAnglePreset
        {
            TracksideHero = 0,
            JockeyProfile = 1,
            FrontAction = 2,
            StartGateArchway = 3
        }

        [Header("Animation State")]
        public HorseAnimationState activeState = HorseAnimationState.Idle;
        [Range(0f, 2f)] public float playbackSpeed = 1.0f;
        public string currentClipDisplayName = "Horse_Idle (Standing / Ready)";

        [Header("Display Overlay")]
        public bool showOnScreenOverlay = true;

        [Header("Camera Control")]
        public CameraAnglePreset currentCameraAngle = CameraAnglePreset.TracksideHero;

        private Animator animator;
        private Camera targetCamera;
        private Vector3 orbitCenter;

        private static readonly Vector3[] CamPositions = new Vector3[]
        {
            new Vector3(-2.8f, 2.1f, 1.2f),   // TracksideHero (3/4 trackside)
            new Vector3(-3.2f, 1.45f, 5.0f),  // JockeyProfile (side view)
            new Vector3(3.0f, 1.70f, 9.5f),   // FrontAction (front-quarter view)
            new Vector3(0.0f, 2.20f, -12.0f)  // StartGateArchway (framing track down lane)
        };

        private static readonly Vector3[] CamLookOffsets = new Vector3[]
        {
            new Vector3(0f, 1.20f, 0f),       // Look at saddle/withers
            new Vector3(0f, 1.35f, 0f),       // Look at rider chest
            new Vector3(0f, 1.30f, 0f),       // Look at horse head/chest
            new Vector3(0f, 1.20f, 0f)        // Look down track at mount
        };

        private void OnEnable()
        {
            animator = GetComponent<Animator>();
            UpdateDisplayName();
            FindActiveCamera();
        }

        private void Start()
        {
            animator = GetComponent<Animator>();
            FindActiveCamera();
            ApplyCameraPreset(currentCameraAngle);
        }

        private void Update()
        {
            if (animator == null) animator = GetComponent<Animator>();

            if (Application.isPlaying)
            {
                HandleKeyboardInput();
                HandleMouseOrbit();

                if (animator != null)
                {
                    animator.speed = playbackSpeed;
                    if (animator.GetInteger("AnimationState") != (int)activeState)
                    {
                        animator.SetInteger("AnimationState", (int)activeState);
                        switch (activeState)
                        {
                            case HorseAnimationState.Idle:
                                animator.SetFloat("Speed", 0f);
                                break;
                            case HorseAnimationState.Walk:
                                animator.SetFloat("Speed", 0.5f);
                                break;
                            case HorseAnimationState.Run:
                                animator.SetFloat("Speed", 1.0f);
                                break;
                        }
                    }
                }
            }
        }

        private void HandleKeyboardInput()
        {
            #if ENABLE_INPUT_SYSTEM
            if (UnityEngine.InputSystem.Keyboard.current != null)
            {
                var kb = UnityEngine.InputSystem.Keyboard.current;
                if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) SetState(HorseAnimationState.Idle);
                if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) SetState(HorseAnimationState.Walk);
                if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) SetState(HorseAnimationState.Run);
                if (kb.vKey.wasPressedThisFrame) CycleCameraAngle();
            }
            #endif

            #if ENABLE_LEGACY_INPUT_MANAGER
            try
            {
                if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) SetState(HorseAnimationState.Idle);
                if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) SetState(HorseAnimationState.Walk);
                if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3)) SetState(HorseAnimationState.Run);
                if (Input.GetKeyDown(KeyCode.V)) CycleCameraAngle();
            }
            catch (System.Exception) {}
            #endif
        }

        private void HandleMouseOrbit()
        {
            if (targetCamera == null) FindActiveCamera();
            if (targetCamera == null) return;

            orbitCenter = transform.position + new Vector3(0f, 1.25f, 0f);

            bool rightMouseDown = false;
            Vector2 mouseDelta = Vector2.zero;

            #if ENABLE_INPUT_SYSTEM
            if (UnityEngine.InputSystem.Mouse.current != null)
            {
                var m = UnityEngine.InputSystem.Mouse.current;
                rightMouseDown = m.rightButton.isPressed;
                mouseDelta = m.delta.ReadValue();
            }
            #endif

            #if ENABLE_LEGACY_INPUT_MANAGER
            try
            {
                if (Input.GetMouseButton(1))
                {
                    rightMouseDown = true;
                    mouseDelta = new Vector2(Input.GetAxis("Mouse X") * 10f, Input.GetAxis("Mouse Y") * 10f);
                }
            }
            catch (System.Exception) {}
            #endif

            if (rightMouseDown)
            {
                float yaw = mouseDelta.x * 0.35f;
                float pitch = -mouseDelta.y * 0.25f;

                targetCamera.transform.RotateAround(orbitCenter, Vector3.up, yaw);
                targetCamera.transform.RotateAround(orbitCenter, targetCamera.transform.right, pitch);
                targetCamera.transform.LookAt(orbitCenter);
            }
        }

        public void SetState(HorseAnimationState newState)
        {
            activeState = newState;
            UpdateDisplayName();
            if (animator != null)
            {
                animator.SetInteger("AnimationState", (int)activeState);
                animator.SetFloat("Speed", activeState == HorseAnimationState.Idle ? 0f : (activeState == HorseAnimationState.Walk ? 0.5f : 1.0f));
            }
        }

        public void CycleCameraAngle()
        {
            int next = ((int)currentCameraAngle + 1) % 4;
            ApplyCameraPreset((CameraAnglePreset)next);
        }

        public void ApplyCameraPreset(CameraAnglePreset preset)
        {
            currentCameraAngle = preset;
            if (targetCamera == null) FindActiveCamera();
            if (targetCamera == null) return;

            int idx = (int)preset;
            if (idx >= 0 && idx < CamPositions.Length)
            {
                targetCamera.transform.position = CamPositions[idx];
                Vector3 lookTarget = transform.position + CamLookOffsets[idx];
                targetCamera.transform.LookAt(lookTarget);
            }
        }

        private void FindActiveCamera()
        {
            targetCamera = Camera.main;
            if (targetCamera == null) targetCamera = UnityEngine.Object.FindFirstObjectByType<Camera>();
        }

        private void UpdateDisplayName()
        {
            switch (activeState)
            {
                case HorseAnimationState.Idle:
                    currentClipDisplayName = "Horse_Idle (Standing / Ready on Track)";
                    break;
                case HorseAnimationState.Walk:
                    currentClipDisplayName = "Horse_Walk (Four-Beat Steppe Walk)";
                    break;
                case HorseAnimationState.Run:
                    currentClipDisplayName = "Horse_Run (Full Racing Gallop)";
                    break;
            }
        }

        private void OnGUI()
        {
            if (!showOnScreenOverlay) return;

            int boxWidth = 560;
            int boxHeight = 175;
            int margin = 20;

            GUIStyle boxStyle = new GUIStyle(GUI.skin.box);
            boxStyle.normal.background = MakeTex(2, 2, new Color(0.06f, 0.08f, 0.12f, 0.92f));

            GUIStyle titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            titleStyle.normal.textColor = new Color(0.98f, 0.85f, 0.35f); // Kyrgyz Gold

            GUIStyle stateStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            stateStyle.normal.textColor = Color.white;

            GUIStyle infoStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                alignment = TextAnchor.MiddleLeft
            };
            infoStyle.normal.textColor = new Color(0.78f, 0.84f, 0.90f);

            GUIStyle btnActiveStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold
            };
            btnActiveStyle.normal.textColor = new Color(0.98f, 0.85f, 0.35f);

            GUIStyle btnNormalStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 12
            };

            // Current animator info
            string animInfo = "Animator: Ready";
            if (animator != null && Application.isPlaying)
            {
                var info = animator.GetCurrentAnimatorStateInfo(0);
                animInfo = $"Clip Time: {(info.normalizedTime % 1.0f) * 100f:F0}% | Stride: Active | Speed: {playbackSpeed:F1}x";
            }

            GUILayout.BeginArea(new Rect(margin, margin, boxWidth, boxHeight), boxStyle);
            GUILayout.Space(6);
            GUILayout.Label("  KYRGYZ AT CHABYSH — HORSE & RIDER ENVIRONMENT TEST", titleStyle);
            GUILayout.Label($"  Current Motion:  {currentClipDisplayName}", stateStyle);
            GUILayout.Label($"  Rider & Tack: Socketed to Spine & Head | {animInfo}", infoStyle);
            GUILayout.Space(4);

            // Row 1: Animation buttons
            GUILayout.BeginHorizontal();
            GUILayout.Space(8);
            GUILayout.Label("Locomotion: ", infoStyle, GUILayout.Width(75), GUILayout.Height(28));

            if (GUILayout.Button("[1] Idle", activeState == HorseAnimationState.Idle ? btnActiveStyle : btnNormalStyle, GUILayout.Width(95), GUILayout.Height(28)))
            {
                SetState(HorseAnimationState.Idle);
            }
            GUILayout.Space(4);
            if (GUILayout.Button("[2] Walk", activeState == HorseAnimationState.Walk ? btnActiveStyle : btnNormalStyle, GUILayout.Width(95), GUILayout.Height(28)))
            {
                SetState(HorseAnimationState.Walk);
            }
            GUILayout.Space(4);
            if (GUILayout.Button("[3] Gallop", activeState == HorseAnimationState.Run ? btnActiveStyle : btnNormalStyle, GUILayout.Width(95), GUILayout.Height(28)))
            {
                SetState(HorseAnimationState.Run);
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(4);

            // Row 2: Camera buttons
            GUILayout.BeginHorizontal();
            GUILayout.Space(8);
            GUILayout.Label("Camera [V]: ", infoStyle, GUILayout.Width(75), GUILayout.Height(26));

            if (GUILayout.Button("Trackside 3/4", currentCameraAngle == CameraAnglePreset.TracksideHero ? btnActiveStyle : btnNormalStyle, GUILayout.Width(100), GUILayout.Height(26)))
            {
                ApplyCameraPreset(CameraAnglePreset.TracksideHero);
            }
            GUILayout.Space(4);
            if (GUILayout.Button("Jockey Profile", currentCameraAngle == CameraAnglePreset.JockeyProfile ? btnActiveStyle : btnNormalStyle, GUILayout.Width(100), GUILayout.Height(26)))
            {
                ApplyCameraPreset(CameraAnglePreset.JockeyProfile);
            }
            GUILayout.Space(4);
            if (GUILayout.Button("Front Action", currentCameraAngle == CameraAnglePreset.FrontAction ? btnActiveStyle : btnNormalStyle, GUILayout.Width(95), GUILayout.Height(26)))
            {
                ApplyCameraPreset(CameraAnglePreset.FrontAction);
            }
            GUILayout.Space(4);
            if (GUILayout.Button("Start Gate", currentCameraAngle == CameraAnglePreset.StartGateArchway ? btnActiveStyle : btnNormalStyle, GUILayout.Width(85), GUILayout.Height(26)))
            {
                ApplyCameraPreset(CameraAnglePreset.StartGateArchway);
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(3);
            GUILayout.Label("  Tip: Hold Right Mouse Button & Drag to orbit camera around mount.", infoStyle);
            GUILayout.EndArea();
        }

        private Texture2D MakeTex(int width, int height, Color col)
        {
            Color[] pix = new Color[width * height];
            for (int i = 0; i < pix.Length; ++i) pix[i] = col;
            Texture2D result = new Texture2D(width, height);
            result.SetPixels(pix);
            result.Apply();
            return result;
        }
    }
}
