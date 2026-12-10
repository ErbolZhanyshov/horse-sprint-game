using System;

/// <summary>
/// Simulated connection status for local testing now; maps directly to live student
/// connection states when Flutter/backend integration is added in a later phase.
/// </summary>
public enum ParticipantConnectionStatus
{
    Simulated = 0,
    Connected = 1,
    Disconnected = 2
}

/// <summary>
/// UI-independent data model representing one student participant in the 10-horse race.
/// </summary>
[Serializable]
public class RaceParticipant
{
    public string participantId;
    public string displayName;
    public int assignedHorseNumber; // strictly 1..10
    public ParticipantConnectionStatus connectionStatus = ParticipantConnectionStatus.Simulated;

    public int correctAnswers;
    public int incorrectAnswers;

    public int TotalAnswers => correctAnswers + incorrectAnswers;

    public float AccuracyPercent => TotalAnswers > 0
        ? (correctAnswers * 100f) / TotalAnswers
        : 0f;

    public void ResetStatistics()
    {
        correctAnswers = 0;
        incorrectAnswers = 0;
    }
}

/// <summary>
/// Future-compatible submission payload representing an answer from a participant.
/// Designed so a future Flutter/backend bridge can construct and submit this directly
/// without coupling to Unity UI or horse movement internals.
/// </summary>
[Serializable]
public struct ParticipantAnswerSubmission
{
    public string participantId;
    public string displayName;
    public int assignedHorseNumber;
    public RaceAnswerOutcome outcome;
    public long timestampUtcMs;

    public ParticipantAnswerSubmission(
        string participantId,
        RaceAnswerOutcome outcome,
        string displayName = "",
        int assignedHorseNumber = 0)
    {
        this.participantId = participantId;
        this.displayName = displayName;
        this.assignedHorseNumber = assignedHorseNumber;
        this.outcome = outcome;
        this.timestampUtcMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    }
}

/// <summary>
/// UI-independent contract for participant answer submissions (local simulator now;
/// future Flutter/backend adapter later).
/// </summary>
public interface IParticipantEventReceiver
{
    bool SubmitParticipantAnswer(ParticipantAnswerSubmission submission);
    bool SimulateCorrectAnswer(string participantId);
    bool SimulateIncorrectAnswer(string participantId);
}
