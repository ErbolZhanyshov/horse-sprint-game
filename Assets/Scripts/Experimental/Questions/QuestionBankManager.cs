using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Phase 23 — Simple, Classroom-Friendly Question Bank Registry & Selector.
///
/// Manages:
///   1. Built-in sample question banks (Phase 22 24Q Interactive Board Bank + Phase 21 12Q Sample Bank)
///   2. Runtime-imported external JSON question banks (e.g., from Flutter)
///   3. Active bank selection before a race starts + preview summary (title & question count)
///   4. Pre-start validation for Format 1 (MobileIndividualRace) or Format 2 (2 or 3 teams)
///
/// Never breaks existing built-in banks when an invalid custom JSON import is rejected.
/// </summary>
[DisallowMultipleComponent]
public class QuestionBankManager : MonoBehaviour
{
    public const string BuiltInBoardBankId = "KYRGYZ-BOARD-TEAM-BANK-V1";
    public const string BuiltInSampleBankId = "KYRGYZ-AT-CHABYSH-SAMPLE-V1";

    [Header("References (Auto-Resolved)")]
    public RaceFlowController flowController;
    public RaceGameModeController gameModeController;
    public QuestionRoundManager questionRoundManager;
    public RaceParticipantManager participantManager;

    [Header("Runtime Active Bank (Read-Only)")]
    [SerializeField] private string activeBankId = "";
    [SerializeField] private string activeBankTitle = "";
    [SerializeField] private int activeBankQuestionCount = 0;

    public event Action<QuestionBankEntry> OnBankRegistered;
    public event Action<QuestionBankEntry> OnActiveBankChanged;
    public event Action<QuestionBankImportResult> OnExternalBankImportAttempted;

    private readonly List<QuestionBankEntry> _banks = new List<QuestionBankEntry>();
    private readonly Dictionary<string, QuestionBankEntry> _byId = new Dictionary<string, QuestionBankEntry>(StringComparer.OrdinalIgnoreCase);
    private bool _builtInsLoaded;

    public IReadOnlyList<QuestionBankEntry> RegisteredBanks => _banks;
    public string ActiveBankId => activeBankId;
    public string ActiveBankTitle => activeBankTitle;
    public int ActiveBankQuestionCount => activeBankQuestionCount;
    public QuestionBankEntry ActiveBank => !string.IsNullOrEmpty(activeBankId) && _byId.TryGetValue(activeBankId, out var e) ? e : null;

    void Awake()
    {
        ResolveReferences();
        EnsureBuiltInBanksLoaded();
    }

    public void ResolveReferences()
    {
        if (flowController == null) flowController = GetComponent<RaceFlowController>();
        if (flowController == null) flowController = FindAnyObjectByType<RaceFlowController>();
        if (gameModeController == null) gameModeController = GetComponent<RaceGameModeController>();
        if (gameModeController == null) gameModeController = FindAnyObjectByType<RaceGameModeController>();
        if (questionRoundManager == null) questionRoundManager = GetComponent<QuestionRoundManager>();
        if (questionRoundManager == null) questionRoundManager = FindAnyObjectByType<QuestionRoundManager>();
        if (participantManager == null) participantManager = GetComponent<RaceParticipantManager>();
        if (participantManager == null) participantManager = FindAnyObjectByType<RaceParticipantManager>();
    }

