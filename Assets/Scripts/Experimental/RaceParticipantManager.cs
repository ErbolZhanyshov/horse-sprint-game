using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Phase 6 — Local Participant Registry, Strict 1:1 Horse Assignment System, Statistics Tracker,
/// and Answer Router for KyrgyzWorld_10Horse_Lineup_Test.unity.
///
/// Clean mapping: Participant -> Assigned Horse (1..10) -> RaceHorseLaneMover -> HorseLaneIdentity.
/// Zero participant logic is placed inside horse movement scripts, and zero boost/penalty math is duplicated;
/// all speed changes route through RaceFlowController / TenHorseRaceManager via RaceAnswerEvent.
/// </summary>
[DisallowMultipleComponent]
public class RaceParticipantManager : MonoBehaviour, IParticipantEventReceiver
{
    public const int ParticipantCount = 10;

    private static readonly string[] DefaultSampleNames =
    {
        "Aibek", "Aizada", "Nurlan", "Bermet", "Timur",
        "Aiperi", "Azamat", "Meerim", "Eldar", "Cholpon"
    };

    [Header("References")]
    public RaceFlowController flowController;
    public TenHorseRaceManager raceManager;

    [Header("Participants (10 Students, 1:1 Assigned to Horses 1..10)")]
    public List<RaceParticipant> participants = new List<RaceParticipant>();

    // Fast O(1) bidirectional lookup tables kept strictly in sync
    private readonly Dictionary<string, RaceParticipant> _byId = new Dictionary<string, RaceParticipant>();
    private readonly Dictionary<int, RaceParticipant> _byHorse = new Dictionary<int, RaceParticipant>();

    // Extensible events for HUD or future external integration
    public event Action OnAssignmentsChanged;
    public event Action<RaceParticipant, ParticipantAnswerSubmission> OnParticipantAnswerRecorded;
    public event Action OnStatisticsReset;

    public IReadOnlyList<RaceParticipant> Participants => participants;

    void Awake()
    {
        if (flowController == null) flowController = GetComponent<RaceFlowController>();
        if (flowController == null) flowController = FindAnyObjectByType<RaceFlowController>();
        if (raceManager == null) raceManager = GetComponent<TenHorseRaceManager>();
        if (raceManager == null) raceManager = FindAnyObjectByType<TenHorseRaceManager>();

        EnsureTenParticipantsInitialized();
        RebuildLookupAndValidate();
    }

    void OnEnable()
    {
        if (flowController != null)
            flowController.OnSessionReset += HandleSessionReset;
    }

    void OnDisable()
    {
        if (flowController != null)
            flowController.OnSessionReset -= HandleSessionReset;
    }

    private void HandleSessionReset()
    {
        ResetAllStatistics();
    }

    // ── Roster Initialization & Strict 1:1 Assignment Validation ─────────
    public void EnsureTenParticipantsInitialized()
    {
        if (participants == null)
            participants = new List<RaceParticipant>(ParticipantCount);

        if (participants.Count != ParticipantCount || !ValidateAssignments(out _))
        {
            participants.Clear();
            for (int i = 0; i < ParticipantCount; i++)
            {
                int num = i + 1;
                participants.Add(new RaceParticipant
                {
                    participantId = $"STU-{num:00}",
                    displayName = DefaultSampleNames[i],
                    assignedHorseNumber = num,
                    connectionStatus = ParticipantConnectionStatus.Simulated,
                    correctAnswers = 0,
                    incorrectAnswers = 0
                });
            }
        }

        RebuildLookupAndValidate();
    }

    public bool RebuildLookupAndValidate()
    {
        _byId.Clear();
        _byHorse.Clear();

        for (int i = 0; i < participants.Count; i++)
        {
            var p = participants[i];
            if (p == null) continue;
            if (!string.IsNullOrEmpty(p.participantId) && !_byId.ContainsKey(p.participantId))
                _byId[p.participantId] = p;
            if (p.assignedHorseNumber >= 1 && p.assignedHorseNumber <= ParticipantCount && !_byHorse.ContainsKey(p.assignedHorseNumber))
                _byHorse[p.assignedHorseNumber] = p;
        }

        bool valid = ValidateAssignments(out string err);
        if (!valid)
            Debug.LogError($"[Participants] Assignment validation failed: {err}");
        return valid;
    }

