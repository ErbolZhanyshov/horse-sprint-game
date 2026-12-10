using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Phase 20 — Professional Portrait Mobile Racing HUD for Kyrgyz At Chabysh.
///
/// Connects directly to existing race systems (zero duplicated logic, zero fake progress):
///   - TenHorseRaceManager (real 2 km track progress, live rankings, race timer, horse speeds)
///   - RaceFlowController (Start Countdown, Pause/Resume, Reset/New Race)
///   - RaceParticipantManager & TenHorseCompetitionHUD (player/selected horse identity & live sync)
///   - HorseColorIdentityConfig (coat & rider outfit identity swatches)
///   - TenHorseRaceCamera (camera mode switching)
///   - RaceCinematicDirector (countdown token, winner spotlight, final rankings transition)
/// </summary>
[DisallowMultipleComponent]
public class KyrgyzMobileRaceHUD : MonoBehaviour
{
    private static readonly int[] QuestionPresets = { 5, 10, 15, 20, 30 };

    [Header("Existing Race System References (Auto-Resolved)")]
    public RaceFlowController flowController;
    public TenHorseRaceManager raceManager;
    public RaceParticipantManager participantManager;
    public TenHorseCompetitionHUD legacyCompetitionHud;
    public TenHorseRaceCamera raceCamera;
    public HorseColorIdentityConfig colorConfig;
    public RaceCinematicDirector cinematicDirector;
    public RaceGameModeController gameModeController;
    public FlutterUnityBridgeController bridgeController;

    [Header("Top HUD — Position, Timer, Controls & 2 km Progress")]
    public Text positionValueText;
    public Text positionTotalText;
    public Text timerValueText;
    public Text stateTagText;
    public Button cameraButton;
    public Text cameraButtonLabel;
    public Button pauseButton;
    public Text pauseButtonLabel;
    public Image progressFillImage;
    public RectTransform progressTrackRect;
    public RectTransform playerProgressPip;
    public RectTransform leaderProgressPip;
    public Text progressDistanceText;

    [Header("Bottom Player / Horse Identity Strip")]
    public GameObject playerStripRoot;
    public Image horseCoatSwatchImage;
    public Image riderOutfitSwatchImage;
    public Text playerNameText;
    public Text playerHorseSubText;
    public Text playerSpeedBadgeText;
    public Image playerSpeedBadgeBg;
    public Button prevHorseButton;
    public Button nextHorseButton;

    [Header("Contextual State Overlays (Never Obstruct Active Racing)")]
    public GameObject readyStartRoot;
    public Button startRaceButton;
    public Button questionCountButton;
    public Text questionCountButtonText;

    public GameObject countdownRoot;
    public Text countdownBigText;
    public Text countdownSubText;

    public GameObject pauseModalRoot;
    public Text pauseModalDetailText;
    public Button resumeButton;
    public Button restartFromPauseButton;

    public GameObject winnerSpotlightRoot;
    public Text winnerNameText;
    public Text winnerDetailText;
    public Button winnerRankingsButton;
    public Button winnerNewRaceButton;

    public GameObject finalRankingsRoot;
    public Text finalRankingsHeaderText;
    public Text finalRankingsBodyText;
    public Text finalRankingsRightColumnText;
    public Button finalNewRaceButton;

    // Reusable zero-GC ranking list
    private readonly List<RaceHorseLaneMover> _sortedMovers = new List<RaceHorseLaneMover>(10);
    private bool _listenersBound;

    void Awake()
    {
        ResolveReferences();
        BindButtons();
    }

    void OnEnable()
    {
        ResolveReferences();
        BindButtons();
    }

    public void ResolveReferences()
    {
        if (flowController == null) flowController = FindAnyObjectByType<RaceFlowController>();
        if (raceManager == null) raceManager = FindAnyObjectByType<TenHorseRaceManager>();
        if (participantManager == null) participantManager = FindAnyObjectByType<RaceParticipantManager>();
        if (legacyCompetitionHud == null) legacyCompetitionHud = FindAnyObjectByType<TenHorseCompetitionHUD>();
        if (raceCamera == null) raceCamera = FindAnyObjectByType<TenHorseRaceCamera>();
        if (cinematicDirector == null) cinematicDirector = FindAnyObjectByType<RaceCinematicDirector>();
        if (gameModeController == null) gameModeController = FindAnyObjectByType<RaceGameModeController>();
        if (bridgeController == null) bridgeController = FindAnyObjectByType<FlutterUnityBridgeController>();
        if (colorConfig == null && legacyCompetitionHud != null) colorConfig = legacyCompetitionHud.colorConfig;
    }

