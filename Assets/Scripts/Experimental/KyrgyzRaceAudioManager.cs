using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Phase 18 — Complete Centralized, Zero-GC, Mobile-Pooled Race Audio Manager for Kyrgyz At Chabysh.
///
/// Reuses & extends the Final Polish KyrgyzRaceAudioManager with:
///   1. Main Looping Kyrgyz Music (masBotoi.mp3) with smooth state-driven volume fades,
///      zero duplicate instances, Pause/Resume handling, Celebration ducking, and seamless Reset continuity
///   2. Pooled One-Shot Cues (5 pooled sources): Countdown ticks, Race Start kerney horn,
///      Transition swoosh, Stallion launch neigh, Finish-line bell, Winner Celebration fanfare,
///      non-repeating Crowd Cheer bursts, and sparing Taigan bark / Eagle wing-flap & cry cues
///   3. Open-Steppe Wind Bed (gust-modulated with KyrgyzEnvironmentWind)
///   4. Dynamic Crowd Ambience Bed (scales with RaceIntensity01 + Start/Finish crowd hub proximity)
///   5. Spatial 3D Kazan Fire Ambience (1 pooled 3D source tracking nearest active Start/Finish Kazan)
///   6. Subtle Distance-Attenuated Taigan Running Pant (Racing only, close to camera)
///   7. Full mobile lifecycle safety: Pause, Resume, Reset, Scene transitions, and OnApplicationPause/Focus
///
/// Works alongside Phase 10 HorseHoofAudioMixer (strictly capped at 4 simultaneous hoof voices).
/// Strictly READ-ONLY integration with Taigans, Eagles, Crowd, and Race Flow — never alters gameplay!
/// </summary>
[DisallowMultipleComponent]
public class KyrgyzRaceAudioManager : MonoBehaviour
{
    public static KyrgyzRaceAudioManager ActiveInstance { get; private set; }

    [Header("Configuration & Existing Scene Systems (Read-Only Integration)")]
    public KyrgyzRaceAudioConfig audioConfig;
    public RaceFlowController flowController;
    public TenHorseRaceManager raceManager;
    public RaceCinematicDirector cinematicDirector;
    public HorseHoofAudioMixer hoofAudioMixer;
    public KyrgyzEnvironmentWind environmentWind;
    public RaceTaiganCompanionManager taiganManager;
    public KyrgyzEagleFlightManager eagleManager;

    [Header("Tracked Kazan Campfire Positions (All 7 Start & Finish Kazans)")]
    public List<Transform> trackedKazanTransforms = new List<Transform>();

    [Header("Runtime Audio Telemetry (Read-Only)")]
    [SerializeField] private int assignedRealClipCategories;
    [SerializeField] private int missingRealClipCategories;
    [SerializeField] private int totalManagedAudioSources;
    [SerializeField] private int activePlayingSources;
    [SerializeField] private bool isAudioPaused;
    [SerializeField] private bool isMainMusicPlaying;
    [SerializeField] private float currentMusicVolume;
    [SerializeField] private float currentWindVolume;
    [SerializeField] private float currentCrowdVolume;
    [SerializeField] private float currentKazanVolume;
    [SerializeField] private float currentTaiganPantVolume;
    [SerializeField] private float nearestKazanDistance = 9999f;
    [SerializeField] private string nearestKazanName = "None";
    [SerializeField] private int countdownEventsRouted;
    [SerializeField] private int startEventsRouted;
    [SerializeField] private int finishEventsRouted;
    [SerializeField] private int celebrationEventsRouted;
    [SerializeField] private int crowdBurstsRouted;
    [SerializeField] private int taiganBarksTriggered;
    [SerializeField] private int eagleFlapsTriggered;
    [SerializeField] private int eagleCallsTriggered;

    // Pooled AudioSources (created once in Awake — ZERO runtime Instantiate/Destroy!)
    private AudioSource[] _oneShotPool;
    private int _poolCursor;
    private AudioSource _musicSource;
    private AudioSource _windSource;
    private AudioSource _crowdSource;
    private AudioSource _kazanSource;
    private AudioSource _taiganPantSource;

