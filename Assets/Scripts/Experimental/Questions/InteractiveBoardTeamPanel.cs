using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Phase 22 — Reusable Interactive Board Team Question Panel (supports 2-team & 3-team layouts).
///
/// Displays:
///   - Team name, team color crest/header bar, and horse identity (horse #, coat swatch, live rank, mini progress bar)
///   - Live score & correct-answer counter
///   - Per-panel countdown timer bar & numeric seconds
///   - Question metadata (category, difficulty, points) and large classroom-readable question text
///   - 2 to 4 large touchscreen-friendly answer buttons (A, B, C, D)
///   - Immediate button lock upon submission (preventing duplicate/accidental taps)
///   - Clear Correct / Incorrect / Timeout visual feedback & waiting state while other teams finish
///   - Zero leakage of other teams' questions or answers
///   - Smooth round-entry animation (alpha + subtle pop)
/// </summary>
[DisallowMultipleComponent]
public class InteractiveBoardTeamPanel : MonoBehaviour
{
    private static readonly string[] OptionLetters = { "A", "B", "C", "D" };

    // Polished Kyrgyz-inspired semantic palette
    private static readonly Color OptionIdleBg        = new Color(0.11f, 0.15f, 0.23f, 0.94f);
    private static readonly Color OptionLockedDimBg   = new Color(0.08f, 0.11f, 0.17f, 0.65f);
    private static readonly Color OptionCorrectBg     = new Color(0.10f, 0.58f, 0.30f, 0.98f);
    private static readonly Color OptionIncorrectBg   = new Color(0.76f, 0.17f, 0.16f, 0.98f);
    private static readonly Color OptionRevealBg      = new Color(0.12f, 0.44f, 0.25f, 0.88f);

    private static readonly Color FeedbackNeutralBg   = new Color(0.13f, 0.17f, 0.25f, 0.92f);
    private static readonly Color FeedbackCorrectBg   = new Color(0.09f, 0.50f, 0.26f, 0.96f);
    private static readonly Color FeedbackIncorrectBg = new Color(0.70f, 0.16f, 0.14f, 0.96f);
    private static readonly Color FeedbackTimeoutBg   = new Color(0.68f, 0.38f, 0.08f, 0.96f);

    private static readonly Color TimerGoldColor      = new Color(0.96f, 0.80f, 0.30f, 1f);
    private static readonly Color TimerAmberColor     = new Color(0.98f, 0.58f, 0.16f, 1f);
    private static readonly Color TimerUrgentColor    = new Color(0.92f, 0.22f, 0.20f, 1f);

    [Header("Panel Visual Components")]
    public CanvasGroup canvasGroup;
    public RectTransform panelRect;
    public Image teamAccentStripImage;
    public Image teamColorCrestImage;
    public Image horseCoatSwatchImage;
    public Text teamNameText;
    public Text horseIdentityText;
    public Text scoreBadgeText;
    public Image speedStateBg;
    public Text speedStateText;
    public Image horseMiniProgressFill;

    [Header("Timer & Question Body")]
    public Image timerFillImage;
    public Text timerSecondsText;
    public Text metaEyebrowText;
    public Text questionText;

    [Header("Touchscreen Answer Buttons (2–4 Options)")]
    public RectTransform optionsContainer;
    public Button[] optionButtons = new Button[4];
    public Image[] optionBackgrounds = new Image[4];
    public Text[] optionLabels = new Text[4];

    [Header("Feedback Banner")]
    public Image feedbackBannerBg;
    public Text feedbackBannerText;

    // Runtime binding state
    public string BoundTeamId { get; private set; } = "";
    public int BoundHorseNumber { get; private set; } = 0;
    public string ActiveQuestionId { get; private set; } = "";
    public ActorAnswerStatus LastDisplayedStatus { get; private set; } = ActorAnswerStatus.Pending;

    private InteractiveBoardSessionController _session;
    private bool _listenersBound;
    private Color _teamColor = new Color(0.83f, 0.18f, 0.18f, 1f);
    private float _roundAnimProgress = 1f;
    private bool _isCompactThreeTeamLayout;

    void Awake()
    {
        if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
        if (panelRect == null) panelRect = GetComponent<RectTransform>();
        BindOptionButtons();
    }

    public void BindOptionButtons()
    {
        if (_listenersBound) return;
        _listenersBound = true;

        if (optionButtons == null) return;
        for (int i = 0; i < optionButtons.Length; i++)
        {
            int optionIdx = i;
            if (optionButtons[i] != null)
            {
                optionButtons[i].onClick.AddListener(() => OnOptionClicked(optionIdx));
            }
        }
    }

