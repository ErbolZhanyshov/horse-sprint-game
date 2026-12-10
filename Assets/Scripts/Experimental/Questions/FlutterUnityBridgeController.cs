using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Phase 23 — Transport-Agnostic Flutter–Unity Data Bridge Controller.
///
/// Supported Flutter -> Unity commands (via IFlutterBridgeTransport or ReceiveMessageFromFlutter):
///   - "import_question_bank"  : Validates & registers external JSON bank, optionally applies embedded mode/names, sends ACK or error list
///   - "select_question_bank"  : Selects an existing built-in or imported bank by bankId
///   - "configure_game_mode"   : Configures Format 1 (MobileIndividualRace) or Format 2 (InteractiveBoardTeamRace, 2–3 teams)
///   - "set_team_names"        : Applies teacher-defined team names (Format 2)
///   - "set_participant_names" : Applies student display names (Format 1, up to 10)
///   - "start_race" / "pause_race" / "resume_race" / "reset_race"
///
/// Supported Unity -> Flutter events:
///   - "ack" / "error"         : Structured responses correlated by requestId
///   - "game_state_changed"    : Emitted whenever RaceFlowState transitions
///   - "race_results"          : Emitted with full standings & scores when a race finishes
/// </summary>
[DisallowMultipleComponent]
public class FlutterUnityBridgeController : MonoBehaviour
{
    public const string CmdImportQuestionBank  = "import_question_bank";
    public const string CmdSelectQuestionBank  = "select_question_bank";
    public const string CmdConfigureGameMode   = "configure_game_mode";
    public const string CmdSetTeamNames        = "set_team_names";
    public const string CmdSetParticipantNames = "set_participant_names";
    public const string CmdStartRace           = "start_race";
    public const string CmdPauseRace           = "pause_race";
    public const string CmdResumeRace          = "resume_race";
    public const string CmdResetRace           = "reset_race";
    public const string CmdCloseUnity          = "close_unity";
    public const string CmdConfigureIndividualClassroomSession = "configure_individual_classroom_session";
    public const string CmdSyncIndividualCountdown             = "sync_individual_countdown";
    public const string CmdStartIndividualRace                 = "start_individual_race";
    public const string CmdClassroomHorseOutcome               = "classroom_horse_outcome";

    public const string EvtAck                 = "ack";
    public const string EvtError               = "error";
    public const string EvtGameStateChanged    = "game_state_changed";
    public const string EvtRaceResults         = "race_results";
    public const string EvtRaceProgress        = "race_progress";
    public const string EvtUnityReady          = "unity_ready";
    public const string EvtIndividualRaceReady = "individual_race_ready";
    public const string EvtUnityClosed         = "unity_closed";

    [Header("Existing Race & Question System References (Auto-Resolved)")]
    public QuestionBankManager questionBankManager;
    public RaceGameModeController gameModeController;
    public RaceParticipantManager participantManager;
    public InteractiveBoardSessionController interactiveBoardSession;
    public QuestionRoundManager questionRoundManager;
    public RaceFlowController flowController;
    public TenHorseRaceManager raceManager;

    [Header("Runtime Bridge Telemetry (Read-Only)")]
    public bool autoResolveSceneReferences = true;
    [SerializeField] private int incomingMessagesProcessed;
    [SerializeField] private int outgoingMessagesSent;
    [SerializeField] private string lastCommandReceived = "";

    public int IncomingMessagesProcessed => incomingMessagesProcessed;
    public int OutgoingMessagesSent => outgoingMessagesSent;
    public string LastCommandReceived => lastCommandReceived;
    public IFlutterBridgeTransport ActiveTransport => _transport;

    public event Action<FlutterBridgeOutgoingEnvelope> OnOutgoingEnvelopeEmitted;
    public event Action<string> OnCloseUnityRequested;

    private IFlutterBridgeTransport _transport;
    private bool _raceEventsSubscribed;
    private bool _individualClassroomManaged;
    private string _activeClassroomSessionId = "";
    private readonly HashSet<string> _appliedClassroomEventIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private float _progressBroadcastTimer = 0f;
    private const float ProgressBroadcastIntervalSeconds = 0.5f;

    public bool IsIndividualClassroomManaged => _individualClassroomManaged;

    void Awake()
    {
        ResolveReferences();
    }

    void Update()
    {
        if (_transport == null || !_transport.IsConnected) return;
        if (flowController == null || flowController.CurrentState != RaceFlowState.Racing) return;

        _progressBroadcastTimer += Time.deltaTime;
        if (_progressBroadcastTimer >= ProgressBroadcastIntervalSeconds)
        {
            _progressBroadcastTimer = 0f;
            EmitRaceProgress();
        }
    }

    void OnEnable()
    {
        ResolveReferences();
        SubscribeRaceEvents();
    }