    private bool _finalStretchBurstFired;
    private bool _launchTaiganBarkPending;
    private float _launchTaiganBarkTimer;
    private float _lastTaiganBarkTime = -999f;
    private float _lastEagleFlapTime = -999f;
    private float _lastEagleCallTime = -999f;
    private bool _westWasAirborne;
    private bool _eastWasAirborne;
    private bool _finishEagleCallFired;
    private int _lastBurstClipIdx = -1;
    private float _nextKazanScanTime;
    private float _ambientLfoClock;
    private float _celebrationDuckRemaining;
    private uint _rngState = 20261801u;
    private bool _subscribed;
    private bool _appBackgroundPaused;

    // Public read-only diagnostics
    public int AssignedRealClipCategories => assignedRealClipCategories;
    public int MissingRealClipCategories => missingRealClipCategories;
    public int TotalManagedAudioSources => totalManagedAudioSources;
    public int ActivePlayingSources => activePlayingSources;
    public bool IsAudioPaused => isAudioPaused;
    public bool IsMainMusicPlaying => isMainMusicPlaying;
    public float CurrentMusicVolume => currentMusicVolume;
    public float CurrentWindVolume => currentWindVolume;
    public float CurrentCrowdVolume => currentCrowdVolume;
    public float CurrentKazanVolume => currentKazanVolume;
    public float CurrentTaiganPantVolume => currentTaiganPantVolume;
    public float NearestKazanDistance => nearestKazanDistance;
    public int CountdownEventsRouted => countdownEventsRouted;
    public int StartEventsRouted => startEventsRouted;
    public int FinishEventsRouted => finishEventsRouted;
    public int CelebrationEventsRouted => celebrationEventsRouted;
    public int CrowdBurstsRouted => crowdBurstsRouted;
    public int TaiganBarksTriggered => taiganBarksTriggered;
    public int EagleFlapsTriggered => eagleFlapsTriggered;
    public int EagleCallsTriggered => eagleCallsTriggered;

    void Awake()
    {
        if (ActiveInstance != null && ActiveInstance != this)
        {
            Debug.LogWarning("[KyrgyzRaceAudio] Duplicate KyrgyzRaceAudioManager detected; disabling extra instance.");
            enabled = false;
            return;
        }
        ActiveInstance = this;

        ResolveReferences();
        EnforceSingleAudioListener();
        BuildAudioSourcePool();
        DiscoverKazanTransforms();
        RefreshAssetCounts();
    }

    void OnEnable()
    {
        ResolveReferences();
        SubscribeEvents();
    }

    void Start()
    {
        EnsureMainMusicStarted();
    }

    void OnDisable()
    {
        UnsubscribeEvents();
        StopAllManagedAudio();
        if (ActiveInstance == this) ActiveInstance = null;
    }

    void OnApplicationPause(bool pauseStatus)
    {
        if (pauseStatus)
        {
            _appBackgroundPaused = true;
            SetAllAudioPaused(true);
        }
        else if (_appBackgroundPaused)
        {
            _appBackgroundPaused = false;
            bool gamePaused = flowController != null && flowController.CurrentState == RaceFlowState.Paused;
            if (!gamePaused) SetAllAudioPaused(false);
        }
    }

    void OnApplicationFocus(bool hasFocus)
    {
        if (!Application.isMobilePlatform) return;
        OnApplicationPause(!hasFocus);
    }

    public void ResolveReferences()
    {
        if (flowController == null) flowController = FindAnyObjectByType<RaceFlowController>();
        if (raceManager == null) raceManager = FindAnyObjectByType<TenHorseRaceManager>();
        if (cinematicDirector == null) cinematicDirector = FindAnyObjectByType<RaceCinematicDirector>();
        if (hoofAudioMixer == null) hoofAudioMixer = FindAnyObjectByType<HorseHoofAudioMixer>();
        if (environmentWind == null) environmentWind = FindAnyObjectByType<KyrgyzEnvironmentWind>();
        if (taiganManager == null) taiganManager = FindAnyObjectByType<RaceTaiganCompanionManager>();
        if (eagleManager == null) eagleManager = FindAnyObjectByType<KyrgyzEagleFlightManager>();
    }

