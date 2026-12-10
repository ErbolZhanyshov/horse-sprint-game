using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Phase 23 — External JSON Question Bank Importer & Validator.
///
/// Reuses Phase 21's QuestionBankLoader & QuestionData validation rules while adding:
///   - Strict schemaVersion validation (currently v1)
///   - Required bankId and non-empty question list enforcement
///   - Optional gameMode & teamCount validation ("MobileIndividualRace" / "InteractiveBoardTeamRace")
///   - Mode-specific question count sufficiency checks (Format 1 >= 1; Format 2 >= teamCount)
///   - Format 2 balanced-group verification (reusing BalancedTeamQuestionDistributor)
///   - Safe rejection with clear error messages (never mutates runtime state on invalid input)
/// </summary>
public static class ExternalQuestionBankImporter
{
    public static QuestionBankImportResult ParseAndValidate(
        string json,
        RaceGameMode? expectedMode = null,
        int? expectedTeamCount = null)
    {
        var result = new QuestionBankImportResult();

        if (string.IsNullOrWhiteSpace(json))
        {
            result.errors.Add("External question bank JSON is empty.");
            return result;
        }

        string trimmed = json.Trim();
        if (!trimmed.StartsWith("{", StringComparison.Ordinal))
        {
            result.errors.Add("External question bank JSON must be a JSON object matching schemaVersion 1.");
            return result;
        }

        ExternalQuestionBankPackage pkg;
        try
        {
            pkg = JsonUtility.FromJson<ExternalQuestionBankPackage>(trimmed);
        }
        catch (Exception ex)
        {
            result.errors.Add($"Malformed JSON payload: {ex.Message}");
            return result;
        }

        if (pkg == null)
        {
            result.errors.Add("Failed to deserialize external question bank JSON.");
            return result;
        }

        // 1. Schema version check (reject missing/0 or unsupported future versions cleanly)
        if (pkg.schemaVersion != ExternalQuestionBankPackage.CurrentSchemaVersion)
        {
            result.errors.Add(
                $"Unsupported or missing schemaVersion '{pkg.schemaVersion}'. Expected schemaVersion={ExternalQuestionBankPackage.CurrentSchemaVersion}.");
        }

        // 2. Required bankId
        pkg.bankId = pkg.bankId != null ? pkg.bankId.Trim() : string.Empty;
        if (string.IsNullOrWhiteSpace(pkg.bankId))
        {
            result.errors.Add("Missing required field 'bankId'.");
        }

        // 3. Optional gameMode & teamCount validation
        bool hasModeInJson = !string.IsNullOrWhiteSpace(pkg.gameMode);
        RaceGameMode resolvedMode = expectedMode ?? RaceGameMode.MobileIndividualRace;
        int resolvedTeams = expectedTeamCount ?? 0;

        if (hasModeInJson)
        {
            if (ExternalQuestionBankPackage.TryParseGameMode(pkg.gameMode, out var parsedMode))
            {
                result.hasTargetMode = true;
                result.targetMode = parsedMode;
                resolvedMode = parsedMode;
            }
            else
            {
                result.errors.Add($"Invalid gameMode '{pkg.gameMode}'. Supported values: 'MobileIndividualRace', 'InteractiveBoardTeamRace'.");
            }
        }
        else if (expectedMode.HasValue)
        {
            result.hasTargetMode = true;
            result.targetMode = expectedMode.Value;
        }

        if (expectedMode.HasValue && hasModeInJson && result.hasTargetMode && result.targetMode != expectedMode.Value)
        {
            result.warnings.Add($"Bank specifies gameMode='{result.targetMode}', while caller expected '{expectedMode.Value}'.");
            resolvedMode = expectedMode.Value;
        }

        if (resolvedMode == RaceGameMode.InteractiveBoardTeamRace)
        {
            int teams = expectedTeamCount ?? pkg.teamCount;
            if (teams < RaceGameModeConfig.MinTeamCount || teams > RaceGameModeConfig.MaxTeamCount)
            {
                result.errors.Add(
                    $"InteractiveBoardTeamRace requires teamCount of {RaceGameModeConfig.MinTeamCount} or {RaceGameModeConfig.MaxTeamCount} (received {teams}).");
            }
            else
            {
                resolvedTeams = teams;
                result.targetTeamCount = teams;
            }
        }
        else if (pkg.teamCount != 0)
        {
            result.warnings.Add("teamCount is ignored in MobileIndividualRace mode.");
        }

        // 4. Reuse Phase 21 QuestionBankLoader for all core question validation (2..4 options, valid index, unique IDs)
        if (pkg.questions == null || pkg.questions.Count == 0)
        {
            result.errors.Add("Question bank contains no questions ('questions' array is missing or empty).");
        }
        else
        {
            var payloadToValidate = pkg.ToQuestionBankPayload();
            string normalizedPayloadJson = QuestionBankLoader.ToJson(payloadToValidate, prettyPrint: false);
            if (!QuestionBankLoader.TryLoadFromJson(normalizedPayloadJson, out var validatedPayload, out var qErrors, skipInvalidQuestions: false))
            {
                for (int i = 0; i < qErrors.Count; i++)
                    result.errors.Add(qErrors[i]);
            }
            else
            {
                result.payload = validatedPayload;
                result.questionCount = validatedPayload.questions.Count;
                pkg.questions = validatedPayload.questions;

                // 5. Mode-specific sufficiency & balance validation
                if (resolvedMode == RaceGameMode.InteractiveBoardTeamRace &&
                    resolvedTeams >= RaceGameModeConfig.MinTeamCount &&
                    resolvedTeams <= RaceGameModeConfig.MaxTeamCount)
                {
                    ValidateBankForTeamMode(validatedPayload, resolvedTeams,
                        pkg.gameConfig != null ? pkg.gameConfig.maxTeamSolvingTimeDeltaSeconds : 2.0f,
                        result.errors, result.warnings);
                }
                else if (validatedPayload.questions.Count < 1)
                {
                    result.errors.Add("MobileIndividualRace requires at least 1 valid question.");
                }
            }
        }

        result.bankId = pkg.bankId;
        result.title = pkg.EffectiveTitle;
        result.package = pkg;
        result.success = result.errors.Count == 0 && result.payload != null;
        return result;
    }