    void OnDisable()
    {
        UnsubscribeRaceEvents();
        DetachTransport();
    }

    public void ResolveReferences()
    {
        if (!autoResolveSceneReferences) return;
        if (questionBankManager == null) questionBankManager = GetComponent<QuestionBankManager>();
        if (questionBankManager == null) questionBankManager = FindAnyObjectByType<QuestionBankManager>();
        if (gameModeController == null) gameModeController = GetComponent<RaceGameModeController>();
        if (gameModeController == null) gameModeController = FindAnyObjectByType<RaceGameModeController>();
        if (participantManager == null) participantManager = GetComponent<RaceParticipantManager>();
        if (participantManager == null) participantManager = FindAnyObjectByType<RaceParticipantManager>();
        if (interactiveBoardSession == null) interactiveBoardSession = GetComponent<InteractiveBoardSessionController>();
        if (interactiveBoardSession == null) interactiveBoardSession = FindAnyObjectByType<InteractiveBoardSessionController>();
        if (questionRoundManager == null) questionRoundManager = GetComponent<QuestionRoundManager>();
        if (questionRoundManager == null) questionRoundManager = FindAnyObjectByType<QuestionRoundManager>();
        if (flowController == null) flowController = GetComponent<RaceFlowController>();
        if (flowController == null) flowController = FindAnyObjectByType<RaceFlowController>();
        if (raceManager == null) raceManager = GetComponent<TenHorseRaceManager>();
        if (raceManager == null) raceManager = FindAnyObjectByType<TenHorseRaceManager>();
    }

    public void AttachTransport(IFlutterBridgeTransport transport)
    {
        DetachTransport();
        _transport = transport;
        if (_transport != null)
            _transport.OnIncomingMessageJson += ReceiveMessageFromFlutter;
    }

    public void DetachTransport()
    {
        if (_transport != null)
        {
            _transport.OnIncomingMessageJson -= ReceiveMessageFromFlutter;
            _transport = null;
        }
    }

    private void SubscribeRaceEvents()
    {
        if (_raceEventsSubscribed) return;
        _raceEventsSubscribed = true;

        if (flowController != null)
            flowController.OnStateChanged += HandleFlowStateChanged;
        if (raceManager != null)
            raceManager.OnRaceCompleted += HandleRaceCompleted;
    }

    private void UnsubscribeRaceEvents()
    {
        if (!_raceEventsSubscribed) return;
        _raceEventsSubscribed = false;

        if (flowController != null)
            flowController.OnStateChanged -= HandleFlowStateChanged;
        if (raceManager != null)
            raceManager.OnRaceCompleted -= HandleRaceCompleted;
    }

    /// <summary>
    /// Universal entry point for incoming Flutter JSON envelopes.
    /// Compatible both with IFlutterBridgeTransport and future UnitySendMessage calls.
    /// </summary>
    public void ReceiveMessageFromFlutter(string envelopeJson)
    {
        ResolveReferences();
        incomingMessagesProcessed++;

        if (string.IsNullOrWhiteSpace(envelopeJson))
        {
            EmitError("", "Empty bridge message received from Flutter.");
            return;
        }

        FlutterBridgeRequestEnvelope req;
        try
        {
            req = JsonUtility.FromJson<FlutterBridgeRequestEnvelope>(envelopeJson);
        }
        catch (Exception ex)
        {
            EmitError("", $"Invalid bridge envelope JSON: {ex.Message}");
            return;
        }

        if (req == null || string.IsNullOrWhiteSpace(req.command))
        {
            EmitError(req?.requestId ?? "", "Bridge message is missing required 'command' field.");
            return;
        }

        string cmd = req.command.Trim().ToLowerInvariant();
        lastCommandReceived = cmd;

        switch (cmd)
        {
            case CmdImportQuestionBank:
                HandleImportQuestionBank(req);
                break;
            case CmdSelectQuestionBank:
                HandleSelectQuestionBank(req);
                break;
            case CmdConfigureGameMode:
                HandleConfigureGameMode(req);
                break;
            case CmdSetTeamNames:
                HandleSetTeamNames(req);
                break;
            case CmdSetParticipantNames:
                HandleSetParticipantNames(req);
                break;
            case CmdStartRace:
                HandleStartRace(req);
                break;
            case CmdPauseRace:
                HandlePauseRace(req);
                break;
            case CmdResumeRace:
                HandleResumeRace(req);
                break;
            case CmdResetRace:
                HandleResetRace(req);
                break;
            case CmdCloseUnity:
            case "exit_to_flutter":
                HandleCloseUnity(req);
                break;
            case CmdConfigureIndividualClassroomSession:
                HandleConfigureIndividualClassroomSession(req);
                break;
            case CmdSyncIndividualCountdown:
                HandleSyncIndividualCountdown(req);
                break;
            case CmdStartIndividualRace:
                HandleStartIndividualRace(req);
                break;
            case CmdClassroomHorseOutcome:
                HandleClassroomHorseOutcome(req);
                break;
            default:
                EmitError(req.requestId, $"Unsupported Flutter bridge command '{req.command}'.");
                break;
        }
    }