    private void EnforceSingleAudioListener()
    {
        var listeners = FindObjectsByType<AudioListener>();
        if (listeners.Length <= 1) return;

        AudioListener keeper = Camera.main != null ? Camera.main.GetComponent<AudioListener>() : listeners[0];
        if (keeper == null) keeper = listeners[0];
        for (int i = 0; i < listeners.Length; i++)
        {
            if (listeners[i] != null && listeners[i] != keeper)
                listeners[i].enabled = false;
        }
    }

    private void BuildAudioSourcePool()
    {
        int poolSize = audioConfig != null ? Mathf.Clamp(audioConfig.oneShotPoolSize, 2, 8) : 5;
        _oneShotPool = new AudioSource[poolSize];

        for (int i = 0; i < poolSize; i++)
            _oneShotPool[i] = GetOrCreateChildSource($"Pool_OneShot_{i:D2}", is3D: false, loop: false, priority: 96);

        _musicSource      = GetOrCreateChildSource("Loop_MainMusic",     is3D: false, loop: true, priority: 64);
        _windSource       = GetOrCreateChildSource("Loop_SteppeWind",    is3D: false, loop: true, priority: 180);
        _crowdSource      = GetOrCreateChildSource("Loop_CrowdAmbience", is3D: false, loop: true, priority: 140);
        _kazanSource      = GetOrCreateChildSource("Loop_KazanFire_3D",  is3D: true,  loop: true, priority: 160);
        _taiganPantSource = GetOrCreateChildSource("Loop_TaiganPant_3D", is3D: true,  loop: true, priority: 170);

        if (_kazanSource != null && audioConfig != null)
        {
            _kazanSource.minDistance = audioConfig.kazanMinDistance;
            _kazanSource.maxDistance = audioConfig.kazanMaxDistance;
        }
        if (_taiganPantSource != null && audioConfig != null)
        {
            _taiganPantSource.minDistance = 3.0f;
            _taiganPantSource.maxDistance = audioConfig.taiganPantMaxDistance;
        }

        totalManagedAudioSources = poolSize + 5;
    }

    private AudioSource GetOrCreateChildSource(string childName, bool is3D, bool loop, int priority)
    {
        Transform existing = transform.Find(childName);
        GameObject go = existing != null ? existing.gameObject : new GameObject(childName);
        if (existing == null) go.transform.SetParent(transform, false);

        var src = go.GetComponent<AudioSource>();
        if (src == null) src = go.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.loop = loop;
        src.spatialBlend = is3D ? 1.0f : 0.0f;
        src.rolloffMode = AudioRolloffMode.Linear;
        src.dopplerLevel = 0f;
        src.priority = priority;
        src.volume = 0f;
        return src;
    }

    public void DiscoverKazanTransforms()
    {
        trackedKazanTransforms.RemoveAll(t => t == null);
        if (trackedKazanTransforms.Count > 0) return;

        string[] knownPaths =
        {
            "Environment_KyrgyzWorld/CulturalCamp_BozUy/Kyrgyz_Traditional_Cooking_Kazan",
            "Environment_KyrgyzWorld/CulturalCamp_BozUy/Campfire_Kazan_Tea",
            "Environment_KyrgyzWorld/CulturalCamp_BozUy_East/Kazan_EastCamp_Cooking",
            "Environment_KyrgyzWorld/CulturalCamp_BozUy_East/Kazan_EastCamp_Tea",
            "Environment_KyrgyzWorld/FinishFestival_AtChabysh/WestCelebrationVillage/Finish_West_Kazan_Feast",
            "Environment_KyrgyzWorld/FinishFestival_AtChabysh/WestCelebrationVillage/Finish_West_Kazan_SamovarTea",
            "Environment_KyrgyzWorld/FinishFestival_AtChabysh/EastCelebrationVillage/Finish_East_Kazan_Feast"
        };

        for (int i = 0; i < knownPaths.Length; i++)
        {
            var go = GameObject.Find(knownPaths[i]);
            if (go != null) trackedKazanTransforms.Add(go.transform);
        }
    }

    public void RefreshAssetCounts()
    {
        if (audioConfig == null)
        {
            assignedRealClipCategories = 0;
            missingRealClipCategories = 15;
            return;
        }
        assignedRealClipCategories = audioConfig.CountAssignedClips();
        missingRealClipCategories = audioConfig.TotalAudioSlotCategories - assignedRealClipCategories;
    }