    /// <summary>
    /// Validates strict 1:1 Participant <-> Horse (1..10) bijection with unique IDs.
    /// </summary>
    public bool ValidateAssignments(out string error)
    {
        error = string.Empty;
        if (participants == null || participants.Count != ParticipantCount)
        {
            error = $"Expected {ParticipantCount} participants, found {(participants != null ? participants.Count : 0)}.";
            return false;
        }

        var seenIds = new HashSet<string>();
        var seenHorses = new HashSet<int>();

        for (int i = 0; i < participants.Count; i++)
        {
            var p = participants[i];
            if (p == null)
            {
                error = $"Participant at index {i} is null.";
                return false;
            }
            if (string.IsNullOrWhiteSpace(p.participantId))
            {
                error = $"Participant at index {i} has an empty participantId.";
                return false;
            }
            if (!seenIds.Add(p.participantId))
            {
                error = $"Duplicate participantId '{p.participantId}'.";
                return false;
            }
            if (p.assignedHorseNumber < 1 || p.assignedHorseNumber > ParticipantCount)
            {
                error = $"Participant '{p.participantId}' has invalid horse number {p.assignedHorseNumber} (must be 1..{ParticipantCount}).";
                return false;
            }
            if (!seenHorses.Add(p.assignedHorseNumber))
            {
                error = $"Duplicate horse assignment detected for Horse {p.assignedHorseNumber}.";
                return false;
            }
        }

        return seenHorses.Count == ParticipantCount;
    }

    // ── Queries (Participant <-> Horse <-> Lane) ─────────────────────────
    public RaceParticipant GetParticipantById(string participantId)
    {
        if (string.IsNullOrEmpty(participantId)) return null;
        if (_byId.Count == 0 && participants.Count > 0) RebuildLookupAndValidate();
        return _byId.TryGetValue(participantId, out var p) ? p : null;
    }

    public RaceParticipant GetParticipantByIndex(int oneBasedIndex)
    {
        int idx = oneBasedIndex - 1;
        if (idx >= 0 && idx < participants.Count)
            return participants[idx];
        return null;
    }

    public RaceParticipant GetParticipantForHorse(int horseNumber)
    {
        if (_byHorse.Count == 0 && participants.Count > 0) RebuildLookupAndValidate();
        return _byHorse.TryGetValue(horseNumber, out var p) ? p : null;
    }

    public RaceHorseLaneMover GetHorseMoverForParticipant(string participantId)
    {
        var p = GetParticipantById(participantId);
        if (p == null || raceManager == null) return null;
        return raceManager.GetHorseByNumber(p.assignedHorseNumber);
    }

    public HorseLaneIdentity GetLaneForParticipant(string participantId)
    {
        var mover = GetHorseMoverForParticipant(participantId);
        return mover != null ? mover.laneIdentity : null;
    }

    // ── Duplicate-Proof Horse Assignment Rearrangement ───────────────────
    /// <summary>
    /// Assigns the participant to targetHorseNumber (1..10).
    /// If another participant currently holds targetHorseNumber, atomically swaps their assignments
    /// so duplicate horse assignments are mathematically impossible.
    /// </summary>
    public bool AssignParticipantToHorse(string participantId, int targetHorseNumber)
    {
        if (targetHorseNumber < 1 || targetHorseNumber > ParticipantCount)
        {
            Debug.LogWarning($"[Participants] Rejected invalid horse number {targetHorseNumber} for '{participantId}'.");
            return false;
        }

        var participant = GetParticipantById(participantId);
        if (participant == null)
        {
            Debug.LogWarning($"[Participants] Participant '{participantId}' not found.");
            return false;
        }

        int previousHorse = participant.assignedHorseNumber;
        if (previousHorse == targetHorseNumber)
            return true;

        var occupant = GetParticipantForHorse(targetHorseNumber);
        participant.assignedHorseNumber = targetHorseNumber;
        if (occupant != null && occupant != participant)
            occupant.assignedHorseNumber = previousHorse;

        RebuildLookupAndValidate();

        Debug.Log(occupant != null
            ? $"[Participants] Reassigned {participant.displayName} ({participant.participantId}) -> Horse {targetHorseNumber} (swapped with {occupant.displayName} -> Horse {previousHorse})."
            : $"[Participants] Assigned {participant.displayName} ({participant.participantId}) -> Horse {targetHorseNumber}.");

        OnAssignmentsChanged?.Invoke();
        return true;
    }

    public bool SwapParticipantHorses(string participantIdA, string participantIdB)
    {
        var b = GetParticipantById(participantIdB);
        if (b == null) return false;
        return AssignParticipantToHorse(participantIdA, b.assignedHorseNumber);
    }

