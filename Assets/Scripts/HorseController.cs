using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KyrgyzHorseRace
{
    /// <summary>
    /// Smooth, responsive Horse Movement and Steering Controller for Kyrgyz Horse Racing (At Chabysh).
    /// Features acceleration, deceleration, responsive steering, terrain conformance, track boundary protection,
    /// and dynamic animation blending.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class HorseController : MonoBehaviour
    {
        [Header("Speed & Acceleration")]
        [Tooltip("Maximum galloping speed in meters per second (18 m/s ~= 65 km/h)")]
        public float maxGallopSpeed = 18.5f;

        [Tooltip("Walking / trotting speed")]
        public float walkSpeed = 6.0f;

        [Tooltip("Reverse / backing up speed")]
        public float reverseSpeed = 2.5f;

        [Tooltip("Acceleration rate in m/s^2")]
        public float acceleration = 8.5f;

        [Tooltip("Braking deceleration rate in m/s^2")]
        public float brakeDeceleration = 14.0f;

        [Tooltip("Natural coasting deceleration when no input is pressed")]
        public float coastDeceleration = 3.5f;

        [Header("Steering & Turn Smoothing")]
        [Tooltip("Base steering turn rate in degrees per second")]
        public float baseTurnRate = 58.0f;

        [Tooltip("Maximum banking/lean angle in degrees during sharp turns")]
        public float maxBankAngle = 4.5f;

        [Tooltip("Bank return speed")]
        public float bankSmoothing = 6.0f;

        [Header("Track Boundary Enforcement")]
        [Tooltip("Enable elastic boundary keeping the horse safely on the dirt track")]
        public bool enforceTrackBounds = true;

        [Tooltip("Maximum allowed distance from track center line before deflection (fence is at 9.2m)")]
        public float maxTrackLateralDistance = 7.6f;

        [Header("Terrain Alignment")]
        [Tooltip("Layer mask for terrain / landscape")]
        public LayerMask groundLayer = ~0;

        [Tooltip("Height offset of horse pivot above ground")]
        public float groundOffset = 0.02f;

        [Tooltip("Speed of conforming to terrain normal")]
        public float normalAlignSpeed = 8.0f;

        [Header("Sound Effects (Optional)")]
        public AudioSource gallopAudio;
        public AudioSource whinnyAudio;

        [Header("Autopilot / Demo Mode")]
        [Tooltip("Auto-accelerate down the track for automated test runs or demo mode")]
        public bool autoThrottle = false;

        // Current motion state
        public float CurrentSpeed { get; private set; }
        public float CurrentSpeedKmh => CurrentSpeed * 3.6f;
        public float ThrottleInput { get; set; }
        public float SteerInput { get; set; }

        public bool IsControllable { get; set; } = true;

        private Animator animator;
        private float currentYaw;
        private float currentBank;
        private Vector3 groundNormal = Vector3.up;
        private float targetGroundY;

        private void Awake()
        {
            animator = GetComponent<Animator>();
            currentYaw = transform.eulerAngles.y;
            targetGroundY = transform.position.y;
        }

        private void Update()
        {
            if (IsControllable)
            {
                ReadInputs();
            }
            else
            {
                ThrottleInput = 0f;
                SteerInput = 0f;
            }

            UpdateSpeed(Time.deltaTime);
            UpdateSteering(Time.deltaTime);
            UpdatePosition(Time.deltaTime);
            UpdateTerrainAlignment(Time.deltaTime);
            UpdateAnimations();
            UpdateAudio();
        }

        private void ReadInputs()
        {
            // Keyboard / Controller input
            float v = 0f;
            float h = 0f;

#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) v += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) v -= 1f;
                if (kb.spaceKey.isPressed) v -= 1.5f; // Fast brake with spacebar

                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) h -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) h += 1f;
            }

            var gp = Gamepad.current;
            if (gp != null)
            {
                Vector2 stick = gp.leftStick.ReadValue();
                if (Mathf.Abs(stick.y) > 0.1f) v += stick.y;
                if (Mathf.Abs(stick.x) > 0.1f) h += stick.x;
                if (gp.rightTrigger.isPressed) v += gp.rightTrigger.ReadValue();
                if (gp.leftTrigger.isPressed) v -= gp.leftTrigger.ReadValue() * 1.5f;
            }
#else
            v = Input.GetAxis("Vertical");
            h = Input.GetAxis("Horizontal");