    private void EnsureMainMusicStarted()
    {
        if (audioConfig == null || audioConfig.mainMusicClip == null || _musicSource == null)
            return;

        if (_musicSource.clip != audioConfig.mainMusicClip)
            _musicSource.clip = audioConfig.mainMusicClip;

        _musicSource.loop = true;
        if (!_musicSource.isPlaying && !isAudioPaused)
        {
            currentMusicVolume = 0f;
            _musicSource.volume = 0f;
            _musicSource.Play();
        }
        isMainMusicPlaying = _musicSource.isPlaying;
    }

    private void SubscribeEvents()
    {
        if (_subscribed) return;
        _subscribed = true;

        if (flowController != null)
        {
            flowController.OnStateChanged += HandleFlowStateChanged;
            flowController.OnSessionReset += HandleSessionReset;
        }
        if (cinematicDirector != null)
        {
            cinematicDirector.OnCountdownTickCue += HandleCountdownTick;
            cinematicDirector.OnRaceStartCue += HandleRaceStart;
            cinematicDirector.OnWinnerCrossedCue += HandleWinnerCrossed;
            cinematicDirector.OnWinnerCelebrationStarted += HandleWinnerCelebration;
        }
    }

    private void UnsubscribeEvents()
    {
        if (!_subscribed) return;
        _subscribed = false;

        if (flowController != null)
        {
            flowController.OnStateChanged -= HandleFlowStateChanged;
            flowController.OnSessionReset -= HandleSessionReset;
        }
        if (cinematicDirector != null)
        {
            cinematicDirector.OnCountdownTickCue -= HandleCountdownTick;
            cinematicDirector.OnRaceStartCue -= HandleRaceStart;
            cinematicDirector.OnWinnerCrossedCue -= HandleWinnerCrossed;
            cinematicDirector.OnWinnerCelebrationStarted -= HandleWinnerCelebration;
        }
    }

    private void HandleFlowStateChanged(RaceFlowState previous, RaceFlowState next)
    {
        if (next == RaceFlowState.Paused)
        {
            SetAllAudioPaused(true);
        }
        else if (previous == RaceFlowState.Paused && next != RaceFlowState.Paused)
        {
            SetAllAudioPaused(false);
        }
        else if (next == RaceFlowState.Ready)
        {
            HandleSessionReset();
        }
    }

    private void HandleSessionReset()
    {
        SetAllAudioPaused(false);
        _finalStretchBurstFired = false;
        _launchTaiganBarkPending = false;
        _westWasAirborne = false;
        _eastWasAirborne = false;
        _finishEagleCallFired = false;
        _celebrationDuckRemaining = 0f;

        if (_taiganPantSource != null && _taiganPantSource.isPlaying)
            _taiganPantSource.Stop();

        // Stop in-flight one-shot cues while keeping main music looping seamlessly without duplication!
        if (_oneShotPool != null)
        {
            for (int i = 0; i < _oneShotPool.Length; i++)
                if (_oneShotPool[i] != null && _oneShotPool[i].isPlaying) _oneShotPool[i].Stop();
        }

        EnsureMainMusicStarted();
    }

    private void HandleCountdownTick(string token)
    {
        countdownEventsRouted++;
        if (audioConfig == null) return;
        int idx = token == "3" ? 0 : (token == "2" ? 1 : 2);
        AudioClip clip = PickIndexedOrFirst(audioConfig.countdownTickClips, idx);
        float pitchStep = 0.94f + idx * 0.06f;
        PlayPooledOneShot(clip, audioConfig.sfxCueVolume * 0.78f, pitchStep);
    }

    private void HandleRaceStart()
    {
        startEventsRouted++;
        if (audioConfig == null) return;

        PlayPooledOneShot(audioConfig.raceStartSignalClip, audioConfig.sfxCueVolume * 0.86f, 1.0f);
        PlayPooledOneShot(audioConfig.raceTransitionClip, audioConfig.sfxCueVolume * 0.42f, 1.0f);
        PlayPooledOneShot(audioConfig.horseLaunchNeighClip, audioConfig.sfxCueVolume * 0.34f, 0.98f + NextFloat01() * 0.06f);
        TriggerCrowdCheerBurst(0.75f);

        // Schedule one natural excited Taigan companion bark 1.1s after launch
        _launchTaiganBarkPending = true;
        _launchTaiganBarkTimer = 1.10f;
    }