    // ── Command Handlers ─────────────────────────────────────────────────
    private void HandleImportQuestionBank(FlutterBridgeRequestEnvelope req)
    {
        if (questionBankManager == null)
        {
            EmitError(req.requestId, "QuestionBankManager is not available in the scene.");
            return;
        }

        var importRes = questionBankManager.ImportExternalJson(
            req.payloadJson,
            selectAsActive: true,
            applyMetadataNamesIfSelected: true);

        if (!importRes.success)
        {
            EmitError(req.requestId, "External question bank import failed validation.", importRes.errors, importRes.warnings);
            return;
        }

        // Apply embedded gameMode & pacing configuration cleanly if race is Ready
        if (importRes.hasTargetMode && gameModeController != null)
        {
            var pkg = importRes.package;
            if (importRes.targetMode == RaceGameMode.InteractiveBoardTeamRace)
            {
                _individualClassroomManaged = false;
                int teams = Mathf.Clamp(importRes.targetTeamCount, RaceGameModeConfig.MinTeamCount, RaceGameModeConfig.MaxTeamCount);
                if (interactiveBoardSession != null)
                    interactiveBoardSession.SelectInteractiveBoardTeamMode(teams);
                else
                    gameModeController.ConfigureInteractiveBoardTeamRace(teams, Mathf.Max(1, importRes.questionCount / teams));

                if (pkg.teamNames != null && pkg.teamNames.Count > 0)
                    gameModeController.ApplyCustomTeamNames(pkg.teamNames);
            }
            else
            {
                int players = (pkg.gameConfig != null && pkg.gameConfig.playerCount > 0)
                    ? Mathf.Clamp(pkg.gameConfig.playerCount, 1, 10)
                    : 10;
                int qCount = (pkg.gameConfig != null && pkg.gameConfig.configuredQuestionCount > 0)
                    ? pkg.gameConfig.configuredQuestionCount
                    : importRes.questionCount;
                float limit = (pkg.gameConfig != null && pkg.gameConfig.defaultRoundTimeLimitSeconds > 0f)
                    ? pkg.gameConfig.defaultRoundTimeLimitSeconds
                    : 20f;
                gameModeController.ConfigureMobileIndividualRace(players, qCount, limit);

                if (pkg.participantNames != null && pkg.participantNames.Count > 0 && participantManager != null)
                    participantManager.ApplyCustomParticipantNames(pkg.participantNames);
            }
        }

        var ackPayload = new FlutterImportAckPayload
        {
            bankId = importRes.bankId,
            title = importRes.title,
            questionCount = importRes.questionCount,
            activeGameMode = gameModeController != null ? gameModeController.ActiveMode.ToString() : "",
            activeHorseCount = gameModeController != null && gameModeController.ActiveConfig != null
                ? gameModeController.ActiveConfig.ActiveHorseCount : 10
        };

        EmitAck(req.requestId, $"Imported question bank '{importRes.bankId}' ({importRes.questionCount} questions).",
            JsonUtility.ToJson(ackPayload), importRes.warnings);
    }

    private void HandleSelectQuestionBank(FlutterBridgeRequestEnvelope req)
    {
        if (questionBankManager == null)
        {
            EmitError(req.requestId, "QuestionBankManager is not available.");
            return;
        }

        FlutterSelectBankPayload payload;
        try { payload = JsonUtility.FromJson<FlutterSelectBankPayload>(req.payloadJson); }
        catch (Exception ex) { EmitError(req.requestId, $"Invalid select_question_bank payload: {ex.Message}"); return; }

        string err = "";
        if (payload == null || !questionBankManager.SelectActiveBank(payload.bankId, out err, payload.applyMetadataNames))
        {
            EmitError(req.requestId, string.IsNullOrEmpty(err) ? "Failed to select question bank." : err);
            return;
        }

        EmitAck(req.requestId, $"Selected question bank '{questionBankManager.ActiveBankId}'.");
    }

