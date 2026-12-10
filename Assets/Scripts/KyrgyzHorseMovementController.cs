using System;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KyrgyzHorseRace
{
    public enum HorseMovementState
    {
        Idle = 0,
        Walk = 1,
        Gallop = 2
    }

    [DisallowMultipleComponent]
    public class KyrgyzHorseMovementController : MonoBehaviour
    {
        [Header("State")]
        public HorseMovementState currentState = HorseMovementState.Idle;
        public float currentSpeed = 0f;

        [Header("Speed Settings (m/s)")]
        public float walkSpeed = 2.4f;
        public float gallopSpeed = 14.0f;
        public float acceleration = 8.0f;
        public float gaitBlendSpeed = 7.0f;

        [Header("Track Bounds & Reset")]
        public float trackStartX = 0f;
        public float trackStartZ = 5.0f;
        public float trackFinishZ = 230.0f;
        public float minX = -3.0f;
        public float maxX = 3.0f;

        [Header("Animators")]
        public Animator horseAnimator;
        public Animator riderAnimator;

        private float targetSpeed = 0f;
        private float currentVert = 0f;
        private float currentStateParam = 0f;

        private void Awake()
        {
            if (horseAnimator == null)
            {
                horseAnimator = GetComponent<Animator>();
            }

            if (riderAnimator == null)
            {
                var rider = transform.Find("spine.005/spine.006/Kyrgyz_Rider");
                if (rider != null)
                {
                    riderAnimator = rider.GetComponent<Animator>();
                }
                else
                {
                    foreach (var anim in GetComponentsInChildren<Animator>())
                    {
                        if (anim != horseAnimator)
                        {
                            riderAnimator = anim;
                            break;
                        }
                    }
                }
            }
        }

        private void Start()
        {
            SetState(HorseMovementState.Idle);
        }

        private void Update()
        {
            HandleInput();
            UpdateMovement();
            UpdateAnimations();
        }

        private void HandleInput()
        {
            bool key1 = false;
            bool key2 = false;
            bool key3 = false;
            bool keyR = false;

            #if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) key1 = true;
                if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) key2 = true;
                if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) key3 = true;
                if (kb.rKey.wasPressedThisFrame) keyR = true;
            }
            #endif

            #if !ENABLE_INPUT_SYSTEM || ENABLE_LEGACY_INPUT_MANAGER
            try
            {
                if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) key1 = true;
                if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) key2 = true;
                if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3)) key3 = true;
                if (Input.GetKeyDown(KeyCode.R)) keyR = true;
            }
            catch (InvalidOperationException)
            {
                // Silently ignore legacy input error when new input system is active
            }
            #endif

            if (key1) SetState(HorseMovementState.Idle);
            else if (key2) SetState(HorseMovementState.Walk);
            else if (key3) SetState(HorseMovementState.Gallop);
            else if (keyR) ResetPosition();
        }

        public void SetState(HorseMovementState state)
        {
            currentState = state;
            switch (state)
            {
                case HorseMovementState.Idle:
                    targetSpeed = 0f;
                    break;
                case HorseMovementState.Walk:
                    targetSpeed = walkSpeed;
                    break;
                case HorseMovementState.Gallop:
                    targetSpeed = gallopSpeed;
                    break;
            }
        }

        public void ResetPosition()
        {
            Vector3 pos = transform.position;
            pos.x = trackStartX;
            pos.y = 0f;
            pos.z = trackStartZ;
            transform.position = pos;
            transform.rotation = Quaternion.Euler(0f, 0f, 0f);
            currentSpeed = 0f;
            SetState(HorseMovementState.Idle);
        }

        private void UpdateMovement()
        {
            currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, acceleration * Time.deltaTime);

            if (currentSpeed > 0.001f)
            {
                transform.position += transform.forward * currentSpeed * Time.deltaTime;

                Vector3 p = transform.position;
                p.x = Mathf.Clamp(p.x, minX, maxX);

                if (p.z > trackFinishZ)
                {
                    p.z = trackStartZ;
                }
                transform.position = p;
            }
        }

        private void UpdateAnimations()
        {
            if (horseAnimator != null)
            {
                // Horse.controller BlendTree mapping:
                // Root BlendTree blends by "Vert":
                //   Vert = 0.0 -> Horse_001_idle
                //   Vert = 1.0 -> Nested BlendTree:
                //     Nested BlendTree blends by "State":
                //       State = 0.0 -> Horse_001_walk (100% natural 4-beat walk gait)
                //       State = 1.0 -> Horse_001_run  (100% full racing gallop)
                float targetVert = 0f;
                float targetState = 0f;

                if (currentState == HorseMovementState.Idle)
                {
                    targetVert = 0f;
                    targetState = 0f;
                }
                else if (currentState == HorseMovementState.Walk)
                {
                    targetVert = 1f;
                    targetState = 0f; // Selects Horse_001_walk
                }
                else if (currentState == HorseMovementState.Gallop)
                {
                    targetVert = 1f;
                    targetState = 1f; // Selects Horse_001_run
                }

                currentVert = Mathf.MoveTowards(currentVert, targetVert, gaitBlendSpeed * Time.deltaTime);
                currentStateParam = Mathf.MoveTowards(currentStateParam, targetState, gaitBlendSpeed * Time.deltaTime);

                horseAnimator.SetFloat("Vert", currentVert);
                horseAnimator.SetFloat("State", currentStateParam);
            }

            if (riderAnimator != null)
            {
                bool isGalloping = (currentState == HorseMovementState.Gallop);
                riderAnimator.SetBool("IsGalloping", isGalloping);
            }
        }
    }
}
