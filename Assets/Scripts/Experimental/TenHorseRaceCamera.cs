using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Phase 20.5 — Dedicated Landscape Mobile & Widescreen Race Follow Camera for Kyrgyz At Chabysh.
///
/// Refined specifically for Landscape Mobile gameplay (16:9 1920x1080 and 19.5:9 2532x1170):
///   - Immersive widescreen FOV (58deg on 16:9, smoothly adapting to 55.5deg on 21:9 ultrawide)
///   - Clear Start Lineup framing beneath the Start Gate beam showing all 10 horses, both Taigans,
///     Boz Uy camps, flags, and the sweeping 2 km Tian Shan valley ahead
///   - Dynamic player-aware Chase tracking during Active Racing so the player's horse stays
///     prominently identifiable alongside neighboring competitors without clipping at screen edges
///   - Heroic widescreen Finish Winner Celebration orbiting cleanly inside track boundaries
///   - Smooth transitions across Ready -> Countdown -> Racing -> Finish -> New Race + Manual V/CAM views
/// </summary>
[RequireComponent(typeof(Camera))]
public class TenHorseRaceCamera : MonoBehaviour
{
    public enum RaceCamMode
    {
        RaceFollowChase    = 0, // Primary immersive widescreen behind-pack chase view
        RaceFollowDiagonal = 1, // Elevated front-left 3/4 tracking view showing relative lead gaps
        RaceFollowSide     = 2, // Side tracking view showing staggered pack & gallop biomechanics
    }

    [Header("References")]
    public TenHorseRaceManager raceManager;
    public RaceFlowController flowController;
    public RaceCinematicDirector cinematicDirector;
    public TenHorseCompetitionHUD competitionHud;
    public RaceGameModeController gameModeController;

    [Header("Camera Settings")]
    public RaceCamMode currentMode = RaceCamMode.RaceFollowChase;
    public float positionSmoothTime = 0.16f;
    public float rotationSmoothSpeed = 7.5f;

    [Header("Phase 12 — Subtle Cinematic Framing (Safe, Non-Intrusive)")]
    [Tooltip("Enables establishing Ready view, smooth Countdown glide-in, and heroic Finish Winner celebration in Chase mode.")]
    public bool enableCinematicFraming = true;

    [Header("Phase 20.5 — Landscape Mobile Composition (Official Target)")]
    [Tooltip("Vertical FOV for standard 16:9 landscape (1920x1080).")]
    [Range(48f, 66f)] public float landscape16x9Fov = 58f;
    [Tooltip("Slightly refined vertical FOV for extra-wide phones (2532x1170 / 19.5:9) to prevent edge stretch while maximizing immersion.")]
    [Range(48f, 64f)] public float landscapeUltrawideFov = 55.5f;

    [Tooltip("Start Lineup offset: clear beneath Start Gate roof, frames all 10 horses + Taigans + valley ahead.")]
    public Vector3 landscapeReadyOffset = new Vector3(0.0f, 3.55f, -10.4f);
    public Vector3 landscapeReadyLookOffset = new Vector3(0.0f, 0.90f, 9.5f);

    [Tooltip("Active Racing Chase offset: heroic horse size, balanced pack, sweeping 2 km track & mountains ahead.")]
    public Vector3 landscapeChaseOffset = new Vector3(0.0f, 4.35f, -11.5f);
    public Vector3 landscapeChaseLookOffset = new Vector3(0.0f, 1.15f, 10.5f);

    [Tooltip("Gentle horizontal weight toward the player's horse during Racing (keeps player prominent & full pack balanced).")]
    [Range(0f, 0.55f)] public float landscapePlayerHorizontalWeight = 0.24f;
    [Tooltip("Forward weight toward the player's horse during Racing so player never drops off-screen on boosts or slowdowns.")]
    [Range(0f, 0.70f)] public float landscapePlayerForwardWeight = 0.36f;

    [Header("Competitive Pack-Spread Adaptation")]
    public float spreadPullbackFactor = 0.42f;
    public float maxSpreadPullback = 10.5f;
    public float maxSpreadElevation = 3.6f;