    /// <summary>
    /// Ensures the existing Phase 21 & Phase 22 sample banks are always available and preserved.
    /// </summary>
    public void EnsureBuiltInBanksLoaded()
    {
        if (_builtInsLoaded && _banks.Count > 0) return;
        _builtInsLoaded = true;

        // 1. Phase 22 Balanced 24-Question Interactive Board Bank
        if (QuestionBankLoader.TryLoadFromResources(InteractiveBoardSessionController.DefaultInteractiveBoardBankPath, out var boardBank, out _))
        {
            RegisterBuiltInBank(boardBank, "Kyrgyz Board Bank (Balanced)", hasMode: false, RaceGameMode.InteractiveBoardTeamRace, 0);
        }

        // 2. Phase 21 12-Question Sample Bank (Resources or built-in fallback)
        if (QuestionBankLoader.TryLoadFromResources(QuestionBankLoader.DefaultSampleResourcePath, out var sampleBank, out _))
        {
            RegisterBuiltInBank(sampleBank, "Kyrgyz Classic Sample", hasMode: false, RaceGameMode.MobileIndividualRace, 0);
        }
        else
        {
            RegisterBuiltInBank(QuestionBankLoader.CreateBuiltInSampleBank(), "Kyrgyz Classic Sample", hasMode: false, RaceGameMode.MobileIndividualRace, 0);
        }

        if (string.IsNullOrEmpty(activeBankId) && _banks.Count > 0)
        {
            SetActiveEntryInternal(_banks[0]);
        }
    }

    private void RegisterBuiltInBank(QuestionBankPayload payload, string friendlyTitle, bool hasMode, RaceGameMode mode, int teamCount)
    {
        if (payload == null || string.IsNullOrWhiteSpace(payload.bankId)) return;
        if (_byId.ContainsKey(payload.bankId)) return;

        var entry = new QuestionBankEntry
        {
            bankId = payload.bankId,
            title = !string.IsNullOrWhiteSpace(friendlyTitle) ? friendlyTitle : payload.title,
            sessionTitle = payload.title,
            isBuiltIn = true,
            questionCount = payload.questions != null ? payload.questions.Count : 0,
            hasRecommendedMode = hasMode,
            recommendedMode = mode,
            recommendedTeamCount = teamCount,
            payload = payload
        };

        _banks.Add(entry);
        _byId[entry.bankId] = entry;
    }

    /// <summary>
    /// Imports and validates an external Flutter-compatible JSON question bank at runtime.
    /// If invalid, safely rejects without altering existing banks or active selection.
    /// </summary>
    public QuestionBankImportResult ImportExternalJson(
        string json,
        bool selectAsActive = true,
        bool applyMetadataNamesIfSelected = true,
        RaceGameMode? expectedMode = null,
        int? expectedTeamCount = null)
    {
        EnsureBuiltInBanksLoaded();

        var result = ExternalQuestionBankImporter.ParseAndValidate(json, expectedMode, expectedTeamCount);
        OnExternalBankImportAttempted?.Invoke(result);

        if (!result.success)
        {
            Debug.LogWarning($"[QuestionBankManager] Rejected external JSON import ({result.errors.Count} error(s)): {(result.errors.Count > 0 ? result.errors[0] : "Unknown")}");
            return result;
        }

        var pkg = result.package;
        var entry = new QuestionBankEntry
        {
            bankId = result.bankId,
            title = result.title,
            sessionTitle = pkg.sessionTitle,
            isBuiltIn = false,
            questionCount = result.questionCount,
            hasRecommendedMode = result.hasTargetMode,
            recommendedMode = result.targetMode,
            recommendedTeamCount = result.targetTeamCount,
            customTeamNames = pkg.teamNames != null ? new List<string>(pkg.teamNames) : new List<string>(),
            customParticipantNames = pkg.participantNames != null ? new List<string>(pkg.participantNames) : new List<string>(),
            gameConfig = pkg.gameConfig,
            payload = result.payload
        };

        // Replace existing custom bank with same ID if re-imported (never overwrite built-in banks!)
        if (_byId.TryGetValue(entry.bankId, out var existing))
        {
            if (existing.isBuiltIn)
            {
                result.success = false;
                result.errors.Add($"Cannot overwrite built-in bankId '{entry.bankId}'. Use a unique custom bankId.");
                return result;
            }
            int idx = _banks.IndexOf(existing);
            if (idx >= 0) _banks[idx] = entry;
            _byId[entry.bankId] = entry;
        }
        else
        {
            _banks.Add(entry);
            _byId[entry.bankId] = entry;
        }

        OnBankRegistered?.Invoke(entry);
        Debug.Log($"[QuestionBankManager] Imported external bank '{entry.bankId}' ('{entry.title}', {entry.questionCount} questions).");

        if (selectAsActive && CanChangeSelection())
        {
            SetActiveEntryInternal(entry);
            if (applyMetadataNamesIfSelected)
                ApplyEntryMetadataIfPresent(entry);
        }

        return result;
    }

