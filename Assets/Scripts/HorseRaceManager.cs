using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KyrgyzHorseRace
{
    public enum RaceState
    {
        NotStarted,
        Countdown,
        Racing,
        Finished
    }

    /// <summary>
    /// Manages the Kyrgyz Horse Race lifecycle: countdown sequence (3-2-1-GO / Башталыш!),
    /// race timing, finish detection at the "Мара" gate (Z = 120m), speed/distance HUD,
    /// mobile touch buttons, and race restart.
    /// </summary>
    public class HorseRaceManager : MonoBehaviour
    {
        [Header("References")]
        public HorseController horse;
        public Camera raceCamera;

        [Header("Track Configuration")]
        [Tooltip("Z position of the start line gate ('Башталыш')")]
        public float startLineZ = 0.0f;

        [Tooltip("Z position of the finish line gate ('Мара')")]
        public float finishLineZ = 120.0f;

        [Tooltip("Starting Z position behind the gate")]
        public float spawnZ = -6.0f;

        [Header("Countdown Settings")]
        public float countdownDuration = 3.0f;

        [Header("Audio (Optional)")]
        public AudioSource countdownBeepAudio;
        public AudioSource raceStartAudio;
        public AudioSource raceFinishAudio;

        // Race State
        public RaceState State { get; private set; } = RaceState.NotStarted;
        public float RaceTime { get; private set; } = 0f;
        public float BestTime { get; private set; } = 0f;
        public float DistanceToFinish { get; private set; } = 120f;
        public float ProgressPercent { get; private set; } = 0f;

        private float countdownTimer = 0f;
        private int lastBeepSecond = -1;
        private float finishCelebrationTimer = 0f;

        // Mobile touch controls state
        private bool touchSteerLeft = false;
        private bool touchSteerRight = false;
        private bool touchThrottle = false;
        private bool touchBrake = false;

        private void Start()
        {
            if (horse == null)
            {
                horse = FindFirstObjectByType<HorseController>();
            }

            if (raceCamera == null)
            {
                raceCamera = Camera.main;
            }

            StartRaceCountdown();
        }

        public void StartRaceCountdown()
        {
            State = RaceState.Countdown;
            countdownTimer = countdownDuration;
            RaceTime = 0f;
            lastBeepSecond = -1;

            if (horse != null)
            {
                horse.PlaceAtTrackPosition(spawnZ, 0f);
                horse.IsControllable = false;
            }

            if (raceCamera != null)
            {
                var camFollow = raceCamera.GetComponent<HorseRacingCamera>();
                if (camFollow != null)
                {
                    camFollow.SnapToTarget();
                }
            }
        }

        private void Update()
        {
            // Check for restart key
            CheckRestartInput();

            switch (State)
            {
                case RaceState.Countdown:
                    UpdateCountdown();
                    break;

                case RaceState.Racing:
                    UpdateRacing();
                    break;

                case RaceState.Finished:
                    UpdateFinished();
                    break;
            }

            ApplyMobileTouchInputs();
        }

        private void CheckRestartInput()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null && kb.rKey.wasPressedThisFrame)
            {
                StartRaceCountdown();
            }
#else
            if (Input.GetKeyDown(KeyCode.R))
            {
                StartRaceCountdown();
            }
#endif
        }

        private void UpdateCountdown()
        {
            countdownTimer -= Time.deltaTime;

            int currentSecond = Mathf.CeilToInt(countdownTimer);
            if (currentSecond > 0 && currentSecond != lastBeepSecond)
            {
                lastBeepSecond = currentSecond;
                if (countdownBeepAudio != null) countdownBeepAudio.Play();
            }

            if (countdownTimer <= 0f)
            {
                State = RaceState.Racing;
                if (horse != null)
                {
                    horse.IsControllable = true;
                    horse.PlayWhinny();
                }
                if (raceStartAudio != null) raceStartAudio.Play();
            }
        }

        private void UpdateRacing()
        {
            RaceTime += Time.deltaTime;

            if (horse != null)
            {
                float horseZ = horse.transform.position.z;
                DistanceToFinish = Mathf.Max(0f, finishLineZ - horseZ);

                float totalRaceDistance = finishLineZ - startLineZ;
                float currentDistance = Mathf.Max(0f, horseZ - startLineZ);
                ProgressPercent = Mathf.Clamp01(currentDistance / totalRaceDistance);

                // Crossing finish gate at Z >= finishLineZ
                if (horseZ >= finishLineZ)
                {
                    CrossFinishLine();
                }
            }
        }

        private void CrossFinishLine()
        {
            State = RaceState.Finished;
            finishCelebrationTimer = 0f;

            if (BestTime <= 0f || RaceTime < BestTime)
            {
                BestTime = RaceTime;
            }

            if (horse != null)
            {
                // Gradually ease the horse to a stop
                horse.IsControllable = false;
                horse.PlayWhinny();
            }

            if (raceFinishAudio != null) raceFinishAudio.Play();
        }

        private void UpdateFinished()
        {
            finishCelebrationTimer += Time.deltaTime;
        }

        private void ApplyMobileTouchInputs()
        {
            if (horse == null || !horse.IsControllable) return;

            // Combine touch inputs with controller inputs
            float steer = 0f;
            if (touchSteerLeft) steer -= 1f;
            if (touchSteerRight) steer += 1f;

            float throttle = 0f;
            if (touchThrottle) throttle += 1f;
            if (touchBrake) throttle -= 1f;

            if (steer != 0f) horse.SteerInput = steer;
            if (throttle != 0f) horse.ThrottleInput = throttle;
        }

        #region OnGUI HUD & Styling

        private GUIStyle headerStyle;
        private GUIStyle subHeaderStyle;
        private GUIStyle hudValueStyle;
        private GUIStyle hudLabelStyle;
        private GUIStyle countdownStyle;
        private GUIStyle bannerStyle;
        private GUIStyle buttonStyle;
        private Texture2D panelTex;

        private void InitStyles()
        {
            if (panelTex == null)
            {
                panelTex = new Texture2D(1, 1);
                panelTex.SetPixel(0, 0, new Color(0.08f, 0.08f, 0.12f, 0.78f));
                panelTex.Apply();
            }

            if (headerStyle == null)
            {
                headerStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 18,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                headerStyle.normal.textColor = new Color(1.0f, 0.88f, 0.35f); // Kyrgyz gold
            }

            if (subHeaderStyle == null)
            {
                subHeaderStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 13,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                subHeaderStyle.normal.textColor = new Color(0.9f, 0.95f, 1.0f);
            }

            if (hudValueStyle == null)
            {
                hudValueStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 22,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleLeft
                };
                hudValueStyle.normal.textColor = Color.white;
            }

            if (hudLabelStyle == null)
            {
                hudLabelStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 11,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleLeft
                };
                hudLabelStyle.normal.textColor = new Color(0.7f, 0.82f, 0.95f);
            }

            if (countdownStyle == null)
            {
                countdownStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 72,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                countdownStyle.normal.textColor = new Color(1.0f, 0.88f, 0.2f);
            }

            if (bannerStyle == null)
            {
                bannerStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 44,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                bannerStyle.normal.textColor = new Color(1.0f, 0.85f, 0.15f);
            }

            if (buttonStyle == null)
            {
                buttonStyle = new GUIStyle(GUI.skin.button)
                {
                    fontSize = 13,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
            }
        }

        private void OnGUI()
        {
            InitStyles();

            // 1. Race HUD Panels (Top-Right: Speedometer, Race Time, Distance)
            DrawTopHUD();

            // 2. Center State Banners (Countdown / Finish)
            if (State == RaceState.Countdown)
            {
                DrawCountdownBanner();
            }
            else if (State == RaceState.Finished)
            {
                DrawFinishBanner();
            }

            // 3. Bottom Controls Info & Mobile Touch Buttons
            DrawControlsOverlay();
        }

        private void DrawTopHUD()
        {
            float panelWidth = 260f;
            float panelHeight = 115f;
            Rect hudRect = new Rect(Screen.width - panelWidth - 20f, 20f, panelWidth, panelHeight);

            GUI.DrawTexture(hudRect, panelTex);

            float speedKmh = horse != null ? horse.CurrentSpeedKmh : 0f;
            string timeStr = FormatTime(RaceTime);
            string distStr = $"{Mathf.RoundToInt(DistanceToFinish)} m";

            // Speed
            GUI.Label(new Rect(hudRect.x + 15f, hudRect.y + 10f, 110f, 18f), "ЫЛДАМДЫК / SPEED", hudLabelStyle);
            GUI.Label(new Rect(hudRect.x + 15f, hudRect.y + 28f, 110f, 32f), $"{speedKmh:F1}", hudValueStyle);
            GUI.Label(new Rect(hudRect.x + 85f, hudRect.y + 36f, 50f, 20f), "km/h", hudLabelStyle);

            // Race Time
            GUI.Label(new Rect(hudRect.x + 140f, hudRect.y + 10f, 110f, 18f), "УБАКЫТ / TIME", hudLabelStyle);
            GUI.Label(new Rect(hudRect.x + 140f, hudRect.y + 28f, 110f, 32f), timeStr, hudValueStyle);

            // Distance to Finish
            GUI.Label(new Rect(hudRect.x + 15f, hudRect.y + 68f, 120f, 18f), "МАРАГА / TO FINISH", hudLabelStyle);
            GUI.Label(new Rect(hudRect.x + 15f, hudRect.y + 84f, 100f, 24f), distStr, hudValueStyle);

            // Progress bar
            Rect barBg = new Rect(hudRect.x + 130f, hudRect.y + 88f, 115f, 14f);
            GUI.Box(barBg, GUIContent.none);
            Rect barFill = new Rect(barBg.x + 2f, barBg.y + 2f, (barBg.width - 4f) * ProgressPercent, barBg.height - 4f);
            GUI.DrawTexture(barFill, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0.95f, 0.78f, 0.2f), 0, 0);

            // Title Tag top left
            Rect titleRect = new Rect(20f, 20f, 240f, 40f);
            GUI.DrawTexture(titleRect, panelTex);
            GUI.Label(new Rect(titleRect.x + 10f, titleRect.y + 6f, titleRect.width - 20f, 28f), "АТ ЧАБЫШ • RACE", headerStyle);
        }

        private void DrawCountdownBanner()
        {
            float bannerW = 420f;
            float bannerH = 140f;
            Rect bannerRect = new Rect((Screen.width - bannerW) * 0.5f, Screen.height * 0.28f, bannerW, bannerH);

            GUI.DrawTexture(bannerRect, panelTex);

            string text;
            int sec = Mathf.CeilToInt(countdownTimer);
            if (sec > 0)
            {
                text = sec.ToString();
            }
            else
            {
                text = "БАШТАЛДЫ! / GO!";
            }

            GUI.Label(new Rect(bannerRect.x, bannerRect.y + 12f, bannerRect.width, 30f), "АТ ЧАБЫШ БАШТАЛУУДА", subHeaderStyle);
            GUI.Label(new Rect(bannerRect.x, bannerRect.y + 40f, bannerRect.width, 85f), text, countdownStyle);
        }

        private void DrawFinishBanner()
        {
            float bannerW = 500f;
            float bannerH = 220f;
            Rect bannerRect = new Rect((Screen.width - bannerW) * 0.5f, Screen.height * 0.25f, bannerW, bannerH);

            GUI.DrawTexture(bannerRect, panelTex);

            GUI.Label(new Rect(bannerRect.x, bannerRect.y + 15f, bannerRect.width, 50f), "МАРА! ЖЕҢИШ!", bannerStyle);
            GUI.Label(new Rect(bannerRect.x, bannerRect.y + 70f, bannerRect.width, 24f), "FINISH LINE CROSSED!", subHeaderStyle);

            string finalTime = $"Акыркы убакыт: {FormatTime(RaceTime)}";
            GUI.Label(new Rect(bannerRect.x, bannerRect.y + 105f, bannerRect.width, 30f), finalTime, hudValueStyle);

            if (GUI.Button(new Rect(bannerRect.x + 125f, bannerRect.y + 155f, 250f, 44f), "КАЙРА БАШТОО (RESTART / R)", buttonStyle))
            {
                StartRaceCountdown();
            }
        }

        private void DrawControlsOverlay()
        {
            // Bottom hints
            float hintW = 540f;
            float hintH = 34f;
            Rect hintRect = new Rect((Screen.width - hintW) * 0.5f, Screen.height - hintH - 12f, hintW, hintH);
            GUI.DrawTexture(hintRect, panelTex);

            string controlsText = "W / ↑: Чуркоо (Gallop)  |  S / ↓ / Space: Тормоз (Brake)  |  A / D: Бурулуу (Steer)  |  R: Кайра";
            GUI.Label(hintRect, controlsText, subHeaderStyle);

            // On-screen touch buttons for mobile / mouse click
            float btnSize = 65f;
            float margin = 20f;
            float bottomY = Screen.height - btnSize - 20f;

            // Steer Left & Right (Bottom-Left)
            touchSteerLeft = GUI.RepeatButton(new Rect(margin, bottomY, btnSize, btnSize), "◀", buttonStyle);
            touchSteerRight = GUI.RepeatButton(new Rect(margin + btnSize + 10f, bottomY, btnSize, btnSize), "▶", buttonStyle);

            // Gas & Brake (Bottom-Right)
            touchThrottle = GUI.RepeatButton(new Rect(Screen.width - margin - btnSize * 2 - 10f, bottomY, btnSize, btnSize), "▲\nЧуркоо", buttonStyle);
            touchBrake = GUI.RepeatButton(new Rect(Screen.width - margin - btnSize, bottomY, btnSize, btnSize), "▼\nТормоз", buttonStyle);
        }

        private string FormatTime(float timeInSeconds)
        {
            int minutes = Mathf.FloorToInt(timeInSeconds / 60f);
            float seconds = timeInSeconds % 60f;
            return $"{minutes:00}:{seconds:00.00}";
        }

        #endregion
    }
}