    public bool UserOverrodeCamera { get; private set; }
    public string ActiveCinematicCameraPhase { get; private set; } = "Standard";
    public int TrackedPlayerHorseNumber { get; private set; } = 1;
    public float CurrentEffectiveFov { get; private set; } = 58f;
    public float CurrentAspectRatio { get; private set; } = 1.778f;

    private static readonly Vector3 DiagOffset     = new Vector3(-9.4f, 3.60f, 11.2f);
    private static readonly Vector3 DiagLookOffset = new Vector3(-0.4f, 1.25f,  0.2f);

    private static readonly Vector3 SideOffset     = new Vector3(-12.0f, 2.75f,  1.2f);
    private static readonly Vector3 SideLookOffset = new Vector3(-0.4f,  1.25f,  0.6f);

    private Camera _cam;
    private Vector3 _vel;

    void Awake()
    {
        _cam = GetComponent<Camera>();
        if (raceManager == null) raceManager = FindAnyObjectByType<TenHorseRaceManager>();
        if (flowController == null) flowController = FindAnyObjectByType<RaceFlowController>();
        if (cinematicDirector == null) cinematicDirector = FindAnyObjectByType<RaceCinematicDirector>();
        if (competitionHud == null) competitionHud = FindAnyObjectByType<TenHorseCompetitionHUD>();
        if (gameModeController == null) gameModeController = FindAnyObjectByType<RaceGameModeController>();
    }

    void Start()
    {
        SnapToGroup();
    }

    void LateUpdate()
    {
        HandleInput();
        if (raceManager == null) return;
        UpdateCamera(instant: false);
    }