#endif

            // Allow mobile UI controls to blend with keyboard inputs
            if (autoThrottle)
            {
                v = Mathf.Max(v, 1.0f);
            }

            ThrottleInput = Mathf.Clamp(v, -1f, 1f);
            SteerInput = Mathf.Clamp(h, -1f, 1f);
        }

        private void UpdateSpeed(float dt)
        {
            float targetSpeed = 0f;

            if (ThrottleInput > 0.05f)
            {
                // Smooth acceleration toward full gallop
                targetSpeed = Mathf.Lerp(walkSpeed, maxGallopSpeed, ThrottleInput);
                CurrentSpeed = Mathf.MoveTowards(CurrentSpeed, targetSpeed, acceleration * dt);
            }
            else if (ThrottleInput < -0.05f)
            {
                // Active braking or backing up
                if (CurrentSpeed > 0.2f)
                {
                    CurrentSpeed = Mathf.MoveTowards(CurrentSpeed, 0f, brakeDeceleration * dt * Mathf.Abs(ThrottleInput));
                }
                else
                {
                    targetSpeed = -reverseSpeed * Mathf.Abs(ThrottleInput);
                    CurrentSpeed = Mathf.MoveTowards(CurrentSpeed, targetSpeed, acceleration * 0.5f * dt);
                }
            }
            else
            {
                // Natural deceleration / coasting
                CurrentSpeed = Mathf.MoveTowards(CurrentSpeed, 0f, coastDeceleration * dt);
            }
        }

        private void UpdateSteering(float dt)
        {
            if (Mathf.Abs(CurrentSpeed) > 0.05f)
            {
                // Turn rate adjusts slightly with speed (stable at high speed, nimble at trot)
                float speedFactor = Mathf.Clamp01(Mathf.Abs(CurrentSpeed) / walkSpeed);
                float turnSpeed = Mathf.Lerp(baseTurnRate * 1.15f, baseTurnRate * 0.85f, CurrentSpeed / maxGallopSpeed);

                float turnDelta = SteerInput * turnSpeed * dt * Mathf.Sign(CurrentSpeed);
                currentYaw += turnDelta;

                // Subtle bank lean into turns
                float targetBank = -SteerInput * maxBankAngle * Mathf.Clamp01(CurrentSpeed / maxGallopSpeed);
                currentBank = Mathf.Lerp(currentBank, targetBank, bankSmoothing * dt);
            }
            else
            {
                currentBank = Mathf.Lerp(currentBank, 0f, bankSmoothing * dt);
            }
        }

        private void UpdatePosition(float dt)
        {
            Vector3 forwardMove = Quaternion.Euler(0f, currentYaw, 0f) * Vector3.forward * (CurrentSpeed * dt);
            Vector3 newPos = transform.position + forwardMove;

            // Track boundaries enforcement (keep horse safely between the split-rail fences)
            if (enforceTrackBounds)
            {
                newPos = EnforceTrackLimits(newPos);
            }

            transform.position = newPos;
        }

        private Vector3 EnforceTrackLimits(Vector3 pos)
        {
            // Analytical track centerline
            float z = pos.z;
            float xTrack;
            float angleTrack;

            if (z < 0f)
            {
                xTrack = (z / 40.0f) * -12.0f;
                angleTrack = Mathf.Atan2(12.0f, 40.0f) * Mathf.Rad2Deg;
            }
            else
            {
                float tz = z / 180.0f;
                xTrack = Mathf.Pow(tz, 1.25f) * 78.0f;
                float dX = 1.25f * Mathf.Pow(tz, 0.25f) * (78.0f / 180.0f);
                angleTrack = Mathf.Atan2(dX, 1.0f) * Mathf.Rad2Deg;
            }

            Vector3 trackCenter = new Vector3(xTrack, pos.y, z);
            Vector3 trackFwd = Quaternion.Euler(0, angleTrack, 0) * Vector3.forward;
            Vector3 trackRight = Vector3.Cross(Vector3.up, trackFwd).normalized;

            // Lateral offset from track center line
            float lateralDist = Vector3.Dot(pos - trackCenter, trackRight);

            if (Mathf.Abs(lateralDist) > maxTrackLateralDistance)
            {
                // Clamp laterally to safe playable corridor
                float clampedLateral = Mathf.Clamp(lateralDist, -maxTrackLateralDistance, maxTrackLateralDistance);
                pos = trackCenter + trackRight * clampedLateral;

                // Nudge yaw slightly toward track center if heading into fence
                float headingDot = Vector3.Dot(transform.forward, trackRight) * Mathf.Sign(lateralDist);
                if (headingDot > 0f)
                {
                    currentYaw -= headingDot * 15f * Time.deltaTime;
                }
            }

            return pos;
        }

        private void UpdateTerrainAlignment(float dt)
        {
            // Vertical raycast from above horse down to ground, ignoring self
            Ray ray = new Ray(transform.position + Vector3.up * 5.0f, Vector3.down);
            RaycastHit[] hits = Physics.RaycastAll(ray, 15.0f, groundLayer, QueryTriggerInteraction.Ignore);

            float bestY = -9999f;
            Vector3 bestNormal = Vector3.up;
            bool foundGround = false;

            foreach (var h in hits)
            {
                // Ignore self and child colliders
                if (h.collider != null && h.collider.transform.root == transform.root) continue;

                if (h.point.y > bestY)
                {
                    bestY = h.point.y;
                    bestNormal = h.normal;
                    foundGround = true;
                }
            }

            if (foundGround)
            {
                targetGroundY = bestY + groundOffset;
                groundNormal = Vector3.Slerp(groundNormal, bestNormal, normalAlignSpeed * dt);
            }
            else
            {
                targetGroundY = 0.05f;
            }

            // Smooth height transition
            Vector3 currentPos = transform.position;
            currentPos.y = Mathf.Lerp(currentPos.y, targetGroundY, 14.0f * dt);
            transform.position = currentPos;

            // Rotation combining yaw heading, terrain pitch, and bank roll
            Quaternion yawRot = Quaternion.Euler(0f, currentYaw, 0f);
            Quaternion normalRot = Quaternion.FromToRotation(Vector3.up, groundNormal);
            Quaternion bankRot = Quaternion.Euler(0f, 0f, currentBank);

            transform.rotation = normalRot * yawRot * bankRot;
        }

        private void UpdateAnimations()
        {
            if (animator == null) return;

            // Normalize speed parameter: 0 = Idle, 0.5 = Walk/Trot, 1.0 = Full Gallop
            float normalizedSpeed = 0f;
            if (CurrentSpeed > 0.1f)
            {
                if (CurrentSpeed <= walkSpeed)
                {
                    normalizedSpeed = Mathf.Lerp(0.05f, 0.5f, CurrentSpeed / walkSpeed);
                }
                else
                {
                    normalizedSpeed = Mathf.Lerp(0.5f, 1.0f, (CurrentSpeed - walkSpeed) / (maxGallopSpeed - walkSpeed));
                }
            }

            animator.SetFloat("Speed", normalizedSpeed);
            animator.SetFloat("Horizontal", SteerInput);

            // Scale animation playback rate proportionally with horse motion
            if (CurrentSpeed > 0.5f)
            {
                float animRate = Mathf.Lerp(0.85f, 1.45f, CurrentSpeed / maxGallopSpeed);
                animator.speed = animRate;
            }
            else
            {
                animator.speed = 1.0f;
            }
        }

        private void UpdateAudio()
        {
            if (gallopAudio != null)
            {
                if (CurrentSpeed > 2.0f)
                {
                    if (!gallopAudio.isPlaying) gallopAudio.Play();
                    gallopAudio.pitch = Mathf.Lerp(0.8f, 1.35f, CurrentSpeed / maxGallopSpeed);
                    gallopAudio.volume = Mathf.Lerp(0.2f, 0.9f, CurrentSpeed / maxGallopSpeed);
                }
                else
                {
                    if (gallopAudio.isPlaying) gallopAudio.Stop();
                }
            }
        }

        public void PlayWhinny()
        {
            if (whinnyAudio != null) whinnyAudio.Play();
        }

        /// <summary>
        /// Instantly places the horse at a given track Z position facing forward
        /// </summary>
        public void PlaceAtTrackPosition(float z, float lateralOffset = 0f)
        {
            float xTrack;
            float angleTrack;

            if (z < 0f)
            {
                xTrack = (z / 40.0f) * -12.0f;
                angleTrack = Mathf.Atan2(12.0f, 40.0f) * Mathf.Rad2Deg;
            }
            else
            {
                float tz = z / 180.0f;
                xTrack = Mathf.Pow(tz, 1.25f) * 78.0f;
                float dX = 1.25f * Mathf.Pow(tz, 0.25f) * (78.0f / 180.0f);
                angleTrack = Mathf.Atan2(dX, 1.0f) * Mathf.Rad2Deg;
            }

            Vector3 trackCenter = new Vector3(xTrack, 0.5f, z);
            Vector3 trackFwd = Quaternion.Euler(0, angleTrack, 0) * Vector3.forward;
            Vector3 trackRight = Vector3.Cross(Vector3.up, trackFwd).normalized;

            Vector3 finalPos = trackCenter + trackRight * lateralOffset;
            Ray ray = new Ray(finalPos + Vector3.up * 50f, Vector3.down);
            RaycastHit[] hits = Physics.RaycastAll(ray, 100f, groundLayer, QueryTriggerInteraction.Ignore);
            float bestY = 0.05f;
            foreach (var h in hits)
            {
                if (h.collider != null && h.collider.transform.root == transform.root) continue;
                if (h.point.y > bestY) bestY = h.point.y;
            }
            finalPos.y = bestY + groundOffset;

            transform.position = finalPos;
            currentYaw = angleTrack;
            transform.rotation = Quaternion.Euler(0f, currentYaw, 0f);
            CurrentSpeed = 0f;
        }
    }
}
