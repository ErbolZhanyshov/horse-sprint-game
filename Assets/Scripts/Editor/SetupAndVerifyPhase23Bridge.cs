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
/// Phase 23 — Scene Wiring, EditMode Unit Suite & Live Play Mode Verification for
/// External Question Bank Import, Bank Selection, Custom Team/Participant Names,
/// and Flutter–Unity Bridge Abstraction (plus Phase 21 & Phase 22 regression verification).
///
/// Menu:
///   KyrgyzWorld/Phase 23/1. Wire External Question Bank & Flutter Bridge into Scene
///   KyrgyzWorld/Phase 23/2. Run Phase 23 EditMode Unit Tests
///   KyrgyzWorld/Phase 23/3. Wire & Run Full Phase 23 Verification Suite (EditMode + PlayMode)
///
/// Flag trigger:
///   /tmp/run_phase23_verify.flag
/// </summary>
[InitializeOnLoad]
public static class SetupAndVerifyPhase23Bridge
{
    private const string ScenePath   = "Assets/KyrgyzWorld/Scenes/KyrgyzWorld_10Horse_Lineup_Test.unity";
    private const string FlagFile    = "/tmp/run_phase23_verify.flag";
    private const string ScratchDir  = "/Users/bozui/.gemini/antigravity/brain/a39ee040-45f8-4440-b290-b71c2c8ae14c/scratch";
    private const string UnitFile    = ScratchDir + "/phase23_unit_results.txt";
    private const string ReportFile  = ScratchDir + "/phase23_verify_results.txt";
    private const string SessionKey  = "Phase23_Bridge_Verify_Active";

    private const string ExFormat1Path  = "Questions/Examples/example_format1_mobile_individual";
    private const string ExFormat2T2Path = "Questions/Examples/example_format2_interactive_board_2teams";
    private const string ExFormat2T3Path = "Questions/Examples/example_format2_interactive_board_3teams";

    private enum PlayStage
    {
        Idle,
        Warmup,
        VerifyPreservedSystems,
        BridgeImportFormat2ThreeTeamsAndStart,
        WaitFormat2RacingAndRound0,
        VerifyFormat2CustomTeamsAndAnswers,
        WaitFormat2FinishAndSkipSpotlight,
        VerifyFormat2FinalStandingsAndBridgeResults,
        BridgeImportFormat1AndStart,
        WaitFormat1Racing,
        VerifyFormat1CustomNamesSharedRound,
        SwitchBankAndVerifyTwoTeamMode,
        RestoreDefaultsAndComplete,
        ExitPlayMode
    }

    private static PlayStage _stage = PlayStage.Idle;
    private static double _stageStart;
    private static bool _hooked;
    private static int _runtimeErrors;
    private static int _runtimeExceptions;
    private static readonly List<(string name, bool passed, string detail)> _playChecks =
        new List<(string, bool, string)>();

    // Runtime refs
    private static TenHorseRaceManager _race;
    private static RaceFlowController _flow;
    private static RaceParticipantManager _participants;
    private static RaceGameModeController _modeCtrl;
    private static QuestionRoundManager _roundMgr;
    private static QuestionBankManager _bankMgr;
    private static InteractiveBoardSessionController _session;
    private static InteractiveBoardHUD _boardHud;
    private static KyrgyzMobileRaceHUD _mobileHud;
    private static FlutterUnityBridgeController _bridgeCtrl;
    private static RaceCinematicDirector _director;
    private static KyrgyzRaceAudioManager _audio;
    private static HorseHoofAudioMixer _hoofMixer;
    private static MockFlutterBridgeTransport _mockTransport;

    static SetupAndVerifyPhase23Bridge()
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

        // Trigger Phase 23 EditMode + PlayMode full verification (isolated unit test host)
        if (File.Exists(FlagFile) && !EditorApplication.isPlayingOrWillChangePlaymode)
        {
            File.Delete(FlagFile);
            WireAndRunFullVerification();
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    // 1. NON-DESTRUCTIVE SCENE WIRING
    // ═══════════════════════════════════════════════════════════════════════
    [MenuItem("KyrgyzWorld/Phase 23/1. Wire External Question Bank & Flutter Bridge into Scene")]
    public static void WireScene()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[Phase23] Exit Play Mode first.");
            return;
        }

        // Ensure Phase 21 & Phase 22 components and updated Teacher Setup bank pill are wired cleanly
        Phase22InteractiveBoardBuilder.BuildAndWireScene();

        var scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        var race         = UnityEngine.Object.FindAnyObjectByType<TenHorseRaceManager>();
        var flow         = UnityEngine.Object.FindAnyObjectByType<RaceFlowController>();
        var participants = UnityEngine.Object.FindAnyObjectByType<RaceParticipantManager>();
        var modeCtrl     = UnityEngine.Object.FindAnyObjectByType<RaceGameModeController>();
        var roundMgr     = UnityEngine.Object.FindAnyObjectByType<QuestionRoundManager>();
        var session      = UnityEngine.Object.FindAnyObjectByType<InteractiveBoardSessionController>();
        var boardHud     = UnityEngine.Object.FindAnyObjectByType<InteractiveBoardHUD>();

        if (race == null || modeCtrl == null || roundMgr == null)
        {
            Debug.LogError("[Phase23] Missing core Phase 21/22 components in scene.");
            return;
        }

        var host = race.gameObject;
        var bankMgr = host.GetComponent<QuestionBankManager>() ?? host.AddComponent<QuestionBankManager>();
        var bridgeCtrl = host.GetComponent<FlutterUnityBridgeController>() ?? host.AddComponent<FlutterUnityBridgeController>();

        bankMgr.flowController = flow;
        bankMgr.gameModeController = modeCtrl;
        bankMgr.questionRoundManager = roundMgr;
        bankMgr.participantManager = participants;

