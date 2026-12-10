using UnityEngine;

/// <summary>
/// Phase 20.5 — Landscape-Only Mobile Orientation Enforcer & Real Safe Area Fitter.
///
/// 1. Enforces Landscape Left / Landscape Right ONLY at launch (disables Portrait & PortraitUpsideDown)
///    matching Unity PlayerSettings for Android (sensorLandscape) and iOS (LandscapeLeft/Right).
/// 2. Dynamically conforms its RectTransform to Screen.safeArea whenever resolution, aspect ratio,
///    or Landscape Left <-> Landscape Right orientation changes (iPhone notch / Dynamic Island,
///    Android punch-hole, rounded corners, and bottom home indicator). Zero per-frame GC.
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public class MobileSafeAreaFitter : MonoBehaviour
{
    public enum SimulatedNotchSide
    {
        None = 0,
        LandscapeLeftNotch = 1,   // Notch on LEFT edge (standard LandscapeLeft hold)
        LandscapeRightNotch = 2   // Notch on RIGHT edge (rotated 180deg LandscapeRight hold)
    }

    [Header("Safe Area Configuration")]
    [Tooltip("Apply real Screen.safeArea insets on Android/iOS devices and Unity Device Simulator.")]
    public bool applyRealSafeArea = true;

    [Tooltip("Editor-only preview for testing iPhone Landscape Left / Right notch & home indicator in standard Game View.")]
    public SimulatedNotchSide editorSimulatedNotch = SimulatedNotchSide.None;

    [Header("Simulated Landscape iPhone Insets (Normalized, Editor Preview Only)")]
    [Range(0f, 0.10f)] public float simulatedNotchSideInset = 0.058f;   // ~147px on 2532px iPhone 14/15 notch
    [Range(0f, 0.06f)] public float simulatedOppositeCornerInset = 0.022f; // Rounded corner breathing margin
    [Range(0f, 0.08f)] public float simulatedBottomHomeInset = 0.042f;  // ~49px on 1170px bottom home bar

    [Header("Applied Runtime Telemetry (Read-Only)")]
    [SerializeField] private Rect lastAppliedSafeArea;
    [SerializeField] private Vector2Int lastScreenSize;
    [SerializeField] private ScreenOrientation lastOrientation;

    private RectTransform _rt;

    public Rect LastAppliedSafeArea => lastAppliedSafeArea;

    /// <summary>
    /// Enforces permanent Landscape Left / Landscape Right mobile orientation on app startup
    /// before the first scene renders, without creating conflicting orientation managers.
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void EnforceLandscapeOrientationAtStartup()
    {
        ApplyLandscapeOrientationLocks();
    }

    public static void ApplyLandscapeOrientationLocks()
    {
        Screen.autorotateToPortrait = false;
        Screen.autorotateToPortraitUpsideDown = false;
        Screen.autorotateToLandscapeLeft = true;
        Screen.autorotateToLandscapeRight = true;
        Screen.orientation = ScreenOrientation.AutoRotation;
    }

    void Awake()
    {
        if (Application.isPlaying)
            ApplyLandscapeOrientationLocks();
        _rt = GetComponent<RectTransform>();
        Refresh(force: true);
    }

    void OnEnable()
    {
        _rt = GetComponent<RectTransform>();
        Refresh(force: true);
    }

    void Update()
    {
        Refresh(force: false);
    }

    public void Refresh(bool force = false)
    {
        if (_rt == null) _rt = GetComponent<RectTransform>();
        if (_rt == null) return;

        int w = Mathf.Max(1, Screen.width);
        int h = Mathf.Max(1, Screen.height);
        ScreenOrientation ori = Screen.orientation;
        Rect safe = applyRealSafeArea ? Screen.safeArea : new Rect(0, 0, w, h);

        bool isFullScreenSafe = Mathf.Approximately(safe.x, 0f)
            && Mathf.Approximately(safe.y, 0f)
            && Mathf.Approximately(safe.width, w)
            && Mathf.Approximately(safe.height, h);

        if (editorSimulatedNotch != SimulatedNotchSide.None && isFullScreenSafe && w >= h)
        {
            float leftPx  = (editorSimulatedNotch == SimulatedNotchSide.LandscapeLeftNotch)
                ? w * simulatedNotchSideInset
                : w * simulatedOppositeCornerInset;
            float rightPx = (editorSimulatedNotch == SimulatedNotchSide.LandscapeRightNotch)
                ? w * simulatedNotchSideInset
                : w * simulatedOppositeCornerInset;
            float botPx   = h * simulatedBottomHomeInset;
            safe = new Rect(leftPx, botPx, Mathf.Max(200f, w - leftPx - rightPx), Mathf.Max(160f, h - botPx));
        }

        if (!force && safe == lastAppliedSafeArea && lastScreenSize.x == w && lastScreenSize.y == h && ori == lastOrientation)
            return;

        lastAppliedSafeArea = safe;
        lastScreenSize = new Vector2Int(w, h);
        lastOrientation = ori;

        Vector2 anchorMin = new Vector2(Mathf.Clamp01(safe.x / w), Mathf.Clamp01(safe.y / h));
        Vector2 anchorMax = new Vector2(Mathf.Clamp01((safe.x + safe.width) / w), Mathf.Clamp01((safe.y + safe.height) / h));

        _rt.anchorMin = anchorMin;
        _rt.anchorMax = anchorMax;
        _rt.offsetMin = Vector2.zero;
        _rt.offsetMax = Vector2.zero;
    }
}