    public void BindTeam(
        InteractiveBoardSessionController session,
        RaceTeamDefinition team,
        HorseColorProfile horseColor,
        bool compactThreeTeamLayout)
    {
        _session = session;
        _isCompactThreeTeamLayout = compactThreeTeamLayout;
        BindOptionButtons();

        if (team == null)
        {
            BoundTeamId = "";
            BoundHorseNumber = 0;
            return;
        }

        BoundTeamId = team.teamId;
        BoundHorseNumber = team.assignedHorseNumber;

        if (!ColorUtility.TryParseHtmlString(team.teamColorHex, out _teamColor))
            _teamColor = new Color(0.83f, 0.18f, 0.18f, 1f);

        if (teamAccentStripImage != null)
            teamAccentStripImage.color = _teamColor;
        if (teamColorCrestImage != null)
            teamColorCrestImage.color = _teamColor;
        if (horseCoatSwatchImage != null)
            horseCoatSwatchImage.color = horseColor != null ? horseColor.hudHorseSwatchColor : _teamColor;

        if (teamNameText != null)
        {
            teamNameText.text = team.teamName.ToUpperInvariant();
            teamNameText.fontSize = compactThreeTeamLayout ? 23 : 27;
        }

        if (questionText != null)
            questionText.fontSize = compactThreeTeamLayout ? 20 : 25;

        if (optionLabels != null)
        {
            int optFont = compactThreeTeamLayout ? 18 : 22;
            for (int i = 0; i < optionLabels.Length; i++)
            {
                if (optionLabels[i] != null)
                    optionLabels[i].fontSize = optFont;
            }
        }

        UpdateScoreDisplay(team);
        ApplyQuestionAssignment(null, roundEnded: false, anyOtherTeamPending: false);
    }

    public void TriggerRoundEntryAnimation()
    {
        _roundAnimProgress = 0f;
        if (canvasGroup != null)
            canvasGroup.alpha = 0.25f;
        if (panelRect != null)
            panelRect.localScale = new Vector3(0.97f, 0.97f, 1f);
    }

    void Update()
    {
        if (_roundAnimProgress < 1f)
        {
            _roundAnimProgress = Mathf.MoveTowards(_roundAnimProgress, 1f, Time.unscaledDeltaTime * 4.5f);
            float ease = 1f - Mathf.Pow(1f - _roundAnimProgress, 3f);
            if (canvasGroup != null)
                canvasGroup.alpha = Mathf.Lerp(0.25f, 1f, ease);
            if (panelRect != null)
            {
                float s = Mathf.Lerp(0.97f, 1f, ease);
                panelRect.localScale = new Vector3(s, s, 1f);
            }
        }
    }

    public void ApplyQuestionAssignment(
        ActorQuestionAssignment assignment,
        bool roundEnded,
        bool anyOtherTeamPending)
    {
        if (assignment == null || assignment.question == null)
        {
            ActiveQuestionId = "";
            LastDisplayedStatus = ActorAnswerStatus.Pending;

            if (metaEyebrowText != null)
                metaEyebrowText.text = "GET READY FOR NEXT QUESTION";
            if (questionText != null)
                questionText.text = "Horses are racing! Next balanced question coming up...";

            SetAllButtonsHiddenOrDisabled();
            SetFeedback(FeedbackNeutralBg, "PREPARING NEXT ROUND...");
            return;
        }

        var q = assignment.question;
        ActiveQuestionId = q.questionId;
        LastDisplayedStatus = assignment.status;

        if (metaEyebrowText != null)
        {
            string cat = !string.IsNullOrEmpty(q.category) ? q.category.ToUpperInvariant() : "QUESTION";
            metaEyebrowText.text = $"R{assignment.roundIndex + 1}  ·  {cat}  ·  {q.difficulty.ToString().ToUpperInvariant()}  ·  +{q.pointValue} PTS";
        }

        if (questionText != null)
            questionText.text = q.questionText;

        int optCount = q.options != null ? Mathf.Min(q.options.Count, optionButtons.Length) : 0;
        bool teamCompleted = assignment.HasCompleted;
        bool lockButtons = teamCompleted || roundEnded;

        LayoutOptionButtons(optCount);

        for (int i = 0; i < optionButtons.Length; i++)
        {
            var btn = optionButtons[i];
            if (btn == null) continue;

            bool visible = i < optCount;
            btn.gameObject.SetActive(visible);
            if (!visible) continue;

            btn.interactable = !lockButtons;

            if (optionLabels != null && i < optionLabels.Length && optionLabels[i] != null)
                optionLabels[i].text = $"{OptionLetters[i]}.  {q.options[i]}";

            if (optionBackgrounds != null && i < optionBackgrounds.Length && optionBackgrounds[i] != null)
            {
                optionBackgrounds[i].color = ResolveOptionColor(i, assignment, roundEnded);
            }
        }

        UpdateFeedbackBanner(assignment, roundEnded, anyOtherTeamPending);
    }

