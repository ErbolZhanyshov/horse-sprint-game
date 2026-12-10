using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Phase 21 — Scene Wiring, EditMode Unit Test Suite & Live Play Mode Verifier
/// for the Kyrgyz At Chabysh Question System & Dual Game Mode Architecture.
///
/// Menu items:
///   KyrgyzWorld/Phase 21/1. Wire Question & Game Mode Architecture into Race Scene
///   KyrgyzWorld/Phase 21/2. Run EditMode Unit Tests (Questions & Dual Modes)
///   KyrgyzWorld/Phase 21/3. Wire & Run Full EditMode + PlayMode Verification Suite
///
/// Flag trigger (for automated verification in running Unity Editor):
///   /tmp/run_phase21_verify.flag
/// </summary>
[InitializeOnLoad]
public static class SetupAndVerifyPhase21Questions
{
    private const string ScenePath   = "Assets/KyrgyzWorld/Scenes/KyrgyzWorld_10Horse_Lineup_Test.unity";
    private const string FlagFile    = "/tmp/run_phase21_verify.flag";
    private const string ScratchDir  = "/Users/bozui/.gemini/antigravity/brain/a39ee040-45f8-4440-b290-b71c2c8ae14c/scratch";
    private const string ReportFile  = ScratchDir + "/phase21_verify_results.txt";
    private const string UnitFile    = ScratchDir + "/phase21_unit_results.txt";
    private const string SessionKey  = "Phase21_PlayMode_Verify_Active";

    private enum PlayStage
    {
        Idle,
        Warmup,
        VerifyPreservedSystems,
        Format1StartCountdown,
        Format1WaitRacing,
        Format1TestSharedRoundAndPause,
        Format1TestResumeAndTimeout,
        Format1ResetAndSwitchToFormat2,
        Format2StartCountdown,
        Format2WaitRacing,
        Format2TestDistinctBalancedTeams,
        Format2RaceToFinish,
        RestoreFormat1TenHorses,
        CompleteAndExit
    }

    private static PlayStage _stage = PlayStage.Idle;
    private static double _stageStart;
    private static bool _hooked;
    private static int _runtimeErrors;
    private static int _runtimeExceptions;

    private static readonly List<(string name, bool passed, string detail)> _playChecks =
        new List<(string, bool, string)>();

    // Runtime scene refs
    private static TenHorseRaceManager _race;
    private static RaceFlowController _flow;
    private static RaceParticipantManager _participants;
    private static RaceGameModeController _modeCtrl;
    private static QuestionRoundManager _roundMgr;
    private static QuestionRaceBridge _bridge;
    private static KyrgyzMobileRaceHUD _mobileHud;
    private static KyrgyzRaceAudioManager _audio;
    private static HorseHoofAudioMixer _hoofMixer;

    // Cross-stage verification fields
    private static float _pausedTimerSnapshot;
    private static float _pausedRoundElapsedSnapshot;
    private static string _f2Round0Ids;

    static SetupAndVerifyPhase21Questions()
    {
        EditorApplication.delayCall += OnEditorDelayCall;
    }