    public void ResetDefaultAssignments()
    {
        for (int i = 0; i < participants.Count; i++)
            participants[i].assignedHorseNumber = i + 1;

        RebuildLookupAndValidate();
        OnAssignmentsChanged?.Invoke();
        Debug.Log("[Participants] Restored default 1:1 assignments (P1->H1 .. P10->H10).");
    }

    /// <summary>
    /// Phase 23 — Applies external student names (up to 10) for Format 1 while preserving
    /// default names for any omitted or blank entries and keeping strict 1:1 horse assignments intact.
    /// </summary>
    public void ApplyCustomParticipantNames(IReadOnlyList<string> customNames)
    {
        EnsureTenParticipantsInitialized();
        for (int i = 0; i < participants.Count; i++)
        {
            string supplied = (customNames != null && i < customNames.Count && !string.IsNullOrWhiteSpace(customNames[i]))
                ? customNames[i].Trim()
                : null;
            participants[i].displayName = supplied ?? DefaultSampleNames[i % DefaultSampleNames.Length];
        }

        RebuildLookupAndValidate();
        OnAssignmentsChanged?.Invoke();
        Debug.Log($"[Participants] Updated participant display names (customCount={(customNames != null ? customNames.Count : 0)}).");
    }

    public void RestoreDefaultParticipantNames()
    {
        ApplyCustomParticipantNames(null);
    }

    // ── Answer Routing (Reuses Existing RaceAnswerEvent & Speed System) ──
    public bool SubmitParticipantAnswer(ParticipantAnswerSubmission submission)
    {
        var participant = GetParticipantById(submission.participantId);
        if (participant == null)
        {
            Debug.LogWarning($"[Participants] Cannot submit answer: unknown participantId '{submission.participantId}'.");
            return false;
        }

        int horseNum = participant.assignedHorseNumber;
        if (horseNum < 1 || horseNum > ParticipantCount)
        {
            Debug.LogError($"[Participants] Participant '{participant.participantId}' has invalid horse assignment {horseNum}.");
            return false;
        }

        // Route strictly through existing RaceFlowController / TenHorseRaceManager via RaceAnswerEvent
        var raceEvent = new RaceAnswerEvent(
            horseNum,
            submission.outcome,
            sourceId: $"Participant:{participant.participantId}");

        bool accepted = false;
        if (flowController != null)
            accepted = flowController.SubmitAnswerEvent(raceEvent);
        else if (raceManager != null)
            accepted = raceManager.SubmitAnswerEvent(raceEvent);

        if (!accepted)
        {
            // Blocked cleanly (e.g., Ready, Countdown, Paused, Finished, or horse already finished)
            return false;
        }

        // Update participant statistics immediately only when the race engine accepts the answer
        if (submission.outcome == RaceAnswerOutcome.Correct)
            participant.correctAnswers++;
        else
            participant.incorrectAnswers++;

        submission.displayName = participant.displayName;
        submission.assignedHorseNumber = horseNum;

        Debug.Log($"[Participants] {participant.displayName} ({participant.participantId} -> H{horseNum}) submitted {submission.outcome} | Stats: {participant.correctAnswers}C/{participant.incorrectAnswers}I ({participant.AccuracyPercent:F0}%)");
        OnParticipantAnswerRecorded?.Invoke(participant, submission);
        return true;
    }

    public bool SimulateCorrectAnswer(string participantId)
    {
        return SubmitParticipantAnswer(new ParticipantAnswerSubmission(participantId, RaceAnswerOutcome.Correct));
    }

    public bool SimulateIncorrectAnswer(string participantId)
    {
        return SubmitParticipantAnswer(new ParticipantAnswerSubmission(participantId, RaceAnswerOutcome.Incorrect));
    }

    public bool SimulateCorrectAnswerByIndex(int oneBasedParticipantIndex)
    {
        var p = GetParticipantByIndex(oneBasedParticipantIndex);
        return p != null && SimulateCorrectAnswer(p.participantId);
    }

    public bool SimulateIncorrectAnswerByIndex(int oneBasedParticipantIndex)
    {
        var p = GetParticipantByIndex(oneBasedParticipantIndex);
        return p != null && SimulateIncorrectAnswer(p.participantId);
    }

    // ── Statistics Reset ─────────────────────────────────────────────────
    public void ResetAllStatistics()
    {
        for (int i = 0; i < participants.Count; i++)
        {
            if (participants[i] != null)
                participants[i].ResetStatistics();
        }
        OnStatisticsReset?.Invoke();
        Debug.Log("[Participants] Reset all participant answer statistics to 0.");
    }
}
