using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Phase 6 — Kyrgyz-styled Race Flow HUD, Participant Roster & Live Dynamic Rankings,
/// Visual Highlight of Selected Participant's Horse, and Development-Only Participant Answer Simulator
/// for KyrgyzWorld_10Horse_Lineup_Test.unity.
///
/// Preserved controls (no conflicts):
///   SPACE = Start Countdown (Ready only)       [handled by RaceFlowController]
///   P     = Pause / Resume (Racing/Paused)     [handled by RaceFlowController]
///   R     = Reset / New Race (any state)       [handled by RaceFlowController]
///   V     = Cycle Camera Views                 [handled by TenHorseRaceCamera]
///   1..9,0 / C / X = Dev Participant Select (1..10) / Correct Answer / Incorrect Answer
/// </summary>
public class TenHorseCompetitionHUD : MonoBehaviour
{
    [Header("References")]
    public RaceFlowController flowController;
    public TenHorseRaceManager raceManager;
    public RaceParticipantManager participantManager;
    public TenHorseRaceCamera raceCamera;
    public HorseColorIdentityConfig colorConfig;
    public RaceCinematicDirector cinematicDirector;

    [Header("Dev Test Selection (Participant 1..10)")]
    [Range(1, 10)]
    public int selectedParticipantIndex = 1;

    // Backwards-compatible alias for earlier Phase 4/5 scripts
    public int selectedHorseNumber
    {
        get => GetSelectedHorseNumber();
        set => selectedParticipantIndex = Mathf.Clamp(value, 1, 10);
    }

    [Header("Display Options")]
    public bool showLiveRankingAndDevPanel = true;
    public bool showOverheadHorseTags = true;
    public bool hideAllHud = false;
    [Tooltip("Phase 20: Automatically hides prototype OnGUI panels when KyrgyzMobileRaceHUD Canvas is active (press F1 to toggle dev overlay).")]
    public bool suppressLegacyGuiWhenMobileHudActive = true;
    private KyrgyzMobileRaceHUD _mobileHud;
    private bool _devOverlayOverride;

    public bool showDevSimulatorPanel
    {
        get => showLiveRankingAndDevPanel;
        set => showLiveRankingAndDevPanel = value;
    }

    // Cached styles & 1x1 solid textures
    private bool _stylesReady;
    private Texture2D _panelBg;
    private Texture2D _cardBg;
    private Texture2D _accentCrimson;
    private Texture2D _accentGold;
    private Texture2D _championBg;
    private Texture2D _devHeaderBg;
    private Texture2D _barBg;
    private Texture2D _barNormal;
    private Texture2D _barBoost;
    private Texture2D _barSlow;
    private Texture2D _barFinished;
    private Texture2D _tagBg;
    private Texture2D _tagSelectedBg;
    private Texture2D _tagBoostBg;
    private Texture2D _tagSlowBg;
    private Texture2D _tagFinBg;
    private Texture2D _selectedRowBg;

    private GUIStyle _panelStyle;
    private GUIStyle _cardStyle;
    private GUIStyle _titleStyle;
    private GUIStyle _sectionStyle;
    private GUIStyle _labelStyle;
    private GUIStyle _smallLabelStyle;
    private GUIStyle _tinyLabelStyle;
    private GUIStyle _centerLabelStyle;
    private GUIStyle _centerSubLabelStyle;
    private GUIStyle _selectedBtnStyle;
    private GUIStyle _boostBtnStyle;
    private GUIStyle _slowBtnStyle;
    private GUIStyle _primaryBtnStyle;
    private GUIStyle _tagStyle;
    private GUIStyle _selectedChevronStyle;
    private GUIStyle _countdownStyle;
    private GUIStyle _countdownShadowStyle;
    private GUIStyle _rankingTitleStyle;
    private GUIStyle _championStyle;
    private GUIStyle _rankingRowStyle;

    void Awake()
    {
        if (flowController == null) flowController = GetComponent<RaceFlowController>();
        if (flowController == null) flowController = FindAnyObjectByType<RaceFlowController>();
        if (raceManager == null) raceManager = GetComponent<TenHorseRaceManager>();
        if (raceManager == null) raceManager = FindAnyObjectByType<TenHorseRaceManager>();
        if (participantManager == null) participantManager = GetComponent<RaceParticipantManager>();
        if (participantManager == null) participantManager = FindAnyObjectByType<RaceParticipantManager>();
        if (raceCamera == null) raceCamera = FindAnyObjectByType<TenHorseRaceCamera>();
        if (cinematicDirector == null) cinematicDirector = GetComponent<RaceCinematicDirector>();
        if (cinematicDirector == null) cinematicDirector = FindAnyObjectByType<RaceCinematicDirector>();
        _mobileHud = FindAnyObjectByType<KyrgyzMobileRaceHUD>();
    }

    void Update()
    {
        HandleDevHotkeys();
#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        if (kb != null && kb.f1Key.wasPressedThisFrame) _devOverlayOverride = !_devOverlayOverride;
#endif
    }

    public RaceParticipant GetSelectedParticipant()
    {
        if (participantManager == null) return null;
        return participantManager.GetParticipantByIndex(selectedParticipantIndex);
    }

    public int GetSelectedHorseNumber()
    {
        var p = GetSelectedParticipant();
        return p != null ? p.assignedHorseNumber : selectedParticipantIndex;
    }

    private RaceFlowState GetEffectiveState()
    {
        if (flowController != null) return flowController.CurrentState;
        if (raceManager == null) return RaceFlowState.Ready;
        return raceManager.currentState switch
        {
            TenHorseRaceManager.RaceState.Racing   => RaceFlowState.Racing,
            TenHorseRaceManager.RaceState.Paused   => RaceFlowState.Paused,
            TenHorseRaceManager.RaceState.Finished => RaceFlowState.Finished,
            _                                      => RaceFlowState.Ready
        };
    }

    private void TriggerStart()
    {
        if (flowController != null) flowController.RequestStartCountdown();
        else if (raceManager != null) raceManager.StartRace();
    }

    private void TriggerPauseToggle()
    {
        if (flowController != null) flowController.RequestTogglePause();
        else if (raceManager != null) raceManager.TogglePause();
    }

    private void TriggerReset()
    {
        if (flowController != null) flowController.RequestReset();
        else if (raceManager != null) raceManager.ResetRace();
    }