    private static void OnEditorDelayCall()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode && SessionState.GetBool(SessionKey, false))
        {
            AttachPlayLoop();
            if (EditorApplication.isPlaying && _stage == PlayStage.Idle)
                BeginPlayModeVerification();
            return;
        }

        if (File.Exists(FlagFile) && !EditorApplication.isPlayingOrWillChangePlaymode)
        {
            File.Delete(FlagFile);
            WireAndRunFullVerification();
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    // 1. NON-DESTRUCTIVE SCENE WIRING
    // ═══════════════════════════════════════════════════════════════════════
    [MenuItem("KyrgyzWorld/Phase 21/1. Wire Question & Game Mode Architecture into Race Scene")]
    public static void WireScene()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[Phase21] Exit Play Mode before wiring scene.");
            return;
        }

        var scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        var race = UnityEngine.Object.FindAnyObjectByType<TenHorseRaceManager>();
        var flow = UnityEngine.Object.FindAnyObjectByType<RaceFlowController>();
        var participants = UnityEngine.Object.FindAnyObjectByType<RaceParticipantManager>();
        var mobileHud = UnityEngine.Object.FindAnyObjectByType<KyrgyzMobileRaceHUD>();

        if (race == null || flow == null)
        {
            Debug.LogError("[Phase21] Missing TenHorseRaceManager or RaceFlowController in target scene.");
            return;
        }

        var host = race.gameObject;
        var modeCtrl = host.GetComponent<RaceGameModeController>() ?? host.AddComponent<RaceGameModeController>();
        var roundMgr = host.GetComponent<QuestionRoundManager>() ?? host.AddComponent<QuestionRoundManager>();
        var bridge   = host.GetComponent<QuestionRaceBridge>() ?? host.AddComponent<QuestionRaceBridge>();

        modeCtrl.raceManager = race;
        modeCtrl.flowController = flow;
        modeCtrl.participantManager = participants;
        modeCtrl.activeConfig = RaceGameModeConfig.CreateMobileIndividualPreset(10, race.configuredQuestionCount, 20f);
        modeCtrl.applyConfigOnStart = true;

        roundMgr.gameModeController = modeCtrl;
        roundMgr.defaultQuestionResourcePath = QuestionBankLoader.DefaultSampleResourcePath;
        roundMgr.autoEndRoundWhenAllAnswered = true;
        roundMgr.tickTimerInUpdate = true;

        bridge.gameModeController = modeCtrl;
        bridge.questionRoundManager = roundMgr;
        bridge.flowController = flow;
        bridge.raceManager = race;
        bridge.participantManager = participants;
        bridge.syncWithRaceFlowLifecycle = true;
        bridge.autoStartFirstRoundOnRaceStart = false;

        if (mobileHud != null)
        {
            mobileHud.gameModeController = modeCtrl;
            EditorUtility.SetDirty(mobileHud);
        }

        EditorUtility.SetDirty(modeCtrl);
        EditorUtility.SetDirty(roundMgr);
        EditorUtility.SetDirty(bridge);
        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();

        Debug.Log($"[Phase21] Wired RaceGameModeController, QuestionRoundManager & QuestionRaceBridge cleanly (saved={saved}).");
    }

    // ═══════════════════════════════════════════════════════════════════════
    // 2. EDITMODE UNIT TEST SUITE (ALL QUESTION & MODE RULES)
    // ═══════════════════════════════════════════════════════════════════════
    [MenuItem("KyrgyzWorld/Phase 21/2. Run EditMode Unit Tests (Questions & Dual Modes)")]
    public static bool RunAllUnitTests()
    {
        Directory.CreateDirectory(ScratchDir);
        var results = new List<(string name, bool passed, string detail)>();

        void Record(string name, bool passed, string detail)
        {
            results.Add((name, passed, detail));
            if (!passed) Debug.LogError($"[Phase21 Unit FAIL] {name}: {detail}");
            else Debug.Log($"[Phase21 Unit PASS] {name}: {detail}");
        }

        // U1: Game Mode Presets & Invariants (Format 1 vs Format 2)
        {
            var m1 = RaceGameModeConfig.CreateMobileIndividualPreset(10, 15);
            var m2a = RaceGameModeConfig.CreateInteractiveBoardTeamPreset(2, 10);
            var m2b = RaceGameModeConfig.CreateInteractiveBoardTeamPreset(3, 12);

            bool ok = m1.gameMode == RaceGameMode.MobileIndividualRace
                      && !m1.showQuestionsOnMainDisplay
                      && !m1.showAnswerButtonsOnMainDisplay
                      && m1.questionDistribution == QuestionDistributionMode.SharedQuestionAllPlayers
                      && m1.GetActiveHorseNumbers().Count == 10
                      && m2a.gameMode == RaceGameMode.InteractiveBoardTeamRace
                      && m2a.showQuestionsOnMainDisplay
                      && m2a.showAnswerButtonsOnMainDisplay
                      && m2a.questionDistribution == QuestionDistributionMode.DistinctBalancedQuestionPerTeam
                      && m2a.GetActiveHorseNumbers().Count == 2
                      && m2b.GetActiveHorseNumbers().Count == 3;
            Record("U01_GameModePresetsAndInvariants", ok,
                $"M1(horses={m1.GetActiveHorseNumbers().Count},showQ={m1.showQuestionsOnMainDisplay}), M2_2T(horses={m2a.GetActiveHorseNumbers().Count},showQ={m2a.showQuestionsOnMainDisplay}), M2_3T(horses={m2b.GetActiveHorseNumbers().Count})");
        }

        // U2: Mode Normalization Clamps Invalid Team Counts & Enforces Format 1 Privacy
        {
            var brokenM1 = new RaceGameModeConfig
            {
                gameMode = RaceGameMode.MobileIndividualRace,
                activeIndividualPlayerCount = 99,
                showQuestionsOnMainDisplay = true,
                showAnswerButtonsOnMainDisplay = true
            };
            brokenM1.ValidateAndNormalize(out _);

            var brokenM2 = new RaceGameModeConfig
            {
                gameMode = RaceGameMode.InteractiveBoardTeamRace,
                teamCount = 5
            };
            bool validRaw = brokenM2.ValidateAndNormalize(out _);

            bool ok = brokenM1.activeIndividualPlayerCount == 10
                      && !brokenM1.showQuestionsOnMainDisplay
                      && !brokenM1.showAnswerButtonsOnMainDisplay
                      && !validRaw
                      && brokenM2.teamCount == 3
                      && brokenM2.teams.Count == 3;
            Record("U02_ModeConfigNormalization", ok,
                $"M1 clamped={brokenM1.activeIndividualPlayerCount}/showQ={brokenM1.showQuestionsOnMainDisplay}; M2 rejectedRaw={!validRaw}/clamped={brokenM2.teamCount}");
        }

        // U3: Question Loading from Resources JSON + Round-Trip Serialization
        {
            bool loaded = QuestionBankLoader.TryLoadFromResources(QuestionBankLoader.DefaultSampleResourcePath, out var bank, out var errs);
            string serialized = loaded ? QuestionBankLoader.ToJson(bank, prettyPrint: false) : "";
            QuestionBankPayload bank2 = null;
            List<string> errs2 = null;
            bool reloaded = loaded && QuestionBankLoader.TryLoadFromJson(serialized, out bank2, out errs2);

            bool ok = loaded && reloaded && bank != null && bank2 != null
                      && bank.questions.Count == 12
                      && bank2.questions.Count == 12
                      && bank.questions[0].questionId == bank2.questions[0].questionId
                      && bank.questions[0].options.Count == 4
                      && !string.IsNullOrEmpty(bank.questions[0].explanation);
            Record("U03_JsonResourceLoadAndRoundTrip", ok,
                $"loaded={loaded}, reloaded={reloaded}, count={(bank != null ? bank.questions.Count : 0)}, errs={errs.Count}");
        }

        // U4: Raw JSON Array Import + Difficulty Label Normalization (Flutter-Ready)
        {
            string rawArrayJson = "[" +
                "{\"questionId\":\"FL-01\",\"questionText\":\"2 + 2 = ?\",\"options\":[\"3\",\"4\"],\"correctOptionIndex\":1,\"difficultyLabel\":\"easy\",\"pointValue\":50}," +
                "{\"questionId\":\"FL-02\",\"questionText\":\"5 x 3 = ?\",\"options\":[\"10\",\"15\",\"20\"],\"correctOptionIndex\":1,\"difficultyLabel\":\"hard\",\"pointValue\":150}" +
                "]";
            bool ok = QuestionBankLoader.TryLoadFromJson(rawArrayJson, out var bank, out var errs)
                      && bank.questions.Count == 2
                      && bank.questions[0].options.Count == 2
                      && bank.questions[0].difficulty == QuestionDifficulty.Easy
                      && bank.questions[1].options.Count == 3
                      && bank.questions[1].difficulty == QuestionDifficulty.Hard;
            Record("U04_RawArrayAndDifficultyLabelImport", ok,
                $"count={(bank != null ? bank.questions.Count : 0)}, errs={errs.Count}");
        }

        // U5: Invalid Question JSON Rejection (<2 options, >4 options, bad index, duplicate ID)
        {
            string tooFewOpts = "{\"questions\":[{\"questionId\":\"BAD-1\",\"questionText\":\"Q\",\"options\":[\"Only1\"],\"correctOptionIndex\":0}]}";
            string tooManyOpts = "{\"questions\":[{\"questionId\":\"BAD-2\",\"questionText\":\"Q\",\"options\":[\"A\",\"B\",\"C\",\"D\",\"E\"],\"correctOptionIndex\":0}]}";
            string badIndex = "{\"questions\":[{\"questionId\":\"BAD-3\",\"questionText\":\"Q\",\"options\":[\"A\",\"B\"],\"correctOptionIndex\":2}]}";
            string dupIds = "{\"questions\":[{\"questionId\":\"DUP\",\"questionText\":\"Q1\",\"options\":[\"A\",\"B\"],\"correctOptionIndex\":0},{\"questionId\":\"DUP\",\"questionText\":\"Q2\",\"options\":[\"C\",\"D\"],\"correctOptionIndex\":1}]}";

            bool r1 = !QuestionBankLoader.TryLoadFromJson(tooFewOpts, out _, out _);
            bool r2 = !QuestionBankLoader.TryLoadFromJson(tooManyOpts, out _, out _);
            bool r3 = !QuestionBankLoader.TryLoadFromJson(badIndex, out _, out _);
            bool r4 = !QuestionBankLoader.TryLoadFromJson(dupIds, out _, out _);
            bool r5 = !QuestionBankLoader.TryLoadFromJson("{broken json", out _, out _);

            bool ok = r1 && r2 && r3 && r4 && r5;
            Record("U05_InvalidQuestionJsonRejection", ok,
                $"<2Opts={r1}, >4Opts={r2}, badIdx={r3}, dupId={r4}, malformed={r5}");
        }

        // Temporary GameObject for deterministic QuestionRoundManager unit tests
        var host = new GameObject("_Phase21_UnitTestHost");
        try
        {
            var qrm = host.AddComponent<QuestionRoundManager>();
            qrm.tickTimerInUpdate = false;
            var sampleBank = QuestionBankLoader.CreateBuiltInSampleBank();

            // U6: Format 1 (MobileIndividualRace) Shared Question + Individual Tracking + Correct/Incorrect
            {
                var cfg = RaceGameModeConfig.CreateMobileIndividualPreset(4, 3, 20f);
                var players = new List<RaceCompetitorSlot>
                {
                    new RaceCompetitorSlot("STU-01", "Aibek", 1, false),
                    new RaceCompetitorSlot("STU-02", "Aizada", 2, false),
                    new RaceCompetitorSlot("STU-03", "Nurlan", 3, false),
                    new RaceCompetitorSlot("STU-04", "Bermet", 4, false)
                };

                int correctEvents = 0, incorrectEvents = 0, roundEndedEvents = 0;
                qrm.OnCorrectAnswer += _ => correctEvents++;
                qrm.OnIncorrectAnswer += _ => incorrectEvents++;
                qrm.OnRoundEnded += _ => roundEndedEvents++;

                qrm.InitializeSession(cfg, players, sampleBank.questions);
                bool started = qrm.StartNextRound();

                var q1 = qrm.GetAssignedQuestion("STU-01");
                var q2 = qrm.GetAssignedQuestion("STU-02");
                var q3 = qrm.GetAssignedQuestion("STU-03");
                var q4 = qrm.GetAssignedQuestion("STU-04");
                bool allSame = q1 != null && q1.questionId == q2.questionId && q2.questionId == q3.questionId && q3.questionId == q4.questionId;

                var a1 = qrm.SubmitAnswer("STU-01", q1.correctOptionIndex, q1.questionId);
                int wrongIdx = (q1.correctOptionIndex + 1) % q1.options.Count;
                var a2 = qrm.SubmitAnswer("STU-02", wrongIdx, q1.questionId);

                // U7: Duplicate Answer Prevention & Validation Guards inside same round
                var dupAttempt = qrm.SubmitAnswer("STU-01", wrongIdx, q1.questionId);
                var badOptAttempt = qrm.SubmitAnswer("STU-03", 99, q1.questionId);
                var mismatchAttempt = qrm.SubmitAnswer("STU-03", q1.correctOptionIndex, "WRONG-Q-ID");
                var unknownActorAttempt = qrm.SubmitAnswer("STU-99", 0);

                // STU-03 can still answer cleanly after invalid attempts
                var a3 = qrm.SubmitAnswer("STU-03", q1.correctOptionIndex);
                var a4 = qrm.SubmitAnswer("STU-04", wrongIdx);

                bool u6Ok = started && allSame && a1.IsCorrect && a2.IsIncorrect && a3.IsCorrect && a4.IsIncorrect
                            && correctEvents == 2 && incorrectEvents == 2
                            && roundEndedEvents == 1 && qrm.CurrentState == QuestionRoundState.Ended;
                Record("U06_MobileIndividualSharedQuestionAndScoring", u6Ok,
                    $"allSame={allSame}, correct={correctEvents}, incorrect={incorrectEvents}, state={qrm.CurrentState}");

                bool u7Ok = !dupAttempt.accepted && dupAttempt.rejectionReason == AnswerRejectionReason.DuplicateAnswer
                            && !badOptAttempt.accepted && badOptAttempt.rejectionReason == AnswerRejectionReason.InvalidOptionIndex
                            && !mismatchAttempt.accepted && mismatchAttempt.rejectionReason == AnswerRejectionReason.QuestionMismatch
                            && !unknownActorAttempt.accepted && unknownActorAttempt.rejectionReason == AnswerRejectionReason.UnknownActor;
                Record("U07_DuplicatePreventionAndAnswerValidation", u7Ok,
                    $"dup={dupAttempt.rejectionReason}, badOpt={badOptAttempt.rejectionReason}, mismatch={mismatchAttempt.rejectionReason}, unknown={unknownActorAttempt.rejectionReason}");

                // U8: Timeout + Pause/Resume Timer Handling
                int timeoutEvents = 0;
                qrm.OnAnswerTimedOut += _ => timeoutEvents++;

                bool startedR1 = qrm.StartNextRound();
                var r1q = qrm.GetAssignedQuestion("STU-01");
                bool distinctFromR0 = r1q != null && r1q.questionId != q1.questionId;

                // Only STU-01 answers before pause & timeout
                var r1a1 = qrm.SubmitAnswer("STU-01", r1q.correctOptionIndex);
                qrm.TickTimer(5f);
                qrm.PauseRound();
                var pausedSubmit = qrm.SubmitAnswer("STU-02", r1q.correctOptionIndex);
                qrm.TickTimer(100f); // must NOT advance while paused!
                bool frozeWhilePaused = Mathf.Approximately(qrm.RoundElapsedSeconds, 5f)
                                        && qrm.CurrentState == QuestionRoundState.Paused
                                        && !pausedSubmit.accepted && pausedSubmit.rejectionReason == AnswerRejectionReason.RoundPaused;

                qrm.ResumeRound();
                qrm.TickTimer(qrm.RoundTimeLimitSeconds + 1f); // trigger timeout

                bool u8Ok = startedR1 && distinctFromR0 && r1a1.IsCorrect && frozeWhilePaused
                            && timeoutEvents == 3
                            && qrm.GetActorStatus("STU-01") == ActorAnswerStatus.AnsweredCorrect
                            && qrm.GetActorStatus("STU-02") == ActorAnswerStatus.TimedOut
                            && qrm.GetActorStatus("STU-03") == ActorAnswerStatus.TimedOut
                            && qrm.GetActorStatus("STU-04") == ActorAnswerStatus.TimedOut
                            && qrm.CurrentState == QuestionRoundState.Ended;
                Record("U08_PauseFreezeAndTimeoutHandling", u8Ok,
                    $"frozeWhilePaused={frozeWhilePaused}, timeouts={timeoutEvents}, stu1={qrm.GetActorStatus("STU-01")}, stu2={qrm.GetActorStatus("STU-02")}");

                // U9: Question Progression & Session Completion
                bool allDoneFired = false;
                qrm.OnAllRoundsCompleted += () => allDoneFired = true;
                bool startedR2 = qrm.StartNextRound();
                qrm.EndCurrentRound(RoundEndReason.ManualEnd);
                bool startedR3 = qrm.StartNextRound(); // exceeds configuredQuestionCount=3

                bool u9Ok = startedR2 && !startedR3 && allDoneFired
                            && qrm.CompletedRoundsCount == 3
                            && qrm.CurrentState == QuestionRoundState.Completed;
                Record("U09_QuestionProgressionAndCompletion", u9Ok,
                    $"completedRounds={qrm.CompletedRoundsCount}, allDoneFired={allDoneFired}, extraRoundBlocked={!startedR3}");
            }

            // U10: Format 2 (InteractiveBoardTeamRace) — 2 Teams Distinct Balanced Questions
            {
                var host2 = new GameObject("_Phase21_UnitTestHost_T2");
                try
                {
                    var qrm2 = host2.AddComponent<QuestionRoundManager>();
                    qrm2.tickTimerInUpdate = false;
                    var cfg2 = RaceGameModeConfig.CreateInteractiveBoardTeamPreset(2, 4, 25f);
                    var teams2 = new List<RaceCompetitorSlot>
                    {
                        new RaceCompetitorSlot("TEAM-01", "Ak Bars", 4, true),
                        new RaceCompetitorSlot("TEAM-02", "Tulpar", 7, true)
                    };

                    qrm2.InitializeSession(cfg2, teams2, sampleBank.questions);
                    bool started = qrm2.StartNextRound();
                    var t1q = qrm2.GetAssignedQuestion("TEAM-01");
                    var t2q = qrm2.GetAssignedQuestion("TEAM-02");

                    bool distinct = t1q != null && t2q != null && t1q.questionId != t2q.questionId;
                    bool balanced = BalancedTeamQuestionDistributor.AreQuestionsBalanced(
                        new List<QuestionData> { t1q, t2q }, cfg2.maxTeamSolvingTimeDeltaSeconds, requireSameTopic: true);

                    var res1 = qrm2.SubmitAnswer("TEAM-01", t1q.correctOptionIndex);
                    var res2 = qrm2.SubmitAnswer("TEAM-02", (t2q.correctOptionIndex + 1) % t2q.options.Count);

                    bool ok = started && distinct && balanced && qrm2.CurrentRoundStrictlyBalanced
                              && res1.IsCorrect && res1.horseNumber == 4
                              && res2.IsIncorrect && res2.horseNumber == 7
                              && qrm2.CurrentState == QuestionRoundState.Ended;
                    Record("U10_TeamMode2TeamsDistinctBalanced", ok,
                        $"T1={t1q?.questionId}(H{res1.horseNumber}), T2={t2q?.questionId}(H{res2.horseNumber}), balanced={balanced}");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(host2);
                }
            }

            // U11: Format 2 (InteractiveBoardTeamRace) — 3 Teams Distinct Balanced Questions Across Multiple Rounds
            {
                var host3 = new GameObject("_Phase21_UnitTestHost_T3");
                try
                {
                    var qrm3 = host3.AddComponent<QuestionRoundManager>();
                    qrm3.tickTimerInUpdate = false;
                    var cfg3 = RaceGameModeConfig.CreateInteractiveBoardTeamPreset(3, 4, 25f);
                    var teams3 = new List<RaceCompetitorSlot>
                    {
                        new RaceCompetitorSlot("TEAM-01", "Ak Bars", 3, true),
                        new RaceCompetitorSlot("TEAM-02", "Tulpar", 5, true),
                        new RaceCompetitorSlot("TEAM-03", "Shumkar", 8, true)
                    };

                    qrm3.InitializeSession(cfg3, teams3, sampleBank.questions);

                    var seenAllRounds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    bool allRoundsBalanced = true;
                    int roundsRun = 0;

                    for (int r = 0; r < 4; r++)
                    {
                        if (!qrm3.StartNextRound()) break;
                        roundsRun++;
                        var qList = new List<QuestionData>();
                        for (int t = 0; t < teams3.Count; t++)
                        {
                            var q = qrm3.GetAssignedQuestion(teams3[t].actorId);
                            if (q == null || !seenAllRounds.Add(q.questionId))
                                allRoundsBalanced = false;
                            else
                                qList.Add(q);
                        }
                        if (!BalancedTeamQuestionDistributor.AreQuestionsBalanced(qList, cfg3.maxTeamSolvingTimeDeltaSeconds, requireSameTopic: true))
                            allRoundsBalanced = false;

                        qrm3.EndCurrentRound(RoundEndReason.ManualEnd);
                    }

                    bool ok = roundsRun == 4 && allRoundsBalanced && seenAllRounds.Count == 12;
                    Record("U11_TeamMode3TeamsMultiRoundBalancedNoRepeats", ok,
                        $"roundsRun={roundsRun}, uniqueQuestionsUsed={seenAllRounds.Count}, allRoundsBalanced={allRoundsBalanced}");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(host3);
                }
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(host);
        }

        var sb = new StringBuilder();
        int passCount = 0;
        sb.AppendLine("=== PHASE 21 EDITMODE UNIT TEST RESULTS ===");
        foreach (var r in results)
        {
            if (r.passed) passCount++;
            sb.AppendLine($"[{(r.passed ? "PASS" : "FAIL")}] {r.name} :: {r.detail}");
        }
        sb.AppendLine($"SUMMARY: {passCount}/{results.Count} PASSED");
        File.WriteAllText(UnitFile, sb.ToString());
        Debug.Log($"[Phase21] EditMode Unit Tests complete: {passCount}/{results.Count} passed -> {UnitFile}");
        return passCount == results.Count;
    }

    // ═══════════════════════════════════════════════════════════════════════
    // 3. FULL EDITMODE + LIVE PLAY MODE VERIFICATION SUITE
    // ═══════════════════════════════════════════════════════════════════════
    [MenuItem("KyrgyzWorld/Phase 21/3. Wire & Run Full EditMode + PlayMode Verification Suite")]
    public static void WireAndRunFullVerification()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[Phase21] Already in Play Mode.");
            return;
        }

        WireScene();
        RunAllUnitTests();

        var scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        SessionState.SetBool(SessionKey, true);
        AttachPlayLoop();
        EditorApplication.isPlaying = true;
    }

    private static void AttachPlayLoop()
    {
        if (_hooked) return;
        _hooked = true;
        EditorApplication.update += OnEditorUpdate;
        Application.logMessageReceived += OnLogMessage;
    }

    private static void DetachPlayLoop()
    {
        if (!_hooked) return;
        _hooked = false;
        EditorApplication.update -= OnEditorUpdate;
        Application.logMessageReceived -= OnLogMessage;
    }

    private static void OnLogMessage(string condition, string stackTrace, LogType type)
    {
        if (type == LogType.Exception) _runtimeExceptions++;
        else if (type == LogType.Error && !condition.StartsWith("[Phase21")) _runtimeErrors++;
    }

    private static void BeginPlayModeVerification()
    {
        _playChecks.Clear();
        _runtimeErrors = 0;
        _runtimeExceptions = 0;
        _f2Round0Ids = "";

        _race = UnityEngine.Object.FindAnyObjectByType<TenHorseRaceManager>();
        _flow = UnityEngine.Object.FindAnyObjectByType<RaceFlowController>();
        _participants = UnityEngine.Object.FindAnyObjectByType<RaceParticipantManager>();
        _modeCtrl = UnityEngine.Object.FindAnyObjectByType<RaceGameModeController>();
        _roundMgr = UnityEngine.Object.FindAnyObjectByType<QuestionRoundManager>();
        _bridge = UnityEngine.Object.FindAnyObjectByType<QuestionRaceBridge>();
        _mobileHud = UnityEngine.Object.FindAnyObjectByType<KyrgyzMobileRaceHUD>();
        _audio = UnityEngine.Object.FindAnyObjectByType<KyrgyzRaceAudioManager>();
        _hoofMixer = UnityEngine.Object.FindAnyObjectByType<HorseHoofAudioMixer>();

        AdvanceTo(PlayStage.Warmup);
    }

    private static void AdvanceTo(PlayStage next)
    {
        _stage = next;
        _stageStart = EditorApplication.timeSinceStartup;
    }

    private static void RecordPlay(string name, bool passed, string detail)
    {
        _playChecks.Add((name, passed, detail));
        Debug.Log($"[Phase21 Play {(passed ? "PASS" : "FAIL")}] {name}: {detail}");
    }

    private static void OnEditorUpdate()
    {
        if (!EditorApplication.isPlaying)
        {
            if (_stage != PlayStage.Idle && _stage != PlayStage.CompleteAndExit)
            {
                SessionState.SetBool(SessionKey, false);
                DetachPlayLoop();
                _stage = PlayStage.Idle;
            }
            return;
        }

        if (_stage == PlayStage.Idle)
        {
            BeginPlayModeVerification();
            return;
        }

        double elapsed = EditorApplication.timeSinceStartup - _stageStart;

        switch (_stage)
        {
            case PlayStage.Warmup:
                if (elapsed < 0.35) return;
                AdvanceTo(PlayStage.VerifyPreservedSystems);
                break;

            case PlayStage.VerifyPreservedSystems:
            {
                bool coreOk = _race != null && _flow != null && _participants != null
                              && _modeCtrl != null && _roundMgr != null && _bridge != null;
                bool horsesOk = _race != null && _race.AllHorseMovers.Count == 10 && _race.horseMovers.Count == 10;
                bool trackOk = _race != null && Mathf.Abs(_race.PhysicalTrackLength - 2000f) < 1f;
                bool audioOk = _audio != null && _hoofMixer != null;
                bool urpOk = GraphicsSettings.currentRenderPipeline != null;
                bool hudOk = _mobileHud != null && _mobileHud.isActiveAndEnabled;
                bool orientOk = !PlayerSettings.allowedAutorotateToPortrait && PlayerSettings.allowedAutorotateToLandscapeLeft;

                RecordPlay("P01_PreservedSystemsIntact",
                    coreOk && horsesOk && trackOk && audioOk && urpOk && hudOk && orientOk,
                    $"core={coreOk}, horses={(_race != null ? _race.AllHorseMovers.Count : 0)}/10, track={(_race != null ? _race.PhysicalTrackLength : 0f):F0}m, audio={audioOk}, urp={urpOk}, hud={hudOk}, landscape={orientOk}");

                // Speed up countdown for crisp test execution (restored cleanly at end)
                _flow.secondsPerCountdownStep = 0.25f;
                _flow.countdownSeconds = 1;
                AdvanceTo(PlayStage.Format1StartCountdown);
                break;
            }

            case PlayStage.Format1StartCountdown:
            {
                bool modeApplied = _modeCtrl.ConfigureMobileIndividualRace(10, 6, 4.0f);
                bool initOk = _roundMgr.InitializeFromModeController();
                bool cdOk = _flow.RequestStartCountdown();
                RecordPlay("P02_Format1StartCountdown",
                    modeApplied && initOk && cdOk && !_modeCtrl.ShowQuestionsOnMainDisplay && _race.horseMovers.Count == 10,
                    $"modeApplied={modeApplied}, init={initOk}, countdown={cdOk}, showQ={_modeCtrl.ShowQuestionsOnMainDisplay}, horses={_race.horseMovers.Count}");
                AdvanceTo(PlayStage.Format1WaitRacing);
                break;
            }

            case PlayStage.Format1WaitRacing:
                if (_flow.CurrentState != RaceFlowState.Racing)
                {
                    if (elapsed > 4.0)
                    {
                        RecordPlay("P03_Format1RacingAndSharedQuestion", false, $"Timed out waiting for Racing (state={_flow.CurrentState})");
                        AdvanceTo(PlayStage.CompleteAndExit);
                    }
                    return;
                }
                AdvanceTo(PlayStage.Format1TestSharedRoundAndPause);
                break;

            case PlayStage.Format1TestSharedRoundAndPause:
            {
                if (elapsed < 0.25) return;

                bool roundStarted = _roundMgr.StartNextRound();
                var q1 = _roundMgr.GetAssignedQuestion("STU-01");
                var q10 = _roundMgr.GetAssignedQuestion("STU-10");
                bool sharedSame = q1 != null && q10 != null && q1.questionId == q10.questionId;

                // Student 1 answers correctly -> Horse 1 enters Boost, others remain Normal
                var rCorrect = _roundMgr.SubmitAnswer("STU-01", q1.correctOptionIndex, q1.questionId, "MobilePhone");
                // Duplicate attempt from Student 1 -> must be rejected
                int wrongIdx = (q1.correctOptionIndex + 1) % q1.options.Count;
                var rDup = _roundMgr.SubmitAnswer("STU-01", wrongIdx, q1.questionId, "MobilePhone");
                // Student 2 answers incorrectly -> Horse 2 enters Slow
                var rWrong = _roundMgr.SubmitAnswer("STU-02", wrongIdx, q1.questionId, "MobilePhone");

                var h1 = _race.GetHorseByNumber(1);
                var h2 = _race.GetHorseByNumber(2);
                var h3 = _race.GetHorseByNumber(3);
                var p1 = _participants.GetParticipantById("STU-01");
                var p2 = _participants.GetParticipantById("STU-02");

                bool ok = roundStarted && sharedSame
                          && rCorrect.IsCorrect && !rDup.accepted && rDup.rejectionReason == AnswerRejectionReason.DuplicateAnswer
                          && rWrong.IsIncorrect
                          && h1 != null && h1.speedState == HorseSpeedState.Boost
                          && h2 != null && h2.speedState == HorseSpeedState.Slow
                          && h3 != null && h3.speedState == HorseSpeedState.Normal
                          && p1 != null && p1.correctAnswers == 1 && p1.incorrectAnswers == 0
                          && p2 != null && p2.incorrectAnswers == 1;

                RecordPlay("P03_Format1SharedQuestionBoostPenaltyAndDupGuard", ok,
                    $"shared={sharedSame}, H1={h1?.speedState}, H2={h2?.speedState}, H3={h3?.speedState}, P1={p1?.correctAnswers}C/{p1?.incorrectAnswers}I, dup={rDup.rejectionReason}");

                // Test Pause freezes BOTH race and question round
                _flow.RequestPause();
                _pausedTimerSnapshot = _race.raceTimer;
                _pausedRoundElapsedSnapshot = _roundMgr.RoundElapsedSeconds;
                AdvanceTo(PlayStage.Format1TestResumeAndTimeout);
                break;
            }

            case PlayStage.Format1TestResumeAndTimeout:
            {
                if (elapsed < 0.35) return;

                bool pausedClean = _flow.CurrentState == RaceFlowState.Paused
                                   && _roundMgr.CurrentState == QuestionRoundState.Paused
                                   && Mathf.Abs(_race.raceTimer - _pausedTimerSnapshot) < 0.001f
                                   && Mathf.Abs(_roundMgr.RoundElapsedSeconds - _pausedRoundElapsedSnapshot) < 0.001f;

                _flow.RequestResume();
                bool resumedClean = _flow.CurrentState == RaceFlowState.Racing
                                    && _roundMgr.CurrentState == QuestionRoundState.Active;

                // Trigger deterministic timeout for remaining 8 unanswered students
                _roundMgr.TickTimer(_roundMgr.RoundTimeLimitSeconds + 0.5f);
                var h3 = _race.GetHorseByNumber(3);

                bool timeoutOk = _roundMgr.CurrentState == QuestionRoundState.Ended
                                 && _roundMgr.GetActorStatus("STU-03") == ActorAnswerStatus.TimedOut
                                 && _bridge.TimeoutEventsProcessed == 8
                                 && _bridge.TimeoutPenaltiesApplied == 8
                                 && h3 != null && h3.speedState == HorseSpeedState.Slow;

                RecordPlay("P04_Format1PauseResumeAndTimeoutHorsePenalty",
                    pausedClean && resumedClean && timeoutOk,
                    $"paused={pausedClean}, resumed={resumedClean}, timeouts={_bridge.TimeoutEventsProcessed}, penalties={_bridge.TimeoutPenaltiesApplied}, H3={h3?.speedState}");

                AdvanceTo(PlayStage.Format1ResetAndSwitchToFormat2);
                break;
            }

            case PlayStage.Format1ResetAndSwitchToFormat2:
            {
                _flow.RequestReset();
                bool resetOk = _flow.CurrentState == RaceFlowState.Ready
                               && _roundMgr.CurrentState == QuestionRoundState.Idle
                               && _bridge.CorrectEventsApplied == 0;

                // Switch cleanly to Format 2: Interactive Board Team Race (3 teams)
                bool switched = _modeCtrl.ConfigureInteractiveBoardTeamRace(3, 4, 20f);
                bool init2 = _roundMgr.InitializeFromModeController();

                bool teamSetupOk = switched && init2
                                   && _modeCtrl.ActiveMode == RaceGameMode.InteractiveBoardTeamRace
                                   && _modeCtrl.ShowQuestionsOnMainDisplay
                                   && _modeCtrl.ShowAnswerButtonsOnMainDisplay
                                   && _race.horseMovers.Count == 3
                                   && _race.AllHorseMovers.Count == 10;

                RecordPlay("P05_ResetAndSwitchToFormat2ThreeTeams",
                    resetOk && teamSetupOk,
                    $"resetOk={resetOk}, activeHorses={_race.horseMovers.Count}, preservedTotal={_race.AllHorseMovers.Count}, showQ={_modeCtrl.ShowQuestionsOnMainDisplay}");

                AdvanceTo(PlayStage.Format2StartCountdown);
                break;
            }

            case PlayStage.Format2StartCountdown:
                _flow.RequestStartCountdown();
                AdvanceTo(PlayStage.Format2WaitRacing);
                break;

            case PlayStage.Format2WaitRacing:
                if (_flow.CurrentState != RaceFlowState.Racing)
                {
                    if (elapsed > 4.0)
                    {
                        RecordPlay("P06_Format2DistinctBalancedTeamRound", false, $"Timed out waiting for Format 2 Racing (state={_flow.CurrentState})");
                        AdvanceTo(PlayStage.CompleteAndExit);
                    }
                    return;
                }
                AdvanceTo(PlayStage.Format2TestDistinctBalancedTeams);
                break;

            case PlayStage.Format2TestDistinctBalancedTeams:
            {
                if (elapsed < 0.25) return;

                bool r0Started = _roundMgr.StartNextRound();
                var qt1 = _roundMgr.GetAssignedQuestion("TEAM-01");
                var qt2 = _roundMgr.GetAssignedQuestion("TEAM-02");
                var qt3 = _roundMgr.GetAssignedQuestion("TEAM-03");

                bool distinct = qt1 != null && qt2 != null && qt3 != null
                                && qt1.questionId != qt2.questionId
                                && qt2.questionId != qt3.questionId
                                && qt1.questionId != qt3.questionId;
                bool balanced = distinct && BalancedTeamQuestionDistributor.AreQuestionsBalanced(
                    new List<QuestionData> { qt1, qt2, qt3 }, 2.0f, requireSameTopic: true);
                _f2Round0Ids = $"{qt1?.questionId},{qt2?.questionId},{qt3?.questionId}";

                // Team 1 correct (Horse 3 -> Boost), Team 2 incorrect (Horse 5 -> Slow), Team 3 times out (Horse 8 -> Slow)
                var resT1 = _roundMgr.SubmitAnswer("TEAM-01", qt1.correctOptionIndex, qt1.questionId, "BoardTouch");
                var resT2 = _roundMgr.SubmitAnswer("TEAM-02", (qt2.correctOptionIndex + 1) % qt2.options.Count, qt2.questionId, "BoardTouch");
                _roundMgr.TickTimer(_roundMgr.RoundTimeLimitSeconds + 0.5f);

                var hT1 = _race.GetHorseByNumber(3);
                var hT2 = _race.GetHorseByNumber(5);
                var hT3 = _race.GetHorseByNumber(8);
                var team1 = _modeCtrl.GetTeamById("TEAM-01");
                var team2 = _modeCtrl.GetTeamById("TEAM-02");
                var team3 = _modeCtrl.GetTeamById("TEAM-03");

                // Start Round 1 and confirm progression with distinct non-repeating questions
                bool r1Started = _roundMgr.StartNextRound();
                var r1t1 = _roundMgr.GetAssignedQuestion("TEAM-01");
                bool progressed = r1Started && r1t1 != null && !_f2Round0Ids.Contains(r1t1.questionId);

                bool ok = r0Started && distinct && balanced
                          && resT1.IsCorrect && resT2.IsIncorrect
                          && hT1 != null && hT1.speedState == HorseSpeedState.Boost
                          && hT2 != null && hT2.speedState == HorseSpeedState.Slow
                          && hT3 != null && hT3.speedState == HorseSpeedState.Slow
                          && team1 != null && team1.correctAnswers == 1 && team1.totalPoints == qt1.pointValue
                          && team2 != null && team2.incorrectAnswers == 1
                          && team3 != null && team3.timeoutCount == 1
                          && progressed;

                RecordPlay("P06_Format2DistinctBalancedTeamsAndProgression", ok,
                    $"R0=[{_f2Round0Ids}], balanced={balanced}, H3={hT1?.speedState}, H5={hT2?.speedState}, H8={hT3?.speedState}, R1_T1={r1t1?.questionId}");

                // Advance all 3 team horses near the finish line so we verify clean 3-horse race completion
                for (int i = 0; i < _race.horseMovers.Count; i++)
                    _race.horseMovers[i].distanceTraveled = Mathf.Max(0f, _race.finishDistance - 4.0f - i * 1.5f);

                AdvanceTo(PlayStage.Format2RaceToFinish);
                break;
            }

            case PlayStage.Format2RaceToFinish:
            {
                if (_flow.CurrentState != RaceFlowState.Finished)
                {
                    if (elapsed > 6.0)
                    {
                        RecordPlay("P07_Format2ThreeHorseFinish", false, $"Did not finish within 6s (state={_flow.CurrentState}, fin={_race.finishedCount}/{_race.horseMovers.Count})");
                        AdvanceTo(PlayStage.RestoreFormat1TenHorses);
                    }
                    return;
                }

                bool finOk = _race.finishedCount == 3
                             && _race.finishOrder.Count == 3
                             && _roundMgr.CurrentState != QuestionRoundState.Active;
                RecordPlay("P07_Format2ThreeHorseFinish", finOk,
                    $"finished={_race.finishedCount}/{_race.horseMovers.Count}, winner=H{_race.finishOrder[0].horseNumber}, roundState={_roundMgr.CurrentState}");

                AdvanceTo(PlayStage.RestoreFormat1TenHorses);
                break;
            }

            case PlayStage.RestoreFormat1TenHorses:
            {
                _flow.RequestReset();
                bool restored = _modeCtrl.ConfigureMobileIndividualRace(10, 15, 20f);
                bool allTenBack = restored && _race.horseMovers.Count == 10 && _race.AllHorseMovers.Count == 10;
                RecordPlay("P08_RestoreFormat1AllTenHorses", allTenBack,
                    $"restored={restored}, active={_race.horseMovers.Count}, total={_race.AllHorseMovers.Count}");

                RecordPlay("P09_ZeroRuntimeErrorsOrExceptions",
                    _runtimeErrors == 0 && _runtimeExceptions == 0,
                    $"errors={_runtimeErrors}, exceptions={_runtimeExceptions}");

                AdvanceTo(PlayStage.CompleteAndExit);
                break;
            }

            case PlayStage.CompleteAndExit:
                WriteFinalReport();
                SessionState.SetBool(SessionKey, false);
                DetachPlayLoop();
                _stage = PlayStage.Idle;
                EditorApplication.isPlaying = false;
                break;
        }
    }

    private static void WriteFinalReport()
    {
        Directory.CreateDirectory(ScratchDir);
        var sb = new StringBuilder();
        sb.AppendLine("=== PHASE 21 FULL VERIFICATION REPORT ===");
        if (File.Exists(UnitFile))
        {
            sb.AppendLine(File.ReadAllText(UnitFile));
        }

        sb.AppendLine("=== PHASE 21 LIVE PLAY MODE VERIFICATION RESULTS ===");
        int passed = 0;
        for (int i = 0; i < _playChecks.Count; i++)
        {
            var c = _playChecks[i];
            if (c.passed) passed++;
            sb.AppendLine($"[{(c.passed ? "PASS" : "FAIL")}] {c.name} :: {c.detail}");
        }
        sb.AppendLine($"PLAY MODE SUMMARY: {passed}/{_playChecks.Count} PASSED");
        File.WriteAllText(ReportFile, sb.ToString());
        Debug.Log($"[Phase21] Full verification complete ({passed}/{_playChecks.Count} Play Mode checks passed) -> {ReportFile}");
    }
}