    /// <summary>
    /// Validates whether an already-loaded QuestionBankPayload satisfies a specific game mode & team count.
    /// </summary>
    public static bool ValidateBankForMode(
        QuestionBankPayload payload,
        RaceGameMode mode,
        int teamCount,
        float maxSolvingTimeDeltaSeconds,
        out List<string> errors,
        out List<string> warnings)
    {
        errors = new List<string>();
        warnings = new List<string>();

        if (payload == null || payload.questions == null || payload.questions.Count == 0)
        {
            errors.Add("Selected question bank is empty.");
            return false;
        }

        if (mode == RaceGameMode.MobileIndividualRace)
        {
            return true;
        }

        int clampedTeams = Mathf.Clamp(teamCount, RaceGameModeConfig.MinTeamCount, RaceGameModeConfig.MaxTeamCount);
        ValidateBankForTeamMode(payload, clampedTeams, maxSolvingTimeDeltaSeconds, errors, warnings);
        return errors.Count == 0;
    }

    private static void ValidateBankForTeamMode(
        QuestionBankPayload payload,
        int teamCount,
        float maxTimeDelta,
        List<string> errors,
        List<string> warnings)
    {
        int qCount = payload.questions.Count;
        if (qCount < teamCount)
        {
            errors.Add($"Insufficient questions for {teamCount}-team InteractiveBoardTeamRace: found {qCount}, need at least {teamCount}.");
            return;
        }

        // Check if at least one strictly balanced round can be formed via existing BalancedTeamQuestionDistributor
        var dummyTeams = new List<RaceCompetitorSlot>(teamCount);
        for (int i = 0; i < teamCount; i++)
            dummyTeams.Add(new RaceCompetitorSlot($"T{i + 1}", $"Team {i + 1}", i + 1, isTeam: true));

        var cfg = RaceGameModeConfig.CreateInteractiveBoardTeamPreset(teamCount, Mathf.Max(1, qCount / teamCount));
        cfg.maxTeamSolvingTimeDeltaSeconds = maxTimeDelta > 0f ? maxTimeDelta : 2.0f;

        var distributor = new BalancedTeamQuestionDistributor();
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (!distributor.TryCreateRoundPlan(0, dummyTeams, payload.questions, used, cfg, out var plan, out string reason))
        {
            errors.Add($"Cannot create a valid {teamCount}-team round from bank '{payload.bankId}': {reason}");
            return;
        }

        if (!plan.isStrictlyBalanced)
        {
            warnings.Add($"Bank '{payload.bankId}' does not contain a strictly balanced {teamCount}-question group (same difficulty, topic, solving time & points); fallback balancing will be used.");
        }

        if (qCount % teamCount != 0)
        {
            warnings.Add($"Bank '{payload.bankId}' has {qCount} questions for {teamCount} teams ({qCount / teamCount} full rounds; {qCount % teamCount} leftover question(s)).");
        }
    }
}
