using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Phase 21 — Centralized Game Mode Controller bridging the two finalized Kyrgyz At Chabysh formats
/// onto the single existing 10-horse racing architecture without duplicating any race logic:
///
///   1. MobileIndividualRace (Format 1):
///      - Up to 10 individual student horses (1 per smartphone player)
///      - Shared question per round; questions & answer buttons hidden on the teacher's display board
///
///   2. InteractiveBoardTeamRace (Format 2):
///      - 2 or 3 teams (1 horse per team) running on the exact same 2 km track & race engine
///      - Race + distinct balanced per-team questions shown together on the interactive board
/// </summary>
[DisallowMultipleComponent]
public class RaceGameModeController : MonoBehaviour
{
    [Header("Existing Race System References (Auto-Resolved)")]
    public TenHorseRaceManager raceManager;
    public RaceFlowController flowController;
    public RaceParticipantManager participantManager;

    [Header("Active Game Mode Configuration")]
    public RaceGameModeConfig activeConfig = RaceGameModeConfig.CreateMobileIndividualPreset(10, 15);

    [Header("Startup Behavior")]
    [Tooltip("Applies activeConfig automatically on Start when in Ready state.")]
    public bool applyConfigOnStart = true;
    [Tooltip("Auto-discovers scene race systems when references are unassigned (set false in isolated EditMode unit tests).")]
    public bool autoResolveSceneReferences = true;

    public event Action<RaceGameModeConfig> OnGameModeChanged;
    public event Action<IReadOnlyList<RaceCompetitorSlot>> OnActiveCompetitorsChanged;