    private void HandleConfigureGameMode(FlutterBridgeRequestEnvelope req)
    {
        if (gameModeController == null)
        {
            EmitError(req.requestId, "RaceGameModeController is not available.");
            return;
        }

        FlutterModeConfigPayload payload;
        try { payload = JsonUtility.FromJson<FlutterModeConfigPayload>(req.payloadJson); }
        catch (Exception ex) { EmitError(req.requestId, $"Invalid configure_game_mode payload: {ex.Message}"); return; }

        if (payload == null || !ExternalQuestionBankPackage.TryParseGameMode(payload.gameMode, out var mode))
        {
            EmitError(req.requestId, $"Invalid or missing gameMode '{payload?.gameMode}'.");
            return;
        }

        bool ok;
        if (mode == RaceGameMode.InteractiveBoardTeamRace)
        {
            if (payload.teamCount < RaceGameModeConfig.MinTeamCount || payload.teamCount > RaceGameModeConfig.MaxTeamCount)
            {
                EmitError(req.requestId, $"InteractiveBoardTeamRace requires teamCount 2 or 3 (received {payload.teamCount}).");
                return;
            }
            ok = interactiveBoardSession != null
                ? interactiveBoardSession.SelectInteractiveBoardTeamMode(payload.teamCount)
                : gameModeController.ConfigureInteractiveBoardTeamRace(payload.teamCount);
        }
        else
        {
            int players = payload.playerCount > 0 ? Mathf.Clamp(payload.playerCount, 1, 10) : 10;
            int qCount = payload.configuredQuestionCount > 0 ? payload.configuredQuestionCount : 15;
            float limit = payload.defaultRoundTimeLimitSeconds > 0f ? payload.defaultRoundTimeLimitSeconds : 20f;
            ok = gameModeController.ConfigureMobileIndividualRace(players, qCount, limit);
        }

        if (!ok)
        {
            EmitError(req.requestId, "Failed to apply game mode configuration (ensure race is in Ready state).");
            return;
        }

        EmitAck(req.requestId, $"Configured game mode '{mode}'.");
    }

    private void HandleSetTeamNames(FlutterBridgeRequestEnvelope req)
    {
        if (gameModeController == null)
        {
            EmitError(req.requestId, "RaceGameModeController is not available.");
            return;
        }

        FlutterNamesPayload payload;
        try { payload = JsonUtility.FromJson<FlutterNamesPayload>(req.payloadJson); }
        catch (Exception ex) { EmitError(req.requestId, $"Invalid set_team_names payload: {ex.Message}"); return; }

        if (payload == null || payload.names == null || payload.names.Count == 0)
            gameModeController.ClearCustomTeamNames();
        else
            gameModeController.ApplyCustomTeamNames(payload.names);

        EmitAck(req.requestId, "Updated team names.");
    }

    private void HandleSetParticipantNames(FlutterBridgeRequestEnvelope req)
    {
        if (participantManager == null)
        {
            EmitError(req.requestId, "RaceParticipantManager is not available.");
            return;
        }

        FlutterNamesPayload payload;
        try { payload = JsonUtility.FromJson<FlutterNamesPayload>(req.payloadJson); }
        catch (Exception ex) { EmitError(req.requestId, $"Invalid set_participant_names payload: {ex.Message}"); return; }

        participantManager.ApplyCustomParticipantNames(payload?.names);
        if (gameModeController != null)
            gameModeController.RebuildCompetitorCache();

        EmitAck(req.requestId, "Updated participant names.");
    }

    private void HandleStartRace(FlutterBridgeRequestEnvelope req)
    {
        bool ok;
        if (gameModeController != null && gameModeController.ActiveMode == RaceGameMode.InteractiveBoardTeamRace && interactiveBoardSession != null)
            ok = interactiveBoardSession.StartInteractiveBoardGame();
        else
            ok = flowController != null && flowController.RequestStartCountdown();

        if (!ok) EmitError(req.requestId, "Unable to start race in current state or bank failed pre-start validation.");
        else EmitAck(req.requestId, "Race countdown started.");
    }

    private void HandlePauseRace(FlutterBridgeRequestEnvelope req)
    {
        bool ok = flowController != null && flowController.RequestPause();
        if (!ok) EmitError(req.requestId, "Cannot pause race in current state.");
        else EmitAck(req.requestId, "Race paused.");
    }

    private void HandleResumeRace(FlutterBridgeRequestEnvelope req)
    {
        bool ok = flowController != null && flowController.RequestResume();
        if (!ok) EmitError(req.requestId, "Cannot resume race in current state.");
        else EmitAck(req.requestId, "Race resumed.");
    }

    private void HandleResetRace(FlutterBridgeRequestEnvelope req)
    {
        _appliedClassroomEventIds.Clear();
        _progressBroadcastTimer = 0f;
        if (interactiveBoardSession != null)
            interactiveBoardSession.ResetToTeacherSetup();
        else if (flowController != null)
            flowController.RequestReset();
        EmitAck(req.requestId, "Race reset to Ready.");
    }

