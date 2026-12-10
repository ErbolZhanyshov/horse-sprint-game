using System;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KyrgyzHorseRace
{
    public enum CameraViewMode
    {
        Chase = 0,
        Side = 1
    }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public class KyrgyzRacingCamera : MonoBehaviour
    {
        [Header("Target")]
        public Transform target;

        [Header("Mode")]
        public CameraViewMode currentMode = CameraViewMode.Chase;

        [Header("Chase Mode Offsets")]
        public Vector3 chaseOffset = new Vector3(0f, 2.0f, -4.5f);
        public Vector3 chaseLookOffset = new Vector3(0f, 1.3f, 2.5f);

        [Header("Side Mode Offsets")]
        public Vector3 sideOffset = new Vector3(-3.2f, 1.35f, 0.8f);
        public Vector3 sideLookOffset = new Vector3(0f, 1.1f, 0.2f);

        [Header("Smoothing")]
        public float positionSmoothTime = 0.12f;
        public float rotationSmoothSpeed = 10f;

        private Vector3 currentVelocity = Vector3.zero;

        private void Start()
        {
            if (target == null)
            {
                var horse = GameObject.Find("KyrgyzHorse_With_Rider_Master");
                if (horse == null) horse = GameObject.Find("Player_Horse");
                if (horse != null) target = horse.transform;
            }

            SnapToTarget();
        }

        private void LateUpdate()
        {
            HandleCameraInput();

            if (target == null) return;

            UpdateCameraTransform(false);
        }

        private void HandleCameraInput()
        {
            bool toggleKey = false;

            #if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null && kb.cKey.wasPressedThisFrame)
            {
                toggleKey = true;
            }
            #endif

            #if !ENABLE_INPUT_SYSTEM || ENABLE_LEGACY_INPUT_MANAGER
            try
            {
                if (Input.GetKeyDown(KeyCode.C)) toggleKey = true;
            }
            catch (InvalidOperationException)
            {
                // Silently ignore legacy input error
            }
            #endif

            if (toggleKey)
            {
                ToggleCameraMode();
            }
        }

        public void ToggleCameraMode()
        {
            currentMode = (currentMode == CameraViewMode.Chase) ? CameraViewMode.Side : CameraViewMode.Chase;
        }

        public void SetMode(CameraViewMode mode)
        {
            currentMode = mode;
        }

        public void SnapToTarget()
        {
            if (target == null) return;
            UpdateCameraTransform(true);
        }

        private void UpdateCameraTransform(bool instant)
        {
            Vector3 offset;
            Vector3 lookOffset;

            if (currentMode == CameraViewMode.Chase)
            {
                offset = chaseOffset;
                lookOffset = chaseLookOffset;
            }
            else
            {
                offset = sideOffset;
                lookOffset = sideLookOffset;
            }

            Vector3 desiredPosition = target.position + target.TransformDirection(offset);
            Vector3 lookTarget = target.position + target.TransformDirection(lookOffset);

            if (instant)
            {
                transform.position = desiredPosition;
                transform.rotation = Quaternion.LookRotation(lookTarget - desiredPosition, Vector3.up);
            }
            else
            {
                transform.position = Vector3.SmoothDamp(transform.position, desiredPosition, ref currentVelocity, positionSmoothTime);
                Quaternion desiredRotation = Quaternion.LookRotation(lookTarget - transform.position, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, desiredRotation, rotationSmoothSpeed * Time.deltaTime);
            }
        }
    }
}
