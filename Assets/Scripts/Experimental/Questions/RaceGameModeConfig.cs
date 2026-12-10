using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Phase 21 — Official Kyrgyz At Chabysh educational race formats.
/// </summary>
public enum RaceGameMode
{
    /// <summary>
    /// Format 1: Students join on their own smartphones (up to 10 horses, 1 per student).
    /// All students receive the exact same question per round on their phones.
    /// The teacher's main display shows ONLY the cinematic race, positions, rankings, and events.
    /// </summary>
    MobileIndividualRace = 0,

    /// <summary>
    /// Format 2: Single interactive board with 2 or 3 teams (1 horse per team).
    /// Race environment and distinct balanced questions are displayed together on the board.
    /// Teams answer simultaneously on the interactive board.
    /// </summary>
    InteractiveBoardTeamRace = 1
}

/// <summary>
/// Controls how questions and answer controls are presented on the primary Unity display.
/// </summary>
public enum QuestionPresentationMode
{
    /// <summary>
    /// Teacher projector / main screen displays ONLY the 3D race, rankings, and race events.
    /// Questions and answer inputs are handled externally on students' smartphones.
    /// </summary>
    HiddenOnDisplayBoard = 0,

    /// <summary>
    /// Primary interactive board displays both the 3D race and per-team question/answer panels together.
    /// </summary>
    DisplayedSimultaneouslyPerTeam = 1
}

/// <summary>
/// Controls how questions are distributed to competitors within each question round.
/// </summary>
public enum QuestionDistributionMode
{
    /// <summary>
    /// Every active competitor receives the exact same question in a given round.
    /// </summary>
    SharedQuestionAllPlayers = 0,

    /// <summary>
    /// Each active team receives a distinct question in the same round,
    /// balanced across difficulty, topic, expected solving time, and point value.
    /// </summary>
    DistinctBalancedQuestionPerTeam = 1
}

/// <summary>
/// Serializable definition and runtime statistics for one team in InteractiveBoardTeamRace.
/// </summary>
[Serializable]
public class RaceTeamDefinition
{
    public string teamId = "TEAM-01";
    public string teamName = "Team 1";
    [Range(1, 10)]
    public int assignedHorseNumber = 1;
    public string teamColorHex = "#D32F2F";
    public List<string> memberIds = new List<string>();

    // Runtime educational statistics
    public int correctAnswers;
    public int incorrectAnswers;
    public int timeoutCount;
    public int totalPoints;

    public int TotalResponses => correctAnswers + incorrectAnswers + timeoutCount;

    public float AccuracyPercent => TotalResponses > 0
        ? (correctAnswers * 100f) / TotalResponses
        : 0f;

    public void ResetStatistics()
    {
        correctAnswers = 0;
        incorrectAnswers = 0;
        timeoutCount = 0;
        totalPoints = 0;
    }

    public RaceTeamDefinition Clone()
    {
        return new RaceTeamDefinition
        {
            teamId = teamId,
            teamName = teamName,
            assignedHorseNumber = assignedHorseNumber,
            teamColorHex = teamColorHex,
            memberIds = memberIds != null ? new List<string>(memberIds) : new List<string>(),
            correctAnswers = correctAnswers,
            incorrectAnswers = incorrectAnswers,
            timeoutCount = timeoutCount,
            totalPoints = totalPoints
        };
    }
}

/// <summary>
/// Unified lightweight descriptor of an active competitor (either an individual student or a team)
/// mapped 1:1 to a horse on the existing 10-lane track.
/// </summary>
[Serializable]
public struct RaceCompetitorSlot
{
    public string actorId;
    public string displayName;
    public int assignedHorseNumber;
    public bool isTeam;
    public string accentColorHex;

    public RaceCompetitorSlot(
        string actorId,
        string displayName,
        int assignedHorseNumber,
        bool isTeam,
        string accentColorHex = "#FFD54F")
    {
        this.actorId = actorId;
        this.displayName = displayName;
        this.assignedHorseNumber = assignedHorseNumber;
        this.isTeam = isTeam;
        this.accentColorHex = accentColorHex;
    }
}

