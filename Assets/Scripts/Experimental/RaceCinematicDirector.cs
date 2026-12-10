using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Phase 12 — Lightweight, zero-GC Cinematic Race Director for the 10-horse Kyrgyz At Chabysh race.
///
/// Connects existing verified systems (RaceFlowController, TenHorseRaceManager, RaceParticipantManager,
/// TenHorseRaceCamera, TenHorseCompetitionHUD, KyrgyzCrowdManager, HorseDustEffectController)
/// strictly via read-only telemetry and existing race events without altering any gameplay mechanics,
/// speeds, boosts/penalties, finish detection, rankings, horse assets, or elderly crowd rules.
///
/// Audio Note:
///   Exposes clean optional AudioClip slots + C# audio cue events so real Start/Countdown/Finish/Crowd
///   audio assets can be assigned without code changes. Never fabricates audio or claims playback
///   when AudioClips are unassigned.
/// </summary>
[DisallowMultipleComponent]
public class RaceCinematicDirector : MonoBehaviour
{
    [Header("Existing Scene Systems (Auto-Discovered)")]
    public RaceFlowController flowController;
    public TenHorseRaceManager raceManager;
    public RaceParticipantManager participantManager;
    public TenHorseRaceCamera raceCamera;
    public TenHorseCompetitionHUD competitionHud;
    public KyrgyzCrowdManager crowdManager;
    public HorseColorIdentityConfig colorConfig;

    [Header("Cinematic Timing (Mobile-Friendly, Non-Blocking)")]
    [Tooltip("Duration (seconds) of the GO! launch pulse accent.")]
    public float launchPulseDuration = 0.95f;
    [Tooltip("Duration (seconds) of the post-finish Winner Spotlight before Final Rankings smoothly fades in.")]
    public float winnerSpotlightDuration = 3.40f;
    [Tooltip("Duration (seconds) of the Final Rankings smooth fade-in transition.")]
    public float finalRankingsFadeDuration = 0.60f;
    [Tooltip("Normalized distance (0..1) where final-stretch crowd & atmosphere excitement ramps up.")]
    [Range(0.5f, 0.95f)]
    public float finalStretchThreshold01 = 0.75f;

    [Header("Final Polish — Dynamic Winner Celebration")]
    [Tooltip("Enables dignified procedural victory salute on the winning rider & proud head-nod on the winning horse.")]
    public bool enableWinnerVictoryPose = true;
    [Tooltip("Slow dignified hero camera orbit sweep (degrees) during Winner Celebration.")]
    public float winnerCameraOrbitArcDeg = 38.0f;

    [Header("Optional Cinematic Audio Cue Slots (Assign Real AudioClips When Available)")]
    [Tooltip("Optional AudioSource used only when real AudioClips are assigned below.")]
    public AudioSource cueAudioSource;
    [Tooltip("Optional subtle countdown tick (3, 2, 1). Leave null until real asset is imported.")]
    public AudioClip countdownTickClip;
    [Tooltip("Optional Kyrgyz start signal (horn / drum / bell) on GO!.")]
    public AudioClip raceStartSignalClip;
    [Tooltip("Optional celebratory finish chime / horn when 1st place crosses.")]
    public AudioClip finishWinnerCueClip;
    [Tooltip("Optional ambient crowd cheer clip.")]
    public AudioClip crowdCheerClip;

    // ── Audio & Presentation Cue Events (for KyrgyzRaceAudioManager & UI listeners) ──
    public event Action<string> OnCountdownTickCue;
    public event Action OnRaceStartCue;
    public event Action<HorseFinishRecord, string> OnWinnerCrossedCue;
    public event Action<int, string> OnWinnerCelebrationStarted;
    public event Action<float> OnCrowdCheerIntensityChanged;

