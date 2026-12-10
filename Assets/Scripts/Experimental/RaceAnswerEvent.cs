using System;

/// <summary>
/// Centralized Phase 5 race session lifecycle states.
/// </summary>
public enum RaceFlowState
{
    Ready = 0,
    Countdown = 1,
    Racing = 2,
    Paused = 3,
    Finished = 4
}

/// <summary>
/// Outcome of a student answer event (local simulation now; future Flutter/backend events later).
/// </summary>
public enum RaceAnswerOutcome
{
    Correct = 0,
    Incorrect = 1
}

/// <summary>
/// Visual and simulation speed state for an individual race horse.
/// </summary>
public enum HorseSpeedState
{
    Normal = 0,
    Boost = 1,
    Slow = 2
}

/// <summary>
/// Backend-agnostic event payload for external or local answer triggers.
/// horseNumber is 1-based (1..10) matching Lane 1..10.
/// </summary>
[Serializable]
public struct RaceAnswerEvent
{
    public int horseNumber;
    public RaceAnswerOutcome outcome;
    public string sourceId;

    public RaceAnswerEvent(int horseNumber, RaceAnswerOutcome outcome, string sourceId = "LocalSim")
    {
        this.horseNumber = horseNumber;
        this.outcome = outcome;
        this.sourceId = sourceId;
    }
}

/// <summary>
/// Record capturing an individual horse's final finish result.
/// </summary>
[Serializable]
public class HorseFinishRecord
{
    public int rank;
    public int horseNumber;
    public string laneLabel;
    public float finishTime;
    public float finalDistance;
}

/// <summary>
/// Real-time dynamic ranking snapshot for one horse during an active or completed race.
/// </summary>
[Serializable]
public struct LiveHorseStanding
{
    public int liveRank;
    public int horseNumber;
    public string laneLabel;
    public float distanceTraveled;
    public float progress01;
    public float currentSpeed;
    public float speedMultiplier;
    public HorseSpeedState speedState;
    public float stateTimeRemaining;
    public bool hasFinished;
    public float finishTime;
}

/// <summary>
/// Contract for student answer speed events (local simulator now; future Flutter/backend adapter later).
/// </summary>
public interface IRaceEventReceiver
{
    bool SubmitAnswerEvent(RaceAnswerEvent answerEvent);
    bool TriggerCorrectAnswer(int horseNumber);
    bool TriggerIncorrectAnswer(int horseNumber);
}

/// <summary>
/// Contract for external or UI-driven race flow commands (start, pause, resume, reset).
/// Ready for future Flutter/backend session orchestration without networking dependencies.
/// </summary>
public interface IRaceFlowReceiver
{
    bool RequestStartCountdown();
    bool RequestPause();
    bool RequestResume();
    bool RequestTogglePause();
    void RequestReset();
}