    private void BindButtons()
    {
        if (_listenersBound) return;
        _listenersBound = true;

        if (startRaceButton != null)
            startRaceButton.onClick.AddListener(OnStartClicked);
        if (questionCountButton != null)
            questionCountButton.onClick.AddListener(OnCycleQuestionsClicked);
        if (cameraButton != null)
            cameraButton.onClick.AddListener(OnCameraCycleClicked);
        if (pauseButton != null)
            pauseButton.onClick.AddListener(OnPauseToggleClicked);
        if (resumeButton != null)
            resumeButton.onClick.AddListener(OnPauseToggleClicked);
        if (restartFromPauseButton != null)
            restartFromPauseButton.onClick.AddListener(OnResetClicked);
        if (winnerRankingsButton != null)
            winnerRankingsButton.onClick.AddListener(OnShowRankingsClicked);
        if (winnerNewRaceButton != null)
            winnerNewRaceButton.onClick.AddListener(OnResetClicked);
        if (finalNewRaceButton != null)
            finalNewRaceButton.onClick.AddListener(OnResetClicked);
        if (prevHorseButton != null)
            prevHorseButton.onClick.AddListener(() => StepSelectedParticipant(-1));
        if (nextHorseButton != null)
            nextHorseButton.onClick.AddListener(() => StepSelectedParticipant(+1));
    }

    private void OnStartClicked()
    {
        if (flowController != null) flowController.RequestStartCountdown();
        else if (raceManager != null) raceManager.StartRace();
    }

    private void OnPauseToggleClicked()
    {
        if (flowController != null) flowController.RequestTogglePause();
        else if (raceManager != null) raceManager.TogglePause();
    }

    private void OnResetClicked()
    {
        if (flowController != null) flowController.RequestReset();
        else if (raceManager != null) raceManager.ResetRace();
    }

    private void OnCameraCycleClicked()
    {
        if (raceCamera != null) raceCamera.CycleMode();
    }

    private void OnShowRankingsClicked()
    {
        if (cinematicDirector != null) cinematicDirector.SkipToFinalRankings();
    }

    private void OnCycleQuestionsClicked()
    {
        if (raceManager == null || GetEffectiveState() != RaceFlowState.Ready) return;
        int cur = raceManager.configuredQuestionCount;
        int next = QuestionPresets[0];
        for (int i = 0; i < QuestionPresets.Length; i++)
        {
            if (QuestionPresets[i] == cur)
            {
                next = QuestionPresets[(i + 1) % QuestionPresets.Length];
                break;
            }
        }
        raceManager.ConfigureQuestionCount(next, applyImmediatelyIfReady: true);
    }