    [Header("Runtime Cinematic Telemetry (Read-Only)")]
    [SerializeField] private float raceIntensity01;
    [SerializeField] private float countdownAnticipation01;
    [SerializeField] private float launchPulse01;
    [SerializeField] private bool hasWinner;
    [SerializeField] private int winnerHorseNumber;
    [SerializeField] private string winnerParticipantName = "";
    [SerializeField] private string winnerLaneLabel = "";
    [SerializeField] private string winnerRiderColorHex = "#FFD54F";
    [SerializeField] private float winnerFinishTime;
    [SerializeField] private float finishMomentElapsed;
    [SerializeField] private bool showingWinnerSpotlight;
    [SerializeField] private float finalRankingsAlpha;
    [SerializeField] private bool isFinalStretch;
    [SerializeField] private int countdownCuesFired;
    [SerializeField] private int startCuesFired;
    [SerializeField] private int finishCuesFired;
    [SerializeField] private int launchDustHorsesTriggered;

    private readonly List<HorseDustEffectController> _dustControllers = new List<HorseDustEffectController>(12);
    private Transform _winnerTransform;
    private Transform _winnerRiderRightArm;
    private Transform _winnerRiderRightForeArm;
    private Transform _winnerRiderHead;
    private Transform _winnerHorseNeck;
    private Quaternion _winnerBaseRightArmRot;
    private Quaternion _winnerBaseRightForeArmRot;
    private Quaternion _winnerBaseRiderHeadRot;
    private Quaternion _winnerBaseHorseNeckRot;
    private bool _winnerPoseBonesCached;
    private float _winnerCelebrationBlend01;
    private float _winnerOrbitAngleDeg;
    private float _winnerAccuracyPct;
    private int _winnerCorrectCount;
    private int _winnerIncorrectCount;
    private float _launchElapsed = -1f;
    private bool _finishTransitionActive;
    private bool _skipSpotlightRequested;
    private float _lastBroadcastIntensity = -1f;
    private string _lastCountdownCueToken = "";

    // ── Public Read-Only Properties ──────────────────────────────────────
    public float RaceIntensity01 => raceIntensity01;
    public float CountdownAnticipation01 => countdownAnticipation01;
    public float LaunchPulse01 => launchPulse01;
    public bool HasWinner => hasWinner;
    public int WinnerHorseNumber => winnerHorseNumber;
    public string WinnerParticipantName => winnerParticipantName;
    public string WinnerLaneLabel => winnerLaneLabel;
    public string WinnerRiderColorHex => winnerRiderColorHex;
    public float WinnerFinishTime => winnerFinishTime;
    public int WinnerCorrectCount => _winnerCorrectCount;
    public int WinnerIncorrectCount => _winnerIncorrectCount;
    public float WinnerAccuracyPct => _winnerAccuracyPct;
    public Transform WinnerTransform => _winnerTransform;
    public float FinishMomentElapsed => finishMomentElapsed;
    public float WinnerSpotlightProgress01 => winnerSpotlightDuration > 0.05f
        ? Mathf.Clamp01(finishMomentElapsed / winnerSpotlightDuration) : 1f;
    public float WinnerCelebrationBlend01 => _winnerCelebrationBlend01;
    public float WinnerCameraOrbitAngleDeg => _winnerOrbitAngleDeg;
    public bool ShowingWinnerSpotlight => showingWinnerSpotlight;
    public float FinalRankingsAlpha => finalRankingsAlpha;
    public bool IsFinalStretch => isFinalStretch;
    public int CountdownCuesFired => countdownCuesFired;
    public int StartCuesFired => startCuesFired;
    public int FinishCuesFired => finishCuesFired;
    public int LaunchDustHorsesTriggered => launchDustHorsesTriggered;

    public bool HasAnyAudioClipAssigned =>
        countdownTickClip != null ||
        raceStartSignalClip != null ||
        finishWinnerCueClip != null ||
        crowdCheerClip != null;

    void Awake()
    {
        ResolveReferences();
        ResetCinematicState();
    }

    void OnEnable()
    {
        ResolveReferences();
        SubscribeEvents();
    }

    void OnDisable()
    {
        UnsubscribeEvents();
    }

    void Start()
    {
        ResolveReferences();
        CacheDustControllers();
    }

