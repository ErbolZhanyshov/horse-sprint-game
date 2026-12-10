using UnityEngine;

/// <summary>
/// Simple isolated inspection camera for NewHorseRider_Test.unity.
/// Smoothly follows the horse when it moves forward, and lets the user press C
/// to cycle between 3/4 Front-Side, Pure Side Profile, Rear Chase, and Rider Close-Up.
/// </summary>
public class ExperimentalFollowCamera : MonoBehaviour
{
    public Transform target;
    public int viewIndex = 0;

    private static readonly Vector3[] Offsets =
    {
        new Vector3(-3.6f, 1.75f,  3.2f), // 0: 3/4 Front-Side (default)
        new Vector3(-4.5f, 1.25f,  0.0f), // 1: Pure Side Profile (best for leg & hoof inspection)
        new Vector3( 0.0f, 2.15f, -4.4f), // 2: Rear Chase
        new Vector3(-2.1f, 1.75f,  0.9f), // 3: Rider & Saddle Close-Up
    };

    private static readonly Vector3[] LookOffsets =
    {
        new Vector3(0f, 1.20f, 0.05f),
        new Vector3(0f, 1.15f, 0.00f),
        new Vector3(0f, 1.35f, 0.80f),
        new Vector3(0f, 1.45f, 0.00f),
    };

    void LateUpdate()
    {
        if (target == null) return;

        bool cyclePressed = false;
#if ENABLE_INPUT_SYSTEM
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null && kb.cKey.wasPressedThisFrame) cyclePressed = true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.C)) cyclePressed = true;
#endif
        if (cyclePressed)
            viewIndex = (viewIndex + 1) % Offsets.Length;

        Vector3 desiredPos = target.TransformPoint(Offsets[viewIndex]);
        Vector3 lookTarget = target.TransformPoint(LookOffsets[viewIndex]);

        transform.position = Vector3.Lerp(transform.position, desiredPos, 1f - Mathf.Exp(-10f * Time.deltaTime));
        transform.LookAt(lookTarget);
    }

    public void SnapNow()
    {
        if (target == null) return;
        transform.position = target.TransformPoint(Offsets[viewIndex]);
        transform.LookAt(target.TransformPoint(LookOffsets[viewIndex]));
    }
}