    public void RefreshLiveTelemetry(
        RaceTeamDefinition team,
        RaceHorseLaneMover mover,
        int liveRank,
        int totalTeams,
        float progress01,
        float timeRemaining,
        float timeLimit,
        bool isPaused)
    {
        if (team != null)
            UpdateScoreDisplay(team);

        if (horseIdentityText != null)
            horseIdentityText.text = $"#{liveRank}/{Mathf.Max(1, totalTeams)}  ·  HORSE {BoundHorseNumber:00}  ·  {Mathf.RoundToInt(progress01 * 100f)}%";

        if (horseMiniProgressFill != null)
            horseMiniProgressFill.fillAmount = Mathf.Clamp01(progress01);

        if (speedStateText != null && mover != null)
        {
            if (mover.hasFinished)
            {
                speedStateText.text = $"FIN #{mover.finishRank}";
                if (speedStateBg != null) speedStateBg.color = new Color(0.70f, 0.54f, 0.10f, 0.95f);
            }
            else if (mover.speedState == HorseSpeedState.Boost)
            {
                speedStateText.text = "BOOST ▲";
                if (speedStateBg != null) speedStateBg.color = FeedbackCorrectBg;
            }
            else if (mover.speedState == HorseSpeedState.Slow)
            {
                speedStateText.text = "SLOW ▼";
                if (speedStateBg != null) speedStateBg.color = FeedbackIncorrectBg;
            }
            else
            {
                speedStateText.text = "GALLOP";
                if (speedStateBg != null) speedStateBg.color = new Color(0.16f, 0.22f, 0.34f, 0.90f);
            }
        }

        // Countdown bar & seconds
        float fill = (timeLimit > 0.01f) ? Mathf.Clamp01(timeRemaining / timeLimit) : 1f;
        if (timerFillImage != null)
        {
            timerFillImage.fillAmount = fill;
            timerFillImage.color = timeRemaining <= 5f
                ? TimerUrgentColor
                : (timeRemaining <= 10f ? TimerAmberColor : TimerGoldColor);
        }
        if (timerSecondsText != null)
        {
            if (isPaused) timerSecondsText.text = "PAUSED";
            else if (timeLimit <= 0.01f) timerSecondsText.text = "∞";
            else timerSecondsText.text = $"{Mathf.CeilToInt(timeRemaining)}s";
        }
    }

    public void ShowAllQuestionsCompletedState()
    {
        ActiveQuestionId = "";
        if (metaEyebrowText != null)
            metaEyebrowText.text = "ALL ROUNDS COMPLETED";
        if (questionText != null)
            questionText.text = "Final stretch to Мара Finish Gate! Cheer your horse home!";
        SetAllButtonsHiddenOrDisabled();
        SetFeedback(new Color(0.56f, 0.42f, 0.08f, 0.94f), "★ FINAL SPRINT TO МАРА! ★");
    }

    private void OnOptionClicked(int optionIndex)
    {
        if (_session == null || string.IsNullOrEmpty(BoundTeamId))
            return;

        // Immediately submit through Phase 21 QuestionRoundManager (duplicate-safe!)
        var result = _session.SubmitTeamAnswer(BoundTeamId, optionIndex);
        if (result.accepted)
        {
            // Immediately lock this panel's buttons on the very frame of click
            if (optionButtons != null)
            {
                for (int i = 0; i < optionButtons.Length; i++)
                {
                    if (optionButtons[i] != null)
                        optionButtons[i].interactable = false;
                }
            }
        }
    }

    private void UpdateScoreDisplay(RaceTeamDefinition team)
    {
        if (scoreBadgeText != null)
            scoreBadgeText.text = $"{team.totalPoints} PTS  ·  {team.correctAnswers}✓";
    }

    private Color ResolveOptionColor(int optionIdx, ActorQuestionAssignment assignment, bool roundEnded)
    {
        var status = assignment.status;
        int correctIdx = assignment.question.correctOptionIndex;

        if (status == ActorAnswerStatus.Pending)
        {
            if (roundEnded && optionIdx == correctIdx)
                return OptionRevealBg;
            return OptionIdleBg;
        }

        if (status == ActorAnswerStatus.AnsweredCorrect)
        {
            return optionIdx == assignment.selectedOptionIndex ? OptionCorrectBg : OptionLockedDimBg;
        }

        if (status == ActorAnswerStatus.AnsweredIncorrect)
        {
            if (optionIdx == assignment.selectedOptionIndex) return OptionIncorrectBg;
            if (optionIdx == correctIdx) return OptionRevealBg;
            return OptionLockedDimBg;
        }

        // TimedOut
        if (optionIdx == correctIdx) return OptionRevealBg;
        return OptionLockedDimBg;
    }