    public void ResolveReferences()
    {
        if (flowController == null) flowController = GetComponent<RaceFlowController>();
        if (flowController == null) flowController = FindAnyObjectByType<RaceFlowController>();
        if (raceManager == null) raceManager = GetComponent<TenHorseRaceManager>();
        if (raceManager == null) raceManager = FindAnyObjectByType<TenHorseRaceManager>();
        if (participantManager == null) participantManager = GetComponent<RaceParticipantManager>();
        if (participantManager == null) participantManager = FindAnyObjectByType<RaceParticipantManager>();
        if (raceCamera == null) raceCamera = FindAnyObjectByType<TenHorseRaceCamera>();
        if (competitionHud == null) competitionHud = GetComponent<TenHorseCompetitionHUD>();
        if (competitionHud == null) competitionHud = FindAnyObjectByType<TenHorseCompetitionHUD>();
        if (crowdManager == null) crowdManager = FindAnyObjectByType<KyrgyzCrowdManager>();
        if (colorConfig == null && competitionHud != null) colorConfig = competitionHud.colorConfig;

        if (raceCamera != null && raceCamera.cinematicDirector == null)
            raceCamera.cinematicDirector = this;
        if (competitionHud != null && competitionHud.cinematicDirector == null)
            competitionHud.cinematicDirector = this;
    }

    private void CacheDustControllers()
    {
        _dustControllers.Clear();
        if (raceManager != null && raceManager.horseMovers != null)
        {
            for (int i = 0; i < raceManager.horseMovers.Count; i++)
            {
                var mover = raceManager.horseMovers[i];
                if (mover == null) continue;
                var dust = mover.GetComponent<HorseDustEffectController>();
                if (dust != null)
                    _dustControllers.Add(dust);
            }
        }
        if (_dustControllers.Count == 0)
        {
            var found = FindObjectsByType<HorseDustEffectController>();
            for (int i = 0; i < found.Length; i++)
            {
                if (found[i] != null)
                    _dustControllers.Add(found[i]);
            }
        }
    }

    private void SubscribeEvents()
    {
        if (flowController != null)
        {
            flowController.OnStateChanged -= HandleFlowStateChanged;
            flowController.OnStateChanged += HandleFlowStateChanged;
            flowController.OnCountdownTextChanged -= HandleCountdownTextChanged;
            flowController.OnCountdownTextChanged += HandleCountdownTextChanged;
            flowController.OnSessionReset -= HandleSessionReset;
            flowController.OnSessionReset += HandleSessionReset;
        }
        if (raceManager != null)
        {
            raceManager.OnHorseFinished -= HandleHorseFinished;
            raceManager.OnHorseFinished += HandleHorseFinished;
            raceManager.OnRaceCompleted -= HandleRaceCompleted;
            raceManager.OnRaceCompleted += HandleRaceCompleted;
        }
    }

    private void UnsubscribeEvents()
    {
        if (flowController != null)
        {
            flowController.OnStateChanged -= HandleFlowStateChanged;
            flowController.OnCountdownTextChanged -= HandleCountdownTextChanged;
            flowController.OnSessionReset -= HandleSessionReset;
        }
        if (raceManager != null)
        {
            raceManager.OnHorseFinished -= HandleHorseFinished;
            raceManager.OnRaceCompleted -= HandleRaceCompleted;
        }
    }

    public void SkipToFinalRankings()
    {
        _skipSpotlightRequested = true;
        showingWinnerSpotlight = false;
        finalRankingsAlpha = 1f;
    }

    private void ResetCinematicState()
    {
        RestoreWinnerPoseBones();
        raceIntensity01 = 0f;
        countdownAnticipation01 = 0f;
        launchPulse01 = 0f;
        _launchElapsed = -1f;
        hasWinner = false;
        winnerHorseNumber = 0;
        winnerParticipantName = "";
        winnerLaneLabel = "";
        winnerRiderColorHex = "#FFD54F";
        winnerFinishTime = 0f;
        _winnerCorrectCount = 0;
        _winnerIncorrectCount = 0;
        _winnerAccuracyPct = 0f;
        _winnerTransform = null;
        _winnerPoseBonesCached = false;
        _winnerCelebrationBlend01 = 0f;
        _winnerOrbitAngleDeg = -18f;
        finishMomentElapsed = 0f;
        _finishTransitionActive = false;
        _skipSpotlightRequested = false;
        showingWinnerSpotlight = false;
        finalRankingsAlpha = 0f;
        isFinalStretch = false;
        _lastCountdownCueToken = "";
        _lastBroadcastIntensity = -1f;

        if (crowdManager != null)
            crowdManager.SetCinematicIntensity(0f);
        if (raceCamera != null)
            raceCamera.ClearUserOverride();
    }

