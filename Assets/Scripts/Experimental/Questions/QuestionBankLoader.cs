using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Phase 21 — Dependency-free JSON importer/exporter & sample bank provider for QuestionBankPayload.
///
/// Designed for future Flutter -> Unity JSON question transfer using Unity's built-in JsonUtility
/// (zero external packages). Accepts either a full QuestionBankPayload JSON object or a raw JSON array.
/// </summary>
public static class QuestionBankLoader
{
    public const string DefaultSampleResourcePath = "Questions/sample_kyrgyz_questions";

    [Serializable]
    private class RawArrayWrapper
    {
        public List<QuestionData> questions = new List<QuestionData>();
    }

    /// <summary>
    /// Parses and validates a JSON question bank string.
    /// Rejects malformed JSON, duplicate questionIds, or questions violating the 2..4 option contract.
    /// </summary>
    public static bool TryLoadFromJson(
        string json,
        out QuestionBankPayload bank,
        out List<string> validationErrors,
        bool skipInvalidQuestions = false)
    {
        bank = null;
        validationErrors = new List<string>();

        if (string.IsNullOrWhiteSpace(json))
        {
            validationErrors.Add("Question JSON input is empty.");
            return false;
        }

        string trimmed = json.Trim();
        QuestionBankPayload parsed;

        try
        {
            if (trimmed.StartsWith("[", StringComparison.Ordinal))
            {
                string wrapped = "{\"questions\":" + trimmed + "}";
                var arr = JsonUtility.FromJson<RawArrayWrapper>(wrapped);
                parsed = new QuestionBankPayload
                {
                    bankId = "IMPORTED-ARRAY",
                    title = "Imported Question Array",
                    schemaVersion = 1,
                    questions = arr != null && arr.questions != null ? arr.questions : new List<QuestionData>()
                };
            }
            else
            {
                parsed = JsonUtility.FromJson<QuestionBankPayload>(trimmed);
            }
        }
        catch (Exception ex)
        {
            validationErrors.Add($"Failed to parse question JSON: {ex.Message}");
            return false;
        }

        if (parsed == null || parsed.questions == null || parsed.questions.Count == 0)
        {
            validationErrors.Add("Question JSON contained no questions.");
            return false;
        }

        var validQuestions = new List<QuestionData>(parsed.questions.Count);
        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < parsed.questions.Count; i++)
        {
            var q = parsed.questions[i];
            if (q == null)
            {
                validationErrors.Add($"Question entry at index {i} is null.");
                continue;
            }

            q.Normalize();

            if (!q.IsValid(out string qErr))
            {
                validationErrors.Add($"Index {i}: {qErr}");
                continue;
            }

            if (!seenIds.Add(q.questionId))
            {
                validationErrors.Add($"Index {i}: Duplicate questionId '{q.questionId}'.");
                continue;
            }

            validQuestions.Add(q);
        }

        if (validationErrors.Count > 0 && !skipInvalidQuestions)
        {
            return false;
        }

        if (validQuestions.Count == 0)
        {
            validationErrors.Add("No valid questions remained after validation.");
            return false;
        }