    private void HandleWinnerCrossed(HorseFinishRecord record, string winnerName)
    {
        finishEventsRouted++;
        if (audioConfig == null) return;
        _celebrationDuckRemaining = 4.5f;
        PlayPooledOneShot(audioConfig.finishLineSignalClip, audioConfig.sfxCueVolume * 0.88f, 1.0f);
        TriggerCrowdCheerBurst(1.0f);
    }

    private void HandleWinnerCelebration(int horseNum, string winnerName)
    {
        celebrationEventsRouted++;
        if (audioConfig == null) return;
        _celebrationDuckRemaining = 4.2f;
        PlayPooledOneShot(audioConfig.winnerCelebrationFanfareClip, audioConfig.sfxCueVolume * 0.82f, 1.0f);
        PlayPooledOneShot(audioConfig.raceTransitionClip, audioConfig.sfxCueVolume * 0.30f, 1.05f);
        TryTriggerTaiganBark(0.85f);
    }

    private void TriggerCrowdCheerBurst(float intensityScale)
    {
        crowdBurstsRouted++;
        if (audioConfig == null || !KyrgyzRaceAudioConfig.HasAnyClip(audioConfig.crowdCheerBurstClips)) return;

        var arr = audioConfig.crowdCheerBurstClips;
        int idx = (int)(NextFloat01() * arr.Length) % arr.Length;
        if (arr.Length > 1 && idx == _lastBurstClipIdx)
            idx = (idx + 1) % arr.Length;
        _lastBurstClipIdx = idx;

        float jitter = (NextFloat01() * 2f - 1f) * audioConfig.oneShotPitchJitter;
        PlayPooledOneShot(arr[idx], audioConfig.crowdBurstVolume * Mathf.Clamp01(intensityScale), 1.0f + jitter);
    }

    private void TryTriggerTaiganBark(float scale)
    {
        if (audioConfig == null || audioConfig.taiganBarkClip == null) return;
        if (Time.time - _lastTaiganBarkTime < 6.0f) return; // hard anti-spam guard
        _lastTaiganBarkTime = Time.time;
        taiganBarksTriggered++;
        float pitch = 0.94f + NextFloat01() * 0.12f;
        PlayPooledOneShot(audioConfig.taiganBarkClip, audioConfig.taiganBarkVolume * Mathf.Clamp01(scale), pitch);
    }

    private void PlayPooledOneShot(AudioClip clip, float relVolume, float pitch)
    {
        if (clip == null || _oneShotPool == null || _oneShotPool.Length == 0 || isAudioPaused)
            return;

        float master = audioConfig != null ? audioConfig.masterVolume : 0.88f;
        AudioSource src = _oneShotPool[_poolCursor];
        _poolCursor = (_poolCursor + 1) % _oneShotPool.Length;
        if (src == null) return;

        src.pitch = Mathf.Clamp(pitch, 0.75f, 1.35f);
        src.volume = Mathf.Clamp01(relVolume * master);
        src.clip = clip;
        src.Play();
    }

    public void SetAllAudioPaused(bool paused)
    {
        if (isAudioPaused == paused) return;
        isAudioPaused = paused;

        if (audioConfig == null || audioConfig.pauseMusicOnGamePause)
            ApplyPause(_musicSource, paused);
        ApplyPause(_windSource, paused);
        ApplyPause(_crowdSource, paused);
        ApplyPause(_kazanSource, paused);
        ApplyPause(_taiganPantSource, paused);

        if (_oneShotPool != null)
        {
            for (int i = 0; i < _oneShotPool.Length; i++)
                ApplyPause(_oneShotPool[i], paused);
        }
        isMainMusicPlaying = _musicSource != null && _musicSource.isPlaying;
    }

    private static void ApplyPause(AudioSource src, bool paused)
    {
        if (src == null) return;
        if (paused) { if (src.isPlaying) src.Pause(); }
        else src.UnPause();
    }