    private void HandleSessionReset()
    {
        ResetCinematicState();
    }

    private void HandleCountdownTextChanged(string text)
    {
        if (string.IsNullOrEmpty(text) || text == _lastCountdownCueToken)
            return;

        _lastCountdownCueToken = text;
        if (text == "3" || text == "2" || text == "1")
        {
            countdownCuesFired++;
            PlayOptionalClip(countdownTickClip, 0.75f);
            OnCountdownTickCue?.Invoke(text);
        }
        else if (text == "GO!")
        {
            // Triggered alongside Racing state start; guard against duplicate fire
            TriggerLaunchMoment();
        }
    }

    private void HandleFlowStateChanged(RaceFlowState previous, RaceFlowState next)
    {
        if (next == RaceFlowState.Ready)
        {
            ResetCinematicState();
        }
        else if (next == RaceFlowState.Countdown)
        {
            _lastCountdownCueToken = "";
            if (raceCamera != null)
                raceCamera.ClearUserOverride();
        }
        else if (next == RaceFlowState.Racing && (previous == RaceFlowState.Countdown || previous == RaceFlowState.Ready))
        {
            TriggerLaunchMoment();
        }
        else if (next == RaceFlowState.Finished)
        {
            EnsureWinnerCapturedFromManager();
            BeginFinishCelebration();
        }
    }

    private void TriggerLaunchMoment()
    {
        if (_launchElapsed >= 0f && _launchElapsed < 0.25f)
            return; // already fired for this race start

        _launchElapsed = 0f;
        launchPulse01 = 1f;
        startCuesFired++;

        PlayOptionalClip(raceStartSignalClip, 0.90f);
        OnRaceStartCue?.Invoke();

        // Trigger subtle ground-level launch hoof-dust puff across all 10 horses
        if (_dustControllers.Count == 0)
            CacheDustControllers();

        int dustTriggered = 0;
        for (int i = 0; i < _dustControllers.Count; i++)
        {
            var d = _dustControllers[i];
            if (d != null)
            {
                d.TriggerLaunchDustAccent();
                dustTriggered++;
            }
        }
        launchDustHorsesTriggered = dustTriggered;

        // Organic staggered crowd launch reaction wave (preserves Elderly calm rules)
        if (crowdManager != null)
            crowdManager.TriggerLaunchReactionWave();
    }

    private void HandleHorseFinished(HorseFinishRecord record)
    {
        // Strictly use the real 1st-place finish record emitted by TenHorseRaceManager
        if (record.rank == 1 && !hasWinner)
        {
            CaptureWinnerRecord(record);
            finishCuesFired++;
            PlayOptionalClip(finishWinnerCueClip, 0.92f);
            OnWinnerCrossedCue?.Invoke(record, winnerParticipantName);

            // Heighten crowd celebration organically right as the winner crosses Finish
            if (crowdManager != null)
                crowdManager.TriggerFinishCelebrationWave();
        }
    }

    private void HandleRaceCompleted(IReadOnlyList<HorseFinishRecord> finalOrder)
    {
        if (!hasWinner && finalOrder != null && finalOrder.Count > 0)
        {
            CaptureWinnerRecord(finalOrder[0]);
        }
        BeginFinishCelebration();
    }

    private void EnsureWinnerCapturedFromManager()
    {
        if (hasWinner || raceManager == null || raceManager.finishOrder == null || raceManager.finishOrder.Count == 0)
            return;
        CaptureWinnerRecord(raceManager.finishOrder[0]);
    }

