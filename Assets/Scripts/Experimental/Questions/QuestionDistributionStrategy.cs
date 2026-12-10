using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Strategy contract for assigning educational questions to active actors in a round.
/// Keeps Format 1 (shared question) and Format 2 (distinct balanced team questions) cleanly separated.
/// </summary>
public interface IQuestionDistributor
{
    QuestionDistributionMode Mode { get; }

    bool TryCreateRoundPlan(
        int roundIndex,
        IReadOnlyList<RaceCompetitorSlot> actors,
        IReadOnlyList<QuestionData> questionPool,
        HashSet<string> usedQuestionIds,
        RaceGameModeConfig config,
        out RoundDistributionPlan plan,
        out string failureReason);
}

/// <summary>
/// Format 1 — MobileIndividualRace distributor:
/// Selects ONE unused question per round and assigns that EXACT same question to every active player.
/// </summary>
public sealed class SharedQuestionDistributor : IQuestionDistributor
{
    public QuestionDistributionMode Mode => QuestionDistributionMode.SharedQuestionAllPlayers;

    public bool TryCreateRoundPlan(
        int roundIndex,
        IReadOnlyList<RaceCompetitorSlot> actors,
        IReadOnlyList<QuestionData> questionPool,
        HashSet<string> usedQuestionIds,
        RaceGameModeConfig config,
        out RoundDistributionPlan plan,
        out string failureReason)
    {
        plan = null;
        failureReason = string.Empty;

        if (actors == null || actors.Count == 0)
        {
            failureReason = "No active players available for shared question distribution.";
            return false;
        }
        if (questionPool == null || questionPool.Count == 0)
        {
            failureReason = "Question pool is empty.";
            return false;
        }

        // Prefer an unused question explicitly tagged for this roundIndex; otherwise take the next unused question
        QuestionData selected = null;
        for (int i = 0; i < questionPool.Count; i++)
        {
            var q = questionPool[i];
            if (q == null || usedQuestionIds.Contains(q.questionId)) continue;
            if (q.roundIndex == roundIndex)
            {
                selected = q;
                break;
            }
        }

        if (selected == null)
        {
            for (int i = 0; i < questionPool.Count; i++)
            {
                var q = questionPool[i];
                if (q != null && !usedQuestionIds.Contains(q.questionId))
                {
                    selected = q;
                    break;
                }
            }
        }

        if (selected == null)
        {
            failureReason = $"No unused questions remaining for round {roundIndex}.";
            return false;
        }

        usedQuestionIds.Add(selected.questionId);

        plan = new RoundDistributionPlan
        {
            roundIndex = roundIndex,
            isStrictlyBalanced = true,
            balanceNote = "Shared identical question across all players."
        };

        for (int i = 0; i < actors.Count; i++)
        {
            var actor = actors[i];
            plan.assignments.Add(new ActorQuestionAssignment
            {
                roundIndex = roundIndex,
                actorId = actor.actorId,
                displayName = actor.displayName,
                horseNumber = actor.assignedHorseNumber,
                isTeam = actor.isTeam,
                question = selected,
                status = ActorAnswerStatus.Pending
            });
        }

        return true;
    }
}

/// <summary>
/// Format 2 — InteractiveBoardTeamRace distributor:
/// Assigns a DISTINCT question to each team (2 or 3 teams) in the same round, matched on
/// difficulty, topic, expected solving time, and point value for competitive fairness.
/// </summary>
public sealed class BalancedTeamQuestionDistributor : IQuestionDistributor
{
    public QuestionDistributionMode Mode => QuestionDistributionMode.DistinctBalancedQuestionPerTeam;

    public bool TryCreateRoundPlan(
        int roundIndex,
        IReadOnlyList<RaceCompetitorSlot> actors,
        IReadOnlyList<QuestionData> questionPool,
        HashSet<string> usedQuestionIds,
        RaceGameModeConfig config,
        out RoundDistributionPlan plan,
        out string failureReason)
    {
        plan = null;
        failureReason = string.Empty;

        if (actors == null || actors.Count < RaceGameModeConfig.MinTeamCount || actors.Count > RaceGameModeConfig.MaxTeamCount)
        {
            int cnt = actors != null ? actors.Count : 0;
            failureReason = $"InteractiveBoardTeamRace requires {RaceGameModeConfig.MinTeamCount}..{RaceGameModeConfig.MaxTeamCount} teams (found {cnt}).";
            return false;
        }

        if (questionPool == null || questionPool.Count < actors.Count)
        {
            failureReason = "Not enough questions in pool to assign distinct questions per team.";
            return false;
        }

        var unused = new List<QuestionData>(questionPool.Count);
        for (int i = 0; i < questionPool.Count; i++)
        {
            var q = questionPool[i];
            if (q != null && !usedQuestionIds.Contains(q.questionId))
                unused.Add(q);
        }

        if (unused.Count < actors.Count)
        {
            failureReason = $"Insufficient unused questions remaining ({unused.Count}) for {actors.Count} teams in round {roundIndex}.";
            return false;
        }

        int needed = actors.Count;
        float maxTimeDelta = config != null ? config.maxTeamSolvingTimeDeltaSeconds : 2.0f;

        // Tier 1: Strictly balanced within explicit roundIndex (difficulty + topic + pointValue + solving time)
        List<QuestionData> picked = FindBalancedGroup(unused, needed, maxTimeDelta, requireSameTopic: true, preferredRoundIndex: roundIndex);
        bool strict = picked != null;
        string note = "Strictly balanced (same round, difficulty, topic, solving time & points).";

        // Tier 2: Strictly balanced across entire unused pool (difficulty + topic + pointValue + solving time)
        if (picked == null)
        {
            picked = FindBalancedGroup(unused, needed, maxTimeDelta, requireSameTopic: true, preferredRoundIndex: -1);
            strict = picked != null;
            note = "Strictly balanced (same difficulty, topic, solving time & points).";
        }

        // Tier 3: Relaxed topic (same difficulty + pointValue + solving time)
        if (picked == null)
        {
            picked = FindBalancedGroup(unused, needed, maxTimeDelta, requireSameTopic: false, preferredRoundIndex: -1);
            strict = false;
            note = "Balanced on difficulty, solving time & points (topics differ).";
        }

        // Tier 4: Final graceful fallback (distinct questions preferring closest difficulty)
        if (picked == null)
        {
            picked = PickDistinctFallback(unused, needed);
            strict = false;
            note = "Fallback distinct team assignment (bank lacked a matching balanced group).";
        }

        if (picked == null || picked.Count < needed)
        {
            failureReason = $"Unable to build {needed} distinct team questions for round {roundIndex}.";
            return false;
        }

        plan = new RoundDistributionPlan
        {
            roundIndex = roundIndex,
            isStrictlyBalanced = strict,
            balanceNote = note
        };

        for (int i = 0; i < needed; i++)
        {
            var actor = actors[i];
            var q = picked[i];
            usedQuestionIds.Add(q.questionId);

            plan.assignments.Add(new ActorQuestionAssignment
            {
                roundIndex = roundIndex,
                actorId = actor.actorId,
                displayName = actor.displayName,
                horseNumber = actor.assignedHorseNumber,
                isTeam = actor.isTeam,
                question = q,
                status = ActorAnswerStatus.Pending
            });
        }

        return true;
    }

