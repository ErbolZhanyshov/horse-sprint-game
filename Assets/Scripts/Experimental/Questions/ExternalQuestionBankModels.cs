using System;
using System.Collections.Generic;

/// <summary>
/// Phase 23 — Optional game pacing & mode configuration embedded inside an external
/// Flutter-exported JSON question bank package. Uses camelCase field names for clean JSON interop.
/// </summary>
[Serializable]
public class ExternalGameConfigPayload
{
    public int playerCount = 0;
    public int configuredQuestionCount = 0;
    public float defaultRoundTimeLimitSeconds = 0f;
    public bool timeoutAppliesPenalty = true;
    public float maxTeamSolvingTimeDeltaSeconds = 2.0f;
}

/// <summary>
/// Phase 23 — Stable, versioned (schemaVersion = 1) camelCase JSON contract for transferring
/// teacher-authored question banks and optional session configuration from Flutter into Unity.
///
/// Compatible with both:
///   - Format 1: gameMode = "MobileIndividualRace" (shared questions, optional participantNames[1..10])
///   - Format 2: gameMode = "InteractiveBoardTeamRace" (2 or 3 teams, distinct balanced questions, optional teamNames[2..3])
/// </summary>
[Serializable]
public class ExternalQuestionBankPackage
{
    public const int CurrentSchemaVersion = 1;

    public int schemaVersion = CurrentSchemaVersion;
    public string bankId = "";
    public string title = "";
    public string sessionTitle = "";
    public string language = "en";

    /// <summary>
    /// Optional target game mode: "MobileIndividualRace" or "InteractiveBoardTeamRace".
    /// Leave empty for a mode-agnostic question bank.
    /// </summary>
    public string gameMode = "";

    /// <summary>
    /// Number of teams (2 or 3) when gameMode is "InteractiveBoardTeamRace".
    /// </summary>
    public int teamCount = 0;

    /// <summary>
    /// Optional teacher-defined team names for Format 2 (e.g., ["Alparslanlar", "Bozkurtlar", "Kartallar"]).
    /// </summary>
    public List<string> teamNames = new List<string>();

    /// <summary>
    /// Optional student display names for Format 1 (up to 10 students mapped to Horses 1..10).
    /// </summary>
    public List<string> participantNames = new List<string>();

    /// <summary>
    /// Optional gameplay pacing configuration.
    /// </summary>
    public ExternalGameConfigPayload gameConfig = new ExternalGameConfigPayload();

    /// <summary>
    /// Educational questions validated against the Phase 21 QuestionData contract (2–4 options each).
    /// </summary>
    public List<QuestionData> questions = new List<QuestionData>();

    public string EffectiveTitle => !string.IsNullOrWhiteSpace(title)
        ? title.Trim()
        : (!string.IsNullOrWhiteSpace(sessionTitle) ? sessionTitle.Trim() : bankId);

    public QuestionBankPayload ToQuestionBankPayload()
    {
        var list = new List<QuestionData>(questions != null ? questions.Count : 0);
        if (questions != null)
        {
            for (int i = 0; i < questions.Count; i++)
            {
                if (questions[i] != null)
                    list.Add(questions[i].Clone());
            }
        }

        return new QuestionBankPayload
        {
            bankId = bankId,
            title = EffectiveTitle,
            language = string.IsNullOrWhiteSpace(language) ? "en" : language,
            schemaVersion = schemaVersion,
            questions = list
        };
    }

    public static bool TryParseGameMode(string rawMode, out RaceGameMode mode)
    {
        mode = RaceGameMode.MobileIndividualRace;
        if (string.IsNullOrWhiteSpace(rawMode))
            return false;

        string normalized = rawMode.Trim().Replace("_", "").Replace("-", "").Replace(" ", "").ToLowerInvariant();
        if (normalized == "mobileindividualrace" || normalized == "mobileindividual" || normalized == "format1" || normalized == "individual")
        {
            mode = RaceGameMode.MobileIndividualRace;
            return true;
        }
        if (normalized == "interactiveboardteamrace" || normalized == "interactiveboard" || normalized == "teamrace" || normalized == "format2" || normalized == "team")
        {
            mode = RaceGameMode.InteractiveBoardTeamRace;
            return true;
        }
        return false;
    }
}

/// <summary>
/// Structured outcome returned when importing and validating an external JSON question bank.
/// Never mutates active game state on failure.
/// </summary>
[Serializable]
public class QuestionBankImportResult
{
    public bool success;
    public string bankId = "";
    public string title = "";
    public int questionCount;
    public bool hasTargetMode;
    public RaceGameMode targetMode = RaceGameMode.MobileIndividualRace;
    public int targetTeamCount;
    public List<string> errors = new List<string>();
    public List<string> warnings = new List<string>();

    [NonSerialized] public ExternalQuestionBankPackage package;
    [NonSerialized] public QuestionBankPayload payload;
}

/// <summary>
/// Registry entry representing either a built-in or runtime-imported question bank available for teacher selection.
/// </summary>
[Serializable]
public class QuestionBankEntry
{
    public string bankId = "";
    public string title = "";
    public string sessionTitle = "";
    public bool isBuiltIn;
    public int questionCount;
    public bool hasRecommendedMode;
    public RaceGameMode recommendedMode = RaceGameMode.MobileIndividualRace;
    public int recommendedTeamCount;
    public List<string> customTeamNames = new List<string>();
    public List<string> customParticipantNames = new List<string>();
    public ExternalGameConfigPayload gameConfig;

    [NonSerialized] public QuestionBankPayload payload;

    public string DisplaySummary => $"{title} ({questionCount} Q)";
}
