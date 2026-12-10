using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Dedicated test camera for inspecting the 10-horse starting lineup prototype.
/// Does NOT replace or modify the original KyrgyzRacingCamera system.
/// Press V (or click HUD buttons) in Play Mode to switch between Lineup views.
/// </summary>
[RequireComponent(typeof(Camera))]
public class LineupPreviewCamera : MonoBehaviour
{
    public enum LineupViewPreset
    {
        PlayerLineupChase = 0, // Wide behind-lineup view showing all 10 horses & track ahead
        FrontLineup       = 1, // Straight front view showing all 10 horses, riders, reins & Start Gate
        DiagonalLineup    = 2, // Slight elevated 3/4 diagonal view showing spacing & grounding
        OriginalChaseRef  = 3, // Original single-horse Chase distance (for direct comparison)
    }

    [Header("Lineup Center Reference")]
    public float trackCenterX = 1.40f;
    public float startLineZ = 5.0f;
    public LineupViewPreset currentPreset = LineupViewPreset.PlayerLineupChase;

    [Header("HUD")]
    public bool showHud = true;

    void Start()
    {
        ApplyPreset(currentPreset);
    }

    void Update()
    {
        bool pressedV = false;
#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        if (kb != null && kb.vKey.wasPressedThisFrame) pressedV = true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.V)) pressedV = true;
#endif
        if (pressedV)
        {
            int next = ((int)currentPreset + 1) % 4;
            ApplyPreset((LineupViewPreset)next);
        }
    }

    public void ApplyPreset(LineupViewPreset preset)
    {
        currentPreset = preset;
        Vector3 center = new Vector3(trackCenterX, 1.30f, startLineZ);

        switch (preset)
        {
            case LineupViewPreset.PlayerLineupChase:
                // Positioned behind the 10-horse lineup cleanly underneath the Start Gate crossbar
                // so all 10 lanes, both fences, flags, and mountains are unobstructed!
                transform.position = new Vector3(trackCenterX, 3.05f, startLineZ - 9.0f);
                transform.LookAt(new Vector3(trackCenterX, 1.55f, startLineZ + 3.5f));
                break;

            case LineupViewPreset.FrontLineup:
                // Straight front view facing all 10 horses & riders at the Start Gate
                transform.position = new Vector3(trackCenterX, 2.55f, startLineZ + 12.2f);
                transform.LookAt(new Vector3(trackCenterX, 1.35f, startLineZ));
                break;

            case LineupViewPreset.DiagonalLineup:
                // Slight front-left diagonal view showing even spacing, orientation, and ground contact
                transform.position = new Vector3(trackCenterX - 8.2f, 3.15f, startLineZ + 10.6f);
                transform.LookAt(center);
                break;

            case LineupViewPreset.OriginalChaseRef:
                // Matches original KyrgyzRacingCamera chaseOffset (0, 2.0, -4.5) for side-by-side comparison
                transform.position = new Vector3(trackCenterX, 2.0f, startLineZ - 4.5f);
                transform.LookAt(new Vector3(trackCenterX, 1.3f, startLineZ + 2.5f));
                break;
        }
    }

    void OnGUI()
    {
        if (!showHud) return;
        GUIStyle box = new GUIStyle(GUI.skin.box)
        {
            alignment = TextAnchor.UpperLeft,
            fontSize = 13,
            richText = true,
            padding = new RectOffset(10, 10, 8, 8)
        };

        string txt =
            $"<b>10-Horse Starting Lineup Prototype</b>\n" +
            $"View: <b><color=#FFD54F>{currentPreset}</color></b>\n" +
            $"Press <b>V</b> to cycle views:\n" +
            $"  • PlayerLineupChase (All 10)\n" +
            $"  • FrontLineup\n" +
            $"  • DiagonalLineup\n" +
            $"  • OriginalChaseRef (Comparison)";

        GUI.Box(new Rect(14, 14, 275, 138), txt, box);
    }
}
