using UnityEngine;

namespace KyrgyzHorseRace
{
    /// <summary>
    /// Smooth third-person chase camera for Kyrgyz Horse Racing.
    /// Eliminates jitter, handles curves with natural banking lookahead, conforms to terrain,
    /// and provides speed-based dynamic field-of-view widening.
    /// </summary>
    public class HorseRacingCamera : MonoBehaviour
    {
        [Header("Target Tracking")]
        [Tooltip("The horse or player mount to follow")]
        public Transform target;

        [Tooltip("Optional reference to horse controller for speed-based FOV")]
        public HorseController horseController;

        [Header("Framing & Offset")]
        [Tooltip("Distance behind the horse")]
        public float distance = 6.0f;

        [Tooltip("Height above the horse's pivot")]
        public float height = 2.7f;

        [Tooltip("Lateral side offset (e.g. 0 for centered, 0.4 for slight shoulder offset)")]
        public float lateralOffset = 0.0f;

        [Tooltip("Vertical look-at target offset on the horse (withers/saddle)")]
        public float lookAtHeightOffset = 1.3f;

        [Tooltip("Look-ahead distance forward down the track to anticipate curves")]
        public float lookAheadDistance = 5.0f;

        [Header("Smoothing")]
        [Tooltip("Smooth position damping time in seconds")]
        public float positionSmoothTime = 0.12f;

        [Tooltip("Rotation follow speed")]
        public float rotationSmoothSpeed = 6.0f;

        [Header("Dynamic Speed FOV")]
        [Tooltip("Field of View at rest/trot")]
        public float baseFOV = 48f;

        [Tooltip("Field of View at maximum gallop")]
        public float gallopFOV = 58f;

        [Tooltip("FOV smoothing speed")]
        public float fovSmoothSpeed = 4.0f;

        [Header("Collision & Terrain Avoidance")]
        [Tooltip("Minimum height of camera above terrain")]
        public float minHeightAboveGround = 0.8f;

        public LayerMask obstacleLayer = ~0;

        private Camera cam;
        private Vector3 currentVelocity;
        private float currentFOV;

        private void Awake()
        {
            cam = GetComponent<Camera>();
            if (cam != null) currentFOV = cam.fieldOfView;
            if (target != null && horseController == null)
            {
                horseController = target.GetComponent<HorseController>();
            }
        }

        private void LateUpdate()
        {
            if (target == null) return;

            UpdateCameraTransform();
            UpdateDynamicFOV();
        }

        private void UpdateCameraTransform()
        {
            // Compute ideal camera position behind the horse
            Vector3 targetFwd = target.forward;
            targetFwd.y = 0f;
            if (targetFwd.sqrMagnitude < 0.001f) targetFwd = Vector3.forward;
            targetFwd.Normalize();
            Vector3 targetRight = Vector3.Cross(Vector3.up, targetFwd).normalized;

            Vector3 idealPos = target.position - targetFwd * distance + targetRight * lateralOffset + Vector3.up * height;

            // Ground clearance check (avoid camera dipping below rolling hills or terrain)
            RaycastHit[] hits = Physics.RaycastAll(idealPos + Vector3.up * 5f, Vector3.down, 10f, obstacleLayer, QueryTriggerInteraction.Ignore);
            float highestGroundY = -9999f;
            foreach (var hit in hits)
            {
                if (target != null && hit.collider != null && hit.collider.transform.root == target.root) continue;
                if (hit.point.y > highestGroundY) highestGroundY = hit.point.y;
            }

            if (highestGroundY > -9000f)
            {
                float minGroundY = highestGroundY + minHeightAboveGround;
                if (idealPos.y < minGroundY)
                {
                    idealPos.y = minGroundY;
                }
            }

            // Smooth position movement
            transform.position = Vector3.SmoothDamp(transform.position, idealPos, ref currentVelocity, positionSmoothTime);

            // Compute look target slightly ahead of the horse
            Vector3 lookTarget = target.position + Vector3.up * lookAtHeightOffset + targetFwd * lookAheadDistance;
            Vector3 lookDir = (lookTarget - transform.position).normalized;

            if (lookDir.sqrMagnitude > 0.001f)
            {
                Quaternion targetRot = Quaternion.LookRotation(lookDir, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, rotationSmoothSpeed * Time.deltaTime);
            }
        }

        private void UpdateDynamicFOV()
        {
            if (cam == null) return;

            float speedRatio = 0f;
            if (horseController != null)
            {
                speedRatio = Mathf.Clamp01(horseController.CurrentSpeed / horseController.maxGallopSpeed);
            }

            float targetFOV = Mathf.Lerp(baseFOV, gallopFOV, speedRatio);
            currentFOV = Mathf.Lerp(currentFOV, targetFOV, fovSmoothSpeed * Time.deltaTime);
            cam.fieldOfView = currentFOV;
        }

        /// <summary>
        /// Instantly snaps the camera to ideal position behind target without damping
        /// </summary>
        public void SnapToTarget()
        {
            if (target == null) return;
            Vector3 targetFwd = target.forward;
            targetFwd.y = 0f;
            targetFwd.Normalize();
            Vector3 targetRight = Vector3.Cross(Vector3.up, targetFwd).normalized;

            Vector3 idealPos = target.position - targetFwd * distance + targetRight * lateralOffset + Vector3.up * height;
            transform.position = idealPos;

            Vector3 lookTarget = target.position + Vector3.up * lookAtHeightOffset + targetFwd * lookAheadDistance;
            transform.rotation = Quaternion.LookRotation((lookTarget - transform.position).normalized, Vector3.up);

            currentVelocity = Vector3.zero;
        }
    }
}