    private void UpdateFeedbackBanner(ActorQuestionAssignment assignment, bool roundEnded, bool anyOtherTeamPending)
    {
        string waitingSuffix = (!roundEnded && anyOtherTeamPending)
            ? (_isCompactThreeTeamLayout ? " · WAITING..." : "  ·  WAITING FOR OTHER TEAMS...")
            : "";

        switch (assignment.status)
        {
            case ActorAnswerStatus.AnsweredCorrect:
                SetFeedback(FeedbackCorrectBg, $"✓ CORRECT! +{assignment.pointsAwarded} PTS · BOOST ▲{waitingSuffix}");
                break;

            case ActorAnswerStatus.AnsweredIncorrect:
                SetFeedback(FeedbackIncorrectBg, $"✗ INCORRECT · SLOWED ▼{waitingSuffix}");
                break;

            case ActorAnswerStatus.TimedOut:
                SetFeedback(FeedbackTimeoutBg, "TIME'S UP! · HORSE SLOWED ▼");
                break;

            default:
                SetFeedback(FeedbackNeutralBg, _isCompactThreeTeamLayout
                    ? "TAP YOUR TEAM'S ANSWER"
                    : "TAP AN ANSWER TO BOOST YOUR TEAM'S HORSE");
                break;
        }
    }

    private void SetFeedback(Color bg, string text)
    {
        if (feedbackBannerBg != null) feedbackBannerBg.color = bg;
        if (feedbackBannerText != null) feedbackBannerText.text = text;
    }

    private void SetAllButtonsHiddenOrDisabled()
    {
        if (optionButtons == null) return;
        for (int i = 0; i < optionButtons.Length; i++)
        {
            if (optionButtons[i] != null)
            {
                optionButtons[i].interactable = false;
                optionButtons[i].gameObject.SetActive(false);
            }
        }
    }

    /// <summary>
    /// Clean adaptive touch-grid positioning:
    ///   - 2 options: 2 wide side-by-side touch buttons (full row height)
    ///   - 3 or 4 options: crisp 2x2 grid with generous gaps and zero overlap
    /// </summary>
    private void LayoutOptionButtons(int optionCount)
    {
        if (optionButtons == null) return;
        float gapX = _isCompactThreeTeamLayout ? 8f : 12f;
        float gapY = 8f;

        if (optionCount <= 2)
        {
            for (int i = 0; i < 2 && i < optionButtons.Length; i++)
            {
                if (optionButtons[i] == null) continue;
                var rt = optionButtons[i].GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(i == 0 ? 0f : 0.5f, 0.12f);
                rt.anchorMax = new Vector2(i == 0 ? 0.5f : 1f, 0.88f);
                rt.offsetMin = new Vector2(i == 0 ? 0f : gapX * 0.5f, 0f);
                rt.offsetMax = new Vector2(i == 0 ? -gapX * 0.5f : 0f, 0f);
            }
            return;
        }

        // 3 or 4 options -> 2x2 grid
        for (int i = 0; i < optionCount && i < optionButtons.Length; i++)
        {
            if (optionButtons[i] == null) continue;
            int col = i % 2;
            int row = i / 2; // 0 = top row, 1 = bottom row
            var rt = optionButtons[i].GetComponent<RectTransform>();

            float xMin = col == 0 ? 0f : 0.5f;
            float xMax = col == 0 ? 0.5f : 1f;
            float yMin = row == 0 ? 0.5f : 0f;
            float yMax = row == 0 ? 1f : 0.5f;

            // If 3 options, let the 3rd option center cleanly across the bottom row
            if (optionCount == 3 && i == 2)
            {
                xMin = 0.15f;
                xMax = 0.85f;
            }

            rt.anchorMin = new Vector2(xMin, yMin);
            rt.anchorMax = new Vector2(xMax, yMax);
            rt.offsetMin = new Vector2(col == 1 && !(optionCount == 3 && i == 2) ? gapX * 0.5f : 0f, row == 0 ? gapY * 0.5f : 0f);
            rt.offsetMax = new Vector2(col == 0 && !(optionCount == 3 && i == 2) ? -gapX * 0.5f : 0f, row == 1 ? -gapY * 0.5f : 0f);
        }
    }
}