    private void CaptureWinnerRecord(HorseFinishRecord record)
    {
        hasWinner = true;
        winnerHorseNumber = record.horseNumber;
        winnerLaneLabel = record.laneLabel;
        winnerFinishTime = record.finishTime;

        var p = participantManager != null ? participantManager.GetParticipantForHorse(record.horseNumber) : null;
        winnerParticipantName = p != null ? p.displayName : $"Horse {record.horseNumber:00}";
        _winnerCorrectCount = p != null ? p.correctAnswers : 0;
        _winnerIncorrectCount = p != null ? p.incorrectAnswers : 0;
        int totalAns = _winnerCorrectCount + _winnerIncorrectCount;
        _winnerAccuracyPct = totalAns > 0 ? (100f * _winnerCorrectCount / totalAns) : 0f;

        var prof = colorConfig != null ? colorConfig.GetProfileForHorse(record.horseNumber) : null;
        winnerRiderColorHex = prof != null ? prof.RiderColorHex : "#FFD54F";

        var mover = raceManager != null ? raceManager.GetHorseByNumber(record.horseNumber) : null;
        _winnerTransform = mover != null ? mover.transform : null;
        CacheWinnerCelebrationBones();
    }

    private void CacheWinnerCelebrationBones()
    {
        _winnerPoseBonesCached = false;
        _winnerRiderRightArm = null;
        _winnerRiderRightForeArm = null;
        _winnerRiderHead = null;
        _winnerHorseNeck = null;

        if (_winnerTransform == null) return;

        Transform riderRoot = _winnerTransform.Find("NewRider_Model");
        if (riderRoot != null)
        {
            _winnerRiderRightArm = FindBoneBySuffix(riderRoot, "RightArm");
            _winnerRiderRightForeArm = FindBoneBySuffix(riderRoot, "RightForeArm");
            _winnerRiderHead = FindBoneBySuffix(riderRoot, "Head");
        }
        Transform horseRoot = _winnerTransform.Find("NewHorse_Model");
        if (horseRoot != null)
        {
            _winnerHorseNeck = FindBoneBySuffix(horseRoot, "Neck");
        }

        if (_winnerRiderRightArm != null) _winnerBaseRightArmRot = _winnerRiderRightArm.localRotation;
        if (_winnerRiderRightForeArm != null) _winnerBaseRightForeArmRot = _winnerRiderRightForeArm.localRotation;
        if (_winnerRiderHead != null) _winnerBaseRiderHeadRot = _winnerRiderHead.localRotation;
        if (_winnerHorseNeck != null) _winnerBaseHorseNeckRot = _winnerHorseNeck.localRotation;
        _winnerPoseBonesCached = (_winnerRiderRightArm != null || _winnerHorseNeck != null);
    }

    private void RestoreWinnerPoseBones()
    {
        if (!_winnerPoseBonesCached) return;
        if (_winnerRiderRightArm != null) _winnerRiderRightArm.localRotation = _winnerBaseRightArmRot;
        if (_winnerRiderRightForeArm != null) _winnerRiderRightForeArm.localRotation = _winnerBaseRightForeArmRot;
        if (_winnerRiderHead != null) _winnerRiderHead.localRotation = _winnerBaseRiderHeadRot;
        if (_winnerHorseNeck != null) _winnerHorseNeck.localRotation = _winnerBaseHorseNeckRot;
    }

    private static Transform FindBoneBySuffix(Transform root, string suffix)
    {
        if (root == null) return null;
        if (root.name.Equals(suffix, StringComparison.OrdinalIgnoreCase) ||
            root.name.EndsWith(":" + suffix, StringComparison.OrdinalIgnoreCase) ||
            root.name.EndsWith("_" + suffix, StringComparison.OrdinalIgnoreCase))
            return root;
        for (int i = 0; i < root.childCount; i++)
        {
            var found = FindBoneBySuffix(root.GetChild(i), suffix);
            if (found != null) return found;
        }
        return null;
    }

    private void BeginFinishCelebration()
    {
        if (_finishTransitionActive)
            return;

        _finishTransitionActive = true;
        finishMomentElapsed = 0f;
        _winnerOrbitAngleDeg = -winnerCameraOrbitArcDeg * 0.5f;
        _skipSpotlightRequested = false;
        showingWinnerSpotlight = hasWinner && winnerSpotlightDuration > 0.05f;
        finalRankingsAlpha = showingWinnerSpotlight ? 0f : 1f;

        if (crowdManager != null)
            crowdManager.TriggerFinishCelebrationWave();

        if (hasWinner)
            OnWinnerCelebrationStarted?.Invoke(winnerHorseNumber, winnerParticipantName);
    }