    private void TriggerSelectedCorrect()
    {
        if (participantManager != null)
            participantManager.SimulateCorrectAnswerByIndex(selectedParticipantIndex);
        else if (flowController != null)
            flowController.TriggerCorrectAnswer(selectedParticipantIndex);
        else if (raceManager != null)
            raceManager.TriggerCorrectAnswer(selectedParticipantIndex);
    }

    private void TriggerSelectedIncorrect()
    {
        if (participantManager != null)
            participantManager.SimulateIncorrectAnswerByIndex(selectedParticipantIndex);
        else if (flowController != null)
            flowController.TriggerIncorrectAnswer(selectedParticipantIndex);
        else if (raceManager != null)
            raceManager.TriggerIncorrectAnswer(selectedParticipantIndex);
    }

    private void TriggerAnswerForHorseOrParticipant(int horseNumber, bool correct)
    {
        if (participantManager != null)
        {
            var p = participantManager.GetParticipantForHorse(horseNumber);
            if (p != null)
            {
                // Keep UI selection synced with clicked participant
                for (int i = 0; i < participantManager.Participants.Count; i++)
                {
                    if (participantManager.Participants[i] == p)
                    {
                        selectedParticipantIndex = i + 1;
                        break;
                    }
                }
                if (correct) participantManager.SimulateCorrectAnswer(p.participantId);
                else participantManager.SimulateIncorrectAnswer(p.participantId);
                return;
            }
        }

        if (flowController != null)
        {
            if (correct) flowController.TriggerCorrectAnswer(horseNumber);
            else flowController.TriggerIncorrectAnswer(horseNumber);
        }
        else if (raceManager != null)
        {
            if (correct) raceManager.TriggerCorrectAnswer(horseNumber);
            else raceManager.TriggerIncorrectAnswer(horseNumber);
        }
    }

    private void HandleDevHotkeys()
    {
        if (raceManager == null) return;

        int picked = -1;
        bool triggerCorrect = false;
        bool triggerIncorrect = false;

#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.digit1Key.wasPressedThisFrame) picked = 1;
            else if (kb.digit2Key.wasPressedThisFrame) picked = 2;
            else if (kb.digit3Key.wasPressedThisFrame) picked = 3;
            else if (kb.digit4Key.wasPressedThisFrame) picked = 4;
            else if (kb.digit5Key.wasPressedThisFrame) picked = 5;
            else if (kb.digit6Key.wasPressedThisFrame) picked = 6;
            else if (kb.digit7Key.wasPressedThisFrame) picked = 7;
            else if (kb.digit8Key.wasPressedThisFrame) picked = 8;
            else if (kb.digit9Key.wasPressedThisFrame) picked = 9;
            else if (kb.digit0Key.wasPressedThisFrame) picked = 10;

            if (kb.cKey.wasPressedThisFrame) triggerCorrect = true;
            if (kb.xKey.wasPressedThisFrame) triggerIncorrect = true;
        }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.Alpha1)) picked = 1;
        else if (Input.GetKeyDown(KeyCode.Alpha2)) picked = 2;
        else if (Input.GetKeyDown(KeyCode.Alpha3)) picked = 3;
        else if (Input.GetKeyDown(KeyCode.Alpha4)) picked = 4;
        else if (Input.GetKeyDown(KeyCode.Alpha5)) picked = 5;
        else if (Input.GetKeyDown(KeyCode.Alpha6)) picked = 6;
        else if (Input.GetKeyDown(KeyCode.Alpha7)) picked = 7;
        else if (Input.GetKeyDown(KeyCode.Alpha8)) picked = 8;
        else if (Input.GetKeyDown(KeyCode.Alpha9)) picked = 9;
        else if (Input.GetKeyDown(KeyCode.Alpha0)) picked = 10;

        if (Input.GetKeyDown(KeyCode.C)) triggerCorrect = true;
        if (Input.GetKeyDown(KeyCode.X)) triggerIncorrect = true;
