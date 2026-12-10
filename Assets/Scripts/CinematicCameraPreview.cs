using UnityEngine;

namespace KyrgyzHorseRace
{
    /// <summary>
    /// Smooth cinematic camera preview component for the Kyrgyz Horse Race environment.
    /// Provides gentle panning or slow orbiting during Play Mode to showcase the environment.
    /// </summary>
    public class CinematicCameraPreview : MonoBehaviour
    {
        [Header("Movement Settings")]
        [Tooltip("Enable slow automatic cinematic panning in Play Mode")]
        public bool autoPan = true;

        [Tooltip("Subtle breathing / floating amplitude")]
        public float heightBobAmplitude = 0.08f;
        public float heightBobFrequency = 0.2f;

        private Vector3 initialPosition;
        private Quaternion initialRotation;
        private float timer;

        private void Start()
        {
            initialPosition = transform.position;
            initialRotation = transform.rotation;
        }

        private void Update()
        {
            if (!autoPan) return;

            timer += Time.deltaTime;

            // Very subtle, stable cinematic floating motion that preserves the master framing
            float driftX = Mathf.Sin(timer * 0.1f) * 0.25f;
            float bobY = Mathf.Sin(timer * heightBobFrequency) * heightBobAmplitude;
            transform.position = initialPosition + new Vector3(driftX, bobY, 0f);

            // Subtle gentle horizontal gaze drift (less than 0.6 degrees)
            float yaw = Mathf.Sin(timer * 0.08f) * 0.5f;
            transform.rotation = initialRotation * Quaternion.Euler(0f, yaw, 0f);
        }
    }
}
