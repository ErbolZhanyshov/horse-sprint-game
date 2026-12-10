using System;
using System.Collections.Generic;

/// <summary>
/// Phase 23 — Transport-agnostic contract for future Flutter <-> Unity communication.
/// Keeps the game decoupled from any specific embedding/messaging library (e.g. flutter_unity_widget,
/// platform channels, local IPC, or future network transport).
/// </summary>
public interface IFlutterBridgeTransport
{
    bool IsConnected { get; }
    event Action<string> OnIncomingMessageJson;
    void SendToFlutter(string messageJson);
}

/// <summary>
/// Deterministic offline mock transport for automated testing and local Flutter bridge simulation.
/// Captures all outgoing Unity -> Flutter messages and injects simulated Flutter -> Unity commands.
/// </summary>
public sealed class MockFlutterBridgeTransport : IFlutterBridgeTransport
{
    private readonly List<string> _outgoingMessages = new List<string>();

    public bool IsConnected { get; set; } = true;
    public event Action<string> OnIncomingMessageJson;

    public IReadOnlyList<string> OutgoingMessages => _outgoingMessages;
    public string LastOutgoingMessageJson => _outgoingMessages.Count > 0
        ? _outgoingMessages[_outgoingMessages.Count - 1]
        : string.Empty;

    public void SendToFlutter(string messageJson)
    {
        if (!IsConnected || string.IsNullOrEmpty(messageJson)) return;
        _outgoingMessages.Add(messageJson);
    }

    public void SimulateIncomingFromFlutter(string messageJson)
    {
        if (!IsConnected) return;
        OnIncomingMessageJson?.Invoke(messageJson);
    }

    public void ClearOutgoing()
    {
        _outgoingMessages.Clear();
    }
}

/// <summary>
/// Standard camelCase envelope for incoming Flutter -> Unity JSON commands.
/// </summary>
[Serializable]
public class FlutterBridgeRequestEnvelope
{
    public int schemaVersion = ExternalQuestionBankPackage.CurrentSchemaVersion;
    public string requestId = "";
    public string command = "";
    public string payloadJson = "";
}

/// <summary>
/// Standard camelCase envelope for outgoing Unity -> Flutter JSON acknowledgements, errors, and lifecycle events.
/// </summary>
[Serializable]
public class FlutterBridgeOutgoingEnvelope
{
    public int schemaVersion = ExternalQuestionBankPackage.CurrentSchemaVersion;
    public string requestId = "";
    public string eventType = "";
    public bool success = true;
    public string message = "";
    public List<string> errors = new List<string>();
    public List<string> warnings = new List<string>();
    public string payloadJson = "";
}

[Serializable]
public class FlutterImportAckPayload
{
    public string bankId = "";
    public string title = "";
    public int questionCount;
    public string activeGameMode = "";
    public int activeHorseCount;
}

[Serializable]
public class FlutterSelectBankPayload
{
    public string bankId = "";
    public bool applyMetadataNames = true;
}

[Serializable]
public class FlutterModeConfigPayload
{
    public string gameMode = "";
    public int teamCount = 2;
    public int playerCount = 10;
    public int configuredQuestionCount = 0;
    public float defaultRoundTimeLimitSeconds = 0f;
    public bool timeoutAppliesPenalty = true;
}

[Serializable]
public class FlutterNamesPayload
{
    public List<string> names = new List<string>();
}

[Serializable]
public class FlutterGameStateEventPayload
{
    public string previousState = "";
    public string currentState = "";
    public string gameMode = "";
    public int activeHorseCount;
    public string activeBankId = "";
}

[Serializable]
public class FlutterRaceStandingEntry
{
    public int rank;
    public string actorId = "";
    public string displayName = "";
    public int horseNumber;
    public bool isTeam;
    public float finishTimeSeconds;
    public int correctAnswers;
    public int incorrectAnswers;
    public int timeoutCount;
    public int totalPoints;
}

[Serializable]
public class FlutterRaceResultsPayload
{
    public string gameMode = "";
    public string bankId = "";
    public string winnerName = "";
    public int winnerHorseNumber;
    public float totalRaceTimeSeconds;
    public List<FlutterRaceStandingEntry> standings = new List<FlutterRaceStandingEntry>();
}

// ── Phase 25: Real-Time Individual Mobile Race Classroom Payloads ────────

[Serializable]
public class FlutterIndividualClassroomConfigPayload
{
    public string sessionId = "";
    public string joinCode = "";
    public string sessionTitle = "";
    public int playerCount = 1;
    public List<string> participantNames = new List<string>();
    public List<int> horseNumbers = new List<int>();
    public int configuredQuestionCount = 10;
    public float defaultRoundTimeLimitSeconds = 20f;
    public bool timeoutAppliesPenalty = true;
}

[Serializable]
public class FlutterClassroomHorseOutcomePayload
{
    public string eventId = "";
    public string sessionId = "";
    public string questionId = "";
    public int questionIndex;
    public string actorId = "";
    public string horseName = "";
    public int horseNumber;
    public string outcome = "correct"; // correct | incorrect | timeout
    public string unityEffect = "boost"; // boost | slow | none
    public int pointsAwarded;
    public int totalScore;
}

[Serializable]
public class FlutterRaceProgressHorseEntry
{
    public string actorId = "";
    public int horseNumber;
    public float progress01;
    public float distanceTraveled;
    public int liveRank;
    public bool hasFinished;
    public float finishTimeSeconds;
}

[Serializable]
public class FlutterRaceProgressPayload
{
    public string sessionId = "";
    public string raceState = "";
    public float raceTimerSeconds;
    public List<FlutterRaceProgressHorseEntry> horses = new List<FlutterRaceProgressHorseEntry>();
}

[Serializable]
public class FlutterIndividualRaceReadyPayload
{
    public string sessionId = "";
    public string joinCode = "";
    public string sceneName = "";
    public string gameMode = "";
    public string raceState = "";
    public int playerCount;
    public List<int> horseNumbers = new List<int>();
    public bool ready = true;
}

[Serializable]
public class FlutterIndividualCountdownPayload
{
    public string sessionId = "";
    public int remainingSeconds = 3;
    public int totalSeconds = 3;
}

[Serializable]
public class FlutterStartIndividualRacePayload
{
    public string sessionId = "";
}