        bridgeCtrl.questionBankManager = bankMgr;
        bridgeCtrl.gameModeController = modeCtrl;
        bridgeCtrl.participantManager = participants;
        bridgeCtrl.interactiveBoardSession = session;
        bridgeCtrl.questionRoundManager = roundMgr;
        bridgeCtrl.flowController = flow;
        bridgeCtrl.raceManager = race;

        if (session != null)
        {
            session.questionBankManager = bankMgr;
            EditorUtility.SetDirty(session);
        }
        if (boardHud != null)
        {
            boardHud.questionBankManager = bankMgr;
            EditorUtility.SetDirty(boardHud);
        }

        EditorUtility.SetDirty(bankMgr);
        EditorUtility.SetDirty(bridgeCtrl);
        // Ensure all 10 horses are active in the saved scene (Format 1 default)
        var allLaneIds = race.GetComponentsInChildren<HorseLaneIdentity>(true);
        for (int i = 0; i < allLaneIds.Length; i++)
            if (allLaneIds[i] != null && !allLaneIds[i].gameObject.activeSelf)
                allLaneIds[i].gameObject.SetActive(true);
        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();

        Debug.Log($"[Phase23] Wired QuestionBankManager & FlutterUnityBridgeController cleanly (saved={saved}).");
    }

    // ═══════════════════════════════════════════════════════════════════════
    // 2. EDITMODE UNIT TESTS (ALL TASK 9 SCHEMA, IMPORT, NAMES & BRIDGE CHECKS)
    // ═══════════════════════════════════════════════════════════════════════
    [MenuItem("KyrgyzWorld/Phase 23/2. Run Phase 23 EditMode Unit Tests")]
    public static bool RunAllUnitTests()
    {
        Directory.CreateDirectory(ScratchDir);
        var results = new List<(string name, bool passed, string detail)>();

        void Record(string name, bool passed, string detail)
        {
            results.Add((name, passed, detail));
            if (!passed) Debug.LogError($"[Phase23 Unit FAIL] {name}: {detail}");
            else Debug.Log($"[Phase23 Unit PASS] {name}: {detail}");
        }

        // U01: Regression — Phase 21 EditMode Unit Tests
        {
            bool p21Ok = SetupAndVerifyPhase21Questions.RunAllUnitTests();
            Record("U01_Phase21UnitTestsRegression", p21Ok, $"phase21UnitsPassed={p21Ok}");
        }

        // U02: Valid Format 1 Example JSON Import
        {
            var asset = Resources.Load<TextAsset>(ExFormat1Path);
            var res = asset != null ? ExternalQuestionBankImporter.ParseAndValidate(asset.text) : new QuestionBankImportResult();
            bool ok = asset != null && res.success
                      && res.bankId == "FLUTTER-F1-KYRGYZ-HIST-01"
                      && res.questionCount == 6
                      && res.hasTargetMode && res.targetMode == RaceGameMode.MobileIndividualRace
                      && res.package.participantNames.Count == 10
                      && res.package.participantNames[0] == "Alina";
            Record("U02_ValidFormat1ExampleJsonImport", ok,
                $"success={res.success}, bankId={res.bankId}, Q={res.questionCount}, participants={res.package?.participantNames?.Count}");
        }

        // U03: Valid Format 2 (2 Teams) Example JSON Import & Balance Check
        {
            var asset = Resources.Load<TextAsset>(ExFormat2T2Path);
            var res = asset != null ? ExternalQuestionBankImporter.ParseAndValidate(asset.text) : new QuestionBankImportResult();
            bool ok = asset != null && res.success
                      && res.bankId == "FLUTTER-F2-TEAM2-DUEL-01"
                      && res.questionCount == 6
                      && res.targetMode == RaceGameMode.InteractiveBoardTeamRace
                      && res.targetTeamCount == 2
                      && res.package.teamNames.Count == 2
                      && res.package.teamNames[0] == "Alparslanlar"
                      && res.warnings.Count == 0;
            Record("U03_ValidFormat2TwoTeamJsonImport", ok,
                $"success={res.success}, Q={res.questionCount}, teams={res.targetTeamCount}, warnings={res.warnings.Count}");
        }

        // U04: Valid Format 2 (3 Teams) Example JSON Import & Balance Check
        {
            var asset = Resources.Load<TextAsset>(ExFormat2T3Path);
            var res = asset != null ? ExternalQuestionBankImporter.ParseAndValidate(asset.text) : new QuestionBankImportResult();
            bool ok = asset != null && res.success
                      && res.bankId == "FLUTTER-F2-TEAM3-CUP-01"
                      && res.questionCount == 9
                      && res.targetMode == RaceGameMode.InteractiveBoardTeamRace
                      && res.targetTeamCount == 3
                      && res.package.teamNames.Count == 3
                      && res.package.teamNames[2] == "Kartallar"
                      && res.warnings.Count == 0;
            Record("U04_ValidFormat2ThreeTeamJsonImport", ok,
                $"success={res.success}, Q={res.questionCount}, teams={res.targetTeamCount}, names=[{string.Join(",", res.package?.teamNames ?? new List<string>())}]");
        }

        // U05: Invalid JSON Rejection (Malformed, Empty, Bad Schema, Missing bankId, Invalid GameMode)
        {
            var rMalformed = ExternalQuestionBankImporter.ParseAndValidate("{broken json");
            var rEmpty     = ExternalQuestionBankImporter.ParseAndValidate("");
            var rBadSchema = ExternalQuestionBankImporter.ParseAndValidate("{\"schemaVersion\":99,\"bankId\":\"B1\",\"questions\":[{\"questionId\":\"Q1\",\"questionText\":\"T\",\"options\":[\"A\",\"B\"],\"correctOptionIndex\":0}]}");
            var rNoBankId  = ExternalQuestionBankImporter.ParseAndValidate("{\"schemaVersion\":1,\"bankId\":\"\",\"questions\":[{\"questionId\":\"Q1\",\"questionText\":\"T\",\"options\":[\"A\",\"B\"],\"correctOptionIndex\":0}]}");
            var rBadMode   = ExternalQuestionBankImporter.ParseAndValidate("{\"schemaVersion\":1,\"bankId\":\"B2\",\"gameMode\":\"UnknownMode\",\"questions\":[{\"questionId\":\"Q1\",\"questionText\":\"T\",\"options\":[\"A\",\"B\"],\"correctOptionIndex\":0}]}");

            bool ok = !rMalformed.success && !rEmpty.success && !rBadSchema.success && !rNoBankId.success && !rBadMode.success;
            Record("U05_InvalidSchemaAndMalformedJsonRejection", ok,
                $"malformed={!rMalformed.success}, empty={!rEmpty.success}, badSchema={!rBadSchema.success}, noBankId={!rNoBankId.success}, badMode={!rBadMode.success}");
        }

        // U06: Missing Question Fields, Invalid Answer Index, Duplicate Question IDs, Empty Bank
        {
            var rEmptyBank = ExternalQuestionBankImporter.ParseAndValidate("{\"schemaVersion\":1,\"bankId\":\"EMPTY\",\"questions\":[]}");
            var rMissingTxt = ExternalQuestionBankImporter.ParseAndValidate("{\"schemaVersion\":1,\"bankId\":\"M1\",\"questions\":[{\"questionId\":\"Q1\",\"questionText\":\"\",\"options\":[\"A\",\"B\"],\"correctOptionIndex\":0}]}");
            var rBadIdx = ExternalQuestionBankImporter.ParseAndValidate("{\"schemaVersion\":1,\"bankId\":\"M2\",\"questions\":[{\"questionId\":\"Q1\",\"questionText\":\"Hi\",\"options\":[\"A\",\"B\"],\"correctOptionIndex\":5}]}");
            var rDupIds = ExternalQuestionBankImporter.ParseAndValidate("{\"schemaVersion\":1,\"bankId\":\"M3\",\"questions\":[{\"questionId\":\"DUP\",\"questionText\":\"Q1\",\"options\":[\"A\",\"B\"],\"correctOptionIndex\":0},{\"questionId\":\"DUP\",\"questionText\":\"Q2\",\"options\":[\"C\",\"D\"],\"correctOptionIndex\":1}]}");

            bool ok = !rEmptyBank.success && !rMissingTxt.success && !rBadIdx.success && !rDupIds.success;
            Record("U06_MissingFieldsBadIndexDupIdsEmptyBankRejection", ok,
                $"emptyBank={!rEmptyBank.success}, missingTxt={!rMissingTxt.success}, badIdx={!rBadIdx.success}, dupIds={!rDupIds.success}");
        }

        // U07: Insufficient Questions for 2-Team & 3-Team Validation
        {
            string oneQFor2Teams = "{\"schemaVersion\":1,\"bankId\":\"SMALL2\",\"gameMode\":\"InteractiveBoardTeamRace\",\"teamCount\":2,\"questions\":[{\"questionId\":\"Q1\",\"questionText\":\"Only 1\",\"options\":[\"A\",\"B\"],\"correctOptionIndex\":0}]}";
            string twoQFor3Teams = "{\"schemaVersion\":1,\"bankId\":\"SMALL3\",\"gameMode\":\"InteractiveBoardTeamRace\",\"teamCount\":3,\"questions\":[{\"questionId\":\"Q1\",\"questionText\":\"Q1\",\"options\":[\"A\",\"B\"],\"correctOptionIndex\":0},{\"questionId\":\"Q2\",\"questionText\":\"Q2\",\"options\":[\"C\",\"D\"],\"correctOptionIndex\":1}]}";
            string fourTeamsInvalid = "{\"schemaVersion\":1,\"bankId\":\"T4\",\"gameMode\":\"InteractiveBoardTeamRace\",\"teamCount\":4,\"questions\":[{\"questionId\":\"Q1\",\"questionText\":\"Q1\",\"options\":[\"A\",\"B\"],\"correctOptionIndex\":0}]}";

            var r2 = ExternalQuestionBankImporter.ParseAndValidate(oneQFor2Teams);
            var r3 = ExternalQuestionBankImporter.ParseAndValidate(twoQFor3Teams);
            var r4 = ExternalQuestionBankImporter.ParseAndValidate(fourTeamsInvalid);

            bool ok = !r2.success && !r3.success && !r4.success;
            Record("U07_TwoAndThreeTeamSufficiencyValidation", ok,
                $"1Qfor2TRejected={!r2.success}, 2Qfor3TRejected={!r3.success}, 4TeamsRejected={!r4.success}");
        }

        // Host for QuestionBankManager, Custom Names & Mock Flutter Bridge Unit Tests
        var host = new GameObject("_Phase23_UnitTestHost");
        try
        {
            var modeCtrl = host.AddComponent<RaceGameModeController>();
            modeCtrl.applyConfigOnStart = false;
            modeCtrl.autoResolveSceneReferences = false;
            var participants = host.AddComponent<RaceParticipantManager>();
            participants.EnsureTenParticipantsInitialized();
            var roundMgr = host.AddComponent<QuestionRoundManager>();
            roundMgr.tickTimerInUpdate = false;
            var bankMgr = host.AddComponent<QuestionBankManager>();
            bankMgr.gameModeController = modeCtrl;
            bankMgr.questionRoundManager = roundMgr;
            bankMgr.participantManager = participants;
            bankMgr.EnsureBuiltInBanksLoaded();

            // U08: Question Bank Switching & Preserving Built-In Banks After Bad Import
            {
                int initialBanks = bankMgr.RegisteredBanks.Count;
                string initialActive = bankMgr.ActiveBankId;

                var badRes = bankMgr.ImportExternalJson("{not valid", selectAsActive: true);
                bool preservedAfterBad = !badRes.success && bankMgr.ActiveBankId == initialActive && bankMgr.RegisteredBanks.Count == initialBanks;

                var f2Json = Resources.Load<TextAsset>(ExFormat2T3Path).text;
                var goodRes = bankMgr.ImportExternalJson(f2Json, selectAsActive: true);
                bool switchedToCustom = goodRes.success && bankMgr.ActiveBankId == "FLUTTER-F2-TEAM3-CUP-01" && bankMgr.RegisteredBanks.Count == initialBanks + 1;

                bool switchedBack = bankMgr.SelectActiveBank(QuestionBankManager.BuiltInBoardBankId, out _, applyMetadataNames: true)
                                    && bankMgr.ActiveBankId == QuestionBankManager.BuiltInBoardBankId
                                    && bankMgr.ActiveBankQuestionCount == 24;

                // Protect built-in banks from overwrite
                string overwriteBuiltIn = "{\"schemaVersion\":1,\"bankId\":\"" + QuestionBankManager.BuiltInSampleBankId + "\",\"questions\":[{\"questionId\":\"X1\",\"questionText\":\"Hi\",\"options\":[\"A\",\"B\"],\"correctOptionIndex\":0}]}";
                var overwriteRes = bankMgr.ImportExternalJson(overwriteBuiltIn, selectAsActive: false);

                bool ok = preservedAfterBad && switchedToCustom && switchedBack && !overwriteRes.success;
                Record("U08_BankSwitchingAndBuiltInPreservation", ok,
                    $"preservedAfterBad={preservedAfterBad}, switchedCustom={switchedToCustom}, switchedBack={switchedBack}, blockedOverwrite={!overwriteRes.success}");
            }

            // U09: Custom Team Names + Default Team Name Fallback
            {
                modeCtrl.ConfigureInteractiveBoardTeamRace(3, 3, 22f);
                bool defaultsOk = modeCtrl.ActiveConfig.teams[0].teamName == "Ak Bars"
                                  && modeCtrl.ActiveConfig.teams[1].teamName == "Tulpar"
                                  && modeCtrl.ActiveConfig.teams[2].teamName == "Shumkar";

                modeCtrl.ApplyCustomTeamNames(new[] { "Alparslanlar", "Bozkurtlar", "Kartallar" });
                bool customOk = modeCtrl.ActiveConfig.teams[0].teamName == "Alparslanlar"
                                && modeCtrl.ActiveConfig.teams[1].teamName == "Bozkurtlar"
                                && modeCtrl.ActiveConfig.teams[2].teamName == "Kartallar";

                // Partial list preserves default for missing/blank slots
                modeCtrl.ApplyCustomTeamNames(new[] { "Alparslanlar", "", "Kartallar" });
                bool partialFallbackOk = modeCtrl.ActiveConfig.teams[0].teamName == "Alparslanlar"
                                         && modeCtrl.ActiveConfig.teams[1].teamName == "Tulpar"
                                         && modeCtrl.ActiveConfig.teams[2].teamName == "Kartallar";

                modeCtrl.ClearCustomTeamNames();
                bool clearedOk = modeCtrl.ActiveConfig.teams[0].teamName == "Ak Bars";

                bool ok = defaultsOk && customOk && partialFallbackOk && clearedOk;
                Record("U09_CustomTeamNamesAndDefaultFallback", ok,
                    $"defaults={defaultsOk}, custom={customOk}, partialFallback={partialFallbackOk}, cleared={clearedOk}");
            }

            // U10: Format 1 Custom Participant Names + Default Fallback
            {
                participants.ApplyCustomParticipantNames(new[] { "Alina", "Bakyt", "" });
                bool customP = participants.GetParticipantById("STU-01").displayName == "Alina"
                               && participants.GetParticipantById("STU-02").displayName == "Bakyt"
                               && participants.GetParticipantById("STU-03").displayName == "Nurlan"; // default preserved!

                participants.RestoreDefaultParticipantNames();
                bool restoredP = participants.GetParticipantById("STU-01").displayName == "Aibek";

                Record("U10_Format1CustomParticipantNamesAndFallback", customP && restoredP,
                    $"customWithFallback={customP}, restoredDefault={restoredP}");
            }

            // U11: Mock Flutter-Unity Bridge Command Routing (Import ACK, Error, Set Names, Mode Config)
            {
                var bridge = host.AddComponent<FlutterUnityBridgeController>();
                bridge.autoResolveSceneReferences = false;
                bridge.questionBankManager = bankMgr;
                bridge.gameModeController = modeCtrl;
                bridge.participantManager = participants;
                bridge.questionRoundManager = roundMgr;

                var mock = new MockFlutterBridgeTransport();
                bridge.AttachTransport(mock);

                // Send valid Format 2 3-team bank via Flutter bridge envelope
                var f2Json = Resources.Load<TextAsset>(ExFormat2T3Path).text;
                var reqGood = new FlutterBridgeRequestEnvelope
                {
                    requestId = "req-import-1",
                    command = FlutterUnityBridgeController.CmdImportQuestionBank,
                    payloadJson = f2Json
                };
                mock.SimulateIncomingFromFlutter(JsonUtility.ToJson(reqGood));
                var respGood = JsonUtility.FromJson<FlutterBridgeOutgoingEnvelope>(mock.LastOutgoingMessageJson);

                // Send invalid JSON via Flutter bridge envelope -> expects structured error response
                var reqBad = new FlutterBridgeRequestEnvelope
                {
                    requestId = "req-import-bad",
                    command = FlutterUnityBridgeController.CmdImportQuestionBank,
                    payloadJson = "{\"schemaVersion\":1,\"bankId\":\"BAD\",\"questions\":[]}"
                };
                mock.SimulateIncomingFromFlutter(JsonUtility.ToJson(reqBad));
                var respBad = JsonUtility.FromJson<FlutterBridgeOutgoingEnvelope>(mock.LastOutgoingMessageJson);

                // Send set_team_names command
                var reqNames = new FlutterBridgeRequestEnvelope
                {
                    requestId = "req-names-1",
                    command = FlutterUnityBridgeController.CmdSetTeamNames,
                    payloadJson = JsonUtility.ToJson(new FlutterNamesPayload { names = new List<string> { "Alparslanlar", "Bozkurtlar", "Kartallar" } })
                };
                mock.SimulateIncomingFromFlutter(JsonUtility.ToJson(reqNames));
                var respNames = JsonUtility.FromJson<FlutterBridgeOutgoingEnvelope>(mock.LastOutgoingMessageJson);

                bool ok = respGood.success && respGood.eventType == FlutterUnityBridgeController.EvtAck && respGood.requestId == "req-import-1"
                          && !respBad.success && respBad.eventType == FlutterUnityBridgeController.EvtError && respBad.errors.Count > 0
                          && respNames.success && modeCtrl.ActiveConfig.teams[0].teamName == "Alparslanlar";
                Record("U11_MockFlutterBridgeAckErrorAndCommands", ok,
                    $"goodAck={respGood.success}, badErr={!respBad.success}(errs={respBad.errors.Count}), team0={modeCtrl.ActiveConfig.teams[0].teamName}");

                bridge.DetachTransport();
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(host);
        }

        var sb = new StringBuilder();
        int passCount = 0;
        sb.AppendLine("=== PHASE 23 EDITMODE UNIT TEST RESULTS ===");
        foreach (var r in results)
        {
            if (r.passed) passCount++;
            sb.AppendLine($"[{(r.passed ? "PASS" : "FAIL")}] {r.name} :: {r.detail}");
        }
        sb.AppendLine($"UNIT SUMMARY: {passCount}/{results.Count} PASSED");
        File.WriteAllText(UnitFile, sb.ToString());
        Debug.Log($"[Phase23] EditMode Unit Tests complete: {passCount}/{results.Count} passed -> {UnitFile}");
        return passCount == results.Count;
    }

    // ═══════════════════════════════════════════════════════════════════════
    // 3. FULL EDITMODE + LIVE PLAY MODE VERIFICATION SUITE
    // ═══════════════════════════════════════════════════════════════════════
    [MenuItem("KyrgyzWorld/Phase 23/3. Wire & Run Full Phase 23 Verification Suite (EditMode + PlayMode)")]
    public static void WireAndRunFullVerification()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[Phase23] Already in Play Mode.");
            return;
        }

        WireScene();
        bool unitOk = RunAllUnitTests();
        SessionState.SetBool("Phase23_UnitOk", unitOk);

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
        else if (type == LogType.Error && !condition.StartsWith("[Phase23")) _runtimeErrors++;
    }

    private static void BeginPlayModeVerification()
    {
        _playChecks.Clear();
        _runtimeErrors = 0;
        _runtimeExceptions = 0;

        _race         = UnityEngine.Object.FindAnyObjectByType<TenHorseRaceManager>();
        _flow         = UnityEngine.Object.FindAnyObjectByType<RaceFlowController>();
        _participants = UnityEngine.Object.FindAnyObjectByType<RaceParticipantManager>();
        _modeCtrl     = UnityEngine.Object.FindAnyObjectByType<RaceGameModeController>();
        _roundMgr     = UnityEngine.Object.FindAnyObjectByType<QuestionRoundManager>();
        _bankMgr      = UnityEngine.Object.FindAnyObjectByType<QuestionBankManager>();
        _session      = UnityEngine.Object.FindAnyObjectByType<InteractiveBoardSessionController>();
        _boardHud     = UnityEngine.Object.FindAnyObjectByType<InteractiveBoardHUD>();
        _mobileHud    = UnityEngine.Object.FindAnyObjectByType<KyrgyzMobileRaceHUD>();
        _bridgeCtrl   = UnityEngine.Object.FindAnyObjectByType<FlutterUnityBridgeController>();
        _director     = UnityEngine.Object.FindAnyObjectByType<RaceCinematicDirector>();
        _audio        = UnityEngine.Object.FindAnyObjectByType<KyrgyzRaceAudioManager>();
        _hoofMixer    = UnityEngine.Object.FindAnyObjectByType<HorseHoofAudioMixer>();

        _mockTransport = new MockFlutterBridgeTransport();
        if (_bridgeCtrl != null)
            _bridgeCtrl.AttachTransport(_mockTransport);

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
        Debug.Log($"[Phase23 Play {(passed ? "PASS" : "FAIL")}] {name}: {detail}");
    }

    private static void OnEditorUpdate()
    {
        if (!EditorApplication.isPlaying)
        {
            if (_stage != PlayStage.Idle && _stage != PlayStage.ExitPlayMode)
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
                bool coreOk = _race != null && _flow != null && _participants != null && _modeCtrl != null
                              && _roundMgr != null && _bankMgr != null && _session != null && _boardHud != null
                              && _bridgeCtrl != null && _mobileHud != null;
                bool preserved = coreOk
                                 && _race.AllHorseMovers.Count == 10 && _race.horseMovers.Count == 10
                                 && Mathf.Abs(_race.PhysicalTrackLength - 2000f) < 1f
                                 && _audio != null && _hoofMixer != null
                                 && GraphicsSettings.currentRenderPipeline != null
                                 && !PlayerSettings.allowedAutorotateToPortrait
                                 && _bankMgr.RegisteredBanks.Count >= 2;
                RecordPlay("P01_PreservedSystemsAndBuiltInBanks", preserved,
                    $"core={coreOk}(mob={_mobileHud != null},hoof={_hoofMixer != null},land={!PlayerSettings.allowedAutorotateToPortrait}), horses={_race?.horseMovers.Count}/{_race?.AllHorseMovers.Count}, track={_race?.PhysicalTrackLength:F0}m, banks={_bankMgr?.RegisteredBanks.Count}, audio={_audio != null}, urp={GraphicsSettings.currentRenderPipeline != null}");

                _flow.countdownSeconds = 1;
                _flow.secondsPerCountdownStep = 0.25f;
                _session.firstRoundLaunchDelaySeconds = 0.25f;
                _session.interRoundFeedbackDelaySeconds = 0.40f;

                AdvanceTo(PlayStage.BridgeImportFormat2ThreeTeamsAndStart);
                break;
            }

            case PlayStage.BridgeImportFormat2ThreeTeamsAndStart:
            {
                // Import Format 2 (3 teams: Alparslanlar, Bozkurtlar, Kartallar) strictly via MockFlutterBridgeTransport!
                var f2Json = Resources.Load<TextAsset>(ExFormat2T3Path).text;
                _mockTransport.ClearOutgoing();
                _mockTransport.SimulateIncomingFromFlutter(JsonUtility.ToJson(new FlutterBridgeRequestEnvelope
                {
                    requestId = "play-f2-import",
                    command = FlutterUnityBridgeController.CmdImportQuestionBank,
                    payloadJson = f2Json
                }));
                var ack = JsonUtility.FromJson<FlutterBridgeOutgoingEnvelope>(_mockTransport.LastOutgoingMessageJson);

                // Verify Teacher Setup preview shows custom bank & custom team names before starting
                bool setupOk = ack.success
                               && _modeCtrl.ActiveMode == RaceGameMode.InteractiveBoardTeamRace
                               && _race.horseMovers.Count == 3
                               && _race.AllHorseMovers.Count == 10
                               && _bankMgr.ActiveBankId == "FLUTTER-F2-TEAM3-CUP-01"
                               && _modeCtrl.ActiveConfig.teams[0].teamName == "Alparslanlar"
                               && _modeCtrl.ActiveConfig.teams[1].teamName == "Bozkurtlar"
                               && _modeCtrl.ActiveConfig.teams[2].teamName == "Kartallar";
                RecordPlay("P02_BridgeImportFormat2ThreeTeamsCustomNames", setupOk,
                    $"ack={ack.success}, bank={_bankMgr.ActiveBankId}, activeHorses={_race.horseMovers.Count}, teams=[{_modeCtrl.ActiveConfig.teams[0].teamName},{_modeCtrl.ActiveConfig.teams[1].teamName},{_modeCtrl.ActiveConfig.teams[2].teamName}]");

                // Start race via Flutter bridge command!
                _mockTransport.SimulateIncomingFromFlutter(JsonUtility.ToJson(new FlutterBridgeRequestEnvelope
                {
                    requestId = "play-f2-start",
                    command = FlutterUnityBridgeController.CmdStartRace
                }));
                AdvanceTo(PlayStage.WaitFormat2RacingAndRound0);
                break;
            }

            case PlayStage.WaitFormat2RacingAndRound0:
                if (_flow.CurrentState != RaceFlowState.Racing || _roundMgr.CurrentState != QuestionRoundState.Active)
                {
                    if (elapsed > 5.0)
                    {
                        RecordPlay("P03_Format2ImportedBalancedRoundAndCustomPanelNames", false, "Timed out waiting for Format 2 Round 0");
                        AdvanceTo(PlayStage.ExitPlayMode);
                    }
                    return;
                }
                AdvanceTo(PlayStage.VerifyFormat2CustomTeamsAndAnswers);
                break;

            case PlayStage.VerifyFormat2CustomTeamsAndAnswers:
            {
                if (elapsed < 0.25) return;

                var p0 = _boardHud.teamPanels[0];
                var p1 = _boardHud.teamPanels[1];
                var p2 = _boardHud.teamPanels[2];
                var q0 = _roundMgr.GetAssignedQuestion("TEAM-01");
                var q1 = _roundMgr.GetAssignedQuestion("TEAM-02");
                var q2 = _roundMgr.GetAssignedQuestion("TEAM-03");

                bool panelNamesOk = p0.teamNameText.text == "ALPARSLANLAR"
                                    && p1.teamNameText.text == "BOZKURTLAR"
                                    && p2.teamNameText.text == "KARTALLAR";
                bool fromImportedBank = q0 != null && q0.questionId.StartsWith("F2T3-")
                                        && q1 != null && q1.questionId.StartsWith("F2T3-")
                                        && q2 != null && q2.questionId.StartsWith("F2T3-");
                bool balanced = fromImportedBank && BalancedTeamQuestionDistributor.AreQuestionsBalanced(
                    new List<QuestionData> { q0, q1, q2 }, 2.0f, requireSameTopic: true);

                // Team 1 correct (Horse 3 Boost), Team 2 incorrect (Horse 5 Slow), Team 3 timeout (Horse 8 Slow)
                p0.optionButtons[q0.correctOptionIndex].onClick.Invoke();
                p1.optionButtons[(q1.correctOptionIndex + 1) % q1.options.Count].onClick.Invoke();
                _roundMgr.TickTimer(_roundMgr.RoundTimeLimitSeconds + 0.5f);

                bool horseImpactOk = _race.GetHorseByNumber(3).speedState == HorseSpeedState.Boost
                                     && _race.GetHorseByNumber(5).speedState == HorseSpeedState.Slow
                                     && _race.GetHorseByNumber(8).speedState == HorseSpeedState.Slow;

                RecordPlay("P03_Format2ImportedBalancedRoundAndCustomPanelNames",
                    panelNamesOk && fromImportedBank && balanced && horseImpactOk,
                    $"panels=[{p0.teamNameText.text},{p1.teamNameText.text},{p2.teamNameText.text}], Q=[{q0?.questionId},{q1?.questionId},{q2?.questionId}], balanced={balanced}, horseImpact={horseImpactOk}");

                // Advance horses to Finish (Alparslanlar wins!)
                _race.GetHorseByNumber(3).distanceTraveled = _race.finishDistance - 3f;
                _race.GetHorseByNumber(5).distanceTraveled = _race.finishDistance - 9f;
                _race.GetHorseByNumber(8).distanceTraveled = _race.finishDistance - 15f;
                AdvanceTo(PlayStage.WaitFormat2FinishAndSkipSpotlight);
                break;
            }

            case PlayStage.WaitFormat2FinishAndSkipSpotlight:
            {
                if (_flow.CurrentState != RaceFlowState.Finished)
                {
                    if (elapsed > 6.0)
                    {
                        RecordPlay("P04_Format2CustomWinnerStandingsAndBridgeResultsEvent", false, "Timed out waiting for Format 2 Finish");
                        AdvanceTo(PlayStage.BridgeImportFormat1AndStart);
                    }
                    return;
                }

                if (_director != null) _director.SkipToFinalRankings();
                AdvanceTo(PlayStage.VerifyFormat2FinalStandingsAndBridgeResults);
                break;
            }

            case PlayStage.VerifyFormat2FinalStandingsAndBridgeResults:
            {
                if (elapsed < 0.20) return;

                // Verify Unity -> Flutter outbound game_state_changed & race_results events!
                bool hasStateEvt = false;
                bool hasResultsEvt = false;
                FlutterRaceResultsPayload parsedResults = null;
                for (int i = 0; i < _mockTransport.OutgoingMessages.Count; i++)
                {
                    var env = JsonUtility.FromJson<FlutterBridgeOutgoingEnvelope>(_mockTransport.OutgoingMessages[i]);
                    if (env.eventType == FlutterUnityBridgeController.EvtGameStateChanged) hasStateEvt = true;
                    if (env.eventType == FlutterUnityBridgeController.EvtRaceResults)
                    {
                        hasResultsEvt = true;
                        parsedResults = JsonUtility.FromJson<FlutterRaceResultsPayload>(env.payloadJson);
                    }
                }

                bool customInStandings = parsedResults != null
                                         && parsedResults.winnerName == "Alparslanlar"
                                         && parsedResults.standings.Count == 3
                                         && parsedResults.standings[1].displayName == "Bozkurtlar"
                                         && parsedResults.standings[2].displayName == "Kartallar"
                                         && _boardHud.teamFinalStandingsRoot.activeSelf
                                         && _boardHud.teamFinalRowsText.text.Contains("Alparslanlar");

                RecordPlay("P04_Format2CustomWinnerStandingsAndBridgeResultsEvent",
                    hasStateEvt && hasResultsEvt && customInStandings,
                    $"stateEvt={hasStateEvt}, resultsEvt={hasResultsEvt}, winner={parsedResults?.winnerName}, standingsActive={_boardHud.teamFinalStandingsRoot.activeSelf}, standingsContainCustom={customInStandings}");

                AdvanceTo(PlayStage.BridgeImportFormat1AndStart);
                break;
            }

            case PlayStage.BridgeImportFormat1AndStart:
            {
                // Reset via bridge & import Format 1 JSON with 10 custom participant names!
                _mockTransport.SimulateIncomingFromFlutter(JsonUtility.ToJson(new FlutterBridgeRequestEnvelope
                {
                    requestId = "play-reset-1",
                    command = FlutterUnityBridgeController.CmdResetRace
                }));

                var f1Json = Resources.Load<TextAsset>(ExFormat1Path).text;
                _mockTransport.SimulateIncomingFromFlutter(JsonUtility.ToJson(new FlutterBridgeRequestEnvelope
                {
                    requestId = "play-f1-import",
                    command = FlutterUnityBridgeController.CmdImportQuestionBank,
                    payloadJson = f1Json
                }));
                var ack = JsonUtility.FromJson<FlutterBridgeOutgoingEnvelope>(_mockTransport.LastOutgoingMessageJson);

                bool f1ReadyOk = ack.success
                                 && _modeCtrl.ActiveMode == RaceGameMode.MobileIndividualRace
                                 && !_modeCtrl.ShowQuestionsOnMainDisplay
                                 && _race.horseMovers.Count == 10
                                 && _participants.GetParticipantById("STU-01").displayName == "Alina"
                                 && _participants.GetParticipantById("STU-10").displayName == "Kanat";
                RecordPlay("P05_BridgeImportFormat1TenHorsesCustomStudentNames", f1ReadyOk,
                    $"ack={ack.success}, horses={_race.horseMovers.Count}, stu1={_participants.GetParticipantById("STU-01").displayName}, stu10={_participants.GetParticipantById("STU-10").displayName}");

                _roundMgr.InitializeFromModeController();
                _mockTransport.SimulateIncomingFromFlutter(JsonUtility.ToJson(new FlutterBridgeRequestEnvelope
                {
                    requestId = "play-f1-start",
                    command = FlutterUnityBridgeController.CmdStartRace
                }));
                AdvanceTo(PlayStage.WaitFormat1Racing);
                break;
            }

            case PlayStage.WaitFormat1Racing:
                if (_flow.CurrentState != RaceFlowState.Racing)
                {
                    if (elapsed > 4.0)
                    {
                        RecordPlay("P06_Format1ImportedSharedQuestionAndPureCinematicDisplay", false, "Timed out waiting for Format 1 Racing");
                        AdvanceTo(PlayStage.ExitPlayMode);
                    }
                    return;
                }
                AdvanceTo(PlayStage.VerifyFormat1CustomNamesSharedRound);
                break;

            case PlayStage.VerifyFormat1CustomNamesSharedRound:
            {
                if (elapsed < 0.25) return;

                bool started = _roundMgr.StartNextRound();
                var q1 = _roundMgr.GetAssignedQuestion("STU-01");
                var q10 = _roundMgr.GetAssignedQuestion("STU-10");
                bool sharedImported = started && q1 != null && q10 != null
                                      && q1.questionId == q10.questionId
                                      && q1.questionId.StartsWith("F1-");

                var r1 = _roundMgr.SubmitAnswer("STU-01", q1.correctOptionIndex, q1.questionId, "MobileMock");
                var r2 = _roundMgr.SubmitAnswer("STU-02", (q1.correctOptionIndex + 1) % q1.options.Count, q1.questionId, "MobileMock");

                bool pureCinema = !_boardHud.racingBoardRoot.activeSelf && !_boardHud.teacherSetupRoot.activeSelf;
                bool horsesOk = r1.IsCorrect && r2.IsIncorrect
                                && _race.GetHorseByNumber(1).speedState == HorseSpeedState.Boost
                                && _race.GetHorseByNumber(2).speedState == HorseSpeedState.Slow
                                && _race.GetHorseByNumber(3).speedState == HorseSpeedState.Normal;

                RecordPlay("P06_Format1ImportedSharedQuestionAndPureCinematicDisplay",
                    sharedImported && pureCinema && horsesOk,
                    $"Q={q1?.questionId}, shared={sharedImported}, pureCinema={pureCinema}, H1={_race.GetHorseByNumber(1).speedState}, H2={_race.GetHorseByNumber(2).speedState}");

                AdvanceTo(PlayStage.SwitchBankAndVerifyTwoTeamMode);
                break;
            }

            case PlayStage.SwitchBankAndVerifyTwoTeamMode:
            {
                _session.ResetToTeacherSetup();
                var f2T2Json = Resources.Load<TextAsset>(ExFormat2T2Path).text;
                var imp2 = _bankMgr.ImportExternalJson(f2T2Json, selectAsActive: true, applyMetadataNamesIfSelected: true);
                bool mode2Ok = _session.SelectInteractiveBoardTeamMode(2);

                // Also verify switching back to Built-In 24Q bank restores default Ak Bars / Tulpar cleanly!
                bool switchBuiltInOk = _bankMgr.SelectActiveBank(QuestionBankManager.BuiltInBoardBankId, out _, applyMetadataNames: true);
                bool restoredDefaults = _modeCtrl.ActiveConfig.teams[0].teamName == "Ak Bars"
                                        && _modeCtrl.ActiveConfig.teams[1].teamName == "Tulpar";

                RecordPlay("P07_TwoTeamImportBankSwitchAndDefaultNameRestore",
                    imp2.success && mode2Ok && switchBuiltInOk && restoredDefaults && _race.horseMovers.Count == 2,
                    $"imp2={imp2.success}, horses={_race.horseMovers.Count}, switchBuiltIn={switchBuiltInOk}, restoredDefaults={restoredDefaults}");

                AdvanceTo(PlayStage.RestoreDefaultsAndComplete);
                break;
            }

            case PlayStage.RestoreDefaultsAndComplete:
            {
                _session.ResetToTeacherSetup();
                _participants.RestoreDefaultParticipantNames();
                _modeCtrl.ClearCustomTeamNames();
                bool backTo10 = _modeCtrl.ConfigureMobileIndividualRace(10, 15, 20f)
                                && _race.horseMovers.Count == 10 && _race.AllHorseMovers.Count == 10;

                RecordPlay("P08_CleanRestoreDefaultTenHorseFormat1", backTo10,
                    $"active={_race.horseMovers.Count}/10, stu1={_participants.GetParticipantById("STU-01").displayName}");
                RecordPlay("P09_ZeroRuntimeErrorsOrExceptions",
                    _runtimeErrors == 0 && _runtimeExceptions == 0,
                    $"errors={_runtimeErrors}, exceptions={_runtimeExceptions}");

                AdvanceTo(PlayStage.ExitPlayMode);
                break;
            }

            case PlayStage.ExitPlayMode:
                if (_bridgeCtrl != null) _bridgeCtrl.DetachTransport();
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
        sb.AppendLine("=== PHASE 23 FULL VERIFICATION REPORT ===");
        if (File.Exists(UnitFile))
            sb.AppendLine(File.ReadAllText(UnitFile));

        sb.AppendLine("=== PHASE 23 LIVE PLAY MODE VERIFICATION RESULTS ===");
        int passed = 0;
        for (int i = 0; i < _playChecks.Count; i++)
        {
            var c = _playChecks[i];
            if (c.passed) passed++;
            sb.AppendLine($"[{(c.passed ? "PASS" : "FAIL")}] {c.name} :: {c.detail}");
        }
        sb.AppendLine($"PLAY MODE SUMMARY: {passed}/{_playChecks.Count} PASSED");
        File.WriteAllText(ReportFile, sb.ToString());
        Debug.Log($"[Phase23] Full verification complete ({passed}/{_playChecks.Count} Play Mode checks passed) -> {ReportFile}");
    }
}