    private void HandleInput()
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
            CycleMode();
    }

    public void CycleMode()
    {
        UserOverrodeCamera = true;
        currentMode = (RaceCamMode)(((int)currentMode + 1) % 3);
        SnapToGroup();
    }

    public void SetMode(RaceCamMode mode, bool snap = true)
    {
        currentMode = mode;
        if (snap) SnapToGroup();
    }

    public void ClearUserOverride()
    {
        UserOverrodeCamera = false;
    }

    public void SnapToGroup()
    {
        if (_cam == null) _cam = GetComponent<Camera>();
        if (raceManager == null) raceManager = FindAnyObjectByType<TenHorseRaceManager>();
        if (flowController == null) flowController = FindAnyObjectByType<RaceFlowController>();
        if (cinematicDirector == null) cinematicDirector = FindAnyObjectByType<RaceCinematicDirector>();
        if (competitionHud == null) competitionHud = FindAnyObjectByType<TenHorseCompetitionHUD>();
        if (gameModeController == null) gameModeController = FindAnyObjectByType<RaceGameModeController>();
        if (raceManager == null) return;
        _vel = Vector3.zero;
        UpdateCamera(instant: true);
    }

    private RaceHorseLaneMover ResolveTrackedPlayerMover()
    {
        int targetHorse = competitionHud != null ? competitionHud.GetSelectedHorseNumber() : 1;
        TrackedPlayerHorseNumber = Mathf.Clamp(targetHorse, 1, 10);
        if (raceManager == null || raceManager.horseMovers == null) return null;

        for (int i = 0; i < raceManager.horseMovers.Count; i++)
        {
            var m = raceManager.horseMovers[i];
            if (m != null && m.HorseNumber == TrackedPlayerHorseNumber)
                return m;
        }
        return raceManager.horseMovers.Count > 0 ? raceManager.horseMovers[0] : null;
    }

    private void UpdateCamera(bool instant)
    {
        if (_cam == null) _cam = GetComponent<Camera>();
        raceManager.GetPackBounds(out Vector3 groupCenter, out float zSpread, out float leadZ, out float trailZ);

        // Smooth widescreen FOV tuning across 16:9 (1.78) -> ultrawide phones (2.16+)
        float aspect = (_cam != null && _cam.aspect > 0.1f)
            ? _cam.aspect
            : ((float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height));
        CurrentAspectRatio = aspect;

        float ultraBlend = Mathf.Clamp01(Mathf.InverseLerp(1.78f, 2.18f, aspect));
        float targetFov = Mathf.Lerp(landscape16x9Fov, landscapeUltrawideFov, ultraBlend);
        if (_cam != null)
        {
            _cam.fieldOfView = instant
                ? targetFov
                : Mathf.Lerp(_cam.fieldOfView, targetFov, Time.deltaTime * 6.0f);
            CurrentEffectiveFov = _cam.fieldOfView;
        }

        RaceHorseLaneMover playerMover = ResolveTrackedPlayerMover();
        Vector3 playerPos = playerMover != null ? playerMover.transform.position : groupCenter;

        float extraPull = Mathf.Min(maxSpreadPullback, zSpread * spreadPullbackFactor);
        float extraElev = Mathf.Min(maxSpreadElevation, zSpread * 0.15f);

        Vector3 desiredPos;
        Vector3 lookTarget;
        float smoothTime = positionSmoothTime;
        float rotSpeed = rotationSmoothSpeed;

        RaceFlowState flowState = flowController != null ? flowController.CurrentState : RaceFlowState.Ready;
        bool useCinematic = enableCinematicFraming && !UserOverrodeCamera && currentMode == RaceCamMode.RaceFollowChase;

        if (useCinematic && flowState == RaceFlowState.Finished)
        {
            ActiveCinematicCameraPhase = "FinishWinnerCelebration";
            // Widescreen Hero Presentation Camera orbiting smoothly on the open +Z front side
            // of the winning horse & rider in front of the "Мара" Finish Gate, Boz Uy yurts & cheering crowd!
            bool hasWinT = (cinematicDirector != null && cinematicDirector.WinnerTransform != null);
            Vector3 winPos = hasWinT ? cinematicDirector.WinnerTransform.position : new Vector3(groupCenter.x, groupCenter.y, leadZ);
            float rankingsBlend = cinematicDirector != null ? cinematicDirector.FinalRankingsAlpha : 0f;

            Vector3 anchor = Vector3.Lerp(winPos, groupCenter, Mathf.Lerp(0.14f, 0.34f, rankingsBlend));
            float orbitDeg = cinematicDirector != null ? cinematicDirector.WinnerCameraOrbitAngleDeg : 12f;
            float orbitRad = orbitDeg * Mathf.Deg2Rad;
            float heroRadius = Mathf.Lerp(9.8f, 12.6f, rankingsBlend);
            float heroHeight = Mathf.Lerp(3.15f, 3.95f, rankingsBlend);

            Vector3 dynamicOffset = new Vector3(
                Mathf.Sin(orbitRad) * heroRadius * 0.65f,
                heroHeight,
                Mathf.Cos(orbitRad) * heroRadius);

            desiredPos = anchor + dynamicOffset;
            float finishCenterX = raceManager.SampleTrackCenterX(anchor.z);
            desiredPos.x = Mathf.Clamp(desiredPos.x, finishCenterX - 2.6f, finishCenterX + 2.6f);

            // Slightly lower look target so the champion sits cleanly above the slim bottom celebration ribbon
            lookTarget = anchor + new Vector3(0f, Mathf.Lerp(1.38f, 1.15f, rankingsBlend), -0.45f);
            smoothTime = positionSmoothTime * 2.2f;
            rotSpeed = rotationSmoothSpeed * 0.70f;
        }
        else
        {
            switch (currentMode)
            {
                case RaceCamMode.RaceFollowDiagonal:
                    ActiveCinematicCameraPhase = "ManualDiagonal";
                    float diagAnchorZ = Mathf.Lerp(groupCenter.z, leadZ, 0.35f);
                    Vector3 diagCenter = new Vector3(groupCenter.x, groupCenter.y, diagAnchorZ);
                    desiredPos = diagCenter + DiagOffset + new Vector3(-extraPull * 0.42f, extraElev * 0.70f, extraPull * 0.55f);
                    lookTarget = new Vector3(groupCenter.x, groupCenter.y, Mathf.Lerp(trailZ, leadZ, 0.55f)) + DiagLookOffset;
                    break;

                case RaceCamMode.RaceFollowSide:
                    ActiveCinematicCameraPhase = "ManualSide";
                    desiredPos = groupCenter + SideOffset + new Vector3(-extraPull * 0.70f, extraElev * 0.50f, 0f);
                    lookTarget = groupCenter + SideLookOffset;
                    break;

                default:
                    // Landscape Mobile Chase Composition:
                    // - Balances the 10-horse pack across the full horizontal width
                    // - Gently tracks the player's horse forward & horizontally so it stays unmistakably readable
                    // - Keeps sweeping 2 km dirt track & Tian Shan peaks framed ahead
                    bool isTeamBoardFraming = gameModeController != null
                                              && gameModeController.ShowQuestionsOnMainDisplay
                                              && gameModeController.ActiveMode == RaceGameMode.InteractiveBoardTeamRace;
                    float packZ = Mathf.Lerp(groupCenter.z, trailZ, 0.35f);
                    float anchorZ = (flowState == RaceFlowState.Ready || isTeamBoardFraming)
                        ? groupCenter.z
                        : Mathf.Lerp(packZ, playerPos.z, landscapePlayerForwardWeight);

                    float trackX = raceManager.SampleTrackCenterX(anchorZ);
                    float clampedPlayerX = Mathf.Clamp(playerPos.x, trackX - 3.6f, trackX + 3.6f);
                    float horizWeight = (flowState == RaceFlowState.Ready || isTeamBoardFraming) ? 0.0f : landscapePlayerHorizontalWeight;
                    float anchorX = Mathf.Lerp(trackX, clampedPlayerX, horizWeight);

                    Vector3 activeOff = landscapeChaseOffset;
                    Vector3 activeLookOff = landscapeChaseLookOffset;
                    float appliedPull = extraPull * 0.58f;
                    float appliedElev = extraElev * 0.85f;

                    if (useCinematic)
                    {
                        if (flowState == RaceFlowState.Ready)
                        {
                            ActiveCinematicCameraPhase = "ReadyEstablish";
                            activeOff = landscapeReadyOffset;
                            activeLookOff = landscapeReadyLookOffset;
                            appliedPull = 0f;
                            appliedElev = 0f;
                        }
                        else if (flowState == RaceFlowState.Countdown)
                        {
                            ActiveCinematicCameraPhase = "CountdownAnticipation";
                            float ant = cinematicDirector != null ? cinematicDirector.CountdownAnticipation01 : 0.4f;
                            activeOff = Vector3.Lerp(landscapeReadyOffset, landscapeChaseOffset, ant);
                            activeLookOff = Vector3.Lerp(landscapeReadyLookOffset, landscapeChaseLookOffset, ant);
                            appliedPull = 0f;
                            appliedElev = 0f;
                            smoothTime = positionSmoothTime * 1.45f;
                        }
                        else
                        {
                            ActiveCinematicCameraPhase = "RacingDynamic";
                            if (cinematicDirector != null && cinematicDirector.IsFinalStretch)
                                activeOff.y += 0.35f;
                        }
                    }
                    else
                    {
                        ActiveCinematicCameraPhase = "StandardChase";
                    }

                    desiredPos = new Vector3(anchorX, groupCenter.y, anchorZ) + activeOff + new Vector3(0f, appliedElev, -appliedPull);
                    float lookAheadZ = Mathf.Max(anchorZ + activeLookOff.z, Mathf.Lerp(groupCenter.z, leadZ, 0.45f) + 6.0f);
                    float lookAheadX = Mathf.Lerp(anchorX, raceManager.SampleTrackCenterX(lookAheadZ + 14f), 0.55f);
                    float lookYOffset = activeLookOff.y;
                    if (isTeamBoardFraming && (flowState == RaceFlowState.Ready || flowState == RaceFlowState.Racing))
                    {
                        // Gently lift horses into the upper open 56% viewport above the bottom interactive touch panels
                        desiredPos.y += flowState == RaceFlowState.Racing ? 0.30f : 0.45f;
                        lookYOffset -= flowState == RaceFlowState.Racing ? 3.25f : 2.10f;
                    }
                    lookTarget = new Vector3(lookAheadX, groupCenter.y + lookYOffset, lookAheadZ);
                    break;
            }
        }

        if (instant)
        {
            transform.position = desiredPos;
            transform.rotation = Quaternion.LookRotation(lookTarget - desiredPos, Vector3.up);
        }
        else
        {
            transform.position = Vector3.SmoothDamp(transform.position, desiredPos, ref _vel, smoothTime);
            Quaternion desiredRot = Quaternion.LookRotation(lookTarget - transform.position, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, desiredRot, rotSpeed * Time.deltaTime);
        }
    }
}