    private void HandleConfigureIndividualClassroomSession(FlutterBridgeRequestEnvelope req)
    {
        if (gameModeController == null)
        {
            EmitError(req.requestId, "RaceGameModeController is not available.");
            return;
        }

        FlutterIndividualClassroomConfigPayload payload;
        try { payload = JsonUtility.FromJson<FlutterIndividualClassroomConfigPayload>(req.payloadJson); }
        catch (Exception ex) { EmitError(req.requestId, $"Invalid configure_individual_classroom_session payload: {ex.Message}"); return; }

        if (payload == null)
        {
            EmitError(req.requestId, "Missing configure_individual_classroom_session payload.");
            return;
        }

        int players = Mathf.Clamp(payload.playerCount > 0 ? payload.playerCount : 1, 1, 10);
        int qCount = Mathf.Clamp(payload.configuredQuestionCount > 0 ? payload.configuredQuestionCount : 10, 1, 100);
        float limit = payload.defaultRoundTimeLimitSeconds > 0f ? payload.defaultRoundTimeLimitSeconds : 20f;

        if (flowController != null && flowController.CurrentState != RaceFlowState.Ready)
            flowController.RequestReset();

        _activeClassroomSessionId = payload.sessionId ?? "";
        _appliedClassroomEventIds.Clear();
        _progressBroadcastTimer = 0f;

        bool ok = gameModeController.ConfigureMobileIndividualRace(players, qCount, limit);
        if (!ok)
        {
            EmitError(req.requestId, "Failed to configure MobileIndividualRace classroom session.");
            return;
        }

        if (gameModeController.ActiveConfig != null)
            gameModeController.ActiveConfig.timeoutAppliesPenalty = payload.timeoutAppliesPenalty;

        // Apply exact joined horse names ("At 1".."At N") and activate ONLY the joined horses on the 3D track
        if (participantManager != null)
        {
            participantManager.EnsureTenParticipantsInitialized();
            if (payload.participantNames != null && payload.participantNames.Count > 0)
            {
                // Map each joined horseNumber -> displayName cleanly
                if (payload.horseNumbers != null && payload.horseNumbers.Count == payload.participantNames.Count)
                {
                    var fullNames = new List<string>(10);
                    for (int h = 1; h <= 10; h++) fullNames.Add($"At {h}");
                    for (int i = 0; i < payload.horseNumbers.Count; i++)
                    {
                        int hNum = payload.horseNumbers[i];
                        if (hNum >= 1 && hNum <= 10 && !string.IsNullOrWhiteSpace(payload.participantNames[i]))
                            fullNames[hNum - 1] = payload.participantNames[i].Trim();
                    }
                    participantManager.ApplyCustomParticipantNames(fullNames);
                }
                else
                {
                    participantManager.ApplyCustomParticipantNames(payload.participantNames);
                }
            }
        }

        if (raceManager != null && payload.horseNumbers != null && payload.horseNumbers.Count > 0)
        {
            var validHorses = new List<int>(payload.horseNumbers.Count);
            for (int i = 0; i < payload.horseNumbers.Count; i++)
            {
                int hNum = payload.horseNumbers[i];
                if (hNum >= 1 && hNum <= 10 && !validHorses.Contains(hNum))
                    validHorses.Add(hNum);
            }
            if (validHorses.Count > 0)
                raceManager.SetActiveHorseNumbers(validHorses);
        }

        gameModeController.RebuildCompetitorCache();
        if (flowController != null)
            flowController.RefreshLiveStandings();

        // Verify all systems required for automatic start are genuinely initialized before emitting READY
        bool controllersReady = flowController != null
            && raceManager != null
            && gameModeController != null
            && gameModeController.ActiveMode == RaceGameMode.MobileIndividualRace
            && flowController.CurrentState == RaceFlowState.Ready
            && raceManager.horseMovers != null
            && raceManager.horseMovers.Count > 0;

        if (!controllersReady)
        {
            _individualClassroomManaged = false;
            EmitError(req.requestId, "Individual Mobile Race controllers or horses are not ready for synchronized start.");
            return;
        }

        _individualClassroomManaged = true;

        var activeHorseList = new List<int>(raceManager.horseMovers.Count);
        for (int i = 0; i < raceManager.horseMovers.Count; i++)
        {
            if (raceManager.horseMovers[i] != null)
                activeHorseList.Add(raceManager.horseMovers[i].HorseNumber);
        }

        EmitAck(
            req.requestId,
            $"Configured Individual Mobile Race session '{_activeClassroomSessionId}' ({activeHorseList.Count} horses, {qCount} questions).");

        var readyPayload = new FlutterIndividualRaceReadyPayload
        {
            sessionId = _activeClassroomSessionId,
            joinCode = payload.joinCode ?? "",
            sceneName = SceneManager.GetActiveScene().name,
            gameMode = gameModeController.ActiveMode.ToString(),
            raceState = flowController.CurrentState.ToString(),
            playerCount = activeHorseList.Count,
            horseNumbers = activeHorseList,
            ready = true
        };

        EmitEnvelope(new FlutterBridgeOutgoingEnvelope
        {
            requestId = req.requestId ?? "",
            eventType = EvtIndividualRaceReady,
            success = true,
            message = $"Unity Individual Mobile Race is ready ({activeHorseList.Count} horses).",
            payloadJson = JsonUtility.ToJson(readyPayload)
        });
    }

