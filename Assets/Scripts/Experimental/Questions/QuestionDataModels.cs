using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Difficulty tier for educational questions.
/// Serializes cleanly as integer (1/2/3) in JSON and also supports string labels via QuestionData.difficultyLabel.
/// </summary>
public enum QuestionDifficulty
{
    Easy = 1,
    Medium = 2,
    Hard = 3
}

/// <summary>
/// Phase 21 — Reusable, Flutter-JSON-compatible educational question model.
///
/// Supports:
///   - Unique question ID
///   - Question text
///   - 2 to 4 answer options
///   - Correct answer identification (0-based correctOptionIndex)
///   - Optional category & topic (used for balanced team question matching in Format 2)
///   - Difficulty, optional time limit, expected solving time, and point value
///   - Optional round index (-1 = pool-assigned)
///   - Optional explanation
/// </summary>
[Serializable]
public class QuestionData
{
    public const int MinOptionCount = 2;
    public const int MaxOptionCount = 4;

    public string questionId = "";
    public string questionText = "";
    public List<string> options = new List<string>();
    public int correctOptionIndex = 0;

    [Header("Optional Metadata & Team Balancing Fields")]
    public string category = "";
    public string topic = "";
    public QuestionDifficulty difficulty = QuestionDifficulty.Medium;
    [Tooltip("Optional string difficulty label for external JSON payloads ('easy', 'medium', 'hard').")]
    public string difficultyLabel = "";
    [Tooltip("Optional per-question time limit in seconds (<= 0 uses game mode default).")]
    public float timeLimitSeconds = 0f;
    [Tooltip("Expected student solving time in seconds (used to balance team questions in Format 2).")]
    public float expectedSolvingTimeSeconds = 0f;
    [Tooltip("Point value for balanced team competition & scoring.")]
    public int pointValue = 100;
    [Tooltip("Optional explicit round index (0-based). Use -1 for dynamic pool assignment.")]
    public int roundIndex = -1;
    public string explanation = "";

    public string EffectiveTopic => !string.IsNullOrWhiteSpace(topic)
        ? topic.Trim()
        : (!string.IsNullOrWhiteSpace(category) ? category.Trim() : "General");

    public float EffectiveExpectedSolvingTime => expectedSolvingTimeSeconds > 0.01f
        ? expectedSolvingTimeSeconds
        : (timeLimitSeconds > 0.01f ? timeLimitSeconds : DefaultSolvingTimeForDifficulty(difficulty));

    public string CorrectAnswerText =>
        (options != null && correctOptionIndex >= 0 && correctOptionIndex < options.Count)
            ? options[correctOptionIndex]
            : string.Empty;

    public static float DefaultSolvingTimeForDifficulty(QuestionDifficulty diff)
    {
        return diff switch
        {
            QuestionDifficulty.Easy => 12f,
            QuestionDifficulty.Hard => 25f,
            _ => 18f
        };
    }

    /// <summary>
    /// Normalizes fields imported from JSON (e.g., string difficulty labels, whitespace, default solving times).
    /// </summary>
    public void Normalize()
    {
        questionId = questionId != null ? questionId.Trim() : string.Empty;
        questionText = questionText != null ? questionText.Trim() : string.Empty;
        category = category != null ? category.Trim() : string.Empty;
        topic = topic != null ? topic.Trim() : string.Empty;
        explanation = explanation != null ? explanation.Trim() : string.Empty;

        if (!string.IsNullOrWhiteSpace(difficultyLabel))
        {
            string lbl = difficultyLabel.Trim().ToLowerInvariant();
            if (lbl == "easy" || lbl == "1") difficulty = QuestionDifficulty.Easy;
            else if (lbl == "medium" || lbl == "normal" || lbl == "2") difficulty = QuestionDifficulty.Medium;
            else if (lbl == "hard" || lbl == "difficult" || lbl == "3") difficulty = QuestionDifficulty.Hard;
        }

        if (!Enum.IsDefined(typeof(QuestionDifficulty), difficulty))
            difficulty = QuestionDifficulty.Medium;

        if (string.IsNullOrWhiteSpace(difficultyLabel))
            difficultyLabel = difficulty.ToString();

        if (options == null)
            options = new List<string>();

        for (int i = 0; i < options.Count; i++)
        {
            options[i] = options[i] != null ? options[i].Trim() : string.Empty;
        }

        if (timeLimitSeconds < 0f)
            timeLimitSeconds = 0f;

        if (expectedSolvingTimeSeconds <= 0f)
            expectedSolvingTimeSeconds = timeLimitSeconds > 0f ? timeLimitSeconds : DefaultSolvingTimeForDifficulty(difficulty);

        if (pointValue <= 0)
            pointValue = 100;
    }

    public bool IsValid(out string error)
    {
        if (string.IsNullOrWhiteSpace(questionId))
        {
            error = "Question is missing a unique questionId.";
            return false;
        }
        if (string.IsNullOrWhiteSpace(questionText))
        {
            error = $"Question '{questionId}' has empty questionText.";
            return false;
        }
        if (options == null || options.Count < MinOptionCount || options.Count > MaxOptionCount)
        {
            int cnt = options != null ? options.Count : 0;
            error = $"Question '{questionId}' must have {MinOptionCount}..{MaxOptionCount} answer options (found {cnt}).";
            return false;
        }
        for (int i = 0; i < options.Count; i++)
        {
            if (string.IsNullOrWhiteSpace(options[i]))
            {
                error = $"Question '{questionId}' has an empty option at index {i}.";
                return false;
            }
        }
        if (correctOptionIndex < 0 || correctOptionIndex >= options.Count)
        {
            error = $"Question '{questionId}' has out-of-range correctOptionIndex={correctOptionIndex} (options={options.Count}).";
            return false;
        }
        if (pointValue <= 0)
        {
            error = $"Question '{questionId}' must have positive pointValue.";
            return false;
        }

        error = string.Empty;
        return true;
    }

    public bool IsValidOptionIndex(int selectedOptionIndex)
    {
        return options != null && selectedOptionIndex >= 0 && selectedOptionIndex < options.Count;
    }

    public bool IsCorrectOption(int selectedOptionIndex)
    {
        return IsValidOptionIndex(selectedOptionIndex) && selectedOptionIndex == correctOptionIndex;
    }

    public QuestionData Clone()
    {
        return new QuestionData
        {
            questionId = questionId,
            questionText = questionText,
            options = options != null ? new List<string>(options) : new List<string>(),
            correctOptionIndex = correctOptionIndex,
            category = category,
            topic = topic,
            difficulty = difficulty,
            difficultyLabel = difficultyLabel,
            timeLimitSeconds = timeLimitSeconds,
            expectedSolvingTimeSeconds = expectedSolvingTimeSeconds,
            pointValue = pointValue,
            roundIndex = roundIndex,
            explanation = explanation
        };
    }
}

/// <summary>
/// Flutter-compatible JSON root container for transferring a bank of educational questions into Unity.
/// </summary>
[Serializable]
public class QuestionBankPayload
{
    public string bankId = "";
    public string title = "";
    public string language = "en";
    public int schemaVersion = 1;
    public List<QuestionData> questions = new List<QuestionData>();
}