    private void PlayOptionalClip(AudioClip clip, float volume)
    {
        if (clip == null || cueAudioSource == null)
            return;
        cueAudioSource.PlayOneShot(clip, Mathf.Clamp01(volume));
    }

    void Update()
    {
        float dt = Time.deltaTime;
        RaceFlowState state = flowController != null ? flowController.CurrentState : RaceFlowState.Ready;

        // 1. Update Launch Pulse curve
        if (_launchElapsed >= 0f)
        {
            _launchElapsed += dt;
            float dur = Mathf.Max(0.1f, launchPulseDuration);
            launchPulse01 = Mathf.Clamp01(1f - (_launchElapsed / dur));
            launchPulse01 *= launchPulse01; // smooth ease-out
        }
        else
        {
            launchPulse01 = 0f;
        }

        // 2. Update Countdown Anticipation curve (smoothly builds 3 -> 2 -> 1, eases out on Racing)
        float targetAnticipation = 0f;
        if (state == RaceFlowState.Countdown && flowController != null)
        {
            string txt = flowController.CountdownDisplayText;
            float stepP = flowController.CountdownStepProgress01;
            if (txt == "3") targetAnticipation = Mathf.Lerp(0.12f, 0.38f, stepP);
            else if (txt == "2") targetAnticipation = Mathf.Lerp(0.38f, 0.68f, stepP);
            else if (txt == "1") targetAnticipation = Mathf.Lerp(0.68f, 1.00f, stepP);
            else targetAnticipation = 0.5f;
        }
        float antLerp = (state == RaceFlowState.Countdown) ? 5.5f : 4.2f;
        countdownAnticipation01 = Mathf.Lerp(countdownAnticipation01, targetAnticipation, Mathf.Clamp01(dt * antLerp));

        // 3. Compute read-only Race Intensity from real race state & horse speed telemetry
        float targetIntensity = 0f;
        isFinalStretch = false;

        switch (state)
        {
            case RaceFlowState.Ready:
                targetIntensity = 0f;
                break;

            case RaceFlowState.Countdown:
                targetIntensity = Mathf.Lerp(0.12f, 0.45f, countdownAnticipation01);
                break;

            case RaceFlowState.Racing:
                targetIntensity = ComputeLiveRacingIntensity();
                break;

            case RaceFlowState.Paused:
                targetIntensity = raceIntensity01; // freeze atmosphere cleanly while paused
                break;

            case RaceFlowState.Finished:
                targetIntensity = 1.0f;
                UpdateFinishTransition(dt);
                break;
        }

        if (state != RaceFlowState.Paused)
            raceIntensity01 = Mathf.Lerp(raceIntensity01, targetIntensity, Mathf.Clamp01(dt * 3.5f));

        // 4. Push read-only intensity smoothly to KyrgyzCrowdManager (and optional audio listeners)
        if (crowdManager != null)
            crowdManager.SetCinematicIntensity(raceIntensity01);

        if (Mathf.Abs(raceIntensity01 - _lastBroadcastIntensity) >= 0.04f)
        {
            _lastBroadcastIntensity = raceIntensity01;
            OnCrowdCheerIntensityChanged?.Invoke(raceIntensity01);
        }
    }

    private float ComputeLiveRacingIntensity()
    {
        if (raceManager == null || raceManager.horseMovers == null || raceManager.horseMovers.Count == 0)
            return 0.5f;

        float refSpeed = Mathf.Max(1f, raceManager.raceSpeed);
        float maxSpeedRatio = 0f;
        int boostedCount = 0;

        var movers = raceManager.horseMovers;
        for (int i = 0; i < movers.Count; i++)
        {
            var m = movers[i];
            if (m == null || m.hasFinished) continue;
            float r = m.currentSpeed / refSpeed;
            if (r > maxSpeedRatio) maxSpeedRatio = r;
            if (m.speedState == HorseSpeedState.Boost) boostedCount++;
        }

        float progress01 = raceManager.finishDistance > 0.1f
            ? Mathf.Clamp01(raceManager.leadDistance / raceManager.finishDistance)
            : 0f;

        isFinalStretch = progress01 >= finalStretchThreshold01;

        float baseEnergy = 0.42f;
        float speedEnergy = Mathf.Clamp01((maxSpeedRatio - 0.85f) / 0.55f) * 0.25f;
        float boostEnergy = Mathf.Clamp01(boostedCount * 0.12f) * 0.18f;
        float stretchEnergy = Mathf.InverseLerp(finalStretchThreshold01, 1.0f, progress01) * 0.30f;
        float winnerEnergy = hasWinner ? 0.22f : 0f;

        return Mathf.Clamp01(baseEnergy + speedEnergy + boostEnergy + stretchEnergy + winnerEnergy);
    }

