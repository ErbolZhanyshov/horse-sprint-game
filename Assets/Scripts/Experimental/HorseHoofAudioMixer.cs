using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Phase 10 — Centralized mobile-friendly hoof audio mixer for all 10 horses.
///
/// Coordinates all 10 HorseHoofAudioControllers with ZERO per-frame heap allocations:
///   - Enforces maxSimultaneousHorseAudio (default: 4) so 10 horses never clip or become a wall of noise
///   - Attenuates smoothly by camera distance and subtly prioritizes the selected participant's horse
///   - Applies anti-clipping gain normalization (masterHoofVolume / sqrt(activeVoices))
///   - Automatically halts on Ready / Countdown / Finished, suspends on Pause, restores on Resume,
///     and resets cleanly via RaceFlowController.OnSessionReset
/// </summary>
[DisallowMultipleComponent]
public class HorseHoofAudioMixer : MonoBehaviour
{
    [Header("Configuration & References")]
    public HorseEffectsAudioConfig config;
    public RaceFlowController flowController;
    public TenHorseRaceCamera raceCamera;
    public TenHorseCompetitionHUD competitionHud;
    public List<HorseHoofAudioController> horseAudioControllers = new List<HorseHoofAudioController>();

    [Header("Runtime Mixing Telemetry (Read-Only)")]
    [SerializeField] private int activeVoiceCount;
    [SerializeField] private int movingHorseCount;
    [SerializeField] private bool hasHoofAudioAssets;
    [SerializeField] private RaceFlowState lastObservedFlowState = RaceFlowState.Ready;

    // Pre-allocated scratch buffers for zero-GC priority sorting (max 10 horses)
    private int[] _sortIndices = new int[16];
    private float[] _scores = new float[16];
    private float[] _distances = new float[16];
    private float[] _distFactors = new float[16];
    private bool[] _granted = new bool[16];
    private bool _wasPaused;

    public int ActiveVoiceCount => activeVoiceCount;
    public int MovingHorseCount => movingHorseCount;
    public int MaxAllowedVoices => config != null ? config.maxSimultaneousHorseAudio : 4;
    public bool HasHoofAudioAssets => config != null && config.HasHoofAudioClips;

    public int TotalScheduledStepsAcrossPack
    {
        get
        {
            int sum = 0;
            for (int i = 0; i < horseAudioControllers.Count; i++)
            {
                if (horseAudioControllers[i] != null)
                    sum += horseAudioControllers[i].ScheduledStepCount;
            }
            return sum;
        }
    }

    void Awake()
    {
        if (flowController == null) flowController = GetComponent<RaceFlowController>();
        if (flowController == null) flowController = FindAnyObjectByType<RaceFlowController>();
        if (raceCamera == null) raceCamera = FindAnyObjectByType<TenHorseRaceCamera>();
        if (competitionHud == null) competitionHud = GetComponent<TenHorseCompetitionHUD>();
        if (competitionHud == null) competitionHud = FindAnyObjectByType<TenHorseCompetitionHUD>();

        if (horseAudioControllers.Count == 0)
            RefreshHorseList();

        EnsureScratchCapacity();
    }

    void OnEnable()
    {
        if (flowController == null) flowController = FindAnyObjectByType<RaceFlowController>();
        if (flowController != null)
        {
            flowController.OnSessionReset += HandleSessionReset;
            flowController.OnStateChanged += HandleFlowStateChanged;
        }
    }

    void OnDisable()
    {
        if (flowController != null)
        {
            flowController.OnSessionReset -= HandleSessionReset;
            flowController.OnStateChanged -= HandleFlowStateChanged;
        }
    }

    private void HandleFlowStateChanged(RaceFlowState previous, RaceFlowState next)
    {
        lastObservedFlowState = next;
        if (next == RaceFlowState.Paused)
        {
            activeVoiceCount = 0;
            movingHorseCount = 0;
            _wasPaused = true;
            for (int i = 0; i < horseAudioControllers.Count; i++)
                if (horseAudioControllers[i] != null) horseAudioControllers[i].SetPaused(true);
        }
        else if (next != RaceFlowState.Racing)
        {
            activeVoiceCount = 0;
            movingHorseCount = 0;
            _wasPaused = false;
            for (int i = 0; i < horseAudioControllers.Count; i++)
                if (horseAudioControllers[i] != null) horseAudioControllers[i].StopNonRacing();
        }
    }

    public void RefreshHorseList()
    {
        horseAudioControllers.Clear();
        var found = FindObjectsByType<HorseHoofAudioController>(FindObjectsSortMode.None);
        for (int i = 0; i < found.Length; i++)
            horseAudioControllers.Add(found[i]);
        horseAudioControllers.Sort((a, b) => a.HorseNumber.CompareTo(b.HorseNumber));
        EnsureScratchCapacity();
    }

    private void EnsureScratchCapacity()
    {
        int needed = Mathf.Max(16, horseAudioControllers.Count);
        if (_sortIndices.Length < needed)
        {
            _sortIndices = new int[needed];
            _scores = new float[needed];
            _distances = new float[needed];
            _distFactors = new float[needed];
            _granted = new bool[needed];
        }
    }