    private void HandleSyncIndividualCountdown(FlutterBridgeRequestEnvelope req)
    {
        if (flowController == null)
        {
            EmitError(req.requestId, "RaceFlowController is not available for synchronized countdown.");
            return;
        }

        FlutterIndividualCountdownPayload payload = null;
        if (!string.IsNullOrWhiteSpace(req.payloadJson))
        {
            try { payload = JsonUtility.FromJson<FlutterIndividualCountdownPayload>(req.payloadJson); }
            catch (Exception ex) { EmitError(req.requestId, $"Invalid sync_individual_countdown payload: {ex.Message}"); return; }
        }

        int rem = payload != null ? payload.remainingSeconds : 3;
        int total = payload != null && payload.totalSeconds > 0 ? payload.totalSeconds : 3;

        if (payload != null && !string.IsNullOrWhiteSpace(payload.sessionId) &&
            !string.IsNullOrWhiteSpace(_activeClassroomSessionId) &&
            !string.Equals(payload.sessionId.Trim(), _activeClassroomSessionId.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            EmitError(req.requestId, $"Countdown session mismatch: expected '{_activeClassroomSessionId}', got '{payload.sessionId}'.");
            return;
        }

        bool ok = flowController.SyncExternalCountdown(rem, total);
        if (!ok)
            EmitError(req.requestId, $"Cannot apply synchronized countdown tick ({rem}/{total}) in state '{flowController.CurrentState}'.");
        else
            EmitAck(req.requestId, $"Synchronized countdown tick applied: {rem}/{total}.");
    }

    private void HandleStartIndividualRace(FlutterBridgeRequestEnvelope req)
    {
        if (flowController == null)
        {
            EmitError(req.requestId, "RaceFlowController is not available to start Individual Mobile Race.");
            return;
        }

        FlutterStartIndividualRacePayload payload = null;
        if (!string.IsNullOrWhiteSpace(req.payloadJson))
        {
            try { payload = JsonUtility.FromJson<FlutterStartIndividualRacePayload>(req.payloadJson); }
            catch (Exception ex) { EmitError(req.requestId, $"Invalid start_individual_race payload: {ex.Message}"); return; }
        }

        if (payload != null && !string.IsNullOrWhiteSpace(payload.sessionId) &&
            !string.IsNullOrWhiteSpace(_activeClassroomSessionId) &&
            !string.Equals(payload.sessionId.Trim(), _activeClassroomSessionId.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            EmitError(req.requestId, $"Start race session mismatch: expected '{_activeClassroomSessionId}', got '{payload.sessionId}'.");
            return;
        }

        bool ok = flowController.StartRaceImmediatelyFromAuthoritativeSignal();
        if (!ok)
            EmitError(req.requestId, $"Unable to start Individual Mobile Race automatically from state '{flowController.CurrentState}'.");
        else
            EmitAck(req.requestId, "Individual Mobile Race started automatically.");
    }

    private void HandleClassroomHorseOutcome(FlutterBridgeRequestEnvelope req)
    {
        FlutterClassroomHorseOutcomePayload payload;
        try { payload = JsonUtility.FromJson<FlutterClassroomHorseOutcomePayload>(req.payloadJson); }
        catch (Exception ex) { EmitError(req.requestId, $"Invalid classroom_horse_outcome payload: {ex.Message}"); return; }

        if (payload == null)
        {
            EmitError(req.requestId, "Missing classroom_horse_outcome payload.");
            return;
        }

        string dedupeKey = !string.IsNullOrWhiteSpace(payload.eventId)
            ? payload.eventId.Trim()
            : $"{payload.sessionId}:{payload.questionId}:H{payload.horseNumber}";

        if (!_appliedClassroomEventIds.Add(dedupeKey))
        {
            EmitAck(req.requestId, $"Ignored duplicate classroom horse outcome '{dedupeKey}'.");
            return;
        }

        int horseNumber = payload.horseNumber;
        if (horseNumber <= 0 && gameModeController != null && !string.IsNullOrEmpty(payload.actorId))
            gameModeController.TryGetHorseNumberForActor(payload.actorId, out horseNumber);

        if (horseNumber <= 0 || horseNumber > 10)
        {
            EmitError(req.requestId, $"Invalid horseNumber '{horseNumber}' in classroom_horse_outcome.");
            return;
        }

        string normalizedOutcome = (payload.outcome ?? "").Trim().ToLowerInvariant();
        string normalizedEffect = (payload.unityEffect ?? "").Trim().ToLowerInvariant();
        string sourceTag = $"IndividualClassroom:{payload.questionId}:H{horseNumber}";

        bool isCorrect = normalizedOutcome == "correct";
        bool shouldApplyRaceEvent = isCorrect || normalizedOutcome == "incorrect" || normalizedEffect == "slow";
        bool applied = false;

        if (shouldApplyRaceEvent)
        {
            var raceOutcome = isCorrect ? RaceAnswerOutcome.Correct : RaceAnswerOutcome.Incorrect;
            string actorId = !string.IsNullOrWhiteSpace(payload.actorId) ? payload.actorId.Trim() : $"STU-{horseNumber:00}";

            if (participantManager != null && participantManager.GetParticipantById(actorId) != null)
            {
                var sub = new ParticipantAnswerSubmission(actorId, raceOutcome, assignedHorseNumber: horseNumber);
                applied = participantManager.SubmitParticipantAnswer(sub);
            }
            else
            {
                var raceEvt = new RaceAnswerEvent(horseNumber, raceOutcome, sourceTag);
                if (flowController != null)
                    applied = flowController.SubmitAnswerEvent(raceEvt);
                else if (raceManager != null)
                    applied = raceManager.SubmitAnswerEvent(raceEvt);
            }
        }

        EmitAck(req.requestId, $"Applied individual horse outcome '{normalizedOutcome}' for Horse {horseNumber} (applied={applied}).");
    }

    public void EmitRaceProgress()
    {
        if (raceManager == null || raceManager.horseMovers == null) return;

        var payload = new FlutterRaceProgressPayload
        {
            sessionId = _activeClassroomSessionId,
            raceState = flowController != null ? flowController.CurrentState.ToString() : raceManager.currentState.ToString(),
            raceTimerSeconds = raceManager.raceTimer
        };

        float finDist = Mathf.Max(1f, raceManager.finishDistance);
        for (int i = 0; i < raceManager.horseMovers.Count; i++)
        {
            var mover = raceManager.horseMovers[i];
            if (mover == null) continue;

            string actorId = $"STU-{mover.HorseNumber:00}";
            if (gameModeController != null && gameModeController.TryGetCompetitorForHorse(mover.HorseNumber, out var slot))
                actorId = slot.actorId;

            int rank = flowController != null ? flowController.GetLiveRankForHorse(mover.HorseNumber) : (i + 1);
            payload.horses.Add(new FlutterRaceProgressHorseEntry
            {
                actorId = actorId,
                horseNumber = mover.HorseNumber,
                progress01 = mover.GetProgress01(finDist),
                distanceTraveled = mover.distanceTraveled,
                liveRank = rank,
                hasFinished = mover.hasFinished,
                finishTimeSeconds = mover.finishTime
            });
        }

        EmitEnvelope(new FlutterBridgeOutgoingEnvelope
        {
            eventType = EvtRaceProgress,
            success = true,
            message = "Live race progress update.",
            payloadJson = JsonUtility.ToJson(payload)
        });
    }

    private void HandleCloseUnity(FlutterBridgeRequestEnvelope req)
    {
        if (interactiveBoardSession != null)
            interactiveBoardSession.ResetToTeacherSetup();
        else if (flowController != null)
            flowController.RequestReset();

        EmitAck(req.requestId, "Closing Unity host and returning to Flutter.");
        RequestReturnToFlutter("flutter_command");
    }

    /// <summary>
    /// Phase 24 — Announces to Flutter that the Unity race scene and bridge are ready for commands.
    /// </summary>
    public void NotifyUnityReady()
    {
        ResolveReferences();
        var statePayload = new FlutterGameStateEventPayload
        {
            previousState = "",
            currentState = flowController != null ? flowController.CurrentState.ToString() : "Ready",
            gameMode = gameModeController != null ? gameModeController.ActiveMode.ToString() : RaceGameMode.MobileIndividualRace.ToString(),
            activeHorseCount = raceManager != null ? raceManager.horseMovers.Count : 0,
            activeBankId = questionBankManager != null ? questionBankManager.ActiveBankId : ""
        };

        EmitEnvelope(new FlutterBridgeOutgoingEnvelope
        {
            eventType = EvtUnityReady,
            success = true,
            message = "Unity At Chabysh bridge ready.",
            payloadJson = JsonUtility.ToJson(statePayload)
        });
    }

    /// <summary>
    /// Phase 24 — Emits unity_closed and triggers the native transport close hook to return to Flutter.
    /// </summary>
    public void RequestReturnToFlutter(string reason = "teacher_exit")
    {
        string safeReason = string.IsNullOrWhiteSpace(reason) ? "teacher_exit" : reason.Trim();
        EmitEnvelope(new FlutterBridgeOutgoingEnvelope
        {
            eventType = EvtUnityClosed,
            success = true,
            message = safeReason
        });
        OnCloseUnityRequested?.Invoke(safeReason);
    }

    // ── Outbound Unity -> Flutter Notifications ──────────────────────────
    private void HandleFlowStateChanged(RaceFlowState previous, RaceFlowState next)
    {
        var statePayload = new FlutterGameStateEventPayload
        {
            previousState = previous.ToString(),
            currentState = next.ToString(),
            gameMode = gameModeController != null ? gameModeController.ActiveMode.ToString() : RaceGameMode.MobileIndividualRace.ToString(),
            activeHorseCount = raceManager != null ? raceManager.horseMovers.Count : 0,
            activeBankId = questionBankManager != null ? questionBankManager.ActiveBankId : ""
        };

        EmitEnvelope(new FlutterBridgeOutgoingEnvelope
        {
            eventType = EvtGameStateChanged,
            success = true,
            message = $"Race state changed: {previous} -> {next}",
            payloadJson = JsonUtility.ToJson(statePayload)
        });
    }

    private void HandleRaceCompleted(IReadOnlyList<HorseFinishRecord> finalOrder)
    {
        var results = BuildRaceResultsPayload(finalOrder);
        EmitEnvelope(new FlutterBridgeOutgoingEnvelope
        {
            eventType = EvtRaceResults,
            success = true,
            message = $"Race finished. Winner: {results.winnerName} (H{results.winnerHorseNumber:00})",
            payloadJson = JsonUtility.ToJson(results)
        });
    }

    public FlutterRaceResultsPayload BuildRaceResultsPayload(IReadOnlyList<HorseFinishRecord> finalOrder)
    {
        var payload = new FlutterRaceResultsPayload
        {
            gameMode = gameModeController != null ? gameModeController.ActiveMode.ToString() : RaceGameMode.MobileIndividualRace.ToString(),
            bankId = questionBankManager != null ? questionBankManager.ActiveBankId : "",
            totalRaceTimeSeconds = raceManager != null ? raceManager.raceTimer : 0f
        };

        if (finalOrder == null) return payload;

        bool isTeamMode = gameModeController != null && gameModeController.ActiveMode == RaceGameMode.InteractiveBoardTeamRace;
        for (int i = 0; i < finalOrder.Count; i++)
        {
            var rec = finalOrder[i];
            var entry = new FlutterRaceStandingEntry
            {
                rank = rec.rank,
                horseNumber = rec.horseNumber,
                finishTimeSeconds = rec.finishTime,
                isTeam = isTeamMode
            };

            if (isTeamMode && gameModeController != null && gameModeController.TryGetCompetitorForHorse(rec.horseNumber, out var slot))
            {
                entry.actorId = slot.actorId;
                entry.displayName = slot.displayName;
                var team = gameModeController.GetTeamById(slot.actorId);
                if (team != null)
                {
                    entry.correctAnswers = team.correctAnswers;
                    entry.incorrectAnswers = team.incorrectAnswers;
                    entry.timeoutCount = team.timeoutCount;
                    entry.totalPoints = team.totalPoints;
                }
            }
            else if (participantManager != null)
            {
                var p = participantManager.GetParticipantForHorse(rec.horseNumber);
                if (p != null)
                {
                    entry.actorId = p.participantId;
                    entry.displayName = p.displayName;
                    entry.correctAnswers = p.correctAnswers;
                    entry.incorrectAnswers = p.incorrectAnswers;
                }
                else
                {
                    entry.actorId = $"H{rec.horseNumber:00}";
                    entry.displayName = $"Horse {rec.horseNumber:00}";
                }
            }

            if (i == 0)
            {
                payload.winnerName = entry.displayName;
                payload.winnerHorseNumber = entry.horseNumber;
            }
            payload.standings.Add(entry);
        }

        return payload;
    }

    private void EmitAck(string requestId, string message, string payloadJson = "", List<string> warnings = null)
    {
        EmitEnvelope(new FlutterBridgeOutgoingEnvelope
        {
            requestId = requestId ?? "",
            eventType = EvtAck,
            success = true,
            message = message ?? "OK",
            warnings = warnings != null ? new List<string>(warnings) : new List<string>(),
            payloadJson = payloadJson ?? ""
        });
    }

    private void EmitError(string requestId, string message, List<string> errors = null, List<string> warnings = null)
    {
        var errList = errors != null && errors.Count > 0 ? new List<string>(errors) : new List<string> { message };
        EmitEnvelope(new FlutterBridgeOutgoingEnvelope
        {
            requestId = requestId ?? "",
            eventType = EvtError,
            success = false,
            message = message ?? "Error",
            errors = errList,
            warnings = warnings != null ? new List<string>(warnings) : new List<string>()
        });
    }

    private void EmitEnvelope(FlutterBridgeOutgoingEnvelope envelope)
    {
        outgoingMessagesSent++;
        OnOutgoingEnvelopeEmitted?.Invoke(envelope);

        if (_transport != null && _transport.IsConnected)
        {
            string json = JsonUtility.ToJson(envelope);
            _transport.SendToFlutter(json);
        }
    }
}