    private void UpdateFinishTransition(float dt)
    {
        if (!_finishTransitionActive)
            BeginFinishCelebration();

        finishMomentElapsed += dt;

        // Smooth, dignified slow hero camera sweep (-arc/2 -> +arc/2) during Winner Celebration
        float orbitT = Mathf.Clamp01(finishMomentElapsed / Mathf.Max(1.0f, winnerSpotlightDuration + 2.5f));
        float smoothOrbit = orbitT * orbitT * (3f - 2f * orbitT);
        _winnerOrbitAngleDeg = Mathf.Lerp(-winnerCameraOrbitArcDeg * 0.5f, winnerCameraOrbitArcDeg * 0.5f, smoothOrbit);

        // Smooth blend-in for dignified winner rider salute & proud horse head-nod (settles gently after 6.5s)
        float targetPoseBlend = (enableWinnerVictoryPose && hasWinner && finishMomentElapsed < 7.5f) ? 1.0f : 0.0f;
        _winnerCelebrationBlend01 = Mathf.MoveTowards(_winnerCelebrationBlend01, targetPoseBlend, dt * 1.85f);

        if (_skipSpotlightRequested || winnerSpotlightDuration <= 0.05f)
        {
            showingWinnerSpotlight = false;
            finalRankingsAlpha = 1f;
            return;
        }

        if (finishMomentElapsed < winnerSpotlightDuration)
        {
            showingWinnerSpotlight = true;
            finalRankingsAlpha = 0f;
        }
        else
        {
            showingWinnerSpotlight = false;
            float fadeDur = Mathf.Max(0.1f, finalRankingsFadeDuration);
            float t = Mathf.Clamp01((finishMomentElapsed - winnerSpotlightDuration) / fadeDur);
            // Smoothstep easing for polished ranking card reveal
            finalRankingsAlpha = t * t * (3f - 2f * t);
        }
    }

    void LateUpdate()
    {
        // Apply dignified traditional Kyrgyz champion victory salute & proud horse head-nod cleanly AFTER gait animation!
        if (!enableWinnerVictoryPose || !_winnerPoseBonesCached || _winnerCelebrationBlend01 <= 0.005f)
            return;

        RaceFlowState state = flowController != null ? flowController.CurrentState : RaceFlowState.Ready;
        if (state != RaceFlowState.Finished)
            return;

        float b = _winnerCelebrationBlend01;
        float wave = Mathf.Sin(finishMomentElapsed * 3.4f);

        if (_winnerRiderRightArm != null)
        {
            Quaternion saluteRot = _winnerRiderRightArm.localRotation * Quaternion.Euler(-48f * b, 10f * b, (68f + wave * 11f) * b);
            _winnerRiderRightArm.localRotation = saluteRot;
        }
        if (_winnerRiderRightForeArm != null)
        {
            Quaternion foreRot = _winnerRiderRightForeArm.localRotation * Quaternion.Euler(0f, 0f, (26f + wave * 8f) * b);
            _winnerRiderRightForeArm.localRotation = foreRot;
        }
        if (_winnerRiderHead != null)
        {
            _winnerRiderHead.localRotation = _winnerRiderHead.localRotation * Quaternion.Euler(-6f * b, Mathf.Sin(finishMomentElapsed * 1.4f) * 14f * b, 0f);
        }
        if (_winnerHorseNeck != null)
        {
            float proudNod = (-10f + Mathf.Sin(finishMomentElapsed * 2.1f) * 5.5f) * b;
            _winnerHorseNeck.localRotation = _winnerHorseNeck.localRotation * Quaternion.Euler(proudNod, 0f, 0f);
        }
    }
}