        parsed.questions = validQuestions;
        bank = parsed;
        return true;
    }

    /// <summary>
    /// Loads a QuestionBankPayload JSON TextAsset from Unity Resources (without .json extension).
    /// </summary>
    public static bool TryLoadFromResources(
        string resourcePath,
        out QuestionBankPayload bank,
        out List<string> validationErrors,
        bool skipInvalidQuestions = false)
    {
        validationErrors = new List<string>();
        bank = null;

        if (string.IsNullOrWhiteSpace(resourcePath))
        {
            validationErrors.Add("Resource path is empty.");
            return false;
        }

        var asset = Resources.Load<TextAsset>(resourcePath);
        if (asset == null)
        {
            validationErrors.Add($"Question JSON TextAsset not found at Resources/{resourcePath}.");
            return false;
        }

        return TryLoadFromJson(asset.text, out bank, out validationErrors, skipInvalidQuestions);
    }

    public static string ToJson(QuestionBankPayload bank, bool prettyPrint = true)
    {
        if (bank == null) return "{}";
        return JsonUtility.ToJson(bank, prettyPrint);
    }

    /// <summary>
    /// Built-in culturally grounded Kyrgyz educational bank with balanced 3-question groups per
    /// (topic, difficulty, expectedSolvingTime, pointValue) so both MobileIndividualRace and
    /// 2/3-team InteractiveBoardTeamRace work out of the box.
    /// </summary>
    public static QuestionBankPayload CreateBuiltInSampleBank()
    {
        var bank = new QuestionBankPayload
        {
            bankId = "KYRGYZ-AT-CHABYSH-SAMPLE-V1",
            title = "Kyrgyz Culture, Geography & Math Sample Bank",
            language = "en",
            schemaVersion = 1,
            questions = new List<QuestionData>
            {
                // ── Round Group 1: Geography / Easy / 15s / 100 pts (3 balanced questions) ──
                Make("GEO-E-01", "What is the capital city of the Kyrgyz Republic?",
                    new[] { "Bishkek", "Osh", "Karakol", "Naryn" }, 0,
                    "Geography", "Kyrgyzstan", QuestionDifficulty.Easy, 20f, 15f, 100, 0,
                    "Bishkek is the capital and largest city of Kyrgyzstan."),
                Make("GEO-E-02", "Which famous alpine lake is known as the Pearl of Kyrgyzstan?",
                    new[] { "Son-Kul", "Issyk-Kul", "Sary-Chelek", "Chatyr-Kul" }, 1,
                    "Geography", "Kyrgyzstan", QuestionDifficulty.Easy, 20f, 15f, 100, 0,
                    "Issyk-Kul is one of the world's largest alpine lakes and never freezes."),
                Make("GEO-E-03", "Which major mountain range stretches across Kyrgyzstan?",
                    new[] { "Andes", "Alps", "Tian Shan", "Carpathians" }, 2,
                    "Geography", "Kyrgyzstan", QuestionDifficulty.Easy, 20f, 15f, 100, 0,
                    "The Tian Shan ('Celestial Mountains') cover most of Kyrgyzstan."),

                // ── Round Group 2: Kyrgyz Culture / Easy / 15s / 100 pts (3 balanced questions) ──
                Make("CUL-E-01", "What is the traditional Kyrgyz felt dwelling called?",
                    new[] { "Boz Uy", "Chalet", "Pagoda", "Igloo" }, 0,
                    "Culture", "NomadicHeritage", QuestionDifficulty.Easy, 20f, 15f, 100, 1,
                    "Boz Uy (yurt) is the traditional portable felt home of Kyrgyz nomads."),
                Make("CUL-E-02", "What is the traditional three-stringed Kyrgyz plucked instrument?",
                    new[] { "Dombra", "Komuz", "Sitar", "Balalaika" }, 1,
                    "Culture", "NomadicHeritage", QuestionDifficulty.Easy, 20f, 15f, 100, 1,
                    "The komuz is the national string instrument of Kyrgyzstan."),
                Make("CUL-E-03", "What is the traditional white felt hat worn by Kyrgyz men?",
                    new[] { "Sombrero", "Beret", "Ak Kalpak", "Fez" }, 2,
                    "Culture", "NomadicHeritage", QuestionDifficulty.Easy, 20f, 15f, 100, 1,
                    "The Ak Kalpak symbolizes the snow-capped mountains of Kyrgyzstan."),

                // ── Round Group 3: Mathematics / Medium / 20s / 150 pts (3 balanced questions) ──
                Make("MTH-M-01", "A horse gallops 2,000 meters in 200 seconds. What is its average speed?",
                    new[] { "8 m/s", "10 m/s", "12 m/s", "15 m/s" }, 1,
                    "Mathematics", "SpeedAndDistance", QuestionDifficulty.Medium, 25f, 20f, 150, 2,
                    "Speed = Distance / Time = 2000 / 200 = 10 m/s."),
                Make("MTH-M-02", "A rider travels at 12 m/s for 15 seconds. How far does the horse go?",
                    new[] { "150 m", "160 m", "180 m", "200 m" }, 2,
                    "Mathematics", "SpeedAndDistance", QuestionDifficulty.Medium, 25f, 20f, 150, 2,
                    "Distance = Speed x Time = 12 x 15 = 180 meters."),
                Make("MTH-M-03", "A 2 km race track is divided into 8 equal segments. How long is each segment?",
                    new[] { "250 m", "200 m", "300 m", "400 m" }, 0,
                    "Mathematics", "SpeedAndDistance", QuestionDifficulty.Medium, 25f, 20f, 150, 2,
                    "2,000 m / 8 = 250 meters per segment."),

                // ── Round Group 4: History & Nature / Hard / 25s / 200 pts (3 balanced questions) ──
                Make("HIS-H-01", "What is the name of the monumental Kyrgyz epic poem celebrating a national hero?",
                    new[] { "Iliad", "Manas", "Beowulf", "Kalevala" }, 1,
                    "History", "KyrgyzHeritage", QuestionDifficulty.Hard, 30f, 25f, 200, 3,
                    "The Epic of Manas is one of the longest oral epics in world history."),
                Make("HIS-H-02", "Which ancient Silk Road brick minaret still stands in the Chuy Valley?",
                    new[] { "Burana Tower", "Kalyan Minaret", "Qutb Minar", "Registan" }, 0,
                    "History", "KyrgyzHeritage", QuestionDifficulty.Hard, 30f, 25f, 200, 3,
                    "Burana Tower near Tokmok dates back to the 11th-century Karakhanid era."),
                Make("HIS-H-03", "What is the traditional Kyrgyz sighthound breed famous for mountain hunting?",
                    new[] { "Husky", "Alabai", "Taigan", "Borzoi" }, 2,
                    "History", "KyrgyzHeritage", QuestionDifficulty.Hard, 30f, 25f, 200, 3,
                    "The Kyrgyz Taigan is a swift alpine sighthound bred in the Tian Shan.")
            }
        };

        for (int i = 0; i < bank.questions.Count; i++)
            bank.questions[i].Normalize();

        return bank;
    }

    private static QuestionData Make(
        string id,
        string text,
        string[] opts,
        int correctIndex,
        string category,
        string topic,
        QuestionDifficulty difficulty,
        float timeLimit,
        float expectedSolveTime,
        int points,
        int roundIdx,
        string explanation)
    {
        return new QuestionData
        {
            questionId = id,
            questionText = text,
            options = new List<string>(opts),
            correctOptionIndex = correctIndex,
            category = category,
            topic = topic,
            difficulty = difficulty,
            difficultyLabel = difficulty.ToString(),
            timeLimitSeconds = timeLimit,
            expectedSolvingTimeSeconds = expectedSolveTime,
            pointValue = points,
            roundIndex = roundIdx,
            explanation = explanation
        };
    }
}
