using System;
using System.Collections.Generic;

/// <summary>
/// Lifecycle state of QuestionRoundManager.
/// </summary>
public enum QuestionRoundState
{
    Idle = 0,
    Active = 1,
    Paused = 2,
    Ended = 3,
    Completed = 4
}

/// <summary>
/// Answer state for a single actor (individual student or team) within the current round.
/// </summary>
public enum ActorAnswerStatus
{
    Pending = 0,
    AnsweredCorrect = 1,
    AnsweredIncorrect = 2,
    TimedOut = 3
}

/// <summary>
/// Reason why a submitted answer was rejected without applying rewards/penalties.
/// </summary>
public enum AnswerRejectionReason
{
    None = 0,
    NoActiveRound = 1,
    RoundPaused = 2,
    UnknownActor = 3,
    DuplicateAnswer = 4,
    InvalidOptionIndex = 5,
    QuestionMismatch = 6
}

/// <summary>
/// Why a question round concluded.
/// </summary>
public enum RoundEndReason
{
    AllActorsAnswered = 0,
    TimedOut = 1,
    ManualEnd = 2,
    RaceEnded = 3
}

/// <summary>
/// Per-actor question assignment for one active round.
/// </summary>
[Serializable]
public class ActorQuestionAssignment
{
    public int roundIndex;
    public string actorId;
    public string displayName;
    public int horseNumber;
    public bool isTeam;
    public QuestionData question;
    public ActorAnswerStatus status = ActorAnswerStatus.Pending;
    public int selectedOptionIndex = -1;
    public float responseTimeSeconds = -1f;
    public int pointsAwarded = 0;

    public bool HasCompleted => status != ActorAnswerStatus.Pending;
}

/// <summary>
/// Result of validating and recording a single actor's answer submission.
/// </summary>
[Serializable]
public struct QuestionAnswerResult
{
    public bool accepted;
    public AnswerRejectionReason rejectionReason;
    public int roundIndex;
    public string actorId;
    public string displayName;
    public int horseNumber;
    public bool isTeam;
    public string questionId;
    public int selectedOptionIndex;
    public int correctOptionIndex;
    public ActorAnswerStatus status;
    public int pointsAwarded;
    public float responseTimeSeconds;
    public string sourceId;

    public bool IsCorrect => accepted && status == ActorAnswerStatus.AnsweredCorrect;
    public bool IsIncorrect => accepted && status == ActorAnswerStatus.AnsweredIncorrect;
}

/// <summary>
/// Event payload emitted when an actor fails to answer before a round's time limit expires.
/// </summary>
[Serializable]
public struct QuestionTimeoutResult
{
    public int roundIndex;
    public string actorId;
    public string displayName;
    public int horseNumber;
    public bool isTeam;
    public string questionId;
    public float timeLimitSeconds;
}

/// <summary>
/// Summary snapshot produced whenever a question round ends.
/// </summary>
[Serializable]
public class QuestionRoundSummary
{
    public int roundIndex;
    public RoundEndReason endReason;
    public float elapsedSeconds;
    public float timeLimitSeconds;
    public bool isStrictlyBalanced;
    public List<ActorQuestionAssignment> assignments = new List<ActorQuestionAssignment>();

    public int CorrectCount
    {
        get
        {
            int c = 0;
            for (int i = 0; i < assignments.Count; i++)
                if (assignments[i].status == ActorAnswerStatus.AnsweredCorrect) c++;
            return c;
        }
    }

    public int IncorrectCount
    {
        get
        {
            int c = 0;
            for (int i = 0; i < assignments.Count; i++)
                if (assignments[i].status == ActorAnswerStatus.AnsweredIncorrect) c++;
            return c;
        }
    }

    public int TimedOutCount
    {
        get
        {
            int c = 0;
            for (int i = 0; i < assignments.Count; i++)
                if (assignments[i].status == ActorAnswerStatus.TimedOut) c++;
            return c;
        }
    }
}

/// <summary>
/// Output of an IQuestionDistributor when preparing a round's assignments.
/// </summary>
public class RoundDistributionPlan
{
    public int roundIndex;
    public bool isStrictlyBalanced;
    public string balanceNote = "";
    public List<ActorQuestionAssignment> assignments = new List<ActorQuestionAssignment>();
}