#endif

        if (picked >= 1 && picked <= 10)
            selectedParticipantIndex = picked;

        if (triggerCorrect)
            TriggerSelectedCorrect();
        else if (triggerIncorrect)
            TriggerSelectedIncorrect();
    }

    private static Texture2D MakeTex(Color c)
    {
        var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        tex.SetPixel(0, 0, c);
        tex.Apply();
        return tex;
    }

    private void InitStyles()
    {
        if (_stylesReady) return;

        _panelBg       = MakeTex(new Color(0.06f, 0.09f, 0.14f, 0.88f));
        _cardBg        = MakeTex(new Color(0.07f, 0.10f, 0.16f, 0.92f));
        _accentCrimson = MakeTex(new Color(0.72f, 0.13f, 0.15f, 0.96f));
        _accentGold    = MakeTex(new Color(0.95f, 0.77f, 0.24f, 0.98f));
        _championBg    = MakeTex(new Color(0.46f, 0.34f, 0.06f, 0.88f));
        _devHeaderBg   = MakeTex(new Color(0.14f, 0.18f, 0.26f, 0.92f));
        _barBg         = MakeTex(new Color(0.18f, 0.22f, 0.28f, 0.95f));
        _barNormal     = MakeTex(new Color(0.35f, 0.72f, 0.92f, 0.95f));
        _barBoost      = MakeTex(new Color(0.20f, 0.86f, 0.44f, 0.98f));
        _barSlow       = MakeTex(new Color(0.96f, 0.44f, 0.20f, 0.98f));
        _barFinished   = MakeTex(new Color(0.96f, 0.80f, 0.24f, 0.98f));
        _tagBg         = MakeTex(new Color(0.06f, 0.09f, 0.14f, 0.80f));
        _tagSelectedBg = MakeTex(new Color(0.56f, 0.40f, 0.06f, 0.96f));
        _tagBoostBg    = MakeTex(new Color(0.09f, 0.54f, 0.24f, 0.95f));
        _tagSlowBg     = MakeTex(new Color(0.72f, 0.24f, 0.11f, 0.95f));
        _tagFinBg      = MakeTex(new Color(0.68f, 0.52f, 0.08f, 0.95f));
        _selectedRowBg = MakeTex(new Color(0.30f, 0.42f, 0.20f, 0.58f));

        _panelStyle = new GUIStyle(GUI.skin.box);
        _panelStyle.normal.background = _panelBg;
        _panelStyle.padding = new RectOffset(10, 10, 8, 8);

        _cardStyle = new GUIStyle(GUI.skin.box);
        _cardStyle.normal.background = _cardBg;
        _cardStyle.padding = new RectOffset(14, 14, 12, 12);

        _titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, richText = true };
        _titleStyle.normal.textColor = Color.white;

        _sectionStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold, richText = true };
        _sectionStyle.normal.textColor = new Color(0.96f, 0.82f, 0.34f);

        _labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, richText = true };
        _labelStyle.normal.textColor = new Color(0.94f, 0.96f, 0.98f);

        _smallLabelStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, richText = true };
        _smallLabelStyle.normal.textColor = new Color(0.91f, 0.94f, 0.97f);

        _tinyLabelStyle = new GUIStyle(GUI.skin.label) { fontSize = 10, richText = true };
        _tinyLabelStyle.normal.textColor = new Color(0.86f, 0.90f, 0.95f);

        _centerLabelStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 17,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            richText = true
        };
        _centerLabelStyle.normal.textColor = Color.white;

        _centerSubLabelStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 12,
            alignment = TextAnchor.MiddleCenter,
            richText = true
        };
        _centerSubLabelStyle.normal.textColor = new Color(0.88f, 0.92f, 0.96f);

        _selectedBtnStyle = new GUIStyle(GUI.skin.button) { fontStyle = FontStyle.Bold, fontSize = 11 };
        _selectedBtnStyle.normal.textColor = new Color(1.0f, 0.90f, 0.32f);

        _boostBtnStyle = new GUIStyle(GUI.skin.button) { fontStyle = FontStyle.Bold, fontSize = 11 };
        _boostBtnStyle.normal.textColor = new Color(0.45f, 1.0f, 0.58f);

        _slowBtnStyle = new GUIStyle(GUI.skin.button) { fontStyle = FontStyle.Bold, fontSize = 11 };
        _slowBtnStyle.normal.textColor = new Color(1.0f, 0.56f, 0.42f);

        _primaryBtnStyle = new GUIStyle(GUI.skin.button) { fontStyle = FontStyle.Bold, fontSize = 13 };
        _primaryBtnStyle.normal.textColor = new Color(1.0f, 0.90f, 0.36f);

        _tagStyle = new GUIStyle(GUI.skin.box)
        {
            fontSize = 10,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            richText = true
        };
        _tagStyle.normal.textColor = Color.white;

        _selectedChevronStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 14,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        _selectedChevronStyle.normal.textColor = new Color(1.0f, 0.88f, 0.25f);

        _countdownStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 72,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            richText = true
        };
        _countdownStyle.normal.textColor = new Color(1.0f, 0.86f, 0.26f);

        _countdownShadowStyle = new GUIStyle(_countdownStyle);
        _countdownShadowStyle.normal.textColor = new Color(0f, 0f, 0f, 0.72f);

        _rankingTitleStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 17,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            richText = true
        };
        _rankingTitleStyle.normal.textColor = new Color(1.0f, 0.86f, 0.28f);

        _championStyle = new GUIStyle(GUI.skin.box)
        {
            fontSize = 12,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            richText = true
        };
        _championStyle.normal.background = _championBg;
        _championStyle.normal.textColor = new Color(1.0f, 0.92f, 0.42f);

        _rankingRowStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, richText = true };
        _rankingRowStyle.normal.textColor = Color.white;

        _stylesReady = true;
    }

    void OnGUI()
    {
        if (raceManager == null || hideAllHud) return;
        if (suppressLegacyGuiWhenMobileHudActive && !_devOverlayOverride)
        {
            if (_mobileHud == null) _mobileHud = FindAnyObjectByType<KyrgyzMobileRaceHUD>();
            if (_mobileHud != null && _mobileHud.isActiveAndEnabled) return;
        }
        InitStyles();

        var flowState = GetEffectiveState();

        if (showOverheadHorseTags)
            DrawOverheadTags(flowState);

        DrawTopLeftSessionBar(flowState);

        if (showLiveRankingAndDevPanel)
            DrawRightParticipantAndDevPanel(flowState);

        switch (flowState)
        {
            case RaceFlowState.Ready:
                DrawReadyOverlay();
                break;
            case RaceFlowState.Countdown:
                DrawCountdownOverlay();
                break;
            case RaceFlowState.Racing:
                if (flowController != null && flowController.IsShowingGoBanner)
                    DrawCountdownOverlay();
                else if (cinematicDirector != null && cinematicDirector.HasWinner)
                    DrawWinnerSpotlightBanner(isFinishedState: false);
                else if (raceManager.finishOrder != null && raceManager.finishOrder.Count > 0)
                    DrawProvisionalFinishTicker();
                break;
            case RaceFlowState.Paused:
                DrawPausedOverlay();
                break;
            case RaceFlowState.Finished:
                if (cinematicDirector != null && cinematicDirector.ShowingWinnerSpotlight)
                    DrawWinnerSpotlightBanner(isFinishedState: true);
                else
                    DrawFinalRankingScreen();
                break;
        }
    }

    // ── 1. Overhead World-Projected Participant & Horse Tags (+ Selected Highlight) ──
    private void DrawOverheadTags(RaceFlowState flowState)
    {
        Camera cam = raceCamera != null ? raceCamera.GetComponent<Camera>() : Camera.main;
        if (cam == null) return;

        int highlightedHorse = GetSelectedHorseNumber();
        var movers = raceManager.horseMovers;

        for (int i = 0; i < movers.Count; i++)
        {
            var m = movers[i];
            if (m == null) continue;

            Vector3 worldPos = m.transform.position + Vector3.up * 2.55f;
            Vector3 sp = cam.WorldToScreenPoint(worldPos);
            if (sp.z <= 0.5f) continue;

            float guiX = sp.x;
            float guiY = Screen.height - sp.y;
            if (guiX < -50 || guiX > Screen.width + 50 || guiY < -30 || guiY > Screen.height + 30)
                continue;

            bool isSelectedHorse = (m.HorseNumber == highlightedHorse);
            var participant = participantManager != null ? participantManager.GetParticipantForHorse(m.HorseNumber) : null;
            var colorProf = colorConfig != null ? colorConfig.GetProfileForHorse(m.HorseNumber) : null;
            string swatch = colorProf != null ? $"<color={colorProf.RiderColorHex}>■</color> " : "";
            string pLabel = participant != null ? $"{swatch}{participant.displayName} (H{m.HorseNumber})" : $"{swatch}H{m.HorseNumber}";
            int liveRank = flowController != null ? flowController.GetLiveRankForHorse(m.HorseNumber) : m.HorseNumber;

            string text;
            Texture2D bg;

            if (m.hasFinished)
            {
                text = $"#{m.finishRank} {pLabel}";
                bg = _tagFinBg;
            }
            else if (m.speedState == HorseSpeedState.Boost)
            {
                text = $"#{liveRank} {pLabel} BOOST";
                bg = _tagBoostBg;
            }
            else if (m.speedState == HorseSpeedState.Slow)
            {
                text = $"#{liveRank} {pLabel} SLOW";
                bg = _tagSlowBg;
            }
            else if (flowState == RaceFlowState.Racing || flowState == RaceFlowState.Paused)
            {
                text = isSelectedHorse ? $"★ #{liveRank} {pLabel}" : $"#{liveRank} {pLabel}";
                bg = isSelectedHorse ? _tagSelectedBg : _tagBg;
            }
            else
            {
                text = isSelectedHorse ? $"★ {pLabel}" : pLabel;
                bg = isSelectedHorse ? _tagSelectedBg : _tagBg;
            }

            float width = Mathf.Clamp(StripRichText(text).Length * 6.5f + 18f, 48f, 168f);
            float tagY = isSelectedHorse ? (guiY - 26f) : (guiY - 12f);
            Rect tagRect = new Rect(guiX - width * 0.5f, tagY, width, 20f);

            // Visual gold border & chevron marker highlighting the selected participant's horse in 3D space
            if (isSelectedHorse)
            {
                GUI.DrawTexture(new Rect(tagRect.x - 2f, tagRect.y - 2f, tagRect.width + 4f, tagRect.height + 4f), _accentGold);
                GUI.Label(new Rect(guiX - 10f, tagRect.yMax - 1f, 20f, 16f), "▼", _selectedChevronStyle);
            }

            _tagStyle.normal.background = bg;
            GUI.Box(tagRect, text, _tagStyle);
        }
    }

    // ── 2. Top-Left Compact Session HUD ──────────────────────────────────
    private void DrawTopLeftSessionBar(RaceFlowState flowState)
    {
        string stateColor = flowState switch
        {
            RaceFlowState.Ready     => "#80CBC4",
            RaceFlowState.Countdown => "#FFD54F",
            RaceFlowState.Racing    => "#66BB6A",
            RaceFlowState.Paused    => "#FFB74D",
            RaceFlowState.Finished  => "#FF8A65",
            _                       => "#FFFFFF"
        };

        string camLabel = raceCamera != null ? raceCamera.currentMode.ToString().Replace("RaceFollow", "") : "Chase";
        string formattedTime = RaceFlowController.FormatRaceTime(raceManager.raceTimer);

        Rect area = new Rect(12f, 10f, 286f, 198f);
        GUI.Box(area, GUIContent.none, _panelStyle);
        GUI.DrawTexture(new Rect(area.x, area.y, area.width, 3f), _accentCrimson);
        GUI.DrawTexture(new Rect(area.x, area.y + 3f, area.width * 0.35f, 2f), _accentGold);

        GUILayout.BeginArea(new Rect(area.x + 10f, area.y + 10f, area.width - 20f, area.height - 16f));
        GUILayout.Label("<b>KYRGYZ HORSE RACING</b>", _titleStyle);
        GUILayout.Label($"State: <b><color={stateColor}>{flowState.ToString().ToUpper()}</color></b>   |   Fin: <b>{raceManager.finishedCount}/{raceManager.horseMovers.Count}</b>", _labelStyle);
        GUILayout.Label($"Timer: <b>{formattedTime}</b>   |   Lead: {raceManager.leadDistance:F0}m/{raceManager.finishDistance:F0}m", _labelStyle);
        GUILayout.Label($"Q: <b>{raceManager.configuredQuestionCount}</b>  |  Base: {raceManager.raceSpeed:F1} m/s  |  Cam: {camLabel} [V]", _smallLabelStyle);
        GUILayout.Space(3);
        GUILayout.Label("<b>SPACE</b> Start | <b>P</b> Pause | <b>R</b> Reset | <b>V</b> Cam", _smallLabelStyle);
        GUILayout.Space(3);

        GUILayout.BeginHorizontal();
        GUI.enabled = (flowState == RaceFlowState.Ready);
        if (GUILayout.Button("Start", GUILayout.Height(23))) TriggerStart();

        GUI.enabled = (flowState == RaceFlowState.Racing || flowState == RaceFlowState.Paused);
        if (GUILayout.Button(flowState == RaceFlowState.Paused ? "Resume" : "Pause", GUILayout.Height(23)))
            TriggerPauseToggle();

        GUI.enabled = true;
        if (GUILayout.Button("Reset", GUILayout.Height(23))) TriggerReset();
        if (GUILayout.Button("Cam", GUILayout.Height(23)) && raceCamera != null)
            raceCamera.CycleMode();
        GUILayout.EndHorizontal();

        // Compact Question-Count selector (active only in Ready so configuration stays locked during a race)
        GUILayout.Space(3);
        GUILayout.BeginHorizontal();
        GUILayout.Label("<b>Questions:</b>", _tinyLabelStyle, GUILayout.Width(64f));
        GUI.enabled = (flowState == RaceFlowState.Ready);
        int[] presets = { 5, 10, 15, 20, 30 };
        for (int qi = 0; qi < presets.Length; qi++)
        {
            int qv = presets[qi];
            var st = (raceManager.configuredQuestionCount == qv) ? _selectedBtnStyle : GUI.skin.button;
            if (GUILayout.Button($"{qv}", st, GUILayout.Height(19)))
                raceManager.ConfigureQuestionCount(qv, applyImmediatelyIfReady: true);
        }
        GUI.enabled = true;
        GUILayout.EndHorizontal();

        GUILayout.EndArea();
    }

    // ── 3. Ready State Banner (Upper-Center, Unobtrusive) ────────────────
    private void DrawReadyOverlay()
    {
        float w = 392f;
        float h = 138f;
        float x = ComputeCenterX(w);
        float y = 14f;

        Rect card = new Rect(x, y, w, h);
        GUI.Box(card, GUIContent.none, _cardStyle);
        GUI.DrawTexture(new Rect(card.x, card.y, card.width, 3f), _accentCrimson);
        GUI.DrawTexture(new Rect(card.x, card.y + 3f, card.width, 2f), _accentGold);

        GUILayout.BeginArea(new Rect(card.x + 12f, card.y + 11f, card.width - 24f, card.height - 16f));
        GUILayout.Label("<color=#FFD54F>AT CHABYSH — READY TO RACE</color>", _centerLabelStyle);
        int pCount = participantManager != null ? participantManager.Participants.Count : raceManager.horseMovers.Count;
        GUILayout.Label($"All {pCount} riders lined up at Башталыш Start Gate.", _centerSubLabelStyle);
        GUILayout.Label("<color=#B0BEC5>Press <b>SPACE</b> or click below to begin 3-2-1 countdown</color>", _centerSubLabelStyle);
        GUILayout.Space(5);

        GUILayout.BeginHorizontal();
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("  START RACE  [SPACE]  ", _primaryBtnStyle, GUILayout.Height(28)))
            TriggerStart();
        GUILayout.FlexibleSpace();
        GUILayout.EndHorizontal();
        GUILayout.EndArea();
    }

    // ── 4. Countdown Overlay (3 -> 2 -> 1 -> GO!) ────────────────────────
    private void DrawCountdownOverlay()
    {
        if (flowController == null) return;
        string text = flowController.CountdownDisplayText;
        if (string.IsNullOrEmpty(text)) return;

        bool isGo = text == "GO!";
        float pulse = flowController.CountdownStepProgress01;
        // Smooth pop-in and gentle settle without jarring screen clutter
        float ease = 1f - Mathf.Pow(1f - Mathf.Clamp01(pulse), 2f);
        float alpha = isGo
            ? Mathf.Clamp01(1f - Mathf.InverseLerp(0.68f, 1.0f, pulse))
            : Mathf.Clamp01(Mathf.InverseLerp(0.0f, 0.10f, pulse) * (1f - 0.15f * pulse));

        int fontSize = Mathf.RoundToInt(Mathf.Lerp(isGo ? 80f : 76f, isGo ? 64f : 58f, ease));
        _countdownStyle.fontSize = fontSize;
        _countdownShadowStyle.fontSize = fontSize;
        _countdownStyle.normal.textColor = isGo
            ? new Color(0.32f, 0.96f, 0.50f)
            : new Color(1.0f, 0.85f, 0.25f);

        float w = isGo ? 344f : 312f;
        float h = 128f;
        float x = ComputeCenterX(w);
        float y = 22f;

        Color prevColor = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, Mathf.Max(0.25f, alpha));

        GUI.Box(new Rect(x, y, w, h), GUIContent.none, _cardStyle);
        GUI.DrawTexture(new Rect(x, y, w, 3f), isGo ? _barBoost : _accentCrimson);
        GUI.DrawTexture(new Rect(x, y + 3f, w, 2f), isGo ? _accentGold : _accentGold);

        Rect textRect = new Rect(x, y + 6f, w, 84f);
        GUI.Label(new Rect(textRect.x + 2f, textRect.y + 3f, textRect.width, textRect.height), text, _countdownShadowStyle);
        GUI.Label(textRect, text, _countdownStyle);

        string sub = isGo
            ? "<color=#69F0AE><b>RACE STARTED!</b></color>  <color=#FFD54F>АТ ЧАБЫШ БАШТАЛДЫ!</color>"
            : "<color=#CFD8DC>Hold position — launch on GO!</color>";
        GUI.Label(new Rect(x, y + 88f, w, 22f), sub, _centerSubLabelStyle);

        // Smooth step progress bar at card bottom
        Rect barBg = new Rect(x + 24f, y + h - 11f, w - 48f, 4f);
        GUI.DrawTexture(barBg, _barBg);
        float fill = isGo ? (1f - pulse) : (1f - pulse);
        GUI.DrawTexture(new Rect(barBg.x, barBg.y, barBg.width * Mathf.Clamp01(fill), barBg.height), isGo ? _barBoost : _accentGold);

        GUI.color = prevColor;
    }

    // ── 6B. Final Polish — Dynamic Kyrgyz Winner Celebration Spotlight Banner ──
    private void DrawWinnerSpotlightBanner(bool isFinishedState)
    {
        if (cinematicDirector == null || !cinematicDirector.HasWinner) return;

        float w = 456f;
        float h = isFinishedState ? 142f : 90f;
        float x = ComputeCenterX(w);
        float y = 14f;

        Rect card = new Rect(x, y, w, h);
        GUI.Box(card, GUIContent.none, _cardStyle);
        GUI.DrawTexture(new Rect(card.x, card.y, card.width, 3f), _accentCrimson);
        GUI.DrawTexture(new Rect(card.x, card.y + 3f, card.width, 2f), _accentGold);

        GUILayout.BeginArea(new Rect(card.x + 12f, card.y + 10f, card.width - 24f, card.height - 14f));
        GUILayout.Label("<color=#FFD54F>★  АТ ЧАБЫШ ЖЕҢҮҮЧҮСҮ — CHAMPION!  ★</color>", _rankingTitleStyle);

        int totalAns = cinematicDirector.WinnerCorrectCount + cinematicDirector.WinnerIncorrectCount;
        string statsPart = totalAns > 0
            ? $"  <color=#81C784>[{cinematicDirector.WinnerCorrectCount}✓ {cinematicDirector.WinnerIncorrectCount}✗ · {cinematicDirector.WinnerAccuracyPct:F0}%]</color>"
            : "";

        string winnerLine =
            $"<color={cinematicDirector.WinnerRiderColorHex}>■</color>  <b>{cinematicDirector.WinnerParticipantName}</b> (H{cinematicDirector.WinnerHorseNumber:00})  —  <b>{cinematicDirector.WinnerFinishTime:F2}s</b>{statsPart}";
        GUILayout.Box(winnerLine, _championStyle, GUILayout.Height(28));

        if (isFinishedState)
        {
            GUILayout.Space(4);
            // Smooth celebration spotlight progress bar
            Rect pBarBg = GUILayoutUtility.GetRect(w - 28f, 4f);
            GUI.DrawTexture(pBarBg, _barBg);
            float prog = cinematicDirector.WinnerSpotlightProgress01;
            GUI.DrawTexture(new Rect(pBarBg.x, pBarBg.y, pBarBg.width * prog, pBarBg.height), _accentGold);

            GUILayout.Space(5);
            GUILayout.BeginHorizontal();
            GUILayout.Label("<color=#CFD8DC>Victory Salute at Мара Finish Gate</color>", _centerSubLabelStyle);
            if (GUILayout.Button("Rankings →", _primaryBtnStyle, GUILayout.Width(92), GUILayout.Height(24)))
                cinematicDirector.SkipToFinalRankings();
            if (GUILayout.Button("New Race [R]", GUILayout.Width(96), GUILayout.Height(24)))
                TriggerReset();
            GUILayout.EndHorizontal();
        }
        else
        {
            GUILayout.Label($"<color=#B0BEC5>Finished: {raceManager.finishedCount}/{raceManager.horseMovers.Count} horses crossing Мара Finish Gate...</color>", _centerSubLabelStyle);
        }

        GUILayout.EndArea();
    }

    // ── 5. Paused Overlay ────────────────────────────────────────────────
    private void DrawPausedOverlay()
    {
        float w = 368f;
        float h = 134f;
        float x = ComputeCenterX(w);
        float y = 16f;

        Rect card = new Rect(x, y, w, h);
        GUI.Box(card, GUIContent.none, _cardStyle);
        GUI.DrawTexture(new Rect(card.x, card.y, card.width, 3f), _barSlow);

        GUILayout.BeginArea(new Rect(card.x + 12f, card.y + 10f, card.width - 24f, card.height - 16f));
        GUILayout.Label("<color=#FFB74D>RACE PAUSED</color>", _centerLabelStyle);
        GUILayout.Label($"Frozen Time: <b>{RaceFlowController.FormatRaceTime(raceManager.raceTimer)}</b>   |   Lead: <b>{raceManager.leadDistance:F1}m</b>", _centerSubLabelStyle);
        GUILayout.Label("<color=#B0BEC5>Progress & speeds frozen  |  Answer events locked</color>", _centerSubLabelStyle);
        GUILayout.Space(5);

        GUILayout.BeginHorizontal();
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("  Resume [P]  ", _primaryBtnStyle, GUILayout.Height(26)))
            TriggerPauseToggle();
        GUILayout.Space(10);
        if (GUILayout.Button("  Reset [R]  ", GUILayout.Height(26)))
            TriggerReset();
        GUILayout.FlexibleSpace();
        GUILayout.EndHorizontal();
        GUILayout.EndArea();
    }

    // ── 6. Provisional Finish Ticker ─────────────────────────────────────
    private void DrawProvisionalFinishTicker()
    {
        var order = raceManager.finishOrder;
        int show = Mathf.Min(order.Count, 3);
        string summary = "<b>Finished:</b> ";
        for (int i = 0; i < show; i++)
        {
            if (i > 0) summary += "  |  ";
            var p = participantManager != null ? participantManager.GetParticipantForHorse(order[i].horseNumber) : null;
            string who = p != null ? $"{p.displayName}(H{order[i].horseNumber})" : $"H{order[i].horseNumber}";
            summary += $"<color=#FFD54F>#{order[i].rank}</color> {who} {order[i].finishTime:F1}s";
        }
        if (order.Count > show) summary += $" +{order.Count - show}";

        float w = 420f;
        float x = ComputeCenterX(w);
        _tagStyle.normal.background = _cardBg;
        GUI.Box(new Rect(x, 12f, w, 28f), summary, _tagStyle);
    }

    // ── 7. Final Ranking Screen (Winner + Participant Stats + Accuracy) ──
    private void DrawFinalRankingScreen()
    {
        var order = raceManager.finishOrder;
        if (order == null || order.Count == 0) return;

        float fadeAlpha = cinematicDirector != null ? Mathf.Clamp01(cinematicDirector.FinalRankingsAlpha) : 1f;
        if (fadeAlpha <= 0.01f) fadeAlpha = 1f;

        Color prevColor = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, fadeAlpha);

        float w = 424f;
        float h = 176f + order.Count * 21f;
        float x = ComputeCenterX(w);
        float y = 14f;

        Rect card = new Rect(x, y, w, h);
        GUI.Box(card, GUIContent.none, _cardStyle);
        GUI.DrawTexture(new Rect(card.x, card.y, card.width, 3f), _accentCrimson);
        GUI.DrawTexture(new Rect(card.x, card.y + 3f, card.width, 2f), _accentGold);

        GUILayout.BeginArea(new Rect(card.x + 12f, card.y + 12f, card.width - 24f, card.height - 20f));
        GUILayout.Label("AT CHABYSH — FINAL RANKINGS", _rankingTitleStyle);
        GUILayout.Space(4);

        var winner = order[0];
        var winP = participantManager != null ? participantManager.GetParticipantForHorse(winner.horseNumber) : null;
        var winColor = colorConfig != null ? colorConfig.GetProfileForHorse(winner.horseNumber) : null;
        string winSwatch = winColor != null ? $"<color={winColor.RiderColorHex}>■</color> " : "";
        string winLabel = winP != null
            ? $"★ 1ST CHAMPION: {winSwatch}{winP.displayName} (H{winner.horseNumber:00}) — {winner.finishTime:F2}s | {winP.correctAnswers}✓ {winP.incorrectAnswers}✗ ({winP.AccuracyPercent:F0}%)"
            : $"★ 1ST CHAMPION: {winSwatch}HORSE {winner.horseNumber:00} ({winner.laneLabel}) — {winner.finishTime:F2}s";

        GUILayout.Box(winLabel, _championStyle, GUILayout.Height(30));
        GUILayout.Space(6);

        for (int i = 0; i < order.Count; i++)
        {
            var r = order[i];
            var p = participantManager != null ? participantManager.GetParticipantForHorse(r.horseNumber) : null;
            var prof = colorConfig != null ? colorConfig.GetProfileForHorse(r.horseNumber) : null;
            string swatch = prof != null ? $"<color={prof.RiderColorHex}>■</color> " : "";
            string medalColor = r.rank switch
            {
                1 => "#FFD54F",
                2 => "#E0E0E0",
                3 => "#FFAB91",
                _ => "#B0BEC5"
            };
            string badge = r.rank switch
            {
                1 => "1ST",
                2 => "2ND",
                3 => "3RD",
                _ => $"#{r.rank,2}"
            };
            string namePart = p != null ? $"{swatch}{p.displayName,-8} (H{r.horseNumber:00})" : $"{swatch}Horse {r.horseNumber:00}";
            string statPart = p != null ? $"  <color=#80CBC4>[{p.correctAnswers}✓ {p.incorrectAnswers}✗ · {p.AccuracyPercent:F0}%]</color>" : "";
            string row = $"<b><color={medalColor}>{badge,3}</color></b>  {namePart} — <b>{r.finishTime:F2}s</b>{statPart}";
            if (r.rank == 1) row = $"<b><color=#FFF176>{row}</color></b>";
            GUILayout.Label(row, _rankingRowStyle, GUILayout.Height(19));
        }

        GUILayout.Space(7);
        GUILayout.BeginHorizontal();
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("  NEW RACE / RESET  [R]  ", _primaryBtnStyle, GUILayout.Height(28)))
            TriggerReset();
        GUILayout.FlexibleSpace();
        GUILayout.EndHorizontal();

        GUILayout.EndArea();
        GUI.color = prevColor;
    }

    // ── 8. Right Panel: Participant Panel + Live Rankings + Dev Participant Simulator ──
    private void DrawRightParticipantAndDevPanel(RaceFlowState flowState)
    {
        float panelW = 358f;
        float panelH = Mathf.Min(Screen.height - 16f, 566f);
        float panelX = Screen.width - panelW - 10f;

        Rect panel = new Rect(panelX, 8f, panelW, panelH);
        GUI.Box(panel, GUIContent.none, _panelStyle);
        GUI.DrawTexture(new Rect(panel.x, panel.y, panel.width, 3f), _accentGold);

        GUILayout.BeginArea(new Rect(panel.x + 8f, panel.y + 7f, panel.width - 16f, panel.height - 12f));

        // ── Section A: Participant Roster & Dynamic Live Rankings ──
        string rankHeader = (flowState == RaceFlowState.Racing || flowState == RaceFlowState.Paused)
            ? "<b>PARTICIPANTS & LIVE RANKINGS</b>"
            : (flowState == RaceFlowState.Finished ? "<b>FINAL PARTICIPANT STANDINGS</b>" : "<b>PARTICIPANTS & HORSE ASSIGNMENTS</b>");
        GUILayout.Label(rankHeader, _titleStyle);

        bool canTriggerAnswers = (flowState == RaceFlowState.Racing);
        int selectedHorse = GetSelectedHorseNumber();

        if (flowController != null && flowController.LiveStandings.Count > 0)
        {
            var standings = flowController.LiveStandings;
            for (int i = 0; i < standings.Count; i++)
                DrawParticipantStandingRow(standings[i], panelW - 18f, canTriggerAnswers, selectedHorse);
        }
        else
        {
            var movers = raceManager.horseMovers;
            for (int i = 0; i < movers.Count; i++)
            {
                var m = movers[i];
                if (m == null) continue;
                DrawParticipantStandingRow(new LiveHorseStanding
                {
                    liveRank = m.hasFinished ? m.finishRank : (i + 1),
                    horseNumber = m.HorseNumber,
                    laneLabel = m.LaneLabel,
                    distanceTraveled = m.distanceTraveled,
                    progress01 = m.GetProgress01(raceManager.finishDistance),
                    currentSpeed = m.currentSpeed,
                    speedMultiplier = m.currentSpeedMultiplier,
                    speedState = m.speedState,
                    stateTimeRemaining = m.stateTimeRemaining,
                    hasFinished = m.hasFinished,
                    finishTime = m.finishTime
                }, panelW - 18f, canTriggerAnswers, selectedHorse);
            }
        }

        GUILayout.Space(4);

        // ── Section B: Clearly Labeled Development-Only Participant Simulator ──
        var selP = GetSelectedParticipant();
        Rect devHdr = GUILayoutUtility.GetRect(panelW - 18f, 18f);
        GUI.DrawTexture(devHdr, _devHeaderBg);
        string hdrText = selP != null
            ? $"[DEV ONLY] Selected: <b>{selP.displayName}</b> ({selP.participantId} → <b>H{selP.assignedHorseNumber:00}</b>)"
            : $"[DEV ONLY] Selected: <b>Horse {selectedParticipantIndex}</b>";
        GUI.Label(new Rect(devHdr.x + 4f, devHdr.y + 1f, devHdr.width - 8f, 17f), hdrText, _sectionStyle);

        if (selP != null)
        {
            var selColor = colorConfig != null ? colorConfig.GetProfileForHorse(selP.assignedHorseNumber) : null;
            string colorInfo = selColor != null
                ? $"  |  <color={selColor.RiderColorHex}>■</color> {selColor.horseCoatName} / {selColor.riderOutfitName}"
                : "";
            GUILayout.Label(
                $"Stats: <b>{selP.correctAnswers}✓ {selP.incorrectAnswers}✗</b> ({selP.AccuracyPercent:F0}%){colorInfo}",
                _tinyLabelStyle);
        }

        // Participant 1..10 quick selector buttons
        GUILayout.BeginHorizontal();
        for (int pIdx = 1; pIdx <= 5; pIdx++)
        {
            var p = participantManager != null ? participantManager.GetParticipantByIndex(pIdx) : null;
            string lbl = p != null ? $"P{pIdx}:H{p.assignedHorseNumber}" : $"P{pIdx}";
            var st = pIdx == selectedParticipantIndex ? _selectedBtnStyle : GUI.skin.button;
            if (GUILayout.Button(lbl, st, GUILayout.Height(19))) selectedParticipantIndex = pIdx;
        }
        GUILayout.EndHorizontal();

        GUILayout.BeginHorizontal();
        for (int pIdx = 6; pIdx <= 10; pIdx++)
        {
            var p = participantManager != null ? participantManager.GetParticipantByIndex(pIdx) : null;
            string lbl = p != null ? $"P{pIdx}:H{p.assignedHorseNumber}" : $"P{pIdx}";
            var st = pIdx == selectedParticipantIndex ? _selectedBtnStyle : GUI.skin.button;
            if (GUILayout.Button(lbl, st, GUILayout.Height(19))) selectedParticipantIndex = pIdx;
        }
        GUILayout.EndHorizontal();

        GUILayout.Space(2);
        GUI.enabled = canTriggerAnswers;
        GUILayout.BeginHorizontal();
        string whoBtn = selP != null ? selP.displayName : $"P{selectedParticipantIndex}";
        if (GUILayout.Button($"+ Correct ({whoBtn}) [C]", _boostBtnStyle, GUILayout.Height(22)))
            TriggerSelectedCorrect();
        if (GUILayout.Button($"- Incorrect ({whoBtn}) [X]", _slowBtnStyle, GUILayout.Height(22)))
            TriggerSelectedIncorrect();
        GUILayout.EndHorizontal();
        GUI.enabled = true;

        // Compact Horse Assignment rearrangement controls (works anytime, duplicate-proof swap)
        if (participantManager != null && selP != null)
        {
            GUILayout.Space(2);
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Reassign {selP.displayName}:", _tinyLabelStyle, GUILayout.Width(104f));
            if (GUILayout.Button("< Prev H", GUILayout.Height(19)))
            {
                int prevH = selP.assignedHorseNumber > 1 ? selP.assignedHorseNumber - 1 : RaceParticipantManager.ParticipantCount;
                participantManager.AssignParticipantToHorse(selP.participantId, prevH);
            }
            if (GUILayout.Button("Next H >", GUILayout.Height(19)))
            {
                int nextH = selP.assignedHorseNumber < RaceParticipantManager.ParticipantCount ? selP.assignedHorseNumber + 1 : 1;
                participantManager.AssignParticipantToHorse(selP.participantId, nextH);
            }
            if (GUILayout.Button("Default", GUILayout.Height(19), GUILayout.Width(58f)))
                participantManager.ResetDefaultAssignments();
            GUILayout.EndHorizontal();
        }

        GUILayout.EndArea();
    }

    private void DrawParticipantStandingRow(LiveHorseStanding s, float rowWidth, bool canTriggerAnswers, int selectedHorse)
    {
        var p = participantManager != null ? participantManager.GetParticipantForHorse(s.horseNumber) : null;
        bool isSelected = (s.horseNumber == selectedHorse);

        Rect rowRect = GUILayoutUtility.GetRect(rowWidth, 32f);
        if (isSelected)
            GUI.DrawTexture(rowRect, _selectedRowBg);

        string rankColor = s.liveRank switch
        {
            1 => "#FFD54F",
            2 => "#E0E0E0",
            3 => "#FFAB91",
            _ => "#90A4AE"
        };

        string stateTag;
        Texture2D barTex;
        if (s.hasFinished)
        {
            stateTag = $"<color=#FFD54F><b>FIN {s.finishTime:F1}s</b></color>";
            barTex = _barFinished;
        }
        else if (s.speedState == HorseSpeedState.Boost)
        {
            stateTag = $"<color=#69F0AE><b>BOOST</b></color>";
            barTex = _barBoost;
        }
        else if (s.speedState == HorseSpeedState.Slow)
        {
            stateTag = $"<color=#FF8A65><b>SLOW</b></color>";
            barTex = _barSlow;
        }
        else
        {
            stateTag = $"<color=#B0BEC5>{s.currentSpeed:F1}m/s</color>";
            barTex = _barNormal;
        }

        string pName = p != null ? p.displayName : $"Horse {s.horseNumber}";
        var cProf = colorConfig != null ? colorConfig.GetProfileForHorse(s.horseNumber) : null;
        string riderSwatch = cProf != null ? $"<color={cProf.RiderColorHex}>■</color>" : "<color=#4DD0E1>●</color>";
        string statsStr = p != null
            ? $"<color=#A5D6A7>{p.correctAnswers}✓</color>/<color=#FFAB91>{p.incorrectAnswers}✗</color>"
            : "";

        string topText = $"<color={rankColor}><b>#{s.liveRank,2}</b></color> {riderSwatch} <b>{pName}</b> <color=#FFD54F>H{s.horseNumber:00}</color> {statsStr} {stateTag}";
        GUI.Label(new Rect(rowRect.x + 3f, rowRect.y + 0f, rowRect.width - 48f, 17f), topText, _tinyLabelStyle);

        bool prevEnabled = GUI.enabled;
        GUI.enabled = canTriggerAnswers && !s.hasFinished;
        if (GUI.Button(new Rect(rowRect.xMax - 45f, rowRect.y + 1f, 21f, 16f), "+"))
            TriggerAnswerForHorseOrParticipant(s.horseNumber, correct: true);
        if (GUI.Button(new Rect(rowRect.xMax - 22f, rowRect.y + 1f, 21f, 16f), "-"))
            TriggerAnswerForHorseOrParticipant(s.horseNumber, correct: false);
        GUI.enabled = prevEnabled;

        Rect barRect = new Rect(rowRect.x + 4f, rowRect.y + 19f, rowRect.width - 104f, 9f);
        GUI.DrawTexture(barRect, _barBg);
        if (s.progress01 > 0.001f)
            GUI.DrawTexture(new Rect(barRect.x, barRect.y, barRect.width * s.progress01, barRect.height), barTex);

        string rightMetric = p != null && p.TotalAnswers > 0
            ? $"{s.progress01 * 100f:F0}% ({p.AccuracyPercent:F0}%)"
            : $"{s.progress01 * 100f:F0}% {s.distanceTraveled:F0}m";

        GUI.Label(new Rect(barRect.xMax + 4f, rowRect.y + 15f, 98f, 16f), rightMetric, _tinyLabelStyle);
    }

    private static string StripRichText(string input)
    {
        if (string.IsNullOrEmpty(input)) return "";
        var sb = new System.Text.StringBuilder(input.Length);
        bool inTag = false;
        for (int i = 0; i < input.Length; i++)
        {
            char c = input[i];
            if (c == '<') { inTag = true; continue; }
            if (c == '>') { inTag = false; continue; }
            if (!inTag) sb.Append(c);
        }
        return sb.ToString();
    }

    private float ComputeCenterX(float width)
    {
        float ideal = (Screen.width - width) * 0.5f - 42f;
        float minX = 290f;
        float maxX = Mathf.Max(minX, Screen.width - width - 374f);
        return Mathf.Clamp(ideal, minX, maxX);
    }
}