    private void StepSelectedParticipant(int delta)
    {
        if (legacyCompetitionHud == null) return;
        int idx = legacyCompetitionHud.selectedParticipantIndex + delta;
        if (idx < 1) idx = 10;
        if (idx > 10) idx = 1;
        legacyCompetitionHud.selectedParticipantIndex = idx;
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

    void LateUpdate()
    {
        if (raceManager == null) return;

        RaceFlowState state = GetEffectiveState();
        BuildSortedRankings();

        int playerHorseNum = legacyCompetitionHud != null ? legacyCompetitionHud.GetSelectedHorseNumber() : 1;
        int playerRank = 1;
        RaceHorseLaneMover playerMover = null;
        RaceHorseLaneMover leaderMover = _sortedMovers.Count > 0 ? _sortedMovers[0] : null;

        for (int i = 0; i < _sortedMovers.Count; i++)
        {
            if (_sortedMovers[i].HorseNumber == playerHorseNum)
            {
                playerRank = i + 1;
                playerMover = _sortedMovers[i];
                break;
            }
        }
        if (playerMover == null && leaderMover != null)
        {
            playerMover = leaderMover;
            playerHorseNum = leaderMover.HorseNumber;
        }

        UpdateTopHud(state, playerRank, playerMover, leaderMover);
        UpdatePlayerStrip(state, playerHorseNum, playerMover);
        UpdateContextualOverlays(state, playerHorseNum);
    }

    private void BuildSortedRankings()
    {
        _sortedMovers.Clear();
        if (raceManager == null || raceManager.horseMovers == null) return;

        for (int i = 0; i < raceManager.horseMovers.Count; i++)
            if (raceManager.horseMovers[i] != null)
                _sortedMovers.Add(raceManager.horseMovers[i]);

        _sortedMovers.Sort((a, b) =>
        {
            if (a.hasFinished && b.hasFinished) return a.finishRank.CompareTo(b.finishRank);
            if (a.hasFinished) return -1;
            if (b.hasFinished) return 1;
            int cmp = b.distanceTraveled.CompareTo(a.distanceTraveled);
            return cmp != 0 ? cmp : a.HorseNumber.CompareTo(b.HorseNumber);
        });
    }

    private void UpdateTopHud(RaceFlowState state, int playerRank, RaceHorseLaneMover playerMover, RaceHorseLaneMover leaderMover)
    {
        // 1. Live Position (e.g. 1 / 10)
        if (positionValueText != null)
            positionValueText.text = playerRank.ToString();
        if (positionTotalText != null)
            positionTotalText.text = $"/{Mathf.Max(1, _sortedMovers.Count)}";

        // 2. Live Race Timer (mm:ss.t)
        float t = raceManager.raceTimer;
        int mins = (int)(t / 60f);
        float secs = t - mins * 60f;
        if (timerValueText != null)
            timerValueText.text = $"{mins:00}:{secs:00.0}";

        if (stateTagText != null)
        {
            stateTagText.text = state switch
            {
                RaceFlowState.Countdown => "COUNTDOWN",
                RaceFlowState.Racing    => (cinematicDirector != null && cinematicDirector.IsFinalStretch) ? "FINAL STRETCH" : "AT CHABYSH",
                RaceFlowState.Paused    => "PAUSED",
                RaceFlowState.Finished  => "FINISH",
                _                       => "START GATE"
            };
        }

        // 3. Camera & Pause button labels
        if (cameraButtonLabel != null && raceCamera != null)
        {
            cameraButtonLabel.text = raceCamera.currentMode switch
            {
                TenHorseRaceCamera.RaceCamMode.RaceFollowDiagonal => "3/4",
                TenHorseRaceCamera.RaceCamMode.RaceFollowSide     => "SIDE",
                _                                                 => "CAM"
            };
        }
        if (pauseButton != null)
        {
            bool canPause = (state == RaceFlowState.Racing || state == RaceFlowState.Paused);
            pauseButton.interactable = canPause;
        }
        if (pauseButtonLabel != null)
            pauseButtonLabel.text = state == RaceFlowState.Paused ? "▶" : "II";

        // 4. Real 2 km Race Progress Bar
        float physLen = Mathf.Max(1f, raceManager.PhysicalTrackLength);
        float finishDist = Mathf.Max(1f, raceManager.finishDistance);
        float playerProg01 = playerMover != null ? playerMover.GetProgress01(finishDist) : 0f;
        float leaderProg01 = leaderMover != null ? leaderMover.GetProgress01(finishDist) : 0f;
        float playerRealMeters = playerProg01 * physLen;

        if (progressFillImage != null)
            progressFillImage.fillAmount = playerProg01;

        if (progressTrackRect != null)
        {
            float trackW = progressTrackRect.rect.width;
            if (playerProgressPip != null)
                playerProgressPip.anchoredPosition = new Vector2(trackW * playerProg01, 0f);
            if (leaderProgressPip != null)
            {
                bool showLeaderSep = (leaderMover != null && playerMover != null && leaderMover != playerMover && state == RaceFlowState.Racing);
                leaderProgressPip.gameObject.SetActive(showLeaderSep);
                if (showLeaderSep)
                    leaderProgressPip.anchoredPosition = new Vector2(trackW * leaderProg01, 0f);
            }
        }

        if (progressDistanceText != null)
        {
            string totalKm = physLen >= 1000f ? $"{physLen / 1000f:0.0} km" : $"{physLen:0} m";
            progressDistanceText.text = $"{Mathf.RoundToInt(playerRealMeters):N0} m  /  {totalKm}";
        }
    }

    private bool IsInteractiveBoardOverlayActive =>
        gameModeController != null
        && gameModeController.ShowQuestionsOnMainDisplay
        && gameModeController.ActiveMode == RaceGameMode.InteractiveBoardTeamRace;

    private void UpdatePlayerStrip(RaceFlowState state, int playerHorseNum, RaceHorseLaneMover playerMover)
    {
        if (playerStripRoot != null)
        {
            // Keep visible during Ready, Countdown, Racing in Format 1; hide in Format 2 (InteractiveBoardHUD owns team cards)
            bool showStrip = !IsInteractiveBoardOverlayActive
                             && (state == RaceFlowState.Ready || state == RaceFlowState.Countdown || state == RaceFlowState.Racing);
            playerStripRoot.SetActive(showStrip);
            if (!showStrip) return;
        }

        HorseColorProfile col = colorConfig != null ? colorConfig.GetProfileForHorse(playerHorseNum) : null;

        if (playerNameText != null)
            playerNameText.text = ResolveDisplayNameForHorse(playerHorseNum, $"RACER {playerHorseNum:00}").ToUpperInvariant();

        if (playerHorseSubText != null)
        {
            string coat = col != null ? col.horseCoatName : "Kyrgyz Horse";
            playerHorseSubText.text = $"H{playerHorseNum:00}  ·  {coat}";
        }

        if (horseCoatSwatchImage != null && col != null)
            horseCoatSwatchImage.color = col.hudHorseSwatchColor;
        if (riderOutfitSwatchImage != null && col != null)
            riderOutfitSwatchImage.color = col.hudRiderColor;

        if (playerSpeedBadgeText != null && playerMover != null)
        {
            if (state == RaceFlowState.Ready || state == RaceFlowState.Countdown)
            {
                playerSpeedBadgeText.text = "READY";
                if (playerSpeedBadgeBg != null) playerSpeedBadgeBg.color = new Color(0.18f, 0.24f, 0.34f, 0.85f);
            }
            else if (playerMover.speedState == HorseSpeedState.Boost)
            {
                playerSpeedBadgeText.text = "BOOST ▲";
                if (playerSpeedBadgeBg != null) playerSpeedBadgeBg.color = new Color(0.10f, 0.56f, 0.28f, 0.92f);
            }
            else if (playerMover.speedState == HorseSpeedState.Slow)
            {
                playerSpeedBadgeText.text = "SLOW ▼";
                if (playerSpeedBadgeBg != null) playerSpeedBadgeBg.color = new Color(0.72f, 0.28f, 0.12f, 0.92f);
            }
            else
            {
                float kmh = playerMover.currentSpeed * 3.6f;
                playerSpeedBadgeText.text = $"{kmh:0} km/h";
                if (playerSpeedBadgeBg != null) playerSpeedBadgeBg.color = new Color(0.15f, 0.20f, 0.30f, 0.88f);
            }
        }

        bool canSwitchRacer = (state == RaceFlowState.Ready);
        if (prevHorseButton != null) prevHorseButton.gameObject.SetActive(canSwitchRacer);
        if (nextHorseButton != null) nextHorseButton.gameObject.SetActive(canSwitchRacer);
    }

    private void UpdateContextualOverlays(RaceFlowState state, int playerHorseNum)
    {
        bool teamBoardOwnsUi = IsInteractiveBoardOverlayActive;

        // 1. Ready Start CTA (Hidden in Format 2 Team Board AND hidden when Individual Classroom is externally controlled by Flutter)
        if (readyStartRoot != null)
        {
            bool managedByClassroom = bridgeController != null && bridgeController.IsIndividualClassroomManaged;
            bool showReady = !teamBoardOwnsUi && !managedByClassroom && state == RaceFlowState.Ready;
            readyStartRoot.SetActive(showReady);
            if (showReady && questionCountButtonText != null)
                questionCountButtonText.text = $"{raceManager.configuredQuestionCount} QUESTIONS";
        }

        // 2. Countdown Floating Typography
        if (countdownRoot != null)
        {
            bool showCd = (state == RaceFlowState.Countdown) || (flowController != null && flowController.IsShowingGoBanner);
            countdownRoot.SetActive(showCd);
            if (showCd && countdownBigText != null)
            {
                if (state == RaceFlowState.Countdown && flowController != null)
                {
                    countdownBigText.text = flowController.CountdownDisplayText;
                    if (countdownSubText != null) countdownSubText.text = "БАШТАЛЫШ — GET READY";
                }
                else
                {
                    countdownBigText.text = "БАШТАЛЫШ!";
                    if (countdownSubText != null) countdownSubText.text = "GO!";
                }
            }
        }

        // 3. Pause Modal
        if (pauseModalRoot != null)
        {
            pauseModalRoot.SetActive(state == RaceFlowState.Paused);
            if (state == RaceFlowState.Paused && pauseModalDetailText != null)
            {
                float t = raceManager.raceTimer;
                int mins = (int)(t / 60f);
                float secs = t - mins * 60f;
                pauseModalDetailText.text = $"Time {mins:00}:{secs:00.0}  ·  {Mathf.RoundToInt(raceManager.leadDistance / Mathf.Max(1f, raceManager.finishDistance) * raceManager.PhysicalTrackLength)} m";
            }
        }

        // 4. Finish: Winner Spotlight vs Final Rankings (Format 1 only; Format 2 uses InteractiveBoardHUD's Team Standings)
        bool isFinished = !teamBoardOwnsUi && (state == RaceFlowState.Finished);
        bool showSpotlight = isFinished && cinematicDirector != null && cinematicDirector.ShowingWinnerSpotlight && cinematicDirector.FinalRankingsAlpha < 0.35f;
        bool showRankings = isFinished && !showSpotlight;

        if (winnerSpotlightRoot != null)
        {
            winnerSpotlightRoot.SetActive(showSpotlight);
            if (showSpotlight)
            {
                HorseFinishRecord winRec = (raceManager.finishOrder != null && raceManager.finishOrder.Count > 0)
                    ? raceManager.finishOrder[0]
                    : null;
                int winHorse = winRec != null ? winRec.horseNumber : (_sortedMovers.Count > 0 ? _sortedMovers[0].HorseNumber : 1);
                string wName = ResolveDisplayNameForHorse(winHorse, $"HORSE {winHorse:00}").ToUpperInvariant();
                float wTime = winRec != null ? winRec.finishTime : raceManager.raceTimer;

                if (winnerNameText != null) winnerNameText.text = $"{wName}  (H{winHorse:00})";
                if (winnerDetailText != null) winnerDetailText.text = $"CHAMPION  ·  {wTime:0.00} s  ·  2.0 km";
            }
        }

        if (finalRankingsRoot != null)
        {
            finalRankingsRoot.SetActive(showRankings);
            if (showRankings && finalRankingsBodyText != null)
            {
                if (finalRankingsRightColumnText != null)
                {
                    // Clean 2-column landscape standings: #1..#5 left, #6..#10 right (all 10 visible at once!)
                    var sbLeft = new System.Text.StringBuilder(200);
                    var sbRight = new System.Text.StringBuilder(200);
                    int leftCount = Mathf.Min(5, _sortedMovers.Count);
                    for (int i = 0; i < leftCount; i++)
                        AppendRankLine(sbLeft, i + 1, _sortedMovers[i], _sortedMovers[i].HorseNumber == playerHorseNum);
                    for (int i = leftCount; i < _sortedMovers.Count; i++)
                        AppendRankLine(sbRight, i + 1, _sortedMovers[i], _sortedMovers[i].HorseNumber == playerHorseNum);

                    finalRankingsBodyText.text = sbLeft.ToString().TrimEnd();
                    finalRankingsRightColumnText.text = sbRight.ToString().TrimEnd();
                }
                else
                {
                    var sb = new System.Text.StringBuilder(256);
                    int count = Mathf.Min(6, _sortedMovers.Count);
                    for (int i = 0; i < count; i++)
                        AppendRankLine(sb, i + 1, _sortedMovers[i], _sortedMovers[i].HorseNumber == playerHorseNum);
                    finalRankingsBodyText.text = sb.ToString().TrimEnd();
                }
            }
        }
    }

    private string ResolveDisplayNameForHorse(int horseNumber, string fallback)
    {
        if (gameModeController != null && gameModeController.TryGetCompetitorForHorse(horseNumber, out var slot) && !string.IsNullOrEmpty(slot.displayName))
            return slot.displayName;
        RaceParticipant p = participantManager != null ? participantManager.GetParticipantForHorse(horseNumber) : null;
        return p != null ? p.displayName : fallback;
    }

    private void AppendRankLine(System.Text.StringBuilder sb, int rank, RaceHorseLaneMover m, bool isPlayer)
    {
        string name = ResolveDisplayNameForHorse(m.HorseNumber, $"Horse {m.HorseNumber:00}");
        string timeStr = m.hasFinished ? $"{m.finishTime:0.0}s" : $"{Mathf.RoundToInt(m.GetProgress01(raceManager.finishDistance) * 100f)}%";
        string marker = isPlayer ? "★ " : "   ";
        sb.AppendLine($"{marker}#{rank}   {name,-10}  H{m.HorseNumber:00}     {timeStr}");
    }
}