    /// <summary>
    /// Verifies whether a set of questions assigned to teams in the same round are distinct and balanced
    /// on difficulty, topic (optional), point value, and expected solving time.
    /// </summary>
    public static bool AreQuestionsBalanced(
        IReadOnlyList<QuestionData> questions,
        float maxSolvingTimeDeltaSeconds = 2.0f,
        bool requireSameTopic = true)
    {
        if (questions == null || questions.Count < 2)
            return false;

        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        QuestionData first = questions[0];
        if (first == null) return false;
        seenIds.Add(first.questionId);

        float minSolve = first.EffectiveExpectedSolvingTime;
        float maxSolve = minSolve;

        for (int i = 1; i < questions.Count; i++)
        {
            var q = questions[i];
            if (q == null) return false;
            if (!seenIds.Add(q.questionId)) return false; // must be distinct questions!
            if (q.difficulty != first.difficulty) return false;
            if (q.pointValue != first.pointValue) return false;
            if (requireSameTopic && !string.Equals(q.EffectiveTopic, first.EffectiveTopic, StringComparison.OrdinalIgnoreCase))
                return false;

            float s = q.EffectiveExpectedSolvingTime;
            if (s < minSolve) minSolve = s;
            if (s > maxSolve) maxSolve = s;
        }

        return (maxSolve - minSolve) <= Mathf.Max(0f, maxSolvingTimeDeltaSeconds) + 0.001f;
    }

    private static List<QuestionData> FindBalancedGroup(
        List<QuestionData> candidates,
        int needed,
        float maxSolvingTimeDelta,
        bool requireSameTopic,
        int preferredRoundIndex)
    {
        var group = new List<QuestionData>(needed);

        for (int i = 0; i < candidates.Count; i++)
        {
            var anchor = candidates[i];
            if (preferredRoundIndex >= 0 && anchor.roundIndex != preferredRoundIndex)
                continue;

            group.Clear();
            group.Add(anchor);

            float minSolve = anchor.EffectiveExpectedSolvingTime;
            float maxSolve = minSolve;

            for (int j = i + 1; j < candidates.Count && group.Count < needed; j++)
            {
                var cand = candidates[j];
                if (preferredRoundIndex >= 0 && cand.roundIndex != preferredRoundIndex)
                    continue;
                if (cand.difficulty != anchor.difficulty)
                    continue;
                if (cand.pointValue != anchor.pointValue)
                    continue;
                if (requireSameTopic && !string.Equals(cand.EffectiveTopic, anchor.EffectiveTopic, StringComparison.OrdinalIgnoreCase))
                    continue;

                float candSolve = cand.EffectiveExpectedSolvingTime;
                float nextMin = Mathf.Min(minSolve, candSolve);
                float nextMax = Mathf.Max(maxSolve, candSolve);
                if (nextMax - nextMin > maxSolvingTimeDelta + 0.001f)
                    continue;

                group.Add(cand);
                minSolve = nextMin;
                maxSolve = nextMax;
            }

            if (group.Count == needed)
                return new List<QuestionData>(group);
        }

        return null;
    }

    private static List<QuestionData> PickDistinctFallback(List<QuestionData> unused, int needed)
    {
        // Prefer same difficulty first
        for (int i = 0; i < unused.Count; i++)
        {
            var group = new List<QuestionData>(needed) { unused[i] };
            for (int j = i + 1; j < unused.Count && group.Count < needed; j++)
            {
                if (unused[j].difficulty == unused[i].difficulty)
                    group.Add(unused[j]);
            }
            if (group.Count == needed)
                return group;
        }

        var result = new List<QuestionData>(needed);
        for (int i = 0; i < needed && i < unused.Count; i++)
            result.Add(unused[i]);
        return result;
    }
}

public static class QuestionDistributorFactory
{
    public static IQuestionDistributor CreateForMode(RaceGameModeConfig config)
    {
        if (config != null && config.questionDistribution == QuestionDistributionMode.DistinctBalancedQuestionPerTeam)
            return new BalancedTeamQuestionDistributor();
        return new SharedQuestionDistributor();
    }
}