    private void HandleSessionReset()
    {
        _wasPaused = false;
        activeVoiceCount = 0;
        movingHorseCount = 0;
        for (int i = 0; i < horseAudioControllers.Count; i++)
        {
            if (horseAudioControllers[i] != null)
                horseAudioControllers[i].StopAndReset();
        }
    }

    void LateUpdate()
    {
        hasHoofAudioAssets = HasHoofAudioAssets;
        if (config == null || horseAudioControllers.Count == 0)
            return;

        EnsureScratchCapacity();
        RaceFlowState flowState = flowController != null ? flowController.CurrentState : RaceFlowState.Ready;
        lastObservedFlowState = flowState;

        // 1. Paused: cleanly suspend all audio sources and freeze stride clocks
        if (flowState == RaceFlowState.Paused)
        {
            if (!_wasPaused)
            {
                for (int i = 0; i < horseAudioControllers.Count; i++)
                {
                    if (horseAudioControllers[i] != null)
                        horseAudioControllers[i].SetPaused(true);
                }
                _wasPaused = true;
            }
            activeVoiceCount = 0;
            movingHorseCount = 0;
            return;
        }

        // 2. Resuming from Pause
        if (_wasPaused)
        {
            for (int i = 0; i < horseAudioControllers.Count; i++)
            {
                if (horseAudioControllers[i] != null)
                    horseAudioControllers[i].SetPaused(false);
            }
            _wasPaused = false;
        }

        // 3. Ready / Countdown / Finished: silence all hoof audio cleanly
        if (flowState != RaceFlowState.Racing)
        {
            activeVoiceCount = 0;
            movingHorseCount = 0;
            for (int i = 0; i < horseAudioControllers.Count; i++)
            {
                if (horseAudioControllers[i] != null)
                    horseAudioControllers[i].StopNonRacing();
            }
            return;
        }

        // 4. Racing: rank moving horses by camera proximity + selected participant clarity boost
        Transform camTransform = raceCamera != null
            ? raceCamera.transform
            : (Camera.main != null ? Camera.main.transform : null);
        Vector3 camPos = camTransform != null ? camTransform.position : Vector3.zero;
        int selectedHorse = competitionHud != null ? competitionHud.GetSelectedHorseNumber() : -1;

        int count = horseAudioControllers.Count;
        int moving = 0;
        float minD = Mathf.Max(0.5f, config.minAudibleDistance);
        float maxD = Mathf.Max(minD + 1f, config.maxAudibleDistance);

        for (int i = 0; i < count; i++)
        {
            _sortIndices[i] = i;
            _granted[i] = false;
            var ctrl = horseAudioControllers[i];
            if (ctrl == null || !ctrl.IsActivelyGalloping)
            {
                _scores[i] = -1f;
                _distances[i] = maxD;
                _distFactors[i] = 0f;
                continue;
            }

            moving++;
            float dist = camTransform != null ? Vector3.Distance(camPos, ctrl.transform.position) : minD;
            float linearAtten = 1f - Mathf.InverseLerp(minD, maxD, dist);
            float smoothAtten = linearAtten * linearAtten; // Smooth quadratic rolloff
            float priorityBoost = (ctrl.HorseNumber == selectedHorse) ? config.selectedHorsePriorityBoost : 1.0f;

            _distances[i] = dist;
            _distFactors[i] = smoothAtten;
            _scores[i] = smoothAtten * priorityBoost;
        }

        // Zero-allocation insertion sort descending by priority score
        for (int i = 1; i < count; i++)
        {
            int keyIdx = _sortIndices[i];
            float keyScore = _scores[keyIdx];
            int j = i - 1;
            while (j >= 0 && _scores[_sortIndices[j]] < keyScore)
            {
                _sortIndices[j + 1] = _sortIndices[j];
                j--;
            }
            _sortIndices[j + 1] = keyIdx;
        }

        int maxVoices = Mathf.Clamp(config.maxSimultaneousHorseAudio, 1, 10);
        int grantedCount = 0;
        for (int k = 0; k < count && grantedCount < maxVoices; k++)
        {
            int idx = _sortIndices[k];
            if (_scores[idx] > 0.001f)
            {
                _granted[idx] = true;
                grantedCount++;
            }
        }

        // Anti-clipping gain normalization across simultaneously active voices
        float normGain = config.masterHoofVolume / Mathf.Sqrt(Mathf.Max(1, grantedCount));
        float dt = Time.deltaTime;

        for (int i = 0; i < count; i++)
        {
            var ctrl = horseAudioControllers[i];
            if (ctrl == null) continue;

            float vol = _granted[i] ? Mathf.Clamp01(normGain * _distFactors[i]) : 0f;
            ctrl.TickRacingAudio(dt, _granted[i], vol, _distances[i]);
        }

        movingHorseCount = moving;
        activeVoiceCount = grantedCount;
    }
}