/// <summary>
/// Mode configuration driving how the shared horse racing engine adapts between
/// Format 1 (MobileIndividualRace) and Format 2 (InteractiveBoardTeamRace).
/// </summary>
[Serializable]
public class RaceGameModeConfig
{
    public const int MinIndividualPlayers = 1;
    public const int MaxIndividualPlayers = 10;
    public const int MinTeamCount = 2;
    public const int MaxTeamCount = 3;

    // Visually centered, well-spaced lanes on the existing 10-lane track for 2 or 3 team races
    public static readonly int[] DefaultTwoTeamHorses = { 4, 7 };
    public static readonly int[] DefaultThreeTeamHorses = { 3, 5, 8 };

    private static readonly string[] DefaultTeamNames =
    {
        "Ak Bars",
        "Tulpar",
        "Shumkar"
    };

    public static string GetDefaultTeamName(int zeroBasedIndex)
    {
        if (zeroBasedIndex < 0) zeroBasedIndex = 0;
        return DefaultTeamNames[zeroBasedIndex % DefaultTeamNames.Length];
    }

    /// <summary>
    /// Applies teacher-defined custom team names while preserving default names
    /// for any omitted or blank entries.
    /// </summary>
    public void ApplyTeamNames(IReadOnlyList<string> customTeamNames)
    {
        if (teams == null) return;
        for (int i = 0; i < teams.Count; i++)
        {
            if (teams[i] == null) continue;
            string custom = (customTeamNames != null && i < customTeamNames.Count && !string.IsNullOrWhiteSpace(customTeamNames[i]))
                ? customTeamNames[i].Trim()
                : null;
            teams[i].teamName = custom ?? GetDefaultTeamName(i);
        }
    }

    private static readonly string[] DefaultTeamColors =
    {
        "#D32F2F",
        "#1976D2",
        "#2E7D32"
    };

    [Header("Active Format")]
    public RaceGameMode gameMode = RaceGameMode.MobileIndividualRace;

    [Header("Competitor Count")]
    [Tooltip("Active student horses in MobileIndividualRace (1..10).")]
    [Range(MinIndividualPlayers, MaxIndividualPlayers)]
    public int activeIndividualPlayerCount = 10;

    [Tooltip("Active teams/horses in InteractiveBoardTeamRace (strictly 2 or 3).")]
    [Range(MinTeamCount, MaxTeamCount)]
    public int teamCount = 2;

    [Header("Presentation & Distribution Rules")]
    public QuestionPresentationMode questionPresentation = QuestionPresentationMode.HiddenOnDisplayBoard;
    public QuestionDistributionMode questionDistribution = QuestionDistributionMode.SharedQuestionAllPlayers;
    public bool showQuestionsOnMainDisplay = false;
    public bool showAnswerButtonsOnMainDisplay = false;

    [Header("Question Session Rules")]
    [Range(1, 100)]
    public int configuredQuestionCount = 15;

    [Tooltip("Fallback time limit (seconds) when a question does not specify its own timeLimitSeconds (0 = no timer).")]
    [Min(0f)]
    public float defaultRoundTimeLimitSeconds = 20f;

    [Tooltip("When true, timing out on a question applies the existing slowdown penalty to that actor's horse.")]
    public bool timeoutAppliesPenalty = true;

    [Tooltip("Maximum allowed difference in expectedSolvingTimeSeconds between team questions in the same round.")]
    [Min(0f)]
    public float maxTeamSolvingTimeDeltaSeconds = 2.0f;

    [Header("Team Definitions (InteractiveBoardTeamRace)")]
    public List<RaceTeamDefinition> teams = new List<RaceTeamDefinition>();

    public int ActiveHorseCount => gameMode == RaceGameMode.InteractiveBoardTeamRace
        ? Mathf.Clamp(teamCount, MinTeamCount, MaxTeamCount)
        : Mathf.Clamp(activeIndividualPlayerCount, MinIndividualPlayers, MaxIndividualPlayers);