    public void StopAllManagedAudio()
    {
        isAudioPaused = false;
        if (_musicSource != null) _musicSource.Stop();
        if (_windSource != null) _windSource.Stop();
        if (_crowdSource != null) _crowdSource.Stop();
        if (_kazanSource != null) _kazanSource.Stop();
        if (_taiganPantSource != null) _taiganPantSource.Stop();
        if (_oneShotPool != null)
        {
            for (int i = 0; i < _oneShotPool.Length; i++)
                if (_oneShotPool[i] != null) _oneShotPool[i].Stop();
        }
        isMainMusicPlaying = false;
        activePlayingSources = 0;
    }

    void Update()
    {
        if (audioConfig == null)
            return;

        if (isAudioPaused)
        {
            isMainMusicPlaying = _musicSource != null && _musicSource.isPlaying;
            CountPlayingSources();
            return;
        }

        float dt = Time.deltaTime;
        _ambientLfoClock += dt;
        if (_celebrationDuckRemaining > 0f)
            _celebrationDuckRemaining = Mathf.Max(0f, _celebrationDuckRemaining - dt);

        RaceFlowState state = flowController != null ? flowController.CurrentState : RaceFlowState.Ready;
        Camera cam = Camera.main;
        Vector3 camPos = cam != null ? cam.transform.position : Vector3.zero;
        float master = audioConfig.masterVolume;

        // 1. Main Music (masBotoi.mp3) — Smooth State-Driven Volume Transitions & Guaranteed Single Loop
        EnsureMainMusicStarted();
        float targetMusicBase = state switch
        {
            RaceFlowState.Countdown => audioConfig.musicCountdownVolume,
            RaceFlowState.Racing    => audioConfig.musicRacingVolume,
            RaceFlowState.Finished  => (_celebrationDuckRemaining > 0.05f || (cinematicDirector != null && cinematicDirector.ShowingWinnerSpotlight))
                                        ? audioConfig.musicCelebrationDuckVolume
                                        : audioConfig.musicFinalRankingsVolume,
            _                       => audioConfig.musicReadyVolume
        };
        float targetMusic = Mathf.Clamp01(targetMusicBase * master);
        currentMusicVolume = Mathf.MoveTowards(currentMusicVolume, targetMusic, dt * audioConfig.musicFadeSpeed);
        if (_musicSource != null)
        {
            _musicSource.volume = currentMusicVolume;
            isMainMusicPlaying = _musicSource.isPlaying;
        }

        // 2. Open-Steppe Wind Bed (organic swell synchronized with KyrgyzEnvironmentWind gusts)
        float gust = environmentWind != null ? environmentWind.CurrentGustFactor : (0.5f + 0.5f * Mathf.Sin(_ambientLfoClock * 0.35f));
        float windLfo = 0.92f + 0.08f * Mathf.Sin(_ambientLfoClock * 0.27f);
        currentWindVolume = Mathf.Clamp01((audioConfig.windBaseVolume + gust * audioConfig.windGustBoost) * windLfo * master);
        UpdateLoopSource(_windSource, audioConfig.steppeWindLoopClip, currentWindVolume, 0.94f + gust * 0.10f);

        // 3. Dynamic Crowd Ambience Bed (scales with RaceIntensity01 + proximity to Start & Finish Festival hubs!)
        float intensity = cinematicDirector != null ? cinematicDirector.RaceIntensity01 : 0f;
        float distStart = Mathf.Abs(camPos.z - 25f);
        float distFinish = Mathf.Abs(camPos.z - 2005f);
        float nearestHub = Mathf.Min(distStart, distFinish);
        float proximity01 = 1f - Mathf.InverseLerp(audioConfig.crowdHubFullRadius, audioConfig.crowdHubFadeRadius, nearestHub);
        float targetCrowd = Mathf.Lerp(audioConfig.crowdBaseVolume, audioConfig.crowdMaxIntensityVolume, intensity)
                          * Mathf.Lerp(0.30f, 1.0f, proximity01) * master;
        currentCrowdVolume = Mathf.MoveTowards(currentCrowdVolume, Mathf.Clamp01(targetCrowd), dt * 0.55f);
        UpdateLoopSource(_crowdSource, audioConfig.crowdAmbienceLoopClip, currentCrowdVolume, 0.97f + intensity * 0.06f);

        if (!_finalStretchBurstFired && cinematicDirector != null && cinematicDirector.IsFinalStretch && state == RaceFlowState.Racing)
        {
            _finalStretchBurstFired = true;
            TriggerCrowdCheerBurst(0.85f);
        }

        // 4. Spatial 3D Kazan Fire Ambience (1 pooled source serving all 7 Start & Finish Kazans!)
        if (Time.time >= _nextKazanScanTime)
        {
            _nextKazanScanTime = Time.time + 0.40f;
            UpdateNearestKazanPosition(camPos);
        }
        float kazanAtten = 1f - Mathf.InverseLerp(audioConfig.kazanMinDistance, audioConfig.kazanMaxDistance, nearestKazanDistance);
        currentKazanVolume = Mathf.Clamp01(audioConfig.kazanMaxVolume * kazanAtten * master);
        UpdateLoopSource(_kazanSource, audioConfig.kazanFireLoopClip, currentKazanVolume, 1.0f);

        // 5. Racing Taigan Audio (Sparing barks + subtle close-range running pant during Racing only!)
        UpdateTaiganAudio(dt, state, camPos, master);

        // 6. Flying Golden Eagle Audio (Wing flaps ONLY while actively flapping nearby + rare aerial cry!)
        UpdateEagleAudio(state, camPos, master);

        CountPlayingSources();
    }

