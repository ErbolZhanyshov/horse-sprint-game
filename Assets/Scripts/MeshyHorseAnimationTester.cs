using System;
using UnityEngine;

namespace KyrgyzHorseRace
{
    public enum HorseAnimState
    {
        Idle = 0,
        Walk = 1,
        Run = 2
    }

    [RequireComponent(typeof(Animator))]
    public class MeshyHorseAnimationTester : MonoBehaviour
    {
        [Header("Animation Control")]
        [SerializeField] private HorseAnimState currentState = HorseAnimState.Idle;
        [SerializeField, Range(0f, 2f)] private float playbackSpeed = 1f;

        [Header("Ground Alignment")]
        [SerializeField] private float groundY = 0f;

        [Header("Live Metrics")]
        [SerializeField] private float leftFrontHoofY;
        [SerializeField] private float rightFrontHoofY;
        [SerializeField] private float leftRearHoofY;
        [SerializeField] private float rightRearHoofY;
        [SerializeField] private Vector3 rootPosition;

        private Animator animator;
        private Transform leftFrontHoof;
        private Transform rightFrontHoof;
        private Transform leftRearHoof;
        private Transform rightRearHoof;

        public HorseAnimState CurrentState
        {
            get => currentState;
            set
            {
                currentState = value;
                ApplyState();
            }
        }

        private void Awake()
        {
            animator = GetComponent<Animator>();
            FindHoofTransforms();
        }

        private void Start()
        {
            ApplyState();
        }

        private void Update()
        {
            if (animator != null)
            {
                animator.speed = playbackSpeed;

                // Keyboard shortcuts for testing in Play Mode
                #if ENABLE_INPUT_SYSTEM
                if (UnityEngine.InputSystem.Keyboard.current != null)
                {
                    var kb = UnityEngine.InputSystem.Keyboard.current;
                    if (kb.digit1Key.wasPressedThisFrame) CurrentState = HorseAnimState.Idle;
                    if (kb.digit2Key.wasPressedThisFrame) CurrentState = HorseAnimState.Walk;
                    if (kb.digit3Key.wasPressedThisFrame) CurrentState = HorseAnimState.Run;
                }
                #endif
                #if ENABLE_LEGACY_INPUT_MANAGER
                try
                {
                    if (Input.GetKeyDown(KeyCode.Alpha1)) CurrentState = HorseAnimState.Idle;
                    if (Input.GetKeyDown(KeyCode.Alpha2)) CurrentState = HorseAnimState.Walk;
                    if (Input.GetKeyDown(KeyCode.Alpha3)) CurrentState = HorseAnimState.Run;
                }
                catch (System.Exception) {}
                #endif
            }

            UpdateHoofMetrics();
        }

        public void ApplyState()
        {
            if (animator == null) animator = GetComponent<Animator>();
            if (animator == null) return;

            animator.SetInteger("AnimationState", (int)currentState);
            switch (currentState)
            {
                case HorseAnimState.Idle:
                    animator.SetFloat("Speed", 0f);
                    break;
                case HorseAnimState.Walk:
                    animator.SetFloat("Speed", 0.5f);
                    break;
                case HorseAnimState.Run:
                    animator.SetFloat("Speed", 1.0f);
                    break;
            }
        }

        public void FindHoofTransforms()
        {
            leftFrontHoof = FindChildRecursive(transform, "LeftFinger1");
            rightFrontHoof = FindChildRecursive(transform, "RightFinger1");
            leftRearHoof = FindChildRecursive(transform, "LeftToeBaseEnd") ?? FindChildRecursive(transform, "LeftToeBase");
            rightRearHoof = FindChildRecursive(transform, "RightToeBaseEnd") ?? FindChildRecursive(transform, "RightToeBase");
        }

        public void UpdateHoofMetrics()
        {
            rootPosition = transform.position;
            if (leftFrontHoof != null) leftFrontHoofY = leftFrontHoof.position.y - groundY;
            if (rightFrontHoof != null) rightFrontHoofY = rightFrontHoof.position.y - groundY;
            if (leftRearHoof != null) leftRearHoofY = leftRearHoof.position.y - groundY;
            if (rightRearHoof != null) rightRearHoofY = rightRearHoof.position.y - groundY;
        }

        public (float lf, float rf, float lr, float rr) GetHoofHeights()
        {
            UpdateHoofMetrics();
            return (leftFrontHoofY, rightFrontHoofY, leftRearHoofY, rightRearHoofY);
        }

        private static Transform FindChildRecursive(Transform parent, string name)
        {
            if (parent.name == name) return parent;
            foreach (Transform c in parent)
            {
                var f = FindChildRecursive(c, name);
                if (f != null) return f;
            }
            return null;
        }

        private void OnValidate()
        {
            if (Application.isPlaying)
            {
                ApplyState();
            }
        }
    }
}