    public static RaceGameModeConfig CreateMobileIndividualPreset(
        int playerCount = 10,
        int questionCount = 15,
        float defaultTimeLimitSeconds = 20f)
    {
        var cfg = new RaceGameModeConfig
        {
            gameMode = RaceGameMode.MobileIndividualRace,
            activeIndividualPlayerCount = Mathf.Clamp(playerCount, MinIndividualPlayers, MaxIndividualPlayers),
            teamCount = 2,
            questionPresentation = QuestionPresentationMode.HiddenOnDisplayBoard,
            questionDistribution = QuestionDistributionMode.SharedQuestionAllPlayers,
            showQuestionsOnMainDisplay = false,
            showAnswerButtonsOnMainDisplay = false,
            configuredQuestionCount = Mathf.Clamp(questionCount, 1, 100),
            defaultRoundTimeLimitSeconds = Mathf.Max(0f, defaultTimeLimitSeconds),
            timeoutAppliesPenalty = true,
            maxTeamSolvingTimeDeltaSeconds = 2.0f
        };
        cfg.ValidateAndNormalize(out _);
        return cfg;
    }

    public static RaceGameModeConfig CreateInteractiveBoardTeamPreset(
        int teamCount = 2,
        int questionCount = 15,
        float defaultTimeLimitSeconds = 25f)
    {
        int clampedTeams = Mathf.Clamp(teamCount, MinTeamCount, MaxTeamCount);
        var cfg = new RaceGameModeConfig
        {
            gameMode = RaceGameMode.InteractiveBoardTeamRace,
            activeIndividualPlayerCount = 10,
            teamCount = clampedTeams,
            questionPresentation = QuestionPresentationMode.DisplayedSimultaneouslyPerTeam,
            questionDistribution = QuestionDistributionMode.DistinctBalancedQuestionPerTeam,
            showQuestionsOnMainDisplay = true,
            showAnswerButtonsOnMainDisplay = true,
            configuredQuestionCount = Mathf.Clamp(questionCount, 1, 100),
            defaultRoundTimeLimitSeconds = Mathf.Max(0f, defaultTimeLimitSeconds),
            timeoutAppliesPenalty = true,
            maxTeamSolvingTimeDeltaSeconds = 2.0f
        };
        cfg.EnsureDefaultTeams(clampedTeams);
        cfg.ValidateAndNormalize(out _);
        return cfg;
    }

    public void EnsureDefaultTeams(int desiredCount)
    {
        int count = Mathf.Clamp(desiredCount, MinTeamCount, MaxTeamCount);
        int[] defaultHorses = count == 2 ? DefaultTwoTeamHorses : DefaultThreeTeamHorses;

        if (teams == null)
            teams = new List<RaceTeamDefinition>(count);

        teams.Clear();
        for (int i = 0; i < count; i++)
        {
            teams.Add(new RaceTeamDefinition
            {
                teamId = $"TEAM-{i + 1:00}",
                teamName = DefaultTeamNames[i % DefaultTeamNames.Length],
                assignedHorseNumber = defaultHorses[i],
                teamColorHex = DefaultTeamColors[i % DefaultTeamColors.Length]
            });
        }
    }