    private void UpdateTaiganAudio(float dt, RaceFlowState state, Vector3 camPos, float master)
    {
        if (taiganManager == null || state != RaceFlowState.Racing)
        {
            currentTaiganPantVolume = 0f;
            UpdateLoopSource(_taiganPantSource, null, 0f, 1f);
            return;
        }

        // Scheduled post-launch excited bark
        if (_launchTaiganBarkPending)
        {
            _launchTaiganBarkTimer -= dt;
            if (_launchTaiganBarkTimer <= 0f)
            {
                _launchTaiganBarkPending = false;
                TryTriggerTaiganBark(0.95f);
            }
        }
        else if (Time.time - _lastTaiganBarkTime >= audioConfig.minSecondsBetweenTaiganBarks)
        {
            // Rare organic mid-race bark (strictly >= 34s apart — zero constant barking!)
            TryTriggerTaiganBark(0.70f);
        }

        Transform wT = taiganManager.whiteTaigan != null ? taiganManager.whiteTaigan.rootTransform : null;
        if (wT != null && !taiganManager.whiteTaigan.HasFinished && audioConfig.taiganRunningPantClip != null)
        {
            float dist = Vector3.Distance(camPos, wT.position);
            if (_taiganPantSource != null) _taiganPantSource.transform.position = wT.position;
            float atten = 1f - Mathf.InverseLerp(4.0f, audioConfig.taiganPantMaxDistance, dist);
            currentTaiganPantVolume = Mathf.Clamp01(audioConfig.taiganPantMaxVolume * atten * master);
            UpdateLoopSource(_taiganPantSource, audioConfig.taiganRunningPantClip, currentTaiganPantVolume, 1.02f);
        }
        else
        {
            currentTaiganPantVolume = 0f;
            UpdateLoopSource(_taiganPantSource, null, 0f, 1f);
        }
    }

    private void UpdateEagleAudio(RaceFlowState state, Vector3 camPos, float master)
    {
        if (eagleManager == null || (state != RaceFlowState.Racing && state != RaceFlowState.Finished))
            return;

        CheckSingleEagleAudio(eagleManager.eagleWest, ref _westWasAirborne, camPos);
        CheckSingleEagleAudio(eagleManager.eagleEast, ref _eastWasAirborne, camPos);
    }