    public bool SelectActiveBank(string bankId, out string error, bool applyMetadataNames = false)
    {
        EnsureBuiltInBanksLoaded();
        error = string.Empty;

        if (!CanChangeSelection())
        {
            error = "Cannot switch question bank while a race is active. Reset to Ready first.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(bankId) || !_byId.TryGetValue(bankId.Trim(), out var entry))
        {
            error = $"Question bank '{bankId}' not found.";
            return false;
        }

        SetActiveEntryInternal(entry);
        if (applyMetadataNames)
            ApplyEntryMetadataIfPresent(entry);
        return true;
    }

    public bool CycleActiveBank(int delta = 1)
    {
        EnsureBuiltInBanksLoaded();
        if (!CanChangeSelection() || _banks.Count == 0) return false;

        int currentIdx = 0;
        for (int i = 0; i < _banks.Count; i++)
        {
            if (string.Equals(_banks[i].bankId, activeBankId, StringComparison.OrdinalIgnoreCase))
            {
                currentIdx = i;
                break;
            }
        }

        int nextIdx = (currentIdx + delta) % _banks.Count;
        if (nextIdx < 0) nextIdx += _banks.Count;

        var nextEntry = _banks[nextIdx];
        SetActiveEntryInternal(nextEntry);
        ApplyEntryMetadataIfPresent(nextEntry);
        return true;
    }

    public QuestionBankEntry GetBankById(string bankId)
    {
        EnsureBuiltInBanksLoaded();
        if (string.IsNullOrWhiteSpace(bankId)) return null;
        return _byId.TryGetValue(bankId.Trim(), out var e) ? e : null;
    }

    public QuestionBankPayload GetActivePayload()
    {
        EnsureBuiltInBanksLoaded();
        var active = ActiveBank;
        return active != null ? active.payload : QuestionBankLoader.CreateBuiltInSampleBank();
    }

    public bool ValidateActiveBankForMode(
        RaceGameMode mode,
        int teamCount,
        out List<string> errors,
        out List<string> warnings)
    {
        EnsureBuiltInBanksLoaded();
        float maxDelta = gameModeController != null && gameModeController.ActiveConfig != null
            ? gameModeController.ActiveConfig.maxTeamSolvingTimeDeltaSeconds
            : 2.0f;
        return ExternalQuestionBankImporter.ValidateBankForMode(GetActivePayload(), mode, teamCount, maxDelta, out errors, out warnings);
    }

    private void SetActiveEntryInternal(QuestionBankEntry entry)
    {
        if (entry == null) return;
        activeBankId = entry.bankId;
        activeBankTitle = entry.title;
        activeBankQuestionCount = entry.questionCount;

        if (questionRoundManager != null && entry.payload != null)
            questionRoundManager.SetQuestionBank(entry.payload);

        OnActiveBankChanged?.Invoke(entry);
    }

    private void ApplyEntryMetadataIfPresent(QuestionBankEntry entry)
    {
        if (entry == null) return;
        ResolveReferences();

        if (entry.customTeamNames != null && entry.customTeamNames.Count > 0 && gameModeController != null)
        {
            gameModeController.ApplyCustomTeamNames(entry.customTeamNames);
        }
        else if (entry.isBuiltIn && gameModeController != null)
        {
            // Restore clean default names when switching back to a built-in bank without custom names
            gameModeController.ClearCustomTeamNames();
        }

        if (entry.customParticipantNames != null && entry.customParticipantNames.Count > 0 && participantManager != null)
        {
            participantManager.ApplyCustomParticipantNames(entry.customParticipantNames);
        }
    }

    private bool CanChangeSelection()
    {
        if (flowController != null)
            return flowController.CurrentState == RaceFlowState.Ready;
        return true;
    }
}