    /// <summary>
    /// Enforces mode invariants so Format 1 and Format 2 rules cannot drift out of sync.
    /// </summary>
    public bool ValidateAndNormalize(out string error)
    {
        error = string.Empty;
        configuredQuestionCount = Mathf.Clamp(configuredQuestionCount, 1, 100);
        defaultRoundTimeLimitSeconds = Mathf.Max(0f, defaultRoundTimeLimitSeconds);
        maxTeamSolvingTimeDeltaSeconds = Mathf.Max(0f, maxTeamSolvingTimeDeltaSeconds);

        if (gameMode == RaceGameMode.MobileIndividualRace)
        {
            activeIndividualPlayerCount = Mathf.Clamp(activeIndividualPlayerCount, MinIndividualPlayers, MaxIndividualPlayers);
            questionPresentation = QuestionPresentationMode.HiddenOnDisplayBoard;
            questionDistribution = QuestionDistributionMode.SharedQuestionAllPlayers;
            showQuestionsOnMainDisplay = false;
            showAnswerButtonsOnMainDisplay = false;
            return true;
        }

        // InteractiveBoardTeamRace invariants
        if (teamCount < MinTeamCount || teamCount > MaxTeamCount)
        {
            error = $"InteractiveBoardTeamRace supports {MinTeamCount} or {MaxTeamCount} teams (received {teamCount}).";
            teamCount = Mathf.Clamp(teamCount, MinTeamCount, MaxTeamCount);
        }

        questionPresentation = QuestionPresentationMode.DisplayedSimultaneouslyPerTeam;
        questionDistribution = QuestionDistributionMode.DistinctBalancedQuestionPerTeam;
        showQuestionsOnMainDisplay = true;
        showAnswerButtonsOnMainDisplay = true;

        if (teams == null || teams.Count != teamCount)
        {
            EnsureDefaultTeams(teamCount);
        }

        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenHorses = new HashSet<int>();
        int[] fallbackHorses = teamCount == 2 ? DefaultTwoTeamHorses : DefaultThreeTeamHorses;

        for (int i = 0; i < teams.Count; i++)
        {
            var t = teams[i];
            if (t == null)
            {
                t = new RaceTeamDefinition
                {
                    teamId = $"TEAM-{i + 1:00}",
                    teamName = DefaultTeamNames[i % DefaultTeamNames.Length],
                    assignedHorseNumber = fallbackHorses[i],
                    teamColorHex = DefaultTeamColors[i % DefaultTeamColors.Length]
                };
                teams[i] = t;
            }

            if (string.IsNullOrWhiteSpace(t.teamId) || !seenIds.Add(t.teamId))
            {
                t.teamId = $"TEAM-{i + 1:00}";
                seenIds.Add(t.teamId);
            }

            if (string.IsNullOrWhiteSpace(t.teamName))
                t.teamName = DefaultTeamNames[i % DefaultTeamNames.Length];

            if (t.assignedHorseNumber < 1 || t.assignedHorseNumber > MaxIndividualPlayers || !seenHorses.Add(t.assignedHorseNumber))
            {
                int chosen = fallbackHorses[i];
                if (!seenHorses.Add(chosen))
                {
                    for (int h = 1; h <= MaxIndividualPlayers; h++)
                    {
                        if (seenHorses.Add(h))
                        {
                            chosen = h;
                            break;
                        }
                    }
                }
                t.assignedHorseNumber = chosen;
            }
        }

        return string.IsNullOrEmpty(error);
    }

    /// <summary>
    /// Returns the ordered list of 1-based horse numbers (1..10) participating in the active mode.
    /// </summary>
    public List<int> GetActiveHorseNumbers()
    {
        var result = new List<int>(ActiveHorseCount);
        if (gameMode == RaceGameMode.InteractiveBoardTeamRace)
        {
            if (teams == null || teams.Count != teamCount)
                EnsureDefaultTeams(teamCount);

            for (int i = 0; i < teams.Count; i++)
            {
                if (teams[i] != null)
                    result.Add(teams[i].assignedHorseNumber);
            }
            result.Sort();
            return result;
        }

        int count = Mathf.Clamp(activeIndividualPlayerCount, MinIndividualPlayers, MaxIndividualPlayers);
        for (int h = 1; h <= count; h++)
            result.Add(h);
        return result;
    }

    public RaceGameModeConfig Clone()
    {
        var copy = new RaceGameModeConfig
        {
            gameMode = gameMode,
            activeIndividualPlayerCount = activeIndividualPlayerCount,
            teamCount = teamCount,
            questionPresentation = questionPresentation,
            questionDistribution = questionDistribution,
            showQuestionsOnMainDisplay = showQuestionsOnMainDisplay,
            showAnswerButtonsOnMainDisplay = showAnswerButtonsOnMainDisplay,
            configuredQuestionCount = configuredQuestionCount,
            defaultRoundTimeLimitSeconds = defaultRoundTimeLimitSeconds,
            timeoutAppliesPenalty = timeoutAppliesPenalty,
            maxTeamSolvingTimeDeltaSeconds = maxTeamSolvingTimeDeltaSeconds,
            teams = new List<RaceTeamDefinition>()
        };

        if (teams != null)
        {
            for (int i = 0; i < teams.Count; i++)
            {
                if (teams[i] != null)
                    copy.teams.Add(teams[i].Clone());
            }
        }
        return copy;
    }
}