    private void CheckSingleEagleAudio(KyrgyzEagleFlightManager.EagleFlightSlot slot, ref bool wasAirborne, Vector3 camPos)
    {
        if (slot == null || slot.eagleBody == null) return;

        bool airborne = slot.FlightState != EagleFlightState.Perched;
        float dist = Vector3.Distance(camPos, slot.eagleBody.position);

        // Rare majestic eagle call right on Takeoff lift-off (strictly cooldown-gated!)
        if (airborne && !wasAirborne)
        {
            wasAirborne = true;
            if (audioConfig.eagleCallClip != null && Time.time - _lastEagleCallTime >= audioConfig.minSecondsBetweenEagleCalls)
            {
                _lastEagleCallTime = Time.time;
                eagleCallsTriggered++;
                PlayPooledOneShot(audioConfig.eagleCallClip, audioConfig.eagleCallVolume, 0.96f + NextFloat01() * 0.08f);
            }
        }
        else if (!airborne)
        {
            wasAirborne = false;
        }

        // Rare aerial call once upon FinishingPass above Finish Gate
        if (!_finishEagleCallFired && slot.FlightState == EagleFlightState.FinishingPass
            && audioConfig.eagleCallClip != null && Time.time - _lastEagleCallTime >= 15.0f)
        {
            _finishEagleCallFired = true;
            _lastEagleCallTime = Time.time;
            eagleCallsTriggered++;
            PlayPooledOneShot(audioConfig.eagleCallClip, audioConfig.eagleCallVolume * 0.85f, 1.02f);
        }

        // Wing flapping whoosh: ONLY plays when eagle is airborne AND actively flapping within audible sky range!
        if (airborne && slot.IsFlappingNow && dist <= audioConfig.eagleMaxAudibleDistance
            && audioConfig.eagleWingFlapClip != null
            && Time.time - _lastEagleFlapTime >= audioConfig.minSecondsBetweenEagleFlaps)
        {
            _lastEagleFlapTime = Time.time;
            eagleFlapsTriggered++;
            float atten = 1f - Mathf.InverseLerp(12.0f, audioConfig.eagleMaxAudibleDistance, dist);
            float vol = audioConfig.eagleFlapMaxVolume * Mathf.Clamp(atten, 0.25f, 1.0f);
            PlayPooledOneShot(audioConfig.eagleWingFlapClip, vol, 0.88f + NextFloat01() * 0.16f);
        }
    }

    private void UpdateNearestKazanPosition(Vector3 camPos)
    {
        float bestSq = float.MaxValue;
        Transform best = null;
        for (int i = 0; i < trackedKazanTransforms.Count; i++)
        {
            var t = trackedKazanTransforms[i];
            if (t == null || !t.gameObject.activeInHierarchy) continue;
            float dSq = (t.position - camPos).sqrMagnitude;
            if (dSq < bestSq)
            {
                bestSq = dSq;
                best = t;
            }
        }

        if (best != null)
        {
            nearestKazanDistance = Mathf.Sqrt(bestSq);
            nearestKazanName = best.name;
            if (_kazanSource != null)
                _kazanSource.transform.position = best.position + Vector3.up * 0.6f;
        }
        else
        {
            nearestKazanDistance = 9999f;
            nearestKazanName = "None";
        }
    }

    private static void UpdateLoopSource(AudioSource src, AudioClip clip, float targetVol, float pitch)
    {
        if (src == null) return;
        if (clip == null)
        {
            if (src.isPlaying) src.Stop();
            src.volume = 0f;
            return;
        }
        if (src.clip != clip) src.clip = clip;
        src.volume = targetVol;
        src.pitch = Mathf.Clamp(pitch, 0.80f, 1.25f);
        if (targetVol > 0.002f && !src.isPlaying) src.Play();
        else if (targetVol <= 0.002f && src.isPlaying) src.Stop();
    }

    private void CountPlayingSources()
    {
        int cnt = 0;
        if (_musicSource != null && _musicSource.isPlaying) cnt++;
        if (_windSource != null && _windSource.isPlaying) cnt++;
        if (_crowdSource != null && _crowdSource.isPlaying) cnt++;
        if (_kazanSource != null && _kazanSource.isPlaying) cnt++;
        if (_taiganPantSource != null && _taiganPantSource.isPlaying) cnt++;
        if (_oneShotPool != null)
        {
            for (int i = 0; i < _oneShotPool.Length; i++)
                if (_oneShotPool[i] != null && _oneShotPool[i].isPlaying) cnt++;
        }
        activePlayingSources = cnt;
    }

    private static AudioClip PickIndexedOrFirst(AudioClip[] arr, int idx)
    {
        if (arr == null || arr.Length == 0) return null;
        int clamped = Mathf.Clamp(idx, 0, arr.Length - 1);
        if (arr[clamped] != null) return arr[clamped];
        for (int i = 0; i < arr.Length; i++)
            if (arr[i] != null) return arr[i];
        return null;
    }

    private float NextFloat01()
    {
        _rngState = _rngState * 1664525u + 1013904223u;
        return (_rngState & 0x00FFFFFFu) / 16777216f;
    }
}