    private readonly List<RaceCompetitorSlot> _activeCompetitors = new List<RaceCompetitorSlot>(10);
    private readonly Dictionary<string, RaceCompetitorSlot> _competitorById = new Dictionary<string, RaceCompetitorSlot>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<int, RaceCompetitorSlot> _competitorByHorse = new Dictionary<int, RaceCompetitorSlot>();
    private readonly Dictionary<string, RaceTeamDefinition> _teamById = new Dictionary<string, RaceTeamDefinition>(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _customTeamNames = new List<string>(3);

    public IReadOnlyList<string> CustomTeamNames => _customTeamNames;

    public RaceGameMode ActiveMode => activeConfig != null ? activeConfig.gameMode : RaceGameMode.MobileIndividualRace;
    public RaceGameModeConfig ActiveConfig => activeConfig;
    public bool ShowQuestionsOnMainDisplay => activeConfig != null && activeConfig.showQuestionsOnMainDisplay;
    public bool ShowAnswerButtonsOnMainDisplay => activeConfig != null && activeConfig.showAnswerButtonsOnMainDisplay;
    public QuestionPresentationMode PresentationMode => activeConfig != null ? activeConfig.questionPresentation : QuestionPresentationMode.HiddenOnDisplayBoard;
    public QuestionDistributionMode DistributionMode => activeConfig != null ? activeConfig.questionDistribution : QuestionDistributionMode.SharedQuestionAllPlayers;
    public IReadOnlyList<RaceCompetitorSlot> ActiveCompetitors => _activeCompetitors;

    void Awake()
    {
        ResolveReferences();
        EnsureValidConfig();
        RebuildCompetitorCache();
    }

    void OnEnable()
    {
        ResolveReferences();
        if (flowController != null)
            flowController.OnSessionReset += HandleSessionReset;
    }

    void OnDisable()
    {
        if (flowController != null)
            flowController.OnSessionReset -= HandleSessionReset;
    }

    void Start()
    {
        if (applyConfigOnStart)
            ApplyModeConfig(activeConfig, forceEvenIfNotReady: false);
    }

    public void ResolveReferences()
    {
        if (!autoResolveSceneReferences) return;
        if (raceManager == null) raceManager = GetComponent<TenHorseRaceManager>();
        if (raceManager == null) raceManager = FindAnyObjectByType<TenHorseRaceManager>();
        if (flowController == null) flowController = GetComponent<RaceFlowController>();
        if (flowController == null) flowController = FindAnyObjectByType<RaceFlowController>();
        if (participantManager == null) participantManager = GetComponent<RaceParticipantManager>();
        if (participantManager == null) participantManager = FindAnyObjectByType<RaceParticipantManager>();
    }

    private void HandleSessionReset()
    {
        ResetTeamStatistics();
    }

    private void EnsureValidConfig()
    {
        if (activeConfig == null)
            activeConfig = RaceGameModeConfig.CreateMobileIndividualPreset(10, 15);
        activeConfig.ValidateAndNormalize(out _);
    }

    /// <summary>
    /// Convenience switcher for Format 1: Mobile Multiplayer Individual Race.
    /// </summary>
    public bool ConfigureMobileIndividualRace(int playerCount = 10, int questionCount = 15, float defaultTimeLimitSeconds = 20f)
    {
        var preset = RaceGameModeConfig.CreateMobileIndividualPreset(playerCount, questionCount, defaultTimeLimitSeconds);
        return ApplyModeConfig(preset, forceEvenIfNotReady: false);
    }

    /// <summary>
    /// Convenience switcher for Format 2: Interactive Board Team Race (2 or 3 teams).
    /// Applies any stored custom team names automatically (or default names when none are set).
    /// </summary>
    public bool ConfigureInteractiveBoardTeamRace(
        int teamCount = 2,
        int questionCount = 15,
        float defaultTimeLimitSeconds = 25f,
        IReadOnlyList<string> customTeamNamesOverride = null)
    {
        var preset = RaceGameModeConfig.CreateInteractiveBoardTeamPreset(teamCount, questionCount, defaultTimeLimitSeconds);
        if (customTeamNamesOverride != null)
        {
            StoreCustomTeamNamesInternal(customTeamNamesOverride);
        }
        if (_customTeamNames.Count > 0)
        {
            preset.ApplyTeamNames(_customTeamNames);
        }
        return ApplyModeConfig(preset, forceEvenIfNotReady: false);
    }

    /// <summary>
    /// Phase 23 — Applies teacher-defined custom team names (e.g., Alparslanlar, Bozkurtlar, Kartallar).
    /// Preserves default names for any missing or empty slots and refreshes active UI/competitors immediately.
    /// </summary>
    public void ApplyCustomTeamNames(IReadOnlyList<string> teamNames)
    {
        StoreCustomTeamNamesInternal(teamNames);
        if (activeConfig != null && activeConfig.teams != null && activeConfig.teams.Count > 0)
        {
            activeConfig.ApplyTeamNames(_customTeamNames);
            RebuildCompetitorCache();
            OnGameModeChanged?.Invoke(activeConfig);
            OnActiveCompetitorsChanged?.Invoke(_activeCompetitors);
        }
    }

    /// <summary>
    /// Clears custom team names and restores default Kyrgyz team names (Ak Bars, Tulpar, Shumkar).
    /// </summary>
    public void ClearCustomTeamNames()
    {
        _customTeamNames.Clear();
        if (activeConfig != null && activeConfig.teams != null && activeConfig.teams.Count > 0)
        {
            activeConfig.ApplyTeamNames(null);
            RebuildCompetitorCache();
            OnGameModeChanged?.Invoke(activeConfig);
            OnActiveCompetitorsChanged?.Invoke(_activeCompetitors);
        }
    }

    private void StoreCustomTeamNamesInternal(IReadOnlyList<string> teamNames)
    {
        _customTeamNames.Clear();
        if (teamNames == null) return;
        int limit = Mathf.Min(teamNames.Count, RaceGameModeConfig.MaxTeamCount);
        for (int i = 0; i < limit; i++)
        {
            string cleaned = teamNames[i] != null ? teamNames[i].Trim() : string.Empty;
            _customTeamNames.Add(cleaned);
        }
    }

    /// <summary>
    /// Applies a validated RaceGameModeConfig to the existing race infrastructure.
    /// Only allowed when the race is in Ready state (unless forceEvenIfNotReady is true).
    /// </summary>
    public bool ApplyModeConfig(RaceGameModeConfig config, bool forceEvenIfNotReady = false)
    {
        if (config == null)
        {
            Debug.LogWarning("[GameMode] Rejected null RaceGameModeConfig.");
            return false;
        }

        ResolveReferences();

        bool isReady = flowController != null
            ? flowController.CurrentState == RaceFlowState.Ready
            : (raceManager == null || raceManager.currentState == TenHorseRaceManager.RaceState.Ready);

        if (!isReady && !forceEvenIfNotReady)
        {
            Debug.LogWarning("[GameMode] Cannot switch game mode while a race is active/paused/finished. Reset to Ready first.");
            return false;
        }

        var normalized = config.Clone();
        normalized.ValidateAndNormalize(out string validationWarning);
        if (!string.IsNullOrEmpty(validationWarning))
            Debug.LogWarning($"[GameMode] Normalized config: {validationWarning}");

        activeConfig = normalized;

        // 1. Adapt the existing shared TenHorseRaceManager (zero duplicated race logic!)
        if (raceManager != null)
        {
            raceManager.ConfigureQuestionCount(activeConfig.configuredQuestionCount, applyImmediatelyIfReady: true);
            List<int> activeHorses = activeConfig.GetActiveHorseNumbers();
            if (activeHorses.Count >= RaceGameModeConfig.MaxIndividualPlayers)
                raceManager.RestoreAllHorsesActive();
            else
                raceManager.SetActiveHorseNumbers(activeHorses);
        }

        // 2. Rebuild unified competitor mapping (Individual Students or Teams -> Horse 1..10)
        RebuildCompetitorCache();

        if (flowController != null)
            flowController.RefreshLiveStandings();

        Debug.Log($"[GameMode] Active mode applied: {activeConfig.gameMode} | Horses={activeConfig.ActiveHorseCount} | " +
                  $"Distribution={activeConfig.questionDistribution} | ShowQuestionsOnMainDisplay={activeConfig.showQuestionsOnMainDisplay}");

        OnGameModeChanged?.Invoke(activeConfig);
        OnActiveCompetitorsChanged?.Invoke(_activeCompetitors);
        return true;
    }

    public void RebuildCompetitorCache()
    {
        EnsureValidConfig();
        _activeCompetitors.Clear();
        _competitorById.Clear();
        _competitorByHorse.Clear();
        _teamById.Clear();

        if (activeConfig.gameMode == RaceGameMode.InteractiveBoardTeamRace)
        {
            for (int i = 0; i < activeConfig.teams.Count; i++)
            {
                var team = activeConfig.teams[i];
                if (team == null) continue;

                var slot = new RaceCompetitorSlot(
                    team.teamId,
                    team.teamName,
                    team.assignedHorseNumber,
                    isTeam: true,
                    accentColorHex: team.teamColorHex);

                _activeCompetitors.Add(slot);
                _competitorById[slot.actorId] = slot;
                _competitorByHorse[slot.assignedHorseNumber] = slot;
                _teamById[team.teamId] = team;
            }
            return;
        }

        // Format 1: MobileIndividualRace — reuse RaceParticipantManager roster when available
        int count = activeConfig.ActiveHorseCount;
        if (participantManager != null)
        {
            participantManager.EnsureTenParticipantsInitialized();
            var list = participantManager.Participants;
            for (int i = 0; i < list.Count && _activeCompetitors.Count < count; i++)
            {
                var p = list[i];
                if (p == null) continue;
                if (p.assignedHorseNumber < 1 || p.assignedHorseNumber > count)
                    continue;

                var slot = new RaceCompetitorSlot(
                    p.participantId,
                    p.displayName,
                    p.assignedHorseNumber,
                    isTeam: false);

                _activeCompetitors.Add(slot);
                _competitorById[slot.actorId] = slot;
                _competitorByHorse[slot.assignedHorseNumber] = slot;
            }
        }

        // Fallback if participantManager is absent (e.g., isolated unit tests)
        if (_activeCompetitors.Count == 0)
        {
            for (int h = 1; h <= count; h++)
            {
                var slot = new RaceCompetitorSlot(
                    $"STU-{h:00}",
                    $"Student {h}",
                    h,
                    isTeam: false);

                _activeCompetitors.Add(slot);
                _competitorById[slot.actorId] = slot;
                _competitorByHorse[slot.assignedHorseNumber] = slot;
            }
        }
    }

    public bool TryGetCompetitorById(string actorId, out RaceCompetitorSlot slot)
    {
        if (string.IsNullOrEmpty(actorId))
        {
            slot = default;
            return false;
        }
        return _competitorById.TryGetValue(actorId, out slot);
    }

    public bool TryGetCompetitorForHorse(int horseNumber, out RaceCompetitorSlot slot)
    {
        return _competitorByHorse.TryGetValue(horseNumber, out slot);
    }

    public bool TryGetHorseNumberForActor(string actorId, out int horseNumber)
    {
        if (TryGetCompetitorById(actorId, out var slot))
        {
            horseNumber = slot.assignedHorseNumber;
            return true;
        }
        horseNumber = 0;
        return false;
    }

    public RaceTeamDefinition GetTeamById(string teamId)
    {
        if (string.IsNullOrEmpty(teamId)) return null;
        return _teamById.TryGetValue(teamId, out var team) ? team : null;
    }

    public string GetDisplayNameForHorse(int horseNumber)
    {
        if (_competitorByHorse.TryGetValue(horseNumber, out var slot))
            return slot.displayName;

        if (participantManager != null)
        {
            var p = participantManager.GetParticipantForHorse(horseNumber);
            if (p != null) return p.displayName;
        }

        return $"Horse {horseNumber:00}";
    }

    public void RecordTeamOutcome(string teamId, bool isCorrect, bool isTimeout, int pointsAwarded)
    {
        var team = GetTeamById(teamId);
        if (team == null) return;

        if (isTimeout)
            team.timeoutCount++;
        else if (isCorrect)
        {
            team.correctAnswers++;
            team.totalPoints += Mathf.Max(0, pointsAwarded);
        }
        else
            team.incorrectAnswers++;
    }

    public void ResetTeamStatistics()
    {
        if (activeConfig == null || activeConfig.teams == null) return;
        for (int i = 0; i < activeConfig.teams.Count; i++)
        {
            if (activeConfig.teams[i] != null)
                activeConfig.teams[i].ResetStatistics();
        }
    }
}
